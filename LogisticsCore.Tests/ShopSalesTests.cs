using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Trading;

namespace Logistics.Core.Tests;

/// <summary>
/// What the player sells to a town's traders goes into the town's stock (docs/economy.md "Items").
/// </summary>
public class ShopSalesTests
{
    const string Holy = "hn-f";
    const string Town = "town:1-test";
    const int PlayerFaction = 0, HolyFaction = 3;

    static readonly CharacterId Trader = new(7, 1), Seller = new(2, 1);

    static string G(string name) => EconomyCatalog.Id(name);

    static LogisticsNetwork Network()
    {
        NodeSeed[] seeds = [new(Town, "Blister Hill", NodeKind.Ownable, Holy, [Holy], TownType.Town, "blister.rec")];
        var economy = EconomySetup.Build(seeds, EconomyCatalog.Draft18, new Dictionary<string, IReadOnlyList<string>>(),
                new Dictionary<string, IReadOnlySet<string>>(), new EconomyRules(), _ => { })
            .WithItems(new Dictionary<string, ItemGood> { ["katana.rec"] = new(G("weapons"), 1), ["bread.rec"] = new(G("food"), 0.75) },
                new EconomyRules(), _ => { });
        return new LogisticsNetwork(seeds, new OwnerRules(), 0, _ => { }, economy: economy);
    }

    static readonly ShopSales Shop = new(_ => Town, f => f == PlayerFaction);

    static TradeSale Sale(TradeSaleKind kind, string record, int units, bool buyback = false) => kind == TradeSaleKind.WindowSell
        ? new(1, kind, record, units, 100, new TradeParty(Trader, 4, HolyFaction), new TradeParty(Seller, 0, PlayerFaction), "", true, buyback)
        : new(1, kind, record, units, 100, new TradeParty(Seller, 0, PlayerFaction), new TradeParty(Trader, 4, HolyFaction), "", true, buyback);

    [Fact]
    public void The_player_selling_to_a_trader_adds_the_items_goods_to_the_town_and_a_buy_back_takes_them_out_again()
    {
        var network = Network();

        var sold = Shop.Effect(Sale(TradeSaleKind.WindowSell, "katana.rec", 3));
        var added = ShopSales.Apply(network, Town, "katana.rec", 3, sold.Sign);
        var bread = ShopSales.Apply(network, Town, "bread.rec", 4, 1);
        var back = Shop.Effect(Sale(TradeSaleKind.WindowBuy, "katana.rec", 1, buyback: true));
        ShopSales.Apply(network, Town, "katana.rec", 1, back.Sign);

        Assert.Equal((1, Trader), sold);
        Assert.Equal((G("weapons"), 3.0), added);
        Assert.Equal((G("food"), 3.0), bread);
        Assert.Equal((-1, Trader), back);
        Assert.Equal(2, network.Economy.Amount(Town, G("weapons")), 6);
        Assert.Equal(3, network.Economy.Amount(Town, G("food")), 6);
    }

    [Fact]
    public void Buying_from_a_trader_or_an_unmapped_item_leaves_the_stock_alone_and_a_buy_back_never_goes_below_none()
    {
        var network = Network();

        Assert.Equal(0, Shop.Effect(Sale(TradeSaleKind.WindowBuy, "katana.rec", 2)).Sign);
        Assert.Equal(0, Shop.Effect(Sale(TradeSaleKind.WindowSell, "katana.rec", 2, buyback: true)).Sign);
        Assert.Equal(0, Shop.Effect(Sale(TradeSaleKind.Shopping, "katana.rec", 1)).Sign);
        Assert.Null(ShopSales.Apply(network, Town, "rock.rec", 5, 1));
        Assert.Null(ShopSales.Apply(network, "town:9-nowhere", "katana.rec", 5, 1));
        Assert.Equal((G("weapons"), 0.0), ShopSales.Apply(network, Town, "katana.rec", 2, -1));
        Assert.Equal(0, network.Economy.Amount(Town, G("weapons")));
    }
}
