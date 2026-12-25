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
    public void Dependents_read_town_and_faction_hunger_apart_and_hear_a_town_start_starving()
    {
        var map = Map();
        var heard = new List<LogisticsEvent>();
        var system = Ran(map, 1, heard);
        var run = system.Policy!.Run;
        string faction = run.Majors.First(f => run.FactionNodes(f).Count(n => run.Home(n) == n) > 2);
        string town = run.FactionNodes(faction).First(n => run.Home(n) == n);

        // A week of the town going hungry, booked to no faction so that its own faction's record stays as it ate.
        for (int day = run.Today + 1; day <= run.Today + Hunger.Days; day++) run.Hunger.Ate(town, "nobody", day, need: 1e6, eaten: 0);
        Hours(system, 24 * 2 + 1, 24 * 3 + 1);

        var hunger = run.FactionHungerOf(faction);
        Assert.True(run.TownHungerOf(town).Starving);
        Assert.False(hunger.Starving);
        Assert.Contains(town, hunger.StarvingTowns);
        Assert.Contains(heard, e => e is TownHungerChanged { Starving: true } c && c.NodeId == town);
        Assert.All(run.FactionNodes(faction).Select(run.TownHungerOf), t => Assert.Equal(t.Fed < Hunger.TownStarvingFed, t.Starving));
    }

    [Fact]
    public void A_faction_guards_a_town_that_could_flip_with_defenders_from_its_nearest_fed_town_and_takes_them_home_once_it_is_fed()
    {
        var system = Ran(Map(), 1, []);
        var run = system.Policy!.Run;
        string town = HungryTown(run), faction = run.Owner(town)!;
        var before = DefenderIds(run, town);

        Starve(run, town);
        run.Raids!.LostRaid(town, run.Today);
        Hours(system, 24 * 2 + 1, 24 * 3 + 1);

        var lent = DefenderIds(run, town).Except(before).ToList();
        Assert.True(run.Raids.CouldFlip(town, run.Today + 1));
        Assert.NotEmpty(lent);
        var squad = lent.Select(id => run.Network.Squads.Find(id)!).ToList();
        var role = DefenceSquads.RoleOf(squad[0].SquadType)!.Value;
        Assert.Equal(SquadRoles.Spec(role).Heads, lent.Count);
        Assert.All(squad, p => Assert.Equal(role, DefenceSquads.RoleOf(p.SquadType)));
        var donor = run.StockNodes().Single(n => n != town && run.Defenders.Lent(n, lent));
        Assert.Equal(faction, run.Owner(donor));
        Assert.True(Count(run, donor, role) >= SquadRoles.Spec(role).Heads, "the donor keeps a squad of the role it lent");

        for (int day = run.Today + 1; day <= run.Today + Hunger.Days; day++) run.Hunger.Ate(town, "nobody", day, need: 1, eaten: 1e6);
        Hours(system, 24 * 3 + 1, 24 * 4 + 1);

        Assert.All(lent, id => Assert.Equal(donor, run.Network.Squads.Find(id)!.NodeId));
        Assert.Empty(run.Defenders.LentOut());
    }

    [Fact]
    public void A_starving_town_s_food_is_shipped_before_any_other_want()
    {
        long Fed(bool starving)
        {
            var system = Ran(Map(), 1, []);
            var run = system.Policy!.Run;
            string town = HungryTown(run);
            if (starving) Starve(run, town);
            foreach (string n in run.StockNodes()) run.Network.Economy.TakeGoods(n, EconomyCatalog.Food, run.Network.Economy.Amount(n, EconomyCatalog.Food) * 0.9);
            Hours(system, 24 * 2 + 1, 24 * 3 + 1);
            return (long)Math.Round(run.Network.Economy.Amount(town, EconomyCatalog.Food) + run.Inbound(town, EconomyCatalog.Food));
        }

        long starving = Fed(starving: true), fed = Fed(starving: false);
        Assert.True(starving > fed, $"a starving town is sent {starving} food, as a fed one {fed}");
    }

    [Fact]
    public void A_siege_the_defenders_cannot_break_idles_the_town_s_food_deposits_ships_it_nothing_and_leaves_it_able_to_flip()
    {
        var system = Ran(Map(), 1, []);
        var run = system.Policy!.Run;
        string town = HungryTown(run);
        Starve(run, town);
        foreach (string n in run.StockNodes()) run.Network.Economy.TakeGoods(n, EconomyCatalog.Food, run.Network.Economy.Amount(n, EconomyCatalog.Food) * 0.9);
        double inbound = run.Inbound(town, EconomyCatalog.Food);

        run.Raids!.LaySiege(town, 1e12, run.Today);
        Hours(system, 24 * 2 + 1, 24 * 3 + 1);

        Assert.True(run.Raids.Besieged(town));
        Assert.True(run.Inbound(town, EconomyCatalog.Food) <= inbound, "nothing new is shipped to a besieged town");
        var farms = run.MajorNodes().Where(n => run.Home(n) == town && run.Network.Economy.Deposits(n).Any(d => d.Good == EconomyCatalog.Food)).ToList();
        Assert.All(farms, n => Assert.True(run.Raids.Failed(n, EconomyCatalog.Food, run.Today)));
        Assert.True(run.Raids.CouldFlip(town, run.Today));
        Assert.Equal(1, run.Raids.Of(run.Owner(town)!).Sieges);
        Assert.True(run.Raids.Of(run.Owner(town)!).SiegeDays >= 1);
    }

    [Fact]
    public void Defenders_who_beat_off_a_siege_end_it_and_their_town_ships_and_digs_again()
    {
        var system = Ran(Map(), 1, []);
        var run = system.Policy!.Run;
        string town = HungryTown(run);

        run.Raids!.LaySiege(town, 0, run.Today);
        Hours(system, 24 * 2 + 1, 24 * 3 + 1);

        Assert.False(run.Raids.Besieged(town));
        Assert.Equal(1, run.Raids.Of(run.Owner(town)!).SiegesBroken);
        Assert.Equal(0, run.Raids.Of(run.Owner(town)!).SiegeDays);
    }

    /// <summary>
    /// The stock town the policy's first faction with more than two towns feeds first.
    /// </summary>
    static string HungryTown(TradeRun run) =>
        run.StockNodes().First(t => run.Owner(t) is { } f && run.Majors.Contains(f) && run.StockNodes().Count(n => run.Owner(n) == f) > 2);

    /// <summary>
    /// Books a week of <paramref name="town"/> eating nothing, to no faction so its own faction's record stays as it ate.
    /// </summary>
    static void Starve(TradeRun run, string town)
    {
        for (int day = run.Today + 1; day <= run.Today + Hunger.Days; day++) run.Hunger.Ate(town, "nobody", day, need: 1e6, eaten: 0);
    }

    /// <summary>
    /// The ids of a town's defenders.
    /// </summary>
    static HashSet<long> DefenderIds(TradeRun run, string town) =>
        [.. run.Network.Squads.People(town).Where(p => DefenceSquads.RoleOf(p.SquadType) is not null).Select(p => p.Id)];

    /// <summary>
    /// A town's ready defenders of a role.
    /// </summary>
    static int Count(TradeRun run, string town, SquadRole role) =>
        run.Network.Squads.People(town).Count(p => p.State == PersonState.Ready && DefenceSquads.RoleOf(p.SquadType) == role);

    /// <summary>
    /// A system that has run <paramref name="days"/> days with raids, its events heard into <paramref name="heard"/>.
    /// </summary>
    static LogisticsSystem Ran(StockReport.RealMap map, int days, List<LogisticsEvent> heard)
    {
        var subscriptions = new Subscriptions();
        subscriptions.Add("test", "test:all", 0, heard.Add);
        var system = new LogisticsSystem(map.Network, subscriptions.ForWorld(_ => { }), _ => { }, null,
            stores => new TradeRun(map, calibrate: false, stores, raids: true, player: null, RepeatHit.Wreck));
        system.Start(0);
        Hours(system, 1, 24 * days + 1);
        return system;
    }

    [Fact]
    public void A_dependent_fields_a_caravan_or_party_once_and_its_record_says_who_and_how_far_along_its_road()
    {
        var run = Ran(Map(), 12, []).Policy!.Run;
        var caravan = run.RoadCaravans().First(c => c.RoadFrom is not null);
        var party = run.RoadParties().First(p => p.RoadFrom is not null);

        var first = run.Field(RoadUnit.Caravan, caravan.Trip, "war.orchestration", fielded: true);
        var again = run.Field(RoadUnit.Caravan, caravan.Trip, "war.orchestration", fielded: true);
        var other = run.Field(RoadUnit.Caravan, caravan.Trip, "dustlife", fielded: true);
        var partyField = run.Field(RoadUnit.Party, party.Id, "war.orchestration", fielded: true);
        var gone = run.Field(RoadUnit.Party, -1, "war.orchestration", fielded: true);

        Assert.Equal(RoadResult.Done, first);
        Assert.Equal(RoadResult.NoChange, again);
        Assert.Equal(RoadResult.FieldedElsewhere, other);
        Assert.Equal(RoadResult.Done, partyField);
        Assert.Equal(RoadResult.NotOnRoad, gone);
        Assert.Equal("war.orchestration", run.RoadCaravans().Single(c => c.Trip == caravan.Trip).FieldedBy);
        Assert.Equal("war.orchestration", run.RoadParties().Single(p => p.Id == party.Id).FieldedBy);
        Assert.All(run.RoadCaravans(), c => Assert.InRange(c.Along, 0, 1));
        Assert.All(run.RoadParties(), p => Assert.InRange(p.Along, 0, 1));
        Assert.All(run.RoadCaravans().Where(c => c.Toward is not null), c => Assert.Contains(c.Toward, new[] { c.RoadFrom, c.RoadTo }));
        Assert.Contains(run.RoadCaravans(), c => c.Toward is not null);

        Assert.Equal(RoadResult.Done, run.Field(RoadUnit.Caravan, caravan.Trip, "war.orchestration", fielded: false));
        Assert.Null(run.RoadCaravans().Single(c => c.Trip == caravan.Trip).FieldedBy);
    }

    [Fact]
    public void Settling_a_fielded_caravan_cuts_its_guard_and_goods_and_with_no_guard_left_it_is_taken_by_the_player()
    {
        var heard = new List<LogisticsEvent>();
        var system = Ran(Map(), 12, heard);
        var run = system.Policy!.Run;
        var caravans = run.RoadCaravans().Where(c => c.RoadFrom is not null && c.Goods.Values.Sum() > 0).Take(2).ToList();
        var (hurt, taken) = (caravans[0], caravans[1]);
        var half = hurt.Goods.ToDictionary(g => g.Key, g => g.Value / 2);

        var unfielded = run.SettleCaravan(hurt.Trip, "war.orchestration", 0.5, half, null);
        run.Field(RoadUnit.Caravan, hurt.Trip, "war.orchestration", fielded: true);
        run.Field(RoadUnit.Caravan, taken.Trip, "war.orchestration", fielded: true);
        var settled = run.SettleCaravan(hurt.Trip, "war.orchestration", 0.5, half, null);
        var lost = run.SettleCaravan(taken.Trip, "war.orchestration", 0, new Dictionary<string, double>(), null);
        var after = run.RoadCaravans().Single(c => c.Trip == hurt.Trip);
        Hours(system, 24 * 12 + 2, 24 * 12 + 2);

        Assert.Equal(RoadResult.NotFielded, unfielded);
        Assert.Equal(RoadResult.Done, settled);
        Assert.Equal(RoadResult.Done, lost);
        Assert.Equal(hurt.Guard / 2, after.Guard, 6);
        Assert.Equal(hurt.Goods.Values.Sum() / 2, after.Goods.Values.Sum(), 6);
        Assert.DoesNotContain(run.RoadCaravans(), c => c.Trip == taken.Trip);
        Assert.Contains(heard, e => e is CaravanTaken { By: "player" } t && t.Trip == taken.Trip);
    }

    [Fact]
    public void Settling_a_fielded_party_cuts_its_points_and_with_none_left_it_leaves_the_road()
    {
        var run = Ran(Map(), 12, []).Policy!.Run;
        var parties = run.RoadParties().Where(p => p.RoadFrom is not null).Take(2).ToList();
        run.Field(RoadUnit.Party, parties[0].Id, "war.orchestration", fielded: true);
        run.Field(RoadUnit.Party, parties[1].Id, "war.orchestration", fielded: true);

        var hurt = run.SettleParty(parties[0].Id, "war.orchestration", 0.25);
        var beaten = run.SettleParty(parties[1].Id, "war.orchestration", 0);

        Assert.Equal(RoadResult.Done, hurt);
        Assert.Equal(RoadResult.Done, beaten);
        Assert.Equal(parties[0].Points / 4, run.RoadParties().Single(p => p.Id == parties[0].Id).Points, 6);
        Assert.DoesNotContain(run.RoadParties(), p => p.Id == parties[1].Id);
    }

    [Fact]
    public void The_simulation_never_takes_a_fielded_caravan_and_the_flag_survives_a_save()
    {
        var system = Ran(Map(), 12, []);
        var fielded = system.Policy!.Run.RoadCaravans().Select(c => c.Trip).ToHashSet();
        foreach (long trip in fielded) system.Policy.Run.Field(RoadUnit.Caravan, trip, "war.orchestration", fielded: true);
        byte[] saved = Save(system);

        var mapB = Map();
        var heard = new List<LogisticsEvent>();
        var subscriptions = new Subscriptions();
        subscriptions.Add("test", "test:all", 0, heard.Add);
        var loaded = new LogisticsSystem(mapB.Network, subscriptions.ForWorld(_ => { }), _ => { }, null,
            stores => new TradeRun(mapB, calibrate: false, stores, raids: true, player: null, RepeatHit.Wreck));
        using (var stream = new MemoryStream(saved)) loaded.Read(stream);
        loaded.Start(24 * 12 + 1);
        var still = loaded.Policy!.Run.RoadCaravans().Where(c => fielded.Contains(c.Trip)).ToList();
        Hours(loaded, 24 * 12 + 2, 24 * 20 + 1);

        Assert.NotEmpty(fielded);
        Assert.Equal(fielded.Count, still.Count);
        Assert.All(still, c => Assert.Equal("war.orchestration", c.FieldedBy));
        Assert.DoesNotContain(heard, e => e is CaravanTaken t && fielded.Contains(t.Trip));
    }

    /// <summary>
    /// A system 3 days in with a contractor raid bought against a Shek Kingdom town and fielded by War Orchestration: the system, the town and the
    /// party.
    /// </summary>
    static (LogisticsSystem System, string Town, RoadParty Party) FieldedRaid(StockReport.RealMap map)
    {
        var system = Ran(map, 3, []);
        string shek = map.Network.Nodes().Select(n => n.Owner).OfType<string>().First(o => map.Db.Find(o)?.Name == "Shek Kingdom");
        string town = system.Policy!.Run.MajorNodes().First(n => system.Policy.Run.Owner(n) == shek);
        system.Contract(new LogisticsContract(PartyKind.Contractor, town) { Tick = 0 });
        var party = system.Policy.Run.RoadParties().Single(p => p.Kind == "contractor" && p.Target == town);
        Assert.Equal(RoadResult.Done, system.Policy.Run.Field(RoadUnit.Party, party.Id, "war.orchestration", fielded: true));
        return (system, town, party);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_fielded_raid_waits_at_its_target_until_settled_and_comes_out_as_fought_in_the_world(bool won)
    {
        var (system, town, party) = FieldedRaid(Map());

        Hours(system, 24 * 3 + 2, 24 * 12 + 1);
        var waiting = system.Policy!.Run.RoadParties().SingleOrDefault(p => p.Id == party.Id);
        bool Ours(DebugRaid r) => r.Node == town && r.Points == party.Points && r.Day == system.Policy!.Run.View().Day;
        bool judgedEarly = system.Policy.Run.View().Raids.Any(r => r.Node == town && r.Points == party.Points);
        var settled = system.Policy.Run.SettleRaid(party.Id, "war.orchestration", won);
        var raid = system.Policy.Run.View().Raids.Single(Ours);

        Assert.NotNull(waiting);
        Assert.Equal("war.orchestration", waiting.FieldedBy);
        Assert.False(judgedEarly);
        Assert.Equal(RoadResult.Done, settled);
        Assert.Equal(won, raid.Lost);
        Assert.DoesNotContain(system.Policy.Run.RoadParties(), p => p.Id == party.Id);
        Assert.Equal(RoadResult.NotOnRoad, system.Policy.Run.SettleRaid(party.Id, "war.orchestration", won));
    }

    [Fact]
    public void A_fielded_raid_handed_back_after_its_arrival_day_is_judged_by_the_simulation_the_next_day()
    {
        var (system, town, party) = FieldedRaid(Map());
        Hours(system, 24 * 3 + 2, 24 * 12 + 1);

        system.Policy!.Run.Field(RoadUnit.Party, party.Id, "war.orchestration", fielded: false);
        Hours(system, 24 * 12 + 2, 24 * 13 + 2);

        Assert.DoesNotContain(system.Policy.Run.RoadParties(), p => p.Id == party.Id);
        Assert.Contains(system.Policy.Run.View().Raids, r => r.Node == town && r.Points == party.Points);
    }

    [Fact]
    public void A_party_never_attacks_its_own_factions_caravans_and_nothing_off_the_road()
    {
        var run = Ran(Map(), 12, []).Policy!.Run;
        var caravans = run.RoadCaravans();
        var parties = run.RoadParties();

        Assert.All(parties.SelectMany(p => caravans.Where(c => c.Faction == p.Faction).Select(c => (p, c))),
            pair => Assert.False(run.Attacks(pair.p.Id, pair.c.Trip)));
        Assert.False(run.Attacks(-1, caravans[0].Trip));
        Assert.False(run.Attacks(parties[0].Id, -1));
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
