using Logistics.Core;

namespace Logistics.Runner;

/// <summary>
/// The majors' town defenders (docs/balance-runner.md "Defenders"): a town's guard and watch squads fight a raid together (its leader and
/// retinue stay out of it), always at full strength (they heal in the town's beds between raids). A raid that wins beats every defender
/// there: they heal and stand again, free, once the town has recovered (its workers are back); before that the town can raise them back
/// sooner, a whole squad at a time, once it can pay <see cref="LevySquads.RaiseFood"/> food, <see cref="LevySquads.RaiseWeapons"/> weapons and
/// <see cref="LevySquads.RaiseArmour"/> armour a head and keep three days of its people's food. A paid defence squad's people
/// (<see cref="LevySquads"/>) are knocked out until the town recovers instead.
/// </summary>
public sealed class DefenceSquads
{
    #region State

    /// <summary>
    /// The run whose stock and goods the defenders use.
    /// </summary>
    readonly TradeRun _run;

    /// <summary>
    /// Beaten defenders a node still has to raise back: by node and role, the faction they fought for and their heads.
    /// </summary>
    readonly Dictionary<(string Node, SquadRole Role), (string Faction, int Heads)> _owed = [];

    /// <summary>
    /// The day each town's beaten defenders have healed and stand again.
    /// </summary>
    readonly Dictionary<string, int> _healOn = new(StringComparer.Ordinal);

    /// <summary>
    /// Counts for the report over the whole run, by faction: defenders beaten, raised back early by paying, healed.
    /// </summary>
    public sealed class Counts
    {
        public int Beaten, RaisedBack, Healed;
    }

    /// <summary>
    /// The counts of each faction.
    /// </summary>
    readonly Dictionary<string, Counts> _counts = new(StringComparer.Ordinal);

    /// <summary>
    /// Creates the defenders of <paramref name="run"/>.
    /// </summary>
    public DefenceSquads(TradeRun run) => _run = run;

    #endregion

    #region Defence

    /// <summary>
    /// The roles that defend a town against a raid.
    /// </summary>
    public static IReadOnlyList<SquadRole> Roles { get; } = [SquadRole.CityGuard, SquadRole.CityWatch];

    /// <summary>
    /// The defending role of a squad type, or null when the type is no town defender.
    /// </summary>
    public static SquadRole? RoleOf(string type)
    {
        if (!type.StartsWith("role:", StringComparison.Ordinal)) return null;

        foreach (var role in Roles)
        {
            if (type.EndsWith(":" + role, StringComparison.Ordinal)) return role;
        }

        return null;
    }

    /// <summary>
    /// The points a raid on a town has to beat: all its ready defenders together.
    /// </summary>
    public double Points(string node)
    {
        var catalog = _run.Network.Squads.Catalog;
        return _run.Network.Squads.People(node)
            .Where(p => p.State == PersonState.Ready && RoleOf(p.SquadType) is not null)
            .Sum(p => catalog.Find(p.SquadType)?.Worth(p.Tier) ?? 0);
    }

    /// <summary>
    /// A raid beat the town: every ready defender there is beaten, to stand again on <paramref name="healOn"/> (a town already healing keeps
    /// its day).
    /// </summary>
    public void Beaten(string node, int healOn)
    {
        if (_owed.Keys.All(k => k.Node != node)) _healOn[node] = healOn;
        foreach (var person in _run.Network.Squads.People(node).Where(p => p.State == PersonState.Ready))
        {
            if (RoleOf(person.SquadType) is not { } role || person.Faction is not { } faction) continue;

            Of(faction).Beaten++;
            if (_run.Levies.Owns(person.Id))
            {
                _run.Network.Squads.KnockOut(person.Id, RaidRun.KnockOutHours);
                continue;
            }

            _run.Network.Squads.Kill(person.Id);
            var (owedFaction, heads) = _owed.GetValueOrDefault((node, role), (faction, 0));
            _owed[(node, role)] = (owedFaction, heads + 1);
        }
    }

    #endregion

    #region Healing and raising back

    /// <summary>
    /// Each town's beaten defenders stand again once healed; before that it raises back what it can pay for, a whole squad at a time (the
    /// last squad may be short). A town that changed hands keeps none of its old holder's defenders.
    /// </summary>
    public void Day(int day)
    {
        foreach (var ((node, role), (faction, heads)) in _owed.OrderBy(o => o.Key.Node, StringComparer.Ordinal).ThenBy(o => o.Key.Role).ToList())
        {
            if (_run.Owner(node) != faction)
            {
                _owed.Remove((node, role));
                continue;
            }

            if (_healOn.GetValueOrDefault(node, int.MaxValue) <= day)
            {
                _run.Network.Squads.Add(node, SquadRoles.TypeId(faction, role), heads, faction: faction);
                _owed.Remove((node, role));
                Of(faction).Healed += heads;
                continue;
            }

            int left = RaiseBack(node, role, faction, heads);
            if (left > 0) _owed[(node, role)] = (faction, left);
            else _owed.Remove((node, role));
        }
    }

    /// <summary>
    /// Raises back squads of a role at a node while its stock can pay; returns the heads still owed.
    /// </summary>
    int RaiseBack(string node, SquadRole role, string faction, int heads)
    {
        int size = SquadRoles.Spec(role).Heads;
        string stock = _run.Home(node);
        while (heads > 0)
        {
            int squad = Math.Min(size, heads);
            if (!CanPay(stock, squad)) break;

            foreach (var (good, amount) in Cost(squad)) _run.Network.Economy.TakeGoods(stock, good, amount);
            _run.Network.Squads.Add(node, SquadRoles.TypeId(faction, role), squad, faction: faction);
            heads -= squad;
            Of(faction).RaisedBack += squad;
        }

        return heads;
    }

    /// <summary>
    /// What raising back <paramref name="heads"/> defenders costs.
    /// </summary>
    static List<(string Good, double Amount)> Cost(int heads) =>
    [
        (EconomyCatalog.Food, LevySquads.RaiseFood * heads),
        (EconomyCatalog.Id("weapons"), LevySquads.RaiseWeapons * heads),
        (EconomyCatalog.Id("armour"), LevySquads.RaiseArmour * heads),
    ];

    /// <summary>
    /// Whether a stock node can pay for <paramref name="heads"/> defenders and keep three days of its people's food.
    /// </summary>
    bool CanPay(string stock, int heads)
    {
        var eco = _run.Network.Economy;
        return Cost(heads).All(c => eco.Amount(stock, c.Good) - (c.Good == EconomyCatalog.Food ? _run.DailyFood(stock) * 3 : 0) >= c.Amount - 1e-9);
    }

    /// <summary>
    /// What a stock node wants to raise back the defenders it owes (tier 5, with the paid squads' upkeep).
    /// </summary>
    public void Wants(string stock, List<(string Good, double Amount, double Tier)> parts)
    {
        foreach (var ((node, _), (_, heads)) in _owed.Where(o => _run.Home(o.Key.Node) == stock))
        {
            foreach (var (good, amount) in Cost(heads)) parts.Add((good, amount, 5));
        }
    }

    /// <summary>
    /// Beaten heads of a faction not standing yet.
    /// </summary>
    public int Owed(string faction) => _owed.Values.Where(o => o.Faction == faction).Sum(o => o.Heads);

    /// <summary>
    /// A faction's counts.
    /// </summary>
    public Counts Of(string faction)
    {
        if (!_counts.TryGetValue(faction, out var c)) _counts[faction] = c = new Counts();
        return c;
    }

    #endregion
}
