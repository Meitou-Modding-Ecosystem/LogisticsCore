namespace Logistics.Core;

/// <summary>
/// A squad's job in the balance (docs/squad-stock.md "Roles"). The first nine are every producing faction's, the last three every other faction's.
/// </summary>
public enum SquadRole
{
    /// <summary>
    /// Guards a caravan of food or processed goods.
    /// </summary>
    GuardedCaravan,

    /// <summary>
    /// Guards a caravan of raw goods.
    /// </summary>
    WeakCaravan,

    /// <summary>
    /// A town's guard.
    /// </summary>
    CityGuard,

    /// <summary>
    /// A town's leader and retinue: they respawn for free each day, and only the player or an assassination squad beats them.
    /// </summary>
    LeaderRetinue,

    /// <summary>
    /// A town's watch: more heads, each worth less.
    /// </summary>
    CityWatch,

    /// <summary>
    /// Patrols the roads at a town's edge.
    /// </summary>
    EdgePatrol,

    /// <summary>
    /// Raids enemy towns (a war band).
    /// </summary>
    CityRaiders,

    /// <summary>
    /// Kills a starving town's leader and retinue, which flips the town.
    /// </summary>
    Assassins,

    /// <summary>
    /// Works a facility.
    /// </summary>
    Workers,

    /// <summary>
    /// A bandit or minor faction's raid.
    /// </summary>
    BanditRaiders,

    /// <summary>
    /// A bandit raid out of need: weaker.
    /// </summary>
    DesperateRaiders,

    /// <summary>
    /// A bandit or minor faction's strongest band.
    /// </summary>
    Warlords,
}

/// <summary>
/// The gear a role's people carry, as SquadArena measured it (SquadArena results/lcv-values).
/// </summary>
public enum RoleKit
{
    /// <summary>
    /// Medium armour (Chain Shirt, Mercenary Leather Armour, reinforced Cargopants) and a Catun No.3 katana: the ladder's baseline.
    /// </summary>
    Medium,

    /// <summary>
    /// Light armour (Leather Shirt, padded Cargopants) and a Catun No.3 katana.
    /// </summary>
    Light,

    /// <summary>
    /// No armour and a Rusted Junk katana.
    /// </summary>
    Junk,

    /// <summary>
    /// The vanilla Dust Bandit fighter (combat stats 15, junk blades, rags), measured directly at 121 points a head in its squad of 10.7.
    /// </summary>
    DustBandit,
}

/// <summary>
/// A role's whole-squad <see cref="Points"/> (SquadArena points, 100 = one Dust Bandit), its <see cref="Heads"/>, and the <see cref="Stats"/>
/// (every combat stat, athletics and strength) and <see cref="Kit"/> that make a squad of Greenlanders worth those points on the SquadArena fit;
/// <see cref="Athletics"/> raises one role's athletics alone, for speed (athletics doesn't change what a squad scores in the arena).
/// </summary>
public sealed record RoleSpec(SquadRole Role, string Name, double Points, int Heads, int Stats, RoleKit Kit, int? Athletics = null)
{
    /// <summary>
    /// The athletics the role's heads run with: <see cref="Athletics"/>, else <see cref="Stats"/>.
    /// </summary>
    public int Run => Athletics ?? Stats;
}

/// <summary>
/// The balance roles (docs/squad-stock.md "Roles"): every producing faction (one holding a deposit) has the nine town roles, every other faction
/// that holds a node the three bandit roles, each worth the same points whatever the faction. A role type spawns as the faction's own people: its
/// strongest vanilla template per head (its weakest for workers).
/// </summary>
public static class SquadRoles
{
    /// <summary>
    /// The town roles of a producing faction.
    /// </summary>
    public static IReadOnlyList<RoleSpec> Town { get; } =
    [
        new(SquadRole.GuardedCaravan, "guarded caravan", 2_000, 8, 15, RoleKit.Medium),
        new(SquadRole.WeakCaravan, "weak caravan", 800, 3, 26, RoleKit.Light, Athletics: 76),
        new(SquadRole.CityGuard, "city guard", 2_000, 8, 15, RoleKit.Medium),
        new(SquadRole.LeaderRetinue, "leader and retinue", 3_000, 6, 29, RoleKit.Medium),
        new(SquadRole.CityWatch, "city watch", 1_500, 12, 15, RoleKit.DustBandit),
        new(SquadRole.EdgePatrol, "edge patrol", 1_200, 5, 17, RoleKit.Medium),
        new(SquadRole.CityRaiders, "city raiders", 1_000, 6, 11, RoleKit.Light),
        new(SquadRole.Assassins, "assassination squad", 1_000, 3, 30, RoleKit.Light),
        new(SquadRole.Workers, "civilian workers", 200, 2, 15, RoleKit.DustBandit),
    ];

    /// <summary>
    /// The roles of a bandit or minor faction.
    /// </summary>
    public static IReadOnlyList<RoleSpec> Bandit { get; } =
    [
        new(SquadRole.BanditRaiders, "bandit raiders", 1_200, 8, 12, RoleKit.Junk),
        new(SquadRole.DesperateRaiders, "desperate raiders", 800, 8, 15, RoleKit.DustBandit),
        new(SquadRole.Warlords, "warlords", 1_800, 6, 21, RoleKit.Medium),
    ];

    /// <summary>
    /// A role's spec.
    /// </summary>
    public static RoleSpec Spec(SquadRole role) => Town.Concat(Bandit).First(s => s.Role == role);

    /// <summary>
    /// The squad type id of a faction's role: <c>role:&lt;FACTION id&gt;:&lt;role&gt;</c>.
    /// </summary>
    public static string TypeId(string faction, SquadRole role) => $"role:{faction}:{role}";

    /// <summary>
    /// The role types of a world: the town roles for each of <paramref name="producers"/>, the bandit roles for each of <paramref name="others"/>;
    /// each spawns as a template of its faction from <paramref name="vanilla"/> (none when the faction has no template with members).
    /// </summary>
    public static IReadOnlyList<SquadType> Types(IEnumerable<string> producers, IEnumerable<string> others, IEnumerable<SquadType> vanilla)
    {
        var byFaction = vanilla
            .Where(t => t.Faction is not null && t.Heads > 0)
            .GroupBy(t => t.Faction!)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.Id, StringComparer.Ordinal).ToList(), StringComparer.Ordinal);

        IEnumerable<SquadType> For(string faction, IReadOnlyList<RoleSpec> specs)
        {
            var own = byFaction.GetValueOrDefault(faction) ?? [];
            string? strongest = own.OrderByDescending(t => t.PointsPerHead).FirstOrDefault()?.Template;
            string? weakest = own.OrderBy(t => t.PointsPerHead).FirstOrDefault()?.Template;
            return specs.Select(s => Type(faction, s, s.Role == SquadRole.Workers ? weakest : strongest));
        }

        return [.. producers.Distinct().SelectMany(f => For(f, Town))
            .Concat(others.Distinct().SelectMany(f => For(f, Bandit)))
            .OrderBy(t => t.Id, StringComparer.Ordinal)];
    }

    /// <summary>
    /// One faction's role as a squad type.
    /// </summary>
    static SquadType Type(string faction, RoleSpec spec, string? template)
    {
        double perHead = spec.Points / spec.Heads;
        return new SquadType(TypeId(faction, spec.Role), spec.Name, template, faction, spec.Heads, perHead, SquadPrices.TierOf(perHead),
            ValueSource.Role, SetBy: null);
    }
}
