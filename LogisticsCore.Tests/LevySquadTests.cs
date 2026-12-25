using Logistics.Core.Policy;
using System.Globalization;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// The balance runner's levy squads: four free squads per faction, paid squads whose weekly gear grows with their number, drink by tier.
/// </summary>
[Collection(nameof(PlainOdds))]
public sealed class LevySquadTests
{
    [Fact]
    public void Each_paid_squad_costs_one_more_weapon_and_armour_a_week_than_the_last()
    {
        Assert.Equal([1, 2, 3, 4], Enumerable.Range(1, 4).Select(LevySquads.WeekGear));
        Assert.Equal(0, LevySquads.WeekGearAll(0));
        Assert.Equal(10, LevySquads.WeekGearAll(4));
    }

    [Fact]
    public void Recruits_drink_nothing_veterans_one_and_elites_two_a_week()
    {
        Assert.Equal(0, LevySquads.DrinkPerWeek(Tier.Recruit));
        Assert.Equal(1, LevySquads.DrinkPerWeek(Tier.Veteran));
        Assert.Equal(2, LevySquads.DrinkPerWeek(Tier.Elite));
    }

    [Fact]
    public void Every_major_starts_with_four_free_squads_and_pays_for_the_rest()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        string report = new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true)
        {
            UseSignatures = false, // a signature good's recruits would join on day 1
        }.Run(1, [1]);

        var rows = report.Split('\n')
            .SkipWhile(l => !l.StartsWith("| Faction", StringComparison.Ordinal))
            .Skip(2)
            .TakeWhile(l => l.StartsWith("| ", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(8, rows.Count);
        Assert.All(rows, r =>
        {
            string squads = r.Split('|')[11].Trim();
            string[] parts = squads.Split(';')[0].Split('/');
            Assert.Equal(LevySquads.FreeSquads, int.Parse(parts[0].Trim(), CultureInfo.InvariantCulture));
            Assert.Equal(0, int.Parse(parts[1].Trim(), CultureInfo.InvariantCulture));
        });
    }

    [Fact]
    public void A_city_guard_loses_points_in_shoddy_gear_and_a_city_watch_gains_in_paid_gear()
    {
        Assert.Equal(1, DefenceSquads.GearFactor(SquadRole.CityGuard, shoddy: false));
        Assert.True(DefenceSquads.GearFactor(SquadRole.CityGuard, shoddy: true) < 1);
        Assert.Equal(1, DefenceSquads.GearFactor(SquadRole.CityWatch, shoddy: true));
        Assert.True(DefenceSquads.GearFactor(SquadRole.CityWatch, shoddy: false) > 1);
    }

    [Fact]
    public void Towns_without_spare_gear_raise_defence_squads_in_shoddy_gear()
    {
        using var odds = PlainOdds.Use();
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var run = new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: true, stores: true, raids: true,
            null, RepeatHit.Wreck) { UseSignatures = false };
        string report = run.Run(30, [30]);

        var shoddy = System.Text.RegularExpressions.Regex.Matches(report, @"keeps (\d+) paid defence squads \((\d+) in shoddy gear\)");
        Assert.NotEmpty(shoddy);
        Assert.Contains(shoddy, m => int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) > 0);
    }

    [Fact]
    public void A_stress_test_hits_the_factions_busiest_town_every_raid_day_with_the_raids_points_added()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
        string shek = map.Network.Nodes().Select(n => n.Owner).OfType<string>().First(o => map.Db.Find(o)?.Name == "Shek Kingdom");
        var run = new TradeRun(map, calibrate: true, stores: true, raids: true, null, RepeatHit.Wreck)
        {
            UseSignatures = false,
            Stress = new StressPlan(shek, 1_800, 15_000, From: 2, Days: 9),
        };
        string report = run.Run(15, [15]);

        Assert.Contains("Stress on Shek Kingdom: 3 raids of 16,800 points (1,800 strong + 15,000 to the end)", report);
    }
}
