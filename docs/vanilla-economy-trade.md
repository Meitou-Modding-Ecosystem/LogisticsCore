# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day times each major's food factor, starting stores (two weeks of food, building goods for the missing links and wanted kitchens) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): caravans carry goods along the roads, factions barter at their own prices and build from the chain's end down, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 635 | 20 | 18 / 0 / 2 | 2 | food 41, plating 24, bmat 4.3, weapons 4.1, armour 2.5, drink 1, medicine 0.3 | 94% | 2,127 / 347 / 150 / 0 | 7 | 8 / 26 / 1 | 100% / 100% | 25 | loom, workshop, dryshed | 3,230 / 15,779 | 20 | 1 |
| Slave Traders | 645 | 20 | 11 / 0 / 5 | 2 | food 44, bmat 4.3, weapons 1.7, armour 0.8, drink 16 | 96% | 2,096 / 448 / 0 / 0 | 9 | 15 / 29 / 1 | 100% / 100% | 28 | refinery, loom, workshop, dryshed | 7,361 / 31,835 | 7.3 | 0 |
| Shek Kingdom | 645 | 20 | 14 / 0 / 2 | 2 | food 46, plating 8, fabric 6.8, bmat 1.2, weapons 3.5, armour 3, drink 16, medicine 0.3 | 100% | 2,056 / 248 / 21 / 0 | 9 | 14 / 28 / 3 | 100% / 100% | 28 | gathering for smithy; workshop, dryshed | 1,759 / 10,002 | 8.4 | 1 |
| Tech Hunters | 635 | 20 | 12 / 0 / 8 | 4 | food 34, weapons 2.9, armour 1.8 | 95% | 1,521 / 612 / 0 / 0 | 7 | 10 / 25 / 0 | 100% / 100% | 24 | gathering for workshop; mill, refinery, loom, brewery, dryshed | 9,123 / 40,860 | 6.5 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 5 | 0 | food 37, fabric 6.9, weapons 1.6, armour 0.5, medicine 0.3 | 93% | 958 / 855 / 0 / 1 | 5 | 14 / 9 / 2 | 88% / 16% | 7 | gathering for smithy; mill, refinery, workshop, dryshed | 5,801 / 27,353 | 4 | 1 |
| Swampers | 640 | 20 | 18 / 0 / 10 | 1 | food 40, fabric 18, bmat 0.1, weapons 1.2, armour 0.8 | 93% | 1,020 / 289 / 0 / 0 | 8 | 10 / 27 / 3 | 100% / 73% | 27 | refinery, workshop | 8,047 / 34,430 | 6.5 | 1 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 47, fabric 9.4, weapons 0.4, armour 0.2 | 95% | 1,218 / 0 / 0 / 702 | 6 | 19 / 10 / 1 | 33% / 23% | 2 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 4,620 / 12,744 | 4.1 | 0 |
| United Cities | 645 | 20 | 16 / 0 / 1 | 3 | food 56, bmat 6.3, weapons 1.8, armour 0.3, drink 16, medicine 1 | 100% | 3,143 / 594 / 130 / 0 | 9 | 16 / 26 / 3 | 100% / 100% | 26 | refinery, loom, dryshed | 7,000 / 33,408 | 16 | 1 |

## Day 60 (days 31 to 60)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 635 | 20 | 17 / 2 / 1 | 4 | food 39, plating 22, bmat 6.6, weapons 6.3, armour 5.9 | 62% | 1,650 / 88 / 115 / 0 | 0 | 0 / 30 / 5 | 100% / 100% | 8 | loom, dryshed | 1,760 / 5,070 | 18 | 3 |
| Slave Traders | 690 | 20 | 11 / 0 / 4 | 0 | food 51, bmat 1.7, weapons 2.3, armour 0.2, drink 16 | 66% | 1,856 / 218 / 0 / 0 | 9 | 25 / 60 / 5 | 100% / 100% | 29 | gathering for smithy; refinery, loom, workshop, dryshed | 6,472 / 24,206 | 4.7 | 1 |
| Shek Kingdom | 645 | 20 | 15 / 0 / 4 | 2 | food 46, plating 8, fabric 5.9, bmat 0.2, weapons 7.3, armour 0.2, drink 16 | 71% | 1,359 / 61 / 16 / 0 | 0 | 0 / 36 / 9 | 100% / 100% | 13 | gathering for smithy; workshop, dryshed | 2,332 / 8,103 | 5.5 | 1 |
| Tech Hunters | 635 | 20 | 12 / 0 / 7 | 0 | food 52, weapons 2.9, armour 0.9, medicine 0.1 | 85% | 1,352 / 158 / 0 / 0 | 0 | 0 / 31 / 4 | 100% / 100% | 9 | gathering for workshop; mill, refinery, loom, brewery, dryshed | 1,934 / 15,161 | 6.2 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 5 | 0 | food 33, fabric 10, weapons 0.3, armour 0.2 | 53% | 99 / 440 / 0 / 0 | 0 | 0 / 22 / 3 | 100% / 100% | 11 | gathering for smithy; mill, refinery, workshop, dryshed | 5,487 / 19,847 | 1.5 | 0 |
| Swampers | 640 | 20 | 18 / 0 / 9 | 0 | food 40, fabric 18, weapons 1.2 | 64% | 213 / 221 / 0 / 0 | 0 | 0 / 31 / 9 | 100% / 100% | 8 | gathering for mill; refinery, workshop | 6,724 / 29,891 | 3 | 1 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 46, fabric 9 | 74% | 413 / 0 / 0 / 547 | 0 | 14 / 14 / 2 | 33% / 23% | 0 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 2,699 / 5,574 | 2.5 | 0 |
| United Cities | 695 | 20 | 16 / 0 / 2 | 0 | food 73, bmat 10, weapons 1, drink 16, medicine 2 | 100% | 3,651 / 752 / 43 / 0 | 10 | 29 / 57 / 9 | 100% / 100% | 30 | gathering for workshop; refinery, loom, dryshed | 5,364 / 25,543 | 16 | 1 |

