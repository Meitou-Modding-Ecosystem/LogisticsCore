# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day, starting stores (two weeks of food, building goods for the missing links) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): goods ship along the roads, factions build what their chain lacks, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | People | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,174 | 20 | 20 / 0 / 0 | 3 | food 111, steel 24, fabric 4.3, bmat 3.9, weapons 3.2, armour 2.5, drink 3.5, medicine 3 | 100% | 3,753 / 186 / 69 / 21 | 10 | 21 / 28 / 1 | 100% / 100% | 27 |  |
| Slave Traders | 328 | 20 | 11 / 0 / 4 | 2 | food 30, fabric 1, weapons 2.7, armour 1.8, drink 12, medicine 1.7 | 100% | 991 / 817 / 0 / 20 | 10 | 21 / 28 / 1 | 100% / 100% | 28 |  |
| Shek Kingdom | 260 | 20 | 11 / 0 / 1 | 0 | food 30, steel 8, fabric 6, weapons 2.6, armour 2.6, drink 10, medicine 0.9 | 100% | 1,293 / 75 / 36 / 11 | 10 | 19 / 28 / 3 | 100% / 100% | 28 |  |
| Tech Hunters | 286 | 20 | 9 / 0 / 6 | 2 | food 1.6, weapons 3.1, armour 3.1, medicine 2.2 | 100% | 216 / 1,617 / 0 / 3.6 | 10 | 16 / 32 / 2 | 100% / 100% | 28 | gathering for mill; mill, loom, brewery |
| Western Hive | 731 | 20 | 18 / 0 / 4 | 2 | food 150, fabric 8.3, bmat 1, weapons 0.2, armour 0.1, drink 2.5, medicine 1.6 | 100% | 999 / 384 / 0 / 0.7 | 10 | 21 / 26 / 3 | 100% / 100% | 28 |  |
| Swampers | 231 | 20 | 18 / 0 / 4 | 0 | food 60, fabric 25, weapons 0.2, armour 0.1, drink 20 | 100% | 500 / 399 / 0 / 0 | 10 | 18 / 28 / 4 | 42% / 8% | 28 | gathering for refinery; refinery |
| Cannibals | 881 | 20 | 15 / 0 / 2 | 0 | food 105, fabric 33, weapons 1.1, armour 0.8, medicine 1.6 | 100% | 662 / 0 / 0 / 712 | 10 | 20 / 27 / 3 | 96% / 52% | 26 | gathering for refinery; refinery, mill, brewery |
| United Cities | 1,149 | 20 | 15 / 0 / 2 | 1 | food 45, bmat 7.4, weapons 1.7, armour 1.6, drink 9.8, medicine 2.4 | 100% | 1,559 / 2,320 / 65 / 17 | 10 | 18 / 29 / 3 | 100% / 94% | 26 | gathering for loom; loom |

## Day 60 (days 31 to 60)

| Faction | People | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 1,224 | 20 | 20 / 0 / 1 | 0 | food 120, steel 24, fabric 5.7, bmat 1.8, weapons 3.2, armour 2.7, drink 8, medicine 2.3 | 100% | 4,480 / 245 / 26 / 53 | 10 | 35 / 55 / 10 | 100% / 100% | 30 |  |
| Slave Traders | 378 | 20 | 11 / 0 / 4 | 0 | food 30, fabric 8.9, weapons 4, armour 1.9, drink 13, medicine 4 | 100% | 1,454 / 816 / 0 / 69 | 10 | 33 / 59 / 8 | 100% / 100% | 30 |  |
| Shek Kingdom | 310 | 20 | 11 / 0 / 1 | 0 | food 30, steel 8, fabric 7.3, weapons 2.9, armour 2.9, drink 10, medicine 2.6 | 100% | 1,284 / 250 / 108 / 46 | 10 | 29 / 60 / 11 | 100% / 100% | 30 |  |
| Tech Hunters | 336 | 20 | 9 / 0 / 7 | 0 | weapons 4, armour 4, medicine 3.1 | 100% | 101 / 1,879 / 0 / 54 | 10 | 31 / 61 / 8 | 100% / 100% | 30 | gathering for mill; mill, loom, brewery |
| Western Hive | 781 | 20 | 18 / 0 / 4 | 0 | food 150, fabric 7.7, drink 2.5, medicine 2.1 | 100% | 1,212 / 249 / 0 / 0 | 10 | 34 / 56 / 10 | 100% / 100% | 30 |  |
| Swampers | 281 | 20 | 18 / 0 / 4 | 0 | food 60, fabric 28, drink 20 | 100% | 608 / 588 / 0 / 0 | 10 | 33 / 56 / 11 | 100% / 42% | 30 | gathering for refinery; refinery |
| Cannibals | 931 | 20 | 15 / 0 / 2 | 0 | food 105, fabric 30, weapons 0.5, medicine 2 | 100% | 1,084 / 0 / 0 / 563 | 10 | 32 / 63 / 5 | 100% / 68% | 30 | gathering for refinery; refinery, mill, brewery |
| United Cities | 1,199 | 20 | 15 / 0 / 2 | 0 | food 45, bmat 10, weapons 2.1, armour 2.1, drink 13, medicine 2.9 | 100% | 1,489 / 3,079 / 66 / 172 | 10 | 29 / 65 / 6 | 100% / 100% | 30 | gathering for loom; loom |

