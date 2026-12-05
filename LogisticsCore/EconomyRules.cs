namespace Logistics.Core;

/// <summary>
/// The dependents' economy registrations (<see cref="ILogisticsMod.SetDeposit"/>, <see cref="ILogisticsMod.SetFacilities"/>,
/// <see cref="ILogisticsMod.BanGood"/>, <see cref="ILogisticsMod.SetSlots"/>), kept by the mod that made them and applied over each world's default seeding. Frozen once the first world
/// is built.
/// </summary>
public sealed class EconomyRules
{
    /// <summary>
    /// A node's deposit of one good.
    /// </summary>
    internal sealed record DepositRule(string Mod, string NodeId, string Good, double PerDay);

    /// <summary>
    /// A node's starting facilities.
    /// </summary>
    internal sealed record FacilitiesRule(string Mod, string NodeId, IReadOnlyList<string> Types);

    /// <summary>
    /// A good a faction will not make or buy.
    /// </summary>
    internal sealed record BanRule(string Mod, string Faction, string Good);

    /// <summary>
    /// How many facilities a node holds, in place of what its kind of town gives.
    /// </summary>
    internal sealed record SlotsRule(string Mod, string NodeId, int Slots);

    /// <summary>
    /// The deposits in registration order.
    /// </summary>
    readonly List<DepositRule> _deposits = [];

    /// <summary>
    /// The facility lists in registration order.
    /// </summary>
    readonly List<FacilitiesRule> _facilities = [];

    /// <summary>
    /// The bans in registration order.
    /// </summary>
    readonly List<BanRule> _bans = [];

    /// <summary>
    /// The slot counts in registration order.
    /// </summary>
    readonly List<SlotsRule> _slots = [];

    /// <summary>
    /// Whether registration has closed.
    /// </summary>
    public bool Frozen { get; private set; }

    /// <summary>
    /// Records <paramref name="mod"/>'s deposit of <paramref name="good"/> at a node (0 removes it).
    /// </summary>
    public void SetDeposit(string mod, string nodeId, string good, double perDay)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(nodeId);
        ArgumentException.ThrowIfNullOrEmpty(good);
        if (!double.IsFinite(perDay) || perDay < 0) throw new ArgumentOutOfRangeException(nameof(perDay), perDay, "Must be 0 or more.");

        _deposits.Add(new DepositRule(mod, nodeId, good, perDay));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s starting facilities for a node, replacing the default seeding's (empty removes them).
    /// </summary>
    public void SetFacilities(string mod, string nodeId, IReadOnlyList<string> types)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(nodeId);
        ArgumentNullException.ThrowIfNull(types);
        _facilities.Add(new FacilitiesRule(mod, nodeId, [.. types]));
    }

    /// <summary>
    /// Records that <paramref name="faction"/> bans <paramref name="good"/>.
    /// </summary>
    public void Ban(string mod, string faction, string good)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(faction);
        ArgumentException.ThrowIfNullOrEmpty(good);
        _bans.Add(new BanRule(mod, faction, good));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s slot count for a node.
    /// </summary>
    public void SetSlots(string mod, string nodeId, int slots)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(nodeId);
        ArgumentOutOfRangeException.ThrowIfNegative(slots);
        _slots.Add(new SlotsRule(mod, nodeId, slots));
    }

    /// <summary>
    /// Closes registration.
    /// </summary>
    public void Freeze() => Frozen = true;

    /// <summary>
    /// Drops everything <paramref name="mod"/> registered (its <c>Initialize</c> failed).
    /// </summary>
    public void Remove(string mod)
    {
        _deposits.RemoveAll(d => d.Mod == mod);
        _facilities.RemoveAll(f => f.Mod == mod);
        _bans.RemoveAll(b => b.Mod == mod);
        _slots.RemoveAll(s => s.Mod == mod);
    }

    /// <summary>
    /// The deposits in registration order.
    /// </summary>
    internal IReadOnlyList<DepositRule> Deposits => _deposits;

    /// <summary>
    /// The facility lists in registration order.
    /// </summary>
    internal IReadOnlyList<FacilitiesRule> Facilities => _facilities;

    /// <summary>
    /// The bans in registration order.
    /// </summary>
    internal IReadOnlyList<BanRule> Bans => _bans;

    /// <summary>
    /// The slot counts in registration order.
    /// </summary>
    internal IReadOnlyList<SlotsRule> Slots => _slots;

    /// <summary>
    /// Throws once registration has closed.
    /// </summary>
    void Open()
    {
        if (Frozen) throw new InvalidOperationException("Logistics Core takes economy registrations only in Initialize.");
    }
}
