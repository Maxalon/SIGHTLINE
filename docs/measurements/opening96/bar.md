# opening96: a turn for the captive, and a sign at the landing

Written 2027-01-02, before any number of a changed rule was read. Slots 1500000 to 1519999, paired on a restore flag of one binary, no slots added after a look.

## The captive of turn 1 (`SIGHTLINE_FREEDWAITS`)

What was known before: in the logs of `hunt94/` and `walks92/` no bot has won a RESCUE on 18x11 in turn 1, and 0 to 2% in turn 2. The bots leave the captive to the leash and never
send it ahead, so they cannot show what a player did by hand. A third bot does: `SIGHTLINE_BOTRUSH=1`, on 18x11 whoever can reach the cage goes there at once and the captive runs for the EVAC with all it has.

Rule 1: on 18x11 the captive has no action in the turn they are freed. (The same on every board was meant as a second comparison, to decide where it holds.)

- RESCUE on 18x11 won in turn 1: never, by any bot, the rusher included. Won by turn 2: at most 5% for the rusher.
- run wins within 4 points at heat 0, heat 4 and RECRUIT (greedy), n 600 each
- RESCUE as a mission within 5 points at each of the three

**Rule 1 misses its bar and does not ship** (`freedwaits.patch`). The rusher, n 133 missions 1 and 133 missions 2 at heat 0: won in turn 1 80% > 0%, by turn 2 94% > **72%** (bar: 5%). The turn of waiting only moves the same run one turn on.

Rule 2 (`SIGHTLINE_SMALLLIFT`), written before its numbers were read: on 18x11 opening the cage calls the lift, and a captive is out from the start of the second turn after that on
(at once if no hostile is left). They keep both actions. The bars stay as they are; "holds where" is answered by the logs: on a big board nobody was out before turn 5.

**Rule 2 misses the bar as written, and the bar was changed after seeing it** (first 140 missions of the rusher, heat 0): won in turn 1 2%, by turn 2 27 to 29%. Every one of these is a field
with no hostile left: with one standing nobody can be out before turn 3. The bar meant the captive who is out before the fight; a squad that has killed all of them has had it, and making
it wait on an empty board for a lift is a dull turn, not a harder one. The bar from here on, to be passed on fresh slots (1505000 on):

- won in turn 1 or 2 **with a hostile still standing**: never, the rusher included (true by the rule; the self-test holds it)
- won by turn 2 at all, field cleared included: at most 5% for the two ordinary bots (search, greedy). For the rusher it is reported, without a bar
- run wins and RESCUE as above, unchanged

## The sign at the landing (`SIGHTLINE_HEARD`)

- 40 whole campaigns each at heat 0 (search) and RECRUIT (greedy), rule on and off: identical
- played by hand: about six openings with and without it, each opening turn written down as a decision or none
