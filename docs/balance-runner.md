# Balance runner

`LogisticsRunner/` runs a Logistics Core network hour by hour without the game and prints each day's numbers and the final state hash. It is the
harness for Meitou-Modding-Ecosystem/RivalryCore#59's balance checks.

```powershell
dotnet run --project LogisticsRunner -- --days 30 --seed 1 --save-at 200
```

| Option | Default | Meaning |
| --- | --- | --- |
| `--days` | 30 | game days to run |
| `--towns`, `--nests` | 40, 8 | size of the synthetic map |
| `--seed` | 1 | seed of the map and the policy's rolls |
| `--save-at` | none | hour (from the start) at which the network is saved and loaded into a fresh one; the run is compared with one without, and exits 1 when the hashes differ |

Each day prints towns held per faction, nodes under the refused-flip penalty, and the day's events by kind.

## Map and policy

- The map is synthetic (`SyntheticMap`): towns spread over five factions, each allowing its holder and one or two rivals, plus destroyable nests.
  The same seed gives the same map and has no economy; `runner economy` runs the real map's.
- An `IPolicy` drives the network each hour in place of War Orchestration's rules. The default, `RandomCaptures`, has a random faction try to
  take a random town one hour in six.
- Runs start at game hour 37 (day 1, 13:00, as a new game). Rolls come from the engine's `Rng`, so a run is the same on every machine.

## Squad stock on the real map

```powershell
dotnet run --project LogisticsRunner -- stock --out stock.md
```

Seeds the real map from the game install (`KENSHI_PATH` or `meitou.local.json`) and writes a Markdown report: the squad types by source, the
measured templates beside the stats estimate and its calibration, and each faction's starting stock (nodes, people, points, cats, weekly
maintenance, largest squad types) ([squad-stock.md](squad-stock.md)). The base game by default; `--mods` uses the install's mod list. Without
`--out` it prints to the console. The base game's report: [vanilla-squad-stock.md](vanilla-squad-stock.md).

## Economy on the real map

```powershell
dotnet run --project LogisticsRunner -- economy --days 30 --out economy.md
```

Seeds the real map's economy ([economy.md](economy.md)), runs it `--days` days (default 30) with no goods moved between nodes and no raids, and
writes a Markdown report: which deposit-table names matched towns, each faction's nodes, slots, deposits and facilities, then what each faction
made a day, its stock's worth in cats and its facilities that made nothing. `--mods` and `--out` as for `stock`. The base game's report:
[vanilla-economy.md](vanilla-economy.md).

## Economy with trade, building and squads

```powershell
dotnet run --project LogisticsRunner -- economy --trade --stores --days 60 --out trade.md
```

Runs the real map's economy under `TradeRun`, a stand-in for War Orchestration and Dustlife, with a snapshot at half time and at the end. These are
the runner's assumptions, not Logistics Core's rules.

- **People:** every major feeds 600 people (0.1 food a head a day), split across its nodes by their resident tables, so mods that change town
  sizes don't change the balance; levies eat one each, and a resident who dies takes their share. An estate's people eat at its parent, and
  its facilities' wants and planned builds are its parent's: caravans and barter run between the nodes that keep a stock ([economy.md](economy.md),
  "Estates"), and a won raid on an estate takes no spoils.
- **Wants, by tier:** 1 food for 3 days; 2 building materials for upkeep; 3 kitchen inputs, rebuild food and a planned kitchen's goods; 4 the
  other facilities' inputs for 3 days, by facility rank (kitchen, mill, refinery, loom, smithy, armoury, brewery, clinic, workshop, dryshed), none
  for a facility whose other input can't be had; 4.9 the muster's reserve of building goods for the faction's next builds (kept from other
  factions only); 4.95 the goods for the building the faction is gathering for, a unit over its cost; 5 next week's upkeep of the paid squads at the node; 6 the cost of the faction's next paid squad (at its best town); 7 drink; 8 food for the rest of the week.
  Tiers 6 to 8 travel at most 6 road days.
- **Forecast:** a node counts what it will make tomorrow as already held when it judges what it lacks (what it buys, and whether its
  faction is short): its deposits' dig (its estates' included, while they stand, are not penalized and their road is open) and what each of
  its facilities made today. It sells only what it holds.
- **Trade:** each day a faction first moves its own spare goods to its nodes' wants below tier 5, so it serves its own towns before it sells;
  then every tier is filled across all nodes before the next, first from the node's own faction (free), then by barter from other
  factions, friendly or hostile (the Holy Nation against the United Cities and the Shek, the Cannibals against everyone), directly over the
  road; the whole shipment arrives. A node sells what it holds above its
  wants below tier 5, never a good its nodes together lack (food: lack for the week); it never pays with one either.
- **Prices:** a node's own-use price for a good is its catalogue price times its need, wanted over held, between a quarter (piled up) and 4
  times (none left); a good it doesn't use is worth half (resale). Prices are regional (spatial price equilibrium): each day every other
  node would pay its own-use price times the share expected to arrive, less the escort's food on the way (a weak caravan's 3 heads at 0.1
  food a day, shared by 100 units), for as many units as it lacks. A node with none to spare values the good at the best of these; a node
  with some to spare fills the best buyers first and values the good at what its last unit fetches, or at its own-use price when it spares
  more than every better buyer lacks (a glut stays cheap). The share expected to arrive is the road's access:
  for each road on the route, 1 minus the share of caravans intercepted on it over the last 14 days, and 0.5% off for each road day
  (`RoadRisk`). So a seller asks what its buyers would give, and a node that doesn't use a good still knows what its neighbours would pay
  for it. The buyer pays at the seller's price in the goods its faction can spare that the seller
  values most against what the buyer gives up, and only when it gains by its own prices. A signature good is priced at what it would deliver
  at that node now (`SetWorth`).
- **Caravans:** each node sends at most `--caravans` caravans a day (default 2, Logistics Core's setting), each to up to 4 towns within 2 road
  days of each other (a day later per stop); a war band leaving its muster takes one. A caravan starts weak (3 heads, 100 units) and goes
  guarded (8 heads, 200 units) once it carries more than 100 units or its cargo is worth guarding: its value at the sender's prices, times
  the share it would lose weak on the way (1 minus the route's access, below), times what a guarded caravan saves against bandit raiders by
  points (1 - (1,200 / 3,200) / (0.74 x 1,200 / 2,000) = 0.16, a weak caravan running 26% of the time), is more than the guard's 5 extra heads eat on the way (0.1 food a day each). A caravan taken on the road or
  ambushed loses everything it carries.
- **Building:** a faction short of food adds a kitchen when its farms could keep one at least half busy (new, or converted from an idle
  facility); else it builds a facility to eat the raw good its deposits make most of past what its facilities can take (4 a day or more); else the best chain end it lacks that trade can feed (smithy, armoury, brewery, clinic),
  buying the middle goods. It skips a facility (never a kitchen) whose output a trade partner with it to spare sells for under half its
  catalogue price, and buys that good instead. It rebuilds wrecks (30 food each, kitchens first).
- **Review:** a node whose facility made under half of what it could on 8 of the days since nothing was built or changed there, for 15 days,
  changes one: when another node offers the missing input (the node couldn't pay), it builds or converts to the facility that turns its spare
  stock into the dearest good; when nobody offers it, it makes it; failing both, its most starved facility becomes one that eats its spare stock.
- **Squads** (`LevySquads`), squads of 5 levies, armed and armoured:
  - **Free:** 4 per faction, stocked on day 1 at its towns (towns first, most people first, one per town in turn); free squads cost nothing to
    raise or keep, and one wiped out comes back 7 days later (at its town, or the faction's best town if that one was lost).
  - **Paid:** every 3 days each faction may raise one at the town best able to pay: 5 food, 1 weapon and 1 armour a head, with three days of
    the town's food, a week's food for the squad and the first week's gear left over, and only while the faction ate at least 60% of its food
    over the last week. Recruiting is spread across towns: whichever town can pay raises the squad, and it lives there.
  - **Upkeep**, every 7 days from the paid squad's town, oldest squad first: the k-th paid squad costs k weapons and k armour, each head 1
    food on top of eating, and drink by tier (veteran 1, elite 2 a head). A squad whose town can't pay all of it pays nothing and each member
    drops a tier; a squad of recruits disbands and its gear goes back to the town.
  - Levies drill up (1% a day to veteran, 0.5% to elite), and a town with 2 drink buys one recruit up to veteran a day. A war band takes
    the ready levies at home, whole squads or not (below). No raids or captures unless `--raids` (below).

| Option | Meaning |
| --- | --- |
| `--calibrate` | raises the majors' food yields further, until their food covers 1.1 times what their stocked people eat |
| `--stores` | starts with two weeks of food at every major's node and the bmat and plating for each faction's missing chain ends and wanted kitchens, and the kitchens' electronics, at its muster |
| `--caravans N` | caravans each node sends a day (default 2) |
| `--balance` | ends the report with each major's goods balance: per good made, used or lost, bought, sold and piled up a day, and its exports, imports and piles |
| `--no-prices` | factions build without checking market prices (Building, above) |
| `--seed N` | rolls the raids' dice from seed N (0, the default, rolls the usual ones), to judge a balance over several runs |
| `--no-signatures` | leaves out signature goods and the minors' treasuries (Signature goods, below): minors raid for free |
| `--no-crime` | leaves out criminality (Criminality, below) |
| `--odds-power K` | every fight is won with A^K / (A^K + D^K) of both sides' points (default 5.4, SquadArena's refit for formula points; 1 = A / (A + D)), to compare a balance under another curve |
| `--stress NAME` | every 3 days a strong raid (`--stress-extra`, 1,800 points) and a raid that fights to the end (`--stress-player`, 0) hit the faction's busiest town together, from day `--stress-from` (11) for `--stress-for` days (the run) |

The base game's run: [vanilla-economy-trade.md](vanilla-economy-trade.md).

### Raids and shocks

```powershell
dotnet run --project LogisticsRunner -- economy --trade --stores --raids --days 90 --out raids.md
dotnet run --project LogisticsRunner -- economy --trade --stores --raids --player "Shek Kingdom" --pressure person --from 11 --for 30 --days 110 --out shek.md
```

`--raids` adds `RaidRun` to the trade run and a "Raids and shocks" table to the report:

- Raids: every town raids on one day in 3 (towns take turns), when it can. A major's town at war (the Holy Nation against the United Cities
  and the Shek, both ways, and the Cannibals against everyone) sends a war band: the ready levies living there and at home, whole squads or not, joined by
  the ready levies of the faction's other towns within 2.5 road days of the target, nearest to it first, each town's while what they add to
  the chance to win times the loot is worth more than their food. Each town gives its levies the round trip's food (0.1 a head a day) above
  what it wants; the food is spent. Wounded, knocked out or marching levies stay out. A minor raider town (Reavers, Crab Raiders, Skin
  Bandits, Skeleton Bandits, Rebel Farmers, Berserkers, Holy Nation Outlaws, Flotsam Ninjas, Anti-Slavers, Southern Hive, Cannibal Hunters,
  United Heroes League) hires bandit raiders (food, Minor treasuries below) against a major it is hostile to or another minor; the spoils go to its capital. Each goes for the node that pays best: what a won raid would
  carry off (below), valued at the raider's prices (a minor's at catalogue prices; a town still recovering at a tenth), times the chance to
  win by points, within 2.5 road days for a major and 1.5 for a minor (unrounded); no raid when nothing pays. A lost band dies.
- Wild beasts and roaming bandits raid a working node at 1% a day.
- Every fight is decided by the sides' SquadArena points, A^5.4 / (A^5.4 + D^5.4) (the refit's measured curve: 2 : 1 wins 98%). A raid on a town fights all its ready defenders together (city guard
  and city watch, `DefenceSquads`); the leader and retinue stay out of it unless attacked.
- Who falls (`Casualties`, measured from SquadArena's 2,064 Logistics Core fights): defenders fight to the last. When they lose, 5.0% of
  them die and the rest are knocked out and up again for the next fight; when they win, 1.6% die (by the time the raiders break). A losing
  band retreats once about half of it is down (53.7%): of those left behind 3.7% are dead and the rest captured and jailed in the town, all
  lost to their faction; the rest get home out of action for 3 days. A winning band loses 5.2% dead. Only the dead and captured are
  replaced: a town replaces its dead defenders a squad at a time for 5 food, 1 weapons and 1 armour a head while keeping 3 days of food,
  and a dead worker comes back from the town for food. Minor raiders, wild raiders and the player lose nobody the runner tracks.
- A town that could flip borrows a squad of defenders from its faction's nearest fed town, and a starving town's food ships first
  (docs/logistics-core.md "Starving"); the report counts the squads sent.
- Sieges: a contracted raid or a stress raid that wins stays on the town. While it holds, the town's and its estates' food deposits give
  nothing, no caravan sets out for the town or from it, and caravans already on the way are lost at its gates. Each morning the town's ready
  defenders fight it by points, as a raid: a lost fight counts as a lost raid (so a starving town can flip), a won one ends the siege. A
  stress test's siege also ends with the test; a new win on a besieged town keeps the stronger party. The report counts sieges, besieged
  days and sieges broken.
- A won raid takes a quarter of each good in the node's stores (at most 50 of each; a major's band carries them home) and knocks one
  facility's workers out for 3 days (each dies at 5.0%). The town then recovers until its workers are back: raids won meanwhile take at
  most a tenth of what it held after the first, in all, and hit no workers or facilities. A node that loses again within 7 days of a lost
  raid, after it recovered, has that facility wrecked (`--ransack`: its workers are out 7 days instead). The runner rebuilds wrecks (30 food
  each), kitchens first, when the node holds the food.
- Defence squads: on each muster day a faction adds one paid defence squad at the town where it gains most: the role and gear whose week's
  loss to raids saved (the raids on the town over the last 14 days, scaled to a week, times the chance each wins, times one facility's output
  for 3 days plus the spoils a won raid would take now) beats its week's upkeep at the town's prices by most. Gear is optional: in standard
  gear (1 weapon and 1 armour a head to raise, counted with the paid squads, so the k-th costs k weapons and k armour a week) a city guard
  fights at its points and a city watch, in standard medium armour and a Catun No.3, at 2.12 times its Dust Bandit kit; in shoddy gear
  (Shoddy armour, Mid-Grade Salvage blades) the squad costs only food, isn't counted among the paid squads, and a city guard fights at 0.90
  of its points while a city watch keeps its Dust Bandit kit (SquadArena #47 "Defence gear"). A defence squad whose gear week goes unpaid
  drops to shoddy gear; a shoddy squad is upgraded when its town can pay the gear and the better gear saves more than its upkeep.
- Shocks: a deposit fails for 3 to 7 days at 0.3% a day.
- Roads: every caravan and every raiding party walks its route edge by edge, through the night, and a dispatched caravan never changes
  route. A road day is a full weak caravan's day.
- Movement (`Movement`), the game's: a Greenlander runs lerp(70, 120, athletics / 100) units a second; carrying W kg against capacity
  C = 1.2 strength + 15 slows it to (run - 11) x clamp((C - 0.05 W) / (0.95 W), 0, 1) + 11 (the role kits' run factor is 1); mph = units a
  second x 0.2237, a game hour is 1,200 / 11 seconds. Each role squad has its own athletics and strength (`SquadRoles`). A full load
  would slow a weak caravan at its stats (athletics 26) to 14 mph, which makes a unit of cargo weigh 1.9 kg; its runners have athletics 76
  and carry the load at 18 mph (about 211,000 units a day); a full guarded caravan walks 12.6 mph (147,000). Parties walk unladen: bands
  (city raiders) 16.9 mph, bandit raiders 17.0, warlords 18.0, the assassination squad 19.0; the player at a weak caravan's pace. A weak
  caravan runs from a party it meets 26% of the time (no fight); a guarded caravan stands. Two parties meet on a road on the same day when one holds it or they walk it in opposite directions. A caravan can't be
  attacked by its source's or its destination's faction (still safe from both when they are hostile to each other). A party that walks
  fights the first hostile caravan it meets; a party that holds a road fights every one. The odds are the sides' squad points, A^5.4 / (A^5.4 + D^5.4):
  a caravan that loses never arrives; a party that loses dies, except the player.
- Strengths, from the role squads ([squad-stock.md](squad-stock.md) "Roles"): a caravan is a weak caravan (100 units) or a guarded caravan
  (200 units, below); a war band is its faction's city raiders for each 5 levies, each levy counting by its tier; minor raiders and contracted
  raids are bandit raiders, wild raids desperate raiders, saboteurs and blockaders warlords; the player is 20,000; a town's leader is its
  holder's leader retinue; an assassination squad fights at 4.5 times its points.
- Patrols: each major's town holds its edge patrol for 7 days at a time on its road where the most caravans were taken over the last 14
  days, else the road the most value travelled on (the faction's shipments at the senders' prices); it fights every hostile party there, and a
  beaten patrol is back after 3 days.
- A won raid also stops the node's deposits for the 3 days its workers are out.
- `--player NAME`: the player presses on one faction from `--from` (day 11) for `--for` (30) days. `--pressure` picks a set of actions;
  `--actions` names them directly (comma separated):

  | Action | What happens |
  | --- | --- |
  | `raid` | the player raids a facility in person every 2 days; caravans reaching or passing that town that day are lost |
  | `ambush` | on the days between, the player ambushes the biggest caravan bound for the faction (food counts double) |
  | `contract` | `--contracts` minor raids a day (default 1) walk from the nearest raider camp (one that preys on the faction first), take the first hostile caravan they meet and raid the town |
  | `sabotage` | every 3 days a hired party wrecks the town's best facility (kitchens first); stores are untouched, it keeps the building goods as salvage |
  | `hold` | the player holds the target town's busiest road |
  | `blockade` | a hired party holds its second busiest road for 4 days, renewed |
  | `assassinate` | once the town is flippable, a hired assassination squad fights its leader and retinue; a win flips the town |

  `person` = raid + ambush, `contract` = contract, `both` (default) = all three, `campaign` = contract + hold + blockade + assassinate on the
  town that imports the most food, moving to the next once it flips, up to `--towns` (4) towns. The player otherwise hits the node whose
  facility carries the largest share of its faction's output of that good (kitchens count double), preferring a node that lost within 7 days.
- A node is starving under half fed over 7 days. It is flippable while starving and within 3 days of losing a raid (its respawn cooldown).
  A flipped town goes to the side that took it when it may hold it, else to an enemy major at war that may, else another faction that may,
  else to the player. Its estates follow it; an estate whose road to its parent is held keeps its own stock until the road opens.
- A faction collapses when it has lost 2 towns; it keeps fighting while it holds one. The Starved column is the food rule: ate under half
  its food over 7 days and raised no squad in 9. Runs without `--stores` starve in the first week while trade starts.
  The last column counts town days starving and town days a town could be flipped (docs/logistics-core.md "Starving").
- `--sack`: a won raid stops every working facility in the town for 3 days and carries off half of each stored good, uncapped (default: one
  facility, a quarter of each good up to 50).

Over seeds 0 to 2 at power 5.4 (Logistics Core 0.7.1), with the player from day 11: with no player no faction collapses in 150 days (10
seeds; a major starves in 1). Each row is 24 runs (8 majors, 3 seeds):

| Plan | Starved | Towns lost | Collapsed |
| --- | --- | --- | --- |
| `person`, 30 days | 9 | none | none |
| `campaign`, 60 days | 6 | 3 | none |
| `campaign --actions raid,hold,blockade,assassinate`, the player raiding the campaign town every 2 days, 60 days | 4 | 93 | 24, a median 22.5 days after the start |

Hired raiders (contracts) don't beat a town's defenders at power 5.4, so a town becomes flippable only when the player raids it.

`LogisticsCore.Tests` (`SaveTests`) checks that a save and load mid-run gives the same hash, and that the same seed gives the same run.

### Signature goods

`SignatureCatalog` lists one good for each of the 8 majors and 27 minors, with what it does where it is used (`SignatureEffect`) and for how
long (14 days unless it says). `Signatures` runs them:

- **Making:** every 14 days a maker makes one free at its capital (a major's muster, a minor's holding with the most people), plus one more
  as its capital works: worker-days of up to 3 workers over the cycle (a minor's capital counts 3 unless it is recovering from a lost raid).
  A maker holds at most one of each good: when a new one is made, the old one is used or sold that day, or wasted if nobody wants it.
- **Worth:** what the good delivers now at a node, in goods at that node's prices: a lot's goods; a deposit's goods over its days; the raid
  loss stronger defenders save and the loot stronger bands gain; the drink, armour, food or rebuild days it saves; for captives the
  replacement workers plus 3 days of the node's output, x2 if it lost a raid within 7 days, x3 with no defenders left, x4 while workers lie dead.
  Worth is priced once a day.
- **Use or sell:** a major uses a good at its own node where it is worth most when that beats the best offer; otherwise it sells to the
  major that offers most (minors never use goods, they sell them). An offer is the good's worth to the buyer; a buyer hostile to the seller
  buys through smugglers at +30%, and the band goods (death-seekers, soldier drones, Reaver warband) can't be smuggled. The price is halfway
  between the seller's worth and the buyer's offer, paid in the buyer's spare goods (dearest first, never food) at its prices; the seller
  gets them by road, less the smugglers' share. Bans (`Signature.Refused`): the Holy Nation takes no ancient salvage; the Shek, Western Hive
  and Tech Hunters take no slaves or captives; the Western Hive hires no soldier drones; the champions' tourney is for human factions (not
  the Shek or Western Hive). Factions that ban hashish take sake, with the same effect, so hashish and sake has no ban.
  Fishmen, Skeleton Legion and Skin Bandits trade with nobody: their goods come only to a band that beats their capital.
- **On the road:** a sold good travels by caravan of its own. A party that takes it holds it; a war band may hunt a smuggled caravan whose
  road passes within its range, valuing it at the price paid, markup included, times its win and the caravan not getting away.
- Goods of one kind, and the rebuild group (copper alloy, Bastion engineers, imperial engineering, protection), the load group (Garru packs,
  guild caravans) and the drill group (drillmasters, champions' tourney) don't stack at one node.
- Ninja instructors (+20 dodge) multiply the node's raiders by 1.05; dread (+20 melee attack) multiplies its city guard by 1.57 and its
  city watch by 1.79 (SquadArena #47 "Skill goods", 24 fights each).

### Minor treasuries

`MinorFactions` keeps each minor's goods at its capital. Food is the only thing its squads cost.

- It wants 116 food: a week of its strong squad's upkeep (6), its raise (30) and two raids' hire (80); it starts with that.
- Every minor's capital gets 5 food a day. While it holds less than it wants, every 3 days it turns a fifth of its treasury (its other
  goods, at the prices of the major's town nearest by road) into food, no more than it lacks, so a minor with food lets its treasury pile up. The squads and treasury sit at its capital (its holding with the
  most people), the only holding raids can rob.
- Free squads: desperate raiders (8 heads) and warlords (6 heads); their dead come back after 7 days, so a minor never stays without
  defenders. Strong squad:
  warlords (6 heads), bought once its treasury is worth its raise and 4 weeks of upkeep (54 food), 1 food a head a week or it disbands;
  its dead are replaced for 5 food a head. Raids: squads of 8 bandit raiders hired for 5 food a head a raid, as many for one raid as pay: a
  squad is added while it adds more to the chance to win times the loot (at catalogue prices) than its hire's food is worth; no food, no
  raid, and no raid that promises less than its hire. A raider minor may raid another minor's
  capital in its range as well as its majors' towns, when that pays best.
- Raids on a minor's capital fight all its squads; a won raid takes spoils and the signature goods it holds. A major's band may raid the
  capital of a minor hostile to it within its range, for the loot, what the minor took from it over the last 14 days and the goods it holds.

### Criminality

`Criminality` (with `--raids`) runs War Orchestration #40's crime pressure:

- **Bases:** every node a minor raider faction holds, destroyable headquarters too. Each mines 3,800 points a day (a band of bandit raiders, a
  desperate squad and a warlords' squad) times the share of its stocked people that are ready; a base with nobody stocked counts as fully ready.
  Its stock is the mean of the last 14 days, so a base whose people are knocked out or killed fades over two weeks.
- **Field:** a node feels its own stock plus each base one road away times 1 / (1 + the road's days). Nothing moves.
- **Encounters:** every 3 days (towns take turns) each major town meets crime once: one caravan on a road into or out of it that day, picked
  by the dice, is taken with the chance C / (C + D + G), the crime it feels against its defence (the raids' defence) and the caravan's guard.
  Its goods are gone; the report counts it under "lost ... to crime" for its buyers.

Sweep (3 seeds x 150 days, base game, `--trade --stores --raids`): crime takes 30 to 200 caravans per major over the run (the Tech Hunters
most, 175 to 197; the Swampers least, about 30), against 0 to 36 taken by parties. 1 major of 24 starved (the Cannibals, seed 1, day 117)
against none with `--no-crime`; majors end 61 to 100% fed against 62 to 100%.

The policy (`TradeRun` and its parts) lives in `LogisticsCore/Policy` and runs in game too (docs/logistics-core.md "Simulation"); the runner
drives the same classes day by day.
