# Power curve, build step 8: pieces that work together (December 2026)

Instrument: big-board campaign of 10 missions, `SIGHTLINE_BALANCE`, search player, paired slots, n=160 a cell and slot range.
p is the exact two-sided sign test on the slots only one arm won, not corrected for the number of cells. Missions = mean
missions cleared, difference ± standard error. The rules were frozen at `8c486b25`; the shipped bot weight (0.8) is `0b1c03e5`.
The final build `5e6d465b` replays them slot for slot (random 0-159, focus 160-319).
Cells marked c8 come from `a02d339e` (same rules for the row they test). Base `0f32e415`.

OFF = the same binary with `SIGHTLINE_UPOFF=IRD,TRC,PYE,RLY,LDS,VNS,WLD,PKH,KBX,VLY SIGHTLINE_BOTSYNERGY=0`. With it the random
build played the base's campaigns slot for slot (0-159). The focused build does not: since `a02d339e` it knows what the
older doctrines are worth (`SIGHTLINE_BOTPRIOR=0` restores the old guess), in both arms.

## Verdict

**The new pieces do not make a planned build worth more.** Focus beats random by 7.7 points with them and 9.6 without
(heat 4, 480 slots); the difference of the two is -1.9 ± 3.6 points (p .60), and at heat 0 -4.1 ± 4.1 (p .32).
They work together a little when handed over at the start (matched kits, below), too little to outweigh what they displace.

What does make a build matter is which *older* doctrine is taken: see "gifts".

## Total effect

| heat | build | slots | off | on | delta | p | missions |
|---|---|---|---|---|---|---|---|
| 4 | random | 0-159 | 28.1% | 27.5% | -0.6 | 1.0 | +0.28 ± 0.32 |
| 4 | random | 160-319 | 33.1% | 27.5% | -5.6 | .22 | -0.29 ± 0.28 |
| 4 | random | 320-479 | 26.9% | 22.5% | -4.4 | .40 | -0.28 ± 0.32 |
| 4 | random | all 480 | 29.4% | 25.8% | -3.5 | .20 | -0.10 ± 0.18 |
| 4 | focus | 0-159 | 40.0% | 37.5% | -2.5 | .70 | -0.03 ± 0.33 |
| 4 | focus | 160-319 | 38.8% | 29.4% | -9.4 | .063 | -0.66 ± 0.32 |
| 4 | focus | 320-479 | 38.1% | 33.8% | -4.4 | .41 | -0.21 ± 0.32 |
| 4 | focus | all 480 | 39.0% | 33.5% | -5.4 | .056 | -0.30 ± 0.19 |
| 0 | random | 0-319 | 60.6% | 63.4% | +2.8 | .46 | +0.12 ± 0.22 |
| 0 | focus | 0-319 | 69.7% | 68.4% | -1.2 | .76 | -0.04 ± 0.21 |

All six heat 4 cells point down. The content probably makes heat 4 a few points harder for these bots.

## Focus minus random

| heat | slots | without the content | p | with it | p |
|---|---|---|---|---|---|
| 4 | 0-159 | +11.9 | .004 | +10.0 | .040 |
| 4 | 160-319 | +5.6 | .26 | +1.9 | .78 |
| 4 | 320-479 | +11.2 | .025 | +11.2 | .006 |
| 4 | all 480 | +9.6 | <.001 | +7.7 | .003 |
| 0 | 0-159 | +8.8 | .065 | +10.0 | .036 |
| 0 | 160-319 | +9.4 | .067 | 0.0 | 1.0 |
| 0 | all 320 | +9.1 | .007 | +5.0 | .13 |

Slots 0-319 were also used to choose the bot's weight (0 / 0.8 / 2: 32.2, 33.4, 30.6 %); 320-479 were not.

## Do the pieces work together?

Four pieces given at the start of a run (`SIGHTLINE_STARTKIT`), random build, heat 4. Matched: WILDFIRE+PYRE+2 INCENDIARY ROUNDS
and PACK HUNT+RELAY+2 TRACER ROUNDS. Mismatched: the same pieces with the rounds swapped. The interaction is
(matched - mismatched) / 2 a slot, so the plain worth of each piece cancels.

| slots | fire | pack | pack + fire rounds | fire + tracers | interaction, wins | missions |
|---|---|---|---|---|---|---|
| 0-159 | 35.0% | 38.8% | 37.5% | 23.8% | +6.2 ± 3.5 | +0.49 ± 0.23 |
| 160-319 | 37.5% | 40.0% | 35.6% | 31.2% | +5.3 ± 3.5 | +0.42 ± 0.24 |
| 320-479 | 35.0% | 30.0% | 36.2% | 33.1% | -2.2 ± 3.2 | -0.05 ± 0.24 |
| all 480 | | | | | +3.1 ± 2.0 (p .11) | +0.28 ± 0.14 (p .037) |

Weak evidence for a small interaction. KILL BOX + LEAD STORM (with one of each rounds) did nothing: 26.9% against 27.5% for no kit.

## Gifts: one row alone

Given at the start with the other nine off; random build, heat 4, slots 0-159, against OFF (28.1%). n=160 a row.

| new row | delta | p | | older doctrine (at `581fd606`) | delta | p |
|---|---|---|---|---|---|---|
| KILL BOX (c8) | +3.1 | .55 | | FORTIFIED | +19.4 | <.001 |
| PACK HUNT | +2.5 | .68 | | RAPID DEPLOY | +16.2 | .001 |
| VOLLEY | +1.9 | .78 | | SCAVENGER | +8.8 | .081 |
| VANISH | +0.6 | 1.0 | | GRENADIER | +5.6 | .28 |
| WILDFIRE (c8) | -1.2 | .89 | | EXECUTIONERS | +3.8 | .49 |
| INCENDIARY ROUNDS | -1.9 | .78 | | | | |
| PYRE | -3.8 | .42 | | | | |
| LEAD STORM | -4.4 | .39 | | | | |
| RELAY | -6.2 | .10 | | | | |
| TRACER ROUNDS | -7.5 | .11 | | | | |

No new row is worth more than 8 points alone. FORTIFIED and RAPID DEPLOY, which this step did not touch, are.
A talent or a mod given at the start should not hurt; the negative ones are within noise, except that a free mod does take the gun's slot.

## Reach and what it goes with

Reached = the squad that went out held at least one piece that makes the state and one that pays on it. The last column
compares missions with the synergy and without it at the same mission number. **It is not the synergy's worth**: squads that
are doing well own more pieces. The kits above are the causal number.

| synergy | focus h4 (480) | first at mission | random h4 (480) | focus h0 (320) | mission win, with - without (focus h4) |
|---|---|---|---|---|---|
| WOLF PACK | 74% | 3.5 | 58% | 84% | +19.4 |
| HAMMER AND ANVIL | 29% | 7.1 | 38% | 42% | +8.4 |
| KILL BOX | 27% | 4.6 | 32% | 33% | -0.6 |
| WILDFIRE | 23% | 6.4 | 42% | 32% | +6.6 |
| GHOST | 12% | 6.9 | 13% | 9% | +8.7 |

Payoffs a campaign (focus h4): PACK HUNT 3.9, KILL BOX 0.97, RELAY 0.38, VANISH 0.38, PYRE 0.33, WILDFIRE 0.09, VOLLEY 0.09.

## Win rate per objective

Heat 4, focus and random pooled, 480 slots each. n differs because the campaigns take different roads.

| objective | off | on | delta |
|---|---|---|---|
| Decapitate | 89.3% (849) | 89.8% (793) | +0.5 |
| Defend | 74.3% (1039) | 72.1% (1007) | -2.2 |
| Eliminate | 92.6% (1450) | 92.9% (1437) | +0.3 |
| Escort | 100% (32) | 100% (32) | 0.0 |
| Evac | 87.9% (66) | 90.9% (66) | +3.0 |
| Hack | 77.8% (535) | 75.8% (524) | -2.0 |
| Rescue | 75.7% (808) | 72.9% (797) | -2.8 |
| Sabotage | 87.8% (460) | 86.3% (468) | -1.5 |
| Steal | 54.1% (479) | 50.4% (498) | -3.7 |

## Why, as far as the evidence goes

1. **Opportunity cost.** A doctrine takes the pick of an older one, and several of those are worth 9 to 19 points as a gift. With the four in the
   common pool the random build lost 10.6 and 10.0 points (`a02d339e`, two slot ranges); leaving out the doctrines gave back 7
   of them, the mods 5, the talents 2 (320 slots). Dealing doctrines only to squads with a partner and moving the two rounds to
   the shop's gear seat brought the loss to 3.5.
2. **A hostile lives one or two hits.** About ten shots a mission meet about seven hostiles. A state on one target is gone before a second
   soldier can use it. The first design paid with damage on the target and its matched kits were worth no more than mismatched
   ones (+0.6 points, 160 slots); the shipped one pays on the next target, with actions or pins.
3. **What moves a run is protection and numbers** (FORTIFIED, RAPID DEPLOY), and those need no partner.

## Limits

The search player is a bot. It prices the pieces from the rules, but it does not plan a turn around two of them, and
WILDFIRE and VOLLEY paid out less than once in ten campaigns for it. A person who sets up a chain may get more.
No greedy-player runs. No correction for the number of comparisons.
