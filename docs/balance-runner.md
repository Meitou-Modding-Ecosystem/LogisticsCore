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

Runs the real map's economy under `TradeRun`, a stand-in for War Orchestration and Dustlife, with a snapshot at half time and at the end. It first
restores four ruins ([economy.md](economy.md) "Slots by town"): Shek Ruins, Old Frontlines and Empty Ruins for the Shek, Swamped Lab for the Swampers. Each
day goods ship along the game's roads (shortest `VanillaEdges` path, 100,000 world units a day) to the nodes that want them: 3 days of each
facility's inputs, 2 bmat of upkeep, 7 days of food for the people stocked there (0.1 a head a day), the goods for a planned building, and at
each faction's muster food, weapons, armour and drink. Sources are the same faction first, then friendly factions, then hostile ones through
neutral carriers who keep 30% (the Holy Nation against the United Cities and the Shek). The Cannibals trade with everyone through Deadcat
smugglers who keep 40%, routed through the nearest Deadcat town (no trade if the map has none). Each
producing faction builds the first chain link it lacks (kitchen, refinery, mill, loom, brewery, smithy, armoury, clinic), or converts a spare
facility it has two of (never a kitchen), and every 3 days raises a basic squad of 5 recruits for 25 food. Levies take a weapon and armour when
the muster has them, drill up (1% a day to veteran, 0.5% to elite) and are bought up to veteran for 2 drink. No raids or captures. These are the
runner's assumptions, not Logistics Core's rules.

| Option | Meaning |
| --- | --- |
| `--calibrate` | raises the majors' food yields further, until their food covers 1.1 times what their stocked people eat |
| `--stores` | starts with two weeks of food at every major's node and the bmat and steel for each faction's missing links at its muster |

The base game's run: [vanilla-economy-trade.md](vanilla-economy-trade.md).

`LogisticsCore.Tests` (`SaveTests`) checks that a save and load mid-run gives the same hash, and that the same seed gives the same run.
