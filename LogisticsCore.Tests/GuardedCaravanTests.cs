using Logistics.Core.Policy;
using Logistics.Runner;

namespace Logistics.Core.Tests;

/// <summary>
/// The balance runner's guarded caravans: picked by cargo value against the road's risk, the guard's worth set by points.
/// </summary>
public sealed class GuardedCaravanTests
{
    [Fact]
    public void A_guarded_caravan_loses_less_to_bandit_raiders_by_points()
    {
        // 1,200 raiders against a guarded caravan (2,000) and against a weak one (800) that stays (74%), each by the odds power.
        double guarded = Roads.WinChance(1_200, 2_000), weak = Roads.WinChance(1_200, 800);
        Assert.Equal(guarded / (0.74 * weak), TradeRun.GuardedLossRatio, 6);
        Assert.True(TradeRun.GuardedLossRatio < 1);
    }

    [Fact]
    public void Valuable_cargo_on_a_risky_road_goes_guarded_and_cheap_or_safe_cargo_goes_weak()
    {
        // The guard's 5 extra heads eat 0.1 food a day each: 1 food (10 cats) over 2 days.
        Assert.True(TradeRun.WorthGuarding(value: 10_000, risk: 0.01, days: 2, foodCats: 10));
        Assert.False(TradeRun.WorthGuarding(value: 1_000, risk: 0.01, days: 2, foodCats: 10));
        Assert.False(TradeRun.WorthGuarding(value: 10_000, risk: 0, days: 2, foodCats: 10));
    }
}
