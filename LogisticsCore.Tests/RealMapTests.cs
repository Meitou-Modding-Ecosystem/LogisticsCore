using Logistics.Core.Policy;
using System.Globalization;
using System.Text.RegularExpressions;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// Squad stock and the economy seeded from the real base game (docs/squad-stock.md, docs/economy.md); skipped without a game install.
/// </summary>
public class RealMapTests
{
    [Fact]
    public void The_base_game_seeds_every_template_and_the_mercenary_patrol_costs_about_2000_cats()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        var catalog = map.Network.Squads.Catalog;

        var merc = catalog.Find("vanilla:2671-gamedata.base")!;
        Assert.Equal(ValueSource.Measured, merc.Source);
        Assert.InRange(SquadPrices.Cats(merc.SquadWorth), 1800, 2200);
        Assert.Equal(35, catalog.All.Count(t => t.Source == ValueSource.Measured));
        Assert.True(catalog.All.Count > 900);

        var holy = map.Network.Nodes().Where(n => n.Owner is { } o && map.Db.Find(o)?.Name == "The Holy Nation" && n.Kind == NodeKind.Ownable).ToList();
        Assert.NotEmpty(holy);
        Assert.True(holy.Sum(n => map.Network.Squads.Summary(n.Id)!.Ready) > 500);
    }

    [Fact]
    public void Every_major_has_its_town_roles_and_every_minor_its_bandit_roles_at_the_same_points()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        var catalog = map.Network.Squads.Catalog;
        var producers = map.Network.Nodes()
            .Where(n => n.Owner is not null && map.Network.Economy.Deposits(n.Id).Count > 0)
            .Select(n => n.Owner!)
            .Distinct()
            .ToList();

        Assert.Equal(8, producers.Count);
        foreach (string faction in producers)
            foreach (var spec in SquadRoles.Town)
            {
                var type = catalog.Find(SquadRoles.TypeId(faction, spec.Role));
                Assert.NotNull(type);
                Assert.Equal(ValueSource.Role, type.Source);
                Assert.Equal(spec.Points, type.PointsPerHead * spec.Heads, 3);
            }

        var minors = catalog.All.Where(t => t.Id.EndsWith($":{SquadRole.BanditRaiders}", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(minors);
        Assert.All(minors, t => Assert.Equal(SquadRoles.Spec(SquadRole.BanditRaiders).Points, t.PointsPerHead * 8, 3));
    }

    [Fact]
    public void Each_major_town_is_defended_by_its_value_with_one_leader_and_retinue_and_no_vanilla_residents()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        var network = map.Network;
        string Name(string? id) => id is null ? "" : map.Db.Find(id)?.Name ?? id;
        var holy = network.Nodes()
            .Where(n => Name(n.Owner) == "The Holy Nation" && n.Kind == NodeKind.Ownable && network.Economy.Setup.ParentOf(n.Id) is null)
            .ToList();

        Assert.NotEmpty(holy);
        foreach (var node in holy)
        {
            var types = network.Squads.People(node.Id).Select(p => p.SquadType).ToList();
            Assert.DoesNotContain(types, t => t.StartsWith("vanilla:", StringComparison.Ordinal));
            Assert.Equal(6, types.Count(t => t.EndsWith($":{SquadRole.LeaderRetinue}", StringComparison.Ordinal)));
            Assert.True(types.Count(t => t.EndsWith($":{SquadRole.CityGuard}", StringComparison.Ordinal)) >= 8);
        }

        int Guards(NodeInfo n) => network.Squads.People(n.Id).Count(p => p.SquadType.EndsWith($":{SquadRole.CityGuard}", StringComparison.Ordinal));
        var richest = holy.MaxBy(n => network.Economy.Deposits(n.Id).Count + network.Economy.Slots(n.Id))!;
        var poorest = holy.MinBy(n => network.Economy.Deposits(n.Id).Count + network.Economy.Slots(n.Id))!;
        Assert.True(Guards(richest) > Guards(poorest), $"{richest.Name} {Guards(richest)} vs {poorest.Name} {Guards(poorest)}");
    }

    [Fact]
    public void The_base_game_matches_every_deposit_town_and_only_the_eight_producing_factions_start_with_facilities()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        var network = map.Network;
        var records = network.Seeds.Select(n => n.Record).OfType<string>().ToHashSet(StringComparer.Ordinal);
        string Name(string? id) => id is null ? "" : map.Db.Find(id)?.Name ?? id;

        Assert.All(VanillaEconomy.DepositsByTown.Keys, town => Assert.Contains(town, records));
        Assert.All(VanillaEconomy.SlotsByTown.Keys, town => Assert.Contains(town, records));
        Assert.All(VanillaEconomy.Restored, r => Assert.Contains(r.Town, records));
        Assert.Equal("Holy Farm", Name("18024-Newwworld.mod"));
        Assert.Equal("The Holy Nation", Name(VanillaEconomy.HolyNation));
        Assert.Equal("Shek Kingdom", Name(VanillaEconomy.ShekKingdom));
        Assert.Equal("United Cities", Name(VanillaEconomy.UnitedCities));
        Assert.Equal("Slave Traders", Name(VanillaEconomy.SlaveTraders));
        Assert.Equal("Western Hive", Name(VanillaEconomy.WesternHive));
        Assert.Equal("Tech Hunters", Name(VanillaEconomy.TechHunters));
        Assert.Equal("Swampers", Name(VanillaEconomy.Swampers));
        Assert.Equal("Cannibals", Name(VanillaEconomy.Cannibals));
        var producers = network.Nodes()
            .Where(n => network.Economy.Facilities(n.Id).Count > 0)
            .Select(n => Name(n.Owner))
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(8, producers.Count);
        Assert.Contains("The Holy Nation", producers);
        Assert.Contains("Cannibals", producers);
        Assert.DoesNotContain(network.Nodes(), n => Name(n.Owner) == "The Holy Nation"
            && network.Economy.Facilities(n.Id).Any(f => f.Type == "vanilla:dryshed"));
    }

    [Fact]
    public void The_trade_run_raises_squads_for_the_majors_and_gives_the_same_report_twice()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        string Run() => new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: true, stores: true).Run(9, [9]);

        string first = Run();
        Assert.Equal(first, Run());
        Assert.Contains("| The Holy Nation |", first);
        Assert.DoesNotContain("| 0 / 0 / 0 |", first);
    }

    [Fact]
    public void The_Cannibals_trade_directly_with_the_factions_hostile_to_them()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var run = new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true);
        string report = run.Run(30, [30]);

        Assert.Matches(@"\| Cannibals \|[^\n]*\| [\d,.]+ / 0 / [1-9][\d,.]* \|", report);
    }

    [Fact]
    public void The_restored_ruins_belong_to_the_Shek_and_Swampers_and_each_major_holds_twenty_slots()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        string[] majors = ["The Holy Nation", "United Cities", "Slave Traders", "Shek Kingdom", "Tech Hunters", "Western Hive", "Swampers", "Cannibals"];
        var slots = map.Network.Nodes()
            .Where(n => n.Owner is not null)
            .GroupBy(n => map.Db.Find(n.Owner!)?.Name ?? n.Owner!)
            .ToDictionary(g => g.Key, g => g.Sum(n => map.Network.Economy.Slots(n.Id)));

        Assert.All(majors, m => Assert.Equal(20, slots[m]));
        Assert.Single(map.Network.Nodes(), n => n.Name == "Empty Ruins" && n.Owner is { } o && map.Db.Find(o)?.Name == "Shek Kingdom");
        var lab = map.Network.Nodes().Single(n => n.Name == "Swamped Lab");
        Assert.Equal("Swampers", map.Db.Find(lab.Owner!)?.Name);
        Assert.Contains(map.Network.Economy.Facilities(lab.Id), f => f.Type == EconomyCatalog.Id("mill"));
        var frontlines = map.Network.Nodes().Single(n => n.Name == "Old Frontlines");
        Assert.Contains(map.Network.Economy.Deposits(frontlines.Id), d => d.Good == EconomyCatalog.Id("meat"));
        var ruins = map.Network.Nodes().Single(n => n.Name == "Shek Ruins");
        Assert.Contains(map.Network.Economy.Facilities(ruins.Id), f => f.Type == EconomyCatalog.Id("kitchen"));
    }

    [Fact]
    public void Holy_Farms_Holy_Mines_and_the_Farming_Village_are_estates_of_their_holders_nearest_town()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
        var setup = map.Network.Economy.Setup;
        var estates = map.Network.Nodes().Where(n => setup.ParentOf(n.Id) is not null).ToList();

        Assert.Equal(6, estates.Count(n => n.Name == "Holy Farm"));
        Assert.Equal(5, estates.Count(n => n.Name == "Holy Mines"));
        Assert.Contains(estates, n => n.Name == "Farming Village");
        Assert.DoesNotContain(estates, n => n.Name.StartsWith("Slave Farm", StringComparison.Ordinal) || n.Name.Contains("Stone Camp"));
        Assert.All(estates, e =>
        {
            var parent = map.Network.Node(setup.ParentOf(e.Id)!)!;
            Assert.Equal(e.Owner, parent.Owner);
            Assert.Null(setup.ParentOf(parent.Id));
            Assert.Equal(parent.Id, map.Network.Economy.Home(e.Id));
        });
    }

    [Fact]
    public void With_raids_and_shocks_no_major_collapses_alone_in_ninety_days_and_the_report_repeats()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        string Run() => new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true,
            raids: true, player: null, RepeatHit.Wreck).Run(90, [90]);

        string first = Run();
        Assert.Equal(first, Run());
        Assert.Contains("## Raids and shocks", first);
        Assert.DoesNotMatch(@"\| day \d+ \|\r?\n", first);
    }

    [Fact]
    public void Without_a_player_caravans_meet_raiders_on_the_road_some_are_taken_some_win_and_no_town_changes_hands()
    {
        string report = ShekRun(null, days: 90);

        var rows = Regex.Matches(report, @"\| (\d+) / (\d+) / (\d+) / \d+ \| \d+ / \d+ \| \d+ \| (\d+) \| (?:day \d+|no) \| \d+ / \d+ \|\r?\n");
        Assert.Equal(8, rows.Count);
        Assert.True(rows.Sum(r => int.Parse(r.Groups[1].Value)) > 0, report);
        Assert.True(rows.Sum(r => int.Parse(r.Groups[2].Value)) > 0, report);
        Assert.All(rows, r => Assert.Equal("0", r.Groups[3].Value));
        Assert.All(rows, r => Assert.Equal("0", r.Groups[4].Value));
    }

    [Fact]
    public void Raids_kill_a_few_defenders_and_workers_who_are_replaced_and_beaten_bands_leave_raiders_dead_or_jailed()
    {
        string report = ShekRun(null, days: 60);

        var towns = Regex.Matches(report, @"Raids killed ([\d,]+) of .+?'s defenders and ([\d,]+) of its workers; it paid to replace ([\d,]+) defenders and ([\d,]+) are not replaced yet\.");
        Assert.NotEmpty(towns);
        Assert.All(towns, t => Assert.True(Count(t, 3) + Count(t, 4) <= Count(t, 1), t.Value));
        Assert.True(towns.Sum(t => Count(t, 1)) > 0, report);

        var bands = Regex.Matches(report, @"'s bands lost ([\d,]+) raiders killed and ([\d,]+) captured; its towns jailed ([\d,]+) raiders\.");
        Assert.True(bands.Sum(b => Count(b, 2)) > bands.Sum(b => Count(b, 1)), report);
        var minors = Regex.Match(report, @"Minor factions' capitals jailed ([\d,]+) raiders\.");
        Assert.Equal(bands.Sum(b => Count(b, 2)), bands.Sum(b => Count(b, 3)) + (minors.Success ? Count(minors, 1) : 0));

        static int Count(Match m, int group) => int.Parse(m.Groups[group].Value.Replace(",", ""));
    }

    [Fact]
    public void A_player_who_raids_the_Shek_every_other_day_for_thirty_days_wins_some_stops_caravans_and_they_recover()
    {
        string report = ShekRun(new PlayerPlan(ShekKingdom, Pressure.Person, 11, 30), days: 90);

        var row = Regex.Match(report, @"\| Shek Kingdom \| \d+ / \d+ / \d+ / 15 / 0 \| (\d+) \|[^\n]*\| (\d+)% \| (?:day \d+|no) \| \d+ / \d+ / (\d+) / \d+ \| \d+ / \d+ \| 0 \| 0 \| (?:day \d+|no) \|");
        Assert.True(row.Success, report);
        Assert.True(int.Parse(row.Groups[1].Value) > 0, row.Value);
        Assert.True(int.Parse(row.Groups[2].Value) >= 50, row.Value);
        Assert.True(int.Parse(row.Groups[3].Value) > 0, row.Value);
    }

    [Fact]
    public void A_campaign_on_the_Shek_holds_their_roads_takes_caravans_and_flips_a_town_after_fighting_its_leader()
    {
        // Without signature goods: with them the Shek stay above half fed (cut stone, captives, bought food) and no town becomes flippable.
        string report = ShekRun(new PlayerPlan(ShekKingdom, Pressure.Campaign, 11, 60), days: 90, signatures: false);

        Assert.Contains("(campaign: contract, blockade, hold, assassinate)", report);
        var row = Regex.Match(report, @"\| Shek Kingdom \| [^\n]*\| (\d+) / \d+ / \d+ / \d+ \| \d+ / \d+ \| (\d+) \| (\d+): [^|]+ day \d+ \| (?:day \d+|no) \|");
        Assert.True(row.Success, report);
        Assert.True(int.Parse(row.Groups[1].Value) > 0, row.Value);
        Assert.True(int.Parse(row.Groups[2].Value) >= int.Parse(row.Groups[3].Value), row.Value);
        Assert.True(int.Parse(row.Groups[3].Value) >= 1, row.Value);
    }

    [Fact]
    public void Hired_saboteurs_wreck_facilities_and_keep_the_salvage_without_taking_stores()
    {
        string report = ShekRun(new PlayerPlan(ShekKingdom, Pressure.Contract, 11, 80, Only: PlayerActions.Sabotage), days: 95);

        Assert.Contains("(contract: sabotage)", report);
        Assert.Matches(@"Saboteurs carried off [\d,]+ units of salvage from Shek Kingdom's wrecked facilities\.", report);
        var row = Regex.Match(report, @"\| Shek Kingdom \| \d+ / \d+ / \d+ / 0 / (\d+) \| \d+ \| (\d+) \|");
        Assert.True(row.Success, report);
        Assert.True(int.Parse(row.Groups[1].Value) > 0, row.Value);
        Assert.True(int.Parse(row.Groups[2].Value) > 0, row.Value);
    }

    [Fact]
    public void Sacking_raids_carry_off_more_than_capped_raids()
    {
        double Spoils(bool sack)
        {
            // Without signature goods or crime: the minors' raids they bring and the caravans crime takes would blur the spoils the player's
            // raids take.
            var row = Regex.Match(ShekRun(new PlayerPlan(ShekKingdom, Pressure.Person, 11, 30), days: 30, sack, signatures: false, crime: false),
                @"\| Shek Kingdom \| [\d /]+ \| \d+ \| \d+ \| \d+ \| ([\d,]+) / ");
            Assert.True(row.Success);
            return double.Parse(row.Groups[1].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture);
        }

        Assert.True(Spoils(sack: true) > Spoils(sack: false));
    }

    /// <summary>
    /// Stands in for the Shek Kingdom's faction id in a <see cref="PlayerPlan"/>; <see cref="ShekRun"/> swaps in the real one.
    /// </summary>
    const string ShekKingdom = "Shek Kingdom";

    /// <summary>
    /// A raid run on the base game, with the player following <paramref name="plan"/> (its faction named <see cref="ShekKingdom"/>) or no player,
    /// with signature goods unless <paramref name="signatures"/> is false and criminality unless <paramref name="crime"/> is false.
    /// </summary>
    static string ShekRun(PlayerPlan? plan, int days, bool sack = false, bool signatures = true, bool crime = true)
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
        string shek = map.Network.Nodes().Select(n => n.Owner).OfType<string>().First(o => map.Db.Find(o)?.Name == ShekKingdom);
        return new TradeRun(map, calibrate: false, stores: true, raids: true, plan is null ? null : plan with { Faction = shek }, RepeatHit.Wreck)
        {
            Sack = sack,
            UseSignatures = signatures,
            UseCrime = crime,
        }.Run(days, [days]);
    }

    [Fact]
    public void Food_deposits_follow_each_majors_food_factor_and_the_Tech_Hunters_cook_their_own_lagoon_meat()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
        double Yield(string town, string good) => map.Network.Economy.Deposits(map.Network.Nodes().First(n => n.Name == town).Id)
            .Single(d => d.Good == EconomyCatalog.Id(good)).PerDay;
        Assert.Equal(EconomyCatalog.FoodYield * VanillaEconomy.FoodFactors[VanillaEconomy.HolyNation], Yield("Holy Farm", "grain"), 6);
        Assert.Equal(EconomyCatalog.FoodYield * VanillaEconomy.FoodFactors[VanillaEconomy.TechHunters], Yield("Flats Lagoon", "meat"), 6);

        string report = new TradeRun(map, calibrate: false, stores: true).Run(60, [20, 60]);
        var made = Regex.Matches(report, @"\| Tech Hunters \|(?:[^|\n]*\|){4} food (\d+)").Last();
        Assert.True(made.Success && int.Parse(made.Groups[1].Value) >= 30, made.Value);
    }

    [Fact]
    public void Other_deposits_follow_each_majors_raw_factor_and_the_Holy_Nation_and_Slave_Traders_farms_grow_grain_only()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
        IEnumerable<Deposit> At(string town) => map.Network.Economy.Deposits(map.Network.Nodes().First(n => n.Name == town).Id);
        string fibre = EconomyCatalog.Id("fibre");

        Assert.Equal(EconomyCatalog.FarmYield * VanillaEconomy.RawFactors[VanillaEconomy.Cannibals], At("Cannibal Village").Single(d => d.Good == fibre).PerDay, 6);
        Assert.Equal(EconomyCatalog.FarmYield * VanillaEconomy.RawFactors[VanillaEconomy.Swampers],
            At("Grayflayer Village").Single(d => d.Good == EconomyCatalog.Id("hemp")).PerDay, 6);
        Assert.Equal(EconomyCatalog.MineYield, At("Holy Mines").Single(d => d.Good == EconomyCatalog.Id("iron")).PerDay, 6);
        Assert.DoesNotContain(At("Holy Farm"), d => d.Good == fibre);
        Assert.DoesNotContain(At("Slave Farm"), d => d.Good == fibre);
    }

    [Fact]
    public void Each_major_sells_goods_and_buys_others_and_the_Holy_Nation_sells_its_plating_instead_of_piling_it()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        string report = new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true)
        {
            Balance = true,
        }.Run(60, [60]);

        string[] majors = ["The Holy Nation", "United Cities", "Slave Traders", "Shek Kingdom", "Tech Hunters", "Western Hive", "Swampers", "Cannibals"];
        string balance = report[report.IndexOf("## Goods balance", StringComparison.Ordinal)..];
        foreach (string major in majors)
        {
            var row = Regex.Match(balance, $@"\| {major} \| ([^|]+) \| ([^|]+) \| ([^|]*) \|");
            Assert.True(row.Success, $"{major}: {balance}");
            if (major == "The Holy Nation")
            {
                Assert.StartsWith("plating", row.Groups[1].Value);
                Assert.DoesNotContain("plating", row.Groups[3].Value);
            }
        }
    }

    [Fact]
    public void Market_aware_factions_buy_the_United_Cities_cheap_electronics_instead_of_building_workshops()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        string Run(bool marketAware) => new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true)
        {
            MarketAware = marketAware,
        }.Run(75, [75]);

        Assert.Contains("gathering for workshop", Run(marketAware: false));
        Assert.DoesNotContain("gathering for workshop", Run(marketAware: true));
    }

    [Fact]
    public void Another_seed_rolls_other_raids_and_seed_zero_rolls_the_usual_ones()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        string Run(ulong? seed)
        {
            var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
            var run = seed is { } s
                ? new TradeRun(map, calibrate: false, stores: true, raids: true, player: null, RepeatHit.Wreck, s)
                : new TradeRun(map, calibrate: false, stores: true, raids: true, player: null, RepeatHit.Wreck);
            string report = run.Run(20, [20]);
            return report[report.IndexOf("## Raids and shocks", StringComparison.Ordinal)..];
        }

        string usual = Run(null);
        Assert.Equal(usual, Run(0));
        Assert.NotEqual(usual, Run(1));
    }

    [Fact]
    public void A_node_prices_a_good_by_its_need_and_a_signature_good_by_what_it_would_deliver_there()
    {
        Assert.Equal(TradeRun.MostNeed, TradeRun.Need(0, 10));
        Assert.Equal(1, TradeRun.Need(10, 10));
        Assert.Equal(TradeRun.LeastNeed, TradeRun.Need(100, 10));
        Assert.Equal(TradeRun.ResaleNeed, TradeRun.Need(5, 0));

        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
        var run = new TradeRun(map, calibrate: false, stores: true);
        string node = map.Network.Nodes().First(n => map.Network.Economy.Facilities(n.Id).Count > 0).Id;
        string electronics = EconomyCatalog.Id("electronics");
        int MissingWorkers(string n) => map.Network.Economy.Facilities(n).Sum(f => f.Workers - f.WorkersReady);

        Assert.Equal(150 * TradeRun.ResaleNeed, run.Price(node, electronics));
        run.SetWorth(electronics, n => MissingWorkers(n) * 70);
        Assert.Equal(0, run.Price(node, electronics));
        long facility = map.Network.Economy.Facilities(node)[0].Id;
        map.Network.Economy.HitWorkers(facility, knockOut: 2, hours: 72, kill: 0);
        Assert.Equal(140, run.Price(node, electronics));
    }

    [Fact]
    public void Each_node_sends_at_most_its_caravans_a_day_and_one_caravan_serves_several_towns()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        string Run(int caravans) => new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true)
        {
            CaravansPerDay = caravans,
        }.Run(30, [30]);
        double[] PerDay(string report) => [.. Regex.Matches(report, @"\| ([\d.]+) \([\d.]+\) \| \d+ \|\r?\n").Select(m => double.Parse(m.Groups[1].Value,
            System.Globalization.CultureInfo.InvariantCulture))];

        var one = PerDay(Run(1));
        var ten = PerDay(Run(10));
        var map = StockReport.Load(install!, mods: false, _ => { });
        int townsWithFacilities = map.Network.Nodes().Count(n => map.Network.Economy.Facilities(n.Id).Count > 0);

        Assert.Equal(8, one.Length);
        Assert.True(one.Sum() <= townsWithFacilities + 12, string.Join(", ", one));
        Assert.True(ten.Sum() > one.Sum(), $"{ten.Sum()} vs {one.Sum()}");
    }

    [Fact]
    public void Every_major_feeds_the_same_number_of_people_whatever_its_towns_hold()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        string report = new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true)
        {
            UseSignatures = false, // a signature good's recruits would join on day 1
        }.Run(1, [1]);

        string[] majors = ["The Holy Nation", "United Cities", "Slave Traders", "Shek Kingdom", "Tech Hunters", "Western Hive", "Swampers", "Cannibals"];
        double people = TradeRun.PeoplePerMajor + LevySquads.FreeSquads * TradeRun.SquadSize; // residents plus the free squads
        Assert.All(majors, m => Assert.Contains($"| {m} | {people} |", report));
    }

    [Fact]
    public void Every_trade_item_in_the_table_is_a_base_game_record_and_weapons_armour_limbs_and_food_count_by_kind()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        var setup = map.Network.Economy.Setup;
        string Name(string id) => map.Db.Find(id)?.Name ?? "";

        Assert.All(VanillaEconomy.ItemsByRecord.Keys, id => Assert.NotNull(map.Db.Find(id)));
        Assert.Equal("Armour Plating", Name("2288-gamedata.base"));
        Assert.Equal(new ItemGood(EconomyCatalog.Plating, 1), setup.ItemGoodOf("2288-gamedata.base"));
        Assert.Equal(new ItemGood(EconomyCatalog.Food, 60 / VanillaEconomy.NutritionPerFood), setup.ItemGoodOf("1946-gamedata.base")); // Bread
        Assert.Equal(EconomyCatalog.Id("weapons"), setup.ItemGoodOf(map.Db.OfType(Meitou.Data.Fcs.FcsRecordType.Weapon).First().StringId)!.Good);
        Assert.Equal(EconomyCatalog.Id("armour"), setup.ItemGoodOf(map.Db.OfType(Meitou.Data.Fcs.FcsRecordType.Armour).First().StringId)!.Good);
        Assert.Null(setup.ItemGoodOf("581-gamedata.base")); // Hacksaw
    }

    [Fact]
    public void The_debug_tools_name_every_town_and_faction_and_the_quartermaster_has_an_item_for_every_good_but_meat()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        var debug = LogisticsCoreEntry.DebugFor(map.Data, map.Network);
        var system = new LogisticsSystem(map.Network, new Subscriptions().ForWorld(_ => { }), _ => { }, debug);
        system.Step(240);
        var admag = system.View!.Node("Admag", System.Numerics.Vector3.Zero)!;

        Assert.Equal(["meat"], map.Network.Economy.Catalog.Goods.Where(g => !debug.Items.ContainsKey(g.Id)).Select(g => g.Name));
        Assert.Equal(("Wheatstraw", "Bread", "Katana"),
            (debug.Items[EconomyCatalog.Id("grain")].Name, debug.Items[EconomyCatalog.Food].Name, debug.Items[EconomyCatalog.Id("weapons")].Name));
        Assert.Equal("Shek Kingdom", admag.OwnerName);
        Assert.Same(admag, system.View.Nearest(admag.Position!.Value + new System.Numerics.Vector3(100, 0, 100)));
        Assert.Contains("Admag", LogisticsDebug.Run(system.View, ["nodes", "shek"], [], default, 0, _ => { }));
        Assert.NotNull(debug.Make!(debug.Items[EconomyCatalog.Food].Record, 3));
    }
}
