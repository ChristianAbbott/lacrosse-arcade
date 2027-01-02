# Lacrosse Arcade

A 3D arcade lacrosse game for Unity 6 (6000.7, URP, new Input System). The idea: easy to pick up, hard to master, in the spirit of *Just Volleyball*, while following PLL lacrosse rules and real lacrosse skills as closely as an arcade game can.

Everything on the field (players, goals, lines, stands, UI) is built at runtime from code and primitives. The scene is empty; the `Lacrosse` menu starts the game.

## Open and play
1. Open the project in Unity 6000.7 (URP).
2. Menu **Lacrosse -> Open Game Scene And Play (Main Menu)**.
3. Main menu: **Play** (3v3, 4v4, 5v5, 6v6) or **Practice & Tutorial** (you + a goalie).
Menu **Lacrosse -> Practice Field - Open And Play** skips the menu.

## Controls (PlayStation controller first; keyboard + mouse supported)
| Action | Controller | Keyboard / mouse |
|---|---|---|
| Move / aim passes | Left stick | WASD / mouse cursor |
| Wind up and shoot | Right stick back, then forward (quick flick = quick stick) | Hold left click, release (tap = quick) |
| Place the shot in the goal | Left stick during the short aim window | Mouse pointer over the cage |
| Bounce shot | Hold L1 when releasing | Hold Shift |
| Pass (with the ball) | R2 or Square | Right click |
| Call for the ball (teammate has it) | Square or R2 | X, right click |
| Switch player (without the ball) | Circle | Q, Tab |
| Fake a shot | Circle | F, G |
| Jump shot (in a wind-up) | R1, Triangle or Cross | Space |
| Turn the camera | Right stick | Z / C, arrows |
| Bump check | R1 or Triangle | F |
| Poke / lift / slap left or right (on defense) | Hold L1, flick right stick up / down / left or right | Hold Shift, tap W A S D |
| Sticks up (block passes and high throws) / set a screen when your team has the ball | L1 | Shift |
| Defensive stance (back-pedal, shuffle; works with L1 and checks) | L2 | Ctrl |
| Dash | Cross | Space |
| Switch stick hand | L3 / R3 | E |
| Reset (practice) / back to menu | Options / Share | R / Esc |

## Code map (`Assets/Scripts/Lacrosse/`)
- `Bootstrap.cs`: starts the menu or match when the scene is named `Lacrosse`; input settings.
- `MainMenu.cs`: main menu, mode select.
- `LacrosseMatch.cs`: game flow: face-offs, score (first to 7, sudden death), shot clock, out of bounds, HUD, practice mode.
- `Athlete.cs`: players and goalies: setup and movement. `AthleteControl.cs` human input and shooting, `AthleteMoves.cs` stick moves and shot types, `AthleteActions.cs` dodges, checks and passes, `AthleteAi.cs` bots and goalies, `AthleteStick.cs` stick poses.
- `TeamDefense.cs`: bot team defense: man assignment, slides and rotation, press / force / soft modes, screen switches.
- `Ball.cs`, `Goal.cs`, `FieldBuilder.cs`, `CameraRig.cs`, `AimGuide.cs`, `Controls.cs`, `Mats.cs`, `Sfx.cs`.
- `Editor/`: Lacrosse menu and input-focus fix.

## Design rules we have settled on
- PLL-style: two-point arch, 30 s shot clock (simplified), first to 7, sudden death, square 2.4 m goal.
- Out of bounds: pass = turnover; shot or loose ball goes to the nearest player at the end line; carrier out = dead ball.
- Offense: dodges, fakes, shot aiming in the goal (NHL-style right stick), "to and through" passing (planned).
- Defense: stance, stick checks, sticks-up, man defense with slides and rotation, screens and switches.
- Goalie: fixed dominant hand, stick follows the ball in 3D, bounce shots must be read.

## For AI agents
Start with `AGENTS.md`. Source of truth docs: `GAME_DESIGN.md`, `ART_DIRECTION.md`, `ARCHITECTURE.md`, `ROADMAP.md`, `CHANGELOG.md`, `Lacrosse_Ideas.md`.

## Status
Work in progress, built iteratively. See `Lacrosse_Ideas.md` for the done / wanted checklist and `TUNING.md` for which number to change to adjust how the game feels.
