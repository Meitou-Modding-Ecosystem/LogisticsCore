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
