# Economy

Logistics Core's economy (Meitou-Modding-Ecosystem/LogisticsCore#47, part of #43): goods stocked at nodes, deposits that fill them, and
facilities whose workers turn goods into other goods. It is the logistics half of the plan's "goods as the bottleneck" proposal (WarOrchestration
#42): **NPC factions have endless cats**, so what limits them is goods, workers and standing facilities. Raids hit workers and wreck facilities, and
a wrecked facility is rebuilt in place over days. Logistics Core decides nothing: War Orchestration, Dustlife and other dependents pick raids,
targets, rebuilds and trade; Logistics Core keeps the stock, runs production, prices goods and saves it. Moving goods over edges (caravans) and
eating food come with Logistics Core 0.3. All numbers below are drafts for review.

## Goods

Draft 18+: 19 goods (Draft 18 plus drink), ids `vanilla:<name>`, priced per unit in cats (vanilla base values). The price is what the player pays and what
reports add up, never a limit on an NPC.

| Tier | Goods (cats per unit) |
| --- | --- |
| Raw | grain 4, produce 4, meat 6, fibre 5, hemp 6, iron 8, copper 8, stone 3, salvage 20 |
| Processed | food 10, fabric 20, plating (metal plating: iron plates, steel bars, copper plates and alloys) 30, bmat (building materials) 15, electronics 150 |
| Finished | weapons 100, armour 100, medicine 50, drink 25, hashish 60 |

## Deposits

A deposit adds its yield to its node's stock once a day: **40** a day for a food good (grain, produce, meat), **6** for fibre or hemp, **4** for
a mine good (iron, copper, stone, salvage). The food yield is set so the majors' farms feed the people stocked at their nodes (0.1 food a head
a day, about 4,900 people on the base game) while a kitchen, capped at 15 food a day, leaves a quarter of each grain deposit for breweries
([vanilla-economy-trade.md](vanilla-economy-trade.md)). Each major's food deposits then yield its factor times 40
(`VanillaEconomy.FoodFactors`, by FACTION record id), so every major has a like food margin whatever its farm count:

| Holy Nation | Western Hive | Cannibals | Swampers | Shek | United Cities | Slave Traders | Tech Hunters |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 0.28 | 0.27 | 0.1 | 0.5 | 1.2 | 1.5 | 1.8 | 1.8 |

Their other deposits (fibre, hemp, ores, stone, salvage) yield their raw factor times the usual (`VanillaEconomy.RawFactors`, 1 when not
listed), so each major has one good to spare and buys the rest: the Cannibals 0.3 (fabric from fibre stays their export without paying for all
their food), the Swampers 0.75. The trade it gives, from the runner's `--balance` ledger ([balance-runner.md](balance-runner.md)):

| Major | Sells most | Buys most |
| --- | --- | --- |
| Holy Nation | metal plating | fabric, drink, grain, stone, salvage, copper |
| Slave Traders | grain and drink | fabric, metal plating, copper |
| Shek | meat | fabric, building materials, electronics |
| Tech Hunters | lagoon meat and salvage | fabric, building materials, food |
| Western Hive | fabric | produce, metal plating |
| Swampers | fabric | metal plating, grain, building materials |
| Cannibals | fabric | meat |
| United Cities | produce, copper, electronics | salvage, stone, fabric |

A node that is cleared, ruined or under the refused-flip penalty digs nothing that day.

The vanilla table (`VanillaEconomy.DepositsByTown`, from the node network page) gives every placed town of a listed TOWN record its goods, e.g.
Rebirth and Admag iron and stone, World's End salvage and iron, Holy Farm and Slave Farm grain, Shark hemp and grain, Cannibal Village meat and fibre, Flats Lagoon salvage and
meat (the Tech Hunters' only food). 35 records, 57 base-game nodes. Every record, and every faction id of the bans and factors, is from the base
game's own files: a town a mod adds under a vanilla name gets nothing, a mod that edits a vanilla town's record keeps its deposits. Each yield is
the good's `DepositYield` times the holder's factor.
`SetTownDeposit(townRecord, good, perDay?)` sets one at every placed town of a record (no amount: the good's yield times the factor), then
`SetDeposit(nodeId, good, perDay)` at one node; 0 removes it, and the last mod to set a node's good wins.

## Facilities

| Type | Makes | Cap a day | From (per unit made) | Upkeep |
| --- | --- | --- | --- | --- |
| kitchen | food | 15 | 2 grain, or 2.5 produce, or 1 meat (in that order) | none |
| brewery | drink | 8 | 2 grain or 2 produce | none |
| loom | fabric | 10 | 1 fibre or 1 hemp | 2 bmat, 1 electronics |
| refinery | plating | 10 | 1 iron | 2 bmat, 1 electronics |
| mill | bmat | 10 | 1 stone and 0.5 copper | 2 bmat, 1 electronics |
| smithy | weapons | 4 | 0.9 plating and 0.45 fabric | 2 bmat |
| armoury | armour | 4 | 0.9 plating and 0.9 fabric | 2 bmat |
| clinic | medicine | 4 | 1 fabric and 1 fibre or hemp | 2 bmat |
| workshop | electronics | 3 | 1 copper and 1 salvage | 2 bmat, 1 electronics |
| dryshed | hashish | 6 | 2 hemp | 2 bmat |

- **Slots**: a town holds 3, a military base 2 (smithy, armoury, clinic only), a village, outpost, slave camp or prison 1; ruins, nests and points
  of interest none (`FacilitySlots`), unless the slot table or a dependent sets the node's count (below). A military base holds arms work only
  whatever its count. A wrecked facility keeps its slot.
- **Chain rule**: a node never holds a facility beside one that feeds it or eats its output (no refinery with a smithy), so goods have to travel.
- **Bans**: a faction neither builds nor runs a facility whose output it bans. Vanilla: the Holy Nation, Shek Kingdom, United Cities and Slave
  Traders ban hashish (their trade cultures). `BanGood(faction, good)` adds one.
- **Production**, once a day per working facility in id order: up to its cap times the share of its workers ready (half that when neglected), as
  far as the node's own stock feeds every input. Inputs are taken, the output is stocked, and `FacilityInfo.MadeToday` says how much.
- **Upkeep**, every 7th day: each facility that pays upkeep and is not wrecked takes 2 bmat from its node, and 1 electronics too when it makes a
  processed good (loom, refinery, mill, workshop), all or nothing. Unpaid, it is neglected (half output) until the next upkeep is paid
  (`UpkeepMissed`, one per good short). Kitchens and breweries pay none, so food never waits on stone or electronics.

## Workers

Each facility has 2 workers: the town's own people looping a work animation (no items or skills), not stocked fighters. Output scales with the
share ready.

- `HitWorkers(facility, knockOut, hours, kill)`: ready workers are knocked out for `hours` or killed (`WorkersHit`).
- A knocked-out worker is back when the hours pass; a killed one is replaced from the town at the first daily step 48 hours on that the node
  has 5 food to pay for them (`WorkerBack`, `Replaced` true).

## Building, wrecks and conversions

| Command | Takes from the node | Time | Event |
| --- | --- | --- | --- |
| `QueueFacility(node, type)` | 20 bmat, 10 plating (+ 3 electronics) | 7 to 14 days x faction factor | `FacilityStarted` (`From` null), then `FacilityReady` |
| `RebuildFacility(id)` (a wrecked one, in place) | 30 food, or raw food at a kitchen's rate (2 grain a food) when the food runs out | 3 to 7 days x faction factor | `FacilityStarted` (`From` its type), then `FacilityReady` |
| `ConvertFacility(id, type)` (a working one) | 10 bmat, 5 plating (+ 3 electronics) | 4 to 7 days x faction factor | `FacilityStarted` (`From` the old type), then `FacilityReady` |
| `WreckFacility(id)` | | at once; work in progress is lost | `FacilityWrecked` |
| `RemoveFacility(id)` | | at once; the slot is free | `FacilityRemoved` |

The 3 electronics are taken only when the new type makes a processed good (kitchen, loom, refinery, mill, workshop), so electronics are worth
trading for. The day count is drawn from the facility id and the hour (the same every run). Queueing and converting check the slot, the military rule, the
chain rule and bans; a job opens with every worker back. Nothing is paid unless all the goods are there (`NotEnoughGoods`).

## Faction factor

`FactionFactor(faction)` = the ownable, standing nodes it holds now over those it held at the start, kept within **0.5 to 1.5**. Building time is
multiplied by it: a faction that has grown rebuilds slower and one that has shrunk faster. This is the "arbitrary tilt" of the proposal: it pulls
the map back toward its start without stopping anyone. 1 for a faction that held nothing at the start.

## Slots by town

The vanilla slot table (`VanillaEconomy.SlotsByTown`, by TOWN record id) evens out the eight majors at 20 slots each, for balance over the game's
town sizes. `SetTownSlots(townRecord, slots)` replaces the count of every placed town of a record, then `SetSlots(nodeId, slots)` one node's; the
last mod to set it wins.

| Faction | Slots | Towns |
| --- | --- | --- |
| The Holy Nation | 20 | Stack 3, Rebirth 2, Bad Teeth, Blister Hill, Okran's Shield, Okran's Fist 1, 6 Holy Farms and 5 Holy Mines 1, 2 Holy Military Bases and Narko's Trap 0 |
| United Cities | 20 | 9 towns 2, Farming Village and Tengu's Vault 1 |
| Slave Traders | 20 | Eyesocket, Port North, Port South, Slave Markets 3, 2 Slave Farms and 2 Stone Camps 2 |
| Shek Kingdom | 20 | Admag, Squin, Last Stand 3, The Great Fortress 2; restored Shek Ruins, Old Frontlines, Empty Ruins 3 |
| Tech Hunters | 20 | Mourn, Black Scratch, World's End, Flats Lagoon 3, 4 Waystations 2 |
| Western Hive | 20 | Western Hive and the 2 Distant Hive Villages 4, 8 Hive Villages 1 |
| Swampers | 20 | Shark, Mud Town 4, 2 Swamp Villages and Grayflayer Village 3; restored Swamped Lab 3 |
| Cannibals | 20 | Cannibal Capital 3, 5 Cannibal Villages 3, First Village 2 |

Restored nodes (`VanillaEconomy.Restored`) are ruins the node network page lists as new-node candidates, held by their faction from the start
(of several towns placed from the record, the one nearest the faction's towns): Shek Ruins (grain, fibre), Old Frontlines (iron, and meat from its hunters) and Empty Ruins (none)
for the Shek, Swamped Lab (stone) for the Swampers.

## Estates

An estate is a farm or mine that works for a town: its deposits dig into the town's stock and its facilities draw from and fill that stock, so
`Goods`, `AddGoods` and `TakeGoods` at an estate act on its parent's. It changes hands with its parent (a capture of the parent takes the
estates that shared its holder) and digs nothing while it is cleared or ruined, or it or its parent is under the refused-flip penalty. An estate
taken on its own keeps a stock of its own until its parent's holder takes it back; the save writes each stock once, under the node that keeps it.
`Economy.CutOff(nodeId, true)` does the same while an enemy holds the road between an estate and its parent (it keeps what it digs and makes;
caravans can still carry it out), and `CutOff(nodeId, false)` moves that stock into the parent's again. It is not saved: whoever holds the road
sets it each day.

The vanilla estates (`VanillaEconomy.EstateTowns`, by TOWN record id) are every Holy Farm, Holy Mines and the Farming Village, each under the
nearest town or base of its holder that is no estate and no ruin (a restored ruin counts); the Slave Traders' farms and stone camps are towns of
their own. `SetEstate(nodeId, parentNodeId)` makes a node an estate (null: none), after the vanilla ones; the last mod to set a node wins, and a
parent that is an estate itself is logged and ignored. `EstateParent(nodeId)` reads it.

## Seeding

What a new world starts with (`EconomySetup.Build`): the catalog with the dependents' changes (below); the deposit table, then the dependents'
deposits by town record, then by node; the vanilla bans, then theirs; the slot table, then the dependents' counts by town record, then by node;
facilities
from the default policy, then each node a dependent lists (`SetFacilities`, the last mod wins; a type past the slots, against the chain rule or
unknown is logged and left out). Stocks start empty.

The default policy stands in for the town buildings placed by hand later: each held node with slots, in id order, takes the facilities its own
deposits call for as slots and the chain rule allow: in catalog order, each type that is not arms work whose seeding goods (`SeedOn`, else its
first input's options) include one of the node's deposits, unless the holder bans its output. For Draft 18: refinery for iron, mill for stone,
kitchen for grain, produce or meat, brewery for grain or produce, loom for fibre or hemp, workshop for copper or salvage (its `SeedOn`), dryshed
for hemp. Then each faction holding a deposit gets one of each arms work type it lacks (smithy, armoury, clinic), at its first node with room
(military bases first, then towns). Factions without deposits (bandits, minor
towns) start with no facilities. On the base game that is the 8 majors ([vanilla-economy.md](vanilla-economy.md)).

## Changing the catalog

Dependents add goods and facility types and change vanilla ones in `Initialize`, through their handle. A mod such as UWE can retune the base
resources this way without replacing Logistics Core's tables.

| Call | Does |
| --- | --- |
| `DefineGood(GoodType)` | a new good `<modId>:<name>`: tier, cats, `DepositYield` (raw goods), `FoodDeposit` (takes the food factor) |
| `ChangeGood(goodId, GoodChange)` | any good: each field set replaces the good's (a new yield changes every deposit that takes the default) |
| `DefineFacilityType(FacilityType)` | a new type `<modId>:<name>`: output, cap, recipe, arms work, upkeep flag, and optionally `SeedOn`, `Upkeep`, `Build`, `Convert` |
| `ChangeFacilityType(typeId, FacilityChange)` | any type: each field set replaces the type's (`Inputs` replaces the whole recipe) |
| `AddRecipeInput(typeId, RecipeInput)` | one more input the type needs per unit made |
| `AddRecipeOption(typeId, input, RecipeOption)` | one more way to feed an input, tried after the others (e.g. fish for the kitchen) |
| `RemoveRecipeOption(typeId, good)` | the good feeds no input of the type; an input left empty goes |
| `RemoveFacilityType(typeId)` | no node starts with, builds or converts to it |
| `SetTownDeposit`, `SetTownSlots`, `SetDeposit`, `SetSlots`, `SetFacilities`, `SetEstate`, `BanGood` | where goods come from and what stands where (above) |
| `MapItem(itemId, good, perItem)` | what an item sold to a shopkeeper counts as (below) |

- New goods and types apply first, then every change in registration order, so a mod can change what a mod loaded after it defines; the last mod
  to set a field wins. A change to a good or type the world lacks is logged and skipped, and so is a type left naming a good no mod defines.
- A type's own `Upkeep`, `Build` and `Convert` replace the shared rules (2 bmat a week, plus 1 electronics for a processed-good maker; 20 bmat and
  10 plating to build, 10 and 5 to convert, plus 3 electronics for one). `BuildCost.Others` takes any goods, a dependent's own included.
- The default seeding places a new type after the vanilla ones, on its `SeedOn` deposits (else its first input's); an arms work type instead goes
  to every producing faction, like the smithy.
- A wrong id prefix, a duplicate id, an empty name, a negative price or yield, or a cap or recipe amount of 0 or less throws.

## Items

What a shopkeeper's purchase from a player adds to the town's stock (LogisticsCore #60; `GoodForItem(itemId)`, built from the loaded game). A
sale in the trade window to a trader standing in a town (the game's own town lookup) by any played clan (the host's or a joined player's) adds
it; a buy-back of that sale takes it out again, never below none. What a player buys from a trader comes from the trader's shop and leaves the
stock alone.

| Item | Counts as |
| --- | --- |
| every WEAPON, every ARMOUR | 1 weapons, 1 armour |
| every LIMB_REPLACEMENT | 1 electronics |
| every food or raw food ITEM (`item function` 3 or 15) | its nutrition (`charges`) over 40 in food; a day's food is rounded up |
| the trade goods of `VanillaEconomy.ItemsByRecord`, by ITEM record id | 1 of their good, e.g. Iron Plates, Steel bars, Copper Alloy Plates and Armour Plating 1 plating |
| anything else | nothing |

Items from mods count by the same kinds. `MapItem(itemId, good, perItem)` maps any item (0 makes it count as nothing); the last mod wins.

## Reads, commands and registration

| Read (`ILogisticsApi`) | Answer |
| --- | --- |
| `GoodTypes()`, `FacilityTypes()` | the catalog, sorted by id |
| `Goods(node)`, `Deposits(node)`, `Facilities(node)`, `Facility(id)`, `FacilitySlots(node)` | one node's economy |
| `FactionFactor(faction)` | the faction factor now |
| `GoodForItem(itemId)` | what an item sold to a shopkeeper counts as (Items) |
| `EstateParent(node)` | the town an estate works for (Estates) |
| `CaravansPerDay` | caravans a node sends a day at most (Settings) |

The registrations (`SetDeposit`, `SetTownDeposit`, `SetFacilities`, `SetSlots`, `SetTownSlots`, `SetEstate`, `BanGood`, `MapItem` and the catalog calls
above) are for `Initialize` only. `AddGoods`, `TakeGoods` and `MoveGoods` (all or nothing; moves are
instant until caravans exist) and the facility commands are for serial phases. They answer an `EconomyResult`.

## Settings

Logistics Core's row on the Settings screen's Mods page (`LogisticsSettings`):

| Setting | Range | Default | Meaning |
| --- | --- | --- | --- |
| Caravans per node a day | 1 to 10 | 2 | caravans each town sends a day; each carries up to 100 units of mixed goods to up to 4 towns within 2 road days of each other, and a war band leaving a town takes one. Dependents that move goods read it as `CaravansPerDay`. |

## Clock, hash and save

Each clock move opens jobs that are done and brings knocked-out workers back; each new day (game hour / 24) runs deposits, worker replacements,
production and, every 7th day, upkeep. A jump of more than 7 days (a new world's first step, a game saved without this mod) runs no days.
Stocks, facilities, workers and the last day enter the state hash and the save (schema 3, [logistics-core.md](logistics-core.md#save)).

`runner economy` seeds the real map and runs it ([balance-runner.md](balance-runner.md)); the base game's: [vanilla-economy.md](vanilla-economy.md).
