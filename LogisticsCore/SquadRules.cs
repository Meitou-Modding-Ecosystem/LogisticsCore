namespace Logistics.Core;

/// <summary>
/// The dependents' squad registrations (<see cref="ILogisticsMod.DefineSquadType"/>, <see cref="ILogisticsMod.SetSquadValue"/>,
/// <see cref="ILogisticsMod.SetGarrison"/>), kept by the mod that made them and applied to each world's vanilla squads. Frozen once the first world
/// is built.
/// </summary>
public sealed class SquadRules
{
    /// <summary>
    /// A mod's own squad type.
    /// </summary>
    internal sealed record Definition(string Mod, SquadType Type);

    /// <summary>
    /// A value set on any squad type.
    /// </summary>
    internal sealed record Value(string Mod, string SquadType, double PointsPerHead, Tier? BaseTier);

    /// <summary>
    /// A node's starting squads of one type.
    /// </summary>
    internal sealed record Garrison(string Mod, string NodeId, string SquadType, int Squads);

    /// <summary>
    /// The definitions by id.
    /// </summary>
    readonly SortedDictionary<string, Definition> _definitions = new(StringComparer.Ordinal);

    /// <summary>
    /// The values in registration order.
    /// </summary>
    readonly List<Value> _values = [];

    /// <summary>
    /// The garrisons in registration order.
    /// </summary>
    readonly List<Garrison> _garrisons = [];

    /// <summary>
    /// Whether registration has closed.
    /// </summary>
    public bool Frozen { get; private set; }

    /// <summary>
    /// Defines <paramref name="mod"/>'s squad type.
    /// </summary>
    public void Define(string mod, string id, string name, string? template, string? faction, double heads, double pointsPerHead, Tier baseTier)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(name);
        RequirePrefix(mod, id);
        Positive(heads, nameof(heads));
        Positive(pointsPerHead, nameof(pointsPerHead));
        if (_definitions.ContainsKey(id)) throw new ArgumentException($"Squad type {id} is defined twice.", nameof(id));

        _definitions[id] = new Definition(mod, new SquadType(id, name, template, faction, heads, pointsPerHead, baseTier, ValueSource.Mod, mod));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s value for a squad type.
    /// </summary>
    public void SetValue(string mod, string id, double pointsPerHead, Tier? baseTier)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(id);
        Positive(pointsPerHead, nameof(pointsPerHead));
        _values.Add(new Value(mod, id, pointsPerHead, baseTier));
    }

    /// <summary>
    /// Records <paramref name="mod"/>'s starting squads of a type at a node.
    /// </summary>
    public void SetGarrison(string mod, string nodeId, string id, int squads)
    {
        Open();
        ArgumentException.ThrowIfNullOrEmpty(nodeId);
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentOutOfRangeException.ThrowIfNegative(squads);
        _garrisons.Add(new Garrison(mod, nodeId, id, squads));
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
        foreach (string id in _definitions.Where(d => d.Value.Mod == mod).Select(d => d.Key).ToList()) _definitions.Remove(id);
        _values.RemoveAll(v => v.Mod == mod);
        _garrisons.RemoveAll(g => g.Mod == mod);
    }

    /// <summary>
    /// The mods' own squad types, by id.
    /// </summary>
    internal IEnumerable<Definition> Definitions => _definitions.Values;

    /// <summary>
    /// The values in registration order.
    /// </summary>
    internal IReadOnlyList<Value> Values => _values;

    /// <summary>
    /// The garrisons in registration order.
    /// </summary>
    internal IReadOnlyList<Garrison> Garrisons => _garrisons;

    /// <summary>
    /// Throws once registration has closed.
    /// </summary>
    void Open()
    {
        if (Frozen) throw new InvalidOperationException("Logistics Core takes squad registrations only in Initialize.");
    }

    /// <summary>
    /// Throws unless <paramref name="id"/> is <c>&lt;mod&gt;:&lt;name&gt;</c>.
    /// </summary>
    static void RequirePrefix(string mod, string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        if (!id.StartsWith(mod + ":", StringComparison.Ordinal) || id.Length == mod.Length + 1)
            throw new ArgumentException($"Squad type {id} must be named {mod}:<name>.", nameof(id));
    }

    /// <summary>
    /// Throws unless <paramref name="value"/> is above 0 and finite.
    /// </summary>
    static void Positive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(name, value, "Must be above 0.");
    }
}
