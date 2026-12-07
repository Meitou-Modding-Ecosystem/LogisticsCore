using System.Globalization;
using System.Text.RegularExpressions;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// The balance runner's raid cadence: every town raids on one day in <see cref="RaidRun.RaidEvery"/> at most.
/// </summary>
public sealed class RaidCadenceTests
{
    [Fact]
    public void Towns_raid_at_most_once_every_three_days()
    {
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
}
