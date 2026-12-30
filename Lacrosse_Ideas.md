# Lacrosse game: ideas and to-do list

Style goal: quick to learn, hard to master (like Just Volleyball), but with the real skills a lacrosse player has. Follow PLL rules as closely as possible while staying arcadey.
Add to this list whenever you think of something. Mark things done by moving them to "Done" only once they meet the intended gameplay/visual feel. A working prototype can remain planned until it is refined and approved through play-testing.

## Next up (agreed 2026-12-17)
1. [ ] **Integrate the offense AI and plays** (branch `claude/offense-plays`): play-test in the clone, fix what the Console or play shows, then merge into `main`.
2. [x] **Bot-vs-bot simulation mode:** both teams are bots, full games run (optionally sped up) and print stats, so the AI can be tuned without a human playing. See "Modes and tools". Built on the branch: menu BOT vs BOT SIM, 10 games, stats table (shot quality by distance and a debug overlay still to do).
3. [ ] **Dodges and fakes** (suggested first of the gameplay features; to confirm with the player).
4. [ ] Then, in suggested order: face-off battle, clears and rides, penalties and man-up, play behind the net.

## Planned ideas and rework

Includes new ideas and implemented prototypes that still need work.

### Field and rules
- [~] **Competitive face-offs (rework):** (first version built 2026-12-23: clamp bar, scrum, rake; needs play-testing, wing play still to do; Faceoff V1 animations in since 2026-12-25) a basic face-off restart exists, but the two players do not yet meaningfully battle for possession. Design a responsive, skill-based contest inspired by real lacrosse (clamp, counter, rake and release, simplified for controller play), with wing players reacting to loose balls. Play-test fairness, timing and possession outcomes.

### Offense
- [~] **Right-stick dodges and fakes:** (face, split, roll, toe drag and fake-to-dodge built 2026-12-23 on L1 + right stick, needs play-testing; bull and swim still to do) split, face, roll, bull, swim dodges, an L1 modifier, combos, fake taps, and bots that react to them.
- [~] **Arcing pass, dead-ball drop back and cuts:** (built 2026-12-25, needs play-testing) (2026-12-26: now as quick as a normal pass) an arching pass on a light R2 or L1 + pass; defenders run back on a whistle; bots pass to you when you're open and cut in front of or behind the cage.
- [~] **Pass strength on R2, open men and double teams:** (built 2026-12-25, needs play-testing) light press lobs, half passes, full zips; bots get open, feed the better shot and get out of double teams; missed checks cost stamina; good checks show; double teams knock the ball loose; defenders stop following out to the two-point arch.
- [ ] **"To and through" passing:** pass quality depends on how the passer and receiver are moving, planted passes are telegraphed, the left stick picks the receiver, bots cut toward the carrier, and the receiver is highlighted.
- [ ] **D-pad play calling (offense):** call a simple play with the D-pad and the bots run it. Plays are defined by roles in priority order so they scale from 3v3 to 6v6. Draft: Up = isolation/clear-out, Right = two-man game (screen and roll), Left = motion/backdoor, Down = reset. Reference sets: 2-2-2 from X with scissor cuts, 4-2 umbrella, 3 high pairs, motion triggers (dodge-and-read), man-up 4-man wheel. Formations: 6v6 2-2-2, 5v5 1-4-1 or 2-2-1, 4v4 2-2, 3v3 triangle.
- [ ] **More bot offense sets:** isolation and the named sets above (V-cut, backdoor and clear-out cuts and spread spacing are built but untested).
- [ ] **Offensive AI (rework):** (2026-12-26: bots now shoot from anywhere and one-time passes) improve AI teammates and opponents; they currently feel rough to play with. Work on spacing, off-ball movement and cuts, support for the ball carrier, decision-making on passes/shots/dodges, and coordinated possessions without crowding or standing still. Test across 3v3–6v6.
- [ ] **Screens and pick-and-rolls (rework):** a prototype lets an off-ball player set a screen that slows/blocks defenders, and bots attempt a screen, roll to the cage and pass to the roller. Refine screen placement, timing, contact, roll routes, passing decisions and defensive counters until these plays are reliable and feel natural in actual matches.
- [~] **Scoop falling balls, dodge-into-shot and aim that can miss:** (built 2026-12-25, needs play-testing) scoop a ball still in the air with a rare bobble; a slightly faster full shot; shoot or jump shot out of any dodge; dodges angle toward the cage with less burst; shots can miss wide or high, with a shaking aim on hard ones.
- [~] **Quick-stick shots:** (built 2026-12-26, needs play-testing) catch and shoot in one motion without stopping: flick while the pass is coming.
- [~] **Shot variety:** (sidearm, jump shot and between the legs built 2026-12-23, needs play-testing; underhand and behind the back still to do) more shot types beyond overhand, quick stick and bounce (for example sidearm and underhand), each with its own wind-up and accuracy.

### Game flow and realism (suggested 2026-12-17)
- [~] **Face-off battle:** (contest built, see "Competitive face-offs"; wings still to do) a short timing / button-tap mini-game, with wing players running for the ground ball. Today the ball is just dropped.
- [~] **Clears and rides:** (first version built on the integration branch, untested; tune with the sim)  after a save the goalie outlets, the team pushes up the field, and the other team rides them. Pairs with fast breaks and the goalie outlet below.
- [ ] **Penalties and man-up:** a foul sends a player off for a short time and the other team plays a man up. Includes the 4-man wheel set. Check penalty times, shot clock and other rule numbers against the real PLL rulebook before copying them (our 30 s shot clock is an arcade shortcut).
- [ ] **Play behind the net (X):** the carrier can go behind the goal, run an X attack or wrap around. Needs the net and posts to block passes and shots.
- [ ] **Positions and roles:** attackmen, midfielders, defenders, a long-stick midfielder and a goalie, each with simple strengths (speed, shooting, checking), so a team built with roles plays differently.
- [ ] **Other rules to consider:** goalie crease count, ten-second clear count, offside (players per half), play-on after a foul, timeouts.

### Defense
- [ ] **Defense variety:** zone and man-down defenses (box-and-one, house zones), plus better slide-and-recover timing.
- [ ] **Penalty box / man-up:** a hard hit to the head or repeated fouls send a player off for 30 s, and the other team plays a man up. (Right now a foul from behind only freezes the checker for 1.5 s.)
- [~] ~~**Body contact that counts:** a carrier can be pushed into the crease (change of possession), recoil when hit, and a ragdoll knockdown on a really good hit.~~ (built 2026-12-25, needs play-testing)
- [ ] **More fouls with whistles:** pushes, slashes, illegal screens.
- [ ] **Better slide timing:** read the dodger's speed and angle, and recover to the open man faster.

### Goalie
- [ ] **Goalie AI (rework):** reassess positioning, angle coverage, reaction and shot reading, save consistency, movement and clearing decisions. Existing prototype includes fixed dominant hand, predicted ball paths with gravity/drag/bounce, reaction delay and noise, guard pose, step-out and pipe positioning, and clears to open teammates. Keep what works; tune and play-test against varied shot types and offensive situations before marking complete.
- [~] ~~**Leg and body blocks:** save with the pads and body, including the five-hole gap between the legs.~~ (built 2026-12-27, needs play-testing)
- [~] ~~**Short steps and hip turns:** the goalie shuffles and turns the hips to face the ball instead of sliding.~~ (built 2026-12-27, needs play-testing)
- [ ] **Leaving the crease to clear:** step out to scoop a loose ball or start a clear.
- [ ] **Fast-break outlet after saves:** the goalie gets a short window to throw a quick outlet pass, and the defense pushes up the field in a clear.

### Visuals and feel
- [ ] **More camera angles:** sideline and top-down views if wanted, plus a low close-up debug camera. (Broadcast and behind-player are done; tune the behind-player distance and height after play-testing.)
- [~] ~~**Shot wind-up view:** the camera swings toward the cage while you wind up, also from the side or behind it.~~ (built 2026-12-26, needs play-testing)
- [~] ~~**Camera follows the play:** optional setting that turns the camera toward the ball, slowly, for players who find the right stick hard.~~ (built 2026-12-26, needs play-testing)
- [ ] **Stick tilt on the model:** hold the stick on a diagonal like in the reference photos, so the hands and stick look more natural. Elbows and hands are too small to judge from the current high, far camera.
- [ ] **Graphics pass with another agent:** art goes in `Assets/Art/` and shaders in `Assets/Shaders/`; code stays in `Assets/Scripts/`.
- [ ] **Move and shot animation polish:** keep improving the throw whip, pass motion and follow-through.
- [ ] **Modular player customization:** swappable player body/uniform/equipment pieces, preserving compatible rigging and gameplay attachment points.
- [~] **Custom team jerseys and colors:** configurable home/away uniforms and readable team palettes. (typed names, numbers, any colors, skin tones and 3 saved players built 2026-12-30, needs a Unity test; separate home and away uniforms are not built)
- [~] ~~**Night game:** a night version of the field with stadium lights.~~ (built 2026-12-30, needs a Unity test)
- [~] ~~**True-to-life goal:** the cage from the photos, coming to a point, with a net that moves on a goal.~~ (built 2026-12-30, needs a Unity test)
- [ ] **Stadium customization:** alternate venues, field treatments, stands, signage and crowd presentation.
- [ ] **Different stick and helmet designs:** interchangeable original equipment styles with consistent grip, pocket and ball-release alignment.
- [ ] **Shot trails and impact effects** (trails behind passes and shots, and the check star, are in; saves and big hits are left): readable, stylized feedback for powerful shots, saves, checks and impacts without obscuring the ball.
- [ ] **Goal celebrations:** short expressive animations that fit the fast match flow.
- [ ] **Cinematic pregame introductions:** quick, skippable player/team introductions and stadium camera shots.

### Presentation (suggested 2026-12-17)
- [ ] ~~Goal replays~~ (built, see Slow-mo replays), announcer and crowd reactions to chances, a box score after the game, goal celebrations.
- [ ] More camera angles (sideline, top-down), and framing the offense better in the behind-player view.

### Art briefs for ChatGPT (graphics)
- [ ] Goalie model and pads, stick and ball, stadium, and the two team uniforms. Ask for a short written brief per item when ready; approved designs are recorded in `ART_DIRECTION.md`.

### Modes and tools
- [ ] **Bot-vs-bot simulation mode** (top tool): both teams are bots; plays full games without a human, can run faster than real time, and logs stats to the Console and a file: goals per game, shots, shot quality (distance, open or covered), saves, turnovers, how often each play (V-cut, backdoor, clear-out) ran and led to a shot, possession lengths, shot-clock violations. Optional debug overlay for spots, lanes and defense roles. Used to tune the offense and defense between play sessions.
- [~] ~~**Solo or team:** play as one locked player with a closer pro-style camera, or the team as before.~~ (built 2026-12-25, needs play-testing)
- [~] ~~**Slow-mo replays:** goals and penalties replayed in slow motion in the dead time before play restarts, optional.~~ (built 2026-12-25, needs play-testing)
- [ ] **More instant replays:** standout plays (saves, big hits, steals) and more camera angles.
- [ ] **Automatic gameplay screenshots:** capture real Unity gameplay from broadcast and behind-player cameras for sharing and progress comparisons; keep separate from Blender renders and concept art.
- [ ] **Shareable browser-based game demo:** evaluate a Unity WebGL build with controller and keyboard support, suitable performance and a simple shareable link for friends.
- [~] **Practice playing defense:** a bot at the other end of the practice field who dodges and shoots once you set up in front of him (built 2026-12-27, needs play-testing).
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
| Two-point arch radius | `LacrosseMatch.ArchR` | 13.5 m |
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
| Goalie reaction | `Athlete` goalie | 0.13 to 0.26 s (+0.12 s on bounce shots) |
| Goalie accuracy noise | `Athlete` goalie | dominant side 0.55x, off side 1.4x; about half as big since 2026-12-26 |
| Goalie catch | `AthleteGoalieContact.cs` | the ball has to go into the mouth of the stick (no radius) |
| Goalie hand | `Athlete.rightHanded` | 80% right-handed, fixed |
| Goalie step-out | `Athlete` goalie | 0.9 to 2.0 m from the line |
| Stance speeds | `Athlete.Locomote` | forward 7.8, side 5.9, back-pedal 5.0 |
| Stick check strip chance | `Athlete.ResolveStickCheck` | 40% (52% from the stance) |
| Run turn rate | `Athlete.Locomote` | 540 to 310 deg/s |
| Out-of-bounds check cooldown | `LacrosseMatch.nextOutCheck` | 1.5 s |
| Goal guard after kickoff | `LacrosseMatch` | ignores no-thrower goals for 4 s |

## Controls (PlayStation first)

Left stick move and aim passes. Right stick shoot: pull back to wind up, push forward to release, flick for a quick stick, then the left stick places the shot in the goal during the short aim window. R2 pass (or switch player when you don't have the ball), Square pass, R1 or Triangle bump check, L1 sticks up on defense (with a right-stick flick: poke, lift or slap), set a screen on offense without the ball, or the bounce-shot modifier when releasing, L2 stance, Cross dash, Circle fake, L3 or R3 stick hand, Options restart, Share or Create back to the menu, D-pad up cycles team size.
Keyboard: WASD, mouse aim, left click wind-up (tap = quick), right click pass, Shift as L1 (+ tap WASD for stick moves and checks), F check or fake, Q or Tab switch, Ctrl stance, Space dash or jump shot, E hand, Z or C camera, P or Esc menu, T team size, R restart.

## Done

### Field and rules
- Square PLL-style goal, crease, white-line field, two-point arch (now 13.5 m)
- Shot clock, sudden death, ground-ball scoops and scrums (Ground Ball Scoop V4 animations in both hands since 2026-12-25, needs play-testing)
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
- Cradling and pocket passes
- Knockdowns and yard sales (loose-body big hits and flying sticks, not yet run in Unity)

### Defense
- Defensive stance, manual stick checks, sticks-up blocks
- Directional checks (poke, lift, slaps, bump) and custom defender animations
- [~] Situational bot defense and checks on an exposed stick during dodges (built 2026-12-25, needs play-testing)
- Team defense: the on-ball defender plays press, force or soft depending on the carrier's distance to goal; teammates pick up the nearest uncovered attacker, slide and rotate; a screened defender switches with a teammate; when defenders are short the least dangerous attacker is left open
- The HUD shows the defense mode

### Goalie equipment
- A bigger, wider stick head like a real goalie stick

### Bot offense (branch claude/offense-plays, untested)
- Spread spacing: off-ball bots hold spots around the cage instead of following the carrier
- V-cut, backdoor cut (slip behind a ball-watching defender), clear-out cut (clear the carrier's lane); carrier passes to open cutters; HUD shows the play

### Camera
- Behind-player view picked from the main menu (CAMERA item), with camera-relative movement

### Look and sound
- Players have a helmet and cage, shoulder pads, shorts, socks, cleats and gloves
- Field with stands and a colored crowd, ad boards, corner pylons, a darker apron and fog
- Sound effects and menu music chosen by Crispy, woods sounds during games
- Directional running, back-pedal and side shuffle

### Project
- GitHub repository `ChristianAbbott/lacrosse-arcade` (public), with README, scripts, project settings and this file
