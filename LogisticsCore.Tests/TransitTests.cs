using Logistics.Core.Policy;

namespace Logistics.Core.Tests;

/// <summary>
/// Goods on the road in the balance runner.
/// </summary>
public sealed class TransitTests
{
    [Fact]
    public void A_caravan_sent_while_arrivals_are_handled_stays_on_the_road()
    {
        List<(int Day, string Good)> transit = [(1, "food"), (2, "signature"), (5, "iron")];

        foreach (var t in TradeRun.TakeDue(transit, 2, t => t.Day))
            if (t.Good == "signature") transit.Add((2, "sold on"));

        Assert.Equal([(5, "iron"), (2, "sold on")], transit);
        Assert.Single(TradeRun.TakeDue(transit, 2, t => t.Day));
    }

    [Fact]
    public void Only_goods_due_by_the_day_arrive()
    {
        List<(int Day, string Good)> transit = [(3, "a"), (4, "b"), (2, "c")];

        var arrived = TradeRun.TakeDue(transit, 3, t => t.Day);

        Assert.Equal([(3, "a"), (2, "c")], arrived);
        Assert.Equal([(4, "b")], transit);
    }
}
