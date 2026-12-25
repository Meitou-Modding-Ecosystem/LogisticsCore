using Logistics.Core.Policy;

namespace Logistics.Core.Tests;

/// <summary>
/// Towns and factions starving separately (docs/logistics-core.md "Starving").
/// </summary>
public sealed class HungerTests
{
    [Fact]
    public void A_town_starves_while_its_faction_eats_well()
    {
        var hunger = new Hunger();
        for (int day = 1; day <= Hunger.Days; day++)
        {
            hunger.Ate("squin", "shek", day, need: 10, eaten: 2);
            hunger.Ate("admag", "shek", day, need: 30, eaten: 30);
        }

        Assert.True(hunger.TownStarving("squin", Hunger.Days));
        Assert.False(hunger.TownStarving("admag", Hunger.Days));
        Assert.False(hunger.FactionStarving("shek", Hunger.Days));
        Assert.Equal(32.0 / 40, hunger.FactionFed("shek", Hunger.Days), 9);
    }

    [Fact]
    public void A_faction_starves_while_none_of_its_towns_is_under_half_on_its_own_only_when_all_together_are()
    {
        var hunger = new Hunger();
        hunger.Ate("a", "f", 1, need: 10, eaten: 4);
        hunger.Ate("b", "f", 1, need: 10, eaten: 6);

        Assert.True(hunger.TownStarving("a", 1));
        Assert.False(hunger.TownStarving("b", 1));
        Assert.False(hunger.FactionStarving("f", 1));
        Assert.Equal(0.5, hunger.FactionFed("f", 1), 9);
    }

    [Fact]
    public void Only_the_last_week_counts_and_a_town_with_no_record_ate_all_it_needed()
    {
        var hunger = new Hunger();
        hunger.Ate("town", "f", 1, need: 10, eaten: 0);
        for (int day = 2; day <= Hunger.Days; day++) hunger.Ate("town", "f", day, need: 10, eaten: 10);
        double withFirst = hunger.TownFed("town", Hunger.Days);
        hunger.Ate("town", "f", Hunger.Days + 1, need: 10, eaten: 10);

        Assert.Equal((Hunger.Days - 1) / (double)Hunger.Days, withFirst, 9);
        Assert.Equal(1, hunger.TownFed("town", Hunger.Days + 1), 9);
        Assert.Equal(1, hunger.TownFed("elsewhere", 5));
        Assert.False(hunger.FactionStarving("nobody", 5));
    }
}
