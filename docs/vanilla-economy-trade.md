# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 30 a day, starting stores (two weeks of food, building goods for the missing links) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): goods ship along the roads, factions build what their chain lacks, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | People | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,174 | 19 / 0 / 2 | 2 | food 105, steel 24, fabric 4.7, weapons 3.2, armour 2.9, medicine 2.8 | 100% | 2,706 / 551 / 35 / 44 | 10 | 46 / 4 / 0 | 70% / 56% | 0 |  |
| Slave Traders | 328 | 8 / 0 / 2 | 2 | food 30, fabric 5.3, bmat 1.1, weapons 2.4, armour 2.8, medicine 1.7 | 100% | 772 / 985 / 0 / 13 | 10 | 45 / 5 / 0 | 100% / 100% | 0 | brewery |
| Shek Kingdom | 260 | 8 / 0 / 2 | 1 | food 15, steel 4, fabric 6.1, weapons 1.9, armour 1.8, medicine 1.1 | 100% | 402 / 728 / 185 / 62 | 10 | 45 / 4 / 1 | 24% / 6% | 0 |  |
| Tech Hunters | 286 | 12 / 0 / 6 | 5 | fabric 3.3, weapons 3.6, armour 3.6, medicine 2.2 | 100% | 327 / 1,815 / 0 / 22 | 10 | 41 / 8 / 1 | 100% / 100% | 0 |  |
| Western Hive | 731 | 11 / 0 / 0 | 0 | food 120, fabric 9.6 | 100% | 817 / 260 / 0 / 0 | 10 | 45 / 5 / 0 | 100% / 100% | 0 | refinery, mill, brewery, smithy, armoury, clinic |
| Swampers | 216 | 7 / 0 / 2 | 1 | food 60, fabric 10 | 100% | 238 / 415 / 0 / 20 | 10 | 43 / 6 / 1 | 100% / 100% | 0 | mill, smithy, armoury, clinic |
| Cannibals | 881 | 9 / 0 / 0 | 0 | food 210, weapons 1.7, armour 0.7 | 100% | 71 / 0 / 0 / 154 | 10 | 41 / 9 / 0 | 100% / 100% | 0 | refinery, mill, loom, brewery, clinic |
| United Cities | 1,149 | 16 / 0 / 5 | 2 | food 42, fabric 3.3, bmat 8.7, weapons 2, armour 2, medicine 1.9 | 100% | 1,091 / 2,608 / 49 / 32 | 10 | 41 / 8 / 1 | 100% / 100% | 0 |  |

## Day 60 (days 31 to 60)

| Faction | People | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,224 | 19 / 0 / 2 | 0 | food 105, steel 24, fabric 5.7, weapons 4, armour 2.3, medicine 2.3 | 100% | 2,197 / 251 / 26 / 1,300 | 10 | 79 / 17 / 4 | 100% / 55% | 0 |  |
| Slave Traders | 378 | 8 / 0 / 2 | 0 | food 30, fabric 9.3, weapons 2.9, armour 3.9, medicine 3.1 | 100% | 619 / 1,276 / 0 / 227 | 10 | 76 / 22 / 2 | 100% / 100% | 0 | brewery |
| Shek Kingdom | 310 | 8 / 0 / 4 | 0 | food 15, steel 4, fabric 7.3, weapons 0.1, armour 0.1, medicine 2.1 | 100% | 72 / 133 / 105 / 1,169 | 10 | 73 / 24 / 3 | 100% / 15% | 0 |  |
| Tech Hunters | 336 | 12 / 0 / 6 | 0 | fabric 5.2, weapons 4, armour 4, medicine 4 | 100% | 214 / 1,696 / 0 / 440 | 10 | 73 / 26 / 1 | 100% / 100% | 0 |  |
| Western Hive | 781 | 11 / 0 / 0 | 0 | food 120, fabric 10 | 100% | 1,076 / 228 / 0 / 0 | 10 | 75 / 24 / 1 | 100% / 100% | 0 | refinery, mill, brewery, smithy, armoury, clinic |
| Swampers | 266 | 7 / 0 / 2 | 0 | food 60, fabric 10 | 100% | 0 / 407 / 0 / 312 | 10 | 79 / 19 / 2 | 100% / 96% | 0 | mill, smithy, armoury, clinic |
| Cannibals | 931 | 9 / 0 / 1 | 0 | food 210, weapons 1.1, armour 0.1 | 100% | 177 / 0 / 0 / 112 | 10 | 76 / 23 / 1 | 100% / 96% | 0 | refinery, mill, loom, brewery, clinic |
| United Cities | 1,199 | 16 / 0 / 5 | 0 | food 42, fabric 6.7, bmat 8.3, weapons 3.9, armour 1.1, medicine 4 | 100% | 891 / 2,865 / 119 / 636 | 10 | 73 / 26 / 1 | 100% / 100% | 0 |  |

