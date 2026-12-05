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

Runs the real map's economy under `TradeRun`, a stand-in for War Orchestration and Dustlife, with a snapshot at half time and at the end. Each
day goods ship along the game's roads (shortest `VanillaEdges` path, 100,000 world units a day) to the nodes that want them: 3 days of each
facility's inputs (the option its own faction makes, else one any major makes), 2 bmat of upkeep, 7 days of food for the people fed there (0.1 a head a day; every major feeds 600 people at the start, split across its nodes by their
resident tables, so mods that change town sizes don't change the balance; levies eat one each, and a resident who dies takes their share), the goods for a planned building, and at
each faction's muster food, weapons, armour and drink. Every node is first supplied from its own faction's surplus, then from friendly factions, then from hostile ones through
neutral carriers who keep 30% (the Holy Nation against the United Cities and the Shek). The Cannibals trade with everyone through Deadcat
smugglers who keep 40%, routed through the nearest Deadcat town (no trade if the map has none). Each
producing faction first adds a kitchen when its kitchens can't feed its people while its food deposits could (new, or converted from an idle
facility when no slot is free; this also drops a stalled plan), else builds the first chain link it lacks (refinery, mill, loom, brewery, smithy,
armoury, clinic) or converts a spare facility it has two of (never a kitchen), and every 3 days raises a basic squad of 5 recruits for 25 food. Levies take a weapon and armour when
the muster has them, drill up (1% a day to veteran, 0.5% to elite) and are bought up to veteran for 2 drink. No raids or captures unless
`--raids` (below). These are the
runner's assumptions, not Logistics Core's rules.

| Option | Meaning |
| --- | --- |
| `--calibrate` | raises the majors' food yields further, until their food covers 1.1 times what their stocked people eat |
| `--stores` | starts with two weeks of food at every major's node and the bmat and steel for each faction's missing links and wanted kitchens at its muster |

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
- A faction has collapsed when it ate under half its food over 7 days and raised no squad in 9. Runs without `--stores` starve in the first
  week while trade starts, so judge collapse with stores.

The food factors ([economy.md](economy.md), "Deposits") are tuned on these runs: with raids and stores no major collapses alone in 150 days,
and `--pressure person` from day 11 for 30 days collapses every major but the Western Hive (which also takes `both` with one contract a day);
each recovers to over half fed by day 110.

`LogisticsCore.Tests` (`SaveTests`) checks that a save and load mid-run gives the same hash, and that the same seed gives the same run.
