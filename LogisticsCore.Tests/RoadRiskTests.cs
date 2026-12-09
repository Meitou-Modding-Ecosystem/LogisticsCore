using Logistics.Core.Policy;
using Logistics.Runner;

namespace Logistics.Core.Tests;

/// <summary>
/// The roads' interception record that sets how much of a shipment is expected to arrive (docs/balance-runner.md, "Prices").
/// </summary>
public class RoadRiskTests
{
    static readonly (string, string) Ab = ("a", "b"), Bc = ("b", "c");

    [Fact]
    public void A_road_nobody_was_intercepted_on_costs_only_the_day_risk()
    {
        var risk = new RoadRisk();
        risk.Passed(Ab, 1);

        Assert.Equal(0, risk.Of(Ab, 1));
        Assert.Equal(Math.Pow(1 - RoadRisk.DayRisk, 2), risk.Arrives(["a", "b"], 2, 1), 9);
    }

    [Fact]
    public void A_route_loses_the_intercepted_share_of_every_road_on_it()
    {
        var risk = new RoadRisk();
        risk.Passed(Ab, 1);
        risk.Taken(Ab, 2);
        for (int i = 0; i < 3; i++) risk.Passed(Bc, 1);
        risk.Taken(Bc, 1);

        Assert.Equal(0.5, risk.Of(Ab, 2), 9);
        Assert.Equal(0.25, risk.Of(Bc, 2), 9);
        Assert.Equal(0.5 * 0.75 * (1 - RoadRisk.DayRisk), risk.Arrives(["a", "b", "c"], 1, 2), 9);
    }

    [Fact]
    public void A_road_forgets_interceptions_older_than_its_window()
    {
        var risk = new RoadRisk();
        risk.Taken(Ab, 1);

        Assert.Equal(1, risk.Of(Ab, RoadRisk.RiskDays));
        Assert.Equal(0, risk.Of(Ab, RoadRisk.RiskDays + 1));
        risk.Forget(RoadRisk.RiskDays + 1);
        Assert.Equal(0, risk.Of(Ab, 1));
    }

    [Fact]
    public void A_road_counts_the_caravans_taken_on_it_within_its_window()
    {
        var risk = new RoadRisk();
        risk.Taken(Ab, 1);
        risk.Taken(Ab, 2);
        risk.Passed(Ab, 2);

        Assert.Equal(2, risk.TakenCount(Ab, 2));
        Assert.Equal(1, risk.TakenCount(Ab, RoadRisk.RiskDays + 1));
        Assert.Equal(0, risk.TakenCount(Bc, 2));
    }
}
