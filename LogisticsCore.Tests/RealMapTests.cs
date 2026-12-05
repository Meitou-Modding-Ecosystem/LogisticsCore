using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// Squad stock and the economy seeded from the real base game (docs/squad-stock.md, docs/economy.md); skipped without a game install.
/// </summary>
public class RealMapTests
{
    [Fact]
    public void The_base_game_seeds_every_template_and_the_mercenary_patrol_costs_about_2000_cats()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        var catalog = map.Network.Squads.Catalog;

        var merc = catalog.Find("vanilla:2671-gamedata.base")!;
        Assert.Equal(ValueSource.Measured, merc.Source);
        Assert.InRange(SquadPrices.Cats(merc.SquadWorth), 1800, 2200);
        Assert.Equal(16, catalog.All.Count(t => t.Source == ValueSource.Measured));
        Assert.True(catalog.All.Count > 900);

        var holy = map.Network.Nodes().Where(n => n.Owner is { } o && map.Db.Find(o)?.Name == "The Holy Nation" && n.Kind == NodeKind.Ownable).ToList();
        Assert.NotEmpty(holy);
        Assert.True(holy.Sum(n => map.Network.Squads.Summary(n.Id)!.Ready) > 500);
    }

    [Fact]
    public void The_base_game_matches_every_deposit_town_and_only_the_eight_producing_factions_start_with_facilities()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        var network = map.Network;
        var names = network.Nodes().Select(n => n.Name).ToHashSet(StringComparer.Ordinal);
        string Name(string? id) => id is null ? "" : map.Db.Find(id)?.Name ?? id;

        Assert.All(VanillaEconomy.DepositsByTown.Keys, town => Assert.Contains(town, names));
        var producers = network.Nodes()
            .Where(n => network.Economy.Facilities(n.Id).Count > 0)
            .Select(n => Name(n.Owner))
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(8, producers.Count);
        Assert.Contains("The Holy Nation", producers);
        Assert.Contains("Cannibals", producers);
        Assert.DoesNotContain(network.Nodes(), n => Name(n.Owner) == "The Holy Nation"
            && network.Economy.Facilities(n.Id).Any(f => f.Type == "vanilla:dryshed"));
    }

    [Fact]
    public void The_trade_run_raises_squads_for_the_majors_and_gives_the_same_report_twice()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        string Run() => new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: true, stores: true).Run(9, [9]);

        string first = Run();
        Assert.Equal(first, Run());
        Assert.Contains("| The Holy Nation |", first);
        Assert.DoesNotContain("| 0 / 0 / 0 / 0 |", first);
    }

    [Fact]
    public void The_Cannibals_trade_only_through_Deadcat_smugglers()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var run = new TradeRun(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true);
        string report = run.Run(30, [30]);

        Assert.Matches(@"\| Cannibals \|[^\n]*\| [\d,.]+ / 0 / 0 / [1-9][\d,.]* \|", report);
    }

    [Fact]
    public void The_restored_ruins_belong_to_the_Shek_and_Swampers_and_each_major_holds_twenty_slots()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { });
        string[] majors = ["The Holy Nation", "United Cities", "Slave Traders", "Shek Kingdom", "Tech Hunters", "Western Hive", "Swampers", "Cannibals"];
        var slots = map.Network.Nodes()
            .Where(n => n.Owner is not null)
            .GroupBy(n => map.Db.Find(n.Owner!)?.Name ?? n.Owner!)
            .ToDictionary(g => g.Key, g => g.Sum(n => map.Network.Economy.Slots(n.Id)));

        Assert.All(majors, m => Assert.Equal(20, slots[m]));
        Assert.Single(map.Network.Nodes(), n => n.Name == "Empty Ruins" && n.Owner is { } o && map.Db.Find(o)?.Name == "Shek Kingdom");
        var lab = map.Network.Nodes().Single(n => n.Name == "Swamped Lab");
        Assert.Equal("Swampers", map.Db.Find(lab.Owner!)?.Name);
        Assert.Contains(map.Network.Economy.Facilities(lab.Id), f => f.Type == EconomyCatalog.Id("mill"));
        var ruins = map.Network.Nodes().Single(n => n.Name == "Shek Ruins");
        Assert.Contains(map.Network.Economy.Facilities(ruins.Id), f => f.Type == EconomyCatalog.Id("kitchen"));
    }
}
