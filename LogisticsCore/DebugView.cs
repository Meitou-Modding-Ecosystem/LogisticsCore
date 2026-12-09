using System.Numerics;

namespace Logistics.Core;

/// <summary>
/// What the debug tools show (docs/logistics-core.md "Debug tools"): a copy of the network that the system makes after each step that changed it, so
/// the console and the F10 rows read it on the host's thread while a tick runs.
/// </summary>
public sealed record DebugView(long Hour, long Ahead, IReadOnlyList<GoodType> Goods, IReadOnlyList<DebugNode> Nodes)
{
    /// <summary>
    /// The trade policy's copy, when the policy runs.
    /// </summary>
    public Policy.PolicyView? Policy { get; init; }

    /// <summary>
    /// A faction's shown name by its id.
    /// </summary>
    public Func<string, string> FactionName { get; init; } = id => id;

    /// <summary>
    /// The view of <paramref name="network"/> now; <paramref name="names"/> gives a faction's shown name, <paramref name="positions"/> a node's place.
    /// </summary>
    public static DebugView Of(LogisticsNetwork network, Func<string, string> names, IReadOnlyDictionary<string, Vector3> positions) =>
        Of(network, names, positions, null);

    /// <summary>
    /// The view as above, with the trade policy's copy <paramref name="policy"/>.
    /// </summary>
    public static DebugView Of(LogisticsNetwork network, Func<string, string> names, IReadOnlyDictionary<string, Vector3> positions,
        Policy.PolicyView? policy)
    {
        var economy = network.Economy;
        var nodes = network.Nodes()
            .Select(n => NodeOf(network, economy, n, names, positions))
            .ToList();
        return new DebugView(network.Hour, network.Ahead, [.. economy.Catalog.Goods], nodes) { Policy = policy, FactionName = names };
    }

    /// <summary>
    /// A node's name by its id (the id when unknown).
    /// </summary>
    public string NodeName(string id) => Nodes.FirstOrDefault(n => n.Info.Id == id)?.Info.Name ?? id;

    /// <summary>
    /// One node's copy.
    /// </summary>
    static DebugNode NodeOf(LogisticsNetwork network, Economy economy, NodeInfo n, Func<string, string> names,
        IReadOnlyDictionary<string, Vector3> positions)
    {
        var stock = network.Squads.Summary(n.Id);
        return new DebugNode(n, n.Owner is null ? "nobody" : names(n.Owner), economy.FactionFactor(n.Owner),
            positions.TryGetValue(n.Id, out var p) ? p : null, economy.Setup.ParentOf(n.Id), economy.Home(n.Id), economy.Slots(n.Id),
            new Dictionary<string, double>(economy.Goods(n.Id)), economy.Deposits(n.Id), economy.Facilities(n.Id), stock?.Ready ?? 0,
            stock?.KnockedOut ?? 0, stock?.Points ?? 0, network.IsPenalized(n.Id));
    }

    /// <summary>
    /// The good with id, name or name start <paramref name="text"/> (case ignored); null when none or more than one name starts so.
    /// </summary>
    public GoodType? Good(string text)
    {
        var exact = Goods.FirstOrDefault(g => g.Id.Equals(text, StringComparison.OrdinalIgnoreCase)
            || g.Name.Equals(text, StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact;

        var starts = Goods.Where(g => g.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase)).ToList();
        return starts.Count == 1 ? starts[0] : null;
    }

    /// <summary>
    /// The node with id or name <paramref name="text"/>, else the one whose name holds it (case ignored); with no text the node nearest
    /// <paramref name="target"/>. Null when none matches or more than one name holds the text.
    /// </summary>
    public DebugNode? Node(string? text, Vector3 target)
    {
        if (string.IsNullOrWhiteSpace(text)) return Nearest(target);

        var exact = Nodes.FirstOrDefault(n => n.Info.Id.Equals(text, StringComparison.OrdinalIgnoreCase)
            || n.Info.Name.Equals(text, StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact;

        var holds = Nodes.Where(n => n.Info.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
        return holds.Count == 1 ? holds[0] : null;
    }

    /// <summary>
    /// The placed node nearest <paramref name="target"/> on the ground; null when no node has a place.
    /// </summary>
    public DebugNode? Nearest(Vector3 target) => Nodes
        .Where(n => n.Position is not null)
        .MinBy(n => Ground(n.Position!.Value - target));

    /// <summary>
    /// The nodes held by the faction with id, shown name or name start <paramref name="text"/> (case ignored).
    /// </summary>
    public IReadOnlyList<DebugNode> HeldBy(string text) => [.. Nodes.Where(n => n.Info.Owner is { } owner
        && (owner.Equals(text, StringComparison.OrdinalIgnoreCase) || n.OwnerName.StartsWith(text, StringComparison.OrdinalIgnoreCase)))];

    /// <summary>
    /// The length of a step along the ground (height left out).
    /// </summary>
    static float Ground(Vector3 step) => new Vector2(step.X, step.Z).Length();
}

/// <summary>
/// One node in a <see cref="DebugView"/>: its info, holder's shown name and faction factor, place in the world (null when unknown), estate parent,
/// the node whose stock it works on (<see cref="Economy.Home"/>), facility slots, goods (<see cref="Home"/>'s), deposits, facilities, stocked people
/// ready and knocked out with their points, and whether a refused flip penalizes it.
/// </summary>
public sealed record DebugNode(NodeInfo Info, string OwnerName, double OwnerFactor, Vector3? Position, string? Parent, string Home, int Slots,
    IReadOnlyDictionary<string, double> Goods, IReadOnlyList<Deposit> Deposits, IReadOnlyList<FacilityInfo> Facilities, int Ready, int KnockedOut,
    double Points, bool Penalized);

/// <summary>
/// What the debug tools take from a world's data: factions' shown names, nodes' places, the quartermaster's item for each good, and how to make an
/// item (record, quantity; null outside a world).
/// </summary>
public sealed record DebugSetup(Func<string, string> Names, IReadOnlyDictionary<string, Vector3> Positions,
    IReadOnlyDictionary<string, QuartermasterItem> Items, Func<string, int, Meitou.Simulation.Items.ItemInstance?>? Make)
{
    /// <summary>
    /// No world data: faction ids as names, no places, no quartermaster items.
    /// </summary>
    public static DebugSetup None { get; } = new(id => id, new Dictionary<string, Vector3>(), new Dictionary<string, QuartermasterItem>(), null);
}
