# Economy with trade, building and squads

The base game's economy ([economy.md](economy.md)) with food deposits at 40 a day times each major's food factor, starting stores (two weeks of food, building goods for the missing links and wanted kitchens) for 60 days under the runner's trade policy ([balance-runner.md](balance-runner.md)): goods ship along the roads, factions build what their chain lacks, and producing factions raise basic squads that arm with what they can afford and drill up. No raids or captures. Written by `dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out <file>`.

## Day 30 (days 1 to 30)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 630 | 20 | 19 / 0 / 1 | 2 | food 49, steel 24, fabric 7.2, bmat 3.9, weapons 3.2, armour 3.1, drink 1.3, medicine 3.5 | 94% | 2,057 / 420 / 75 / 21 | 6 | 1 / 28 / 1 | 100% / 100% | 27 |  |
| Slave Traders | 650 | 20 | 12 / 0 / 5 | 3 | food 48, weapons 2.3, armour 1.8, drink 16, medicine 2 | 91% | 2,203 / 456 / 0 / 23 | 10 | 20 / 29 / 1 | 100% / 100% | 28 | gathering for loom; loom |
| Shek Kingdom | 630 | 20 | 13 / 0 / 2 | 1 | food 45, steel 8, fabric 6.6, weapons 2.7, armour 2.7, drink 10, medicine 1.3 | 91% | 1,495 / 137 / 11 / 9.4 | 6 | 0 / 27 / 3 | 100% / 100% | 28 |  |
| Tech Hunters | 635 | 20 | 9 / 0 / 4 | 1 | food 24, weapons 3.6, armour 3.6, medicine 2.1 | 84% | 680 / 932 / 0 / 28 | 7 | 3 / 31 / 1 | 100% / 100% | 28 | gathering for kitchen; refinery, mill, loom, brewery |
| Western Hive | 635 | 20 | 18 / 0 / 6 | 2 | food 37, fabric 9.5, bmat 1, weapons 0.4, armour 0.4, medicine 1.6 | 94% | 497 / 1,266 / 0 / 22 | 7 | 5 / 28 / 2 | 100% / 100% | 27 |  |
| Swampers | 635 | 20 | 18 / 0 / 10 | 0 | food 40, fabric 24, weapons 0.7, armour 0.4 | 89% | 376 / 204 / 0 / 11 | 7 | 4 / 27 / 4 | 100% / 100% | 28 | gathering for refinery; refinery |
| Cannibals | 650 | 20 | 15 / 0 / 1 | 0 | food 56, fabric 36, weapons 1.1, armour 0.6, medicine 1.5 | 100% | 640 / 0 / 0 / 1,744 | 10 | 20 / 27 / 3 | 100% / 80% | 26 | gathering for refinery; refinery, mill, brewery |
| United Cities | 650 | 20 | 16 / 0 / 2 | 2 | food 55, bmat 7.4, weapons 1.7, armour 1.3, drink 16, medicine 2.4 | 96% | 2,566 / 729 / 60 / 19 | 10 | 21 / 27 / 2 | 100% / 100% | 26 | gathering for loom; loom |

## Day 60 (days 31 to 60)

| Faction | Fed people | Slots | Facilities (working / building / idle) | Built | Made a day | Food eaten | Received (own / friendly / carried / smuggled) | Squads raised | Levies (recruit / veteran / elite) | Armed / armoured | Veterans bought | Chain links missing |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The Holy Nation | 630 | 20 | 19 / 0 / 2 | 0 | food 46, steel 24, fabric 5, bmat 1.8, weapons 2.7, armour 3.7, medicine 2.7 | 73% | 1,564 / 85 / 29 / 0 | 0 | 0 / 24 / 6 | 100% / 100% | 1 |  |
| Slave Traders | 700 | 20 | 12 / 0 / 5 | 0 | food 60, weapons 2.8, armour 2.2, drink 16, medicine 2.4 | 76% | 2,667 / 371 / 0 / 0 | 10 | 31 / 62 / 7 | 100% / 100% | 30 | gathering for loom; loom |
| Shek Kingdom | 630 | 20 | 13 / 0 / 2 | 0 | food 45, steel 8, fabric 7.7, weapons 3.1, armour 3.1, drink 10, medicine 2.7 | 71% | 1,365 / 163 / 2.8 / 0 | 0 | 0 / 23 / 7 | 100% / 100% | 0 |  |
| Tech Hunters | 635 | 20 | 9 / 0 / 4 | 0 | food 30, weapons 4, armour 4, medicine 3 | 48% | 587 / 656 / 0 / 0 | 0 | 0 / 31 / 4 | 100% / 100% | 2 | gathering for kitchen; refinery, mill, loom, brewery |
| Western Hive | 635 | 20 | 18 / 0 / 6 | 0 | food 38, fabric 10, medicine 2.3 | 64% | 329 / 962 / 0 / 0 | 0 | 0 / 24 / 11 | 100% / 100% | 5 |  |
| Swampers | 635 | 20 | 18 / 0 / 10 | 0 | food 40, fabric 24 | 65% | 143 / 62 / 0 / 0 | 0 | 0 / 27 / 8 | 100% / 100% | 4 | gathering for refinery; refinery |
| Cannibals | 650 | 20 | 15 / 0 / 1 | 0 | food 60, fabric 30, weapons 0.6, armour 0.1, medicine 2 | 93% | 675 / 0 / 0 / 1,282 | 0 | 0 / 45 / 5 | 100% / 100% | 18 | gathering for refinery; refinery, mill, brewery |
| United Cities | 665 | 20 | 16 / 0 / 1 | 0 | food 60, bmat 10, weapons 2, armour 1.9, drink 16, medicine 2.9 | 88% | 2,704 / 819 / 71 / 0 | 3 | 3 / 55 / 7 | 100% / 100% | 30 | gathering for loom; loom |

