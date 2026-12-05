# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day, starting stores (two weeks of food, building goods for the missing links) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): goods ship along the roads, factions build what their chain lacks, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 625 | 20 | 19 / 0 / 0 | 2 | food 105, steel 24, fabric 5.2, bmat 3.9, weapons 3, armour 2.3, drink 3.5, medicine 3.5 | 100% | 2,551 / 174 / 76 / 19 | 10 | 20 / 29 / 1 | 100% / 100% | 27 |  |
| Slave Traders | 625 | 20 | 10 / 1 / 4 | 2 | food 30, bmat 0.7, weapons 2.8, armour 1.7, drink 12, medicine 2 | 100% | 880 / 1,478 / 0 / 14 | 10 | 17 / 32 / 1 | 100% / 100% | 28 |  |
| Shek Kingdom | 625 | 20 | 13 / 0 / 2 | 1 | food 45, steel 8, fabric 6, weapons 2.5, armour 2.4, drink 10, medicine 0.8 | 100% | 1,577 / 435 / 35 / 6 | 10 | 20 / 27 / 3 | 100% / 100% | 28 |  |
| Tech Hunters | 625 | 20 | 9 / 0 / 5 | 2 | food 3.4, weapons 3.1, armour 3.1, medicine 2.2 | 100% | 219 / 2,517 / 0 / 3.6 | 10 | 21 / 29 / 0 | 100% / 100% | 28 | gathering for mill; mill, loom, brewery |
| Western Hive | 625 | 20 | 18 / 0 / 4 | 2 | food 150, fabric 9.5, weapons 0.2, armour 0.1, drink 2.5, medicine 1.5 | 100% | 915 / 377 / 0 / 7.9 | 10 | 17 / 29 / 4 | 100% / 100% | 28 |  |
| Swampers | 625 | 20 | 18 / 0 / 4 | 0 | food 60, fabric 24, weapons 0.2, armour 0.1, drink 20 | 100% | 747 / 493 / 0 / 0 | 10 | 19 / 26 / 5 | 50% / 8% | 28 | gathering for refinery; refinery |
| Cannibals | 625 | 20 | 15 / 0 / 1 | 0 | food 105, fabric 33, weapons 1.2, armour 0.7, medicine 1.6 | 100% | 379 / 0 / 0 / 863 | 10 | 20 / 28 / 2 | 100% / 44% | 26 | gathering for refinery; refinery, mill, brewery |
| United Cities | 615 | 20 | 15 / 0 / 3 | 1 | food 45, bmat 7.4, weapons 1.8, armour 1.6, drink 9.8, medicine 2.4 | 100% | 1,761 / 1,028 / 65 / 17 | 8 | 13 / 24 / 3 | 100% / 100% | 26 | gathering for loom; loom |

## Day 60 (days 31 to 60)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 675 | 20 | 19 / 0 / 0 | 0 | food 105, steel 24, fabric 9.3, bmat 3.8, weapons 2, armour 2, drink 8, medicine 2.3 | 100% | 3,116 / 8 / 57 / 0 | 10 | 33 / 62 / 5 | 100% / 100% | 30 |  |
| Slave Traders | 675 | 20 | 11 / 0 / 3 | 0 | food 30, fabric 8.3, weapons 4, armour 2, drink 13, medicine 3.7 | 100% | 1,224 / 1,585 / 0 / 170 | 10 | 31 / 63 / 6 | 100% / 100% | 30 |  |
| Shek Kingdom | 675 | 20 | 13 / 0 / 2 | 0 | food 45, steel 8, fabric 7, weapons 2.8, armour 2.8, drink 10, medicine 2.4 | 100% | 1,510 / 701 / 82 / 210 | 10 | 34 / 55 / 11 | 100% / 100% | 30 |  |
| Tech Hunters | 675 | 20 | 9 / 0 / 5 | 0 | food 6.4, weapons 4, armour 4, medicine 3.2 | 100% | 101 / 2,942 / 0 / 195 | 10 | 33 / 61 / 6 | 100% / 100% | 30 | gathering for mill; mill, loom, brewery |
| Western Hive | 675 | 20 | 18 / 0 / 4 | 0 | food 150, fabric 10, drink 2.5, medicine 2.3 | 100% | 1,114 / 329 / 0 / 0 | 10 | 28 / 60 / 12 | 100% / 100% | 30 |  |
| Swampers | 675 | 20 | 18 / 0 / 5 | 0 | food 60, fabric 26, drink 20 | 100% | 728 / 708 / 0 / 161 | 10 | 33 / 54 / 13 | 100% / 29% | 30 | gathering for refinery; refinery |
| Cannibals | 675 | 20 | 15 / 0 / 1 | 0 | food 105, fabric 30, weapons 1.6, armour 0.6, medicine 2 | 100% | 683 / 0 / 0 / 885 | 10 | 33 / 60 / 7 | 100% / 79% | 30 | gathering for refinery; refinery, mill, brewery |
| United Cities | 665 | 20 | 15 / 0 / 1 | 0 | food 45, bmat 10, weapons 2.1, armour 2.6, drink 13, medicine 2.9 | 100% | 1,764 / 1,489 / 69 / 160 | 10 | 29 / 52 / 9 | 100% / 100% | 30 | gathering for loom; loom |

