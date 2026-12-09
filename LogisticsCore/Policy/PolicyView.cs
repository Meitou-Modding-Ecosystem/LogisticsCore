namespace Logistics.Core.Policy;

/// <summary>
/// What the debug tools show of the trade policy (<c>lc trade</c>, <c>lc raids</c>, <c>lc minors</c>, <c>lc squads</c>, <c>lc crime</c>): a copy made on the world's
/// thread with the network's view.
/// </summary>
public sealed record PolicyView(int Day, IReadOnlyList<DebugCaravan> Caravans, IReadOnlyList<DebugParty> Parties, IReadOnlyList<DebugRaid> Raids,
    IReadOnlyList<DebugMinor> Minors, IReadOnlyList<DebugSquad> Squads)
{
    /// <summary>
    /// Criminality at every node that feels any (<c>lc crime</c>); empty when the run has none.
    /// </summary>
    public IReadOnlyList<DebugCrime> Crime { get; init; } = [];
}

/// <summary>
/// Criminality at a node: its own stock (a base's), the crime it feels with its neighbours', its defence, and whether it is a base.
/// </summary>
public sealed record DebugCrime(string Node, double Stock, double Pressure, double Defence, bool Base);

/// <summary>
/// Goods on the road under one trip id: where they left (empty for a payment or delivery the policy did not log) and each drop.
/// </summary>
public sealed record DebugCaravan(long Trip, string From, IReadOnlyList<DebugDrop> Drops);

/// <summary>
/// One drop of a caravan: the policy day it arrives, where, what and how much.
/// </summary>
public sealed record DebugDrop(int Day, string Node, string Good, double Amount);

/// <summary>
/// A party on the road: what it is, whose, where it is headed, its points and home.
/// </summary>
public sealed record DebugParty(long Id, PartyKind Kind, string Side, string? Target, double Strength, string Home);

/// <summary>
/// A raid a node faced in the last weeks: the day, the raiders' points, and whether the node lost its latest.
/// </summary>
public sealed record DebugRaid(string Node, int Day, double Points, bool Lost);

/// <summary>
/// A minor faction: its capital, food, treasury in cats, and its desperate raiders, free warlords and bought warlords (heads).
/// </summary>
public sealed record DebugMinor(string Faction, string Name, string Capital, double Food, double Treasury, int Weak, int Guard, int Strong);

/// <summary>
/// A major's levy or defence squad: where, its role (null: a basic levy), free or paid, in shoddy gear, and its people.
/// </summary>
public sealed record DebugSquad(string Faction, string Node, string? Role, bool Free, bool Shoddy, int People);
