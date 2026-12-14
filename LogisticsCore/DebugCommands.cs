using Meitou.Simulation;

namespace Logistics.Core;

/// <summary>
/// The debug tools' command: run <see cref="Days"/> whole days of the economy at once (<see cref="LogisticsNetwork.AdvanceDays"/>). Applied while
/// paused too.
/// </summary>
public sealed record LogisticsAdvance(int Days) : SimCommand, IPausedCommand;

/// <summary>
/// The debug tools' contract: the trade policy hires a minor raider to raid, sabotage, blockade or assassinate at <see cref="Node"/>
/// (<see cref="Policy.TradeRun.Contract"/>). Applied while paused too.
/// </summary>
public sealed record LogisticsContract(Policy.PartyKind Kind, string Node) : SimCommand, IPausedCommand;

/// <summary>
/// The debug quartermaster's command: <see cref="Character"/> buys (<see cref="Buy"/>) or sells <see cref="Units"/> of <see cref="Good"/> with the
/// node <see cref="Node"/> at the catalogue price (<see cref="Quartermaster"/>). Applied while paused too.
/// </summary>
public sealed record LogisticsTrade(string Node, string Good, double Units, bool Buy, CharacterId Character) : SimCommand, IPausedCommand;
