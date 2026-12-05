# Vanilla economy

The base game's economy as Logistics Core seeds it ([economy.md](economy.md)), then 30 days with no goods moved between nodes and no raids. Written by `dotnet run --project LogisticsRunner -- economy --days 30 --out <file>`.

## Deposit table

32 town names, 54 nodes with deposits. Every name matched a town.

## Seeded by faction

| Faction | Nodes | Slots | Deposits (units/day) | Facilities |
| --- | --- | --- | --- | --- |
| The Holy Nation | 20 | 31 | fibre 36, grain 280, iron 24, stone 4 | armoury 1, brewery 1, clinic 1, kitchen 7, refinery 6, smithy 1 |
| Western Hive | 11 | 11 | fibre 6, produce 400 | kitchen 10, loom 1 |
| United Cities | 11 | 29 | copper 20, fibre 6, grain 80, produce 40, stone 4 | armoury 1, brewery 2, clinic 1, kitchen 3, mill 1, smithy 1, workshop 5 |
| Slave Traders | 8 | 8 | fibre 12, grain 80, stone 8 | armoury 1, clinic 1, kitchen 2, mill 2, smithy 1 |
| Tech Hunters | 8 | 16 | salvage 16 | armoury 1, clinic 1, smithy 1, workshop 4 |
| Cannibals | 7 | 9 | fibre 30, meat 280 | armoury 1, kitchen 7, smithy 1 |
| Swampers | 5 | 7 | grain 160, hemp 24 | brewery 1, kitchen 4, loom 2 |
| Shek Kingdom | 4 | 10 | grain 40, iron 4, stone 4 | armoury 1, brewery 1, clinic 1, kitchen 1, mill 1, refinery 1, smithy 1 |

## After 30 days

| Faction | Made (units/day) | Stock worth (cats) | Idle the whole run |
| --- | --- | --- | --- |
| The Holy Nation | drink 5, food 105, steel 24 | 69,810 | armoury 1, clinic 1, smithy 1 |
| Western Hive | fabric 5.2, food 150 | 51,240 |  |
| United Cities | bmat 4, drink 6.3, food 45 | 26,168 | armoury 1, clinic 1, smithy 1, workshop 5 |
| Slave Traders | food 30 | 13,920 | armoury 1, clinic 1, mill 2, smithy 1 |
| Tech Hunters |  | 9,600 | armoury 1, clinic 1, smithy 1, workshop 4 |
| Cannibals | food 105 | 67,500 | armoury 1, smithy 1 |
| Swampers | drink 5, fabric 10.4, food 60 | 34,038 |  |
| Shek Kingdom | drink 5, food 15, steel 4 | 12,210 | armoury 1, clinic 1, mill 1, smithy 1 |

