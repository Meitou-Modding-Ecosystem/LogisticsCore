using Meitou.Data.Gameplay;

namespace Logistics.Core;

/// <summary>
/// A deposit a node starts a world with.
/// </summary>
public sealed record DepositSeed(string NodeId, string Good, double PerDay);

/// <summary>
/// A facility a node starts a world with, working.
/// </summary>
public sealed record FacilitySeed(string NodeId, string Type);

/// <summary>
/// What a world's economy starts with (docs/economy.md "Seeding"): the catalog, each node's deposits and working facilities, the goods each
/// faction bans (FACTION id to good ids), the nodes whose slot count replaces their kind of town's (node id to slots), and the good each item
/// sold to a shopkeeper counts as (item record id to good, docs/economy.md "Items"), and the estates (estate node id to its parent's,
/// docs/economy.md "Estates").
/// </summary>
public sealed record EconomySetup(EconomyCatalog Catalog, IReadOnlyList<DepositSeed> Deposits, IReadOnlyList<FacilitySeed> Facilities,
    IReadOnlyDictionary<string, IReadOnlySet<string>> Bans, IReadOnlyDictionary<string, int>? Slots = null,
    IReadOnlyDictionary<string, ItemGood>? Items = null, IReadOnlyDictionary<string, string>? Estates = null)
{
    /// <summary>
    /// No goods, deposits or facilities.
    /// </summary>
    public static EconomySetup Empty { get; } = new(EconomyCatalog.Empty, [], [], new Dictionary<string, IReadOnlySet<string>>());

    /// <summary>
    /// Whether <paramref name="faction"/> bans <paramref name="good"/>.
    /// </summary>
    public bool IsBanned(string? faction, string good) => faction is not null && Bans.TryGetValue(faction, out var goods) && goods.Contains(good);

    /// <summary>
    /// How many facilities <paramref name="node"/> holds: its slot count when one is set, else its kind of town's
    /// (<see cref="EconomyCatalog.SlotsOf"/>).
    /// </summary>
    public int SlotsOf(NodeSeed node) => Slots is not null && Slots.TryGetValue(node.Id, out int slots) ? slots : EconomyCatalog.SlotsOf(node.Site);

    /// <summary>
    /// The good <paramref name="itemId"/> sold to a shopkeeper counts as; null for an item that counts as none.
    /// </summary>
    public ItemGood? ItemGoodOf(string itemId) => Items?.GetValueOrDefault(itemId);

    /// <summary>
    /// The node <paramref name="nodeId"/> is an estate of; null for one that is no estate.
    /// </summary>
    public string? ParentOf(string nodeId) => Estates?.GetValueOrDefault(nodeId);

    /// <summary>
    /// This setup with <paramref name="items"/> (item record id to good) and the dependents' item mappings over them (the last for an item wins;
    /// 0 a piece ignores the item). A mapping to a good the catalog lacks is logged and ignored.
    /// </summary>
    public EconomySetup WithItems(IReadOnlyDictionary<string, ItemGood> items, EconomyRules rules, Action<string> log)
    {
        var all = items
            .Where(e => Catalog.Good(e.Value.Good) is not null)
            .ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal);
        foreach (var rule in rules.Items)
        {
            if (Catalog.Good(rule.Good) is null)
            {
                log($"{rule.Mod}: item {rule.Item} as {rule.Good} ignored: no such good");
                continue;
            }

            if (rule.PerItem == 0) all.Remove(rule.Item);
            else all[rule.Item] = new ItemGood(rule.Good, rule.PerItem);
        }

        return this with { Items = all };
    }

    /// <summary>
    /// This setup with <paramref name="estates"/> (estate node id to parent node id) and the dependents' estate links over them (the last for a node
    /// wins; a null parent makes it no estate). A link naming a node the world lacks, or to a parent that is an estate itself, is logged and
    /// ignored.
    /// </summary>
    public EconomySetup WithEstates(IReadOnlyDictionary<string, string> estates, EconomyRules rules, IReadOnlyList<NodeSeed> nodes, Action<string> log)
    {
        var ids = nodes.Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
        var all = estates
            .Where(e => ids.Contains(e.Key) && ids.Contains(e.Value))
            .ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal);
        foreach (var rule in rules.Estates)
        {
            if (!ids.Contains(rule.NodeId) || rule.Parent is { } p && !ids.Contains(p))
            {
                log($"{rule.Mod}: estate {rule.NodeId} of {rule.Parent} ignored: the world has no such node");
                continue;
            }

            if (rule.Parent is null) all.Remove(rule.NodeId);
            else all[rule.NodeId] = rule.Parent;
        }

        foreach (string chained in all.Where(e => all.ContainsKey(e.Value)).Select(e => e.Key).ToList())
        {
            log($"estate {chained} of {all[chained]} ignored: its parent is an estate itself");
            all.Remove(chained);
        }

        return this with { Estates = all };
    }

    #region Building

    /// <summary>
    /// The setup of <paramref name="nodes"/>: the catalog with the dependents' goods and facility types (<see cref="EconomyRules.Apply"/>);
    /// deposits from <paramref name="depositsByTown"/> (TOWN record id to good ids, each the good's <see cref="GoodType.DepositYield"/>), then the
    /// dependents' by town record, then by node; bans from <paramref name="bans"/> and the dependents'; slot counts from
    /// <paramref name="slotsByTown"/> (TOWN record id to slots), then the dependents' by town record, then by node; facilities from the default
    /// policy (<see cref="DefaultFacilities"/>), then the dependents' lists. A rule for a node, good or type the world lacks is logged and ignored.
    /// </summary>
    public static EconomySetup Build(IReadOnlyList<NodeSeed> nodes, EconomyCatalog catalog,
        IReadOnlyDictionary<string, IReadOnlyList<string>> depositsByTown, IReadOnlyDictionary<string, IReadOnlySet<string>> bans, EconomyRules rules,
        Action<string> log, IReadOnlyDictionary<string, int>? slotsByTown = null)
        => Build(nodes, catalog, depositsByTown, bans, rules, log, slotsByTown, null);

    /// <summary>
    /// As above, with each owner's food deposits (<see cref="GoodType.FoodDeposit"/>) yielding <paramref name="foodFactorByOwner"/> times their
    /// yield (1 for an owner not listed), so every major can be given the same food margin.
    /// </summary>
    public static EconomySetup Build(IReadOnlyList<NodeSeed> nodes, EconomyCatalog catalog,
        IReadOnlyDictionary<string, IReadOnlyList<string>> depositsByTown, IReadOnlyDictionary<string, IReadOnlySet<string>> bans, EconomyRules rules,
        Action<string> log, IReadOnlyDictionary<string, int>? slotsByTown, IReadOnlyDictionary<string, double>? foodFactorByOwner)
        => Build(nodes, catalog, depositsByTown, bans, rules, log, slotsByTown, foodFactorByOwner, null);

    /// <summary>
    /// As above, with each owner's other deposits (fibre, hemp, ores, stone, salvage) yielding <paramref name="rawFactorByOwner"/> times their
    /// usual yield (1 for an owner not listed), so each major's trade surplus can be set.
    /// </summary>
    public static EconomySetup Build(IReadOnlyList<NodeSeed> nodes, EconomyCatalog catalog,
        IReadOnlyDictionary<string, IReadOnlyList<string>> depositsByTown, IReadOnlyDictionary<string, IReadOnlySet<string>> bans, EconomyRules rules,
        Action<string> log, IReadOnlyDictionary<string, int>? slotsByTown, IReadOnlyDictionary<string, double>? foodFactorByOwner,
        IReadOnlyDictionary<string, double>? rawFactorByOwner)
    {
        catalog = rules.Apply(catalog, log);
        var byId = nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var factors = new Factors(foodFactorByOwner, rawFactorByOwner);
        var deposits = SeedDeposits(nodes, catalog, depositsByTown, rules, byId, log, factors);
        var allBans = SeedBans(catalog, bans, rules, log);
        var slots = SeedSlots(nodes, slotsByTown, rules, byId, log);
        var draft = new EconomySetup(catalog, deposits, [], allBans, slots);
        var facilities = SeedFacilities(draft, nodes, rules, byId, log);
        return draft with { Facilities = facilities };
    }

    /// <summary>
    /// The owners' yield factors: food deposits take <see cref="Food"/>, the rest <see cref="Raw"/> (1 for no owner or one not listed).
    /// </summary>
    sealed record Factors(IReadOnlyDictionary<string, double>? Food, IReadOnlyDictionary<string, double>? Raw)
    {
        /// <summary>
        /// What one deposit of <paramref name="good"/> yields a day at a node held by <paramref name="owner"/>.
        /// </summary>
        public double Yield(GoodType good, string? owner) => good.DepositYield * FactorOf(good.FoodDeposit ? Food : Raw, owner);

        /// <summary>
        /// An owner's factor in a table, 1 for no owner or one not listed.
        /// </summary>
        static double FactorOf(IReadOnlyDictionary<string, double>? factors, string? owner) =>
            owner is not null && factors?.TryGetValue(owner, out double f) == true ? f : 1;
    }

    /// <summary>
    /// The deposits: the table's by TOWN record, then the dependents' by town record, then the dependents' by node (the last for a node and good
    /// wins; 0 removes it). A deposit by town record without an amount takes the good's yield and the owner's factor.
    /// </summary>
    static List<DepositSeed> SeedDeposits(IReadOnlyList<NodeSeed> nodes, EconomyCatalog catalog,
        IReadOnlyDictionary<string, IReadOnlyList<string>> byTown, EconomyRules rules, Dictionary<string, NodeSeed> byId, Action<string> log,
        Factors factors)
    {
        var table = new SortedDictionary<(string Node, string Good), double>();
        var towns = nodes.Where(n => n.Kind == NodeKind.Ownable && n.Record is not null).ToLookup(n => n.Record!, StringComparer.Ordinal);
        foreach (var (town, goods) in byTown)
        {
            foreach (var node in towns[town])
            {
                foreach (var good in goods.Select(catalog.Good).OfType<GoodType>()) Put(table, node.Id, good.Id, factors.Yield(good, node.Owner));
            }
        }

        foreach (var rule in rules.TownDeposits)
        {
            if (catalog.Good(rule.Good) is not { } good || !towns.Contains(rule.Town))
            {
                log($"{rule.Mod}: deposit of {rule.Good} at town {rule.Town} ignored: the world has no such placed town or good");
                continue;
            }

            foreach (var node in towns[rule.Town]) Put(table, node.Id, good.Id, rule.PerDay ?? factors.Yield(good, node.Owner));
        }

        foreach (var rule in rules.Deposits)
        {
            if (!byId.ContainsKey(rule.NodeId) || catalog.Good(rule.Good) is null)
            {
                log($"{rule.Mod}: deposit of {rule.Good} at {rule.NodeId} ignored: the world has no such node or good");
                continue;
            }

            Put(table, rule.NodeId, rule.Good, rule.PerDay);
        }

        return [.. table.Select(e => new DepositSeed(e.Key.Node, e.Key.Good, e.Value))];
    }

    /// <summary>
    /// Sets a node's deposit of a good, or removes it for 0.
    /// </summary>
    static void Put(SortedDictionary<(string Node, string Good), double> table, string node, string good, double perDay)
    {
        if (perDay == 0) table.Remove((node, good));
        else table[(node, good)] = perDay;
    }

    /// <summary>
    /// The slot counts: the table's by TOWN record, then the dependents' by town record, then by node (the last for a node wins).
    /// </summary>
    static Dictionary<string, int> SeedSlots(IReadOnlyList<NodeSeed> nodes, IReadOnlyDictionary<string, int>? byTown, EconomyRules rules,
        Dictionary<string, NodeSeed> byId, Action<string> log)
    {
        var slots = new Dictionary<string, int>(StringComparer.Ordinal);
        var towns = nodes.Where(n => n.Kind == NodeKind.Ownable && n.Record is not null).ToLookup(n => n.Record!, StringComparer.Ordinal);
        foreach (var (town, count) in byTown ?? new Dictionary<string, int>())
        {
            foreach (var node in towns[town]) slots[node.Id] = count;
        }

        foreach (var rule in rules.TownSlots)
        {
            if (!towns.Contains(rule.Town)) log($"{rule.Mod}: slots for town {rule.Town} ignored: the world has no such placed town");
            foreach (var node in towns[rule.Town]) slots[node.Id] = rule.Slots;
        }

        foreach (var rule in rules.Slots)
        {
            if (byId.ContainsKey(rule.NodeId)) slots[rule.NodeId] = rule.Slots;
            else log($"{rule.Mod}: slots for {rule.NodeId} ignored: the world has no such node");
        }

        return slots;
    }

    /// <summary>
    /// The bans: the given ones and the dependents'.
    /// </summary>
    static Dictionary<string, IReadOnlySet<string>> SeedBans(EconomyCatalog catalog, IReadOnlyDictionary<string, IReadOnlySet<string>> bans,
        EconomyRules rules, Action<string> log)
    {
        var all = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var (faction, goods) in bans) all[faction] = new SortedSet<string>(goods, StringComparer.Ordinal);
        foreach (var rule in rules.Bans)
        {
            if (catalog.Good(rule.Good) is null)
            {
                log($"{rule.Mod}: ban of {rule.Good} for {rule.Faction} ignored: no such good");
                continue;
            }

            if (!all.TryGetValue(rule.Faction, out var goods)) all[rule.Faction] = goods = new SortedSet<string>(StringComparer.Ordinal);
            goods.Add(rule.Good);
        }

        return all.ToDictionary(e => e.Key, e => (IReadOnlySet<string>)e.Value, StringComparer.Ordinal);
    }

    /// <summary>
    /// The facilities: the default policy's, with each node a dependent lists replaced by its list (the last for a node wins). A listed type the
    /// catalog lacks, or one past the node's slots or against the chain rule, is logged and left out.
    /// </summary>
    static List<FacilitySeed> SeedFacilities(EconomySetup setup, IReadOnlyList<NodeSeed> nodes, EconomyRules rules, Dictionary<string, NodeSeed> byId,
        Action<string> log)
    {
        var placed = DefaultFacilities(setup, nodes);
        var lists = new SortedDictionary<string, EconomyRules.FacilitiesRule>(StringComparer.Ordinal);
        foreach (var rule in rules.Facilities)
        {
            if (byId.ContainsKey(rule.NodeId)) lists[rule.NodeId] = rule;
            else log($"{rule.Mod}: facilities for {rule.NodeId} ignored: the world has no such node");
        }

        foreach (var (nodeId, rule) in lists)
        {
            placed.RemoveAll(f => f.NodeId == nodeId);
            var here = new List<string>();
            foreach (string type in rule.Types)
            {
                if (Placeable(setup, byId[nodeId], here, type) is { } why) log($"{rule.Mod}: {type} at {nodeId} left out: {why}");
                else here.Add(type);
            }

            placed.AddRange(here.Select(t => new FacilitySeed(nodeId, t)));
        }

        return [.. placed.OrderBy(f => f.NodeId, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Why <paramref name="type"/> can't join <paramref name="here"/> at <paramref name="node"/>; null when it can.
    /// </summary>
    static string? Placeable(EconomySetup setup, NodeSeed node, List<string> here, string type)
    {
        if (setup.Catalog.Facility(type) is not { } t) return "no such facility type";
        if (here.Count >= setup.SlotsOf(node)) return "no free slot";
        if (node.Site == TownType.Military && !t.ArmsWork) return "a military node holds arms work only";
        if (!setup.Catalog.ChainAllows(here, type)) return "the chain rule";
        return null;
    }

    #endregion

    #region Default policy

    /// <summary>
    /// The default seeding, standing in for the town buildings placed by hand later: each held node with slots, in id order, first takes the
    /// facilities that work its own deposits, in the catalog's order (<see cref="EconomyCatalog.FacilitiesInOrder"/>; each type that is not arms
    /// work and whose seeding goods, <see cref="EconomyCatalog.SeedGoods"/>, include one of the node's deposits, unless its holder bans the output;
    /// for Draft 18: refinery for iron, mill for stone, kitchen for grain, produce or meat, brewery for grain or produce, loom for fibre or hemp,
    /// workshop for copper or salvage, dryshed for hemp), as slots and the chain rule allow; then each faction on the production map (holding a
    /// deposit) without one of each arms work type (smithy, armoury, clinic) gets one at its first node with room (military bases first, then
    /// towns). Factions with no deposits (bandits, minor towns) start with none, their slots free.
    /// </summary>
    public static List<FacilitySeed> DefaultFacilities(EconomySetup setup, IReadOnlyList<NodeSeed> nodes)
    {
        var held = nodes
            .Where(n => n.Kind == NodeKind.Ownable && n.Owner is not null && setup.SlotsOf(n) > 0)
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToList();
        var here = held.ToDictionary(n => n.Id, _ => new List<string>(), StringComparer.Ordinal);

        foreach (var node in held)
        {
            var goods = setup.Deposits.Where(d => d.NodeId == node.Id).Select(d => d.Good).ToHashSet(StringComparer.Ordinal);
            foreach (string type in Wanted(setup, node, goods)) TryPlace(setup, node, here[node.Id], type);
        }

        var producers = setup.Deposits.Select(d => d.NodeId).ToHashSet(StringComparer.Ordinal);
        var factions = held
            .GroupBy(n => n.Owner!, StringComparer.Ordinal)
            .Where(g => g.Any(n => producers.Contains(n.Id)))
            .OrderBy(g => g.Key, StringComparer.Ordinal);
        foreach (var faction in factions) PlaceArmsWork(setup, [.. faction], here);

        return [.. held.SelectMany(n => here[n.Id].Select(t => new FacilitySeed(n.Id, t)))];
    }

    /// <summary>
    /// Gives a faction's <paramref name="nodes"/> each arms kind they lack, at the first node with room.
    /// </summary>
    static void PlaceArmsWork(EconomySetup setup, List<NodeSeed> nodes, Dictionary<string, List<string>> here)
    {
        var order = nodes.OrderBy(ArmsPreference).ThenBy(n => n.Id, StringComparer.Ordinal).ToList();
        foreach (string type in setup.Catalog.FacilitiesInOrder.Where(t => t.ArmsWork).Select(t => t.Id))
        {
            if (nodes.Any(n => here[n.Id].Contains(type))) continue;

            foreach (var node in order)
            {
                if (TryPlace(setup, node, here[node.Id], type)) break;
            }
        }
    }

    /// <summary>
    /// The facilities a node's own deposits call for, in the order they are placed.
    /// </summary>
    static IEnumerable<string> Wanted(EconomySetup setup, NodeSeed node, HashSet<string> goods) => setup.Catalog.FacilitiesInOrder
        .Where(t => !t.ArmsWork && EconomyCatalog.SeedGoods(t).Any(goods.Contains) && !setup.IsBanned(node.Owner, t.Output))
        .Select(t => t.Id);

    /// <summary>
    /// Where arms work goes first: military bases, then towns, then the rest.
    /// </summary>
    static int ArmsPreference(NodeSeed node) => node.Site switch
    {
        TownType.Military => 0,
        TownType.Town => 1,
        _ => 2,
    };

    /// <summary>
    /// Adds <paramref name="type"/> to <paramref name="here"/> when the catalog has it, it is not there yet and the node allows it.
    /// </summary>
    static bool TryPlace(EconomySetup setup, NodeSeed node, List<string> here, string type)
    {
        if (here.Contains(type) || Placeable(setup, node, here, type) is not null) return false;

        here.Add(type);
        return true;
    }

    #endregion
}
