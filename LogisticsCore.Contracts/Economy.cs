namespace Logistics;

/// <summary>
/// Where a good sits in the production chain (docs/economy.md "Goods"): dug or grown at a deposit, made from raw goods, or made from processed ones.
/// </summary>
public enum GoodTier
{
    /// <summary>
    /// Comes out of a deposit (grain, iron, stone, ...).
    /// </summary>
    Raw,

    /// <summary>
    /// Made from raw goods at a facility (food, fabric, metal plating, building materials, electronics).
    /// </summary>
    Processed,

    /// <summary>
    /// Made from processed goods, or the end of a short chain (weapons, armour, medicine, drink, hashish).
    /// </summary>
    Finished,
}

/// <summary>
/// A good of the economy: <see cref="Id"/> (<c>vanilla:&lt;name&gt;</c>), its tier and its price per unit in cats. NPC factions have endless
/// cats: the price is what the player pays and what reports add up, never a limit on an NPC.
/// </summary>
public sealed record GoodType(string Id, string Name, GoodTier Tier, double Cats);

/// <summary>
/// One way to feed a recipe input: <see cref="PerOutput"/> units of <see cref="Good"/> for each unit the facility makes.
/// </summary>
public sealed record RecipeOption(string Good, double PerOutput);

/// <summary>
/// One input of a recipe; any of its <see cref="Options"/> feeds it, used in the order listed (a kitchen eats grain before produce before meat).
/// </summary>
public sealed record RecipeInput(IReadOnlyList<RecipeOption> Options);

/// <summary>
/// A kind of production facility (docs/economy.md "Facilities"): what it makes, how much a day with every worker ready, and from what.
/// <see cref="ArmsWork"/> marks the kinds a military node may hold. <see cref="PaysUpkeep"/> is false for the kinds that feed people (kitchen,
/// brewery), so food never waits on stone.
/// </summary>
public sealed record FacilityType(string Id, string Name, string Output, double CapPerDay, IReadOnlyList<RecipeInput> Inputs, bool ArmsWork,
    bool PaysUpkeep);

/// <summary>
/// What a facility is doing.
/// </summary>
public enum FacilityState
{
    /// <summary>
    /// Standing and making its output when its workers and inputs allow.
    /// </summary>
    Working,

    /// <summary>
    /// Being built, rebuilt or converted; it makes nothing until <see cref="FacilityInfo.ReadyAtHour"/>.
    /// </summary>
    Building,

    /// <summary>
    /// Wrecked by a raid: it makes nothing and holds its slot until rebuilt or removed.
    /// </summary>
    Wrecked,
}

/// <summary>
/// A facility as dependents read it. <see cref="WorkersReady"/> of <see cref="Workers"/> are working; the rest are knocked out or dead and waiting
/// for a replacement. <see cref="ConvertingTo"/> is the type a conversion turns it into. <see cref="Neglected"/> means its last weekly upkeep went
/// unpaid, which halves its output until the next one is paid. <see cref="MadeToday"/> is what it made in the last daily step.
/// </summary>
public sealed record FacilityInfo(long Id, string NodeId, string Type, FacilityState State, int Workers, int WorkersReady, long? ReadyAtHour,
    string? ConvertingTo, bool Neglected, double MadeToday);

/// <summary>
/// A deposit at a node: <see cref="PerDay"/> units of the raw <see cref="Good"/> into the node's stock each day.
/// </summary>
public sealed record Deposit(string Good, double PerDay);

/// <summary>
/// What an economy command came to.
/// </summary>
public enum EconomyResult
{
    /// <summary>
    /// Done.
    /// </summary>
    Done,

    /// <summary>
    /// Nothing to do (an amount of 0, a facility already in that state).
    /// </summary>
    NoChange,

    /// <summary>
    /// No such node.
    /// </summary>
    UnknownNode,

    /// <summary>
    /// No such good.
    /// </summary>
    UnknownGood,

    /// <summary>
    /// No such facility.
    /// </summary>
    UnknownFacility,

    /// <summary>
    /// No such facility type.
    /// </summary>
    UnknownFacilityType,

    /// <summary>
    /// The node's stock has too little of a good; nothing was taken.
    /// </summary>
    NotEnoughGoods,

    /// <summary>
    /// The node has no free slot, or none for this type (a military node holds arms work only).
    /// </summary>
    NoSlot,

    /// <summary>
    /// The node holds a facility that feeds this one or eats its output (the chain rule).
    /// </summary>
    ChainConflict,

    /// <summary>
    /// The node's holder bans the facility's output (the Holy Nation makes no hashish).
    /// </summary>
    Banned,

    /// <summary>
    /// The facility is not in a state the command applies to (rebuilding one that is not wrecked, converting one that is not working).
    /// </summary>
    WrongState,
}
