using System.Text.Json.Nodes;
using Meitou.Data.Gameplay;
using Meitou.Simulation;

namespace Logistics.Core.Tests;

/// <summary>
/// The economy (docs/economy.md, LogisticsCore #47): Draft 18 goods and facility types, the vanilla deposit table and the default facility seeding,
/// the dependents' economy registrations, daily production, workers, weekly upkeep, building, wrecks, conversions, the faction factor, bans, the
/// hash and the save. Rebirth (slavers) digs iron and stone; the Holy Farm grows grain and fibre; the fort is the Holy Nation's military base;
/// Shark (swampers) grows hemp and grain; Grayflayer (Holy Nation) grows hemp, and the Holy Nation bans hashish. The bandits' camp digs nothing.
/// </summary>
public class EconomyTests
{
    const string Holy = "hn-f", Slavers = "sl-f", Swamp = "swamp-f";
    const string Rebirth = "town:1-test", Farm = "town:2-test", Fort = "town:3-test", Shark = "town:4-test", Grayflayer = "town:5-test";
    const string Den = "town:6-test", Camp = "town:7-test";

    static readonly NodeSeed[] Seeds =
    [
        new(Rebirth, "Rebirth", NodeKind.Ownable, Slavers, [Slavers, Holy], TownType.Town, "rebirth.rec"),
        new(Farm, "Holy Farm", NodeKind.Ownable, Holy, [Holy, Slavers], TownType.Village, "farm.rec"),
        new(Fort, "Holy Fort", NodeKind.Ownable, Holy, [Holy, Slavers], TownType.Military, "fort.rec"),
        new(Shark, "Shark", NodeKind.Ownable, Swamp, [Swamp, Holy], TownType.Town, "shark.rec"),
        new(Grayflayer, "Grayflayer Village", NodeKind.Ownable, Holy, [Holy, Swamp], TownType.Village, "grayflayer.rec"),
        new(Den, "Beak Den", NodeKind.Destroyable, null, [], TownType.Nest, "den.rec"),
        new(Camp, "Bandit Camp", NodeKind.Ownable, "bandit-f", ["bandit-f"], TownType.Outpost, "camp.rec"),
    ];

    /// <summary>
    /// The towns' deposits, by TOWN record.
    /// </summary>
    static readonly Dictionary<string, IReadOnlyList<string>> Deposits = new()
    {
        ["rebirth.rec"] = [G("iron"), G("stone")],
        ["farm.rec"] = [G("grain"), G("fibre")],
        ["shark.rec"] = [G("hemp"), G("grain")],
        ["grayflayer.rec"] = [G("hemp")],
    };

    static readonly Dictionary<string, IReadOnlySet<string>> Bans = new() { [Holy] = new HashSet<string> { G("hashish") } };

    static string G(string name) => EconomyCatalog.Id(name);

    static EconomySetup Setup(EconomyRules? rules = null, List<string>? log = null) =>
        EconomySetup.Build(Seeds, EconomyCatalog.Draft18, Deposits, Bans, rules ?? new EconomyRules(), m => log?.Add(m));

    static LogisticsNetwork Network(EconomySetup? setup = null, long hour = 240) =>
        new(Seeds, new OwnerRules(), hour, _ => { }, economy: setup ?? Setup());

    static ulong Hash(LogisticsNetwork n)
    {
        var hasher = new StateHasher();
        n.Hash(ref hasher);
        return hasher.Value;
    }

    static string[] Types(LogisticsNetwork n, string node) => [.. n.Economy.Facilities(node).Select(f => f.Type)];

    static FacilityInfo Only(LogisticsNetwork n, string node, string type) => n.Economy.Facilities(node).Single(f => f.Type == G(type));

    [Fact]
    public void Draft_18_plus_has_nineteen_goods_with_metal_plating_and_processed_electronics_and_the_chain_rule_keeps_links_of_one_chain_apart()
    {
        var catalog = EconomyCatalog.Draft18;

        Assert.Equal(19, catalog.Goods.Count);
        Assert.Equal(10, catalog.Facilities.Count);
        Assert.Equal(150, catalog.Good(G("electronics"))!.Cats);
        Assert.Equal(GoodTier.Processed, catalog.Good(G("electronics"))!.Tier);
        Assert.Equal(G("plating"), catalog.Facility(G("refinery"))!.Output);
        Assert.Null(catalog.Good("vanilla:steel"));
        Assert.False(catalog.ChainAllows([G("refinery")], G("smithy")));
        Assert.False(catalog.ChainAllows([G("armoury")], G("loom")));
        Assert.True(catalog.ChainAllows([G("kitchen")], G("brewery")));
        Assert.True(catalog.ChainAllows([G("smithy")], G("armoury")));
        Assert.Equal([3, 2, 1, 1, 0, 0], new TownType?[] { TownType.Town, TownType.Military, TownType.Village, TownType.Prison, TownType.Ruins, null }
            .Select(EconomyCatalog.SlotsOf));
    }

    [Fact]
    public void A_weapon_takes_0_9_plating_and_0_45_fabric_and_an_armour_0_9_of_each()
    {
        static IEnumerable<(string, double)> Inputs(string type) =>
            EconomyCatalog.Draft18.Facility(G(type))!.Inputs.Select(i => (i.Options[0].Good, i.Options[0].PerOutput));

        Assert.Equal([(G("plating"), 0.9), (G("fabric"), 0.45)], Inputs("smithy"));
        Assert.Equal([(G("plating"), 0.9), (G("fabric"), 0.9)], Inputs("armoury"));
    }

    [Fact]
    public void Towns_get_their_deposits_by_name_and_facilities_that_work_them_and_each_producing_faction_gets_arms_work_where_it_fits()
    {
        var network = Network();
        var economy = network.Economy;

        Assert.Equal([new Deposit(G("iron"), EconomyCatalog.MineYield), new Deposit(G("stone"), EconomyCatalog.MineYield)], economy.Deposits(Rebirth));
        Assert.Equal([G("refinery"), G("mill"), G("clinic")], Types(network, Rebirth));
        Assert.Equal([G("kitchen")], Types(network, Farm));
        Assert.Equal([G("smithy"), G("armoury")], Types(network, Fort));
        Assert.Equal([G("kitchen"), G("brewery"), G("loom")], Types(network, Shark));
        Assert.Equal([G("loom")], Types(network, Grayflayer));
        Assert.Empty(economy.Deposits(Den));
        Assert.Empty(economy.Facilities(Camp));
        Assert.Equal(1, economy.Slots(Camp));
        Assert.All(economy.Facilities(Rebirth), f => Assert.Equal((FacilityState.Working, 2), (f.State, f.WorkersReady)));
    }

    [Fact]
    public void A_dependents_deposits_and_facility_lists_replace_the_defaults_and_what_breaks_the_rules_is_logged_and_left_out()
    {
        var rules = new EconomyRules();
        rules.SetDeposit("a.mod", Farm, G("fibre"), 0);
        rules.SetDeposit("a.mod", Fort, G("copper"), 2);
        rules.SetDeposit("a.mod", "town:missing", G("copper"), 2);
        rules.SetFacilities("a.mod", Rebirth, [G("refinery"), G("smithy"), G("nothing"), G("mill"), G("workshop"), G("loom")]);
        var log = new List<string>();

        var network = Network(Setup(rules, log));

        Assert.Equal([new Deposit(G("grain"), EconomyCatalog.FoodYield)], network.Economy.Deposits(Farm));
        Assert.Equal([new Deposit(G("copper"), 2)], network.Economy.Deposits(Fort));
        Assert.Equal([G("refinery"), G("mill"), G("workshop")], Types(network, Rebirth));
        Assert.Contains(log, m => m.Contains("smithy at town:1-test left out: the chain rule"));
        Assert.Contains(log, m => m.Contains("nothing at town:1-test left out: no such facility type"));
        Assert.Contains(log, m => m.Contains("loom at town:1-test left out: no free slot"));
        Assert.Contains(log, m => m.Contains("town:missing"));
        rules.Freeze();
        Assert.Throws<InvalidOperationException>(() => rules.SetDeposit("a.mod", Farm, G("grain"), 1));
    }

    [Fact]
    public void A_food_factor_scales_its_owners_food_deposits_only()
    {
        var factors = new Dictionary<string, double> { [Holy] = 0.5 };

        var setup = EconomySetup.Build(Seeds, EconomyCatalog.Draft18, Deposits, Bans, new EconomyRules(), _ => { }, null, factors);
        var network = Network(setup);

        Assert.Contains(new Deposit(G("grain"), EconomyCatalog.FoodYield / 2), network.Economy.Deposits(Farm));
        Assert.Contains(new Deposit(G("fibre"), EconomyCatalog.FarmYield), network.Economy.Deposits(Farm));
        Assert.Contains(new Deposit(G("grain"), EconomyCatalog.FoodYield), network.Economy.Deposits(Shark));
    }

    [Fact]
    public void A_raw_factor_scales_its_owners_other_deposits_only()
    {
        var raw = new Dictionary<string, double> { [Holy] = 0.5 };

        var setup = EconomySetup.Build(Seeds, EconomyCatalog.Draft18, Deposits, Bans, new EconomyRules(), _ => { }, null, null, raw);
        var network = Network(setup);

        Assert.Contains(new Deposit(G("grain"), EconomyCatalog.FoodYield), network.Economy.Deposits(Farm));
        Assert.Contains(new Deposit(G("fibre"), EconomyCatalog.FarmYield / 2), network.Economy.Deposits(Farm));
        Assert.Contains(new Deposit(G("hemp"), EconomyCatalog.FarmYield / 2), network.Economy.Deposits(Grayflayer));
        Assert.Contains(new Deposit(G("hemp"), EconomyCatalog.FarmYield), network.Economy.Deposits(Shark));
    }

    [Fact]
    public void A_slot_table_by_town_record_and_a_dependents_slot_counts_replace_the_kind_of_towns_and_seeding_fills_them()
    {
        var rules = new EconomyRules();
        rules.SetSlots("a.mod", Camp, 0);
        rules.SetSlots("a.mod", Fort, 3);
        rules.SetSlots("a.mod", "town:missing", 2);
        var log = new List<string>();
        var byTown = new Dictionary<string, int> { ["farm.rec"] = 2, ["camp.rec"] = 4 };

        var setup = EconomySetup.Build(Seeds, EconomyCatalog.Draft18, Deposits, Bans, rules, log.Add, byTown);
        var network = Network(setup);

        Assert.Equal(2, network.Economy.Slots(Farm));
        Assert.Equal([G("kitchen"), G("brewery")], Types(network, Farm));
        Assert.Equal(0, network.Economy.Slots(Camp));
        Assert.Equal(3, network.Economy.Slots(Fort));
        Assert.Equal(3, network.Economy.Slots(Rebirth));
        Assert.Contains(log, m => m.Contains("slots for town:missing ignored"));
        rules.Freeze();
        Assert.Throws<InvalidOperationException>(() => rules.SetSlots("a.mod", Farm, 1));
    }

    [Fact]
    public void The_vanilla_slot_table_gives_each_listed_town_a_count()
    {
        Assert.Equal(4, VanillaEconomy.SlotsByTown["96293-Dialogue.mod"]); // Western Hive
        Assert.Equal(4, VanillaEconomy.SlotsByTown["1533962-__SE world states.mod"]); // Distant Hive Village
        Assert.Equal(3, VanillaEconomy.SlotsByTown["50992-rebirth.mod"]); // Shek Ruins
        Assert.Equal(3, VanillaEconomy.SlotsByTown["51383-rebirth.mod"]); // Swamped Lab
        Assert.All(VanillaEconomy.SlotsByTown.Values, v => Assert.InRange(v, 0, 4));
    }

    [Fact]
    public void Each_day_deposits_fill_the_stock_and_facilities_turn_inputs_into_output_up_to_their_cap()
    {
        var network = Network();

        network.AdvanceTo(264);

        var farm = network.Economy.Goods(Farm);
        Assert.Equal(EconomyCatalog.KitchenCap, farm[G("food")]);
        Assert.Equal(EconomyCatalog.FarmYield, farm[G("fibre")]);
        Assert.Equal(EconomyCatalog.FoodYield - 2 * EconomyCatalog.KitchenCap, farm[G("grain")]);
        Assert.True(farm[G("grain")] > 0, "a kitchen leaves part of its grain deposit for breweries");
        Assert.Equal(EconomyCatalog.KitchenCap, Only(network, Farm, "kitchen").MadeToday);
        Assert.Equal(EconomyCatalog.MineYield, network.Economy.Goods(Rebirth)[G("plating")]);
    }

    [Fact]
    public void A_kitchen_eats_its_options_in_order_and_stops_at_its_cap()
    {
        var rules = new EconomyRules();
        rules.SetDeposit("a.mod", Farm, G("grain"), 10);
        var network = Network(Setup(rules), hour: 230);
        network.Economy.AddGoods(Farm, G("produce"), 10);
        network.Economy.AddGoods(Farm, G("meat"), 100);

        network.AdvanceTo(240);

        var farm = network.Economy.Goods(Farm);
        Assert.Equal(EconomyCatalog.KitchenCap, farm[G("food")]);
        Assert.False(farm.ContainsKey(G("grain")));
        Assert.False(farm.ContainsKey(G("produce")));
        Assert.Equal(100 - (EconomyCatalog.KitchenCap - 5 - 4), farm[G("meat")]);
    }

    [Fact]
    public void Workers_out_cut_output_and_killed_ones_come_back_after_two_days_for_food_from_the_stock()
    {
        var network = Network();
        long kitchen = Only(network, Farm, "kitchen").Id;
        network.Economy.AddGoods(Farm, G("grain"), 1000);

        Assert.Equal(EconomyResult.Done, network.Economy.HitWorkers(kitchen, knockOut: 1, hours: 30, kill: 1));
        Assert.Equal(EconomyResult.NoChange, network.Economy.HitWorkers(kitchen, 1, 30, 1));
        network.AdvanceTo(264);
        Assert.Equal(0, Only(network, Farm, "kitchen").MadeToday);

        network.AdvanceTo(288);
        Assert.Equal(EconomyCatalog.KitchenCap / 2, Only(network, Farm, "kitchen").MadeToday);
        Assert.Contains(network.Pending, e => e is WorkerBack { Replaced: false });

        network.AdvanceTo(312);
        Assert.Contains(network.Pending, e => e is WorkerBack { Replaced: true });
        Assert.Equal(EconomyCatalog.KitchenCap, Only(network, Farm, "kitchen").MadeToday);
        Assert.Equal(EconomyCatalog.KitchenCap * 1.5 - EconomyCatalog.ReplacementFood, network.Economy.Goods(Farm)[G("food")]);
    }

    [Fact]
    public void Unpaid_upkeep_halves_output_until_paid_a_processed_good_maker_pays_electronics_too_and_kitchens_and_breweries_pay_none()
    {
        var network = Network(Setup(), hour: 7 * 24 - 1);
        network.Economy.AddGoods(Rebirth, G("iron"), 300);

        network.AdvanceTo(7 * 24);

        Assert.True(Only(network, Rebirth, "refinery").Neglected);
        Assert.False(Only(network, Farm, "kitchen").Neglected);
        Assert.Contains(network.Pending, e => e is UpkeepMissed { NodeId: Rebirth, Good: "vanilla:bmat", Short: EconomyCatalog.UpkeepBmat });
        Assert.Contains(network.Pending, e => e is UpkeepMissed
        {
            NodeId: Rebirth,
            Good: "vanilla:electronics",
            Short: EconomyCatalog.UpkeepElectronics,
        });
        network.AdvanceTo(8 * 24);
        Assert.Equal(5, Only(network, Rebirth, "refinery").MadeToday);

        network.Economy.AddGoods(Rebirth, G("bmat"), 100);
        network.AdvanceTo(14 * 24);
        Assert.True(Only(network, Rebirth, "refinery").Neglected);

        network.Economy.AddGoods(Rebirth, G("electronics"), 1);
        network.AdvanceTo(21 * 24);
        Assert.False(Only(network, Rebirth, "refinery").Neglected);
        Assert.False(network.Economy.Goods(Rebirth).ContainsKey(G("electronics")));
        network.AdvanceTo(22 * 24);
        Assert.Equal(10, Only(network, Rebirth, "refinery").MadeToday);
    }

    [Fact]
    public void A_new_facility_needs_a_slot_the_chain_rule_and_its_goods_and_opens_after_its_build_days()
    {
        var network = Network();
        var economy = network.Economy;

        Assert.Equal(EconomyResult.NoSlot, economy.QueueFacility(Rebirth, G("workshop")));
        Assert.Equal(EconomyResult.NoSlot, economy.QueueFacility(Fort, G("kitchen")));
        Assert.Equal(EconomyResult.Done, economy.RemoveFacility(Only(network, Grayflayer, "loom").Id));
        Assert.Equal(EconomyResult.Banned, economy.QueueFacility(Grayflayer, G("dryshed")));
        Assert.Equal(EconomyResult.NotEnoughGoods, economy.QueueFacility(Grayflayer, G("clinic")));

        economy.AddGoods(Grayflayer, G("bmat"), 20);
        economy.AddGoods(Grayflayer, G("plating"), 10);
        Assert.Equal(EconomyResult.Done, economy.QueueFacility(Grayflayer, G("clinic")));

        var clinic = Only(network, Grayflayer, "clinic");
        Assert.Equal(FacilityState.Building, clinic.State);
        Assert.InRange(clinic.ReadyAtHour!.Value - 240, 7 * 24, 14 * 24);
        Assert.Empty(economy.Goods(Grayflayer));
        network.AdvanceTo(clinic.ReadyAtHour.Value);
        Assert.Equal(FacilityState.Working, Only(network, Grayflayer, "clinic").State);
        Assert.Contains(network.Pending, e => e is FacilityReady { NodeId: Grayflayer });
    }

    [Fact]
    public void A_facility_that_makes_a_processed_good_takes_two_electronics_to_build_or_convert_to_and_others_take_none()
    {
        var network = Network();
        var economy = network.Economy;
        Assert.Equal(EconomyResult.Done, economy.RemoveFacility(Only(network, Grayflayer, "loom").Id));

        economy.AddGoods(Grayflayer, G("bmat"), 20);
        economy.AddGoods(Grayflayer, G("plating"), 10);
        Assert.Equal(EconomyResult.NotEnoughGoods, economy.QueueFacility(Grayflayer, G("loom")));
        economy.AddGoods(Grayflayer, G("electronics"), EconomyCatalog.ProcessedElectronics);
        Assert.Equal(EconomyResult.Done, economy.QueueFacility(Grayflayer, G("loom")));
        Assert.Empty(economy.Goods(Grayflayer));

        long kitchen = Only(network, Farm, "kitchen").Id;
        economy.AddGoods(Farm, G("bmat"), 10);
        economy.AddGoods(Farm, G("plating"), 5);
        Assert.Equal(EconomyResult.Done, economy.ConvertFacility(kitchen, G("brewery")));
        network.AdvanceTo(economy.FindFacility(kitchen)!.ReadyAtHour!.Value);

        economy.AddGoods(Farm, G("bmat"), 10);
        economy.AddGoods(Farm, G("plating"), 5);
        Assert.Equal(EconomyResult.NotEnoughGoods, economy.ConvertFacility(kitchen, G("kitchen")));
        economy.AddGoods(Farm, G("electronics"), EconomyCatalog.ProcessedElectronics);
        Assert.Equal(EconomyResult.Done, economy.ConvertFacility(kitchen, G("kitchen")));
        Assert.False(economy.Goods(Farm).ContainsKey(G("electronics")));
        Assert.Equal(new BuildCost(20, 10, 7, 14), EconomyCatalog.Draft18.BuildFor(G("smithy")));
    }

    [Fact]
    public void A_wrecked_facility_makes_nothing_until_rebuilt_in_place_and_a_conversion_changes_its_type_when_done()
    {
        var network = Network();
        var economy = network.Economy;
        long kitchen = Only(network, Farm, "kitchen").Id;

        Assert.Equal(EconomyResult.Done, economy.WreckFacility(kitchen));
        Assert.Equal(EconomyResult.WrongState, economy.ConvertFacility(kitchen, G("brewery")));
        network.AdvanceTo(264);
        Assert.False(economy.Goods(Farm).ContainsKey(G("food")));

        Assert.Equal(EconomyResult.NotEnoughGoods, economy.RebuildFacility(kitchen));
        economy.AddGoods(Farm, G("food"), 30);
        economy.AddGoods(Farm, G("bmat"), 10);
        economy.AddGoods(Farm, G("plating"), 5);
        Assert.Equal(EconomyResult.Done, economy.RebuildFacility(kitchen));
        Assert.Contains(network.Pending, e => e is FacilityStarted { From: "vanilla:kitchen" });
        Assert.False(economy.Goods(Farm).ContainsKey(G("food")));
        network.AdvanceTo(economy.FindFacility(kitchen)!.ReadyAtHour!.Value);

        Assert.Equal(EconomyResult.Done, economy.ConvertFacility(kitchen, G("brewery")));
        Assert.DoesNotContain(economy.Goods(Farm), g => g.Key is "vanilla:bmat" or "vanilla:plating");
        network.AdvanceTo(economy.FindFacility(kitchen)!.ReadyAtHour!.Value);
        Assert.Equal(G("brewery"), economy.FindFacility(kitchen)!.Type);
    }

    [Fact]
    public void A_node_with_no_food_pays_a_rebuild_from_its_raw_food_at_the_kitchens_rate()
    {
        var network = Network();
        var economy = network.Economy;
        long kitchen = Only(network, Farm, "kitchen").Id;
        economy.WreckFacility(kitchen);
        foreach (var (good, amount) in economy.Goods(Farm).ToList()) economy.TakeGoods(Farm, good, amount);

        economy.AddGoods(Farm, G("food"), 10);
        economy.AddGoods(Farm, G("grain"), 39);
        Assert.Equal(EconomyResult.NotEnoughGoods, economy.RebuildFacility(kitchen));

        economy.AddGoods(Farm, G("grain"), 1);
        Assert.Equal(EconomyResult.Done, economy.RebuildFacility(kitchen));
        Assert.Empty(economy.Goods(Farm));
    }

    [Fact]
    public void The_faction_factor_slows_a_grown_faction_and_speeds_a_shrunk_one_within_half_and_one_and_a_half()
    {
        var network = Network();

        Assert.Equal(1, network.Economy.FactionFactor(Holy));
        network.RequestCapture(Rebirth, Holy);
        Assert.Equal(4 / 3.0, network.Economy.FactionFactor(Holy), 9);
        Assert.Equal(0.5, network.Economy.FactionFactor(Slavers));
        network.RequestCapture(Shark, Holy);
        Assert.Equal(1.5, network.Economy.FactionFactor(Holy));
        Assert.Equal(1, network.Economy.FactionFactor("nobody"));

        network.Economy.AddGoods(Rebirth, G("food"), 30);
        long refinery = Only(network, Rebirth, "refinery").Id;
        network.Economy.WreckFacility(refinery);
        Assert.Equal(EconomyResult.Done, network.Economy.RebuildFacility(refinery));
        Assert.InRange(network.Economy.FindFacility(refinery)!.ReadyAtHour!.Value - 240, 3 * 36, 7 * 36);
    }

    [Fact]
    public void A_penalized_node_digs_nothing_a_banned_output_is_not_made_and_a_long_jump_produces_no_days()
    {
        var network = Network();
        network.AdvanceTo(250);
        network.RequestCapture(Farm, "kral-f");
        network.Economy.AddGoods(Shark, G("hemp"), 100);
        network.Economy.AddGoods(Shark, G("bmat"), 10);
        network.Economy.AddGoods(Shark, G("plating"), 5);
        Assert.Equal(EconomyResult.Done, network.Economy.ConvertFacility(Only(network, Shark, "loom").Id, G("dryshed")));
        network.AdvanceTo(264);

        Assert.Empty(network.Economy.Goods(Farm));

        network.AdvanceTo(30 * 24);
        network.RequestCapture(Shark, Holy);
        network.AdvanceTo(31 * 24);
        Assert.Equal(0, Only(network, Shark, "dryshed").MadeToday);

        var jumped = Network();
        jumped.AdvanceTo(240 + 8 * 24);
        Assert.Empty(jumped.Economy.Goods(Farm));
        Assert.Equal(18, jumped.Economy.LastDay);
    }

    [Fact]
    public void Goods_move_all_or_nothing_and_unknown_nodes_and_goods_are_refused()
    {
        var economy = Network().Economy;
        economy.AddGoods(Farm, G("food"), 10);

        Assert.Equal(EconomyResult.NotEnoughGoods, economy.MoveGoods(Farm, Fort, G("food"), 11));
        Assert.Equal(EconomyResult.Done, economy.MoveGoods(Farm, Fort, G("food"), 10));
        Assert.Empty(economy.Goods(Farm));
        Assert.Equal(10, economy.Amount(Fort, G("food")));
        Assert.Equal(EconomyResult.UnknownNode, economy.TakeGoods("town:missing", G("food"), 1));
        Assert.Equal(EconomyResult.UnknownGood, economy.AddGoods(Fort, "vanilla:cats", 1));
        Assert.Equal(EconomyResult.NoChange, economy.AddGoods(Fort, G("food"), 0));
    }

    /// <summary>
    /// Catches a take of a good the node has none of, within the rounding allowance of nothing, throwing a KeyNotFoundException out of the stock.
    /// </summary>
    [Theory]
    [InlineData(1e-9)]
    [InlineData(1.0000000001e-9)]
    [InlineData(2e-9)]
    public void Taking_a_hair_of_a_good_the_node_lacks_never_throws(double amount)
    {
        var economy = Network().Economy;
        economy.AddGoods(Farm, G("bmat"), 3);

        Assert.Contains(economy.TakeGoods(Farm, G("food"), amount), (EconomyResult[])[EconomyResult.Done, EconomyResult.NotEnoughGoods]);
        Assert.Contains(economy.TakeGoods(Fort, G("food"), amount), (EconomyResult[])[EconomyResult.Done, EconomyResult.NotEnoughGoods]);
        Assert.Contains(economy.MoveGoods(Fort, Farm, G("food"), amount), (EconomyResult[])[EconomyResult.Done, EconomyResult.NotEnoughGoods]);
        Assert.Equal(0, economy.Amount(Farm, G("food")), 6);
        Assert.Equal(3, economy.Amount(Farm, G("bmat")));
    }

    [Fact]
    public void Goods_facilities_workers_and_jobs_come_back_from_a_save_with_the_same_hash()
    {
        var network = Network();
        network.AdvanceTo(300);
        network.Economy.AddGoods(Grayflayer, G("bmat"), 25);
        network.Economy.AddGoods(Grayflayer, G("plating"), 10);
        network.Economy.RemoveFacility(Only(network, Grayflayer, "loom").Id);
        network.Economy.QueueFacility(Grayflayer, G("clinic"));
        network.Economy.HitWorkers(Only(network, Farm, "kitchen").Id, 1, 10, 1);
        network.Economy.WreckFacility(Only(network, Fort, "smithy").Id);
        var stream = new MemoryStream();
        NetworkSave.Write(network, [], stream);
        stream.Position = 0;

        var loaded = Network();
        NetworkSave.Read(loaded, stream, _ => { });

        Assert.Equal(Hash(network), Hash(loaded));
        network.AdvanceTo(450);
        loaded.AdvanceTo(450);
        Assert.Equal(Hash(network), Hash(loaded));
        Assert.Equal(network.TakeEvents(), loaded.TakeEvents());
    }

    [Fact]
    public void A_schema_2_save_keeps_the_economy_as_seeded_and_a_saved_facility_of_a_type_the_world_lacks_is_dropped()
    {
        var old = new JsonObject { ["schema"] = 2, ["hour"] = 300, ["nodes"] = new JsonArray(), ["events"] = new JsonArray() };
        var network = Network();
        NetworkSave.Read(network, new MemoryStream(System.Text.Encoding.UTF8.GetBytes(old.ToJsonString())), _ => { });

        Assert.Equal([G("kitchen")], Types(network, Farm));

        var stream = new MemoryStream();
        NetworkSave.Write(network, [], stream);
        var root = JsonNode.Parse(stream.ToArray())!.AsObject();
        var farm = root["nodes"]!.AsArray().Single(n => n!["id"]!.GetValue<string>() == Farm)!;
        farm["facilities"]![0]!["type"] = "gone.mod:press";
        var log = new List<string>();
        var loaded = Network();
        NetworkSave.Read(loaded, new MemoryStream(System.Text.Encoding.UTF8.GetBytes(root.ToJsonString())), log.Add);

        Assert.Empty(loaded.Economy.Facilities(Farm));
        Assert.Contains(log, m => m.Contains("gone.mod:press"));
    }

    [Fact]
    public void Economy_registration_goes_through_the_entry_closes_with_the_first_world_and_a_failed_dependent_loses_it()
    {
        var core = new LogisticsCoreEntry();
        core.For("a.mod").SetDeposit(Fort, G("copper"), 3);
        core.For("b.mod").SetDeposit(Fort, G("stone"), 3);
        core.For("b.mod").BanGood(Swamp, G("drink"));
        core.DependentFailed("b.mod");
        Assert.Throws<InvalidOperationException>(() => core.For("a.mod").AddGoods(Fort, G("food"), 1));
        Assert.Empty(core.GoodTypes());

        var setup = EconomySetup.Build(Seeds, EconomyCatalog.Draft18, Deposits, Bans, core.EconomyRules, _ => { });
        core.Build(new LogisticsNetwork(Seeds, core.Rules, 240, _ => { }, economy: setup));

        Assert.Equal([new Deposit(G("copper"), 3)], core.Deposits(Fort));
        Assert.False(setup.IsBanned(Swamp, G("drink")));
        Assert.Equal(EconomyResult.Done, core.For("a.mod").AddGoods(Fort, G("food"), 1));
        Assert.Equal(1, core.Goods(Fort)[G("food")]);
        Assert.Equal(19, core.GoodTypes().Count);
        Assert.Equal(2, core.FacilitySlots(Fort));
        Assert.Throws<InvalidOperationException>(() => core.For("a.mod").SetDeposit(Fort, G("copper"), 1));
    }

    static LogisticsNetwork EstateNetwork(EconomyRules? rules = null, List<string>? log = null) =>
        Network(Setup().WithEstates(new Dictionary<string, string> { [Farm] = Fort }, rules ?? new EconomyRules(), Seeds, m => log?.Add(m)));

    [Fact]
    public void An_estate_digs_and_works_on_its_parents_stock_and_changes_hands_with_it()
    {
        var network = EstateNetwork();

        network.AdvanceTo(264);

        Assert.Equal(Fort, network.Economy.Home(Farm));
        Assert.Equal(EconomyCatalog.KitchenCap, Only(network, Farm, "kitchen").MadeToday);
        Assert.Equal(EconomyCatalog.FarmYield, network.Economy.Amount(Fort, G("fibre")));
        Assert.Equal(network.Economy.Goods(Fort), network.Economy.Goods(Farm));

        Assert.Equal(CaptureResult.Captured, network.RequestCapture(Fort, Slavers));
        Assert.Equal(Slavers, network.Node(Farm)!.Owner);
        Assert.Equal(Fort, network.Economy.Home(Farm));
    }

    [Fact]
    public void An_estate_cut_off_from_its_parent_keeps_what_it_digs_until_the_road_opens()
    {
        var network = EstateNetwork();
        network.AdvanceTo(264);
        double fibre = network.Economy.Amount(Fort, G("fibre"));

        network.Economy.CutOff(Farm, true);
        network.AdvanceTo(288);

        Assert.True(network.Economy.IsCutOff(Farm));
        Assert.Equal(Farm, network.Economy.Home(Farm));
        Assert.Equal(fibre, network.Economy.Amount(Fort, G("fibre")));
        Assert.Equal(EconomyCatalog.FarmYield, network.Economy.Amount(Farm, G("fibre")));

        network.Economy.CutOff(Farm, false);

        Assert.Equal(Fort, network.Economy.Home(Farm));
        Assert.Equal(fibre + EconomyCatalog.FarmYield, network.Economy.Amount(Fort, G("fibre")));
    }

    [Fact]
    public void An_estate_taken_on_its_own_keeps_its_own_stock_until_its_parent_follows()
    {
        var network = EstateNetwork();
        network.AdvanceTo(264);
        double fibre = network.Economy.Amount(Fort, G("fibre"));

        network.RequestCapture(Farm, Slavers);
        network.AdvanceTo(288);

        Assert.Equal(Farm, network.Economy.Home(Farm));
        Assert.Equal(fibre, network.Economy.Amount(Fort, G("fibre")));
        Assert.Equal(EconomyCatalog.FarmYield, network.Economy.Amount(Farm, G("fibre")));

        network.RequestCapture(Fort, Slavers);

        Assert.Equal(fibre + EconomyCatalog.FarmYield, network.Economy.Amount(Farm, G("fibre")));
        Assert.Equal(network.Economy.Goods(Fort), network.Economy.Goods(Farm));
    }

    [Fact]
    public void An_estates_parent_under_the_refused_flip_penalty_stops_its_deposits()
    {
        var network = EstateNetwork();
        network.AdvanceTo(264);
        double fibre = network.Economy.Amount(Fort, G("fibre"));
        network.AdvanceTo(270);

        Assert.Equal(CaptureResult.NotAllowed, network.RequestCapture(Fort, Swamp));
        network.AdvanceTo(288);

        Assert.Equal(fibre, network.Economy.Amount(Fort, G("fibre")));
    }

    [Fact]
    public void An_estate_saves_its_parents_stock_once()
    {
        var network = EstateNetwork();
        network.AdvanceTo(300);
        var stream = new MemoryStream();
        NetworkSave.Write(network, [], stream);
        stream.Position = 0;

        var loaded = EstateNetwork();
        NetworkSave.Read(loaded, stream, _ => { });

        Assert.Equal(network.Economy.Goods(Fort), loaded.Economy.Goods(Fort));
        Assert.Equal(Hash(network), Hash(loaded));
    }

    [Fact]
    public void An_estate_cut_off_from_its_parent_stays_cut_off_through_a_save()
    {
        var network = EstateNetwork();
        network.AdvanceTo(264);
        network.Economy.CutOff(Farm, true);
        network.AdvanceTo(288);
        var stream = new MemoryStream();
        NetworkSave.Write(network, [], stream);
        stream.Position = 0;

        var loaded = EstateNetwork();
        NetworkSave.Read(loaded, stream, _ => { });

        Assert.True(loaded.Economy.IsCutOff(Farm));
        Assert.Equal(network.Economy.Goods(Farm), loaded.Economy.Goods(Farm));
        Assert.Equal(network.Economy.Goods(Fort), loaded.Economy.Goods(Fort));
        Assert.Equal(Hash(network), Hash(loaded));
    }

    [Fact]
    public void A_node_the_save_lacks_keeps_its_seeded_facilities_with_new_ids()
    {
        var network = Network();
        network.AdvanceTo(300);
        var stream = new MemoryStream();
        NetworkSave.Write(network, [], stream);
        var root = System.Text.Json.Nodes.JsonNode.Parse(stream.ToArray())!.AsObject();
        var nodes = root["nodes"]!.AsArray();
        nodes.Remove(nodes.Single(n => n!["id"]!.GetValue<string>() == Grayflayer));

        var loaded = Network();
        NetworkSave.Read(loaded, new MemoryStream(System.Text.Encoding.UTF8.GetBytes(root.ToJsonString())), _ => { });

        Assert.Equal(Types(Network(), Grayflayer), Types(loaded, Grayflayer));
        Assert.All(loaded.Economy.Facilities(Grayflayer), f => Assert.True(f.Id >= network.Economy.NextFacilityId));
        Assert.Equal(Types(network, Fort), Types(loaded, Fort));
    }

    [Fact]
    public void Dependents_set_and_clear_estates_and_a_parent_that_is_an_estate_itself_is_ignored()
    {
        var rules = new EconomyRules();
        rules.SetEstate("a.mod", Grayflayer, Fort);
        rules.SetEstate("a.mod", Farm, null);
        rules.SetEstate("b.mod", Shark, Grayflayer);
        rules.SetEstate("b.mod", "town:99-test", Fort);
        var log = new List<string>();

        var setup = Setup().WithEstates(new Dictionary<string, string> { [Farm] = Fort }, rules, Seeds, log.Add);

        Assert.Equal(Fort, setup.ParentOf(Grayflayer));
        Assert.Null(setup.ParentOf(Farm));
        Assert.Null(setup.ParentOf(Shark));
        Assert.Contains(log, m => m.Contains("town:99-test"));
        Assert.Contains(log, m => m.Contains(Shark) && m.Contains("estate itself"));
        Assert.Throws<ArgumentException>(() => rules.SetEstate("a.mod", Fort, Fort));
    }
}
