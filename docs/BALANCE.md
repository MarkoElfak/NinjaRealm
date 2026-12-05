# Combat prototype balance

The first balance pass for the combat prototype (step 7). All numbers come from `BalanceRunner`, which plays each matchup with 20 seeds from both sides of the board (40 fights), so seed and side luck cancel out. The values live in `PrototypeContent`; see `docs/ARCHITECTURE.md` for how to change them.

## Goals

* Several builds can win: no build of five ninjas without weapons should win less than 40% or more than 60% overall.
* Fights last about 20 to 35 seconds and rarely reach the 45 second timeout.
* Enemy lineups get harder in difficulty order, and the hardest can still be beaten by a good, fully geared lineup.

## Builds

Five ninjas each, no weapons. Cells are the row team's win rate.

| | Fire burn | Water sustain | Earth bruisers | Blades and spells | Medics | Overall |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Fire burn | – | 48% | 50% | 80% | 53% | 58% |
| Water sustain | 53% | – | 70% | 45% | 15% | 46% |
| Earth bruisers | 50% | 30% | – | 80% | 50% | 53% |
| Blades and spells | 20% | 55% | 20% | – | 70% | 41% |
| Medics | 48% | 85% | 50% | 30% | – | 53% |

Average fight: 32.8s (matchup averages from 21.6s to 44.5s). Timeouts: 32 of 400 fights, almost all in Water sustain against Medics, where both sides heal. Every build has counters and good matchups, like rock, paper, scissors.

## Enemy lineups

> Since the campaign, there are 24 enemy lineups and their levels live on the campaign's stages (see Campaign below). The tables below are from before the persistent roster, with the first five lineups at equal levels. `ProgressionTests.StarterTeam_UsuallyBeatsTheFirstOpponent` checks that a new save's team beats Bandit Patrol at least 60% of the time.

The five enemy lineups played against each other:

| | Bandit Patrol | Ember Clan | Tide Shrine | Stone Fortress | Shogun's Guard | Overall |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Bandit Patrol | – | 0% | 0% | 0% | 0% | 0% |
| Ember Clan | 100% | – | 43% | 0% | 0% | 36% |
| Tide Shrine | 100% | 58% | – | 3% | 0% | 40% |
| Stone Fortress | 100% | 100% | 98% | – | 0% | 74% |
| Shogun's Guard | 100% | 100% | 100% | 100% | – | 100% |

Difficulty goes up in order (difficulty 1 to 5). Example player lineups against them:

| Player lineup | Bandit Patrol | Ember Clan | Tide Shrine | Stone Fortress | Shogun's Guard |
| --- | ---: | ---: | ---: | ---: | ---: |
| Five ninjas, no weapons (Fire burn) | 100% | 50% | 5% | 0% | 0% |
| Six ninjas, Fire, with weapons | 100% | 100% | 100% | 75% | 0% |
| Six ninjas, Water, with weapons | 100% | 100% | 100% | 100% | 50% |

So the first two lineups can be beaten with the starter roster, the middle ones need a full board and weapons, and Shogun's Guard needs a full, well-geared board with the right synergies.

## Ninjas

Across all build fights:

| Ninja | Fights | Damage per fight | Heal + shield per fight | Survived |
| --- | ---: | ---: | ---: | ---: |
| Daichi | 1120 | 289 | 100 | 13% |
| Goro | 960 | 967 | 38 | 33% |
| Hana | 640 | 548 | 577 | 27% |
| Jiro | 800 | 546 | 165 | 19% |
| Kaito | 960 | 974 | 0 | 20% |
| Mei | 1280 | 1441 | 1 | 51% |
| Nami | 640 | 1289 | 32 | 60% |
| Saya | 800 | 689 | 854 | 43% |
| Takeshi | 960 | 400 | 924 | 36% |

Mei and Nami are the main damage dealers, as backline mages should be, and survive most because they stand behind the front line. Daichi is a pure tank: low damage and low survival, since he takes the hits.

## Changes in this pass

Before the pass, Water sustain won 82% overall and beat Fire burn every time, while the Earth build won only 5%.

| What | Before | After | Why |
| --- | --- | --- | --- |
| Overtime damage per step | +25% | +35% | End stalled fights sooner. |
| Overtime healing and shields | No change | -25% per step | Sustain teams can't outheal overtime. |
| Water (2) heal every 4s | 8% | 5% | Water healed too much for free. |
| Water (3) heal every 4s | 14% | 8% | Same. |
| Tide Blessing heal | 20% | 15% | Same. |
| Riptide Guard shield | 30% | 25% | Takeshi was too hard to kill. |
| Fire (2) burn | 3% over 3s | 4% over 2s | Fire did too little before burns ran out. |
| Fire (3) burn and healing cut | 6% over 3s, 30% | 8% over 2s, 40% | Fire's answer to healers. |
| Earth (2) | 20 armor | 20 armor and 20 magic resist | Earth melted to mages. |
| Earth (3) | 40 armor, allies 10 | 40 of each, allies 10 of each | Same. |
| Stoneskin shield | 25% | 30% | Saya needed more impact. |
| Fire Lotus damage | 200 | 130 | Mei one-shot backlines. |
| Whirlpool damage and stun | 150, 2s | 110, 1.5s | Nami's stun decided too many fights. |
| Quake Hammer damage and stun | 220%, 1.5s | 200%, 1s | Same for Goro. |
| Mei and Nami max mana | 60 | 70 | Fewer casts per fight. |

## Income

The Mint and the Steel Mine pay for coming back, not for waiting. The numbers are in `PrototypeContent` and the Progression asset.

| Building | Per hour at clan level 1 | Per clan level | Stores | Full store at clan level 1 |
| --- | --- | --- | --- | --- |
| Mint | 40 Gold | +5 | 8 hours | 320 Gold |
| Steel Mine | 4 Steel | +1 | 8 hours | 32 Steel |

* A win against the first opponent pays 90 Gold and 5 Steel, so a full Mint is worth about three and a half easy wins and a full Steel Mine about six.
* A full Mint buys one Common recruit (200 Gold) with some left over. A full Steel Mine pays for one forge (20 Steel) and most of a second.
* Fights should stay the main source of Gold. If players stop fighting between collections, lower the Mint before raising fight pay.

## Karma

Karma levels up ninjas, lights altar slots and pays the Karma part of a Legendary rune. It comes from three places only:

1. **Runes on the altar (the main source).** Every set rune makes Karma by its rarity and rank, slowly, and the altar holds 12 hours of it before it stops filling. Collect it from the rune rail on the village screen or the Shrine's Runes tab.
2. **Bosses.** A boss's first clear pays 250 Karma per chapter number (250, 500, 750). Other stages, clan levels and star chests pay none, and content validation flags a non-boss stage that pays Karma.
3. **Purchases (later).** `ProgressionDefinition.karmaPacks` lists packs of 500, 1,200 and 3,000 Karma for the store. Nothing sells them yet; `ProfileService.TryGrantKarmaPack(packId, transactionId)` pays one out once the store confirms a payment, and never twice for the same transaction.

A new save starts with 100 Karma.

| Rarity | Rank I | II | III | IV | V |
| --- | --- | --- | --- | --- | --- |
| Common | 2 an hour | 3 | 4 | 5 | 6 |
| Rare | 4 | 6 | 8 | 10 | 12 |
| Epic | 6 | 9 | 12 | 15 | 18 |
| Legendary | 10 | 15 | 20 | 25 | 30 |

* One Common rune collected twice a day makes 48 Karma a day, about two early ninja levels. A mid-game altar (four runes, say a Rare II, an Epic III and two Commons) makes about 24 an hour, or up to 576 a day. A full altar at rank V with a Legendary makes up to 120 an hour.
* The rates are `RuneOffer.karmaPerHour` (rank I, per rarity) times `RuneRankStep.karmaBasisPoints` (x1.5, x2, x2.5 and x3 for ranks II to V). The 12 hour store is `runeKarmaStorageHours`.
* When a rune is set, taken out, ranked up or sold, the Karma made so far is kept at the old rate and the new rate counts from then on.
* **Walk after the change** (seeds 1 to 3, walker collecting once a day): the whole campaign took 201, 198 and 193 fights against 204, 175 and 172 with clan level Karma, and the team ended at an average level of 12.3 to 12.8 instead of 14.0 to 14.8. Chapter 1 took 21 / 43 / 32 fights (was 21 / 37 / 14) and chapter 2 took 63 / 38 / 61 (was 61 / 26 / 23). Early chapters feel the slower Karma most, because the first runes make little. If chapter 1 drags, raise the Common rate or the starting Karma before giving clan levels Karma back.

## Runes

The Shrine's runes are worth about 6 to 8 ninja levels at the end of the game. One level adds 4% health and attack damage; a mid-game altar (4 slots at rank III, around clan level 7) adds roughly 12 to 15% power, and a full one (6 slots at rank V with a Legendary) about 25 to 30%.

| Rarity | Buy | Rank II / III / IV / V | Total to rank V | Offer weight |
| --- | --- | --- | --- | --- |
| Common | 300 Gold | 150 / 300 / 450 / 600 | 1,800 Gold | 55, always for sale |
| Rare | 800 Gold | 400 / 800 / 1,200 / 1,600 | 4,800 Gold | 32 |
| Epic | 2,000 Gold | 1,000 / 2,000 / 3,000 / 4,000 | 12,000 Gold | 11 |
| Legendary | 5,000 Gold + 200 Karma | 2,500 / 5,000 / 7,500 / 10,000 | 30,000 Gold | 2 |

Ranks II to V need clan level 3, 6, 9 and 12. The home village's Seal costs 25% less. Selling returns half the Gold spent.

Altar slots open at clan levels 1, 2, 4, 7, 10 and 14 and cost 0, 40, 80, 150, 250 and 400 Karma to light. A slot pays for itself in Karma within a few days once a rune is in it.

Guard rails: two runes covering the same ninjas can't raise the same stat (a Seal may stack with a rune for everyone), one Legendary at a time, and Fortune runes only raise normal fight pay and building income, never chests or first win Gold. The campaign walk lights slots and fills them with Common runes for their Karma, but never ranks them up or buys rarer ones.

## Campaign

Three chapters of eight stages. Every fourth stage is an elite and every eighth a boss.

| Chapter | Enemies | Levels | Weapons | Boss | Boss reward |
| --- | --- | --- | --- | --- | --- |
| 1 Bandit Hills | 3, then 4 from 1-5 | 1, 2, 2, 3, 3, 3, 4, 4 | none, then one component | Moss Troll with 3 ninjas (Troll's Den) | Mei |
| 2 Ember Valley | 4, then 5 from 2-5 | 7, 8, 10, 11, 12, 13, 14, 14 | components, a few combined | Ember Dragon with 4 ninjas (Dragon's Lair) | Jiro |
| 3 Tide Coast | 5, then 6 from 3-5 | 25, 28, 31, 33, 35, 37, 39, 40 | combined | Abyssal Kraken with 5 ninjas (Kraken's Tide) | Nami |

* **Pay.** Every fight pays by the stage's reward tier, which goes up every five stages (tier 1 for 1-1 to 1-5, tier 5 from 3-5). Tier `t` pays `60 + 30t` Gold, `5t` Steel and `20 + 10t` clan XP for a win, and has a `30 + 10t` percent chance of a component.
* **First clear.** `200t` Gold and a certain component. Elites add 20 Steel per chapter number, enough for a forge in chapter 1. Bosses add a ninja and 250 Karma per chapter number.
* **Stars.** 1 for the win, 2 with at least half the team standing, 3 with nobody fallen. Each chapter has chests at 8, 16 and 24 stars: Gold and Steel (300 and 20 per chapter number), more Gold and Steel (500 and 30 per chapter number), and a combined weapon (Wind Boots, Kusarigama, Dragon Fan). The last chest needs three stars on every stage.
* **Pace.** The targets are about 15 fights for chapter 1, 40 for chapter 2 and 80 for chapter 3. Clan XP is the clock behind that: the team grows to 4 at clan level 2, to 5 at level 5 and to 6 at level 9, which the walker reaches about when the enemy teams grow at 1-5, 2-5 and 3-5. With the earlier steps (3, 6 and 10) the fifth stage of each chapter was a wall of 8 to 20 fights that no level could soften, because a team one ninja short loses whatever the levels are.
* **Checking it.** **Ninja Realm > Balance > Walk the Campaign** plays the campaign three times with `CampaignWalker` and writes the fights per stage and chapter to `Logs/campaign_walk.md`. The walker is a plain player: strongest ninjas, altar slots lit and filled with Common runes, the altar's Karma collected once a day (every 10 fights), Karma into the lowest level, Dojo offers that help, chests opened at once, and a fight on the stage before after two losses in a row. A real player who places ninjas well needs fewer fights.

### Walks behind these levels

100 walks (seeds 1 to 50 and 101 to 150), fights per chapter:

| Chapter | Target | Median | Middle half of the walks | Of which the boss (median) |
| --- | --- | --- | --- | --- |
| 1 Bandit Hills | 15 | 18 to 20 | 10 to 25 | 4 to 6 |
| 2 Ember Valley | 40 | 33 to 36 | 20 to 53 | 10 to 12 |
| 3 Tide Coast | 80 | 87 | 69 to 120 | 20 to 34 |

What the walks showed:

* **Stars and team size count for far more than levels.** A level adds 4% to health and attack damage; a star multiplies them by 1.6 and a fifth ninja adds a quarter of a team. So enemy levels run well ahead of the player's: the walker clears chapter 3 (enemy levels 25 to 40, one star) with six ninjas at level 13 or 14 and two stars on average. If that reads badly on the stage card, the fix is a star rank for the whole enemy lineup on `StageDefinition`, not higher levels.
* **Bosses are the walls.** A boss star is worth about fifteen levels, so each boss takes a third of its chapter. Three-star bosses were too much: a three-star Jiro at level 15 took a median of 44 fights and a three-star Goro at level 36 took 56, so all three bosses fight at two stars and the last one makes up the difference in levels.
* **Luck in the Dojo is the spread.** The same levels take between 93 and 331 fights for the whole campaign depending on which ninjas and shards the Dojo offers. Chapter 3 has the widest spread.
* **Boss creatures** (seeds 1 to 3) replaced the two-star boss ninjas. A creature fights at its stage's level beside one-star ninjas and stands on the enemy tiles under it. Tries on 1-8 / 2-8 / 3-8: 12 / 16 / 17, 1 / 7 / 1 and 5 / 6 / 7. Chapters took 36 / 45 / 101, 45 / 30 / 80 and 32 / 20 / 82. The Abyssal Kraken needed the most: at 3800 health it fell in one try on every walk, and stepping it up to 11000 health and 140 attack damage only reached a median of 5 tries, because a strong walk comes to 3-8 well ahead of it. It stays at 9000 health and 125 attack damage, where chapter 3 is on its target. If the bosses should be bigger walls, give the creatures a star rank of their own rather than more stats.
* The first pass (levels 1 to 26, three-star bosses in chapters 2 and 3, team steps at 3, 6 and 10) took a median of 26, 68 and 40 fights, with 44 of chapter 2's fights on its boss and chapter 3 over in one try per stage until its boss.

## Boss Arena

Three free fights a day shared by the three bosses, then up to three more for 200, 400 and 800 Gold. Only a kill pays, and each boss pays its own way. The first kill at each rank pays a bonus once.

| Boss | Ranks I to V (level) | A kill pays (rank I to V) | First kill adds (rank I to V) |
| --- | --- | --- | --- |
| Moss Troll | 6, 12, 20, 30, 40 | 25 to 80 Steel and 1 or 2 components (some ranks a chance of one more) | 50 to 160 Steel and 1 to 3 components |
| Ember Dragon | 16, 24, 32, 42, 52 | 40 to 120 Karma and a 10% to 35% chance of a new rune | 100 to 300 Karma; ranks III and V a certain rune |
| Abyssal Kraken | 42, 50, 58, 66, 75 | 300 to 1000 Gold and 1 to 3 ninja shards | 800 to 2500 Gold and 1 to 3 shards |

* A rune drop is a rune the player doesn't own, weighted like the Shrine's offers; with every rune owned it pays 100 Karma instead. Shards go to owned ninjas of the boss's element first, so the Kraken feeds Water ninjas.
* Rank I sits a few levels above the boss's campaign stage because the boss fights alone, without the stage's ninjas or tiles. These levels are a first guess and have not been walked yet; the next step is a walker pass that fights each rank with the team the campaign walk has when it beats the boss.

## Board tiles

From stage 1-3 on, every stage puts special tiles on the board (see `docs/ARCHITECTURE.md`, Board tiles). A good tile is meant to be worth about three to five levels to the right ninja; a level is +4% health and attack damage.

| Tile | Bonus | Drawback |
| --- | --- | --- |
| Ember Brazier | Fire: +20% attack damage | Earth: -20 armor and magic resist |
| Sacred Spring | Water: +25% heals and shields, +20 starting mana | Fire: -20% attack speed |
| Stone Ridge | Earth: +30 armor and magic resist | Water: -15% attack speed |
| High Ground (back two rows) | Mystic and Medic: +1 range | Vanguard and Blademaster: -30% move speed |
| Barricade (front row) | Vanguard: a shield of 20% max health for 8s | Mystic and Medic: -15% max health |
| Blood Altar | Everyone: +25% attack damage | Everyone: -15% max health |
| Gale Peak | Everyone: +25% attack speed | Everyone: -20 armor and magic resist |
| Meditation Stone | Everyone: +30 starting mana | Everyone: -20% attack speed |
| Mud Flats | Everyone: +25 armor and magic resist | Everyone: -40% move speed |

* Stages put 1 to 3 tiles on the player's half in chapter 1 and 2 to 5 later, and from 1-6 on, 1 to 3 on the enemy's half under the enemies they help (or under the boss creature on a boss stage (`TileTests.EnemyTiles_LieUnderAnEnemyOrBossTheyHelp` checks that).
* The walker moves ninjas off tiles that only hurt them and puts the ninja a tile helps most onto it. It leaves trade-off tiles alone, so a real player who uses them well needs fewer fights.
* **Walk with tiles** (seeds 1 to 3): 211, 155 and 174 fights (was 201, 198 and 193). Chapters took 18 / 74 / 119, 45 / 26 / 84 and 25 / 42 / 107. The team ended at an average level of 10.8 to 12.5 and 2.1 to 2.3 stars. The longest stages were Stone Fortress (3-5: 46 and 20 tries on seeds 1 and 2), Shogun's Guard (3-8: 26 tries on seed 3), Smoke Temple (2-7: 22 on seed 1) and Coast Road (3-1: 16 on seed 3). Stone Fortress puts two Stone Ridges and a Barricade under its enemies; if it stays a wall, take one Stone Ridge off it first.

## Next

* Water sustain against Medics still times out often. A third sustain counter (for example a class with anti-heal) would help once there are more ninjas.
* Re-run the report after adding ninjas, traits or weapons. The `BalanceRunner_PlaysBothSidesAndReports` test only checks that it runs; a menu item to print the full report in the editor would be a useful next step.
