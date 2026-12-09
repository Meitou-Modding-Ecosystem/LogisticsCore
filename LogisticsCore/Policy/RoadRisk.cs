namespace Logistics.Core.Policy;

/// <summary>
/// What each road has done to the caravans on it over the last <see cref="RiskDays"/> days (passed or intercepted), and from it the risk a
/// shipment runs on a route: the share of caravans intercepted on each of its roads, and <see cref="DayRisk"/> for each road day (docs/balance-runner.md
/// "Regional prices").
/// </summary>
public sealed class RoadRisk
{
    /// <summary>
    /// Days a road remembers the caravans on it.
    /// </summary>
    public const int RiskDays = 14;

    /// <summary>
    /// The small risk a shipment runs for each road day it travels, beside the roads' interceptions.
    /// </summary>
    public const double DayRisk = 0.005;

    /// <summary>
    /// Caravans that left each road and caravans intercepted on it, by day.
    /// </summary>
    readonly Dictionary<(string, string), List<(int Day, bool Taken)>> _seen = [];

    /// <summary>
    /// Records a caravan that walked off <paramref name="road"/> on <paramref name="day"/>.
    /// </summary>
    public void Passed((string, string) road, int day) => Seen(road).Add((day, false));

    /// <summary>
    /// Records a caravan intercepted on <paramref name="road"/> on <paramref name="day"/>.
    /// </summary>
    public void Taken((string, string) road, int day) => Seen(road).Add((day, true));

    /// <summary>
    /// The share of the caravans on <paramref name="road"/> over the <see cref="RiskDays"/> days up to <paramref name="day"/> that were
    /// intercepted (0 when none was on it).
    /// </summary>
    public double Of((string, string) road, int day)
    {
        if (!_seen.TryGetValue(road, out var seen)) return 0;

        var recent = seen.Where(s => s.Day > day - RiskDays && s.Day <= day).ToList();
        return recent.Count == 0 ? 0 : (double)recent.Count(s => s.Taken) / recent.Count;
    }

    /// <summary>
    /// Caravans intercepted on <paramref name="road"/> over the <see cref="RiskDays"/> days up to <paramref name="day"/>.
    /// </summary>
    public int TakenCount((string, string) road, int day) =>
        _seen.TryGetValue(road, out var seen) ? seen.Count(s => s.Taken && s.Day > day - RiskDays && s.Day <= day) : 0;

    /// <summary>
    /// The share of a shipment that is expected to arrive along <paramref name="path"/> (nodes in order) taking <paramref name="days"/> road days:
    /// it has to get past every road's interceptions and every day's <see cref="DayRisk"/>.
    /// </summary>
    public double Arrives(IReadOnlyList<string> path, int days, int day)
    {
        double arrives = Math.Pow(1 - DayRisk, days);
        for (int i = 0; i + 1 < path.Count; i++) arrives *= 1 - Of(TradeRun.Road(path[i], path[i + 1]), day);
        return arrives;
    }

    /// <summary>
    /// Forgets what is older than the window.
    /// </summary>
    public void Forget(int day)
    {
        foreach (var seen in _seen.Values) seen.RemoveAll(s => s.Day <= day - RiskDays);
    }

    /// <summary>
    /// A road's record, made on first use.
    /// </summary>
    List<(int Day, bool Taken)> Seen((string, string) road)
    {
        if (!_seen.TryGetValue(road, out var seen)) _seen[road] = seen = [];
        return seen;
    }
}
