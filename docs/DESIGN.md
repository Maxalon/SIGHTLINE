# SIGHTLINE — Design Foundation

> **What this is.** `CLAUDE.md` is the *build & continuity* contract — what we're
> making and where we are. **This document is the *rationale* contract — *why* the
> game should feel the way it does.** It collects the game-design principles the
> project is built on, grades SIGHTLINE honestly against them, and records the
> deliberate decisions about the game's *feel* and *information design* (including
> the fog-of-war question) so the end product reads as **considered, not
> accumulated**.
>
> It is a living doc. When a change touches *feel*, *information*, or *decisions*,
> read the relevant principle below and check it against the **Do / Don't**
> checklist (§7) before building.

This was written from a focused research pass into game-design fundamentals
(frameworks, game feel, information design, decision quality, flow, UX, roguelike
meta-loops, onboarding). Sources are linked inline and collected in §8.

---

## 1. Pillars & the experience we're selling

The original three pillars (from `CLAUDE.md`) are correct but under-specified. Here
they are sharpened to **five**, each tied to the player emotion it serves. Naming the
target emotions matters: the [MDA framework](https://en.wikipedia.org/wiki/MDA_framework)
(Mechanics → Dynamics → Aesthetics) reminds us that players experience **aesthetics**
(felt experience), designers build **mechanics** (rules), and the **dynamics** in
between are emergent — so we should **design backwards from the feeling we want**, not
forwards from features we can code.

| # | Pillar | The promise to the player | MDA aesthetic(s) |
|---|--------|---------------------------|------------------|
| 1 | **Looks deliberate** | A coherent geometric world; nothing arbitrary on screen. | Sensation |
| 2 | **Feels good** | Every action lands with weight, motion, and sound. | Sensation |
| 3 | **Reads clearly** | I can always understand the board and *why* an outcome happened. | Challenge (fair) |
| 4 | **Decides meaningfully** | At three timescales, my choices are non-obvious and consequential. | Challenge, Expression |
| 5 | **Stakes that bite** | My squad is *mine*; losses and growth carry across the run. | Challenge, Discovery, Fantasy |

**What we are NOT chasing** (equally important): SIGHTLINE is not pursuing
*Narrative* (no scripted story), *Fellowship* (no multiplayer/social), or simulation
fidelity. Effort spent there is effort stolen from 3–5. Pillar **3 (Reads clearly)**
and pillar **5 (Stakes)** are promoted to first-class status because they are the two
places the game is currently thinnest (see §4) — and because pillar 3 is the lens
through which the fog-of-war decision must be judged (see §5).

### 1.1 AMENDMENT — the light frame (PROGRAM RESONANCE, wave C1, 2026-08-28)

> **This amends the paragraph directly above.** It is a recorded, deliberate change of
> scope, not drift. Read the limits; they are the load-bearing half.

**What changed.** "Not pursuing *Narrative*" is too blunt, and the game paid for it.
SIGHTLINE now pursues a **light frame**: a small, bounded body of generated text whose
only job is to make the systems the game *already has* legible and felt. Concretely
that is four things and no more — a three-line mission briefing, faction dossiers and
named regions, rare soldier barks at real beats, and a five-line run epilogue.

**Why — the measurement that forced it.** Over 16 measured campaigns: **146 soldiers
went down, 74 bled out, 22 were finished while down, and exactly 1 was revived.** That
is ~96 dying people who each had a callsign, a rank, earned traits, a nickname, scars, a
faction grudge and a bond with a specific squadmate — and the game's entire telling of
their deaths was a floating damage number and a name on an end-card list. Three
factions, eight biomes and a branching campaign map shipped with **zero words of world**.
Pillar 5 was *implemented and unnarrated*, which is exactly why the stakes have always
read thinner in play than in the changelog. The fix was never more machinery. It was
acknowledgement. Naming a thing is the cheapest way to make an existing system land.

**What this is NOT — the limits, which are not negotiable.**
- **It is not a sixth pillar.** The frame *serves* pillars 3 and 5. When it competes
  with either, it loses — automatically, not after a discussion.
- **No story.** No plot, no scripted beats, no character arcs, no branching dialogue,
  no cutscene, no unskippable anything. There is no protagonist and there is no villain
  beyond the three factions the combat code already models.
- **Nothing the player must read to play well.** Every word is redundant with a
  mechanical read that already exists on the board or in the FIELD MANUAL. A player who
  never reads a briefing must not be at a disadvantage.
- **Readability wins, always.** §3.E and §3.H govern. Text that fights the signal is a
  regression, and the briefing card yields the shared card slot to wave T1's teaching
  layers *absolutely* — a lesson or a field tip on screen silences the frame outright.
  **AMENDED by §1.2** for mission 1 of a first-ever campaign only: the never-simultaneous
  invariant stands, but the ORDER is reversed there (the briefing plays first and the
  lesson strip opens behind it), because the rule as written measured 0.00 s of 11 s.
- **Barks are rate-limited by design, not by taste.** One per turn, one per beat kind
  per mission, never the same speaker twice running. The combat log is load-bearing for
  "why did that happen"; flavour may never crowd out a mechanical line.
- **Determinism is a hard constraint, not a preference.** Every generated word comes
  from `src/Voice.cs`, which takes **zero draws from the shared `Util.Rng`** — region
  names, briefings and the epilogue are pure `Util.Hash3` derivations of `MapSeed`, and
  bark variety uses a dedicated `Random`. The project's entire balance methodology rests
  on common-random-number pairing; flavour text must never be able to move a measurement.

**How the limits are kept honest.** `SIGHTLINE_VOICETEST=1` is the contract: it proves
the RNG separation (with a sensitivity probe so it cannot pass vacuously), asserts every
template slot resolves and that no beat can produce a nonsensical combination (a soldier
with no bond can never draw a bond line), walks every rate-limit gate, and measures every
generated string against the real pixel width of the chrome that draws it. A line that
would ship an ellipsis fails the build gate instead.

**The honest cost.** This is scope the project previously spent nowhere, and it competes
for the same attention budget as balance and feel work. It earns its place only while it
stays this small. If a future wave wants dialogue, arcs or a plot, that is a *different*
amendment and it should be argued on its own terms — this one does not authorise it.

### 1.2 AMENDMENT — the briefing goes FIRST on mission 1 (PROGRAM RESONANCE, wave W5, 2026-08-29)

> **This amends the fourth limit in §1.1 above, and only on mission 1 of a first-ever
> campaign.** Same contract: on the record, argued, and reversible with one env var.

**What §1.1 said, and what W5 did.** §1.1 lists as a non-negotiable limit that *"the
briefing card yields the shared card slot to wave T1's teaching layers **absolutely** — a
lesson or a field tip on screen silences the frame outright."* W5 shipped the opposite
**priority** for one window: `Game.StartTutorialMaybe` now arms the mission-1 lesson strip
**pending** (`Game.TutPending`) and `UpdateTutorial` opens it on the frame the briefing card
retires, so teaching waits up to 11 s behind flavour. The literal *never-simultaneous*
invariant §1.1 was written to protect is intact — the two still cannot share the slot, and
`Hud.Draw`'s dispatch chain still puts every teaching layer ahead of the briefing — but the
ORDER is inverted in exactly the first eleven seconds a new player ever sees. That is the
window §1.1's limit exists to protect, so this has to be a recorded amendment, not a
detail of an implementation.

**Why it is nonetheless right.**

- **The rule as written produced ZERO briefings, not a delayed one.** `BriefAllowed`
  requires `TutorialText == null`; the strip was non-null from the frame `SetupMission`
  armed it; and `UpdateBriefing` destroys the card outright the instant `Stats.CombatLog`
  fills, which the strip's own FIRE lesson guarantees. So on a first-ever run the card held
  without ever burning its clock and was then deleted. Measured on the live persisting path
  by `SIGHTLINE_BRIEFTEST`: **0.00 s of 11 s.** An absolute yield to a layer that never
  ends is not a priority, it is a deletion. §1.1's own justification — *"naming a thing is
  the cheapest way to make an existing system land"* — cannot be served by a card no player
  has ever seen.
- **The two layers are not competing for the same moment.** §1.1's limit is about
  ATTENTION during play: a lesson that says *do this now* must not fight prose. On turn 1
  of mission 1 nothing is contested — the squad is concealed, no hostile has acted, the
  combat log is empty, and the MOVE lesson has nothing to teach yet that the next eleven
  seconds will change. The briefing is a genuine pre-fight beat, and playing it there costs
  the teaching layer nothing it can use.
- **The player keeps the override.** Any key or click dismisses the card
  (`Game.UpdateBriefing`), so a player who wants to move reaches the lesson in **one
  input**. Teaching is deferred, never withheld; a player cannot get stuck behind flavour.
  The wait is also bounded twice — `BriefShowSeconds` = 11 s, and `BriefHoldMax` = 45 s
  gives up entirely rather than ambush anyone mid-fight.
- **Nothing else moved.** The strip still runs in full and still completes; the action bar's
  verb staging is live throughout (`OnboardingActive` counts `_tutPending`) so the bar does
  not flicker whole-then-staged across the card; and `TutStepFire` gained the turn-count
  patience fallback its three siblings already had, so the FIRE lesson can no longer be the
  step that outlives the briefing.

**The limit on the amendment — this is the load-bearing half.**
- **Mission 1 of a first-ever campaign only.** `StartTutorialMaybe` returns immediately for
  `Mission != 1` and for `Display.TutorialSeen`. On every other mission, and for every
  returning player, §1.1's absolute yield stands unchanged.
- **The never-simultaneous invariant is untouched and is still absolute.** `Hud.Draw` draws
  the tutorial, the training lesson and the field tip ahead of the briefing in one `else if`
  chain; `BriefAllowed` still requires `TutorialText == null`; `BarksAllowed` still defers to
  all three. A lesson and a briefing on screen together remains a bug.
- **This buys ORDER, not CONTENT.** §1.1's cap on the frame — three lines, no plot, nothing
  a player must read — is not touched. This wave made an existing card reachable; it wrote
  no new words.
- **It stays falsifiable.** `SIGHTLINE_BRIEFFIRST=0` restores the pre-W5 ordering, and
  `SIGHTLINE_BRIEFTEST` goes red without it — with `briefShownOnlyFor0.00sOf11s`, the
  original defect, named.

**The honest cost, and the correction that produced this section.** A first-time player's
first eleven seconds are now prose rather than instruction, and nobody has watched a human
sit through them: the wait is defensible on the argument above, not on evidence. The wave
that shipped it also did **not** record it as an amendment at the time — it wrote a full
§5.1 for the much smaller mid-mission-checkpoint decision and left this one as an
implementation comment in `Game.cs`, which is exactly the drift this document exists to
prevent. If a recorded human session (audit `wildcard-6`) shows players skipping the card
or fumbling turn 1, the cheap retreat is to cut `BriefShowSeconds`, not to restore a rule
that measured zero.

---

## 2. The lenses (vocabulary we reason with)

**The three nested loops.** A well-designed game is a stack of loops, each satisfying
on its own timescale. SIGHTLINE's:

- **Second-to-second** — select, move, read odds, shoot. *Must feel good and read
  instantly* (pillars 2, 3).
- **Minute-to-minute** — cover, flank, overwatch, grenade, where-do-I-stand. *Must be
  a series of interesting decisions* (pillar 4).
- **Run-to-run** — wounds, perks, bonds, the campaign map, requisition. *Must make
  this squad feel like mine and make this run feel different from the last* (pillar 5).

A loop is healthy only if **the loop below it is already fun**. You cannot fix a
boring fight with a better meta-progression screen.

**The information spectrum.** Tactics games sit on an axis from **perfect
information** to **hidden information**:

```
  PERFECT INFO  <------------------------------------------>  HIDDEN INFO
  Into the Breach        XCOM (EU/2)            Classic X-COM / Invisible Inc
  (telegraphed puzzle)   (pods + fog)           (recon, scouting, the unknown)
```

[*Into the Breach* is near-perfect-information on purpose](https://www.gamedeveloper.com/game-platforms/road-to-the-igf-subset-games-i-into-the-breach-i-):
enemies telegraph their moves so that "every death feels like the player's own
fault." **SIGHTLINE currently lives near that left end** — the whole board is visible,
%-to-hit is shown, threat tiles are previewed, cover is annotated. *That is a coherent,
defensible identity, and most of our juice and UX assumes it.* Any move rightward
(fog, limited camera) is an **identity decision**, not a tuning tweak — it subtracts
from systems we already built. This is the spine of §5.

---

## 3. Principles library (the coursework)

Format: **Principle** — *source* → **In SIGHTLINE** → **Do / Don't**.

### A. Meaningful decisions — the heart of tactics

**A decision is "interesting" only if no option dominates, the options are
asymmetric, and the player can make it informed.**
*[Sid Meier, "games are a series of interesting decisions"](https://www.gamedeveloper.com/design/gdc-2012-sid-meier-on-how-to-see-games-as-sets-of-interesting-decisions);
[interesting-choice criteria](https://critical-gaming.com/blog/2011/4/12/interesting-choices-interesting-gameplay-pt1.html).*
Interesting decisions need **interesting consequences**; ~**3–5** live options is the
comfortable band. Customization (naming, tags, builds) deepens attachment.
→ **In SIGHTLINE:** the move/shoot/overwatch/grenade choice each turn; perk picks;
the campaign-map fork.
- **Do** make options trade off (range vs. cover, act now vs. set overwatch, spend
  the grenade now vs. save it).
- **Don't** ship a **dominant strategy** (one line that's always right) or a **false
  choice** (options that look different but play the same), or an **obvious choice**
  (one option strictly better). Each of these is a *non-decision* wearing a decision's
  costume.

**Kill the dominant *defensive* strategy.** *[Turtling](https://en.wikipedia.org/wiki/Turtling_(gameplay))*
— hunkering and never advancing — is the classic tactics failure state; it's boring
and often safest. Good designs **incentivize aggression**: mission timers, objectives
that force movement, rewards for advancing.
→ **In SIGHTLINE:** overwatch + hunker is a tempting turtle. Objectives (Hack, Evac,
Sabotage, Defend's wave pressure) already push against it — *keep auditing whether
"camp the chokepoint on overwatch" quietly dominates* (see §4).

### B. Information design & randomness

**Telegraph intent; make failure legible.** *[Enemy telegraphing](https://www.gamedeveloper.com/design/enemy-attacks-and-telegraphing);
[silhouette/shape reading](https://motheread.org/how-blizzard-uses-enemy-silhouettes-to-help-players-react-instantly-in-combat/).*
The player must be able to read *what is about to happen* and *why something happened*.
→ **In SIGHTLINE:** the dimmed "?" pod, threat pips, %-to-hit + FLANKED tooltip are all
telegraphs — good. The weak spot is the **moment of first contact** (it's currently an
accident, not a telegraphed event — see §5).
- **Do** signal danger *before* it triggers (an "alert/suspicious" state, a clear
  reaction).
- **Don't** spring state changes with no warning ("gotcha" design).

**Output randomness is the most-hated kind — use it carefully.**
*[Input vs output randomness](https://www.gamedeveloper.com/design/randomness-and-game-design);
[Burgun on output randomness in strategy](http://keithburgun.net/how-strategy-games-can-use-output-randomness/).*
**Input randomness** happens *before* you decide (map layout, the hand you're dealt) —
players accept it as the puzzle. **Output randomness** happens *after* you commit (a
%-to-hit roll) — "it feels bad to make a good play and get screwed by the dice." Also:
**players misread probability** — [a missed 90% shot reads as betrayal; 90% "feels
like 99%"](https://www.gamedeveloper.com/design/randomness-and-game-design).
→ **In SIGHTLINE:** combat is output-random (hit/crit rolls). That's genre-authentic,
but it's the system most likely to produce rage and **save-scum pressure**.
- **Do** soften the tail: damage *ranges* not single rolls, partial outcomes (graze),
  guaranteed-damage floors, "streak-breaker" nudges, and lots of *small* rolls rather
  than one swingy one. Lean on **input** randomness (map/biome/objective/pod placement)
  for variety, since players forgive it.
- **Don't** let a single 85% roll silently decide a whole mission with no mitigation
  and no feedback explaining the odds.

### C. Game feel & juice

**Feel lives in the input→perception loop; juice is layered and compositional.**
*[Swink, *Game Feel*](https://shop.elsevier.com/books/game-feel/swink/978-0-12-374328-2);
[Vlambeer, "Juice it or lose it"](https://www.gamedeveloper.com/design/squeezing-more-juice-out-of-your-game-design-).*
Juice = extra channels (animation, audio, shake, particles) communicating **intent and
intensity**. SIGHTLINE already does this well (hit-stop, recoil, knockback, tracers,
floating numbers, screen shake, zoom-punch).
- **Do** keep juice *proportional* to event importance (a crit-kill should out-punch a
  graze) and **reinforce** information.
- **Don't** let juice fight readability — **juice must serve clarity, not bury it**
  (see E's signal-to-noise). More shake is not always more better.

#### C.1 AMENDMENT — the proportionality rule got an instrument, and it had been broken (PARALLAX wave P25 "NOBODY HAS LOOKED", 2026-09-04)

> **This is a correction, not a footnote.** The paragraph above says SIGHTLINE "already does this
> well" and lists the channels. That sentence was written from a **feature list**. For eighteen
> milestones nothing measured it, and two measurement waves wrote *"does not measure FEEL; nobody
> has looked"* into `docs/DEVLOG.md` and moved on. `SIGHTLINE_JUICETEST` (base `bea240c`,
> `docs/measurements/p25/`) looked. It found the **Do** above violated in two places.

**What the rule now means operationally.** "Proportional to event importance" is checkable if you
say what it is proportional *on*. P25 splits the channels:

* **WEIGHT channels** — screen shake, hit-stop, zoom-punch, bloom. These say *how hard this hit*.
  The rule binds here: the connected ladder GRAZE → HIT → CRIT → KILL → CRIT-KILL may never step
  down, **and a whiff may never out-punch contact**.
* **INFORMATION channels** — the floating word and its size. The rule does **not** bind here, and
  §C's own second bullet is why: a MISS's word is larger than a GRAZE's (24px vs 20px) because a
  miss is the outcome a player most needs to *read*. Juice serves clarity; clarity wins the tie.

**Two violations, both fixed, both now gated:**

1. **A whiff out-punched contact.** `ShotAnim.Apply` shook 2.5 on a MISS and **2.0** on a GRAZE —
   the one channel that communicates *contact* shouted loudest when nothing was hit. Graze is 3.0
   now (still the lightest contact on the ladder).
2. **The frag was the only blast with no bloom.** A grenade, a barrel and a BOMBARD strike play the
   **same cue**, so they promise the player the same event, and then answered on different channels.
   The grenade now spikes bloom like the other two. **Corollary rule, now asserted: events that share
   a cue must answer on the same channels** — the sound is a promise about the picture.

**What the measurement could NOT settle, and is therefore still opinion:** the top of the weight
ladder is **saturated**. Hit-stop is 0.100 for CRIT, KILL and CRIT-KILL alike (`AddHitStop` is a
MAX); bloom is identical for KILL and CRIT-KILL (`willKill` discards the crit); shake's 18.0 is
`Fx.AddShake`'s own ceiling. A crit-kill therefore out-punches a kill on **particle count and text
size only**. The instrument can say the numbers are equal; it cannot say whether a player feels the
difference. That needs eyes.

**And the standing limit on all of it:** the instrument counts what the code emits. It cannot hear
a cue, cannot see a pixel, cannot judge whether 9 reads as heavier than 5, and cannot measure fun.
Read the "WHAT IT CANNOT SEE" block above `Game.JuiceSelfTest`, or `docs/measurements/p25/README.md`,
before quoting a number out of it.

### D. Flow & difficulty

**Keep the player in the flow channel** — challenge tracked just above skill.
*[Flow theory](https://yukaichou.com/gamification-analysis/flow-theory-complete-guide-csikszentmihalyi-optimal-experience/);
[Chen, *Flow in Games*](https://www.jenovachen.com/flowingames/Flow_in_games_final.pdf).*
Too hard → **anxiety**; too easy → **boredom**. Prefer a **stair-step** curve (each new
challenge starts a touch below the prior peak).
→ **In SIGHTLINE:** the run *is* the macro difficulty curve (escalating missions).
Two live risks: **anxiety** from the turn-1 forced ambush (§5), and **boredom** from
empty traversal turns if maps grow without density (§5).
- **Do** pace spikes; give the player a beat to find footing before the spike.
- **Don't** front-load anxiety (an unavoidable bad first contact) or pad with dead time.

### E. UX & readability

**Respect the 80/20 attention split and the signal-to-noise ratio.**
*[Game UX](https://www.protopie.io/blog/game-ux-design); [affordances in games](https://machinations.io/articles/affordances-in-game-systems-design).*
Players spend ~80% of visual attention on the play area, ~20% on the HUD. Therefore:
**maximize the play area, keep the HUD legible and out of the way, disclose
progressively, and make affordances obvious.** Feedback must be **clear, timely,
relevant**.
→ **In SIGHTLINE:** today the board is a 1008×616 island inside a 1280×800 window with
opaque bars cropping it — the world reads as a *diorama* and ~40% of the screen is
chrome/margin. A **full-bleed board with translucent, contextual UND floating UI** is
almost pure upside (this is the safe, do-it-now part of the original nudge).
- **Do** go full-bleed; float translucent panels with a scrim/shadow so they stay
  legible over busy terrain; keep iconography high-contrast.
- **Don't** crop the play space with opaque furniture; don't clutter the HUD with
  always-on detail that could be progressive.

**Design for accessibility from the start.** Colorblind-safe palettes, adjustable text
scale, and contrast are *readability* features, not extras (already specced as roadmap
3.13).

### F. Run-to-run / roguelike meta

**Prefer horizontal progression (variety) over vertical (raw power); build content
from combinations; make death reflection, not frustration.**
*[Roguelike meta-progression](https://www.strayspark.studio/blog/building-roguelike-ue5-procedural-progression);
[progression systems](https://gamerant.com/roguelite-games-with-best-progression-systems/).*
A player on run 100 should have **more options**, not be 10× stronger. Runs feel
different because of **combinations** (objectives × biomes × enemy mixes × builds), not
because of a longer stat bar.
→ **In SIGHTLINE:** perks/traits/bonds/items already push *horizontal*. The open
tension is **stakes vs. death-spiral**: losing soldiers should *hurt* (pillar 5), but
the auto-backfill-to-4 currently softens it (good anti-spiral, weak stakes). Wounds
(3.1) added bite; the **bench / deploy-short-handed** half is still open.
- **Do** make loss *felt* (named KIA, lost veterancy) while giving a comeback path.
- **Don't** let a snowball (or a death-spiral) make the outcome a foregone conclusion
  with many turns still to play.

> **AMENDMENT — the reward curve's DOMAIN must be the difficulty curve's domain**
> *(PROGRAM PARALLAX, wave P18 "THE SECOND AXIS", 2026-09-04).*
> §F said what a meta unlock should BE (horizontal, option-widening). It said nothing about how
> LONG the meta should keep paying, and the gap showed: the WAR ROOM's six salvage unlocks cost 330
> in total against ~61 income for a heat-0 clear, so it emptied in about five wins — while
> `Game.UnlockHeatOnWin` kept raising the heat cap once per win at the cap, to `Heat.Max = 8`.
> A permanent-progression curve that flattens to zero while the challenge curve keeps climbing is
> the run-to-run pillar with one of its two curves switched off.
>
> **The rule this adds:** a permanent-reward track should be gated on the same axis the difficulty
> runs on, so the two start and stop together. In SIGHTLINE that axis is HEAT, and the three
> COMMISSIONS are gated on a rung CLEARED (2 / 5 / 8, the last **on** `Heat.Max`) rather than on
> salvage banked. §F's horizontal rule still governs WHAT they grant — all three widen a recurring
> choice (a perk offer, the requisition slate, the veteran reserve) and none adds a point of
> anything. The residual is recorded rather than argued away: a wider menu is a small edge by
> SELECTION, bounded at one pick either way, and unpriced (the flywheel has no meta profile).
> Two design shapes were rejected in reaching this and the reasons belong here: **repeatable
> price-scaling purchases** are vertical progression and feed the difficulty curve from behind, and
> **another salvage-to-run-advantage sink** was already shipped by W9 — the missing thing was never
> a place to SPEND, it was a place to PROGRESS. Detail: `docs/DEVLOG.md` §THE SECOND AXIS.

> **AMENDMENT — a mercy the player did not opt out of may not be confiscated by a gamble**
> *(same wave).* The adaptive assist (`Run.AssistLevel`) responds to a LOSS STREAK, not to a
> difficulty rung — but it tested the run's LIVE heat, and three field-event arms raise that
> mid-run. A player who took a "+1 Heat (tougher rest of run)" gamble therefore also lost up to
> five tiers of force-wide enemy relief, as a second cost no screen ever named. §3.A's rule about
> informed decisions covers this: an option whose real price is hidden is not a decision. The
> assist is now latched to the rung the player DIALLED (`Run.StartHeat`), the heat rise is
> unchanged, and the arm says which way it went. **The general form:** a difficulty relief granted
> for a reason OUTSIDE the run may only be withdrawn by the thing that granted it.

### G. Teaching & onboarding

**Performance before competence; teach with low-cost failure and well-ordered
problems.** *[Tutorials](https://en.wikipedia.org/wiki/Tutorial_(video_games));
[What Video Games Have to Teach Us (Gee)](https://en.wikipedia.org/wiki/What_Video_Games_Have_to_Teach_Us_About_Learning_and_Literacy).*
Let players *act* before they fully understand; sequence mechanics so each is learned in
a safe, contained problem; avoid walls of text.
→ **In SIGHTLINE:** there is no onboarding yet (roadmap 3.12). A scripted, low-stakes
first mission that introduces move → cover → flank → overwatch → fire **in that order**,
with contextual callouts, is the right shape — not a manual.

### H. Visual design & readability (and the asset policy)

**Readability is the master visual principle for tactics — pass the "squint test."**
*[Squint test](https://medium.com/@sifatrabbani_UX/the-squint-test-0677a08de848);
[NN/g](https://www.nngroup.com/videos/squint-test/).* Squint until detail blurs to
silhouettes and color-blocks; the selected soldier, the nearest threat, and the cursor
tile must **still** pop. This is *Into the Breach*'s ethos — [art that "communicates
rather than compels,"](https://pressstartgaming.com/into-the-breach-a-tactical-masterpiece/)
function before flourish.
- **Do** carry critical info on **value (light/dark) contrast**, not hue alone; make the
  focal element the brightest / largest / most-saturated.
- **Don't** add texture or effects that compete with gameplay signal (visual noise).

**Limited palette, semantic color, 60-30-10.** *[Limited palettes](https://www.wayline.io/blog/limited-color-palettes-game-art);
[60-30-10](https://itch.io/blog/478705/a-short-recommendation-color-palettes-and-the-60-30-10-rule).*
Color communicates faster than shape — so give each accent **one job**. Roughly 60%
dominant/neutral, 30% secondary, 10% loud accent.
- **Do** reserve the loudest accent (red) for **danger/enemy only**; keep palettes
  consistent across biomes for cohesion; pair color codes with shape/icon redundancy.
- **Don't** let hue alone carry meaning, or let a biome retint break the semantic roles.

**Post-processing is the cheapest big lift — and it's code, not assets.**
*[Bloom](https://pingpoli.medium.com/the-bloom-post-processing-effect-9352fa800caf).* A
subtle, event-reactive bloom + vignette + per-biome grading + impact chromatic aberration
on the existing `Display` render-target reads as "premium."
- **Do** tie effect intensity to events (spike on hit/kill/crit); keep bloom subtle.
- **Don't** over-bloom (the genre's most-abused effect) or wash out readability.

**Generated > flat, and it stays lean.** Procedural in-engine noise/gradient textures and
baked fonts add richness with [far less storage than bitmaps](https://docs.unity3d.com/550/Documentation/Manual/ProceduralMaterials.html)
and no human-authored art.

#### H.1 AMENDMENT — the asset policy is now a STYLE, not a RULE (owner, 2026-08-29)

> This amends the paragraph above and CLAUDE.md's "Art policy". Recorded, with limits, rather
> than left to drift — the same treatment §1.1 gave the narrative amendment.

**What changed.** "No hand-made / human-authored art or audio" was a hard constraint. The owner
has removed it. Third-party assets are permitted when they clear **both** bars, and only then:
1. **Zero cost** — free to obtain AND free to redistribute inside a shipped build, forever. No
   asset that would cost money if the game were distributed in any capacity.
2. **Zero legal risk** — an explicit licence permitting redistribution (CC0 / public domain /
   OFL / MIT-class). "Free to download" is not a licence. If the licence is unclear, the answer
   is no.
Every added file is recorded in `assets/*/CREDITS.txt` **and** `THIRD-PARTY-NOTICES.txt`, with
its source URL and licence. Small files only; large binaries still stay out of the repo.

**What did NOT change — and this is the load-bearing half.** The geometric aesthetic is kept
**because it is good**, not because a rule forced it. Every principle above still governs: an
imported asset that fails the squint test, breaks the semantic colour roles, or adds texture
competing with gameplay signal is a **regression**, and the fact that it is "real art" does not
earn it a pass. The bar for an imported asset is *higher* than for a procedural one, because
procedural content is authored against the palette by construction and an import is not. In
practice this means the policy mostly unlocks **fonts, shader/LUT data, and audio** — not
sprites or illustrations, which would fight the established visual language.

**The sandbox constraint, measured.** From inside an agent session the outbound proxy blocks
`freesound.org` and `opengameart.org` (403); `raw.githubusercontent.com`, `api.github.com` and
`nuget.org` resolve. So the *audio* half of this amendment is mostly unusable by an agent and is
work for the owner's own machine, where `assets/sfx/<cue-id>.ogg` and
`assets/music/{ambient,combat}.ogg` are picked up by the existing file-first loader with **no
code change**. Do not spend a wave rediscovering this.

**Style guide — semantic color roles (lock in roadmap 5.1):**

| Role | Job | Rule |
|------|-----|------|
| Friendly | the player's squad | cool/neutral family; **brightest when active/selected** |
| Enemy / danger | hostiles, threat pips, lethal warnings | the **loud accent (red)** — reserved, never decorative |
| Cover / terrain | low/high cover, plateaus | muted, low-saturation; never out-shouts units |
| Objective | terminal / evac / sites / VIP | a single distinct **goal hue (gold)**, used only for goals |
| Neutral / inactive | dormant pods, spent units | desaturated/dimmed toward the background |

**Acceptance check for any visual change — the squint test:** squint; can you still
instantly find (a) the selected unit, (b) the nearest threat, (c) the objective? If not,
the change failed.

**Shape / icon redundancy — meaning never rides on hue alone (5.5).** Every coded
distinction carries a *second*, non-colour channel (shape, glyph, or position) so the
game reads in the colorblind palette and at a glance. The in-engine icon vocabulary is
all primitive-drawn (lines/circles/polys, no asset files) and **inherits the role colour
of whatever it labels**, so a single glyph works in every palette + enabled/disabled state:
- **Action bar** — each button carries its glyph (chevron=fire, oval+fuse=grenade, eye=overwatch,
  shield=hunker, …); the glyph takes the button's text colour (`Hud.DrawActionIcon`).
- **Objective readout** — a glyph left of the top-bar objective text: crosshair=ELIMINATE,
  brackets+node=HACK, up-arrow=EVAC, diamond=ESCORT, spark=SABOTAGE, cage=RESCUE,
  shield=DEFEND (`Hud.DrawObjectiveIcon`).
- **Status effects** — a shape beside each on-unit code: flame=burning, droplet=bleed,
  star-burst=stun, swirl=disoriented, so the effect reads without parsing the BRN/BLD/STN/DAZ
  text or its hue (`Renderer.DrawStatusGlyph`).
- **Cover** — type already reads by shape too: △ on high cover, — on low (5.4 / S4-B).

Rule for any new coded state: ship its glyph in the same pass, and verify it in **both**
palettes (`SIGHTLINE_CB=1`).

**Asset policy (clarified — supersedes the old "no assets" wording):**
- **No hand-made / human-authored assets** — the human won't make art/audio by hand.
- **Generated assets are allowed:** **procedural / in-engine / shader first; AI only where
  it clearly wins.** Audio stays synthesised.
- **Commit small, optimised generated files** (a font is the headline win — it kills the
  ASCII-`?` limit); **keep large binaries out** so the repo stays lean.
- Most upgrades need **no committed binaries** (Raylib `GenImage*` textures + `LoadFontEx`
  font baking are in-engine). Build checklist: `CLAUDE.md` → ROADMAP **PHASE 5**.

---

### H.1 THE HOLOGRAM — the board is a scan, and colour carries meaning (owner direction, 2026-10-02)

> Remember we want the game to look like a holographic projection of the battlefield. Details in
> shapes, not entities. See it as a LiDAR scanner on every soldier's person that scans the
> environment. The soldiers themselves are represented, not rendered.

> ...but be careful with the visual style. If we limit colours and styling too much it will look
> bland and boring very fast. Visual identity and colours help a lot with that.

**What that settles.** The projected view is a RECONSTRUCTION the operator reads at HQ, not a lit
model of a place. Nothing in it is lit; everything in it EMITS. Its vocabulary:

- **The plate.** Known ground is a dark plate with a lattice and scan RETURNS (short ticks), denser and
  brighter where the observer stood close. Unknown ground is not drawn at all.
- **Structures are edges over a translucent body.** The edges are the information; the body is there so
  a wall reads as a surface rather than a cage. Bodies never hide edges, but they do hide the floor
  paint and the chips behind them (P44's occlusion rule still holds).
- **Units are represented, not rendered.** Chips and markers, never figures. (The marker pass is
  ROADMAP H4.)

**Colour is information, and there is a lot of it.** A single-hue hologram is the bland failure the
owner warned about. Each biome has its own hologram set (`View3D.HoloFor`) with four roles:
KEY (structures), SECOND (low cover and props, so head-high and waist-high never share a hue),
GROUND (plate and returns) and GLOW (the top of the height ramp: plateaus shade from ground toward
glow by tier, so height is a colour as well as a shape). The eight KEYs are pairwise distinct, so the
rooms read as different places at a glance.

**Reserved hues.** Squad cyan, hostile red, boss orange, objective gold and the accent amber keep
their meanings, so terrain stays at least 55 RGB units from all of them. `SIGHTLINE_HOLOTEST` leg (A)
asserts it. **MAGMA's key is the one named exemption**: ember IS that room.

**The tiers keep their meanings.** VISIBLE is the set at full strength, scaled by how close the look
was. REMEMBERED is the room's key cooled toward grey, still in lines (P38/P39). UNSEEN is nothing.

**The scan layer is the player's default, in both views.** It is presentation, not a rule change:
the AI, combat and the autopilot do not read it. The P32 objection (pressing `I` would reveal the
map) is answered by making the flat board honour it too. One rule closes a gap the scan alone would
open: **what you can shoot, you can see.** A hostile under any soldier's line of fire is on the
picture even past the scan's reach (`Vision.Contacts`), so the FIRE verb never lights for a target
the operator cannot see. The incoming-fire forecast, overwatch lanes, banner auras, the acting
enemy's plan and the flat autocam are all built from contacts only. Artillery target zones are
deliberately NOT gated: the warning is about the player's tile, not the gun's.

**What this changes that the autopilot cannot see.** For a human player this is fog of war: hostiles
past the scan are not on the board. The balance instrument never reads `Vision`, so this is unpriced
by construction, and it makes the game harder for a person, not for the autopilot. §5's "fog of war
deferred" decision is superseded for presentation; it still stands for the RULES.

## 4. SIGHTLINE — honest scorecard

Graded against the pillars/principles above. "Strong" = a genuine strength to protect;
"Watch" = a hypothesis worth auditing in code/playtest; "Gap" = a known hole; "Thin"
(FUL-1) = a pillar that exists in code but carries less *play-weight* than the design
assumes — the system is built, measured, and largely fails to reach play.

| Area | Grade | Notes |
|------|-------|-------|
| Feels good (juice) | **Strong — and MEASURED since P25, on a corrected basis** | Hit-stop, recoil, tracers, shake, zoom-punch, floating text, procedural SFX. The grade stands but its BASIS is corrected: it was awarded on a list of features that exist, with nothing measuring them, for eighteen milestones. `SIGHTLINE_JUICETEST` (P25) now measures the feedback footprint of every shot outcome, all 23 action-bar verb rows + MOVE, and 9 damage routes. What it found: the ladder IS monotone, **every committing verb is both seen and heard**, and the kill signature is universal across all 9 routes — but the proportionality rule was **broken at the bottom step** (a whiff out-punched a graze) and **across the blast class** (the frag had no bloom); both are fixed and gated. Still open and NOT covered by the grade: burn and bleed arrive with no sound and no weight, the combat log records shots only, and 12 modal verb ARMS are silent. See §C.1 — and the instrument cannot hear, cannot see a pixel, and cannot measure fun. |
| Reads clearly (full-info board) | **Strong** | %-to-hit, threat pips, cover shields, FLANKED tooltip — and since SIGNAL: status pills, role rings, visible focus cone, enemy-ID tooltips. This is the identity — don't erode it lightly. |
| Content breadth | **Strong** | 8 objectives, biomes, a 21-archetype enemy roster, 35 authored arenas, perks/specs/traits/boons/contracts, branching map, 4 modes. Lots of *combinations* — whether they all **reach play** is the engagement-mass question below. |
| **First contact / encounter geometry** | **Strong (was the headline issue)** | 4.2 cut sight range + built the mid-field screen; alert tiers (4.3) + concealment (4.4) completed the fix; SIGNAL made the boards biome-true. First contact is a deliberate, rewarded choice now. See §5. |
| Decision quality per turn | **Measured (W2+)** | No longer a hypothesis: the flywheel instruments meaningful-choices/turn and lead-swings/match, and UNDERTOW/APEX moved both. The live question is the **~0 policy gap** (sloppy play is fully viable) — accept-vs-sharpen is parked at FUL-13. |
| Output-randomness feel | **Addressed** | Graze band, streak-breaker (S4-C), always-on combat log ("did the dice cheat me?"), banded odds colors. The rage surface is mitigated, not gone — %-to-hit stays genre-true. |
| **Death stakes** | **Addressed (FUL-7), measured** | The moment of death is now a 3-turn BLEED-OUT with real counterplay — STABILIZE freezes the clock, the corpsman's PATCH revives, DRAG/EXTRACT carry the body, a won field recovers the survivor gravely wounded (Wound 3 + the near-death scar track), and only telegraphed AoE/fire can finish a downed soldier. Measured (paired h0; review-fixed build, same-slot re-measure): soldier true-KIA **-40%** (125→75 on slots 0-9), 186 downs staged at a **33% save-rate** (the honest ledger — a body finished by AoE/fire while down is a death, not a save), STABILIZE a live first-class verb (~60 uses/chunk). What remains thin is the REVIVE half: the corpsman reaches only ~38% of missions (backfill-only roster), so revives are rare (7 measured) — the FUL-13 founding-squad question, recorded not quota-chased. |
| **Engagement mass** | **Thin — and C3 measured the size of it** | The comeback economy (BRACE, morale/rout, the verb boons) is tuned for battles that mostly don't happen: 2-enemy pods executed serially in 3-4-turn missions. The balance bot has used BRACE **zero** times in ~500 measured missions, and the FUL-1 PROCS column now shows which held boons never fire. One real multi-pod battle per mission was the fix (FUL-6). **C3 put a number on the residue and it is worse than "thin": on a WON non-kill mid-run mission the squad kills 25.1% of the force it deployed against, and on a won EXTRACT 3.3% — 0.27 bodies of 8.14.** Five of the eight objectives deploy a full hostile force that is, in play, scenery (`Defend` is the exception and kills 4.28 a mission — more than any other non-kill objective). **The counter-example is worth keeping in view: mid-run `Eliminate` is the densest fight on the roster — second-longest, most bodies killed per mission of anything in the game, second most lethal to the squad.** That is the same finding one layer up: it is not that the battles are small, it is that on most objectives the battle is optional. See §5.2. |
| Screen usage / UI framing | **Addressed (4.1)** | Full-bleed board with translucent floating panels; W11 de-occluded the HUD and FUL-3 fixed the chip reflow. |
| Onboarding | **Addressed (RESONANCE T1)** — was an over-claim | The W11 grade ("Addressed") was wrong and is recorded here as the mis-grade it was: what shipped was a 5-card callout strip on mission 1 that taught **3 of ~14 verbs** while the bar showed twelve (FUL-12 dimmed the other eleven — dimming is not staging), plus a six-bullet rules wall on the intro, i.e. the exact artefact §3.G says not to ship. T1 replaced it with the shape §3.G actually asks for: a scripted, non-persistent, restartable **TRAINING OP** (8 well-ordered problems on an authored arena — move, cover, flank, fire, overwatch, grenade, ability, clear), **staged verbs** (drill + mission 1 only, with a permanent SHOW ALL escape), and **10 just-in-time field tips** (one per untaught verb, once per profile, fired the first time its precondition is true in play). The intro is one line. The FIELD MANUAL stays the reference it always was. Hook: `SIGHTLINE_TUTTEST`. |
| Accessibility | **Improving** | Colorblind palette + brightness/gamma shipped (Display settings). No text-scale pass yet (3.13). |

**Reading of the board:** SIGHTLINE is **wide, juicy, and — since the flywheel — 
measurable**. The encounter opening that was the weakest link is fixed and protected.
The two thin pillars both got their stage in FULCRUM: **engagement mass** (FUL-6's
pods-of-3 + linked activation put the comeback economy into real multi-pod battles)
and **death stakes** (FUL-7's bleed-out window turned the instant cut into measured
triage drama — a 33% save-rate where death was total). The open tail is presence, not
stage: the corpsman reaches too few missions for REVIVE to carry its weight, and the
policy-gap accept-vs-sharpen question — both parked at FUL-13.

---

## 5. The information-design decision (fog of war: considered, deferred)

This section exists so the decision is **on the record and reversible with eyes open.**

**The problem (validated by the numbers).** First contact in SIGHTLINE is an
*accident*, not a *choice*. With an 18-tile-wide board, ~8-tile moves, and a 12-tile
activation sight range, there is essentially **no opening move that doesn't trip a pod**.
Three knobs (map size, movement, sight range) all push toward instant engagement, and
the woken pod gets a free scatter — a milder cousin of [XCOM's much-criticized
"free move on reveal"](https://steamcommunity.com/app/268500/discussions/0/366298942104526236/).
The *felt* result: the player can't "find their footing before the encounter starts."

**The options considered:**

1. **Lean perfect-information (the *Into the Breach* direction).** Remove surprise
   entirely; telegraph everything; make first contact a non-event. Coherent, but it
   pushes SIGHTLINE toward pure puzzle and discards the squad-tactics fantasy.
2. **Add fog of war + a restrictive, soldier-focused camera (the original nudge).**
   Hide the map; reveal by vision; make scouting real. *This is the most evocative
   option and the most expensive — and it fights our own foundation.* Fog [slows
   pacing and creates information-horizon problems](https://www.gamedev.net/forums/topic/547996-not-having-fog-of-war-in-turn-based-strategytactics/),
   and crucially it **subtracts from systems we already built**: threat-preview can't
   preview unseen enemies, and full-board readability (pillar 3) is the thing we'd be
   trading away. A restrictive camera also fights the genre (tactics is about reading
   the *whole* board) and demands heavy auto-framing work to not feel like chores.
3. **Concealment + alert tiers + spacing/terrain + full-bleed UI (the targeted fix).**
   Keep the perfect-information identity. Solve *first contact* directly:
   [XCOM 2-style **Concealment**](https://www.ufopaedia.org/index.php/Concealment_(XCOM2))
   (start hidden; reposition and scout freely; **you choose when to break and engage**;
   ambush pays off) is *purpose-built* for "find footing, choose your moment." Add
   **alert/awareness tiers** (green → yellow → red) so being spotted is gradual and
   telegraphed, never a gotcha. **Tune the three knobs** (push spawns back, add
   sightline-blocking terrain, lower/soften sight range, reconsider the free scatter).
   Ship the **full-bleed translucent UI** for world presence.

**The decision: pursue Option 3.** Rationale:

- It gives the *exact* experience the human asked for — *careful, deliberate,
  find-your-footing-before-the-fight* play — **without hiding the board**, so it
  preserves pillar 3 and every system that depends on it (threat preview, %-to-hit,
  cover annotation, juice).
- Concealment converts first contact from an **accident** into a **rewarded choice** —
  fixing the root cause, not masking it.
- It is **far lower risk and cost** than a fog + camera + map rebuild, and it doesn't
  require building auto-framing camera tech to avoid being annoying.

**Fog of war is *deferred, not rejected.*** It remains the right tool *if and only if*
we deliberately decide SIGHTLINE should become a **recon-survival** game (the right end
of the spectrum). Revisit it only **after** Option 3 ships and playtests, and only as a
**flagged prototype on the larger maps**, judged on one question: *is partial-information
SIGHTLINE more fun than full-information SIGHTLINE, knowing it costs us threat-preview
and readability?* Until that bar is cleared, we do not pay its price.

---

### 5.1 AMENDMENT — the mid-mission checkpoint (deferred in wave W5, 2026-08-29; SHIPPED 2026-12-23, see the end)

Same contract as §5: **on the record and reversible with eyes open.**

**The problem.** Until W5 the game had *no way to quit*. The pause card carried 18
controls, the main menu 9 entries, and neither offered an exit — and because
`Raylib.SetExitKey(KeyboardKey.Null)` is load-bearing (ESC cancels a targeting mode and
opens the pause card, and must never close the window), ESC could not do it either. The
only sanctioned ways out were **ABANDON RUN**, which destroys the run, or **alt-F4**.
W5 shipped `QUIT TO DESKTOP` on both surfaces. That half is not in question.

The half that *is* a design decision: **the campaign checkpoint is written at mission
start and nowhere else** (`SaveGame.Save(_run)` in `Game.SetupMission` is the only live
gameplay call site). So quitting fifteen minutes into mission 5 rewinds to the beginning
of mission 5. Every turn since is gone.

**The options considered:**

1. **A real mid-mission checkpoint.** The board is fully describable — units, tiles,
   objective state, pod alert tiers, the anim queue's terminal state — and `SaveGame`'s
   source-generated JSON contexts make another DTO cheap. Quit exactly where you stand.
2. **Accept mission-restart-on-quit, and say so out loud.**
3. **Say nothing** (the status quo before W5, which is what made the missing exit worse
   than merely missing: a player who force-quit lost work and was never told they would).

**The decision: Option 2, for now.** The confirm text on the pause card reads *"the
current mission restarts from its start"* — the player is told the price before they pay
it, and `SIGHTLINE_QUITTEST` asserts the claim is TRUE: the quit path writes nothing,
deletes nothing, and leaves the mission-start checkpoint byte-identical and `meta.json`
untouched.

Rationale, and the honest cost:

- **A mission is a coffee break, not an evening.** Measured over five Release autoplays
  (audit wildcard-8, base `d350416`), a whole six-mission campaign runs 3,581–17,163
  frames — roughly two minutes of *animation* for the entire campaign. The lost work of
  a mid-mission quit is bounded by one mission, and one mission is the unit this game is
  already built around: it is the unit the checkpoint uses, the unit the barracks sits
  between, and the unit the end card counts.
- **A mid-mission save is a new persisted format, and this project has been burned by
  persistence twice** — `PublishTrimmed` destroying save/load while the game still booted
  (`docs/DISTRIBUTION.md` §3), and a `catch { }` that let a broken publish look healthy.
  A board DTO is not a small format: it would need a golden fingerprint in the SAVETEST
  family, and it would need to survive every future change to `Unit`, `Grid` and the
  objective state machines. That is a wave of its own, not a rider on a UI wave.
- **It would also be a save-scum surface.** §1's "stakes that bite" is a pillar: a
  quit-anywhere-resume-anywhere checkpoint inside a mission makes reloading past a bad
  roll a two-click operation, and the run-to-run loop (pillar 3) is priced on losses
  being permanent. That is a real design question, not just an engineering one, and it
  deserves to be answered deliberately rather than acquired as a side effect of adding a
  QUIT button.

**Deferred, not rejected.** Revisit when either of two things is true: a recorded human
session (audit wildcard-6's journal proposal) shows real players quitting mid-mission
often enough to matter, or a mission's median wall-clock length grows past the coffee
break the argument above rests on. If it ships, it ships with the save-scum question
answered first — most likely as a **suspend-and-close** (the file is consumed on resume,
so it restores a session rather than banking a reload point), which keeps the stakes and
buys the convenience.

**SHIPPED 2026-12-23.** Missions on big boards outgrew the coffee break. The save-scum question, answered:

- **One slot, written by the game, never by the player.** `mission.sav` is written as each player turn
  begins, after every order once it has played out, and the moment the turn is ENDED. So an order given stays
  given and an ended turn stays ended: quitting while the
  enemy acts resumes in the enemy's turn, with the enemy's dice.
- **The dice are in the file.** The same orders give the same results, however often it is loaded.
  Reloading to re-roll a missed shot is not possible.
- **It dies with what it belongs to.** Any write or removal of `save.json` (a mission won, a run lost,
  the emergency redeploy, a new run) drops it, and it names the `save.json` it was made beside, so
  a copy put back later is refused.
- **Not consumed on load**, against the guess above. Then a crash or a power cut after CONTINUE would cost
  the mission, and it would close nothing the dice do not already close.
- **What stays open:** killing the process while a shot is still being drawn takes that one order back. Closing
  the window or QUIT does not: the game lets it land and writes before it exits.

## 5.1 The enemy ammo economy (decided 2026-08-29, wave W2 "THE OPPONENT ACTS")

This section exists because the project had never *made* this decision — it **defaulted
into** one, and the default was the bad half of a real design fork.

**What was actually shipping.** Hostiles are handed exactly one clip at spawn
(`Mission.cs:277/1236/1249/1323/1832`) and there was **no enemy reload verb anywhere in the
codebase.** So "dry" was not a tempo state, it was **death by other means**: a hostile that
emptied its magazine stopped being a combatant for the rest of the mission and simply stood
on the board. It was invisible on top of that — enemy ammo appeared nowhere in `Hud.cs` or
`Renderer.cs`, so the player could neither read it nor plan around it.

Measured on the current tree (`SIGHTLINE_AIIDLETEST`, base `4784803`), counting only **contested**
act-opportunities — at least one soldier still standing, because on an all-downed board `Ai.Plan`
returns an empty plan by design and every hostile idles regardless of ammo:

| frame | acts | on an empty weapon | of those, produced nothing |
|---|---|---|---|
| n=16 campaigns | 755 | 69 (**9.1%**) | 42 (**60.9%**) |
| n=32 campaigns | 1195 | 39 (**3.3%**) | 24 (**61.5%**) |

The *rate* is sample-dependent (3-9% of contested acts); the *consequence* is not — **~61% of
dry-weapon acts produced nothing in both frames.** An earlier draft of this section cited "11.5%
… essentially all of them": the first figure was unsplit (it counted the bleed-out window) and
the second rounded 61% up to "essentially all". Both are corrected here, and the correction is
the reason CLAUDE.md's rule reads *do not cite a number you have not just re-measured*.

**The fork.** Two coherent options, and only two:

| | **(a) A reload verb** | **(b) Per-turn clip refresh** |
|---|---|---|
| Rule | a dry hostile spends 1 action changing the mag | ammo silently refills each enemy turn |
| Cost to the player | a free turn of tempo they can *bait and punish* | none — the state is deleted |
| What it adds | suppressing fire and long fights acquire a point | nothing; it removes a system |
| What it costs us | one more branch, and it must be **legible** or it is invisible pressure | the enemy's magazine stops meaning anything |

**The decision: (a), the reload verb** — mirroring the player's own `Game.DoReload` exactly
(one action, full clip, does not end the turn). Rationale, in the order that decided it:

1. **Symmetry is the game's contract.** The player reloads; the reaction system, the shove,
   the brace and the overwatch cone are all already team-symmetric (see `CLAUDE.md` →
   "How a turn flows"). An opponent that never has to manage a magazine is playing a
   different game from the one the player is playing, and §3.A calls that a false choice
   worn by the *player's* ammo management.
2. **It creates a decision instead of deleting one.** §3.A: an interesting decision needs
   consequences. Option (b) makes "how much fire has this hostile put out?" unanswerable and
   therefore unusable. Option (a) makes it a live read — *this one is empty, push now* — which
   is exactly the kind of minute-to-minute lever §2 asks for and costs no new verb, no new
   screen and no new number.
3. **It is the only option that fixes the actual defect.** The defect was not "enemies run
   out of ammo"; it was "a hostile that runs out stops existing while still standing on the
   board." (b) hides that by making the state unreachable. (a) turns it into a beat.

**The constraint that comes with it, and it is not optional.** A reload the player cannot
see is invisible pressure — a hidden clock that quietly makes the game harder. So the
decision *includes* the read: the hostile token carries a small ammo pip row
(`Renderer.DrawEnemyAmmoPips`), and a dry hostile carries a **DRY** chip — an empty-magazine
glyph plus the word — in `DrawUnitStatusChips`. Per §3.H the actionable state is carried by
SHAPE and TEXT, not by hue, and both are drawn only for hostiles already in contact
(`AlertLevel.Alert`) so a dormant "?" pod still gives nothing away.

Two things this rule was found violating in review, and both are now enforced rather than
asserted. **(1)** The read must actually be *visible*: the first version drew its own pill and pip
row into p.Y+24..+42, the band `DrawUnitStatusChips` owns and paints LAST, so on any hostile
carrying BRN/BLD/DAZ the pill lost 9 of its 15 px and the pip row vanished entirely. The DRY read
therefore lives *inside* that late pass now, and `SIGHTLINE_AIIDLESHOT` stages a DRY+BRN token so
the claim is checkable from one frame instead of taken on trust. **(2)** "One decision" has to
mean one switch: the read is gated on `Game.AiIdleFix`, the same dial as the reload verb. Before
that, turning the reload off left hostiles wearing a permanent DRY badge advertising a state the
player could do nothing about. **If a future wave removes the read, it must remove the reload with
it** — the two are one decision, and the code now makes that structural.

**What this is NOT.** It is not an ammo *economy* in the resource-management sense: there
are no magazines to count, no ammo pickups, and no attrition model. A hostile can reload
indefinitely. The only thing being bought here is a **one-action tempo window** the player
can create and then spend, and that is the whole of the intended scope.

**The honest cost.** This makes the game harder in principle — a hostile that used to be
permanently neutralised on 3-9% of its contested act-opportunities is now merely delayed by one
action. In practice the cost was measured and is not distinguishable from zero: over 800
CRN-paired campaigns, run completion 25.2% → 23.8% pooled (McNemar p=0.451), mission win-rate
78.94% → 78.56% over ~1400 missions, soldier deaths per mission 1.340 → 1.340. See
`docs/measurements/w2/` and `docs/DEVLOG.md` §W2; `SIGHTLINE_AIIDLEFIX=0` restores the pre-W2
behaviour — and, since the review, the pre-W2 *read* — exactly.

---

## 5.2 What the opponent's SHOT is worth (decided 2026-08-30, wave C2 "THE OPPONENT DECLINES")

§3.A says a decision is interesting only when **no option dominates**. That test was being applied
to the player and not to the opponent. `Ai.Plan` scored any reachable tile that offered a shot at
`100 + bestHit`, while every terrain term in the same function is bounded well under ~64 — cover
36, height ~28, flank −25, standing in fire −60, ending in a player overwatch lane −26. **A flat
+100 for "a shot exists" is a dominant option in the literal §3.A sense**, and it made every
positional term in the planner advisory: the opponent would step out of full cover, into a
flanked tile, into a watched lane, for a marginal shot, because 100 > 36.

**What the measurement corrected.** The claim inherited from the CROSSCUT handoff was that the
opponent therefore "shoots at any hit chance". It does not: instrumented on `17934ee`, **0 of 649
of its shots were under 20% and 88% were at 60%+**, because `bestHit` already contains the hit
chance and so ranks targets sensibly once the unit is standing somewhere. The defect was never
shot QUALITY. It was that the opponent never paid attention to what the firing position COST. That
distinction decided the shape of the fix and it is the reason this section exists.

**The decision.** Weight the shot by the chance it connects, and price the alternative honestly:

1. **The tile term is a hit-weighted value, not a constant.** `ShotSeat + bestHit x P(hit)`, with
   **one piece of arithmetic worth naming honestly**: `bestHit` already contains the hit chance,
   so the term expands to `ShotSeat + hit^2/100 + bonuses x hit/100` — a hit-SQUARED weighting,
   not an expected value, and an earlier draft of this section called it one. The squaring is kept
   deliberately: it makes the opponent more hit-greedy than an EV maximiser, which suits a fight
   where a soldier dies in about two connections (an EV maximiser is indifferent between one 80%
   shot and four 20% shots; an HP bar is not). With
   `ShotSeat = 18` — deliberately **one level of cover**, because the trade the term arbitrates is
   *stand in the open with a shot* vs *stand behind that wall without one*, and those should be
   comparable, not one of them free.
2. **A shot may be declined, but only against a reference the unit could actually reach.** The
   bar is a RATIO against `Combat.AsIfExposed` — the same shot with the defender's cover taken
   away, which is what an overwatch reaction catches. The first draft used an ABSOLUTE
   expected-damage bar and declined 35 shots at 80%+ hit chance, because a popgun against armour
   is ~1.0 expected damage at any hit chance; declining a clean 90% shot does not read as a
   smarter opponent, it reads as a broken one, and it is wrong on the merits because that unit's
   alternative is worth ~1.0 too.
3. **Firing has a price and it is already in the model.** EXPOSED BY FIRE gives every soldier who
   can see a unit that fired and stayed put +12 aim and +12 crit against it until it moves.
   Holding a lane or digging in does not. So the decline bar rises with the guns already trained
   on the tile, and under two or more of them the freed action buys survival rather than a lane.
4. **The chargers are exempt.** BERSERKER / HOUND / STRIKER / DRONE and the Legion BREAKER's
   second rage never decline. §3.A's anti-turtle rule cuts both ways: the force needs a shape that
   closes, and an opponent whose chargers took cover would not read as smarter, it would read as
   broken.

**The honest cost, and it is the interesting half.** A held enemy lane was measured to FIRE
**24-27% of the time** (n=457/461 lanes, of which 442/455 are genuine overwatch rather than the
PIKEMAN's braced cone) — and *fired* is the word, not *paid off*: at the reaction's −10 aim mod a
fired shot often misses, so the true payoff is lower still. An overwatch is therefore worth at
most ~0.20 of the shot it replaces. A decline rate large enough for a player to *feel* also looks
like a worse opponent — at 51% declines, run completion read 55% → 75% on the same 20 worlds —
though that probe is **suggestive only** (b=2, c=6 discordant, exact two-sided p = 0.29, and
confounded: its baseline is the pre-change binary while the probe carries both the new tile term
and the maximal-decline gate). **So the shipped gate declines about 0.65% of the shots on the
table, and on the evidence available that is the right answer for this game as it currently
stands, not a hedge.** The binding constraint is not the gate: it is that an enemy
overwatch is a 360-degree watch held from wherever the unit happens to be, with no lane selection
at all (only the PIKEMAN's BRACE picks a cone). **Give the opponent a reason to watch a particular
piece of ground and the decline becomes worth taking; until then it is not.** Recorded as the next
wave in `docs/ROADMAP.md`.

**P10 "THE HELD LANE" (2026-09-03) answered the last paragraph, and the answer was not the one it
predicted.** The lane exists now: `Ai.ChooseLane` picks one of eight compass axes by the approach
ground it would cover, and the ordinary-overwatch exec arms the player's own `OwFocused` cone with
it, so the hostile takes the *same trade the player takes* — `+Combat.FocusOwAim` inside the arc,
blind outside it. That symmetry is the design point, and it is a trade rather than a buff on
purpose: the 360-degree watch it replaces threatened everything and could not be walked around, so
it was both a worse verb to play against (no counterplay) and a worse verb to look at (the wash
covered the open board and therefore marked nothing). **But "give the opponent a reason to watch a
particular piece of ground and the decline becomes worth taking" is now measured, and it did not
happen: CRN-paired on base `4c1ca3a`, n=320 per rung per arm, heat 4 and heat 8 came out with ZERO
discordant campaigns in 320 and heat 0 with two.** The reason is one line of telemetry the C2
round did not carry: the `overwatch` branch fires **0.15-0.46% of enemy acts**. The binding
constraint was never the lane's AIM, and this section said it was. It is the branch's FREQUENCY —
which is `Ai.DeclineWatchRatio`'s business, and P10 priced that dial rather than spending it
(`SIGHTLINE_DECLINEWATCH`; DEVLOG §THE HELD LANE). **A verb the opponent takes once every few
hundred acts cannot be made to matter by making it better.**

`SIGHTLINE_AIDECLINE=0` restores the pre-C2 opponent exactly. Round: `docs/measurements/c2/`,
960 CRN-paired campaigns on base `17934ee`. **Four rungs net one discordant pair and heat 8 nets
two — but 124 of 480 paired worlds (25.8%) came out differently, so the round is near-inert in
AGGREGATE, through cancellation, not per world.** Mission length is directionally shorter
(−0.19 turns, chunk-paired t(23) = −1.60, p ≈ 0.12) and shots-per-kill is flat (3.153 → 3.157).
At 4 discordant pairs the heat-8 rung could not have detected anything at all, so the flat rows
are an absence of evidence rather than evidence of neutrality; see DEVLOG §5.
## 5.2 The objective CLASS (decided 2026-08-30, PROGRAM CONTOUR wave C3 "THE TWO GAMES")

Same contract as §5: on the record, with the alternatives named and the cost of the one
we chose stated.

**The finding.** SIGHTLINE has eight objectives and they belong to two classes. Two end
only when hostile bodies fall — **ELIMINATE** (all of them) and **DECAPITATE** (one named
one). Six end when the squad reaches a tile, holds a timer or sets a charge. On mid-run
campaign nodes, measured over 960 campaigns (base `17934ee`, `docs/measurements/c3/`):

| on Combat + Elite nodes | win% | ±SE | n |
|---|---|---|---|
| KILL | **38.5** | 3.1 | 247 |
| NON-KILL | **81.5** | 1.1 | 1243 |

**43 points — larger than any step on the heat ladder.** And the reason is not force
size, mission length or reinforcement volume (all three refuted by measurement; DEVLOG
§C3 §2). It is the win condition: **a WON non-kill mission kills 25.1% of the force it
deployed against, and a won EXTRACT kills 3.3%.** **Five** of the eight objectives are
routinely won by walking past an intact enemy force. (Not six: `Defend` kills 4.28 bodies
a mission — 92% of Eliminate's 4.65, more than any other non-kill objective. It does not
decline its encounter, it **outlasts a bigger one**; its low clear% is a denominator
artifact of continuous replenishment, 5.59 deployed + 6.47 added.)

**The options considered:**

1. **Close the gap by making the six harder** — gate the extraction zone on attrition,
   require a partial clear, make the force chase harder. Rejected outright: §3.F wants
   runs to differ by *combinations*, and "clear the room" alternating with "get in and
   out" is the best combination the objective roster has. This option deletes it and
   makes all eight objectives the same mission.
2. **Close the gap by making the two easier** — the direction C3 took, but only partly.
   Taken far enough it has the same failure: a PITCHED mission that plays like a TASKED
   one is not a second game, it is the first game with more walking.
3. **Accept the gap and make it LEGIBLE and PRICED** — the class is stated at the fork
   and the harder class pays more. This is the option that treats the difference as
   content rather than as a defect.
4. **Do nothing.** What was shipping.

**The decision: 3, plus as much of 2 as one well-argued mechanism justifies — and the
pricing half is NOT done.**

The reasoning is §3.A. *"A decision is interesting only if no option dominates, the
options are asymmetric, and the player can make it informed."* The campaign fork failed
the third clause absolutely: it named the objective and nothing named the class, so the
single largest predictor of a node's difficulty was the one property the player could not
read. That is a **false choice** — options that look different and whose real difference
is hidden. And §3.D compounds it: the within-run curve is a clean 98/83/77/78/73/68
stair-step with an unreadable 38.5% node sitting inside it.

So the class is now said out loud, everywhere the player picks a node — **PITCHED** (the
field must be cleared) and **TASKED** (the objective ends it, *and the force can be left
standing*). The second clause is deliberate. §3.A objects to a dominant line **existing**,
not to it being known, and §3.B says telegraph; the optimal policy already declines those
fights, so concealing it only taxed players who had not worked it out.

The mechanical half was held to **one** change with a mechanism, not a difficulty knob:
the anti-turtle clock's reinforcement arm no longer fires on ELIMINATE. The clock's
charter (§3.A, "incentivize aggression") is to make camping worse than advancing — but on
the one objective whose win condition counts bodies, its second arm was not raising the
price of the finish line, it was moving it. Hack and Decapitate carry the same clock and
keep both arms, because their win conditions do not count bodies. That closed 6.5 of the
43 points.

**What this decision costs, stated plainly.**

- **The mechanical half OVERSHOT on mission 1, and this section is where that is admitted rather
  than filed under "unintended".** Mission 1 is always an `Eliminate`, and 22 of the 24 mission-1
  losses in 960 baseline campaigns were the reinforcement wave, so removing it left an opener that
  is a **fixed force which cannot grow against a full squad** — 0 losses in 640 campaigns at
  RECRUIT through heat 4. §3.D's front-loaded-anxiety clause was already discharged by X2; its
  "too easy → boredom" clause is now the live one, and **pillar 5 is on the far side of it.** The
  §3.G justification ("a scripted, low-stakes first mission") stopped applying when RESONANCE T1
  moved onboarding into `GameMode.Training`: an unlosable *campaign* opener buys nothing §3.G asks
  for and only spends stakes. `Mission.OpenerTrim` is the dial that fixes it, and doing so will
  move heat 2 and heat 4 back down — it is a lever plus a re-measured ladder, and it is ROADMAP's
  top item.

- **The gap is still 36.5 points.** This section records a *position*, not a repair. A
  fork between a 45%-node and an 82%-node is only defensible once it is legible AND
  priced. **AMENDED 2026-09-03 by wave THE FORK PAYS — the pricing half is now built; see
  §5.3.** As C3 left it, `MissionNode.Intel` was depth- and kind-scaled and blind to the
  class, so a PITCHED node paid a TASKED node's rate, and the map told the player which
  game they were choosing while offering no reason to choose the hard one.
- **The anti-turtle clock is weaker on ELIMINATE, and turtling is not merely unmeasured — it is
  UNMEASURABLE with the current instrument.** The flywheel's two policies are `greedy` and
  `sloppy`; `sloppy` is an *error* model, not a *passivity* model, and neither camps, so **no
  policy in the harness could reveal a turtle exploit.** The change also touches only the 41%
  slowest Eliminates — precisely the missions where a player was already taking their time —
  leaving the aim ramp alone as the disincentive at a measured mean high-water rung of 1.50. The
  argument for it is structural (a slow Eliminate already punishes itself, because the force stays
  on the board) and it is an argument. `SIGHTLINE_KILLTREADMILL=1` reverses it, and a **camping
  policy in the flywheel** is a prerequisite for anyone pricing it.
- **"You may decline the fight" is now printed on the map.** If a later wave decides the
  encounter should not be declinable, this line becomes a promise the game stops keeping,
  and it has to come off the tooltip in the same wave.

---

## 5.3 What the ROUTE costs (decided 2026-09-03, wave "THE FORK PAYS")

Same contract as §5 and §5.2: on the record, with the alternatives named and the cost of the
one we chose stated. **This section closes the open half of §5.2 and adds a second finding
§5.2 did not know about.**

**The finding, in §3.A's own words.** *"A decision is interesting only if no option dominates,
the options are asymmetric, and the player can make it informed."* The campaign fork failed
all three clauses at once:

1. **SUPPLY strictly dominated COMBAT.** A SUPPLY node fields a lighter force (`EnemyDelta -1
   / StatDelta -1`), heals the squad — and paid **more intel** (base+10 against COMBAT's base).
   It is the definition of a dominant option: safer *and* richer. Measured clear rates back it
   (Supply 94.4% vs Combat 89.2%, W1). ELITE's entire premium over SUPPLY was **+4 intel** for
   +3 bodies and +2 stat, which is not a risk/reward curve, it is a rounding error.
2. **And it dominated a second time, invisibly.** The full heal was applied *before*
   `Run.DebriefSurvivors`, whose fresh-wound gauge reads current HP — so a cleared SUPPLY node
   also erased the attrition the mission had caused. Nothing in the game said so. A hidden
   subsidy is worse than a stated one: it is §3.A's *false choice*, where the options' real
   difference is not the one the player can see.
3. **The PITCHED node was not priced** — §5.2's declared-open half, unchanged for two programs.

**The options considered for (1):**

- **(a) Make SUPPLY's fight heavier.** Rejected: SUPPLY's identity IS the light fight. This
  deletes the node kind rather than pricing it.
- **(b) Take the heal away.** Rejected for the same reason, and it makes the map a flat
  sequence of fights — §3.F wants runs to differ by combinations.
- **(c) Price the safety in intel.** Chosen. The heal *is* the reward, so SUPPLY pays a
  discount (−6) and the fight pays the base. Nothing about the node changes except what it
  costs you to take it.
- **(d) Print the wound immunity instead of removing it.** Rejected on §3.A: an immunity you
  *print* is still a dominant option, only an honest one. §3.A objects to a dominant line
  **existing**, not to it being hidden — that is the same reasoning §5.2 used to justify
  printing PITCHED/TASKED, applied in the other direction, because there the dominant line is
  a *player policy* (decline the fight) and here it is a *reward the game hands out*.

**The decision.** SUPPLY −6, COMBAT +0, ELITE +14, and **+8 for a PITCHED Combat/Elite node**
(`Run.SupplyDiscount` / `ElitePremium` / `PitchedPremium`); the heal moves after the wound
gauge. The ordering `ELITE > COMBAT > SUPPLY` is an invariant at every depth and in both
classes, not a set of numbers that happen to sort, and `SIGHTLINE_FORKTEST` asserts it.

**Changed for new campaigns (`Run.MapRule` 5, 2026-12-31).** Counted over 960 campaigns, a task to kill is the cheap one now: DECAPITATE and
ELIMINATE cost the fewest dead and turns, RESCUE by far the most. So PITCHED +8 paid most for the least, and two nodes of a kind, a class and a
pay (a fork in five) had nothing to weigh. The class price became a price by task (−6, −2, +3, +7) in all three kinds, dealt so that two of a kind
beside each other pay differently. The ordering above now holds for nodes of the same task; ELITE stays above every BATTLE. The unpriced
PITCHED SUPPLY below is priced by the same table.

**What this decision costs, stated plainly.**

- **A PITCHED SUPPLY node is harder than a TASKED SUPPLY node and pays the same.** The class
  premium is deliberately restricted to the two FIGHT kinds, because a PITCHED SUPPLY at base+2
  would jump a TASKED COMBAT at base and put the economy stop back above the fight it exists to
  be cheaper than. The ordering invariant is worth more than that cell (19 of 603 played
  missions at heat 0), but it is a real un-priced cell and not an oversight.
- **The prices are a REDISTRIBUTION and that had to be paid for.** Over the played node mix the
  new table pays 1.88-2.06 intel/mission less than the old one — a ~7% campaign-wide deflation,
  which round 1 of the wave measured as heat 0 falling 53.1 → 46.9. `Run.DepthBase` moved 10 →
  12 to hand the mean back (within 0.12 intel/mission of the pre-wave level). **A pricing change
  that quietly moves the LEVEL is a balance change pretending to be an information change**, and
  this project has been burned by exactly that shape before.
- **Nobody has measured whether +8 is the RIGHT price, and with today's instrument nobody can.**
  The flywheel's route picker (`Game.Autopilot.PickAutoNode`) takes `nn[0]` — it reads neither
  the payout nor the class — so the bot eats the discount without choosing it and walks past the
  premium without seeing it. The wave's 640-campaign CRN round is a *not-a-regression* check
  (heat 0 −3.1 ± 3.59, heat 4 +6.2 ± 4.39, neither resolved) and says so everywhere it is
  quoted. **A valuing route policy in the flywheel is the prerequisite for tuning these three
  constants**, and it sits beside §5.2's camping policy: a design question that is
  *unmeasurable*, not merely unmeasured.
- **"An EVENT node has no fight" is now printed on the map**, along with what a battle in that
  column would have paid. If a later wave gives event nodes a combat arm, that line becomes a
  promise the game stops keeping and has to come off the tooltip in the same wave — the same
  standing obligation §5.2 took on for "you may decline the fight".
  **It has come off:** since `Run.MapRule` 6 an event is met on the way to a battle. In a mission's place it cost that mission's XP and pay, and since the
  shop comes first there was no intel left to answer with: bots that took every event won 29% where the same bots going round them won 40%. The hover
  names the task and the pay as for any fight and says a situation comes first. Maps of older campaigns keep the old event and the old line.

---

## 6. Encounter-design intent (feeds Phase 4)

Design intent only — the build checklist lives in `CLAUDE.md` → **ROADMAP — PHASE 4**.

- **Full-bleed, translucent, non-cropping UI.** Reclaim the ~40% of screen lost to
  margins/bars; float contextual panels with scrims. *(Safe, do-first.)*
- **Bigger *and denser* maps + spawn standoff.** The goal is *standoff distance and
  meaningful traversal*, **not raw size** — empty maps cause boredom turns. More
  sightline-blocking terrain so a 12-tile sight line no longer sees the whole board.
  > ### ⚠ THE "NOT RAW SIZE" CLAUSE WAS OVERRIDDEN BY THE OWNER, 2026-09-16. See §5.5.
  > Raw size **is** the point, because it is what makes positioning a COMMITMENT. The
  > anti-boredom answer is no longer *short* traversal, it is **CONTESTED** traversal.
- **Alert/awareness tiers** (green/yellow/red) replacing binary dormant→instant-scatter.
- **Concealment + ambush** as the marquee mechanic: the careful-opening fantasy.
- **Tune the three knobs** (sight range, movement vs. map, the free scatter).
- *(Deferred behind a flag, only if warranted later:)* fog of war + soldier-focused
  auto-camera.

---

## 6.5 THE BOARD IS THE COMMITMENT (owner direction, 2026-09-16)

**This section records a direction set by the owner, and it OVERRIDES the standing "bigger *and
denser*, not raw size" clause in §6 and the insertion-frame plan in `docs/ROADMAP.md`.** The roadmap's
own words were: *"If a future wave wants genuinely distant objectives it is choosing a different
game, and should say so."* This is the saying-so.

### The argument

> Small maps and long movement including a two action per turn economy with sprint option is just
> plain boring **because positioning doesn't need commitment to do.**

That is the whole of it, and it is a claim about the RATIO of movement to board, not about size in
the abstract. On an 18x11 board with ~6-tile moves and two actions, any tile is reachable from any
tile in about a turn, so choosing where to stand costs nothing and is therefore not a choice. The
pillar this violates is **3 (a well-designed loop)** at the minute-to-minute scale, and it is also
why P42 could measure that a rectangle of wall "gives you somewhere to sit, and sitting is not a
decision" — on this board, *everywhere* is somewhere to sit.

**What a bigger board buys is a real dilemma:** commit one or two FULL turns to relocate the squad
to better ground (inside a building, onto a plateau) and spend those turns unable to fight — or stay
where you are with worse cover and more clustering, and keep the action points for defending
yourself or for the expensive verbs. Neither option is free. That is the trade the current board
cannot express.

### Why "empty traversal = boredom" is not the counter-argument it looks like

§6's clause and `DESIGN.md` §3D are right that *empty* traversal turns are boredom. The error was
concluding that the fix is to make traversal SHORT. **The fix is to make it CONTESTED** — and the
owner supplied the mechanism (see below). A walk that the opposition is actively answering is not an
empty turn; it is the fight.

### The mission shape this enables

- **Enter one side, find the objective in the middle, extract on the other side.**
- A shorter variant: reach the far end, then **return to your starting location**.
- **Bosses / longer challenges**: raid a bunker or a bastion — an objective that takes real time to
  get into and out of.

### The EXTRACTION model (XCOM-shaped), and the fiction check that motivates it

> Extracting someone who has been with you from the beginning doesn't make sense — why did you enter
> a combat zone with them in the first place?

So **ESCORT must not start with the asset in the squad.** The asset is REACHED, and only then does
extraction begin. Once it does:

1. The exit is **far enough away that reaching it takes multiple turns** — by construction, not by
   accident of layout.
2. **Reinforcements spawn one or two at a time from the half of the board the extraction point is
   in**, so the withdrawal is opposed and gets harder the longer it takes.

That is the counter-pressure P54/P55 went looking for and could not find in a constant: P55 gave the
asset a heat term, it worked exactly where it aimed (Escort h8 41.8 -> 61.2) and bought almost no
campaign win rate, because **the asset's survivability was never the missing pressure — the free,
unopposed walk was.** It also answers the half P55 explicitly could not reach: Rescue at 97.4% and
Escort at 88.9% at heat 4, an objective that is free before heat arrives.

### ⚠ BOARD SIZE IS NOT A DIFFICULTY LEVER — the correction that came one attempt in

> We need a difficulty curve very clearly, and map size doesn't do that alone.

**The squad does not grow with the board, so the opposition must not either.** A bigger board buys
COMMITMENT and DISCOVERY; the difficulty curve stays where it already lives — the heat ladder, the
mission number, and the deployment cards.

This was learned by getting it wrong. A 36x22 screenshot showing four hostiles on 792 tiles was read
as a defect, and the force was scaled by board area to "correct" it. The first autoplay on that build
**lost on mission 1 in fifteen turns** — sixteen hostiles against a four-soldier squad. The board had
been turned into a difficulty dial. It was reverted whole.

**The sparse feeling is real and its fix is not more bodies at the start.** §3D's "empty traversal =
boredom" risk applies, and this section's own answer is the one to use: **contested** traversal —
reinforcements arriving from the extraction half, plus a **fixed** sight range that makes the space
genuinely unknown rather than merely wide. Adding starting bodies would buy density by spending the
difficulty curve, which is the one thing the board may not touch.

`SIGHTLINE_BOARDNEUTRALTEST` asserts it: the force REQUESTED and SEATED is identical at 18x11, 24x15
and 36x22 across the opener, a mid-run node and the finale at the apex, and the deploy cap does not
vary either. The property was true by accident before that gate and nothing in `src/` had checked it.

### What this costs, stated plainly

**It severs the CRN chain on every axis at once** and it puts the 35 authored 18x11 arenas out of
play until they are re-authored or tiled. `SIGHTLINE_BIGMAP` unset is the restore arm. Every number
in `CLAUDE.md`'s ladder of record is an 18x11 number and stays one; a big board is a **different
game** and must be given its own baseline rather than compared against that ladder.

---

## 6.6 WHAT THE GAME CAN BECOME — big is the default, and the run is the power curve (owner direction, 2026-10-01)

> We want to go 90% big maps ratio. Small maps are only useful for tutorial and early levels, but the
> majority should be on bigger maps and even bigger than we spoke of for now — vertical and
> horizontal bigger. [...] We need to get rid of the thought of small = good because short, and go
> towards what the game can become.

Asked what to do with the 35 authored 18x11 arenas on a big board, the owner answered the question
behind it instead. Four decisions, in the owner's order of emphasis:

1. **THE BIG BOARD IS THE GAME.** About **90% of missions** play on a big board. 18x11 stays for the
   tutorial and the first missions of a run, where a short fight teaches the verbs. This overturns
   the working assumption behind every wave since FULCRUM, that the small board was the game and a
   big board an experiment (`SIGHTLINE_BIGMAP`). Every number in `CLAUDE.md`'s ladder of record is an
   18x11 number. That ladder now describes the tutorial band, not the game.
2. **BIGGER THAN 36x22 / 48x30, AND VERTICAL.** The target scale is XCOM's: **a whole housing block**
   (ground floor only), or a **smaller footprint with a complex VERTICAL building — a skyscraper of
   about six floors.** Floors are a **data-model change, not a view change** (P27's row in
   `CLAUDE.md`). `Grid` gains a storey axis; line of sight, movement (stairs, ladders, drops), cover,
   the AI planner and the renderer all read it. The projected view is the only one that can show a
   storey, which is why decision 4 comes with it.
3. **A ROGUELIKE'S POWER CURVE IS THE POINT, AND IT NEEDS ROOM.** Soldiers **retire after one run**
   and are never carried into the next. So within a run the squad must **grow a lot**: stronger
   upgrades, stronger abilities, synergies. Across runs, meta progression gives *better options*
   (a richer in-run upgrade pool, unlockable abilities), never stronger carried-over soldiers.
   **"Every small map with soldiers at the power level of round 15 is a snooze fest"**: a powered-up
   squad flattens a small board, and only a big one gives late-run power something to spend itself
   on. **A fresh run with basic soldiers must still feel unique**, through a big library of missions
   and maps and, later, upgrade synergies.
4. **THE PROJECTED (3D) VIEW IS THE ONLY BOARD VIEW** (owner, 2026-12-23; this replaces "3D becomes
   the default, flat stays on `I`"). The flat board is deleted, with no key, setting or flag that
   brings it back; git history is the archive. Visual work goes into the 3D board, and a level only
   has to read there. The HUD, menus and cards stay 2D in screen space.

### The owner's answers on extraction, the veterans and the objectives (2026-10-01, same day)

**EXTRACTION — "board one by one; nobody is left unless you choose to leave them."**
> Soldiers can board the extraction one by one, but the mission doesn't end on its own without
> everyone still alive on board. The mission can be ended as soon as one soldier is extracted, but
> that would leave any soldier not on board the extraction or in the extraction zone behind to die.

- A soldier in the zone can **BOARD**: it leaves the board and is safe.
- The mission **never ends on its own** while a living soldier is still on the ground.
- From the moment one soldier has boarded, the player may **CALL EXTRACTION**: everyone aboard, and
  everyone standing in the zone, gets out. **Anyone else is left behind and dies.**

**WHICH MISSIONS EXTRACT — mission-specific.**
- **RESCUE and ESCORT need the evac.** The owner asked what the difference between them is. Today
  ESCORT starts with the asset in the squad and RESCUE starts with it caged mid-map. Under §6.5's
  fiction rule (the asset is reached, not brought), **they are the same mission**: ESCORT takes
  RESCUE's shape. `Objective` is append-only, so the ordinal stays and its behaviour converges.
- **HACK and SABOTAGE spawn the evac when the task is done, and ALSO end when every hostile is dead.
  No respawns on these missions**, so both routes are real: sneak in, do the task and leave, or go
  in guns blazing and clear the board.
- **A new objective: STEAL.** A carryable object (a drive, a terminal, a piece of tech). A soldier
  picks it up, it can be **passed between soldiers**, and it leaves through the extraction. The
  enum gains a member at the end.
- Kill missions (ELIMINATE, DECAPITATE, DEFEND) keep their own end conditions; the owner did not
  ask for an extraction on them.

**THE VETERAN RESERVE IS REMOVED.** Soldiers retire after one run. W9 SIGNAL's cross-run recall
goes, and the two WAR ROOM unlocks that extend it become power-curve unlocks instead (`MetaUnlock`
is append-only: the members stay, their meaning changes, and an old profile's stored veterans are
discarded on load).

### The run, the acts and the true ending (owner, 2026-10-01, same day)

> We go for 10 now, and we add 2 more acts and maybe a fourth later. The game should be made to not
> win the first run without experience (possible though), and beating the first act unlocks the
> second, but resetting the run. Same for the third being unlocked by beating the second, and the
> fourth needs a secret/puzzle or something like that for a true ending.

- **A run is 10 missions** (was 6): nine upgrade stops between missions instead of five, because
  five is too few to build a roguelike power curve. Missions 1-2 are short (18x11); 3-10 are big.
- **Board size varies per mission**, inside a **size range per mission TYPE**, never by difficulty.
- **ACTS.** A run is one act. Beating act 1 unlocks act 2 as a new starting option, and act 2 is a
  fresh run, not a continuation. Act 3 unlocks the same way. **Act 4 is hidden behind a
  secret or puzzle and leads to the true ending.**
- **Difficulty target:** a first run should usually be lost by a player without experience, but
  it must be winnable.

### How this sits with §6.5's correction

§6.5 stands: **board size is not a difficulty lever.** What changes is where difficulty and *interest*
come from on a big board. Difficulty: the heat ladder and the mission number, as before, now set
against a squad that **grows** within the run. Interest: commitment, discovery, contested traversal
(§6.5), and now **power expression**: a late-run squad must have a board big and complex enough to
make its abilities matter. P59 measured today's big board as trivially easy because the task ends
before the fight arrives. That is a mission-STRUCTURE defect (the extraction model fixes it), and it
must be fixed before big boards become the default, or "90% big" means "90% trivial".

### What this costs

The CRN chain and the ladder of record are tied to 18x11. A campaign that is 90% big boards is a new
game on every axis, so it needs **a new baseline of its own**, built once mission structure and the
power curve exist. Until then, any number measured on it is a single-tree reading, never a
comparison against the old ladder.

## 6.7 HEIGHT: levels 0 to 3, ways up, roofs (decided 2026-12-23, wave 6, first half)

Big boards (mission 3 on) have ground on four levels: hills and terraces in the open, and buildings with
a walkable roof. No walkable space lies under another; that is the storeys half. The goal: height is worth
fighting for, costs something to take, exposes who takes it, and reads at a glance. Code: `src/Levels.cs`
(rules), `src/Mission.Levels.cs` (content). One line each:

| rule | what the player is told | why this and not something else |
|---|---|---|
| UP | by a ramp (one level, +1 tile) or a ladder (any, +2 tiles), nowhere else | a known route is what makes high ground a position: it can be watched, blocked and flanked |
| DOWN | over any edge, +1 tile, unhurt | going up is a commitment, being stuck up there is not fun |
| AIM | above the target: +15 aim, +10 crit, over its low cover; one level or three, the same | the existing bonus, unchanged. A scale would make level 3 the only place worth standing, and be a stat change |
| HIGH COVER | holds against height | otherwise a roof deletes cover on half the board, and cover is what the fights are short of |
| SIGHT | goes both ways; from two levels up only the edge sees down, and only the edge is seen | "why can it shoot me and I cannot shoot it" must never be a question. Standing back is a real choice: safe and blind |
| THE EDGE | low cover against anyone below | the one thing a roof gives a defender, and a flank (climb up) takes it away |
| A STEP BESIDE YOU | one level is low cover, two are high, against anyone not standing on it | what the picture shows |
| REACH | hands and blasts reach one level up or down | a grenade at the foot of a building does not empty its roof |
| FALL | pushed over an edge: 1 damage a level, never the last hit point, overwatch and hunker lost | a shove off a roof is worth doing and is never a cheap kill, on either side |
| WAYS UP | cannot be destroyed | a soldier or a captive stranded by one stray grenade would lose the mission for nothing |

**A building you fight IN or ON.** An authored place is one or the other. Inside: walls on the tile edges,
open top. On: a solid block two levels high with the same footprint, furniture and garrison on top, stairs at
up to two of its doors and ladders at the others. Without storeys nothing can be both, and a wall is see-through
from above while a block is opaque, so the two never look alike. One lesser place a board is a block; on about
three boards in ten the MAIN place is (never the zone of a DEFEND, nor the finale), so an objective is sometimes up there.

**Nothing depends on a hill.** Every raised piece gets at least two ways up, and after the last thing that shapes a
board `Mission.SettleLevels` removes any raised ground that cannot be walked to and away from. HEIGHTTEST checks
both on 768 boards. The number of hills follows the area; nobody is added for them.

**Fog.** Unscanned ground is drawn, picked and pointed at as flat. A pocket whose whole rim is known, all of one
raised level, is drawn dark at that level; that is read off the rim, never off the pocket.

## 6.8 STOREYS: a floor you walk into (decided 2026-12-23, wave 6, second half)

From mission 3 to 9 the main place of about one big board in three has a second floor over its rooms: the same
walls, windows on most sides, a stair inside, one or two ladders outside up to an open balcony. What the squad came for
is up there about one time in three. The goal: the same house is a fight inside, a fight for the windows, and a fight
over who gets upstairs first. Code: `src/Storeys.cs` (the grid), `src/Mission.Storeys.cs` (content),
`src/View3D.Floors.cs` (the picture), `SIGHTLINE_STOREYS=0` (the old board).

**One principle: an upper floor is LEVEL 2, and every rule of §6.7 holds.** Only these lines are new:

| rule | what the player is told | why this and not something else |
|---|---|---|
| UP | by the stair inside or a ladder outside | always two ways, one hidden from the street and one in full view of it |
| DOWN | the same way, or over the open side of the balcony, unhurt | going up commits, it never traps |
| SIGHT | windows and the balcony look out; the floor stops everything else, except down the stairwell | the room under you is the one place you cannot watch. Whoever holds the windows must also mind the stair |
| STAND BACK | from the street only whoever is AT a window is seen, and only they see down | §6.7's edge rule, unchanged |
| REACH | hands and blasts stay on their floor, except at the head of the stair | a grenade downstairs does not empty the room above |
| THROWS | on one floor over anything; to another floor only where one tile sees the other. A click that cannot be says why (THE FLOOR STOPS IT) and the frag stays in hand | what stops a shot upwards stops a frag upwards. `SIGHTLINE_THROWLINE=0` |
| FALL | pushed off the balcony: 2 damage, never the last hit point | §6.7's fall, unchanged |
| DISTANCE | is measured on the map; two floors are never nearer than 2 | range, hearing and overwatch mean the same everywhere |

Walls and windows upstairs are ordinary edges: a wall is high cover, a window low, and both can be broken.

**The atlas.** A floor is an extra rectangle of the same 2D grid, right of the board behind one out-of-bounds column. A
tile (x, y) of it stands over world tile (`Atlas.X(x)`, y); with no floor that is the identity, and `Grid.AW == Grid.W`.
Every array, search, save field and hash works on it unchanged. Two seams know about floors: `Grid.CanSee` and `Grid.Near`.
Every other distance or direction between two tiles goes through `Util.ChebyDist/TileDist` or `Atlas.Dx`; **never subtract
two raw columns.** Board pixels are world positions, so a step up a stair or a tracer out of a window cannot jump.
A real z axis was refused: it touches every array, loop and save field to say what one extra rectangle says.

**The picture.** One floor is looked at at a time. Below it the building is whole; above it everything is cut away to
an outline, so that nothing hides the room being fought over. The picture follows the selected soldier, or the hostile that acts,
when it goes in or changes floor; in between the choice is the player's: PageUp / PageDown, Shift + wheel, or the
switch at the top right. Units are never cut away: a marker on another floor is dimmed and says UPSTAIRS or BELOW, and a beacon does too.

**Who holds it.** The pod that guards the place splits: half at the windows, the larger half where the objective is,
the shooters first. No body is added.

**Nothing depends on the floor.** It is planned only where there is room for a stair and a ladder; the finished board is walked to
every tile up there and back, once with the stair closed, and if that fails the furniture goes and then the floor. STOREYTEST checks it
on 800 boards. Not on missions 1 and 2, the finale, or a DEFEND.

**Two floors, not three.** A third would sit three ladders and two stairs from the street, in a house of about sixty tiles, and the
switch would have to be used every turn. The grid, the picture and the switch did not take more than one until the towers of act 2 (`docs/TOWER.md`), which run behind a switch.

## 7. Do's & Don'ts — quick reference

**Loops**
- ✅ Make the fight fun before polishing the meta screen above it.
- ✅ Give every turn at least one non-obvious decision.
- ❌ Don't let any timescale become rote ("move then shoot" every turn) or a turtle.

**Decisions**
- ✅ Trade-offs with consequences; ~3–5 live options.
- ❌ No dominant strategy, false choice, obvious choice, or overwhelming choice.

**Information**
- ✅ Telegraph danger *before* it triggers; explain *why* an outcome happened.
- ✅ Prefer input randomness (map/biome/pods) for variety.
- ❌ Don't spring unwarned state changes; don't let one output-random roll silently
  decide a mission without mitigation.

**Feel**
- ✅ Juice proportional to event weight; reinforce information.
- ❌ Don't let spectacle bury the signal.

**Visual**
- ✅ Pass the squint test; one job per accent color; value-contrast carries readability.
- ❌ Don't over-bloom, rely on hue alone, or add texture that fights the signal.

**UX**
- ✅ Full-bleed play area; legible, translucent, progressively-disclosed HUD;
  high-contrast affordances; accessible by default.
- ❌ Don't crop the board with opaque chrome or clutter the 20% HUD budget.

**Meta / stakes**
- ✅ Horizontal variety (combinations); loss is felt but survivable.
- ❌ Don't make outcomes foregone (snowball or death-spiral) with turns still to play.

**Identity**
- ✅ SIGHTLINE is **perfect-information squad tactics with bite.** Protect readability.
- ❌ Don't drift toward hidden-information by accident — that's a deliberate pivot (§5).

---

## 8. Sources & further reading

**Frameworks & decisions**
- [MDA framework](https://en.wikipedia.org/wiki/MDA_framework)
- [Sid Meier — games as interesting decisions (GDC 2012)](https://www.gamedeveloper.com/design/gdc-2012-sid-meier-on-how-to-see-games-as-sets-of-interesting-decisions) ·
  [Interesting choices analysis](https://critical-gaming.com/blog/2011/4/12/interesting-choices-interesting-gameplay-pt1.html)

**Information & randomness**
- [Randomness and game design (input vs output)](https://www.gamedeveloper.com/design/randomness-and-game-design) ·
  [Burgun — output randomness in strategy](http://keithburgun.net/how-strategy-games-can-use-output-randomness/) ·
  [Kotaku — randomness is not all the same](https://kotaku.com/randomness-in-video-games-is-not-all-the-same-1841049263)
- [Into the Breach — design (Game Developer)](https://www.gamedeveloper.com/game-platforms/road-to-the-igf-subset-games-i-into-the-breach-i-) ·
  [ITB and dynamic puzzles](https://blogofarcanesecrets.wordpress.com/2018/03/09/into-the-breach-and-dynamic-puzzles/)
- [Enemy attacks & telegraphing](https://www.gamedeveloper.com/design/enemy-attacks-and-telegraphing) ·
  [WoW enemy silhouettes](https://motheread.org/how-blizzard-uses-enemy-silhouettes-to-help-players-react-instantly-in-combat/)

**Encounter design (the SIGHTLINE problem)**
- [XCOM 2 Concealment — UFOpaedia](https://www.ufopaedia.org/index.php/Concealment_(XCOM2)) ·
  [How concealment works — PCGamesN](https://www.pcgamesn.com/xcom-2/how-concealment-works-in-xcom-2)
- [Pod-activation criticism — Steam](https://steamcommunity.com/app/268500/discussions/0/366298942104526236/)
- [Fog of war tradeoffs — GameDev.net](https://www.gamedev.net/forums/topic/547996-not-having-fog-of-war-in-turn-based-strategytactics/) ·
  [Turtling](https://en.wikipedia.org/wiki/Turtling_(gameplay)) ·
  [Turn-based tactics](https://en.wikipedia.org/wiki/Turn-based_tactics)

**Feel, flow, UX**
- [Swink — *Game Feel*](https://shop.elsevier.com/books/game-feel/swink/978-0-12-374328-2) ·
  [Vlambeer — "Juice it or lose it"](https://www.gamedeveloper.com/design/squeezing-more-juice-out-of-your-game-design-)
- [Flow theory (Csikszentmihalyi)](https://yukaichou.com/gamification-analysis/flow-theory-complete-guide-csikszentmihalyi-optimal-experience/) ·
  [Chen — *Flow in Games* (thesis)](https://www.jenovachen.com/flowingames/Flow_in_games_final.pdf)
- [Game UX design](https://www.protopie.io/blog/game-ux-design) ·
  [Affordances in game systems](https://machinations.io/articles/affordances-in-game-systems-design)

**Visual design**
- [Limited color palettes in game art](https://www.wayline.io/blog/limited-color-palettes-game-art) ·
  [60-30-10 rule](https://itch.io/blog/478705/a-short-recommendation-color-palettes-and-the-60-30-10-rule)
- [The squint test](https://medium.com/@sifatrabbani_UX/the-squint-test-0677a08de848) ·
  [Squint test (NN/g)](https://www.nngroup.com/videos/squint-test/)
- [Into the Breach — functional art](https://pressstartgaming.com/into-the-breach-a-tactical-masterpiece/) ·
  [Bloom post-processing (use sparingly)](https://pingpoli.medium.com/the-bloom-post-processing-effect-9352fa800caf)

**Meta-loop & teaching**
- [Building a roguelike — progression & run structure](https://www.strayspark.studio/blog/building-roguelike-ue5-procedural-progression) ·
  [Roguelite progression systems](https://gamerant.com/roguelite-games-with-best-progression-systems/)
- [Tutorials (video games)](https://en.wikipedia.org/wiki/Tutorial_(video_games)) ·
  [What Video Games Have to Teach Us — Gee](https://en.wikipedia.org/wiki/What_Video_Games_Have_to_Teach_Us_About_Learning_and_Literacy)

---

*Companion to `CLAUDE.md`. When in doubt about a feel/information change, this doc is
the tie-breaker; when in doubt about build state, `CLAUDE.md` is.*

---

## 5.4 What a HOLE is for (decided 2026-09-04, PARALLAX wave P16 "GROUND TRUTH")

Same contract as §5, §5.1, §5.2 and §5.3: on the record, with the alternative named and the cost of
the one we chose stated.

**The question.** C4 gave three biomes a rule and declared the other five paint. Making a fourth and
fifth mechanical is easy; making them mean something *different* is the design problem. C4's three
already cover the three obvious axes — cover (VERDANT), movement cost (TUNDRA), sight (MAGMA). A
fourth "costs more to walk on" would have been a reskin of ice, and a fourth "blocks sight" a reskin
of a vent.

**What we chose, and why it is not a fourth version of the same thing.** A **RIFT** is the first
ground that changes what the board *is* rather than what a tile *costs*.

> Every other blocker in this game hides something. High cover stops sight **and** shelters. Smoke
> and a thermal vent stop sight. A barrel stops movement and explodes. **A rift stops movement and
> hides nothing at all** — fire crosses it as if it were open floor, and standing beside one
> shelters you from exactly nothing.

That is the property worth having, and it is worth stating as the design rule: **the rift adds a
constraint without adding an unknown.** It makes the room harder to *cross* and no harder to *read*.
Compare it with the alternative that was on the table — a wider, more common MAGMA-style opaque
band — which would have made the room harder to cross **and** harder to read, and every extra tile
of it would have been a tile where information was withheld. §5 (fog of war, deferred) is the
standing commitment that this game does not withhold information from the player it has already
earned; a big sight-blocking feature spends against that budget and a hole does not.

The second consequence is about **the fight, not the walk.** A chasm that cannot be crossed but can
be shot over creates the one geometry this board did not have: two sides that can *engage* without
being able to *close*. Cover produces standoffs you can flank; a rift produces standoffs you have to
walk around, in the open, watched. That is a positioning problem at constant threat, which is
exactly the kind of lever W4 identified as the only one that could plausibly move decision density
(a threat lever cannot — `CountMeaningfulChoices`' two halves respond to threat with opposite signs).
**Nobody has measured whether it did**, and that is declared open in ROADMAP, not claimed here.

**SOFT SAND is deliberately the small one.** ARID is the inverse of ice on the same axis, one line
in `Grid.CostMap`, and it exists to make the *pair* legible: with both shipped, a player learns that
the ground under them can make a step cheaper OR dearer, and the two biomes teach each other. It
buys almost nothing on its own and is not defended as if it did.

**The cost we accepted, stated plainly.** An impassable tile is the first thing this layer has
shipped that can make a mission **unwinnable** rather than merely harder. That is not a polish
concern, it is a correctness one, and the answer is not care — it is a guard that runs on every
board (`Terrain.StampRift` re-floods through `Grid.CostMap` and reverts any tile that removes more
than itself) plus a test that measures the property on 576 real boards across all eight objectives
(`SIGHTLINE_RIFTTEST`). With the guard switched off, that sweep strands up to 69 tiles on 32 boards.
**The design rule this establishes for any future ground that removes a tile: it must ship with a
stamper that validates, not with a stamper that is careful.**

**What it cost in balance: nothing we can measure, and we say so.** 960 CRN-paired campaigns put the
whole layer at −2.5 / −1.2 / +1.2 win-rate points at h0/h4/h8 (pooled 95% CI [−4.7, +3.0]) — while
18.3% of paired worlds played out differently. So it is a real change to the game with a bounded
effect on difficulty, which is the outcome a variety feature *should* have. Critically, **it does
not land on mission 1** (`byNodeKind` Start +0.0 / +0.6 / +0.0), where C4's layer did land (−4.37)
and where §3.D forbids front-loaded anxiety. The reason is structural and worth remembering when the
next ground is designed: **neither of these grounds can kill you or hide a shooter.** A four-rookie
opener has almost no slack in lethality and a lot of slack in routing, so a routing rule is the kind
of rule it can absorb.

---

## 5.5 What a NODE LABEL promises (decided 2026-09-04, PARALLAX wave P19 "THE ROSTER CONTESTS")

Same contract as §5, §5.2, §5.3 and §5.4: on the record, alternatives named, cost stated.

**The finding.** The campaign map ships a `NodeKind.Elite` whose whole advertised identity is *the
heavier fight, the biggest payout* — it carries +2 bodies, +1 stat, a BONUS PERK and the map's top
intel rate, the fork legend names it, and `Hud`'s map screen paints it. And the one piece of
mid-game content that actually makes a fight *heavier in kind* rather than in count — the named
elite, whose three faction variants each force a different verb (burst the rusher, flank the wall,
relocate under the shells) — appeared on **missions 3 and 5, blind to the node**. Routing into an
ELITE bought no named opponent. Avoiding every ELITE met one anyway, on a schedule.

**Why this is a §3 violation and not a tuning nit.** It is C3's lesson exactly: *a label the game
does not honour is worse than no label*, because it does not merely fail to inform, it actively
teaches the player that the fork's words do not mean anything. §3.A requires a decision's options to
be **asymmetric** and the player to be able to make it **informed**. An ELITE node whose only real
difference is +2 bodies is a quantitative option dressed in qualitative language; the player who
reads "the heavier fight" and gets two more GRUNTS has been told a small lie by the UI, and after
two or three of those they stop reading the fork at all — which costs the run-to-run loop (§2) far
more than any force delta.

**The decision.** The named elite belongs to the ELITE node. The design statement, which is now a
sentence rather than a schedule: **the named elite fights you where you go looking for it — on the
ELITE node — and once more, unavoidably, on the way to the boss.**

**The alternatives considered:**

- **(a) ELITE node ONLY, no floor.** Rejected on a measurement, not on taste. `Run.GenerateMap`
  stamps `max(1, mids/5)` ELITE nodes among 8-12 mid nodes and a route takes one node per column,
  so **8.1% of all 1,098 enumerated routes** would meet no named elite at all, and the mean would
  fall 1.63 → 1.33 per route. That is a content regression dressed as an information fix: it makes
  the label honest by making the content rarer, and §5's whole point is that the fix must not cost
  the thing it is protecting.
- **(b) ELITE node PLUS the old `n == 3 || n == 5`.** Rejected: it fixes only half the complaint.
  The mission-number rule is precisely the part that has nothing to do with the map, and leaving it
  means a player who avoids every ELITE still meets the content on a schedule — the fork still does
  not mean anything, it just also means something now.
- **(c) ELITE node PLUS a `mission == 5` floor.** Rejected because it is subtly wrong in the same
  way the original was: an Event node can occupy a route's column-4 slot, so that route plays **no
  mission 5 at all**. A mission-number floor leaks — and, counted for the first time, **the
  pre-P19 rule leaked too, on 2.7% of routes**, which nobody had ever noticed.
- **(d) SHIPPED — ELITE node plus a ROUTE-WALKED floor.** `Game.IsFinalApproach` asks the actual
  question: *does every path out of this node reach the BOSS without passing another fight?*
  (Event nodes are walked through, because they are not fights; since `Run.MapRule` 6 they are.) **0 of 1,098 routes** meet no named
  elite, at 1.47 per route.

**The honest costs, stated:**

1. **The content is rarer than it was** — 1.47 named elites per route against 1.63. That is the
   price of tying it to a choice: a player who never takes the risk meets it once instead of twice.
   It is the correct direction (the fork is *for* differentiating routes) but it is a real loss and
   should not be re-derived as a gain later.
2. **A mission-2 ELITE node is now a genuinely hard mission-2.** The earliest ELITE node sits in
   column 1, so a four-rookie squad can route into a named elite on its second fight. That is
   *chosen* anxiety, which §3.D permits and §3.A wants — but it is only defensible because
   **mission 1 cannot be an ELITE node** (column 0 is always Start), and P19 asserts that rather
   than assuming it: `SIGHTLINE_ROSTERTEST` leg p19-3 pins the whole m1 force byte-identical across
   the dial, and the round measured the `byNodeKind` Start cell at **91.9% / 91.9% / 91.9%** across
   the three arms.
3. **The difficulty moved onto the node the player chooses.** `byNodeKind` Elite at heat 8 fell
   38.7% → 30.1% while plain COMBAT rose 69.5% → 71.7% at heat 0. The campaign row barely moved
   because the wave **redistributed** difficulty rather than adding it — which is the outcome an
   information fix should have, and is stated here so nobody reads the flat campaign row as
   "nothing happened".

**Falsifiable:** `SIGHTLINE_ELITEBOSS=0` restores `n == 3 || n == 5` exactly, and
`SIGHTLINE_ROSTERTEST` goes red without it — with `eliteNodeNoNamedElite(4/25)` and
`plainNodeFieldsNamedElite(20/61)`, the original defect, named. Round:
`docs/measurements/p19/`; detail `docs/DEVLOG.md` §P19.

---

## 5.6 What a RUNG promises (decided 2026-09-04, PARALLAX wave P23 "THE APEX BITES")

> The rungs themselves changed in December 2026: §5.8. What this section decides about them still holds; its
> numbers belong to the old table (`SIGHTLINE_LADDER=0`).

Same contract as §5, §5.2, §5.3, §5.4 and §5.5: on the record, alternatives named, cost stated.

**The finding.** The heat selector renders a ladder of ten rungs and, beside each, the sentence it
promises: NO QUARTER says *"+1 enemy; +1 stat"*. `Heat.Mods` publishes exactly that, and two
self-tests pin it. **And on mission 6 — the mission that decides whether a campaign is a win —
neither of those two things happened.** A board-seating clamp ate the body and a stat strip
discarded the point, so the finale fielded the same nine hostiles at the same statline from heat 4
to heat 8. L7 photographed it: at heat 7 and heat 8 the only thing that differed on screen was the
red HEAT chip.

**Why this is a §3 violation and not a tuning nit — it is §5.5's lesson in the other register.**
P19 established that *a label the game does not honour is worse than no label*, on a fork the player
reads once per node. The heat rung is the same statement made about a whole campaign, chosen once at
the start and re-read on every deploy card: the promise is not "this run will be harder on average",
it is "the force you fight carries one more body and one more point". A player who dials the apex
and then wins the boss fight against the same nine bodies they beat at heat 4 has not been given a
harder game at the moment the game is decided; they have been given a red chip. §3.A wants the
player's choices **asymmetric and informed** — and the run-level choice was neither, on the one
mission where it mattered most.

**The decision, in one sentence: the ceiling bounds what the board can SEAT, not what the ladder may
ASK for; and the finale drops the deployment CARD's stat, not heat's.**

**Two levers, and the split is a design statement, not an implementation detail.** These are separate
promises with separate reasons, so they get separate switches:

- **`Mission.ClampLast`.** `ForceCeiling` = 12 is a LAYOUT number — it exists because bodies have to
  fit on an 18x11 board. Layout numbers may bound layout. Applying one to a *request* and then
  subtracting from the result made a geometry constant into a difficulty constant, and it did so
  invisibly.
- **`Mission.FinaleHeatStat`.** The finale's stat strip was written for a real reason and half of it
  survives: **the WARLORD is the elite, so an ELITE-shaped deployment card on top would double-count
  it.** That argument is about the CARD. It says nothing about the rung the player dialled, and the
  two had been merged in a single line and a single comment.

**The alternatives considered:**

- **(a) Raise `ForceCeiling`.** Rejected, and it was measured before it was rejected — the brief's
  own condition. The board seats **16** bodies, all distinct and reachable, on every mission x rung
  with the ceiling at 16 and the base headcount at 8, so 12 is not a layout constraint. But raising
  it treats the symptom: the finale's force is 6-11 bodies and never comes near 12, so a higher
  ceiling would still be the wrong quantity, merely a less binding wrong quantity — and it would
  land difficulty on missions 3-5 as well, confounding the fix with a second change.
  `SIGHTLINE_FORCECEILING` ships as a priced, unspent dial for the separate mid-run question.
- **(b) Add heat's delta AFTER the finale trim** (L7's own first suggestion). Rejected as the same
  fix stated worse: it special-cases the finale, leaves the ordering wrong everywhere else, and
  hides that the general statement — *clamp what you seat* — is what makes the guard's invariant
  non-circular.
- **(c) Give the apex a bespoke finale body.** Rejected on §3.A grounds: a rung that carries a
  hidden extra beyond what its row says is the same class of un-informed choice as a rung whose
  row does not arrive.
- **(d) Shrink the carrot instead** (`Heat.IntelBonus` accelerates as `3n + n²/2`). Not rejected —
  **deferred, and named.** It is a real counterweight and it remains unpriced (`Heat.IntelPerLevel`
  is a `const` with no flag). But it repairs the reward side of a promise whose *stick* side was
  simply not being delivered; fix the delivery first, then ask about the price.
- **(e) SHIPPED — (i) the ceiling last, (ii) the finale keeps heat's stat and still drops the
  card's.** The finale now fields 6/7/7/8/9/10/10/10/11 at heats 0-8 with `bump` 4/5/5/6/6/6/6/7/8/9.

**The honest costs, stated:**

1. **The ladder's top half went further under its band, and P23 did not tune it back.** On 32 CRN
   slot sets: h6 **10.9 -> 9.4** against a band floor of 12 (it was already under), and h8
   **7.7 -> 5.0**, which is *exactly* the >= 5 hard floor with no margin left. That is a real
   difficulty cost and it is published rather than absorbed, because a round that changes a
   mechanism may not also tune toward the band inside itself — the correction is a separate lever
   against a fresh baseline (`docs/ROADMAP.md`). What the change bought for it is the thing the band
   cannot express: **at the apex the finale is now a harder fight than at heat 6, which it was not.**
2. **The effects are at the edge of measurability and are quoted as directions.** Pooled over the
   three rungs where the levers act (n=1,920 per arm) they read −1.30 / −1.25 / −1.88 with McNemar
   z of −2.14 / −2.25 / −2.74 — significant, and the same size as the smallest effect the round was
   designed to detect. **The design case does not rest on the size.** It rests on the promise
   arriving, which is measured directly on the artifact and is not a statistical claim at all.
3. **RECRUIT got easier, on purpose.** The lever is symmetric: the relief rung's declared −1 stat now
   reaches the finale too (70.6 -> 73.4, finale conditional 88.3 -> 91.8 on 256 paired worlds). A
   rung that bites at one end and does not relieve at the other would be a worse promise, not a
   safer one — and §3.D's on-ramp exists precisely so the bottom of the ladder is survivable.
4. **It does not touch the opener, and that is asserted rather than assumed.** §3.D forbids
   front-loaded anxiety; missions 1 and 2 are identical in all four arms at every rung, cell and
   denominator, on 640 campaigns a rung, and `SIGHTLINE_FORCETEST` leg (C) is a standing assertion
   that they stay that way.

**Falsifiable:** `SIGHTLINE_CLAMPLAST=0` and `SIGHTLINE_FINALESTAT=0` restore each half exactly and
independently, and `SIGHTLINE_FORCETEST` goes red without them — with `bodyEaten m6 rung8` and
`statEaten m6 rung8`, the original defect, named. Round: `docs/measurements/p23/`; detail
`docs/DEVLOG.md` §P23.

## 5.7 What the BAND is a spec ON (decided 2026-09-04, PARALLAX wave P24 "THE TOP OF THE LADDER")

Same contract as §5, §5.2, §5.3, §5.4, §5.5 and §5.6: on the record, alternatives named, cost stated.

**The finding.** P23 published its cost honestly and left h6 2.6 points under its band floor and h8
exactly on its >= 5 hard floor. Read as two rungs that had crossed lines, that looks like a shape
problem at the top of the ladder. **Read against the band's CENTRES it is not two rungs at all:**
RECRUIT −1.6, h0 −10.6, h2 −5.3, h4 −6.4, h6 −10.6, h8 −5.0. Every heat rung is below its centre, by
a mean of −7.6, and the only rung within 2 points of its own is the one rung that is not a heat rung.

**The decision, in one sentence: the FUL-13 band is a specification on the game's LEVEL, so a rung
that misses it is corrected with a base-difficulty lever, and only a rung that misses it while its
NEIGHBOURS do not is a shape question for `Heat.Mods`.**

**Why this is a §3.D decision and not a spreadsheet exercise.** §3.D asks for a stair-step curve with
challenge tracked just above skill. The ladder is the game's macro difficulty control, and the band
is the only written statement of what each of its rungs is *for*. If the whole ladder sits below its
band, every rung is delivering a different experience than the one its row promises — and repairing
that by moving points BETWEEN rungs would keep the sum wrong while making one rung's promise a
little more wrong in exchange for another's being a little less. That is the same class of error
§5.6 named at the apex: an honest row, delivered as something else.

**Two structural facts settle which register a given miss belongs to, and both were verified on the
tree rather than inherited:**

- **`Heat.Active(0)` is empty.** Heat 0 applies no rungs, and every accessor iterates that sequence.
  **No arrangement of `Heat.Mods` can move h0 by any amount** — so an h0 miss is a base-difficulty
  question by construction, not by argument.
- **An apex-neutral redistribution CAN move a single mid rung.** C1's `bit 4` moves rung 6's stat up
  to rung 7, which leaves h7 and h8 identical and lifts h6 alone (C1 measured +4.7 ±2.7). **So the
  widely repeated "the heat table cannot fix h6" is false**, and the true statement is the narrower
  one above. What makes a redistribution the wrong tool here is not that it is impossible — it is
  that it pays for a band verdict with a STEP, and L7 measured the step in question (rung 6, +11.2)
  as one of only three resolved steps on the whole ladder.

**The alternatives considered:**

- **(a) Redistribute inside `Heat.Mods` (`SIGHTLINE_MIDTOOTH=7`).** Rejected, not refuted: it cannot
  reach h0, it spends rung 6's step, and it leaves the level shortfall untouched. It remains
  available and is named in `docs/ROADMAP.md`.
- **(b) Fewer bodies (`Mission.EnemyBaseCount`).** Rejected. Hostile COUNT is what W4 deliberately
  bought (contact breadth) and is the raw material of the decision-density instrument; L7's own arm
  shows it is coarse (two bodies are worth +13.3 at h6); and lowering it pulls the finale's request
  back under `ForceCeiling`, partly de-scoping §5.6's fix. **A correction wave may not quietly shrink
  the wave it is correcting.**
- **(c) Cheaper or weaker hostiles (`HostileToughness`, `HostileDamageTrim`).** Rejected. They are
  X1's deliberately-set pair encoding the two-hit trade. Re-opening a decision is not the same thing
  as correcting a drift, and `CLAUDE.md` requires a measured round per side to move either.
- **(d) Declare the band wrong at h6.** Weighed and rejected on the shape of the miss: if the band
  were wrong at h6, h6 would be the outlier, and it is not — five rungs miss in the same direction by
  similar amounts. The band-free reading of the same fact is that `RECRUIT -> h0` measures **29.0**
  against a designed step of **20**, off one relief rung. A round may not move the game and the
  measuring stick together; the band is left exactly as FUL-13 set it.
- **(e) SHIPPED — a flat give-back on ACCURACY (`Mission.HostileAimTrim` 0 -> 5).** The give-back
  comes out of the same quantity fourteen waves each raised without deciding to: **how much of the
  force's fire lands.** It touches neither hostile count, nor hostile HP, nor player damage, so it
  can move the level without moving anything a previous wave deliberately bought. The dose is X2's:
  it built the dial, measured 5 and 10, and rejected 10 on TEXTURE.

**The honest costs, stated:**

1. **It did not reach the apex, and the apex is where §5.6's cost landed.** h8 measured −0.6 / +0.3 /
   −0.2 on three independent readings with the round's tightest MDE (2.87). **Whatever carries the
   apex's difficulty, it is not how often hostiles hit** — which is a finding for the next wave, and
   an admission that this one solved five sixths of the problem it was given.
2. **h6 sits ON its floor rather than under it.** 9.4 -> 11.9 on 32 slot sets, 0.1 under a floor of
   12 and 0.11 cluster-SE from it. C1's own precedent forbids calling that in band.
3. **Not one per-rung contrast resolved**, at n=320 or n=640; the lever is resolved only pooled
   (+3.49, z +3.40 over six rungs; +2.15, z +2.62 over four at double n). And h0's headline **+7.5
   did not replicate** — 0.0 on the next sixteen slot sets.
4. **It reaches mission 1, and §5.6's arm could say it did not.** A level lever has no finale scope.
   It moves the opener's 93.3-93.9% conditional up by +0.3 to +1.3 points, identically at every rung.
   §3.D forbids front-loaded ANXIETY, so the direction is the safe one, and the clause's actual
   content — the opener is the SAME FORCE at every rung — is unchanged and still asserted by
   `SIGHTLINE_FORCETEST` leg (C).
5. **Texture was checked, not assumed.** Eliminate 4.78 -> 4.83 turns; the three
   `*ChoicesPerArmedSoldierTurn` fields move by 0.002-0.008. The dial's claim that it cannot move the
   decision-density instrument is observed on 15,888 missions.

**Falsifiable:** `SIGHTLINE_AIMTRIM=0` restores the pre-P24 force exactly — proven, not asserted, by
a 96/96-chunk 1,920/1,920-leg reproduction of P23's own archive — and `SIGHTLINE_FORCETEST` leg (H)
goes red when any part of the trim fails to reach the board. Round: `docs/measurements/p24/`; detail
`docs/DEVLOG.md` §P24.

## 5.8 The ladder, the lost mission and the meta (decided 2026-12-24)

Numbers, method and what missed its target: `docs/measurements/ladder-2026-12/README.md`.

**A rung has one job: to be a little harder than the one below, for the same player.** The old ladder had a rung that
cost nothing (4), two cliffs (3 and 6), and a top nobody won, because eight rungs together put four bodies, four stat
points, a damage point and "no recruits" on missions 2 to 4. Priced one at a time, a body or a damage point costs a
planning player 12 to 16 wins in 100, a stat point 6, "no recruits" 33. A higher AI tier, a longer enemy sight, no
ambush, longer wounds and more grenades cost nothing measurable. So the rungs that only had a rule now carry a price
beside it, and the pressure sits later in the run (HP from mission 7), where the squad has the tools to answer.

- **The card is written from the numbers** (`Heat.Words`), so a rung cannot say one thing and do another. SHORT FUSE
  promised that enemies spot you sooner and shortened their sight. Two things heat did from rung 4 without a card saying so are gone
  or named.
- **Bodies are the last resort**: three over eight rungs, not four.
- **STEAL is chased by single pursuers at every heat**. With pairs it was the one objective that decided runs.

- **RECRUIT eases missions 1 to 6 only.** It is there to learn the game in; to the end of the run it won three first runs in five.

**A mission can be lost without the run.** The captive dies, everyone leaves without the captive or the drive, or the
ground of a DEFEND falls, and somebody still stands: the squad pulls out, the bleeding are left behind, and there is no
intel, no experience, no doctrine. A wipe is still a wipe, with one emergency squad, and the last mission has to be won.
Why: such a loss was one bad turn at the end of an otherwise good run, and the run ended with a full squad alive.
**Once a run.** Without a limit a strong squad could stand aside in every DEFEND and walk into the finale; the bots never
try that. In honest runs a second lost mission was survived in at most 0.6% of campaigns, so the limit costs nothing.
Rejected: paying half (then losing on purpose is a plan), and spending the emergency squad (it replaced living veterans with recruits).

**The finale's ward comes back twice**, at two thirds and one third of the boss's health. It used to end by itself on the
player's next turn; since the lift (below) it lasts until a relay is cut.

**The finale runs against a lift.** Numbers: `docs/measurements/finale-2026-12/README.md`.
When the ward falls the boss calls its lift: five rounds (eight on RECRUIT), and then it is gone. Each time the ward comes back a relay the
squad has cut burns again, the first one first, and the ward holds until somebody cuts it. The round it lights is a warning: it cannot be cut and
costs one round as always. After that every round that ends with it burning costs two. So the squad knows from the start which relay is
next and at how many HP, and the question is who stays there and when to push the boss over the mark. A bot that sends nobody ahead wins
about one finale in five; the same bot with one soldier posted wins about nine in ten.
- **Why a clock and not a stronger boss.** Stage 2 lasts three to four rounds. In that time nothing wipes six veterans: 3x3 strikes, double turns
  for the boss and guards seated inside the ward were each built and measured, and the planner still won 92 to 100%. All three are gone.
  A finale that only threatens the squad has to threaten it for longer, and longer was the thing not wanted. So it threatens the goal.
- **Why not a hostile who walks to the relay.** It is one more body to kill on the way, which is what the squad does anyway, and whether it
  gets there depends on the map. The burning relay cannot be prevented, only answered.
- **It cannot stall.** The count never stops or rises, so stage 2 is at most five rounds (eight on RECRUIT, two more on a roof).
- **An escape is a lost mission, not a wipe.** If the run's one second try is unspent, the finale starts again with everybody who stands and everybody who sat out,
  patched up by the usual debrief: wounds stay, HP come back by half, no pay, no experience. The bleeding are left behind, recruits take empty seats. Sending recruits
  instead, as after a wipe, deleted a living squad of veterans; the greedy bot won 3 such tries of 132, with its own squad kept 49. The next escape ends the run, and the briefing says so.
  The price: a planner who escapes once at heat 0 wins the second try nine times in ten, so the lift costs it a try more often than the run.
- **From three rounds left** the boss's tile is marked at the start of each round if nobody sees it. Losing to a boss you could not find is not a decision.

**STEAL is chased by one hostile in the whole mission, not four.** The cause of its gap was the pursuit, not the garrison's alarm: on the same squads at heat 8 no alarm
changed nothing and no pursuit closed most of it.

**A contract has a price and a gain of about the same size.** IRON VETERANS never grew past its four founders while every other squad grew to six; that,
and not the missing replacements, was its price. It takes three recruits now and then nobody. SPEARHEAD gives its extra action to three soldiers, not all.

**A heat card says what heat does in the mode you are in.** SKIRMISH, DAILY and LAST STAND have no barracks, no captive chase and no mission 7.

**Meta gives options, not strength.** Three WAR ROOM unlocks were plain gifts to every later run. They are now contracts
at the draft with a price each, one a run, against STANDARD and the old contracts. Who owned one owns the contract.

## 5.9 A mission never stands still (decided 2026-12-24)

Numbers and the cases: `docs/measurements/leftovers-2026-12/README.md`. Code: `src/Game.Unstick.cs`.

**Ground that is fought over is looked over.** On a DEFEND a soldier hidden from every hostile could contest the ground for ever: hostiles
that stood on it waited, because nobody told them a soldier was there. The game's own rule says it, the count stands still. Now a hostile on
the ground searches the nearest part of it, or next to it, that no hostile sees. A player could have stalled there for nothing
(`SIGHTLINE_HOLDSEARCH=0` restores it).

**The asset is never the cork.** It follows the front of the squad and stops behind it, which in a dead end is the only way out. When a soldier
has no way past it, it makes room. This could lock a player in for good: the soldier cannot swap places with it, and it only moved when the soldier did.
It also stood still for ever when the front soldier had no free tile beside them; now it walks to the zone itself. It also slipped into the evac zone only while no hostile anywhere on the board was on overwatch;
now only a watch that covers the way there stops it (`SIGHTLINE_LEASHROOM=0`).

**Not changed, because it is a question of pace and not a dead end:** with every hostile dead and no clock (EVAC, RESCUE, STEAL), a squad with a
corpsman can wait and patch itself, 4 HP every third round, and take the HP to the next mission.

**Why RECLAIMER has no cap.** Each kill costs a round and nothing gives rounds back during a hostile turn, so the chain ends with the clip.
The added shots of VOLLEY arm nothing again. SYNERGYTEST plays it: five rounds, five kills, never six.
