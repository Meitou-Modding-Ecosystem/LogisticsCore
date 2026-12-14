using Meitou.Modding;

namespace Logistics.Core;

/// <summary>
/// The player's settings (docs/economy.md "Settings"), shown under Logistics Core's row on the Settings screen.
/// </summary>
public sealed class LogisticsSettings
{
    /// <summary>
    /// <see cref="CaravansPerDay"/> before the player moves it.
    /// </summary>
    public const int DefaultCaravansPerDay = 2;

    /// <summary>
    /// Caravans a node sends a day at most, each carrying mixed goods to one node; a war band leaving the node takes one. Dependents that move goods
    /// read it as <see cref="ILogisticsApi.CaravansPerDay"/>.
    /// </summary>
    [Setting("Caravans per node a day", Hint = "How many caravans each town may send out a day. A war band leaving a town uses one.",
        Min = 1, Max = 10, Step = 1)]
    public int CaravansPerDay { get; set; } = DefaultCaravansPerDay;

    /// <summary>
    /// Whether the towns trade, build, raise squads and raid off screen (the trade policy, docs/logistics-core.md "Simulation"); off, the economy
    /// only digs, makes and pays upkeep. Read when a world starts.
    /// </summary>
    [Setting("Simulate trade and war", Hint = "Towns send caravans, build, raise squads and raid each other off screen. Takes effect on the next load.")]
    public bool Simulation { get; set; } = true;

    /// <summary>
    /// Whether the simulation raids: war bands, minor raiders, wild beasts and lost raids' casualties. Read when a world starts.
    /// </summary>
    [Setting("Off-screen raids", Hint = "Factions and minor raiders raid towns and caravans off screen. Takes effect on the next load.")]
    public bool Raids { get; set; } = true;
}
