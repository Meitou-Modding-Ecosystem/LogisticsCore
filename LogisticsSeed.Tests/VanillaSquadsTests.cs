using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Simulation.Population;

namespace Logistics.Seed.Tests;

/// <summary>
/// Vanilla squad types and garrisons (docs/squad-stock.md) on a small world in memory: the Holy Nation's residents list Holy Guards; Stack adds a
/// patrol and a shop and lists a roaming caravan; a template measured at its size and one whose size the mod list changed; a nest with residents.
/// </summary>
public class VanillaSquadsTests
{
    const string Holy = "hn-f";

    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };
    static FcsReference Ref(string id, int v0 = 0, int v1 = 0) => new(id, v0, v1, 0);

    static FcsRecord Character(string id, int combatStats)
    {
        var c = Rec(id, FcsRecordType.Character, id);
        c.Ints["combat stats"] = combatStats;
        return c;
    }

    static FcsRecord Template(string id, string name, string? leader, params FcsReference[] squad)
    {
        var t = Rec(id, FcsRecordType.SquadTemplate, name);
        if (leader is not null) t.References["leader"] = [Ref(leader, 1)];
        if (squad.Length > 0) t.References["squad"] = [.. squad];
        return t;
    }

    static FcsRecord Town(string id, string name, TownType type, string? faction, params FcsReference[] residents)
    {
        var t = Rec(id, FcsRecordType.Town, name);
        t.Ints["type"] = (int)type;
        if (faction is not null) t.References["faction"] = [Ref(faction)];
        if (residents.Length > 0) t.References["residents"] = [.. residents];
        return t;
    }

    static GameDatabase Db(out FcsFile file)
    {
        var faction = Rec(Holy, FcsRecordType.Faction, "The Holy Nation");
        faction.References["residents"] = [Ref("guards", 2)];
        var stack = Town("stack", "Stack", TownType.Town, Holy, Ref("patrol", 1), Ref("shop", 3), Ref("guards", 5), Ref("none", 0));
        stack.References["roaming squads"] = [Ref("caravan", 800)];
        var den = Town("den", "Beak Den", TownType.Nest, "beasts-f", Ref("beasts", 4));
        var picks = Template("drifters", "Drifters", null);
        picks.References["choosefrom list"] = [Ref("recruit", 0), Ref("elite", 300)];
        picks.Ints["num random chars"] = 2;
        picks.Ints["num random chars max"] = 6;
        file = new FcsFile();
        file.Records.AddRange([Rec("204-gamedata.base", FcsRecordType.Faction, "Nameless"), faction, Rec("beasts-f", FcsRecordType.Faction, "Beasts"),
            Character("recruit", 30), Character("veteran", 50), Character("elite", 70),
            Template("guards", "Holy Guards", "veteran", Ref("recruit", 2, 4)),          // 1 + 3
            Template("patrol", "Holy Army Patrol", "elite", Ref("veteran", 4, 0)),       // 1 + 4, measured at 5
            Template("shop", "Shop", null), Template("caravan", "Caravan", "recruit", Ref("recruit", 6)),
            Template("beasts", "Beasts", null, Ref("recruit", 3)), picks, stack, den]);
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db;
    }

    static PopulationData Data() => PopulationData.Create(Db(out _), [
        new TownPlacement("9-test-INGAME", "stack", new Vector3(1000, 0, 2000), null),
        new TownPlacement("12-test-INGAME", "den", new Vector3(5000, 0, 5000), null)]);

    static readonly Dictionary<string, MeasuredSquad> Measured = new(StringComparer.Ordinal)
    {
        ["patrol"] = new("patrol", "Holy Army Patrol", 2850, 5, 5, Capped: false),
        ["guards"] = new("guards", "Holy Guards", 4000, 8, 8, Capped: false), // measured at size 8: the loaded template has 4, so it no longer applies
    };

    [Fact]
    public void Every_template_is_a_type_with_its_expected_size_and_members_weighted_by_count()
    {
        var types = VanillaSquads.Types(Db(out _), Measured).ToDictionary(t => t.Template);

        Assert.Equal(["beasts", "caravan", "drifters", "guards", "patrol", "shop"], types.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(4, types["guards"].Heads);
        Assert.Equal(5, types["patrol"].Heads);
        Assert.Equal(4, types["drifters"].Heads);                               // mean of 2..6 picks
        Assert.Equal(0, types["shop"].Heads);
        Assert.Null(types["shop"].StatsPointsPerHead);

        // Guards: one veteran (670) and three recruits (270).
        Assert.Equal((670 + 3 * 270) / 4.0, types["guards"].StatsPointsPerHead!.Value, 6);

        // Drifters: picks weighted 100 (0 counts as 100) to 300.
        Assert.Equal((270 * 100 + 1350 * 300) / 400.0, types["drifters"].StatsPointsPerHead!.Value, 6);
    }

    [Fact]
    public void A_measurement_applies_only_at_the_size_it_was_measured_at_and_calibrates_every_estimate()
    {
        var types = VanillaSquads.Types(Db(out _), Measured).ToDictionary(t => t.Template);

        Assert.NotNull(types["patrol"].Measured);
        Assert.Null(types["guards"].Measured);

        // The patrol: one elite and four veterans by stats, 570 per head measured.
        double stats = (1350 + 4 * 670) / 5.0, k = 570 / stats;
        Assert.Equal(k, VanillaSquads.Calibration(types.Values), 6);
        Assert.Equal(types["guards"].StatsPointsPerHead!.Value * k, types["guards"].EstimatedPointsPerHead!.Value, 6);
    }

    [Fact]
    public void Garrisons_are_the_resident_table_faction_first_without_roaming_squads_or_nests()
    {
        var garrisons = VanillaSquads.Garrisons(Data());

        Assert.Equal([
            new VanillaGarrison("town:9-test-INGAME", "guards", 2),             // the faction's entry wins over the town's repeat
            new VanillaGarrison("town:9-test-INGAME", "patrol", 1),
            new VanillaGarrison("town:9-test-INGAME", "shop", 3)], garrisons);
    }

    [Fact]
    public void The_embedded_measurements_hold_the_mercenary_baseline_and_leave_the_crossbow_outlier_out()
    {
        var merc = VanillaSquads.Measured["2671-gamedata.base"];

        Assert.Equal(2140, merc.Points);
        Assert.Equal(6, merc.Heads);
        Assert.Equal(357, merc.PointsPerHead, 0);
        Assert.False(merc.Capped);
        Assert.Equal(35, VanillaSquads.Measured.Count);
        Assert.Equal(["64397-Dialogue.mod"], VanillaSquads.Excluded.Keys);
        Assert.False(VanillaSquads.Measured.ContainsKey("64397-Dialogue.mod"));
    }

    [Fact]
    public void A_members_race_multiplies_its_stats_worth_and_an_unlisted_race_counts_one()
    {
        var db = Db(out var file);
        var races = new Dictionary<string, double>(StringComparer.Ordinal) { ["skeleton-r"] = 3, [VanillaSquads.Greenlander] = 1 };
        var bot = file.Records.Single(r => r.StringId == "veteran");
        bot.References["race"] = [Ref("skeleton-r")];
        var other = file.Records.Single(r => r.StringId == "recruit");
        other.References["race"] = [Ref("unknown-r")];
        db = new GameDatabase();
        db.Apply(file, "test.mod");

        var guards = SquadTemplate.From(db.Find("guards")!);

        Assert.Equal("skeleton-r", VanillaSquads.RaceOf(db.Find("veteran")!));
        Assert.Equal(VanillaSquads.Greenlander, VanillaSquads.RaceOf(db.Find("elite")!));
        Assert.Equal((3 * 670 + 3 * 270) / 4.0, VanillaSquads.EstimatePointsPerHead(db, guards, races)!.Value, 6);
    }

    [Fact]
    public void The_embedded_race_factors_put_skeletons_above_and_fogmen_below_the_greenlander()
    {
        var races = VanillaSquads.RaceFactors;

        Assert.Equal(1, races[VanillaSquads.Greenlander]);
        Assert.Equal(3.236, races["17946-stick_people.mod"]);
        Assert.Equal(0.553, races["42027-rebirth.mod"]);
    }

    [Theory]
    [InlineData(30, 270)]
    [InlineData(50, 670)]
    [InlineData(70, 1350)]
    public void Stats_on_the_ladder_give_the_ladder_points(int stats, double points) =>
        Assert.Equal(points, SquadPrices.PointsForStats(stats), 6);

    [Fact]
    public void Stats_between_and_beyond_the_rungs_follow_the_nearest_segment()
    {
        Assert.Equal(Math.Sqrt(270 * 670), SquadPrices.PointsForStats(40), 6);
        Assert.True(SquadPrices.PointsForStats(15) is > 100 and < 160);       // a Dust Bandit's stats near its measured 144
        Assert.Equal(10, SquadPrices.PointsForStats(-200));
        Assert.True(SquadPrices.PointsForStats(90) > 1350);
    }
}
