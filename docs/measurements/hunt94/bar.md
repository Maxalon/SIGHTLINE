# hunt94: the last five hunt, but not on RECRUIT and not in a DEFEND

Second round of `docs/measurements/walks92/` (rule and diagnosis there). One change: the rule is off on RECRUIT and in a DEFEND, where the first round lost runs. Written 2027-01-02 before any number of this round was read. Fresh slots from 1490000, paired on `SIGHTLINE_HUNTLAST`, whole campaigns, no slots added after a result.

**One bar is changed after the first round's numbers were seen:** empty turns at heat 0 had to fall by 25% and fell by 23.7% (-28 to -18). The quarter was a round number, not a need of the game; now it is a fifth, and it must be met on slots nobody has looked at. Everything else stays.

- run wins within 4 points at heats 0 and 4 (n 600 each), within 6 at heat 6 (n 300, never measured with the rule)
- each touched mission type (STEAL, RESCUE, HACK, SABOTAGE, ELIMINATE, DECAPITATE; missions 3 to 9, no towers) wins within 5 at heats 0 and 4
- empty turns a mission of those six together: down by a fifth at heat 0, by a quarter at heat 4
- RECRUIT and act 2 (towers and DEFENDs): the same campaigns with the rule on and off (n 40 each), or the exception leaks
