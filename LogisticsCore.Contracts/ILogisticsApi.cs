namespace Logistics;

/// <summary>
/// Logistics Core's entry as dependents see it: <c>context.Dependency&lt;ILogisticsApi&gt;("logistics.core")</c> in <c>Initialize</c>
/// (docs/logistics-core.md). Reads answer for the running world; before a world exists they are empty.
/// </summary>
public interface ILogisticsApi
{
    /// <summary>
    /// The handle a dependent registers through, named by its own manifest id (<c>context.Id</c>). Every id it registers starts with
    /// <c>&lt;modId&gt;:</c>. Asking twice gives the same handle.
    /// </summary>
    ILogisticsMod For(string modId);

    /// <summary>
    /// Caravans a node sends a day at most (the player's "Caravans per node a day" setting, 1 to 10, default 2): a dependent that moves goods
    /// loads mixed goods for one node per caravan, and a war band leaving a node takes one of its caravans.
    /// </summary>
    int CaravansPerDay { get; }

    /// <summary>
    /// Every node of the running world, sorted by id; empty before a world exists.
    /// </summary>
    IReadOnlyList<NodeInfo> Nodes();

    /// <summary>
    /// The node with <paramref name="nodeId"/> in the running world; null when there is none.
    /// </summary>
    NodeInfo? Node(string nodeId);

    /// <summary>
    /// Whether the node is under the refused-flip penalty now (<see cref="NodeInfo.PenaltyUntilHour"/>): it spawns no new squads but its leader
    /// and bodyguards, and its passive yields that need no worker squad are off.
    /// </summary>
    bool IsPenalized(string nodeId);

    /// <summary>
    /// Every squad type of the running world (vanilla templates and the dependents' own), sorted by id; empty before a world exists
    /// (docs/squad-stock.md).
    /// </summary>
    IReadOnlyList<SquadType> SquadTypes();

    /// <summary>
    /// The squad type with <paramref name="squadTypeId"/>; null when there is none.
    /// </summary>
    SquadType? FindSquadType(string squadTypeId);

    /// <summary>
    /// The people the node stocks, by id; empty for a node with none or no such node.
    /// </summary>
    IReadOnlyList<StockedPerson> People(string nodeId);

    /// <summary>
    /// The stocked person with <paramref name="personId"/>; null when there is none (never stocked, or dead).
    /// </summary>
    StockedPerson? Person(long personId);

    /// <summary>
    /// The node's squad stock in sum; null when there is no such node.
    /// </summary>
    StockSummary? Stock(string nodeId);

    /// <summary>
    /// Every good of the running world, sorted by id, with its price in cats; empty before a world exists (docs/economy.md).
    /// </summary>
    IReadOnlyList<GoodType> GoodTypes();

    /// <summary>
    /// Every facility type of the running world, sorted by id; empty before a world exists.
    /// </summary>
    IReadOnlyList<FacilityType> FacilityTypes();

    /// <summary>
    /// The node's goods, by good id (only goods it holds); empty for a node with none or no such node.
    /// </summary>
    IReadOnlyDictionary<string, double> Goods(string nodeId);

    /// <summary>
    /// The node's deposits; empty for a node with none or no such node.
    /// </summary>
    IReadOnlyList<Deposit> Deposits(string nodeId);

    /// <summary>
    /// The node's facilities, by id (wrecked ones included); empty for a node with none or no such node.
    /// </summary>
    IReadOnlyList<FacilityInfo> Facilities(string nodeId);

    /// <summary>
    /// The facility with <paramref name="facilityId"/>; null when there is none.
    /// </summary>
    FacilityInfo? Facility(long facilityId);

    /// <summary>
    /// How many facilities the node can hold (towns 3, military bases 2 of arms work, villages, outposts, slave camps and prisons 1); 0 for no such
    /// node.
    /// </summary>
    int FacilitySlots(string nodeId);

    /// <summary>
    /// How much longer than normal the faction's building takes now: its ownable nodes held over those held at the start, 0.5 to 1.5
    /// (docs/economy.md "Faction factor"); 1 before a world exists.
    /// </summary>
    double FactionFactor(string faction);
}

/// <summary>
/// One dependent's registrations with Logistics Core. The registering members are for <c>Initialize</c> only (they throw once the first world
/// is built); <see cref="RequestCapture"/> is for a serial phase of a running world.
/// </summary>
public interface ILogisticsMod
{
    /// <summary>
    /// The dependent's manifest id.
    /// </summary>
    string ModId { get; }

    /// <summary>
    /// Adds <paramref name="faction"/> (a FACTION record id) to the node's allowed owners. Union across mods, idempotent. A node the world does
    /// not have is logged and ignored when the world is built.
    /// </summary>
    void AllowOwner(string nodeId, string faction);

    /// <summary>
    /// Takes <paramref name="faction"/> off the node's allowed owners, logged. It never removes the node's current holder.
    /// </summary>
    void DisallowOwner(string nodeId, string faction);

    /// <summary>
    /// Subscribes <paramref name="handler"/> to every <see cref="LogisticsEvent"/>. <paramref name="handlerId"/> is <c>&lt;modId&gt;:&lt;name&gt;</c>
    /// and unique; handlers run in (<paramref name="order"/>, <paramref name="handlerId"/>) order in Logistics Core's serial step and may only
    /// queue commands. One that throws is logged and dropped for that world.
    /// </summary>
    void Subscribe(string handlerId, int order, Action<LogisticsEvent> handler);

    /// <summary>
    /// Asks for the node to change hands to <paramref name="faction"/>. Refused when the faction is not an allowed owner, which puts the node under
    /// the refused-flip penalty for 24 game hours (docs/logistics-core.md "Captures"). Serial phases only.
    /// </summary>
    CaptureResult RequestCapture(string nodeId, string faction);

    /// <summary>
    /// Defines a squad type <paramref name="squadTypeId"/> (<c>&lt;modId&gt;:&lt;name&gt;</c>) spawning as <paramref name="template"/> (a SQUAD_TEMPLATE id,
    /// or null), <paramref name="heads"/> people a squad, each worth <paramref name="pointsPerHead"/> points at <paramref name="baseTier"/>.
    /// <c>Initialize</c> only; a wrong prefix, a duplicate id or a value of 0 or less throws.
    /// </summary>
    void DefineSquadType(string squadTypeId, string name, string? template, string? faction, double heads, double pointsPerHead, Tier baseTier);

    /// <summary>
    /// Overwrites any squad type's points per head (and its base tier when given), vanilla ones included. <c>Initialize</c> only; the last mod to
    /// set a type wins, and overwriting another mod's value is logged. A type the world does not have is logged and ignored.
    /// </summary>
    void SetSquadValue(string squadTypeId, double pointsPerHead, Tier? baseTier = null);

    /// <summary>
    /// Sets how many squads of <paramref name="squadTypeId"/> the node starts a new world with, replacing what the vanilla seeding gave it for that
    /// type (0 removes it). <c>Initialize</c> only; the last mod to set a node's type wins. Saved games keep their stock.
    /// </summary>
    void SetGarrison(string nodeId, string squadTypeId, int squads);

    /// <summary>
    /// Stocks <paramref name="count"/> new people of <paramref name="squadTypeId"/> at the node, at <paramref name="tier"/> (the type's base tier when
    /// null), fighting for <paramref name="faction"/> (the type's, else the node's holder, when null). Their ids are in the <see cref="PeopleAdded"/>
    /// event. Serial phases only.
    /// </summary>
    StockResult AddPeople(string nodeId, string squadTypeId, int count, Tier? tier = null, string? faction = null);

    /// <summary>
    /// Knocks the person out for <paramref name="hours"/> game hours (at least 1); they recover by themselves. Serial phases only.
    /// </summary>
    StockResult KnockOut(long personId, long hours);

    /// <summary>
    /// The person dies and leaves the stock. Serial phases only.
    /// </summary>
    StockResult Kill(long personId);

    /// <summary>
    /// Moves the person to another node's stock (a transport's arrival, a garrison sent out). Serial phases only.
    /// </summary>
    StockResult Move(long personId, string toNodeId);

    /// <summary>
    /// Sets the person's tier (drill, a fight survived, a bought tier, maintenance unpaid). Serial phases only.
    /// </summary>
    StockResult SetTier(long personId, Tier tier);

    /// <summary>
    /// Sets the node's deposit of the raw <paramref name="good"/> to <paramref name="perDay"/> units a day (0 removes it), over the vanilla table.
    /// <c>Initialize</c> only; the last mod to set a node's good wins. A node or good the world lacks is logged and ignored.
    /// </summary>
    void SetDeposit(string nodeId, string good, double perDay);

    /// <summary>
    /// Sets the facilities the node starts a new world with, replacing the default seeding's (an empty list removes them). <c>Initialize</c> only;
    /// the last mod to set a node wins. A type the world lacks, or one past the node's slots or against the chain rule, is logged and left out.
    /// Saved games keep their facilities.
    /// </summary>
    void SetFacilities(string nodeId, IReadOnlyList<string> facilityTypes);

    /// <summary>
    /// Bans <paramref name="good"/> for <paramref name="faction"/> (a FACTION id): its nodes neither build nor run a facility making it.
    /// <c>Initialize</c> only; union across mods.
    /// </summary>
    void BanGood(string faction, string good);

    /// <summary>
    /// Sets how many facilities the node holds, in place of the vanilla table's or its kind of town's (docs/economy.md "Slots"). <c>Initialize</c>
    /// only; the last mod to set a node wins. A military base still holds arms work only.
    /// </summary>
    void SetSlots(string nodeId, int slots);

    /// <summary>
    /// Puts goods into the node's stock (a caravan's arrival, loot, a mod's own production). Serial phases only.
    /// </summary>
    EconomyResult AddGoods(string nodeId, string good, double amount);

    /// <summary>
    /// Takes goods out of the node's stock (sold, looted, eaten): all of <paramref name="amount"/>, or nothing when the node has less
    /// (<see cref="EconomyResult.NotEnoughGoods"/>). Serial phases only.
    /// </summary>
    EconomyResult TakeGoods(string nodeId, string good, double amount);

    /// <summary>
    /// Moves goods from one node's stock to another's at once, all or nothing. Serial phases only.
    /// </summary>
    EconomyResult MoveGoods(string fromNodeId, string toNodeId, string good, double amount);

    /// <summary>
    /// Starts a new facility at the node, paying 20 building materials and 10 metal plating from its stock, and 2 electronics for a facility that
    /// makes a processed good; it works after 7 to 14 days times its holder's faction factor (<see cref="FacilityStarted"/>, then
    /// <see cref="FacilityReady"/>). Refused without a free slot, against the chain rule, for a banned output, or without the goods. Serial phases
    /// only.
    /// </summary>
    EconomyResult QueueFacility(string nodeId, string facilityType);

    /// <summary>
    /// Rebuilds a wrecked facility in place for 30 food (raw food at a kitchen's rate makes up a shortfall); it makes nothing for 3 to 7 days times the faction factor. Serial phases only.
    /// </summary>
    EconomyResult RebuildFacility(long facilityId);

    /// <summary>
    /// Converts a working facility to another type, paying 10 building materials and 5 metal plating, and 2 electronics when the new type makes a
    /// processed good; it makes nothing for 4 to 7 days times the faction factor. Serial phases only.
    /// </summary>
    EconomyResult ConvertFacility(long facilityId, string facilityType);

    /// <summary>
    /// Wrecks a facility (a raid won against its node): it makes nothing and holds its slot until rebuilt or removed (<see cref="FacilityWrecked"/>).
    /// Serial phases only.
    /// </summary>
    EconomyResult WreckFacility(long facilityId);

    /// <summary>
    /// Takes a facility down and frees its slot (<see cref="FacilityRemoved"/>). Serial phases only.
    /// </summary>
    EconomyResult RemoveFacility(long facilityId);

    /// <summary>
    /// Hits a facility's ready workers: <paramref name="knockOut"/> knocked out for <paramref name="hours"/> and <paramref name="kill"/> killed
    /// (<see cref="WorkersHit"/>). Its output falls with the share of workers out; a killed worker is replaced from the town after 48 hours for 5
    /// food from the node's stock (<see cref="WorkerBack"/>). Serial phases only.
    /// </summary>
    EconomyResult HitWorkers(long facilityId, int knockOut, long hours, int kill);
}
