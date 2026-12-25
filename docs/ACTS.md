# ACTS: the spec for act 2, THE BAIT

Status: spec. Nothing here is built. Base `d5459bc7`. Settled before this document (DESIGN §6.6): an act is a run of 10
missions, winning act 1 opens act 2 as a starting option, act 2 is a fresh run, soldiers retire, no bodies added.

**[probe]** = measured with a throwaway prototype on that base, never committed (§8). **(guess)** = nobody measured it.
**[argument]** = an opinion about fun, which no bot can measure.

## 0. The result, plainly

**The bar was met, at heat 4, by a small margin.** Bar, fixed before testing: a bot that plans with the rule beats a bot that
plays the same game with the same true prices and does not plan for it, by at least 20 points at heat 4, on exploration slots
and again on fresh slots with n >= 320 pairs. The core rule with the numbers specified here (§1.1 rules 1 to 5): **+20.6 ±3.3** (n = 320 fresh pairs, 46.6
against 25.9% wins). Its parts passed on exploration slots (+6: +21.2 ±4.5); the mission 1 and 2 ramp was first run on fresh slots.
Not in the probe, so not covered by that number: rule 6 and all of §2. ± is one standard error everywhere, so the true value is likely between 14 and 27.

What is weak, before anything else:

1. **At heat 0, where everybody starts act 2, the gap is +15.0 ±4.2** (n = 160), not 20.
2. **A very simple plan gets most of it.** "The healthiest soldier attacks last" is only 4.5 ±2.4 points behind the full plan (n = 640).
   The rule teaches one strong lesson; it is not a deep puzzle by itself. The new bodies in §2.1 are there to make the simple plan
   wrong sometimes, and that is a (guess).
3. **"No stalemates" was not met**: 1 of 320 in each arm. Act 1 on the same base has them too (§4.3). One traced case is a stand-off
   that the rule may help cause, so §1.1 has a rule against it, which was not measured.

## 1. The concept

**In player words.** *There is one mind behind all of them, and it can only look at one of you. It looks at whoever attacked last.
Every gun on the board turns to that soldier, and the rest of the squad could walk across the open. So the question every turn is
not who shoots, it is who shoots LAST, and where they will be standing when the turn ends.*

The act 1 habit it breaks: take the best shot first, then everybody ducks. In act 2 the best shot first leaves the worst-placed
soldier holding the bill, and ducking is worth nothing for five of the six.

### 1.1 The rule, complete

1. The soldier who made the squad's **last attack** is the **BAIT**. A shot, an offensive throw and an attacking verb are attacks. A
   shot on overwatch is not: only what you do on your own turn moves the bait.
2. While there is a bait, every **awake** hostile knows where they stand and **aims only at them**. It moves for a shot at them. It
   ignores everybody else, the captive included.
3. **A hit on the bait does 6 more damage** (2 more in mission 1, 4 in mission 2). Armor works after that.
4. The bait stays the bait, turn after turn, **until another soldier attacks**. If they go down, are carried or board, there is no
   bait, and until the next attack the hostiles fight as in act 1.
5. **Two things do not ask who the bait is:** a hostile already on overwatch fires at anybody who crosses its lane, and a blast hurts
   everybody it reaches (the 6 is for the bait only).
6. **Three rounds without an attack and the mind loses interest**: no bait. This ends a stand-off in which nobody dares to fire. *Not in the probe.*

Sleeping pods know nothing. There is no exception for bosses, crits or grenades beyond rule 5.

**Why it cannot be sidestepped.** Killing needs attacks and every attack names a bait. In the probe somebody was the bait in 73% of all turns,
walking turns included. THE CHOIR's beams existed on 15 to 35% of turns and could be shot around.

**Why 6.** With no extra damage planning is worth nothing (+3.8 ±4.0): being hit once more is an inconvenience. Results for +3, +5, +6, +8, double
and triple are all in §8. From +5 up the gap is 19 to 27 whatever the exact dial, so it is no lucky number.

### 1.2 What a good player does with it [argument]

- Picks the last attacker first: somebody healthy who can shoot and then get out of sight. Plans the turn backwards from there.
- Uses the freedom: the others flank, run for the objective and carry the wounded while the guns look elsewhere.
- Moves the enemy: hostiles walk to the bait, so next turn's bait on the other side pulls them back through your guns.
- Sometimes does not attack at all, because the last bait is safely out of sight.

It turns movement into the squad's reward. In act 1 that is missing: a bot that never moves when it already has a shot wins as often
as one that does (§7). Fun, tension and whether a person reads the board this way are not measured.

### 1.3 How the player sees it

- **The mark.** A ring of `Foe` red ticks around the bait and one thin line from every awake, shown hostile to them. Shape carries it as
  well as colour: a closed ring means now, an open dashed ring means "would be". `Vision.Shows` is asked before any line is drawn.
- **Before the click.** Aiming with a soldier puts the dashed ring on them and takes it off the bait. The odds card gets one row:
  `YOU WILL BE THE BAIT`.
- **The forecast tells the truth.** `Game.ComputeThreat` and the tile card read the same function as the AI: for the bait all guns and
  the extra damage, for the others `not aimed at`, with overwatch lanes still shown. A wrong number here kills the act.
- **End of turn.** The END TURN button says `BAIT: VEGA  ~7 dmg`. No pop-up.
- First sight, once: banner `THEY ALL LOOK AT ONE OF YOU` / `whoever attacks last`.

### 1.4 How missions 1 and 2 teach it

| | mission 1 (18x11) | mission 2 (18x11) | from mission 3 |
|---|---|---|---|
| extra damage on the bait | 2 | 4 | 6 |
| help | after the first attack a line on the briefing strip: `Attack last with somebody who can hide` | when the turn ends with the bait in the open, the mark flashes once | none |
| the player leaves with | they only shoot at one of us, and I choose who | the others can move | |

The ramp was measured, the help lines were not. The aware bot lost 4 of 320 runs in mission 1 and 20 in mission 2; the unaware one 6 and 33.
In act 1 mission 2 is the early hurdle as well (17 of 160).

## 2. What changes

### 2.1 The enemies

A new `Faction.Argus`, appended; act 2 fields only it. Bodies are today's, plus two new ones. All of this section is a (guess) until measured.

| body | from | question | rule | telegraph and counter |
|---|---|---|---|---|
| **STRAY** | m4 | are the others really free? | it is outside the mind: it aims at whoever it sees, as in act 1, without the extra damage | no line to the bait, broken outline; kill or avoid it before the others run |
| **LATCH** | m6 | what if I cannot hand it over? | after it hits the bait, the next attack does not move the bait. Once a round | its line is drawn double; pin, daze or kill it |
| MORTAR, BOMBARD (exist) | as today | who stands next to the bait? | rule 5 | their zone markers, as today |

At most one STRAY to a pod and two to a board; one LATCH to a board. They replace bodies already rolled. No bodies are added, at any
point. The two bodies exist to break "healthiest last" (§0.2). **If a round shows they do not, drop them** rather than keep two more things to learn.

The five ANSWER pods of act 1 stay: the measured version has them. SNIPER NEST needs care: its lock-on names a target of its own.
In act 2 it may only lock on to the bait.

### 2.2 The AI

One change: the squad a hostile plans against (`Game.WithKnown`) is cut to the bait. `Ai.Plan` itself is untouched. Every awake pod
learns the bait's position at the start of the enemy turn (`Learn`). STRAY skips both. `WithKnown` returns early when `Game.AiFog` is off, so the cut must stand before that line. Reaction shots do not go through that view, which is rule 5.

### 2.3 Objectives, places, finale

- The same objectives, extraction, boards, biomes, fog and height. Board size is not a lever.
- RESCUE gets easier in one respect, since nobody shoots at the captive while there is a bait. Watch it in the first round.
- One upper floor, as today. A bait indoors pulls hostiles through doors and stairs, which existing boards already allow.
- **Mid-boss:** the `ELITE` frame with a LATCH's rule.
- **Finale, THE EYE.** `Game.Finale.cs` keeps its shape. While at least one relay burns, the **last two** attackers are bait, so the first
  stage asks the question twice; with both cut there is one. When the ward comes back a relay burns again, and so does the second bait.
  The lift clock and the second try stay. (guess)

### 2.4 The squad, doctrines, rewards

Same draft, classes, ranks, gear, barracks and shop. **Three doctrines**, dealt only in act 2 (guess):

| doctrine | does | for whom |
|---|---|---|
| **THICK SKIN** | the first hit on the bait each round does not get the extra damage | the squad with one strong bait |
| **BLINDSIDE** | +20 crit for an attack by a soldier who is not the bait | the squad that passes it round |
| **OPEN GROUND** | soldiers who are not the bait move 2 tiles further | the squad that runs for the objective |

One row in `Synergy.All`, `THE LURE`: make = THICK SKIN, OPEN GROUND, SMOKE; pay = BLINDSIDE. Rewards for winning act 2: act 3 when it exists,
the faction on the SKIRMISH list, an achievement. No stat, no carry-over.

### 2.5 What stays the same on purpose

Two actions, cover and flank numbers, class verbs, map, pace of headcount, late HP, extraction. The player relearns one thing.

## 3. Difficulty

- **Act 1's curve unchanged**, `Mission.LateHp` and the answers included. The first idea was to trade them away for the rule. That passed at heat 4 as well, but at
  heat 0 it left +1.2 ±3.4: the game was so easy that the rule did not matter. Keeping them is also less to build.
- **Heat per act**, same table (`src/Heat.cs`). Act 2 has its own unlocked rung and starts at 0. RECRUIT is always selectable. `LossStreak` helps as in act 1.
- First dial if it is too hard: the extra damage. Do not go under 5: the rule fades. Second dial: late HP.

| wins in percent, search bot, focused build | aware | unaware | act 1 |
|---|---|---|---|
| heat 0 [probe], n = 160, act 1 on other slots | 85.6 | 70.6 | 81.2 |
| heat 4 [probe], n = 160 on the act 1 slots | 50.6 | 26.9 | 63.1 |
| **target heat 0** | 75 to 88 | at least 15 below | |
| **target heat 4** | 45 to 60 | at least 20 below | |

For a player who has the idea, act 2 is harder than act 1 at heat 4 and about the same at heat 0. Heat 2, 6 and 8 were not run.

## 4. Unlocking, screens, saves, and one test rule

### 4.1 Unlocking

`SaveGame.ActUnlocked(2)`: `TotalWins > 0`, or `LoadMetaHeat() > 0`, or the new `ActsWon` bit. Old profiles need no migration. **Not** `LoadBestHeatWon() >= 0`,
as the rejected spec had it: that returns 0 for a profile that has never won (the field defaults to 0), so act 2 would be open to everybody.
A win on any rung counts, RECRUIT included.

| screen | before | after |
|---|---|---|
| title | the DIFFICULTY card; under it one dim line, `ACT 2: win a run to open it` | an ACT row above it, by click or Up/Down (the title's own handler uses only Left/Right). Default: the last act played |
| win screen, first time | | `ACT 2 IS OPEN. They only look at one of you.` and a button to the draft with act 2 chosen |
| draft, map, CONTINUE | as today | the act is named |
| manual | listed as `???` | the page of the faction and its two bodies |

SKIRMISH, DAILY and LAST STAND read fixed faction arrays, so nothing leaks into them. The daily stays act 1.

### 4.2 The saves

`Run.GenerateMap(seed)` is **not touched**: its draws are the save format. After it, on a new run and in `SaveGame.FromDto`, a draw-free
`Acts.Restamp(run)` gives Combat, Elite and Boss nodes the act's faction. For act 1 it returns at once: the three golden map hashes must not move, and
three for act 2 are added.

| what | change | old files |
|---|---|---|
| `RunDto` | append `int Act` (0 and 1 both mean act 1), read before the restamp | load as act 1 |
| schema | an act 2 run is written as schema 3, an act 1 run still as 2; this build reads both | an older build refuses an act 2 file and does not play it as act 1 |
| `MetaDto` | append `ActsWon` (bits), `MaxHeatActs`, `BestHeatWonActs` (lists, from act 2), `LastAct` | missing = nothing won in act 2 |
| `Faction`, `UpId` | append `Argus`, three doctrines | new hashes in `PersistedEnums` |
| mission snapshot | the bait, as an index into the squad and never a name, and the rounds since the last attack | the shape changes once: an older snapshot is dropped and the mission restarts, as designed |

### 4.3 Stalemates

On this base the act 1 autopilot already stalls: 2 of 480 campaigns at heat 4. Four stalls were traced. In two (EVAC with act 2, RESCUE in plain act 1)
every hostile is dead and the bot paces instead of boarding. In the third a lone sleeping hostile is never looked for. The fourth is the
stand-off: four soldiers and one GRUNT, both waiting. Rule 6 is for that one. Fix the pacing in step 2 for both acts, or the "no stalemate" gate can never be passed.

### 4.4 Hooks for acts 3 and 4

One table row per act: `Act(number, name, faction, bodies, boss, doctrines, rule, unlock)`. Act 3 opens by the same bit mask. Act 4 is a row
with `Hidden = true`, and no screen may show a count such as "2 of 4" before it is found. Nothing more is decided here.

## 5. Text and look

- Names: act 2 THE BAIT, faction ARGUS, boss THE EYE, state BAIT. Not "hunted" (HUNTER is a hostile), not "marked" (MARK is the squad's verb).
- Tone: calm, singular, one voice from many mouths. `I SEE YOU.` · on a change of bait `YOU, THEN.` · when it loses interest `...`
- Sound, synth only: one held note, panned to where the bait stands; it steps up when the bait changes. No assets.
- The eight biomes unchanged: a ninth would move the `% All.Length` in `Biome.For` and with it act 1's boards.

## 6. Build order

Every step ends merged, green on `qa-sweep.sh --full`, with a screenshot for anything visible. Until step 6 act 2 is reachable only with
`SIGHTLINE_ACT=2`. Hooks are read in `Program.cs` above the `SIGHTLINE_BALANCE` entry point.

| # | step | size | restore flag | test |
|---|---|---|---|---|
| 1 | **The rule and its picture.** `Act` on the run, `Faction.Argus` with old bodies, bait, extra damage, view cut, mark, forecast, odds row, END TURN text | L | `SIGHTLINE_BAIT=0` | new BAITTEST: each clause of §1.1, card equals result, forecast equals AI, a save in mid-turn. SAVETEST: act 1 goldens unmoved. PAIRTEST |
| 2 | **The bot and the first round.** Ordering plan and strict unaware arm in `Game.Reference.cs`; the pacing fix; telemetry line | M | `SIGHTLINE_BOTBAIT=0` | n = 320 fresh, heat 4: **aware beats strict unaware by 20, or stop**. No stalemate in 320 |
| 3 | **The first two missions.** Ramp, help lines | S | `SIGHTLINE_BAITRAMP=0` | BAITTEST legs; screenshots of missions 1 and 2 as the player sees them |
| 4 | **STRAY and LATCH** | M | `SIGHTLINE_ARGUSBODIES=0` | BAITTEST legs; round: aware minus healthiest-last at least +10 (now +4.5), else drop them |
| 5 | **Finale and mid-boss** | M | `SIGHTLINE_TWOEYES=0` | LADDERTEST's finale legs for act 2 |
| 6 | **The door.** Unlock, title row, win card, per-act heat, meta fields, schema 3 | M | `SIGHTLINE_ACTDOOR=0` | SAVETEST, METATEST: fresh profile stays locked, old profile with a win opens, old run, future run |
| 7 | **Doctrines** | S | `SIGHTLINE_BAITDOCTRINES=0` | UPTEST, SYNERGYTEST |
| 8 | **Voice and note** | S | none, presentation | VOICETEST; PAIRTEST unmoved |
| 9 | **The ladder**, heat 0, 2, 4, 6, 8 | M | the act row's old values | §3 |

1, 2, 3 in that order: 2 is the last cheap place to stop. Then two lanes: 4, 5 (mission, AI) and 6, 7 (screens, saves). 8 and 9 last. All appended enum members land in step 1.

**Risks.** (a) The margin over the bar is under one standard error; step 2 repeats it on the real code. (b) Players may feel cheated when one hit takes
9 HP: the forecast must be right and visible before END TURN. (c) If "healthiest last" always works, the act is solved after three missions: step 4 is the test. (d) The GUNNER
and other tough classes gain, the SHARPSHOOTER loses, so the draft may narrow; nobody measured classes.

**Left out on purpose:** three floors, a second new faction, new objectives, a "taunt" button (it would make the choice for free), carry-over.

## 7. The yardstick: what act 1's own skills are worth

Act 1, heat 4, search bot, focused build, slots 20000 to 20159, n = 160 pairs. One skill at a time is taken out of what the bot plans with; the game is unchanged.

| blind to | wins | difference |
|---|---|---|
| nothing (2 stalemates; 7.2 turns a mission) | 61.9 | |
| shooting, then ducking | 47.5 | **-14.4 ±4.8** |
| the value of finishing a kill | 58.1 | -3.8 ±5.1 |
| its own cover | 59.4 | -2.5 ±4.9 |
| the target's cover from another tile (flanking) | 60.6 | -1.2 ±3.9 |
| progress to the objective | 60.6 | -1.2 ±5.0 |
| the worth of overwatch | 60.6 | -1.2 ±4.3 |
| the enemy's return fire, all of it | 63.1 | +1.2 ±5.2 |
| waking pods | 63.8 | +1.9 ±2.7 |
| moving at all when it already has a shot | 63.8 | +1.9 ±4.7 |
| the seven of these that are weights: return fire, cover, flanking, waking, kills, objective, overwatch | 47.5 | -14.4 ±5.0 |
| everything: the greedy bot | 10.0 | -51.9 ±4.5 |
| everything: march and shoot | 0.0 | -61.9 ±3.9 |

Read: **20 points is more than any single act 1 skill tested is worth**, so the bar is high, and a rule that reaches it matters more to the
result than cover or flanking does. Skills cover for one another, so single differences understate them. Limits: only the search is blinded, the greedy routines
it falls back on are not; and the bot blind to ducking still fears the return fire, so part of its loss is timidity.

## 8. The concepts and every arm

Six concepts were written down. The shares marked [probe] are measured, the others are (guess).

| concept | act 1 habit it breaks | why it cannot be sidestepped | bites on | fate |
|---|---|---|---|---|
| **THE BAIT**: they fight only the last attacker | best shot first, then all duck | every attack names one | 73% of turns [probe] | **chosen** |
| THE RISEN: the fallen get up unless a soldier reaches the body | kill from cover and stay there | every kill leaves a body | 18 to 31% of turns for the aware bot, 39 to 58% for one that ignores it [probe] | prototyped, rejected: a chore |
| THE HEIR: a dying hostile passes its strength to the nearest one that sees it | focus fire, one at a time | somebody always dies first | most kills | not prototyped: ends as more health |
| THE ECHO: every tile a soldier ends a turn on is shelled a round later | one good piece of cover | everybody ends somewhere | every turn | not prototyped: a bot with true prices steps off by itself, so little planning |
| THE TIDE: dead signal eats the board from the landing side | bait a pod and wait | it does not stop | every turn | not prototyped: a clock on board size, which is not a lever |
| THE RETURN SHOT: each attack is answered at once by one hostile that sees it | a free turn for the whole squad | every attack | most turns | not prototyped: the whole cost sits in the price of the shot |

**Three bots.** *Aware* plans with the rule. *Strict unaware* sees the true price of each action as if the turn ended there, including what an
attack takes off the others, and does not plan the order. *Loose unaware* (THE RISEN only) reaches bodies by accident and gives that no value. The bar is judged on the strict one.

### 8.1 THE BAIT, all arms, heat 4 unless named

"Trade" = late HP and answers off. Pairs by slot. Exploration = slots 20000 on; fresh = slots used by no earlier arm.

| arm | aware | unaware | gap | n |
|---|---|---|---|---|
| +0 damage | 86.2 | 82.5 | +3.8 ±4.0 | 160 |
| +3, **wrong prices**: the unaware bot did not see the +3 on its own next attack | 62.5 | 42.5 | ~~+20.0 ±6.0~~ void | 80 |
| +3, damage priced right | 52.5 | 51.2 | +1.2 ±5.8 | 80 |
| +5, the same | 51.2 | 31.9 | +19.4 ±4.8 | 160 |
| +8, the same | 36.2 | 8.8 | +27.5 ±6.2 | 80 |
| *all arms below: two more mispricings of the unaware bot removed* | | | | |
| double damage | 66.2 | 51.2 | +15.0 ±4.9 | 160 |
| triple damage | 53.8 | 34.4 | +19.4 ±4.6 | 160 |
| +6 | 50.6 | 29.4 | +21.2 ±4.5 | 160 |
| +8 | 46.2 | 23.1 | +23.1 ±4.5 | 160 |
| triple, trade | 74.4 | 51.2 | +23.1 ±4.8 | 160 |
| +8, trade | 73.1 | 46.2 | +26.9 ±5.1 | 160 |
| +6, trade | 74.4 | 48.1 | +26.2 ±4.9 | 160 |
| **fresh 40000**: +6, trade | 76.2 | 50.6 | **+25.6 ±3.4** | 320 |
| the same, heat 0 | 88.1 | 74.4 | +13.8 ±3.9 | 160 |
| **fresh 50000**: +2/+4/+6, trade | 71.9 | 49.7 | **+22.2 ±3.5** | 320 |
| the same, heat 0 | 87.5 | 86.2 | +1.2 ±3.4 | 160 |
| fresh 60000: +6, no trade, heat 0 | 83.8 | 66.2 | +17.5 ±4.5 | 160 |
| fresh 60000: **as specified (+2/+4/+6, no trade)**, heat 0 | 85.6 | 70.6 | +15.0 ±4.2 | 160 |
| **fresh 70000: as specified (+2/+4/+6, no trade)** | 46.6 | 25.9 | **+20.6 ±3.3** | 320 |

Three versions were confirmed on fresh slots because the spec changed twice, after the heat 0 results; all three passed.

"Healthiest last" against strict unaware, fresh: +15.9 ±3.5 (40000, n = 320), +27.5 ±4.9 (50000, n = 160), +21.2 ±4.9 (70000, n = 160). Exploration: +3 +3.8 (n = 80,
before the last price fixes), double +10.0 ±4.7, +6 +15.6 ±4.3, +6 with trade +25.0 ±5.2 (n = 160 each). Aware against healthiest last: +9.7 ±3.3, -3.8 ±4.3 and +2.5 ±5.3; pooled +4.5 ±2.4.

- **The rule changes the chosen action** in 32% of decisions and on 53% of turns (40 campaigns, +6 with trade).
- **Turns per mission**: aware 7.1, unaware 7.7, act 1 7.4.
- **Stalemates**: as specified 1 of 320 in each arm at heat 4, 2 of 160 in each at heat 0. Worst fresh arm: 4 of 320 (50000, aware).
- Trade without the rule: 68.8, act 1 on the same slots 58.8 (n = 160). The greedy bot in act 2: 8.8 (n = 80).

### 8.2 THE RISEN, all arms, heat 4, exploration slots only

A fallen hostile stands up unless a soldier gets there. Reach 0 = onto the tile, 1 = next to it. Fuse 1 = by the end of the next turn, 0 = by the end of
this one. *Stepper* = strict unaware: the true value of stepping on a body, no plan. *Reflex* = always send the nearest soldier.

| variant | aware | stepper | reflex | loose unaware | n |
|---|---|---|---|---|---|
| reach 1, fuse 1, full HP | 48.1 | | 48.8 | 6.2 | 160 |
| reach 0, fuse 1, full HP | 38.8 | | 33.8 | 1.9 | 160 |
| reach 0, fuse 1, half HP | 40.0 | 35.0 | 45.0 | 5.0 | 80 |
| reach 0, fuse 0, full HP | 12.5 | 10.0 | 11.2 | 0.0 | 80 |
| reach 0, fuse 0, half HP | 25.0 | 8.8 | 15.0 | 0.0 | 80 |
| the same, four other planners | 20.0, 23.8, 25.0, 21.2 | 8.8 | | | 80 |
| reach 0, fuse 0, half HP, trade | 30.0 | 22.5 | 26.2 | 0.0 (2.5 with a true kill price) | 80 |
| reach 1, fuse 0, half HP, trade | 36.2 | 42.5 | 37.5 | 5.0 | 80 |

Against the loose bot this passes the bar twice over (+41.9 ±4.1 in the first row). It was still rejected: a reflex does as well as a plan, so the 42 points are the price
of not doing a chore. Best gap against the strict bot: +16.2 ±5.2, and +7.5 ±6.1 once the act was made winnable.

### 8.3 Tried and rejected

| concept | true number | why it fell |
|---|---|---|
| **THE CHOIR**: hostiles joined by beams take 1 damage, a runner snaps the beam | heat 0 +7.8 ±2.5 (n = 320), heat 4 +10.0 ±4.2 (n = 160). Reach 9 and 14 at heat 4: +8.1 and +12.5 ±4.4 to 4.9. +2/+3 damage on snapped hostiles: no gain. The first claim, +31.9, compared with a bot that believed it did full damage | beams on 15% (heat 0) to 35% of turns, and the squad shoots the unjoined ones |
| THE RISEN | §8.2 | upkeep, not a decision |
| THE BAIT at +0 and +3 | +3.8 ±4.0, +1.2 ±5.8 | the stakes must hurt |
| THE BAIT with the trade | passed at heat 4, +1.2 ±3.4 at heat 0 | too easy where players start |

THE CHOIR's row was measured by an earlier session and is quoted, not repeated. **The lesson for the next act:** price every action truthfully for the comparison bot and add a reflex bot. Both
false alarms, +31.9 and +20.0, came from a bot with a wrong price.

### 8.4 Not checked

Fun, and whether a person reads the mark. Heat 2, 6 and 8, RECRUIT, random builds, single classes. Rule 6, STRAY, LATCH, the finale, the doctrines, the nest's lock. The probe
kept the bait by name, so two soldiers with one name would both have counted. The bots are one-step planners: a person may find a trick, such as a bait who can never be reached, that they do not.
