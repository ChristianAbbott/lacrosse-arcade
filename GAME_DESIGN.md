# Game design

## Vision
A 3D arcade lacrosse game in the spirit of *Just Volleyball*: easy to pick up, hard to master. Real lacrosse skills (cradle, dodge, quick-stick, bounce shot, slide, screen, goalie angles) in a simple control scheme. Controller first (PlayStation), solo against bots.

## Modes
- **Play Now:** 3v3, 4v4, 5v5 or 6v6. The field grows with team size.
- **Practice:** you and the opposing goalie only. No clock. Resets after a goal, a save or a dead ball. Shows goals, saves and shots.

## Rules (PLL-style, simplified)
- First to 7 wins, sudden death if tied at the end.
- Shot clock 30 s. Two-point arch (radius 9.5 m): goals from behind it count two.
- Square goal 2.4 m x 2.4 m with a crease. Players cannot enter the crease with the ball.
- Out of bounds: a pass out is a turnover; a shot or loose ball out goes to the nearest player at the end line; a carrier who runs out gives up a dead ball. A player is placed on the field beside the spot.
- Fouls: a check from behind stops the checker for 1.5 s. (Penalty box is planned.)
- Face-offs start each period and after goals.
- Team 0 (blue, human) defends -Z and attacks +Z. A team has the goalie plus TeamSize field players.

## Controls (PlayStation; keyboard in brackets)
Left stick move / aim passes (WASD, mouse). Right stick shoot: pull back to wind up, push forward to release, flick for a quick stick (hold left click, tap = quick). Left stick places the shot in the goal during the short aim window after release. R2 pass or switch player (right click / Q, Tab). Square pass. R1 / Triangle stick check (F). L1 sticks up on defense, set a screen on offense without the ball, or bounce-shot modifier when releasing (V). L2 stance (Ctrl/C). Cross dash (Space). Circle fake (G). L3/R3 stick hand (E). Options restart (R). Share/Create menu (Esc/P). D-pad up team size (T).

## Camera
Chosen in the main menu (CAMERA item, saved between sessions).
- **Broadcast:** fixed high view behind your team; stick up = toward their goal.
- **Behind player:** low camera behind the player you control, looking at the goal you attack (or the ball on defense). Stick up = away from the camera. Shots and passes use the same view.
Look around: right stick left/right (Left/Right arrows) turns the view; it returns to the goal/ball view after about 2 s and snaps back while you shoot.
More angles (sideline, top-down) were considered and can be added later.

## Core mechanics
- **Shooting:** wind-up charges power. After release a short aim window (about 0.14 s quick, 0.2-0.4 s charged) lets the left stick place the shot (across and up the goal). Error radius depends on charge, distance, movement and skill. Too far = falls short.
- **Bounce shots:** hold L1/V when releasing. The ball skips off the grass; a low shot is harder for the goalie to read.
- **Passing:** a pass travels with a short release delay so the stick animation reads. "To and through" passing is planned.
- **Checks and sticks-up:** timed stick check can strip the ball (40%, 52% from the stance). Sticks-up blocks high throws.
- **Screens:** an offensive player without the ball sets a screen that slows and blocks defenders. Screener can roll to the cage.
- **Defense (bots):** on-ball defender plays press, force or soft by carrier distance to goal; others cover the nearest uncovered attacker, slide, rotate and switch on screens; the least dangerous attacker is left open when defenders are short.
- **Goalie:** fixed dominant hand (80% right). Reads the ball path (gravity, drag, bounce) with a reaction time and noise. Steps out to cut the angle and plays the pipe at sharp angles. Dominant side is easier to save than the off side.

## Feel targets
- A new player can score within a minute; mastering angles, bounce shots and screens takes hours.
- Every skill has a counter (dodge vs slide, shot vs goalie angle, screen vs switch).
- Numbers for tuning are in `Lacrosse_Ideas.md`.
