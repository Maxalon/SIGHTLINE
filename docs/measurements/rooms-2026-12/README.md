# Rooms, garrisons, held ground, staged finale (2026-12)

Base `dfe186b9`. n=160 campaigns per arm at h0 and h4, 80 at h8, same slots, `SIGHTLINE_AITELE=1`.
"before" is the same binary with `SIGHTLINE_ROOMS=0 SIGHTLINE_GARRISON=0 SIGHTLINE_ASSETALARM=0
SIGHTLINE_HOLDGROUND=0 SIGHTLINE_FINALESTAGES=0`. Objective rows are attempts from mission 3 on.
Later rows only hold squads that got that far, so small n late in a run is a selected sample.

## Campaign wins, one lever at a time (%; discordant gained/lost against the row above)

| step | search h0 | search h4 | search h8 | greedy h0 | greedy h4 | greedy h8 |
|---|---|---|---|---|---|---|
| before | 65.0 | 42.5 | 5.0 | 41.9 | 14.4 | 2.5 |
| + rooms | 73.8 (30/16) | 46.9 (24/17) | 5.0 (2/2) | 48.8 (28/17) | 20.6 (22/12) | 1.2 (0/1) |
| + garrisons | 60.6 (11/32) | 33.1 (10/32) | 2.5 (1/3) | 29.4 (14/45) | 9.4 (10/28) | 1.2 (0/0) |
| + loud asset | 50.6 (10/26) | 26.9 (10/20) | 2.5 (0/0) | 18.8 (9/26) | 5.0 (3/10) | 1.2 (0/0) |
| + held ground, 6 rounds | 40.0 (11/30) | 11.2 (1/25) | 0.0 (0/2) | 13.8 (7/15) | 1.2 (2/8) | 0.0 (0/1) |
| held ground, 5 rounds | 43.1 (17/12) | 15.6 (11/4) | 1.2 (1/0) | 15.6 (13/10) | 1.9 (2/1) | 0.0 (0/0) |
| + staged finale | 43.8 (1/0) | 15.6 (1/1) | 1.2 (0/0) | 15.0 (2/3) | 1.9 (0/0) | 0.0 (0/0) |
| shipped (zone in one room) | 42.5 | 14.4 | 1.2 | 15.6 | 1.9 | 0.0 |
| shipped against before | 12/48 | 8/53 | 1/4 | 9/51 | 1/21 | 0/2 |

The "+ rooms", "+ garrisons" and "+ loud asset" rows predate the fix that stops a caged captive alarming
its guards. The held-ground rows are paired with a remeasured arm that has it (51.9 / 26.2 / 2.5 search,
18.8 / 5.0 / 1.2 greedy).

## Wins by objective, before -> shipped (% and mean turns)

| objective | search h0 | search h4 | greedy h0 | greedy h4 |
|---|---|---|---|---|
| Eliminate | 91.6 -> 86.3 | 78.1 -> 83.7 | 85.3 -> 70.5 | 67.4 -> 57.6 |
| Hack | 87.0 -> 83.7 | 79.5 -> 66.2 | 80.5 -> 70.0 | 71.1 -> 73.5 |
| Sabotage | 93.9 -> 89.3 | 95.7 -> 86.0 | 88.1 -> 80.0 | 81.9 -> 60.9 |
| Rescue | 90.9 -> 82.0 | 81.9 -> 60.6 | 92.4 -> 79.8 | 80.0 -> 41.4 |
| Steal | 80.9 -> 66.3 | 60.8 -> 40.4 | 65.9 -> 55.4 | 30.1 -> 11.1 |
| Defend | 100 -> 74.6 | 98.4 -> 49.0 | 98.6 -> 70.4 | 94.0 -> 47.6 |
| Decapitate | 85.6 -> 88.0 | 73.6 -> 72.1 | 54.9 -> 51.8 | 44.6 -> 33.3 |
| Finale | 93.7 -> 100 (n 68) | 91.9 -> 95.8 (n 24) | 81.7 -> 75.8 (n 33) | 48.9 -> 60.0 (n 5) |
| Finale, turns | 5.5 -> 5.6 | 5.6 -> 5.9 | 5.5 -> 8.3 | 7.2 -> 8.0 |

Defend at h8: search 84.0 -> 18.8 (n 32), greedy 79.4 -> 8.8 (n 34).

## Texture, all missions from 3, before -> shipped

| | search h0 | search h4 | greedy h0 | greedy h4 |
|---|---|---|---|---|
| task wins: force engaged % | 61.9 -> 77.0 | 66.2 -> 80.2 | 68.5 -> 77.4 | 68.0 -> 75.9 |
| task wins: force killed % | 72.0 -> 85.1 | 68.1 -> 86.4 | 36.4 -> 54.1 | 28.8 -> 47.0 |
| turns a mission | 8.7 -> 8.2 | 9.7 -> 9.1 | 8.3 -> 8.1 | 8.3 -> 8.1 |
| turns with a shot % | 55.2 -> 58.4 | 59.1 -> 60.8 | 58.0 -> 56.3 | 60.0 -> 57.6 |
| shots meeting cover % | 23.0 -> 22.1 | 22.8 -> 21.7 | 23.8 -> 24.4 | 21.6 -> 23.8 |
| boards with rooms, walls, doors % | 0 -> 100 | 0 -> 100 | 0 -> 100 | 0 -> 100 |
| stalemates | 4 -> 0 | 1 -> 1 | 2 -> 0 | 0 -> 0 |
