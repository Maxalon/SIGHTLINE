# early97: something for a run that is lost early

Written 2027-01-02 after the diagnosis of the old rule below and before any number of a new one.

## What there is (base 538dad43)
**What pays:** a won run 25 + 6 a mission, +10% a heat (85 at heat 0, 76 on RECRUIT); a lost one 4 for every mission WON and 2 a heat (so on RECRUIT, heat -1, 2 less: a run lost in mission 1 or 2 pays 0 and 2); an achievement 20, once, nine of them, none of which a run lost before mission 10 can bring; EVENTS 20 to 35; LAST STAND 3 a wave; a won DAILY 10 + heat, once a day.
THE LONG WAR says "reach mission 6" and asked for mission 10.
**What costs:** QUARTERMASTER 35; SUPPLY LINE, STANDING ORDERS, ISSUED PLATING, CROSS-TRAINING 50 each (235 together); COMBAT TRIALS 60 after heat 2, DEEP STORES 150 after heat 8; a new draft pool 10, a scar 30.

Careers put together from simulated campaigns (`econ.py`, 2000 careers each, the cheapest thing bought as soon as it can be paid, slots 1521000 on, EVENTS left out): in which run the 1st, 2nd, 3rd thing and all five are bought, median (10 to 90%).

| who | campaigns | won | a run pays | 1st | 2nd | 3rd | all five |
|---|---|---|---|---|---|---|---|
| greedy, RECRUIT | 400 | 62.0% | 56.3 | 1 (1-2) | 1 (1-3) | 2 (2-3) | 4 (3-5) |
| greedy, heat 0 | 400 | 24.2% | 37.6 | 2 (1-3) | 2 (1-4) | 3 (2-6) | 6 (4-9) |
| careless (`dumb`), RECRUIT | 300 | 0% | 20.2 | 2 (1-3) | 4 (3-6) | 6 (5-8) | 11 (9-14) |
| careless, heat 0 | 300 | 0% | 18.3 | 2 (1-4) | 5 (3-7) | 7 (5-10) | 12 (10-16) |
| careless, heat 0, only the runs lost before mission 5 | 125 | 0% | 7.2 | 5 (4-7) | 13 (11-15) | 19 (17-22) | 33 (30-37) |
| the same on RECRUIT | 72 | 0% | 6.6 | 6 (4-8) | 13 (11-16) | 21 (18-24) | 36 (33-40) |
| careless, heat 0, only those lost before mission 3 | 51 | 0% | 3.5 | 10 (9-12) | 25 (23-27) | 38 (36-42) | never in 60 |

So the economy is right for whoever gets to mission 5, which even the careless bot does in most runs, and empty for whoever does not. By hand runs were lost in missions 1 and 4. The hole is narrow, and the mend must be too.

## The change
1. Firsts, once each, 20: UNDER FIRE (a run is over, won or lost), a run that gets to mission 3, and THE LONG WAR at mission 6, as its text says. They cannot inflate anything: 40 more in a whole career, THE LONG WAR earlier.
2. The mission that was lost pays 1 a kill, 4 at most: as much as winning it. Heat takes nothing off on RECRUIT.
3. CROSS-TRAINING costs 20, not 50: another gun of the class on a third of the draft's recruits. It is there already, it changes the very next draft, and it is meant as a sidegrade. Whether it is one is measured (bar 6).

## Bars
1. The first thing can be bought after the first run, wherever it was lost (true by construction, 20 for 20; checked by hand and by a self-test).
2. The second: careless runs lost before mission 5 by run 4 in the median, before mission 3 by run 7.
3. There is still something to come: careless players own all five not before run 8 in the median; greedy RECRUIT at most one run sooner than now.
4. What a run pays, firsts aside: greedy RECRUIT and `search` heat 4 at most +5%, greedy heat 0 at most +10%.
5. No rule of play is touched: 40 campaigns at heat 0 are the same with the change on and off.
6. CROSS-TRAINING is no stronger squad: founders armed as it arms them win at most 4 points more runs, greedy at heat 0 and on RECRUIT, n 1000 each, same slots. If they do, something else has to be the cheap thing.
7. QUARTERMASTER comes sooner for a beginner. One item more on the slate: at most 4 points more runs, greedy, n 1000 at heat 0. If more, it must not come nearer.
8. The drill: no hostile turn takes a recruit from unhurt to DOWN, whatever is rolled; the word on cover and TEND comes as soon as somebody is at half or less.

## Results (2027-01-02)
Batches: `batches.txt` (tag, binary, act, heat, build, first slot, n). Binary `base` is 538dad43, `n1` the first build with the change; nothing that a bot plays has changed since (bar 5 was measured on `n1`).
`econ.py TAGS old,4 FOLDER` makes the careers, `pair.py A B FOLDER` compares two batches.

**One change after numbers were seen.** With CROSS-TRAINING at 20 and the rest as it was, careless players on RECRUIT owned all five in run 6 (slots 1521000) and bar 3 was missed. The 30 taken off it were put on the three contracts, 60 each, so that the five cost 235 as before.
The table is from fresh slots, 1524000 on; `search` has only its first batch.

| who | campaigns | 1st | 2nd | 3rd | all five | a run pays, firsts aside |
|---|---|---|---|---|---|---|
| greedy, RECRUIT | 300 | 1 > 1 | 1 > 1 | 2 > 1 | 4 > 3 | 56.4 > 57.8, +2.5% |
| greedy, heat 0 | 300 | 1 > 1 | 2 > 1 | 3 > 2 | 5 > 4 | 40.6 > 42.5, +4.7% |
| `search`, heat 4 | 200 | 1 > 1 | 1 > 1 | 1 > 1 | 3 > 2 | 82.1 > 83.2, +1.3% |
| careless, RECRUIT | 400 | 2 > 1 | 4 > 1 | 6 > 3 | 11 > 7 | 21.0 > 25.0 |
| careless, heat 0 | 600 | 2 > 1 | 5 > 1 | 7 > 3 | 12 > 9 | 18.4 > 20.2 |
| careless, RECRUIT, lost before mission 5 | 88 | 6 > 1 | 13 > 2 | 20 > 8 | 34 > 19 | 7.0 > 10.5 |
| careless, heat 0, lost before mission 5 | 240 | 5 > 1 | 13 > 2 | 19 > 9 | 33 > 23 | 7.2 > 8.8 |
| careless, heat 0, lost before mission 3 | 102 | 10 > 1 | 24 > 7 | 37 > 19 | never > 41 | 3.6 > 5.2 |

| bar | |
|---|---|
| 1, the first thing after the first run | met; by hand: lost in mission 1 without a kill, 20 salvage, bought |
| 2, the second by run 4, or 7 | met: 2 and 7 (on the first slots 8 for those lost before mission 3, one too late) |
| 3, all five not before run 8, greedy RECRUIT one run sooner at most | **missed by one** on RECRUIT, careless: run 7. Heat 0: 9. Greedy: one sooner |
| 4, +5% and +10% at most | met |
| 5, play untouched | met: 40 of 40 campaigns the same |
| 6, CROSS-TRAINING no stronger | met: heat 0 31.0 > 26.3%, -4.7 points (95% -8.5 to -0.9); RECRUIT 60.5 > 59.3%, -1.2 (-5.5 to +3.1); n 1000 each |
| 7, one item more on the slate | met: heat 0 31.0 > 27.5%, -3.5 points (-6.8 to -0.2), n 1000 |
| 8, the drill | met: 60 drills, the recruit put into the open and left there, 180 hostile turns: nobody from unhurt to DOWN (30 in 168 turns before), 52 DOWN in all (92 before), 12 of 13 HP at most in a turn |

Bar 6 is the bot with the other guns forced on its founders, about one in three. A player picks four of six and may leave them. Because the forced guns are a little weaker, the recommended four of the first drafts keep theirs, and the two cards beside them show what was bought.

## No second try in mission 1 or 2 at heat 0
Left as it is. The emergency squad saves what a run has built up; after one mission there is next to nothing, so it would be a try for free, and it would raise the win rate where the owner wants a first run usually lost. RECRUIT has it from mission 1, and that is part of what sets RECRUIT apart.
What was missing was the way back: title, draft, doctrine, contract. It is one key now, with new people.
