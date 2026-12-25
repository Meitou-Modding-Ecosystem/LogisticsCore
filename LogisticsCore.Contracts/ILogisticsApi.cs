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

    /// <summary>
    /// The good an item (an ITEM, WEAPON, ARMOUR or LIMB_REPLACEMENT record id) counts as when the player sells it to a town's shopkeeper
    /// (docs/economy.md "Items"); null for one that counts as nothing, or before a world exists.
    /// </summary>
    ItemGood? GoodForItem(string itemId);

    /// <summary>
    /// The node <paramref name="nodeId"/> is an estate of (docs/economy.md "Estates"): its deposits and facilities work on that node's stock, and it
    /// changes hands with it. Null for a node that is no estate, or before a world exists.
    /// </summary>
    string? EstateParent(string nodeId);

    /// <summary>
    /// The trade policy's caravans on the road now (docs/logistics-core.md "Simulation"), by trip; empty when the simulation is off or before a
    /// world exists.
    /// </summary>
    IReadOnlyList<RoadCaravan> Caravans();

    /// <summary>
    /// The trade policy's parties on the road now (war bands, raiders, contracts, patrols), by id; empty when the simulation is off or before a
    /// world exists.
    /// </summary>
    IReadOnlyList<RoadParty> Parties();

    /// <summary>
    /// Whether the party would attack the caravan if they met on a road (docs/logistics-core.md "Fielded on the road"): never its sender's or a
    /// buyer's own; a paid party the caravans of the faction it is paid against, a war band an enemy at war's, a minor raider those of a major it
    /// preys on. False when either is off the road or the simulation is off.
    /// </summary>
    bool Attacks(long partyId, long trip);

    /// <summary>
    /// How well a town's people ate over the last week and whether it is starving or could be flipped (docs/logistics-core.md "Starving"); null
    /// when the simulation is off or before a world exists.
    /// </summary>
    TownHunger? TownHunger(string nodeId);

    /// <summary>
    /// How well a faction's people, all its towns together, ate over the last week, whether it is starving, and which of its towns are
    /// (docs/logistics-core.md "Starving"); null when the simulation is off or before a world exists.
    /// </summary>
    FactionHunger? FactionHunger(string faction);
}

/// <summary>
/// A town's food over the last week: the share its people ate, whether it is starving (under half), and whether it could be flipped (starving
/// and still recovering from a lost raid: only the player's attack or an assassination squad flips it).
/// </summary>
public sealed record TownHunger(string NodeId, double Fed, bool Starving, bool CouldFlip);

/// <summary>
/// A faction's food over the last week, all its towns together: the share its people ate, whether it is starving (under half), and its
/// starving towns. A faction and its towns starve separately.
/// </summary>
public sealed record FactionHunger(string Faction, double Fed, bool Starving, IReadOnlyList<string> StarvingTowns);

/// <summary>
/// A caravan on the road: its trip, the faction that sent it, where it left, its stops in order, whether it travels guarded and its guard
/// points, the goods it carries, the road it walks today (both ends null before it sets out), how far along that road from
/// <paramref name="RoadFrom"/> it is at the end of today's walk (0 to 1), the end of that road it walks toward, and the dependent fielding it in
/// the world (null: none, <see cref="ILogisticsMod.Field"/>).
/// </summary>
public sealed record RoadCaravan(long Trip, string Faction, string From, IReadOnlyList<string> Stops, bool Guarded, double Guard,
    IReadOnlyDictionary<string, double> Goods, string? RoadFrom, string? RoadTo, double Along = 0, string? Toward = null, string? FieldedBy = null);

/// <summary>
/// A party on the road: its id, kind (<c>band</c>, <c>raider</c>, <c>contractor</c>, <c>saboteur</c>, <c>blockader</c>, <c>ambusher</c>,
/// <c>assassin</c>, <c>patrol</c>), the faction it fights for (or <c>player</c>), where it set out, the node it marches on (null: it holds a
/// road), its points, the road it is on today (both ends null before it sets out), how far along that road from <paramref name="RoadFrom"/> it
/// is at the end of today's walk (0 to 1; 0.5 for a party holding the road), the end of that road it walks toward (null: it holds the road), and
/// the dependent fielding it in the world (null: none, <see cref="ILogisticsMod.Field"/>).
/// </summary>
public sealed record RoadParty(long Id, string Kind, string Faction, string Home, string? Target, double Points, string? RoadFrom, string? RoadTo,
    double Along = 0, string? Toward = null, string? FieldedBy = null);

/// <summary>
/// What is on the road: a caravan (by trip) or a party (by id).
/// </summary>
public enum RoadUnit
{
    /// <summary>
    /// A caravan, by its trip (<see cref="RoadCaravan.Trip"/>).
    /// </summary>
    Caravan,

    /// <summary>
    /// A party, by its id (<see cref="RoadParty.Id"/>).
    /// </summary>
    Party,
}

/// <summary>
/// The result of a call that fields or settles a caravan or party.
/// </summary>
public enum RoadResult
{
    /// <summary>
    /// Done.
    /// </summary>
    Done,

    /// <summary>
    /// Nothing to do (already fielded by this dependent, or not fielded when handing back).
    /// </summary>
    NoChange,

    /// <summary>
    /// No such caravan or party on the road (it arrived, was taken or was beaten), or the simulation is off.
    /// </summary>
    NotOnRoad,

    /// <summary>
    /// Another dependent fields it.
    /// </summary>
    FieldedElsewhere,

    /// <summary>
    /// The dependent doesn't field it, so it can't settle it.
    /// </summary>
    NotFielded,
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
    /// Sets the deposit of the raw <paramref name="good"/> at every placed town of TOWN record <paramref name="townRecord"/>: the good's
    /// <see cref="GoodType.DepositYield"/> times the holder's factor when <paramref name="perDay"/> is null, else that many units a day (0 removes
    /// it). Applied after the vanilla table and before <see cref="SetDeposit"/>. <c>Initialize</c> only; the last mod to set a town's good wins.
    /// A town record no placed town uses, or a good the world lacks, is logged and ignored.
    /// </summary>
    void SetTownDeposit(string townRecord, string good, double? perDay = null);

    /// <summary>
    /// Sets how many facilities every placed town of TOWN record <paramref name="townRecord"/> holds. Applied after the vanilla table and before
    /// <see cref="SetSlots"/>. <c>Initialize</c> only; the last mod to set a town wins.
    /// </summary>
    void SetTownSlots(string townRecord, int slots);

    /// <summary>
    /// Makes <paramref name="nodeId"/> an estate of <paramref name="parentNodeId"/> (docs/economy.md "Estates"), or no estate when it is null:
    /// applied after the vanilla estates. <c>Initialize</c> only; the last mod to set a node wins. A node the world lacks, or a parent that is an
    /// estate itself, is logged and ignored.
    /// </summary>
    void SetEstate(string nodeId, string? parentNodeId);

    /// <summary>
    /// Adds a good (docs/economy.md "Changing the catalog"): its id is <c>&lt;modId&gt;:&lt;name&gt;</c>. A raw good's
    /// <see cref="GoodType.DepositYield"/> is what its deposits yield by default. <c>Initialize</c> only; a wrong prefix, a duplicate id, an empty
    /// name or a negative price or yield throws.
    /// </summary>
    void DefineGood(GoodType good);

    /// <summary>
    /// Changes any good, vanilla or another mod's: each field of <paramref name="change"/> that is set replaces the good's (a new yield changes
    /// every deposit of the good that takes the default). <c>Initialize</c> only; applied after every mod's new goods and types, in registration
    /// order, so the last mod to set a field wins. A good the world lacks is logged and ignored.
    /// </summary>
    void ChangeGood(string goodId, GoodChange change);

    /// <summary>
    /// Adds a facility type: its id is <c>&lt;modId&gt;:&lt;name&gt;</c>, its output and recipe name goods of the catalog (a dependent's own
    /// included). The default seeding places it after the vanilla types, on its <see cref="FacilityType.SeedOn"/> deposits (else its first
    /// input's), unless it is arms work. <c>Initialize</c> only; a wrong prefix, a duplicate id or a cap of 0 or less throws. A type naming a good
    /// no mod defines is logged and left out.
    /// </summary>
    void DefineFacilityType(FacilityType type);

    /// <summary>
    /// Changes any facility type: each field of <paramref name="change"/> that is set replaces the type's. <c>Initialize</c> only; applied in
    /// registration order with the other recipe changes, the last mod wins. A type the world lacks is logged and ignored.
    /// </summary>
    void ChangeFacilityType(string facilityType, FacilityChange change);

    /// <summary>
    /// Adds an input to a facility type's recipe: one more good it needs for every unit made (any of the input's options feeds it).
    /// <c>Initialize</c> only.
    /// </summary>
    void AddRecipeInput(string facilityType, RecipeInput input);

    /// <summary>
    /// Adds a way to feed input <paramref name="input"/> (counted from 0) of a facility type's recipe, tried after its others; it replaces an
    /// option for the same good. <c>Initialize</c> only; an input the type lacks is logged and ignored.
    /// </summary>
    void AddRecipeOption(string facilityType, int input, RecipeOption option);

    /// <summary>
    /// Takes <paramref name="good"/> out of every input of a facility type's recipe; an input left with no option is dropped. <c>Initialize</c>
    /// only.
    /// </summary>
    void RemoveRecipeOption(string facilityType, string good);

    /// <summary>
    /// Takes a facility type out of the catalog: no node starts with, builds or converts to it. <c>Initialize</c> only.
    /// </summary>
    void RemoveFacilityType(string facilityType);

    /// <summary>
    /// Sets what an item (an ITEM, WEAPON, ARMOUR or LIMB_REPLACEMENT record id) counts as when sold to a town's shopkeeper:
    /// <paramref name="perItem"/> units of <paramref name="good"/> each (0 makes it count as nothing). <c>Initialize</c> only; the last mod to map
    /// an item wins. A good the world lacks is logged and ignored.
    /// </summary>
    void MapItem(string itemId, string good, double perItem = 1);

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
    /// Starts a new facility at the node, paying 20 building materials and 10 metal plating from its stock, and 3 electronics for a facility that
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
    /// Converts a working facility to another type, paying 10 building materials and 5 metal plating, and 3 electronics when the new type makes a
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
    /// Fields a caravan or party in the world (<paramref name="fielded"/> true) or hands it back to the simulation (false) (docs/logistics-core.md
    /// "Fielded on the road"). While fielded it keeps its walk and goods, but the off-screen simulation no longer fights it, stops it at a raid, hands it
    /// to crime or judges its arrival at a raid target: the dependent's squad does that in the world and reports with <see cref="SettleCaravan"/>,
    /// <see cref="SettleParty"/> or <see cref="SettleRaid"/>. Not saved as squads: the flag is saved with the policy. Serial phases only.
    /// </summary>
    RoadResult Field(RoadUnit unit, long id, bool fielded = true);

    /// <summary>
    /// Settles a fielded caravan's fights in the world: its guard points scale by <paramref name="guardShare"/> (0 to 1) and each good it carries
    /// falls to its amount in <paramref name="goodsLeft"/> (a good left out is gone; it never rises). A share of 0 or less means no guard is left:
    /// the caravan is taken by <paramref name="takenBy"/> (a faction id, else <c>player</c>), never arrives, and <see cref="CaravanTaken"/> is
    /// raised. Serial phases only.
    /// </summary>
    RoadResult SettleCaravan(long trip, double guardShare, IReadOnlyDictionary<string, double> goodsLeft, string? takenBy = null);

    /// <summary>
    /// Settles a fielded party's raid on the town it marched on, fought out in the world: Logistics Core judges its arrival now as it judges the
    /// simulation's (stores taken, facilities wrecked, defenders hurt, a band's levies lost), with the outcome <paramref name="won"/>, and the party
    /// leaves the road. A fielded party that reaches its target waits on the road for this, or for being handed back (<see cref="Field"/>), when
    /// the simulation judges it the next day. <see cref="RoadResult.NoChange"/> for a party holding a road. Serial phases only.
    /// </summary>
    RoadResult SettleRaid(long partyId, bool won);

    /// <summary>
    /// Settles a fielded party's fights in the world: its points scale by <paramref name="share"/> (0 to 1). A share of 0 or less means it is
    /// beaten: it leaves the road and a war band's levies are lost. Serial phases only.
    /// </summary>
    RoadResult SettleParty(long id, double share);

    /// <summary>
    /// Hits a facility's ready workers: <paramref name="knockOut"/> knocked out for <paramref name="hours"/> and <paramref name="kill"/> killed
    /// (<see cref="WorkersHit"/>). Its output falls with the share of workers out; a killed worker is replaced from the town after 48 hours for 5
    /// food from the node's stock (<see cref="WorkerBack"/>). Serial phases only.
    /// </summary>
    EconomyResult HitWorkers(long facilityId, int knockOut, long hours, int kill);
}
