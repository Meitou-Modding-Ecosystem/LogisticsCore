using Logistics.Core.Policy;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// The balance runner's signature goods and the minors' treasuries (docs/balance-runner.md "Signature goods", "Minor treasury").
/// </summary>
public sealed class SignatureTests
{
    #region Catalogue

    [Fact]
    public void Every_major_and_minor_makes_one_signature_good()
    {
        Assert.Equal(35, SignatureCatalog.All.Count);
        Assert.Equal(35, SignatureCatalog.All.Select(s => s.Maker).Distinct().Count());
        Assert.Equal(35, SignatureCatalog.All.Select(s => s.Id).Distinct().Count());
        Assert.Equal(27, SignatureCatalog.MinorHostility.Count);
        Assert.All(SignatureCatalog.MinorHostility.Keys, m => Assert.Contains(SignatureCatalog.All, s => s.Maker == m));
    }

    [Fact]
    public void Fishmen_skeleton_legion_and_skin_bandits_trade_with_nobody()
    {
        string[] closed = [.. SignatureCatalog.MinorHostility.Keys.Where(SignatureCatalog.TradesWithNobody).Order(StringComparer.Ordinal)];

        Assert.Equal(["Fishmen", "Skeleton Legion", "Skin Bandits"], closed);
        Assert.True(SignatureCatalog.MinorHostile("Skin Bandits", "Swampers"));
        Assert.False(SignatureCatalog.MinorHostile("Fisher", "United Cities"));
    }

    [Fact]
    public void Only_the_fighting_bands_are_barred_from_smugglers()
    {
        string[] bands = [.. SignatureCatalog.All.Where(s => s.Band).Select(s => s.Id).Order(StringComparer.Ordinal)];

        Assert.Equal(["death-seekers", "reaver-warband", "soldier-drones"], bands);
    }

    [Fact]
    public void Bans_keep_slaves_and_captives_from_abolitionists_and_salvage_from_the_holy_nation()
    {
        foreach (string id in new[] { "slaves", "captives" })
            Assert.Equal(["Shek Kingdom", "Tech Hunters", "Western Hive"], SignatureCatalog.Of(id).Refused.Order(StringComparer.Ordinal));

        Assert.Equal(["The Holy Nation"], SignatureCatalog.Of("ancient-salvage").Refused);
        Assert.Equal(["Western Hive"], SignatureCatalog.Of("soldier-drones").Refused);
        Assert.Equal(["Shek Kingdom", "Western Hive"], SignatureCatalog.Of("champions-tourney").Refused);
    }

    [Fact]
    public void Rebuild_goods_and_protection_never_stack_at_one_node()
    {
        string[] rebuild = [.. SignatureCatalog.All.Where(s => s.Group == "rebuild").Select(s => s.Id).Order(StringComparer.Ordinal)];

        Assert.Equal(["bastion-engineers", "copper-alloy", "imperial-engineering", "protection"], rebuild);
    }

    [Fact]
    public void A_minor_wants_a_week_of_strong_upkeep_its_raise_and_two_raids_of_food()
    {
        Assert.Equal(40, MinorFactions.HireCost);
        Assert.Equal(30, MinorFactions.StrongRaise);
        Assert.Equal(6 + 30 + 80, MinorFactions.Need);
    }

    #endregion

    #region Making and trading

    [Fact]
    public void Each_maker_makes_one_on_the_cycles_first_day_and_one_more_by_worker_days()
    {
        var run = Run(raids: false);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        run!.Run(15, [15]);

        var makers = run.Majors.Concat(run.Minors!.All.Select(m => m.Id)).ToList();
        Assert.All(makers, f => Assert.InRange(run.Signatures!.Of(f).Made, 2, 3));
        Assert.All(makers, f => Assert.Equal(run.Signatures!.Held(f).Count, run.Signatures.Held(f).Distinct().Count()));
    }

    [Fact]
    public void A_hostile_buyer_pays_the_smugglers_markup_and_never_gets_a_band()
    {
        var run = Run(raids: false);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        var sig = run!.Signatures!;
        string hn = Major(run, "The Holy Nation"), uc = Major(run, "United Cities"), shek = Major(run, "Shek Kingdom");
        var fenced = SignatureCatalog.Of("fenced-goods");
        var offer = sig.Offer(Minor(run, "Holy Nation Outlaws"), hn, fenced, 1);

        Assert.NotNull(offer);
        Assert.True(offer!.Smuggled);
        Assert.Equal(sig.BestUse(hn, fenced, 1).Worth / SignatureCatalog.SmugglerMarkup, offer.Net, 6);
        Assert.Null(sig.Offer(Minor(run, "Reavers"), uc, SignatureCatalog.Of("reaver-warband"), 1));
        Assert.Null(sig.Offer(Minor(run, "Fishmen"), hn, SignatureCatalog.Of("island-lab-salvage"), 1));
        Assert.Null(sig.Offer(Minor(run, "Manhunters"), shek, SignatureCatalog.Of("captives"), 1));
    }

    #endregion

    #region Effects

    [Fact]
    public void A_temporary_deposit_digs_its_good_every_day_it_lasts()
    {
        var run = Run(raids: false);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        var (faction, node) = Town(run!, "The Holy Nation");
        var ore = SignatureCatalog.Of("iron-ore");
        double before = run.Network.Economy.Amount(node, ore.Good!);
        run.Signatures!.Use(faction, ore, node, 1);
        run.Signatures.Tick(2);

        Assert.Equal(before + ore.Amount, run.Network.Economy.Amount(node, ore.Good!), 6);
        run.Signatures.Tick(ore.Days + 1);
        Assert.Equal(before + ore.Amount, run.Network.Economy.Amount(node, ore.Good!), 6);
    }

    [Fact]
    public void Protection_keeps_a_towns_facilities_from_being_wrecked()
    {
        var run = Run(raids: false);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        var (faction, node) = Town(run!, "United Cities");
        Assert.False(run.Signatures!.NoWreck(node));
        run.Signatures.Use(faction, SignatureCatalog.Of("protection"), node, 1);

        Assert.True(run.Signatures.NoWreck(node));
    }

    [Fact]
    public void Captives_are_worth_four_times_as_much_while_workers_lie_dead_and_bring_them_back()
    {
        var run = Run(raids: false);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        string faction = Major(run!, "United Cities");
        var captives = SignatureCatalog.Of("captives");
        var eco = run.Network.Economy;
        var facility = run.FactionNodes(faction).SelectMany(eco.Facilities).First(f => f.State == FacilityState.Working && f.Workers > 0);
        string node = run.Home(facility.NodeId);
        double calm = run.Signatures!.Worth(captives, node, 1);
        eco.HitWorkers(facility.Id, 0, 72, 1);

        Assert.Equal(4 * calm, run.Signatures.Worth(captives, node, 2), 6);
        run.Signatures.Use(faction, captives, node, 2);
        run.Signatures.WorkersKilled(node, facility.Id, 1);
        Assert.Equal(0, eco.Dead(facility.Id));
    }

    [Fact]
    public void Dread_lifts_a_towns_defenders_by_the_measured_guard_and_watch_factors()
    {
        var run = Run(raids: true);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        var (_, node) = Town(run!, "United Cities");
        double factor = run!.Defenders.AttackFactor(node);
        Assert.InRange(factor, SignatureCatalog.GuardAttackFactor, SignatureCatalog.WatchAttackFactor);
        Assert.True(run.Defenders.Points(node) > 0);
    }

    #endregion

    #region Minors

    [Fact]
    public void A_minor_earns_daily_food_and_turns_a_fifth_of_its_treasury_into_food_every_three_days_only_while_short()
    {
        var run = Run(raids: false);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        var minors = run!.Minors!;
        var m = minors.Of(Minor(run, "Fisher"))!;
        var eco = run.Network.Economy;
        string plating = EconomyCatalog.Plating;
        string food = EconomyCatalog.Food;
        eco.AddGoods(m.Capital, plating, 10);
        minors.Day(MinorFactions.ConvertEvery);
        Assert.Equal(10, eco.Amount(m.Capital, plating), 6);
        Assert.Equal(MinorFactions.Need + MinorFactions.DailyFood, eco.Amount(m.Capital, food), 6);

        eco.TakeGoods(m.Capital, food, eco.Amount(m.Capital, food));
        minors.Day(MinorFactions.ConvertEvery + 1);
        Assert.Equal(10, eco.Amount(m.Capital, plating), 6);
        Assert.Equal(MinorFactions.DailyFood, eco.Amount(m.Capital, food), 6);

        minors.Day(2 * MinorFactions.ConvertEvery);
        Assert.Equal(10 * (1 - MinorFactions.ConvertShare), eco.Amount(m.Capital, plating), 6);
        double cats = minors.Price(m, plating) / minors.Price(m, food);
        Assert.Equal(2 * MinorFactions.DailyFood + 10 * MinorFactions.ConvertShare * cats, eco.Amount(m.Capital, food), 6);
    }

    [Fact]
    public void A_minors_free_squads_always_come_back_and_a_wealthy_minor_buys_a_strong_one()
    {
        var run = Run(raids: false);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        var minors = run!.Minors!;
        var m = minors.Of(Minor(run, "Fisher"))!;
        double weak = minors.Defence(m.Capital);
        Assert.Equal(SquadRoles.Spec(SquadRole.Warlords).Heads, m.Guard);
        Assert.True(weak > SquadRoles.Spec(SquadRole.Warlords).Points);

        minors.Fought(m.Capital, lost: true, dead: 1, day: 1, _ => 0);
        Assert.Equal(0, minors.Defence(m.Capital));
        minors.Day(MinorFactions.WeakBackDays);
        Assert.Equal(0, minors.Defence(m.Capital));
        minors.Day(1 + MinorFactions.WeakBackDays);
        Assert.Equal(weak, minors.Defence(m.Capital), 6);
        Assert.False(m.HasStrong);

        var eco = run.Network.Economy;
        var warlords = SquadRoles.Spec(SquadRole.Warlords);
        double reserve = (MinorFactions.StrongRaise + MinorFactions.ReserveWeeks * warlords.Heads * MinorFactions.UpkeepFood)
            * minors.Price(m, EconomyCatalog.Food);
        eco.AddGoods(m.Capital, EconomyCatalog.Plating, 1.01 * reserve / minors.Price(m, EconomyCatalog.Plating));
        minors.Day(10);
        Assert.True(m.HasStrong);
        Assert.True(minors.Defence(m.Capital) > weak);
    }

    [Fact]
    public void A_minor_pays_food_to_hire_raiders_and_cannot_raid_without_it()
    {
        var run = Run(raids: false);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        var minors = run!.Minors!;
        string reavers = Minor(run, "Reavers");
        var eco = run.Network.Economy;
        string capital = minors.Capital(reavers)!;
        double food = eco.Amount(capital, EconomyCatalog.Food);

        Assert.True(minors.HireRaid(reavers));
        Assert.Equal(food - MinorFactions.HireCost, eco.Amount(capital, EconomyCatalog.Food), 6);
        eco.TakeGoods(capital, EconomyCatalog.Food, eco.Amount(capital, EconomyCatalog.Food));
        Assert.False(minors.HireRaid(reavers));
    }

    [Fact]
    public void A_raider_minor_raids_another_minors_capital_when_it_is_a_fat_target()
    {
        var run = Run(raids: true);
        Assert.SkipWhen(run is null, "No Kenshi install.");

        var minors = run!.Minors!;
        var prey = RaidRun.RaiderNodes(run)
            .SelectMany(n => minors.All.Where(m => m.Id != run.Owner(n) && run.RoadDays(n, m.Capital) <= RaidRun.MinorRange))
            .Select(m => m.Capital)
            .Distinct()
            .ToList();
        Assert.NotEmpty(prey);

        var eco = run.Network.Economy;
        foreach (string capital in prey)
        {
            foreach (var good in eco.Catalog.Goods) eco.AddGoods(capital, good.Id, 1000);
        }

        for (int day = 0; day < RaidRun.RaidEvery; day++) run.Raids!.Raids(day);
        Assert.True(minors.All.Sum(m => m.AtMinors) > 0);
    }

    #endregion

    #region Helpers

    /// <summary>
    /// A trade run on the base game's map with starting stores, or null without the game.
    /// </summary>
    static TradeRun? Run(bool raids)
    {
        var install = GameInstall.Locate();
        if (install is null) return null;

        var map = StockReport.Load(install, mods: false, _ => { }, TradeRun.Rules());
        return new TradeRun(map, calibrate: false, stores: true, raids, null, RepeatHit.Wreck);
    }

    /// <summary>
    /// A major's faction id by name.
    /// </summary>
    static string Major(TradeRun run, string name) => run.Majors.First(f => run.Name(f) == name);

    /// <summary>
    /// A minor's faction id by name.
    /// </summary>
    static string Minor(TradeRun run, string name) => run.Minors!.All.First(m => m.Name == name).Id;

    /// <summary>
    /// A major and its first stock node.
    /// </summary>
    static (string Faction, string Node) Town(TradeRun run, string name)
    {
        string faction = Major(run, name);
        return (faction, run.StockNodes().Where(n => run.Owner(n) == faction).Order(StringComparer.Ordinal).First());
    }

    #endregion
}
