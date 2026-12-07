using Logistics.Seed;

namespace Logistics.Core;

/// <summary>
/// Squads a node starts a new world with: <see cref="Squads"/> whole squads of <see cref="SquadType"/>.
/// </summary>
public sealed record GarrisonSeed(string NodeId, string SquadType, int Squads);

/// <summary>
/// One world's squad types (docs/squad-stock.md "Squad types"): the vanilla templates with their baseline values, the dependents' own types, and
/// every value a dependent set. Immutable once built.
/// </summary>
public sealed class SquadCatalog
{
    /// <summary>
    /// The types by id.
    /// </summary>
    readonly SortedDictionary<string, SquadType> _types = new(StringComparer.Ordinal);

    /// <summary>
    /// A catalog of <paramref name="types"/>; a duplicate id is refused.
    /// </summary>
    public SquadCatalog(IEnumerable<SquadType> types)
    {
        foreach (var t in types)
            if (!_types.TryAdd(t.Id, t)) throw new ArgumentException($"Squad type {t.Id} is listed twice.", nameof(types));
    }

    /// <summary>
    /// A catalog with no types.
    /// </summary>
    public static SquadCatalog Empty { get; } = new([]);

    /// <summary>
    /// Every type, sorted by id.
    /// </summary>
    public IReadOnlyList<SquadType> All => [.. _types.Values];

    /// <summary>
    /// The type with <paramref name="id"/>; null when there is none.
    /// </summary>
    public SquadType? Find(string id) => _types.GetValueOrDefault(id);

    #region Building

    /// <summary>
    /// The catalog of a world: the vanilla types, then the dependents' own types, then their values in registration order (the last wins; one that
    /// overwrites another mod's value, or names a type the world lacks, is logged).
    /// </summary>
    public static SquadCatalog Build(IEnumerable<VanillaSquadType> vanilla, SquadRules rules, Action<string> log) => Build(vanilla, [], rules, log);

    /// <summary>
    /// The catalog of a world: the vanilla types, the balance <paramref name="roles"/> (<see cref="SquadRoles"/>), then the dependents' own types,
    /// then their values in registration order (the last wins; one that overwrites another mod's value, or names a type the world lacks, is logged).
    /// </summary>
    public static SquadCatalog Build(IEnumerable<VanillaSquadType> vanilla, IEnumerable<SquadType> roles, SquadRules rules, Action<string> log)
    {
        var types = new SortedDictionary<string, SquadType>(StringComparer.Ordinal);
        foreach (var v in vanilla) types[VanillaSquads.TypeId(v.Template)] = FromVanilla(v);
        foreach (var r in roles) types[r.Id] = r;
        foreach (var d in rules.Definitions) types[d.Type.Id] = d.Type;

        foreach (var value in rules.Values)
        {
            if (!types.TryGetValue(value.SquadType, out var type))
            {
                log($"{value.Mod} set a value for {value.SquadType}, which this world has no squad type for: ignored");
                continue;
            }

            if (type.SetBy is { } other && other != value.Mod) log($"{value.Mod} overwrote {other}'s value for {type.Id}");
            types[type.Id] = type with
            {
                PointsPerHead = value.PointsPerHead,
                BaseTier = value.BaseTier ?? SquadPrices.TierOf(value.PointsPerHead),
                Source = ValueSource.Mod,
                SetBy = value.Mod,
            };
        }

        return new SquadCatalog(types.Values);
    }

    /// <summary>
    /// A vanilla template as a squad type. Its points per head: the SquadArena measurement when there is one (raised to the estimate when the
    /// measurement is only a floor, the squad beat the whole ladder), else the estimate from its members' combat stats, else a recruit's. Its base
    /// tier is the ladder tier nearest that value.
    /// </summary>
    public static SquadType FromVanilla(VanillaSquadType v)
    {
        var (points, source) = v.Measured switch
        {
            { Capped: true } m => (Math.Max(m.PointsPerHead, v.EstimatedPointsPerHead ?? 0), ValueSource.Measured),
            { } m => (m.PointsPerHead, ValueSource.Measured),
            null => (v.EstimatedPointsPerHead ?? SquadPrices.LadderPoints(Tier.Recruit), ValueSource.Estimated),
        };
        return new SquadType(VanillaSquads.TypeId(v.Template), v.Name, v.Template, v.Faction, v.Heads, points, SquadPrices.TierOf(points), source,
            SetBy: null);
    }

    #endregion

    #region Garrisons

    /// <summary>
    /// The squads each node starts with: the vanilla garrisons, with each dependent's <see cref="ILogisticsMod.SetGarrison"/> replacing the count
    /// of that type at that node (the last wins). Entries for a type or node the world lacks are logged and dropped; counts of 0 are dropped.
    /// </summary>
    public IReadOnlyList<GarrisonSeed> Garrisons(IEnumerable<VanillaGarrison> vanilla, SquadRules rules, IReadOnlySet<string> nodeIds,
        Action<string> log) =>
        Garrisons(vanilla.Select(g => new GarrisonSeed(g.NodeId, VanillaSquads.TypeId(g.Template), g.Squads)), rules, nodeIds, log);

    /// <summary>
    /// The squads each node starts with: <paramref name="seeds"/> (the balance defences, <see cref="Defences"/>), with each dependent's
    /// <see cref="ILogisticsMod.SetGarrison"/> replacing the count of that type at that node (the last wins). Entries for a type or node the world
    /// lacks are logged and dropped; counts of 0 are dropped.
    /// </summary>
    public IReadOnlyList<GarrisonSeed> Garrisons(IEnumerable<GarrisonSeed> seeds, SquadRules rules, IReadOnlySet<string> nodeIds, Action<string> log)
    {
        var counts = new SortedDictionary<string, GarrisonSeed>(StringComparer.Ordinal);
        foreach (var g in seeds)
        {
            int before = counts.TryGetValue(Key(g.NodeId, g.SquadType), out var seen) ? seen.Squads : 0;
            counts[Key(g.NodeId, g.SquadType)] = g with { Squads = before + g.Squads };
        }

        foreach (var g in rules.Garrisons)
        {
            if (!nodeIds.Contains(g.NodeId)) log($"{g.Mod} set a garrison at {g.NodeId}, which this world has no node for: ignored");
            else if (Find(g.SquadType) is null) log($"{g.Mod} set a garrison of {g.SquadType}, which this world has no squad type for: ignored");
            else counts[Key(g.NodeId, g.SquadType)] = new GarrisonSeed(g.NodeId, g.SquadType, g.Squads);
        }

        return [.. counts.Values.Where(g => g.Squads > 0 && nodeIds.Contains(g.NodeId) && Find(g.SquadType) is not null)];
    }

    /// <summary>
    /// The sort key of a node's type: node id, then type id, ordinal.
    /// </summary>
    static string Key(string node, string type) => node + "\u0000" + type;

    #endregion
}
