# Balance runner

`LogisticsRunner/` runs a Logistics Core network hour by hour without the game and prints each day's numbers and the final state hash. It is the
harness for Meitou-Modding-Ecosystem/RivalryCore#59's balance checks.

```powershell
dotnet run --project LogisticsRunner -- --days 30 --seed 1 --save-at 200
```

| Option | Default | Meaning |
| --- | --- | --- |
| `--days` | 30 | game days to run |
| `--towns`, `--nests` | 40, 8 | size of the synthetic map |
| `--seed` | 1 | seed of the map and the policy's rolls |
| `--save-at` | none | hour (from the start) at which the network is saved and loaded into a fresh one; the run is compared with one without, and exits 1 when the hashes differ |

Each day prints towns held per faction, nodes under the refused-flip penalty, and the day's events by kind.

## Map and policy

- The map is synthetic (`SyntheticMap`): towns spread over five factions, each allowing its holder and one or two rivals, plus destroyable nests.
  The same seed gives the same map and has no economy; `runner economy` runs the real map's.
- An `IPolicy` drives the network each hour in place of War Orchestration's rules. The default, `RandomCaptures`, has a random faction try to
  take a random town one hour in six.
- Runs start at game hour 37 (day 1, 13:00, as a new game). Rolls come from the engine's `Rng`, so a run is the same on every machine.

## Squad stock on the real map

```powershell
dotnet run --project LogisticsRunner -- stock --out stock.md
```

Seeds the real map from the game install (`KENSHI_PATH` or `meitou.local.json`) and writes a Markdown report: the squad types by source, the
16 measured patrols beside the stats estimate and its calibration, and each faction's starting stock (nodes, people, points, cats, weekly
maintenance, largest squad types) ([squad-stock.md](squad-stock.md)). The base game by default; `--mods` uses the install's mod list. Without
`--out` it prints to the console. The base game's report: [vanilla-squad-stock.md](vanilla-squad-stock.md).

## Economy on the real map

```powershell
dotnet run --project LogisticsRunner -- economy --days 30 --out economy.md
```

Seeds the real map's economy ([economy.md](economy.md)), runs it `--days` days (default 30) with no goods moved between nodes and no raids, and
writes a Markdown report: which deposit-table names matched towns, each faction's nodes, slots, deposits and facilities, then what each faction
made a day, its stock's worth in cats and its facilities that made nothing. `--mods` and `--out` as for `stock`. The base game's report:
[vanilla-economy.md](vanilla-economy.md).

## Economy with trade, building and squads

```powershell
dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out trade.md
```

Runs the real map's economy under `TradeRun`, a stand-in for War Orchestration and Dustlife, with a snapshot at half time and at the end. These are
the runner's assumptions, not Logistics Core's rules.

- **People:** every major feeds 600 people (0.1 food a head a day), split across its nodes by their resident tables, so mods that change town
  sizes don't change the balance; levies eat one each, and a resident who dies takes their share. An estate's people eat at its parent, and
  its facilities' wants and planned builds are its parent's: caravans and barter run between the nodes that keep a stock ([economy.md](economy.md),
  "Estates"), and a won raid on an estate takes no spoils.
- **Wants, by tier:** 1 food for 3 days; 2 building materials for upkeep; 3 kitchen inputs, rebuild food and a planned kitchen's goods; 4 the
  other facilities' inputs for 3 days, by facility rank (kitchen, mill, refinery, loom, smithy, armoury, brewery, clinic, workshop, dryshed), none
  for a facility whose other input can't be had; 4.9 the muster's reserve of building goods for the faction's next builds (kept from other
  factions only); 4.95 the goods for the building the faction is gathering for, a unit over its cost; 6 a muster's squad food, weapons and armour; 7 its drink; 8 food for the rest of the week.
  Tiers 6 to 8 travel at most 6 road days.
- **Trade:** each day a faction first moves its own spare goods to its nodes' wants below tier 5, so it serves its own towns before it sells;
  then every tier is filled across all nodes before the next, first from the node's own faction (free), then by barter from other
  factions: friendly, hostile ones through neutral carriers who keep 30% (the Holy Nation against the United Cities and the Shek), and the
  Cannibals with everyone through Deadcat smugglers who keep 40%, routed through the nearest Deadcat town. A node sells what it holds above its
  wants below tier 5, never a good its nodes together lack (food: lack for the week); it never pays with one either.
- **Prices:** a node prices a good at its catalogue price times its need, wanted over held, between a quarter (piled up) and 4 times (none
  left); a good it doesn't use is worth half (resale). The buyer pays at the seller's price in the goods its faction can spare that the seller
  values most against what the buyer gives up, and only when it gains by its own prices. A signature good is priced at what it would deliver
  at that node now (`SetWorth`).
- **Caravans:** each node sends at most `--caravans` caravans a day (default 2, Logistics Core's setting), each carrying up to 100 units to up
  to 4 towns within 2 road days of each other (a day later per stop); a war band leaving its muster takes one. A caravan lost on the road or
  ambushed loses everything it carries.
- **Building:** a faction short of food adds a kitchen when its farms could keep one at least half busy (new, or converted from an idle
  facility); else it builds a facility to eat the raw good its deposits make most of past what its facilities can take (4 a day or more); else the best chain end it lacks that trade can feed (smithy, armoury, brewery, clinic),
  buying the middle goods. It skips a facility (never a kitchen) whose output a trade partner with it to spare sells for under half its
  catalogue price, and buys that good instead. It rebuilds wrecks (30 food each, kitchens first).
- **Review:** a node whose facility made under half of what it could on 8 of the days since nothing was built or changed there, for 15 days,
  changes one: when another node offers the missing input (the node couldn't pay), it builds or converts to the facility that turns its spare
  stock into the dearest good; when nobody offers it, it makes it; failing both, its most starved facility becomes one that eats its spare stock.
- **Squads:** every 3 days a producing faction raises a basic squad of 5 recruits for 25 food. Levies take a weapon and armour when the muster
  has them, drill up (1% a day to veteran, 0.5% to elite) and are bought up to veteran for 2 drink. No raids or captures unless `--raids`
  (below).

| Option | Meaning |
| --- | --- |
| `--calibrate` | raises the majors' food yields further, until their food covers 1.1 times what their stocked people eat |
| `--stores` | starts with two weeks of food at every major's node and the bmat and plating for each faction's missing chain ends and wanted kitchens, and the kitchens' electronics, at its muster |
| `--caravans N` | caravans each node sends a day (default 2) |
| `--balance` | ends the report with each major's goods balance: per good made, used or lost, bought, sold and piled up a day, and its exports, imports and piles |
| `--no-prices` | factions build without checking market prices (Building, above) |
| `--seed N` | rolls the raids' dice from seed N (0, the default, rolls the usual ones), to judge a balance over several runs |

The base game's run: [vanilla-economy-trade.md](vanilla-economy-trade.md).

### Raids and shocks

```powershell
dotnet run --project LogisticsRunner -- economy --trade --stores --raids --days 90 --out raids.md
dotnet run --project LogisticsRunner -- economy --trade --stores --raids --player "Shek Kingdom" --pressure person --from 11 --for 30 --days 110 --out shek.md
```

`--raids` adds `RaidRun` to the trade run and a "Raids and shocks" table to the report:

- War bands: every 5 to 9 days a major at war (the Holy Nation against the United Cities and the Shek, both ways, and the Cannibals against
  everyone) sends its best 5 ready levies against a node of its enemy within 5 road days, weighted to the enemy that has grown the most. A
  faction fed under 60% over the last week is left alone by bands and minor raiders, so the world never kicks a faction that is down. A
  band wins at 40%, up to 80% for elites; a lost band dies.
- Minor raiders (Reavers, Crab Raiders, Skin Bandits, Skeleton Bandits, Rebel Farmers, Berserkers, Holy Nation Outlaws, Flotsam Ninjas,
  Anti-Slavers, Southern Hive, Cannibal Hunters, United Heroes League) raid a major they are hostile to within 3 road days: 3% a day per town,
  winning 40%. Wild beasts and roaming bandits raid a working node at 1% a day, winning 30%.
- A won raid takes a quarter of each good in the node's stores (at most 50 of each; a major's band carries them home) and knocks one
  facility's workers out for 3 days. Nobody is killed. A node that loses again within 7 days has that facility wrecked (`--ransack`: its
  workers are out 7 days instead). The runner rebuilds wrecks (30 food each), kitchens first, when the node holds the food.
- Shocks: a deposit fails for 3 to 7 days at 0.3% a day; a shipment of 3 road days or more is lost at 2%.
- `--player NAME`: the player presses on one faction from `--from` (day 11) for `--for` (30) days. `--pressure person` raids a facility every 2 days and
  ambushes the biggest caravan bound for the faction on the days between (food counts double), winning at 90%; `contract` buys `--contracts` minor raids a day (default 1), each winning at 70%; `both` (the default) does both.
  The player hits the node whose facility carries the largest share of its faction's output of that good (kitchens count double), preferring a
  node that lost within 7 days.
- Trade denial: the player closes roads on the plan's first day and opens them on its last; caravans take the shortest open road, and a pair
  with none doesn't trade. `isolate` cuts every road of the faction's busiest node (most units sent and received so far); `blockade` holds the
  one road that carried most of the faction's shipments; `siege` is the strategy the mod recommends: the contracted minors (`--contracts` a
  day, 70%) assault only the busiest node and hold its busiest road while the player's squad holds the next one. The report names the roads
  and the cut-off node's worst week of eating.
- `--sack`: a won raid stops every working facility in the town for 3 days and carries off half of each stored good, uncapped (default: one
  facility, a quarter of each good up to 50).
- A faction has collapsed when it ate under half its food over 7 days and raised no squad in 9. Runs without `--stores` starve in the first
  week while trade starts, so judge collapse with stores.

The food and raw factors ([economy.md](economy.md), "Deposits") are tuned on these runs at 2 caravans a day over seeds 0 to 2: with raids and
stores no major collapses alone in 150 days, and `--pressure person` from day 11 for 30 days collapses 18 of the 24 faction runs (every major in
at least one seed; the Holy Nation and United Cities hold in two, Slave Traders and Cannibals in one), and all 18 recover to half fed or more
by day 110.

Trade denial over the same seeds (player days 11 to 40): `blockade` collapses none of the 24 (trade reroutes), `isolate` 5 and `siege` 7,
against 19 for `contract` alone. A cut-off node itself starves: with every road cut, a node without its own food eats 0 to 21% in its worst
week within 10 to 15 days; under `siege` (2 roads held) most fall to 14 to 40%. The faction rarely collapses because its other towns still eat:
isolating a city takes that city, and collapsing a faction takes its food producers. `--sack` brings `person` to 19 of 24, collapsing sooner
(Tech Hunters by day 24 in every seed), but the Western Hive then collapses alone once (seed 1, day 90).

`LogisticsCore.Tests` (`SaveTests`) checks that a save and load mid-run gives the same hash, and that the same seed gives the same run.
