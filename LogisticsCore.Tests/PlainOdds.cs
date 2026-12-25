using Logistics.Core.Policy;

namespace Logistics.Core.Tests;

/// <summary>
/// Tests of a mechanism that needs raids to win often enough to show it: run alone at the plain odds, A / (A + D), since
/// <see cref="Roads.OddsPower"/> is shared by every run.
/// </summary>
[CollectionDefinition(nameof(PlainOdds), DisableParallelization = true)]
public sealed class PlainOdds
{
    /// <summary>
    /// Sets the odds power to 1 until disposed.
    /// </summary>
    public static IDisposable Use()
    {
        double was = Roads.OddsPower;
        Roads.OddsPower = 1;
        return new Restore(was);
    }

    /// <summary>
    /// Puts the odds power back.
    /// </summary>
    sealed class Restore(double was) : IDisposable
    {
        public void Dispose() => Roads.OddsPower = was;
    }
}
