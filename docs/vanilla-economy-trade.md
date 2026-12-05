# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day times each major's food factor, starting stores (two weeks of food, building goods for the missing links and wanted kitchens) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): caravans carry goods along the roads, factions barter at their own prices and build from the chain's end down, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 630 | 20 | 18 / 0 / 2 | 2 | food 39, steel 23, bmat 1.5, weapons 3, armour 2.4, medicine 2.4 | 92% | 1,849 / 260 / 87 / 30 | 6 | 1 / 28 / 1 | 100% / 100% | 25 | gathering for workshop; loom, workshop, dryshed | 2,923 / 10,457 | 15 | 2 |
| Slave Traders | 640 | 20 | 10 / 0 / 4 | 1 | food 40, bmat 3.4, weapons 0.3, armour 0.1, drink 16, medicine 2.1 | 94% | 1,673 / 429 / 0 / 37 | 8 | 14 / 25 / 1 | 98% / 58% | 23 | gathering for smithy; refinery, loom, workshop, dryshed | 10,438 / 28,389 | 6.1 | 1 |
| Shek Kingdom | 635 | 20 | 13 / 0 / 3 | 1 | food 45, steel 8, fabric 7.9, weapons 3.1, armour 2.9, drink 10, medicine 0.9 | 94% | 1,674 / 186 / 22 / 7.2 | 7 | 3 / 29 / 3 | 100% / 100% | 28 | workshop, dryshed | 1,105 / 4,475 | 8.5 | 0 |
| Tech Hunters | 635 | 20 | 11 / 0 / 8 | 3 | food 32, weapons 0.6, armour 0.4, medicine 0.7 | 92% | 1,251 / 481 / 0 / 22 | 7 | 11 / 24 / 0 | 100% / 100% | 22 | gathering for brewery; mill, refinery, loom, brewery, dryshed | 10,952 / 34,388 | 5.3 | 0 |
| Western Hive | 620 | 20 | 16 / 0 / 5 | 0 | food 33, fabric 6.6, weapons 0.3, armour 0.1, medicine 0.8 | 83% | 610 / 734 / 0 / 3.6 | 4 | 10 / 9 / 1 | 80% / 25% | 6 | gathering for smithy; mill, refinery, workshop, dryshed | 5,245 / 21,192 | 2.7 | 1 |
| Swampers | 640 | 20 | 18 / 0 / 8 | 0 | food 40, fabric 23, weapons 0.2, armour 0.2 | 92% | 740 / 211 / 0 / 17 | 8 | 11 / 25 / 4 | 18% / 40% | 28 | gathering for workshop; refinery, workshop | 3,365 / 10,661 | 5.9 | 1 |
| Cannibals | 640 | 20 | 15 / 0 / 3 | 0 | food 50, fabric 32, weapons 0.5, armour 0.2 | 97% | 1,272 / 0 / 0 / 1,435 | 8 | 18 / 20 / 2 | 30% / 23% | 20 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 12,597 / 28,807 | 5.3 | 0 |
| United Cities | 640 | 20 | 15 / 0 / 4 | 1 | food 53, bmat 7.2, weapons 0.4, drink 16, medicine 1.9 | 100% | 2,881 / 571 / 102 / 8.4 | 8 | 13 / 25 / 2 | 53% / 23% | 21 | gathering for workshop; refinery, loom, dryshed | 10,665 / 30,363 | 11 | 1 |

## Day 60 (days 31 to 60)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 630 | 20 | 18 / 0 / 2 | 0 | food 39, steel 22, weapons 6.5, armour 2, medicine 2 | 62% | 1,440 / 11 / 13 / 0 | 0 | 0 / 23 / 7 | 100% / 100% | 1 | gathering for workshop; loom, workshop, dryshed | 1,658 / 3,636 | 14 | 0 |
| Slave Traders | 650 | 20 | 10 / 0 / 4 | 0 | food 41, drink 16, medicine 3.7 | 62% | 1,370 / 197 / 0 / 0.3 | 2 | 0 / 44 / 6 | 100% / 100% | 19 | gathering for smithy; refinery, loom, workshop, dryshed | 11,786 / 30,940 | 3.4 | 0 |
| Shek Kingdom | 635 | 20 | 13 / 0 / 3 | 0 | food 45, steel 8, fabric 6.6, weapons 3.1, armour 2.8, drink 10, medicine 1 | 71% | 1,281 / 40 / 20 / 0 | 0 | 0 / 30 / 5 | 100% / 100% | 3 | gathering for smithy; workshop, dryshed | 1,957 / 7,078 | 8.5 | 1 |
| Tech Hunters | 635 | 20 | 11 / 0 / 9 | 0 | food 49, medicine 1.9 | 75% | 1,358 / 121 / 0 / 0 | 0 | 0 / 31 / 4 | 100% / 100% | 10 | gathering for brewery; mill, refinery, loom, brewery, dryshed | 8,862 / 19,910 | 5.8 | 0 |
| Western Hive | 620 | 20 | 16 / 0 / 5 | 0 | food 47, fabric 6.7, drink 0.5, medicine 0.1 | 74% | 388 / 1,060 / 0 / 0 | 0 | 3 / 15 / 2 | 100% / 25% | 1 | gathering for smithy; mill, refinery, workshop, dryshed | 4,037 / 13,693 | 1.7 | 0 |
| Swampers | 640 | 20 | 18 / 0 / 9 | 0 | food 40, fabric 22 | 64% | 146 / 177 / 0 / 0.3 | 0 | 0 / 32 / 8 | 100% / 100% | 11 | gathering for workshop; refinery, workshop | 14,913 / 37,464 | 2.6 | 0 |
| Cannibals | 640 | 20 | 15 / 0 / 2 | 0 | food 51, fabric 29, medicine 0.3 | 81% | 559 / 0 / 0 / 596 | 0 | 0 / 33 / 7 | 100% / 38% | 14 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 10,106 / 20,874 | 4.9 | 0 |
| United Cities | 665 | 20 | 15 / 0 / 2 | 0 | food 57, bmat 10, drink 16, medicine 2.6 | 84% | 2,743 / 426 / 42 / 0.4 | 5 | 7 / 51 / 7 | 100% / 97% | 27 | gathering for workshop; refinery, loom, dryshed | 15,215 / 35,874 | 10 | 0 |

