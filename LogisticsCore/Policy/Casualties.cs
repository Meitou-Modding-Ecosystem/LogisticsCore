namespace Logistics.Core.Policy;

/// <summary>
/// Who falls in a town raid, measured from SquadArena's Logistics Core fights (results/lcv-values; 2,064 decided fights, every fighter's
/// knock-outs, get-ups and deaths in the fight log): defenders fight to the last, raiders who are losing retreat once half of them are down.
/// A knocked-out defender is up for the next fight; only the dead are replaced.
/// </summary>
public static class Casualties
{
    /// <summary>
    /// Share of a side that has lost to the last who die (the rest are knocked out): defenders who lose a raid.
    /// </summary>
    public const double LostToTheLast = 0.050;

    /// <summary>
    /// Share of the winners of a fight to the last who die: raiders who win.
    /// </summary>
    public const double WonToTheLast = 0.052;

    /// <summary>
    /// Share of a losing side down when half of it is down for the first time (some get up again): the raiders a retreat leaves behind.
    /// </summary>
    public const double DownAtRetreat = 0.537;

    /// <summary>
    /// Share of the raiders left behind who are dead (the rest are knocked out, captured and jailed): 2.0% of the side over 53.7% down.
    /// </summary>
    public const double DeadOfLeftBehind = 0.037;

    /// <summary>
    /// Share of the winners who die by the time the losers retreat: defenders who beat off a raid.
    /// </summary>
    public const double WonAtRetreat = 0.016;
}
