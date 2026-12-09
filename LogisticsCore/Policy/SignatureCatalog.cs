using Logistics.Core;

namespace Logistics.Core.Policy;

/// <summary>
/// What a signature good does where it is used (docs/balance-runner.md "Signature goods").
/// </summary>
public enum SignatureEffect
{
    /// <summary>
    /// Squads at the node fight one gear grade higher: defenders' and its bands' points times the amount (Holy steel).
    /// </summary>
    GearGrade,

    /// <summary>
    /// Rebuilds at the node cost half and take half the days, never under 3 (copper alloy).
    /// </summary>
    CheapRebuild,

    /// <summary>
    /// The node's and its estates' deposits make the amount more (slaves).
    /// </summary>
    DepositBoost,

    /// <summary>
    /// Walls: the node's defenders' points times the amount (cut stone).
    /// </summary>
    Walls,

    /// <summary>
    /// The armour to raise and keep paid squads at the node, times the amount (Hive fabric).
    /// </summary>
    LightArmour,

    /// <summary>
    /// The node's processing facilities make the amount more, at least <see cref="SignatureCatalog.RefiningFloor"/> a day each while
    /// producing (ancient salvage).
    /// </summary>
    Refining,

    /// <summary>
    /// A free squad of recruits joins at the node, and its paid squads owe no drink upkeep (hashish and sake).
    /// </summary>
    Prosperity,

    /// <summary>
    /// The node's smithy and armoury need the amount less plating (bones).
    /// </summary>
    BoneArms,

    /// <summary>
    /// Drill at the node times the amount (drillmasters, champions' tourney).
    /// </summary>
    Drill,

    /// <summary>
    /// A hired band of the amount in points fights for the node, at home and in its raids (death-seekers, soldier drones).
    /// </summary>
    HiredBand,

    /// <summary>
    /// A deposit of <see cref="Signature.Good"/>, the amount a day, at the node (hemp seedstock, iron ore).
    /// </summary>
    TempDeposit,

    /// <summary>
    /// Rebuilds at the node take half the days, never under 3 (Bastion engineers, imperial engineering).
    /// </summary>
    FastRebuild,

    /// <summary>
    /// The node's armoury needs no plating (crab shell).
    /// </summary>
    ShellArmour,

    /// <summary>
    /// A lot of the amount of <see cref="Signature.Good"/> (salted fish, dried fish, Island Lab salvage).
    /// </summary>
    Lot,

    /// <summary>
    /// A lot of the amount of the raw good the node pays most for (fenced goods).
    /// </summary>
    Fenced,

    /// <summary>
    /// Raiders from the node get +20 dodge: their points times <see cref="SignatureCatalog.DodgeFactor"/> (ninja instructors).
    /// </summary>
    RaiderSkill,

    /// <summary>
    /// The node's defenders get +20 melee attack: their points times <see cref="SignatureCatalog.AttackFactor"/> (dread).
    /// </summary>
    DefenderSkill,

    /// <summary>
    /// The node's facilities can't be wrecked; a lost raid only stops work (protection).
    /// </summary>
    Protection,

    /// <summary>
    /// The node's smithy makes the amount more weapons from the same plating (Kralite smiths).
    /// </summary>
    ExtraWeapons,

    /// <summary>
    /// Up to the amount of the node's workers killed while it lasts are back at once, free (captives).
    /// </summary>
    Captives,

    /// <summary>
    /// Caravans from the node walk the amount times faster (fog guides).
    /// </summary>
    FastCaravans,

    /// <summary>
    /// Caravans from the node carry the amount times more (Garru packs, guild caravans).
    /// </summary>
    BigCaravans,

    /// <summary>
    /// The amount of recruits join at the node with no muster food (zealots).
    /// </summary>
    Recruits,

    /// <summary>
    /// The amount in points joins the node's next outgoing raid, then disbands (Reaver warband).
    /// </summary>
    Warband,

    /// <summary>
    /// The node's facilities of <see cref="Signature.Facilities"/> make the amount more (farmhands, riceweed, AI cores).
    /// </summary>
    OutputBoost,

    /// <summary>
    /// Workers who eat nothing: the node eats the amount less food a day (skeleton labour).
    /// </summary>
    Labour,
}

/// <summary>
/// One faction's signature good in the runner: its maker by name, what it does where it is used, for how many days (0: at once), and who may
/// have it.
/// </summary>
public sealed record Signature(string Id, string Maker, string Name, SignatureEffect Effect, int Days, double Amount)
{
    /// <summary>
    /// The good a deposit or lot gives.
    /// </summary>
    public string? Good { get; init; }

    /// <summary>
    /// The facility types an output boost works on.
    /// </summary>
    public IReadOnlyList<string> Facilities { get; init; } = [];

    /// <summary>
    /// Effects that share a group don't stack at one node.
    /// </summary>
    public string? Group { get; init; }

    /// <summary>
    /// A band of fighters: smugglers can't move it, so factions hostile to the maker can't have it.
    /// </summary>
    public bool Band { get; init; }

    /// <summary>
    /// Factions, by name, that never take it (bans, and buyers the maker refuses).
    /// </summary>
    public IReadOnlyList<string> Refused { get; init; } = [];
}

/// <summary>
/// The signature goods of the 8 majors and 27 minors (the "Signature goods in the runner" proposal; the minors' picks from the node network
/// page), and who the minors are hostile to.
/// </summary>
public static class SignatureCatalog
{
    #region Rules

    /// <summary>
    /// Days in a production cycle: each maker makes one free at its capital, plus one more prorated by worker-days.
    /// </summary>
    public const int Cycle = 14;

    /// <summary>
    /// Workers at the capital that make the second good of a cycle in full.
    /// </summary>
    public const int CycleWorkers = 3;

    /// <summary>
    /// Smugglers' markup when a buyer is hostile to the seller.
    /// </summary>
    public const double SmugglerMarkup = 1.3;

    /// <summary>
    /// Ancient salvage's least extra a day for each producing facility.
    /// </summary>
    public const double RefiningFloor = 0.5;

    /// <summary>
    /// Days a rebuild sped up by a signature takes at least.
    /// </summary>
    public const int RebuildFloorDays = 3;

    /// <summary>
    /// The points factor of +20 dodge on a node's raiders (ninja instructors): SquadArena's city raiders (6, stats 11, light) measured x1.05
    /// (90% range 0.87 to 1.28; SquadArena #47 "Skill goods").
    /// </summary>
    public const double DodgeFactor = 1.05;

    /// <summary>
    /// The points factor of +20 melee attack on a city guard (8, stats 15, medium): measured x1.57 (1.30 to 1.89; SquadArena #47 "Skill goods").
    /// </summary>
    public const double GuardAttackFactor = 1.57;

    /// <summary>
    /// The points factor of +20 melee attack on a city watch (12 Dust Bandits, stats 15): measured x1.79 (1.49 to 2.15).
    /// </summary>
    public const double WatchAttackFactor = 1.79;

    /// <summary>
    /// The points factor of +20 melee attack (dread) on a defending role.
    /// </summary>
    public static double AttackFactor(SquadRole role) => role == SquadRole.CityWatch ? WatchAttackFactor : GuardAttackFactor;

    /// <summary>
    /// Holy steel: one gear grade up, Catun to Edgewalker (SquadArena lcv-values grade factors 1 and 1.34).
    /// </summary>
    public const double GradeStep = 1.34;

    /// <summary>
    /// A hired band's points: its heads at Logistics Core's ladder points for the tier (<see cref="SquadPrices.LadderPoints"/>) times the race
    /// factor (LogisticsSeed vanilla-squad-points.json).
    /// </summary>
    public static double BandPoints(int heads, Tier tier, double race) => heads * SquadPrices.LadderPoints(tier) * race;

    #endregion

    #region Goods

    /// <summary>
    /// Factions that take no slaves or captives.
    /// </summary>
    static readonly string[] Abolitionists = ["Shek Kingdom", "Western Hive", "Tech Hunters"];

    /// <summary>
    /// Every signature good.
    /// </summary>
    public static IReadOnlyList<Signature> All { get; } =
    [
        new("holy-steel", "The Holy Nation", "Holy steel", SignatureEffect.GearGrade, 14, GradeStep),
        new("copper-alloy", "United Cities", "Copper alloy", SignatureEffect.CheapRebuild, 14, 0.5) { Group = "rebuild" },
        new("slaves", "Slave Traders", "Slaves", SignatureEffect.DepositBoost, 14, 0.25) { Refused = Abolitionists },
        new("cut-stone", "Shek Kingdom", "Cut stone", SignatureEffect.Walls, 14, 1.5),
        new("hive-fabric", "Western Hive", "Hive fabric", SignatureEffect.LightArmour, 14, 0.5),
        new("ancient-salvage", "Tech Hunters", "Ancient salvage", SignatureEffect.Refining, 14, 0.15) { Refused = ["The Holy Nation"] },
        new("hashish-sake", "Swampers", "Hashish and sake", SignatureEffect.Prosperity, 14, TradeRun.SquadSize),
        new("bones", "Cannibals", "Bones", SignatureEffect.BoneArms, 14, 0.5),

        new("drillmasters", "Anti-Slavers", "Tinfist's drillmasters", SignatureEffect.Drill, 14, 2) { Group = "drill" },
        new("death-seekers", "Berserkers", "Death-seeker band", SignatureEffect.HiredBand, 10, BandPoints(5, Tier.Elite, 1.19)) { Band = true },
        new("hemp-seedstock", "Blackshifters", "Hemp seedstock", SignatureEffect.TempDeposit, 30, 6) { Good = EconomyCatalog.Id("hemp") },
        new("bastion-engineers", "Cannibal Hunters", "Bastion engineers", SignatureEffect.FastRebuild, 14, 0.5) { Group = "rebuild" },
        new("crab-shell", "Crab Raiders", "Crab shell", SignatureEffect.ShellArmour, 14, 1),
        new("salted-fish", "Deadcat", "Salted fish", SignatureEffect.Lot, 0, 150) { Good = EconomyCatalog.Food },
        new("dried-fish", "Fisher", "Dried fish", SignatureEffect.Lot, 0, 100) { Good = EconomyCatalog.Food },
        new("island-lab-salvage", "Fishmen", "Island Lab salvage", SignatureEffect.Lot, 0, 40) { Good = EconomyCatalog.Id("salvage") },
        new("ninja-instructors", "Flotsam Ninjas", "Ninja instructors", SignatureEffect.RaiderSkill, 14, DodgeFactor),
        new("fenced-goods", "Holy Nation Outlaws", "Fenced goods", SignatureEffect.Fenced, 0, 20),
        new("protection", "Hounds", "Protection", SignatureEffect.Protection, 14, 1) { Group = "rebuild" },
        new("kralite-smiths", "Kral's Chosen", "Kralite smiths", SignatureEffect.ExtraWeapons, 14, 0.5),
        new("captives", "Manhunters", "Captives", SignatureEffect.Captives, 14, 5) { Refused = Abolitionists },
        new("fog-guides", "Mongrel", "Fog guides", SignatureEffect.FastCaravans, 14, 1.25),
        new("garru-packs", "Nomads", "Garru packs", SignatureEffect.BigCaravans, 14, 1.5) { Group = "load" },
        new("zealots", "Preacher Cult", "Zealots", SignatureEffect.Recruits, 0, TradeRun.SquadSize),
        new("reaver-warband", "Reavers", "Reaver warband", SignatureEffect.Warband, 14, BandPoints(5, Tier.Veteran, 1)) { Band = true },
        new("farmhands", "Rebel Farmers", "Farmhands", SignatureEffect.OutputBoost, 14, 0.25) { Facilities = [EconomyCatalog.Id("mill"), EconomyCatalog.Id("kitchen")] },
        new("imperial-engineering", "Second Empire Exile", "Imperial engineering", SignatureEffect.FastRebuild, 14, 0.5) { Group = "rebuild" },
        new("iron-ore", "Skeleton Bandits", "Iron ore", SignatureEffect.TempDeposit, 30, 4) { Good = EconomyCatalog.Id("iron") },
        new("ai-cores", "Skeleton Legion", "AI cores", SignatureEffect.OutputBoost, 14, 0.5) { Facilities = [EconomyCatalog.Id("workshop")] },
        new("skeleton-labour", "Skeletons", "Skeleton labour", SignatureEffect.Labour, 30, 2 * TradeRun.FoodPerHead),
        new("dread", "Skin Bandits", "Dread", SignatureEffect.DefenderSkill, 14, GuardAttackFactor),
        new("soldier-drones", "Southern Hive", "Soldier drones", SignatureEffect.HiredBand, 10, BandPoints(5, Tier.Veteran, 1.25)) { Band = true, Refused = ["Western Hive"] },
        new("riceweed", "Stone Rats", "Riceweed", SignatureEffect.OutputBoost, 14, 0.5) { Facilities = [EconomyCatalog.Id("brewery")] },
        new("guild-caravans", "Traders Guild", "Guild caravans", SignatureEffect.BigCaravans, 14, 1.5) { Group = "load" },
        new("champions-tourney", "United Heroes League", "Champions' tourney", SignatureEffect.Drill, 14, 2) { Group = "drill", Refused = ["Shek Kingdom", "Western Hive"] },
    ];

    /// <summary>
    /// The signature good with <paramref name="id"/>.
    /// </summary>
    public static Signature Of(string id) => All.First(s => s.Id == id);

    #endregion

    #region Minors

    /// <summary>
    /// The majors, by name, each minor is hostile to ("*": everyone; it trades with nobody, and its good comes only from a war band that beats
    /// its defenders). From the node network page's minor table.
    /// </summary>
    public static IReadOnlyDictionary<string, string[]> MinorHostility { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["Anti-Slavers"] = ["Slave Traders", "United Cities", "The Holy Nation", "Cannibals"],
        ["Berserkers"] = ["Shek Kingdom", "The Holy Nation", "United Cities", "Slave Traders"],
        ["Blackshifters"] = [],
        ["Cannibal Hunters"] = ["Cannibals"],
        ["Crab Raiders"] = ["United Cities"],
        ["Deadcat"] = [],
        ["Fisher"] = [],
        ["Fishmen"] = ["*"],
        ["Flotsam Ninjas"] = ["The Holy Nation"],
        ["Holy Nation Outlaws"] = ["The Holy Nation"],
        ["Hounds"] = [],
        ["Kral's Chosen"] = [],
        ["Manhunters"] = [],
        ["Mongrel"] = ["The Holy Nation"],
        ["Nomads"] = [],
        ["Preacher Cult"] = [],
        ["Reavers"] = ["United Cities"],
        ["Rebel Farmers"] = ["United Cities"],
        ["Second Empire Exile"] = [],
        ["Skeleton Bandits"] = ["United Cities"],
        ["Skeleton Legion"] = ["*"],
        ["Skeletons"] = [],
        ["Skin Bandits"] = ["*"],
        ["Southern Hive"] = ["Western Hive"],
        ["Stone Rats"] = [],
        ["Traders Guild"] = [],
        ["United Heroes League"] = ["Shek Kingdom", "Western Hive"],
    };

    /// <summary>
    /// Whether a minor, by name, trades with nobody.
    /// </summary>
    public static bool TradesWithNobody(string minor) => MinorHostility.TryGetValue(minor, out var h) && h.Contains("*");

    /// <summary>
    /// Whether a minor, by name, is hostile to a major, by name.
    /// </summary>
    public static bool MinorHostile(string minor, string major) =>
        MinorHostility.TryGetValue(minor, out var h) && (h.Contains("*") || h.Contains(major));

    #endregion
}
