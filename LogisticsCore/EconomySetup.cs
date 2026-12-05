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
/// faction bans (FACTION id to good ids), and the nodes whose slot count replaces their kind of town's (node id to slots).
/// </summary>
public sealed record EconomySetup(EconomyCatalog Catalog, IReadOnlyList<DepositSeed> Deposits, IReadOnlyList<FacilitySeed> Facilities,
    IReadOnlyDictionary<string, IReadOnlySet<string>> Bans, IReadOnlyDictionary<string, int>? Slots = null)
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

    #region Building

    /// <summary>
    /// The setup of <paramref name="nodes"/>: deposits from <paramref name="depositsByName"/> (town name to good ids, the farm or mine yield each),
    /// then the dependents' deposits; bans from <paramref name="bans"/> and the dependents'; slot counts from <paramref name="slotsByName"/> (town
    /// name to slots), then the dependents'; facilities from the default policy (<see cref="DefaultFacilities"/>), then the dependents' lists. A rule
    /// for a node, good or type the world lacks is logged and ignored.
    /// </summary>
    public static EconomySetup Build(IReadOnlyList<NodeSeed> nodes, EconomyCatalog catalog,
        IReadOnlyDictionary<string, IReadOnlyList<string>> depositsByName, IReadOnlyDictionary<string, IReadOnlySet<string>> bans, EconomyRules rules,
        Action<string> log, IReadOnlyDictionary<string, int>? slotsByName = null)
        => Build(nodes, catalog, depositsByName, bans, rules, log, slotsByName, null);

    /// <summary>
    /// As above, with each owner's food deposits yielding <paramref name="foodFactorByOwner"/> times <see cref="EconomyCatalog.FoodYield"/> (1 for
    /// an owner not listed), so every major can be given the same food margin.
    /// </summary>
    public static EconomySetup Build(IReadOnlyList<NodeSeed> nodes, EconomyCatalog catalog,
        IReadOnlyDictionary<string, IReadOnlyList<string>> depositsByName, IReadOnlyDictionary<string, IReadOnlySet<string>> bans, EconomyRules rules,
        Action<string> log, IReadOnlyDictionary<string, int>? slotsByName, IReadOnlyDictionary<string, double>? foodFactorByOwner)
        => Build(nodes, catalog, depositsByName, bans, rules, log, slotsByName, foodFactorByOwner, null);

    /// <summary>
    /// As above, with each owner's other deposits (fibre, hemp, ores, stone, salvage) yielding <paramref name="rawFactorByOwner"/> times their
    /// usual yield (1 for an owner not listed), so each major's trade surplus can be set.
    /// </summary>
    public static EconomySetup Build(IReadOnlyList<NodeSeed> nodes, EconomyCatalog catalog,
        IReadOnlyDictionary<string, IReadOnlyList<string>> depositsByName, IReadOnlyDictionary<string, IReadOnlySet<string>> bans, EconomyRules rules,
        Action<string> log, IReadOnlyDictionary<string, int>? slotsByName, IReadOnlyDictionary<string, double>? foodFactorByOwner,
        IReadOnlyDictionary<string, double>? rawFactorByOwner)
    {
        var byId = nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var deposits = SeedDeposits(nodes, catalog, depositsByName, rules, byId, log, foodFactorByOwner, rawFactorByOwner);
        var allBans = SeedBans(catalog, bans, rules, log);
        var slots = SeedSlots(nodes, slotsByName, rules, byId, log);
        var draft = new EconomySetup(catalog, deposits, [], allBans, slots);
        var facilities = SeedFacilities(draft, nodes, rules, byId, log);
        return draft with { Facilities = facilities };
    }

    /// <summary>
    /// The deposits: the table's by town name (food and other goods scaled by the owner's factors), then the dependents' (the last for a node and
    /// good wins; 0 removes it).
    /// </summary>
    static List<DepositSeed> SeedDeposits(IReadOnlyList<NodeSeed> nodes, EconomyCatalog catalog,
        IReadOnlyDictionary<string, IReadOnlyList<string>> byName, EconomyRules rules, Dictionary<string, NodeSeed> byId, Action<string> log,
        IReadOnlyDictionary<string, double>? foodFactorByOwner, IReadOnlyDictionary<string, double>? rawFactorByOwner)
    {
        var table = new SortedDictionary<(string Node, string Good), double>();
        foreach (var node in nodes.Where(n => n.Kind == NodeKind.Ownable))
        {
            if (!byName.TryGetValue(node.Name, out var goods)) continue;

            double food = FactorOf(foodFactorByOwner, node.Owner), raw = FactorOf(rawFactorByOwner, node.Owner);
            foreach (string good in goods.Where(g => catalog.Good(g) is not null))
            {
                table[(node.Id, good)] = YieldOf(good) * (YieldOf(good) == EconomyCatalog.FoodYield ? food : raw);
            }
        }

        foreach (var rule in rules.Deposits)
        {
            if (!byId.ContainsKey(rule.NodeId) || catalog.Good(rule.Good) is null)
            {
                log($"{rule.Mod}: deposit of {rule.Good} at {rule.NodeId} ignored: the world has no such node or good");
                continue;
            }

            if (rule.PerDay == 0) table.Remove((rule.NodeId, rule.Good));
            else table[(rule.NodeId, rule.Good)] = rule.PerDay;
        }

        return [.. table.Select(e => new DepositSeed(e.Key.Node, e.Key.Good, e.Value))];
    }

    /// <summary>
    /// An owner's factor in a table, 1 for no owner or one not listed.
    /// </summary>
    static double FactorOf(IReadOnlyDictionary<string, double>? factors, string? owner) =>
        owner is not null && factors?.TryGetValue(owner, out double f) == true ? f : 1;

    /// <summary>
    /// A raw good's daily yield at a deposit: a food deposit's for grain, produce and meat, a mine's for ores, stone and salvage, a farm's for
    /// fibre and hemp.
    /// </summary>
    public static double YieldOf(string good) => good switch
    {
        "vanilla:grain" or "vanilla:produce" or "vanilla:meat" => EconomyCatalog.FoodYield,
        "vanilla:iron" or "vanilla:copper" or "vanilla:stone" or "vanilla:salvage" => EconomyCatalog.MineYield,
        _ => EconomyCatalog.FarmYield,
    };

    /// <summary>
    /// The slot counts: the table's by town name, then the dependents' (the last for a node wins).
    /// </summary>
    static Dictionary<string, int> SeedSlots(IReadOnlyList<NodeSeed> nodes, IReadOnlyDictionary<string, int>? byName, EconomyRules rules,
        Dictionary<string, NodeSeed> byId, Action<string> log)
    {
        var slots = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var node in nodes.Where(n => n.Kind == NodeKind.Ownable))
        {
            if (byName is not null && byName.TryGetValue(node.Name, out int count)) slots[node.Id] = count;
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
    /// The facility kinds that make arms and medicine, which every faction gets one of.
    /// </summary>
    static readonly string[] ArmsWork = ["vanilla:smithy", "vanilla:armoury", "vanilla:clinic"];

    /// <summary>
    /// The default seeding, standing in for the town buildings placed by hand later: each held node with slots, in id order, first takes the
    /// facilities that work its own deposits (refinery for iron, mill for stone, kitchen for grain, produce or meat, brewery for grain or produce,
    /// loom for fibre or hemp, workshop for copper or salvage, dryshed for hemp unless its holder bans hashish), as slots and the chain rule allow;
    /// then each faction on the production map (holding a deposit) without a smithy, armoury or clinic gets one at its first node with room
    /// (military bases first, then towns). Factions with no deposits (bandits, minor towns) start with none, their slots free.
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
        foreach (string type in ArmsWork)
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
    static IEnumerable<string> Wanted(EconomySetup setup, NodeSeed node, HashSet<string> goods)
    {
        bool Has(params string[] names) => names.Any(n => goods.Contains(EconomyCatalog.Id(n)));

        if (Has("iron")) yield return "vanilla:refinery";
        if (Has("stone")) yield return "vanilla:mill";
        if (Has("grain", "produce", "meat")) yield return "vanilla:kitchen";
        if (Has("grain", "produce")) yield return "vanilla:brewery";
        if (Has("fibre", "hemp")) yield return "vanilla:loom";
        if (Has("copper", "salvage")) yield return "vanilla:workshop";
        if (Has("hemp") && !setup.IsBanned(node.Owner, "vanilla:hashish")) yield return "vanilla:dryshed";
    }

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
