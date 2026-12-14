# Vanilla economy

The base game's economy as Logistics Core seeds it ([economy.md](economy.md)), then 30 days with no goods moved between nodes and no raids. Written by `dotnet run --project LogisticsRunner -- economy --days 30 --out <file>`.

## Deposit table

35 town records, 57 nodes with deposits. Every record matched a placed town.

## Seeded by faction

| Faction | Nodes | Slots | Deposits (units/day) | Facilities |
| --- | --- | --- | --- | --- |
| The Holy Nation | 17 | 20 | grain 78.4, iron 24, stone 4 | armoury 1, clinic 1, kitchen 7, mill 1, refinery 6, smithy 1 |
| Western Hive | 11 | 20 | fibre 6, produce 76 | armoury 1, brewery 2, clinic 1, kitchen 10, loom 1, smithy 1 |
| United Cities | 11 | 20 | copper 20, fibre 6, grain 120, produce 60, stone 4 | armoury 1, brewery 2, clinic 1, kitchen 3, mill 1, smithy 1, workshop 5 |
| Slave Traders | 8 | 20 | grain 144, stone 8 | armoury 1, brewery 2, clinic 1, kitchen 2, mill 2, smithy 1 |
| Tech Hunters | 8 | 20 | iron 4, meat 72, salvage 16 | armoury 1, clinic 1, kitchen 1, refinery 1, smithy 1, workshop 4 |
| Shek Kingdom | 7 | 20 | fibre 6, grain 96, iron 8, meat 48, stone 4 | armoury 1, brewery 2, clinic 1, kitchen 3, loom 1, mill 1, refinery 2, smithy 1 |
| Cannibals | 7 | 20 | fibre 9, meat 28 | armoury 1, clinic 1, kitchen 7, loom 5, smithy 1 |
| Swampers | 6 | 20 | grain 80, hemp 18, stone 3 | armoury 1, brewery 4, clinic 1, dryshed 2, kitchen 4, loom 4, mill 1, smithy 1 |

## After 30 days

| Faction | Made (units/day) | Stock worth (cats) | Idle the whole run |
| --- | --- | --- | --- |
| The Holy Nation | food 39.2, plating 24 | 23,160 | armoury 1, clinic 1, kitchen 1, mill 1, smithy 1 |
| Western Hive | fabric 5.2, food 30.4 | 12,360 | armoury 1, brewery 2, clinic 1, smithy 1 |
| United Cities | bmat 4, drink 16, food 45 | 38,580 | armoury 1, clinic 1, smithy 1, workshop 5 |
| Slave Traders | drink 16, food 30 | 27,960 | armoury 1, clinic 1, mill 2, smithy 1 |
| Tech Hunters | food 15, plating 4 | 27,960 | armoury 1, clinic 1, smithy 1, workshop 4 |
| Shek Kingdom | drink 16, fabric 5.2, food 45, plating 8 | 42,720 | armoury 1, clinic 1, mill 1, smithy 1 |
| Cannibals | fabric 9, food 28 | 13,800 | armoury 1, clinic 1, smithy 1 |
| Swampers | fabric 18, food 40 | 23,070 | armoury 1, brewery 4, clinic 1, dryshed 2, mill 1, smithy 1 |

