using System.Globalization;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// The balance runner's levy squads: four free squads per faction, paid squads whose weekly gear grows with their number, drink by tier.
/// </summary>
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
}
