using Meitou.Data;
using Meitou.Simulation.Population;

namespace Logistics.Core.Policy;

/// <summary>
/// What the trade policy runs on: the network, the game's records (faction names) and the world's population data (the roads).
/// </summary>
public sealed record PolicyMap(LogisticsNetwork Network, GameDatabase Db, PopulationData Data);
