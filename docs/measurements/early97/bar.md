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
