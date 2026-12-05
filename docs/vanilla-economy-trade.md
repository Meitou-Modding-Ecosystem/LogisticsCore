# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day, starting stores (two weeks of food, building goods for the missing links) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): goods ship along the roads, factions build what their chain lacks, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | People | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,174 | 19 / 0 / 1 | 2 | food 105, steel 24, fabric 4.7, weapons 3.2, armour 2.9, drink 5, medicine 2.8 | 100% | 2,798 / 584 / 40 / 1.6 | 10 | 23 / 26 / 1 | 70% / 56% | 25 |  |
| Slave Traders | 328 | 8 / 0 / 2 | 2 | food 30, fabric 5.3, bmat 1.1, weapons 2.4, armour 2.8, medicine 1.7 | 100% | 880 / 949 / 0 / 7.2 | 10 | 23 / 26 / 1 | 100% / 100% | 26 | brewery |
| Shek Kingdom | 260 | 8 / 0 / 1 | 1 | food 15, steel 4, fabric 6.1, weapons 1.9, armour 1.8, drink 5, medicine 1.1 | 100% | 579 / 660 / 185 / 33 | 10 | 22 / 25 / 3 | 24% / 6% | 25 |  |
| Tech Hunters | 286 | 12 / 0 / 5 | 5 | food 7.8, fabric 3.3, weapons 3.6, armour 3.6, medicine 2.2 | 100% | 327 / 2,217 / 0 / 14 | 10 | 17 / 31 / 2 | 100% / 100% | 27 |  |
| Western Hive | 731 | 11 / 0 / 0 | 0 | food 150, fabric 9.6 | 100% | 817 / 372 / 0 / 0 | 10 | 21 / 26 / 3 | 100% / 100% | 28 | refinery, mill, brewery, smithy, armoury, clinic |
| Swampers | 216 | 7 / 0 / 1 | 1 | food 60, fabric 10, drink 5 | 100% | 264 / 415 / 0 / 3.6 | 10 | 18 / 28 / 4 | 100% / 100% | 28 | mill, smithy, armoury, clinic |
| Cannibals | 881 | 9 / 0 / 0 | 0 | food 105, weapons 1.7, armour 0.7 | 100% | 469 / 0 / 0 / 1,361 | 10 | 21 / 26 / 3 | 100% / 100% | 25 | refinery, mill, loom, brewery, clinic |
| United Cities | 1,149 | 16 / 0 / 3 | 2 | food 45, fabric 3.3, bmat 8.7, weapons 2, armour 2, drink 6.3, medicine 1.9 | 100% | 1,240 / 2,558 / 49 / 8.6 | 10 | 19 / 28 / 3 | 100% / 100% | 25 |  |

## Day 60 (days 31 to 60)

| Faction | People | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,224 | 19 / 0 / 1 | 0 | food 105, steel 24, fabric 5.7, weapons 4, armour 2.3, drink 5, medicine 2.3 | 100% | 2,246 / 1,191 / 39 / 175 | 10 | 35 / 57 / 8 | 100% / 55% | 30 |  |
| Slave Traders | 378 | 8 / 0 / 2 | 0 | food 30, fabric 9.3, weapons 2.9, armour 3.9, medicine 3.1 | 100% | 749 / 1,369 / 0 / 43 | 10 | 35 / 57 / 8 | 100% / 100% | 30 | brewery |
| Shek Kingdom | 305 | 8 / 0 / 3 | 0 | food 15, steel 4, fabric 7.3, weapons 0.1, armour 0.1, drink 5, medicine 2.1 | 95% | 264 / 569 / 105 / 344 | 9 | 28 / 56 / 11 | 100% / 16% | 30 |  |
| Tech Hunters | 336 | 12 / 0 / 5 | 0 | food 14, fabric 5.2, weapons 4, armour 4, medicine 4 | 100% | 214 / 2,324 / 0 / 230 | 10 | 30 / 63 / 7 | 100% / 100% | 30 |  |
| Western Hive | 781 | 11 / 0 / 0 | 0 | food 150, fabric 10 | 100% | 1,076 / 305 / 0 / 0 | 10 | 34 / 56 / 10 | 100% / 100% | 30 | refinery, mill, brewery, smithy, armoury, clinic |
| Swampers | 266 | 7 / 0 / 1 | 0 | food 60, fabric 10, drink 5 | 100% | 210 / 416 / 0 / 80 | 10 | 33 / 56 / 11 | 100% / 96% | 30 | mill, smithy, armoury, clinic |
| Cannibals | 931 | 9 / 0 / 1 | 0 | food 105, weapons 1.1, armour 0.1 | 100% | 825 / 0 / 0 / 1,845 | 10 | 33 / 62 / 5 | 100% / 96% | 30 | refinery, mill, loom, brewery, clinic |
| United Cities | 1,199 | 16 / 0 / 3 | 0 | food 45, fabric 6.7, bmat 8.3, weapons 3.9, armour 1.1, drink 6.3, medicine 4 | 100% | 1,041 / 3,246 / 50 / 151 | 10 | 29 / 65 / 6 | 100% / 100% | 30 |  |

