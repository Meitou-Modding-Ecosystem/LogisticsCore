namespace Logistics;

/// <summary>
/// How trained a stocked person is (docs/squad-stock.md "Tiers"). Recruit, veteran and elite stand for every combat stat at about 30, 50 and 70,
/// SquadArena's head-to-head ladder.
/// </summary>
public enum Tier
{
    /// <summary>
    /// Combat stats about 30: worth 1 (the baseline).
    /// </summary>
    Recruit,

    /// <summary>
    /// Combat stats about 50: worth about 2.5 recruits.
    /// </summary>
    Veteran,

    /// <summary>
    /// Combat stats about 70: worth about 5 recruits.
    /// </summary>
    Elite,
}

/// <summary>
/// A stocked person's state. A dead person leaves the stock, so there is no dead state.
/// </summary>
public enum PersonState
{
    /// <summary>
    /// Fit to take the field.
    /// </summary>
    Ready,

    /// <summary>
    /// Knocked out, recovering until <see cref="StockedPerson.RecoversAtHour"/>.
    /// </summary>
    KnockedOut,
}

/// <summary>
/// Where a squad type's points per head come from.
/// </summary>
public enum ValueSource
{
    /// <summary>
    /// Measured in SquadArena fights against Dust Bandits (vanilla game data).
    /// </summary>
    Measured,

    /// <summary>
    /// Estimated from the template's members' <c>combat stats</c> on SquadArena's tier ladder, for the loaded mod list.
    /// </summary>
    Estimated,

    /// <summary>
    /// Set by a mod (<see cref="ILogisticsMod.DefineSquadType"/> or <see cref="ILogisticsMod.SetSquadValue"/>); <see cref="SquadType.SetBy"/> names it.
    /// </summary>
    Mod,

    /// <summary>
    /// One of Logistics Core's balance roles (docs/squad-stock.md "Roles"): the same points for every faction, whatever its vanilla squads field.
    /// </summary>
    Role,
}

/// <summary>
/// A kind of squad that nodes stock. <see cref="Id"/> is <c>vanilla:&lt;template id&gt;</c> for every SQUAD_TEMPLATE and UNIQUE_SQUAD_TEMPLATE of the
/// loaded game, <c>&lt;modId&gt;:&lt;name&gt;</c> for a mod's own. <see cref="Template"/> is the record it spawns as (null for a mod type with none);
/// <see cref="Heads"/> its expected size; <see cref="PointsPerHead"/> what one of its people is worth at <see cref="BaseTier"/>, in points
/// (100 = 1 Dust Bandit). <see cref="SetBy"/> is the mod that last set the value, null for Logistics Core's own.
/// </summary>
public sealed record SquadType(string Id, string Name, string? Template, string? Faction, double Heads, double PointsPerHead, Tier BaseTier,
    ValueSource Source, string? SetBy)
{
    /// <summary>
    /// What one of its people is worth at <paramref name="tier"/>, in points.
    /// </summary>
    public double Worth(Tier tier) => SquadPrices.Worth(PointsPerHead, BaseTier, tier);

    /// <summary>
    /// What hiring one of its people at <paramref name="tier"/> costs, in cats.
    /// </summary>
    public double Cats(Tier tier) => SquadPrices.Cats(Worth(tier));

    /// <summary>
    /// What a whole squad at <see cref="BaseTier"/> is worth, in points.
    /// </summary>
    public double SquadWorth => PointsPerHead * Heads;
}

/// <summary>
/// One person in a node's squad stock. <see cref="Id"/> is unique in the world and never reused; <see cref="Faction"/> is the FACTION they fight for
/// (the squad type's, else the node's holder when stocked). <see cref="RecoversAtHour"/> is the game hour a knocked-out person is ready again.
/// </summary>
public sealed record StockedPerson(long Id, string NodeId, string SquadType, string? Faction, Tier Tier, PersonState State, long? RecoversAtHour);

/// <summary>
/// How many people of one squad type and tier a node stocks, ready and knocked out.
/// </summary>
public sealed record SquadCount(string SquadType, Tier Tier, int Ready, int KnockedOut);

/// <summary>
/// A node's squad stock in sum: people ready and knocked out, what they are worth (points), what they would cost to hire (cats), what their tiers
/// draw in maintenance each week (cats, before any faction factor), and the counts by squad type and tier.
/// </summary>
public sealed record StockSummary(string NodeId, int Ready, int KnockedOut, double Points, double Cats, double MaintenanceCatsPerWeek,
    IReadOnlyList<SquadCount> Counts);

/// <summary>
/// The answer to a squad stock command (<see cref="ILogisticsMod.AddPeople"/>, <see cref="ILogisticsMod.KnockOut"/> and the rest).
/// </summary>
public enum StockResult
{
    /// <summary>
    /// Done.
    /// </summary>
    Done,

    /// <summary>
    /// No node with that id.
    /// </summary>
    UnknownNode,

    /// <summary>
    /// No squad type with that id.
    /// </summary>
    UnknownSquadType,

    /// <summary>
    /// No stocked person with that id (never stocked, or dead).
    /// </summary>
    UnknownPerson,

    /// <summary>
    /// The command changes nothing (a person already at that tier or node, a knockout of a knocked-out person, a count below 1).
    /// </summary>
    NoChange,
}

/// <summary>
/// The baseline prices (WarOrchestration #42 plan, "Prices in cats", decided 2026-12-04). Points stay hidden from players; factions and players pay
/// in cats' worth of goods. The vanilla Mercenary patrol should cost about 2,000 cats: it rates 21.4 Dust Bandits on Meitou 0.26.3 (28 on 0.24.3,
/// when the rate was 70), so 1 Dust Bandit is 93 cats.
/// </summary>
public static class SquadPrices
{
    /// <summary>
    /// Points one Dust Bandit is worth: SquadArena's unit.
    /// </summary>
    public const double PointsPerDustBandit = 100;

    /// <summary>
    /// Cats one Dust Bandit costs.
    /// </summary>
    public const double CatsPerDustBandit = 93;

    /// <summary>
    /// Points per head of a recruit, veteran and elite with the same basic kit (SquadArena #52 ladders).
    /// </summary>
    public static double LadderPoints(Tier tier) => tier switch
    {
        Tier.Recruit => 270,
        Tier.Veteran => 670,
        _ => 1350,
    };

    /// <summary>
    /// The <c>combat stats</c> each tier stands for.
    /// </summary>
    public static int LadderStats(Tier tier) => tier switch
    {
        Tier.Recruit => 30,
        Tier.Veteran => 50,
        _ => 70,
    };

    /// <summary>
    /// What a tier is worth in recruits: 1, 2.5 and 5 (the ladder's head-to-head multipliers).
    /// </summary>
    public static double Factor(Tier tier) => tier switch
    {
        Tier.Recruit => 1,
        Tier.Veteran => 2.5,
        _ => 5,
    };

    /// <summary>
    /// Weekly maintenance of a tier, in cats, before the faction factor: nothing for a recruit (food is upkeep, paid by heads), 1 drink (150) for a
    /// veteran, 2 (300) for an elite.
    /// </summary>
    public static double MaintenanceCatsPerWeek(Tier tier) => tier switch
    {
        Tier.Recruit => 0,
        Tier.Veteran => 150,
        _ => 300,
    };

    /// <summary>
    /// Cats for <paramref name="points"/>.
    /// </summary>
    public static double Cats(double points) => points * CatsPerDustBandit / PointsPerDustBandit;

    /// <summary>
    /// What a person of a type worth <paramref name="pointsPerHead"/> at <paramref name="baseTier"/> is worth at <paramref name="tier"/>: the type's
    /// value scaled by the tiers' factors, so a type's own people keep their measured worth and a promotion multiplies it.
    /// </summary>
    public static double Worth(double pointsPerHead, Tier baseTier, Tier tier) => pointsPerHead * Factor(tier) / Factor(baseTier);

    /// <summary>
    /// The tier nearest to <paramref name="pointsPerHead"/> on the ladder, by ratio (so 140 points, a Dust Bandit's, is a recruit).
    /// </summary>
    public static Tier TierOf(double pointsPerHead)
    {
        if (pointsPerHead <= 0) return Tier.Recruit;

        return Enum.GetValues<Tier>().MinBy(t => Math.Abs(Math.Log(pointsPerHead / LadderPoints(t))));
    }

    /// <summary>
    /// Points per head for a character with <paramref name="combatStats"/>: log-linear between the ladder's rungs (30, 50, 70), extended past them
    /// along the nearest segment, at least 10.
    /// </summary>
    public static double PointsForStats(double combatStats)
    {
        var (lo, hi) = combatStats < LadderStats(Tier.Veteran) ? (Tier.Recruit, Tier.Veteran) : (Tier.Veteran, Tier.Elite);
        double slope = Math.Log(LadderPoints(hi) / LadderPoints(lo)) / (LadderStats(hi) - LadderStats(lo));
        return Math.Max(10, LadderPoints(lo) * Math.Exp(slope * (combatStats - LadderStats(lo))));
    }
}
