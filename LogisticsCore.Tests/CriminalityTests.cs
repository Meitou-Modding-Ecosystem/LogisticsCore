using Logistics.Core.Policy;
using Logistics.Runner;
using Meitou.Content;

namespace Logistics.Core.Tests;

/// <summary>
/// Criminality in the trade policy (docs/balance-runner.md "Criminality"); the real-map test is skipped without a game install.
/// </summary>
public class CriminalityTests
{
    [Fact]
    public void A_base_mines_a_raider_band_a_desperate_squad_and_warlords_and_a_town_one_road_away_feels_it_by_the_road_s_days()
    {
        Assert.Equal(3_800, Criminality.BasePoints);
        Assert.Equal(0.5, Criminality.Falloff(1));
        Assert.Equal(1, Criminality.Falloff(0));
    }

    [Fact]
    public void On_the_real_map_bases_mine_crime_towns_near_them_feel_it_and_it_takes_some_caravans_unless_crime_is_off()
    {
        var install = GameInstall.Locate();
        Assert.SkipWhen(install is null, "No Kenshi install.");

        TradeRun Run(bool crime) => new(StockReport.Load(install!, mods: false, _ => { }, TradeRun.Rules()), calibrate: false, stores: true, raids: true,
            null, RepeatHit.Wreck) { UseCrime = crime };
        var with = Run(true);
        string report = with.Run(30, [30]);
        var without = Run(false);
        without.Run(10, [10]);
        var crime = with.View().Crime;

        Assert.Contains("lost at a raid / to crime", report);
        Assert.Contains(crime, c => c.Base && c.Stock > 0);
        Assert.Contains(crime, c => !c.Base && c.Pressure > 0 && c.Defence > 0);
        Assert.True(with.CrimeTaken.Values.Sum() > 0);
        Assert.Empty(without.View().Crime);
        Assert.Empty(without.CrimeTaken);
    }
}
