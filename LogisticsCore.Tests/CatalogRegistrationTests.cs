using Meitou.Data.Gameplay;

namespace Logistics.Core.Tests;

/// <summary>
/// The dependents' goods, facility types, recipes, town-record deposits and slots, and item mappings (docs/economy.md "Changing the catalog"),
/// and the vanilla tables matching TOWN records rather than names. Rebirth digs iron and stone; Shark grows hemp and grain; "Holy Farm" here is a
/// mod's own town that shares a vanilla name but not its record.
/// </summary>
public class CatalogRegistrationTests
{
    const string Holy = "hn-f", Slavers = "sl-f", Swamp = "swamp-f";
    const string Rebirth = "town:1-test", Shark = "town:2-test", ModFarm = "town:3-test", Lake = "town:4-test", Lake2 = "town:5-test";

    static readonly NodeSeed[] Seeds =
    [
        new(Rebirth, "Rebirth", NodeKind.Ownable, Slavers, [Slavers], TownType.Town, "rebirth.rec"),
        new(Shark, "Shark", NodeKind.Ownable, Swamp, [Swamp], TownType.Town, "shark.rec"),
        new(ModFarm, "Holy Farm", NodeKind.Ownable, Holy, [Holy], TownType.Village, "other.mod:farm"),
        new(Lake, "Lake", NodeKind.Ownable, Holy, [Holy], TownType.Town, "lake.rec"),
        new(Lake2, "Lake", NodeKind.Ownable, Swamp, [Swamp], TownType.Town, "lake.rec"),
    ];

    static readonly Dictionary<string, IReadOnlyList<string>> Deposits = new()
    {
        ["rebirth.rec"] = [G("iron"), G("stone")],
        ["shark.rec"] = [G("hemp"), G("grain")],
        ["farm.rec"] = [G("grain")],
    };

    static readonly Dictionary<string, IReadOnlySet<string>> Bans = new();

    static string G(string name) => EconomyCatalog.Id(name);

    static EconomySetup Setup(EconomyRules rules, List<string>? log = null, IReadOnlyDictionary<string, double>? food = null) =>
        EconomySetup.Build(Seeds, EconomyCatalog.Draft18, Deposits, Bans, rules, m => log?.Add(m), null, food);

    static string[] Types(EconomySetup setup, string node) => [.. setup.Facilities.Where(f => f.NodeId == node).Select(f => f.Type)];

    static double Yield(EconomySetup setup, string node, string good) =>
        setup.Deposits.SingleOrDefault(d => d.NodeId == node && d.Good == good)?.PerDay ?? 0;

    [Fact]
    public void A_mod_town_with_a_vanilla_name_gets_no_vanilla_deposits_or_slots_and_every_town_of_a_record_does()
    {
        var setup = EconomySetup.Build(Seeds, EconomyCatalog.Draft18, Deposits, Bans, new EconomyRules(), _ => { },
            new Dictionary<string, int> { ["farm.rec"] = 0, ["lake.rec"] = 1 });

        Assert.DoesNotContain(setup.Deposits, d => d.NodeId == ModFarm);
        Assert.Equal(1, setup.SlotsOf(Seeds[2]));
        Assert.Equal(1, setup.SlotsOf(Seeds[3]));
        Assert.Equal(1, setup.SlotsOf(Seeds[4]));
        Assert.Equal(EconomyCatalog.MineYield, Yield(setup, Rebirth, G("iron")));
    }

    [Fact]
    public void Town_record_deposits_take_the_goods_yield_and_the_owners_factor_unless_given_and_town_slots_apply_before_node_slots()
    {
        var rules = new EconomyRules();
        rules.SetTownDeposit("a.mod", "lake.rec", G("grain"), null);
        rules.SetTownDeposit("a.mod", "lake.rec", G("copper"), 2);
        rules.SetTownDeposit("a.mod", "rebirth.rec", G("stone"), 0);
        rules.SetTownDeposit("a.mod", "nowhere.rec", G("grain"), null);
        rules.SetTownSlots("a.mod", "lake.rec", 1);
        rules.SetSlots("a.mod", Lake2, 2);
        var log = new List<string>();

        var setup = Setup(rules, log, new Dictionary<string, double> { [Holy] = 0.5 });

        Assert.Equal(EconomyCatalog.FoodYield / 2, Yield(setup, Lake, G("grain")));
        Assert.Equal(EconomyCatalog.FoodYield, Yield(setup, Lake2, G("grain")));
        Assert.Equal(2, Yield(setup, Lake2, G("copper")));
        Assert.Equal(0, Yield(setup, Rebirth, G("stone")));
        Assert.Equal(1, setup.SlotsOf(Seeds[3]));
        Assert.Equal(2, setup.SlotsOf(Seeds[4]));
        Assert.Contains(log, m => m.Contains("town nowhere.rec ignored"));
    }

    [Fact]
    public void A_new_raw_good_with_its_own_refinery_is_seeded_on_its_deposits_and_a_vanilla_recipe_can_take_it()
    {
        var rules = new EconomyRules();
        rules.DefineGood("a.mod", new GoodType("a.mod:fish", "fish", GoodTier.Raw, 5, 30, FoodDeposit: true));
        rules.DefineGood("a.mod", new GoodType("a.mod:oil", "fish oil", GoodTier.Processed, 40));
        rules.DefineFacilityType("a.mod", new FacilityType("a.mod:press", "oil press", "a.mod:oil", 6,
            [new RecipeInput([new RecipeOption("a.mod:fish", 2)])], ArmsWork: false, PaysUpkeep: true));
        rules.AddRecipeOption("a.mod", G("kitchen"), 0, new RecipeOption("a.mod:fish", 1.5));
        rules.SetTownDeposit("a.mod", "lake.rec", "a.mod:fish", null);

        var setup = Setup(rules, food: new Dictionary<string, double> { [Swamp] = 2 });
        var kitchen = setup.Catalog.Facility(G("kitchen"))!;

        Assert.Equal(new RecipeOption("a.mod:fish", 1.5), kitchen.Inputs[0].Options[^1]);
        Assert.Equal(30, Yield(setup, Lake, "a.mod:fish"));
        Assert.Equal(60, Yield(setup, Lake2, "a.mod:fish"));
        Assert.Equal([G("kitchen"), "a.mod:press"], Types(setup, Lake).Take(2));
        Assert.Equal(EconomyCatalog.Build with { Electronics = EconomyCatalog.ProcessedElectronics }, setup.Catalog.BuildFor("a.mod:press"));
        Assert.Equal([(EconomyCatalog.Bmat, EconomyCatalog.UpkeepBmat), (EconomyCatalog.Electronics, EconomyCatalog.UpkeepElectronics)],
            setup.Catalog.UpkeepFor("a.mod:press"));
    }

    [Fact]
    public void Changing_a_vanilla_good_and_facility_type_reaches_every_deposit_cost_and_upkeep()
    {
        var rules = new EconomyRules();
        rules.ChangeGood("uwe", G("iron"), new GoodChange(Cats: 12, DepositYield: 8));
        rules.ChangeFacilityType("uwe", G("refinery"), new FacilityChange(CapPerDay: 20, Upkeep: [new GoodAmount(G("stone"), 1)],
            Build: new BuildCost(5, 0, 2, 3, Others: [new GoodAmount(G("copper"), 4)])));
        rules.AddRecipeInput("uwe", G("smithy"), new RecipeInput([new RecipeOption(G("copper"), 0.5)]));
        rules.RemoveRecipeOption("uwe", G("kitchen"), G("meat"));

        var setup = Setup(rules);
        var catalog = setup.Catalog;

        Assert.Equal(12, catalog.Good(G("iron"))!.Cats);
        Assert.Equal(8, Yield(setup, Rebirth, G("iron")));
        Assert.Equal(20, catalog.Facility(G("refinery"))!.CapPerDay);
        Assert.Equal([(G("stone"), 1.0)], catalog.UpkeepFor(G("refinery")));
        Assert.Equal([new GoodAmount(G("bmat"), 5), new GoodAmount(G("copper"), 4)], catalog.BuildFor(G("refinery")).Goods());
        Assert.Equal(3, catalog.Facility(G("smithy"))!.Inputs.Count);
        Assert.DoesNotContain(catalog.Facility(G("kitchen"))!.Inputs[0].Options, o => o.Good == G("meat"));
        Assert.Same(EconomyCatalog.Draft18, Setup(new EconomyRules()).Catalog);
    }

    [Fact]
    public void A_built_facility_pays_its_own_cost_in_any_good()
    {
        var rules = new EconomyRules();
        rules.DefineGood("a.mod", new GoodType("a.mod:timber", "timber", GoodTier.Raw, 3, 5));
        rules.ChangeFacilityType("a.mod", G("loom"), new FacilityChange(Build: new BuildCost(0, 0, 1, 1, Others: [new GoodAmount("a.mod:timber", 6)])));
        var network = new LogisticsNetwork(Seeds, new OwnerRules(), 240, _ => { }, economy: Setup(rules));
        var economy = network.Economy;

        Assert.Equal(EconomyResult.NotEnoughGoods, economy.QueueFacility(Lake, G("loom")));
        economy.AddGoods(Lake, "a.mod:timber", 6);
        Assert.Equal(EconomyResult.Done, economy.QueueFacility(Lake, G("loom")));
        Assert.False(economy.Goods(Lake).ContainsKey("a.mod:timber"));
    }

    [Fact]
    public void Removing_a_type_drops_it_from_seeding_and_a_type_naming_an_undefined_good_is_left_out()
    {
        var rules = new EconomyRules();
        rules.RemoveFacilityType("a.mod", G("brewery"));
        rules.DefineFacilityType("a.mod", new FacilityType("a.mod:still", "still", "b.mod:spirits", 2,
            [new RecipeInput([new RecipeOption(G("grain"), 1)])], ArmsWork: false, PaysUpkeep: false));
        rules.ChangeGood("a.mod", "b.mod:missing", new GoodChange(Cats: 1));
        var log = new List<string>();

        var setup = Setup(rules, log);

        Assert.Null(setup.Catalog.Facility(G("brewery")));
        Assert.Null(setup.Catalog.Facility("a.mod:still"));
        Assert.DoesNotContain(G("brewery"), Types(setup, Shark));
        Assert.Contains(log, m => m.Contains("a.mod:still left out") && m.Contains("b.mod:spirits"));
        Assert.Contains(log, m => m.Contains("change to good b.mod:missing ignored"));
    }

    [Fact]
    public void A_mod_can_change_what_a_mod_loaded_after_it_defines_and_the_last_change_wins()
    {
        var rules = new EconomyRules();
        rules.ChangeGood("a.mod", "b.mod:salt", new GoodChange(Cats: 9));
        rules.DefineGood("b.mod", new GoodType("b.mod:salt", "salt", GoodTier.Raw, 2, 4));
        rules.ChangeGood("c.mod", "b.mod:salt", new GoodChange(Cats: 11, Name: "rock salt"));

        var salt = Setup(rules).Catalog.Good("b.mod:salt")!;

        Assert.Equal(11, salt.Cats);
        Assert.Equal("rock salt", salt.Name);
        Assert.Equal(4, salt.DepositYield);
    }

    [Fact]
    public void Registration_checks_prefixes_duplicates_and_amounts_and_closes_with_the_first_world()
    {
        var rules = new EconomyRules();
        var fish = new GoodType("a.mod:fish", "fish", GoodTier.Raw, 5, 30);
        rules.DefineGood("a.mod", fish);

        Assert.Throws<ArgumentException>(() => rules.DefineGood("a.mod", fish));
        Assert.Throws<ArgumentException>(() => rules.DefineGood("b.mod", fish with { Id = "a.mod:eel" }));
        Assert.Throws<ArgumentException>(() => rules.DefineFacilityType("a.mod", new FacilityType(G("press"), "press", G("food"), 1, [], false, false)));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.DefineGood("a.mod", fish with { Id = "a.mod:eel", Cats = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.ChangeFacilityType("a.mod", G("mill"), new FacilityChange(CapPerDay: 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.AddRecipeOption("a.mod", G("mill"), 0, new RecipeOption(G("stone"), 0)));
        Assert.Throws<ArgumentException>(() => rules.AddRecipeInput("a.mod", G("mill"), new RecipeInput([])));
        rules.Freeze();
        Assert.Throws<InvalidOperationException>(() => rules.ChangeGood("a.mod", G("iron"), new GoodChange(Cats: 1)));
        Assert.Throws<InvalidOperationException>(() => rules.MapItem("a.mod", "1-x", G("iron"), 1));
    }

    [Fact]
    public void Item_mappings_replace_the_vanilla_table_and_zero_makes_an_item_count_as_nothing()
    {
        var rules = new EconomyRules();
        rules.MapItem("uwe", "uwe:ingot", G("plating"), 2);
        rules.MapItem("uwe", "1913-gamedata.base", G("grain"), 0);
        rules.MapItem("uwe", "uwe:gem", "uwe:gems", 1);
        var log = new List<string>();
        var vanilla = new Dictionary<string, ItemGood> { ["1913-gamedata.base"] = new(G("grain"), 1), ["2288-gamedata.base"] = new(G("plating"), 1) };

        var setup = Setup(new EconomyRules()).WithItems(vanilla, rules, log.Add);

        Assert.Equal(new ItemGood(G("plating"), 2), setup.ItemGoodOf("uwe:ingot"));
        Assert.Equal(new ItemGood(G("plating"), 1), setup.ItemGoodOf("2288-gamedata.base"));
        Assert.Null(setup.ItemGoodOf("1913-gamedata.base"));
        Assert.Null(setup.ItemGoodOf("uwe:gem"));
        Assert.Contains(log, m => m.Contains("uwe:gems"));
    }

    [Fact]
    public void Catalog_registration_goes_through_the_entry_and_a_failed_dependent_loses_it()
    {
        var core = new LogisticsCoreEntry();
        core.For("a.mod").DefineGood(new GoodType("a.mod:fish", "fish", GoodTier.Raw, 5, 30));
        core.For("a.mod").SetTownDeposit("lake.rec", "a.mod:fish");
        core.For("b.mod").ChangeGood(G("iron"), new GoodChange(Cats: 99));
        core.For("a.mod").MapItem("a.mod:fish-item", "a.mod:fish");
        core.DependentFailed("b.mod");

        var setup = EconomySetup.Build(Seeds, EconomyCatalog.Draft18, Deposits, Bans, core.EconomyRules, _ => { })
            .WithItems(new Dictionary<string, ItemGood>(), core.EconomyRules, _ => { });
        core.Build(new LogisticsNetwork(Seeds, core.Rules, 240, _ => { }, economy: setup));

        Assert.Equal(20, core.GoodTypes().Count);
        Assert.Equal(8, core.GoodTypes().Single(g => g.Id == G("iron")).Cats);
        Assert.Equal([new Deposit("a.mod:fish", 30)], core.Deposits(Lake));
        Assert.Equal(new ItemGood("a.mod:fish", 1), core.GoodForItem("a.mod:fish-item"));
        Assert.Throws<InvalidOperationException>(() => core.For("a.mod").DefineGood(new GoodType("a.mod:eel", "eel", GoodTier.Raw, 5)));
    }
}
