using Logistics.Core.Policy;
using Logistics.Seed;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Data.Gameplay;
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
    /// The dependents' deposits, starting facilities and bans.
    /// </summary>
    readonly EconomyRules _economyRules = new();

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

    /// <summary>
    /// The player's settings.
    /// </summary>
    public LogisticsSettings Settings { get; } = new();

    /// <inheritdoc />
    public int CaravansPerDay => Settings.CaravansPerDay;

    /// <inheritdoc />
    public void Initialize(ModContext context)
    {
        _log = context.Log;
        TradeRun.DefineLevy(_squadRules);
        context.AddSettings(Settings);
        context.AddSystem("network", Build, SystemAnchor.AfterPart(StandardParts.Population));
        LogisticsDebug.Register(context, () => _current?.View);
    }

    /// <summary>
    /// A world's system: registration closes, the vanilla towns are seeded with the dependents' owner changes, the squad stock with the vanilla
    /// garrisons and the dependents' squad registrations, and the economy with the vanilla deposits and the dependents' economy registrations.
    /// </summary>
    LogisticsSystem Build(SystemBuildContext context)
    {
        var network = NetworkFor(context.Data);
        return Build(network, DebugFor(context.Data, network), Settings.Simulation ? PolicyFor(context.Data, network) : null, ShopFor(context.Data));
    }

    /// <summary>
    /// How a world builds its trade policy (docs/logistics-core.md "Simulation"): on the real map with the settings' raids and caravans, the
    /// world's live faction relations deciding who is hostile, with the starting stores when asked (a new policy, not one from the save).
    /// </summary>
    internal Func<bool, TradeRun> PolicyFor(PopulationData data, LogisticsNetwork network) => stores =>
        new TradeRun(new PolicyMap(network, data.Db, data), calibrate: false, stores, Settings.Raids, player: null, RepeatHit.Wreck, seed: 0)
        {
            CaravansPerDay = Settings.CaravansPerDay,
            Hostility = (a, b) => Hostile(data, a, b),
        };

    /// <summary>
    /// How a world finds the town a trader stands in (the game's own town lookup) and whether a faction is played: the host's or any other
    /// clan's in a multiplayer game.
    /// </summary>
    internal static ShopSales ShopFor(PopulationData data) => new(
        at => data.TownAt(at) is >= 0 and var site && data.Sites[site].InstanceId is { Length: > 0 } ? VanillaNodes.NodeId(data.Sites[site]) : null,
        faction => data.Relations.Contains(faction) && data.Relations.Factions[faction].Id == FactionData.PlayerId)
    {
        Played = data.IsPlayerFaction,
    };

    /// <summary>
    /// Whether two factions (record ids) are hostile in the world now, either way round (at or below the game's hostile threshold).
    /// </summary>
    static bool Hostile(PopulationData data, string a, string b)
    {
        int ia = data.Relations.IndexOf(a), ib = data.Relations.IndexOf(b);
        return ia >= 0 && ib >= 0 && (data.Relations.IsHostile(ia, ib) || data.Relations.IsHostile(ib, ia));
    }

    /// <summary>
    /// What the debug tools take from a world's data: factions' record names, the vanilla towns' places, the quartermaster's items and the
    /// world's item factory.
    /// </summary>
    internal static DebugSetup DebugFor(PopulationData data, LogisticsNetwork network)
    {
        var positions = VanillaNodes.Build(data).ToDictionary(n => n.Id, n => n.Position, StringComparer.Ordinal);
        var items = Quartermaster.Items(data.Db, network.Economy.Setup.Items ?? new Dictionary<string, ItemGood>());
        return new DebugSetup(id => data.Db.Find(id)?.Name is { Length: > 0 } name ? name : id, positions, items,
            (record, quantity) => data.Items.Create(record, quantity));
    }

    /// <summary>
    /// The network of a world's population data, at its first hour unknown (0) until the system's first step.
    /// </summary>
    LogisticsNetwork NetworkFor(PopulationData data) => VanillaNetwork(data, _rules, _squadRules, _economyRules, 0, _log);

    /// <summary>
    /// The network of a world's population data at <paramref name="hour"/>: the vanilla towns with <paramref name="rules"/>, the vanilla squad types
    /// and garrisons with <paramref name="squadRules"/>, the Draft 18 economy from the vanilla table with <paramref name="economyRules"/> (also how
    /// the runner seeds the real map).
    /// </summary>
    internal static LogisticsNetwork VanillaNetwork(PopulationData data, OwnerRules rules, SquadRules squadRules, EconomyRules economyRules, long hour,
        Action<string> log)
    {
        var vanilla = VanillaNodes.Build(data);
        var restored = VanillaEconomy.Restore(vanilla);
        var seeds = LogisticsNetwork.Vanilla(vanilla, restored).ToList();
        var nodeIds = new HashSet<string>(seeds.Select(s => s.Id), StringComparer.Ordinal);
        var economy = EconomySetup.Build(seeds, EconomyCatalog.Draft18, VanillaEconomy.DepositsByTown, VanillaEconomy.Bans, economyRules, log,
                VanillaEconomy.SlotsByTown, VanillaEconomy.FoodFactors, VanillaEconomy.RawFactors)
            .WithItems(VanillaEconomy.Items(data.Db), economyRules, log)
            .WithEstates(VanillaEconomy.Estates(vanilla, restored), economyRules, seeds, log);
        var types = VanillaSquads.Types(data.Db);
        var (producers, others) = Defences.Factions(seeds, economy);
        var roles = SquadRoles.Types(producers, others, types.Select(SquadCatalog.FromVanilla));
        var catalog = SquadCatalog.Build(types, roles, squadRules, log);
        var garrisons = catalog.Garrisons(Defences.Garrisons(VanillaSquads.Garrisons(data), seeds, economy), squadRules, nodeIds, log);
        return new LogisticsNetwork(seeds, rules, hour, log, catalog, garrisons, economy);
    }

    /// <summary>
    /// The system of <paramref name="network"/>, which becomes the running world's (also how the tests and the runner build one).
    /// </summary>
    internal LogisticsSystem Build(LogisticsNetwork network, DebugSetup? debug = null, Func<bool, TradeRun>? policy = null, ShopSales? shop = null)
    {
        _rules.Freeze();
        _squadRules.Freeze();
        _economyRules.Freeze();
        _subscriptions.Freeze();
        _current = new LogisticsSystem(network, _subscriptions.ForWorld(_log), _log, debug, policy, shop);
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

    /// <summary>
    /// The economy registrations, for building a network outside a world.
    /// </summary>
    internal EconomyRules EconomyRules => _economyRules;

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
    public IReadOnlyList<GoodType> GoodTypes() => _current?.Network.Economy.Catalog.Goods ?? [];

    /// <inheritdoc />
    public IReadOnlyList<FacilityType> FacilityTypes() => _current?.Network.Economy.Catalog.Facilities ?? [];

    /// <inheritdoc />
    public IReadOnlyDictionary<string, double> Goods(string nodeId) => _current?.Network.Economy.Goods(nodeId) ?? new Dictionary<string, double>();

    /// <inheritdoc />
    public IReadOnlyList<Deposit> Deposits(string nodeId) => _current?.Network.Economy.Deposits(nodeId) ?? [];

    /// <inheritdoc />
    public IReadOnlyList<FacilityInfo> Facilities(string nodeId) => _current?.Network.Economy.Facilities(nodeId) ?? [];

    /// <inheritdoc />
    public FacilityInfo? Facility(long facilityId) => _current?.Network.Economy.FindFacility(facilityId);

    /// <inheritdoc />
    public int FacilitySlots(string nodeId) => _current?.Network.Economy.Slots(nodeId) ?? 0;

    /// <inheritdoc />
    public double FactionFactor(string faction) => _current?.Network.Economy.FactionFactor(faction) ?? 1;

    /// <inheritdoc />
    public ItemGood? GoodForItem(string itemId) => _current?.Network.Economy.Setup.ItemGoodOf(itemId);

    /// <inheritdoc />
    public string? EstateParent(string nodeId) => _current?.Network.Economy.Setup.ParentOf(nodeId);

    /// <inheritdoc />
    public IReadOnlyList<RoadCaravan> Caravans() => _current?.Policy?.Run.RoadCaravans() ?? [];

    /// <inheritdoc />
    public IReadOnlyList<RoadParty> Parties() => _current?.Policy?.Run.RoadParties() ?? [];

    /// <inheritdoc />
    public bool Attacks(long partyId, long trip) => _current?.Policy?.Run.Attacks(partyId, trip) ?? false;

    /// <inheritdoc />
    public TownHunger? TownHunger(string nodeId) => _current?.Policy?.Run.TownHungerOf(nodeId);

    /// <inheritdoc />
    public FactionHunger? FactionHunger(string faction) => _current?.Policy?.Run.FactionHungerOf(faction);

    /// <inheritdoc />
    public void DependentFailed(string modId)
    {
        _rules.Remove(modId);
        _squadRules.Remove(modId);
        _economyRules.Remove(modId);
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

        /// <inheritdoc />
        public void SetDeposit(string nodeId, string good, double perDay) => core._economyRules.SetDeposit(modId, nodeId, good, perDay);

        /// <inheritdoc />
        public void SetFacilities(string nodeId, IReadOnlyList<string> facilityTypes) =>
            core._economyRules.SetFacilities(modId, nodeId, facilityTypes);

        /// <inheritdoc />
        public void BanGood(string faction, string good) => core._economyRules.Ban(modId, faction, good);

        /// <inheritdoc/>
        public void SetSlots(string nodeId, int slots) => core._economyRules.SetSlots(modId, nodeId, slots);

        /// <inheritdoc />
        public void SetTownDeposit(string townRecord, string good, double? perDay = null) =>
            core._economyRules.SetTownDeposit(modId, townRecord, good, perDay);

        /// <inheritdoc />
        public void SetTownSlots(string townRecord, int slots) => core._economyRules.SetTownSlots(modId, townRecord, slots);

        /// <inheritdoc />
        public void SetEstate(string nodeId, string? parentNodeId) => core._economyRules.SetEstate(modId, nodeId, parentNodeId);

        /// <inheritdoc />
        public void DefineGood(GoodType good) => core._economyRules.DefineGood(modId, good);

        /// <inheritdoc />
        public void ChangeGood(string goodId, GoodChange change) => core._economyRules.ChangeGood(modId, goodId, change);

        /// <inheritdoc />
        public void DefineFacilityType(FacilityType type) => core._economyRules.DefineFacilityType(modId, type);

        /// <inheritdoc />
        public void ChangeFacilityType(string facilityType, FacilityChange change) =>
            core._economyRules.ChangeFacilityType(modId, facilityType, change);

        /// <inheritdoc />
        public void AddRecipeInput(string facilityType, RecipeInput input) => core._economyRules.AddRecipeInput(modId, facilityType, input);

        /// <inheritdoc />
        public void AddRecipeOption(string facilityType, int input, RecipeOption option) =>
            core._economyRules.AddRecipeOption(modId, facilityType, input, option);

        /// <inheritdoc />
        public void RemoveRecipeOption(string facilityType, string good) => core._economyRules.RemoveRecipeOption(modId, facilityType, good);

        /// <inheritdoc />
        public void RemoveFacilityType(string facilityType) => core._economyRules.RemoveFacilityType(modId, facilityType);

        /// <inheritdoc />
        public void MapItem(string itemId, string good, double perItem = 1) => core._economyRules.MapItem(modId, itemId, good, perItem);

        /// <inheritdoc />
        public EconomyResult AddGoods(string nodeId, string good, double amount) => Running.Economy.AddGoods(nodeId, good, amount);

        /// <inheritdoc />
        public EconomyResult TakeGoods(string nodeId, string good, double amount) => Running.Economy.TakeGoods(nodeId, good, amount);

        /// <inheritdoc />
        public EconomyResult MoveGoods(string fromNodeId, string toNodeId, string good, double amount) =>
            Running.Economy.MoveGoods(fromNodeId, toNodeId, good, amount);

        /// <inheritdoc />
        public EconomyResult QueueFacility(string nodeId, string facilityType) => Running.Economy.QueueFacility(nodeId, facilityType);

        /// <inheritdoc />
        public EconomyResult RebuildFacility(long facilityId) => Running.Economy.RebuildFacility(facilityId);

        /// <inheritdoc />
        public EconomyResult ConvertFacility(long facilityId, string facilityType) => Running.Economy.ConvertFacility(facilityId, facilityType);

        /// <inheritdoc />
        public EconomyResult WreckFacility(long facilityId) => Running.Economy.WreckFacility(facilityId);

        /// <inheritdoc />
        public EconomyResult RemoveFacility(long facilityId) => Running.Economy.RemoveFacility(facilityId);

        /// <inheritdoc />
        public EconomyResult HitWorkers(long facilityId, int knockOut, long hours, int kill) =>
            Running.Economy.HitWorkers(facilityId, knockOut, hours, kill);

        /// <inheritdoc />
        public RoadResult Field(RoadUnit unit, long id, bool fielded = true) => Policy?.Field(unit, id, modId, fielded) ?? RoadResult.NotOnRoad;

        /// <inheritdoc />
        public RoadResult SettleCaravan(long trip, double guardShare, IReadOnlyDictionary<string, double> goodsLeft, string? takenBy = null) =>
            Policy?.SettleCaravan(trip, modId, guardShare, goodsLeft, takenBy) ?? RoadResult.NotOnRoad;

        /// <inheritdoc />
        public RoadResult SettleRaid(long partyId, bool won) => Policy?.SettleRaid(partyId, modId, won) ?? RoadResult.NotOnRoad;

        /// <inheritdoc />
        public RoadResult SettleParty(long id, double share) => Policy?.SettleParty(id, modId, share) ?? RoadResult.NotOnRoad;

        /// <summary>
        /// The running world's trade policy; null when the simulation is off. Throws when no world runs.
        /// </summary>
        Policy.TradeRun? Policy => (core._current ?? throw new InvalidOperationException("No world is running.")).Policy?.Run;

        /// <summary>
        /// The running world's network; throws when no world runs.
        /// </summary>
        LogisticsNetwork Running => core._current?.Network ?? throw new InvalidOperationException("No world is running.");
    }
}
