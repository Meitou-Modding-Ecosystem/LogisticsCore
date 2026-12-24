using Meitou.Simulation;

namespace Logistics.Core.Policy;

/// <summary>
/// Criminality (docs/balance-runner.md "Criminality", War Orchestration #40): the minor raiders' bases mine it with their ready people, it bleeds
/// one road out as a field (nothing moves), and every few days each major town meets it once: one caravan passing the town is taken by crime
/// against the town's defenders and the caravan's guard, by points.
/// </summary>
internal sealed class Criminality
{
    #region Rules

    /// <summary>
    /// Days a base's stock remembers its ready people: its stock is the mean of what it mined over that many days, so a base whose people are
    /// knocked out or killed falls back to nothing over the window.
    /// </summary>
    public const int StockDays = RoadRisk.RiskDays;

    /// <summary>
    /// Days between two crime encounters at one town; towns take turns.
    /// </summary>
    public const int EncounterEvery = 3;

    /// <summary>
    /// What a base mines a day with all its people ready, the same for every base: a band of raiders, a desperate squad and a warlords' squad
    /// (the minors' role squads). A base with nobody stocked (a destroyable headquarters) counts as fully ready.
    /// </summary>
    public static double BasePoints =>
        SquadRoles.Spec(SquadRole.BanditRaiders).Points + SquadRoles.Spec(SquadRole.DesperateRaiders).Points + SquadRoles.Spec(SquadRole.Warlords).Points;

    /// <summary>
    /// The share of a base's stock a town one road away feels: one over one plus the road's days.
    /// </summary>
    public static double Falloff(double days) => 1 / (1 + days);

    #endregion

    #region State

    /// <summary>
    /// The run whose roads and towns this reads.
    /// </summary>
    readonly TradeRun _run;

    /// <summary>
    /// The raid run that holds the caravans and the dice.
    /// </summary>
    readonly RaidRun _raids;

    /// <summary>
    /// The bases (every node a minor raider faction holds, destroyable ones too), sorted.
    /// </summary>
    readonly List<string> _bases;

    /// <summary>
    /// Each base's mined points, one entry per day, the last <see cref="StockDays"/> days.
    /// </summary>
    readonly Dictionary<string, List<double>> _mined = new(StringComparer.Ordinal);

    /// <summary>
    /// Caravans crime took, by the faction that sent them.
    /// </summary>
    readonly Dictionary<string, int> _taken = new(StringComparer.Ordinal);

    /// <summary>
    /// Criminality over <paramref name="run"/>'s map, its encounters judged with <paramref name="raids"/>'s dice.
    /// </summary>
    public Criminality(TradeRun run, RaidRun raids)
    {
        _run = run;
        _raids = raids;
        _bases = [.. run.Network.Nodes()
            .Where(n => n.Owner is { } o && RaidRun.IsRaider(run.Name(o)))
            .Select(n => n.Id)
            .Order(StringComparer.Ordinal)];
    }

    #endregion

    #region Day

    /// <summary>
    /// The day's mining.
    /// </summary>
    public void Mine()
    {
        foreach (string b in _bases)
        {
            if (!_mined.TryGetValue(b, out var days)) _mined[b] = days = [];
            days.Add(BasePoints * ReadyShare(b));
            if (days.Count > StockDays) days.RemoveAt(0);
        }
    }

    /// <summary>
    /// The towns due today each meet crime once (<see cref="Encounter"/>).
    /// </summary>
    public void Encounters(int day)
    {
        var towns = _run.MajorNodes().Order(StringComparer.Ordinal).ToList();
        for (int i = 0; i < towns.Count; i++)
        {
            if ((day + i) % EncounterEvery == 0) Encounter(towns[i], day);
        }
    }

    /// <summary>
    /// One caravan on a road into or out of <paramref name="town"/> today, picked by the dice, is taken with the chance C / (C + D + G): the
    /// crime the town feels against its defence and the caravan's guard. A taken caravan's goods are gone.
    /// </summary>
    void Encounter(string town, int day)
    {
        double crime = Pressure(town);
        if (crime <= 0) return;

        var passing = _raids.Roads.Passing(town, day);
        if (passing.Count == 0) return;

        var (trip, guard) = passing[(int)(_raids.Roll(town, day, 31) % (ulong)passing.Count)];
        double chance = Roads.WinChance(crime, _raids.Defence(town) + guard);
        if (Rng.Float(_raids.Roll(town + trip, day, 32)) >= chance) return;

        if (_raids.Roads.TakeByCrime(trip, day) is { } source) _taken[source] = _taken.GetValueOrDefault(source) + 1;
    }

    #endregion

    #region Reading

    /// <summary>
    /// A node's stock: the mean of what a base mined over the last <see cref="StockDays"/> days (none at other nodes).
    /// </summary>
    public double Stock(string node) => _mined.TryGetValue(node, out var days) && days.Count > 0 ? days.Average() : 0;

    /// <summary>
    /// The crime a node feels: its own stock and each base one road away times the road's <see cref="Falloff"/>.
    /// </summary>
    public double Pressure(string node)
    {
        double level = Stock(node);
        foreach (var road in _run.RoadsOf(node))
        {
            string other = road.Item1 == node ? road.Item2 : road.Item1;
            if (_mined.ContainsKey(other)) level += Stock(other) * Falloff(_run.Cost(road.Item1, road.Item2) / TradeRun.UnitsPerDay);
        }

        return level;
    }

    /// <summary>
    /// Caravans crime took, by sending faction.
    /// </summary>
    public IReadOnlyDictionary<string, int> Taken => _taken;

    /// <summary>
    /// The bases.
    /// </summary>
    public IReadOnlyList<string> Bases => _bases;

    /// <summary>
    /// Every node that feels crime, for the debug tools.
    /// </summary>
    public IReadOnlyList<DebugCrime> View() => [.. _run.Network.Nodes()
        .Select(n => n.Id)
        .Select(n => (Node: n, Pressure: Pressure(n)))
        .Where(e => e.Pressure > 0)
        .Select(e => new DebugCrime(e.Node, Stock(e.Node), e.Pressure, _raids.Defence(e.Node), _mined.ContainsKey(e.Node)))];

    /// <summary>
    /// The share of a base's stocked people who are ready (1 with nobody stocked).
    /// </summary>
    double ReadyShare(string node)
    {
        var people = _run.Network.Squads.People(node);
        return people.Count == 0 ? 1 : people.Count(p => p.State == PersonState.Ready) / (double)people.Count;
    }

    #endregion
}
