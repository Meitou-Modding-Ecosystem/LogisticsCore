using System.Numerics;
using Logistics.Seed;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;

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
        ["Flats Lagoon"] = ["salvage", "meat"],
        ["Grayflayer Village"] = ["hemp"],
        ["Hive Village"] = ["produce"],
        ["Holy Farm"] = ["grain"],
        ["Holy Mines"] = ["iron"],
        ["Mourn"] = ["salvage"],
        ["Mud Town"] = ["grain"],
        ["Old Frontlines"] = ["iron", "meat"], // the fort's hunters (Matthew, 2026-12-05: Shek food)
        ["Rebirth"] = ["iron", "stone"],
        ["Shark"] = ["hemp", "grain"],
        ["Shek Ruins"] = ["grain", "fibre"],
        ["Sho-Battai"] = ["copper", "stone"],
        ["Slave Farm"] = ["grain"],
        ["Slave Farm South"] = ["grain"],
        ["South Stone Camp"] = ["stone"],
        ["Squin"] = ["grain"],
        ["Stoat"] = ["copper"],
        ["Stone Camp"] = ["stone"],
        ["Swamp Village"] = ["grain", "hemp"],
        ["Swamped Lab"] = ["stone"],
        ["Western Hive"] = ["fibre"],
        ["World's End"] = ["salvage"],
    });

    /// <summary>
    /// The restored nodes, by faction name and town name: ruins the node network page lists as new-node candidates, held by that faction from the
    /// start (docs/economy.md "Slots by town").
    /// </summary>
    public static IReadOnlyList<(string Faction, string Town)> Restored { get; } =
    [
        ("Shek Kingdom", "Shek Ruins"), ("Shek Kingdom", "Old Frontlines"), ("Shek Kingdom", "Empty Ruins"), ("Swampers", "Swamped Lab"),
    ];

    /// <summary>
    /// Each restored node's id and its faction's id in <paramref name="nodes"/>: of the towns with the ruin's name, the one nearest the faction's
    /// own (not ruined) towns. A faction or town the world lacks is skipped.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Restore(IReadOnlyList<VanillaNode> nodes, GameDatabase db)
    {
        string? Name(string? id) => id is null ? null : db.Find(id)?.Name;
        var ownable = nodes.Where(n => n.Ownable).ToList();
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (faction, town) in Restored)
        {
            var own = ownable.Where(n => Name(n.Owner) == faction && n.Kind != TownType.Ruins).ToList();
            if (own.Count == 0) continue;

            var centre = own.Aggregate(Vector3.Zero, (sum, n) => sum + n.Position) / own.Count;
            var ruin = ownable.Where(n => n.Name == town).MinBy(n => Vector3.Distance(n.Position, centre));
            if (ruin is not null) found[ruin.Id] = own[0].Owner!;
        }

        return found;
    }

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
    /// How much each major's food deposits yield against <see cref="EconomyCatalog.FoodYield"/>, by faction name: tuned on the balance runner so
    /// every major has a like food margin, and a player raiding one every other day for a month tips it while none tips alone
    /// (docs/balance-runner.md).
    /// </summary>
    public static IReadOnlyDictionary<string, double> FoodFactorByFaction { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["The Holy Nation"] = 0.28,
        ["Western Hive"] = 0.19,
        ["Cannibals"] = 0.1,
        ["Swampers"] = 0.5,
        ["Shek Kingdom"] = 1.2,
        ["United Cities"] = 1.5,
        ["Slave Traders"] = 1.8,
        ["Tech Hunters"] = 1.8,
    };

    /// <summary>
    /// <see cref="FoodFactorByFaction"/> by faction id.
    /// </summary>
    public static IReadOnlyDictionary<string, double> FoodFactors(GameDatabase db) => ById(db, FoodFactorByFaction);

    /// <summary>
    /// Each major's yield factor for its other deposits (fibre, hemp, ores, stone, salvage), by faction name, so each has one good to spare and
    /// others to buy (docs/economy.md "Raw factors"). A faction not listed yields 1.
    /// </summary>
    public static IReadOnlyDictionary<string, double> RawFactorByFaction { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["Cannibals"] = 0.3,
        ["Swampers"] = 0.75,
    };

    /// <summary>
    /// <see cref="RawFactorByFaction"/> by faction id.
    /// </summary>
    public static IReadOnlyDictionary<string, double> RawFactors(GameDatabase db) => ById(db, RawFactorByFaction);

    /// <summary>
    /// A table by faction name as one by faction id.
    /// </summary>
    static IReadOnlyDictionary<string, double> ById(GameDatabase db, IReadOnlyDictionary<string, double> byName) => db.OfType(FcsRecordType.Faction)
        .Where(f => byName.ContainsKey(f.Name))
        .ToDictionary(f => f.StringId, f => byName[f.Name], StringComparer.Ordinal);

    /// <summary>
    /// A table of Draft 18 names as ids.
    /// </summary>
    static Dictionary<string, IReadOnlyList<string>> Table(Dictionary<string, string[]> names) =>
        names.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)[.. e.Value.Select(EconomyCatalog.Id)], StringComparer.Ordinal);
}
