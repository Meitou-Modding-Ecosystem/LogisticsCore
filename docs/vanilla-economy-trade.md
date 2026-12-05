# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day, starting stores (two weeks of food, building goods for the missing links) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): goods ship along the roads, factions build what their chain lacks, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | People | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,174 | 20 | 19 / 0 / 2 | 2 | food 105, steel 24, fabric 2.1, bmat 6.2, weapons 3.5, armour 0.4, drink 3.5, medicine 3.6 | 100% | 2,824 / 626 / 134 / 5.4 | 10 | 21 / 28 / 1 | 100% / 0% | 27 |  |
| Slave Traders | 328 | 20 | 11 / 0 / 5 | 2 | food 30, fabric 4.4, weapons 2.4, armour 2.4, drink 12, medicine 2.1 | 100% | 886 / 1,079 / 0 / 19 | 10 | 22 / 27 / 1 | 100% / 100% | 27 |  |
| Shek Kingdom | 260 | 20 | 8 / 0 / 5 | 1 | food 15, steel 4, fabric 0.3, weapons 0.2, armour 0.1, drink 5 | 100% | 383 / 528 / 15 / 30 | 10 | 19 / 28 / 3 | 26% / 0% | 28 |  |
| Tech Hunters | 286 | 20 | 10 / 0 / 5 | 3 | food 5.1, weapons 3.6, armour 3.6, medicine 2.9 | 100% | 155 / 2,058 / 0 / 14 | 10 | 16 / 32 / 2 | 100% / 100% | 28 | gathering for loom; loom, brewery |
| Western Hive | 731 | 20 | 18 / 0 / 4 | 2 | food 150, fabric 9.6, bmat 1, weapons 0.4, armour 0.4, drink 2.5, medicine 1.6 | 100% | 982 / 468 / 0 / 5.5 | 10 | 21 / 26 / 3 | 100% / 100% | 28 |  |
| Swampers | 231 | 20 | 16 / 0 / 3 | 0 | food 60, fabric 24, weapons 0.5, armour 0.3, drink 20 | 100% | 354 / 238 / 0 / 21 | 10 | 18 / 28 / 4 | 100% / 6% | 28 | gathering for refinery; refinery, mill, clinic |
| Cannibals | 881 | 20 | 15 / 0 / 0 | 0 | food 105, fabric 33, weapons 2.1, armour 0.8, medicine 1.5 | 100% | 670 / 0 / 0 / 940 | 10 | 20 / 27 / 3 | 100% / 94% | 26 | gathering for refinery; refinery, mill, brewery |
| United Cities | 1,149 | 20 | 16 / 0 / 4 | 2 | food 45, fabric 3.8, bmat 6.1, weapons 2, armour 2.3, drink 6.3, medicine 2.9 | 100% | 1,162 / 2,432 / 179 / 16 | 10 | 18 / 29 / 3 | 100% / 100% | 26 |  |

## Day 60 (days 31 to 60)

| Faction | People | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,219 | 20 | 19 / 0 / 1 | 0 | food 105, steel 24, fabric 1.7, bmat 7.5, weapons 2.7, drink 8, medicine 3.7 | 99% | 2,485 / 1,225 / 122 / 182 | 9 | 30 / 55 / 10 | 100% / 0% | 30 |  |
| Slave Traders | 378 | 20 | 11 / 0 / 3 | 0 | food 30, fabric 8.4, weapons 3.1, armour 3.1, drink 13, medicine 4 | 99% | 991 / 1,296 / 0 / 31 | 10 | 34 / 58 / 8 | 100% / 100% | 30 |  |
| Shek Kingdom | 300 | 20 | 8 / 0 / 5 | 0 | food 15, steel 4, drink 5 | 93% | 182 / 459 / 3.4 / 191 | 8 | 20 / 59 / 11 | 97% / 0% | 30 |  |
| Tech Hunters | 336 | 20 | 10 / 0 / 6 | 0 | food 11, weapons 4, armour 4, medicine 3.9 | 97% | 35 / 2,318 / 0 / 48 | 10 | 32 / 60 / 8 | 100% / 100% | 30 | gathering for loom; loom, brewery |
| Western Hive | 781 | 20 | 18 / 0 / 4 | 0 | food 150, fabric 10, drink 2.5, medicine 2.4 | 100% | 1,208 / 338 / 0 / 0 | 10 | 34 / 56 / 10 | 100% / 100% | 30 |  |
| Swampers | 281 | 20 | 16 / 0 / 3 | 0 | food 60, fabric 26, drink 20 | 98% | 231 / 404 / 0 / 73 | 10 | 31 / 58 / 11 | 100% / 36% | 30 | gathering for refinery; refinery, mill, clinic |
| Cannibals | 931 | 20 | 15 / 0 / 1 | 0 | food 105, fabric 30, weapons 2.6, armour 0.3, medicine 2 | 100% | 1,001 / 0 / 0 / 1,000 | 10 | 34 / 61 / 5 | 100% / 99% | 30 | gathering for refinery; refinery, mill, brewery |
| United Cities | 1,199 | 20 | 16 / 0 / 2 | 0 | food 45, fabric 6.8, bmat 8, weapons 2.3, armour 3, drink 6.3, medicine 3.1 | 99% | 994 / 2,969 / 238 / 162 | 10 | 28 / 66 / 6 | 100% / 100% | 30 |  |

