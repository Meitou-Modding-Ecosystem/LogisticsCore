# Squad point buy

How to cost a squad for Logistics Core from SquadArena's measurements (SquadArena `results/lcv-values`, 2,059 fights, Meitou
0.26.3-nightly.20261206, base game). 100 points = 1 Dust Bandit; 1 point = 0.93 cats.

## Costing a unit and a squad

```
v            = P5(stats) x weapon grade x armour x race        (each fighter)
squad points = 5 x v̄ x (n / 5)^1.30                           (v̄ = mean v over the squad, n = heads)
cats         = squad points x 0.93
```

1. **Price each fighter (v).** P5 is a fighter's value per head in a 5-man squad (Stats below; between rungs, interpolate on a log scale).
   Multiply by the weapon grade, armour and race factors; at stats 20 or below use the low-stats gear factors.
2. **Average the fighters (v̄)**, weighting each fighter type by its count.
3. **Scale by size**: 5 x v̄ x (n / 5)^1.30. Fighters help each other, so 10 men are worth 2.46 times 5 men.
4. **Convert to cats**: points x 0.93.

The [Squad point calculator](https://claude.ai/artifact/2mAN6eHNppsYh2dMjpRyox) does these steps as you type and shows win odds
against the role squads.

One unit on its own is n = 1: 0.62 x v. Its share of a squad is squad points / n, which grows with squad size.

**City guard**: 8 Greenlanders, every stat 15, medium armour, Catun No.3. P5(15) = 219 (log-halfway between 177 and 270), factors 1;
5 x 219 x (8 / 5)^1.30 = 2,010 points, about 1,870 cats.

**Vanilla Mercenary patrol** (all heavy Samurai armour):

| Fighter | Stats | P5 | Weapon | Armour | v |
| --- | --- | --- | --- | --- | --- |
| Captain x 1 | 45 | 942 | Catun Scrapmaster, level 35: 0.90 | heavy: 0.66 | 560 |
| Mercenary x 5 | 35 | 623 | Metal Purity, level 20: 0.71 | heavy: 0.66 | 292 |

v̄ = (560 + 5 x 292) / 6 = 337; 5 x 337 x (6 / 5)^1.30 = 2,135 points, about 1,990 cats. Measured: 2,140 (21.4 Dust Bandits).

**Vanilla Samurai Conscripts Benchmark**: 5 Samurai Conscripts (`54292-rebirth.mod`) as the base game makes them: combat stats 28
(randomised by up to 7), a Naginata from Metal Purity (level 20), Leather Shirt, Conscript Leather Armour, Samurai Clothpants and Flared Helmet
(armour grade 1; a Bandana 20% of the time), races from the United Cities' weights (Greenlander 150, Scorchlander 150, Shek 50, Hive kinds 30,
Skeleton 1). Costed as 2 Greenlanders, 2 Scorchlanders and 1 Shek in the medium kit: P5(28) = 447, weapon 0.74 (blended), v = 332 / 308 /
395, v̄ = 335, 5 x 335 = 1,676 points (about 1,560 cats). Measured (`vanilla-lcv-conscripts`, 24 fights): 17.6 Dust Bandits,
1,760 points, 352 a head (90% 306-405), so the formula is about 5% low despite the Naginata and armour set being unmeasured.

## Factor tables

Against the baseline fighter: a Greenlander in medium armour (Chain Shirt, Mercenary Leather Armour, reinforced Cargopants, quality 50) with a
Catun No.3 katana (level 40). Ladder squads set every stat to the tier, athletics and strength included. Ranges are 90%.

**Stats** (P5, per head in a 5-man squad); between rungs P5 = P_low x (P_high / P_low)^((stats - low) / (high - low)):

| Stats | 10 | 20 | 30 | 50 | 70 |
| --- | --- | --- | --- | --- | --- |
| P5 | 177 | 270 | 507 | 1,158 | 2,233 |
| Step from the rung below | | x1.53 | x1.88 | x2.28 | x1.93 |
| Range | x1.07 | x1.07 | x1.07 | x1.03 | x1.07 |

**Size**: the multiplier on v̄ is 5 x (n / 5)^1.30 (exponent 1.30 ± 0.01).

| Heads | 1 | 2 | 3 | 4 | 5 | 6 | 8 | 10 | 12 | 15 | 20 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Multiplier | 0.62 | 1.52 | 2.58 | 3.74 | 5 | 6.33 | 9.20 | 12.3 | 15.6 | 20.8 | 30.2 |
| Per head | 0.62 | 0.76 | 0.86 | 0.94 | 1 | 1.06 | 1.15 | 1.23 | 1.30 | 1.39 | 1.51 |

**Weapon grade** (katana, stats 30 to 70; log-interpolate between maker levels):

| Grade | Level | Factor | Range |
| --- | --- | --- | --- |
| Unknown / Rusted Junk | 5 | 0.65 | 0.59-0.71 |
| Metal Purity / Refitted Blade | 25 | 0.73 | 0.66-0.80 |
| Catun Scrapmaster / Catun No.3 | 40 | 1 | baseline |
| Edgewalkers / Edge Type 1 | 70 | 1.34 | 1.22-1.49 |
| Cross / Meitou | 100 | 1.64 | 1.48-1.83 |

**Armour** (quality 50, stats 30 to 70):

| Armour | Pieces | Factor | Range |
| --- | --- | --- | --- |
| Medium | Chain Shirt, Mercenary Leather Armour, reinforced Cargopants | 1 | baseline |
| Light | Leather Shirt, padded Cargopants | 0.76 | 0.70-0.84 |
| None | | 0.67 | 0.62-0.74 |
| Heavy | Chain Shirt, Samurai Armour, Helmet, Legplates, Boots | 0.66 | 0.60-0.72 |

Heavy Samurai armour cuts damage (x0.85), combat speed (x0.94) and dodge more than it saves.

**Gear at stats 10 and 20** (in place of the two tables above; blend between them from 20 to 30):

| Kit | Factor | Range |
| --- | --- | --- |
| Medium armour, Catun No.3 | 1 | baseline |
| Light armour, Catun No.3 | 0.85 | 0.77-0.94 |
| No armour, Catun No.3 | 0.82 | 0.77-0.88 |
| No armour, Rusted Junk | 0.67 (0.82 x 0.82) | weapon part 0.75-0.91 |

**Race** (stats 50, baseline kit; a race not listed counts as 1 until measured):

| Race | Factor | Range |
| --- | --- | --- |
| Skeleton | 3.24 | 2.64-3.97 |
| Soldierbot | 2.65 | 2.20-3.20 |
| South Hive soldier | 1.25 | 1.04-1.50 |
| Shek | 1.19 | 0.98-1.43 |
| Hive soldier | 1.07 | 0.91-1.26 |
| Greenlander | 1 | baseline |
| Cannibal | 0.95 | 0.81-1.11 |
| Scorchlander | 0.93 | 0.80-1.09 |
| Hive prince | 0.89 | 0.76-1.05 |
| Hive worker | 0.82 | 0.69-0.97 |
| Fogman (Deadhive Worker) | 0.55 | 0.47-0.65 |

## Adding a squad

1. List each fighter type with its count, stats, weapon, armour and race (for a vanilla template: the members' `combat stats`, `race`,
   `weapon level` maker and clothing).
2. Cost it as above; points per head = squad points / heads.
3. In `Initialize`, `DefineSquadType(id, name, template, faction, heads, pointsPerHead, baseTier)` for a new type (`<modId>:<name>`), or
   `SetSquadValue(id, pointsPerHead, baseTier?)` to reprice any type ([squad-stock.md](squad-stock.md)).
4. Base tier: the ladder tier nearest the per-head value by ratio (Recruit 30, Veteran 50, Elite 70). A promoted person is worth the type's
   value times the tier factor over the base tier's (1 / 2.5 / 5).
5. Hire price = points per head x heads x 0.93 cats. NPC factions have endless cats; they pay in goods.

The balance runner's role squads and their stats and kit: [squad-stock.md](squad-stock.md) "Roles". Roles cheaper than any ladder squad use the
vanilla Dust Bandit fighter (combat stats 15, junk blades, rags), measured at 121 points a head in its squad of 10.7.

## When to measure instead

- **Vanilla templates**: weapon makers and clothing lists say what a character may wear, not what it wears. Over 33 measured templates the
  formula misses by x1.56 (geometric spread), stats alone by x1.67. Logistics Core uses the 35 measured templates as they are.
- **Ranged squads**: the arena lines squads up 40 apart and every ladder is melee; the Anti-Slavers' crossbow squad rated 18,600 a head.
- **Animals, unlisted races, other weapon classes**: only the katana grade ladder and the listed races are measured.
- **Below stats 10, above 70, or outside 2 to 20 heads**: no rung there; use the Dust Bandit squad below stats 10.
- **Another engine or mod list**: engine changes moved elites by up to x2 (Kral's Chosen 1,359 to 821 a head, Meitou 0.24.3 to 0.26.3);
  Logistics Core keeps a measurement only while the loaded template's size is within 10% of the measured size.

## Testing behind the figures

2,059 fights on base-game data, Meitou v0.26.3-nightly.20261206, SquadArena commit 5078678, one joint fit.

- **Arena**: the SquadArena mod spawns two squads 40 apart in the arena save and logs the winner (`fights.jsonl`).
- **Yardstick**: each squad fights groups of Dust Bandits that grow x1.6 after every win until the first loss, 24 fights. A squad that beats
  60 Dust Bandits is rated again against units of 5 veterans (stats 50, medium armour, Catun No.3), 16 fights.
- **Fit**: one Bradley-Terry model over every fight, strength = size^k x tier x grade x armour x race, separate gear factors at stats 10 and
  20, maximum likelihood with light damping (`analysis/fit.py`).

| Run | Measured | Fights |
| --- | --- | --- |
| `vanilla-lcv-01` to `-10`, `vanilla-lcv-patrols` | armour ladder at stats 30 and 50, weapon grade ladder at 30, 50 and 70, race ladder (11 races) at 50, 36 vanilla templates, the 16 faction patrols | 1,603 |
| `vanilla-lcv-cap`, `-cap2`, `-cap3` | squads that beat 60 Dust Bandits, against 5 veterans | 240 |
| `low-a`, `low-b` | stats 10 and 20: medium, light, no armour, Rusted Junk with no armour | 192 |
| `vanilla-lcv-conscripts` | Vanilla Samurai Conscripts Benchmark, 5 conscripts as spawned | 24 |

5-man squads carry the ladders at stats 10 to 50; stats 70 uses 2-man squads (5 elites beat the whole ladder), and a 2-man stats 50 squad
measures size.

Data: [SquadArena `results/lcv-values`](https://github.com/Meitou-Modding-Ecosystem/SquadArena/tree/beta/results/lcv-values) (`fights.jsonl`,
`fights-vets.jsonl`, `fit.json`, `templates.csv`, `ladders.csv`, `heads.json`, `jobs/`, `analysis/`); squads in SquadArena `squads/lcv` and
`squads/factions`; reports on [SquadArena #47](https://github.com/Meitou-Modding-Ecosystem/SquadArena/issues/47), SquadArena PRs #75 and #76,
and Logistics Core PR #64 (`LogisticsSeed/vanilla-squad-points.json`).

To reproduce:

1. Refit: in SquadArena `results/lcv-values/analysis`, `python3 fit.py` (numpy, scipy) rewrites `fit.json` from the two fights files.
2. Re-rate a squad: copy a fights file into a folder's `squad-rating-runs/` and run `SquadRating report` (for the veterans file, set
   `"yardstick"` to `squads/lcv/armour/medium-50.json`).
3. New fights: build SquadArena at the commit in `jobs/<job>.ref` (5078678), then `SquadRating rate <squad file> --fights 24` for each line of
   `jobs/<job>.txt` (the cloud wrapper `job.sh <job>` resumes).
4. Template values: with `KENSHI_PATH` set, `python3 templates.py` prints the formula beside the measurement for every template.

The November 2026 runs on Meitou 0.24.x (price sheets, SquadArena #40, #41, #48; weapons, groups and chase, #49 to #52; patrol and animal
values, #55) are superseded by this series.
