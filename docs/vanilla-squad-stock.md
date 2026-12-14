# Vanilla squad stock

The base game's squad types and starting stock as Logistics Core seeds them ([squad-stock.md](squad-stock.md)). Written by `dotnet run --project LogisticsRunner -- stock --out <file>`.

## Squad types

961 squad types: 35 measured, 926 estimated, 0 set by mods; 69 have no members (shop or building templates).

## Measured templates against the stats estimate

Calibration: the stats estimate x 1.32 (geometric mean of measured / stats over the uncapped measured templates; stats include the race factor).

Left out: Anti slaver base attack weak (crossbows: the arena lines melee squads up 40 apart, which favours ranged squads; 20 times the next patrol); it is estimated.

| Squad | Heads | Measured per head | Stats estimate | Calibrated estimate | Calibrated / measured | Base tier | Cats per head |
| --- | --- | --- | --- | --- | --- | --- | --- |
| swamp-gate-guards | 7 | 4,394 | 1,133 | 1,499 | 0.34 | Elite | 4,087 |
| empire-gate-guard | 8 | 3,081 | 840 | 1,112 | 0.36 | Elite | 2,865 |
| crab-infestation | 12 | 2,846 | 339 | 448 | 0.16 | Elite | 2,647 |
| Shek Kingdom: Shek Patrol | 8 | 2,089 | 641 | 849 | 0.41 | Elite | 1,942 |
| police-station-tower | 13 | 1,297 | 722 | 956 | 0.74 | Elite | 1,206 |
| barracks-uc | 21 | 1,127 | 682 | 903 | 0.80 | Elite | 1,048 |
| holy-guards | 13 | 1,121 | 706 | 934 | 0.83 | Elite | 1,042 |
| Southern Hive: south hive patrol | 9 | 1,012 | 547 | 723 | 0.71 | Elite | 941 |
| Western Hive: hive soldiers campaign | 9 | 1,012 | 455 | 602 | 0.59 | Elite | 941 |
| drifters | 5 | 825 | 612 | 810 | 0.98 | Veteran | 768 |
| krals-chosen | 6 | 825 | 421 | 557 | 0.67 | Veteran | 767 |
| skin-house | 10 | 682 | 670 | 887 | 1.30 | Veteran | 634 |
| United Cities: Empire army | 11 | 648 | 605 | 801 | 1.24 | Veteran | 602 |
| holy-gate-guards | 9 | 514 | 425 | 563 | 1.09 | Veteran | 478 |
| error-police-library-hidden | 12 | 490 | 899 | 1,190 | 2.43 | Veteran | 456 |
| thieves-guild | 8 | 458 | 381 | 504 | 1.10 | Veteran | 426 |
| Reavers: reaver patrol | 6 | 454 | 463 | 613 | 1.35 | Veteran | 422 |
| Flotsam Ninjas: flotsam patrol | 7 | 435 | 487 | 645 | 1.48 | Veteran | 405 |
| reaver-residents-camp | 6 | 428 | 388 | 514 | 1.20 | Veteran | 398 |
| Holy Nation: Holy Army Patrol | 14 | 378 | 398 | 527 | 1.39 | Recruit | 352 |
| Mercenary patrol | 6 | 357 | 371 | 491 | 1.38 | Recruit | 332 |
| south-hive-workers-guards | 5 | 311 | 137 | 181 | 0.58 | Recruit | 289 |
| work-camp-gate-guard | 5 | 270 | 270 | 357 | 1.32 | Recruit | 251 |
| Swamp Ninjas: genins | 8 | 270 | 230 | 304 | 1.13 | Recruit | 251 |
| Slave Traders: slaver town guard patrol | 14 | 231 | 270 | 357 | 1.55 | Recruit | 215 |
| south-hive-workers-solo | 10 | 201 | 137 | 181 | 0.90 | Recruit | 187 |
| library-canyon-spiders | 10 | 172 | 425 | 563 | 3.27 | Recruit | 160 |
| hive-workers | 13 | 169 | 89 | 117 | 0.69 | Recruit | 157 |
| cannibal-home-guards | 12 | 162 | 151 | 200 | 1.24 | Recruit | 151 |
| gurgler-town-squad | 5 | 160 | 173 | 229 | 1.44 | Recruit | 148 |
| manhunter-barracks | 11 | 156 | 179 | 237 | 1.52 | Recruit | 145 |
| Cannibals: Cannibal raid 1 | 15 | 147 | 142 | 188 | 1.27 | Recruit | 137 |
| Dust Bandits: Dust Bandit squad | 10 | 121 | 144 | 191 | 1.58 | Recruit | 112 |
| fogmen | 14 | 79 | 76 | 100 | 1.26 | Recruit | 74 |
| cannibal-scrawny | 22 | 61 | 104 | 138 | 2.25 | Recruit | 57 |

## Starting stock by faction

| Faction | Nodes | People | Points | Cats | Maintenance (cats/week) | Largest squad types (people) |
| --- | --- | --- | --- | --- | --- | --- |
| United Cities | 18 | 1099 | 1,544,351 | 1,436,246 | 226,650 | Empire Gate guard (304), Police Station Tower (117), Barracks UC (105), Shop weapons Crossbow (54), tengus palace (22) |
| Second Empire | 43 | 1330 | 662,729 | 616,338 | 145,800 | error police- library hidden (792), crab infestation (48), library canyon spiders (440), ash dome 4 (16), ash dome 1 (16) |
| The Holy Nation | 25 | 1124 | 650,899 | 605,336 | 141,450 | Holy Guards (182), Holy Gate Guards (153), Holy Army Patrol (84), Holy Mines Boss (35), Holy Lord Phoenix (16) |
| Swampers | 5 | 166 | 499,632 | 464,658 | 40,200 | swamp gate guards (105), Swamper Grayflayer (12), hound hq (8), blsh casino guy (12), Swamper Blackshifter (5) |
| Shek Kingdom | 6 | 210 | 232,775 | 216,480 | 48,300 | Shek Town Guard (52), Shek fortress (42), Shek Gate Guards (35), shek HQ (7), Adventurer Mechanical Shop (12) |
| Tech Hunters | 12 | 236 | 212,235 | 197,379 | 46,350 | adventurer gate guards (36), Police Station Tower (26), Adventurer Mechanical Shop (36), Tech Hunter HQ (18), Shop Crossbow Adv (12) |
| Southern Hive | 6 | 382 | 187,208 | 174,103 | 25,200 | south hive guards (72), lost armoury -south hive (24), south hive workers (w/ guards) (100), south hive workers solo (150), Hive Queen south (12) |
| Western Hive | 11 | 681 | 178,606 | 166,103 | 21,150 | hive workers (468), hive trader (44), hive trader robotics (44), hive soldiers (45), hive factory (72) |
| Slave Traders | 8 | 278 | 147,433 | 137,112 | 34,200 | Work Camp Gate Guard (95), Slaver Shop (36), Slaver Shop w/ workers (36), noble slave boss/ wada (9), noble slave boss/ grand (9) |
| Ancient Ruins | 25 | 127 | 138,469 | 128,776 | 31,350 | Ancient Lab n.3 (30), error code (26), Ancient Lab n.2 AI cores (20), skeleton workshop (18), Ancient Lab n.4 spiders (15) |
| Skeletons | 3 | 35 | 136,867 | 127,286 | 10,350 | default skeleton town (16), armour king (6), Robotics shop (black desert) (5), Skeleton Armory (4), skeleton city bar (2) |
| Mongrel | 1 | 129 | 122,136 | 113,586 | 25,050 | Shinobi Gate Guards (26), Shinobi Guards (19), Mongrel HQ (13), Civilian mongrel (25), Shop Crossbow Adv (4) |
| Skin Bandits | 3 | 169 | 120,137 | 111,728 | 25,350 | skin house (150), skin bandit HQ (19) |
| Crabs | 1 | 36 | 102,455 | 95,283 | 10,800 | crab infestation (36) |
| Cannibals | 8 | 831 | 100,294 | 93,273 | 450 | Cannibal home guards (312), Cannibal scrawny (374), cannibal stormhouse ruin (48), Cannibal raid 1 (60), Cannibal lab (31) |
| Reavers | 4 | 200 | 96,010 | 89,289 | 30,000 | Reaver residents (camp) (144), Reaver residents (camp) HQ (27), reaver HQ (17), Reaver gate guard (12) |
| Second Empire Exile | 1 | 121 | 72,651 | 67,566 | 18,300 | ash dome mob (120), cat lon (1) |
| Fisher | 1 | 60 | 71,411 | 66,412 | 18,000 | cheat police (60) |
| Traders Guild | 1 | 44 | 60,873 | 56,612 | 11,550 | Empire Gate guard (8), Barracks UC (21), bank (5), traders guild HQ (4), Big General Storage (3) |
| Crab Raiders | 3 | 96 | 54,885 | 51,043 | 8,400 | crab raider hq (17), crab gate guard (21), Crab Man Shop (21), crab raider smithy shop (9), crab worker (18) |
| Deadcat | 7 | 110 | 54,078 | 50,292 | 6,000 | skin house raid ruin- no peeler (30), deadcat civilian (52), skin house raid ruin (10), deadcat fish shop (8), Farmer Camp Suspicious (6) |
| Skeleton Bandits | 1 | 45 | 48,608 | 45,206 | 13,500 | skelebandit residents (24), skelebandit HQ (21) |
| Anti-Slavers | 1 | 26 | 45,605 | 42,412 | 6,600 | tinfist hq (10), Shop Crossbow Adv (4), super adventure shop (4), anti slaver recruits (5), Adventurer Waystation Bar (2) |
| Cannibal Hunters | 1 | 56 | 45,081 | 41,926 | 10,650 | Barracks cannibal hunters (36), Cannibal hunter hq (15), cannibal hunter gate guard (5) |
| Hounds | 1 | 24 | 44,513 | 41,397 | 4,350 | swamp gate guards (7), hounds town home (15), swamper fish and drugs (1), deadcat mini travel shop swamp (1) |
| Stone Rats | 1 | 21 | 36,868 | 34,288 | 3,900 | swamp gate guards (7), Swamper Stone Rat HQ (12), deadcat mini travel shop (1), swamper fish and drugs (1) |
| Nomads | 2 | 92 | 35,974 | 33,456 | 0 | Nomad town resident (72), Town Merchant Nomad shop (18), Cornelius (2) |
| Flotsam Ninjas | 1 | 42 | 21,344 | 19,850 | 3,150 | flotsam hq (4), flotsam refuge (15), Flotsam Gate Guard (6), flotsam military armoury (6), Civilian mongrel (5) |
| Fishmen | 2 | 105 | 19,116 | 17,778 | 0 | Gurgler town squad (75), Gurgler boss squad (30) |
| Manhunters | 1 | 114 | 18,105 | 16,838 | 0 | manhunter barracks (110), manhunter boss (4) |
| Old Machines | 1 | 16 | 17,528 | 16,301 | 4,800 | spider factory (16) |
| Rebel Farmers | 1 | 53 | 12,402 | 11,534 | 0 | rebel farmer HQ (15), rebel farmer hideout (25), rebel farmer barracks (10), rebel farmer gate guard (3) |
| Kral's Chosen | 1 | 20 | 11,627 | 10,813 | 3,000 | krals chosen HQ (11), krals chosen base (6), krals chosen gate guard (3) |
| Holy Nation Outlaws | 1 | 26 | 10,401 | 9,673 | 1,800 | Thieves Guild (8), hub squatters (14), Bar blackmarket (4) |
| The Gorrillo Bandits | 1 | 21 | 7,852 | 7,303 | 0 | Gorillo boss squad (21) |
| Preacher Cult | 1 | 27 | 6,638 | 6,173 | 0 | Preacher HQ (9), Preacher village 2 (8), Preacher gate guards (5), Preacher village 1 (5) |
| Thrall Masters | 1 | 22 | 6,427 | 5,977 | 0 | tower of abuse (22) |
| Blackshifters | 1 | 5 | 6,293 | 5,852 | 1,500 | Drug farm (5) |
| Fogmen | 1 | 45 | 5,784 | 5,379 | 0 | Fog hive ruins (40), Fog prince ruins (5) |
| Berserkers | 1 | 8 | 5,417 | 5,037 | 1,200 | hub squatters copy berserker (8) |
| Skeleton Legion | 1 | 7 | 4,945 | 4,599 | 1,050 | Sniper Tower II (7) |
| Scavengers | 1 | 13 | 4,224 | 3,928 | 0 | old control tower (13) |
| United Heroes League | 1 | 8 | 1,293 | 1,202 | 0 | UC town racists fort (8) |

