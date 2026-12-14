using Logistics.Core;

namespace Logistics.Core.Policy;

/// <summary>
/// The 15-day review of each major's nodes (decided 2026-12-05): a node whose facilities have gone short of inputs while nothing at it was built
/// or changed for <see cref="Every"/> days changes one of them, in line with its faction's needs. When the missing input is on offer somewhere
/// (trade could fill it, but the node couldn't pay), it builds or converts to a facility that turns its spare stock into a dearer good to pay
/// with; when nobody offers it, it makes the input itself; failing both, it turns its most starved facility into one that eats its spare stock.
/// </summary>
sealed class FacilityReview(TradeRun run)
{
    #region Counting

    /// <summary>
    /// Days a node goes unchanged before its review.
    /// </summary>
    public const int Every = 15;

    /// <summary>
    /// Starved days since the last change that make a shortage significant.
    /// </summary>
    public const int StarvedDays = 8;

    /// <summary>
    /// A working facility is starved on a day it makes less than this share of what its ready workers could.
    /// </summary>
    public const double StarvedShare = 0.5;

    /// <summary>
    /// The day each node last had something built, rebuilt or changed.
    /// </summary>
    readonly Dictionary<string, int> _changed = new(StringComparer.Ordinal);

    /// <summary>
    /// Starved days of each facility since its node's last change.
    /// </summary>
    readonly Dictionary<long, int> _starved = [];

    /// <summary>
    /// Changes made by reviews since the last snapshot, by faction.
    /// </summary>
    readonly Dictionary<string, int> _changes = new(StringComparer.Ordinal);

    /// <summary>
    /// Counts the day's starved facilities and notes the nodes where something is being built or changed.
    /// </summary>
    public void Count(int day)
    {
        foreach (string node in run.MajorNodes())
        {
            var here = run.Network.Economy.Facilities(node);
            if (!_changed.ContainsKey(node) || here.Any(f => f.State == FacilityState.Building)) Changed(node, day);

            foreach (var f in here.Where(Starved)) _starved[f.Id] = _starved.GetValueOrDefault(f.Id) + 1;
        }
    }

    /// <summary>
    /// Whether a facility made less than <see cref="StarvedShare"/> of what its ready workers could today (or pays no upkeep).
    /// </summary>
    bool Starved(FacilityInfo f)
    {
        if (f.State != FacilityState.Working || f.WorkersReady == 0) return false;

        double cap = run.Network.Economy.Catalog.Facility(f.Type)!.CapPerDay * f.WorkersReady / Math.Max(1, f.Workers);
        return f.Neglected || f.MadeToday < StarvedShare * cap;
    }

    /// <summary>
    /// Starts a node's count again.
    /// </summary>
    void Changed(string node, int day)
    {
        _changed[node] = day;
        foreach (var f in run.Network.Economy.Facilities(node)) _starved.Remove(f.Id);
    }

    /// <summary>
    /// The reviews' changes for each faction since the last call, which starts the count again.
    /// </summary>
    public int TakeChanges(string faction)
    {
        int n = _changes.GetValueOrDefault(faction);
        _changes.Remove(faction);
        return n;
    }

    #endregion

    #region Review

    /// <summary>
    /// Reviews every node that is due.
    /// </summary>
    public void Review(int day)
    {
        foreach (string node in run.MajorNodes().Where(n => day - _changed.GetValueOrDefault(n, day) >= Every))
        {
            var worst = run.Network.Economy.Facilities(node)
                .Where(f => _starved.GetValueOrDefault(f.Id) >= StarvedDays)
                .OrderByDescending(f => _starved[f.Id])
                .ThenByDescending(f => Array.IndexOf(TradeRun.Rank, Short(f.Type)))
                .FirstOrDefault();
            if (worst is null) continue;

            if (Change(node, worst)) _changes[run.Owner(node)!] = _changes.GetValueOrDefault(run.Owner(node)!) + 1;
            Changed(node, day);
        }
    }

    /// <summary>
    /// Changes one facility at a node for <paramref name="worst"/>'s shortage; whether it started or planned anything.
    /// </summary>
    bool Change(string node, FacilityInfo worst)
    {
        string faction = run.Owner(node)!;
        string missing = run.ShortInput(node, worst);
        bool offered = run.OnOffer(faction, missing);
        bool done = offered ? Export(node, worst) : Makers(missing, faction).Any(t => Place(node, worst, t)) || Eat(node, worst);
        return done;
    }

    /// <summary>
    /// The facility types that make <paramref name="good"/> and that the faction's trade can feed.
    /// </summary>
    IEnumerable<string> Makers(string good, string faction) => TradeRun.Rank
        .Select(EconomyCatalog.Id)
        .Where(t => run.Network.Economy.Catalog.Facility(t)!.Output == good && run.Feedable(t, faction) && !run.CheapOutput(faction, t));

    /// <summary>
    /// Builds or converts to the facility that turns the node's spare stock into the dearest good at the node's prices, to pay with.
    /// </summary>
    bool Export(string node, FacilityInfo worst)
    {
        string faction = run.Owner(node)!;
        var options = Spare(node)
            .SelectMany(g => TradeRun.Rank.Select(EconomyCatalog.Id).Where(t => run.Eats(t, g) && run.Feedable(t, faction) && !run.CheapOutput(faction, t)))
            .Distinct()
            .OrderByDescending(t => run.Price(node, run.Network.Economy.Catalog.Facility(t)!.Output));
        return options.Any(t => Place(node, worst, t));
    }

    /// <summary>
    /// Turns the most starved facility into one that eats the node's spare stock.
    /// </summary>
    bool Eat(string node, FacilityInfo worst)
    {
        string faction = run.Owner(node)!;
        var options = Spare(node)
            .SelectMany(g => TradeRun.Rank.Select(EconomyCatalog.Id).Where(t => run.Eats(t, g) && run.Feedable(t, faction) && !run.CheapOutput(faction, t)))
            .Distinct();
        return options.Any(t => t != worst.Type && run.Start(faction, node, t, worst.Id));
    }

    /// <summary>
    /// The goods a node holds more of than it wants, the most valuable pile first.
    /// </summary>
    IEnumerable<string> Spare(string node) => run.Network.Economy.Goods(node)
        .Select(g => (Good: g.Key, Extra: g.Value - run.Wanted(node, g.Key)))
        .Where(g => g.Extra > 1)
        .OrderByDescending(g => g.Extra * (run.Network.Economy.Catalog.Good(g.Good)?.Cats ?? 0))
        .ThenBy(g => g.Good, StringComparer.Ordinal)
        .Select(g => g.Good);

    /// <summary>
    /// Builds <paramref name="type"/> at the node in a free slot, else converts <paramref name="worst"/> into it.
    /// </summary>
    bool Place(string node, FacilityInfo worst, string type)
    {
        if (type == worst.Type) return false;

        string faction = run.Owner(node)!;
        return run.Start(faction, node, type, null) || run.Start(faction, node, type, worst.Id);
    }

    /// <summary>
    /// A Draft 18 id without its prefix.
    /// </summary>
    static string Short(string id) => id.StartsWith("vanilla:", StringComparison.Ordinal) ? id["vanilla:".Length..] : id;

    #endregion
}
