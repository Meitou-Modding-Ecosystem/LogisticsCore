using Logistics.Core;
using Meitou.Simulation;

namespace Logistics.Core.Policy;

/// <summary>
/// Each major's levy squads (docs/balance-runner.md "Squads"): <see cref="FreeSquads"/> free squads that cost nothing and come back
/// <see cref="FreeBackDays"/> days after they are wiped out, and paid squads raised at any of the faction's towns that can pay for them. The
/// k-th paid squad costs k weapons and k armour a week, each paid head 1 food a week and drink by tier; a squad whose week goes unpaid drops a
/// tier, and a squad of recruits that goes unpaid disbands. A town also adds a paid defence squad (city guard or watch) while the loss to raids it
/// saves is worth more than its upkeep.
/// </summary>
public sealed class LevySquads
{
    #region Rules

    /// <summary>
    /// Free squads per faction.
    /// </summary>
    public const int FreeSquads = 4;

    /// <summary>
    /// Days a wiped-out free squad takes to come back.
    /// </summary>
    public const int FreeBackDays = 7;

    /// <summary>
    /// Days between upkeep payments.
    /// </summary>
    public const int UpkeepEvery = 7;

    /// <summary>
    /// Food a paid head costs a week, on top of what it eats as a stocked person.
    /// </summary>
    public const double FoodPerHeadWeek = 1;

    /// <summary>
    /// Food, weapons and armour each head of a new paid squad costs to raise.
    /// </summary>
    public const double RaiseFood = 5, RaiseWeapons = 1, RaiseArmour = 1;

    /// <summary>
    /// A faction raises no paid squad while it ate under this share of its food over the last week.
    /// </summary>
    public const double FedFloor = 0.6;

    /// <summary>
    /// Drink a paid head costs a week, by tier (recruit, veteran, elite).
    /// </summary>
    public static double DrinkPerWeek(Tier tier) => tier switch
    {
        Tier.Veteran => 1,
        Tier.Elite => 2,
        _ => 0,
    };

    /// <summary>
    /// Weapons, and armour, the <paramref name="k"/>-th paid squad of a faction costs a week: k of each.
    /// </summary>
    public static int WeekGear(int k) => k;

    /// <summary>
    /// Weapons, and armour, a faction's <paramref name="paid"/> paid squads cost a week in all: 1 + 2 + ... + paid.
    /// </summary>
    public static int WeekGearAll(int paid) => Enumerable.Range(1, Math.Max(0, paid)).Sum(WeekGear);

    #endregion

    #region State

    /// <summary>
    /// The run whose stock and goods the squads use.
    /// </summary>
    readonly TradeRun _run;

    /// <summary>
    /// Every squad, in the order raised.
    /// </summary>
    readonly List<Squad> _squads = [];

    /// <summary>
    /// The squad each levy belongs to.
    /// </summary>
    readonly Dictionary<long, Squad> _of = [];

    /// <summary>
    /// What each faction needed and ate over the last week, by day.
    /// </summary>
    readonly Dictionary<string, Dictionary<int, (double Need, double Eaten)>> _food = new(StringComparer.Ordinal);

    /// <summary>
    /// The next squad id.
    /// </summary>
    int _nextId = 1;

    /// <summary>
    /// One squad: free or paid, a levy squad or a town's defence squad (<see cref="Role"/>), the node it lives at, its people, and for a
    /// wiped-out free squad the day it comes back.
    /// </summary>
    sealed class Squad
    {
        public required int Id { get; init; }
        public SquadRole? Role { get; init; }
        public required string Faction { get; init; }
        public required bool Free { get; init; }
        public required string Node { get; set; }
        public List<long> People { get; } = [];
        public int? BackOn { get; set; }

        /// <summary>
        /// A defence squad in shoddy gear: it pays no weapons or armour, fights by <see cref="DefenceSquads.GearFactor"/> and isn't counted
        /// among the paid squads whose gear upkeep rises.
        /// </summary>
        public bool Shoddy { get; set; }
    }

    /// <summary>
    /// The squads with people now, for the debug tools.
    /// </summary>
    internal IReadOnlyList<DebugSquad> View() => [.. _squads
        .Where(s => s.People.Count > 0)
        .Select(s => new DebugSquad(s.Faction, s.Node, s.Role?.ToString(), s.Free, s.Shoddy, s.People.Count))];

    /// <summary>
    /// A faction's standing paid squads that pay gear, in the order raised: the k-th pays k weapons and k armour a week.
    /// </summary>
    List<Squad> GearPaid(string faction) => [.. _squads.Where(s => s.Faction == faction && !s.Free && !s.Shoddy && s.People.Count > 0)];

    /// <summary>
    /// Counts for the report since the last snapshot, by faction: paid squads raised, free squads back, weeks unpaid, squads disbanded, paid
    /// defence squads added.
    /// </summary>
    public sealed class Counts
    {
        public int Raised, FreeBack, Missed, Disbanded, Defence;

        /// <summary>
        /// Defence squads raised in shoddy gear, dropped to it for an unpaid gear week, and upgraded to standard gear.
        /// </summary>
        public int ShoddyRaised, Shoddied, Upgraded;

        /// <summary>
        /// Paid squads of free recruits a signature good brought.
        /// </summary>
        public int Recruited;
    }

    /// <summary>
    /// The counts of each faction.
    /// </summary>
    readonly Dictionary<string, Counts> _counts = new(StringComparer.Ordinal);

    /// <summary>
    /// Creates the squads of <paramref name="run"/>.
    /// </summary>
    public LevySquads(TradeRun run) => _run = run;

    #endregion

    #region Day

    /// <summary>
    /// The day's squad work: free squads come back, upkeep is paid each week, and every <see cref="TradeRun.MusterEvery"/> days each faction
    /// raises a paid squad at the town best able to pay for it.
    /// </summary>
    public void Day(int day)
    {
        foreach (string faction in _run.Majors) FreeBack(faction, day);
        if (day % UpkeepEvery == 0)
        {
            foreach (string faction in _run.Majors) PayUpkeep(faction);
        }

        if (day % TradeRun.MusterEvery != 0) return;

        foreach (string faction in _run.Majors) RaisePaid(faction, day);
        foreach (string faction in _run.Majors) RaiseDefence(faction, day);
        foreach (string faction in _run.Majors) Upgrade(faction, day);
    }

    /// <summary>
    /// Records a faction's day of eating.
    /// </summary>
    public void Ate(string faction, int day, double need, double eaten)
    {
        if (!_food.TryGetValue(faction, out var days)) _food[faction] = days = [];
        var (n, e) = days.GetValueOrDefault(day);
        days[day] = (n + need, e + eaten);
        days.Remove(day - UpkeepEvery);
    }

    /// <summary>
    /// Share of its food a faction ate over the last week (all of it with no record).
    /// </summary>
    public double Fed(string faction)
    {
        if (!_food.TryGetValue(faction, out var days)) return 1;

        double need = days.Values.Sum(d => d.Need);
        return need > 0 ? days.Values.Sum(d => d.Eaten) / need : 1;
    }

    /// <summary>
    /// Fills a faction's free squads: on the first day all of them, then each wiped-out one when its day comes. A free squad lives at one of
    /// the faction's towns, towns first and the most people first, one per town in turn.
    /// </summary>
    void FreeBack(string faction, int day)
    {
        var free = _squads.Where(s => s.Faction == faction && s.Free).ToList();
        var homes = Homes(faction);
        if (homes.Count == 0) return;

        for (int i = free.Count; i < FreeSquads; i++)
        {
            var squad = NewSquad(faction, true, homes[i % homes.Count]);
            Fill(squad, day, true);
        }

        foreach (var squad in free.Where(s => s.BackOn is { } on && on <= day))
        {
            if (_run.Owner(squad.Node) != faction) squad.Node = homes[0];
            Fill(squad, day, true);
            Of(faction).FreeBack++;
        }
    }

    /// <summary>
    /// A faction's stock nodes where squads live, best first.
    /// </summary>
    List<string> Homes(string faction) => [.. _run.StockNodes()
        .Where(n => _run.Owner(n) == faction)
        .OrderBy(_run.Preference)
        .ThenByDescending(n => _run.Network.Squads.People(n).Count)
        .ThenBy(n => n, StringComparer.Ordinal)];

    /// <summary>
    /// Pays each of a faction's paid squads its week, oldest first: the k-th gear-paying squad costs k weapons and k armour, and every squad
    /// its heads' food and drink. A defence squad whose node can pay all but the gear drops to shoddy gear; any other squad whose node can't
    /// pay all of it pays nothing and drops a tier, and a squad of recruits disbands.
    /// </summary>
    void PayUpkeep(string faction)
    {
        int k = 0;
        foreach (var squad in _squads.Where(s => s.Faction == faction && !s.Free && s.People.Count > 0).ToList())
        {
            var bill = Upkeep(squad, squad.Shoddy ? 0 : ++k);
            if (Pay(squad.Node, bill)) continue;

            if (squad.Role is not null && !squad.Shoddy && Pay(squad.Node, Upkeep(squad, 0)))
            {
                squad.Shoddy = true;
                foreach (long id in squad.People) _run.Unarmed(id);
                k--;
                Of(faction).Shoddied++;
                continue;
            }

            Of(faction).Missed++;
            Unpaid(squad);
        }
    }

    /// <summary>
    /// Pays a bill from a node's stock when it holds all of it.
    /// </summary>
    bool Pay(string node, List<(string Good, double Amount)> bill)
    {
        if (!CanPay(node, bill)) return false;

        foreach (var (good, amount) in bill) _run.Network.Economy.TakeGoods(node, good, amount);
        return true;
    }

    /// <summary>
    /// A paid squad's week when it is the <paramref name="k"/>-th gear-paying squad of its faction (0: it pays no gear).
    /// </summary>
    List<(string Good, double Amount)> Upkeep(Squad squad, int k)
    {
        var people = Members(squad);
        double drink = _run.Signatures?.NoDrink(squad.Node) == true ? 0 : people.Sum(p => DrinkPerWeek(p.Tier));
        var bill = new List<(string, double)> { (EconomyCatalog.Food, people.Count * FoodPerHeadWeek) };
        if (k > 0)
        {
            bill.Add((EconomyCatalog.Id("weapons"), WeekGear(k)));
            bill.Add((EconomyCatalog.Id("armour"), WeekGear(k) * ArmourShare(squad.Node)));
        }

        if (drink > 0) bill.Add((EconomyCatalog.Id("drink"), drink));
        return bill;
    }

    /// <summary>
    /// Whether a node holds every good of a bill.
    /// </summary>
    bool CanPay(string node, List<(string Good, double Amount)> bill) =>
        bill.All(b => _run.Network.Economy.Amount(node, b.Good) >= b.Amount - 1e-9);

    /// <summary>
    /// An unpaid squad: each member drops a tier; a squad of recruits disbands, and its gear goes back to its node's stock.
    /// </summary>
    void Unpaid(Squad squad)
    {
        var people = Members(squad);
        if (people.All(p => p.Tier == Tier.Recruit))
        {
            Disband(squad);
            return;
        }

        foreach (var p in people.Where(p => p.Tier > Tier.Recruit)) _run.Network.Squads.SetTier(p.Id, p.Tier - 1);
    }

    /// <summary>
    /// Sends a paid squad's people home: they leave the stock, and their weapons and armour go back to the node.
    /// </summary>
    void Disband(Squad squad)
    {
        foreach (long id in squad.People.ToList())
        {
            _run.ReturnGear(id, squad.Node);
            _run.Network.Squads.Kill(id);
            _of.Remove(id);
        }

        squad.People.Clear();
        _squads.Remove(squad);
        Of(squad.Faction).Disbanded++;
    }

    /// <summary>
    /// Raises one paid squad at the faction's town best able to pay for it, while the faction ate at least <see cref="FedFloor"/> of its food
    /// over the last week: the town needs the raise cost above three days of its people's food, plus the first week's weapons and armour.
    /// </summary>
    void RaisePaid(string faction, int day)
    {
        if (Fed(faction) < FedFloor) return;

        int k = GearPaid(faction).Count + 1;
        string? town = Homes(faction)
            .Where(n => CanRaise(n, k))
            .OrderByDescending(n => _run.Network.Economy.Amount(n, EconomyCatalog.Food) - _run.DailyFood(n) * 3)
            .ThenBy(n => n, StringComparer.Ordinal)
            .FirstOrDefault();
        if (town is null) return;

        foreach (var (good, amount) in RaiseCost(town)) _run.Network.Economy.TakeGoods(town, good, amount);
        Fill(NewSquad(faction, false, town), day, false);
        Of(faction).Raised++;
    }

    /// <summary>
    /// The goods one paid squad of <paramref name="heads"/> (a levy squad's by default) costs to raise at a node.
    /// </summary>
    List<(string Good, double Amount)> RaiseCost(string node, int heads = TradeRun.SquadSize) =>
    [
        (EconomyCatalog.Food, RaiseFood * heads),
        (EconomyCatalog.Id("weapons"), RaiseWeapons * heads),
        (EconomyCatalog.Id("armour"), RaiseArmour * heads * ArmourShare(node)),
    ];

    /// <summary>
    /// The share of armour paid squads at a node cost to raise and keep (Hive fabric at work there: half).
    /// </summary>
    double ArmourShare(string node) => _run.Signatures?.ArmourShare(node) ?? 1;

    /// <summary>
    /// Whether a town can raise the faction's <paramref name="k"/>-th paid squad of <paramref name="heads"/>: its raise cost and first week
    /// above three days of the town's food.
    /// </summary>
    bool CanRaise(string node, int k, int heads = TradeRun.SquadSize)
    {
        var eco = _run.Network.Economy;
        double food = eco.Amount(node, EconomyCatalog.Food) - _run.DailyFood(node) * 3;
        return food >= RaiseFood * heads + heads * FoodPerHeadWeek
            && eco.Amount(node, EconomyCatalog.Id("weapons")) >= RaiseWeapons * heads + k
            && eco.Amount(node, EconomyCatalog.Id("armour")) >= (RaiseArmour * heads + k) * ArmourShare(node);
    }

    #endregion

    #region Defence squads

    /// <summary>
    /// Adds one paid defence squad at the faction's town where it pays best, while the faction ate at least <see cref="FedFloor"/> of its food:
    /// at each town the defending role with the most points for its upkeep, worth it when the week's loss to raids it saves
    /// (<see cref="RaidRun.WeekLoss"/>) is more than its week's upkeep as the faction's next paid squad, at the town's prices.
    /// </summary>
    void RaiseDefence(string faction, int day)
    {
        if (_run.Raids is not { } raids || Fed(faction) < FedFloor) return;

        int k = GearPaid(faction).Count + 1;
        var best = Homes(faction)
            .Select(town => (Town: town, Pick: BestDefence(raids, faction, town, k, day)))
            .Where(t => t.Pick.Gain > 0)
            .OrderByDescending(t => t.Pick.Gain)
            .ThenBy(t => t.Town, StringComparer.Ordinal)
            .FirstOrDefault();
        if (best.Town is null) return;

        int heads = SquadRoles.Spec(best.Pick.Role).Heads;
        var cost = RaiseCost(best.Town, heads).Where(c => !best.Pick.Shoddy || c.Good == EconomyCatalog.Food);
        foreach (var (good, amount) in cost) _run.Network.Economy.TakeGoods(best.Town, good, amount);
        var squad = NewSquad(faction, false, best.Town, best.Pick.Role);
        squad.Shoddy = best.Pick.Shoddy;
        Fill(squad, day, false);
        Of(faction).Defence++;
        if (best.Pick.Shoddy) Of(faction).ShoddyRaised++;
    }

    /// <summary>
    /// The defence squad a town would add and what it gains a week (the raid loss it saves less its upkeep): of the defending roles in
    /// standard gear (when the town can pay the gear) or shoddy gear (food only), each by <see cref="DefenceSquads.GearFactor"/>, the one that
    /// gains most.
    /// </summary>
    (SquadRole Role, bool Shoddy, double Gain) BestDefence(RaidRun raids, string faction, string town, int k, int day)
    {
        double defence = _run.Defenders.Points(town);
        double now = raids.WeekLoss(town, day, defence);
        if (now <= 0) return (SquadRole.CityGuard, false, 0);

        return DefenceSquads.Roles
            .SelectMany(r => new[] { (Role: r, Shoddy: false), (Role: r, Shoddy: true) })
            .Where(o => o.Shoddy ? CanRaiseShoddy(town, SquadRoles.Spec(o.Role).Heads) : CanRaise(town, k, SquadRoles.Spec(o.Role).Heads))
            .Select(o => (o.Role, o.Shoddy, Gain: now - raids.WeekLoss(town, day, defence + DefencePoints(faction, o.Role, o.Shoddy))
                - WeekCost(town, o.Role, o.Shoddy ? 0 : k)))
            .OrderByDescending(o => o.Gain)
            .ThenBy(o => o.Shoddy)
            .DefaultIfEmpty((SquadRole.CityGuard, false, 0))
            .First();
    }

    /// <summary>
    /// A new defence squad's points: its role's recruits, times the factor for its gear (<see cref="DefenceSquads.GearFactor"/>).
    /// </summary>
    double DefencePoints(string faction, SquadRole role, bool shoddy) => Points(faction, role) * DefenceSquads.GearFactor(role, shoddy);

    /// <summary>
    /// Whether a town can raise a defence squad of <paramref name="heads"/> in shoddy gear: its food and first week above three days of food.
    /// </summary>
    bool CanRaiseShoddy(string node, int heads) =>
        _run.Network.Economy.Amount(node, EconomyCatalog.Food) - _run.DailyFood(node) * 3 >= RaiseFood * heads + heads * FoodPerHeadWeek;

    /// <summary>
    /// Upgrades a faction's shoddy defence squads to standard gear, oldest first, while a squad's town can pay its heads' gear and its first week
    /// as the next gear-paying squad, and the raid loss the better gear saves is worth more than the gear's upkeep.
    /// </summary>
    void Upgrade(string faction, int day)
    {
        if (_run.Raids is not { } raids || Fed(faction) < FedFloor) return;

        foreach (var squad in _squads.Where(s => s.Faction == faction && s.Shoddy && s.People.Count > 0).ToList())
        {
            int k = GearPaid(faction).Count + 1;
            var role = squad.Role!.Value;
            int heads = squad.People.Count;
            if (!CanRaise(squad.Node, k, heads)) continue;

            double defence = _run.Defenders.Points(squad.Node);
            double more = DefencePoints(faction, role, false) - DefencePoints(faction, role, true);
            double saved = raids.WeekLoss(squad.Node, day, defence) - raids.WeekLoss(squad.Node, day, defence + more);
            if (saved <= WeekCost(squad.Node, role, k) - WeekCost(squad.Node, role, 0)) continue;

            foreach (var (good, amount) in RaiseCost(squad.Node, heads).Where(c => c.Good != EconomyCatalog.Food))
                _run.Network.Economy.TakeGoods(squad.Node, good, amount);
            squad.Shoddy = false;
            foreach (long id in squad.People) _run.Armed(id);
            Of(faction).Upgraded++;
        }
    }

    /// <summary>
    /// Whether a person stands in a shoddy defence squad.
    /// </summary>
    internal bool IsShoddy(long id) => _of.TryGetValue(id, out var squad) && squad.Shoddy;

    /// <summary>
    /// A new squad of a faction's defending role's points (recruits).
    /// </summary>
    double Points(string faction, SquadRole role) =>
        (_run.Network.Squads.Catalog.Find(SquadRoles.TypeId(faction, role))?.Worth(Tier.Recruit) ?? 0) * SquadRoles.Spec(role).Heads;

    /// <summary>
    /// A week's upkeep of a role's squad as the faction's <paramref name="k"/>-th paid squad, at a town's prices: k weapons, k armour and its
    /// heads' food (recruits drink nothing).
    /// </summary>
    double WeekCost(string town, SquadRole role, int k) =>
        WeekGear(k) * (_run.Price(town, EconomyCatalog.Id("weapons")) + _run.Price(town, EconomyCatalog.Id("armour")) * ArmourShare(town))
        + SquadRoles.Spec(role).Heads * FoodPerHeadWeek * _run.Price(town, EconomyCatalog.Food);

    /// <summary>
    /// Whether a person belongs to one of the squads here (a levy or a paid defence squad).
    /// </summary>
    internal bool Owns(long id) => _of.ContainsKey(id);

    /// <summary>
    /// A new, empty squad.
    /// </summary>
    Squad NewSquad(string faction, bool free, string node, SquadRole? role = null)
    {
        var squad = new Squad { Id = _nextId++, Faction = faction, Free = free, Node = node, Role = role };
        _squads.Add(squad);
        return squad;
    }

    /// <summary>
    /// Stocks a squad's recruits at its node, armed and armoured: levies, or its defending role's heads.
    /// </summary>
    void Fill(Squad squad, int day, bool free)
    {
        long first = _run.Network.Squads.NextId;
        if (squad.Role is { } role)
            _run.Network.Squads.Add(squad.Node, SquadRoles.TypeId(squad.Faction, role), SquadRoles.Spec(role).Heads, Tier.Recruit, squad.Faction);
        else
            _run.Network.Squads.Add(squad.Node, TradeRun.Levy, TradeRun.SquadSize, Tier.Recruit, squad.Faction);
        for (long id = first; id < _run.Network.Squads.NextId; id++)
        {
            squad.People.Add(id);
            _of[id] = squad;
            if (squad.Shoddy) _run.Unarmed(id);
            else _run.Armed(id);
        }

        squad.BackOn = null;
        _run.Mustered(squad.Faction, day, free);
    }

    #endregion

    #region Bands and losses

    /// <summary>
    /// The squad a town sends on a war band: one of the squads living there with every member ready there, the highest mean tier first;
    /// null when none.
    /// </summary>
    internal List<StockedPerson>? BandAt(string town)
    {
        var best = _squads
            .Where(s => s.Node == town && s.Role is null && s.People.Count == TradeRun.SquadSize)
            .Select(s => (Squad: s, People: Members(s)))
            .Where(s => s.People.Count == TradeRun.SquadSize && s.People.All(p => p.State == PersonState.Ready && p.NodeId == s.Squad.Node))
            .OrderByDescending(s => s.People.Average(p => (int)p.Tier))
            .ThenBy(s => s.Squad.Id)
            .FirstOrDefault();
        return best.Squad is null ? null : best.People;
    }

    /// <summary>
    /// A levy died: it leaves its squad. A free squad left empty comes back <see cref="FreeBackDays"/> days later; an empty paid squad is gone.
    /// </summary>
    public void Lost(long id, int day)
    {
        if (!_of.Remove(id, out var squad)) return;

        squad.People.Remove(id);
        if (squad.People.Count > 0) return;

        if (squad.Free) squad.BackOn = day + FreeBackDays;
        else _squads.Remove(squad);
    }

    /// <summary>
    /// A squad's living members.
    /// </summary>
    List<StockedPerson> Members(Squad squad) => [.. squad.People.Select(_run.Network.Squads.Find).OfType<StockedPerson>()];

    #endregion

    #region Signature goods

    /// <summary>
    /// Free recruits join a faction at a node (zealots, hashish and sake): they fill the gaps of its levy squads living there first, a wiped-out
    /// free squad included; the rest stand up as a new paid squad. They bring no gear.
    /// </summary>
    internal void AddRecruits(string faction, string node, int heads, int day)
    {
        var gaps = _squads
            .Where(s => s.Faction == faction && s.Node == node && s.Role is null && s.People.Count < TradeRun.SquadSize)
            .OrderBy(s => s.Free ? 0 : 1)
            .ThenBy(s => s.Id)
            .ToList();
        foreach (var squad in gaps)
        {
            if (heads <= 0) return;

            int join = Math.Min(heads, TradeRun.SquadSize - squad.People.Count);
            Join(squad, join);
            squad.BackOn = null;
            heads -= join;
        }

        if (heads <= 0) return;

        var paid = NewSquad(faction, false, node);
        Join(paid, heads);
        _run.Mustered(faction, day, false);
        Of(faction).Recruited++;
    }

    /// <summary>
    /// Stocks <paramref name="heads"/> recruits with no gear in a squad.
    /// </summary>
    void Join(Squad squad, int heads)
    {
        long first = _run.Network.Squads.NextId;
        _run.Network.Squads.Add(squad.Node, TradeRun.Levy, heads, Tier.Recruit, squad.Faction);
        for (long id = first; id < _run.Network.Squads.NextId; id++)
        {
            squad.People.Add(id);
            _of[id] = squad;
            _run.Unarmed(id);
        }
    }

    /// <summary>
    /// The armour a node's paid squads owe over <paramref name="days"/> days, and what its next paid squad would cost to raise.
    /// </summary>
    internal double ArmourDue(string node, double days)
    {
        if (_run.Owner(node) is not { } faction) return 0;

        var paid = GearPaid(faction);
        double week = Enumerable.Range(1, paid.Count).Where(k => paid[k - 1].Node == node).Sum(k => (double)WeekGear(k));
        return week * days / UpkeepEvery + RaiseArmour * TradeRun.SquadSize;
    }

    /// <summary>
    /// The drink a node's paid squads owe over <paramref name="days"/> days.
    /// </summary>
    internal double DrinkDue(string node, double days) => _squads
        .Where(s => s.Node == node && !s.Free && s.People.Count > 0)
        .SelectMany(Members)
        .Sum(p => DrinkPerWeek(p.Tier)) * days / UpkeepEvery;

    #endregion

    #region Wants and report

    /// <summary>
    /// What a node wants for its squads: next week's upkeep for the paid squads there (tier 5) and the cost of the faction's next paid squad at
    /// its best town (tier 6).
    /// </summary>
    public void Wants(string node, string faction, List<(string Good, double Amount, double Tier)> parts)
    {
        var paid = GearPaid(faction);
        for (int k = 1; k <= paid.Count; k++)
        {
            if (paid[k - 1].Node != node) continue;

            foreach (var (good, amount) in Upkeep(paid[k - 1], k)) parts.Add((good, amount, 5));
        }

        foreach (var squad in _squads.Where(s => s.Faction == faction && s.Shoddy && s.Node == node && s.People.Count > 0))
        {
            foreach (var (good, amount) in Upkeep(squad, 0)) parts.Add((good, amount, 5));
        }

        if (Homes(faction).FirstOrDefault() != node) return;

        foreach (var (good, amount) in RaiseCost(node)) parts.Add((good, amount + (good == EconomyCatalog.Food ? 0 : paid.Count + 1), 6));
    }

    /// <summary>
    /// A faction's squads now: free (standing), paid.
    /// </summary>
    public (int Free, int Paid) Standing(string faction) => (
        _squads.Count(s => s.Faction == faction && s.Free && s.People.Count > 0),
        _squads.Count(s => s.Faction == faction && !s.Free && s.People.Count > 0));

    /// <summary>
    /// A faction's paid defence squads now.
    /// </summary>
    public int DefenceOf(string faction) => _squads.Count(s => s.Faction == faction && s.Role is not null && s.People.Count > 0);

    /// <summary>
    /// A faction's paid defence squads in shoddy gear now.
    /// </summary>
    public int ShoddyOf(string faction) => _squads.Count(s => s.Faction == faction && s.Shoddy && s.People.Count > 0);

    /// <summary>
    /// A faction's counts since the last snapshot.
    /// </summary>
    public Counts Of(string faction)
    {
        if (!_counts.TryGetValue(faction, out var c)) _counts[faction] = c = new Counts();
        return c;
    }

    /// <summary>
    /// Starts the next snapshot's counts.
    /// </summary>
    public void Reset() => _counts.Clear();

    #endregion
}
