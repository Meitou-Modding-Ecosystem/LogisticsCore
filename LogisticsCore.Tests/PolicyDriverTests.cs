using System.Numerics;
using Logistics.Core.Policy;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// The trade policy in a world (docs/logistics-core.md "Simulation"): one step a tick after each economy day, the starting stores, the save, and
/// the debug commands that show it. The real-map tests are skipped without a game install.
/// </summary>
public class PolicyDriverTests
{
    /// <summary>
    /// A system on the base game's map running the policy with raids, as a world builds it.
    /// </summary>
    static LogisticsSystem System(StockReport.RealMap map) =>
        new(map.Network, new Subscriptions().ForWorld(_ => { }), _ => { }, null,
            stores => new TradeRun(map, calibrate: false, stores, raids: true, player: null, RepeatHit.Wreck));

    /// <summary>
    /// The base game's map, as a world seeds it (with the levy defined).
    /// </summary>
    static StockReport.RealMap Map()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");
        return StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
    }

    /// <summary>
    /// Three ticks in every hour from <paramref name="from"/> to <paramref name="to"/>.
    /// </summary>
    static void Hours(LogisticsSystem system, long from, long to)
    {
        for (long hour = from; hour <= to; hour++)
        {
            for (int tick = 0; tick < 3; tick++) system.Step(hour);
        }
    }

    /// <summary>
    /// A system's save.
    /// </summary>
    static byte[] Save(LogisticsSystem system)
    {
        using var stream = new MemoryStream();
        system.Write(stream);
        return stream.ToArray();
    }

    [Fact]
    public void The_policy_runs_a_day_one_step_a_tick_after_each_economy_day_from_the_starting_stores_and_shows_its_caravans()
    {
        var map = Map();
        var system = System(map);
        system.Start(0);
        double food = map.Network.Nodes().Sum(n => map.Network.Economy.Amount(n.Id, EconomyCatalog.Food));

        system.Step(24);
        int afterOne = system.Policy!.Done;
        Hours(system, 24, 24 * 4 + 1);

        Assert.True(food > 0);
        Assert.Equal(0, afterOne);
        Assert.Equal(3, system.Policy.Done);
        Assert.Equal(map.Network.Economy.LastDay - system.Policy.FirstDay, system.Policy.Done);
        Assert.NotEmpty(system.View!.Policy!.Caravans);
        Assert.NotEmpty(system.View.Policy.Minors);
        Assert.Contains("caravans on the road", LogisticsDebug.Run(system.View, ["trade"], [], Vector3.Zero, 0, _ => { }));
        Assert.Contains("Treasury", LogisticsDebug.Run(system.View, ["minors"], [], Vector3.Zero, 0, _ => { }));
    }

    [Fact]
    public void Dependents_read_the_caravans_and_parties_on_the_road_and_hear_parties_set_out_and_caravans_taken()
    {
        var map = Map();
        var heard = new List<LogisticsEvent>();
        var subscriptions = new Subscriptions();
        subscriptions.Add("test", "test:all", 0, heard.Add);
        var system = new LogisticsSystem(map.Network, subscriptions.ForWorld(_ => { }), _ => { }, null,
            stores => new TradeRun(map, calibrate: false, stores, raids: true, player: null, RepeatHit.Wreck));
        system.Start(0);
        Hours(system, 1, 24 * 12 + 1);

        var caravans = system.Policy!.Run.RoadCaravans();
        var parties = system.Policy.Run.RoadParties();

        Assert.NotEmpty(caravans);
        Assert.Contains(caravans, c => c.From.Length > 0 && c.Stops.Count > 0 && c.Goods.Values.Sum() > 0 && c.RoadFrom is not null);
        Assert.Contains(parties, p => p.Kind == "patrol" && p.RoadFrom is not null);
        Assert.Contains(heard, e => e is PartySent { Kind: "patrol" });
        Assert.Contains(heard, e => e is CaravanTaken { By: "crime", Units: > 0 });
    }

    [Fact]
    public void A_debug_contract_hires_the_nearest_minor_raider_to_sabotage_or_blockade_a_town()
    {
        var map = Map();
        var system = System(map);
        system.Start(0);
        Hours(system, 1, 24 * 3 + 1);
        string shek = map.Network.Nodes().Select(n => n.Owner).OfType<string>().First(o => map.Db.Find(o)?.Name == "Shek Kingdom");
        string town = system.Policy!.Run.MajorNodes().First(n => system.Policy.Run.Owner(n) == shek);

        string sabotage = system.Contract(new LogisticsContract(PartyKind.Saboteur, town) { Tick = 0 });
        string blockade = system.Contract(new LogisticsContract(PartyKind.Blockader, town) { Tick = 0 });
        var parties = system.Policy.Run.View().Parties;

        Assert.Contains("march from", sabotage);
        Assert.Contains("blockade", blockade);
        Assert.Contains(parties, p => p.Kind == PartyKind.Saboteur && p.Target == town);
        Assert.Contains(parties, p => p.Kind == PartyKind.Blockader);
    }

    [Fact]
    public void A_save_made_mid_day_loads_into_a_fresh_world_and_carries_on_exactly_as_the_world_that_kept_running()
    {
        var mapA = Map();
        var kept = System(mapA);
        kept.Start(0);
        Hours(kept, 1, 24 * 3 - 1);
        kept.Step(24 * 3);
        kept.Step(24 * 3);
        byte[] saved = Save(kept);

        var mapB = Map();
        var loaded = System(mapB);
        using (var stream = new MemoryStream(saved)) loaded.Read(stream);
        loaded.Start(24 * 3);
        double foodB = mapB.Network.Economy.Amount(mapB.Network.Nodes().First().Id, EconomyCatalog.Food);
        double foodA = mapA.Network.Economy.Amount(mapA.Network.Nodes().First().Id, EconomyCatalog.Food);

        Assert.Equal(foodA, foodB, 9);
        Assert.Equal(kept.Policy!.Write().ToJsonString(), loaded.Policy!.Write().ToJsonString());

        kept.Step(24 * 3);
        loaded.Step(24 * 3);
        Hours(kept, 24 * 3 + 1, 24 * 6 + 1);
        Hours(loaded, 24 * 3 + 1, 24 * 6 + 1);

        Assert.Equal(5, loaded.Policy.Done);
        Assert.Equal(kept.Policy.Write().ToJsonString(), loaded.Policy.Write().ToJsonString());
        Assert.Equal(Save(kept), Save(loaded));
    }

    [Fact]
    public void The_policy_commands_list_caravans_raids_minors_and_squads_by_name_and_say_when_the_simulation_is_off()
    {
        var nodes = new List<DebugNode>
        {
            Node("town:1", "Stack", "uc"),
            Node("town:2", "Squin", "bandits"),
        };
        var policy = new PolicyView(12,
            [new DebugCaravan(7, "town:1", [new DebugDrop(14, "town:2", EconomyCatalog.Food, 40)])],
            [new DebugParty(3, PartyKind.Raider, "bandits", "town:1", 1_200, "town:2")],
            [new DebugRaid("town:1", 11, 1_250, true)],
            [new DebugMinor("bandits", "Dust Bandits", "town:2", 80, 5_400, 8, 6, 0)],
            [new DebugSquad("uc", "town:1", "CityGuard", false, true, 8)])
        {
            Crime = [new DebugCrime("town:2", 3_800, 3_800, 0, true), new DebugCrime("town:1", 0, 1_900, 1_900, false)],
        };
        Func<string, string> names = id => id == "uc" ? "United Cities" : id == "bandits" ? "Dust Bandits" : id;
        var view = new DebugView(12 * 24, 0, [.. EconomyCatalog.Draft18.Goods], nodes) { Policy = policy, FactionName = names };
        string Lc(DebugView v, params string[] args) => LogisticsDebug.Run(v, args, [], Vector3.Zero, 0, _ => { });

        Assert.Contains("#7 from Stack: food 40 to Squin day 14", Lc(view, "trade"));
        Assert.Contains("1 caravans on the road to or from Squin.", Lc(view, "trade", "squin"));
        Assert.Contains("day 11: Stack raided by 1,250 points, lost", Lc(view, "raids", "stack"));
        Assert.Contains("#3 Raider of Dust Bandits from Squin for Stack, 1,200 points", Lc(view, "raids"));
        Assert.Matches(@"Dust Bandits\s+Squin\s+80\s+5,400\s+8\s+6\s+0", Lc(view, "minors"));
        Assert.Contains("United Cities at Stack: CityGuard, paid, shoddy gear, 8 people", Lc(view, "squads", "united"));
        Assert.Contains("No squad belongs to \"holy\"", Lc(view, "squads", "holy"));
        Assert.Matches(@"Stack\s+0\s+1,900\s+1,900\s+50%", Lc(view, "crime"));
        Assert.Matches(@"Squin\s+yes\s+3,800\s+3,800\s+0\s+100%", Lc(view, "crime", "squin"));
        Assert.StartsWith("The trade and war simulation is off", Lc(view with { Policy = null }, "trade"));

        var queued = new List<Meitou.Simulation.SimCommand>();
        string hired = LogisticsDebug.Run(view, ["contract", "sabotage", "stack"], [], Vector3.Zero, 9, queued.Add);
        Assert.Equal("Hiring a sabotage against Stack (uc); lc raids shows the party.", hired);
        Assert.Equal(new LogisticsContract(PartyKind.Saboteur, "town:1") { Tick = 9 }, queued.Single());
        Assert.Contains("lc contract <raid", Lc(view, "contract", "bribe"));
    }

    /// <summary>
    /// A bare node for the debug view.
    /// </summary>
    static DebugNode Node(string id, string name, string owner) =>
        new(new NodeInfo(id, name, NodeKind.Ownable, NodeState.Standing, owner, [owner], null), owner, 1, null, null, id, 0, new Dictionary<string, double>(), [], [],
            0, 0, 0, false);
}
