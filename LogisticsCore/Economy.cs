using Meitou.Data.Gameplay;
using Meitou.Simulation;

namespace Logistics.Core;

/// <summary>
/// One world's economy (docs/economy.md): goods stocked at nodes, deposits that fill them, and facilities whose workers turn goods into other
/// goods. NPC factions have endless cats, so goods, workers and standing facilities are what limit them: a raid wrecks a facility or hits its
/// workers, and a wrecked one is rebuilt in place over days. Pure state, part of <see cref="LogisticsNetwork"/>; changed only in serial phases.
/// </summary>
public sealed class Economy
{
    #region Setup

    /// <summary>
    /// The most days the clock may jump with every day produced; a longer jump (the first step of a new world, a save made without this mod)
    /// starts counting days from there instead.
    /// </summary>
    public const long MaxCatchUpDays = 7;

    /// <summary>
    /// Below this an amount counts as none.
    /// </summary>
    const double Epsilon = 1e-9;

    /// <summary>
    /// The network the economy belongs to (nodes, holders, clock, events).
    /// </summary>
    readonly LogisticsNetwork _network;

    /// <summary>
    /// Ownable nodes each faction held when the world was seeded.
    /// </summary>
    readonly Dictionary<string, int> _heldAtStart;

    /// <summary>
    /// What the world started with.
    /// </summary>
    public EconomySetup Setup { get; }

    /// <summary>
    /// The goods and facility types.
    /// </summary>
    public EconomyCatalog Catalog => Setup.Catalog;

    /// <summary>
    /// The economy of <paramref name="network"/>, seeded from <paramref name="setup"/>: its deposits, its facilities working with every worker,
    /// and empty stocks.
    /// </summary>
    internal Economy(LogisticsNetwork network, EconomySetup setup)
    {
        _network = network;
        Setup = setup;
        _heldAtStart = HeldNow();
        LastDay = network.Hour / 24;
        foreach (var d in setup.Deposits.Where(d => network.Node(d.NodeId) is not null)) DepositsAt(d.NodeId).Add(new Deposit(d.Good, d.PerDay));
        Seed(setup.Facilities);
    }

    #endregion

    #region Goods

    /// <summary>
    /// Each node's stock: good id to amount, only goods above 0.
    /// </summary>
    readonly SortedDictionary<string, SortedDictionary<string, double>> _stock = new(StringComparer.Ordinal);

    /// <summary>
    /// Estates whose road to their parent is held by an enemy: they keep their own stock until it opens.
    /// </summary>
    readonly HashSet<string> _cutOff = new(StringComparer.Ordinal);

    /// <summary>
    /// The node's stock, by good id; empty for a node with none or no such node.
    /// </summary>
    public IReadOnlyDictionary<string, double> Goods(string nodeId)
    {
        if (!_stock.TryGetValue(Home(nodeId), out var goods)) return new Dictionary<string, double>();
        return new SortedDictionary<string, double>(goods, StringComparer.Ordinal);
    }

    /// <summary>
    /// How much of <paramref name="good"/> the node holds.
    /// </summary>
    public double Amount(string nodeId, string good) => _stock.TryGetValue(Home(nodeId), out var goods) ? goods.GetValueOrDefault(good) : 0;

    /// <summary>
    /// The node whose stock <paramref name="nodeId"/> works on: an estate's parent while both have the same holder and the road between them
    /// is open (docs/economy.md "Estates"), else the node itself.
    /// </summary>
    public string Home(string nodeId)
    {
        if (Setup.ParentOf(nodeId) is not { } parent || _cutOff.Contains(nodeId)) return nodeId;
        return _network.Node(parent)?.Owner is { } owner && owner == _network.Node(nodeId)?.Owner ? parent : nodeId;
    }

    /// <summary>
    /// Puts <paramref name="amount"/> of a good into the node's stock (a caravan's arrival, loot, a mod's own production).
    /// </summary>
    public EconomyResult AddGoods(string nodeId, string good, double amount)
    {
        if (Check(nodeId, good, amount) is { } refused) return refused;

        Put(nodeId, good, amount);
        return EconomyResult.Done;
    }

    /// <summary>
    /// Takes <paramref name="amount"/> of a good out of the node's stock (sold, looted, eaten): all of it, or nothing when the node has less.
    /// </summary>
    public EconomyResult TakeGoods(string nodeId, string good, double amount)
    {
        if (Check(nodeId, good, amount) is { } refused) return refused;
        if (Amount(nodeId, good) + Epsilon < amount) return EconomyResult.NotEnoughGoods;

        Draw(nodeId, good, amount);
        return EconomyResult.Done;
    }

    /// <summary>
    /// Moves <paramref name="amount"/> of a good from one node's stock to another's at once (Logistics Core 0.3 adds goods on the road).
    /// </summary>
    public EconomyResult MoveGoods(string fromNodeId, string toNodeId, string good, double amount)
    {
        if (_network.Node(toNodeId) is null) return EconomyResult.UnknownNode;
        if (fromNodeId == toNodeId) return EconomyResult.NoChange;

        var taken = TakeGoods(fromNodeId, good, amount);
        if (taken == EconomyResult.Done) Put(toNodeId, good, amount);
        return taken;
    }

    /// <summary>
    /// Why a goods command can't run; null when it can.
    /// </summary>
    EconomyResult? Check(string nodeId, string good, double amount)
    {
        if (_network.Node(nodeId) is null) return EconomyResult.UnknownNode;
        if (Catalog.Good(good) is null) return EconomyResult.UnknownGood;
        if (!double.IsFinite(amount) || amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "Must be 0 or more.");
        return amount < Epsilon ? EconomyResult.NoChange : null;
    }

    /// <summary>
    /// Adds to a node's stock.
    /// </summary>
    void Put(string nodeId, string good, double amount) => PutAt(Home(nodeId), good, amount);

    /// <summary>
    /// Adds to the stock kept under <paramref name="key"/>.
    /// </summary>
    void PutAt(string key, string good, double amount)
    {
        if (!_stock.TryGetValue(key, out var goods)) _stock[key] = goods = new SortedDictionary<string, double>(StringComparer.Ordinal);
        goods[good] = goods.GetValueOrDefault(good) + amount;
    }

    /// <summary>
    /// Cuts an estate off from its parent while an enemy holds the road between them (it keeps what it digs and makes), or joins it again (its
    /// stock moves into the parent's). Not saved: whoever holds the road sets it again each day.
    /// </summary>
    public void CutOff(string nodeId, bool cut)
    {
        if (cut)
        {
            _cutOff.Add(nodeId);
            return;
        }

        if (_cutOff.Remove(nodeId)) Rehome();
    }

    /// <summary>
    /// Whether an estate is cut off from its parent.
    /// </summary>
    public bool IsCutOff(string nodeId) => _cutOff.Contains(nodeId);

    /// <summary>
    /// Moves each estate's own stock into its parent's once they share a holder again (after a capture or a load).
    /// </summary>
    internal void Rehome()
    {
        foreach (string key in _stock.Keys.Where(k => Home(k) != k).ToList())
        {
            foreach (var (good, amount) in _stock[key]) PutAt(Home(key), good, amount);
            _stock.Remove(key);
        }
    }

    /// <summary>
    /// The stock kept under the node's own id (saved per node, so an estate's parent's stock is saved once).
    /// </summary>
    internal IReadOnlyDictionary<string, double> OwnGoods(string nodeId) =>
        _stock.TryGetValue(nodeId, out var goods) ? goods : new Dictionary<string, double>();

    /// <summary>
    /// Takes from a node's stock, which has enough; an amount left below <see cref="Epsilon"/> is dropped.
    /// </summary>
    void Draw(string nodeId, string good, double amount)
    {
        nodeId = Home(nodeId);

        // A take within the rounding allowance of nothing passes the stock check with none of the good there.
        if (!_stock.TryGetValue(nodeId, out var goods) || !goods.TryGetValue(good, out double had)) return;

        double left = had - amount;
        if (left < Epsilon) goods.Remove(good);
        else goods[good] = left;

        if (goods.Count == 0) _stock.Remove(nodeId);
    }

    #endregion

    #region Deposits

    /// <summary>
    /// Each node's deposits.
    /// </summary>
    readonly SortedDictionary<string, List<Deposit>> _deposits = new(StringComparer.Ordinal);

    /// <summary>
    /// The node's deposits.
    /// </summary>
    public IReadOnlyList<Deposit> Deposits(string nodeId) => _deposits.TryGetValue(nodeId, out var list) ? [.. list] : [];

    /// <summary>
    /// The node's deposit list, made when missing.
    /// </summary>
    List<Deposit> DepositsAt(string nodeId)
    {
        if (!_deposits.TryGetValue(nodeId, out var list)) _deposits[nodeId] = list = [];
        return list;
    }

    /// <summary>
    /// Each deposit adds its day's yield to its node (an estate's to its parent), unless the node is cleared or ruined, or it or its parent is
    /// under the refused-flip penalty (its passive yields are off).
    /// </summary>
    void Dig()
    {
        foreach (var (nodeId, list) in _deposits)
        {
            if (_network.Node(nodeId) is not { State: NodeState.Standing } || _network.IsPenalized(nodeId)) continue;
            if (_network.IsPenalized(Home(nodeId))) continue;

            foreach (var d in list) Put(nodeId, d.Good, d.PerDay);
        }
    }

    #endregion

    #region Facilities

    /// <summary>
    /// The facilities by id.
    /// </summary>
    readonly SortedDictionary<long, Facility> _facilities = [];

    /// <summary>
    /// The id the next facility gets.
    /// </summary>
    public long NextFacilityId { get; private set; } = 1;

    /// <summary>
    /// A facility's state.
    /// </summary>
    internal sealed class Facility(long id, string node, string type, FacilityState state)
    {
        /// <summary>
        /// Its id.
        /// </summary>
        public long Id { get; } = id;

        /// <summary>
        /// The node it stands at.
        /// </summary>
        public string Node { get; } = node;

        /// <summary>
        /// Its type.
        /// </summary>
        public string Type { get; set; } = type;

        /// <summary>
        /// What it is doing.
        /// </summary>
        public FacilityState State { get; set; } = state;

        /// <summary>
        /// When its building ends; null when not building.
        /// </summary>
        public long? ReadyAt { get; set; }

        /// <summary>
        /// The type a conversion turns it into; null otherwise.
        /// </summary>
        public string? ConvertingTo { get; set; }

        /// <summary>
        /// Whether its last upkeep went unpaid.
        /// </summary>
        public bool Neglected { get; set; }

        /// <summary>
        /// What it made in the last daily step.
        /// </summary>
        public double MadeToday { get; set; }

        /// <summary>
        /// Its workers.
        /// </summary>
        public Worker[] Workers { get; } = [.. Enumerable.Range(0, EconomyCatalog.Workers).Select(_ => new Worker())];

        /// <summary>
        /// How many workers are working.
        /// </summary>
        public int Ready => Workers.Count(w => w.Ready);

        /// <summary>
        /// The facility as dependents read it.
        /// </summary>
        public FacilityInfo Info() => new(Id, Node, Type, State, Workers.Length, Ready, ReadyAt, ConvertingTo, Neglected, MadeToday);
    }

    /// <summary>
    /// A facility's worker: one of the town's own people looping a work animation, not a stocked fighter.
    /// </summary>
    internal sealed class Worker
    {
        /// <summary>
        /// The hour a knocked-out worker recovers, or a killed one may be replaced; null when working.
        /// </summary>
        public long? OutUntil { get; set; }

        /// <summary>
        /// Whether the worker was killed (needs a replacement, not a recovery).
        /// </summary>
        public bool Dead { get; set; }

        /// <summary>
        /// Whether the worker is working.
        /// </summary>
        public bool Ready => OutUntil is null;
    }

    /// <summary>
    /// Every facility, by id.
    /// </summary>
    internal IEnumerable<Facility> All => _facilities.Values;

    /// <summary>
    /// The node's facilities, by id.
    /// </summary>
    public IReadOnlyList<FacilityInfo> Facilities(string nodeId) => [.. Here(nodeId).Select(f => f.Info())];

    /// <summary>
    /// The facility with <paramref name="id"/>; null when there is none.
    /// </summary>
    public FacilityInfo? FindFacility(long id) => _facilities.TryGetValue(id, out var f) ? f.Info() : null;

    /// <summary>
    /// How many facilities the node can hold; 0 for no such node.
    /// </summary>
    public int Slots(string nodeId) => _network.TryGet(nodeId, out var node) ? Setup.SlotsOf(node.Seed) : 0;

    /// <summary>
    /// The facilities at a node, by id.
    /// </summary>
    IEnumerable<Facility> Here(string nodeId) => _facilities.Values.Where(f => f.Node == nodeId);

    /// <summary>
    /// Adds a facility and returns it.
    /// </summary>
    Facility NewFacility(string nodeId, string type, FacilityState state)
    {
        var facility = new Facility(NextFacilityId++, nodeId, type, state);
        _facilities.Add(facility.Id, facility);
        return facility;
    }

    #endregion

    #region Building

    /// <summary>
    /// Starts a new facility of <paramref name="type"/> at the node, paying <see cref="EconomyCatalog.BuildFor"/> from its stock; it works after the
    /// build days times its holder's faction factor (<see cref="FacilityStarted"/>, later <see cref="FacilityReady"/>).
    /// </summary>
    public EconomyResult QueueFacility(string nodeId, string type)
    {
        if (!_network.TryGet(nodeId, out var node)) return EconomyResult.UnknownNode;
        if (Catalog.Facility(type) is not { } t) return EconomyResult.UnknownFacilityType;
        if (Placement(node, t, Here(nodeId).Select(f => f.Type)) is { } refused) return refused;

        var cost = Catalog.BuildFor(t.Id);
        if (!Pay(nodeId, cost)) return EconomyResult.NotEnoughGoods;

        var facility = NewFacility(nodeId, type, FacilityState.Building);
        Start(facility, node.Owner, cost, from: null);
        return EconomyResult.Done;
    }

    /// <summary>
    /// Rebuilds a wrecked facility in place, paying <see cref="EconomyCatalog.Rebuild"/>; it works again after the rebuild days times its holder's
    /// faction factor. Its workers come back with it.
    /// </summary>
    public EconomyResult RebuildFacility(long id)
    {
        if (!_facilities.TryGetValue(id, out var facility)) return EconomyResult.UnknownFacility;
        if (facility.State != FacilityState.Wrecked) return EconomyResult.WrongState;

        _network.TryGet(facility.Node, out var node);
        if (!Pay(facility.Node, EconomyCatalog.Rebuild)) return EconomyResult.NotEnoughGoods;

        Start(facility, node.Owner, EconomyCatalog.Rebuild, from: facility.Type);
        return EconomyResult.Done;
    }

    /// <summary>
    /// Converts a working facility to <paramref name="type"/>, paying <see cref="EconomyCatalog.ConvertFor"/>; it makes nothing until the conversion's
    /// days times the faction factor pass.
    /// </summary>
    public EconomyResult ConvertFacility(long id, string type)
    {
        if (!_facilities.TryGetValue(id, out var facility)) return EconomyResult.UnknownFacility;
        if (Catalog.Facility(type) is not { } t) return EconomyResult.UnknownFacilityType;
        if (facility.State != FacilityState.Working) return EconomyResult.WrongState;
        if (facility.Type == type) return EconomyResult.NoChange;

        _network.TryGet(facility.Node, out var node);
        var others = Here(facility.Node).Where(f => f.Id != id).Select(f => f.Type).ToList();
        if (Placement(node, t, others) is { } refused) return refused;

        var cost = Catalog.ConvertFor(t.Id);
        if (!Pay(facility.Node, cost)) return EconomyResult.NotEnoughGoods;

        string from = facility.Type;
        facility.ConvertingTo = type;
        Start(facility, node.Owner, cost, from);
        return EconomyResult.Done;
    }

    /// <summary>
    /// Wrecks a facility (a raid won against its node): it stops, and a building or conversion in progress is lost; <see cref="FacilityWrecked"/>.
    /// </summary>
    public EconomyResult WreckFacility(long id)
    {
        if (!_facilities.TryGetValue(id, out var facility)) return EconomyResult.UnknownFacility;
        if (facility.State == FacilityState.Wrecked) return EconomyResult.NoChange;

        facility.State = FacilityState.Wrecked;
        facility.ReadyAt = null;
        facility.ConvertingTo = null;
        facility.MadeToday = 0;
        _network.Raise(new FacilityWrecked(_network.Hour, facility.Node, id, facility.Type));
        return EconomyResult.Done;
    }

    /// <summary>
    /// Takes a facility down and frees its slot; <see cref="FacilityRemoved"/>.
    /// </summary>
    public EconomyResult RemoveFacility(long id)
    {
        if (!_facilities.Remove(id, out var facility)) return EconomyResult.UnknownFacility;

        _network.Raise(new FacilityRemoved(_network.Hour, facility.Node, id, facility.Type));
        return EconomyResult.Done;
    }

    /// <summary>
    /// Why <paramref name="type"/> can't go up at <paramref name="node"/> beside <paramref name="others"/>; null when it can.
    /// </summary>
    EconomyResult? Placement(LogisticsNetwork.NodeRecord node, FacilityType type, IEnumerable<string> others)
    {
        var list = others.ToList();
        if (list.Count >= Setup.SlotsOf(node.Seed)) return EconomyResult.NoSlot;
        if (node.Seed.Site == TownType.Military && !type.ArmsWork) return EconomyResult.NoSlot;
        if (!Catalog.ChainAllows(list, type.Id)) return EconomyResult.ChainConflict;
        if (Setup.IsBanned(node.Owner, type.Output)) return EconomyResult.Banned;
        return null;
    }

    /// <summary>
    /// Takes <paramref name="cost"/>'s goods from the node when it has them all; false (nothing taken) otherwise.
    /// </summary>
    bool Pay(string nodeId, BuildCost cost)
    {
        var goods = cost.Goods()
            .GroupBy(g => g.Good, StringComparer.Ordinal)
            .Select(g => new GoodAmount(g.Key, g.Sum(a => a.Amount)))
            .ToList();
        if (goods.Any(g => Amount(nodeId, g.Good) + Epsilon < g.Amount)) return false;
        if (FoodValue(nodeId) + Epsilon < cost.Food) return false;

        foreach (var g in goods) Draw(nodeId, g.Good, g.Amount);
        if (cost.Food > 0) DrawFood(nodeId, cost.Food);
        return true;
    }

    /// <summary>
    /// The food a node's stock is worth: its food, then its raw foods at what a kitchen takes for one food (a node whose kitchens are wrecked
    /// still pays a rebuild from its harvest).
    /// </summary>
    double FoodValue(string nodeId) =>
        Amount(nodeId, EconomyCatalog.Food) + RawFoods().Sum(o => Amount(nodeId, o.Good) / o.PerOutput);

    /// <summary>
    /// Takes <paramref name="food"/> worth of food from a node: food first, then raw foods in the kitchen's order.
    /// </summary>
    void DrawFood(string nodeId, double food)
    {
        double fromFood = Math.Min(food, Amount(nodeId, EconomyCatalog.Food));
        if (fromFood > 0) Draw(nodeId, EconomyCatalog.Food, fromFood);
        food -= fromFood;

        foreach (var option in RawFoods())
        {
            if (food <= Epsilon) return;

            double units = Math.Min(food * option.PerOutput, Amount(nodeId, option.Good));
            if (units <= 0) continue;

            Draw(nodeId, option.Good, units);
            food -= units / option.PerOutput;
        }
    }

    /// <summary>
    /// The raw goods a kitchen makes food from, with the units per food.
    /// </summary>
    IReadOnlyList<RecipeOption> RawFoods() => Catalog.Facility(EconomyCatalog.Id("kitchen")) is { Inputs.Count: > 0 } k ? k.Inputs[0].Options : [];

    /// <summary>
    /// Puts a facility to building for <see cref="BuildHours"/>; its workers are all back when it opens.
    /// </summary>
    void Start(Facility facility, string? owner, BuildCost cost, string? from)
    {
        facility.State = FacilityState.Building;
        facility.MadeToday = 0;
        facility.ReadyAt = _network.Hour + BuildHours(facility.Id, owner, cost);
        foreach (var w in facility.Workers)
        {
            w.OutUntil = null;
            w.Dead = false;
        }

        string type = facility.ConvertingTo ?? facility.Type;
        _network.Raise(new FacilityStarted(_network.Hour, facility.Node, facility.Id, type, facility.ReadyAt.Value, from));
    }

    /// <summary>
    /// Shortens a facility's building or rebuilding job to <paramref name="share"/> of the time it has left, never under
    /// <paramref name="minHours"/> from now (the runner's signature goods: engineers, copper alloy); false when it isn't building.
    /// </summary>
    internal bool Hasten(long id, double share, long minHours)
    {
        if (!_facilities.TryGetValue(id, out var facility) || facility.State != FacilityState.Building || facility.ReadyAt is not { } at) return false;

        long left = at - _network.Hour;
        long shorter = Math.Max(minHours, (long)Math.Round(left * share, MidpointRounding.AwayFromZero));
        if (shorter >= left) return false;

        facility.ReadyAt = _network.Hour + shorter;
        return true;
    }

    /// <summary>
    /// A facility's killed workers still waiting for a replacement.
    /// </summary>
    internal int Dead(long id) => _facilities.TryGetValue(id, out var facility) ? facility.Workers.Count(w => w.Dead) : 0;

    /// <summary>
    /// Brings up to <paramref name="count"/> killed workers of a facility back at once, free (the runner's captives); returns how many.
    /// </summary>
    internal int Revive(long id, int count)
    {
        if (!_facilities.TryGetValue(id, out var facility)) return 0;

        int revived = 0;
        foreach (var w in facility.Workers.Where(w => w.Dead).Take(count))
        {
            w.Dead = false;
            w.OutUntil = null;
            revived++;
            _network.Raise(new WorkerBack(_network.Hour, facility.Node, id, Replaced: true));
        }

        return revived;
    }

    /// <summary>
    /// How long a job on facility <paramref name="id"/> takes from now: a day count in the cost's range (the same for the same facility and hour),
    /// times the holder's faction factor, in hours.
    /// </summary>
    long BuildHours(long id, string? owner, BuildCost cost)
    {
        int span = cost.MaxDays - cost.MinDays + 1;
        int days = cost.MinDays + (int)(Rng.StableHash($"{id}:{_network.Hour}") % (ulong)span);
        return (long)Math.Round(days * 24 * FactionFactor(owner), MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Facilities whose job is done by <paramref name="hour"/> work; <see cref="FacilityReady"/>, in id order.
    /// </summary>
    void Finish(long hour)
    {
        foreach (var f in _facilities.Values)
        {
            if (f.State != FacilityState.Building || f.ReadyAt is not { } at || at > hour) continue;

            f.Type = f.ConvertingTo ?? f.Type;
            f.ConvertingTo = null;
            f.ReadyAt = null;
            f.State = FacilityState.Working;
            _network.Raise(new FacilityReady(hour, f.Node, f.Id, f.Type));
        }
    }

    #endregion

    #region Workers

    /// <summary>
    /// Hits a facility's ready workers (a raid): <paramref name="knockOut"/> are knocked out for <paramref name="hours"/> (at least 1) and
    /// <paramref name="kill"/> killed, as many as are ready. A killed worker is replaced from the town after
    /// <see cref="EconomyCatalog.ReplacementHours"/>, for <see cref="EconomyCatalog.ReplacementFood"/> food; <see cref="WorkersHit"/>.
    /// </summary>
    public EconomyResult HitWorkers(long id, int knockOut, long hours, int kill)
    {
        if (!_facilities.TryGetValue(id, out var facility)) return EconomyResult.UnknownFacility;
        ArgumentOutOfRangeException.ThrowIfNegative(knockOut);
        ArgumentOutOfRangeException.ThrowIfNegative(kill);

        int killed = Hit(facility, kill, _network.Hour + EconomyCatalog.ReplacementHours, dead: true);
        int knocked = Hit(facility, knockOut, _network.Hour + Math.Max(1, hours), dead: false);
        if (killed + knocked == 0) return EconomyResult.NoChange;

        _network.Raise(new WorkersHit(_network.Hour, facility.Node, id, knocked, killed));
        return EconomyResult.Done;
    }

    /// <summary>
    /// Puts up to <paramref name="count"/> ready workers out until <paramref name="until"/>; returns how many.
    /// </summary>
    static int Hit(Facility facility, int count, long until, bool dead)
    {
        int hit = 0;
        foreach (var w in facility.Workers.Where(w => w.Ready).Take(count))
        {
            w.OutUntil = until;
            w.Dead = dead;
            hit++;
        }

        return hit;
    }

    /// <summary>
    /// Knocked-out workers whose time has come by <paramref name="hour"/> are back; <see cref="WorkerBack"/>.
    /// </summary>
    void Recover(long hour)
    {
        foreach (var f in _facilities.Values)
        {
            foreach (var w in f.Workers)
            {
                if (w.Dead || w.OutUntil is not { } at || at > hour) continue;

                w.OutUntil = null;
                _network.Raise(new WorkerBack(hour, f.Node, f.Id, Replaced: false));
            }
        }
    }

    /// <summary>
    /// Killed workers whose wait is over are replaced while their node has the food to pay for them; <see cref="WorkerBack"/>.
    /// </summary>
    void Replace()
    {
        foreach (var f in _facilities.Values)
        {
            foreach (var w in f.Workers)
            {
                if (!w.Dead || w.OutUntil > _network.Hour || Amount(f.Node, EconomyCatalog.Food) + Epsilon < EconomyCatalog.ReplacementFood) continue;

                Draw(f.Node, EconomyCatalog.Food, EconomyCatalog.ReplacementFood);
                w.OutUntil = null;
                w.Dead = false;
                _network.Raise(new WorkerBack(_network.Hour, f.Node, f.Id, Replaced: true));
            }
        }
    }

    #endregion

    #region Production

    /// <summary>
    /// Each working facility, in id order, makes up to its cap times the share of its workers ready (half that when neglected), as far as its
    /// node's stock feeds every input; the inputs are taken and the output stocked. A facility whose output its holder bans makes nothing.
    /// </summary>
    void Produce()
    {
        foreach (var f in _facilities.Values)
        {
            f.MadeToday = 0;
            if (f.State != FacilityState.Working || Catalog.Facility(f.Type) is not { } type) continue;
            if (!_network.TryGet(f.Node, out var node) || Setup.IsBanned(node.Owner, type.Output)) continue;

            double target = type.CapPerDay * f.Ready / f.Workers.Length * (f.Neglected ? 0.5 : 1);
            double made = type.Inputs.Aggregate(target, (can, input) => Math.Min(can, Feedable(f.Node, input)));
            if (made < Epsilon) continue;

            foreach (var input in type.Inputs) Consume(f.Node, input, made);
            Put(f.Node, type.Output, made);
            f.MadeToday = made;
        }
    }

    /// <summary>
    /// How many units the node's stock can feed one input for.
    /// </summary>
    double Feedable(string nodeId, RecipeInput input) => input.Options.Sum(o => Amount(nodeId, o.Good) / o.PerOutput);

    /// <summary>
    /// Takes what <paramref name="units"/> made need of one input, from its options in order.
    /// </summary>
    void Consume(string nodeId, RecipeInput input, double units)
    {
        double need = units;
        foreach (var o in input.Options)
        {
            if (need < Epsilon) break;

            double take = Math.Min(Amount(nodeId, o.Good), need * o.PerOutput);
            if (take < Epsilon) continue;

            Draw(nodeId, o.Good, take);
            need -= take / o.PerOutput;
        }
    }

    /// <summary>
    /// Every facility that is not wrecked takes its upkeep (<see cref="EconomyCatalog.UpkeepFor"/>) from its node, all or nothing: paid, it is
    /// no longer neglected; unpaid (nothing taken), it is neglected until the next upkeep, with an <see cref="UpkeepMissed"/> per good short.
    /// </summary>
    void PayUpkeep()
    {
        foreach (var f in _facilities.Values)
        {
            if (f.State == FacilityState.Wrecked) continue;

            var upkeep = Catalog.UpkeepFor(f.Type);
            if (upkeep.Count == 0) continue;

            var shorts = upkeep.Where(u => Amount(f.Node, u.Good) + Epsilon < u.Amount).ToList();
            f.Neglected = shorts.Count > 0;
            if (!f.Neglected)
            {
                foreach (var (good, amount) in upkeep) Draw(f.Node, good, amount);
                continue;
            }

            foreach (var (good, amount) in shorts) _network.Raise(new UpkeepMissed(_network.Hour, f.Node, f.Id, good, amount - Amount(f.Node, good)));
        }
    }

    #endregion

    #region Clock

    /// <summary>
    /// The last day (game hour / 24) whose daily step has run.
    /// </summary>
    public long LastDay { get; private set; }

    /// <summary>
    /// Moves the economy to <paramref name="hour"/>: jobs that are done open and knocked-out workers recover, then each new day's step runs in
    /// order (deposits, workers replaced, production, and every 7th day upkeep). A jump of more than <see cref="MaxCatchUpDays"/> days runs none.
    /// </summary>
    internal void AdvanceTo(long hour)
    {
        Finish(hour);
        Recover(hour);

        long today = hour / 24;
        if (today - LastDay > MaxCatchUpDays) LastDay = today;
        while (LastDay < today) Day(++LastDay);
    }

    /// <summary>
    /// One day's step.
    /// </summary>
    void Day(long day)
    {
        Dig();
        Replace();
        Produce();
        if (day % 7 == 0) PayUpkeep();
    }

    #endregion

    #region Faction factor

    /// <summary>
    /// The lowest and highest faction factor.
    /// </summary>
    public const double MinFactor = 0.5, MaxFactor = 1.5;

    /// <summary>
    /// How much longer than normal <paramref name="faction"/>'s building takes: the ownable nodes it holds now over those it held at the start,
    /// within <see cref="MinFactor"/> to <see cref="MaxFactor"/>. A faction that has grown rebuilds slower and one that has shrunk faster, which
    /// pulls the map back toward its start without stopping anyone. 1 for no faction or one that held nothing at the start.
    /// </summary>
    public double FactionFactor(string? faction)
    {
        if (faction is null || !_heldAtStart.TryGetValue(faction, out int start) || start == 0) return 1;

        int now = HeldNow().GetValueOrDefault(faction);
        return Math.Clamp((double)now / start, MinFactor, MaxFactor);
    }

    /// <summary>
    /// The ownable, standing nodes each faction holds now.
    /// </summary>
    Dictionary<string, int> HeldNow() => _network.All
        .Where(n => n.Seed.Kind == NodeKind.Ownable && n.State == NodeState.Standing && n.Owner is not null)
        .GroupBy(n => n.Owner!, StringComparer.Ordinal)
        .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

    #endregion

    #region Save and hash

    /// <summary>
    /// Builds the seeded facilities of <paramref name="seeds"/> whose node and type the world has, working.
    /// </summary>
    void Seed(IEnumerable<FacilitySeed> seeds)
    {
        foreach (var f in seeds.Where(f => _network.Node(f.NodeId) is not null && Catalog.Facility(f.Type) is not null))
            NewFacility(f.NodeId, f.Type, FacilityState.Working);
    }

    /// <summary>
    /// Builds <paramref name="nodeId"/>'s seeded facilities again with new ids (load: a node the save lacks starts as seeded).
    /// </summary>
    internal void Reseed(string nodeId) => Seed(Setup.Facilities.Where(f => f.NodeId == nodeId));

    /// <summary>
    /// Empties the stocks, cut-offs and facilities and sets the counters (load, before the saved ones are put back).
    /// </summary>
    internal void Clear(long nextFacility, long lastDay)
    {
        _stock.Clear();
        _cutOff.Clear();
        _facilities.Clear();
        NextFacilityId = Math.Max(1, nextFacility);
        LastDay = lastDay;
    }

    /// <summary>
    /// Puts a node's saved stock back.
    /// </summary>
    internal void RestoreGoods(string nodeId, string good, double amount)
    {
        if (amount >= Epsilon) PutAt(nodeId, good, amount);
    }

    /// <summary>
    /// Puts a saved facility back; null when the id is taken.
    /// </summary>
    internal Facility? RestoreFacility(long id, string nodeId, string type, FacilityState state)
    {
        if (id < 1 || _facilities.ContainsKey(id)) return null;

        var facility = new Facility(id, nodeId, type, state);
        _facilities.Add(id, facility);
        NextFacilityId = Math.Max(NextFacilityId, id + 1);
        return facility;
    }

    /// <summary>
    /// Adds the economy to a world's state hash: the counters, every node's stock, the estates cut off and every facility with its workers.
    /// </summary>
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(LastDay);
        hasher.Add(NextFacilityId);
        foreach (var (nodeId, goods) in _stock)
        {
            foreach (var (good, amount) in goods)
            {
                hasher.Add(Rng.StableHash(nodeId));
                hasher.Add(Rng.StableHash(good));
                hasher.Add(amount);
            }
        }

        hasher.Add(_cutOff.Count);
        foreach (string nodeId in _cutOff.Order(StringComparer.Ordinal)) hasher.Add(Rng.StableHash(nodeId));

        hasher.Add(_facilities.Count);
        foreach (var f in _facilities.Values) Hash(ref hasher, f);
    }

    /// <summary>
    /// Adds one facility to the hash.
    /// </summary>
    static void Hash(ref StateHasher hasher, Facility f)
    {
        hasher.Add(f.Id);
        hasher.Add(Rng.StableHash(f.Node));
        hasher.Add(Rng.StableHash(f.Type));
        hasher.Add((int)f.State);
        hasher.Add(f.ReadyAt ?? -1);
        hasher.Add(f.ConvertingTo is null ? 0UL : Rng.StableHash(f.ConvertingTo));
        hasher.Add(f.Neglected);
        hasher.Add(f.MadeToday);
        foreach (var w in f.Workers)
        {
            hasher.Add(w.OutUntil ?? -1);
            hasher.Add(w.Dead);
        }
    }

    #endregion
}
