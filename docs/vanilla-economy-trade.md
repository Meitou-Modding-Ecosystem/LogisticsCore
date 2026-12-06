# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day times each major's food factor, starting stores (two weeks of food, building goods for the missing links and wanted kitchens) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): caravans carry goods along the roads, factions barter at their own prices and build from the chain's end down, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 645 | 20 | 18 / 0 / 4 | 2 | food 46, plating 23, bmat 4, weapons 3.9, armour 1.9, drink 0.1, medicine 1 | 98% | 1,734 / 679 / 144 / 0 | 9 | 17 / 27 / 1 | 100% / 100% | 26 | loom, workshop, dryshed | 4,526 / 21,322 | 10 | 1 |
| Slave Traders | 645 | 20 | 11 / 0 / 5 | 2 | food 40, bmat 3.9, weapons 2, armour 1, drink 16, medicine 0.9 | 98% | 2,089 / 511 / 0 / 0.3 | 9 | 17 / 28 / 0 | 100% / 82% | 26 | refinery, loom, workshop, dryshed | 6,612 / 30,053 | 7.5 | 0 |
| Shek Kingdom | 640 | 20 | 14 / 0 / 3 | 3 | food 46, plating 7.6, fabric 6.2, bmat 0.8, weapons 3.5, armour 2.4, drink 16, medicine 0.4 | 98% | 1,900 / 253 / 16 / 0 | 8 | 9 / 27 / 4 | 100% / 100% | 28 | gathering for workshop; workshop, dryshed | 1,934 / 9,812 | 8.6 | 2 |
| Tech Hunters | 640 | 20 | 13 / 0 / 5 | 4 | food 30, plating 4, weapons 3.4, armour 1.4, medicine 0.5 | 92% | 1,581 / 585 / 0 / 0 | 8 | 11 / 29 / 0 | 100% / 100% | 26 | gathering for workshop; mill, loom, brewery, dryshed | 8,120 / 34,255 | 7.2 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 4 | 0 | food 35, fabric 6.4, weapons 2.4, armour 0.9 | 89% | 798 / 754 / 0 / 1 | 5 | 11 / 12 / 2 | 100% / 64% | 10 | gathering for armoury; mill, refinery, workshop, dryshed | 9,617 / 38,143 | 4 | 1 |
| Swampers | 640 | 20 | 18 / 0 / 10 | 0 | food 41, fabric 18, bmat 0.2, weapons 1.4, armour 1 | 94% | 948 / 342 / 0 / 0 | 8 | 9 / 27 / 4 | 100% / 98% | 26 | gathering for mill; refinery, workshop | 9,219 / 37,195 | 7.1 | 1 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 46, fabric 9.1, weapons 0.5, armour 0.2 | 94% | 1,155 / 0 / 0 / 698 | 6 | 24 / 5 / 1 | 40% / 23% | 2 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 4,702 / 13,416 | 3.9 | 0 |
| United Cities | 650 | 20 | 16 / 0 / 0 | 2 | food 58, bmat 6.2, weapons 1.8, armour 1.4, drink 16, medicine 0.8 | 100% | 2,880 / 493 / 110 / 0 | 10 | 21 / 26 / 3 | 100% / 88% | 26 | gathering for workshop; refinery, loom, dryshed | 4,896 / 27,930 | 14 | 1 |

## Day 60 (days 31 to 60)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Facilities lacking | Bartered (gave / got, cats) | Caravans a day | Review changes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 645 | 20 | 18 / 0 / 5 | 2 | food 45, plating 25, bmat 3.2, weapons 8.5, armour 3.7, medicine 1 | 73% | 1,387 / 443 / 87 / 0 | 0 | 0 / 40 / 5 | 100% / 100% | 16 | gathering for brewery; loom, brewery, workshop, dryshed | 2,192 / 10,945 | 9.4 | 2 |
| Slave Traders | 690 | 20 | 11 / 0 / 3 | 0 | food 50, bmat 0.4, weapons 2.3, armour 1, drink 16, medicine 0.3 | 65% | 1,841 / 246 / 0 / 0 | 9 | 23 / 60 / 7 | 100% / 100% | 29 | gathering for workshop; refinery, loom, workshop, dryshed | 5,832 / 25,607 | 4.7 | 1 |
| Shek Kingdom | 640 | 20 | 14 / 0 / 3 | 0 | food 46, plating 8, fabric 6.2, weapons 5.5, armour 2.4, drink 16, medicine 0.4 | 72% | 1,498 / 38 / 0.6 / 0 | 0 | 0 / 32 / 8 | 100% / 100% | 7 | gathering for workshop; workshop, dryshed | 740 / 2,839 | 7.2 | 0 |
| Tech Hunters | 670 | 20 | 13 / 0 / 6 | 0 | food 56, plating 4, weapons 4, armour 0.4, medicine 0.3 | 77% | 1,819 / 138 / 0 / 0 | 6 | 10 / 56 / 4 | 100% / 100% | 28 | gathering for workshop; mill, loom, brewery, dryshed | 3,575 / 13,662 | 6.9 | 0 |
| Western Hive | 625 | 20 | 16 / 0 / 4 | 0 | food 36, fabric 7.2, weapons 1.9, armour 0.8 | 59% | 225 / 721 / 0 / 0 | 0 | 0 / 21 / 4 | 100% / 100% | 9 | gathering for armoury; mill, refinery, workshop, dryshed | 4,393 / 20,971 | 2.6 | 0 |
| Swampers | 640 | 20 | 18 / 0 / 10 | 0 | food 40, fabric 18, weapons 0.5, armour 0.1 | 64% | 160 / 114 / 0 / 0 | 0 | 0 / 27 / 13 | 100% / 100% | 9 | gathering for mill; refinery, workshop | 3,792 / 16,045 | 3.6 | 0 |
| Cannibals | 630 | 20 | 15 / 0 / 3 | 0 | food 47, fabric 9 | 73% | 430 / 0 / 0 / 539 | 0 | 17 / 10 / 3 | 40% / 23% | 0 | gathering for brewery; mill, refinery, brewery, workshop, dryshed | 2,705 / 5,591 | 2.2 | 0 |
| United Cities | 690 | 20 | 16 / 0 / 2 | 1 | food 62, bmat 10, weapons 2.3, armour 0.3, drink 16, medicine 2.4 | 87% | 2,727 / 509 / 80 / 0 | 8 | 28 / 56 / 6 | 100% / 100% | 27 | gathering for armoury; refinery, loom, armoury, dryshed | 4,308 / 24,878 | 12 | 0 |

