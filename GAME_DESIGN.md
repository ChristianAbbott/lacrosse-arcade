# Game design

## Vision
A 3D arcade lacrosse game in the spirit of *Just Volleyball*: easy to pick up, hard to master. Real lacrosse skills (cradle, dodge, quick-stick, bounce shot, slide, screen, goalie angles) in a simple control scheme. Controller first (PlayStation), solo against bots.

## Modes
- **Play Now:** 3v3, 4v4, 5v5 or 6v6. The field grows with team size.
- **Team or Solo:** PLAY AS on the Quick Game and Season tabs. Team is the normal game: switch players as you like. Solo: you are one player (your created player) from the first face-off to the last, with a closer camera and no switching. Passing never moves you to another player; call for the ball to get it back. While you sit out a penalty you watch the ball, and the bots take any face-off.
- **Play Online:** friends join your game over the internet, each on the side they pick; bots fill the rest. First playtest version (see `ONLINE.md`).
- **Practice:** you and the opposing goalie. No clock. Resets after a goal, a save or a dead ball. Shows goals, saves and shots.
- **Practice, the defense end** (free practice only): a bot and your own goalie wait at the other end. Run over midfield and the bot gets the ball; get between him and the cage and he goes. He dodges and shoots until you stop him or he scores, then lines up again. Shows stops, saves and goals against. Run back over midfield and the ball is yours.

## Rules (PLL-style, simplified)
- A game is two halves (3:00 each by default) with a short halftime and a face-off to start the second. Teams keep their ends.
- First to 7 wins, sudden death if tied after the second half.
- Shot clock 30 s. Two-point arch (radius 13.5 m): goals from behind it count two.
- Square goal 2.4 m x 2.4 m with a crease. Nobody walks into the crease. A defender driving into a carrier near the goal shoves him along; a carrier who is hit or pushed onto the line loses the ball: whistle, and the other team starts just outside it.
- Out of bounds: a pass out is a turnover; a shot or loose ball out goes to the nearest player at the end line; a carrier who runs out gives up a dead ball. A player is placed on the field beside the spot.
- Fouls: a check from behind stops the checker for 1.5 s. (Penalty box is planned.)
- Face-offs start each period and after goals.
- Team 0 (blue, human) defends -Z and attacks +Z. A team has the goalie plus TeamSize field players.

## Controls (PlayStation; keyboard in brackets)
Left stick move / aim passes (WASD, mouse). Right stick shoot: pull back to wind up, push forward to release, flick for a quick stick (hold left click, tap = quick). Left stick places the shot in the goal during the short aim window after release; with a mouse the pointer over the cage places it (W A S D keeps moving you). R2 pass (right click); without the ball, R2 or Square calls for it. Circle switches player when you do not have the ball (Q, Tab). R1 / Triangle bump check (F). On defense L1 raises the stick, and L1 + a right-stick flick (Shift + tap W A S D) checks: up poke, down lift, left or right slap that way. One check per flick, and the camera holds still while L1 is down. L1 also works with L2 held. L1 sets a screen on offense without the ball, or bounce-shot modifier when releasing (Shift). L2 shuffle/stance (Ctrl). On offense it is free: you keep facing the cage and side-step or back-pedal any way you like, with or without the ball (passes still go where the left stick points; shuffling with the ball is a bit slower). The side-step keeps one foot on the grass and cuts back the other way quickly, to set up a dodge. On defense it is assisted, not locked: your body turns toward the carrier at a limited rate (300 deg/s inside 4.5 m, 170 deg/s farther out), so good positioning keeps you square but a quick cut can beat you. On offense in the behind-player view you face where the camera looks, so the right stick (left/right, or Z / C) turns the camera and your body with it while you shuffle (same look-around as when running); in the broadcast view you keep facing the cage. Bot defenders use the same idea (240 to 480 deg/s by skill). Cross dash (Space). Circle during a shot fakes (F, G), and so does R3 in the wind-up. L3 sprint. R3 stick hand (E), except mid wind-up. Options restart (R). Share/Create menu (Esc/P). D-pad up team size (T).

**With the ball:** L1 + right stick does stick moves (Shift + tap W A S D): forward face dodge, side split dodge, back corner roll dodge, straight back toe drag; L1 + R3 is a between-the-legs shot (Shift + E). L2 protects the stick (Ctrl) and blocks shooting. A dodge only protects while the stick is kept away from the defender: show it and a check can take the ball. Pull the wind-up back toward the stick side for a sidearm shot (Z), press R1, Triangle or Cross in the wind-up for a jump shot (Space), hold L1 in the wind-up for a bounce shot (Shift).

## Bot offense
- **Set plays (`SetOffense.cs`):** bots pick a play on their own every time they settle in. Patient plays swing the ball and use the shot clock first; attacking plays go as soon as everybody is in place. Either can run to the left or right.
  3v3 Triangle Swing / Pick and Roll. 4v4 Box / Diamond Dodge. 5v5 1-3-1 / Two-Man Up Top. 6v6 2-3-1 / 1-4-1.
  If a step is covered they hold the ball, swing it or set up again. A fast break or a short clock skips the play. A human teammate counts as one of the spots and the bots work around him.
- The reads below are the backup when there is no set for the players on the field (for example during a penalty in 3v3).
- **Spacing:** off-ball bots hold spots around the cage: wings outside the arch, a crease/doorstep spot, the top, and low wings. The number of spots matches the number of players (2 to 5 off-ball). They drift slightly so defenders must keep moving.
- **V-cut:** a tightly guarded player steps toward the cage, plants, and breaks out toward the ball.
- **Backdoor cut:** if his defender is watching the ball (between him and the ball) or nobody picked him up after a slide, he sells a step toward the ball, slips behind the defender and finishes at the doorstep.
- **Clear-out cut:** if the carrier is pressed and a teammate is in his path, that teammate runs through the front of the crease to the weak side, taking his defender (and help) with him so the carrier has room to dodge.
- **Passing:** the carrier passes to a cutter who has made his move, has no defender within about 2.3 m and a clean lane. The pass leads the cutter.
- **The open man:** a teammate with a clearly better shot (closer, unmarked, clear line) gets the ball first. A covered player looks all around his spot and runs to get free. Under a double team the carrier gets rid of it and backs out.
- Screens and rolls (see Core mechanics) still run first for the nearest support player.

### Planned: play calling on the D-pad (not built)
The human on offense will call a simple play with the D-pad; the bot teammates run it. Plays are written in terms of roles, not people, so they scale from 3v3 (2 off-ball) to 6v6 (5 off-ball): each play lists roles in priority order (e.g. DODGER, CLEARER, CREASE, WEAK-SIDE, TOP) and uses the first N for the number of off-ball players. Roles are matched to bots by proximity, like the spots in `OffenseBrain`.
Draft mapping: **Up** = isolation / clear-out (everyone clears the carrier's side, he goes 1v1); **Right** = two-man game (nearest teammate screens, then rolls); **Left** = motion / backdoor cuts (weak side cuts, strong side circles); **Down** = reset (spread to the wings, outlet to the top, hold the ball).
Formation sets by size, from the reference notes: 6v6 = 2-2-2 (two behind, two on the wings/middle, two up top, including the carrier); 5v5 = 1-4-1 or 2-2-1; 4v4 = 2-2 (two behind/crease, two up top); 3v3 = triangle (top plus two wings, one cutting to the crease). Named sets from the notes to add later: 2-2-2 from X with scissor cuts, 4-2 umbrella, 3 high pairs, motion triggers (dodge-and-read), man-up 4-man wheel.

## Rules added 2026-12-17 (untested in Unity)
- **Over and back:** once a team has the ball in its attacking half, a pass that sends it back over the midline is a turnover (the other team gets it at the midline). Bots avoid those passes. Passes only; carrying the ball back is allowed.
- **Dead-ball recoup:** after out of bounds, a shot-clock turnover or a crease push there is a 2 second pause before the ball can be picked up. The game clock and shot clock are held, and nobody on the other team can come within 4.6 m (5 yards) of the ball until it is picked up.
- **Set restarts:** after a penalty or an over-and-back the ball starts 3 m past the midline with the man facing the cage, his teammates up around it and the other team set in front of their goal (man down after a penalty). Everybody holds his spot for 1.2 s.
- **Rings:** a small ring in your colour is under your player; a wider yellow ring is under whoever has the ball.
- **The clear:** when a goalie has the ball his team gets open. The two players nearest the cage are outlets (short and wide, stepping back to the keeper if smothered), midfielders break upfield to the sides, and the rest hold just short of the midline. Spots are re-picked to be as far from defenders as possible. Mistakes: some players start late or choose a poor spot, and the keeper's pass can be loose. After a catch the keeper brings the stick up, rocks it in a calm two-hand cradle, then winds up and throws as the head comes through. If a rider stands in the way, or nothing straight is open after a second, he tosses an arc up and over them, as he also does when you call for it behind a defender.
- **Riding the clear:** each clear the defense picks a plan: one man pressures the goalie, some defenders drop back so there is no man-up break, the others ride their man tight or DENY (stand in the passing lane to the nearest outlet). Some defenders react late, so the keeper sometimes finds a man open.
- **Carrier edge:** a dash or dodge that goes around a defender (not straight into him, which is still a body block) leaves that defender beaten for 0.6 s: slower, no stick checks, no body block. Pressure now slows the carrier less, and on-ball bot defenders read the carrier with a short lag (shorter for skilled bots), so they no longer stay glued on.

## Shot clock and bot patience (2026-12-17, untested in Unity)
- **Shot clock:** a shot no longer resets it. It resets only when the shot hits the goal frame (pipes) or any part of the goalie (body, or stick even if not caught), on a save, or when the other team gets the ball. A miss that leaves the field starts a fresh possession. The clock can't run out while a shot is in the air.
- **Bot patience:** each possession bots want 2-4 passes before they shoot. Until then the carrier shuffles along the arc instead of driving at the cage and moves the ball to an open teammate who has a better look. Each time a bot gets the ball he picks how far out he is ready to shoot from (in close, inside the arch, or for two), and with room and a clear line he may let it go at any time. Passes that reach him in front of the cage he often shoots out of the air. Defenders sag a little less.

## Menus
- Every page is at most seven short rows. Related pages are tabs: L1 / R1, the Tab key, or a click. Circle, Esc or the BACK corner button goes back.
- **Play**, three tabs. Quick game: team size 3v3-6v6, play as the team or one player, day or night, or Watch Bots. Season. Online.
- **Team & Player**, four tabs (player, team, gear, profiles): three saved profiles; typed team name and last name (or from a list), number, skin tone, team and rival colour, stick hand, build, and gear colours for every piece of the uniform and the stick. Colours come from a list or a mixer with an eyedropper. All of it works on a controller.
- **Practice & Tutorial:** free shoot; the skills course (four gates, then score from three rings; timed); the tutorial: seven lessons, any can be skipped, replayable any time.
- **Settings & Controls**, three tabs, the same in the pause menu. Game: difficulty, half length, penalties, after you pass, slow-mo replays, field. Camera & sound: camera view, turn speed, invert, camera follows the play, shake, volume. Controls: every button.

## Pause, results and season
- Pause: Options / Share / Esc / P. In practice Options still resets the ball.
- Results: score, shots, saves, turnovers, ground balls, passes, shot clock violations, player of the game.
- Builds apply to your created player only. Speedster: +8% speed, -7% shot power. Shooter: +8% shot power, 30% less shot error, -4% speed. Defender: +25% check strength, +10% shuffle speed, 25% more shot error.
- Season: five games, title game (bots one notch harder) with 3+ wins. A game quit part-way doesn't count.

## Off-ball play
Setting "After you pass" chooses between staying with your player (default) and following the ball. Off ball, Square or R2 (keyboard X, right click) calls for the ball for 3 s (with L1 held, or a light squeeze of R2, for the arc pass); the bot carrier (goalie included) throws it unless a defender is right in the lane or it would be over-and-back.

## Camera
Chosen in the main menu (CAMERA item, saved between sessions).
- **Broadcast:** high, wide view.
- **Behind player:** low camera behind the player you control.
- **Solo:** the behind-player camera moved in close. A solo game always uses it.
Look around: right stick left/right (Z / C or arrows) turns either view, and it stays where you leave it. The left stick moves relative to the view, so you can drift one way while watching the other. With the ball, only a mostly sideways push turns the camera (pull back / push forward is the shot).
While you shuffle with the ball (L2) the view leans a little toward the cage, a hint of where you will dodge and not a lock. It leans back when you let go.
**Shot wind-up:** pull back for a shot and the view swings round, in about a third of a second, until the cage is in it, also from the side or behind the cage. It stays through the shot and then goes back to where you had it. Quick sticks do not move it. A stick held since the shot keeps you running the same way while the view goes back.
**Camera follows the play** (Settings, off by default, works in every view): for players who do not want to turn the camera themselves. It swings briskly toward the ball, or toward the cage while you have the ball. Small ball movements near the middle of the view do not move it. A left stick held still keeps you running the same way while it turns. The right stick still turns it, and then it waits 1.2 s and eases back in over another 1.5 s.

## Player switching
You switch only when you choose to (Circle without the ball, Q / Tab), unless "After you pass" is set to follow the ball. It never jumps to a teammate who is closer to the ball.

More angles (sideline, top-down) were considered and can be added later.

## Dodges, face-offs, penalties (2026-12-23, not yet played)
- **Sprint:** click L3; it lasts until you let go of the left stick or click again (keyboard: hold Space). Speed builds over 0.9 s and a full tank lasts 3 s; run dry and you are slow and marked for 3 s. Without the ball a sprint is one-handed; any other run is the same on offense and defense, with no cradle.
- **Defender speeds (L2 on defense):** tilt the left stick partway for a slow shuffle, all the way for a fast shuffle, click L3 for a side run that keeps your eyes and stick on your man (it drains the sprint tank).
- Carrier move on a press of Cross (tap Space): sideways = split (stick swaps to that side), back = roll (stick checks miss during the spin).
- Face-off: one player per team, and you take it with the player you control. Pressing before the whistle gives the other team the ball. After it:
  1. **Clamp:** a marker sweeps over a bar and back. One press each (Cross / Space); closest to the middle wins.
  2. **Scrum, only if the clamp is close:** both mash the same button for 1.5 s; most taps wins.
  3. **Rake:** the winner points the left stick to choose where the ball goes (no input: back toward his own end).
  Bots clamp truer and mash faster on harder settings.
  Both men line up right-handed and offset to each side, so the helmets pass each other and the stick heads meet at the ball; a lefty gets his left hand back when he gets up. Your press is his clamp. The other man's clamp shows only after yours, so it can't be copied. In a scrum the head that is ahead pushes over the ball.
- Penalties are arcade length (15 to 20 s, releasable). The man serving stands at the sideline box and runs on from there when it ends. At most one man in the box per team (two at 5v5 and 6v6). Real PLL times are 30 s for technicals and 1 to 3 minutes for personal fouls.

## Stick poses
The gameplay stick rig is posed in `AthleteStick.cs` and the art arms follow it. Art scripts should not move the arms or stick on their own.

## Core mechanics
- **Shooting:** wind-up charges power, full in 0.36 s. Shooting never slows you: on the run or out of a dodge you keep your speed. Flick while a pass is still coming and he quick-sticks it as he catches it; off a pass across the cage the keeper is late to it. After release a short aim window (about 0.1 s quick, up to 0.18 s charged) lets the left stick place the shot (across and up the goal). From the moment you wind up, the left stick only aims: you keep running the way you were going, so you can aim on the run without steering off your line. Let go of the left stick to stop and shoot with your feet set. The ring in the goal shows the error radius and shrinks as you charge: a long, loaded wind-up (time and room) is the most precise, a quick stick is tight in close and looser from range. It also depends on distance, movement, pressure, corners and build. The ball you see flows out of the pocket to its release spot. Too far = falls short.
- **Bounce shots:** hold L1/V when releasing. The ball skips off the grass; it is harder for the goalie to read: he drops his stick to the grass at once, but finds out late which side the ball comes up on.
- **Shot types:** overhand is the most accurate. Sidearm is a little weaker but goes under raised sticks. A jump shot goes over sticks close by and is harder for the goalie to read, but it is less accurate and a hit in the air flattens the shooter. He plants one foot, turns side-on and whips round, so the ball leaves 0.3 s after the button at the soonest. Between the legs only works within 9 m.
- **Stick moves:** a face dodge beats a rushing defender for longer than a plain dash. A toe drag makes a swinging defender miss and leaves him beaten for 0.9 s. A fake chains into a dodge, with a 2.5 s limit so it cannot be spammed.
- **Out of a dodge:** dodges near the cage go across the defender, not away from the goal. For a moment after one, the right stick shoots at once and a second tap of Cross is a jump shot toward the cage.
- **Missing:** the aim reaches past the posts and over the bar, and the harder the shot the more it shakes.
- **Stick protection:** L2 puts the body between the ball and the checker. Without L2, a carrier with a defender in his face or a check coming in turns his chest a little away from it by himself (34 degrees at most, legs keep running). That turn is only for show; L2 is the real protection. The counter is to circle to the stick side, which bot defenders do.
- **Passing:** a pass is a small throwing motion (a short coil, release, short follow-through toward the man), so the ball leaves about 0.2 s after the button, a little later if he has to turn round. It is thrown at the head of the receiver's stick, beside his helmet, and bends a little if he changes direction. He opens his chest to it, reaches, and gives with it as it lands. **He only has it if the ball reaches the head of his stick:** standing near it is not enough, and a pass that misses the head goes on to the grass. How far you squeeze R2 picks the pass: a light press is an arching pass over the sticks in between, about as quick as a normal pass, to the teammate you aim nearest to, near or far, a firmer press is the normal pass to the man, all the way is a zip to the man. Holding L1 (V) with any pass button always lobs it. A pass goes by a defender whose stick is down; to stop it he needs a raised stick in the lane, or to be squared up in his stance with the ball coming right past him. His stick goes to the ball and has to meet it there. "To and through" passing is planned.
- **Finding you:** when you stand open and a pass would get there, the bot with the ball throws it to you unless he has a clean shot inside 7 m. A bot that passes to you runs on through, and every few seconds one off-ball bot cuts from one side of the cage to the other, in front of it or behind it. A bot carrier with nothing else on moves the ball after about 3 s.
- **Dead ball:** during the whistle pause the team without the ball runs back and picks up its men goal-side, leaving the restart 5.5 m.
- **Ground balls:** get near a loose ball, rolling or still falling, and your player scoops it by himself: on the run or set, sprinting too (the off hand goes back to the bottom of the stick and he keeps his sprint), and the same with an opponent on him. He scoops with the hand he has on top (L3 or R3 changes it; a press during a scoop counts right after it). The ball is his only when the stick head, or the throat just behind it, is over it: nothing pulls it in from further off. A player running into a loose ball does not kick it ahead of him, and one right beside him is reached for. A badly lined up run can still miss, and about one scoop in twelve is bobbled and pushed on. A ball above 0.9 m is caught, but not in the first 0.1 s after it is knocked loose. You keep steering, at 85% speed. A goalie puts his stick down in front of a slow loose ball in or just outside his crease and pushes the head through it.
- **Winding up is a risk:** because you can still pull out of the shot (Circle or R3), you are easier to get at until it leaves: a check is more likely to take the ball (+15%), only one from well round your far side is shielded, and a body hit puts you down more often (a running hit can do it).
- **Checks cost legs:** every stick check, hit or miss, uses a quarter of the sprint tank. Under a quarter you can't check, so four in a row is the most, and checks are picked, not spammed.
- **Double teams:** two opponents on the carrier can take the ball: checks get it more often, the body no longer shields the stick, and driving into both can knock it loose. One defender alone changes nothing.
- **Checks and sticks-up:** timed stick check can strip the ball (40%, 52% from the stance). Poke, lift, slaps and bump share the same odds, reach and cooldown. Sticks-up blocks high throws: it goes for about two passes in three that come within reach (a bot, about one in four), and catches or knocks down the ones his stick gets to.
- **Screens:** an offensive player without the ball sets a screen that slows and blocks defenders. Screener can roll to the cage.
- **Defense (bots):** reads the game (score, time left, a tired carrier, help behind him) to decide how far out to pressure, from sitting in at about 10 m to hunting the ball far out; on a fast break everyone runs back and finds a man; the on-ball defender closes a long wind-up and plays press, force or soft by carrier distance to goal; others cover the nearest uncovered attacker, slide, rotate and switch on screens; the least dangerous attacker is left open when defenders are short.
- **Goalie:** fixed dominant hand (80% right). Shuffles in short steps to stay between the ball and the goal, and sinks into a small squat when a shot is being wound up. Steps toward a shot almost at once, then reads the ball path (gravity, drag, bounce) with a reaction time and noise and corrects. The wide corners beat him more often than not, the off-stick side most of all. Steps out to cut the angle and plays the pipe at sharp angles. Dominant side is easier to save than the off side. **Contact:** he only gets what his stick really touches. A ball that goes into the mouth of the head from the front is caught and settles into the mesh; the rim, the shaft, his gloves, the back of the net and his body knock it away; anything else goes by. Nothing pulls the ball in: he waits, then drives the stick to be there when the ball is, and if he is late it goes by, off the rim or off him. A shot that hits his helmet, chest, arms, legs or feet bounces off them. From far out he catches most shots he gets to; from close in he mostly blocks them with his body, and the rebound is live. **Recovery:** a save commits his body, so a quick second shot the other way (high after low, or the opposite corner) is harder for him until he has got back up: up to about 2 seconds after a missed full lunge, well under a second after a small save. The counter for shooters is to follow the rebound and go the other way.

## Slow-mo replays
Goals and penalties are shown again in slow motion, from the side, to fill the wait. After a goal: a short cheer, the replay (shot and finish at quarter speed), then straight to the face-off (or the results, after the winning goal). After a penalty: the whistle, the foul plays out for a moment, the replay, then the man goes to the box and play goes on. The game clock and every timer stand still. A replay lasts 5 seconds, reaching back to show how it came about. Cross (Space) skips it. Online, everybody sees it and only the host can skip it. SLOW-MO REPLAYS in Settings turns them off, and then the waits are as they were. None in practice or Watch Bots.

## Feel targets
- A new player can score within a minute; mastering angles, bounce shots and screens takes hours.
- Every skill has a counter (dodge vs slide, shot vs goalie angle, screen vs switch).
- Numbers for tuning are in `Lacrosse_Ideas.md`.

## Big hits

The faster the closing speed, the more likely a body check puts a player down: never at a plain run, about half the time from a sprint, nearly always when both men run at each other. Tap Cross, or throw R1 on the run, to body check; R1 standing or shuffling is a stick check. He is thrown the way he was hit, farther for a harder hit, and gets back up; any other body check knocks him back and folds him but he stays on his feet. A stick check only rocks him. Hitting the carrier's shielded side never takes the ball unless it knocks him down. A player without the ball is only shoved, unless the ball is loose and close. The loose body is for show: it never touches the ball or anyone else.

## Losing it
Whoever has the ball knocked out can't pick it up again for 2.5 s, and whoever loses the stick can't pick it up for 2 s (put down: 1 s after getting up, for either). To get his stick back a player has to run to it: he bends down and picks it up with one hand, on the run or standing.

## Yard sale

A stick check or a huge hit can knock the stick loose. Until the player walks over it he cannot touch the ball, check, call for it or be passed to. The stick spins through the air and lands a few steps away, is marked with a small ring, and never lands in a crease.
