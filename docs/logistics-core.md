# Logistics Core (the mod)

The `logistics.core` mod (folder `LogisticsCore/`, Meitou-Modding-Ecosystem/LogisticsCore#32): the node network that War Orchestration and its
implementations build on. Neutral machinery: nodes, their allowed owners, captures, the refused-flip penalty, squad stock
([squad-stock.md](squad-stock.md)), the economy of goods, deposits and facilities ([economy.md](economy.md)), the trade and war simulation on top
of them (Simulation below), events and the save.

## Assemblies

| Assembly | What | Exported |
| --- | --- | --- |
| `LogisticsCore.Contracts.dll` | `ILogisticsApi`, `ILogisticsMod`, `NodeInfo`, `NodeKind`, `NodeState`, `CaptureResult`, the squad records (`SquadType`, `StockedPerson`, `StockSummary`, `Tier`, `SquadPrices`, ...), the economy records (`GoodType`, `FacilityType`, `FacilityInfo`, `Deposit`, `EconomyResult`, ...), the events. No engine types | yes (the versioned contract) |
| `LogisticsCore.dll` | the entry `Logistics.Core.LogisticsCoreEntry`, the network, the squad stock, the economy and its vanilla table, the tick system, the save | yes (the entry) |
| `LogisticsSeed.dll` | vanilla node seeding ([vanilla-nodes.md](vanilla-nodes.md)), vanilla squad types and garrisons ([squad-stock.md](squad-stock.md)) | no (private) |

A breaking change to `LogisticsCore.Contracts` is a major version bump (a minor one while the version is 0.x).

## Using Logistics Core

Each merge into `beta` that changes the mod publishes prerelease `logistics-core-<version>-beta.<commit>` and rolling `logistics-core-beta`
(`.github/workflows/logistics-core-beta.yml`); the zip holds the three assemblies above. A dependent locks one in its `meitou.lock.json`
([framework lock](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/framework-lock.md)), which references the exported ones.

```csharp
// meitou.json: "dependencies": { "logistics.core": ">=0.7.0 <0.8.0" }; reference LogisticsCore.Contracts with Private="false".
public void Initialize(ModContext c)
{
    var logistics = c.Dependency<ILogisticsApi>("logistics.core")!.For(c.Id);
    logistics.AllowOwner("town:9-rebirth-INGAME", "my-faction-id");
    logistics.Subscribe($"{c.Id}:captures", order: 0, e => { if (e is OwnerChanged o) Queue(o); });
    logistics.SetSquadValue("vanilla:1406-gamedata.base", 650);           // Holy Army Patrol, per head
    logistics.DefineSquadType($"{c.Id}:levy", "Levy", null, "my-faction-id", heads: 6, pointsPerHead: 200, Tier.Recruit);
    logistics.SetDeposit("town:9-rebirth-INGAME", "vanilla:copper", 4);
    logistics.ChangeGood("vanilla:iron", new GoodChange(Cats: 12, DepositYield: 6));   // docs/economy.md "Changing the catalog"
    logistics.SetTownDeposit("18921-Newwworld.mod", "vanilla:copper");               // every Rebirth placed from that TOWN record
}
```

- `For(modId)` gives the dependent's handle. Ids it registers are `<modId>:<name>`; a wrong prefix or a duplicate throws.
- `AllowOwner`, `DisallowOwner`, `Subscribe`, `DefineSquadType`, `SetSquadValue`, `SetGarrison` and the economy registrations (`SetDeposit`,
  `SetTownDeposit`, `SetFacilities`, `SetSlots`, `SetTownSlots`, `SetEstate`, `BanGood`, `MapItem`, `DefineGood`, `ChangeGood`, `DefineFacilityType`,
  `ChangeFacilityType`, `AddRecipeInput`, `AddRecipeOption`, `RemoveRecipeOption`, `RemoveFacilityType`) are for `Initialize` only: the first world built closes registration and they throw after. A dependent whose `Initialize` fails loses them all (`IModDependents.DependentFailed`).
- `RequestCapture`, the squad commands (`AddPeople`, `KnockOut`, `Kill`, `Move`, `SetTier`) and the economy commands (`AddGoods`, `TakeGoods`,
  `MoveGoods`, `QueueFacility`, `RebuildFacility`, `ConvertFacility`, `WreckFacility`, `RemoveFacility`, `HitWorkers`) are for a serial phase of
  a running world; they throw when no world runs. `Nodes()`, `Node(id)`, `IsPenalized(id)`, the squad reads and the economy reads read the
  running world and are empty before one exists, as are `Caravans()` and `Parties()` (Simulation).

## Nodes and owners

- Every placed town with an instance id is a node `town:<InstanceId>` ([vanilla-nodes.md](vanilla-nodes.md)). Towns are `Ownable`; nests, nest
  markers, points of interest and Null towns are `Destroyable`. State: `Standing`, `Cleared` or `Ruined`.
- Allowed owners: the town's own versions' factions, plus its current holder, then each dependent's `AllowOwner` (union, idempotent) and
  `DisallowOwner` (logged; never removes the current holder) in registration order. A change for a node the world lacks is logged and ignored.
- Invariant: a node's owner is always one of its allowed owners (or none).

## Captures

`RequestCapture(nodeId, faction)` answers:

| Answer | When | Effect |
| --- | --- | --- |
| `Captured` | the faction is allowed | owner changes, a cleared node stands again; `OwnerChanged` |
| `AlreadyOwner` | the faction holds it | nothing |
| `NotAllowed` | the faction is not an allowed owner | owner kept; `CaptureRefused`; the refused-flip penalty starts (`PenaltyStarted`) |
| `NotOwnable` | a destroyable or ruined node | `CaptureRefused`, no penalty |
| `UnknownNode` | no such node | nothing |

### Refused-flip penalty

A town that should flip but can't (its capture is refused as `NotAllowed`) is still penalized, for **24 game hours**:

- it spawns no new squads except its leader and the leader's bodyguards;
- any passive resource generation it has that needs no worker squad is disabled.

A refusal during the penalty restarts the 24 hours. `IsPenalized(nodeId)` and `NodeInfo.PenaltyUntilHour` (whole game hours, as
`World.GameHours`) tell spawners and producers (War Orchestration and its implementations) to hold back; Logistics Core's own deposits dig
nothing while it lasts. `PenaltyEnded` is raised when it runs out.

## Events

`OwnerChanged`, `CaptureRefused`, `PenaltyStarted`, `PenaltyEnded`, the squad stock's `PeopleAdded`, `PersonKnockedOut`,
`PersonRecovered`, `PersonDied`, `PersonMoved`, `TierChanged`, the economy's `FacilityStarted`, `FacilityReady`, `FacilityWrecked`,
`FacilityRemoved`, `WorkersHit`, `WorkerBack`, `UpkeepMissed`, and the simulation's `PartySent`, `CaravanTaken` (each with the game hour and
node id), and `TownHungerChanged` (below). Queued when they happen and delivered
in Logistics Core's serial step, in queue order, to every handler in (`order`, handler id) order. Handlers may only queue commands. One that throws
is logged and dropped for that world.

## Tick

One system, `logistics.core/network`, after the population (`SystemAnchor.AfterPart(StandardParts.Population)`). `IWorldReady` sets its clock to
the world's game hour; each slow-world step moves the clock to the whole game hour (ending penalties, recovering knocked-out people, running the
economy's hours and days), runs a step of the trade policy (Simulation) and delivers the queued events. Its state (clock, every node's owner,
state and penalty, the squad stock, the economy, the policy, the queued events) enters `World.StateHash` (`IStateHashed`). The clock it steps to is the world's hour plus `Ahead`, the hours the debug
tools ran the economy ahead.

## Debug tools

The `lc` console command and the F10 Logistics rows, for play-testing: [testing.md](testing.md).

## Simulation

With the setting **Simulate trade and war** on (default; read at load), the system runs the trade policy that the
[balance runner](balance-runner.md) measures (`Logistics.Core.Policy`) on the world's network:

- After each economy day it runs the policy's day in four steps, one per slow-world step, so no tick carries a whole day: the day's start
  (arrivals, building, eating, levies and defence squads, minors), signature goods, drill, raids and the forecast, then shipping. The debug tools'
  `lc day` runs whole days at once. A gap of more than 7 days (a long sleep) skips to the newest day, as the economy does.
- A world that starts without a saved policy (a new game, or the mod added mid-game) gets the starting stores first: food for the store days at
  every stock node, building goods for the facilities the majors lack, and each minor's food at its capital.
- Hostility comes from the world's live faction relations (at or below -30 either way), so a war the player starts or ends changes who trades
  and who raids; a faction the relations don't know is hostile to nobody.
- **Off-screen raids** (default on; read at load) adds war bands, minor raiders, patrols, contracts and criminality; off, caravans only meet
  nobody on the road.
- What the player sells to a town's trader in the trade window goes into that town's stock (the item's good, docs/economy.md "Items"); a buy-back
  takes it out again. The player's own raids and kills reach the policy only as losses (people killed, facilities wrecked); contracts are the
  debug tools' `lc contract`.

Dependents read the policy's caravans and parties on the road (`Caravans()`, `Parties()`: trip or id, faction, stops or target, guard or points,
goods, today's road, `Along` that road at the end of today's walk, the end it walks `Toward`, and `FieldedBy`) and hear `PartySent` and `CaravanTaken` (`By` a faction,
`player` or `crime`).

### Starving

A town and its faction starve separately (`Policy.Hunger`): a town is starving when its people ate under half their food over the last 7 days,
a faction when its people, all its towns together, did. A faction can eat well while one town starves, and the other way round.

- `TownHunger(nodeId)`: the share eaten, `Starving`, and `CouldFlip`: starving and still recovering from a raid it lost within 3 days (a day under a siege it couldn't break counts as one). Towns
  flip only by the player's attack or an assassination squad, so `CouldFlip` is what news and rumours can tell the player.
- `FactionHunger(faction)`: the share eaten, `Starving`, and its `StarvingTowns`.
- `TownHungerChanged` (`Starving`, `CouldFlip`) is queued at the end of a policy day for each town whose state changed.

The record covers the last 7 days and is saved with the policy. Raiders value a town by the goods in its stock, so a starving town is a
poorer target. A faction answers a starving town:

- **Food first**: a starving town's food is shipped before any other want of any town, from its own faction first, then by trade.
- **Guard**: a town that could flip borrows one squad of defenders (city guard before city watch) from the nearest town of its faction that
  isn't starving or could flip itself and keeps another squad of that role. They move at once and go home once the town no longer starves.
  Paid defence squads stay where they were raised.

### Fielded on the road

A dependent that puts a caravan or party in the world as real people (War Orchestration, near the player) calls `Field(unit, id)` first:

- One dependent fields it at a time (`FieldedElsewhere` for the next); `Field(unit, id, false)` hands it back. The flag is saved with the policy.
- While fielded it keeps its walk and its goods' delivery days, but the policy never fights it on the road, stops it at a raided town, hands
  it to crime or intercepts its goods. A fielded party that reaches its target waits there for `SettleRaid(id, won)`: the policy judges its
  arrival then, every roll coming out as `won` (stores, wrecks, defenders and levies as for its own), and the party leaves the road. Handed
  back, it is judged the next day.
- The dependent reports its fights: `SettleCaravan(trip, guardShare, goodsLeft, takenBy)` scales the guard points and cuts each good to what
  is left (never up); a share of 0 takes the caravan (`CaravanTaken`, `By` = `takenBy` or `player`). `SettleParty(id, share)` scales the
  points; 0 beats it (off the road, a war band's levies lost).
- `Attacks(partyId, trip)` says whether a party would attack a caravan it met, as the policy's own road fights decide, so a dependent can put a
  fight on the road in front of the player.

## Save

An `IModSaveData` sidecar, JSON: `schema` (3), `hour`, `ahead` (debug tools; 0 when absent), `policy` (Simulation: below), `nextPerson`, `nextFacility`, `lastDay`, `nodes` (`id`, `owner`, `state`,
`penaltyUntil`, `people`: `id`, `type`, `faction`, `tier`, `recoversAt`; `goods`: good id to amount; `cutOff`: an estate cut off from its parent, false when absent; `facilities`: `id`, `type`, `state`,
`readyAt`, `convertingTo`, `neglected`, `madeToday`, `workers`: `outUntil`, `dead`) and the queued `events`. Deposits are not saved: they come
from the seeding each load.

- `policy`: `firstDay` (the economy day the policy started after), `done` (policy days run), `step` (the next step of the day in progress, -1
  between days) and `state`, the policy's fields by part (`TradeRun`, `RaidRun`, `Roads`, ...), shared objects written once with `$id` and
  referred to with `$ref`. Hash collections are written in their own order and rebuilt in it, so a loaded game runs on exactly as the saved one
  would have. The roads and faction lists are measured again at load. Absent (a save from before, or with the setting off): the policy starts
  fresh with the starting stores.
- A saved node the world lacks (its mod is gone) is kept verbatim, people and facilities included, and written with the next save.
- A node the save lacks (its mod is new) starts with its seeded garrison and facilities, their ids after the saved ones.
- A schema 1 save (before squad stock) keeps the stock as seeded; a schema 1 or 2 save (before the economy) keeps the economy as seeded. A saved
  person of a squad type, a good, or a facility of a type the world lacks is dropped, logged.
- A saved owner that is no longer allowed (the dependent that allowed it is gone) reverts to the node's seeded owner, logged.
- A schema newer than this build reads leaves the network as seeded, logged.

Balance and determinism runs without the game: [balance-runner.md](balance-runner.md).
