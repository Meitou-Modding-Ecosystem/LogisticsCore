using Logistics.Seed;

namespace Logistics.Core;

/// <summary>
/// Town defences for balance (docs/squad-stock.md "Defences"): every node of a producing faction (one that holds a deposit) starts with its
/// faction's role squads (<see cref="SquadRoles"/>), sized by the node's strategic value, never by what its vanilla town fields. A node's value is
/// its facility slots plus <see cref="DepositWeight"/> per deposit it and its estates hold. Nodes of other factions keep their vanilla residents.
/// </summary>
public static class Defences
{
    /// <summary>
    /// What one deposit adds to a node's value, in facility slots.
    /// </summary>
    public const double DepositWeight = 2;

    /// <summary>
    /// The guard and watch points a node fields per unit of value, half in each.
    /// </summary>
    public const double PointsPerValue = 1_000;

    /// <summary>
    /// The producing factions (holding a deposit) and the other factions holding a node, each sorted.
    /// </summary>
    public static (IReadOnlyList<string> Producers, IReadOnlyList<string> Others) Factions(IReadOnlyList<NodeSeed> nodes, EconomySetup economy)
    {
        var withDeposits = economy.Deposits.Select(d => d.NodeId).ToHashSet(StringComparer.Ordinal);
        var producers = nodes.Where(n => n.Owner is not null && withDeposits.Contains(n.Id)).Select(n => n.Owner!).ToHashSet(StringComparer.Ordinal);
        var others = nodes.Select(n => n.Owner).OfType<string>().Where(o => !producers.Contains(o)).ToHashSet(StringComparer.Ordinal);
        return ([.. producers.Order(StringComparer.Ordinal)], [.. others.Order(StringComparer.Ordinal)]);
    }

    /// <summary>
    /// The value of every node held by a producing faction, by node id: its slots plus <see cref="DepositWeight"/> per deposit at the node and at
    /// its estates.
    /// </summary>
    public static IReadOnlyDictionary<string, double> Values(IReadOnlyList<NodeSeed> nodes, EconomySetup economy)
    {
        var producers = Factions(nodes, economy).Producers.ToHashSet(StringComparer.Ordinal);
        var deposits = economy.Deposits.GroupBy(d => d.NodeId).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var estates = nodes
            .Where(n => economy.ParentOf(n.Id) is not null)
            .GroupBy(n => economy.ParentOf(n.Id)!)
            .ToDictionary(g => g.Key, g => g.Sum(n => deposits.GetValueOrDefault(n.Id)), StringComparer.Ordinal);

        return nodes
            .Where(n => n.Owner is { } o && producers.Contains(o))
            .ToDictionary(
                n => n.Id,
                n => economy.SlotsOf(n) + DepositWeight * (deposits.GetValueOrDefault(n.Id) + estates.GetValueOrDefault(n.Id)),
                StringComparer.Ordinal);
    }

    /// <summary>
    /// The squads every node starts with, sorted by node, then type: a producing faction's node gets its faction's guard and watch squads worth
    /// its value times <see cref="PointsPerValue"/> (half each, at least one of each), one edge patrol, one civilian workers squad per facility it
    /// starts with, and, unless it is an estate, the leader and retinue; every other node its <paramref name="vanilla"/> residents.
    /// </summary>
    public static IReadOnlyList<GarrisonSeed> Garrisons(IReadOnlyList<VanillaGarrison> vanilla, IReadOnlyList<NodeSeed> nodes, EconomySetup economy)
    {
        ArgumentNullException.ThrowIfNull(vanilla);
        var values = Values(nodes, economy);
        var facilities = economy.Facilities.GroupBy(f => f.NodeId).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var result = vanilla
            .Where(g => !values.ContainsKey(g.NodeId))
            .Select(g => new GarrisonSeed(g.NodeId, VanillaSquads.TypeId(g.Template), g.Squads))
            .ToList();
        foreach (var node in nodes.Where(n => values.ContainsKey(n.Id)))
            result.AddRange(Town(node, values[node.Id], facilities.GetValueOrDefault(node.Id), economy.ParentOf(node.Id) is not null));

        return [.. result
            .Where(g => g.Squads > 0)
            .OrderBy(g => g.NodeId, StringComparer.Ordinal)
            .ThenBy(g => g.SquadType, StringComparer.Ordinal)];
    }

    /// <summary>
    /// One producing faction's node's squads.
    /// </summary>
    static IEnumerable<GarrisonSeed> Town(NodeSeed node, double value, int facilities, bool estate)
    {
        string owner = node.Owner!;
        double half = value * PointsPerValue / 2;
        yield return Seed(node, owner, SquadRole.CityGuard, Squads(half, SquadRole.CityGuard));
        yield return Seed(node, owner, SquadRole.CityWatch, Squads(half, SquadRole.CityWatch));
        yield return Seed(node, owner, SquadRole.EdgePatrol, 1);
        yield return Seed(node, owner, SquadRole.Workers, facilities);
        if (!estate) yield return Seed(node, owner, SquadRole.LeaderRetinue, 1);
    }

    /// <summary>
    /// How many whole squads of a role come nearest <paramref name="points"/>; at least one.
    /// </summary>
    static int Squads(double points, SquadRole role) => Math.Max(1, (int)Math.Round(points / SquadRoles.Spec(role).Points, MidpointRounding.AwayFromZero));

    /// <summary>
    /// A garrison entry of the node's holder's role.
    /// </summary>
    static GarrisonSeed Seed(NodeSeed node, string owner, SquadRole role, int squads) => new(node.Id, SquadRoles.TypeId(owner, role), squads);
}
