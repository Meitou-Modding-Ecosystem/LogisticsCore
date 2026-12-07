using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// Squad stock seeded from the real base game (docs/squad-stock.md); skipped without a game install.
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
        Assert.Equal(35, catalog.All.Count(t => t.Source == ValueSource.Measured));
        Assert.True(catalog.All.Count > 900);

        var holy = map.Network.Nodes().Where(n => n.Owner is { } o && map.Db.Find(o)?.Name == "The Holy Nation" && n.Kind == NodeKind.Ownable).ToList();
        Assert.NotEmpty(holy);
        Assert.True(holy.Sum(n => map.Network.Squads.Summary(n.Id)!.Ready) > 500);
    }
}
