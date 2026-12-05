using Meitou.Data;
using Meitou.Data.Fcs;

namespace Logistics.Core;

/// <summary>
/// The draft seeding table for the vanilla map (docs/economy.md "Seeding", the node network page's deposit table): which towns sit on which raw
/// goods, by town name, and which factions ban which goods, by faction name. Every placed town of a listed name gets the deposits.
/// </summary>
public static class VanillaEconomy
{
    /// <summary>
    /// The deposits by town name: the raw goods (Draft 18 ids) each town of that name digs or grows.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> DepositsByTown { get; } = Table(new()
    {
        ["Admag"] = ["iron", "stone"],
        ["Bad Teeth"] = ["grain"],
        ["Bark"] = ["copper"],
        ["Black Scratch"] = ["salvage"],
        ["Brink"] = ["copper"],
        ["Cannibal Capital"] = ["meat"],
        ["Cannibal Village"] = ["meat", "fibre"],
        ["Catun"] = ["produce"],
        ["Clownsteady"] = ["grain"],
        ["Distant Hive Village"] = ["produce"],
        ["Drifter's Last"] = ["copper"],
        ["Farming Village"] = ["grain", "fibre"],
        ["First Village"] = ["meat"],
        ["Flats Lagoon"] = ["salvage"],
        ["Grayflayer Village"] = ["hemp"],
        ["Hive Village"] = ["produce"],
        ["Holy Farm"] = ["grain", "fibre"],
        ["Holy Mines"] = ["iron"],
        ["Mourn"] = ["salvage"],
        ["Mud Town"] = ["grain"],
        ["Rebirth"] = ["iron", "stone"],
        ["Shark"] = ["hemp", "grain"],
        ["Sho-Battai"] = ["copper", "stone"],
        ["Slave Farm"] = ["grain", "fibre"],
        ["Slave Farm South"] = ["grain", "fibre"],
        ["South Stone Camp"] = ["stone"],
        ["Squin"] = ["grain"],
        ["Stoat"] = ["copper"],
        ["Stone Camp"] = ["stone"],
        ["Swamp Village"] = ["grain", "hemp"],
        ["Western Hive"] = ["fibre"],
        ["World's End"] = ["salvage"],
    });

    /// <summary>
    /// Slot counts by town name that even out the eight majors' production at 20 slots each (docs/economy.md "Slots"); every other town keeps
    /// its kind's. Ruins listed here are the restored nodes (Shek Ruins, Old Frontlines and Empty Ruins for the Shek, Swamped Lab for the
    /// Swampers): they hold facilities once a faction holds them.
    /// </summary>
    public static IReadOnlyDictionary<string, int> SlotsByTown { get; } = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        // The Holy Nation: 9 war nodes and 11 estates.
        ["Stack"] = 3, ["Rebirth"] = 2, ["Bad Teeth"] = 1, ["Blister Hill"] = 1, ["Okran's Shield"] = 1, ["Okran's Fist"] = 1,
        ["Holy Military Base"] = 0, ["Narko's Trap"] = 0,

        // The United Cities.
        ["Bark"] = 2, ["Brink"] = 2, ["Catun"] = 2, ["Clownsteady"] = 2, ["Drifter's Last"] = 2, ["Heft"] = 2, ["Heng"] = 2, ["Sho-Battai"] = 2,
        ["Stoat"] = 2,

        // Slave Traders.
        ["Eyesocket"] = 3, ["Port North"] = 3, ["Port South"] = 3, ["Slave Markets"] = 3, ["Slave Farm"] = 2, ["Slave Farm South"] = 2,
        ["Stone Camp"] = 2, ["South Stone Camp"] = 2,

        // Shek Kingdom, with three restored nodes.
        ["Last Stand"] = 3, ["Shek Ruins"] = 3, ["Old Frontlines"] = 3, ["Empty Ruins"] = 3,

        // Tech Hunters.
        ["Waystation"] = 2,

        // Western Hive: the main hive and the two distant hives work as cities.
        ["Western Hive"] = 4, ["Distant Hive Village"] = 4,

        // Swampers, with one restored node.
        ["Shark"] = 4, ["Mud Town"] = 4, ["Swamp Village"] = 3, ["Grayflayer Village"] = 3, ["Swamped Lab"] = 3,

        // Cannibals.
        ["Cannibal Village"] = 3, ["First Village"] = 2,
    };

    /// <summary>
    /// The goods each faction bans, by faction name (trade culture, type 104: these ban hashish, record "Narcotics").
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> BansByFaction { get; } = Table(new()
    {
        ["The Holy Nation"] = ["hashish"],
        ["Shek Kingdom"] = ["hashish"],
        ["United Cities"] = ["hashish"],
        ["Slave Traders"] = ["hashish"],
    });

    /// <summary>
    /// The bans keyed by FACTION id: every FACTION record of the loaded game named in <see cref="BansByFaction"/>.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> Bans(GameDatabase db) => db.OfType(FcsRecordType.Faction)
        .Where(f => BansByFaction.ContainsKey(f.Name))
        .ToDictionary(f => f.StringId, f => (IReadOnlySet<string>)new SortedSet<string>(BansByFaction[f.Name], StringComparer.Ordinal),
            StringComparer.Ordinal);

    /// <summary>
    /// A table of Draft 18 names as ids.
    /// </summary>
    static Dictionary<string, IReadOnlyList<string>> Table(Dictionary<string, string[]> names) =>
        names.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)[.. e.Value.Select(EconomyCatalog.Id)], StringComparer.Ordinal);
}
