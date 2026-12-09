using System.Numerics;
using Meitou.Simulation.Trading;

namespace Logistics.Core;

/// <summary>
/// What the player sells to a town's traders goes into the town's stock (docs/economy.md "Items"): each item counts as its good
/// (<see cref="EconomySetup.ItemGoodOf"/>). A buy-back of something just sold takes it out again; what the player buys from a trader is the
/// trader's own shop and leaves the stock alone.
/// </summary>
public sealed record ShopSales(Func<Vector3, string?> NodeAt, Func<int, bool> IsPlayer)
{
    /// <summary>
    /// The sign a deal applies to the trader's town (1 adds, -1 takes back) and the trader; 0 for a deal that leaves the stock alone.
    /// </summary>
    public (int Sign, Meitou.Simulation.CharacterId Trader) Effect(in TradeSale sale) => sale.Kind switch
    {
        TradeSaleKind.WindowSell when !sale.Buyback && IsPlayer(sale.Seller.Faction) => (1, sale.Buyer.Character),
        TradeSaleKind.WindowBuy when sale.Buyback && IsPlayer(sale.Buyer.Faction) => (-1, sale.Seller.Character),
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
