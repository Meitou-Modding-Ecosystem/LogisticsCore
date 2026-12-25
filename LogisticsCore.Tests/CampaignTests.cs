using System.Text.RegularExpressions;
using Logistics.Core.Policy;

namespace Logistics.Core.Tests;

/// <summary>
/// The player's hired campaign on the real map, at the plain odds (<see cref="PlainOdds"/>): at the measured odds a contract's squad seldom beats
/// a town, so whether a town flips would hang on the dice.
/// </summary>
[Collection(nameof(PlainOdds))]
public sealed class CampaignTests
{
    [Fact]
    public void A_campaign_on_the_Shek_holds_their_roads_takes_caravans_and_flips_a_town_after_fighting_its_leader()
    {
        using var odds = PlainOdds.Use();

        // Without signature goods: with them the Shek stay above half fed (cut stone, captives, bought food) and no town becomes flippable.
        string report = RealMapTests.ShekRun(new PlayerPlan(RealMapTests.ShekKingdom, Pressure.Campaign, 11, 60), days: 90, signatures: false);

        Assert.Contains("(campaign: contract, blockade, hold, assassinate)", report);
        var row = Regex.Match(report, @"\| Shek Kingdom \| [^\n]*\| (\d+) / \d+ / \d+ / \d+ \| \d+ / \d+ \| (\d+) \| (\d+): [^|]+ day \d+ \| (?:day \d+|no) \|");
        Assert.True(row.Success, report);
        Assert.True(int.Parse(row.Groups[1].Value) > 0, row.Value);
        Assert.True(int.Parse(row.Groups[2].Value) >= int.Parse(row.Groups[3].Value), row.Value);
        Assert.True(int.Parse(row.Groups[3].Value) >= 1, row.Value);
    }
}
