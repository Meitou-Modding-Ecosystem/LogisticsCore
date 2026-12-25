using Logistics.Core;

namespace Logistics.Core.Policy;

/// <summary>
/// The majors' town defenders (docs/balance-runner.md "Defenders"): a town's guard and watch squads fight a raid together (its leader and
/// retinue stay out of it). They fight to the last; those knocked out get up for the next fight (they heal in the town's beds), and only the
/// dead (<see cref="Casualties"/>) are replaced: the town raises them back, a whole squad at a time, once it can pay
/// <see cref="LevySquads.RaiseFood"/> food, <see cref="LevySquads.RaiseWeapons"/> weapons and <see cref="LevySquads.RaiseArmour"/> armour a
/// head and keep three days of its people's food. A dead member of a paid defence squad (<see cref="LevySquads"/>) leaves it.
/// </summary>
public sealed class DefenceSquads
{
    #region State

    /// <summary>
    /// The run whose stock and goods the defenders use.
    /// </summary>
    readonly TradeRun _run;

    /// <summary>
    /// Dead defenders a node still has to replace: by node and role, the faction they fought for and their heads.
    /// </summary>
    readonly Dictionary<(string Node, SquadRole Role), (string Faction, int Heads)> _owed = [];


    /// <summary>
    /// Counts for the report over the whole run, by faction: defenders killed, and replaced by paying.
    /// </summary>
    public sealed class Counts
    {
        public int Killed, RaisedBack, Lent;
    }

    /// <summary>
    /// The counts of each faction.
    /// </summary>
    readonly Dictionary<string, Counts> _counts = new(StringComparer.Ordinal);

    /// <summary>
    /// Defenders lent to a town that could flip (<see cref="Guard"/>): by person id, the town they came from and the faction that lent them.
    /// </summary>
    readonly SortedDictionary<long, (string Home, string Faction)> _lent = [];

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
    /// A city guard in shoddy gear (Shoddy medium armour, Mid-Grade Salvage katana) against its standard kit: SquadArena measured 199 a head
    /// against 220, x0.90 (90% range 0.75 to 1.09; SquadArena #47 "Defence gear").
    /// </summary>
    public const double GuardShoddyFactor = 0.90;

    /// <summary>
    /// A city watch in paid gear (Standard medium armour, Catun No.3) against its Dust Bandit kit: SquadArena measured 223 a head against 105,
    /// x2.12 (1.77 to 2.53; SquadArena #47 "Defence gear").
    /// </summary>
    public const double WatchPaidFactor = 2.12;

    /// <summary>
    /// The factor on a defence squad's role points for its gear: a city guard is rated in standard gear and loses some in shoddy gear; a city
    /// watch is rated in its Dust Bandit kit (shoddy armour, junk blades) and gains in the paid standard kit.
    /// </summary>
    public static double GearFactor(SquadRole role, bool shoddy) => role switch
    {
        SquadRole.CityWatch => shoddy ? 1 : WatchPaidFactor,
        _ => shoddy ? GuardShoddyFactor : 1,
    };

    /// <summary>
    /// The points a raid on a town has to beat: all its ready defenders together, a defence squad's by its gear (<see cref="GearFactor"/>); the
    /// starting garrison fights in its role's own kit.
    /// </summary>
    public double Points(string node)
    {
        var catalog = _run.Network.Squads.Catalog;
        return _run.Network.Squads.People(node)
            .Where(p => p.State == PersonState.Ready && RoleOf(p.SquadType) is not null)
            .Sum(p => (catalog.Find(p.SquadType)?.Worth(p.Tier) ?? 0) * Gear(p));
    }

    /// <summary>
    /// The gear factor of a defender: a paid defence squad's member by its gear, anyone else 1.
    /// </summary>
    double Gear(StockedPerson p) => _run.Levies.Owns(p.Id) && RoleOf(p.SquadType) is { } role ? GearFactor(role, _run.Levies.IsShoddy(p.Id)) : 1;

    /// <summary>
    /// The factor +20 melee attack (dread) gives a town's ready defenders together: each role's measured factor
    /// (<see cref="SignatureCatalog.AttackFactor"/>), weighed by its points.
    /// </summary>
    public double AttackFactor(string node)
    {
        var catalog = _run.Network.Squads.Catalog;
        var points = _run.Network.Squads.People(node)
            .Where(p => p.State == PersonState.Ready && RoleOf(p.SquadType) is not null)
            .Select(p => (Role: RoleOf(p.SquadType)!.Value, Points: (catalog.Find(p.SquadType)?.Worth(p.Tier) ?? 0) * Gear(p)))
            .ToList();
        double total = points.Sum(p => p.Points);
        if (total <= 0) return SignatureCatalog.GuardAttackFactor;

        return points.Sum(p => p.Points * SignatureCatalog.AttackFactor(p.Role)) / total;
    }

    /// <summary>
    /// A raid fought the town: each ready defender dies on its <paramref name="roll"/> below <paramref name="dead"/> and must be replaced (a
    /// paid defence squad's member is gone from it); when the town lost, the rest are knocked out and up again for the next fight.
    /// </summary>
    public void Fought(string node, bool lost, double dead, Func<long, double> roll)
    {
        foreach (var person in _run.Network.Squads.People(node).Where(p => p.State == PersonState.Ready))
        {
            if (RoleOf(person.SquadType) is not { } role || person.Faction is not { } faction) continue;

            if (roll(person.Id) >= dead)
            {
                if (lost) _run.Network.Squads.KnockOut(person.Id, 1);
                continue;
            }

            Of(faction).Killed++;
            if (_run.Levies.Owns(person.Id))
            {
                _run.LoseLevy(person.Id);
                continue;
            }

            _run.Network.Squads.Kill(person.Id);
            var (owedFaction, heads) = _owed.GetValueOrDefault((node, role), (faction, 0));
            _owed[(node, role)] = (owedFaction, heads + 1);
        }
    }

    #endregion

    #region Replacing the dead

    /// <summary>
    /// Each town replaces what it can pay for of its dead defenders, a whole squad at a time (the last squad may be short). A town that changed
    /// hands replaces none of its old holder's defenders.
    /// </summary>
    public void Day()
    {
        foreach (var ((node, role), (faction, heads)) in _owed.OrderBy(o => o.Key.Node, StringComparer.Ordinal).ThenBy(o => o.Key.Role).ToList())
        {
            if (_run.Owner(node) != faction)
            {
                _owed.Remove((node, role));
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
    /// Dead defenders of a faction not replaced yet.
    /// </summary>
    public int Owed(string faction) => _owed.Values.Where(o => o.Faction == faction).Sum(o => o.Heads);

    #endregion

    #region Guard

    /// <summary>
    /// A faction guards its towns that could flip (<see cref="RaidRun.CouldFlip"/>): each such town with nobody lent to it gets one squad of
    /// defenders (a role's <see cref="RoleSpec.Heads"/>, city guard before city watch) from the nearest town of the faction that isn't starving or
    /// could flip itself and keeps at least one more such squad of that role. Paid defence squads stay where they were raised. Lent defenders go
    /// home once the town no longer starves; any whose town or home changed hands stay where they are.
    /// </summary>
    public void Guard(int day)
    {
        if (_run.Raids is not { } raids) return;

        SendHome(day);
        var towns = _run.StockNodes().Where(t => _run.Owner(t) is { } f && _run.Majors.Contains(f)).ToList();
        foreach (string town in towns.Where(t => raids.CouldFlip(t, day + 1) && !Guarded(t)))
            Lend(town, towns, raids, day);
    }

    /// <summary>
    /// Whether a town holds defenders lent to it.
    /// </summary>
    bool Guarded(string town) => _lent.Keys.Any(id => _run.Network.Squads.Find(id)?.NodeId == town);

    /// <summary>
    /// Lends one squad of defenders to <paramref name="town"/> from the nearest town that can spare one.
    /// </summary>
    void Lend(string town, List<string> towns, RaidRun raids, int day)
    {
        string faction = _run.Owner(town)!;
        var donors = towns
            .Where(d => d != town && _run.Owner(d) == faction && !_run.Hunger.TownStarving(d, day) && !raids.CouldFlip(d, day + 1))
            .OrderBy(d => _run.RoadDays(d, town))
            .ThenBy(d => d, StringComparer.Ordinal);
        foreach (string donor in donors)
        {
            foreach (var role in Roles)
            {
                var spare = Spare(donor, faction, role);
                int heads = SquadRoles.Spec(role).Heads;
                if (spare.Count < heads * 2) continue;

                foreach (long id in spare.Take(heads))
                {
                    _run.Network.Squads.Move(id, town);
                    _lent[id] = (donor, faction);
                }

                Of(faction).Lent++;
                return;
            }
        }
    }

    /// <summary>
    /// A town's ready defenders of a role who could be lent: the faction's own, not a paid defence squad's, not lent already; by id.
    /// </summary>
    List<long> Spare(string town, string faction, SquadRole role) =>
        [.. _run.Network.Squads.People(town)
            .Where(p => p.State == PersonState.Ready && (p.Faction ?? _run.Owner(town)) == faction && RoleOf(p.SquadType) == role && !_run.Levies.Owns(p.Id) && !_lent.ContainsKey(p.Id))
            .Select(p => p.Id)
            .Order()];

    /// <summary>
    /// Sends lent defenders home from towns no longer starving; forgets those gone, or whose town or home changed hands.
    /// </summary>
    void SendHome(int day)
    {
        foreach (var (id, (home, faction)) in _lent.ToList())
        {
            var p = _run.Network.Squads.Find(id);
            if (p is null || _run.Owner(p.NodeId) != faction || _run.Owner(home) != faction)
            {
                _lent.Remove(id);
                continue;
            }

            if (_run.Hunger.TownStarving(p.NodeId, day)) continue;

            _run.Network.Squads.Move(id, home);
            _lent.Remove(id);
        }
    }

    /// <summary>
    /// Whether any of <paramref name="ids"/> is lent from <paramref name="home"/>.
    /// </summary>
    internal bool Lent(string home, IEnumerable<long> ids) => ids.Any(id => _lent.TryGetValue(id, out var l) && l.Home == home);

    /// <summary>
    /// Defenders lent out now, by the town they guard.
    /// </summary>
    public IEnumerable<(string Town, int Heads)> LentOut() =>
        _lent.Keys.Select(id => _run.Network.Squads.Find(id)?.NodeId).OfType<string>().GroupBy(t => t).Select(g => (g.Key, g.Count()));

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
