using Logistics.Core.Policy;
using System.Globalization;
using System.Text.RegularExpressions;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// The balance runner's raid cadence: every town raids on one day in <see cref="RaidRun.RaidEvery"/> at most.
/// </summary>
[Collection(nameof(PlainOdds))]
public sealed class RaidCadenceTests
{
    [Fact]
    public void Towns_raid_at_most_once_every_three_days()
    {
        using var odds = PlainOdds.Use();
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        const int days = 30;
        var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
        var run = new TradeRun(map, calibrate: false, stores: true, raids: true, null, RepeatHit.Wreck);
        string report = run.Run(days, [days]);

        var rows = Regex.Matches(report, @"\| [^|\n]+ \| (\d+) / (\d+) / \d+ / \d+ / \d+ \|");
        Assert.Equal(run.Majors.Count, rows.Count);
        int bands = rows.Sum(r => int.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture));
        int minors = rows.Sum(r => int.Parse(r.Groups[2].Value, CultureInfo.InvariantCulture));
        int rounds = (days + RaidRun.RaidEvery - 1) / RaidRun.RaidEvery;
        Assert.True(minors > 0, report);
        Assert.True(minors <= RaidRun.RaiderNodes(run).Count() * rounds, $"{minors} minor raids");
        Assert.True(bands <= run.StockNodes().Count() * rounds, $"{bands} war bands");
    }

    [Fact]
    public void A_town_recovering_from_a_lost_raid_loses_far_less_to_later_raids()
    {
        using var odds = PlainOdds.Use();
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
        string report = new TradeRun(map, calibrate: false, stores: true, raids: true, null, RepeatHit.Wreck).Run(60, [60]);

        var row = Regex.Match(report, @"\| United Cities \| [\d /]+ \| (\d+) \| \d+ \| \d+ \| ([\d,]+) / [\d,]+ \|");
        var recovering = Regex.Match(report, @"([\d,]+) won raids hit United Cities's towns while they recovered and took ([\d,]+) units\.");
        Assert.True(row.Success && recovering.Success, report);
        double won = Count(row, 1) - Count(recovering, 1);
        double perWin = (Count(row, 2) - Count(recovering, 2)) / won;
        double perRecovering = Count(recovering, 2) / Count(recovering, 1);
        Assert.True(perRecovering < perWin / 2, $"{perRecovering:0} a raid while recovering, {perWin:0} otherwise");
    }

    static double Count(Match m, int group) => double.Parse(m.Groups[group].Value.Replace(",", ""), CultureInfo.InvariantCulture);
}
