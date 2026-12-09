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
        // 1,200 raiders: 1,200 / 3,200 against a guarded caravan (2,000), 1,200 / 2,000 against a weak one (800) that stays (74%).
        Assert.Equal(0.375 / (0.74 * 0.6), TradeRun.GuardedLossRatio, 6);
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
