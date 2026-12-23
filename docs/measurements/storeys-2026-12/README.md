# STOREYS: a floor upstairs (2026-12-23)

Base commit dc088ac7, measured binary fca30839 (later: one redundant clause removed, search h0 n=160 re-run with identical JSON; a test leg; documents).
Paired slots, same binary, off = `SIGHTLINE_STOREYS=0`, which gives JSON identical to the base's (greedy and search, h0 and h4, n=40 each).
n = campaigns. "gained/lost" are the discordant pairs. The tables count missions 3-10; `t` is mean turns. "floor" groups the
on arm's missions by whether the main place had a floor: 0 none, 1 a floor, 2 a floor with the objective on it.
Mission rows are not paired beyond the campaign's first difference.

**Read this first.** No stat, reward or bot weight was tuned for this, so both rounds are out of sample; the second is a repeat, not a hold-out.

| policy | heat | slots 0-159 | slots 160-319 | together, n=320 |
|---|---|---|---|---|
| search | 0 | 61.9 -> 56.2 (7 gained, 16 lost) | 60.6 -> 65.0 (21/14) | 61.2 -> 60.6 (28/30) |
| greedy | 0 | 18.8 -> 19.4 (11/10) | 22.5 -> 21.2 (12/14) | 20.6 -> 20.3 (23/24) |
| search | 4 | 28.1 -> 30.0 (16/13) | 28.1 -> 25.6 (11/15) | 28.1 -> 27.8 (27/28) |
| greedy | 4 | 3.1 -> 0.6 (0/4) | 3.1 -> 1.9 (1/3) | 3.1 -> 1.3 (1/7) |

Three of the four read as no change. Greedy at h4 lost 7 and gained 1; it wins almost nothing there either way (sign test p = 0.07).
The floor is used: on missions that have one the squad spends turns up there mostly when the objective is, and enemies hold it.

## Slots 0-159
```
## search h0 n=160/160 campaign 61.9 -> 56.2  gained 7 lost 16
   ALL          89.3% n900  t 7.8  ->   87.9% n881  t 7.9
   Decapitate   95.3% n190  t 4.9  ->   94.1% n186  t 4.8
   Defend       82.6% n201  t 7.6  ->   84.1% n201  t 7.4
   Eliminate    93.2% n74   t 6.0  ->   90.1% n71   t 6.9
   Hack         83.8% n99   t 8.4  ->   81.7% n93   t 8.2
   Rescue       92.5% n160  t11.1  ->   89.7% n156  t11.4
   Sabotage     96.0% n99   t 6.2  ->   94.8% n97   t 6.2
   Steal        80.5% n77   t11.6  ->   75.3% n77   t11.9
   shots cover               30.1 ->  30.7
   shots high cover           8.4 ->   7.8
   incoming cover            11.2 ->  11.7
   squad shots from above    19.3 ->  18.1
   enemy shots from above    27.6 ->  30.0
   squad turns upstairs       0.0 ->   1.7
   enemy turns upstairs       0.0 ->   5.1
   squad turns up            17.7 ->  18.7
   enemy turns up            30.9 ->  36.0
   turns armed               58.2 ->  57.8
   engaged                   76.2 ->  76.2
   causes [('REDEPLOYED', 51), ('RUN_OVER', 36), ('GROUND_LOST', 11), ('CAPTIVE_LOST', 11), ('STALEMATE-MISSION', 2)] -> [('REDEPLOYED', 53), ('RUN_OVER', 39), ('CAPTIVE_LOST', 16), ('GROUND_LOST', 11), ('STALEMATE-MISSION', 3)]
   floor: ALL/0 88% n677 ALL/1 86% n102 ALL/2 85% n102 Decapitate/0 97% n146 Decapitate/1 95% n19 Decapitate/2 76% n21 Defend/0 84% n201 Eliminate/0 93% n57 Eliminate/1 67% n9 Eliminate/2 100% n5 Hack/0 86% n59 Hack/1 80% n15 Hack/2 68% n19 Rescue/0 90% n102 Rescue/1 85% n26 Rescue/2 93% n28 Sabotage/0 93% n60 Sabotage/1 96% n24 Sabotage/2 100% n13 Steal/0 71% n52 Steal/1 78% n9 Steal/2 88% n16
## greedy h0 n=160/160 campaign 18.8 -> 19.4  gained 11 lost 10
   ALL          69.3% n610  t 8.0  ->   69.3% n636  t 8.1
   Decapitate   62.1% n116  t 6.1  ->   60.2% n118  t 6.4
   Defend       82.4% n119  t 7.5  ->   76.6% n128  t 7.5
   Eliminate    75.4% n57   t 5.6  ->   68.9% n61   t 5.6
   Hack         71.4% n70   t 7.8  ->   70.4% n71   t 7.9
   Rescue       73.3% n105  t10.7  ->   79.8% n114  t10.7
   Sabotage     83.3% n66   t 8.5  ->   82.4% n68   t 8.9
   Steal        36.4% n77   t 9.3  ->   43.4% n76   t 9.2
   shots cover               32.8 ->  35.5
   shots high cover           9.6 ->  10.4
   incoming cover             9.9 ->  10.8
   squad shots from above    10.0 ->   9.6
   enemy shots from above    28.8 ->  31.5
   squad turns upstairs       0.0 ->   2.0
   enemy turns upstairs       0.0 ->   4.8
   squad turns up            15.7 ->  18.3
   enemy turns up            31.6 ->  35.6
   turns armed               59.5 ->  59.3
   engaged                   84.4 ->  85.3
   causes [('RUN_OVER', 100), ('REDEPLOYED', 86), ('CAPTIVE_LOST', 27), ('STALEMATE-MISSION', 2), ('GROUND_LOST', 1)] -> [('RUN_OVER', 104), ('REDEPLOYED', 95), ('CAPTIVE_LOST', 20), ('GROUND_LOST', 3), ('STALEMATE-MISSION', 2)]
   floor: ALL/0 70% n481 ALL/1 68% n79 ALL/2 67% n76 Decapitate/0 63% n83 Decapitate/1 47% n19 Decapitate/2 62% n16 Defend/0 77% n128 Eliminate/0 76% n46 Eliminate/1 43% n7 Eliminate/2 50% n8 Hack/0 73% n44 Hack/1 83% n12 Hack/2 53% n15 Rescue/0 79% n77 Rescue/1 82% n17 Rescue/2 80% n20 Sabotage/0 77% n47 Sabotage/1 93% n14 Sabotage/2 100% n7 Steal/0 39% n56 Steal/1 50% n10 Steal/2 60% n10
## search h4 n=160/160 campaign 28.1 -> 30.0  gained 16 lost 13
   ALL          74.3% n661  t 8.8  ->   74.3% n678  t 8.8
   Decapitate   93.6% n109  t 5.3  ->   87.7% n122  t 5.6
   Defend       66.9% n157  t 7.7  ->   65.4% n159  t 7.6
   Eliminate    86.8% n53   t 7.6  ->   82.7% n52   t 7.6
   Hack         72.2% n79   t 9.2  ->   82.9% n76   t 9.3
   Rescue       64.8% n128  t11.0  ->   70.1% n127  t11.0
   Sabotage     88.7% n62   t 8.1  ->   89.2% n65   t 8.5
   Steal        58.9% n73   t13.5  ->   51.9% n77   t13.3
   shots cover               29.4 ->  30.4
   shots high cover           8.1 ->   8.2
   incoming cover            10.8 ->  11.6
   squad shots from above    17.7 ->  17.3
   enemy shots from above    26.8 ->  28.5
   squad turns upstairs       0.0 ->   2.0
   enemy turns upstairs       0.0 ->   4.3
   squad turns up            17.6 ->  19.4
   enemy turns up            29.9 ->  34.9
   turns armed               64.1 ->  64.9
   engaged                   79.6 ->  79.2
   causes [('REDEPLOYED', 69), ('RUN_OVER', 49), ('CAPTIVE_LOST', 42), ('GROUND_LOST', 23), ('STALEMATE-MISSION', 1)] -> [('REDEPLOYED', 76), ('RUN_OVER', 54), ('CAPTIVE_LOST', 37), ('GROUND_LOST', 21)]
   floor: ALL/0 74% n517 ALL/1 76% n80 ALL/2 72% n81 Decapitate/0 91% n91 Decapitate/1 65% n17 Decapitate/2 93% n14 Defend/0 65% n159 Eliminate/0 89% n38 Eliminate/1 71% n7 Eliminate/2 57% n7 Hack/0 84% n44 Hack/1 84% n19 Hack/2 77% n13 Rescue/0 69% n87 Rescue/1 73% n15 Rescue/2 72% n25 Sabotage/0 87% n45 Sabotage/1 100% n14 Sabotage/2 83% n6 Steal/0 53% n53 Steal/1 50% n8 Steal/2 50% n16
## greedy h4 n=160/160 campaign 3.1 -> 0.6  gained 0 lost 4
   ALL          47.1% n425  t 8.3  ->   42.7% n398  t 8.4
   Decapitate   34.4% n64   t 6.3  ->   21.0% n62   t 6.7
   Defend       48.4% n93   t 8.0  ->   50.6% n79   t 8.0
   Eliminate    52.6% n38   t 8.0  ->   41.9% n31   t 8.1
   Hack         45.3% n53   t 8.0  ->   51.0% n49   t 7.8
   Rescue       50.6% n87   t 9.6  ->   45.8% n83   t 9.6
   Sabotage     75.0% n44   t 9.2  ->   75.0% n40   t 9.3
   Steal        26.1% n46   t 8.8  ->   20.4% n54   t 9.0
   shots cover               30.9 ->  31.5
   shots high cover           9.7 ->   9.1
   incoming cover            10.0 ->   9.9
   squad shots from above     9.4 ->   9.2
   enemy shots from above    27.6 ->  29.9
   squad turns upstairs       0.0 ->   2.7
   enemy turns upstairs       0.0 ->   4.7
   squad turns up            15.5 ->  17.7
   enemy turns up            31.0 ->  35.6
   turns armed               57.9 ->  57.2
   engaged                   84.1 ->  84.7
   causes [('RUN_OVER', 107), ('REDEPLOYED', 98), ('CAPTIVE_LOST', 38), ('GROUND_LOST', 9), ('STALEMATE-MISSION', 1)] -> [('RUN_OVER', 111), ('REDEPLOYED', 97), ('CAPTIVE_LOST', 42), ('GROUND_LOST', 5), ('STALEMATE-MISSION', 1)]
   floor: ALL/0 45% n292 ALL/1 31% n54 ALL/2 42% n52 Decapitate/0 22% n37 Decapitate/1 8% n13 Decapitate/2 33% n12 Defend/0 51% n79 Eliminate/0 46% n26 Eliminate/1 20% n5 Hack/0 57% n28 Hack/1 56% n9 Hack/2 33% n12 Rescue/0 51% n55 Rescue/1 22% n18 Rescue/2 60% n10 Sabotage/0 70% n27 Sabotage/1 83% n6 Sabotage/2 86% n7 Steal/0 20% n40 Steal/1 33% n3 Steal/2 18% n11
```

## Slots 160-319
```
## search h0 n=160/160 campaign 60.6 -> 65.0  gained 21 lost 14
   ALL          89.7% n867  t 7.5  ->   90.4% n915  t 7.7
   Decapitate   95.4% n195  t 4.9  ->   96.6% n205  t 5.0
   Defend       86.8% n174  t 7.5  ->   86.8% n182  t 7.3
   Eliminate    94.3% n105  t 5.5  ->   89.9% n109  t 6.0
   Hack         82.1% n95   t 7.9  ->   84.5% n97   t 7.9
   Rescue       87.1% n139  t10.9  ->   90.5% n148  t11.2
   Sabotage     92.4% n79   t 6.3  ->   97.6% n83   t 6.3
   Steal        87.5% n80   t11.6  ->   83.5% n91   t12.1
   shots cover               29.4 ->  30.8
   shots high cover           7.6 ->   7.8
   incoming cover            11.6 ->  11.9
   squad shots from above    18.9 ->  18.9
   enemy shots from above    26.3 ->  30.4
   squad turns upstairs       0.0 ->   1.6
   enemy turns upstairs       0.0 ->   6.3
   squad turns up            17.6 ->  18.2
   enemy turns up            30.4 ->  36.2
   turns armed               59.6 ->  59.5
   engaged                   75.3 ->  76.6
   causes [('REDEPLOYED', 41), ('RUN_OVER', 37), ('CAPTIVE_LOST', 18), ('GROUND_LOST', 7), ('STALEMATE-MISSION', 1)] -> [('REDEPLOYED', 47), ('RUN_OVER', 32), ('CAPTIVE_LOST', 13), ('GROUND_LOST', 9), ('STALEMATE-MISSION', 2)]
   floor: ALL/0 91% n683 ALL/1 89% n123 ALL/2 90% n109 Decapitate/0 98% n164 Decapitate/1 94% n18 Decapitate/2 91% n23 Defend/0 87% n182 Eliminate/0 94% n79 Eliminate/1 62% n13 Eliminate/2 94% n17 Hack/0 87% n67 Hack/1 83% n18 Hack/2 75% n12 Rescue/0 88% n94 Rescue/1 91% n32 Rescue/2 100% n22 Sabotage/0 98% n42 Sabotage/1 96% n24 Sabotage/2 100% n17 Steal/0 84% n55 Steal/1 94% n18 Steal/2 72% n18
## greedy h0 n=160/160 campaign 22.5 -> 21.2  gained 12 lost 14
   ALL          70.6% n687  t 8.0  ->   69.5% n659  t 8.1
   Decapitate   60.9% n133  t 6.4  ->   52.7% n129  t 7.2
   Defend       79.9% n149  t 7.6  ->   78.2% n142  t 7.5
   Eliminate    75.6% n86   t 6.0  ->   73.1% n78   t 5.9
   Hack         68.9% n74   t 7.8  ->   74.0% n73   t 7.9
   Rescue       87.6% n105  t11.0  ->   82.8% n99   t11.0
   Sabotage     71.4% n63   t 8.6  ->   76.6% n64   t 8.4
   Steal        41.6% n77   t 9.0  ->   50.0% n74   t 9.2
   shots cover               35.9 ->  35.3
   shots high cover          10.3 ->  10.7
   incoming cover            10.3 ->  10.8
   squad shots from above     9.7 ->   9.3
   enemy shots from above    29.7 ->  33.0
   squad turns upstairs       0.0 ->   1.7
   enemy turns upstairs       0.0 ->   4.8
   squad turns up            15.0 ->  16.3
   enemy turns up            31.2 ->  36.7
   turns armed               60.7 ->  61.3
   engaged                   85.3 ->  85.9
   causes [('RUN_OVER', 107), ('REDEPLOYED', 101), ('CAPTIVE_LOST', 10), ('GROUND_LOST', 7)] -> [('RUN_OVER', 104), ('REDEPLOYED', 98), ('CAPTIVE_LOST', 16), ('GROUND_LOST', 5), ('STALEMATE-MISSION', 1)]
   floor: ALL/0 70% n497 ALL/1 65% n91 ALL/2 72% n71 Decapitate/0 57% n96 Decapitate/1 39% n18 Decapitate/2 40% n15 Defend/0 78% n142 Eliminate/0 73% n59 Eliminate/1 50% n8 Eliminate/2 91% n11 Hack/0 69% n54 Hack/1 92% n12 Hack/2 86% n7 Rescue/0 82% n62 Rescue/1 75% n24 Rescue/2 100% n13 Sabotage/0 79% n38 Sabotage/1 75% n16 Sabotage/2 70% n10 Steal/0 46% n46 Steal/1 54% n13 Steal/2 60% n15
## search h4 n=160/160 campaign 28.1 -> 25.6  gained 11 lost 15
   ALL          74.1% n652  t 8.7  ->   72.0% n626  t 8.8
   Decapitate   89.4% n123  t 5.7  ->   89.3% n112  t 6.1
   Defend       69.5% n154  t 7.5  ->   67.1% n152  t 7.6
   Eliminate    80.6% n72   t 8.1  ->   78.6% n70   t 7.9
   Hack         71.8% n71   t 9.5  ->   64.9% n74   t 9.7
   Rescue       66.0% n100  t11.1  ->   66.0% n94   t10.9
   Sabotage     88.7% n62   t 7.8  ->   86.2% n58   t 8.3
   Steal        51.4% n70   t13.8  ->   51.5% n66   t13.7
   shots cover               30.0 ->  31.3
   shots high cover           8.1 ->   7.9
   incoming cover            11.0 ->  10.7
   squad shots from above    18.0 ->  17.9
   enemy shots from above    28.0 ->  30.3
   squad turns upstairs       0.0 ->   1.7
   enemy turns upstairs       0.0 ->   5.2
   squad turns up            18.2 ->  18.7
   enemy turns up            30.2 ->  34.1
   turns armed               63.0 ->  62.9
   engaged                   79.3 ->  79.5
   causes [('REDEPLOYED', 72), ('RUN_OVER', 63), ('CAPTIVE_LOST', 34), ('GROUND_LOST', 17), ('STALEMATE-MISSION', 1)] -> [('REDEPLOYED', 74), ('RUN_OVER', 66), ('CAPTIVE_LOST', 32), ('GROUND_LOST', 20), ('STALEMATE-MISSION', 1)]
   floor: ALL/0 72% n468 ALL/1 69% n84 ALL/2 74% n74 Decapitate/0 92% n85 Decapitate/1 92% n12 Decapitate/2 73% n15 Defend/0 67% n152 Eliminate/0 74% n53 Eliminate/1 100% n7 Eliminate/2 90% n10 Hack/0 71% n51 Hack/1 36% n14 Hack/2 78% n9 Rescue/0 62% n53 Rescue/1 72% n25 Rescue/2 69% n16 Sabotage/0 91% n34 Sabotage/1 77% n13 Sabotage/2 82% n11 Steal/0 48% n40 Steal/1 54% n13 Steal/2 62% n13
## greedy h4 n=160/160 campaign 3.1 -> 1.9  gained 1 lost 3
   ALL          46.0% n439  t 8.0  ->   45.0% n438  t 8.2
   Decapitate   32.1% n78   t 6.4  ->   32.5% n80   t 6.0
   Defend       61.3% n106  t 7.6  ->   57.1% n105  t 7.5
   Eliminate    54.2% n48   t 7.3  ->   52.2% n46   t 8.0
   Hack         46.6% n58   t 7.9  ->   47.4% n57   t 8.4
   Rescue       50.0% n60   t10.1  ->   51.5% n66   t10.3
   Sabotage     54.8% n42   t 8.9  ->   60.6% n33   t 9.0
   Steal        12.8% n47   t 9.3  ->   11.8% n51   t 9.5
   shots cover               31.4 ->  32.5
   shots high cover           9.6 ->  10.2
   incoming cover            10.2 ->   9.9
   squad shots from above     9.8 ->   9.1
   enemy shots from above    26.8 ->  27.5
   squad turns upstairs       0.0 ->   2.1
   enemy turns upstairs       0.0 ->   5.7
   squad turns up            15.8 ->  17.1
   enemy turns up            29.9 ->  33.9
   turns armed               57.2 ->  58.1
   engaged                   83.6 ->  84.1
   causes [('RUN_OVER', 120), ('REDEPLOYED', 106), ('CAPTIVE_LOST', 29), ('GROUND_LOST', 5), ('STALEMATE-MISSION', 1)] -> [('RUN_OVER', 122), ('REDEPLOYED', 108), ('CAPTIVE_LOST', 29), ('GROUND_LOST', 5), ('STALEMATE-MISSION', 1)]
   floor: ALL/0 45% n312 ALL/1 43% n69 ALL/2 46% n57 Decapitate/0 27% n51 Decapitate/1 27% n11 Decapitate/2 50% n18 Defend/0 57% n105 Eliminate/0 52% n33 Eliminate/1 62% n8 Eliminate/2 40% n5 Hack/0 44% n34 Hack/1 53% n15 Hack/2 50% n8 Rescue/0 50% n42 Rescue/1 40% n15 Rescue/2 78% n9 Sabotage/0 59% n17 Sabotage/1 64% n11 Sabotage/2 60% n5 Steal/0 13% n30 Steal/1 11% n9 Steal/2 8% n12
```

## Enemy walkers: far = marching to a fight, frozen = found no step
```
fin search-h0 off dest.clump=142 far.frozen=306 far.n=3901 
fin search-h0 on dest.clump=150 far.frozen=362 far.n=3836 
fin greedy-h0 off dest.clump=163 far.frozen=221 far.n=2283 
fin greedy-h0 on dest.clump=177 far.frozen=274 far.n=2598 
fin search-h4 off dest.clump=191 far.frozen=330 far.n=4049 
fin search-h4 on dest.clump=208 far.frozen=390 far.n=4371 
fin greedy-h4 off dest.clump=234 far.frozen=433 far.n=2198 
fin greedy-h4 on dest.clump=217 far.frozen=362 far.n=2107 
held search-h0 off dest.clump=88 far.frozen=260 far.n=3602 
held search-h0 on dest.clump=109 far.frozen=251 far.n=3797 
held greedy-h0 off dest.clump=186 far.frozen=358 far.n=2885 
held greedy-h0 on dest.clump=149 far.frozen=286 far.n=2628 
held search-h4 off dest.clump=210 far.frozen=331 far.n=4010 
held search-h4 on dest.clump=203 far.frozen=353 far.n=4067 
held greedy-h4 off dest.clump=187 far.frozen=235 far.n=1965 
held greedy-h4 on dest.clump=239 far.frozen=269 far.n=2039 
```

## Turns ended upstairs, missions with a floor, all four rounds
```
search, floor 1: n=389, squad turns upstairs 2.3%, enemy turns upstairs 13.6%
search, floor 2: n=366, squad turns upstairs 11.3%, enemy turns upstairs 22.0%
greedy, floor 1: n=293, squad turns upstairs 1.6%, enemy turns upstairs 13.3%
greedy, floor 2: n=256, squad turns upstairs 14.5%, enemy turns upstairs 22.0%
```

Frozen walkers, all sixteen legs: 2474 of 24893 off, 2547 of 25443 on (9.9% and 10.0%).
