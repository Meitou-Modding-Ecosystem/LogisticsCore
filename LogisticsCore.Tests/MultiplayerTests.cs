using System.Numerics;
using System.Reflection;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Trading;

namespace Logistics.Core.Tests;

/// <summary>
/// A multiplayer game: the quartermaster charges and pays the clan that deals, and every played clan's sales to a town's traders feed its stock.
/// </summary>
public class MultiplayerTests
{
    const string Holy = "hn-f";
    const string Town = "town:1-test";
    const int Host = 0, Clan = 5, HolyFaction = 3;

    static readonly NodeSeed[] Seeds = [new(Town, "Blister Hill", NodeKind.Ownable, Holy, [Holy], TownType.Town, "blister.rec")];

    static string G(string name) => EconomyCatalog.Id(name);

    static LogisticsNetwork Network()
    {
        var economy = EconomySetup.Build(Seeds, EconomyCatalog.Draft18, new Dictionary<string, IReadOnlyList<string>>(),
                new Dictionary<string, IReadOnlySet<string>>(), new EconomyRules(), _ => { })
            .WithItems(new Dictionary<string, ItemGood> { ["bread.rec"] = new(G("food"), 1) }, new EconomyRules(), _ => { });
        return new LogisticsNetwork(Seeds, new OwnerRules(), 0, _ => { }, economy: economy);
    }

    static readonly DebugSetup Setup = new(id => id, new Dictionary<string, Vector3> { [Town] = Vector3.Zero },
        new Dictionary<string, QuartermasterItem> { [G("food")] = new("bread.rec", "Bread", 1) },
        (record, count) => new ItemInstance { Record = record, Quantity = count });

    /// <summary>
    /// A world the host plays faction <see cref="Host"/> in, with a second clan playing <see cref="Clan"/> at its own seat (the engine's internal
    /// roster calls, as a joined player's founding does); returns the clan's seat.
    /// </summary>
    static (World World, PlayerSeat Seat) TwoClans()
    {
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        var roster = typeof(PlayerRoster);
        var add = roster.GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        var clan = (PlayerFaction)add.Invoke(world.Players, [Clan])!;
        var addSeat = roster.GetMethod("AddSeat", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(PlayerFaction)])
            ?? throw new InvalidOperationException("PlayerRoster.AddSeat(PlayerFaction) is gone: update the test's seat setup.");
        return (world, (PlayerSeat)addSeat.Invoke(world.Players, [clan])!);
    }

    /// <summary>
    /// A character of <paramref name="faction"/> (a played one's when <paramref name="player"/>) with an empty inventory.
    /// </summary>
    static CharacterId Put(World world, int faction, bool player = true) => world.Characters.Spawn(new CharacterHot { Health = 100, Alive = true },
        new CharacterCold { IsPlayer = player, Faction = faction, Inventory = new Inventory(), Stats = new CharacterStats() }, 0);

    static LogisticsSystem System(LogisticsNetwork network, ShopSales? shop = null)
    {
        var system = new LogisticsSystem(network, new Subscriptions().ForWorld(_ => { }), _ => { }, Setup, shop: shop);
        system.Step(0);
        return system;
    }

    static int Bread(World world, CharacterId who) =>
        world.Characters.Cold(who.Slot)!.Inventory!.All().Where(i => i.Record == "bread.rec").Sum(i => i.Quantity);

    [Fact]
    public void The_quartermaster_charges_and_pays_the_clan_that_deals_and_leaves_the_hosts_money_alone()
    {
        var (world, seat) = TwoClans();
        var network = Network();
        network.Economy.AddGoods(Town, G("food"), 100);
        var system = System(network);
        var buyer = Put(world, Clan);
        world.Player.Money = 1_000;
        seat.Faction.Money = 1_000;

        system.Inputs(world, [new LogisticsTrade(Town, G("food"), 10, true, buyer) { Tick = 0, Seat = seat.Id }]);
        long afterBuy = seat.Faction.Money;
        system.Inputs(world, [new LogisticsTrade(Town, G("food"), 4, false, buyer) { Tick = 0, Seat = seat.Id }]);

        Assert.Equal(10 - 4, Bread(world, buyer));
        Assert.True(afterBuy < 1_000, $"the clan paid nothing ({afterBuy})");
        Assert.True(seat.Faction.Money > afterBuy, "the clan was not paid for its sale");
        Assert.Equal(1_000, world.Player.Money);
    }

    [Fact]
    public void The_host_still_pays_for_its_own_deals_and_a_clan_cannot_deal_with_another_clans_character()
    {
        var (world, seat) = TwoClans();
        var network = Network();
        network.Economy.AddGoods(Town, G("food"), 100);
        var system = System(network);
        var hosts = Put(world, Host);
        var clans = Put(world, Clan);
        world.Player.Money = 1_000;
        seat.Faction.Money = 1_000;

        system.Inputs(world, [new LogisticsTrade(Town, G("food"), 10, true, hosts) { Tick = 0 }]);
        system.Inputs(world, [new LogisticsTrade(Town, G("food"), 10, true, hosts) { Tick = 0, Seat = seat.Id }]);
        system.Inputs(world, [new LogisticsTrade(Town, G("food"), 10, true, clans) { Tick = 0, Seat = 0 }]);

        Assert.True(world.Player.Money < 1_000, "the host paid nothing");
        Assert.Equal(1_000, seat.Faction.Money);
        Assert.Equal(10, Bread(world, hosts));
        Assert.Equal(0, Bread(world, clans));
    }

    [Theory]
    [InlineData(Host)]
    [InlineData(Clan)]
    public void Any_played_clans_sale_to_a_trader_feeds_the_towns_stock_and_an_npcs_does_not(int seller)
    {
        var (world, _) = TwoClans();
        var network = Network();
        var shop = LogisticsCoreEntry.ShopFor(PopulationData.Create(new GameDatabase(), [])) with { NodeAt = _ => Town };
        var system = System(network, shop);
        var trader = Put(world, HolyFaction, player: false);
        var sellerId = Put(world, seller);

        system.Traded(world, Sale(trader, sellerId, seller, 3));
        system.Traded(world, Sale(trader, sellerId, HolyFaction, 2));

        Assert.Equal(3, network.Economy.Amount(Town, G("food")), 6);
    }

    static TradeSale Sale(CharacterId trader, CharacterId seller, int faction, int units) =>
        new(1, TradeSaleKind.WindowSell, "bread.rec", units, 100, new TradeParty(trader, 4, HolyFaction), new TradeParty(seller, 0, faction), "", true, false);
}
