using Logistics.Core.Policy;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// The balance runner's forecast: each stock node counts what its standing deposits (its estates' included) will dig tomorrow.
/// </summary>
public sealed class ForecastTests
{
    [Fact]
    public void A_stock_node_forecasts_at_least_its_standing_deposits_for_tomorrow()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var run = new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true);
        run.Run(1, [1]);

        var economy = run.Network.Economy;
        var digging = run.MajorNodes()
            .Where(n => run.Network.Node(n) is { State: NodeState.Standing } && !run.Network.IsPenalized(n) && !economy.IsCutOff(n))
            .ToList();
        Assert.NotEmpty(digging);
        foreach (var group in digging.SelectMany(n => economy.Deposits(n), (n, d) => (Home: run.Home(n), d.Good, d.PerDay))
            .GroupBy(x => (x.Home, x.Good)))
        {
            Assert.True(run.Tomorrow(group.Key.Home, group.Key.Good) >= group.Sum(x => x.PerDay) - 1e-9, $"{group.Key.Home} {group.Key.Good}");
        }
    }
}
