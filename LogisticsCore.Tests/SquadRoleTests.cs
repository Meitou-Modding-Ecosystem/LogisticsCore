namespace Logistics.Core.Tests;

/// <summary>
/// Each role's stats and kit are worth its points on the SquadArena fit (docs/squad-stock.md "Roles"; SquadArena results/lcv-values fit.json).
/// </summary>
public class SquadRoleTests
{
    /// <summary>
    /// Log tier factor by stats, the size exponent and the stats 10-20 / 30-70 gear factors from the SquadArena fit.
    /// </summary>
    static readonly (int Stats, double Log)[] Tiers = [(10, 0.0909), (20, 0.5146), (30, 1.1449), (50, 1.9704), (70, 2.6268)];

    const double SizeExponent = 1.2976;

    [Fact]
    public void Every_ladder_kit_role_is_worth_its_points_within_ten_percent()
    {
        foreach (var spec in SquadRoles.Town.Concat(SquadRoles.Bandit).Where(s => s.Kit != RoleKit.DustBandit))
            Assert.InRange(Rating(spec.Stats, spec.Heads, spec.Kit) / spec.Points, 0.9, 1.1);
    }

    [Fact]
    public void Every_dust_bandit_squad_role_is_worth_its_points_within_fifteen_percent_on_the_measured_bandit_squad()
    {
        const double banditSquad = 1_290, banditHeads = 10.7;
        foreach (var spec in SquadRoles.Town.Concat(SquadRoles.Bandit).Where(s => s.Kit == RoleKit.DustBandit && s.Heads >= 8))
            Assert.InRange(banditSquad * Math.Pow(spec.Heads / banditHeads, SizeExponent) / spec.Points, 0.85, 1.15);
    }

    /// <summary>
    /// A squad's SquadArena points: 100 x e^tier x heads^k x gear.
    /// </summary>
    static double Rating(int stats, int heads, RoleKit kit) => 100 * Math.Exp(Tier(stats) + Gear(stats, kit)) * Math.Pow(heads, SizeExponent);

    /// <summary>
    /// The log tier factor, straight between the measured stats.
    /// </summary>
    static double Tier(int stats)
    {
        for (int i = 0; i + 1 < Tiers.Length; i++)
        {
            var (a, b) = (Tiers[i], Tiers[i + 1]);
            if (stats <= b.Stats) return a.Log + (b.Log - a.Log) * (stats - a.Stats) / (b.Stats - a.Stats);
        }

        return Tiers[^1].Log;
    }

    /// <summary>
    /// The log gear factor against medium armour and a Catun No.3: the stats 10-20 factors up to 20, the stats 30-70 ones from 30, straight between.
    /// </summary>
    static double Gear(int stats, RoleKit kit)
    {
        (double low, double high) = kit switch
        {
            RoleKit.Light => (-0.1613, -0.2641),
            RoleKit.Junk => (-0.1959 - 0.1942, -0.3880 - 0.4293),
            _ => (0.0, 0.0),
        };
        double t = Math.Clamp((stats - 20) / 10.0, 0, 1);
        return low + (high - low) * t;
    }
}
