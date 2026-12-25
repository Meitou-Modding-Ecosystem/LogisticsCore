# Play-testing Logistics Core

Debug commands and settings for testing Logistics Core in game. War Orchestration's own commands (fielding a node's squads) are in its
`docs/testing.md`.

## Settings

| Setting | Default | Does |
| --- | --- | --- |
| Simulate trade and war | on | runs the trade policy in the world (docs/logistics-core.md "Simulation"); off, only deposits, production and upkeep run. Next load |
| Off-screen raids | on | war bands, minor raiders, patrols, contracts and criminality; off, caravans meet nobody on the road. Next load |
| Caravans per node a day | 2 | caravans a node sends a day at most (the policy reads it at load) |

## Commands

Insert (or Ctrl+`) opens the dev console; F10 opens the debug menu. Both read a copy of the network that the system makes each new game hour,
after each policy step and after each debug command, so they are cheap and safe while the game runs.

| Console | F10 row | Does |
| --- | --- | --- |
| `lc nodes [faction]` | | every node (or one faction's): holder, state, food, weapons and armour in stock, facilities working, people ready |
| `lc node [name]` | Logistics: node status | one node: holder and factor, slots, stock and its worth, deposits, each facility, people. No name: the node nearest the camera |
| `lc faction <name>` | | a faction's nodes, the summed stock of the nodes that keep their own, facilities, people |
| `lc goods` | | every good, its tier and price |
| `lc day [days]` | Logistics: advance days | runs 1 to 30 whole days of the economy and the policy at once, also while paused |
| `lc buy <good> <units> [node]` | Logistics: buy | the first selected character buys whole items out of the node's stock |
| `lc sell <good> <units> [node]` | Logistics: sell | the first selected character sells carried items (grids only, never worn) into the node's stock |
| `lc trade [node]` | | caravans on the road (to or from the node): trip, where it left, each drop with its good, amount, node and day |
| `lc raids [node]` | | raids of the last 14 days (day, town, raiders' points, lost) and parties on the road (kind, faction, home, target, points) |
| `lc minors` | | each minor faction: capital, food, treasury, desperate raiders, free warlords, bought warlords (heads) |
| `lc squads [faction]` | | majors' levy and defence squads: node, role, free or paid, shoddy gear, people |
| `lc crime [node]` | | every node that feels crime: base or not, its stock, the crime it feels, its defence, the chance a passing weak caravan is taken |
| `lc contract <kind> [node]` | | hires the minor raider nearest the node against its holder: `raid`, `sabotage`, `blockade` (its second busiest road, 4 days) or `assassinate` |

- Names: a node or good by id or name, or a unique part of it (`lc node squin`, `lc buy weap 2`); a faction by id or the start of its name.
- `lc trade`, `lc raids`, `lc minors`, `lc squads`, `lc crime` and `lc contract` need the simulation on; `lc contract` also needs off-screen raids.
- `lc day` keeps the economy that many days ahead of the world's clock (saved as `ahead`); the economy then goes on hour by hour from there.
- The quartermaster pays and charges the good's catalogue price (`lc goods`) in the cats of the clan that gives the command (in multiplayer, each
  player's own clan; only with a character that player may order). A buy rounds to whole items and refuses when
  the node holds too little or the cats are short; what does not fit the inventory drops at the character's feet. A sale takes items that
  count as the good (`GoodForItem`). Items handed out: Bread (1.5 food each), Katana (weapons), Mercenary Leather Armour (armour), and the
  first item the game has for each other good (Iron Plates, Leather, Raw Iron, ...). Meat has none: raw meat items count as food.
- A contract's party sets out the next policy day and walks the roads; `lc raids` shows it, and its outcome shows in the town's stock,
  facilities and people (`lc node`).
- Results show as game messages ("Logistics: Bought 10 x Iron Plates (10 plating) from Admag for 300 cats.").

## Things to try

| To see | Do |
| --- | --- |
| caravans moving goods | `lc trade admag`, then `lc day 2` and `lc node admag`: drops arrive on their day |
| a raid and its losses | `lc contract raid stack`, `lc day 3`, `lc raids stack` and `lc node stack` (workers knocked out, stores taken) |
| sabotage | `lc contract sabotage admag`, `lc day 3`: a facility wrecked in `lc node admag` |
| a blockade | `lc contract blockade heft`, then `lc raids heft` and `lc trade heft` over a few days |
| crime around a bandit base | `lc crime`, then `lc raids` days later; the runner's report counts caravans lost to crime |
| your sales reaching a town | `lc node <town>`, sell weapons to its trader in the trade window, `lc node <town>` again (stock changes on the next hour) |
| a save carrying on | `lc trade`, save, load, `lc trade`: the same caravans |

Sample (base game, a new world, after `lc day 3`; the faction reply shortened):

```text
> lc node admag
Day 13, hour 0 (economy 3 days ahead of the world).
Admag (town:43-rebirth-INGAME): Ownable, Standing, held by Shek Kingdom (factor 1.00). Slots 2/3.
Stock: plating 12, stone 12 (worth 396 cats).
Deposits: iron 4/day, stone 4/day.
Facilities:
  #70 refinery: Working, workers 2/2, made 4 today
  #71 mill: Working, workers 2/2, made 0 today
People: 55 ready, 0 knocked out, 11,600 points.
> lc faction shek
Shek Kingdom: 7 nodes, factor 1.00.
Stock: food 135, meat 99, drink 48, plating 24, fabric 18, stone 12, grain 12 (worth 4,308 cats).
```

## In the world (War Orchestration)

Without War Orchestration the stock is a ledger only: fighting a town's own residents does not change it. With War Orchestration 0.4.1 or
later, at a node held by a producing faction (one holding a deposit):

- Its ledger defenders (guard, watch, edge patrol) are fielded when the town loads, and their knockouts and deaths reach the stock as they
  happen (`lc node` shows them on the next hour).
- The town's own guard members and turret gunners stand down (police count as the watch; leaders, the jail, the bounty board, shops, uniques
  and other squads at work stay), the barracks' storage boxes are filled from the node's weapons and armour, and from War Orchestration 0.5.0
  the fielded guard and watch man the town's turrets, one per turret, while enemies are near. Both need an engine with MeitouClientSandbox PRs
  226 and 227 until upstream releases them; on another build War Orchestration logs it once and leaves the town's guards.
- The settings and what stands down: War Orchestration `docs/war-orchestration.md`.

| To see | Do |
| --- | --- |
| an assault wearing a town down | `lc node <town>`, fight its defenders, `lc node <town>` again: fewer ready, more knocked out, fewer points |
| the town's guards replaced | load the town, look in the log for `<town>: N town guards stood down` |
| defenders at the turrets | bring enemies near a town with turrets; the log shows `N defender squads man their towns' turrets` |
| looting a barracks draining the town | `lc node <town>`, empty its barracks' boxes, wait for the refill (`barracks of ... filled from stock` in the log), `lc node <town>`: less weapons and armour |
| softening a town before an assault | `lc contract raid <town>`, `lc day 3`, `lc raids <town>`; `lc buy food <units> <town>` leaves it nothing to raise defenders with |

Balance and determinism runs without the game: [balance-runner.md](balance-runner.md).
