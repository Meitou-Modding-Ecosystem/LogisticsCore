# Vanilla economy

The base game's economy as Logistics Core seeds it ([economy.md](economy.md)), then 30 days with no goods moved between nodes and no raids. Written by `dotnet run --project LogisticsRunner -- economy --days 30 --out <file>`.

## Deposit table

32 town names, 54 nodes with deposits. Every name matched a town.

## Seeded by faction

| Faction | Nodes | Slots | Deposits (units/day) | Facilities |
| --- | --- | --- | --- | --- |
| The Holy Nation | 20 | 31 | fibre 36, grain 210, iron 24, stone 4 | armoury 1, brewery 1, clinic 1, kitchen 7, refinery 6, smithy 1 |
| Western Hive | 11 | 11 | fibre 6, produce 300 | kitchen 10, loom 1 |
| United Cities | 11 | 29 | copper 20, fibre 6, grain 60, produce 30, stone 4 | armoury 1, brewery 2, clinic 1, kitchen 3, mill 1, smithy 1, workshop 5 |
| Slave Traders | 8 | 8 | fibre 12, grain 60, stone 8 | armoury 1, clinic 1, kitchen 2, mill 2, smithy 1 |
| Tech Hunters | 8 | 16 | salvage 16 | armoury 1, clinic 1, smithy 1, workshop 4 |
| Cannibals | 7 | 9 | fibre 30, meat 210 | armoury 1, kitchen 7, smithy 1 |
| Swampers | 5 | 7 | grain 120, hemp 24 | brewery 1, kitchen 4, loom 2 |
| Shek Kingdom | 4 | 10 | grain 30, iron 4, stone 4 | armoury 1, brewery 1, clinic 1, kitchen 1, mill 1, refinery 1, smithy 1 |

## After 30 days

| Faction | Made (units/day) | Stock worth (cats) | Idle the whole run |
| --- | --- | --- | --- |
| The Holy Nation | food 105, steel 24 | 58,860 | armoury 1, brewery 1, clinic 1, smithy 1 |
| Western Hive | fabric 5.2, food 120 | 39,240 |  |
| United Cities | bmat 4, food 42 | 19,380 | armoury 1, brewery 2, clinic 1, smithy 1, workshop 5 |
| Slave Traders | food 30 | 11,520 | armoury 1, clinic 1, mill 2, smithy 1 |
| Tech Hunters |  | 9,600 | armoury 1, clinic 1, smithy 1, workshop 4 |
| Cannibals | food 210 | 67,500 | armoury 1, smithy 1 |
| Swampers | fabric 10.4, food 60 | 26,688 | brewery 1 |
| Shek Kingdom | food 15, steel 4 | 8,460 | armoury 1, brewery 1, clinic 1, mill 1, smithy 1 |

