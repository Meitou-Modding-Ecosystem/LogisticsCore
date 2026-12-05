# Vanilla economy

The base game's economy as Logistics Core seeds it ([economy.md](economy.md)), then 30 days with no goods moved between nodes and no raids. Written by `dotnet run --project LogisticsRunner -- economy --days 30 --out <file>`.

## Deposit table

35 town names, 57 nodes with deposits. Every name matched a town.

## Seeded by faction

| Faction | Nodes | Slots | Deposits (units/day) | Facilities |
| --- | --- | --- | --- | --- |
| The Holy Nation | 17 | 20 | fibre 36, grain 92.4, iron 24, stone 4 | armoury 1, clinic 1, kitchen 7, mill 1, refinery 6, smithy 1 |
| Western Hive | 11 | 20 | fibre 6, produce 72 | armoury 1, brewery 2, clinic 1, kitchen 10, loom 1, smithy 1 |
| United Cities | 11 | 20 | copper 20, fibre 6, grain 120, produce 60, stone 4 | armoury 1, brewery 2, clinic 1, kitchen 3, mill 1, smithy 1, workshop 5 |
| Slave Traders | 8 | 20 | fibre 12, grain 152, stone 8 | armoury 1, brewery 2, clinic 1, kitchen 2, mill 2, smithy 1 |
| Tech Hunters | 8 | 20 | meat 68, salvage 16 | armoury 1, clinic 1, kitchen 1, smithy 1, workshop 4 |
| Shek Kingdom | 7 | 20 | fibre 6, grain 80, iron 8, meat 40, stone 4 | armoury 1, brewery 2, clinic 1, kitchen 3, loom 1, mill 1, refinery 2, smithy 1 |
| Cannibals | 7 | 20 | fibre 30, meat 22.4 | armoury 1, clinic 1, kitchen 7, loom 5, smithy 1 |
| Swampers | 6 | 20 | grain 80, hemp 24, stone 4 | armoury 1, brewery 4, clinic 1, dryshed 2, kitchen 4, loom 4, mill 1, smithy 1 |

## After 30 days

| Faction | Made (units/day) | Stock worth (cats) | Idle the whole run |
| --- | --- | --- | --- |
| The Holy Nation | food 46.2, steel 24 | 41,220 | armoury 1, clinic 1, mill 1, smithy 1 |
| Western Hive | fabric 5.2, food 28.8 | 11,880 | armoury 1, brewery 2, clinic 1, smithy 1 |
| United Cities | bmat 4, drink 16, food 45 | 38,340 | armoury 1, clinic 1, smithy 1, workshop 5 |
| Slave Traders | drink 16, food 30 | 30,720 | armoury 1, clinic 1, mill 2, smithy 1 |
| Tech Hunters | food 15 | 23,640 | armoury 1, clinic 1, smithy 1, workshop 4 |
| Shek Kingdom | drink 10, fabric 5.2, food 45, steel 8 | 36,300 | armoury 1, clinic 1, mill 1, smithy 1 |
| Cannibals | fabric 26, food 22.4 | 22,920 | armoury 1, clinic 1, smithy 1 |
| Swampers | fabric 20.8, food 40, hashish 0.8 | 26,568 | armoury 1, brewery 4, clinic 1, mill 1, smithy 1 |

