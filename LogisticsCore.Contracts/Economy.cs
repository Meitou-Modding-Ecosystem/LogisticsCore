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
/// A good of the economy: <see cref="Id"/> (<c>vanilla:&lt;name&gt;</c>, or <c>&lt;modId&gt;:&lt;name&gt;</c> for a dependent's), its tier and its
/// price per unit in cats. NPC factions have endless cats: the price is what the player pays and what reports add up, never a limit on an NPC.
/// <see cref="DepositYield"/> is what one deposit of a raw good yields a day before the owner's factor (0 for a good no deposit yields);
/// <see cref="FoodDeposit"/> marks a raw good whose deposits take the owner's food factor (grain, produce, meat), the rest take its raw factor.
/// </summary>
public sealed record GoodType(string Id, string Name, GoodTier Tier, double Cats, double DepositYield = 0, bool FoodDeposit = false);

/// <summary>
/// A change to a good, vanilla or a dependent's (<see cref="ILogisticsMod.ChangeGood"/>): each field that is set replaces the good's.
/// </summary>
public sealed record GoodChange(string? Name = null, GoodTier? Tier = null, double? Cats = null, double? DepositYield = null,
    bool? FoodDeposit = null);

/// <summary>
/// An amount of one good.
/// </summary>
public sealed record GoodAmount(string Good, double Amount);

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
/// <see cref="ArmsWork"/> marks the kinds a military node may hold, and the default seeding gives every producing faction one of each.
/// <see cref="PaysUpkeep"/> is false for the kinds that feed people (kitchen, brewery), so food never waits on stone.
/// <see cref="SeedOn"/> lists the raw goods whose deposit makes the default seeding put one at a node (null: the options of its first input).
/// <see cref="Upkeep"/>, <see cref="Build"/> and <see cref="Convert"/> replace the shared rules for this kind when set (null: 2 building
/// materials a week, plus 1 electronics for a processed-good maker; the shared build and conversion costs, plus 3 electronics for one).
/// </summary>
public sealed record FacilityType(string Id, string Name, string Output, double CapPerDay, IReadOnlyList<RecipeInput> Inputs, bool ArmsWork,
    bool PaysUpkeep, IReadOnlyList<string>? SeedOn = null, IReadOnlyList<GoodAmount>? Upkeep = null, BuildCost? Build = null,
    BuildCost? Convert = null);

/// <summary>
/// A change to a facility type, vanilla or a dependent's (<see cref="ILogisticsMod.ChangeFacilityType"/>): each field that is set replaces the
/// type's (<see cref="Inputs"/> replaces the whole recipe; <see cref="ILogisticsMod.AddRecipeInput"/> and <see cref="ILogisticsMod.AddRecipeOption"/>
/// add to it).
/// </summary>
public sealed record FacilityChange(string? Name = null, string? Output = null, double? CapPerDay = null, IReadOnlyList<RecipeInput>? Inputs = null,
    bool? ArmsWork = null, bool? PaysUpkeep = null, IReadOnlyList<string>? SeedOn = null, IReadOnlyList<GoodAmount>? Upkeep = null,
    BuildCost? Build = null, BuildCost? Convert = null);

/// <summary>
/// What building takes: <see cref="Bmat"/> building materials, <see cref="Plating"/> metal plating, <see cref="Food"/> food (raw food at a
/// kitchen's rate makes up a shortfall), <see cref="Electronics"/> electronics and any <see cref="Others"/> from the node's stock, and between
/// <see cref="MinDays"/> and <see cref="MaxDays"/> days before the faction factor.
/// </summary>
public sealed record BuildCost(double Bmat, double Plating, int MinDays, int MaxDays, double Food = 0, double Electronics = 0,
    IReadOnlyList<GoodAmount>? Others = null)
{
    /// <summary>
    /// Every good the cost takes but food, with its amount, leaving out amounts of 0.
    /// </summary>
    public IEnumerable<GoodAmount> Goods()
    {
        if (Bmat > 0) yield return new GoodAmount("vanilla:bmat", Bmat);
        if (Plating > 0) yield return new GoodAmount("vanilla:plating", Plating);
        if (Electronics > 0) yield return new GoodAmount("vanilla:electronics", Electronics);
        foreach (var other in Others ?? []) if (other.Amount > 0) yield return other;
    }
}

/// <summary>
/// The good an item sold to a town's shopkeeper turns into (docs/economy.md "Items"): <see cref="PerItem"/> units of <see cref="Good"/> for each
/// one sold. A food item's is its nutrition over 40; the day's food is rounded up.
/// </summary>
public sealed record ItemGood(string Good, double PerItem);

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
