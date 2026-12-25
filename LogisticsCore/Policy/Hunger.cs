namespace Logistics.Core.Policy;

/// <summary>
/// How well each town and each faction ate over the last <see cref="Days"/> days, and whether it is starving. A town and its faction
/// starve separately: a faction can eat well overall while one of its towns starves, and the other way round (docs/balance-runner.md
/// "Starving").
/// </summary>
public sealed class Hunger
{
    #region Rules

    /// <summary>
    /// The window starving is judged over.
    /// </summary>
    public const int Days = 7;

    /// <summary>
    /// A town is starving when its people ate under this share of their food over <see cref="Days"/> days.
    /// </summary>
    public const double TownStarvingFed = 0.5;

    /// <summary>
    /// A faction is starving when its people, all its towns together, ate under this share of their food over <see cref="Days"/> days.
    /// </summary>
    public const double FactionStarvingFed = 0.5;

    #endregion

    #region Records

    /// <summary>
    /// What each town needed and ate, by day, for the last <see cref="Days"/> days.
    /// </summary>
    readonly Dictionary<string, Dictionary<int, (double Need, double Eaten)>> _towns = new(StringComparer.Ordinal);

    /// <summary>
    /// What each faction needed and ate, by day, for the last <see cref="Days"/> days.
    /// </summary>
    readonly Dictionary<string, Dictionary<int, (double Need, double Eaten)>> _factions = new(StringComparer.Ordinal);

    /// <summary>
    /// Records a town's day of eating, which counts for its faction too.
    /// </summary>
    public void Ate(string town, string faction, int day, double need, double eaten)
    {
        Add(_towns, town, day, need, eaten);
        Add(_factions, faction, day, need, eaten);
    }

    /// <summary>
    /// Adds a day's eating to one record and forgets the day that left the window.
    /// </summary>
    static void Add(Dictionary<string, Dictionary<int, (double Need, double Eaten)>> records, string key, int day, double need, double eaten)
    {
        if (!records.TryGetValue(key, out var days)) records[key] = days = [];

        var (n, e) = days.GetValueOrDefault(day);
        days[day] = (n + need, e + eaten);
        days.Remove(day - Days);
    }

    #endregion

    #region Questions

    /// <summary>
    /// Share of its food a town ate over the <see cref="Days"/> days up to <paramref name="day"/> (all of it with no record).
    /// </summary>
    public double TownFed(string town, int day) => Fed(_towns, town, day);

    /// <summary>
    /// Share of its food a faction ate over the <see cref="Days"/> days up to <paramref name="day"/> (all of it with no record).
    /// </summary>
    public double FactionFed(string faction, int day) => Fed(_factions, faction, day);

    /// <summary>
    /// Whether a town is starving on <paramref name="day"/>.
    /// </summary>
    public bool TownStarving(string town, int day) => TownFed(town, day) < TownStarvingFed;

    /// <summary>
    /// Whether a faction is starving on <paramref name="day"/>.
    /// </summary>
    public bool FactionStarving(string faction, int day) => FactionFed(faction, day) < FactionStarvingFed;

    /// <summary>
    /// The share eaten over the window up to <paramref name="day"/>.
    /// </summary>
    static double Fed(Dictionary<string, Dictionary<int, (double Need, double Eaten)>> records, string key, int day)
    {
        if (!records.TryGetValue(key, out var days)) return 1;

        double need = 0, eaten = 0;
        foreach (var (d, food) in days)
        {
            if (d <= day - Days || d > day) continue;

            need += food.Need;
            eaten += food.Eaten;
        }

        return need > 0 ? eaten / need : 1;
    }

    #endregion
}
