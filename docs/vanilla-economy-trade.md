# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with farm yields x 5.0 (calibrated to the stocked people), starting stores (two weeks of food, building goods for the missing links) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): goods ship along the roads, factions build what their chain lacks, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --calibrate --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | People | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,174 | 19 / 0 / 2 | 2 | food 102, steel 24, fabric 4.7, weapons 3.3, armour 2.9, medicine 2.9 | 100% | 2,654 / 547 / 40 | 10 | 46 / 4 / 0 | 100% / 100% | 0 |  |
| Slave Traders | 328 | 8 / 0 / 2 | 2 | food 29, fabric 6, bmat 1.1, weapons 2.4, armour 2.8, medicine 1.7 | 100% | 931 / 847 / 0 | 10 | 45 / 5 / 0 | 100% / 100% | 0 | brewery |
| Shek Kingdom | 260 | 8 / 0 / 2 | 1 | food 15, steel 4, fabric 7, weapons 2, armour 1.9, medicine 1.8 | 100% | 447 / 920 / 38 | 10 | 45 / 4 / 1 | 52% / 50% | 0 |  |
| Tech Hunters | 286 | 12 / 0 / 6 | 5 | fabric 3.3, weapons 3.6, armour 3.6, medicine 2.5 | 100% | 336 / 1,825 / 0 | 10 | 41 / 8 / 1 | 100% / 100% | 0 |  |
| Western Hive | 731 | 11 / 0 / 0 | 0 | food 117, fabric 9.9 | 100% | 817 / 128 / 0 | 10 | 45 / 5 / 0 | 100% / 100% | 0 | refinery, mill, brewery, smithy, armoury, clinic |
| Swampers | 216 | 7 / 0 / 2 | 1 | food 58, fabric 10 | 100% | 247 / 438 / 0 | 10 | 43 / 6 / 1 | 100% / 100% | 0 | mill, smithy, armoury, clinic |
| Cannibals | 881 | 9 / 0 / 2 | 0 | food 204 | 100% | 71 / 0 / 0 | 10 | 41 / 9 / 0 | 0% / 0% | 0 | refinery (no inputs), mill (no inputs), loom, brewery (no inputs), clinic (no inputs) |
| United Cities | 1,149 | 16 / 0 / 5 | 2 | food 41, fabric 4.3, bmat 8.7, weapons 2, armour 2, medicine 2.3 | 100% | 1,268 / 2,457 / 35 | 10 | 41 / 8 / 1 | 100% / 100% | 0 |  |

## Day 60 (days 31 to 60)

| Faction | People | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,174 | 19 / 0 / 2 | 0 | food 105, steel 24, fabric 5.7, weapons 4, armour 2.3, medicine 2.3 | 72% | 2,093 / 100 / 16 | 0 | 34 / 13 / 3 | 100% / 100% | 0 |  |
| Slave Traders | 378 | 8 / 0 / 2 | 0 | food 30, fabric 10, weapons 2.9, armour 3.9, medicine 4 | 83% | 1,036 / 925 / 0 | 10 | 77 / 20 / 3 | 100% / 100% | 0 | brewery |
| Shek Kingdom | 260 | 8 / 0 / 4 | 0 | food 15, steel 4, fabric 10, weapons 1.7, armour 0.5, medicine 4 | 22% | 192 / 490 / 46 | 0 | 31 / 16 / 3 | 100% / 100% | 0 |  |
| Tech Hunters | 336 | 12 / 0 / 6 | 0 | fabric 10, weapons 4, armour 4, medicine 4 | 66% | 400 / 1,717 / 0 | 10 | 70 / 29 / 1 | 100% / 100% | 0 |  |
| Western Hive | 781 | 11 / 0 / 0 | 0 | food 120, fabric 10 | 100% | 1,076 / 108 / 0 | 10 | 77 / 22 / 1 | 100% / 100% | 0 | refinery, mill, brewery, smithy, armoury, clinic |
| Swampers | 246 | 7 / 0 / 2 | 0 | food 60, fabric 10 | 87% | 0 / 376 / 0 | 6 | 61 / 17 / 2 | 100% / 100% | 0 | mill, smithy, armoury, clinic |
| Cannibals | 931 | 9 / 0 / 2 | 0 | food 210 | 100% | 93 / 0 / 0 | 10 | 74 / 25 / 1 | 0% / 0% | 0 | refinery (no inputs), mill (no inputs), loom, brewery (no inputs), clinic (no inputs) |
| United Cities | 1,199 | 16 / 0 / 5 | 0 | food 42, fabric 10, bmat 8.3, weapons 3.9, armour 1.1, medicine 4 | 91% | 1,377 / 2,731 / 153 | 10 | 76 / 23 / 1 | 100% / 100% | 0 |  |

