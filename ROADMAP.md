# Roadmap

## Milestone 1: playable core (done)
Field, goals, shooting, passing, checks, basic goalie/bot/face-off prototypes, shot clock, menu, practice mode, 3v3-6v6. Playable core does not mean all prototypes are approved.

## Milestone 2: depth (in progress)
- Team defense with slides and rotation (built, needs play-testing)
- Screens and pick-and-rolls (prototype built; reopened for rework and play-testing)
- Competitive face-offs (clamp, scrum and rake contest built, with the Faceoff V1 animations; needs play-testing; wing play planned)
- Goalie AI and guard technique (prototype built; reopened for rework and play-testing)
- Confirm open bugs: repeated goal after face-off, out-of-bounds whistle, input error fix

## Next up (agreed 2026-12-17)
1. Integrate the offense AI and plays (play-test branch `claude/offense-plays`, then merge).
2. Bot-vs-bot simulation mode with stats, to tune the AI. (built on the offense branch, untested)
3. Dodges and fakes, then face-offs, clears and rides, penalties and man-up, play behind the net.

## Milestone 3: offense skills
- Right-stick dodges and fakes (face, split, roll, toe drag built, needs play-testing; bull and swim planned)
- Shot types and stick protection (sidearm, jump, between the legs, L2 protect built, needs play-testing)
- "To and through" passing and receiver highlight
- More bot offense sets: V-cut, backdoor and clear-out cuts are built (branch `claude/offense-plays`, needs play-testing); isolation and named sets still to do
- D-pad play calling for the human on offense, scaling from 3v3 to 6v6 (design in `GAME_DESIGN.md`)
- Offensive AI rework: spacing, off-ball movement, decisions and coordinated possessions

## Milestone 4: game flow and realism
- Face-off battle, clears and rides, penalties and man-up (check PLL rulebook numbers), play behind the net
- Positions and roles (attack, midfield, defense, LSM, goalie)
- Zone and man-down defenses

## Milestone 4b: goalie and defense polish
- Defensive controls and motion V1 (owner-approved control design; in the game and tested in Unity, playtest pending): L1 alone raises the stick, L1 + fresh right-stick flick chooses a poke, lift or directional slap, R1 bumps, and right stick alone continues to turn the camera. L2 works together with L1 and checks. Uses the 15 authored clips and handoff in [ART_DIRECTION.md](ART_DIRECTION.md#approved-defensive-controls-and-integration-handoff-2026-12-24). The offensive controls and both camera modes are unchanged. Arcing passes and their interception behavior remain future work.
- Leg/body blocks, five-hole gap, short steps, hip turns, leaving the crease
- Goalie Athletic Motion V2: nine authored body save variants installed; Unity playtest pending. Claude: implement swept moving-head/ball contact, real catch versus rebound/miss, grounded pickup contact and recovery-to-clear. See [goalie handoff](Assets/Art/GoalieSource~/README.md). Proximity-based catch and visible ball pull remain until gameplay integration.
- Penalty box / man-up, more fouls
- Fast-break outlet after saves

## Milestone 5: look and camera
- Selectable camera angles (broadcast and behind player done; tune distance/height, more angles later)
- Art pass: players, equipment, field (see `ART_DIRECTION.md`)
- Animation polish

## Milestone 5b: presentation
- ~~Goal and penalty replays in slow motion~~ (built 2026-12-25, needs play-testing), announcer and crowd reactions, box score, celebrations, sideline and top-down cameras

## Milestone 6: modes
- ~~Solo mode: one locked player, closer camera~~ (built 2026-12-25, needs play-testing)
- Online multiplayer: first playtest version built 2026-12-25 (`ONLINE.md`), needs play-testing with friends. After that: a guest's own player answering at once (prediction)
- Practice dummies, more game modes, settings screen
- Bot-vs-bot simulation mode with stats (tool, planned next)

Detailed backlog and tuning numbers: `Lacrosse_Ideas.md`.
