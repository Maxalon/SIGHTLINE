# HEIGHT, first half: levels, ways up, roofs (2026-12-23)

Base commit c60a38da, measured binary 77493b18 (later commits touch only screenshot stages and this file).
Paired slots, same binary, off = `SIGHTLINE_HEIGHT=0` (identical JSON to the base for greedy and search, h0 and h4, n=40).
n = campaigns. "gained/lost" are the discordant pairs. The tables count missions 3-10; `t` is mean turns.
Mission rows are not paired beyond the campaign's first difference: a campaign that ends early plays fewer.

**Read this first.** The search bot's one weight for standing above a hostile (`WHigh`) was picked from three values
on slots 0-119 at h0. At 0.6 the same slots read 56.7 -> 45.0 (10 gained, 24 lost, n=120); at 1.5, 54.2 (13/16);
at 3.0, 53.3 (16/20). 1.5 ships. So the search h0 row below is partly in-sample. `held` is a fresh round on slots 160-319.
The enemy's numbers and all stats are untouched.

## Shipped set, n=160, slots 0-159
```
## search h0 n=160/160 campaign 55.6 -> 53.8  gained 20 lost 23
   ALL          87.9% n842  t 7.7  ->   86.4% n832  t 8.2
   Decapitate   95.0% n179  t 5.1  ->   91.6% n178  t 5.7
   Defend       81.2% n176  t 7.5  ->   83.3% n174  t 7.9
   Eliminate    98.5% n65   t 5.7  ->   91.5% n71   t 6.6
   Hack         86.8% n91   t 8.1  ->   86.5% n89   t 8.2
   Rescue       86.0% n150  t10.1  ->   87.8% n148  t10.7
   Sabotage     95.1% n102  t 6.3  ->   93.3% n89   t 6.8
   Steal        73.4% n79   t12.0  ->   67.5% n83   t12.2
   shots cover               20.7 ->  30.9
   shots high cover          10.8 ->   8.9
   incoming cover             8.5 ->  12.7
   squad shots from above    13.6 ->  18.9
   enemy shots from above    25.9 ->  26.8
   squad turns up            12.5 ->  18.2
   enemy turns up            24.2 ->  31.3
   turns armed               58.2 ->  58.2
   engaged                   75.3 ->  76.8
   causes [('REDEPLOYED', 51), ('RUN_OVER', 37), ('CAPTIVE_LOST', 20), ('GROUND_LOST', 12), ('STALEMATE-MISSION', 2)] -> [('REDEPLOYED', 59), ('RUN_OVER', 48), ('CAPTIVE_LOST', 17), ('GROUND_LOST', 8), ('STALEMATE-MISSION', 1)]
   main place a roof, on arm: ALL/0 87% n690 ALL/1 84% n142 Decapitate/0 92% n155 Decapitate/1 87% n23 Defend/0 83% n174 Eliminate/0 91% n64 Eliminate/1 100% n7 Hack/0 84% n68 Hack/1 95% n21 Rescue/0 88% n105 Rescue/1 88% n43 Sabotage/0 93%
## greedy h0 n=160/160 campaign 16.2 -> 16.2  gained 15 lost 15
   ALL          68.3% n647  t 8.5  ->   69.1% n663  t 8.0
   Decapitate   59.0% n122  t 6.3  ->   55.0% n120  t 6.3
   Defend       70.2% n141  t 7.9  ->   67.6% n136  t 7.8
   Eliminate    78.7% n61   t 5.5  ->   81.7% n60   t 6.2
   Hack         78.4% n74   t 7.2  ->   73.2% n82   t 7.3
   Rescue       73.8% n122  t13.7  ->   82.5% n120  t10.8
   Sabotage     84.7% n59   t 7.9  ->   86.3% n73   t 8.0
   Steal        36.8% n68   t 8.9  ->   40.3% n72   t 9.0
   shots cover               23.6 ->  33.7
   shots high cover          12.9 ->  10.9
   incoming cover             8.9 ->  10.3
   squad shots from above    10.2 ->  10.0
   enemy shots from above    25.0 ->  27.7
   squad turns up            12.5 ->  16.0
   enemy turns up            24.5 ->  31.9
   turns armed               53.6 ->  57.5
   engaged                   84.9 ->  83.9
   causes [('RUN_OVER', 97), ('REDEPLOYED', 95), ('CAPTIVE_LOST', 25), ('GROUND_LOST', 7), ('STALEMATE-MISSION', 5)] -> [('RUN_OVER', 102), ('REDEPLOYED', 95), ('CAPTIVE_LOST', 21), ('GROUND_LOST', 11)]
   main place a roof, on arm: ALL/0 70% n550 ALL/1 66% n113 Decapitate/0 58% n96 Decapitate/1 42% n24 Defend/0 68% n136 Eliminate/0 81% n54 Eliminate/1 83% n6 Hack/0 70% n61 Hack/1 81% n21 Rescue/0 81% n99 Rescue/1 90% n21 Sabotage/0 84% n5
## search h4 n=160/160 campaign 22.5 -> 22.5  gained 15 lost 15
   ALL          71.5% n578  t 8.9  ->   69.8% n579  t 9.2
   Decapitate   90.1% n101  t 5.3  ->   89.9% n99   t 5.5
   Defend       66.4% n125  t 7.5  ->   61.8% n136  t 8.2
   Eliminate    76.6% n47   t 8.8  ->   81.6% n49   t 8.4
   Hack         72.7% n66   t10.0  ->   64.2% n67   t10.7
   Rescue       67.5% n117  t11.3  ->   70.8% n106  t11.4
   Sabotage     77.4% n62   t 8.5  ->   75.8% n62   t 8.2
   Steal        46.7% n60   t12.5  ->   43.3% n60   t13.4
   shots cover               21.9 ->  31.6
   shots high cover          10.9 ->   9.8
   incoming cover             9.4 ->  11.3
   squad shots from above    11.9 ->  16.8
   enemy shots from above    23.4 ->  27.6
   squad turns up            12.8 ->  17.1
   enemy turns up            22.8 ->  30.9
   turns armed               60.4 ->  62.0
   engaged                   78.9 ->  78.5
   causes [('REDEPLOYED', 68), ('RUN_OVER', 67), ('CAPTIVE_LOST', 36), ('GROUND_LOST', 18), ('STALEMATE-MISSION', 3)] -> [('REDEPLOYED', 78), ('RUN_OVER', 71), ('CAPTIVE_LOST', 30), ('GROUND_LOST', 21), ('STALEMATE-MISSION', 2)]
   main place a roof, on arm: ALL/0 70% n479 ALL/1 71% n100 Decapitate/0 89% n75 Decapitate/1 92% n24 Defend/0 62% n136 Eliminate/0 81% n42 Eliminate/1 86% n7 Hack/0 64% n55 Hack/1 67% n12 Rescue/0 69% n80 Rescue/1 77% n26 Sabotage/0 78% n5
## greedy h4 n=160/160 campaign 0.6 -> 0.6  gained 1 lost 1
   ALL          40.0% n375  t 8.2  ->   45.5% n409  t 8.1
   Decapitate   20.3% n59   t 6.7  ->   25.0% n64   t 6.7
   Defend       39.6% n91   t 8.0  ->   49.5% n93   t 8.0
   Eliminate    60.0% n40   t 7.0  ->   63.4% n41   t 6.9
   Hack         50.0% n46   t 7.7  ->   53.8% n52   t 7.5
   Rescue       45.3% n64   t 9.7  ->   44.6% n74   t10.0
   Sabotage     69.0% n29   t 8.7  ->   52.5% n40   t 8.9
   Steal        13.0% n46   t 9.2  ->   35.6% n45   t 8.6
   shots cover               22.4 ->  30.0
   shots high cover          10.1 ->   9.5
   incoming cover             8.2 ->  11.1
   squad shots from above     8.4 ->  10.1
   enemy shots from above    21.9 ->  25.3
   squad turns up            10.9 ->  16.7
   enemy turns up            21.5 ->  29.5
   turns armed               57.2 ->  57.5
   engaged                   83.0 ->  83.3
   causes [('RUN_OVER', 115), ('REDEPLOYED', 98), ('CAPTIVE_LOST', 33), ('GROUND_LOST', 11)] -> [('RUN_OVER', 111), ('REDEPLOYED', 96), ('CAPTIVE_LOST', 39), ('GROUND_LOST', 8), ('LOOT_ABANDONED', 1)]
   main place a roof, on arm: ALL/0 47% n333 ALL/1 37% n76 Decapitate/0 27% n48 Decapitate/1 19% n16 Defend/0 49% n93 Eliminate/0 66% n35 Eliminate/1 50% n6 Hack/0 50% n40 Hack/1 67% n12 Rescue/0 44% n54 Rescue/1 45% n20 Sabotage/0 58% n31 
```

## Held out: search h0, n=160, slots 160-319
```
## search h0 n=160/160 campaign 48.1 -> 50.0  gained 26 lost 23
   ALL          85.4% n826  t 7.9  ->   85.8% n803  t 7.9
   Decapitate   91.9% n173  t 4.9  ->   93.5% n169  t 5.2
   Defend       81.2% n170  t 7.6  ->   82.1% n173  t 7.5
   Eliminate    83.9% n93   t 7.1  ->   82.6% n86   t 7.3
   Hack         83.7% n86   t 8.0  ->   84.5% n84   t 8.0
   Rescue       84.4% n147  t10.6  ->   87.6% n137  t10.5
   Sabotage     91.7% n72   t 6.4  ->   94.6% n74   t 6.1
   Steal        80.0% n85   t11.5  ->   71.2% n80   t12.7
   shots cover               21.8 ->  31.8
   shots high cover          11.0 ->   9.7
   incoming cover            11.2 ->  12.1
   squad shots from above    13.6 ->  18.7
   enemy shots from above    25.1 ->  27.5
   squad turns up            12.4 ->  16.7
   enemy turns up            24.1 ->  30.3
   turns armed               57.3 ->  58.4
   engaged                   75.7 ->  75.6
   causes [('REDEPLOYED', 58), ('RUN_OVER', 46), ('CAPTIVE_LOST', 20), ('GROUND_LOST', 11), ('STALEMATE-MISSION', 6)] -> [('REDEPLOYED', 54), ('RUN_OVER', 50), ('CAPTIVE_LOST', 17), ('GROUND_LOST', 9), ('STALEMATE-MISSION', 4)]
   main place a roof, on arm: ALL/0 86% n683 ALL/1 83% n120 Decapitate/0 94% n144 Decapitate/1 88% n25 Defend/0 82% n173 Eliminate/0 83% n71 Eliminate/1 80% n15 Hack/0 85% n66 Hack/1 83% n18 Rescue/0 88% n106 Rescue/1 87% n31 Sabotage/0 96%
```

## Enemy walkers: far = marching to a fight, frozen = found no step, clump = ended beside two others
```
search-h0 off dest.clump=190 far.frozen=298 far.n=3659 
search-h0 on dest.clump=167 far.frozen=270 far.n=3997 
greedy-h0 off dest.clump=231 far.frozen=341 far.n=2970 
greedy-h0 on dest.clump=188 far.frozen=213 far.n=2537 
search-h4 off dest.clump=216 far.frozen=323 far.n=3619 
search-h4 on dest.clump=196 far.frozen=251 far.n=3992 
greedy-h4 off dest.clump=246 far.frozen=189 far.n=1852 
greedy-h4 on dest.clump=210 far.frozen=208 far.n=1932 
```
