# Squad stock

Logistics Core stocks squads at nodes as people (Meitou-Modding-Ecosystem/LogisticsCore#46): every vanilla squad template is a squad type with a
baseline value, every town starts with its resident squads, and each stocked person has a tier and a state. War Orchestration, Dustlife and other
mods use these types and numbers, overwrite them, or add their own. Logistics Core decides nothing: it keeps the stock, prices it and saves it.
Moving squads over edges (transports) and spawning them in the world come with Logistics Core 0.3.

## Squad types

| Source | Id | Points per head |
| --- | --- | --- |
| Every SQUAD_TEMPLATE and UNIQUE_SQUAD_TEMPLATE of the loaded game | `vanilla:<template id>` | measured, else estimated (below) |
| A dependent's own type (`DefineSquadType`) | `<modId>:<name>` | the dependent's |

A `SquadType` has its template, faction, `Heads` (expected size), `PointsPerHead` (100 points = 1 Dust Bandit), `BaseTier`, `Source`
(`Measured`, `Estimated` or `Mod`) and `SetBy` (the mod that set the value).

- **Heads**: the game's expected size (`SquadFactory.ExpectedSize`: the leader, `squad`, `squad2`, `animals`, `animals2`) plus the mean of the
  `num random chars` picks. A squad stocks `round(Heads)` people (at least 1). 69 base templates have no members (shops, buildings) and stock nobody.
- **Measured**: 35 base-game templates SquadArena rated (`LogisticsSeed/vanilla-squad-points.json`, from SquadArena `results/lcv-values`,
  Meitou 0.26.3): 55% of the base game's stocked people. Per head = the squad's points over its mean fighters per roll. A measurement applies only
  while the loaded template's expected size is within 10% of its size on the base game; a mod list that changes the roster turns it back into an
  estimate. The Anti-Slavers' `base attack weak` (18,600 a head, 20 times the next) is left out: it carries crossbows and the melee arena favours
  ranged squads. A squad that beat its whole ladder has only a floor, which the estimate may raise.
- **Estimated**: each member's `combat stats` on SquadArena's tier ladder (30 = 270 points, 50 = 670, 70 = 1,350; log-linear between, along the
  nearest segment beyond) times its race's factor (its first `race` link, none counting as Greenlander: Skeleton 3.24, Soldierbot 2.65, South
  Hive soldier 1.25, Shek 1.19, Hive soldier 1.07, Greenlander 1, Cannibal 0.95, Scorchlander 0.93, Hive prince 0.89, Hive worker 0.82, Fogman
  0.55; other races 1), weighted by how many of it the template makes, times the calibration: the geometric mean of measured over estimated
  across the uncapped measurements that apply (1.32 on the base game). Weapon makers and clothing lists say what a character may wear, not what
  it wears, so SquadArena found they barely improve on stats and race (spread x1.56 against x1.67). A template with no member found gets a
  recruit's 270.
- **Base tier**: the ladder tier nearest the value by ratio.
- **Pricing a new squad**: [point-buy.md](point-buy.md) gives the formula, factor tables and the SquadArena runs behind them.
- **A dependent's value** (`SetSquadValue`) overwrites any type, vanilla ones included; the last mod wins, and overwriting another mod's value is
  logged.

`runner stock` lists all of them beside the measurements ([balance-runner.md](balance-runner.md)); the base game's: [vanilla-squad-stock.md](vanilla-squad-stock.md).

## Tiers and prices

Prices follow the plan's "Prices in cats" (WarOrchestration #42): the vanilla Mercenary patrol costs about 2,000 cats. It rates 21.4 Dust
Bandits on Meitou 0.26.3 (6 heads, 357 a head), so **1 Dust Bandit = 93 cats** (`SquadPrices`).

| Tier | Combat stats | Factor | Maintenance (cats a week) |
| --- | --- | --- | --- |
| `Recruit` | 30 | 1 | 0 |
| `Veteran` | 50 | 2.5 | 150 (1 drink) |
| `Elite` | 70 | 5 | 300 (2 drink) |

- A person's worth is their type's points per head scaled by their tier's factor over the type's base tier's: a Mercenary (357, a recruit by
  the ladder) promoted to veteran is worth 893. Hire price = worth x 0.93 cats.
- Maintenance is reported per node (`StockSummary.MaintenanceCatsPerWeek`) before the faction factor; Logistics Core charges nothing. Drink and
  food upkeep by heads are not charged yet either: goods exist ([economy.md](economy.md)) but people don't eat them before Logistics Core 0.3.

## Roles

Squads are balanced on SquadArena points, not on vanilla templates (`SquadRoles`). Every producing faction (one holding a deposit) gets one
type per town role, every other faction holding a node one per bandit role, id `role:<faction>:<Role>`, source `Role`, points per head =
points / heads. Its template is the faction's strongest vanilla template by points per head (the weakest for workers).

Each role also has the stats (every combat stat, athletics and strength) and kit that make a squad of Greenlanders worth its points on the
SquadArena fit (SquadArena results/lcv-values: per head in a 5-man squad stats 10 177, 20 270, 30 507, 50 1,158, 70 2,233; value grows as
heads^1.30; at stats 10 to 20 light armour x0.85 and no armour with Rusted Junk x0.67 against medium). Roles cheaper than any ladder squad
are the vanilla Dust Bandit fighter (stats 15, junk blades, rags), measured at 121 points a head in its squad of 10.7. The weak caravan's
runners alone have athletics 76 (`RoleSpec.Athletics`), so a full load runs 18 mph; athletics doesn't change arena points.

| Role | Points | Heads | Stats | Kit |
| --- | --- | --- | --- | --- |
| `GuardedCaravan` | 2,000 | 8 | 15 | medium |
| `WeakCaravan` | 800 | 3 | 26 (athletics 76) | light |
| `CityGuard` | 2,000 | 8 | 15 | medium |
| `LeaderRetinue` | 3,000 | 6 | 29 | medium |
| `CityWatch` | 1,500 | 12 | 15 | Dust Bandit |
| `EdgePatrol` | 1,200 | 5 | 17 | medium |
| `CityRaiders` | 1,000 | 6 | 11 | light |
| `Assassins` | 1,000 | 3 | 30 | light |
| `Workers` | 200 | 2 | 15 | Dust Bandit |
| `BanditRaiders` | 1,200 | 8 | 12 | no armour, Rusted Junk |
| `DesperateRaiders` | 800 | 8 | 15 | Dust Bandit |
| `Warlords` | 1,800 | 6 | 21 | medium |

## Garrisons

A producing faction's node is defended by its strategic value (`Defences`), never by its vanilla residents: value = facility slots + 2 per
deposit at the node and its estates. It starts with city guard and city watch squads worth value x 1,000 points (half each, the nearest whole
number of squads, at least one of each), one edge patrol, one workers squad per starting facility and, unless it is an estate, one leader
retinue.

Every other ownable node with a holder starts with its town's resident table (`ResidentHomes.Entries`: the faction's `residents` unless
`residents override`, then the town's; v0 squads per template). Roaming squads are not stocked: their v0 is a pool weight, not a count (800 for
the slavers' caravans). World-state gates are not tested. Each person fights for the type's faction, else the node's holder.

`SetGarrison(nodeId, squadTypeId, squads)` replaces the vanilla count of that type at that node for new worlds (0 removes it; the last mod wins).
Saved games keep their stock.

## Stock

A `StockedPerson` has an id (unique in the world, never reused), node, squad type, faction, tier and state (`Ready` or `KnockedOut` until
`RecoversAtHour`). A dead person leaves the stock; replacing them costs the full price again.

| Command (serial phases) | Effect | Event |
| --- | --- | --- |
| `AddPeople(node, type, count, tier?, faction?)` | new people, at the type's base tier and faction (else the holder's) unless given | `PeopleAdded` (their ids) |
| `KnockOut(person, hours)` | knocked out for at least 1 hour; recovers by itself when the clock reaches the hour | `PersonKnockedOut`, then `PersonRecovered` |
| `Kill(person)` | leaves the stock | `PersonDied` |
| `Move(person, node)` | to another node's stock | `PersonMoved` (for the node left) |
| `SetTier(person, tier)` | drill, a fight survived, a bought tier, maintenance unpaid | `TierChanged` |

Each answers a `StockResult` (`Done`, `UnknownNode`, `UnknownSquadType`, `UnknownPerson`, `NoChange`). Reads: `SquadTypes()`,
`FindSquadType(id)`, `People(node)`, `Person(id)`, `Stock(node)` (ready and knocked out, points, cats, maintenance, counts by type and tier).
A capture leaves the stock where it is: the war layer decides what happens to the old holder's people.

The stock enters the state hash and the save (schema 2 and later: each node's people, the next id). A saved person of a type the world lacks is dropped,
logged; a saved node the world lacks keeps its people verbatim.
