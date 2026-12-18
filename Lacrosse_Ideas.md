# Lacrosse game: ideas and to-do list

Style goal: quick to learn, hard to master (like Just Volleyball), but with the real skills a lacrosse player has. Follow PLL rules as closely as possible while staying arcadey.
Add to this list whenever you think of something. Mark things done by moving them to "Done".

## Next up (agreed 2026-12-17)
1. [ ] **Integrate the offense AI and plays** (branch `claude/offense-plays`): play-test in the clone, fix what the Console or play shows, then merge into `main`.
2. [x] **Bot-vs-bot simulation mode:** both teams are bots, full games run (optionally sped up) and print stats, so the AI can be tuned without a human playing. See "Modes and tools". Built on the branch: menu BOT vs BOT SIM, 10 games, stats table (shot quality by distance and a debug overlay still to do).
3. [ ] **Dodges and fakes** (suggested first of the gameplay features; to confirm with the player).
4. [ ] Then, in suggested order: face-off battle, clears and rides, penalties and man-up, play behind the net.

## Ideas not built yet

### Offense
- [ ] **Right-stick dodges and fakes:** split, face, roll, bull, swim dodges, an L1 modifier, combos, fake taps, and bots that react to them.
- [ ] **"To and through" passing:** pass quality depends on how the passer and receiver are moving, planted passes are telegraphed, the left stick picks the receiver, bots cut toward the carrier, and the receiver is highlighted.
- [ ] **D-pad play calling (offense):** call a simple play with the D-pad and the bots run it. Plays are defined by roles in priority order so they scale from 3v3 to 6v6. Draft: Up = isolation/clear-out, Right = two-man game (screen and roll), Left = motion/backdoor, Down = reset. Reference sets: 2-2-2 from X with scissor cuts, 4-2 umbrella, 3 high pairs, motion triggers (dodge-and-read), man-up 4-man wheel. Formations: 6v6 2-2-2, 5v5 1-4-1 or 2-2-1, 4v4 2-2, 3v3 triangle.
- [ ] **More bot offense sets:** isolation and the named sets above (V-cut, backdoor and clear-out cuts and spread spacing are built but untested).
- [ ] **Quick-stick shots:** catch and shoot in one motion without stopping.
- [ ] **Shot variety:** more shot types beyond overhand, quick stick and bounce (for example sidearm and underhand), each with its own wind-up and accuracy.

### Game flow and realism (suggested 2026-12-17)
- [ ] **Face-off battle:** a short timing / button-tap mini-game, with wing players running for the ground ball. Today the ball is just dropped.
- [~] **Clears and rides:** (first version built on the integration branch, untested; tune with the sim)  after a save the goalie outlets, the team pushes up the field, and the other team rides them. Pairs with fast breaks and the goalie outlet below.
- [ ] **Penalties and man-up:** a foul sends a player off for a short time and the other team plays a man up. Includes the 4-man wheel set. Check penalty times, shot clock and other rule numbers against the real PLL rulebook before copying them (our 30 s shot clock is an arcade shortcut).
- [ ] **Play behind the net (X):** the carrier can go behind the goal, run an X attack or wrap around. Needs the net and posts to block passes and shots.
- [ ] **Positions and roles:** attackmen, midfielders, defenders, a long-stick midfielder and a goalie, each with simple strengths (speed, shooting, checking), so a team built with roles plays differently.
- [ ] **Other rules to consider:** goalie crease count, ten-second clear count, offside (players per half), play-on after a foul, timeouts.

### Defense
- [ ] **Defense variety:** zone and man-down defenses (box-and-one, house zones), plus better slide-and-recover timing.
- [ ] **Penalty box / man-up:** a hard hit to the head or repeated fouls send a player off for 30 s, and the other team plays a man up. (Right now a foul from behind only freezes the checker for 1.5 s.)
- [ ] **More fouls with whistles:** pushes, slashes, illegal screens.
- [ ] **Better slide timing:** read the dodger's speed and angle, and recover to the open man faster.

### Goalie
- [ ] **Leg and body blocks:** save with the pads and body, including the five-hole gap between the legs.
- [ ] **Short steps and hip turns:** the goalie shuffles and turns the hips to face the ball instead of sliding.
- [ ] **Leaving the crease to clear:** step out to scoop a loose ball or start a clear.
- [ ] **Fast-break outlet after saves:** the goalie gets a short window to throw a quick outlet pass, and the defense pushes up the field in a clear.

### Visuals and feel
- [ ] **More camera angles:** sideline and top-down views if wanted, plus a low close-up debug camera. (Broadcast and behind-player are done; tune the behind-player distance and height after play-testing.)
- [ ] **Stick tilt on the model:** hold the stick on a diagonal like in the reference photos, so the hands and stick look more natural. Elbows and hands are too small to judge from the current high, far camera.
- [ ] **Graphics pass with another agent:** art goes in `Assets/Art/` and shaders in `Assets/Shaders/`; code stays in `Assets/Scripts/`.
- [ ] **Move and shot animation polish:** keep improving the throw whip, pass motion and follow-through.

### Presentation (suggested 2026-12-17)
- [ ] Goal replays, announcer and crowd reactions to chances, a box score after the game, goal celebrations.
- [ ] More camera angles (sideline, top-down), and framing the offense better in the behind-player view.

### Art briefs for ChatGPT (graphics)
- [ ] Goalie model and pads, stick and ball, net and goal frame, stadium, and the two team uniforms. Ask for a short written brief per item when ready; approved designs are recorded in `ART_DIRECTION.md`.

### Modes and tools
- [ ] **Bot-vs-bot simulation mode** (top tool): both teams are bots; plays full games without a human, can run faster than real time, and logs stats to the Console and a file: goals per game, shots, shot quality (distance, open or covered), saves, turnovers, how often each play (V-cut, backdoor, clear-out) ran and led to a shot, possession lengths, shot-clock violations. Optional debug overlay for spots, lanes and defense roles. Used to tune the offense and defense between play sessions.
- [ ] **Practice mode dummies:** a dummy defender and teammate in the practice field, so passes and dodges can be practiced too.
- [ ] **"Where to change what" guide** for tuning, kept in the README.
- [ ] **AGENTS.md** telling other AI agents who owns which folder and where the design rules are.

### Open bugs to confirm
- [ ] Repeated goal right after a face-off: the cause was never found. A guard now ignores goals in the first 4 s after kickoff when nobody threw the ball, and every goal logs a Debug line. Watch for it.
- [ ] Out-of-bounds whistle spam: the fix (the awarded player is placed on the field, 1.5 s cooldown) is not yet confirmed by the player.
- [ ] Input event-buffer error fix (`maxEventBytesPerUpdate = 0`): not yet confirmed.
- [ ] How the throw animation, goalie guard pose and screens look in real play.

## Tuning numbers (where to change feel)

| Feel | Where | Current |
|---|---|---|
| Shot clock length | `LacrosseMatch.ShotClockSecs` | 30 s |
| Points to win | `LacrosseMatch.WinScore` | 7 |
| Two-point arch radius | `LacrosseMatch.ArchR` | 9.5 m |
| Team size | `LacrosseMatch.TeamSize` (PlayerPrefs `LacrosseTeamSize`) | 3 to 6 per side |
| Field half width | `LacrosseMatch.HalfWid` | 19 + (n-3) x 2.5 m |
| Field half length | `LacrosseMatch.HalfLen` | 32 + (n-3) x 2 m |
| Goal plane | `LacrosseMatch.GoalZ` | HalfLen - 7 |
| Goal size (square) | `Goal` GoalHalfW / GoalHeight | 2.4 m x 2.4 m, depth 2.3 m |
| Bot skill | `LacrosseMatch.botSkill` | 0.6 |
| Shot aim window after release | `Athlete` shooting state | about 0.14 s quick, 0.2 to 0.4 s charged |
| Shot error radius, power and range | `Athlete.ShotErrorMeters`, `FireShot` | too far = falls short |
| Throw release delay | `Athlete.Throw` | pass 0.11 s, quick or bot shots 0.07 s, charged 0 |
| Bounce shot | `Ball` BounceUp / BounceFwd | 0.72 / 0.88 |
| Defense mode choice | `TeamDefense.Mode` | by carrier distance to goal plus a per-possession aggression |
| Rotation stickiness | `TeamDefense` re-pairing | 1.2 m |
| Screen length for bots | `Athlete.AiScreenWork` | screen 3.2 s, then roll to the cage 1.8 s |
| Goalie reaction | `Athlete` goalie | 0.2 to 0.42 s (+0.12 s on bounce shots) |
| Goalie accuracy noise | `Athlete` goalie | dominant side 0.55x, off side 1.4x |
| Goalie catch radius | `Athlete.TryPickup` (goalie) | x1.2 stick side, x0.85 off side |
| Goalie hand | `Athlete.rightHanded` | 80% right-handed, fixed |
| Goalie step-out | `Athlete` goalie | 0.9 to 2.0 m from the line |
| Stance speeds | `Athlete.Locomote` | forward 7.8, side 5.9, back-pedal 5.0 |
| Stick check strip chance | `Athlete.ResolveStickCheck` | 40% (52% from the stance) |
| Run turn rate | `Athlete.Locomote` | 520 to 210 deg/s |
| Out-of-bounds check cooldown | `LacrosseMatch.nextOutCheck` | 1.5 s |
| Goal guard after kickoff | `LacrosseMatch` | ignores no-thrower goals for 4 s |

## Controls (PlayStation first)

Left stick move and aim passes. Right stick shoot: pull back to wind up, push forward to release, flick for a quick stick, then the left stick places the shot in the goal during the short aim window. R2 pass (or switch player when you don't have the ball), Square pass, R1 or Triangle stick check, L1 sticks up on defense, set a screen on offense without the ball, or the bounce-shot modifier when releasing, L2 stance, Cross dash, Circle fake, L3 or R3 stick hand, Options restart, Share or Create back to the menu, D-pad up cycles team size.
Keyboard: WASD, mouse aim, left click wind-up (tap = quick), right click pass, V sticks up, screen or bounce, F check, Q or Tab switch, Ctrl or C stance, Space dash, G fake, E hand, P or Esc menu, T team size, R restart.

## Done

### Field and rules
- Square PLL-style goal, crease, white-line field, two-point arch (now 9.5 m)
- Face-offs, shot clock, sudden death, ground-ball scoops and scrums
- Out-of-bounds possession rules (pass vs shot, carrier out of bounds), with the awarded player placed on the field and a longer whistle cooldown
- Foul for a body check from behind
- Field size grows with team size: 3v3 up to 6v6, plus a wider and longer field for each step
- Main menu: Play Now (3v3, 4v4, 5v5, 6v6), Practice, Quit. Works with controller, keyboard and mouse. Esc or Share returns to the menu.
- Practice field: just you and the opposing goalie, no clock, automatic reset after a goal, a save or a dead ball, a stats readout for goals, saves and shots

### Offense and shooting
- Twin-stick aim, NHL-style shooting: pull back to wind up, push forward to release, flick for a quick stick, then place the shot in the goal with the left stick during a short aim window, with a ring in the goal showing the target
- Shot error, power and range: a shot from too far falls short
- Bounce shots: hold L1 or V when releasing; the ball skips off the grass
- Throw and pass animation: the stick cocks back, whips through and follows through, with a torso twist, and the release is delayed a little so passes and shots look natural
- Stick hand switch
- Screens: a player without the ball can set a screen that slows and blocks defenders; bots set screens for the carrier and roll to the cage, and the carrier uses the screen and passes to the roller
- Cradling and pocket passes
- Knockdowns and yard sales

### Defense
- Defensive stance, manual stick checks, sticks-up blocks
- Team defense: the on-ball defender plays press, force or soft depending on the carrier's distance to goal; teammates pick up the nearest uncovered attacker, slide and rotate; a screened defender switches with a teammate; when defenders are short the least dangerous attacker is left open
- The HUD shows the defense mode

### Goalie
- Fixed dominant hand, no switching
- Reads the ball path with gravity, drag and bounce, reaches the predicted point with noise and a reaction time, and stands taller or lower to cut the angle
- Guard pose from the goalie tutorial: shoulder-width feet, slight knee bend, stick upright above the shoulder, hands about 14 inches apart, square to the ball, stepping out to cut the angle, and playing the pipe at sharp angles
- A bigger, wider stick head like a real goalie stick
- Clears to open teammates

### Bot offense (branch claude/offense-plays, untested)
- Spread spacing: off-ball bots hold spots around the cage instead of following the carrier
- V-cut, backdoor cut (slip behind a ball-watching defender), clear-out cut (clear the carrier's lane); carrier passes to open cutters; HUD shows the play

### Camera
- Behind-player view picked from the main menu (CAMERA item), with camera-relative movement

### Look and sound
- Players have a helmet and cage, shoulder pads, shorts, socks, cleats and gloves
- Field with stands and a colored crowd, ad boards, corner pylons, a darker apron and fog
- Generated sound effects (whistle, crack, hit, horn, whoosh, crowd)
- Directional running, back-pedal and side shuffle

### Project
- GitHub repository `ChristianAbbott/lacrosse-arcade` (public), with README, scripts, project settings and this file
