using Logistics.Core;
using Logistics.Runner;

namespace Logistics.Core.Tests;

/// <summary>
/// The balance runner's movement: the game's run speed and encumbrance, with a full weak caravan at 14 mph.
/// </summary>
public sealed class MovementTests
{
    [Fact]
    public void A_full_weak_caravan_walks_14_mph_and_a_game_day_at_that_pace_is_about_164000_units()
    {
        var weak = SquadRoles.Spec(SquadRole.WeakCaravan);
        double speed = Movement.Speed(weak.Stats, TradeRun.CaravanLoad * Movement.KgPerUnit / weak.Heads);

        Assert.Equal(14, speed * Movement.MphPerUnitPerSecond, 6);
        Assert.Equal(14 / 0.2237 * 24 * 1200 / 11, TradeRun.UnitsPerDay, 3);
    }

    [Fact]
    public void A_guarded_caravan_walks_slower_than_a_weak_one_and_unladen_raiders_outpace_both()
    {
        Assert.True(TradeRun.GuardedPerDay < TradeRun.UnitsPerDay);
        Assert.True(Movement.RolePerDay(SquadRole.BanditRaiders) > TradeRun.UnitsPerDay);
        Assert.True(Movement.RolePerDay(SquadRole.CityRaiders) > TradeRun.UnitsPerDay);
    }

    [Fact]
    public void Encumbrance_follows_the_games_capacity_formula()
    {
        // Strength 20: capacity 39 kg. Unladen 1; 39 kg: (39 - 1.95) / 37.05 = 1; 78 kg: (39 - 3.9) / 74.1.
        Assert.Equal(1, Movement.Encumbrance(20, 0));
        Assert.Equal(1, Movement.Encumbrance(20, 39), 6);
        Assert.Equal((39 - 3.9) / 74.1, Movement.Encumbrance(20, 78), 6);
    }
}
