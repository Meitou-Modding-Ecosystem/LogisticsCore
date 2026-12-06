using System.Numerics;
using Logistics.Seed;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;

namespace Logistics.Core;

/// <summary>
/// The draft seeding table for the vanilla map (docs/economy.md "Seeding", the node network page's deposit table): which towns sit on which raw
/// goods and how many facilities they hold, by TOWN record id, and each major's bans and yield factors, by FACTION record id. Every record is from
/// the base game's own files, so a town or faction a mod adds under a vanilla name is not picked up; a mod that edits a vanilla record keeps it.
/// </summary>
public static class VanillaEconomy
{
    #region Factions

    /// <summary>
    /// The Holy Nation.
    /// </summary>
    public const string HolyNation = "1083-gamedata.base";

    /// <summary>
    /// Shek Kingdom.
    /// </summary>
    public const string ShekKingdom = "11624-Dialogue (10).mod";

    /// <summary>
    /// United Cities.
    /// </summary>
    public const string UnitedCities = "defaultEmpireFactionSID";

    /// <summary>
    /// Slave Traders.
    /// </summary>
    public const string SlaveTraders = "1084-gamedata.base";

    /// <summary>
    /// Western Hive.
    /// </summary>
    public const string WesternHive = "18000-gamedata.base";

    /// <summary>
    /// Tech Hunters.
    /// </summary>
    public const string TechHunters = "1233-gamedata.base";

    /// <summary>
    /// Swampers.
    /// </summary>
    public const string Swampers = "41162-Dialogue.mod";

    /// <summary>
    /// Cannibals.
    /// </summary>
    public const string Cannibals = "518-gamedata.base";

    #endregion

    #region Towns

    /// <summary>
    /// The deposits by TOWN record id: the raw goods (Draft 18 ids) every placed town of that record digs or grows.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> DepositsByTown { get; } = Table(new()
    {
        ["2608-gamedata.base"] = ["iron", "stone"], // Admag
        ["18021-Newwworld.mod"] = ["grain"], // Bad Teeth
        ["1076-gamedata.base"] = ["copper"], // Bark
        ["55656-rebirth.mod"] = ["salvage"], // Black Scratch
        ["962-gamedata.base"] = ["copper"], // Brink
        ["50522-rebirth.mod"] = ["meat"], // Cannibal Capital
        ["1224-gamedata.base"] = ["meat", "fibre"], // Cannibal Village
        ["33-gamedata.quack"] = ["produce"], // Catun
        ["1364-gamedata.base"] = ["grain"], // Clownsteady
        ["1533962-__SE world states.mod"] = ["produce"], // Distant Hive Village
        ["51402-rebirth.mod"] = ["copper"], // Drifter's Last
        ["961-gamedata.base"] = ["grain", "fibre"], // Farming Village
        ["64912-rebirth.mod"] = ["meat"], // First Village
        ["1082-gamedata.base"] = ["salvage", "meat"], // Flats Lagoon
        ["51381-rebirth.mod"] = ["hemp"], // Grayflayer Village
        ["40631-Newwworld.mod"] = ["produce"], // Hive Village
        ["18024-Newwworld.mod"] = ["grain"], // Holy Farm
        ["18948-Newwworld.mod"] = ["iron"], // Holy Mines
        ["963-gamedata.base"] = ["salvage"], // Mourn
        ["1201-gamedata.base"] = ["grain"], // Mud Town
        ["51004-rebirth.mod"] = ["iron", "meat"], // Old Frontlines: the fort's hunters (decided 2026-12-05: Shek food)
        ["18921-Newwworld.mod"] = ["iron", "stone"], // Rebirth
        ["50321-rebirth.mod"] = ["hemp", "grain"], // Shark
        ["50992-rebirth.mod"] = ["grain", "fibre"], // Shek Ruins
        ["55651-rebirth.mod"] = ["copper", "stone"], // Sho-Battai
        ["1073-gamedata.base"] = ["grain"], // Slave Farm
        ["1533495-__world reactions Slavers.mod"] = ["grain"], // Slave Farm South
        ["1533492-__world reactions Slavers.mod"] = ["stone"], // South Stone Camp
        ["1079-gamedata.base"] = ["grain"], // Squin
        ["2601-gamedata.base"] = ["copper"], // Stoat
        ["1785-gamedata.base"] = ["stone"], // Stone Camp
        ["42272-Newwworld.mod"] = ["grain", "hemp"], // Swamp Village
        ["51383-rebirth.mod"] = ["stone"], // Swamped Lab
        ["96293-Dialogue.mod"] = ["fibre"], // Western Hive
        ["49386-rebirth.mod"] = ["salvage", "iron"], // World's End: iron for Tech Hunter plating (decided 2026-12-06)
    });

    /// <summary>
    /// The estate towns by TOWN record id (docs/economy.md "Estates"): farms and mines that work for the nearest town of their holder. The Slave
    /// Traders' farms and stone camps are not estates.
    /// </summary>
    public static IReadOnlySet<string> EstateTowns { get; } = new SortedSet<string>(StringComparer.Ordinal)
    {
        "18024-Newwworld.mod", // Holy Farm
        "18948-Newwworld.mod", // Holy Mines
        "961-gamedata.base", // Farming Village
    };

    /// <summary>
    /// Each estate's node id and its parent's in <paramref name="nodes"/>: every placed town of an <see cref="EstateTowns"/> record, under the nearest
    /// ownable node of the same holder that is no estate and no ruin (a restored ruin counts for its faction). A holder with no such node keeps
    /// its town as a node of its own.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Estates(IReadOnlyList<VanillaNode> nodes, IReadOnlyDictionary<string, string> restored)
    {
        string? Holder(VanillaNode n) => restored.GetValueOrDefault(n.Id) ?? n.Owner;
        bool Parent(VanillaNode n) => !EstateTowns.Contains(n.BaseRecord) && (n.Kind != TownType.Ruins || restored.ContainsKey(n.Id));

        var ownable = nodes.Where(n => n.Ownable && Holder(n) is not null).ToList();
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var estate in ownable.Where(n => EstateTowns.Contains(n.BaseRecord)))
        {
            var parent = ownable
                .Where(n => Holder(n) == Holder(estate) && Parent(n))
                .MinBy(n => Vector3.Distance(n.Position, estate.Position));
            if (parent is not null) found[estate.Id] = parent.Id;
        }

        return found;
    }

    /// <summary>
    /// The restored nodes, by FACTION record id and TOWN record id: ruins the node network page lists as new-node candidates, held by that faction
    /// from the start (docs/economy.md "Slots by town").
    /// </summary>
    public static IReadOnlyList<(string Faction, string Town)> Restored { get; } =
    [
        (ShekKingdom, "50992-rebirth.mod"), // Shek Ruins
        (ShekKingdom, "51004-rebirth.mod"), // Old Frontlines
        (ShekKingdom, "48703-rebirth.mod"), // Empty Ruins
        (Swampers, "51383-rebirth.mod"), // Swamped Lab
    ];

    /// <summary>
    /// Each restored node's id and its faction's id in <paramref name="nodes"/>: of the placed towns of the ruin's record, the one nearest the
    /// faction's own (not ruined) towns. A faction or town the world lacks is skipped.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Restore(IReadOnlyList<VanillaNode> nodes)
    {
        var ownable = nodes.Where(n => n.Ownable).ToList();
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (faction, town) in Restored)
        {
            var own = ownable.Where(n => n.Owner == faction && n.Kind != TownType.Ruins).ToList();
            if (own.Count == 0) continue;

            var centre = own.Aggregate(Vector3.Zero, (sum, n) => sum + n.Position) / own.Count;
            var ruin = ownable.Where(n => n.BaseRecord == town).MinBy(n => Vector3.Distance(n.Position, centre));
            if (ruin is not null) found[ruin.Id] = faction;
        }

        return found;
    }

    /// <summary>
    /// Slot counts by TOWN record id that even out the eight majors' production at 20 slots each (docs/economy.md "Slots"); every other town keeps
    /// its kind's. Ruins listed here are the restored nodes (Shek Ruins, Old Frontlines and Empty Ruins for the Shek, Swamped Lab for the
    /// Swampers): they hold facilities once a faction holds them.
    /// </summary>
    public static IReadOnlyDictionary<string, int> SlotsByTown { get; } = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        // The Holy Nation: 9 war nodes and 11 estates.
        ["18925-Newwworld.mod"] = 3, // Stack
        ["18921-Newwworld.mod"] = 2, // Rebirth
        ["18021-Newwworld.mod"] = 1, // Bad Teeth
        ["12628-Newwworld.mod"] = 1, // Blister Hill
        ["55657-rebirth.mod"] = 1, // Okran's Shield
        ["49942-rebirth.mod"] = 1, // Okran's Fist
        ["18923-Newwworld.mod"] = 0, // Holy Military Base
        ["51396-rebirth.mod"] = 0, // Narko's Trap

        // The United Cities.
        ["1076-gamedata.base"] = 2, // Bark
        ["962-gamedata.base"] = 2, // Brink
        ["33-gamedata.quack"] = 2, // Catun
        ["1364-gamedata.base"] = 2, // Clownsteady
        ["51402-rebirth.mod"] = 2, // Drifter's Last
        ["1078-gamedata.base"] = 2, // Heft
        ["1074-gamedata.base"] = 2, // Heng
        ["55651-rebirth.mod"] = 2, // Sho-Battai
        ["2601-gamedata.base"] = 2, // Stoat

        // Slave Traders.
        ["964-gamedata.base"] = 3, // Eyesocket
        ["1220-gamedata.base"] = 3, // Port North
        ["55396-rebirth.mod"] = 3, // Port South
        ["1080-gamedata.base"] = 3, // Slave Markets
        ["1073-gamedata.base"] = 2, // Slave Farm
        ["1533495-__world reactions Slavers.mod"] = 2, // Slave Farm South
        ["1785-gamedata.base"] = 2, // Stone Camp
        ["1533492-__world reactions Slavers.mod"] = 2, // South Stone Camp

        // Shek Kingdom, with three restored nodes.
        ["50994-rebirth.mod"] = 3, // Last Stand
        ["50992-rebirth.mod"] = 3, // Shek Ruins
        ["51004-rebirth.mod"] = 3, // Old Frontlines
        ["48703-rebirth.mod"] = 3, // Empty Ruins

        // Tech Hunters.
        ["44854-rebirth.mod"] = 2, // Waystation

        // Western Hive: the main hive and the two distant hives work as cities.
        ["96293-Dialogue.mod"] = 4, // Western Hive
        ["1533962-__SE world states.mod"] = 4, // Distant Hive Village

        // Swampers, with one restored node.
        ["50321-rebirth.mod"] = 4, // Shark
        ["1201-gamedata.base"] = 4, // Mud Town
        ["42272-Newwworld.mod"] = 3, // Swamp Village
        ["51381-rebirth.mod"] = 3, // Grayflayer Village
        ["51383-rebirth.mod"] = 3, // Swamped Lab

        // Cannibals.
        ["1224-gamedata.base"] = 3, // Cannibal Village
        ["64912-rebirth.mod"] = 2, // First Village
    };

    #endregion

    #region Factors

    /// <summary>
    /// The goods each faction bans, by FACTION record id (trade culture, type 104: these ban hashish, record "Narcotics").
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> Bans { get; } = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
    {
        [HolyNation] = Goods("hashish"),
        [ShekKingdom] = Goods("hashish"),
        [UnitedCities] = Goods("hashish"),
        [SlaveTraders] = Goods("hashish"),
    };

    /// <summary>
    /// How much each major's food deposits yield against <see cref="EconomyCatalog.FoodYield"/>, by FACTION record id: tuned on the balance runner
    /// so every major has a like food margin, and a player raiding one every other day for a month tips it while none tips alone
    /// (docs/balance-runner.md).
    /// </summary>
    public static IReadOnlyDictionary<string, double> FoodFactors { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        [HolyNation] = 0.28,
        [WesternHive] = 0.19,
        [Cannibals] = 0.1,
        [Swampers] = 0.5,
        [ShekKingdom] = 1.2,
        [UnitedCities] = 1.5,
        [SlaveTraders] = 1.8,
        [TechHunters] = 1.8,
    };

    /// <summary>
    /// Each major's yield factor for its other deposits (fibre, hemp, ores, stone, salvage), by FACTION record id, so each has one good to spare
    /// and others to buy (docs/economy.md "Raw factors"). A faction not listed yields 1.
    /// </summary>
    public static IReadOnlyDictionary<string, double> RawFactors { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        [Cannibals] = 0.3,
        [Swampers] = 0.75,
    };

    /// <summary>
    /// A set of Draft 18 goods by name.
    /// </summary>
    static IReadOnlySet<string> Goods(params string[] names) => new SortedSet<string>(names.Select(EconomyCatalog.Id), StringComparer.Ordinal);

    /// <summary>
    /// A table of Draft 18 names as ids.
    /// </summary>
    static Dictionary<string, IReadOnlyList<string>> Table(Dictionary<string, string[]> names) =>
        names.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)[.. e.Value.Select(EconomyCatalog.Id)], StringComparer.Ordinal);

    #endregion

    #region Items

    /// <summary>
    /// The base game's trade items by ITEM record id and the Draft 18 good each sold one counts as (one each; LogisticsCore #60's item table).
    /// </summary>
    public static IReadOnlyDictionary<string, string> ItemsByRecord { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["1913-gamedata.base"] = "grain", // Wheatstraw
        ["42307-changes_otto.mod"] = "grain", // Riceweed
        ["42309-changes_otto.mod"] = "produce", // Greenfruit
        ["42304-changes_otto.mod"] = "produce", // Cactus: it makes rum
        ["42159-gamedata.base"] = "plating", // Iron Plates
        ["579-gamedata.base"] = "plating", // Steel bars
        ["42160-gamedata.base"] = "plating", // Copper Alloy Plates
        ["2288-gamedata.base"] = "plating", // Armour Plating
        ["2292-gamedata.base"] = "fabric", // Leather
        ["42241-rebirth.mod"] = "fabric", // Animal Skin
        ["98510-rebirth.mod"] = "fabric", // Great White Skin
        ["584-gamedata.base"] = "fabric", // Fabrics
        ["42178-rebirth.mod"] = "fibre", // Cotton
        ["1965-gamedata.base"] = "hemp", // Hemp
        ["1866-gamedata.base"] = "iron", // Raw Iron
        ["42158-gamedata.base"] = "copper", // Copper
        ["1515-gamedata.base"] = "stone", // Raw Stone
        ["580-gamedata.base"] = "bmat", // Building Material
        ["209-gamedata.base"] = "medicine", // Basic First Aid Kit
        ["515-gamedata.base"] = "medicine", // Standard first aid kit
        ["1359-gamedata.base"] = "medicine", // Advanced First Aid Kit
        ["1435-gamedata.base"] = "medicine", // Splint Kit
        ["1436-gamedata.base"] = "medicine", // Advanced Splint Kit
        ["582-gamedata.base"] = "medicine", // Medical Supplies
        ["43953-rebirth.mod"] = "salvage", // Ancient Science Book
        ["43951-rebirth.mod"] = "salvage", // Engineering Research
        ["43392-changes_otto.mod"] = "salvage", // AI Core
        ["583-gamedata.base"] = "electronics", // Robotics Components
        ["42164-gamedata.base"] = "electronics", // Electrical Components
        ["42310-changes_otto.mod"] = "drink", // Sake
        ["1015-gamedata.base"] = "drink", // Cactus Rum
        ["42311-changes_otto.mod"] = "drink", // Grog
        ["43316-rebirth.mod"] = "drink", // Bloodrum
        ["1230-gamedata.base"] = "hashish", // Hashish
    };

    /// <summary>
    /// Nutrition one food makes: a food item counts its nutrition (<c>charges</c>) over this.
    /// </summary>
    public const double NutritionPerFood = 40;

    /// <summary>
    /// The good each item of the loaded game counts as when sold to a shopkeeper: <see cref="ItemsByRecord"/>; every WEAPON 1 weapons, every
    /// ARMOUR 1 armour and every LIMB_REPLACEMENT 1 electronics; every food or raw food ITEM (<c>item function</c> 3 or 15) its nutrition over
    /// <see cref="NutritionPerFood"/> in food. Items from mods count by the same kinds; the rest count as nothing.
    /// </summary>
    public static IReadOnlyDictionary<string, ItemGood> Items(GameDatabase db)
    {
        var items = new Dictionary<string, ItemGood>(StringComparer.Ordinal);
        foreach (var r in db.OfType(FcsRecordType.Weapon)) items[r.StringId] = new ItemGood(EconomyCatalog.Id("weapons"), 1);
        foreach (var r in db.OfType(FcsRecordType.Armour)) items[r.StringId] = new ItemGood(EconomyCatalog.Id("armour"), 1);
        foreach (var r in db.OfType(FcsRecordType.LimbReplacement)) items[r.StringId] = new ItemGood(EconomyCatalog.Electronics, 1);
        foreach (var r in db.OfType(FcsRecordType.Item).Where(r => r.GetInt("item function") is 3 or 15))
            items[r.StringId] = new ItemGood(EconomyCatalog.Food, Math.Max(r.GetFloat("charges", 1), 1) / NutritionPerFood);

        foreach (var (item, good) in ItemsByRecord)
        {
            if (db.Find(item) is not null) items[item] = new ItemGood(EconomyCatalog.Id(good), 1);
        }

        return items;
    }

    #endregion
}
