using System.Globalization;
using System.Text;
using Logistics.Core;
using Logistics.Edges;
using Meitou.Data.Gameplay;
using Meitou.Simulation;

namespace Logistics.Runner;

/// <summary>
/// The <c>economy --trade</c> run (docs/balance-runner.md "Economy with trade, building and squads"): the real map's economy under a stand-in for
/// War Orchestration and Dustlife. Each day goods ship along the game's roads to the facilities, people and musters that need them, each faction
/// builds the facilities its chain lacks, and each producing faction raises basic squads that arm with what it can afford and drill up over time.
/// No raids and no captures. Every number here is a draft assumption for the comparison, not Logistics Core's rule.
/// </summary>
public sealed class TradeRun
{
    #region Assumptions

    /// <summary>
    /// Road length a caravan covers in a day (world units); the median road edge is about 62,000.
    /// </summary>
    public const double UnitsPerDay = 100_000;

    /// <summary>
    /// Share a neutral carrier keeps when it carries between hostile factions.
    /// </summary>
    public const double CarrierCut = 0.3;

    /// <summary>
    /// Share the Deadcat smugglers keep for carrying between the Cannibals and anyone else: a premium over the neutral carriers.
    /// </summary>
    public const double SmugglerCut = 0.4;

    /// <summary>
    /// Most units of one good one source sends one destination in a day.
    /// </summary>
    public const double CaravanLoad = 100;

    /// <summary>
    /// Days of a facility's cap its inputs are stocked for.
    /// </summary>
    public const double InputDays = 3;

    /// <summary>
    /// Food a fed person eats a day.
    /// </summary>
    public const double FoodPerHead = 0.1;

    /// <summary>
    /// People every major feeds at the start, whatever its towns' resident tables hold (Matthew, 2026-12-05: balance over headcount, and mods
    /// change town sizes). Each node feeds its share of its faction's starting residents; residents who die take their share with them.
    /// </summary>
    public const double PeoplePerMajor = 600;

    /// <summary>
    /// Days of food a node keeps for its people.
    /// </summary>
    public const double FoodDays = 7;

    /// <summary>
    /// Days between two squads a faction musters.
    /// </summary>
    public const int MusterEvery = 3;

    /// <summary>
    /// People in a mustered squad.
    /// </summary>
    public const int SquadSize = 5;

    /// <summary>
    /// Food a squad costs to raise (5 a head, as a replacement worker).
    /// </summary>
    public const double SquadFood = 25;

    /// <summary>
    /// Daily chance a drilling recruit becomes a veteran, and a veteran an elite (plan "fixes" rates).
    /// </summary>
    public const double DrillVeteran = 0.01, DrillElite = 0.005;

    /// <summary>
    /// Drink that buys a recruit up to veteran at the muster (plan "Prices in cats": a veteran is a recruit plus 2 drink).
    /// </summary>
    public const double VeteranDrink = 2;

    /// <summary>
    /// The facility kinds each producing faction wants one of, in the order it builds them.
    /// </summary>
    static readonly string[] Chain = ["kitchen", "refinery", "mill", "loom", "brewery", "smithy", "armoury", "clinic"];

    /// <summary>
    /// Pairs of hostile majors by name (the plan's stress tests). The Cannibals are hostile to everyone: their trade with others goes through
    /// Deadcat's smugglers, by way of a Deadcat town, who keep <see cref="SmugglerCut"/>.
    /// </summary>
    static readonly HashSet<(string, string)> HostileNames =
    [
        ("The Holy Nation", "United Cities"), ("The Holy Nation", "Shek Kingdom"),
    ];

    #endregion

    #region Setup

    /// <summary>
    /// The network run.
    /// </summary>
    readonly LogisticsNetwork _network;

    /// <summary>
    /// Faction names by id.
    /// </summary>
    readonly Func<string, string> _name;

    /// <summary>
    /// The producing factions (holding a deposit at the start), by id.
    /// </summary>
    readonly List<string> _majors;

    /// <summary>
    /// Road distance in days between nodes of the majors.
    /// </summary>
    readonly Dictionary<(string, string), int> _days = [];

    /// <summary>
    /// The Deadcat towns smuggled goods pass through.
    /// </summary>
    readonly List<string> _hubs;

    /// <summary>
    /// The squad type musters raise.
    /// </summary>
    public const string Levy = "runner:levy";

    /// <summary>
    /// The registration that defines the levy: a basic five, a recruit's 270 points a head.
    /// </summary>
    public static SquadRules Rules()
    {
        var rules = new SquadRules();
        rules.Define("runner", Levy, "Levy", null, null, SquadSize, 270, Tier.Recruit);
        return rules;
    }

    /// <summary>
    /// How much more the majors' food deposits yield than Logistics Core's (1 = as seeded).
    /// </summary>
    public double FarmFactor { get; }

    /// <summary>
    /// A run of <paramref name="map"/> (loaded with <see cref="Rules"/>). <paramref name="calibrate"/> raises the majors' farm yields until their
    /// food covers 1.1 times what their stocked people eat (as the plan's stress tests did); otherwise the draft yields stand.
    /// </summary>
    public TradeRun(StockReport.RealMap map, bool calibrate, bool stores) : this(map, calibrate, stores, false, null, RepeatHit.Wreck)
    {
    }

    /// <summary>
    /// A run as above with raids and shocks when <paramref name="raids"/> (<see cref="RaidRun"/>), and <paramref name="player"/> pressing on one
    /// faction; <paramref name="repeats"/> says what a node's repeat loss does.
    /// </summary>
    public TradeRun(StockReport.RealMap map, bool calibrate, bool stores, bool raids, PlayerPlan? player, RepeatHit repeats)
    {
        _network = map.Network;
        _name = id => map.Db.Find(id)?.Name is { Length: > 0 } n ? n : id;

        _majors = [.. _network.Nodes()
            .Where(n => n.Owner is not null && _network.Economy.Deposits(n.Id).Count > 0)
            .Select(n => n.Owner!)
            .Distinct()
            .OrderBy(f => f, StringComparer.Ordinal)];
        _hubs = [.. _network.Nodes().Where(n => n.Kind == NodeKind.Ownable && n.Owner is { } o && _name(o) == "Deadcat").Select(n => n.Id)];
        Distances(VanillaEdges.Build(map.Data), raids ? [.. RaidRun.RaiderNodes(this)] : []);
        foreach (string f in _majors)
            _scale[f] = PeoplePerMajor / Math.Max(1, MajorNodes().Where(n => Owner(n) == f).Sum(n => _network.Squads.People(n).Count));
        FarmFactor = calibrate ? Math.Max(1, 1.1 * FoodNeed() / FoodFromFarms()) : 1;
        Stores = stores;
        if (stores) Stock();
        if (raids || player is not null) _raids = new RaidRun(this, player, repeats);
    }

    /// <summary>
    /// Fed people per stocked resident, by faction, fixed at the start (<see cref="PeoplePerMajor"/>).
    /// </summary>
    readonly Dictionary<string, double> _scale = new(StringComparer.Ordinal);

    /// <summary>
    /// The people a node feeds: its residents scaled to its faction's <see cref="PeoplePerMajor"/>, plus its levies one each.
    /// </summary>
    double Heads(string node)
    {
        var people = _network.Squads.People(node);
        int levies = people.Count(p => p.SquadType == Levy);
        double scale = Owner(node) is { } o ? _scale.GetValueOrDefault(o, 1) : 1;
        return (people.Count - levies) * scale + levies;
    }

    /// <summary>
    /// The raids and shocks, when the run has them.
    /// </summary>
    readonly RaidRun? _raids;

    /// <summary>
    /// Whether the run starts with stores: two weeks of food at every major's node, and at each major's muster the building materials and steel
    /// for every chain link it lacks.
    /// </summary>
    public bool Stores { get; }

    /// <summary>
    /// Days of food a node starts with when the run has stores.
    /// </summary>
    public const double StoreDays = 14;

    /// <summary>
    /// Puts the starting stores in: two weeks of food, and building goods for the missing chain links and the kitchens the faction's farms can
    /// feed but it lacks.
    /// </summary>
    void Stock()
    {
        _madeGoods = MadeGoods();
        _homeGoods = _majors.ToDictionary(f => f, f => MadeGoods(FactionNodes(f)), StringComparer.Ordinal);
        foreach (string n in MajorNodes())
        {
            double food = Heads(n) * FoodPerHead * StoreDays;
            if (food > 0) _network.Economy.AddGoods(n, EconomyCatalog.Food, food);
        }

        foreach (string faction in _majors)
        {
            int missing = Missing(faction).Count() + KitchensWanted(faction);
            if (missing == 0 || MusterNode(faction) is not { } muster) continue;

            _network.Economy.AddGoods(muster, EconomyCatalog.Bmat, missing * EconomyCatalog.Build.Bmat);
            _network.Economy.AddGoods(muster, EconomyCatalog.Steel, missing * EconomyCatalog.Build.Steel);
        }
    }

    /// <summary>
    /// Food the majors' stocked people eat a day, plus a squad's food every muster.
    /// </summary>
    double FoodNeed() =>
        MajorNodes().Sum(Heads) * FoodPerHead + _majors.Count * SquadFood / MusterEvery;

    /// <summary>
    /// Food the majors' farm deposits make a day through kitchens at the draft yield.
    /// </summary>
    double FoodFromFarms()
    {
        var kitchen = _network.Economy.Catalog.Facility(EconomyCatalog.Id("kitchen"))!.Inputs[0].Options;
        return MajorNodes()
            .SelectMany(n => _network.Economy.Deposits(n))
            .Sum(d => kitchen.FirstOrDefault(o => o.Good == d.Good) is { } o ? d.PerDay / o.PerOutput : 0);
    }

    /// <summary>
    /// Adds the calibrated part of the majors' farm yields above the draft.
    /// </summary>
    void Grow()
    {
        if (FarmFactor <= 1) return;

        foreach (string n in MajorNodes())
        {
            if (_network.IsPenalized(n)) continue;

            foreach (var d in _network.Economy.Deposits(n).Where(d => d.PerDay == EconomyCatalog.FoodYield))
                _network.Economy.AddGoods(n, d.Good, d.PerDay * (FarmFactor - 1));
        }
    }

    /// <summary>
    /// Shortest road distances between the majors' nodes, in whole days (at least 1).
    /// </summary>
    void Distances(IReadOnlyList<VanillaEdge> edges, IReadOnlyList<string> extra)
    {
        var adjacent = new Dictionary<string, List<(string To, double Cost)>>(StringComparer.Ordinal);
        foreach (var e in edges)
        {
            Link(adjacent, e.From, e.To, e.Cost);
            Link(adjacent, e.To, e.From, e.Cost);
        }

        var nodes = MajorNodes().Concat(_hubs).Concat(extra).Distinct().ToList();
        foreach (string from in nodes)
        {
            var cost = Dijkstra(adjacent, from);
            foreach (string to in nodes)
                _days[(from, to)] = cost.TryGetValue(to, out double c) ? Math.Max(1, (int)Math.Ceiling(c / UnitsPerDay)) : 30;
        }
    }

    /// <summary>
    /// Adds a one-way link.
    /// </summary>
    static void Link(Dictionary<string, List<(string, double)>> adjacent, string from, string to, double cost)
    {
        if (!adjacent.TryGetValue(from, out var list)) adjacent[from] = list = [];
        list.Add((to, cost));
    }

    /// <summary>
    /// Road cost from <paramref name="from"/> to every node it reaches.
    /// </summary>
    static Dictionary<string, double> Dijkstra(Dictionary<string, List<(string To, double Cost)>> adjacent, string from)
    {
        var cost = new Dictionary<string, double>(StringComparer.Ordinal) { [from] = 0 };
        var queue = new PriorityQueue<string, double>();
        queue.Enqueue(from, 0);
        while (queue.TryDequeue(out string? node, out double at))
        {
            if (at > cost[node] || !adjacent.TryGetValue(node, out var links)) continue;

            foreach (var (to, c) in links)
            {
                if (cost.TryGetValue(to, out double known) && known <= at + c) continue;

                cost[to] = at + c;
                queue.Enqueue(to, at + c);
            }
        }

        return cost;
    }

    /// <summary>
    /// The ownable nodes the majors hold, by id.
    /// </summary>
    internal IEnumerable<string> MajorNodes() => _network.Nodes()
        .Where(n => n.Kind == NodeKind.Ownable && n.Owner is { } o && _majors.Contains(o))
        .Select(n => n.Id);

    /// <summary>
    /// The holder of a node.
    /// </summary>
    internal string? Owner(string nodeId) => _network.Node(nodeId)?.Owner;

    /// <summary>
    /// How two factions trade: 0 the same, 1 friendly, 2 hostile through a neutral carrier, 3 the Cannibals with anyone else through Deadcat's
    /// smugglers, -1 not at all (the Cannibals when no Deadcat town stands).
    /// </summary>
    int Relation(string a, string b)
    {
        if (a == b) return 0;

        string na = _name(a), nb = _name(b);
        if (na == "Cannibals" || nb == "Cannibals") return _hubs.Count > 0 ? 3 : -1;
        return HostileNames.Contains((na, nb)) || HostileNames.Contains((nb, na)) ? 2 : 1;
    }

    /// <summary>
    /// Days a shipment takes: the road between the nodes, or for smugglers the road by way of the nearest Deadcat town.
    /// </summary>
    int TravelDays(string from, string to, int relation) =>
        relation == 3 ? _hubs.Min(h => _days[(from, h)] + _days[(h, to)]) : _days[(from, to)];

    #endregion

    #region Run

    /// <summary>
    /// Goods on the road: the day they arrive, where, what and how much.
    /// </summary>
    readonly List<(int Day, string Node, string Good, double Amount)> _transit = [];

    /// <summary>
    /// The facility each faction is gathering goods to build, by faction.
    /// </summary>
    readonly Dictionary<string, (string Node, string Type, long? Convert)> _planned = new(StringComparer.Ordinal);

    /// <summary>
    /// The goods some major's deposit or facility makes, as of the day's start.
    /// </summary>
    HashSet<string> _madeGoods = new(StringComparer.Ordinal);

    /// <summary>
    /// The goods each major's own deposits and facilities make, as of the day's start.
    /// </summary>
    Dictionary<string, HashSet<string>> _homeGoods = new(StringComparer.Ordinal);

    /// <summary>
    /// Each major's muster node, as of the day's start.
    /// </summary>
    Dictionary<string, string?> _muster = new(StringComparer.Ordinal);

    /// <summary>
    /// Each levy's gear: a weapon, armour.
    /// </summary>
    readonly Dictionary<long, (bool Weapon, bool Armour)> _gear = [];

    /// <summary>
    /// What each faction did since the last snapshot.
    /// </summary>
    readonly Dictionary<string, Tally> _tally = new(StringComparer.Ordinal);

    /// <summary>
    /// One faction's counts over a stretch of days.
    /// </summary>
    sealed class Tally
    {
        /// <summary>
        /// Food its people needed and ate.
        /// </summary>
        public double FoodNeeded, FoodEaten;

        /// <summary>
        /// Units it received from its own nodes, friendly factions, carriers and smugglers (after their cut).
        /// </summary>
        public double Own, Friendly, Carried, Smuggled;

        /// <summary>
        /// Facilities it started, squads it raised, veterans it bought with drink.
        /// </summary>
        public int Built, Squads, Bought, Rebuilt;

        /// <summary>
        /// Units made, by good.
        /// </summary>
        public Dictionary<string, double> Made { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>
    /// The tally of a faction.
    /// </summary>
    Tally TallyOf(string faction)
    {
        if (!_tally.TryGetValue(faction, out var t)) _tally[faction] = t = new Tally();
        return t;
    }

    /// <summary>
    /// Runs to <paramref name="days"/> days, writing a snapshot at each of <paramref name="snapshots"/>; returns the report.
    /// </summary>
    public string Run(int days, IReadOnlyList<int> snapshots)
    {
        var text = new StringBuilder();
        text.AppendLine("# Economy with trade, building and squads").AppendLine();
        string opening = Stores ? ", starting stores (two weeks of food, building goods for the missing links and wanted kitchens)" : ", empty stores";
        string yields = FarmFactor > 1 ? $"farm yields x {FarmFactor.ToString("0.0", CultureInfo.InvariantCulture)} (calibrated to the stocked people)"
            : $"food deposits at {EconomyCatalog.FoodYield} a day times each major's food factor";
        text.AppendLine($"The base game's economy ([economy.md](economy.md)) with {yields}{opening} for {days} days under the runner's trade policy "
            + "([balance-runner.md](balance-runner.md)): goods ship along the roads, factions build what their chain lacks, and producing factions "
            + "raise basic squads that arm with what they can afford and drill up. "
            + (_raids is null ? "No raids or captures. " : "With raids and shocks ([balance-runner.md](balance-runner.md), \"Raids and shocks\"). ")
            + $"Written by `dotnet run --project LogisticsRunner -- economy --trade{(FarmFactor > 1 ? " --calibrate" : "")}{(Stores ? " --stores" : "")} "
            + $"--days {days} --out <file>`.").AppendLine();

        long start = _network.Hour;
        int from = 1;
        for (int day = 1; day <= days; day++)
        {
            _network.AdvanceTo(start + day * 24L);
            _network.TakeEvents();
            Day(day);
            if (!snapshots.Contains(day)) continue;

            Snapshot(text, from, day);
            from = day + 1;
        }

        _raids?.Report(text, days);
        return text.ToString();
    }

    /// <summary>
    /// The day being run.
    /// </summary>
    int _today;

    /// <summary>
    /// One day of the policy.
    /// </summary>
    void Day(int day)
    {
        _madeGoods = MadeGoods();
        _homeGoods = _majors.ToDictionary(f => f, f => MadeGoods(FactionNodes(f)), StringComparer.Ordinal);
        _muster = _majors.ToDictionary(f => f, MusterNode, StringComparer.Ordinal);
        _today = day;
        CountMade();
        _raids?.Shocks(day);
        Grow();
        Arrive(day);
        Build();
        Eat();
        Muster(day);
        Equip();
        Train(day);
        _raids?.Raids(day);
        Ship(day);
        _raids?.Judge(day);
    }

    /// <summary>
    /// Adds the day's output to the tallies.
    /// </summary>
    void CountMade()
    {
        foreach (var f in _network.Economy.All)
        {
            if (f.MadeToday <= 0 || Owner(f.Node) is not { } owner || !_majors.Contains(owner)) continue;

            string good = _network.Economy.Catalog.Facility(f.Type)!.Output;
            var made = TallyOf(owner).Made;
            made[good] = made.GetValueOrDefault(good) + f.MadeToday;
        }
    }

    /// <summary>
    /// Goods due today reach their node.
    /// </summary>
    void Arrive(int day)
    {
        foreach (var t in _transit.Where(t => t.Day <= day)) _network.Economy.AddGoods(t.Node, t.Good, t.Amount);
        _transit.RemoveAll(t => t.Day <= day);
    }

    #endregion

    #region Building

    /// <summary>
    /// Each major starts the facility it is gathering for once the goods are there, or picks the next its chain lacks.
    /// </summary>
    void Build()
    {
        foreach (string faction in _majors)
        {
            Rebuild(faction);
            if (_planned.TryGetValue(faction, out var stalled) && stalled.Type != Kitchen && WantsKitchen(faction)) _planned.Remove(faction);
            if (_planned.TryGetValue(faction, out var plan))
            {
                var result = plan.Convert is { } id
                    ? _network.Economy.ConvertFacility(id, plan.Type)
                    : _network.Economy.QueueFacility(plan.Node, plan.Type);
                if (result == EconomyResult.NotEnoughGoods) continue;
                if (result == EconomyResult.Done) TallyOf(faction).Built++;

                _planned.Remove(faction);
            }

            Plan(faction);
        }
    }

    /// <summary>
    /// Rebuilds the faction's wrecked facilities whose nodes hold the goods, kitchens first.
    /// </summary>
    void Rebuild(string faction)
    {
        var wrecked = FactionNodes(faction)
            .SelectMany(n => _network.Economy.Facilities(n))
            .Where(f => f.State == FacilityState.Wrecked)
            .OrderBy(f => f.Type == EconomyCatalog.Id("kitchen") ? 0 : 1)
            .ThenBy(f => f.Id);
        foreach (var f in wrecked)
        {
            if (_network.Economy.RebuildFacility(f.Id) == EconomyResult.Done) TallyOf(faction).Rebuilt++;
        }
    }

    /// <summary>
    /// Picks the first chain link <paramref name="faction"/> has no facility for and its trade can feed: built new at its first node that takes
    /// it, else converted from a facility it has two or more of.
    /// </summary>
    void Plan(string faction)
    {
        if (WantsKitchen(faction) && (PlanNew(faction, Kitchen) || PlanIdleToKitchen(faction))) return;

        foreach (string type in Missing(faction))
        {
            if (PlanNew(faction, type) || PlanConversion(faction, type)) return;
        }
    }

    /// <summary>
    /// Whether a faction's kitchens can't feed its people and squads while its food deposits, less what its breweries brew, would feed one more.
    /// </summary>
    bool WantsKitchen(string faction) => KitchensWanted(faction) > 0;

    /// <summary>
    /// The kitchens a faction lacks to feed its people and squads, as many as its food deposits, less what its breweries brew, can supply.
    /// </summary>
    int KitchensWanted(string faction)
    {
        var nodes = FactionNodes(faction);
        var facilities = nodes.SelectMany(n => _network.Economy.Facilities(n)).Where(f => f.State != FacilityState.Wrecked).ToList();
        double kitchens = facilities.Count(f => (f.ConvertingTo ?? f.Type) == Kitchen) * EconomyCatalog.KitchenCap;
        double brewing = facilities.Count(f => (f.ConvertingTo ?? f.Type) == EconomyCatalog.Id("brewery")) * BreweryFood;
        double need = nodes.Sum(Heads) * FoodPerHead + SquadFood / MusterEvery;
        double raw = nodes.SelectMany(n => _network.Economy.Deposits(n)).Sum(d => d.PerDay / FoodPer(d.Good));
        double shortBy = Math.Ceiling((need - kitchens) / EconomyCatalog.KitchenCap);
        double room = Math.Floor((raw - brewing - kitchens) / EconomyCatalog.KitchenCap);
        return (int)Math.Max(0, Math.Min(shortBy, room));
    }

    /// <summary>
    /// The food a brewery's grain would have made: 8 drink a day at 2 grain each, 2 grain a food.
    /// </summary>
    const double BreweryFood = 8;

    /// <summary>
    /// Units of a raw good a kitchen takes per food (infinite for a good that makes no food).
    /// </summary>
    static double FoodPer(string good) => good switch
    {
        "vanilla:grain" => 2,
        "vanilla:produce" => 2.5,
        "vanilla:meat" => 1,
        _ => double.PositiveInfinity,
    };

    /// <summary>
    /// Starts or plans a new <paramref name="type"/> at the faction's first node that takes it (the muster first).
    /// </summary>
    bool PlanNew(string faction, string type)
    {
        string? muster = _muster.GetValueOrDefault(faction);
        foreach (string node in FactionNodes(faction).OrderBy(n => n == muster ? -1 : Preference(n)).ThenBy(n => n, StringComparer.Ordinal))
        {
            var result = _network.Economy.QueueFacility(node, type);
            if (result == EconomyResult.Done) TallyOf(faction).Built++;
            if (result == EconomyResult.NotEnoughGoods) _planned[faction] = (node, type, null);
            if (result is EconomyResult.Done or EconomyResult.NotEnoughGoods) return true;
        }

        return false;
    }

    /// <summary>
    /// The kitchen's facility type.
    /// </summary>
    static readonly string Kitchen = EconomyCatalog.Id("kitchen");

    /// <summary>
    /// Starts or plans converting one of the faction's idle facilities (working, nothing made today) into a kitchen, for a faction short of food
    /// with no free slot.
    /// </summary>
    bool PlanIdleToKitchen(string faction)
    {
        var idle = FactionNodes(faction)
            .SelectMany(n => _network.Economy.Facilities(n))
            .Where(f => f.State == FacilityState.Working && f.MadeToday <= 0 && f.Type != Kitchen)
            .OrderBy(f => f.Id);
        foreach (var f in idle)
        {
            var result = _network.Economy.ConvertFacility(f.Id, Kitchen);
            if (result == EconomyResult.Done) TallyOf(faction).Built++;
            if (result == EconomyResult.NotEnoughGoods) _planned[faction] = (f.NodeId, Kitchen, f.Id);
            if (result is EconomyResult.Done or EconomyResult.NotEnoughGoods) return true;
        }

        return false;
    }

    /// <summary>
    /// Starts or plans converting one of the faction's facilities of a kind it has two or more of into <paramref name="type"/>; kitchens are never
    /// converted, since food is what every faction runs short of first.
    /// </summary>
    bool PlanConversion(string faction, string type)
    {
        var facilities = FactionNodes(faction).SelectMany(n => _network.Economy.Facilities(n)).Where(f => f.State == FacilityState.Working).ToList();
        var spare = facilities
            .Where(f => f.Type != EconomyCatalog.Id("kitchen"))
            .GroupBy(f => f.Type)
            .Where(g => g.Count() >= 2)
            .SelectMany(g => g.OrderByDescending(f => f.Id));
        foreach (var f in spare)
        {
            var result = _network.Economy.ConvertFacility(f.Id, type);
            if (result == EconomyResult.Done) TallyOf(faction).Built++;
            if (result == EconomyResult.NotEnoughGoods) _planned[faction] = (f.NodeId, type, f.Id);
            if (result is EconomyResult.Done or EconomyResult.NotEnoughGoods) return true;
        }

        return false;
    }

    /// <summary>
    /// The ownable nodes a faction holds, by id.
    /// </summary>
    internal List<string> FactionNodes(string faction) =>
        [.. _network.Nodes().Where(n => n.Owner == faction && n.Kind == NodeKind.Ownable).Select(n => n.Id)];

    /// <summary>
    /// The chain links <paramref name="faction"/> has no facility for and the world can feed, in building order.
    /// </summary>
    IEnumerable<string> Missing(string faction)
    {
        var have = FactionNodes(faction).SelectMany(n => _network.Economy.Facilities(n)).Select(f => f.Type).ToHashSet(StringComparer.Ordinal);
        return Chain.Select(EconomyCatalog.Id).Where(t => !have.Contains(t) && Feedable(t, faction));
    }

    /// <summary>
    /// Where building goes first: towns, then military bases, then the rest.
    /// </summary>
    int Preference(string nodeId) => _network.TryGet(nodeId, out var n) ? n.Seed.Site switch
    {
        TownType.Town => 0,
        TownType.Military => 1,
        _ => 2,
    } : 3;

    /// <summary>
    /// Whether every input of <paramref name="type"/> has an option some deposit or facility makes in a faction <paramref name="faction"/> trades
    /// with.
    /// </summary>
    bool Feedable(string type, string faction) =>
        _network.Economy.Catalog.Facility(type)!.Inputs.All(i => i.Options.Any(o => MadeFor(o.Good, faction)));

    /// <summary>
    /// Whether some node <paramref name="faction"/> can trade with has a deposit or facility making <paramref name="good"/>.
    /// </summary>
    bool MadeFor(string good, string faction) => MajorNodes().Any(n =>
        Relation(faction, Owner(n)!) >= 0
        && (_network.Economy.Deposits(n).Any(d => d.Good == good)
            || _network.Economy.Facilities(n).Any(f => _network.Economy.Catalog.Facility(f.Type)!.Output == good)));

    /// <summary>
    /// Whether some deposit or facility of the majors makes <paramref name="good"/>.
    /// </summary>
    bool Made(string good) => _madeGoods.Contains(good);

    /// <summary>
    /// The goods the majors' deposits and facilities make.
    /// </summary>
    HashSet<string> MadeGoods() => MadeGoods(MajorNodes());

    /// <summary>
    /// The goods the deposits and facilities of <paramref name="nodes"/> make.
    /// </summary>
    HashSet<string> MadeGoods(IEnumerable<string> nodes)
    {
        var goods = new HashSet<string>(StringComparer.Ordinal);
        foreach (string n in nodes)
        {
            goods.UnionWith(_network.Economy.Deposits(n).Select(d => d.Good));
            goods.UnionWith(_network.Economy.Facilities(n).Select(f => _network.Economy.Catalog.Facility(f.Type)!.Output));
        }

        return goods;
    }

    #endregion

    #region People

    /// <summary>
    /// Every stocked person at a major's node eats its day's food from the node's stock, as far as it goes.
    /// </summary>
    void Eat()
    {
        foreach (string node in MajorNodes())
        {
            double need = Heads(node) * FoodPerHead;
            if (need <= 0) continue;

            double eaten = Math.Min(need, _network.Economy.Amount(node, EconomyCatalog.Food));
            if (eaten > 0) _network.Economy.TakeGoods(node, EconomyCatalog.Food, eaten);
            var tally = TallyOf(Owner(node)!);
            tally.FoodNeeded += need;
            tally.FoodEaten += eaten;
            _raids?.Ate(Owner(node)!, _today, need, eaten);
        }
    }

    /// <summary>
    /// The node a faction musters its squads at: its military base or town with the most people.
    /// </summary>
    string? MusterNode(string faction) => _network.Nodes()
        .Where(n => n.Owner == faction && n.Kind == NodeKind.Ownable)
        .Select(n => n.Id)
        .OrderBy(n => Preference(n) <= 1 ? 0 : 1)
        .ThenByDescending(n => _network.Squads.People(n).Count)
        .ThenBy(n => n, StringComparer.Ordinal)
        .FirstOrDefault();

    /// <summary>
    /// Every <see cref="MusterEvery"/> days each major raises a basic squad at its muster when it has the food: recruits, no gear yet.
    /// </summary>
    void Muster(int day)
    {
        if (day % MusterEvery != 0) return;

        foreach (string faction in _majors)
        {
            if (_muster[faction] is not { } node || _network.Economy.TakeGoods(node, EconomyCatalog.Food, SquadFood) != EconomyResult.Done)
                continue;

            long first = _network.Squads.NextId;
            _network.Squads.Add(node, Levy, SquadSize, Tier.Recruit, faction);
            for (long id = first; id < _network.Squads.NextId; id++) _gear[id] = (false, false);
            TallyOf(faction).Squads++;
            _raids?.Mustered(faction, day);
        }
    }

    /// <summary>
    /// Levies take a weapon and armour from their node's stock as far as it has them: they fight with the gear their faction can afford.
    /// </summary>
    void Equip()
    {
        foreach (long id in _gear.Keys.ToList())
        {
            if (_network.Squads.Find(id) is not { } p) continue;

            var (weapon, armour) = _gear[id];
            weapon = weapon || _network.Economy.TakeGoods(p.NodeId, EconomyCatalog.Id("weapons"), 1) == EconomyResult.Done;
            armour = armour || _network.Economy.TakeGoods(p.NodeId, EconomyCatalog.Id("armour"), 1) == EconomyResult.Done;
            _gear[id] = (weapon, armour);
        }
    }

    /// <summary>
    /// Levies drill: recruits may become veterans and veterans elites each day. Drink buys one recruit up to veteran a day at each muster.
    /// </summary>
    void Train(int day)
    {
        foreach (long id in _gear.Keys)
        {
            if (_network.Squads.Find(id) is not { } p || p.Tier == Tier.Elite) continue;

            double chance = p.Tier == Tier.Recruit ? DrillVeteran : DrillElite;
            if (Rng.Float(Rng.Hash(7, (ulong)id, RngPurpose.Test, (ulong)day)) < chance) _network.Squads.SetTier(id, p.Tier + 1);
        }

        foreach (string faction in _majors) BuyVeteran(faction);
    }

    /// <summary>
    /// Spends drink at the faction's muster on one recruit levy.
    /// </summary>
    void BuyVeteran(string faction)
    {
        if (_muster[faction] is not { } node) return;

        var recruit = _network.Squads.People(node).FirstOrDefault(p => p.SquadType == Levy && p.Tier == Tier.Recruit);
        if (recruit is null || _network.Economy.TakeGoods(node, EconomyCatalog.Id("drink"), VeteranDrink) != EconomyResult.Done) return;

        _network.Squads.SetTier(recruit.Id, Tier.Veteran);
        TallyOf(faction).Bought++;
    }

    #endregion

    #region Shipping

    /// <summary>
    /// Each node's wants are filled from other nodes' surplus: first every node from its own faction's surplus, nearest first, then from friendly
    /// factions, then hostile ones through carriers (so a faction feeds its own nodes before it sells); the goods arrive after the road's days.
    /// </summary>
    void Ship(int day)
    {
        var nodes = MajorNodes().ToList();
        var targets = nodes.ToDictionary(n => n, Targets, StringComparer.Ordinal);
        var surplus = nodes.ToDictionary(n => n, n => Surplus(n, targets[n]), StringComparer.Ordinal);
        foreach (bool ownOnly in new[] { true, false })
        {
            foreach (string node in nodes)
            {
                foreach (var (good, target) in targets[node])
                {
                    double want = target - _network.Economy.Amount(node, good) - Inbound(node, good);
                    if (want > 0.5) Fill(day, node, good, want, nodes, surplus, ownOnly);
                }
            }
        }
    }

    /// <summary>
    /// What a node wants to hold, by good: its facilities' inputs for a few days (the option its own faction makes, else one any major makes), building materials for upkeep, food for its people, the goods for
    /// a planned building, and at a muster food, weapons, armour and drink for its squads.
    /// </summary>
    Dictionary<string, double> Targets(string node)
    {
        var want = new Dictionary<string, double>(StringComparer.Ordinal);
        void Add(string good, double amount) => want[good] = want.GetValueOrDefault(good) + amount;

        var home = Owner(node) is { } o ? _homeGoods.GetValueOrDefault(o) ?? [] : [];
        foreach (var f in _network.Economy.Facilities(node).Where(f => f.State != FacilityState.Wrecked))
        {
            var type = _network.Economy.Catalog.Facility(f.ConvertingTo ?? f.Type)!;
            foreach (var input in type.Inputs)
            {
                var option = input.Options.FirstOrDefault(o => home.Contains(o.Good))
                    ?? input.Options.FirstOrDefault(o => Made(o.Good))
                    ?? input.Options[0];
                Add(option.Good, type.CapPerDay * option.PerOutput * InputDays);
            }

            if (type.PaysUpkeep) Add(EconomyCatalog.Bmat, EconomyCatalog.UpkeepBmat);
        }

        Add(EconomyCatalog.Food, Heads(node) * FoodPerHead * FoodDays);
        if (_network.Economy.Facilities(node).Any(f => f.State == FacilityState.Wrecked)) Add(EconomyCatalog.Food, EconomyCatalog.Rebuild.Food);
        if (_planned.Values.Any(p => p.Node == node))
        {
            Add(EconomyCatalog.Bmat, EconomyCatalog.Build.Bmat);
            Add(EconomyCatalog.Steel, EconomyCatalog.Build.Steel);
        }

        if (Owner(node) is { } owner && _muster.GetValueOrDefault(owner) == node) Muster(Add);
        return want;
    }

    /// <summary>
    /// What a muster wants on top: food for the next squad and gear and drink for it.
    /// </summary>
    static void Muster(Action<string, double> add)
    {
        add(EconomyCatalog.Food, SquadFood);
        add(EconomyCatalog.Id("weapons"), SquadSize * 2);
        add(EconomyCatalog.Id("armour"), SquadSize * 2);
        add(EconomyCatalog.Id("drink"), VeteranDrink * 5);
    }

    /// <summary>
    /// What a node can spare, by good: its stock above what it wants to hold.
    /// </summary>
    Dictionary<string, double> Surplus(string node, Dictionary<string, double> targets) => _network.Economy.Goods(node)
        .Select(g => (g.Key, Spare: g.Value - targets.GetValueOrDefault(g.Key)))
        .Where(g => g.Spare > 0.5)
        .ToDictionary(g => g.Key, g => g.Spare, StringComparer.Ordinal);

    /// <summary>
    /// Units of a good on the way to a node.
    /// </summary>
    double Inbound(string node, string good) => _transit.Where(t => t.Node == node && t.Good == good).Sum(t => t.Amount);

    /// <summary>
    /// Ships up to <paramref name="want"/> of a good to <paramref name="node"/> from the best sources (its own faction's only when
    /// <paramref name="ownOnly"/>).
    /// </summary>
    void Fill(int day, string node, string good, double want, List<string> nodes, Dictionary<string, Dictionary<string, double>> surplus,
        bool ownOnly)
    {
        string buyer = Owner(node)!;
        int widest = ownOnly ? 0 : int.MaxValue;
        var sources = nodes
            .Where(n => n != node && surplus[n].GetValueOrDefault(good) > 0.5 && Relation(buyer, Owner(n)!) is var r && r >= 0 && r <= widest)
            .OrderBy(n => Relation(buyer, Owner(n)!))
            .ThenBy(n => TravelDays(n, node, Relation(buyer, Owner(n)!)))
            .ThenBy(n => n, StringComparer.Ordinal);
        foreach (string source in sources)
        {
            if (want <= 0.5) return;

            double sent = Math.Min(Math.Min(want, surplus[source][good]), CaravanLoad);
            if (_network.Economy.TakeGoods(source, good, sent) != EconomyResult.Done) continue;

            surplus[source][good] -= sent;
            want -= sent;
            Send(day, source, node, good, sent, Relation(buyer, Owner(source)!));
        }
    }

    /// <summary>
    /// Puts a shipment on the road and counts it for the buyer.
    /// </summary>
    void Send(int day, string from, string to, string good, double amount, int relation)
    {
        double arrives = relation switch
        {
            2 => amount * (1 - CarrierCut),
            3 => amount * (1 - SmugglerCut),
            _ => amount,
        };
        int travel = TravelDays(from, to, relation);
        if (_raids?.Lost(day, from, to, good, travel) == true) return;

        _transit.Add((day + travel, to, good, arrives));
        var tally = TallyOf(Owner(to)!);
        if (relation == 0) tally.Own += arrives;
        else if (relation == 1) tally.Friendly += arrives;
        else if (relation == 2) tally.Carried += arrives;
        else tally.Smuggled += arrives;
    }

    #endregion

    #region Raid access

    /// <summary>
    /// The network run.
    /// </summary>
    internal LogisticsNetwork Network => _network;

    /// <summary>
    /// A faction's name.
    /// </summary>
    internal string Name(string faction) => _name(faction);

    /// <summary>
    /// The producing factions.
    /// </summary>
    internal IReadOnlyList<string> Majors => _majors;

    /// <summary>
    /// A faction's muster node today.
    /// </summary>
    internal string? MusterOf(string faction) => _muster.GetValueOrDefault(faction);

    /// <summary>
    /// Whether <paramref name="raider"/> sends war bands against <paramref name="target"/>: the hostile pairs both ways, and the Cannibals against
    /// everyone (nobody marches into the Cannibal Plains; the Cannibal Hunters raid them).
    /// </summary>
    internal bool AtWar(string raider, string target) =>
        raider != target && (Relation(raider, target) == 2 || _name(raider) == "Cannibals");

    /// <summary>
    /// Road days between two nodes the run measured (30 when it didn't).
    /// </summary>
    internal int Days(string from, string to) => from == to ? 0 : _days.GetValueOrDefault((from, to), 30);

    /// <summary>
    /// A levy dies in a lost raid.
    /// </summary>
    internal void LoseLevy(long id)
    {
        _network.Squads.Kill(id);
        _gear.Remove(id);
    }

    /// <summary>
    /// Takes the shipment on the road to <paramref name="faction"/>'s nodes that <paramref name="score"/> rates highest (none when nothing scores
    /// above 0); returns its good and amount.
    /// </summary>
    internal (string Good, double Amount)? Intercept(string faction, Func<string, double, double> score)
    {
        int best = -1;
        double top = 0;
        for (int i = 0; i < _transit.Count; i++)
        {
            var t = _transit[i];
            if (Owner(t.Node) != faction) continue;

            double s = score(t.Good, t.Amount);
            if (s <= top) continue;

            best = i;
            top = s;
        }

        if (best < 0) return null;

        var taken = _transit[best];
        _transit.RemoveAt(best);
        return (taken.Good, taken.Amount);
    }

    /// <summary>
    /// Puts goods on the road to a node.
    /// </summary>
    internal void Deliver(int day, string node, string good, double amount) => _transit.Add((day, node, good, amount));

    #endregion

    #region Report

    /// <summary>
    /// The goods the snapshot lists output for.
    /// </summary>
    static readonly string[] Shown = ["food", "steel", "fabric", "bmat", "weapons", "armour", "drink", "medicine"];

    /// <summary>
    /// Each major's facilities, output, trade, food and squads for days <paramref name="from"/> to <paramref name="to"/>; the tallies start again.
    /// </summary>
    void Snapshot(StringBuilder text, int from, int to)
    {
        int span = to - from + 1;
        text.AppendLine($"## Day {to} (days {from} to {to})").AppendLine();
        text.AppendLine("| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten "
            + "| Received (own / friendly / carried / smuggled) "
            + "| Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (string faction in _majors) Row(text, faction, span);
        text.AppendLine();
        _tally.Clear();
    }

    /// <summary>
    /// One faction's row.
    /// </summary>
    void Row(StringBuilder text, string faction, int span)
    {
        var t = TallyOf(faction);
        var facilities = _network.Economy.All.Where(f => Owner(f.Node) == faction).ToList();
        int working = facilities.Count(f => f.State == FacilityState.Working);
        int building = facilities.Count(f => f.State == FacilityState.Building);
        int idle = facilities.Count(f => f.State == FacilityState.Working && f.MadeToday <= 0);
        var made = Shown.Select(g => (g, t.Made.GetValueOrDefault(EconomyCatalog.Id(g)) / span)).Where(m => m.Item2 >= 0.05);
        var levies = _gear.Keys.Select(id => _network.Squads.Find(id)).OfType<StockedPerson>().Where(p => p.Faction == faction).ToList();
        int armed = levies.Count(p => _gear[p.Id].Weapon), armoured = levies.Count(p => _gear[p.Id].Armour);
        string food = t.FoodNeeded > 0 ? Pct(t.FoodEaten / t.FoodNeeded) : "";

        double people = MajorNodes().Where(n => Owner(n) == faction).Sum(Heads);
        int slots = MajorNodes().Where(n => Owner(n) == faction).Sum(_network.Economy.Slots);
        string output = string.Join(", ", made.Select(m => $"{m.g} {N(m.Item2)}"));
        text.AppendLine($"| {_name(faction)} | {N(people)} | {slots} | {working} / {building} / {idle} | {t.Built} | {output} "
            + $"| {food} | {N(t.Own)} / {N(t.Friendly)} / {N(t.Carried)} / {N(t.Smuggled)} | {t.Squads} | {Tiers(levies)} | {Share(armed, levies.Count)} / "
            + $"{Share(armoured, levies.Count)} | {t.Bought} | {MissingText(faction)} |");
    }

    /// <summary>
    /// The chain links a faction still lacks: the one it is gathering for first, then those the world can't feed.
    /// </summary>
    string MissingText(string faction)
    {
        var have = FactionNodes(faction).SelectMany(n => _network.Economy.Facilities(n)).Select(f => f.Type).ToHashSet(StringComparer.Ordinal);
        var lacking = Chain.Where(c => !have.Contains(EconomyCatalog.Id(c))).Select(c => Feedable(EconomyCatalog.Id(c), faction) ? c : c + " (no inputs)");
        string planned = _planned.TryGetValue(faction, out var p) ? $"gathering for {Short(p.Type)}; " : "";
        return planned + string.Join(", ", lacking);
    }

    /// <summary>
    /// A Draft 18 id without its prefix.
    /// </summary>
    static string Short(string id) => id.StartsWith("vanilla:", StringComparison.Ordinal) ? id["vanilla:".Length..] : id;

    /// <summary>
    /// Levies by tier.
    /// </summary>
    static string Tiers(List<StockedPerson> levies) =>
        $"{levies.Count(p => p.Tier == Tier.Recruit)} / {levies.Count(p => p.Tier == Tier.Veteran)} / {levies.Count(p => p.Tier == Tier.Elite)}";

    /// <summary>
    /// A share of a count, as a percentage.
    /// </summary>
    static string Share(int part, int whole) => whole == 0 ? "-" : Pct((double)part / whole);

    /// <summary>
    /// A fraction as a whole percentage.
    /// </summary>
    static string Pct(double f) => (f * 100).ToString("0", CultureInfo.InvariantCulture) + "%";

    /// <summary>
    /// A number for the report.
    /// </summary>
    static string N(double value) => value.ToString(value < 10 ? "0.#" : "#,0", CultureInfo.InvariantCulture);

    #endregion
}
