# Vanilla squad stock

The base game's squad types and starting stock as Logistics Core seeds them ([squad-stock.md](squad-stock.md)). Written by `dotnet run --project LogisticsRunner -- stock --out <file>`.

## Squad types

961 squad types: 16 measured, 945 estimated, 0 set by mods; 69 have no members (shop or building templates).

## Measured patrols against the stats estimate

Calibration: the stats estimate x 1.42 (geometric mean of measured / stats over the uncapped measured patrols).

| Patrol | Heads | Measured per head | Stats estimate | Calibrated estimate | Calibrated / measured | Base tier | Cats per head |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Tech Hunters: Drifter squad | 5 | 1,607 | 612 | 868 | 0.54 | Elite | 1,125 |
| Kral's Chosen | 6 | 1,359 | 355 | 503 | 0.37 | Elite | 951 |
| Shek Kingdom: Shek Patrol | 8 | > 750 | 541 | 767 | 1.02 | Veteran | 537 |
| Reavers: reaver patrol | 6 | 691 | 463 | 657 | 0.95 | Veteran | 484 |
| Southern Hive: south hive patrol | 9 | > 667 | 453 | 642 | 0.96 | Veteran | 467 |
| Western Hive: hive soldiers campaign | 9 | > 667 | 425 | 604 | 0.91 | Veteran | 467 |
| Anti-Slavers: base attack weak | 10 | > 600 | 645 | 915 | 1.53 | Veteran | 641 |
| Holy Nation: Holy Army Patrol | 14 | 573 | 398 | 565 | 0.99 | Veteran | 401 |
| United Cities: Empire army | 11 | > 545 | 605 | 859 | 1.57 | Veteran | 601 |
| Mercenary patrol | 6 | 462 | 371 | 527 | 1.14 | Veteran | 324 |
| Flotsam Ninjas: flotsam patrol | 7 | 437 | 487 | 692 | 1.58 | Veteran | 306 |
| Swamp Ninjas: genins | 8 | 371 | 230 | 326 | 0.88 | Recruit | 259 |
| Slave Traders: slaver town guard patrol | 14 | 320 | 270 | 383 | 1.20 | Recruit | 224 |
| Cannibals: Cannibal raid 1 | 15 | 229 | 150 | 212 | 0.93 | Recruit | 160 |
| Dust Bandits: Dust Bandit squad | 10 | 144 | 144 | 204 | 1.42 | Recruit | 101 |
| Fogmen: Fog hive roaming squad | 14 | 91 | 137 | 194 | 2.13 | Recruit | 64 |

## Starting stock by faction

| Faction | Nodes | People | Points | Cats | Maintenance (cats/week) | Largest squad types (people) |
| --- | --- | --- | --- | --- | --- | --- |
| United Cities | 18 | 1099 | 949,322 | 664,525 | 227,250 | Empire Gate guard (304), Police Station Tower (117), Barracks UC (105), Shop weapons Crossbow (54), tengus palace (22) |
| Second Empire | 43 | 1330 | 736,063 | 515,244 | 204,600 | error police- library hidden (792), library canyon spiders (440), crab infestation (48), ash dome 4 (16), ash dome 1 (16) |
| The Holy Nation | 25 | 1124 | 683,491 | 478,443 | 154,050 | Holy Guards (182), Holy Gate Guards (153), Holy Army Patrol (84), Holy Mines Boss (35), Holy Lord Phoenix (16) |
| Tech Hunters | 12 | 236 | 218,105 | 152,673 | 52,200 | adventurer gate guards (36), Adventurer Mechanical Shop (36), Police Station Tower (26), Tech Hunter HQ (18), Shop Crossbow Adv (12) |
| Shek Kingdom | 6 | 210 | 216,670 | 151,669 | 49,200 | Shek Town Guard (52), Shek fortress (42), Shek Gate Guards (35), shek HQ (7), Adventurer Mechanical Shop (12) |
| Swampers | 5 | 166 | 207,952 | 145,566 | 40,200 | swamp gate guards (105), hound hq (8), blsh casino guy (12), Swamper Grayflayer (12), Swamper Blackshifter (5) |
| Western Hive | 11 | 681 | 177,701 | 124,391 | 21,150 | hive workers (468), hive trader (44), hive trader robotics (44), hive soldiers (45), hive factory (72) |
| Slave Traders | 8 | 278 | 167,112 | 116,978 | 34,200 | Work Camp Gate Guard (95), Slaver Shop (36), Slaver Shop w/ workers (36), noble slave farm boss/ ren (9), noble slave boss/ wada (9) |
| Skin Bandits | 3 | 169 | 161,947 | 113,363 | 28,200 | skin house (150), skin bandit HQ (19) |
| Cannibals | 8 | 831 | 159,874 | 111,912 | 900 | Cannibal home guards (312), Cannibal scrawny (374), Cannibal raid 1 (60), cannibal stormhouse ruin (48), Cannibal lab (31) |
| Southern Hive | 6 | 382 | 158,431 | 110,902 | 25,200 | south hive guards (72), south hive workers solo (150), lost armoury -south hive (24), Hive Queen south (12), south hive workers (w/ guards) (100) |
| Mongrel | 1 | 129 | 128,322 | 89,825 | 21,000 | Shinobi Gate Guards (26), Shinobi Guards (19), Mongrel HQ (13), Civilian mongrel (25), Shop Crossbow Adv (4) |
| Ancient Ruins | 25 | 127 | 117,667 | 82,367 | 27,450 | Ancient Lab n.3 (30), Ancient Lab n.2 AI cores (20), error code (26), skeleton workshop (18), Ancient Lab n.4 spiders (15) |
| Reavers | 4 | 200 | 115,799 | 81,060 | 30,000 | Reaver residents (camp) (144), Reaver residents (camp) HQ (27), reaver HQ (17), Reaver gate guard (12) |
| Second Empire Exile | 1 | 121 | 77,907 | 54,535 | 18,300 | ash dome mob (120), cat lon (1) |
| Crab Raiders | 3 | 96 | 58,855 | 41,199 | 14,100 | crab raider hq (17), crab gate guard (21), Crab Man Shop (21), crab raider smithy shop (9), crab worker (18) |
| Deadcat | 7 | 110 | 57,990 | 40,593 | 6,000 | skin house raid ruin- no peeler (30), deadcat civilian (52), skin house raid ruin (10), deadcat fish shop (8), Farmer Camp Suspicious (6) |
| Skeletons | 3 | 35 | 57,889 | 40,522 | 10,200 | default skeleton town (16), armour king (6), Robotics shop (black desert) (5), Skeleton Armory (4), skeleton city bar (2) |
| Skeleton Bandits | 1 | 45 | 52,125 | 36,487 | 13,500 | skelebandit residents (24), skelebandit HQ (21) |
| Cannibal Hunters | 1 | 56 | 48,343 | 33,840 | 10,650 | Barracks cannibal hunters (36), Cannibal hunter hq (15), cannibal hunter gate guard (5) |
| Traders Guild | 1 | 44 | 43,367 | 30,357 | 11,550 | Barracks UC (21), Empire Gate guard (8), bank (5), traders guild HQ (4), Big General Storage (3) |
| Nomads | 2 | 92 | 38,597 | 27,018 | 10,800 | Nomad town resident (72), Town Merchant Nomad shop (18), Cornelius (2) |
| Anti-Slavers | 1 | 26 | 36,662 | 25,664 | 6,600 | tinfist hq (10), Shop Crossbow Adv (4), super adventure shop (4), anti slaver recruits (5), Adventurer Waystation Bar (2) |
| Manhunters | 1 | 114 | 29,017 | 20,312 | 0 | manhunter barracks (110), manhunter boss (4) |
| Fisher | 1 | 60 | 28,853 | 20,197 | 9,000 | cheat police (60) |
| Fishmen | 2 | 105 | 26,108 | 18,276 | 0 | Gurgler town squad (75), Gurgler boss squad (30) |
| Hounds | 1 | 24 | 26,004 | 18,203 | 4,350 | hounds town home (15), swamp gate guards (7), swamper fish and drugs (1), deadcat mini travel shop swamp (1) |
| Flotsam Ninjas | 1 | 42 | 22,412 | 15,688 | 2,100 | flotsam hq (4), flotsam refuge (15), Flotsam Gate Guard (6), flotsam military armoury (6), Civilian mongrel (5) |
| Old Machines | 1 | 16 | 18,796 | 13,158 | 4,800 | spider factory (16) |
| Stone Rats | 1 | 21 | 17,546 | 12,282 | 3,900 | swamp gate guards (7), Swamper Stone Rat HQ (12), deadcat mini travel shop (1), swamper fish and drugs (1) |
| Crabs | 1 | 36 | 17,312 | 12,118 | 5,400 | crab infestation (36) |
| Rebel Farmers | 1 | 53 | 13,299 | 9,309 | 0 | rebel farmer HQ (15), rebel farmer hideout (25), rebel farmer barracks (10), rebel farmer gate guard (3) |
| Holy Nation Outlaws | 1 | 26 | 11,549 | 8,084 | 1,800 | Thieves Guild (8), hub squatters (14), Bar blackmarket (4) |
| Kral's Chosen | 1 | 20 | 10,513 | 7,359 | 3,000 | krals chosen HQ (11), krals chosen base (6), krals chosen gate guard (3) |
| Fogmen | 1 | 45 | 9,667 | 6,767 | 0 | Fog hive ruins (40), Fog prince ruins (5) |
| The Gorrillo Bandits | 1 | 21 | 8,421 | 5,894 | 0 | Gorillo boss squad (21) |
| Preacher Cult | 1 | 27 | 7,197 | 5,038 | 0 | Preacher HQ (9), Preacher village 2 (8), Preacher gate guards (5), Preacher village 1 (5) |
| Thrall Masters | 1 | 22 | 6,892 | 4,825 | 0 | tower of abuse (22) |
| Blackshifters | 1 | 5 | 6,748 | 4,724 | 1,500 | Drug farm (5) |
| Berserkers | 1 | 8 | 5,808 | 4,066 | 1,200 | hub squatters copy berserker (8) |
| Skeleton Legion | 1 | 7 | 5,303 | 3,712 | 1,050 | Sniper Tower II (7) |
| Scavengers | 1 | 13 | 4,590 | 3,213 | 0 | old control tower (13) |
| United Heroes League | 1 | 8 | 1,386 | 970 | 0 | UC town racists fort (8) |

