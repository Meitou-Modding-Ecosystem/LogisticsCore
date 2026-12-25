using Logistics.Core.Policy;

namespace Logistics.Core.Tests;

/// <summary>
/// Fight odds by points: power 1 is the decided rule, A / (A + D); a higher power favours the stronger side more, keeps even fights even and the
/// two sides' chances adding up to one.
/// </summary>
public sealed class OddsTests
{
    [Fact]
    public void Power_one_is_the_attackers_share_of_both_sides_points()
    {
        Assert.Equal(2.0 / 3, Roads.WinChance(2_000, 1_000, 1), 12);
        Assert.Equal(0.5, Roads.WinChance(0, 0, 1));
        Assert.Equal(1, Roads.WinChance(500, 0, 1));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5.6)]
    public void A_steeper_power_favours_the_stronger_side_more_and_keeps_even_fights_even(double power)
    {
        Assert.True(Roads.WinChance(2_000, 1_000, power) > Roads.WinChance(2_000, 1_000, 1));
        Assert.True(Roads.WinChance(1_000, 2_000, power) < Roads.WinChance(1_000, 2_000, 1));
        Assert.Equal(0.5, Roads.WinChance(1_500, 1_500, power), 12);
        Assert.Equal(1, Roads.WinChance(1_200, 3_400, power) + Roads.WinChance(3_400, 1_200, power), 12);
    }

    [Fact]
    public void The_default_power_is_the_measured_one()
    {
        Assert.Equal(5.4, Roads.OddsPower);
        Assert.Equal(Roads.WinChance(3_000, 1_000, 5.4), Roads.WinChance(3_000, 1_000));
        Assert.Equal(0.98, Roads.WinChance(2_000, 1_000), 2);
    }
}
