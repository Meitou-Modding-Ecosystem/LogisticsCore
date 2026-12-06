# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day times each major's food factor, starting stores (two weeks of food, building goods for the missing links and wanted kitchens) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): caravans carry goods along the roads, factions barter at their own prices and build from the chain's end down, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 635 | 20 | 17 / 1 / 1 | 3 | food 41, plating 23, bmat 4.2, weapons 4, armour 2.3, drink 0.2, medicine 0.1 | 94% | 2,217 / 386 / 121 / 0 | 7 | 10 / 24 / 1 | 100% / 100% | 23 | gathering for brewery; loom, workshop, dryshed | 3,836 / 14,758 | 19 | 2 |
| Slave Traders | 650 | 20 | 11 / 1 / 5 | 3 | food 43, bmat 3.5, weapons 1.8, armour 0.6, drink 16, medicine 0.3 | 97% | 2,255 / 492 / 0 / 0 | 10 | 22 / 27 / 1 | 100% / 94% | 27 | refinery, loom, workshop, dryshed | 7,100 / 32,333 | 7.4 | 1 |
| Shek Kingdom | 645 | 20 | 13 / 0 / 3 | 1 | food 45, plating 8, fabric 6.6, bmat 0.1, weapons 2.8, armour 2.3, drink 16, medicine 0.1 | 99% | 1,943 / 215 / 18 / 0 | 9 | 15 / 27 / 3 | 100% / 100% | 27 | gathering for kitchen; workshop, dryshed | 1,519 / 6,142 | 8.2 | 0 |
| Tech Hunters | 640 | 20 | 12 / 0 / 5 | 4 | food 35, weapons 2.5, armour 1.6, medicine 0.2 | 97% | 1,603 / 561 / 0 / 0 | 8 | 8 / 31 / 1 | 100% / 100% | 25 | gathering for workshop; mill, refinery, loom, brewery, dryshed | 10,275 / 35,192 | 7 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 5 | 0 | food 36, fabric 6.4, weapons 1.5, armour 0.6, medicine 0.3 | 92% | 872 / 769 / 0 / 1 | 5 | 15 / 8 / 2 | 100% / 16% | 7 | gathering for smithy; mill, refinery, workshop, dryshed | 6,720 / 29,535 | 3.9 | 1 |
| Swampers | 640 | 20 | 18 / 0 / 8 | 0 | food 42, fabric 18, weapons 1.6, armour 1.2, drink 0.4 | 95% | 988 / 314 / 0 / 0 | 8 | 10 / 26 / 4 | 100% / 78% | 28 | gathering for workshop; refinery, workshop | 6,590 / 30,234 | 6.7 | 1 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 48, fabric 9.5, weapons 0.4, armour 0.2 | 96% | 1,248 / 0 / 0 / 734 | 6 | 21 / 8 / 1 | 33% / 23% | 2 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 4,614 / 11,610 | 4.1 | 0 |
| United Cities | 650 | 20 | 16 / 0 / 2 | 3 | food 58, bmat 6.5, weapons 1.1, armour 0.7, drink 16, medicine 1.4 | 100% | 2,925 / 771 / 110 / 0 | 10 | 21 / 27 / 2 | 96% / 66% | 26 | gathering for smithy; refinery, loom, smithy, dryshed | 10,485 / 39,791 | 14 | 1 |

## Day 60 (days 31 to 60)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 635 | 20 | 18 / 0 / 2 | 0 | food 41, plating 24, bmat 2.6, weapons 7.7, armour 3.8, medicine 0.1 | 66% | 1,801 / 125 / 47 / 0 | 0 | 0 / 28 / 7 | 100% / 100% | 10 | gathering for brewery; loom, brewery, dryshed | 711 / 3,774 | 17 | 0 |
| Slave Traders | 690 | 20 | 12 / 0 / 3 | 0 | food 54, weapons 2.3, armour 1, drink 16, medicine 0.3 | 71% | 2,078 / 246 / 0 / 0 | 8 | 23 / 60 / 7 | 100% / 100% | 30 | refinery, loom, workshop, dryshed | 4,858 / 19,547 | 3 | 0 |
| Shek Kingdom | 645 | 20 | 14 / 0 / 3 | 1 | food 47, plating 8, fabric 6.7, weapons 2.9, armour 2.9, drink 16 | 73% | 1,388 / 32 / 0 / 0 | 0 | 0 / 37 / 8 | 100% / 100% | 13 | gathering for smithy; workshop, dryshed | 198 / 1,581 | 6.8 | 1 |
| Tech Hunters | 640 | 20 | 12 / 0 / 7 | 0 | food 55, weapons 3, armour 1.1, medicine 1.7 | 86% | 1,441 / 192 / 0 / 0 | 0 | 0 / 33 / 7 | 100% / 100% | 8 | gathering for workshop; mill, refinery, loom, brewery, dryshed | 2,468 / 13,408 | 5.8 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 4 | 0 | food 36, fabric 7.2, weapons 2.8, armour 0.4 | 58% | 209 / 701 / 0 / 0 | 0 | 0 / 21 / 4 | 100% / 100% | 12 | gathering for smithy; mill, refinery, workshop, dryshed | 5,462 / 23,452 | 2.1 | 0 |
| Swampers | 640 | 20 | 18 / 0 / 8 | 0 | food 40, fabric 18, weapons 2.9, armour 0.6 | 64% | 210 / 180 / 0 / 0 | 0 | 0 / 29 / 11 | 100% / 100% | 10 | gathering for workshop; refinery, workshop | 3,553 / 19,154 | 4.1 | 0 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 46, fabric 9 | 74% | 426 / 0 / 0 / 560 | 0 | 19 / 9 / 2 | 33% / 23% | 0 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 2,699 / 5,729 | 2.4 | 0 |
| United Cities | 690 | 20 | 16 / 0 / 1 | 0 | food 63, bmat 9.9, armour 0.3, drink 16, medicine 2.5 | 89% | 2,811 / 528 / 17 / 0 | 8 | 32 / 53 / 5 | 100% / 100% | 24 | gathering for smithy; refinery, loom, smithy, dryshed | 8,879 / 29,011 | 12 | 0 |

