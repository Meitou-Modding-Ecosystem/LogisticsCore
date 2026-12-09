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
}
