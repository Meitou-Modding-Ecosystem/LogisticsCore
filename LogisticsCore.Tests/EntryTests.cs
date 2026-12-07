using System.Text.Json;
using Meitou.Modding;

namespace Logistics.Core.Tests;

/// <summary>
/// The mod entry as dependents use it (docs/logistics-core.md "Using Logistics Core"): handles, subscriptions in (order, id) order, captures
/// through a handle, a failing handler or dependent dropped, and the manifest agreeing with the code.
/// </summary>
public class EntryTests
{
    const string Stack = "town:9-test";

    static LogisticsNetwork Network(LogisticsCoreEntry core) =>
        new([new NodeSeed(Stack, "Stack", NodeKind.Ownable, "hn-f", ["hn-f", "shek-f"])], core.Rules, 100, _ => { });

    [Fact]
    public void The_manifest_names_the_entry_its_id_and_the_exported_contract()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "meitou.json")));
        var root = manifest.RootElement;

        var entry = typeof(LogisticsCoreEntry).Assembly.GetType(root.GetProperty("entry").GetString()!);

        Assert.NotNull(entry);
        Assert.True(typeof(IMod).IsAssignableFrom(entry));
        Assert.True(typeof(ILogisticsApi).IsAssignableFrom(entry));
        Assert.Equal(LogisticsCoreEntry.Id, root.GetProperty("id").GetString());
        Assert.Equal(["LogisticsCore.Contracts.dll", "LogisticsCore.dll"], root.GetProperty("assemblies").EnumerateArray().Select(a => a.GetString()));
    }

    [Fact]
    public void Caravans_per_node_a_day_is_a_slider_from_one_to_ten_starting_at_two_and_dependents_read_it()
    {
        var core = new LogisticsCoreEntry();
        var setting = typeof(LogisticsSettings).GetProperty(nameof(LogisticsSettings.CaravansPerDay))!
            .GetCustomAttributes(typeof(SettingAttribute), false).Cast<SettingAttribute>().Single();

        Assert.Equal(2, ((ILogisticsApi)core).CaravansPerDay);
        Assert.Equal((1, 10, 1), (setting.Min, setting.Max, setting.Step));
        core.Settings.CaravansPerDay = 5;
        Assert.Equal(5, ((ILogisticsApi)core).CaravansPerDay);
    }

    [Fact]
    public void Handlers_run_in_order_then_id_and_one_that_throws_is_dropped_for_that_world()
    {
        var core = new LogisticsCoreEntry();
        var seen = new List<string>();
        core.For("b.mod").Subscribe("b.mod:late", 10, e => seen.Add("b.late"));
        core.For("b.mod").Subscribe("b.mod:early", 0, e => seen.Add("b.early"));
        core.For("a.mod").Subscribe("a.mod:early", 0, e => throw new InvalidOperationException("boom"));
        var system = core.Build(Network(core));

        Assert.Equal(CaptureResult.Captured, core.For("x.mod").RequestCapture(Stack, "shek-f"));
        system.Step(100);
        core.For("x.mod").RequestCapture(Stack, "hn-f");
        system.Step(101);

        Assert.Equal(["b.early", "b.late", "b.early", "b.late"], seen);
    }

    [Fact]
    public void Ids_need_the_mods_prefix_and_registration_closes_with_the_first_world()
    {
        var core = new LogisticsCoreEntry();
        var mod = core.For("a.mod");
        mod.Subscribe("a.mod:one", 0, _ => { });

        Assert.Same(mod, core.For("a.mod"));
        Assert.Throws<ArgumentException>(() => mod.Subscribe("b.mod:one", 0, _ => { }));
        Assert.Throws<ArgumentException>(() => mod.Subscribe("a.mod:", 0, _ => { }));
        Assert.Throws<ArgumentException>(() => mod.Subscribe("a.mod:one", 0, _ => { }));
        Assert.Throws<InvalidOperationException>(() => mod.RequestCapture(Stack, "shek-f"));

        core.Build(Network(core));
        Assert.Throws<InvalidOperationException>(() => mod.AllowOwner(Stack, "kral-f"));
        Assert.Throws<InvalidOperationException>(() => mod.Subscribe("a.mod:two", 0, _ => { }));
    }

    [Fact]
    public void A_failed_dependents_owner_changes_and_handlers_are_dropped()
    {
        var core = new LogisticsCoreEntry();
        var seen = 0;
        core.For("a.mod").AllowOwner(Stack, "kral-f");
        core.For("a.mod").Subscribe("a.mod:count", 0, _ => seen++);
        core.DependentFailed("a.mod");
        var system = core.Build(Network(core));

        Assert.Equal(["hn-f", "shek-f"], core.Node(Stack)!.AllowedOwners);
        Assert.Equal(CaptureResult.NotAllowed, core.For("x.mod").RequestCapture(Stack, "kral-f"));
        Assert.True(core.IsPenalized(Stack));
        system.Step(100);
        Assert.Equal(0, seen);
    }

    [Fact]
    public void Reads_are_empty_before_a_world_exists()
    {
        var core = new LogisticsCoreEntry();

        Assert.Empty(core.Nodes());
        Assert.Null(core.Node(Stack));
        Assert.False(core.IsPenalized(Stack));
        Assert.Empty(core.SquadTypes());
        Assert.Empty(core.People(Stack));
        Assert.Null(core.Stock(Stack));
    }

    [Fact]
    public void A_dependent_defines_and_garrisons_squads_in_Initialize_then_commands_them_in_a_running_world()
    {
        var core = new LogisticsCoreEntry();
        var mod = core.For("dustlife");
        mod.DefineSquadType("dustlife:levy", "Levy", null, "hn-f", 5, 200, Tier.Recruit);
        mod.SetGarrison(Stack, "dustlife:levy", 2);
        Assert.Throws<ArgumentException>(() => mod.DefineSquadType("other:levy", "Levy", null, null, 5, 200, Tier.Recruit));
        Assert.Throws<InvalidOperationException>(() => mod.Kill(1));
        Assert.Empty(core.SquadTypes());

        core.Build(SquadNetwork(core));

        Assert.Equal(["dustlife:levy"], core.SquadTypes().Select(t => t.Id));
        Assert.Equal(10, core.Stock(Stack)!.Ready);
        Assert.Equal(StockResult.Done, mod.SetTier(1, Tier.Veteran));
        Assert.Equal(StockResult.Done, mod.KnockOut(2, 12));
        Assert.Equal(StockResult.Done, mod.Kill(3));
        Assert.Equal(StockResult.Done, mod.AddPeople(Stack, "dustlife:levy", 1));
        Assert.Equal((Tier.Veteran, PersonState.KnockedOut), (core.Person(1)!.Tier, core.Person(2)!.State));
        Assert.Null(core.Person(3));
        Assert.Equal(10, core.People(Stack).Count);
        Assert.Equal(9 * 200 + 500, core.Stock(Stack)!.Points, 6);
        Assert.Throws<InvalidOperationException>(() => mod.SetSquadValue("dustlife:levy", 300));
    }

    [Fact]
    public void A_failed_dependents_squad_registrations_are_dropped()
    {
        var core = new LogisticsCoreEntry();
        core.For("a.mod").DefineSquadType("a.mod:levy", "Levy", null, null, 5, 200, Tier.Recruit);
        core.For("a.mod").SetGarrison(Stack, "a.mod:levy", 2);
        core.DependentFailed("a.mod");

        core.Build(SquadNetwork(core));

        Assert.Empty(core.SquadTypes());
        Assert.Equal(0, core.Stock(Stack)!.Ready);
    }

    static LogisticsNetwork SquadNetwork(LogisticsCoreEntry core)
    {
        var catalog = SquadCatalog.Build([], core.SquadRules, _ => { });
        var garrisons = catalog.Garrisons(Array.Empty<GarrisonSeed>(), core.SquadRules, new HashSet<string>([Stack]), _ => { });
        return new([new NodeSeed(Stack, "Stack", NodeKind.Ownable, "hn-f", ["hn-f", "shek-f"])], core.Rules, 100, _ => { }, catalog, garrisons);
    }
}
