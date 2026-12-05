# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day times each major's food factor, starting stores (two weeks of food, building goods for the missing links and wanted kitchens) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): caravans carry goods along the roads, factions barter at their own prices and build from the chain's end down, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 635 | 20 | 17 / 1 / 1 | 3 | food 42, steel 23, bmat 4.7, weapons 4.2, armour 2.3, drink 0.7 | 95% | 2,291 / 342 / 117 / 0 | 7 | 9 / 25 / 1 | 100% / 100% | 24 | gathering for brewery; loom, workshop, dryshed | 2,599 / 11,857 | 20 | 2 |
| Slave Traders | 650 | 20 | 11 / 1 / 3 | 3 | food 42, bmat 3.6, weapons 1.7, armour 0.6, drink 16, medicine 0.5 | 96% | 2,116 / 494 / 0 / 0 | 10 | 23 / 26 / 1 | 100% / 90% | 25 | refinery, loom, workshop, dryshed | 10,069 / 37,344 | 6.7 | 1 |
| Shek Kingdom | 640 | 20 | 13 / 0 / 3 | 1 | food 45, steel 8, fabric 6.6, bmat 0.1, weapons 2.8, armour 2.3, drink 16, medicine 0.1 | 96% | 1,808 / 162 / 20 / 0 | 8 | 10 / 27 / 3 | 100% / 100% | 28 | gathering for kitchen; workshop, dryshed | 1,357 / 4,825 | 8.4 | 0 |
| Tech Hunters | 640 | 20 | 12 / 0 / 5 | 4 | food 35, weapons 2.9, armour 1.5 | 96% | 1,505 / 575 / 0 / 0 | 8 | 10 / 30 / 0 | 100% / 100% | 28 | gathering for workshop; mill, refinery, loom, brewery, dryshed | 8,232 / 31,995 | 6.6 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 4 | 0 | food 36, fabric 6.4, weapons 1.5, armour 0.7, medicine 0.3 | 93% | 882 / 802 / 0 / 1 | 5 | 14 / 9 / 2 | 100% / 20% | 7 | gathering for smithy; mill, refinery, workshop, dryshed | 6,009 / 28,362 | 3.8 | 1 |
| Swampers | 645 | 20 | 18 / 0 / 8 | 0 | food 40, fabric 18, weapons 1.5, armour 1, drink 0.1 | 96% | 1,291 / 324 / 0 / 0 | 9 | 10 / 31 / 4 | 100% / 67% | 28 | gathering for workshop; refinery, workshop | 7,724 / 27,492 | 6.5 | 1 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 47, fabric 9.5, weapons 0.4, armour 0.2 | 95% | 1,248 / 0 / 0 / 727 | 6 | 22 / 7 / 1 | 33% / 23% | 2 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 4,615 / 11,524 | 4 | 0 |
| United Cities | 645 | 20 | 16 / 0 / 4 | 3 | food 58, bmat 6.2, weapons 1.1, armour 0.6, drink 16, medicine 1.4 | 100% | 2,973 / 742 / 101 / 0 | 9 | 18 / 24 / 3 | 100% / 67% | 26 | gathering for smithy; refinery, loom, smithy, dryshed | 9,903 / 37,372 | 14 | 1 |

## Day 60 (days 31 to 60)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 635 | 20 | 19 / 0 / 4 | 2 | food 40, steel 21, bmat 3.2, weapons 8.3, armour 4.7 | 64% | 1,629 / 106 / 76 / 0 | 0 | 0 / 30 / 5 | 100% / 100% | 9 | loom, workshop, dryshed | 488 / 4,456 | 17 | 1 |
| Slave Traders | 695 | 20 | 12 / 0 / 5 | 0 | food 55, weapons 1.7, armour 0.4, drink 16, medicine 0.3 | 70% | 2,082 / 233 / 0 / 0 | 9 | 33 / 55 / 7 | 100% / 100% | 28 | refinery, loom, workshop, dryshed | 7,718 / 25,642 | 2.9 | 0 |
| Shek Kingdom | 640 | 20 | 14 / 0 / 3 | 1 | food 47, steel 8, fabric 7, weapons 3.4, armour 2.5, drink 16, medicine 0.1 | 74% | 1,391 / 41 / 2.3 / 0 | 0 | 0 / 32 / 8 | 100% / 100% | 9 | gathering for smithy; workshop, dryshed | 184 / 1,569 | 6.8 | 1 |
| Tech Hunters | 640 | 20 | 12 / 0 / 8 | 0 | food 54, weapons 2.8, armour 1, medicine 1.4 | 85% | 1,491 / 143 / 0 / 0 | 0 | 0 / 36 / 4 | 100% / 100% | 8 | gathering for workshop; mill, refinery, loom, brewery, dryshed | 2,440 / 12,795 | 6 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 5 | 0 | food 35, fabric 7.2, weapons 1.6, armour 0.4, medicine 0.1 | 57% | 186 / 591 / 0 / 0 | 0 | 0 / 22 / 3 | 100% / 100% | 11 | gathering for smithy; mill, refinery, workshop, dryshed | 4,554 / 20,662 | 2.1 | 0 |
| Swampers | 645 | 20 | 18 / 0 / 10 | 0 | food 40, fabric 18, weapons 1.3, armour 0.6 | 63% | 179 / 148 / 0 / 0 | 0 | 0 / 33 / 12 | 100% / 100% | 10 | gathering for workshop; refinery, workshop | 3,671 / 14,957 | 2.9 | 0 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 47, fabric 9 | 74% | 424 / 0 / 0 / 566 | 0 | 16 / 12 / 2 | 33% / 23% | 0 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 2,699 / 5,638 | 2.4 | 0 |
| United Cities | 695 | 20 | 16 / 0 / 3 | 0 | food 64, bmat 10, drink 16, medicine 2.6 | 90% | 2,857 / 533 / 17 / 0 | 10 | 35 / 53 / 7 | 100% / 99% | 25 | gathering for smithy; refinery, loom, smithy, dryshed | 9,207 / 33,948 | 12 | 0 |

