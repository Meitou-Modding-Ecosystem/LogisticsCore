using Logistics.Seed;
using Meitou.Simulation;

namespace Logistics.Core.Tests;

/// <summary>
/// Squad types and squad stock (docs/squad-stock.md, LogisticsCore #46): the catalog with the dependents' types and values, garrisons, people with
/// tiers, knockouts that recover, deaths, moves, prices, maintenance, events, the hash and the save. Stack (Holy Nation) starts with 3 patrols of
/// 4; the Hub stocks nobody.
/// </summary>
public class SquadStockTests
{
    const string Holy = "hn-f", Shek = "shek-f";
    const string Stack = "town:9-test", Hub = "town:10-test";
    const string Patrol = "vanilla:patrol", Bandits = "vanilla:bandits";

    static readonly NodeSeed[] Seeds =
    [
        new(Stack, "Stack", NodeKind.Ownable, Holy, [Holy, Shek]),
        new(Hub, "The Hub", NodeKind.Ownable, null, []),
    ];

    static readonly VanillaSquadType[] Vanilla =
    [
        new("patrol", "Holy Army Patrol", Holy, 4, 400, 570, new MeasuredSquad("patrol", "Holy Army Patrol", 2280, 4, 4, Capped: false)),
        new("bandits", "Dust Bandits", null, 10, 100, 140, null),
        new("shop", "Shop", null, 0, null, null, null),
    ];

    static readonly VanillaGarrison[] Garrisons = [new(Stack, "patrol", 3)];

    static LogisticsNetwork Network(SquadRules? rules = null, List<string>? log = null)
    {
        rules ??= new SquadRules();
        var catalog = SquadCatalog.Build(Vanilla, rules, m => log?.Add(m));
        var garrisons = catalog.Garrisons(Garrisons, rules, new HashSet<string>([Stack, Hub]), m => log?.Add(m));
        return new LogisticsNetwork(Seeds, new OwnerRules(), 100, m => log?.Add(m), catalog, garrisons);
    }

    #region Types

    [Fact]
    public void Vanilla_types_take_the_measurement_else_the_estimate_and_the_nearest_tier()
    {
        var catalog = Network().Squads.Catalog;

        var patrol = catalog.Find(Patrol)!;
        Assert.Equal((570.0, Tier.Veteran, ValueSource.Measured), (patrol.PointsPerHead, patrol.BaseTier, patrol.Source));
        var bandits = catalog.Find(Bandits)!;
        Assert.Equal((140.0, Tier.Recruit, ValueSource.Estimated), (bandits.PointsPerHead, bandits.BaseTier, bandits.Source));
        Assert.Equal(SquadPrices.LadderPoints(Tier.Recruit), catalog.Find("vanilla:shop")!.PointsPerHead);
    }

    [Fact]
    public void A_capped_measurement_is_a_floor_the_estimate_can_raise()
    {
        var capped = new VanillaSquadType("shek", "Shek Patrol", Shek, 8, 600, 900, new MeasuredSquad("shek", "Shek Patrol", 6000, 8, 8, Capped: true));

        Assert.Equal(900, SquadCatalog.FromVanilla(capped).PointsPerHead);
        Assert.Equal(750, SquadCatalog.FromVanilla(capped with { EstimatedPointsPerHead = 300 }).PointsPerHead);
    }

    [Fact]
    public void Prices_follow_the_mercenary_baseline_and_a_promotion_multiplies_worth()
    {
        // The plan's anchor: the Mercenary patrol (21.42 Dust Bandits on Meitou 0.26.3) costs about 2,000 cats.
        Assert.InRange(SquadPrices.Cats(2142), 1950, 2050);

        var patrol = Network().Squads.Catalog.Find(Patrol)!;
        Assert.Equal(570, patrol.Worth(Tier.Veteran));
        Assert.Equal(1140, patrol.Worth(Tier.Elite));
        Assert.Equal(228, patrol.Worth(Tier.Recruit));
        Assert.Equal(570 * 0.93, patrol.Cats(Tier.Veteran), 6);
        Assert.Equal(2280, patrol.SquadWorth);
    }

    [Fact]
    public void Dependents_define_types_and_overwrite_values_the_last_winning_and_an_overwrite_logged()
    {
        var rules = new SquadRules();
        rules.Define("dustlife", "dustlife:levy", "Levy", null, Holy, 6, 200, Tier.Recruit);
        rules.SetValue("war.orchestration", Patrol, 800, null);
        rules.SetValue("dustlife", Patrol, 1500, Tier.Elite);
        rules.SetValue("dustlife", "vanilla:missing", 100, null);
        var log = new List<string>();

        var catalog = Network(rules, log).Squads.Catalog;

        Assert.Equal((200.0, ValueSource.Mod, "dustlife"), (catalog.Find("dustlife:levy")!.PointsPerHead, catalog.Find("dustlife:levy")!.Source,
            catalog.Find("dustlife:levy")!.SetBy));
        var patrol = catalog.Find(Patrol)!;
        Assert.Equal((1500.0, Tier.Elite, ValueSource.Mod, "dustlife"), (patrol.PointsPerHead, patrol.BaseTier, patrol.Source, patrol.SetBy));
        Assert.Contains(log, m => m.Contains("dustlife overwrote war.orchestration's value for vanilla:patrol"));
        Assert.Contains(log, m => m.Contains("vanilla:missing"));
    }

    [Fact]
    public void A_definition_needs_the_mods_prefix_a_new_id_and_positive_values_and_closes_when_frozen()
    {
        var rules = new SquadRules();
        rules.Define("a.mod", "a.mod:x", "X", null, null, 5, 100, Tier.Recruit);

        Assert.Throws<ArgumentException>(() => rules.Define("a.mod", "b.mod:x", "X", null, null, 5, 100, Tier.Recruit));
        Assert.Throws<ArgumentException>(() => rules.Define("a.mod", "a.mod:", "X", null, null, 5, 100, Tier.Recruit));
        Assert.Throws<ArgumentException>(() => rules.Define("a.mod", "a.mod:x", "X", null, null, 5, 100, Tier.Recruit));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.Define("a.mod", "a.mod:y", "Y", null, null, 5, 0, Tier.Recruit));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.SetValue("a.mod", Patrol, double.NaN, null));

        rules.Freeze();
        Assert.Throws<InvalidOperationException>(() => rules.SetGarrison("a.mod", Stack, Patrol, 1));
    }

    #endregion

    #region Garrisons

    [Fact]
    public void A_node_starts_with_its_garrison_at_the_base_tier_fighting_for_the_type_faction_else_the_holder()
    {
        var rules = new SquadRules();
        rules.SetGarrison("dustlife", Stack, Bandits, 1);
        var squads = Network(rules).Squads;

        var people = squads.People(Stack);
        Assert.Equal(22, people.Count);
        Assert.All(people.Where(p => p.SquadType == Patrol), p => Assert.Equal((Holy, Tier.Veteran, PersonState.Ready), (p.Faction, p.Tier, p.State)));
        Assert.All(people.Where(p => p.SquadType == Bandits), p => Assert.Equal(Holy, p.Faction));    // no faction of its own: the holder's
        Assert.Equal(Enumerable.Range(1, 22).Select(i => (long)i), people.Select(p => p.Id));
        Assert.Empty(squads.People(Hub));
    }

    [Fact]
    public void A_dependents_garrison_replaces_the_vanilla_count_and_bad_entries_are_logged()
    {
        var rules = new SquadRules();
        rules.SetGarrison("war.orchestration", Stack, Patrol, 1);
        rules.SetGarrison("dustlife", Stack, Patrol, 0);
        rules.SetGarrison("dustlife", Hub, Patrol, 2);
        rules.SetGarrison("dustlife", "town:missing", Patrol, 2);
        rules.SetGarrison("dustlife", Hub, "vanilla:missing", 2);
        var log = new List<string>();

        var squads = Network(rules, log).Squads;

        Assert.Empty(squads.People(Stack));
        Assert.Equal(8, squads.People(Hub).Count);
        Assert.All(squads.People(Hub), p => Assert.Equal(Holy, p.Faction));                         // the type's faction, though the Hub has no holder
        Assert.Contains(log, m => m.Contains("town:missing"));
        Assert.Contains(log, m => m.Contains("vanilla:missing"));
    }

    #endregion

    #region Commands

    [Fact]
    public void Upkeep_follows_people_sent_away_and_the_summary_sums_worth_and_cats()
    {
        var network = Network();
        var squads = network.Squads;
        var before = squads.Summary(Stack)!;
        Assert.Equal((12, 0), (before.Ready, before.KnockedOut));
        Assert.Equal(12 * 570, before.Points, 6);
        Assert.Equal(12 * 150, before.MaintenanceCatsPerWeek);

        foreach (var p in squads.People(Stack).Take(8)) Assert.Equal(StockResult.Done, squads.Move(p.Id, Hub));

        Assert.Equal(4 * 150, squads.Summary(Stack)!.MaintenanceCatsPerWeek);
        Assert.Equal(8 * 150, squads.Summary(Hub)!.MaintenanceCatsPerWeek);
        Assert.Equal([new SquadCount(Patrol, Tier.Veteran, 8, 0)], squads.Summary(Hub)!.Counts);
        Assert.Equal(8, network.Pending.OfType<PersonMoved>().Count(e => e.NodeId == Stack && e.To == Hub));
    }

    [Fact]
    public void A_knocked_out_person_recovers_after_the_time_and_a_dead_one_never_returns()
    {
        var network = Network();
        var squads = network.Squads;
        Assert.Equal(StockResult.Done, squads.KnockOut(1, 10));
        Assert.Equal(StockResult.NoChange, squads.KnockOut(1, 10));
        Assert.Equal(StockResult.Done, squads.Kill(2));
        Assert.Equal(StockResult.UnknownPerson, squads.Kill(2));

        network.AdvanceTo(109);
        Assert.Equal((PersonState.KnockedOut, 110L), (squads.Find(1)!.State, squads.Find(1)!.RecoversAtHour!.Value));
        Assert.Equal((10, 1), (squads.Summary(Stack)!.Ready, squads.Summary(Stack)!.KnockedOut));

        network.AdvanceTo(110);
        Assert.Equal(PersonState.Ready, squads.Find(1)!.State);
        Assert.Null(squads.Find(2));
        Assert.Equal(11, squads.Summary(Stack)!.Ready);

        var events = network.TakeEvents();
        Assert.Equal(new PersonKnockedOut(100, Stack, 1, 110), events.OfType<PersonKnockedOut>().Single());
        Assert.Equal(new PersonDied(100, Stack, 2, Patrol, Tier.Veteran), events.OfType<PersonDied>().Single());
        Assert.Equal(new PersonRecovered(110, Stack, 1), events.OfType<PersonRecovered>().Single());
    }

    [Fact]
    public void Adding_people_stocks_new_ids_at_the_given_tier_and_bad_commands_are_answered()
    {
        var network = Network();
        var squads = network.Squads;

        Assert.Equal(StockResult.Done, squads.Add(Hub, Bandits, 3, Tier.Veteran, Shek));
        var added = network.Pending.OfType<PeopleAdded>().Single();
        Assert.Equal([13L, 14L, 15L], added.People);
        Assert.All(squads.People(Hub), p => Assert.Equal((Bandits, Shek, Tier.Veteran), (p.SquadType, p.Faction, p.Tier)));
        Assert.Equal(3 * 350, squads.Summary(Hub)!.Points, 6);

        Assert.Equal(StockResult.UnknownNode, squads.Add("town:missing", Bandits, 1));
        Assert.Equal(StockResult.UnknownSquadType, squads.Add(Hub, "vanilla:missing", 1));
        Assert.Equal(StockResult.NoChange, squads.Add(Hub, Bandits, 0));
        Assert.Equal(StockResult.UnknownNode, squads.Move(1, "town:missing"));
        Assert.Equal(StockResult.NoChange, squads.Move(1, Stack));
        Assert.Equal(StockResult.NoChange, squads.SetTier(1, Tier.Veteran));
        Assert.Null(squads.Summary("town:missing"));
    }

    [Fact]
    public void A_node_lists_its_people_by_id_whatever_order_they_came_and_went_in()
    {
        var squads = Network().Squads;
        squads.Move(9, Hub);
        squads.Move(2, Hub);
        squads.Move(9, Stack);
        squads.Move(5, Hub);
        squads.Kill(3);
        squads.Add(Hub, Bandits, 1);

        Assert.Equal([2L, 5L, 13L], squads.People(Hub).Select(p => p.Id));
        Assert.Equal([1L, 4L, 6L, 7L, 8L, 9L, 10L, 11L, 12L], squads.People(Stack).Select(p => p.Id));
        Assert.Equal((9, 3), (squads.Summary(Stack)!.Ready, squads.Summary(Hub)!.Ready));
        Assert.Empty(squads.People("town:missing"));
    }

    [Fact]
    public void A_promotion_raises_worth_and_maintenance_and_is_an_event()
    {
        var network = Network();

        Assert.Equal(StockResult.Done, network.Squads.SetTier(1, Tier.Elite));

        var stock = network.Squads.Summary(Stack)!;
        Assert.Equal(11 * 570 + 1140, stock.Points, 6);
        Assert.Equal(11 * 150 + 300, stock.MaintenanceCatsPerWeek);
        Assert.Equal(new TierChanged(100, Stack, 1, Tier.Veteran, Tier.Elite), network.Pending.OfType<TierChanged>().Single());
    }

    #endregion

    #region Hash and save

    [Fact]
    public void The_stock_enters_the_state_hash()
    {
        var a = Network();
        var b = Network();
        Assert.Equal(Hash(a), Hash(b));

        b.Squads.SetTier(3, Tier.Elite);
        b.TakeEvents();
        a.TakeEvents();
        Assert.NotEqual(Hash(a), Hash(b));
    }

    [Fact]
    public void Squad_stock_survives_save_and_load_with_recovering_people_and_their_timers()
    {
        var network = Network();
        var squads = network.Squads;
        squads.KnockOut(1, 30);
        squads.Kill(2);
        squads.Move(3, Hub);
        squads.SetTier(4, Tier.Elite);
        squads.Add(Hub, Bandits, 2);

        var loaded = RoundTrip(network);

        Assert.Equal(Hash(network), Hash(loaded));
        Assert.Equal(squads.People(Stack), loaded.Squads.People(Stack));
        Assert.Equal(squads.People(Hub), loaded.Squads.People(Hub));
        Assert.Equal(squads.NextId, loaded.Squads.NextId);

        loaded.AdvanceTo(130);
        Assert.Equal(PersonState.Ready, loaded.Squads.Find(1)!.State);
        Assert.Contains(loaded.TakeEvents(), e => e is PersonRecovered { Person: 1 });
    }

    [Fact]
    public void A_saved_person_of_a_type_the_world_lacks_is_dropped_and_logged()
    {
        var rules = new SquadRules();
        rules.Define("gone.mod", "gone.mod:levy", "Levy", null, null, 2, 100, Tier.Recruit);
        var network = Network(rules);
        network.Squads.Add(Hub, "gone.mod:levy", 2);
        var log = new List<string>();

        var loaded = RoundTrip(network, Network(log: log), log);

        Assert.Empty(loaded.Squads.People(Hub));
        Assert.Equal(12, loaded.Squads.People(Stack).Count);
        Assert.Equal(network.Squads.NextId, loaded.Squads.NextId);                               // their ids are never reused
        Assert.Equal(2, log.Count(m => m.Contains("gone.mod:levy")));
    }

    [Fact]
    public void A_save_from_before_squad_stock_keeps_the_seeded_stock()
    {
        using var stream = new MemoryStream("""{"schema":1,"hour":150,"nodes":[{"id":"town:9-test","owner":"shek-f","state":"Standing"}],"events":[]}"""u8.ToArray());
        var loaded = Network();

        NetworkSave.Read(loaded, stream, _ => { });

        Assert.Equal(Shek, loaded.Node(Stack)!.Owner);
        Assert.Equal(12, loaded.Squads.People(Stack).Count);
    }

    [Fact]
    public void A_node_the_save_lacks_keeps_its_seeded_garrison_with_new_ids()
    {
        using var stream = new MemoryStream("""{"schema":3,"hour":150,"nextPerson":40,"nextFacility":1,"lastDay":6,"nodes":[{"id":"town:10-test","owner":null,"state":"Standing","people":[{"id":39,"type":"vanilla:bandits","tier":"Recruit"}]}],"events":[]}"""u8.ToArray());
        var loaded = Network();

        NetworkSave.Read(loaded, stream, _ => { });

        Assert.Equal(12, loaded.Squads.People(Stack).Count);
        Assert.Equal(Enumerable.Range(40, 12).Select(i => (long)i), loaded.Squads.People(Stack).Select(p => p.Id));
        Assert.Equal([39L], loaded.Squads.People(Hub).Select(p => p.Id));
    }

    [Fact]
    public void Stock_events_survive_save_and_load()
    {
        var network = Network();
        network.Squads.Add(Hub, Bandits, 2);
        network.Squads.KnockOut(1, 5);

        var loaded = RoundTrip(network);

        Assert.Equal(network.Pending.Select(e => e.ToString()), loaded.Pending.Select(e => e.ToString()));
        Assert.Equal([13L, 14L], loaded.Pending.OfType<PeopleAdded>().Single().People);
    }

    static LogisticsNetwork RoundTrip(LogisticsNetwork network, LogisticsNetwork? into = null, List<string>? log = null)
    {
        using var stream = new MemoryStream();
        NetworkSave.Write(network, [], stream);
        stream.Position = 0;
        var loaded = into ?? Network();
        NetworkSave.Read(loaded, stream, m => log?.Add(m));
        return loaded;
    }

    static ulong Hash(LogisticsNetwork network)
    {
        var hasher = new StateHasher();
        network.Hash(ref hasher);
        return hasher.Value;
    }

    #endregion
}
