using Logistics.Core.Policy;
using System.Text.RegularExpressions;

namespace Logistics.Core.Tests;

/// <summary>
/// Hired saboteurs on the real map, at the plain odds (<see cref="PlainOdds"/>): at the measured odds a contract's squad never beats a town.
/// </summary>
[Collection(nameof(PlainOdds))]
public sealed class SabotageTests
{
    [Fact]
    public void Hired_saboteurs_wreck_facilities_and_keep_the_salvage_without_taking_stores()
    {
        using var odds = PlainOdds.Use();
        string report = RealMapTests.ShekRun(new PlayerPlan(RealMapTests.ShekKingdom, Pressure.Contract, 11, 80, Only: PlayerActions.Sabotage), days: 95);

        Assert.Contains("(contract: sabotage)", report);
        Assert.Matches(@"Saboteurs carried off [\d,]+ units of salvage from Shek Kingdom's wrecked facilities\.", report);
        var row = Regex.Match(report, @"\| Shek Kingdom \| \d+ / \d+ / \d+ / 0 / (\d+) \| \d+ \| (\d+) \|");
        Assert.True(row.Success, report);
        Assert.True(int.Parse(row.Groups[1].Value) > 0, row.Value);
        Assert.True(int.Parse(row.Groups[2].Value) > 0, row.Value);
    }
}
