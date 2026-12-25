using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using Meitou.Simulation.Trading;

namespace Logistics.Core;

/// <summary>
/// What the players sell to a town's traders goes into the town's stock (docs/economy.md "Items"): each item counts as its good
/// (<see cref="EconomySetup.ItemGoodOf"/>). A buy-back of something just sold takes it out again; what a player buys from a trader is the
/// trader's own shop and leaves the stock alone.
/// </summary>
public sealed record ShopSales(Func<Vector3, string?> NodeAt, Func<int, bool> IsPlayer)
{
    /// <summary>
    /// Whether a faction is played in a world (any clan of a multiplayer game, <see cref="PopulationData.IsPlayerFaction"/>); null: <see cref="IsPlayer"/>.
    /// </summary>
    internal Func<World, int, bool>? Played { get; init; }

    /// <summary>
    /// The sign a deal applies to the trader's town (1 adds, -1 takes back) and the trader; 0 for a deal that leaves the stock alone.
    /// </summary>
    public (int Sign, CharacterId Trader) Effect(in TradeSale sale) => Effect(sale, IsPlayer);

    /// <summary>
    /// <see cref="Effect(in TradeSale)"/> in <paramref name="world"/>, where a deal of any of its played clans counts.
    /// </summary>
    internal (int Sign, CharacterId Trader) Effect(World world, in TradeSale sale) =>
        Played is { } played ? Effect(sale, faction => played(world, faction)) : Effect(sale, IsPlayer);

    /// <summary>
    /// The deal's sign and trader when <paramref name="isPlayer"/> tells the played factions.
    /// </summary>
    static (int Sign, CharacterId Trader) Effect(in TradeSale sale, Func<int, bool> isPlayer) => sale.Kind switch
    {
        TradeSaleKind.WindowSell when !sale.Buyback && isPlayer(sale.Seller.Faction) => (1, sale.Buyer.Character),
        TradeSaleKind.WindowBuy when sale.Buyback && isPlayer(sale.Buyer.Faction) => (-1, sale.Seller.Character),
        _ => (0, default),
    };

    /// <summary>
    /// Puts <paramref name="units"/> items of <paramref name="record"/> into <paramref name="node"/>'s stock (<paramref name="sign"/> 1), or takes them
    /// back out, never below none (-1). Returns the good and amount moved; null when the item counts as nothing or the node is unknown.
    /// </summary>
    public static (string Good, double Amount)? Apply(LogisticsNetwork network, string node, string record, int units, int sign)
    {
        if (network.Node(node) is null || network.Economy.Setup.ItemGoodOf(record) is not { PerItem: > 0 } mapped) return null;

        double amount = units * mapped.PerItem;
        if (sign > 0)
        {
            network.Economy.AddGoods(node, mapped.Good, amount);
            return (mapped.Good, amount);
        }

        amount = Math.Min(amount, network.Economy.Amount(node, mapped.Good));
        if (amount > 0) network.Economy.TakeGoods(node, mapped.Good, amount);
        return (mapped.Good, -amount);
    }
}
