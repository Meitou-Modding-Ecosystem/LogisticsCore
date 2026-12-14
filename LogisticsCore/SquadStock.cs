using Meitou.Simulation;

namespace Logistics.Core;

/// <summary>
/// One world's squad stock (docs/squad-stock.md "Stock"): people at nodes, each of a squad type, with a tier and a state. Knocked-out people recover
/// as the clock moves; a dead person leaves. Pure state, part of <see cref="LogisticsNetwork"/>; changed only in serial phases.
/// </summary>
public sealed class SquadStock
{
    #region People

    /// <summary>
    /// The stocked people by id.
    /// </summary>
    readonly SortedDictionary<long, Person> _people = [];

    /// <summary>
    /// Each node's stocked people by id: <see cref="_people"/> sorted by where they are, so asking for one node does not walk the world.
    /// </summary>
    readonly Dictionary<string, SortedDictionary<long, Person>> _byNode = new(StringComparer.Ordinal);

    /// <summary>
    /// The network the stock belongs to (nodes, holders, clock, events).
    /// </summary>
    readonly LogisticsNetwork _network;

    /// <summary>
    /// The id the next stocked person gets.
    /// </summary>
    public long NextId { get; private set; } = 1;

    /// <summary>
    /// The world's squad types.
    /// </summary>
    public SquadCatalog Catalog { get; }

    /// <summary>
    /// The stock of <paramref name="network"/>, with <paramref name="catalog"/>'s types and nobody in it.
    /// </summary>
    internal SquadStock(LogisticsNetwork network, SquadCatalog catalog)
    {
        _network = network;
        Catalog = catalog;
    }

    /// <summary>
    /// A stocked person's state.
    /// </summary>
    internal sealed class Person(long id, string node, string type, string? faction, Tier tier)
    {
        /// <summary>
        /// Their id.
        /// </summary>
        public long Id { get; } = id;

        /// <summary>
        /// The node stocking them.
        /// </summary>
        public string Node { get; set; } = node;

        /// <summary>
        /// Their squad type.
        /// </summary>
        public string Type { get; } = type;

        /// <summary>
        /// The faction they fight for.
        /// </summary>
        public string? Faction { get; } = faction;

        /// <summary>
        /// Their tier.
        /// </summary>
        public Tier Tier { get; set; } = tier;

        /// <summary>
        /// The hour they recover; null when ready.
        /// </summary>
        public long? RecoversAt { get; set; }

        /// <summary>
        /// The person as dependents read them.
        /// </summary>
        public StockedPerson Info() =>
            new(Id, Node, Type, Faction, Tier, RecoversAt is null ? PersonState.Ready : PersonState.KnockedOut, RecoversAt);
    }

    /// <summary>
    /// Every stocked person, by id.
    /// </summary>
    internal IEnumerable<Person> All => _people.Values;

    /// <summary>
    /// The people at <paramref name="nodeId"/>, by id.
    /// </summary>
    public IReadOnlyList<StockedPerson> People(string nodeId) => [.. At(nodeId).Select(p => p.Info())];

    /// <summary>
    /// The people at <paramref name="nodeId"/> as the stock keeps them, by id.
    /// </summary>
    IReadOnlyCollection<Person> At(string nodeId) => _byNode.TryGetValue(nodeId, out var here) ? here.Values : [];

    /// <summary>
    /// Puts a person in the stock at their node.
    /// </summary>
    void Insert(Person p)
    {
        _people.Add(p.Id, p);
        Arrive(p);
    }

    /// <summary>
    /// Lists a person at the node they are at.
    /// </summary>
    void Arrive(Person p)
    {
        if (!_byNode.TryGetValue(p.Node, out var here)) _byNode[p.Node] = here = [];
        here.Add(p.Id, p);
    }

    /// <summary>
    /// Takes a person off the list of the node they are at.
    /// </summary>
    void Leave(Person p) => _byNode[p.Node].Remove(p.Id);

    /// <summary>
    /// The person with <paramref name="id"/>; null when there is none.
    /// </summary>
    public StockedPerson? Find(long id) => _people.TryGetValue(id, out var p) ? p.Info() : null;

    /// <summary>
    /// The node's stock in sum; null when the network has no such node.
    /// </summary>
    public StockSummary? Summary(string nodeId)
    {
        if (_network.Node(nodeId) is null) return null;

        var here = At(nodeId);
        var counts = here
            .GroupBy(p => (p.Type, p.Tier))
            .OrderBy(g => g.Key.Type, StringComparer.Ordinal)
            .ThenBy(g => g.Key.Tier)
            .Select(g => new SquadCount(g.Key.Type, g.Key.Tier, g.Count(p => p.RecoversAt is null), g.Count(p => p.RecoversAt is not null)))
            .ToList();
        double points = here.Sum(Worth);
        return new StockSummary(nodeId, here.Count(p => p.RecoversAt is null), here.Count(p => p.RecoversAt is not null), points,
            SquadPrices.Cats(points), here.Sum(p => SquadPrices.MaintenanceCatsPerWeek(p.Tier)), counts);
    }

    /// <summary>
    /// What a person is worth, in points (0 when their type is gone).
    /// </summary>
    double Worth(Person p) => Catalog.Find(p.Type)?.Worth(p.Tier) ?? 0;

    #endregion

    #region Seeding

    /// <summary>
    /// Stocks each garrison's squads at its node: <c>Squads × round(Heads)</c> people at the type's base tier, fighting for the type's faction, else
    /// the node's holder. Raises no events: this is the world's starting state. Seeds for a missing node or type are skipped.
    /// </summary>
    internal void Seed(IEnumerable<GarrisonSeed> garrisons)
    {
        foreach (var g in garrisons)
        {
            if (Catalog.Find(g.SquadType) is not { } type || _network.Node(g.NodeId) is not { } node) continue;

            int people = g.Squads * HeadsOf(type);
            for (int i = 0; i < people; i++) Stock(g.NodeId, type.Id, type.Faction ?? node.Owner, type.BaseTier);
        }
    }

    /// <summary>
    /// The whole number of people one squad of <paramref name="type"/> stocks: its expected size rounded, at least 1 when above 0.
    /// </summary>
    public static int HeadsOf(SquadType type) => type.Heads <= 0 ? 0 : Math.Max(1, (int)Math.Round(type.Heads, MidpointRounding.AwayFromZero));

    /// <summary>
    /// Adds one person and returns their id.
    /// </summary>
    long Stock(string node, string type, string? faction, Tier tier)
    {
        long id = NextId++;
        Insert(new Person(id, node, type, faction, tier));
        return id;
    }

    #endregion

    #region Commands

    /// <summary>
    /// Stocks <paramref name="count"/> new people (<see cref="ILogisticsMod.AddPeople"/>); <see cref="PeopleAdded"/>.
    /// </summary>
    public StockResult Add(string nodeId, string typeId, int count, Tier? tier = null, string? faction = null)
    {
        if (_network.Node(nodeId) is not { } node) return StockResult.UnknownNode;
        if (Catalog.Find(typeId) is not { } type) return StockResult.UnknownSquadType;
        if (count < 1) return StockResult.NoChange;

        var at = tier ?? type.BaseTier;
        var ids = new long[count];
        for (int i = 0; i < count; i++) ids[i] = Stock(nodeId, type.Id, faction ?? type.Faction ?? node.Owner, at);

        _network.Raise(new PeopleAdded(_network.Hour, nodeId, type.Id, at, ids));
        return StockResult.Done;
    }

    /// <summary>
    /// Knocks a ready person out for <paramref name="hours"/> (at least 1); <see cref="PersonKnockedOut"/>.
    /// </summary>
    public StockResult KnockOut(long id, long hours)
    {
        if (!_people.TryGetValue(id, out var p)) return StockResult.UnknownPerson;
        if (p.RecoversAt is not null) return StockResult.NoChange;

        p.RecoversAt = _network.Hour + Math.Max(1, hours);
        _network.Raise(new PersonKnockedOut(_network.Hour, p.Node, id, p.RecoversAt.Value));
        return StockResult.Done;
    }

    /// <summary>
    /// A person dies and leaves the stock; <see cref="PersonDied"/>.
    /// </summary>
    public StockResult Kill(long id)
    {
        if (!_people.Remove(id, out var p)) return StockResult.UnknownPerson;

        Leave(p);
        _network.Raise(new PersonDied(_network.Hour, p.Node, id, p.Type, p.Tier));
        return StockResult.Done;
    }

    /// <summary>
    /// Moves a person to another node; <see cref="PersonMoved"/> (raised for the node they left).
    /// </summary>
    public StockResult Move(long id, string toNodeId)
    {
        if (!_people.TryGetValue(id, out var p)) return StockResult.UnknownPerson;
        if (_network.Node(toNodeId) is null) return StockResult.UnknownNode;
        if (p.Node == toNodeId) return StockResult.NoChange;

        string from = p.Node;
        Leave(p);
        p.Node = toNodeId;
        Arrive(p);
        _network.Raise(new PersonMoved(_network.Hour, from, id, toNodeId));
        return StockResult.Done;
    }

    /// <summary>
    /// Sets a person's tier; <see cref="TierChanged"/>.
    /// </summary>
    public StockResult SetTier(long id, Tier tier)
    {
        if (!_people.TryGetValue(id, out var p)) return StockResult.UnknownPerson;
        if (p.Tier == tier) return StockResult.NoChange;

        var from = p.Tier;
        p.Tier = tier;
        _network.Raise(new TierChanged(_network.Hour, p.Node, id, from, tier));
        return StockResult.Done;
    }

    /// <summary>
    /// Knocked-out people whose time has come by <paramref name="hour"/> are ready again; <see cref="PersonRecovered"/>, in id order.
    /// </summary>
    internal void Recover(long hour)
    {
        foreach (var p in _people.Values)
        {
            if (p.RecoversAt is not { } at || at > hour) continue;

            p.RecoversAt = null;
            _network.Raise(new PersonRecovered(hour, p.Node, p.Id));
        }
    }

    #endregion

    #region Save and hash

    /// <summary>
    /// Empties the stock and sets the next id (load, before the saved people are put back).
    /// </summary>
    internal void Clear(long nextId)
    {
        _people.Clear();
        _byNode.Clear();
        NextId = Math.Max(1, nextId);
    }

    /// <summary>
    /// Puts a saved person back; false when the id is taken.
    /// </summary>
    internal bool Restore(long id, string node, string type, string? faction, Tier tier, long? recoversAt)
    {
        if (id < 1 || _people.ContainsKey(id)) return false;

        Insert(new Person(id, node, type, faction, tier) { RecoversAt = recoversAt });
        NextId = Math.Max(NextId, id + 1);
        return true;
    }

    /// <summary>
    /// Adds the stock to a world's state hash: the next id and every person's node, type, faction, tier and recovery hour.
    /// </summary>
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(NextId);
        hasher.Add(_people.Count);
        foreach (var p in _people.Values)
        {
            hasher.Add(p.Id);
            hasher.Add(Rng.StableHash(p.Node));
            hasher.Add(Rng.StableHash(p.Type));
            hasher.Add(p.Faction is null ? 0UL : Rng.StableHash(p.Faction));
            hasher.Add((int)p.Tier);
            hasher.Add(p.RecoversAt ?? -1);
        }
    }

    #endregion
}
