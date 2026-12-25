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
    public void At_the_measured_odds_majors_mass_war_bands_and_minors_hire_several_raider_squads_for_a_raid()
    {
        var (run, _) = Run();
        run.Run(40, [40]);

        Assert.Contains(run.Majors, f => run.Raids!.Of(f).Massed > 0);
        Assert.Contains(run.Minors!.All, m => m.Massed > 0);
        Assert.Contains(run.Minors!.All, m => m.Hired > 0);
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
        var run = new TradeRun(map, calibrate: true, stores: true, raids: true, null, RepeatHit.Wreck);
        string faction = map.Network.Nodes().Select(n => n.Owner).OfType<string>().First(o => map.Db.Find(o)?.Name == RealMapTests.ShekKingdom);
        return (run, faction);
    }
}
