using System.Text;
using System.Text.Json.Serialization;

namespace Logistics;

/// <summary>
/// Something that happened in the network, queued when it happens and delivered in Logistics Core's serial step (docs/logistics-core.md "Events").
/// <see cref="Hour"/> is the game hour it happened in. Events still queued when the game saves are saved with it.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "event")]
[JsonDerivedType(typeof(OwnerChanged), "owner-changed")]
[JsonDerivedType(typeof(CaptureRefused), "capture-refused")]
[JsonDerivedType(typeof(PenaltyStarted), "penalty-started")]
[JsonDerivedType(typeof(PenaltyEnded), "penalty-ended")]
[JsonDerivedType(typeof(PeopleAdded), "people-added")]
[JsonDerivedType(typeof(PersonKnockedOut), "person-knocked-out")]
[JsonDerivedType(typeof(PersonRecovered), "person-recovered")]
[JsonDerivedType(typeof(PersonDied), "person-died")]
[JsonDerivedType(typeof(PersonMoved), "person-moved")]
[JsonDerivedType(typeof(TierChanged), "tier-changed")]
[JsonDerivedType(typeof(FacilityStarted), "facility-started")]
[JsonDerivedType(typeof(FacilityReady), "facility-ready")]
[JsonDerivedType(typeof(FacilityWrecked), "facility-wrecked")]
[JsonDerivedType(typeof(FacilityRemoved), "facility-removed")]
[JsonDerivedType(typeof(WorkersHit), "workers-hit")]
[JsonDerivedType(typeof(WorkerBack), "worker-back")]
[JsonDerivedType(typeof(UpkeepMissed), "upkeep-missed")]
[JsonDerivedType(typeof(PartySent), "party-sent")]
[JsonDerivedType(typeof(CaravanTaken), "caravan-taken")]
public abstract record LogisticsEvent(long Hour, string NodeId);

/// <summary>
/// The node changed hands from <paramref name="From"/> to <paramref name="To"/>.
/// </summary>
public sealed record OwnerChanged(long Hour, string NodeId, string? From, string? To) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A capture by <paramref name="Faction"/> was refused (<paramref name="Reason"/>).
/// </summary>
public sealed record CaptureRefused(long Hour, string NodeId, string Faction, CaptureResult Reason) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// The node came under the refused-flip penalty until <paramref name="UntilHour"/> (a refusal while it is under one restarts the clock).
/// </summary>
public sealed record PenaltyStarted(long Hour, string NodeId, long UntilHour) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// The node's refused-flip penalty ran out.
/// </summary>
public sealed record PenaltyEnded(long Hour, string NodeId) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// The town started or stopped starving, or could now be flipped or no longer (<see cref="TownHunger"/>), for news and rumours.
/// </summary>
public sealed record TownHungerChanged(long Hour, string NodeId, bool Starving, bool CouldFlip) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// People of <paramref name="SquadType"/> joined the node's stock at <paramref name="Tier"/>; <paramref name="People"/> are their ids.
/// </summary>
public sealed record PeopleAdded(long Hour, string NodeId, string SquadType, Tier Tier, IReadOnlyList<long> People) : LogisticsEvent(Hour, NodeId)
{
    /// <summary>
    /// Prints the ids themselves, so the text (which the state hash reads) is the same before a save and after a load.
    /// </summary>
    protected override bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Hour = {Hour}, NodeId = {NodeId}, SquadType = {SquadType}, Tier = {Tier}, People = [{string.Join(", ", People)}]");
        return true;
    }
}

/// <summary>
/// A stocked person was knocked out until <paramref name="UntilHour"/>.
/// </summary>
public sealed record PersonKnockedOut(long Hour, string NodeId, long Person, long UntilHour) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A knocked-out person is ready again.
/// </summary>
public sealed record PersonRecovered(long Hour, string NodeId, long Person) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A stocked person died and left the stock; replacing them costs their squad type's full price again.
/// </summary>
public sealed record PersonDied(long Hour, string NodeId, long Person, string SquadType, Tier Tier) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A stocked person moved from the node to <paramref name="To"/>.
/// </summary>
public sealed record PersonMoved(long Hour, string NodeId, long Person, string To) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A stocked person's tier changed from <paramref name="From"/> to <paramref name="To"/> (drill, a fight, bought, or slipped for unpaid maintenance).
/// </summary>
public sealed record TierChanged(long Hour, string NodeId, long Person, Tier From, Tier To) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// Work on a facility began: built new (<paramref name="From"/> null), rebuilt after a wreck (<paramref name="From"/> = <paramref name="Type"/>) or
/// converted from <paramref name="From"/>. It is ready at <paramref name="ReadyAtHour"/>.
/// </summary>
public sealed record FacilityStarted(long Hour, string NodeId, long Facility, string Type, long ReadyAtHour, string? From)
    : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A facility's building, rebuilding or conversion finished: it works as <paramref name="Type"/>.
/// </summary>
public sealed record FacilityReady(long Hour, string NodeId, long Facility, string Type) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A facility was wrecked; it makes nothing until rebuilt.
/// </summary>
public sealed record FacilityWrecked(long Hour, string NodeId, long Facility, string Type) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A facility was taken down and its slot is free.
/// </summary>
public sealed record FacilityRemoved(long Hour, string NodeId, long Facility, string Type) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A facility's workers were hit: <paramref name="KnockedOut"/> knocked out, <paramref name="Killed"/> killed.
/// </summary>
public sealed record WorkersHit(long Hour, string NodeId, long Facility, int KnockedOut, int Killed) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A facility has a worker back: recovered from a knockout, or a replacement for one killed (<paramref name="Replaced"/>).
/// </summary>
public sealed record WorkerBack(long Hour, string NodeId, long Facility, bool Replaced) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A facility's weekly upkeep went unpaid: the node was <paramref name="Short"/> units of <paramref name="Good"/> short. It makes half until the
/// next upkeep is paid.
/// </summary>
public sealed record UpkeepMissed(long Hour, string NodeId, long Facility, string Good, double Short) : LogisticsEvent(Hour, NodeId);

/// <summary>
/// The trade policy sent a party from the node (docs/logistics-core.md "Simulation"): <paramref name="Kind"/> as <see cref="RoadParty.Kind"/>,
/// fighting for <paramref name="Faction"/>, marching on <paramref name="Target"/> (null: it holds a road), with <paramref name="Points"/> points.
/// <see cref="ILogisticsApi.Parties"/> has its road.
/// </summary>
public sealed record PartySent(long Hour, string NodeId, long Party, string Kind, string Faction, string? Target, double Points)
    : LogisticsEvent(Hour, NodeId);

/// <summary>
/// A caravan of the trade policy was taken on a road ending at the node: by <paramref name="By"/>'s party (a faction id, or <c>player</c>), or by
/// crime (<paramref name="By"/> = <c>crime</c>); its <paramref name="Units"/> units of goods are gone.
/// </summary>
public sealed record CaravanTaken(long Hour, string NodeId, long Trip, string Faction, string By, double Units) : LogisticsEvent(Hour, NodeId);
