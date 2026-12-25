using Logistics.Core.Policy;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// Raids at the measured odds: a war band fights by the levies it has and masses the ready levies of the faction's towns near its target, and a
/// minor hires as many raider squads as the loot pays for.
/// </summary>
public sealed class MassedRaidTests
{
    [Fact]
    public void A_war_band_fights_by_the_levies_it_has_whole_squads_or_not()
    {
        var (run, faction) = Run();
        var roads = run.Raids!.Roads;
        double squad = roads.RolePoints(faction, SquadRole.CityRaiders);

        Assert.Equal(squad, roads.BandStrength(faction, Recruits(TradeRun.SquadSize)), 9);
        Assert.Equal(squad * 3 / TradeRun.SquadSize, roads.BandStrength(faction, Recruits(3)), 9);
        Assert.Equal(squad * 2, roads.BandStrength(faction, Recruits(2 * TradeRun.SquadSize)), 9);
        Assert.Equal(squad, roads.BandStrength(faction, []), 9);
        Assert.True(roads.BandStrength(faction, [Tier.Elite]) > roads.BandStrength(faction, Recruits(2)));
    }

    [Fact]
    public void At_the_measured_odds_majors_mass_war_bands_from_more_than_one_town()
    {
        var (run, _) = Run();
        run.Run(40, [40]);

        Assert.Contains(run.Majors, f => run.Raids!.Of(f).Massed > 0);
    }

    [Fact]
    public void A_minor_hires_raider_squads_while_one_more_pays_for_its_hire()
    {
        var (run, faction) = Run();
        var raids = run.Raids!;
        string town = run.StockNodes().First(n => run.Owner(n) == faction);
        double squad = raids.Roads.HiredStrength(faction, PartyKind.Raider);

        var free = raids.HireSquads(town, squad, hire: 1e-6);
        var dear = raids.HireSquads(town, squad, hire: 1e12);

        Assert.True(free.Squads > 1);
        Assert.Equal(1, dear.Squads);
        Assert.True(dear.Net < 0);
        Assert.True(raids.HireSquads(town, squad, hire: 1).Squads <= free.Squads);
    }

    [Fact]
    public void A_massed_band_takes_only_ready_levies_at_home()
    {
        var (run, _) = Run();
        run.Run(40, [40]);

        var away = run.Raids!.Roads.Away();
        foreach (string town in run.StockNodes())
            Assert.All(run.Levies.ReadyAt(town, away), p =>
            {
                Assert.Equal(PersonState.Ready, p.State);
                Assert.Equal(town, p.NodeId);
                Assert.DoesNotContain(p.Id, away);
            });
    }

    static Tier[] Recruits(int heads) => [.. Enumerable.Repeat(Tier.Recruit, heads)];

    static (TradeRun Run, string Faction) Run()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        var map = StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules());
        var run = new TradeRun(map, calibrate: false, stores: true, raids: true, null, RepeatHit.Wreck) { MarketAware = true };
        string faction = map.Network.Nodes().Select(n => n.Owner).OfType<string>().First(o => map.Db.Find(o)?.Name == RealMapTests.ShekKingdom);
        return (run, faction);
    }
}
