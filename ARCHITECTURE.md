# Architecture

Everything is built at runtime. Scripts live in `Assets/Scripts/Lacrosse/` (namespace `Crosse`); editor tools in `Editor/`.

## Startup
`Bootstrap` (`BeforeSceneLoad TuneInput` sets `maxEventBytesPerUpdate = 0`; `AfterSceneLoad Init`) runs in the scene named `Lacrosse`. If `PlayerPrefs "LacrosseShowMenu"` is 1 (default) it shows `MainMenu`; otherwise it creates `LacrosseMatch`. Esc/Share reloads the scene with `MenuPref = 1`.

## Systems
| Script | Job |
|---|---|
| `LacrosseMatch` | Match flow: face-offs, score, shot clock, out of bounds (`PlaceAwardee`, `nextOutCheck`), goal guard, HUD, practice mode, team size and field dimensions |
| `FieldBuilder` | Builds field, lines, goals, stands, crowd, ad boards, pylons, apron, fog from primitives |
| `Athlete` | One player or goalie: movement, stance, stick, checks, shooting state machine, throw animation, screens, goalie model and logic, bot AI |
| `TeamDefense` | One per team. Assigns defenders, picks press/force/soft, slides, rotation, switches on screens |
| `Ball` | Physics ball, bounce shots (manual bounce in `FixedUpdate`), pickup state |
| `Goal` | Goal geometry and scoring trigger. Public consts `GoalHalfW`, `GoalHeight` |
| `AimGuide` | Billboard ring in the goal plane showing the shot target |
| `CameraRig` | Two views (`PlayerPrefs LacrosseCamMode`: 0 broadcast, 1 behind player). `ToWorld(stick)` converts stick input to world movement for the current view; `Athlete.HumanControl` uses it |
| `Controls` | All input in one place: sticks, buttons, keyboard/mouse, menu and team-size actions |
| `Mats`, `Sfx` | Cached materials; generated sound effects |
| `MainMenu` | IMGUI menu: Play Now (3v3-6v6), Practice, Quit |
| `Editor/LacrosseMenu` | Menu items to open and play; `Editor/InputFocusFix` keeps input focus in the Game view |

## Key data
- Field: `TeamSize` 3-6 (`PlayerPrefs LacrosseTeamSize`), `HalfWid = 19 + (n-3)*2.5`, `HalfLen = 32 + (n-3)*2`, `GoalZ = HalfLen - 7`, `ArchR = 9.5`.
- Athletes: field players are indices `0..TeamSize-1`; goalie is index `TeamSize` (`isGoalie`). Team 0 is human blue.
- Shot flow: right stick -> wind-up/charge -> release -> aim window (`shotTarget` u,v) -> `FireShot` (error, power, range) -> `Throw` (release delay) -> `ThrowNow`. Bounce shots go through `ThrowBounce`.
- Goalie save: `GoalieForecast` simulates the ball to the goalie plane; stick goes to the predicted point with noise and delay; catch radius depends on side.
- Screens: `Athlete.screening / IsScreen / Screened`; bots use `AiScreenWork`.
- Practice: `PlayerPrefs LacrossePractice`.

## Adding art (plan and field preview)
Primitives stay as the fallback. To replace a part with an authored model, load it from `Resources/` or an `AssetReference` in `FieldBuilder` / `Athlete` model-building code and fall back to the primitive if missing. Keep colliders and the Athlete/Ball scripts unchanged. Materials go through `Mats`.

## Unity 6 notes
`FindAnyObjectByType`, `rb.linearVelocity`, `PhysicsMaterial`. New Input System only. URP.

## Authored field player preview (art branch)

`Assets/Art/Runtime/BasePlayerFieldPreview.cs` installs a persistent visual-only driver that finds the runtime-built `LacrosseMatch`, reads its field athletes, and loads `Resources/Art/BasePlayer_v1_1` after creation. It validates bind markers/skin and hides only known legacy body renderers once the model is valid. The goalie is unchanged. LateUpdate uses existing solved glove/leg proxy transforms; the stick rig, pocket, gameplay root, colliders and all gameplay scripts remain untouched. Original body renderers are restored on opt-out or driver removal. Set `LacrosseAuthoredPlayerPreview` PlayerPrefs to 0 to disable this experiment. See [ArtSource/README.md](ArtSource/README.md) for testing and future work.

## Optional field-player helmet preview

`Assets/Art/Runtime/FieldPlayerHelmetPreview.cs` attaches the separate `Resources/Art/Helmet_v1_Fitted` static FBX to the authored player Head transform. Three bind-position markers from the existing player rig determine orientation, position and scale; all three are validated before enabling equipment. Six named render groups use cached URP-compatible `Mats` colors. The body FBX is unchanged. The equipped helmet conceals the authored ear renderers (restored when unequipped); missing or incompatible helmet resources keep the authored head visible. `LacrosseHelmetPreview` (PlayerPrefs, default 1) enables/disables the helmet independently of `LacrosseAuthoredPlayerPreview`. Goalies, stick and gameplay remain unchanged.
