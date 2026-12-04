using Logistics.Seed;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace Logistics.Core;

/// <summary>
/// The logistics.core entry (meitou.json "entry") and its API (<see cref="ILogisticsApi"/>, docs/logistics-core.md). Dependents register in
/// their <c>Initialize</c>; the first world built closes registration, and each world gets its own <see cref="LogisticsSystem"/>.
/// </summary>
public sealed class LogisticsCoreEntry : IMod, ILogisticsApi, IModDependents
{
    /// <summary>
    /// The mod's manifest id.
    /// </summary>
    public const string Id = "logistics.core";

    /// <summary>
    /// The dependents' owner changes.
    /// </summary>
    readonly OwnerRules _rules = new();

    /// <summary>
    /// The dependents' squad types, values and garrisons.
    /// </summary>
    readonly SquadRules _squadRules = new();

    /// <summary>
    /// The dependents' event handlers.
    /// </summary>
    readonly Subscriptions _subscriptions = new();

    /// <summary>
    /// The dependents' handles by mod id.
    /// </summary>
    readonly Dictionary<string, ModHandle> _handles = new(StringComparer.Ordinal);

    /// <summary>
    /// Where messages go: the game's mod log once initialized.
    /// </summary>
    Action<string> _log = Console.WriteLine;

    /// <summary>
    /// The running world's system; null before the first world is built.
    /// </summary>
    LogisticsSystem? _current;

    /// <inheritdoc />
    public void Initialize(ModContext context)
    {
        _log = context.Log;
        context.AddSystem("network", Build, SystemAnchor.AfterPart(StandardParts.Population));
    }

    /// <summary>
    /// A world's system: registration closes, the vanilla towns are seeded with the dependents' owner changes and the squad stock with the vanilla
    /// garrisons and the dependents' squad registrations.
    /// </summary>
    LogisticsSystem Build(SystemBuildContext context) => Build(NetworkFor(context.Data));

    /// <summary>
    /// The network of a world's population data, at its first hour unknown (0) until the system's first step.
    /// </summary>
    LogisticsNetwork NetworkFor(PopulationData data) => VanillaNetwork(data, _rules, _squadRules, 0, _log);

    /// <summary>
    /// The network of a world's population data at <paramref name="hour"/>: the vanilla towns with <paramref name="rules"/>, the vanilla squad types
    /// and garrisons with <paramref name="squadRules"/> (also how the runner seeds the real map).
    /// </summary>
    internal static LogisticsNetwork VanillaNetwork(PopulationData data, OwnerRules rules, SquadRules squadRules, long hour, Action<string> log)
    {
        var seeds = LogisticsNetwork.Vanilla(VanillaNodes.Build(data)).ToList();
        var catalog = SquadCatalog.Build(VanillaSquads.Types(data.Db), squadRules, log);
        var nodeIds = new HashSet<string>(seeds.Select(s => s.Id), StringComparer.Ordinal);
        var garrisons = catalog.Garrisons(VanillaSquads.Garrisons(data), squadRules, nodeIds, log);
        return new LogisticsNetwork(seeds, rules, hour, log, catalog, garrisons);
    }

    /// <summary>
    /// The system of <paramref name="network"/>, which becomes the running world's (also how the tests and the runner build one).
    /// </summary>
    internal LogisticsSystem Build(LogisticsNetwork network)
    {
        _rules.Freeze();
        _squadRules.Freeze();
        _subscriptions.Freeze();
        _current = new LogisticsSystem(network, _subscriptions.ForWorld(_log), _log);
        return _current;
    }

    /// <summary>
    /// The owner changes, for building a network outside a world.
    /// </summary>
    internal OwnerRules Rules => _rules;

    /// <summary>
    /// The squad registrations, for building a network outside a world.
    /// </summary>
    internal SquadRules SquadRules => _squadRules;

    /// <inheritdoc />
    public ILogisticsMod For(string modId)
    {
        ArgumentException.ThrowIfNullOrEmpty(modId);
        if (!_handles.TryGetValue(modId, out var handle)) _handles[modId] = handle = new ModHandle(this, modId);
        return handle;
    }

    /// <inheritdoc />
    public IReadOnlyList<NodeInfo> Nodes() => _current?.Network.Nodes() ?? [];

    /// <inheritdoc />
    public NodeInfo? Node(string nodeId) => _current?.Network.Node(nodeId);

    /// <inheritdoc />
    public bool IsPenalized(string nodeId) => _current?.Network.IsPenalized(nodeId) ?? false;

    /// <inheritdoc />
    public IReadOnlyList<SquadType> SquadTypes() => _current?.Network.Squads.Catalog.All ?? [];

    /// <inheritdoc />
    public SquadType? FindSquadType(string squadTypeId) => _current?.Network.Squads.Catalog.Find(squadTypeId);

    /// <inheritdoc />
    public IReadOnlyList<StockedPerson> People(string nodeId) => _current?.Network.Squads.People(nodeId) ?? [];

    /// <inheritdoc />
    public StockedPerson? Person(long personId) => _current?.Network.Squads.Find(personId);

    /// <inheritdoc />
    public StockSummary? Stock(string nodeId) => _current?.Network.Squads.Summary(nodeId);

    /// <inheritdoc />
    public void DependentFailed(string modId)
    {
        _rules.Remove(modId);
        _squadRules.Remove(modId);
        _subscriptions.Remove(modId);
        _handles.Remove(modId);
    }

    /// <summary>
    /// One dependent's handle.
    /// </summary>
    sealed class ModHandle(LogisticsCoreEntry core, string modId) : ILogisticsMod
    {
        /// <inheritdoc />
        public string ModId => modId;

        /// <inheritdoc />
        public void AllowOwner(string nodeId, string faction) => core._rules.Add(modId, nodeId, faction, allow: true);

        /// <inheritdoc />
        public void DisallowOwner(string nodeId, string faction) => core._rules.Add(modId, nodeId, faction, allow: false);

        /// <inheritdoc />
        public void Subscribe(string handlerId, int order, Action<LogisticsEvent> handler) =>
            core._subscriptions.Add(modId, handlerId, order, handler);

        /// <inheritdoc />
        public CaptureResult RequestCapture(string nodeId, string faction) => Running.RequestCapture(nodeId, faction);

        /// <inheritdoc />
        public void DefineSquadType(string squadTypeId, string name, string? template, string? faction, double heads, double pointsPerHead,
            Tier baseTier) => core._squadRules.Define(modId, squadTypeId, name, template, faction, heads, pointsPerHead, baseTier);

        /// <inheritdoc />
        public void SetSquadValue(string squadTypeId, double pointsPerHead, Tier? baseTier = null) =>
            core._squadRules.SetValue(modId, squadTypeId, pointsPerHead, baseTier);

        /// <inheritdoc />
        public void SetGarrison(string nodeId, string squadTypeId, int squads) => core._squadRules.SetGarrison(modId, nodeId, squadTypeId, squads);

        /// <inheritdoc />
        public StockResult AddPeople(string nodeId, string squadTypeId, int count, Tier? tier = null, string? faction = null) =>
            Running.Squads.Add(nodeId, squadTypeId, count, tier, faction);

        /// <inheritdoc />
        public StockResult KnockOut(long personId, long hours) => Running.Squads.KnockOut(personId, hours);

        /// <inheritdoc />
        public StockResult Kill(long personId) => Running.Squads.Kill(personId);

        /// <inheritdoc />
        public StockResult Move(long personId, string toNodeId) => Running.Squads.Move(personId, toNodeId);

        /// <inheritdoc />
        public StockResult SetTier(long personId, Tier tier) => Running.Squads.SetTier(personId, tier);

        /// <summary>
        /// The running world's network; throws when no world runs.
        /// </summary>
        LogisticsNetwork Running => core._current?.Network ?? throw new InvalidOperationException("No world is running.");
    }
}
