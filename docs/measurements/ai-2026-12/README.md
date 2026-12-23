# Enemy AI and the reference player, December 2026

Base commit `7200d9f`. Ten-mission campaigns, board curve on, heat pinned, slots 0-159, n=160
campaigns per cell, Release binary under xvfb. One lever added per row, same slots throughout, so
each row is paired with the row above it. Binaries: A is `879f83d`, B and C `6a0a933`, D and E the
tree at `AI D: pods focus on their own contacts`. With all four enemy levers off that last binary
gives a balance JSON identical to `7200d9f` (heat 4, 20 campaigns) apart from `levers` and `harness`.

    SIGHTLINE_BALANCE=40 SIGHTLINE_BALANCE_BASE={0,40,80,120} SIGHTLINE_BALANCE_HEAT={0,4}
    SIGHTLINE_BALANCE_POLICY={greedy,search,search-omni,dumb} SIGHTLINE_AITELE=1
    row B: SIGHTLINE_AIMARCH=0   row D: SIGHTLINE_PATROL=0   (B and C predate the fog)

## The policies, enemy unchanged (campaign wins, %)

| policy | h0 | h4 | |
|---|---|---|---|
| dumb | 34.4 | 11.2 | marches and shoots |
| greedy | 55.0 | 21.2 | the old balance bot; reads every hostile |
| **search** | **62.5** | **48.1** | reference player, honest under the fog |
| search-omni | 73.1 | 61.9 | the same search reading every hostile |

Omniscience is worth +10.6 at h0 (53 discordant, z 2.3) and +13.8 at h4 (74 discordant, z 2.6).

## The levers (campaign wins, %; binomial SE 2.9-4.0)

| tree | greedy h0 | greedy h4 | search h0 | search h4 | step, pooled over the four cells (640 pairs) |
|---|---|---|---|---|---|
| A, enemy unchanged | 55.0 | 21.2 | 62.5 | 48.1 | |
| + B every gun | 45.0 | 26.9 | 66.9 | 45.6 | -0.6, 206 discordant, z -0.3 |
| + C march | 42.5 | 20.0 | 66.2 | 45.6 | -2.5, 160 discordant, z -1.3 |
| + D honest fog | 58.1 | 28.7 | 77.5 | 60.6 | **+12.7**, 227 discordant, z +5.4 |
| + E patrols (ships) | **44.4** | **16.2** | **70.0** | **40.6** | **-13.4**, 172 discordant, z -6.6 |
| E against A | -10.6 | -5.0 | +7.5 | -7.5 | -3.9, 219 discordant, z -1.7 |

Only D and E are resolved. No single cell of B or C is a result.

## Behaviour, search bot, h0 / h4

| | A | B | C | D | E |
|---|---|---|---|---|---|
| far hostiles that stand still, % | 48 / 44 | 49 / 47 | 17 / 17 | 8 / 8 | 9 / 9 |
| moves to a shot with a safer equal tile in reach, % | 11.7 / 11.0 | 8.0 / 7.1 | 8.0 / 7.6 | 10.9 / 10.2 | 11.0 / 10.2 |
| acts ending open to 2+ guns, % | 14.9 / 13.5 | 11.8 / 10.4 | 12.8 / 11.2 | 16.3 / 14.5 | 14.4 / 13.2 |
| acts with nobody in sight of any hostile, % | 41 / 38 | 41 / 38 | 37 / 35 | 36 / 36 | 35 / 33 |
| player turns with a shot, % | 50.8 / 55.9 | 50.2 / 55.5 | 51.4 / 56.1 | 52.0 / 56.0 | 56.2 / 59.1 |
| force engaged in task-mission wins, % | 58 / 54 | 58 / 54 | 58 / 53 | 58 / 56 | 65 / 64 |
| force killed in task-mission wins, % | 55 / 47 | 54 / 47 | 56 / 48 | 59 / 53 | 65 / 58 |
| stalemates per 160 campaigns | 3 / 5 | 4 / 2 | 3 / 3 | 2 / 4 | 0 / 3 |

The two exposure rows rise again under D because the telemetry counts every soldier who could shoot
the tile, including those the hostile's pod has not seen.

"Closed on the squad while blind" was 44 / 42% in A and is 54 / 52% in E. It no longer measures
cheating: under D those moves go to a last known position, a noise or the landing zone.
`SIGHTLINE_AIFOGTEST` is the check, and it holds plans identical for two different hidden squads.

## Planner cost (ms per plan, average; shared four-core machine)

| board width | A | E |
|---|---|---|
| 18 | 0.20 | 0.24 |
| 30-39 | 0.26 | 0.37 |
| 40-48 | 0.32 | 0.58 |

Worst single plan 65 ms, against 57 ms in A; with averages under 1 ms these spikes are probably load
from other work on the machine. The patrol step for a whole board took 13 ms at worst.
