using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Simulation;

namespace Logistics.Core.Tests;

/// <summary>
/// The debug tools (docs/logistics-core.md "Debug tools"): the view the system publishes, the <c>lc</c> console text, the advance that runs whole
/// days ahead of the world (saved), and the quartermaster's buying and selling at catalogue prices. Rebirth (slavers) digs iron and stone and sits
/// at the origin; the Holy Farm grows grain and fibre 10,000 units east.
/// </summary>
public class DebugToolsTests
{
    const string Holy = "hn-f", Slavers = "sl-f";
    const string Rebirth = "town:1-test", Farm = "town:2-test";

    static readonly NodeSeed[] Seeds =
    [
        new(Rebirth, "Rebirth", NodeKind.Ownable, Slavers, [Slavers, Holy], TownType.Town, "rebirth.rec"),
        new(Farm, "Holy Farm", NodeKind.Ownable, Holy, [Holy, Slavers], TownType.Village, "farm.rec"),
    ];

    static readonly Dictionary<string, IReadOnlyList<string>> Deposits = new()
    {
        ["rebirth.rec"] = [G("iron"), G("stone")],
        ["farm.rec"] = [G("grain"), G("fibre")],
    };

    static readonly DebugSetup Setup = new(id => id == Slavers ? "Slave Traders" : id == Holy ? "Holy Nation" : id,
        new Dictionary<string, Vector3> { [Rebirth] = Vector3.Zero, [Farm] = new(10_000, 0, 0) }, new Dictionary<string, QuartermasterItem>(), null);

    static string G(string name) => EconomyCatalog.Id(name);

    static LogisticsNetwork Network() => new(Seeds, new OwnerRules(), 240, _ => { },
        economy: EconomySetup.Build(Seeds, EconomyCatalog.Draft18, Deposits, new Dictionary<string, IReadOnlySet<string>>(), new EconomyRules(), _ => { }));

    static LogisticsSystem System(LogisticsNetwork network)
    {
        var system = new LogisticsSystem(network, new Subscriptions().ForWorld(_ => { }), _ => { }, Setup);
        system.Step(240);
        return system;
    }

    static string Lc(LogisticsSystem system, params string[] args) => Lc(system, [], args);

    static string Lc(LogisticsSystem system, List<SimCommand> queued, params string[] args) =>
        LogisticsDebug.Run(system.View, args, [new CharacterId(3, 1)], new Vector3(9_000, 0, 0), 77, queued.Add);

    [Fact]
    public void The_view_lists_every_node_with_its_holder_name_and_the_nodes_command_shows_food_weapons_armour_and_facilities()
    {
        var network = Network();
        network.Economy.AddGoods(Rebirth, G("food"), 120);
        var system = System(network);
        system.Step(241);

        string text = Lc(system, "nodes");

        Assert.Equal(2, system.View!.Nodes.Count);
        Assert.Contains("Day 10, hour 1.", text);
        Assert.Matches(@"Rebirth\s+Slave Traders\s+Standing\s+120\s+0\s+0", text);
        Assert.Contains("Holy Farm", Lc(system, "nodes", "holy"));
        Assert.DoesNotContain("Rebirth", Lc(system, "nodes", "holy"));
    }

    [Fact]
    public void The_node_command_names_a_node_by_name_or_takes_the_one_nearest_the_camera()
    {
        var system = System(Network());

        string rebirth = Lc(system, "node", "rebirth");
        string nearest = Lc(system, "node");

        Assert.Contains("Rebirth (town:1-test): Ownable, Standing, held by Slave Traders", rebirth);
        Assert.Contains("Deposits: iron", rebirth);
        Assert.Contains("refinery", rebirth);
        Assert.StartsWith("Day 10", nearest);
        Assert.Contains("Holy Farm (town:2-test)", nearest);
        Assert.Contains("No single node matches \"nowhere\"", Lc(system, "node", "nowhere"));
        Assert.StartsWith("Holy Farm (Holy Nation):", LogisticsDebug.Status(system.View, "", new Vector3(9_000, 0, 0)));
    }

    [Fact]
    public void The_faction_and_goods_commands_sum_a_holder_s_stock_and_list_the_prices()
    {
        var network = Network();
        network.Economy.AddGoods(Rebirth, G("weapons"), 4);
        var system = System(network);
        system.Step(241);

        string faction = Lc(system, "faction", "slave");

        Assert.Contains("Slave Traders: 1 nodes", faction);
        Assert.Contains("weapons 4", faction);
        Assert.Contains("worth", faction);
        Assert.Matches(@"electronics\s+Processed\s+150 cats", Lc(system, "goods"));
        Assert.Contains("lc nodes [faction]", Lc(system));
        Assert.Equal("Logistics Core has no running world yet.", LogisticsDebug.Run(null, ["nodes"], [], Vector3.Zero, 0, _ => { }));
    }

    [Fact]
    public void Day_queues_an_advance_that_runs_every_day_and_keeps_the_economy_ahead_of_the_world_through_a_save()
    {
        var network = Network();
        var system = System(network);
        var queued = new List<SimCommand>();

        string reply = Lc(system, queued, "day", "3");
        long before = network.Economy.LastDay;
        string done = system.Advance(((LogisticsAdvance)queued.Single()).Days);

        Assert.Contains("Running 3 days", reply);
        Assert.Equal(new LogisticsAdvance(3) { Tick = 77 }, queued.Single());
        Assert.Contains("now 3 days ahead", done);
        Assert.Equal(240 + 72, network.Hour);
        Assert.Equal(72, network.Ahead);
        Assert.Equal(before + 3, network.Economy.LastDay);
        Assert.Contains("Days must be", Lc(system, "day", "31"));

        system.Step(241);
        Assert.Equal(241 + 72, network.Hour);

        using var saved = new MemoryStream();
        system.Write(saved);
        var loaded = Network();
        saved.Position = 0;
        new LogisticsSystem(loaded, new Subscriptions().ForWorld(_ => { }), _ => { }).Read(saved);
        Assert.Equal(72, loaded.Ahead);
        Assert.Equal(241 + 72, loaded.Hour);
    }

    [Fact]
    public void Buy_and_sell_queue_a_deal_for_the_first_selected_character_with_the_node_named_or_nearest()
    {
        var system = System(Network());
        var queued = new List<SimCommand>();

        string bought = Lc(system, queued, "buy", "food", "10", "rebirth");
        string sold = Lc(system, queued, "sell", "weap", "2");

        Assert.Equal("Buying 10 food from Rebirth at 10 cats each.", bought);
        Assert.Equal(new LogisticsTrade(Rebirth, G("food"), 10, true, new CharacterId(3, 1)) { Tick = 77 }, queued[0]);
        Assert.Equal(new LogisticsTrade(Farm, G("weapons"), 2, false, new CharacterId(3, 1)) { Tick = 77 }, queued[1]);
        Assert.Contains("Selling 2 weapons to Holy Farm", sold);
        Assert.Contains("No single good matches \"cheese\"", Lc(system, "buy", "cheese", "1"));
        Assert.Equal("Select the character who should buy the goods.",
            LogisticsDebug.Run(system.View, ["buy", "food", "1"], [], Vector3.Zero, 0, _ => { }));
    }

    [Fact]
    public void The_quartermaster_sells_whole_items_from_a_node_s_stock_at_the_catalogue_price_and_buys_goods_back_into_it()
    {
        var network = Network();
        network.Economy.AddGoods(Rebirth, G("food"), 20);
        var food = network.Economy.Catalog.Good(G("food"))!;
        var ration = new QuartermasterItem("ration.rec", "Ration", 0.75);

        var poor = Quartermaster.Buy(network, Rebirth, food, 10, ration, 50);
        var deal = Quartermaster.Buy(network, Rebirth, food, 10, ration, 1_000);
        var short_ = Quartermaster.Buy(network, Rebirth, food, 20, ration, 1_000);
        var back = Quartermaster.Sell(network, Rebirth, food, 4, 3);

        Assert.False(poor.Done);
        Assert.Contains("cost 98 cats; you have 50", poor.Message);
        Assert.True(deal.Done);
        Assert.Equal((13, 9.75, 98L), (deal.Items, deal.Units, deal.Cats));
        Assert.False(short_.Done);
        Assert.Contains("Rebirth holds only 10.3 food", short_.Message);
        Assert.Equal(30L, back.Cats);
        Assert.Equal(20 - 9.75 + 3, network.Economy.Amount(Rebirth, G("food")), 6);
        Assert.False(Quartermaster.Sell(network, Rebirth, food, 0, 0).Done);
        Assert.Equal((3, 2, 0), (Quartermaster.Take(5, 0.75, 2), Quartermaster.Take(2, 1, 9), Quartermaster.Take(4, 1, 0)));
    }
}
