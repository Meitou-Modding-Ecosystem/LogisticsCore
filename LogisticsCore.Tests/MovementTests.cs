using Logistics.Core.Policy;
using Logistics.Core;
using Logistics.Runner;

namespace Logistics.Core.Tests;

/// <summary>
/// The balance runner's movement: the game's run speed and encumbrance; a full load slows a weak caravan at athletics 26 to 14 mph (the cargo
/// weight), and its runners' athletics carry it at 18 mph.
/// </summary>
public sealed class MovementTests
{
    [Fact]
    public void A_full_load_would_slow_a_weak_caravan_at_athletics_26_to_14_mph_and_its_runners_carry_it_at_18()
    {
        var weak = SquadRoles.Spec(SquadRole.WeakCaravan);
        double kgPerHead = TradeRun.CaravanLoad * Movement.KgPerUnit / weak.Heads;

        Assert.Equal(14, Movement.Speed(weak.Stats, kgPerHead) * Movement.MphPerUnitPerSecond, 6);
        Assert.Equal(18, Movement.Mph(TradeRun.UnitsPerDay), 1);
    }

    [Fact]
    public void A_guarded_caravan_walks_slower_than_a_weak_one_and_unladen_raiders_outpace_only_the_guarded()
    {
        Assert.True(TradeRun.GuardedPerDay < TradeRun.UnitsPerDay);
        Assert.True(Movement.RolePerDay(SquadRole.BanditRaiders) > TradeRun.GuardedPerDay);
        Assert.True(Movement.RolePerDay(SquadRole.BanditRaiders) < TradeRun.UnitsPerDay);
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
