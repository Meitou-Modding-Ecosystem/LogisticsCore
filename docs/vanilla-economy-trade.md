# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day times each major's food factor, starting stores (two weeks of food, building goods for the missing links and wanted kitchens) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): caravans carry goods along the roads, factions barter at their own prices and build from the chain's end down, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 645 | 20 | 18 / 0 / 3 | 2 | food 47, plating 23, bmat 4.2, weapons 3.8, armour 1.9, drink 1, medicine 0.8 | 99% | 1,721 / 653 / 133 / 0 | 9 | 17 / 27 / 1 | 100% / 100% | 26 | loom, workshop, dryshed | 4,225 / 20,371 | 10 | 1 |
| Slave Traders | 645 | 20 | 11 / 0 / 4 | 2 | food 39, bmat 4.1, weapons 2, armour 1, drink 16, medicine 0.8 | 98% | 2,053 / 515 / 0 / 0.3 | 9 | 17 / 28 / 0 | 100% / 89% | 26 | refinery, loom, workshop, dryshed | 6,809 / 30,029 | 7.7 | 0 |
| Shek Kingdom | 640 | 20 | 14 / 0 / 3 | 3 | food 46, plating 7.6, fabric 6.2, bmat 1, weapons 3.6, armour 2.4, drink 16, medicine 0.4 | 99% | 1,941 / 267 / 17 / 0 | 8 | 11 / 25 / 4 | 100% / 100% | 26 | gathering for smithy; workshop, dryshed | 1,974 / 9,976 | 8.1 | 2 |
| Tech Hunters | 635 | 20 | 13 / 0 / 6 | 4 | food 31, plating 4, weapons 3.4, armour 1.4, medicine 0.4 | 94% | 1,573 / 578 / 0 / 0 | 7 | 9 / 26 / 0 | 100% / 100% | 25 | gathering for brewery; mill, loom, brewery, dryshed | 7,648 / 31,606 | 7.4 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 5 | 0 | food 35, fabric 6.7, weapons 2.3, armour 0.9 | 90% | 798 / 740 / 0 / 1 | 5 | 13 / 10 / 2 | 92% / 72% | 8 | gathering for armoury; mill, refinery, workshop, dryshed | 7,734 / 33,746 | 3.9 | 1 |
| Swampers | 640 | 20 | 18 / 0 / 10 | 0 | food 41, fabric 18, bmat 0.2, weapons 1.6, armour 1.1 | 94% | 943 / 322 / 0 / 0 | 8 | 5 / 31 / 4 | 100% / 88% | 28 | refinery, workshop | 6,099 / 30,591 | 7.1 | 0 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 46, fabric 9.1, weapons 0.5, armour 0.2 | 94% | 1,157 / 0 / 0 / 701 | 6 | 24 / 5 / 1 | 40% / 23% | 2 | mill, refinery, brewery, workshop, dryshed | 4,707 / 13,134 | 3.9 | 0 |
| United Cities | 650 | 20 | 16 / 0 / 1 | 2 | food 58, bmat 6.3, weapons 1.8, armour 1.3, drink 16, medicine 0.8 | 100% | 2,873 / 503 / 107 / 0 | 10 | 21 / 26 / 3 | 100% / 82% | 26 | refinery, loom, dryshed | 5,121 / 28,430 | 14 | 1 |

## Day 60 (days 31 to 60)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 645 | 20 | 18 / 1 / 3 | 3 | food 45, plating 25, bmat 3.5, weapons 6.3, armour 4.8, medicine 0.6 | 72% | 1,362 / 360 / 95 / 0 | 0 | 0 / 40 / 5 | 100% / 100% | 16 | loom, workshop, dryshed | 1,693 / 8,616 | 10 | 2 |
| Slave Traders | 690 | 20 | 11 / 0 / 5 | 0 | food 51, weapons 2.3, armour 1.2, drink 16, medicine 0.1 | 64% | 1,869 / 241 / 0 / 0 | 9 | 25 / 58 / 7 | 100% / 100% | 30 | refinery, loom, workshop, dryshed | 5,273 / 21,604 | 4.7 | 0 |
| Shek Kingdom | 640 | 20 | 14 / 0 / 3 | 0 | food 46, plating 8, fabric 6, bmat 0.5, weapons 5.9, armour 1.9, drink 16, medicine 0.3 | 72% | 1,519 / 26 / 0.5 / 0 | 0 | 0 / 32 / 8 | 100% / 100% | 9 | gathering for refinery; workshop, dryshed | 352 / 2,074 | 7.4 | 2 |
| Tech Hunters | 655 | 20 | 13 / 0 / 6 | 0 | food 57, plating 4, weapons 4, armour 0.1, medicine 0.4 | 81% | 1,812 / 165 / 0 / 0 | 4 | 0 / 50 / 5 | 100% / 100% | 26 | gathering for brewery; mill, loom, brewery, dryshed | 4,036 / 16,713 | 6.8 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 5 | 0 | food 36, fabric 6.6, weapons 1.9, armour 0.9 | 58% | 221 / 698 / 0 / 0 | 0 | 0 / 21 / 4 | 100% / 100% | 11 | mill, refinery, workshop, dryshed | 7,880 / 27,958 | 2.4 | 0 |
| Swampers | 640 | 20 | 19 / 0 / 10 | 1 | food 40, fabric 18, bmat 0.2, weapons 1.6, armour 0.2 | 64% | 177 / 167 / 0 / 0 | 0 | 0 / 29 / 11 | 100% / 100% | 5 | refinery, workshop | 3,336 / 24,314 | 3.9 | 1 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 46, fabric 9 | 72% | 409 / 0 / 0 / 506 | 0 | 17 / 10 / 3 | 40% / 23% | 0 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 2,695 / 5,572 | 2.1 | 1 |
| United Cities | 690 | 20 | 16 / 0 / 1 | 1 | food 62, bmat 10, weapons 2.1, armour 0.2, drink 16, medicine 3.9 | 86% | 2,666 / 552 / 64 / 0 | 8 | 27 / 57 / 6 | 100% / 100% | 25 | refinery, loom, armoury, dryshed | 4,125 / 27,425 | 12 | 1 |

