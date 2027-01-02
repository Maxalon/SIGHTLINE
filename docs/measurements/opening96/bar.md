# opening96: a turn for the captive, and a sign at the landing

Written 2027-01-02, before any number of a changed rule was read. Slots 1500000 to 1519999, paired on a restore flag of one binary, no slots added after a look.

## The captive of turn 1 (`SIGHTLINE_FREEDWAITS`)

What was known before: in the logs of `hunt94/` and `walks92/` no bot has won a RESCUE on 18x11 in turn 1, and 0 to 2% in turn 2. The bots leave the captive to the leash and never
send it ahead, so they cannot show what a player did by hand. A third bot does: `SIGHTLINE_BOTRUSH=1`, on 18x11 whoever can reach the cage goes there at once and the captive runs for the EVAC with all it has.

Rule 1: on 18x11 the captive has no action in the turn they are freed. (Rule 2, only to decide where it holds: the same on every board.)

- RESCUE on 18x11 won in turn 1: never, by any bot, the rusher included. Won by turn 2: at most 5% for the rusher.
- run wins within 4 points at heat 0, heat 4 and RECRUIT (greedy), n 600 each
- RESCUE as a mission within 5 points at each of the three

## The sign at the landing (`SIGHTLINE_HEARD`)

- 40 whole campaigns each at heat 0 (search) and RECRUIT (greedy), rule on and off: identical
- played by hand: about six openings with and without it, each opening turn written down as a decision or none
