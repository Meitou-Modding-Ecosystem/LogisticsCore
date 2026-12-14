using System.Text.Json.Nodes;

namespace Logistics.Core.Policy;

/// <summary>
/// Runs the trade policy in a world (docs/logistics-core.md "Simulation"): after each economy day it runs the policy's day, one step a tick
/// (<see cref="TradeRun.Step"/>), so no tick carries a whole day; the debug advance and a catch-up run whole days at once. Saved with the network.
/// </summary>
public sealed class PolicyDriver
{
    /// <summary>
    /// The policy.
    /// </summary>
    public TradeRun Run { get; }

    /// <summary>
    /// The economy's last day when the policy started: its day 1 runs after the economy's next.
    /// </summary>
    public long FirstDay { get; private set; }

    /// <summary>
    /// Policy days finished.
    /// </summary>
    public int Done { get; private set; }

    /// <summary>
    /// The next step of the day in progress; -1 between days.
    /// </summary>
    int _step = -1;

    /// <summary>
    /// A driver for <paramref name="run"/> starting after economy day <paramref name="firstDay"/>.
    /// </summary>
    public PolicyDriver(TradeRun run, long firstDay)
    {
        Run = run;
        FirstDay = firstDay;
    }

    /// <summary>
    /// One tick: the next step of the day in progress, or the first of the next day once the economy has run it (<paramref name="lastDay"/>).
    /// A gap longer than <see cref="Economy.MaxCatchUpDays"/> days skips to the newest, as the economy does.
    /// </summary>
    public void Tick(long lastDay)
    {
        if (_step < 0)
        {
            long due = lastDay - FirstDay;
            if (due - Done > Economy.MaxCatchUpDays) Done = (int)(due - 1);
            if (Done >= due) return;

            _step = 0;
        }

        Run.Step(_step, Done + 1);
        if (++_step < TradeRun.StepCount) return;

        _step = -1;
        Done++;
    }

    /// <summary>
    /// Runs every step due by economy day <paramref name="lastDay"/> now.
    /// </summary>
    public void CatchUp(long lastDay)
    {
        while (_step >= 0 || Done < lastDay - FirstDay) Tick(lastDay);
    }

    /// <summary>
    /// Whether a day is in progress or due.
    /// </summary>
    public bool Busy(long lastDay) => _step >= 0 || Done < lastDay - FirstDay;

    /// <summary>
    /// The driver's place and the policy's state, for the save.
    /// </summary>
    public JsonObject Write() => new()
    {
        ["firstDay"] = FirstDay,
        ["done"] = Done,
        ["step"] = _step,
        ["state"] = PolicyState.Write(Run),
    };

    /// <summary>
    /// Restores the driver's place and the policy's state from the save.
    /// </summary>
    public void Read(JsonObject saved)
    {
        FirstDay = saved["firstDay"]?.GetValue<long>() ?? FirstDay;
        Done = saved["done"]?.GetValue<int>() ?? 0;
        _step = saved["step"]?.GetValue<int>() ?? -1;
        if (saved["state"] is JsonObject state) PolicyState.Read(Run, state);
    }
}
