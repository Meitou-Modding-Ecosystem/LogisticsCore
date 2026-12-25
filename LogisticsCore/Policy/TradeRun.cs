using System.Globalization;
using System.Text;
using Logistics.Core;
using Logistics.Edges;
using Meitou.Data.Gameplay;
using Meitou.Simulation;

namespace Logistics.Core.Policy;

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
    /// Road length a weak caravan with a full load covers in a day (world units; <see cref="Movement"/>, about 164,000); the median road edge is
    /// about 62,000.
    /// </summary>
    public static readonly double UnitsPerDay = Movement.RolePerDay(SquadRole.WeakCaravan, CaravanLoad);

    /// <summary>
    /// Road length a guarded caravan with a full load covers in a day (<see cref="Movement"/>).
    /// </summary>
    public static readonly double GuardedPerDay = Movement.RolePerDay(SquadRole.GuardedCaravan, GuardedLoad);

    /// <summary>
    /// Most units of one good one source sends one destination in a day.
    /// </summary>
    public const double CaravanLoad = 100;

    /// <summary>
    /// Units a guarded caravan carries: twice a weak one's.
    /// </summary>
    public const double GuardedLoad = 2 * CaravanLoad;

    /// <summary>
    /// Days of a facility's cap its inputs are stocked for.
    /// </summary>
    public const double InputDays = 3;

    /// <summary>
    /// Food a fed person eats a day.
    /// </summary>
    public const double FoodPerHead = 0.1;

    /// <summary>
    /// People every major feeds at the start, whatever its towns' resident tables hold (decided 2026-12-05: balance over headcount, and mods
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
    /// The facility types by how much a faction needs them, most first: the one it keeps longest, and the order it asks for their inputs.
    /// </summary>
    internal static readonly string[] Rank = ["kitchen", "mill", "refinery", "loom", "smithy", "armoury", "brewery", "clinic", "workshop", "dryshed"];

    /// <summary>
    /// The facilities a faction's best squads come from, best first: a faction builds the first it lacks that trade can feed and buys the middle
    /// goods (metal plating, fabric, building materials) before it makes them.
    /// </summary>
    static readonly string[] Ends = ["smithy", "armoury", "brewery", "clinic"];

    /// <summary>
    /// Pairs of hostile majors by name (the plan's stress tests). The Cannibals are hostile to everyone. Hostile factions still trade, directly:
    /// a caravan is never attacked by its sender's or its buyer's faction.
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
    /// Shortest road lengths between the majors' nodes (world units).
    /// </summary>
    readonly Dictionary<(string, string), double> _routeLengths = [];

    #region Roads

    /// <summary>
    /// The road graph the days come from.
    /// </summary>
    IReadOnlyList<VanillaEdge> _edges = [];

    /// <summary>
    /// Nodes outside the majors' that need road days (raiders' camps).
    /// </summary>
    IReadOnlyList<string> _extraNodes = [];

    /// <summary>
    /// Each road's length, by its two ends in order.
    /// </summary>
    readonly Dictionary<(string, string), double> _lengths = [];

    /// <summary>
    /// Each node's shortest-road tree (node to the one before it), built on first use.
    /// </summary>
    readonly Dictionary<string, Dictionary<string, string>> _routes = new(StringComparer.Ordinal);

    /// <summary>
    /// Units shipped so far, by sending and receiving node.
    /// </summary>
    readonly Dictionary<(string From, string To), double> _flow = [];

    /// <summary>
    /// Cats shipped so far (each shipment at the sender's price), by sending and receiving node.
    /// </summary>
    readonly Dictionary<(string From, string To), double> _valueFlow = [];

    /// <summary>
    /// A road as its two ends in order.
    /// </summary>
    internal static (string, string) Road(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a);

    /// <summary>
    /// The nodes on the shortest road from <paramref name="from"/> to <paramref name="to"/>, both ends included.
    /// </summary>
    internal List<string> Path(string from, string to)
    {
        var previous = Route(from);
        var path = new List<string> { to };
        for (string at = to; previous.TryGetValue(at, out string? back); at = back) path.Add(back);
        if (path[^1] != from) path.Add(from);
        path.Reverse();
        return path;
    }

    /// <summary>
    /// A road's length (one day's walk when the two nodes share no road).
    /// </summary>
    internal double Cost(string a, string b) => _lengths.TryGetValue(Road(a, b), out double length) ? length : UnitsPerDay;

    /// <summary>
    /// The node's shortest-road tree: each node it reaches, to the node before it on the way.
    /// </summary>
    Dictionary<string, string> Route(string from)
    {
        if (_routes.TryGetValue(from, out var previous)) return previous;

        previous = new Dictionary<string, string>(StringComparer.Ordinal);
        Dijkstra(Adjacency(), from, previous);
        return _routes[from] = previous;
    }

    /// <summary>
    /// The roads touching a node.
    /// </summary>
    internal List<(string, string)> RoadsOf(string node) =>
        [.. _edges.Where(e => e.From == node || e.To == node).Select(e => Road(e.From, e.To)).Distinct()];

    /// <summary>
    /// The faction's node that has sent and received the most so far.
    /// </summary>
    internal string? BusiestNode(string faction) => StockNodes()
        .Where(n => Owner(n) == faction)
        .OrderByDescending(Throughput)
        .ThenBy(n => n, StringComparer.Ordinal)
        .FirstOrDefault();

    /// <summary>
    /// Food a stocked node needs a day beyond what its own kitchens made today (what it has to import).
    /// </summary>
    internal double FoodShort(string node) => Feeds(node) * FoodPerHead - Members(node)
        .SelectMany(_network.Economy.Facilities)
        .Where(f => _network.Economy.Catalog.Facility(f.Type)?.Output == EconomyCatalog.Food)
        .Sum(f => f.MadeToday);

    /// <summary>
    /// The faction's stocked node that imports the most food (what starves first when cut off), busiest first on a tie.
    /// </summary>
    internal string? HungriestNode(string faction) => StockNodes()
        .Where(n => Owner(n) == faction)
        .OrderByDescending(FoodShort)
        .ThenByDescending(Throughput)
        .ThenBy(n => n, StringComparer.Ordinal)
        .FirstOrDefault();

    /// <summary>
    /// Units a node has sent and received so far.
    /// </summary>
    double Throughput(string node) => _flow.Where(f => f.Key.From == node || f.Key.To == node).Sum(f => f.Value);

    /// <summary>
    /// The roads touching <paramref name="node"/>, busiest first by the units the faction's shipments carried on them so far.
    /// </summary>
    internal List<(string, string)> BusiestRoads(string node)
    {
        var load = new Dictionary<(string, string), double>();
        foreach (var f in _flow.Where(f => Owner(f.Key.From) == Owner(node) || Owner(f.Key.To) == Owner(node))) Carry(load, Route(f.Key.From), f.Key.To, f.Value);
        return [.. RoadsOf(node)
            .OrderByDescending(r => load.GetValueOrDefault(r))
            .ThenBy(r => r.Item1, StringComparer.Ordinal)
            .ThenBy(r => r.Item2, StringComparer.Ordinal)];
    }

    /// <summary>
    /// The road touching <paramref name="node"/> an edge patrol should hold: the one where the most caravans were taken over the last
    /// <see cref="RoadRisk.RiskDays"/> days, else the one the most value travelled on so far (the faction's shipments, at the senders' prices).
    /// </summary>
    internal (string, string)? PatrolRoad(string node, int day)
    {
        var value = new Dictionary<(string, string), double>();
        foreach (var f in _valueFlow.Where(f => Owner(f.Key.From) == Owner(node) || Owner(f.Key.To) == Owner(node)))
            Carry(value, Route(f.Key.From), f.Key.To, f.Value);
        var roads = RoadsOf(node)
            .OrderByDescending(r => Risk.TakenCount(r, day))
            .ThenByDescending(r => value.GetValueOrDefault(r))
            .ThenBy(r => r.Item1, StringComparer.Ordinal)
            .ThenBy(r => r.Item2, StringComparer.Ordinal)
            .ToList();
        return roads.Count == 0 ? null : roads[0];
    }

    /// <summary>
    /// Adds a shipment's units to every road on its way back from <paramref name="to"/> to where it came from.
    /// </summary>
    static void Carry(Dictionary<(string, string), double> load, Dictionary<string, string> previous, string to, double units)
    {
        for (string at = to; previous.TryGetValue(at, out string? back); at = back)
            load[Road(back, at)] = load.GetValueOrDefault(Road(back, at)) + units;
    }

    /// <summary>
    /// Takes a caravan off the road: every good on it is lost. Returns its units.
    /// </summary>
    internal double DropTrip(long trip)
    {
        double units = _transit.Where(t => t.Trip == trip).Sum(t => t.Amount);
        _transit.RemoveAll(t => t.Trip == trip);
        return units;
    }

    /// <summary>
    /// Cuts each good a trip carries to its amount in <paramref name="left"/> (a good left out goes to 0; none rises), spread over its stops in
    /// proportion. Returns the units dropped.
    /// </summary>
    internal double ShrinkTrip(long trip, IReadOnlyDictionary<string, double> left)
    {
        double dropped = 0;
        foreach (var good in _transit.Where(t => t.Trip == trip).GroupBy(t => t.Good, StringComparer.Ordinal).ToList())
        {
            double carried = good.Sum(t => t.Amount);
            double keep = Math.Clamp(left.GetValueOrDefault(good.Key), 0, carried);
            if (keep >= carried) continue;

            double share = carried > 0 ? keep / carried : 0;
            for (int i = 0; i < _transit.Count; i++)
            {
                var t = _transit[i];
                if (t.Trip == trip && t.Good == good.Key) _transit[i] = t with { Amount = t.Amount * share };
            }

            dropped += carried - keep;
        }

        _transit.RemoveAll(t => t.Trip == trip && t.Amount <= 0);
        return dropped;
    }

    /// <summary>
    /// Flips a town to <paramref name="side"/> when it may hold it, else to a major at war with its holder that may, else to any other faction
    /// that may, else to the player's side (<see cref="PlayerSide"/>, outside the economy); estates go with it. Returns who took it.
    /// </summary>
    internal string? Flip(string town, string side)
    {
        string faction = Owner(town)!;
        var allowed = _network.Node(town)!.AllowedOwners.Where(o => o != faction).ToList();
        string taker = allowed.Contains(side) ? side
            : allowed.FirstOrDefault(o => _majors.Contains(o) && AtWar(o, faction)) ?? allowed.FirstOrDefault(o => !_majors.Contains(o))
            ?? allowed.FirstOrDefault() ?? PlayerSide;
        return _network.Hand(town, taker) ? taker : null;
    }

    /// <summary>
    /// The holder of a town taken for the player that no faction may hold.
    /// </summary>
    internal const string PlayerSide = "player";

    /// <summary>
    /// Cuts each estate off from its parent while a party hostile to its holder holds a road on the way between them (it keeps its own stock),
    /// and joins it again once the road is clear.
    /// </summary>
    void CutOffEstates()
    {
        var held = _raids?.Roads.Parties.Where(p => p.Legs.Any(l => l.Day == _today && l.Way == 0))
            .Select(p => (Road: p.Legs.First(l => l.Day == _today).Road, p.Against))
            .ToList() ?? [];
        foreach (string estate in MajorNodes().Where(n => _network.Economy.Setup.ParentOf(n) is not null).ToList())
        {
            var path = Path(estate, _network.Economy.Setup.ParentOf(estate)!);
            var roads = path.Zip(path.Skip(1), Road).ToHashSet();
            _network.Economy.CutOff(estate, held.Any(h => h.Against == Owner(estate) && roads.Contains(h.Road)));
        }
    }

    /// <summary>
    /// A node's name.
    /// </summary>
    internal string NodeName(string node) => _network.Node(node)?.Name ?? node;

    #endregion

    /// <summary>
    /// The squad type musters raise.
    /// </summary>
    public const string Levy = "logistics.core:levy";

    /// <summary>
    /// The registration that defines the levy: a basic five, a recruit's 270 points a head.
    /// </summary>
    public static SquadRules Rules()
    {
        var rules = new SquadRules();
        DefineLevy(rules);
        return rules;
    }

    /// <summary>
    /// Defines the levy in <paramref name="rules"/> (Logistics Core does so for every world, so the policy can raise levies in game).
    /// </summary>
    public static void DefineLevy(SquadRules rules) => rules.Define("logistics.core", Levy, "Levy", null, null, SquadSize, 270, Tier.Recruit);

    /// <summary>
    /// How much more the majors' food deposits yield than Logistics Core's (1 = as seeded).
    /// </summary>
    public double FarmFactor { get; }

    /// <summary>
    /// A run of <paramref name="map"/> (loaded with <see cref="Rules"/>). <paramref name="calibrate"/> raises the majors' farm yields until their
    /// food covers 1.1 times what their stocked people eat (as the plan's stress tests did); otherwise the draft yields stand.
    /// </summary>
    public TradeRun(PolicyMap map, bool calibrate, bool stores) : this(map, calibrate, stores, false, null, RepeatHit.Wreck)
    {
    }

    /// <summary>
    /// A run as above with raids and shocks when <paramref name="raids"/> (<see cref="RaidRun"/>), and <paramref name="player"/> pressing on one
    /// faction; <paramref name="repeats"/> says what a node's repeat loss does.
    /// </summary>
    public TradeRun(PolicyMap map, bool calibrate, bool stores, bool raids, PlayerPlan? player, RepeatHit repeats)
        : this(map, calibrate, stores, raids, player, repeats, 0)
    {
    }

    /// <summary>
    /// As above, with the raids' dice rolled from <paramref name="seed"/> (0: the usual rolls), so a balance can be checked over several runs.
    /// </summary>
    public TradeRun(PolicyMap map, bool calibrate, bool stores, bool raids, PlayerPlan? player, RepeatHit repeats, ulong seed)
    {
        _network = map.Network;
        Levies = new LevySquads(this);
        Defenders = new DefenceSquads(this);
        _name = id => map.Db.Find(id)?.Name is { Length: > 0 } n ? n : id;

        _majors = [.. _network.Nodes()
            .Where(n => n.Owner is not null && _network.Economy.Deposits(n.Id).Count > 0)
            .Select(n => n.Owner!)
            .Distinct()
            .OrderBy(f => f, StringComparer.Ordinal)];
        _minors = new MinorFactions(this, stores);
        var extra = (raids ? RaidRun.RaiderNodes(this) : []).Concat(_minors.All.Select(m => m.Capital)).Distinct();
        Distances(VanillaEdges.Build(map.Data), [.. extra]);
        foreach (string f in _majors)
            _scale[f] = PeoplePerMajor / Math.Max(1, MajorNodes().Where(n => Owner(n) == f).Sum(n => _network.Squads.People(n).Count));
        FarmFactor = calibrate ? Math.Max(1, 1.1 * FoodNeed() / FoodFromFarms()) : 1;
        Stores = stores;
        if (stores) Stock();
        if (raids || player is not null) _raids = new RaidRun(this, player, repeats, seed);
        _review = new FacilityReview(this);
        _signatures = new Signatures(this);
    }

    /// <summary>
    /// The minor factions, made for every run.
    /// </summary>
    readonly MinorFactions _minors;

    /// <summary>
    /// The signature goods, made for every run.
    /// </summary>
    readonly Signatures _signatures;

    /// <summary>
    /// Whether the run has signature goods and the minors' treasuries (docs/balance-runner.md "Signature goods", "Minor treasury"); on by
    /// default, off with the runner's <c>--no-signatures</c>.
    /// </summary>
    public bool UseSignatures { get; init; } = true;

    /// <summary>
    /// Whether the raid run has criminality (docs/balance-runner.md "Criminality"); on by default, off with the runner's <c>--no-crime</c>.
    /// </summary>
    public bool UseCrime { get; init; } = true;

    /// <summary>
    /// Caravans crime took, by sending faction (empty without criminality).
    /// </summary>
    internal IReadOnlyDictionary<string, int> CrimeTaken => _raids?.Crime?.Taken ?? new Dictionary<string, int>();

    /// <summary>
    /// The signature goods, when the run has them.
    /// </summary>
    internal Signatures? Signatures => UseSignatures ? _signatures : null;

    /// <summary>
    /// The minor factions, when the run has signature goods (else minors raid for free and keep no treasury).
    /// </summary>
    internal MinorFactions? Minors => UseSignatures ? _minors : null;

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
    /// The raids, when the run has them.
    /// </summary>
    internal RaidRun? Raids => _raids;

    /// <summary>
    /// Whether the run starts with stores: two weeks of food at every major's node, and at each major's muster the building materials and metal
    /// plating for every chain link it lacks and kitchen it wants, and the electronics for those kitchens.
    /// </summary>
    public bool Stores { get; }

    /// <summary>
    /// Extra raids stacked on one faction's busiest town to stress it (<see cref="RaidRun.StressRaid"/>), if any.
    /// </summary>
    public StressPlan? Stress { get; init; }

    /// <summary>
    /// Whether a won raid sacks the whole town (<see cref="RaidRun.Sack"/>).
    /// </summary>
    public bool Sack
    {
        get => _raids?.Sack == true;
        init
        {
            if (_raids is not null) _raids.Sack = value;
        }
    }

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
        foreach (string n in StockNodes())
        {
            double food = Feeds(n) * FoodPerHead * StoreDays;
            if (food > 0) _network.Economy.AddGoods(n, EconomyCatalog.Food, food);
        }

        foreach (string faction in _majors)
        {
            int missing = Missing(faction).Count() + KitchensWanted(faction);
            if (missing == 0 || MusterNode(faction) is not { } muster) continue;

            _network.Economy.AddGoods(muster, EconomyCatalog.Bmat, missing * EconomyCatalog.Build.Bmat);
            _network.Economy.AddGoods(muster, EconomyCatalog.Plating, missing * EconomyCatalog.Build.Plating);
            double electronics = KitchensWanted(faction) * EconomyCatalog.ProcessedElectronics;
            if (electronics > 0) _network.Economy.AddGoods(muster, EconomyCatalog.Electronics, electronics);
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
        _edges = edges;
        _extraNodes = extra;
        foreach (var e in edges) _lengths[Road(e.From, e.To)] = Math.Min(_lengths.GetValueOrDefault(Road(e.From, e.To), double.MaxValue), e.Cost);
        var adjacent = Adjacency();
        var nodes = MajorNodes().Concat(_extraNodes).Distinct().ToList();
        foreach (string from in nodes)
        {
            var cost = Dijkstra(adjacent, from);
            foreach (string to in nodes)
            {
                _routeLengths[(from, to)] = cost.GetValueOrDefault(to, 30 * UnitsPerDay);
                _days[(from, to)] = Math.Max(1, (int)Math.Ceiling(_routeLengths[(from, to)] / UnitsPerDay));
            }
        }
    }

    /// <summary>
    /// Every road both ways.
    /// </summary>
    Dictionary<string, List<(string To, double Cost)>> Adjacency()
    {
        var adjacent = new Dictionary<string, List<(string To, double Cost)>>(StringComparer.Ordinal);
        foreach (var e in _edges)
        {
            Link(adjacent, e.From, e.To, e.Cost);
            Link(adjacent, e.To, e.From, e.Cost);
        }

        return adjacent;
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
    static Dictionary<string, double> Dijkstra(Dictionary<string, List<(string To, double Cost)>> adjacent, string from,
        Dictionary<string, string>? previous = null)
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
                if (previous is not null) previous[to] = node;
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
    /// The majors' nodes that keep a stock: all but the estates, whose goods are their parents' (docs/economy.md "Estates").
    /// </summary>
    internal IEnumerable<string> StockNodes() => MajorNodes().Where(n => Home(n) == n);

    /// <summary>
    /// The node whose stock <paramref name="node"/> works on: an estate's parent, else the node.
    /// </summary>
    internal string Home(string node) => _network.Economy.Home(node);

    /// <summary>
    /// A stock node and the estates working on its stock.
    /// </summary>
    internal List<string> Members(string node) => [.. MajorNodes().Where(n => Home(n) == node)];

    /// <summary>
    /// The people a stock node feeds: its own and its estates'.
    /// </summary>
    double Feeds(string node) => Members(node).Sum(Heads);

    /// <summary>
    /// The holder of a node.
    /// </summary>
    internal string? Owner(string nodeId) => _network.Node(nodeId)?.Owner;

    /// <summary>
    /// How two factions trade: 0 the same, 1 friendly, 2 hostile (the pairs of <see cref="HostileNames"/>, and the Cannibals with anyone else).
    /// Every relation trades directly over the road and the whole shipment arrives.
    /// </summary>
    internal int Relation(string a, string b)
    {
        if (a == b) return 0;
        if (Hostility is { } hostile) return hostile(a, b) ? 2 : 1;

        string na = _name(a), nb = _name(b);
        return na == "Cannibals" || nb == "Cannibals" || Hostile(na, nb) ? 2 : 1;
    }

    /// <summary>
    /// Whether two majors, by name, are one of the <see cref="HostileNames"/> pairs.
    /// </summary>
    static bool Hostile(string a, string b) => HostileNames.Contains((a, b)) || HostileNames.Contains((b, a));

    /// <summary>
    /// Days a shipment takes: the road between the nodes.
    /// </summary>
    int TravelDays(string from, string to) => _days[(from, to)];

    /// <summary>
    /// Days a caravan walking <paramref name="perDay"/> units a day takes between two nodes.
    /// </summary>
    int TravelDays(string from, string to, double perDay) => Math.Max(1, (int)Math.Ceiling(_routeLengths[(from, to)] / perDay));

    #endregion

    #region Run

    /// <summary>
    /// Goods on the road: the day they arrive, where, what and how much.
    /// </summary>
    readonly List<(int Day, string Node, string Good, double Amount, long Trip)> _transit = [];

    /// <summary>
    /// One caravan leaving a node today: the towns it stops at, the units loaded, its id and whether the road takes it.
    /// </summary>
    sealed class Trip
    {
        /// <summary>
        /// The nodes it drops goods at, in order (none for a slot a war band took).
        /// </summary>
        public List<string> Stops { get; } = [];

        /// <summary>
        /// How its buyers trade with the sender (<see cref="Relation"/>): one caravan serves one kind of buyer.
        /// </summary>
        public int Relation;

        /// <summary>
        /// Units loaded so far, at most <see cref="CaravanLoad"/>.
        /// </summary>
        public double Load;

        /// <summary>
        /// Its id on the road: an ambush takes every good with it.
        /// </summary>
        public long Id;

        /// <summary>
        /// Whether it travels guarded (<see cref="WorthGuarding"/>).
        /// </summary>
        public bool Guarded;

        /// <summary>
        /// Its cargo at the sender's prices, in cats.
        /// </summary>
        public double Value;

        /// <summary>
        /// The worst share expected lost on the way to any of its stops (1 minus <see cref="RoadRisk.Arrives"/>), and the road days to its last stop.
        /// </summary>
        public double Risk;

        /// <summary>
        /// Road days to its last stop.
        /// </summary>
        public int Days;

    }

    /// <summary>
    /// The caravans each node sends today.
    /// </summary>
    readonly Dictionary<string, List<Trip>> _trips = new(StringComparer.Ordinal);

    /// <summary>
    /// The last caravan id given.
    /// </summary>
    long _lastTrip;

    /// <summary>
    /// Caravans a node sends a day at most, each carrying up to <see cref="CaravanLoad"/> units of mixed goods to one node (Logistics Core's
    /// "Caravans per node a day" setting; the runner's <c>--caravans</c>). A war band leaving a node takes one.
    /// </summary>
    public int CaravansPerDay { get; init; } = LogisticsSettings.DefaultCaravansPerDay;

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
    /// Each major's free and paid levy squads.
    /// </summary>
    internal LevySquads Levies { get; }

    /// <summary>
    /// How well each town and faction ate over the last week.
    /// </summary>
    public Hunger Hunger { get; } = new();

    /// <summary>
    /// The day the run is on.
    /// </summary>
    internal int Today => _today;

    /// <summary>
    /// The majors' town defenders.
    /// </summary>
    internal DefenceSquads Defenders { get; }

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
        /// Units it received from its own nodes, friendly factions and hostile factions.
        /// </summary>
        public double Own, Friendly, Hostile;

        /// <summary>
        /// What it gave and got by barter, each at its own prices (cats).
        /// </summary>
        public double Gave, Got;

        /// <summary>
        /// Caravans its nodes sent, and how many of them travelled guarded.
        /// </summary>
        public int Caravans, Guarded;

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
            + "([balance-runner.md](balance-runner.md)): caravans carry goods along the roads, factions barter at their own prices and build from the chain's end down, and producing factions "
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
        Signatures?.Report(text, _majors, _minors.All.Select(m => m.Id));
        Minors?.Report(text);
        if (Balance) _ledger.Report(text, _majors, _name, Held, days, _network.Economy.Catalog);
        return text.ToString();
    }

    /// <summary>
    /// The day being run.
    /// </summary>
    int _today;

    /// <summary>
    /// The 15-day review of the majors' nodes.
    /// </summary>
    readonly FacilityReview _review;

    /// <summary>
    /// The whole run's goods by faction, reported when <see cref="Balance"/> is set.
    /// </summary>
    readonly GoodsLedger _ledger = new();

    /// <summary>
    /// Whether the report ends with each major's goods balance (<c>--balance</c>).
    /// </summary>
    public bool Balance { get; init; }

    /// <summary>
    /// Whether factions look at market prices before building: a facility whose output trade partners sell cheap (<see cref="Cheap"/>) is not
    /// built; the faction buys that good and builds its next choice. On by default.
    /// </summary>
    public bool MarketAware { get; init; } = true;

    /// <summary>
    /// The debug tools' copy of the policy now.
    /// </summary>
    public PolicyView View() => new(_today,
        [.. _transit
            .GroupBy(t => t.Trip)
            .Select(g => new DebugCaravan(g.Key, _sent.FirstOrDefault(s => s.Trip.Id == g.Key).From ?? "",
                [.. g.Select(t => new DebugDrop(t.Day, t.Node, t.Good, t.Amount))]))],
        _raids?.Roads.View() ?? [], _raids?.RaidView(_today) ?? [], Minors?.View() ?? [], Levies.View())
    {
        Crime = _raids?.Crime?.View() ?? [],
    };

    /// <summary>
    /// The caravans on the road today for dependents (<see cref="ILogisticsApi.Caravans"/>): each trip's sender, stops, guard, goods and road.
    /// </summary>
    public IReadOnlyList<RoadCaravan> RoadCaravans()
    {
        if (_raids is null) return [];

        var goods = _transit
            .GroupBy(t => t.Trip)
            .ToDictionary(g => g.Key, g => (IReadOnlyDictionary<string, double>)g
                .GroupBy(t => t.Good, StringComparer.Ordinal)
                .ToDictionary(e => e.Key, e => e.Sum(t => t.Amount), StringComparer.Ordinal));
        return [.. _raids.Roads.Caravans(_today).Select(c => new RoadCaravan(c.Trip, c.Source, _sent.FirstOrDefault(s => s.Trip.Id == c.Trip).From ?? "",
            c.Stops, c.Guarded, c.Guard, goods.GetValueOrDefault(c.Trip) ?? new Dictionary<string, double>(), c.Road?.Item1, c.Road?.Item2, c.Along,
            c.Toward, c.Fielded))];
    }

    /// <summary>
    /// The parties on the road today for dependents (<see cref="ILogisticsApi.Parties"/>).
    /// </summary>
    public IReadOnlyList<RoadParty> RoadParties() => _raids?.Roads.RoadParties(_today) ?? [];

    /// <summary>
    /// Fields a caravan or party for a dependent, or hands it back (<see cref="ILogisticsMod.Field"/>).
    /// </summary>
    public RoadResult Field(RoadUnit unit, long id, string modId, bool fielded) =>
        _raids?.Roads.Field(unit, id, modId, fielded) ?? RoadResult.NotOnRoad;

    /// <summary>
    /// Settles a fielded caravan's fights (<see cref="ILogisticsMod.SettleCaravan"/>).
    /// </summary>
    public RoadResult SettleCaravan(long trip, string modId, double guardShare, IReadOnlyDictionary<string, double> goodsLeft, string? takenBy) =>
        _raids?.Roads.SettleCaravan(trip, modId, guardShare, goodsLeft, takenBy, Math.Max(1, _today)) ?? RoadResult.NotOnRoad;

    /// <summary>
    /// Whether a party would attack a caravan on the road (<see cref="ILogisticsApi.Attacks"/>).
    /// </summary>
    public bool Attacks(long partyId, long trip) => _raids?.Roads.Attacks(partyId, trip) ?? false;

    /// <summary>
    /// Settles a fielded party's raid (<see cref="ILogisticsMod.SettleRaid"/>).
    /// </summary>
    public RoadResult SettleRaid(long id, string modId, bool won) => _raids?.Roads.SettleRaid(id, modId, won, Math.Max(1, _today)) ?? RoadResult.NotOnRoad;

    /// <summary>
    /// Settles a fielded party's fights (<see cref="ILogisticsMod.SettleParty"/>).
    /// </summary>
    public RoadResult SettleParty(long id, string modId, double share) => _raids?.Roads.SettleParty(id, modId, share) ?? RoadResult.NotOnRoad;

    /// <summary>
    /// Buys a contract against <paramref name="target"/> for the debug tools (<see cref="RaidRun.Contract"/>): a raid (<see cref="PartyKind.Contractor"/>),
    /// sabotage, a blockade or an assassination. Returns what was sent.
    /// </summary>
    public string Contract(PartyKind kind, string target) =>
        _raids is null ? "off-screen raids are off (setting \"Off-screen raids\")." : _raids.Contract(kind, target, Math.Max(1, _today));

    /// <summary>
    /// One day of the policy: its <see cref="StepCount"/> steps in order.
    /// </summary>
    void Day(int day)
    {
        for (int step = 0; step < StepCount; step++) Step(step, day);
    }

    /// <summary>
    /// How many steps a day has (<see cref="Step"/>); the game runs one a tick, so no tick carries a whole day.
    /// </summary>
    public const int StepCount = 4;

    /// <summary>
    /// One step of day <paramref name="day"/> (1 for the policy's first): the day's start (stock, arrivals, building, eating, squads, minors),
    /// signature goods, drill, raids and the forecast, then shipping and judging.
    /// </summary>
    public void Step(int step, int day)
    {
        switch (step)
        {
            case 0:
                Start(day);
                break;
            case 1:
                Signatures?.Day(day);
                break;
            case 2:
                Train(day);
                _raids?.Raids(day);
                Risk.Forget(day);
                Forecast();
                break;
            default:
                Ship(day);
                _raids?.Judge(day);
                NoticeHunger(day);
                Defenders.Guard(day);
                break;
        }
    }

    /// <summary>
    /// Each town's starving and could-flip state as last announced.
    /// </summary>
    readonly Dictionary<string, (bool Starving, bool CouldFlip)> _hungerShown = new(StringComparer.Ordinal);

    /// <summary>
    /// Announces each town whose starving or could-flip state changed today (<see cref="TownHungerChanged"/>), for news and rumours.
    /// </summary>
    void NoticeHunger(int day)
    {
        foreach (string node in StockNodes())
        {
            var now = (Hunger.TownStarving(node, day), _raids?.CouldFlip(node, day + 1) == true);
            if (_hungerShown.GetValueOrDefault(node) == now) continue;

            _hungerShown[node] = now;
            _network.Raise(new TownHungerChanged(_network.Hour, node, now.Item1, now.Item2));
        }
    }

    /// <summary>
    /// A town's food and starving state for the API.
    /// </summary>
    internal TownHunger TownHungerOf(string node) =>
        new(node, Hunger.TownFed(node, _today), Hunger.TownStarving(node, _today), _raids?.CouldFlip(node, _today + 1) == true);

    /// <summary>
    /// A faction's food and starving state for the API, with its starving towns.
    /// </summary>
    internal FactionHunger FactionHungerOf(string faction) =>
        new(faction, Hunger.FactionFed(faction, _today), Hunger.FactionStarving(faction, _today),
            [.. FactionNodes(faction).Where(n => Hunger.TownStarving(n, _today))]);

    /// <summary>
    /// The day's first step.
    /// </summary>
    void Start(int day)
    {
        if (day == 1) StartLedger();
        _madeGoods = MadeGoods();
        _homeGoods = _majors.ToDictionary(f => f, f => MadeGoods(FactionNodes(f)), StringComparer.Ordinal);
        _muster = _majors.ToDictionary(f => f, MusterNode, StringComparer.Ordinal);
        _today = day;
        _raids?.Move(day);
        CutOffEstates();
        CountMade();
        _review.Count(day);
        _raids?.Shocks(day);
        Grow();
        Arrive(day);
        Build();
        _review.Review(day);
        Eat();
        Defenders.Day();
        Levies.Day(day);
        Minors?.Day(day);
    }

    /// <summary>
    /// Notes what each major holds and awaits before the first day.
    /// </summary>
    void StartLedger()
    {
        foreach (string f in _majors)
        {
            foreach (var g in _network.Economy.Catalog.Goods) _ledger.Start(f, g.Id, Held(f, g.Id));
        }
    }

    /// <summary>
    /// What a faction holds and awaits of a good.
    /// </summary>
    double Held(string faction, string good) =>
        FactionNodes(faction).Where(n => Home(n) == n).Sum(n => _network.Economy.Amount(n, good) + Inbound(n, good) + Tomorrow(n, good));

    #region Forecast

    /// <summary>
    /// What each stock node will make tomorrow, by good, as of today's shipping (docs/balance-runner.md "Forecast").
    /// </summary>
    Dictionary<string, Dictionary<string, double>> _forecast = new(StringComparer.Ordinal);

    /// <summary>
    /// Forecasts tomorrow's output at every stock node: what its deposits dig (its estates' included, while they stand, are not penalized
    /// and their road is open) and what its facilities made today.
    /// </summary>
    void Forecast()
    {
        _forecast = new(StringComparer.Ordinal);
        foreach (string n in MajorNodes())
        {
            string home = Home(n);
            if (!_forecast.TryGetValue(home, out var goods)) _forecast[home] = goods = new(StringComparer.Ordinal);
            if (Digs(n))
            {
                foreach (var d in _network.Economy.Deposits(n))
                {
                    double yields = d.PerDay * (d.PerDay == EconomyCatalog.FoodYield ? FarmFactor : 1);
                    goods[d.Good] = goods.GetValueOrDefault(d.Good) + yields;
                }
            }

            foreach (var f in _network.Economy.Facilities(n).Where(f => f.MadeToday > 0))
            {
                string good = _network.Economy.Catalog.Facility(f.Type)!.Output;
                goods[good] = goods.GetValueOrDefault(good) + f.MadeToday;
            }
        }
    }

    /// <summary>
    /// Whether a node's deposits dig tomorrow: it stands, is not penalized and is not cut off from its parent.
    /// </summary>
    bool Digs(string node) =>
        _network.Node(node) is { State: NodeState.Standing } && !_network.IsPenalized(node) && !_network.Economy.IsCutOff(node);

    /// <summary>
    /// Units of a good a stock node will make tomorrow.
    /// </summary>
    internal double Tomorrow(string node, string good) => _forecast.GetValueOrDefault(Home(node))?.GetValueOrDefault(good) ?? 0;

    #endregion

    /// <summary>
    /// Adds the day's deposits to the ledger: what each standing node's deposits dug.
    /// </summary>
    void CountDug()
    {
        foreach (string n in MajorNodes())
        {
            if (Owner(n) is not { } owner || _network.Node(n) is not { State: NodeState.Standing } || _network.IsPenalized(n)) continue;

            foreach (var d in _network.Economy.Deposits(n)) _ledger.Dug(owner, d.Good, d.PerDay);
        }
    }

    /// <summary>
    /// Adds the day's output to the tallies.
    /// </summary>
    void CountMade()
    {
        CountDug();
        foreach (var f in _network.Economy.All)
        {
            if (f.MadeToday <= 0 || Owner(f.Node) is not { } owner || !_majors.Contains(owner)) continue;

            string good = _network.Economy.Catalog.Facility(f.Type)!.Output;
            var made = TallyOf(owner).Made;
            made[good] = made.GetValueOrDefault(good) + f.MadeToday;
            _ledger.Made(owner, good, f.MadeToday);
        }
    }

    /// <summary>
    /// Goods due today reach their node.
    /// </summary>
    void Arrive(int day)
    {
        _trips.Clear();
        foreach (var t in TakeDue(_transit, day, t => t.Day))
        {
            if (_raids?.Roads.Raided(t.Node, day) == true) _raids.CaravanStopped(t.Node, [Owner(t.Node)!], t.Amount);
            else if (t.Good.StartsWith(SignaturePrefix, StringComparison.Ordinal)) _signatures.Arrived(t.Trip, day);
            else _network.Economy.AddGoods(t.Node, t.Good, t.Amount);
        }
    }

    /// <summary>
    /// Takes the goods due by <paramref name="day"/> off the road. An arrival can send a caravan (a signature good reaching a faction that
    /// already holds one is sold on), so arrivals are handled from this list: a caravan sent meanwhile stays on the road for a later day.
    /// </summary>
    internal static List<T> TakeDue<T>(List<T> transit, int day, Func<T, int> due)
    {
        var arrived = transit.Where(t => due(t) <= day).ToList();
        transit.RemoveAll(t => due(t) <= day);
        return arrived;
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
            if (_planned.TryGetValue(faction, out var priced) && CheapOutput(faction, priced.Type)) _planned.Remove(faction);
            if (_planned.TryGetValue(faction, out var plan))
            {
                var result = plan.Convert is { } id
                    ? _network.Economy.ConvertFacility(id, plan.Type)
                    : Queue(plan.Node, plan.Type);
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
            if (_network.Economy.RebuildFacility(f.Id) != EconomyResult.Done) continue;

            TallyOf(faction).Rebuilt++;
            Signatures?.Rebuilt(f.Id, f.NodeId);
        }
    }

    /// <summary>
    /// Picks what <paramref name="faction"/> builds next: a kitchen when its people go short and its farms could feed one; else a facility to use a
    /// deposit of its own nothing eats; else the best end of a chain it lacks that trade can feed. Middle links are left to trade and to the
    /// 15-day review (<see cref="FacilityReview"/>).
    /// </summary>
    void Plan(string faction)
    {
        if (WantsKitchen(faction) && (PlanNew(faction, Kitchen) || PlanIdleToKitchen(faction))) return;

        foreach (string type in DepositEaters(faction))
        {
            if (PlanNew(faction, type)) return;
        }

        foreach (string type in Missing(faction))
        {
            if (PlanNew(faction, type)) return;
        }
    }

    /// <summary>
    /// For the raw good a faction's deposits make the most of beyond what its facilities can eat (at least <see cref="UnusedDeposit"/> a day; food is
    /// left to kitchens, breweries and trade), the facility types that would eat it, by <see cref="Rank"/>.
    /// </summary>
    IEnumerable<string> DepositEaters(string faction)
    {
        var nodes = FactionNodes(faction);
        var home = _homeGoods.GetValueOrDefault(faction) ?? [];
        var eats = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var f in nodes.SelectMany(n => _network.Economy.Facilities(n)).Where(f => f.State != FacilityState.Wrecked))
        {
            var type = _network.Economy.Catalog.Facility(f.ConvertingTo ?? f.Type)!;
            foreach (var input in type.Inputs)
            {
                var option = input.Options.FirstOrDefault(o => home.Contains(o.Good)) ?? input.Options[0];
                eats[option.Good] = eats.GetValueOrDefault(option.Good) + type.CapPerDay * option.PerOutput;
            }
        }

        var unused = nodes.SelectMany(n => _network.Economy.Deposits(n))
            .Where(d => double.IsInfinity(FoodPer(d.Good)))
            .GroupBy(d => d.Good)
            .Select(g => (Good: g.Key, Spare: g.Sum(d => d.PerDay) - eats.GetValueOrDefault(g.Key)))
            .Where(g => g.Spare >= UnusedDeposit)
            .OrderByDescending(g => g.Spare)
            .ThenBy(g => g.Good, StringComparer.Ordinal)
            .FirstOrDefault();
        if (unused.Good is null) return [];

        return Rank.Select(EconomyCatalog.Id).Where(t => Eats(t, unused.Good) && Feedable(t, faction) && !CheapOutput(faction, t));
    }

    /// <summary>
    /// A good sells cheap when some trade partner with it to spare asks less than this share of its catalogue price, which it does once it
    /// holds twice what it wants.
    /// </summary>
    public const double CheapShare = 0.5;

    /// <summary>
    /// What <paramref name="faction"/> would pay for a unit of <paramref name="good"/> from another faction: the lowest price asked at a node of a
    /// faction it trades with that holds more than it wants; four times the catalogue price when none has any to spare.
    /// </summary>
    internal double MarketPrice(string faction, string good)
    {
        var asks = MajorNodes()
            .Where(n => Owner(n) != faction && Relation(faction, Owner(n)!) > 0 && _network.Economy.Amount(n, good) - Wanted(n, good) > 1)
            .Select(n => Price(n, good))
            .ToList();
        return asks.Count > 0 ? asks.Min() : (_network.Economy.Catalog.Good(good)?.Cats ?? 0) * MostNeed;
    }

    /// <summary>
    /// Whether <paramref name="good"/> sells cheap to <paramref name="faction"/> (<see cref="CheapShare"/>).
    /// </summary>
    internal bool Cheap(string faction, string good) =>
        MarketPrice(faction, good) < CheapShare * (_network.Economy.Catalog.Good(good)?.Cats ?? 0);

    /// <summary>
    /// Whether a market-aware faction would rather buy what a facility of <paramref name="type"/> makes than build it (never a kitchen: food
    /// stays home-grown).
    /// </summary>
    internal bool CheapOutput(string faction, string type) =>
        MarketAware && type != Kitchen && Cheap(faction, _network.Economy.Catalog.Facility(type)!.Output);

    /// <summary>
    /// Units a day of a raw good a faction digs beyond its facilities' appetite that make it build an eater: a mine's output.
    /// </summary>
    const double UnusedDeposit = 4;

    /// <summary>
    /// Starts or plans a facility of <paramref name="type"/> at a node, new or (with <paramref name="convert"/>) by converting that facility; whether
    /// it started or was planned (a faction plans one at a time).
    /// </summary>
    internal bool Start(string faction, string node, string type, long? convert)
    {
        if (_planned.ContainsKey(faction)) return false;

        var result = convert is { } id ? _network.Economy.ConvertFacility(id, type) : Queue(node, type);
        if (result == EconomyResult.Done) TallyOf(faction).Built++;
        if (result == EconomyResult.NotEnoughGoods) _planned[faction] = (node, type, convert);
        return result is EconomyResult.Done or EconomyResult.NotEnoughGoods;
    }

    /// <summary>
    /// Starts a new facility at a node (<see cref="Economy.QueueFacility"/>); a signature good at work there may cut its cost and days.
    /// </summary>
    EconomyResult Queue(string node, string type)
    {
        var result = _network.Economy.QueueFacility(node, type);
        if (result == EconomyResult.Done) Signatures?.Built(node, type);
        return result;
    }

    /// <summary>
    /// The input a facility is shortest of at its node: building materials when it is neglected, else the input whose best option the node holds
    /// the fewest days of.
    /// </summary>
    internal string ShortInput(string node, FacilityInfo facility)
    {
        if (facility.Neglected) return EconomyCatalog.Bmat;

        var type = _network.Economy.Catalog.Facility(facility.Type)!;
        return type.Inputs
            .Select(i => i.Options
                .Select(o => (o.Good, Days: (_network.Economy.Amount(node, o.Good) + Inbound(node, o.Good)) / (o.PerOutput * type.CapPerDay)))
                .OrderByDescending(o => o.Days)
                .First())
            .OrderBy(o => o.Days)
            .First().Good;
    }

    /// <summary>
    /// Whether some node the faction trades with holds more of a good than it wants: trade could fill a shortage of it.
    /// </summary>
    internal bool OnOffer(string faction, string good) => MajorNodes().Any(n =>
        Relation(faction, Owner(n)!) >= 0 && _network.Economy.Amount(n, good) - Wanted(n, good) > 1);

    /// <summary>
    /// Units of a good a node wants to hold in all, as of the last shipping.
    /// </summary>
    internal double Wanted(string node, string good) => _wanted.GetValueOrDefault((Home(node), good));

    /// <summary>
    /// Whether a facility type takes <paramref name="good"/> as one of its inputs.
    /// </summary>
    internal bool Eats(string type, string good) =>
        _network.Economy.Catalog.Facility(type)!.Inputs.Any(i => i.Options.Any(o => o.Good == good));

    /// <summary>
    /// Whether a faction's kitchens can't feed its people and squads while its food deposits, less what its breweries brew, would feed one more.
    /// </summary>
    bool WantsKitchen(string faction) => KitchensWanted(faction) > 0;

    /// <summary>
    /// The kitchens a faction lacks to feed its people and squads, as many as its food deposits, less what its breweries brew, can keep at least half
    /// busy.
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
        double room = Math.Floor((raw - brewing - kitchens) / EconomyCatalog.KitchenCap + HalfKitchen);
        return (int)Math.Max(0, Math.Min(shortBy, room));
    }

    /// <summary>
    /// A kitchen is worth building once the spare raw food would keep it half busy.
    /// </summary>
    const double HalfKitchen = 0.5;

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
            var result = Queue(node, type);
            if (result == EconomyResult.Done) TallyOf(faction).Built++;
            if (result == EconomyResult.NotEnoughGoods) _planned[faction] = (node, type, null);
            if (result is EconomyResult.Done or EconomyResult.NotEnoughGoods) return true;
        }

        return false;
    }

    /// <summary>
    /// The kitchen's facility type.
    /// </summary>
    internal static readonly string Kitchen = EconomyCatalog.Id("kitchen");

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
    /// The ownable nodes a faction holds, by id.
    /// </summary>
    internal List<string> FactionNodes(string faction) =>
        [.. _network.Nodes().Where(n => n.Owner == faction && n.Kind == NodeKind.Ownable).Select(n => n.Id)];

    /// <summary>
    /// The chain ends (<see cref="Ends"/>) <paramref name="faction"/> has no facility for and trade can feed, best first.
    /// </summary>
    IEnumerable<string> Missing(string faction)
    {
        var have = FactionNodes(faction).SelectMany(n => _network.Economy.Facilities(n)).Select(f => f.ConvertingTo ?? f.Type)
            .ToHashSet(StringComparer.Ordinal);
        return Ends.Select(EconomyCatalog.Id).Where(t => !have.Contains(t) && Feedable(t, faction) && !CheapOutput(faction, t));
    }

    /// <summary>
    /// Where building goes first: towns, then military bases, then the rest.
    /// </summary>
    internal int Preference(string nodeId) => _network.TryGet(nodeId, out var n) ? n.Seed.Site switch
    {
        TownType.Town => 0,
        TownType.Military => 1,
        _ => 2,
    } : 3;

    /// <summary>
    /// Whether every input of <paramref name="type"/> has an option some deposit or facility makes in a faction <paramref name="faction"/> trades
    /// with.
    /// </summary>
    internal bool Feedable(string type, string faction) =>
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
        foreach (string node in StockNodes())
        {
            double need = Feeds(node) * FoodPerHead;
            if (need <= 0) continue;

            double eaten = Math.Min(need, _network.Economy.Amount(node, EconomyCatalog.Food));
            if (eaten > 0) _network.Economy.TakeGoods(node, EconomyCatalog.Food, eaten);
            var tally = TallyOf(Owner(node)!);
            tally.FoodNeeded += need;
            tally.FoodEaten += eaten;
            Hunger.Ate(node, Owner(node)!, _today, need, eaten);
        }
    }

    /// <summary>
    /// The node a faction musters its squads at: its military base or town with the most people.
    /// </summary>
    string? MusterNode(string faction) => _network.Nodes()
        .Where(n => n.Owner == faction && n.Kind == NodeKind.Ownable)
        .Select(n => n.Id)
        .Where(n => Home(n) == n)
        .OrderBy(n => Preference(n) <= 1 ? 0 : 1)
        .ThenByDescending(n => _network.Squads.People(n).Count)
        .ThenBy(n => n, StringComparer.Ordinal)
        .FirstOrDefault();

    /// <summary>
    /// Levies drill: recruits may become veterans and veterans elites each day. Drink buys one recruit up to veteran a day at each muster.
    /// </summary>
    void Train(int day)
    {
        foreach (long id in _gear.Keys)
        {
            if (_network.Squads.Find(id) is not { } p || p.Tier == Tier.Elite) continue;

            double chance = (p.Tier == Tier.Recruit ? DrillVeteran : DrillElite) * (Signatures?.DrillFactor(p.NodeId) ?? 1);
            if (Rng.Float(Rng.Hash(7, (ulong)id, RngPurpose.Test, (ulong)day)) < chance) _network.Squads.SetTier(id, p.Tier + 1);
        }

        foreach (string faction in _majors) BuyVeteran(faction);
    }

    /// <summary>
    /// Spends drink at one of the faction's towns on one recruit levy there.
    /// </summary>
    void BuyVeteran(string faction)
    {
        var recruit = StockNodes()
            .Where(n => Owner(n) == faction && _network.Economy.Amount(n, EconomyCatalog.Id("drink")) >= VeteranDrink)
            .SelectMany(n => _network.Squads.People(n))
            .Where(p => p.SquadType == Levy && p.Tier == Tier.Recruit)
            .OrderBy(p => p.Id)
            .FirstOrDefault();
        if (recruit is null || _network.Economy.TakeGoods(recruit.NodeId, EconomyCatalog.Id("drink"), VeteranDrink) != EconomyResult.Done) return;

        _network.Squads.SetTier(recruit.Id, Tier.Veteran);
        TallyOf(faction).Bought++;
    }

    #endregion

    #region Shipping

    /// <summary>
    /// Units of a good a node wants to hold in all, counting every tier up to <see cref="Tier"/>: lower tiers are filled first across all nodes
    /// (1 food for 3 days, 2 upkeep building materials, 3 kitchen food, rebuild food and a planned kitchen's goods, 4 other inputs by
    /// <see cref="Rank"/>, 4.95 another planned building's goods (<see cref="PlanTier"/>), 6 a muster's food and gear, 7 its drink, 8 food for the rest of the week).
    /// </summary>
    readonly record struct Want(string Node, string Good, double Upto, double Tier);

    /// <summary>
    /// The tier from which a want is a top-up: a node sells anything it holds above its wants below this tier.
    /// </summary>
    const double SellAbove = 5;

    /// <summary>
    /// Wants of this tier or higher (muster goods, drink, top-ups) travel at most <see cref="ShortHaul"/> road days.
    /// </summary>
    const double NearTier = 6;

    /// <summary>
    /// Road days a want of <see cref="NearTier"/> or higher travels at most.
    /// </summary>
    public const int ShortHaul = 6;

    /// <summary>
    /// Units each node wants to hold in all, by node and good, as of today's shipping.
    /// </summary>
    Dictionary<(string Node, string Good), double> _wanted = [];

    /// <summary>
    /// Fills every node's wants: first a starving town's food (<see cref="Hunger"/>), from its own faction and then by barter; then its own
    /// faction's surplus (free) moves to the wants below <see cref="SellAbove"/>, so a faction serves its own towns before it sells; then tier by tier, own faction first, then by barter from other factions at the seller's price
    /// (<see cref="Barter"/>). The goods arrive after the road's days.
    /// </summary>
    void Ship(int day)
    {
        var nodes = StockNodes().ToList();
        var wants = nodes.SelectMany(Wants).ToList();
        _wanted = wants.GroupBy(w => (w.Node, w.Good)).ToDictionary(g => g.Key, g => g.Max(w => w.Upto));
        var surplus = nodes.ToDictionary(n => n, n => Surplus(n, wants, forSale: false), StringComparer.Ordinal);
        var forSale = nodes.ToDictionary(n => n, n => Surplus(n, wants, forSale: true), StringComparer.Ordinal);
        _short = Shortages(wants);
        Reprice(nodes, day);
        var tiers = wants.GroupBy(w => w.Tier).OrderBy(g => g.Key).ToList();
        var hungry = wants.Where(w => w.Good == EconomyCatalog.Food && Hunger.TownStarving(w.Node, _today)).OrderBy(w => w.Tier).ToList();
        FillTier(day, hungry, nodes, surplus, forSale, ownOnly: true);
        FillTier(day, hungry, nodes, surplus, forSale, ownOnly: false);
        foreach (var tier in tiers.Where(t => t.Key < SellAbove)) FillTier(day, tier, nodes, surplus, forSale, ownOnly: true);
        foreach (var tier in tiers)
        {
            FillTier(day, tier, nodes, surplus, forSale, ownOnly: true);
            FillTier(day, tier, nodes, surplus, forSale, ownOnly: false);
        }
    }

    /// <summary>
    /// Fills one tier's wants from the faction's own nodes (<paramref name="ownOnly"/>) or by barter.
    /// </summary>
    void FillTier(int day, IEnumerable<Want> tier, List<string> nodes, Dictionary<string, Dictionary<string, double>> surplus,
        Dictionary<string, Dictionary<string, double>> forSale, bool ownOnly)
    {
        foreach (var w in tier)
        {
            double want = w.Upto - _network.Economy.Amount(w.Node, w.Good) - Inbound(w.Node, w.Good) - Tomorrow(w.Node, w.Good);
            if (want > 0.5) Fill(day, w, want, nodes, ownOnly ? surplus : forSale, ownOnly ? forSale : surplus, ownOnly);
        }
    }

    /// <summary>
    /// What a node wants to hold, tier by tier (<see cref="Want"/>): food, upkeep, its facilities' inputs for a few days (the option its own faction
    /// makes, else one any major makes; none for a facility whose other input can't be had), a planned building's goods, and at a muster food, gear
    /// and drink.
    /// </summary>
    List<Want> Wants(string node)
    {
        var parts = new List<(string Good, double Amount, double Tier)>();
        var members = Members(node);
        double daily = Feeds(node) * FoodPerHead;
        parts.Add((EconomyCatalog.Food, daily * 3, 1));
        parts.Add((EconomyCatalog.Food, daily * (FoodDays - 3), 8));
        foreach (string member in members) FacilityWants(member, parts);
        foreach (string member in members.Where(m => _network.Economy.Facilities(m).Any(f => f.State == FacilityState.Wrecked)))
            parts.Add((EconomyCatalog.Food, EconomyCatalog.Rebuild.Food, 3));
        foreach (var plan in _planned.Values.Where(p => Home(p.Node) == node))
        {
            double tier = plan.Type == Kitchen ? 3 : PlanTier;
            var cost = plan.Convert is null ? _network.Economy.Catalog.BuildFor(plan.Type) : _network.Economy.Catalog.ConvertFor(plan.Type);
            foreach (var (good, amount) in cost.Goods()) parts.Add((good, amount + BuildMargin, tier));
        }

        if (Owner(node) is { } squadOwner && _majors.Contains(squadOwner)) Levies.Wants(node, squadOwner, parts);
        Defenders.Wants(node, parts);
        if (Owner(node) is { } owner && _muster.GetValueOrDefault(owner) == node)
        {
            Reserve(owner, parts);
        }

        return Cumulative(node, parts);
    }

    /// <summary>
    /// A unit over a planned building's goods: shipping skips a want under half a unit, which could leave a build just short for good.
    /// </summary>
    const double BuildMargin = 1;

    /// <summary>
    /// A node's facilities' inputs and upkeep, by tier.
    /// </summary>
    void FacilityWants(string node, List<(string Good, double Amount, double Tier)> parts)
    {
        var home = Owner(node) is { } o ? _homeGoods.GetValueOrDefault(o) ?? [] : [];
        foreach (var f in _network.Economy.Facilities(node).Where(f => f.State != FacilityState.Wrecked))
        {
            var type = _network.Economy.Catalog.Facility(f.ConvertingTo ?? f.Type)!;
            foreach (var (good, amount) in _network.Economy.Catalog.UpkeepFor(type.Id)) parts.Add((good, amount, 2));

            var options = type.Inputs.Select(input => input.Options.FirstOrDefault(o => home.Contains(o.Good))
                ?? input.Options.FirstOrDefault(o => Made(o.Good))
                ?? input.Options[0]).ToList();
            if (options.Any(o => !Obtainable(node, o.Good))) continue;

            double tier = type.Id == Kitchen ? 3 : 4 + Array.IndexOf(Rank, Short(type.Id)) / 100.0;
            foreach (var option in options) parts.Add((option.Good, type.CapPerDay * option.PerOutput * InputDays, tier));
        }
    }

    /// <summary>
    /// Whether a node holds or awaits some of a good, or some major makes it: inputs for a facility are asked for only when all of them can be had.
    /// </summary>
    bool Obtainable(string node, string good) =>
        _network.Economy.Amount(node, good) + Inbound(node, good) > 0.5 || Made(good);

    /// <summary>
    /// The tier of a muster's reserve: kept from other factions, not from its own.
    /// </summary>
    const double ReserveTier = 4.9;

    /// <summary>
    /// The tier of the goods for the building a faction is gathering for (other than a kitchen): after other inputs and the reserve, but below
    /// <see cref="SellAbove"/>, so the faction never sells them to fill others' wants first.
    /// </summary>
    const double PlanTier = 4.95;

    /// <summary>
    /// What a muster keeps back for the faction's next builds (the kitchens it wants and the chain ends it lacks, less the one it is gathering
    /// for), so it never trades its building goods away to other factions (<see cref="ReserveTier"/>).
    /// </summary>
    void Reserve(string faction, List<(string Good, double Amount, double Tier)> parts)
    {
        int builds = KitchensWanted(faction) + Missing(faction).Count() - (_planned.ContainsKey(faction) ? 1 : 0);
        if (builds <= 0) return;

        parts.Add((EconomyCatalog.Bmat, builds * EconomyCatalog.Build.Bmat, ReserveTier));
        parts.Add((EconomyCatalog.Plating, builds * EconomyCatalog.Build.Plating, ReserveTier));
        int kitchens = KitchensWanted(faction) - (_planned.TryGetValue(faction, out var plan) && plan.Type == Kitchen ? 1 : 0);
        if (kitchens > 0) parts.Add((EconomyCatalog.Electronics, kitchens * EconomyCatalog.ProcessedElectronics, ReserveTier));
    }

    /// <summary>
    /// A node's wants with each tier's amount added to the lower tiers' of the same good.
    /// </summary>
    static List<Want> Cumulative(string node, List<(string Good, double Amount, double Tier)> parts)
    {
        var running = new Dictionary<string, double>(StringComparer.Ordinal);
        var wants = new List<Want>();
        foreach (var part in parts.OrderBy(p => p.Tier))
        {
            running[part.Good] = running.GetValueOrDefault(part.Good) + part.Amount;
            wants.Add(new Want(node, part.Good, running[part.Good], part.Tier));
        }

        return wants;
    }

    /// <summary>
    /// What a node can spare, by good: its stock above what it wants below <see cref="SellAbove"/> (for its own faction, not counting the muster's
    /// reserve; <paramref name="forSale"/>, counting it).
    /// </summary>
    Dictionary<string, double> Surplus(string node, List<Want> wants, bool forSale)
    {
        double below = forSale ? SellAbove : ReserveTier;
        var keep = wants.Where(w => w.Node == node && w.Tier < below).GroupBy(w => w.Good).ToDictionary(g => g.Key, g => g.Max(w => w.Upto));
        return _network.Economy.Goods(node)
            .Select(g => (g.Key, Spare: g.Value - keep.GetValueOrDefault(g.Key)))
            .Where(g => g.Spare > 0.5)
            .ToDictionary(g => g.Key, g => g.Spare, StringComparer.Ordinal);
    }

    /// <summary>
    /// The goods each faction's own nodes lack below <see cref="SellAbove"/>, as of today's shipping: never offered in payment.
    /// </summary>
    HashSet<(string Faction, string Good)> _short = [];

    /// <summary>
    /// The goods each faction's nodes together hold and await less of than they want below <see cref="SellAbove"/> (food: than the week's food they
    /// want): a good one node lacks and another spares moves within the faction, so it isn't short.
    /// </summary>
    HashSet<(string Faction, string Good)> Shortages(List<Want> wants) =>
    [
        .. wants
            .Where(w => w.Tier < SellAbove || w.Good == EconomyCatalog.Food)
            .GroupBy(w => (w.Node, w.Good))
            .Select(g => (Faction: Owner(g.Key.Node)!, g.Key.Good, Wanted: g.Max(w => w.Upto)))
            .GroupBy(n => (n.Faction, n.Good))
            .Where(g => g.Sum(n => n.Wanted) > Held(g.Key.Faction, g.Key.Good) + 0.5)
            .Select(g => g.Key),
    ];

    /// <summary>
    /// Units of a good on the way to a node.
    /// </summary>
    internal double Inbound(string node, string good)
    {
        string home = Home(node);
        return _transit.Where(t => t.Node == home && t.Good == good).Sum(t => t.Amount);
    }

    /// <summary>
    /// Ships up to <paramref name="want"/> of a good to a node from the best sources (nothing to or from a besieged town): its own faction's nearest first; then (unless
    /// <paramref name="ownOnly"/>) other factions' that don't lack it themselves, cheapest delivered first, each paid by barter. A near-tier want skips sources past
    /// <see cref="ShortHaul"/>. <paramref name="other"/> is the other surplus table, kept in step.
    /// </summary>
    void Fill(int day, Want w, double want, List<string> nodes, Dictionary<string, Dictionary<string, double>> surplus,
        Dictionary<string, Dictionary<string, double>> other, bool ownOnly)
    {
        if (_raids?.Besieged(w.Node) == true) return;

        string buyer = Owner(w.Node)!;
        var sources = nodes
            .Where(n => n != w.Node && surplus[n].GetValueOrDefault(w.Good) > 0.5 && _raids?.Besieged(n) != true)
            .Select(n => (Node: n, Relation: Relation(buyer, Owner(n)!)))
            .Where(s => (s.Relation == 0) == ownOnly)
            .Where(s => s.Relation == 0 || !_short.Contains((Owner(s.Node)!, w.Good)))
            .Select(s => (s.Node, s.Relation, Days: TravelDays(s.Node, w.Node)))
            .Where(s => w.Tier < NearTier || s.Days <= ShortHaul)
            .OrderBy(s => s.Relation == 0 ? 0 : Price(s.Node, w.Good))
            .ThenBy(s => s.Days)
            .ThenBy(s => s.Node, StringComparer.Ordinal)
            .ToList();
        foreach (var source in sources)
        {
            if (want <= 0.5) return;

            double sent = Math.Min(Math.Min(want, surplus[source.Node][w.Good]), Room(source.Node, w.Node, source.Relation));
            if (sent > 0.5 && source.Relation > 0) sent = Barter(day, w.Node, source.Node, w.Good, sent, surplus);
            if (sent <= 0.5 || _network.Economy.TakeGoods(source.Node, w.Good, sent) != EconomyResult.Done) continue;

            surplus[source.Node][w.Good] -= sent;
            if (other[source.Node].ContainsKey(w.Good)) other[source.Node][w.Good] -= sent;
            want -= sent;
            Send(day, source.Node, w.Node, w.Good, sent, source.Relation);
        }
    }

    #endregion

    #region Regional prices

    /// <summary>
    /// What a good would fetch elsewhere, by stock node and good, as of today's shipping: the best other node's own-use price for it, times the share
    /// expected to arrive there, less the escort's food on the way (<see cref="Reprice"/>).
    /// </summary>
    Dictionary<(string Node, string Good), double> _regional = [];

    /// <summary>
    /// The roads' interceptions, which set the share of a shipment expected to arrive.
    /// </summary>
    internal RoadRisk Risk { get; } = new();

    /// <summary>
    /// Prices every good at every stock node by the whole network (spatial price equilibrium): a node values a good at what its marginal unit
    /// would fetch. Each other node would pay its own-use price, times the share expected to arrive (<see cref="RoadRisk.Arrives"/>), less the
    /// escort's upkeep (<see cref="Carry"/>), for as many units as it lacks. A node with none to spare values the good at the best of these; a node
    /// with some to spare fills the best buyers first, and its last unit fetches what the buyer it reaches pays, or only its own-use price when
    /// its surplus is more than every better buyer lacks. So a seller asks what its buyers would give, a glut stays cheap, and a node that doesn't
    /// use a good still knows what its neighbours would pay for it.
    /// </summary>
    void Reprice(List<string> nodes, int day)
    {
        var goods = _network.Economy.Catalog.Goods.Select(g => g.Id).ToList();
        var local = nodes.SelectMany(n => goods.Select(g => (n, g))).ToDictionary(k => k, k => LocalPrice(k.n, k.g));
        var lacks = nodes.SelectMany(n => goods.Select(g => (n, g))).ToDictionary(k => k, k => Math.Max(0, -Spare(k.n, k.g)));
        var regional = new Dictionary<(string Node, string Good), double>();
        foreach (string from in nodes)
        {
            var reach = nodes.Where(n => n != from)
                .Select(to => (To: to, Arrives: Risk.Arrives(Path(from, to), TravelDays(from, to), day), Carry: Carry(from, to)))
                .ToList();
            foreach (string good in goods)
            {
                var buyers = reach.Select(r => (Fetch: local[(r.To, good)] * r.Arrives - r.Carry, Lacks: lacks[(r.To, good)]));
                double value = Marginal(local[(from, good)], Math.Max(0, Spare(from, good)), buyers);
                if (value > local[(from, good)]) regional[(from, good)] = value;
            }
        }

        _regional = regional;
    }

    /// <summary>
    /// What a node's marginal unit fetches: with nothing to spare, the best buyer's price; else the price of the buyer its spare units reach
    /// when sold to the best buyers first, or <paramref name="own"/> when they are more than every buyer paying more lacks.
    /// </summary>
    static double Marginal(double own, double spare, IEnumerable<(double Fetch, double Lacks)> buyers)
    {
        double left = spare;
        foreach (var buyer in buyers.Where(b => b.Fetch > own).OrderByDescending(b => b.Fetch))
        {
            if (left <= 0) return buyer.Fetch;

            left -= buyer.Lacks;
            if (left <= 0) return buyer.Fetch;
        }

        return own;
    }

    /// <summary>
    /// What a node holds and awaits of a good above what it wants (negative: what it lacks, less what it makes tomorrow).
    /// </summary>
    double Spare(string node, string good)
    {
        double spare = _network.Economy.Amount(node, good) + Inbound(node, good) - Wanted(node, good);
        return spare >= 0 ? spare : Math.Min(0, spare + Tomorrow(node, good));
    }

    /// <summary>
    /// The escort's upkeep a unit carries from <paramref name="from"/> to <paramref name="to"/>, in cats: a weak caravan's heads eat
    /// <see cref="FoodPerHead"/> a day on the road, shared by a full load.
    /// </summary>
    double Carry(string from, string to)
    {
        double food = SquadRoles.Spec(SquadRole.WeakCaravan).Heads * FoodPerHead * TravelDays(from, to);
        return food * (_network.Economy.Catalog.Good(EconomyCatalog.Food)?.Cats ?? 0) / CaravanLoad;
    }

    #endregion

    #region Barter

    /// <summary>
    /// What a good is worth to each node beyond its catalogue price, by good: a signature good is worth what it would deliver there now.
    /// </summary>
    readonly Dictionary<string, Func<string, double>> _worth = new(StringComparer.Ordinal);

    /// <summary>
    /// Values <paramref name="good"/> at each node by <paramref name="worth"/> (cats for what it would deliver at that node now) instead of by its
    /// price and the node's need: e.g. a good that brings back missing workers is worth their replacement cost where workers are missing, 0 where
    /// none are.
    /// </summary>
    public void SetWorth(string good, Func<string, double> worth) => _worth[good] = worth;

    /// <summary>
    /// What a node pays or asks for one unit of a good, in cats: the more of its own use (<see cref="LocalPrice"/>) and what it would fetch at
    /// another node once there (<see cref="Reprice"/>), or its worth there (<see cref="SetWorth"/>). The same number prices the good for the player
    /// at that node.
    /// </summary>
    public double Price(string node, string good)
    {
        if (_worth.TryGetValue(good, out var worth)) return worth(node);

        return Math.Max(LocalPrice(node, good), _regional.GetValueOrDefault((Home(node), good)));
    }

    /// <summary>
    /// What a good is worth to a node for its own use: its catalogue price times the node's need for it (<see cref="Need"/>).
    /// </summary>
    double LocalPrice(string node, string good)
    {
        double cats = _network.Economy.Catalog.Good(good)?.Cats ?? 0;
        double held = _network.Economy.Amount(node, good) + Inbound(node, good);
        return cats * Need(held, Wanted(node, good));
    }

    /// <summary>
    /// The lowest and highest need: a good piled far past what a node wants sells at a quarter of its price, one it has none of costs four times.
    /// </summary>
    public const double LeastNeed = 0.25, MostNeed = 4;

    /// <summary>
    /// The need for a good a node doesn't use: it can only sell it on.
    /// </summary>
    public const double ResaleNeed = 0.5;

    /// <summary>
    /// A node's need for a good: what it wants over what it holds, between <see cref="LeastNeed"/> and <see cref="MostNeed"/>
    /// (<see cref="ResaleNeed"/> for a good it doesn't want).
    /// </summary>
    public static double Need(double held, double wanted)
    {
        if (wanted <= 0) return ResaleNeed;
        if (held <= 0) return MostNeed;
        return Math.Clamp(wanted / held, LeastNeed, MostNeed);
    }

    /// <summary>
    /// Pays for up to <paramref name="sent"/> of a good from another faction's node in goods the buyer's faction can spare, chosen by what the seller
    /// values most against what the buyer gives up; returns how much is paid for (0 when the buyer can't pay or wouldn't gain by its own prices).
    /// </summary>
    double Barter(int day, string node, string seller, string good, double sent, Dictionary<string, Dictionary<string, double>> surplus)
    {
        string buyer = Owner(node)!;
        double ask = Price(seller, good);
        double owed = sent * ask;
        if (owed <= 0) return sent;

        var payment = Payment(buyer, seller, good, owed, surplus);
        double paid = payment.Sum(p => p.Units * Price(seller, p.Good));
        double bought = sent * Math.Min(1, paid / owed);
        double cost = payment.Sum(p => p.Units * Price(p.Node, p.Good));
        if (bought <= 0.5 || cost >= bought * Price(node, good)) return 0;

        foreach (var p in payment) Pay(day, p.Node, seller, p.Good, p.Units, surplus);
        var tally = TallyOf(buyer);
        tally.Gave += cost;
        tally.Got += bought * Price(node, good);
        return bought;
    }

    /// <summary>
    /// The goods a faction's nodes can spare to pay <paramref name="owed"/> cats to a seller (none its own nodes lack), best trade first (seller's
    /// price over payer's).
    /// </summary>
    List<(string Node, string Good, double Units)> Payment(string buyer, string seller, string good, double owed,
        Dictionary<string, Dictionary<string, double>> surplus)
    {
        var offers = FactionNodes(buyer)
            .Where(surplus.ContainsKey)
            .SelectMany(n => surplus[n].Where(g => g.Key != good && g.Value > 0.5 && !_short.Contains((buyer, g.Key)))
                .Select(g => (Node: n, Good: g.Key, Units: g.Value)))
            .Select(o => (o.Node, o.Good, o.Units, Theirs: Price(seller, o.Good), Ours: Price(o.Node, o.Good)))
            .Where(o => o.Theirs > 0)
            .OrderByDescending(o => o.Theirs / Math.Max(o.Ours, 0.01))
            .ThenBy(o => o.Node, StringComparer.Ordinal)
            .ThenBy(o => o.Good, StringComparer.Ordinal);
        var payment = new List<(string, string, double)>();
        foreach (var o in offers)
        {
            if (owed <= 0.01) break;

            double units = Math.Min(o.Units, owed / o.Theirs);
            payment.Add((o.Node, o.Good, units));
            owed -= units * o.Theirs;
        }

        return payment;
    }

    /// <summary>
    /// Ships one part of a payment to the seller.
    /// </summary>
    void Pay(int day, string from, string seller, string good, double units, Dictionary<string, Dictionary<string, double>> surplus)
    {
        if (_network.Economy.TakeGoods(from, good, units) != EconomyResult.Done) return;

        surplus[from][good] -= units;
        _transit.Add((day + TravelDays(from, seller), seller, good, units, ++_lastTrip));
        _ledger.Traded(Owner(from)!, Owner(seller)!, good, units, units);
    }

    #endregion

    #region Shipping on the road

    /// <summary>
    /// Towns one caravan stops at, at most.
    /// </summary>
    public const int MaxStops = 4;

    /// <summary>
    /// Road days a town may lie from a caravan's other stops to be added to its round.
    /// </summary>
    public const int StopRange = 2;

    /// <summary>
    /// Units a node can still load today for <paramref name="to"/>: the room on the caravan that stops there or can add it to its round, else a
    /// guarded caravan's load when the node has a caravan left (a caravan loaded past a weak one's load travels guarded).
    /// </summary>
    double Room(string from, string to, int relation)
    {
        var trips = _trips.GetValueOrDefault(from) ?? [];
        double most = GuardedLoad * LoadFactor(from);
        if (TripFor(trips, to, relation, most) is { } trip) return most - trip.Load;
        return trips.Count < CaravansPerDay ? most : 0;
    }

    /// <summary>
    /// The factor on the loads of caravans leaving a node (Garru packs, guild caravans).
    /// </summary>
    double LoadFactor(string from) => Signatures?.LoadFactor(from) ?? 1;

    /// <summary>
    /// The factor on the pace of caravans leaving a node (fog guides).
    /// </summary>
    double PaceFactor(string from) => Signatures?.SpeedFactor(from) ?? 1;

    /// <summary>
    /// Today's caravan that stops at <paramref name="to"/>, else one with room under <paramref name="most"/>, the same kind of buyer, a free
    /// stop and a stop within <see cref="StopRange"/> road days of <paramref name="to"/>.
    /// </summary>
    Trip? TripFor(List<Trip> trips, string to, int relation, double most) =>
        trips.FirstOrDefault(t => t.Stops.Contains(to))
        ?? trips.FirstOrDefault(t => t.Stops.Count is > 0 and < MaxStops && t.Relation == relation && t.Load < most
            && t.Stops.Any(s => Days(s, to) <= StopRange));

    /// <summary>
    /// Whether a node holds <paramref name="food"/> above what it wants, to send with a party.
    /// </summary>
    internal bool CanProvision(string node, double food) => Spare(node, EconomyCatalog.Food) >= food;

    /// <summary>
    /// Takes <paramref name="food"/> from a node's stores for a party it sends, when it holds that much above what it wants; false (nothing
    /// taken) when it can't spare it.
    /// </summary>
    internal bool Provision(string node, double food)
    {
        if (Spare(node, EconomyCatalog.Food) < food) return false;

        return _network.Economy.TakeGoods(Home(node), EconomyCatalog.Food, food) == EconomyResult.Done;
    }

    /// <summary>
    /// A war band leaving a node takes one of its caravans for the day.
    /// </summary>
    internal void TakeCaravan(string node)
    {
        if (!_trips.TryGetValue(node, out var trips)) _trips[node] = trips = [];
        trips.Add(new Trip { Load = GuardedLoad });
    }

    /// <summary>
    /// Loads a shipment on today's caravan for <paramref name="to"/> (adding the town to a caravan's round, or sending one out) and counts it for
    /// the buyer; each stop past the first adds a day.
    /// </summary>
    void Send(int day, string from, string to, string good, double amount, int relation)
    {
        if (!_trips.TryGetValue(from, out var trips)) _trips[from] = trips = [];
        if (TripFor(trips, to, relation, GuardedLoad * LoadFactor(from)) is not { } trip)
        {
            trip = new Trip { Relation = relation, Id = ++_lastTrip };
            trips.Add(trip);
            TallyOf(Owner(from)!).Caravans++;
            _sent.Add((day, from, trip));
        }

        if (!trip.Stops.Contains(to)) trip.Stops.Add(to);
        trip.Load += amount;
        _flow[(from, to)] = _flow.GetValueOrDefault((from, to)) + amount;
        _valueFlow[(from, to)] = _valueFlow.GetValueOrDefault((from, to)) + amount * Price(from, good);
        if (relation > 0) _ledger.Traded(Owner(from)!, Owner(to)!, good, amount, amount);

        int travel = TravelDays(from, to, (trip.Guarded ? GuardedPerDay : UnitsPerDay) * PaceFactor(from)) + trip.Stops.IndexOf(to);
        _transit.Add((day + travel, to, good, amount, trip.Id));
        _raids?.Roads.Dispatch(trip.Id, from, to, day, trip.Stops.IndexOf(to), PaceFactor(from));
        Guard(trip, from, to, good, amount, travel, day);
        if (trip.Guarded) Slow(trip, from, day);
        var tally = TallyOf(Owner(to)!);
        if (relation == 0) tally.Own += amount;
        else if (relation == 1) tally.Friendly += amount;
        else tally.Hostile += amount;
    }

    /// <summary>
    /// Adds a shipment to its caravan's cargo and route, and sends the caravan guarded once it carries more than a weak caravan holds or its
    /// cargo is worth guarding (<see cref="WorthGuarding"/>); a guarded caravan stays guarded.
    /// </summary>
    void Guard(Trip trip, string from, string to, string good, double amount, int travel, int day)
    {
        trip.Value += amount * Price(from, good);
        trip.Risk = Math.Max(trip.Risk, 1 - Risk.Arrives(Path(from, to), TravelDays(from, to), day));
        trip.Days = Math.Max(trip.Days, travel);
        if (trip.Guarded || (trip.Load <= CaravanLoad * LoadFactor(from) && !WorthGuarding(trip))) return;

        trip.Guarded = true;
        TallyOf(Owner(from)!).Guarded++;
        _raids?.Roads.Guard(trip.Id, GuardedPerDay * PaceFactor(from));
    }

    /// <summary>
    /// A guarded caravan walks slower: its goods on the road arrive by its own pace, a day later per stop past the first.
    /// </summary>
    void Slow(Trip trip, string from, int day)
    {
        for (int i = 0; i < _transit.Count; i++)
        {
            var t = _transit[i];
            if (t.Trip == trip.Id)
                _transit[i] = t with { Day = day + TravelDays(from, t.Node, GuardedPerDay * PaceFactor(from)) + trip.Stops.IndexOf(t.Node) };
        }
    }

    /// <summary>
    /// Whether a caravan's cargo is worth a guarded escort (<see cref="WorthGuarding(double, double, int, double)"/>).
    /// </summary>
    bool WorthGuarding(Trip trip) => WorthGuarding(trip.Value, trip.Risk, trip.Days, _network.Economy.Catalog.Good(EconomyCatalog.Food)?.Cats ?? 0);

    /// <summary>
    /// Whether cargo worth <paramref name="value"/> cats, expected to lose <paramref name="risk"/> of itself weak over <paramref name="days"/>
    /// road days, is worth a guarded escort: what the guard saves (value times risk times how much less a guarded caravan loses to the raiders a
    /// caravan meets, by points) is more than the guard's extra heads eat on the way, at <paramref name="foodCats"/> a unit of food.
    /// </summary>
    internal static bool WorthGuarding(double value, double risk, int days, double foodCats)
    {
        double saved = value * risk * (1 - GuardedLossRatio);
        double extraHeads = SquadRoles.Spec(SquadRole.GuardedCaravan).Heads - SquadRoles.Spec(SquadRole.WeakCaravan).Heads;
        return saved > extraHeads * FoodPerHead * days * foodCats;
    }

    /// <summary>
    /// What a guarded caravan loses to a band of bandit raiders against what a weak one loses, by points (<see cref="Roads.WinChance(double, double)"/> each); a weak caravan
    /// that runs (<see cref="Roads.EscapeChance"/>) loses nothing.
    /// </summary>
    internal static double GuardedLossRatio
    {
        get
        {
            double raiders = SquadRoles.Spec(SquadRole.BanditRaiders).Points;
            return Roads.WinChance(raiders, SquadRoles.Spec(SquadRole.GuardedCaravan).Points)
                / ((1 - Roads.EscapeChance) * Roads.WinChance(raiders, SquadRoles.Spec(SquadRole.WeakCaravan).Points));
        }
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
        raider != target && (Hostility is { } hostile ? hostile(raider, target) : Hostile(_name(raider), _name(target)) || _name(raider) == "Cannibals");

    /// <summary>
    /// Whether two factions (ids) are hostile now, in the game the world's faction relations (decided 2026-12-09); null: the runner's fixed
    /// pairs (<see cref="HostileNames"/>, the Cannibals against everyone, the minors' tables).
    /// </summary>
    public Func<string, string, bool>? Hostility { get; init; }

    /// <summary>
    /// Road days between two nodes the run measured (30 when it didn't).
    /// </summary>
    internal int Days(string from, string to) => from == to ? 0 : _days.GetValueOrDefault((from, to), 30);

    /// <summary>
    /// Road days between two nodes the run measured, not rounded: the route's length over a day's walk at a weak caravan's pace (30 when it
    /// didn't measure it).
    /// </summary>
    internal double RoadDays(string from, string to) => from == to ? 0 : _routeLengths.GetValueOrDefault((from, to), 30 * UnitsPerDay) / UnitsPerDay;

    /// <summary>
    /// A levy dies in a lost raid.
    /// </summary>
    internal void LoseLevy(long id)
    {
        _network.Squads.Kill(id);
        _gear.Remove(id);
        Levies.Lost(id, _today);
    }

    /// <summary>
    /// A new levy carries a weapon and armour.
    /// </summary>
    internal void Armed(long id) => _gear[id] = (true, true);

    /// <summary>
    /// A disbanding levy's weapon and armour go back to <paramref name="node"/>'s stock.
    /// </summary>
    internal void ReturnGear(long id, string node)
    {
        if (!_gear.Remove(id, out var gear)) return;

        if (gear.Weapon) _network.Economy.AddGoods(node, EconomyCatalog.Id("weapons"), 1);
        if (gear.Armour) _network.Economy.AddGoods(node, EconomyCatalog.Id("armour"), 1);
    }

    /// <summary>
    /// A squad was stocked: a paid one counts as raised and as a muster for the collapse rule; a free one costs nothing and counts as neither.
    /// </summary>
    internal void Mustered(string faction, int day, bool free)
    {
        if (free) return;

        TallyOf(faction).Squads++;
        _raids?.Mustered(faction, day);
    }

    /// <summary>
    /// Food a node's stocked people eat a day.
    /// </summary>
    internal double DailyFood(string node) => Feeds(node) * FoodPerHead;

    /// <summary>
    /// Takes the caravan on the road to <paramref name="faction"/>'s nodes whose goods <paramref name="score"/> rates highest in all (none when
    /// nothing scores above 0); returns the units it carried.
    /// </summary>
    internal double? Intercept(string faction, Func<string, double, double> score)
    {
        var best = _transit
            .Where(t => Owner(t.Node) == faction && _raids?.Roads.IsFielded(t.Trip) != true)
            .GroupBy(t => t.Trip)
            .Select(g => (Trip: g.Key, Score: g.Sum(t => score(t.Good, t.Amount)), Units: g.Sum(t => t.Amount)))
            .Where(g => g.Score > 0)
            .OrderByDescending(g => g.Score)
            .ThenBy(g => g.Trip)
            .FirstOrDefault();
        if (best.Score <= 0) return null;

        _transit.RemoveAll(t => t.Trip == best.Trip);
        return best.Units;
    }

    /// <summary>
    /// Puts goods on the road to a node.
    /// </summary>
    internal void Deliver(int day, string node, string good, double amount) => _transit.Add((day, node, good, amount, ++_lastTrip));

    #endregion

    #region Signature goods on the road

    /// <summary>
    /// The prefix of a signature good on the road (its id follows): it is no good of the catalogue and reaches the buyer's holding, not its stock.
    /// </summary>
    internal const string SignaturePrefix = "sig:";

    /// <summary>
    /// The caravans sent over the last <see cref="TripMemoryDays"/> days: the day, the sender and the caravan.
    /// </summary>
    readonly List<(int Day, string From, Trip Trip)> _sent = [];

    /// <summary>
    /// Days of caravans a node remembers when judging a caravan good.
    /// </summary>
    public const int TripMemoryDays = 14;

    /// <summary>
    /// A node's caravans over the last <see cref="TripMemoryDays"/> days: sent a day, sent full a day, their mean cargo value, the mean share
    /// expected lost on the road, and their mean road days.
    /// </summary>
    internal (double PerDay, double Full, double Value, double Lost, double Days) TripStats(string node, int day)
    {
        _sent.RemoveAll(s => s.Day <= day - TripMemoryDays);
        var trips = _sent.Where(s => s.From == node && s.Trip.Stops.Count > 0).Select(s => s.Trip).ToList();
        if (trips.Count == 0) return (0, 0, 0, 0, 0);

        double full = trips.Count(t => t.Load >= CaravanLoad - 0.5);
        return (trips.Count / (double)TripMemoryDays, full / TripMemoryDays, trips.Average(t => t.Value), trips.Average(t => t.Risk),
            trips.Average(t => t.Days));
    }

    /// <summary>
    /// Sends a sold signature good from <paramref name="from"/> to <paramref name="to"/> on a caravan of its own (road parties can take it);
    /// returns the caravan's id.
    /// </summary>
    internal long ShipSignature(string from, string to, int day, string good)
    {
        long trip = ++_lastTrip;
        _transit.Add((day + Days(from, to) + (from == to ? 1 : 0), to, SignaturePrefix + good, 1, trip));
        if (from != to) _raids?.Roads.Dispatch(trip, from, to, day, 0);
        return trip;
    }

    /// <summary>
    /// Whether a caravan still has goods on the road.
    /// </summary>
    internal bool OnRoad(long trip) => _transit.Any(t => t.Trip == trip);

    /// <summary>
    /// A buyer at <paramref name="buyer"/> pays <paramref name="cats"/> at its own prices in the goods its stock node can spare (dearest first,
    /// food and what it lacks never); <paramref name="sellerShare"/> of each part reaches <paramref name="seller"/>'s stock by road, the rest
    /// stays with the smugglers. False, with nothing paid, when it can't spare that much.
    /// </summary>
    internal bool Pay(string buyer, string seller, double cats, double sellerShare, int day)
    {
        string stock = Home(buyer);
        var offers = _network.Economy.Goods(stock)
            .Where(g => g.Key != EconomyCatalog.Food)
            .Select(g => (Good: g.Key, Units: Math.Min(g.Value, Spare(stock, g.Key)), Price: Price(stock, g.Key)))
            .Where(o => o.Units > 0.01 && o.Price > 0)
            .OrderByDescending(o => o.Price)
            .ThenBy(o => o.Good, StringComparer.Ordinal)
            .ToList();
        if (offers.Sum(o => o.Units * o.Price) + 1e-9 < cats) return false;

        foreach (var o in offers)
        {
            if (cats <= 1e-9) break;

            double units = Math.Min(o.Units, cats / o.Price);
            _network.Economy.TakeGoods(stock, o.Good, units);
            Deliver(day + Days(stock, seller), seller, o.Good, units * sellerShare);
            cats -= units * o.Price;
        }

        return true;
    }

    /// <summary>
    /// A levy that came without gear (zealots): nothing goes back to the stock when it disbands.
    /// </summary>
    internal void Unarmed(long id) => _gear[id] = (false, false);

    #endregion

    #region Report

    /// <summary>
    /// The goods the snapshot lists output for.
    /// </summary>
    static readonly string[] Shown = ["food", "plating", "fabric", "bmat", "weapons", "armour", "drink", "medicine"];

    /// <summary>
    /// Each major's facilities, output, trade, food and squads for days <paramref name="from"/> to <paramref name="to"/>; the tallies start again.
    /// </summary>
    void Snapshot(StringBuilder text, int from, int to)
    {
        int span = to - from + 1;
        text.AppendLine($"## Day {to} (days {from} to {to})").AppendLine();
        text.AppendLine("| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten "
            + "| Received (own / friendly / hostile) "
            + "| Squads raised | Levies (recruit / veteran / elite) | Squads (free / paid; weeks unpaid / disbanded) | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day (guarded) | Review changes |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (string faction in _majors) Row(text, faction, span);
        text.AppendLine();
        _tally.Clear();
        Levies.Reset();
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
        var standing = Levies.Standing(faction);
        var counts = Levies.Of(faction);
        string food = t.FoodNeeded > 0 ? Pct(t.FoodEaten / t.FoodNeeded) : "";

        double people = MajorNodes().Where(n => Owner(n) == faction).Sum(Heads);
        int slots = MajorNodes().Where(n => Owner(n) == faction).Sum(_network.Economy.Slots);
        string output = string.Join(", ", made.Select(m => $"{m.g} {N(m.Item2)}"));
        text.AppendLine($"| {_name(faction)} | {N(people)} | {slots} | {working} / {building} / {idle} | {t.Built} | {output} "
            + $"| {food} | {N(t.Own)} / {N(t.Friendly)} / {N(t.Hostile)} | {t.Squads} | {Tiers(levies)} | {standing.Free} / {standing.Paid}; "
            + $"{counts.Missed} / {counts.Disbanded} | {t.Bought} | {MissingText(faction)} | {N(t.Gave)} / {N(t.Got)} | {N((double)t.Caravans / span)} ({N((double)t.Guarded / span)}) "
            + $"| {_review.TakeChanges(faction)} |");
    }

    /// <summary>
    /// The facility types a faction lacks: the one it is gathering for first, then the rest by <see cref="Rank"/> (those the world can't feed
    /// marked).
    /// </summary>
    string MissingText(string faction)
    {
        var have = FactionNodes(faction).SelectMany(n => _network.Economy.Facilities(n)).Select(f => f.Type).ToHashSet(StringComparer.Ordinal);
        var lacking = Rank.Where(c => !have.Contains(EconomyCatalog.Id(c))).Select(c => Feedable(EconomyCatalog.Id(c), faction) ? c : c + " (no inputs)");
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
