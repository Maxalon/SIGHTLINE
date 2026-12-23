# HEIGHT, first half: levels, ways up, roofs (2026-12-23)

Base commit c60a38da, measured binary 5a742fdb (later commits touch only this file).
Paired slots, same binary, off = `SIGHTLINE_HEIGHT=0` (identical JSON to the base for greedy and search, h0 and h4, n=40).
n = campaigns. "gained/lost" are the discordant pairs. The tables count missions 3-10; `t` is mean turns.
Mission rows are not paired beyond the campaign's first difference: a campaign that ends early plays fewer.

**Read this first.** The search bot's one weight for standing above a hostile (`WHigh`) was picked from three values
on slots 0-119 at h0. At 0.6 the same slots read 56.7 -> 45.0 (10 gained, 24 lost, n=120); at 1.5, 54.2 (13/16);
at 3.0, 53.3 (16/20). 1.5 ships. So the search h0 row below is partly in-sample. `held` is a fresh round on slots 160-319.
The enemy's numbers and all stats are untouched.

## Shipped set, n=160, slots 0-159
```
## search h0 n=160/160 campaign 55.6 -> 54.4  gained 20 lost 22
   ALL          87.9% n842  t 7.7  ->   86.7% n834  t 8.2
   Decapitate   95.0% n179  t 5.1  ->   91.0% n178  t 5.5
   Defend       81.2% n176  t 7.5  ->   82.4% n176  t 7.9
   Eliminate    98.5% n65   t 5.7  ->   94.4% n72   t 6.5
   Hack         86.8% n91   t 8.1  ->   85.6% n90   t 8.2
   Rescue       86.0% n150  t10.1  ->   87.8% n147  t11.1
   Sabotage     95.1% n102  t 6.3  ->   92.2% n90   t 7.0
   Steal        73.4% n79   t12.0  ->   72.8% n81   t11.9
   shots cover               20.7 ->  30.7
   shots high cover          10.8 ->   8.8
   incoming cover             8.5 ->  13.2
   squad shots from above    13.6 ->  18.8
   enemy shots from above    25.9 ->  27.3
   squad turns up            12.5 ->  17.9
   enemy turns up            24.2 ->  31.1
   turns armed               58.2 ->  58.3
   engaged                   75.3 ->  76.6
   causes [('REDEPLOYED', 51), ('RUN_OVER', 37), ('CAPTIVE_LOST', 20), ('GROUND_LOST', 12), ('STALEMATE-MISSION', 2)] -> [('REDEPLOYED', 58), ('RUN_OVER', 46), ('CAPTIVE_LOST', 16), ('GROUND_LOST', 9), ('STALEMATE-MISSION', 2)]
   main place a roof, on arm: ALL/0 87% n689 ALL/1 86% n145 Decapitate/0 92% n155 Decapitate/1 83% n23 Defend/0 82% n176 Eliminate/0 94% n63 Eliminate/1 100% n9 Hack/0 83% n69 Hack/1 95% n21 Rescue/0 87% n105 Rescue/1 90% n42 Sabotage/0 91%
## greedy h0 n=160/160 campaign 16.2 -> 16.2  gained 16 lost 16
   ALL          68.3% n647  t 8.5  ->   69.3% n662  t 8.1
   Decapitate   59.0% n122  t 6.3  ->   52.5% n122  t 6.5
   Defend       70.2% n141  t 7.9  ->   72.7% n132  t 7.8
   Eliminate    78.7% n61   t 5.5  ->   82.0% n61   t 6.2
   Hack         78.4% n74   t 7.2  ->   72.8% n81   t 7.3
   Rescue       73.8% n122  t13.7  ->   79.8% n119  t10.8
   Sabotage     84.7% n59   t 7.9  ->   87.5% n72   t 8.1
   Steal        36.8% n68   t 8.9  ->   42.7% n75   t 8.9
   shots cover               23.6 ->  34.1
   shots high cover          12.9 ->  11.1
   incoming cover             8.9 ->  10.3
   squad shots from above    10.2 ->   9.7
   enemy shots from above    25.0 ->  27.8
   squad turns up            12.5 ->  15.8
   enemy turns up            24.5 ->  32.0
   turns armed               53.6 ->  57.8
   engaged                   84.9 ->  84.1
   causes [('RUN_OVER', 97), ('REDEPLOYED', 95), ('CAPTIVE_LOST', 25), ('GROUND_LOST', 7), ('STALEMATE-MISSION', 5)] -> [('RUN_OVER', 102), ('REDEPLOYED', 93), ('CAPTIVE_LOST', 24), ('GROUND_LOST', 8)]
   main place a roof, on arm: ALL/0 70% n550 ALL/1 66% n112 Decapitate/0 55% n98 Decapitate/1 42% n24 Defend/0 73% n132 Eliminate/0 82% n55 Eliminate/1 83% n6 Hack/0 70% n61 Hack/1 80% n20 Rescue/0 77% n96 Rescue/1 91% n23 Sabotage/0 86% n5
## search h4 n=160/160 campaign 22.5 -> 21.2  gained 17 lost 19
   ALL          71.5% n578  t 8.9  ->   69.6% n582  t 9.3
   Decapitate   90.1% n101  t 5.3  ->   89.8% n98   t 5.6
   Defend       66.4% n125  t 7.5  ->   62.9% n132  t 8.2
   Eliminate    76.6% n47   t 8.8  ->   71.7% n53   t 9.2
   Hack         72.7% n66   t10.0  ->   64.7% n68   t10.7
   Rescue       67.5% n117  t11.3  ->   68.9% n106  t11.5
   Sabotage     77.4% n62   t 8.5  ->   78.5% n65   t 8.4
   Steal        46.7% n60   t12.5  ->   46.7% n60   t13.5
   shots cover               21.9 ->  31.3
   shots high cover          10.9 ->   9.9
   incoming cover             9.4 ->  11.7
   squad shots from above    11.9 ->  16.9
   enemy shots from above    23.4 ->  27.1
   squad turns up            12.8 ->  17.4
   enemy turns up            22.8 ->  30.8
   turns armed               60.4 ->  62.3
   engaged                   78.9 ->  78.6
   causes [('REDEPLOYED', 68), ('RUN_OVER', 67), ('CAPTIVE_LOST', 36), ('GROUND_LOST', 18), ('STALEMATE-MISSION', 3)] -> [('REDEPLOYED', 78), ('RUN_OVER', 72), ('CAPTIVE_LOST', 32), ('GROUND_LOST', 20), ('STALEMATE-MISSION', 2)]
   main place a roof, on arm: ALL/0 69% n484 ALL/1 72% n98 Decapitate/0 89% n75 Decapitate/1 91% n23 Defend/0 63% n132 Eliminate/0 70% n46 Eliminate/1 86% n7 Hack/0 64% n56 Hack/1 67% n12 Rescue/0 66% n80 Rescue/1 77% n26 Sabotage/0 80% n55
## greedy h4 n=160/160 campaign 0.6 -> 0.6  gained 1 lost 1
   ALL          40.0% n375  t 8.2  ->   44.3% n397  t 8.1
   Decapitate   20.3% n59   t 6.7  ->   23.4% n64   t 6.6
   Defend       39.6% n91   t 8.0  ->   48.8% n84   t 8.2
   Eliminate    60.0% n40   t 7.0  ->   62.5% n40   t 6.9
   Hack         50.0% n46   t 7.7  ->   53.8% n52   t 7.5
   Rescue       45.3% n64   t 9.7  ->   43.1% n72   t 9.9
   Sabotage     69.0% n29   t 8.7  ->   50.0% n40   t 8.9
   Steal        13.0% n46   t 9.2  ->   35.6% n45   t 8.5
   shots cover               22.4 ->  29.9
   shots high cover          10.1 ->   9.1
   incoming cover             8.2 ->  10.9
   squad shots from above     8.4 ->  10.1
   enemy shots from above    21.9 ->  24.8
   squad turns up            10.9 ->  16.8
   enemy turns up            21.5 ->  29.2
   turns armed               57.2 ->  57.1
   engaged                   83.0 ->  83.4
   causes [('RUN_OVER', 115), ('REDEPLOYED', 98), ('CAPTIVE_LOST', 33), ('GROUND_LOST', 11)] -> [('RUN_OVER', 113), ('REDEPLOYED', 94), ('CAPTIVE_LOST', 39), ('GROUND_LOST', 6), ('LOOT_ABANDONED', 1)]
   main place a roof, on arm: ALL/0 47% n323 ALL/1 32% n74 Decapitate/0 27% n48 Decapitate/1 12% n16 Defend/0 49% n84 Eliminate/0 65% n34 Eliminate/1 50% n6 Hack/0 50% n40 Hack/1 67% n12 Rescue/0 44% n54 Rescue/1 39% n18 Sabotage/0 58% n31 
```

## Held out: search h0, n=160, slots 160-319
```
## search h0 n=160/160 campaign 48.1 -> 51.9  gained 28 lost 22
   ALL          85.4% n826  t 7.9  ->   86.4% n821  t 8.0
   Decapitate   91.9% n173  t 4.9  ->   94.2% n173  t 5.1
   Defend       81.2% n170  t 7.6  ->   85.5% n173  t 7.4
   Eliminate    83.9% n93   t 7.1  ->   83.0% n88   t 7.2
   Hack         83.7% n86   t 8.0  ->   80.9% n89   t 8.1
   Rescue       84.4% n147  t10.6  ->   88.7% n141  t10.7
   Sabotage     91.7% n72   t 6.4  ->   92.1% n76   t 6.6
   Steal        80.0% n85   t11.5  ->   71.6% n81   t12.5
   shots cover               21.8 ->  31.5
   shots high cover          11.0 ->   9.4
   incoming cover            11.2 ->  11.7
   squad shots from above    13.6 ->  18.7
   enemy shots from above    25.1 ->  26.9
   squad turns up            12.4 ->  17.0
   enemy turns up            24.1 ->  30.2
   turns armed               57.3 ->  58.4
   engaged                   75.7 ->  75.5
   causes [('REDEPLOYED', 58), ('RUN_OVER', 46), ('CAPTIVE_LOST', 20), ('GROUND_LOST', 11), ('STALEMATE-MISSION', 6)] -> [('REDEPLOYED', 55), ('RUN_OVER', 51), ('CAPTIVE_LOST', 16), ('GROUND_LOST', 6), ('STALEMATE-MISSION', 4)]
   main place a roof, on arm: ALL/0 87% n697 ALL/1 84% n124 Decapitate/0 95% n149 Decapitate/1 92% n24 Defend/0 86% n173 Eliminate/0 83% n72 Eliminate/1 81% n16 Hack/0 81% n68 Hack/1 81% n21 Rescue/0 88% n109 Rescue/1 91% n32 Sabotage/0 95%
```

## Enemy walkers: far = marching to a fight, frozen = found no step, clump = ended beside two others
```
search-h0 off dest.clump=190 far.frozen=298 far.n=3659 
search-h0 on dest.clump=164 far.frozen=298 far.n=4038 
greedy-h0 off dest.clump=231 far.frozen=341 far.n=2970 
greedy-h0 on dest.clump=173 far.frozen=228 far.n=2546 
search-h4 off dest.clump=216 far.frozen=323 far.n=3619 
search-h4 on dest.clump=186 far.frozen=226 far.n=3972 
greedy-h4 off dest.clump=246 far.frozen=189 far.n=1852 
greedy-h4 on dest.clump=190 far.frozen=208 far.n=1846 
```
