using Logistics.Core;

namespace Logistics.Runner;

/// <summary>
/// How fast caravans and parties walk, by the game's movement (docs/balance-runner.md "Movement"): a Greenlander's run speed from athletics,
/// slowed by what each head carries against its strength. A weak caravan full of cargo walks 14 mph, which sets what a unit of cargo weighs.
/// </summary>
public static class Movement
{
    #region Facts

    /// <summary>
    /// A weak caravan's speed with a full load, in miles an hour.
    /// </summary>
    public const double CaravanMph = 14;

    /// <summary>
    /// Miles an hour per world unit a second (10 units = 1 m).
    /// </summary>
    public const double MphPerUnitPerSecond = 0.2237;

    /// <summary>
    /// Real seconds in a game hour.
    /// </summary>
    public const double SecondsPerGameHour = 1200.0 / 11;

    /// <summary>
    /// A Greenlander's run speed at athletics 0 and 100, in units a second.
    /// </summary>
    public const double RunMin = 70, RunMax = 120;

    /// <summary>
    /// The speed encumbrance can't take away, in units a second: speed = (run - 11) x encumbrance factor x gear factor + 11.
    /// </summary>
    public const double Floor = 11;

    #endregion

    #region Speeds

    /// <summary>
    /// Units walked in a game day (caravans and parties walk through the night) at <paramref name="unitsPerSecond"/>.
    /// </summary>
    public static double PerDay(double unitsPerSecond) => unitsPerSecond * 24 * SecondsPerGameHour;

    /// <summary>
    /// A Greenlander's speed in units a second with <paramref name="stats"/> athletics and strength, carrying <paramref name="kgPerHead"/>; the
    /// role kits' run factor is 1 (light pieces, and medium pieces only in slots the game leaves at 1).
    /// </summary>
    public static double Speed(int stats, double kgPerHead)
    {
        double run = RunMin + (RunMax - RunMin) * stats / 100.0;
        return (run - Floor) * Encumbrance(stats, kgPerHead) + Floor;
    }

    /// <summary>
    /// The encumbrance factor of a head with <paramref name="strength"/> carrying <paramref name="kg"/>: capacity C = 1.2 strength + 15,
    /// clamp((C - 0.05 W) / (0.95 W), 0, 1).
    /// </summary>
    public static double Encumbrance(int strength, double kg)
    {
        if (kg <= 0) return 1;

        double capacity = 1.2 * strength + 15;
        return Math.Clamp((capacity - 0.05 * kg) / (0.95 * kg), 0, 1);
    }

    /// <summary>
    /// Kilograms a unit of cargo weighs: what makes a weak caravan full of cargo walk <see cref="CaravanMph"/>.
    /// </summary>
    public static double KgPerUnit { get; } = SolveKgPerUnit();

    /// <summary>
    /// Units a day a role's squad walks carrying <paramref name="cargo"/> units of cargo shared by its heads.
    /// </summary>
    public static double RolePerDay(SquadRole role, double cargo = 0)
    {
        var spec = SquadRoles.Spec(role);
        return PerDay(Speed(spec.Stats, cargo * KgPerUnit / spec.Heads));
    }

    /// <summary>
    /// The kilograms a head of the weak caravan carries at <see cref="CaravanMph"/>, from the encumbrance factor that speed needs, over its share
    /// of a full load.
    /// </summary>
    static double SolveKgPerUnit()
    {
        var weak = SquadRoles.Spec(SquadRole.WeakCaravan);
        double run = RunMin + (RunMax - RunMin) * weak.Stats / 100.0;
        double factor = (CaravanMph / MphPerUnitPerSecond - Floor) / (run - Floor);
        double capacity = 1.2 * weak.Stats + 15;
        double kgPerHead = capacity / (0.95 * factor + 0.05);
        return kgPerHead * weak.Heads / TradeRun.CaravanLoad;
    }

    #endregion
}
