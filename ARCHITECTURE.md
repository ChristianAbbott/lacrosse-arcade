# Architecture

Everything is built at runtime. Scripts live in `Assets/Scripts/Lacrosse/` (namespace `Crosse`); editor tools in `Editor/`.

## Startup
`Bootstrap` (`BeforeSceneLoad TuneInput` sets `maxEventBytesPerUpdate = 0`; `AfterSceneLoad Init`) runs in the scene named `Lacrosse`. If `PlayerPrefs "LacrosseShowMenu"` is 1 (default) it shows `MainMenu`; otherwise it calls `LoadingScreen.StartMatch`, which creates `LacrosseMatch`. `MenuPref = 0` skips the menu for one load only (the team size key and the practice menu item set it); `Bootstrap` sets it back to 1. Quitting from the pause menu reloads the scene with `MenuPref = 1`.

## Systems
| Script | Job |
|---|---|
| `Surroundings` | Invisible colliders on the things round the field, found by name in the woodland venue, so the ball bounces off them |
| `LacrosseMatch` | Match flow: face-offs, score, shot clock, out of bounds (`PlaceAwardee`, `nextOutCheck`), goal guard, HUD, practice mode, team size and field dimensions |
| `FieldBuilder` | Builds field, lines, goals, stands, crowd, ad boards, pylons, apron, fog from primitives |
| `Athlete` | One player or goalie: movement, stance, stick, checks, shooting state machine, throw animation, screens, goalie model and logic, bot AI. Split over `Athlete.cs` (setup, update, movement), `AthleteControl.cs` (human input, shooting), `AthleteMoves.cs` (stick moves, shot types, protection), `AthleteActions.cs` (dodges, checks, passes), `AthleteAi.cs` (bots, goalie), `AthleteStick.cs` (stick poses) |
| `OffenseBrain` | One per team. Gives each off-ball bot a spot around the cage (`SlotDefs`, scaled to field width and team size) and launches one cut at a time (V-cut, backdoor, clear-out) by reading the defense roles from `TeamDefense`. `Get(athlete, holder)` returns a `Job` (spot, sprint); `CutterOpen(passer)` returns an open cutter to pass to |
| `SetOffense` | One per team (`OffenseBrain.sets`). The playbook (`Book`: spots and numbered steps per team size) and the state machine that runs it: Setup, Run, Finish, Attack. `Tick(holder)` advances it once a frame, `ForCarrier` gives the carrier his `Orders`, `Job` gives everyone else a spot, cut or screen. When no set fits the players on the field, `OffenseBrain.Get` and `AiScreenWork` take over |
| `SimStats.cs` | Static counters for the bot-vs-bot sim (`LacrosseMatch.Sim`). Other systems report events with one line; per-game and run tables go to the Console and `sim_stats.txt`. |
| `BallMarker.cs` | Ground blob shadow under the loose ball and a height ring while it is above stick height (grows with height, gone at stick height). |
| `TeamDefense` | One per team. Assigns defenders, picks press/force/soft, slides, rotation, switches on screens |
| `Ball` | Physics ball, bounce shots (manual bounce in `FixedUpdate`), pickup state |
| `Goal` | Scoring: the ball crosses the goal line inside the mouth, or is found in the wedge behind it. Its size is in `FieldBuilder` (`GoalHalfW`, `GoalHeight`, `GoalDepth`) |
| `GoalNet.cs` | The goal you see: pipes, base, and the net as a small cloth that follows the ball that is drawn (`Ball.Skin`), so replays and online guests get it for free. Runs after `Replay`. The ball itself hits plain colliders made by `FieldBuilder` (boxes named `Pipe`, three flat net triangles); `Ball.IntoNet` stops a goal in the net and draws it sinking in |
| `AimGuide` | Billboard ring in the goal plane showing the shot target |
| `CameraRig` | Two views to choose from (`PlayerPrefs LacrosseCamMode`: 0 broadcast, 1 behind player) and a close one that solo games always use (`LacrosseMatch.Solo`). While a shot is wound up `AimAtCage` swings the view to the cage; `FollowPlay` turns it toward the ball if `GameSettings.FollowCamera` is on. `Yaw` is the heading the sticks go by (sent online), which can differ from the view just after a shot. `ToWorld(stick)` converts stick input to world movement for the current view; `Athlete.HumanControl` uses it |
| `LoadingScreen` | The only place that creates a `LacrosseMatch`. Covers the screen, holds the match with `match.Loading`, waits for the art drivers (`ScanNow`, `CountReady`), fades, then calls `match.BeginPlay`. Also covers restarts (`LoadingScreen.Restart`). Optional parts in `Resources/Art/Loading`: `Background`, `Logo`, `BarTrack`, `BarFill` (images) and `Tips` (text); a missing image falls back to plain colours or text |
| `Controls` | All input in one place: sticks, buttons, keyboard/mouse, menu and team-size actions |
| `Mats`, `Sfx` | Cached materials; every sound and how it is played (clips in `Resources/Sounds`, recipes in `ArtSource/Sounds`). `Play` is heard by online guests too, `Local` is not |
| `MainMenu` | IMGUI main menu: Play (tabs: quick game, season, online), Team & Player, Practice & Tutorial, Settings & Controls, Quit |
| `GameMenu` | Pause menu and results screen during a match |
| `MenuUi` | Shared by both menus: input, the page frame (`Head`, `Tabs`, `List`, `Note`, `BackButton`, `Buttons`), the settings (a setting is a line in `SettingTabs`) and the controls page. A row written `NAME:  < VALUE >` is drawn as name, arrows and value |
| `CustomizeMenu` | The Team & Player screens inside `MainMenu`: profiles, names and typing, gear groups, the colour mixer and its eyedropper |
| `GameSettings` | Saved settings |
| `TeamSetup` | Team, player, build and colour choices. Three profiles: profile 1 uses the plain PlayerPrefs keys, 2 and 3 add `.P2` / `.P3`. A colour is a `Paint`: a place in its list, or any RGB with bit 24 set. `Lend` / `Borrow` send the host's look to online guests |
| `Roster` | Skin, number and last name for every place on both teams, made from the team name; yours come from `TeamSetup` |
| `Season` | Saved five-game season and title game |
| `PracticeDefense` | The defense end of free practice: the bot you guard, his reps (wait, live, over) and his moves |
| `Drill` | Tutorial and skills course, run on top of practice mode |
| `FaceOff` | The face-off after each goal and at the start: stages, input, who wins, and which clip and frame each man shows |
| `AthleteFaceoff.cs` | The rest of `Athlete`: puts the stick and hands on the Faceoff V1 pose, then lets go of it as he runs or does anything with the stick. Visual only |
| `FaceoffMotion` | Hands the Faceoff V1 pose to the body driver (`FieldPlayerLocomotion.ApplyFaceoff`, laid over the running pose) |
| `AthleteScoop.cs` | The rest of `Athlete`: ground ball scoops. Picks the Ground Ball Scoop V4 clip (running or stationary; the contested one is not used), times it so the head meets the ball, and gives him the ball only when the head really touches it. Uses the hand he has on top; never switches it |
| `ScoopMotion` | Hands the scoop pose to the body driver (`FieldPlayerLocomotion.ApplyScoop`, laid over the running pose) |
| `AthleteGrab.cs` | The rest of `Athlete`: picking his own stick up. Steers him to it, bends him down (through `ScoopMotion`), makes it his when his hand is on it, and lifts it into the live carry. `StickGrab` has the timing and the path; `BasePlayerFieldPreview` puts the hands on it |
| `FieldPlayerFreeArms.cs` | The rest of `FieldPlayerLocomotion`: the arm swing of a man without his stick, read off his legs, and getting lower for a stick on the grass. Looks only |
| `AthleteGoalie.cs` | The rest of `Athlete`: what a save costs the goalie (commitment, recovery, stick and foot drive) and the calls to the save art |
| `AthleteGoalieContact.cs` | The rest of `Athlete`: the keeper's stick against the ball. Follows the ball's flight through the moving head every frame: catch, knock away or miss |
| `FootworkAi.cs` | How a bot in his stance gets to his spot: settles, lets it drift a little, then slides all the way |
| `ShuffleFeet.cs` | Where a field player's feet stand and step in the stance and the shuffle (looks only). `FieldPlayerLocomotion.Shuffle` (art) bends his legs to them |
| `GoalieFeet.cs` | Where the keeper's feet stand and step (looks only). `GoalieBodyV1.Walk` (art) bends his legs to them |
| `AthleteGoalieBody.cs` | The rest of `Athlete`: shots off the keeper's helmet, chest, arms, legs and feet, where they are drawn |
| `AthleteStick.cs` | The rest of `Athlete`: stick poses, split and roll dodges, goalie save body language, penalty box |
| `Replay` | Remembers the last 5 s of visible poses (players, sticks, the ball you see). For a goal or penalty it sets the time scale to 0 and draws them over the live poses in a late `LateUpdate`, with its own camera; `ReplayRestore` puts the live poses back before any other code runs, so play never sees them. `LacrosseMatch` decides when (`replayAt`) and what follows (`AfterReplay`); `Phase.Penalty` is the moment between the whistle and the box. Online, a guest records after `PoseStream` has placed the parts, and plays when the host says |
| `FootSound` | A soft step each time a foot you see lands. One per player; works for online guests too |
| `HudMarkers` | "YOU" marker and off-screen arrows |
| `AthleteHits.cs` | The rest of `Athlete`: how the body takes a hit (thrown loose, or folded at the waist), and how likely a hit is to put him down |
| `AthleteCrease.cs` | The rest of `Athlete`: the crease line, and being hit or leaned over it (the turnover is `LacrosseMatch.PushedIntoCrease`) |
| `Tumble` | Shows a big hit on the player model. Runs after `BasePlayerFieldPreview` has posed the bones (order 2100), finds them by name, and blends back to the normal pose. Also leans the body into cuts and dips it on a plant. Visual only |
| `RagdollBody` | The loose body itself: points and fixed-length links with their own gravity and grass, no rigidbodies |
| `FlyingStick` | The throw of a knocked-out stick to the spot where it will lie |
| `AthleteCrowd` | Double teams: who is on the carrier, the extra strip chance and the ball squeezed loose |
| `CheckFx` | The star, tick and sounds when a stick check connects |
| `AthleteSprint` | Sprint, stamina and the gassed marker |
| `RunStyle` | One player's own way of running (stride, lean, shoulders, bounce), read by `FieldPlayerLocomotion`. Looks only |
| `HeadLook` (`Assets/Art/Runtime`) | Where one field player looks: picks a target on his own clock (his way, ball, man, teammate, cage, open field) and turns neck and head to it, within a neck's reach and clear of his own stick. Runs last in `FieldPlayerLocomotion.Apply`; shots, checks, scoops and face-offs keep their own heads. Looks only |
| `AthleteCarryShoot` | Picks the V4.1 carry and the frame of a shot, poses the stick, sets where an overhand shot leaves from, and submits it all to `CarryShootV41` for the body |
| `AthleteDefense` | Defense for a field player: which check a flick or R1 throws, and handing the defender's pose to the stick and the body |
| `DefensePoser` | Picks and blends the Defender V1 clips from what the defender is doing (stance, steps, drop step, stick up, check). Plain class, no Unity objects |
| `DefenderMotion` | Samples `DefenderV1` for the stick, hands and body from that blend. `FieldPlayerLocomotion` lays it over the stride |
| `AthleteMotion` | The passing motion (`FieldStickV3`), and the older carries and shots if the V4.1 art is missing. Visual only |
| `FootDust` | Small dust puffs where a foot plants in a hard cut, and a bigger cloud at each sprinting step. Visual only |
| `BallFeel` | Stretch, squash, pocket ride and wind trail of the visible ball. Called by `Ball.DrawSkin`; never moves the real ball |
| `StickSwoosh`, `SprintWind` | A wind arc off the stick head on a throw; wind streaks past a sprinting player. Visual only |
| `GearLook` | Cel shade materials and outline part for the stick and ball meshes. Falls back to the old material if a shader is missing |
| `StickPaint` | Which piece each point of a stick mesh belongs to (by its baked colour, and by shape for the red cords), painting them, and the eyedropper's ray test |
| `JerseyPrint` | Team name, last name and number as a distance texture drawn from strokes; `LaxToon` colours it. `ToonPlayerModel` lays the jersey out by its `Panel...` numbers |
| `StickMarker` | Pulsing ring around a dropped stick |
| `Online/NetGame` | The room of an online game: connection, who is in it, sides, start and end. Survives scene loads. See `ONLINE.md` |
| `Online/NetMatch` (also `Seat`) | What goes over the network during a game: controls in, poses, state and events out. A guest shows it a moment late |
| `Online/PoseStream` | Packs how every visible part stands into small packets, and draws them on a guest |
| `Online/PlayerInput` (also `Wire`) | One person's controls. `Controls.Use` makes `Controls` answer from it while that person's player runs |
| `Online/MatchOnline`, `Online/AthleteOnline` | The rest of `LacrosseMatch` and `Athlete`: who plays whom, and a guest's copy |
| `Online/OnlineMenu` | The ONLINE tab of PLAY in the main menu, and the room |
| `Editor/NetBuild` | Makes the Windows build for friends |
| `Editor/LacrosseMenu` | Menu items to open and play; `Editor/InputFocusFix` keeps input focus in the Game view |

## Key data
- Field: `TeamSize` 3-6 (`PlayerPrefs LacrosseTeamSize`), `HalfWid = 19 + (n-3)*2.5`, `HalfLen = 32 + (n-3)*2`, `GoalZ = HalfLen - 7`, `ArchR = 13.5`.
- Athletes: field players are indices `0..TeamSize-1`; goalie is index `TeamSize` (`isGoalie`). Team 0 is human blue.
- Shot flow: right stick -> wind-up/charge -> release -> aim window (`shotTarget` u,v) -> `FireShot` (error, power, range) -> `Throw` (release delay) -> `ThrowNow`. Bounce shots go through `ThrowBounce`.
- Goalie save: `GoalieForecast` simulates the ball to the goalie plane; stick goes to the predicted point with noise and delay. The forecast never decides the save.
- Goalie contact: `GoalieContact` (end of his `Run`) sweeps the ball's drawn flight (`Ball.PathAt`, one physics step behind, with corners where it bounced) against the head's last and current pose, in the head's own space. The first thing met counts: through the mouth = `CatchInNet` and `Ball.SettleIn`, solid parts = `KnockOff` and `Ball.KnockAway` (still the same shot). `Goal` asks `StickGotThere` before it counts a goal. His body is in the same sweep (`AthleteGoalieBody.cs`): the art reports where its parts are drawn (`GoalieBodyV1.Report` to `SeeBody`), a fast ball ignores the CharacterController and comes off those parts, and slow balls, or a goalie without the art, use the CharacterController. Only the host or offline game decides; guests see the result. Never add a catch radius: tune the aim, the read or the distance out.
- Goalie stick: every caller sets `goalieStickTarget` and `meetIn` (seconds until the ball is there). `DriveStick` waits until he has to go, then takes the smoothest way there in the time left, within `StickFast` and `StickForce`; `goNow` skips the wait (loose balls, low and bounce shots). `EaseStick` brings it back to the guard.
- Goalie first step: `StepToShot` runs between `goalieStepAt` and `goalieReactAt`. It commits the body (and the art) and sends the stick part of the way to the forecast; the read then takes over. Bounce shots use `DropForBounce` instead.
- Goalie recovery: `CommitToSave` once per `Ball.throwId`, `TickSave` records how far the body went and how it ended (catch, deflection, miss), `StartDrive` turns what is left into slower stick acceleration for the next throw. It drives `GoalieSaveV1` (art), which never feeds back into play. `GoalieBodyV1` (art) then fits the posed body to the stick: `Fit` (lean, head, low glove), `Elbow`, `Stand` (feet on the grass). It only reads the stick. `MaskRoom` in `AthleteGoalie.cs` keeps the stick itself out in front of his mask.
- Screens: `Athlete.screening / IsScreen / Screened`; bots use `AiScreenWork`.
- Practice: `PlayerPrefs LacrossePractice`.

## Adding art (plan and field preview)
Primitives stay as the fallback. To replace a part with an authored model, load it from `Resources/` or an `AssetReference` in `FieldBuilder` / `Athlete` model-building code and fall back to the primitive if missing. Keep colliders and the Athlete/Ball scripts unchanged. Materials go through `Mats`.

## Unity 6 notes
`FindAnyObjectByType`, `rb.linearVelocity`, `PhysicsMaterial`. New Input System only. URP.

## Authored field player preview (art branch)

`Assets/Art/Runtime/BasePlayerFieldPreview.cs` installs a persistent visual-only driver that finds the runtime-built `LacrosseMatch`, reads its field athletes, and loads `Resources/Art/BasePlayer_v1_1` after creation. It validates bind markers/skin and hides only known legacy body renderers once the model is valid. The goalie is unchanged. LateUpdate uses existing solved glove/leg proxy transforms; the stick rig, pocket, gameplay root, colliders and all gameplay scripts remain untouched. Original body renderers are restored on opt-out or driver removal. Set `LacrosseAuthoredPlayerPreview` PlayerPrefs to 0 to disable this experiment. See [ArtSource/README.md](ArtSource/README.md) for testing and future work.

## Approved art field preview (draft)

`Assets/Art/Runtime/ToonPlayerModel.cs` is the current field player look. `BasePlayerFieldPreview` loads it first; it merges the parts of `LaxPlayer_v3.fbx` and `LaxHelmet_v3.fbx` into three shared skinned meshes (body, bare head, helmeted head) drawn with `LaxToon.shader`. If any resource is missing or invalid it logs a warning and the v1.1 player below is used.

`Assets/Art/Runtime/FieldPlayerHelmetPreview.cs` attaches the separately imported V1 fitted helmet to the base player using validated bind markers. `StickFitPreview.cs` loads the approved V4 field stick from a compact mesh, aligns its pocket seat to the existing `Athlete.pocket` transform, and replaces only the field stick renderers. It halves the ball renderer diameter with a child mesh; the original 0.4 m collider and ball motion/release remain unchanged. The goalie stick is unchanged. Claude should review physical ball diameter, bounce height, cradling and release-from-scoop mechanics separately.

`WoodlandFieldPreview.cs` observes the generated World, uses the existing HalfWid/HalfLen and goal/crease/arch constants, creates foliage and a rolling visual-only meadow, retints ground/stripe/apron renderers, hides stand/ad renderers and adds tiled grass with URP shader wind and cleat proximity deformation. No line, goal, collider, camera movement or gameplay code is modified. The shader uses animated visual foot proximity, not persistent deformation physics. Set PlayerPrefs LacrosseWoodlandPreview or LacrosseStickPreview to 0 for comparisons. Shader and mesh loading are optional; original visuals stay visible if resources cannot load. See ArtSource/README.md for test requirements.

Night game: `GameSettings.NightGame` is the setting. `WoodlandFieldPreview.TickNight` builds or removes `StadiumNight` (towers, glow, soft shadows, fog, sun and ambient) at any time during a match. The light itself is in `StadiumNight.hlsl`, included by the grass, player and stick shaders and switched by the global `_StadiumNight.x` (0 = day). `StadiumNight.Level` repeats `StadiumLevel` from that file, so change both together. A new shader for something on the field should include it too, or it stays day-bright at night.

### Field-player locomotion V2 (art preview)
`Assets/Art/Runtime/FieldPlayerLocomotion.cs` loads the V2 baked poses (V1 fallback), reads actual athlete displacement to drive the cycle, selects run or mirrored defensive shuffle from movement direction and stance, and blends onto the visual-only skeleton. Existing grip IK remains authoritative. Forward dash uses capped V2 run playback; other special moves retain legacy poses. No root motion or gameplay script writes. See ArtSource/README.md for the V1 comparison and test instructions.
