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
