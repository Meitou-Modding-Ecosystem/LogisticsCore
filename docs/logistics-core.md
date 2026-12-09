# Logistics Core (the mod)

The `logistics.core` mod (folder `LogisticsCore/`, Meitou-Modding-Ecosystem/LogisticsCore#32): the node network that War Orchestration and its
implementations build on. Neutral machinery: nodes, their allowed owners, captures, the refused-flip penalty, squad stock
([squad-stock.md](squad-stock.md)), the economy of goods, deposits and facilities ([economy.md](economy.md)), events and the save. Transports come
with LogisticsCore #33.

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
// meitou.json: "dependencies": { "logistics.core": ">=0.3.0 <0.4.0" }; reference LogisticsCore.Contracts with Private="false".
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
  running world and are empty before one exists.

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
`PersonRecovered`, `PersonDied`, `PersonMoved`, `TierChanged`, and the economy's `FacilityStarted`, `FacilityReady`, `FacilityWrecked`,
`FacilityRemoved`, `WorkersHit`, `WorkerBack`, `UpkeepMissed` (each with the game hour and node id). Queued when they happen and delivered
in Logistics Core's serial step, in queue order, to every handler in (`order`, handler id) order. Handlers may only queue commands. One that throws
is logged and dropped for that world.

## Tick

One system, `logistics.core/network`, after the population (`SystemAnchor.AfterPart(StandardParts.Population)`). `IWorldReady` sets its clock to
the world's game hour; each slow-world step moves the clock to the whole game hour (ending penalties, recovering knocked-out people, running the
economy's hours and days) and delivers the queued events. Its state (clock, every node's owner, state and penalty, the squad stock, the economy,
the queued events) enters `World.StateHash` (`IStateHashed`). The clock it steps to is the world's hour plus `Ahead`, the hours the debug
tools ran the economy ahead.

## Debug tools

For play-testing. Insert (or Ctrl+`) opens the dev console; F10 opens the debug menu. Both read a copy of the network that the system makes
each new game hour and after each debug command, so they are cheap and safe while the game runs.

| Console | F10 row | Does |
| --- | --- | --- |
| `lc nodes [faction]` | | every node (or one faction's): holder, state, food, weapons and armour in stock, facilities working, people ready |
| `lc node [name]` | Logistics: node status | one node: holder and factor, slots, stock and its worth, deposits, each facility, people. No name: the node nearest the camera |
| `lc faction <name>` | | a faction's nodes, the summed stock of the nodes that keep their own, facilities, people |
| `lc goods` | | every good, its tier and price |
| `lc day [days]` | Logistics: advance days | runs 1 to 30 whole days of the economy at once, also while paused |
| `lc buy <good> <units> [node]` | Logistics: buy | the first selected character buys whole items out of the node's stock |
| `lc sell <good> <units> [node]` | Logistics: sell | the first selected character sells carried items (grids only, never worn) into the node's stock |

- Names: a node or good by id or name, or a unique part of it (`lc node squin`, `lc buy weap 2`); a faction by id or the start of its name.
- `lc day` keeps the economy that many days ahead of the world's clock (saved as `ahead`); the economy then goes on hour by hour from there.
- The quartermaster pays and charges the good's catalogue price (`lc goods`) in the player's cats. A buy rounds to whole items and refuses when
  the node holds too little or the cats are short; what does not fit the inventory drops at the character's feet. A sale takes items that
  count as the good (`GoodForItem`). Items handed out: Bread (1.5 food each), Katana (weapons), Mercenary Leather Armour (armour), and the
  first item the game has for each other good (Iron Plates, Leather, Raw Iron, ...). Meat has none: raw meat items count as food.
- Results show as game messages ("Logistics: Bought 10 x Iron Plates (10 plating) from Admag for 300 cats.").

Sample (base game, a new world, after `lc day 3`; the faction reply shortened):

```text
> lc node admag
Day 13, hour 0 (economy 3 days ahead of the world).
Admag (town:43-rebirth-INGAME): Ownable, Standing, held by Shek Kingdom (factor 1.00). Slots 2/3.
Stock: plating 12, stone 12 (worth 396 cats).
Deposits: iron 4/day, stone 4/day.
Facilities:
  #70 refinery: Working, workers 2/2, made 4 today
  #71 mill: Working, workers 2/2, made 0 today
People: 55 ready, 0 knocked out, 11,600 points.
> lc faction shek
Shek Kingdom: 7 nodes, factor 1.00.
Stock: food 135, meat 99, drink 48, plating 24, fabric 18, stone 12, grain 12 (worth 4,308 cats).
```

The mill makes nothing there: it needs copper, and the mod has no caravans yet (trade, raids, minors and signature goods run only in the
[balance runner](balance-runner.md)).

## Save

An `IModSaveData` sidecar, JSON: `schema` (3), `hour`, `ahead` (debug tools; 0 when absent), `nextPerson`, `nextFacility`, `lastDay`, `nodes` (`id`, `owner`, `state`,
`penaltyUntil`, `people`: `id`, `type`, `faction`, `tier`, `recoversAt`; `goods`: good id to amount; `facilities`: `id`, `type`, `state`,
`readyAt`, `convertingTo`, `neglected`, `madeToday`, `workers`: `outUntil`, `dead`) and the queued `events`. Deposits are not saved: they come
from the seeding each load.

- A saved node the world lacks (its mod is gone) is kept verbatim, people and facilities included, and written with the next save.
- A schema 1 save (before squad stock) keeps the stock as seeded; a schema 1 or 2 save (before the economy) keeps the economy as seeded. A saved
  person of a squad type, a good, or a facility of a type the world lacks is dropped, logged.
- A saved owner that is no longer allowed (the dependent that allowed it is gone) reverts to the node's seeded owner, logged.
- A schema newer than this build reads leaves the network as seeded, logged.

Balance and determinism runs without the game: [balance-runner.md](balance-runner.md).
