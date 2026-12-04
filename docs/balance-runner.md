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

`LogisticsCore.Tests` (`SaveTests`) checks that a save and load mid-run gives the same hash, and that the same seed gives the same run.
