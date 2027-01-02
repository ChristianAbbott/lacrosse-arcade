# Changelog

Newest first. Add a line for every change that affects play, code structure or art.

## 2027-01-01 · Woodland mowing bands and player ring clarity (ChatGPT, local review)
- Brightened V4 turf, restored stronger mowing stripes and limited blade depth under player indicators at gameplay heights. No sprite, gameplay or geometry changes. Offline checks passed. Unity shader compilation and live camera verification pending.

## 2027-01-02 (tidier menus, untested in Unity)
- The menus are shorter and closer together. The main menu has five rows instead of nine: PLAY, TEAM & PLAYER, PRACTICE & TUTORIAL, SETTINGS & CONTROLS, QUIT.
- Related pages are now tabs, turned with L1 / R1, the Tab key or a click. PLAY: quick game, season, online. TEAM & PLAYER: player, team, gear, profiles. SETTINGS: game, camera & sound, controls (the same in the pause menu).
- Rows are smaller, with the name on the left and the value on the right. The explanation is right under the list. BACK is a button in the corner instead of a row in every list.
- Quick game: team size is one row, and START GAME is on top. The size you pick is remembered.
- Gear: six groups of about the same length. Gloves go with elbow pads, shorts and socks with cleats, and the stick's strings have their own group. Saved colors do not change.
- The color mixer has its five buttons side by side. The controls are a two-column list.

## 2027-01-01 · Woodland Grass V4 soft turf (ChatGPT, local review)
- Replaced high-frequency pitch noise with filtered directional grass texture. Reduced isolated highlights at gameplay distances and made the surface grain respond to the same breeze, compression and sweep as the blades. No changes to gameplay, field dimensions, geometry counts or pressure updates.
- Updated offline camera renders and the pressure fixture to check the effect at player distance. Standalone art compile and 3v3–6v6 tests passed. Unity shader import, on-device appearance and GPU cost still need verification.

## 2027-01-01 · Woodland Grass V4 fullness refinement (ChatGPT; owner-approved, Unity testing pending)
- Owner found initial grass spiky. Curved, narrower blades and a dense, low-height near-camera carpet replace the upright triangles. The base layer uses 96 blades/m², the high-detail layer 1,000 blades/m², with its smaller tiles and 5–10 m fade to constrain submissions. Deeper turf base and soft tip shade variation blend the two layers. Tile visibility only recalculates after meaningful camera translation, without moving the camera. Ground pressure, field dimensions, layout, props and gameplay preserved.
- Updated standalone geometry, pressure and 16-bit mesh tests pass for 3v3–6v6. Both runtime profiles are exported for the actual Blender preview. Unity shader compilation and real GPU profiling remain pending.

## 2027-01-01 · Woodland Grass V4 (ChatGPT; local review, Unity testing pending)
- Short blade layers with shared deterministic meshes, softened mowing stripes, patch colour, root-to-tip shading and subtle wind. Camera-distance fade and tile culling retain a low-cost base layer and a close detail layer. Existing field geometry, markings, woodland scenery, props, night lighting and gameplay stay intact.
- Denser pressure map with time-smoothed directional, grounded sole sweeps and sparse active-cell recovery; no colliders or gameplay changes. No sweep from an airborne or teleported foot.
- Style 4 is the new local default; style 3/2 and a low-density V4 switch remain available. Standalone pressure/geometry tests pass all pitch sizes, offline art C# compiles with Unity references and gameplay interface stubs. Real Unity and laptop profiling pending. Preview is a Blender render based on actual generated geometry and contact samples, not a screenshot.

## 2027-01-01 · His body stays in one piece on L2
- Running sideways in the stance, the hips went along with the legs but the chest did not. With the ball the waist came up to 12.6 cm off the hips (1.7 in a normal run), and the jersey stuck out beside the shorts.
- The upper body now sits on the hips wherever they go. Legs, hips, chest and head each turn a little less than the one below, and the turn is shared over the whole back, so the hem follows the shorts. Eyes and stick stay where they were. The waist is now at most 2.3 cm off, also in quick cuts.
- `FieldPlayerLocomotion.Untwist` keeps the waist on the hips in shots, checks and everything else it mixes. Face-offs and scoops keep their own poses; the jersey covers the waist there.
- For ChatGPT to know about, at Christian's request: `FieldPlayerLocomotion` (`HipsWithLegs`, `ChestWithLegs`, `WaistSlack`, `CurveBack`). No clip changed. Checked outside Unity by running the real pose code on the real model and drawing it; not yet opened in Unity or played.

## 2027-01-01 · Running without the stick, and picking it up by hand
- Christian saw a man without his stick run with his arms hanging still. Now they swing: each arm goes with the opposite leg, elbows bent, hand up to his chin in front and back past his hip, bigger in a sprint, and the shoulders turn a little with them. Standing, they hang loose. The swing is read off the legs, so it always fits his step.
- The stick used to jump into his hands from 1.1 m away. Now he steps up to it, bends down (the scoop's body, lower), closes one hand round the shaft where it lies and brings it up into his carry, where the other hand joins. The stick does not move before his hand is on it. On the run he keeps about three quarters of his speed. Bots and lefties do the same.
- **Small changes in feel:** it takes about 0.4 s from starting to bend until the stick is his, and he can't take a ball for another 0.4 s while the head comes up. Push away from the stick early in the bend and he leaves it. A knocked-out stick now lands with its head pointing more or less away from him.
- New `AthleteGrab.cs`, `StickGrab.cs` and `FieldPlayerFreeArms.cs`; `BasePlayerFieldPreview.Arm.Swing`. For ChatGPT to know about, at Christian's request. No clip changed. Tested outside Unity with the real pose, arm and pickup code (4,000 pickups from random spots and speeds); not yet opened in Unity or played.

## 2027-01-01 · Calmer cradle, and the ball bounces off things round the field
- Christian found the cradle too fast. It is now 20% slower (`CradlePace` in `AthleteCarryShoot.cs`), running, shuffling and standing. It no longer stays locked to one cradle a stride.
- Fix: the cradle change gave `Athlete` two constants called `CradlePace`, which stopped the game compiling. The goalie's own is now `CradleBeat`, with the same value.
- A ball thrown off the field used to vanish. The bleachers, scorer's table, snack bar, light poles, trees and meadow are now solid to it (new `Surroundings.cs`), and it is only brought back 16 m past the lines instead of 5. Matches still whistle it dead at the line. Not yet opened in Unity or played.

## 2027-01-01 · Heads that look around
- Christian saw everybody run down the field with a stiff head, all looking the same way. They did: off the ball a head turned 15 degrees at most, and not at all to a ball beside or behind him. Now every field player picks for himself, at his own moment: where he is running, the ball, the man he covers, a teammate, the cage or the open field. Each has his own habits. When the ball changes hands they notice one after another.
- A head turns at most 68 degrees from the chest (a real neck gets to about 80), eases in and out, and the neck turns with it. A look over the shoulder lasts a second at most, then he looks where he runs. It stops short of his own stick, so a man sprinting with one hand on the stick looks to his other side.
- A man about to catch watches the ball, and so does anyone close to a loose one. A defender in his stance near the carrier watches him. Shots, checks, scoops and face-offs keep their own heads, and goalies are unchanged.
- New `HeadLook.cs`; the old glances are out of `AthleticMotion` and `RunStyle`. Looks only. For ChatGPT to know about, at Christian's request. No clip changed. Tested outside Unity with the real pose code, clips and player model; not yet opened in Unity or played.

## 2027-01-01 · Hands that really hold the stick
- Christian saw hands leaving the stick. The gloves were on the shaft, but where a stick was out of reach the arm was drawn up to twice its length, with the wrist folded back over 100 degrees. Now field players' arms keep their own length: a hand slides along the shaft to where the arm reaches it, the shoulder gives up to 7.5 cm, the glove turns about the shaft so the hand goes on from the forearm, and the elbow swings to keep the wrist straight. In the hardest checks and at the very end of a standing shot an arm still grows 8 to 15% for a few frames.
- All field player moves: carrying, sprinting, shots, passes, scoops, defense and face-offs, both hands. The stick, the ball and every timing are where they were. Goalies keep their own arms.
- Jump shot: on the step after the landing the knee goes straight ahead and no longer swings outward.
- `BasePlayerFieldPreview.Arm` and `FieldPlayerLocomotion.Jump`. For ChatGPT to know about, at Christian's request. No clip changed. Tested outside Unity with the real arm code, gloves and stick in 59 moves; not yet opened in Unity or played.

## 2027-01-01 · Jump shot: the landing foot stays where it lands
- Christian saw the foot slide as he came down. It did: it was carried along with his body, and the run picked up half a step out. Now he reaches out for the grass, the foot stays where it first touches while he goes over it, then lifts as the free leg comes through for the next step. Jumping off a foot he already stands on no longer drags it either.
- His legs stay in one piece all the way through: every bone keeps its own length, the knees bend forward and the feet stay on the shins. As soon as he lands, the free knee drives through and that foot takes the next step.
- `FieldPlayerLocomotion.Jump` and new numbers in `JumpShotPose.cs`. Looks only. Tested outside Unity, right- and left-handed, standing and up to 9 m/s.

## 2027-01-01 · A jump shot with the whole body in it
- From Christian's footage: he plants the foot on his bottom hand's side (left for a righty), drives the other knee up and turns side-on to the cage, leaning away from it. Then the hips come round first, the chest whips after them, the free leg kicks out behind and he folds over toward the cage. He lands on the foot he left from and runs on. Before, his legs just kept running in the air under a turning chest. A lefty is the mirror image.
- **Two small changes in feel:** he stays on the planted foot for 0.1 s before he leaves the grass (the jump still takes 0.6 s and is as high), and the ball leaves 0.3 s after the button at the soonest, from about 0.1, so he has time to turn. The latest is still 0.46 s. He always turns all the way, but power still comes from how long you wound up.
- New `JumpShotPose.cs` (the poses) and `FieldPlayerLocomotion.Jump`. For ChatGPT to know about, at Christian's request. No clip changed. Tested outside Unity only, with the real pose code and player model; not yet opened in Unity or played.

## 2027-01-01 · The follow camera eases back

- After you turn the view with the right stick, CAMERA FOLLOWS THE PLAY now takes over again gradually (1.2 s wait, then 1.5 s to full strength) instead of at once. Unity playtest pending.

## 2027-01-01 · No more dragging feet on L2
- Moving sideways in the stance (L2, offense and defense, bots too) he slid one foot along the grass: at 5.3 m/s the foot that was down glided at 88% of his speed. His legs are too short to shuffle that fast. Past 2.2 m/s his hips now open and his legs run the way he goes, in real steps, while chest and stick stay where they were. In a check of the clip the foot that is down slides about 20%. Shorter steps when he goes slower.
- The side-to-side shuffle steps remain for starting, stopping and small moves. In a quick cut he stays in his stride, and straight back he backpedals as before.
- Speeds and controls are unchanged. The L3 side run uses the same legs and is still the fastest.
- For ChatGPT to know about, at Christian's request: `FieldPlayerLocomotion` (`StrideFrom`, `ShortStride`, `StanceBounce`). No clip changed. Tested outside Unity only; not yet opened in Unity or played.

## 2027-01-01 · Defenders no longer shake in the shuffle
- **The real cause of the twitch (you and the bots):** on defense the hips, chest and stick replayed a small shuffle move up to 6.5 times a second while the legs stepped far slower. Now they rock at most 1.8 times a second, about as often as both feet have stepped, and gently once he is moving at pace. In a side shuffle the hips turn at about 26 degrees a second on average, from 305, and the stick head moves at 0.7 m/s, from 3.4.
- The drop step (hips swinging out and back) needs him to really give ground: 2.5 m/s, more back than sideways, and at most once every 1.6 s or so. It played from 1.5 m/s and again after 0.45 s.
- A bump no longer makes him change the way he is stepping.
- Only `DefensePoser` changed. Looks only: speeds, checks and blocks are the same. Tested outside Unity with the real pose code and clips, before against after. Not yet opened in Unity or played.

## 2027-01-01 · White team color
- **TEAM COLOR** and **RIVAL COLOR** now offer WHITE. Gear and stick colors already had it. A white team's goalie wears white too, only a touch darker, where other goalies are clearly darker than their team.
- Made by Claude at Christian's request, in `TeamSetup` and one line of `ToonPlayerModel` (for ChatGPT to know about). `NetGame.Version` is now 7, so both online players need this update. Not yet opened in Unity or played.

## 2026-12-31 · Players on defense no longer twitch
- **Legs (you and the bots):** in the shuffle the feet snapped from shoulder width to nearly a split and back about three times a second, under a still upper body. Now he takes about 3.5 steps a second instead of 6, his feet stay 0.44 to 0.84 m apart (0.45 to 0.98 before), and they move about half as fast. The price: the foot on the grass glides with him a little more. Your speed has not changed.
- **Bot defenders:** right on a limit they flipped between running and the stance, or started and stopped, up to ten times a second. Now they settle, let their man drift half a metre, then slide all the way, and keep running or shuffling until it is clearly time to change. The same goes for going out to the carrier and for the side run.
- The pace in the defensive stance no longer jumps from 5.3 to 7.8 m/s at one angle; it builds up. A thumb resting on the slow shuffle's limit no longer flips between slow and fast.
- New `FootworkAi.cs`. `ShuffleFeet` has new numbers only.
- Tested outside Unity only: the real foot code and the new bot steps were run in a small simulation, before against after. Not yet opened in Unity or played. Bots may give a little more room; watch how easy they are to beat.

## 2027-01-01 · Straighter running back, and a real face-off crouch
- **Running:** the hips now lean along with the chest and the back is one even curve. Before, the hips stayed upright while only the chest leaned, and the lower back was bent inward on purpose, so his seat stuck out. It shows on every run, with and without the ball, and also in the stance, shots and checks. His stride, head, arms and stick are where they were.
- **Face-off:** from Christian's photo (Notre Dame and Duke): hips tipped over and a little higher, a rounded back, and the back foot closer under him with the knee bent. Helmets, hands and sticks have not moved, so the gap between the two men is the same.
- Made by Claude at Christian's request, in `FieldPlayerLocomotion.Posture`. The clip files have not changed. Goalies look as before.
- Tested outside Unity only: the real pose code was run on the player model and drawn in Blender for running, carrying, shots, scoops, checks and the whole face-off. Not yet opened in Unity or played.

## 2026-12-30 · A true-to-life goal, and a net that moves
- **The goal** is built from Christian's three photos: round orange pipes with mitred corners, a flat dark base that runs back to one point, and a white net laced to the pipes that sags down to that point, with a cord down each back edge. The slanted orange rails, the bar across the front and the narrow back are gone. The mouth (2.4 m square), the depth (2.3 m) and the posts the ball hits are the same as before.
- **The net moves:** a goal pushes it back by up to half a metre, it ripples and then swings to rest over about 3 seconds. Harder shots go deeper, and it gives less close to the pipes. A ball that hits it from outside dents it too. It also moves in replays, in slow motion, and on a guest's screen online.
- **A goal stays in:** the ball sinks into the net and drops instead of bouncing back out. From outside it bounces off the net as before. Behind the goal the net is a little narrower, because it now ends in a point.
- New `GoalNet.cs` (frame, net and movement) and `GoalNet.shader`. `FieldBuilder` keeps only what the ball hits, `Ball.IntoNet` is the catch, `Replay.ClipRate` is new. `NetGame.Version` stays as it is.
- For ChatGPT to know about: `GoalNet.shader` is a new file in `Assets/Art/Resources/Art`, by Claude at Christian's request. It uses `StadiumNight.hlsl` for the night game. No other art file changed.
- Tested outside Unity only: the code compiles against Unity's own library, the net ran at 12 to 144 frames a second with shots into it and past it, and the real shaders drew it in a browser by day and night. The catch in the real physics, replays, online and the frame rate have not been tried in Unity.

## 2026-12-30 · Night game under the lights
- **FIELD: DAY GAME / NIGHT GAME** in PLAY NOW, and in SETTINGS in the main menu and the pause menu, where it changes at once. It is saved, and counts for every mode. Day is still the default and looks exactly as before.
- At night: four light towers at the corners, a moon, stars and moonlit clouds, light that fades into the trees, and a lit snack bar with bulbs along the roof. Each player throws four shadows, one per tower, which turn as he moves round the field.
- Looks only. Nothing about play changes. Online, everyone sees the field they picked themselves, so `NetGame.Version` stays as it is.
- Trees within 6.5 m of a tower are hidden at night so they do not cover the lamps.
- For ChatGPT to know about, all by Claude at Christian's request: new `StadiumNight.cs`, `StadiumNight.hlsl` and `StadiumGlow.shader`; `WoodlandFieldPreview` owns the night; `WoodlandSurface`, `WoodlandSky`, `LaxToon` and `GearToon` have a night branch that is off while `_StadiumNight.x` is 0.
- Tested outside Unity only: the field code ran and switched day, night and back, and the real shaders drew it in a browser, where the day picture came out the same to the pixel. Not yet opened in Unity or played, and the frame rate at night is not measured.

## 2026-12-30 · Team & Player: color everything, names on jerseys, skin tones, three saved players
- **Profiles:** three saved players. Every change saves at once in the one in use. Copy one over another, or start one over. A look saved before this is profile 1.
- **Preview:** the stick stands a little farther out, so it no longer runs into the player.
- **Names:** type any team name and last name (12 letters), or pick the letters with a controller. The team name and number are on the front of the jersey, the last name and number on the back. Every player has a number and a last name, not only yours.
- **Skin:** eight tones, or mix one. Teammates and opponents get different tones; a team keeps its players from game to game.
- **Colors:** up to three on helmet, gloves and cleats, two on elbow pads, shoulders, collar and lettering on the jersey, and every part of the stick: head, shaft, each shooting string, sidewall string, mesh, grip tape and butt end. A piece without a color of its own goes along with the main one, as before.
- **Mixer:** red, green and blue sliders, a color square for the mouse, a hex number, the colors already on the player, copy and paste, and an eyedropper that takes the color of any piece of the player or stick.
- Your mixed team color counts as the nearest listed one for season opponents, and a rival whose color is too close to yours gets another.
- Online: guests see the host's typed names and mixed colors. `NetGame.Version` is 6, so everyone needs this build. Guests' own looks are still not sent.
- For ChatGPT to know about, all by Claude: `ToonPlayerModel` (`Kit`, `RowOn`, jersey lettering in uv1), `LaxToon.shader` (`_Print`), `PlayerPreview`, `StickFitPreview.Painted`; new `JerseyPrint` and `StickPaint`. No model file changed.
- Tested outside Unity only: the menus ran with a scripted keyboard, mouse and controller, and the shader logic was drawn on the real models in a browser. Not yet opened in Unity, played, or tried online.

## 2026-12-30 · A stronger follow camera

- CAMERA FOLLOWS THE PLAY turns sooner and faster (up to 140 degrees a second, was 80), keeps the ball closer to the middle, and comes back 1.2 s after you use the right stick (was 2 s).
- With it on, a held left stick keeps you running the same way while the view turns. Unity playtest pending.

## 2026-12-30 · No more little spins when a defender changes direction
- A drop step (hips swinging 50 to 70 degrees out and back) played on every change of side, and whenever he turned quickly with his man. It now plays only when he gives ground.
- Leaving the stance, a player could swing round to the way he was heading before it and run that way for a moment. His heading now stays with him while he shuffles. This reaches bots most, since they drop in and out of the stance.
- In the stance the body now always turns the short way.
- Compiles against Unity's own library; not yet played.

## 2026-12-27 · A defender no longer twitches up on the carrier
- Bumping into the ball carrier stopped and started him many times a second, and each time he flipped between the run and the shuffle, his feet jumping up to 38 cm in one frame.
- Within 2.2 m of the carrier it now takes real speed (5.5 m/s ahead, was 3.6) to break into a run, whichever he is doing he keeps at it for at least .35 s, and his feet come across over .16 s instead of jumping. All in `FieldPlayerLocomotion` (for ChatGPT to know about).
- Tested by steering the player at the carrier in scripted matches: foot snaps near him went from about 1 frame in 130 to 1 in 800. Not yet played by a person.

## 2026-12-27 · Three speeds for defenders, and steps that match them better
- In the stance on defense: tilt the stick part of the way for a slow shuffle (2.8 m/s), all the way for a fast shuffle (5.3 m/s, was 5.9), and click L3 for a side run: legs go the way he runs, eyes and stick stay on his man. The side run is a sprint (up to about 7 m/s) and drains the same tank. Squeezing L2 always starts in the shuffle.
- On the keyboard Ctrl has the fast shuffle, and holding Space makes it a side run. There is no slow shuffle without a stick.
- Bot defenders side run when the carrier gets moving, with more than half a tank or so.
- Shuffle steps are about a fifth longer and about 6 a second, so the foot on the grass slides less.
- Offense's shuffle speed is unchanged. For ChatGPT to know about: `FieldPlayerLocomotion` runs the run cycle when `Athlete.SideRunning`.
- Tested in Windows builds with a scripted player, and with bot games. Not yet played by a person, and online was not tested.

## 2026-12-27 · Side shuffle: one foot always on the grass
- Playtest: the last version galloped, because both feet left the grass together. Now his feet take turns going sideways: the front foot reaches and lands, then the back foot closes up. No hop, he stays low and level, about 5 steps a second.
- His legs are short for his pace, so the foot on the grass glides with him: about 80% of his speed at a full shuffle, much less when he eases along. Speeds are unchanged.
- Kept: feet that never touch, the outside foot that plants and pushes when he cuts back, and the dust.
- Backpedalling, a foot now waits for the other one to land unless he has left it far behind.
- Tested in Windows builds with a scripted player, and with bot games. Not yet played by a person, and online was not tested.

## 2026-12-27 · Side shuffle: slower steps with weight, and feet that never touch
- Going sideways he takes about 4 to 5 steps a second instead of 6. The front foot pushes off, the back foot follows right behind it, he travels low with both off the grass, and lands front foot first. His knees and chest give as he lands, with a small puff of dust where the back foot bites.
- His feet stay about shoulder width apart (0.33 to 0.88 m in every shuffle and cut filmed; they came within 0.25 m before, a shoe's width): one in the air goes round the other, and no foot goes further out than his leg reaches. Backpedal steps are slower too.
- Cutting back or stopping hard, his outside foot stabs down, holds, and pushes him the other way, with the dust there.
- Offense's side shuffle is back to 5.9 m/s (5.3 with the ball), from 6.6. The quick cut back is unchanged. Defenders move as fast as before. Looks only, apart from that speed.
- For ChatGPT to know about: `FieldPlayerLocomotion.Shuffle` drops his hips and puffs the dust (`LandSink`, `LandFold`). No clip changed.
- Tested in Windows builds with a scripted player, and with bot games. Not yet played by a person, and online was not tested.

## 2026-12-27 · Player movement: passes, defensive stance, wind-up, shuffle
- **Passing:** after the ball leaves, the top hand pushes the head out after it and the bottom hand pulls the butt end back to the other hip, then the stick comes back to the carry. It used the end of the shot before, which swings the stick right across him and folded his arms together.
- **Defensive stance:** a slight squat with the chest up and the feet wide. His feet take real steps that match his pace, any way he goes: a foot on the grass stays put until he picks it up. Running ahead out of the stance is still a run. Before, running legs turned sideways under a square chest, 30% too quick.
- **Wind-up on the run:** hips and shoulders turn together. The shoulders never turn more than about 42 degrees from the hips (up to 99 before); past that the hips come round.
- **Offense shuffle:** backward he takes real steps instead of moving his feet in place. The side shuffle has a little hop in it, is quicker (6.6 m/s, 5.9 with the ball; was 5.9 and 5.3) and cuts back harder.
- In the stance he keeps only a quarter of the whole-body lean into a cut, which pushed a planted foot into the grass.
- For ChatGPT to know about, changed on Christian's say: `FieldPlayerLocomotion` (`Shuffle`, `Untwist`; `DefendSideStepQuick` is gone) and `CarryShootV41` (`Mix.pass`, `PassFinish`). No clip changed. In the stance the feet no longer come from the shuffle clips.
- Tested in Windows builds with a scripted player, both hands, at 60 and 30 fps, and with bot games. In the stance a foot slid 0 to 0.45 m in all over 4 to 11 m of travel; his forearms stay 0.22 m or more apart through a pass (0.08 to 0.11 before). Not yet played by a person, and online was not tested.

## 2026-12-27 · Goalie: real steps, and a squat before the shot
- He steps instead of gliding. A foot on the grass stays put while he moves over it, then he picks it up and puts it down ahead: the foot on the side he is going to goes first, the other closes up without crossing or touching. Quicker, longer steps when he hurries, small tidy-up steps when he stops, and his feet turn with him one at a time. Going for a save he steps to where the save clip wants his feet.
- When a shot is being wound up within 22 m he steps a little wider and sinks into a small squat with his chest forward, and comes out of it into the save.
- Looks only, apart from the squat taking his stick 0.13 m down with him. For ChatGPT to know about: `GoalieBodyV1.Walk` bends his legs to the feet, `BasePlayerFieldPreview` calls it, `GoalieSaveV1` has a new `Saving` flag. No clip changed.
- Tested in Windows builds: 300 practice shots each, before against after, 21% and 18% went in; 180 more with the squat, 23%; loose balls 39 of 40, passes to him 25 of 25. A foot on the grass slid 6 to 7 cm in all while he moved 2 to 2.5 m. Not yet played by a person, and online was not tested.

## 2026-12-27 · Goalie: the stick meets the ball, and shots bounce off his body
- He holds his ground, then drives the stick so it gets to the ball as the ball gets there, and gives with it on the catch. Before, the stick jumped most of the way as soon as the shot left and waited there. The head of the stick now has a top speed and weight: too far away or read too late, he does not get there.
- New save positions: hands, shaft and body change with where the shot goes, over the whole goal. He sinks deeper into his knees for a low one, comes up on his toes for one under the bar, and lays the shaft flatter down low instead of poking the butt end at his mask.
- Shots come off his body where it is drawn: helmet, chest, arms, legs and feet, each with its own bounce, and a hard one rocks him back. Before, only a narrow post in the middle of him stopped a ball. The rebound is live, and it can go in.
- Two small changes in art files, for ChatGPT to know about: `GoalieBodyV1.Report` tells the game where his body is drawn, and `BasePlayerFieldPreview` calls it last. No clip changed.
- Tested in Windows builds: 240 shots from 6 to 13 m, old against new, went in 9% and 17% (most of the extra ones off his body or into the corners); bot games 12% (160 shots) and 11% (170 shots); 30, 60 and 144 fps play alike; he picked up 39 of 40 loose balls in his crease. Not yet played by a person, and online was not tested.

## 2026-12-27 · Passing and catching: thrown at the stick, caught in the head, keeper arcs
- A pass is a small throwing motion now: short coil, release, short follow-through toward the man. It leaves about 0.2 s after the button.
- It is thrown at the head of the receiver's stick. He opens his chest to it, reaches and gives with it. He only has it if the ball reaches the head of his stick; the ball no longer jumps into the stick from up to 1.8 m away.
- Defenders' sticks have to get to the ball too. Bots get a hand on fewer passes than you do.
- The keeper tosses an arc over a rider in the way.
- While he reaches for a pass he stays upright (no lean into a cut), so the stick is drawn where the ball meets it.
- A reaching stick keeps clear of where his helmet is really drawn, and the passer now aims a little further out and ahead of the face. A held reach moves smoothly, and bots do not change hands while going for a ball.
- Tested in Windows builds with bot games at a fixed 60 frames a second: ball to pocket at the catch 1.81 m before, 0.27 m after; 95% of passes caught by their man before, 96% after; stick in the drawn helmet or chest while throwing 58% of passes before, 15% after. **Still wrong:** at 20% of catches (none before) the stick still touches the helmet or chest, up to 20 cm, and a stick can still jump in one frame now and then. Not yet played by a person.

## 2026-12-26 · Playtest fixes: high deflections, breeze, penalty box, off-ball run
- A deflected or loose ball now tops out about 5 m up and falls all the way down. It used to be put straight on the grass the moment it went above 12 m.
- The woods are quieter and the wind is a slow breeze instead of gusts. The birds and woodpecker are as loud as before.
- In the penalty box a player stands tall, the stick in one hand by his hip. Released, he runs on from the box (a bot by himself, you by steering him) instead of appearing on the field.
- Without the ball, attackers run exactly like defenders. The two-hand stick-up carry is gone.

## 2026-12-27 · Practice: play defense at the other end
- Free practice has a bot and your own goalie at the other end. Run over midfield and he gets the ball; stand between him and the cage and he goes: split, roll and face dodges, toe drags and shots. He uses the bot difficulty from Settings.
- The rep ends when you win the ball, push him out or into the crease, he misses, is saved or scores, or after 14 s. He lines up again by himself. Stops, saves and goals against are counted.
- Run back over midfield and the ball is yours for shooting. The tutorial and the skills course have not changed.
- Tested in a Windows build with a scripted player: 40 reps against a defender who checks and 20 against one who stands still, plus stick knockdowns, leaving at midfield, restart, tutorial, course and a bot game. Fixed on the way: every rep ended at once after one crease stop, and he got stuck behind the cage. Not yet played by a person.

## 2026-12-26 · Woodland V3 visual pass (ChatGPT)
- Original baked cloud panorama, softer turf palette, finer grass shading, forest palette and daylight haze. Reuses existing woodland tree geometry, lines, goals and community props.
- Animated heel/toe-driven grass pressure with wind, directional bend, short recovery and distance-culled tiles. Fixed-size 256×256 texture at up to 24 Hz replaces the V2 per-vertex foot loop. Visual only; no gameplay scripts, collision, or field size changes.
- V2 aesthetic remains selectable via PlayerPrefs `LacrosseWoodlandStyle=2`. Standalone pressure tests passed 3v3–6v6; offline art C# compilation passed with interface stubs. Unity shader import, playtest and performance profiling pending.

## 2026-12-26 · Two halves, woods sounds, footsteps that follow your pace
- A game is two halves, 3:00 each by default (settings: 2 x 1:30, 2 x 3:00, 2 x 4:00). Halftime sounds the buzzer, pauses 4 s and restarts with a face-off. Penalty time carries over. Teams keep their ends. First to 7 still wins early, and a tie after the second half is sudden death.
- The crowd is gone (murmur, "ooh" and cheer). The woods play instead: wind in the leaves, birds and a woodpecker, in games and on the practice field.
- Footsteps are quiet when walking and louder the faster you run.
- Online version 5.
- Tested in a Windows build with bot games. Not yet played by a person; online not tested.

## 2026-12-26 · New sounds, picked by Crispy
- Every sound is replaced, and there are many new ones: catch, scoop, net, post, bounce, keeper touch, dodge, grunt, knockdown, dropped stick, end buzzer, menu sounds, menu music, and a small crowd that murmurs, goes "ooh" at a shot and cheers a goal.
- Two whistles: a quick tweet-tweet for penalties and broken rules (shot clock, over and back, in the crease, face-off violation), and one long blow for everything else. Passes and shots sound different.
- Footsteps play as each foot you see lands on the grass, quieter for players farther from yours. The knockdown sound waits until the body reaches the grass.
- The clips are files now (`Resources/Sounds`), made by the recipes in `ArtSource/Sounds`. Online version 4: everybody needs the same version.
- Tested in a Windows build with scripted hits and bot games. Not yet played by a person; online not tested.

## 2026-12-26 · Woodland field: athlete-scale community props
- Expanded the bleachers, scorer’s table, chair and snack bar to suit the 2.12 m stylized athlete. The seats and footrests use short-leg-aware heights; equal midfield spacing and the opposite-side table are preserved.
- Expanded only the nearby tree setbacks; camera occlusion bounds continue to follow the actual enlarged meshes. No gameplay changes or additional colliders. Unity live scale review pending.

## 2026-12-26 · No more giant circle in the grass, and arms stay out of the body under pressure
- Fixed: a huge faint circle in the grass that followed your player. The flat ground cast shadows on itself, and the shading changed at a set distance from the camera. The ground, lines and meadow no longer cast shadows (players, goals and trees still do). The grass is a touch brighter and even.
- A carrier with a defender in his face, or a check coming in, keeps his normal cradle and turns his chest up to 34 degrees away from it, while his legs keep running where he is going. Before, the stick jumped to an old pose that pushed the arm through his chest. L2 still turns him all the way.
- The turn is only for show: what his body shields from a check has not changed.
- Tested in Unity, before against after, running, sprinting and standing with a defender ahead, left and right: the nearest elbow to the middle of his chest went from 4 cm to 27 cm or more. Two bot games each way ran without errors and with similar numbers. Not yet played by a person; online not tested.

## 2026-12-26 - Losing the ball or your stick costs you
- A player who has the ball knocked out can't pick it up again for 2.5 s, and a knocked-out stick can't be picked up for 2 s. A player who was put down waits 1 s after getting up. Same for people and CPU, and double-team strips.
- An opponent in that wait no longer slows your scoop.
- CPU-only games: the player who lost the ball got it back 3 of 33 times (9 of 25 before), and a dropped stick took 2.0 s to get back (0.9 s before). Not yet played by a person.

## 2026-12-26 · Scooping at a sprint works
- Fixed: a sprinting player never got his stick to a ground ball. The one-handed sprint carry restarted the blend into the scoop every frame, so the head stayed up. Now the off hand goes to the bottom of the stick and he scoops as usual.
- A sprinter keeps his full sprint while the stick goes down (the 15% scoop slowdown is for the run only). Once he has the ball he sprints at the usual carrier speed.
- Tested in Unity with scripted sprints at still and rolling balls, and with screenshots. Not yet played by a person.

## 2026-12-26 · Woodland field: community add-ons V1
- Added three equally spaced, centered aluminum bleachers on one sideline, a folding scorer’s table and chair directly opposite at midfield, and a small cedar snack bar off one end.
- The manual flip-card scorekeeper reads the existing match score and flips changed digits on goals; no scoring rules or gameplay state changed. Local tree setbacks and camera occlusion protection preserve the cozy scene and play visibility.
- Runtime-only art meshes use the existing Woodland shader, no colliders. Unity live camera and performance checks are pending.

## 2026-12-26 · Camera: sees the cage while you wind up, and can follow the play
- Winding up a shot swings the view round until the cage is in it, also from the side or behind the cage. It stays through the shot, then goes back to where you had it. Quick sticks do not move it.
- A stick held since the shot keeps you running the same way while the view goes back.
- New setting CAMERA FOLLOWS THE PLAY, off by default, in every view: the camera turns by itself, at most 80 degrees a second, toward the ball, or toward the cage while you have it. The right stick still works and pauses it for 2 s.
- The sidearm is always a pull back to his stick side as seen on the screen. It was mirrored with the view turned back toward your own end, so also for the second team online.
- Tested in Unity in the behind-player and wide views: shots from the front, wing, side and behind the cage, and one-minute games with the setting on and off. With it on the ball was on screen 98% of the time behind the player (67% off) and 74% in the wide view (63% off), and the view never turned back and forth. Not yet played by a person; online and solo not tested.

## 2026-12-26 · Playtest notes: rings, restarts, arc-pass calls, 3 minute games
- The middle game length is 3:00 (was 2:30) and is the default.
- Replays last 5 s: they reach back far enough to show how the goal or penalty came about, and the replay camera stands back while the players, or the scorer and the ball, are apart.
- Fixed: winding up while backing away, pushing the stick the other way now turns him round instead of keeping him going backwards.
- Calling for the ball: L1 with the pass button, or a light squeeze of R2, asks for the arc pass. An arc call is answered even with a defender in the lane.
- The wide cyan disc under a player setting a screen (L1 while a teammate has the ball) is now a thin white ring.
- Each person's player has a small ring in his own colour underneath (cyan solo, a colour each online). Whoever has the ball has a wider yellow ring.
- The ball's trail and the sprint wind are shorter and plainer, like speed lines. The two curls round the ball are gone.
- Dead balls: the other team, you included, cannot come within 4.6 m (5 yards) of the ball until it is picked up.
- After a penalty or an over-and-back the ball starts 3 m past the midline, facing the cage, with the other team set in front of it. Everybody holds his spot for 1.2 s. New files `MatchRestarts.cs`, `PlayerRings.cs`.

## 2026-12-26 · Goalie: real stick contact, live rebounds, cradle to clear
- The ball is no longer pulled to the keeper. A shot is caught only when it goes into the mouth of his moving stick; it then settles the last bit into the mesh. The rim, shaft, gloves, back of the net and his body knock it away, and that rebound is live. Before, the ball jumped up to 1.7 m to his pocket.
- His body is as wide as he looks (it used to reach 12 cm further out on each side).
- To make up for the lost magnet he reads shots better and gets more of the way there on his first step.
- Loose balls: he puts the stick down in front of a slow ball in or just outside his crease and pushes through it (about 0.3 s).
- After a catch he brings the stick up, rocks it in a two-hand cradle, winds up and throws as the head comes through.
- Passes back to him are played without the misread he has on shots.
- Tested in Unity. Bot games: 39 goals from 325 shots over 30 games (12%), against 22 from 212 (10%) with the old keeper. Far shots are mostly caught, close ones mostly blocked. 30, 60 and 144 fps play alike. Not yet played by a person, and online was not tested.

## 2026-12-26 · Friends' playtest: faster shots, passes that get through, bots that shoot from anywhere
- Shooting is quicker: a full wind-up takes 0.36 s (was 0.6) and the ball is away 0.1 to 0.18 s after you let go. A full shot from pull to release went from 1.03 to 0.58 s, a short pull from 0.45 to 0.30 s. There is still a wind-up to poke, lift or slap at.
- Shooting no longer slows you: a shot on the run or straight out of a dodge keeps that speed (up to 8.5 m/s) for 0.6 s.
- Quick stick: flick (or click) while the pass is still coming and he shoots it the moment he catches it. Quick sticks are harder (23 m/s) and the keeper is late to one straight off a pass across the cage.
- Fixed: a quick shot on the run went about half a metre beside the spot you picked, because he ran on while the stick came through. It goes at the spot now.
- The arching pass is as quick as a normal pass and bows 1.5 to 2.5 m over the straight line, enough to clear the sticks in between: a 20 m one takes 0.9 s (was 2.8).
- A pass now goes by a defender whose stick is down. A raised stick in the lane catches or knocks down about two in three, a squared-up stance with the pass right in front of him about one in three. One try per pass, and bots need a moment to get the stick up.
- Bots on both teams shoot from all over: in close, from inside the arch and for two, winding up from range, and they shoot passes out of the air in front of the cage.
- Looks: without the ball a sprint is one-handed at once, on offense and defense. On offense any other run is two hands with the stick up beside the helmet, ready for a pass.
- Online: everybody needs the new build (room version 3).
- Tested in Unity with scripted plays and bot games. Not yet played by a person.

## 2026-12-25 · Goalie: hands on the stick, nothing passes through his body
- Both gloves are closed round the shaft all the time, as on field players. In the old build a hand came up to 20 cm off it in a save; now it stays within about 2 cm. The low glove slides along the shaft to where that arm holds it best.
- `GoalieBodyV1` (art) fits his body to the stick after the save pose: the chest leans to reach while his head stays up, helmet and chest keep clear of the stick, elbows bend round him, crossed arms pass over and under, and his knees bend so his feet stand on the grass instead of sinking into it.
- The stick itself goes round his mask on the way to a save as well as on the way back. For a low shot it lies at an angle (`Steepest`), so the butt end no longer comes up through his mask, and he keeps to the side he picked. The ready stance holds it a little farther in front.
- Tested in Unity with 23 kinds of save, left- and right-handed, and with a catch, hold and clear. The stick still brushes the helmet in about 2% of frames and crossing forearms touch in 2 to 3%, for a frame or a few in the fastest reaches. Saves with a left-handed keeper on the same 924 shots: 74.5%, from 72%. Not yet played in a match.

## 2026-12-25 · Playtest round two: cancel, L3 sprint, open while winding up
- R3 cancels a shot in the wind-up (Circle still does). It does not switch hands mid wind-up, and L3 no longer switches hands.
- Sprint is a click of L3: it lasts until the left stick is let go or L3 is clicked again. Cross is the move only, and acts on the press. Keyboard is as before.
- A player winding up is more open: check strip chance +0.15, shielded only from well round the far side, body hits count 1 m/s harder and knock down 1.3 times as often.
- The yellow disc under the player you control is gone. The arrow over his head stays.

## 2026-12-25 · Athletic Motion V1 (field players)
- Added weight transfer, torso counter-rotation, restrained helmet follow-through, contextual head turns and elbow clearance to V7 field players. The live grip and foot targets, contact timing, goalie rig and gameplay scripts are unchanged. See ART_DIRECTION.md for the comparison toggle and Unity checks. Offline checks only, Unity playtest pending.

## 2026-12-25 · Goalie saves: low and off-stick side (from the online playtest)
- New save: low on the off-stick side. He steps out, drops his hips and folds over the ball with the stick head on the grass. It used to share the stick-side clip.
- He steps toward every shot 0.07 to 0.16 s after it is let go, with the stick on its way, and corrects when he has read it (0.19 to 0.39 s, as before). Until now most shots from 8 to 9 m were past him before he moved at all. Bounce shots are read as before.
- The stick drops faster than it moves any other way (`DropDrive`).
- After a low catch he keeps the ball down for a moment, and he brings the stick back in front of his mask, not through it.
- Tested in Unity with 924 shots from 8 to 9 m at 24 and 29 m/s, aimed all over the goal. Saves at the wide off side with a left-handed keeper: low 11% to 33%, hip high 14% to 42%. The whole grid: 55% to 72%. Not yet played in a match.

## 2026-12-25 · Playtest fixes: aiming on the run, check stamina, ground balls
- Once you wind up a shot the left stick only aims. You keep running your line; let go of the stick to plant.
- Every stick check now uses a quarter of the sprint bar, hit or miss, and you can't check with less than that.
- Ground balls: running into a loose ball no longer kicks it ahead of you, you can scoop one that is still moving or right beside you, and the scoop predicts bounces. The stick still has to be over the ball.

## 2026-12-25 · Keyboard and mouse, jump shot button, online replays
- Keyboard and mouse: your player now faces the way he runs instead of the mouse pointer, and the move keys swing smoothly between directions.
- Mouse shooting: point at the cage, hold left click and let go. The shot goes where the pointer is (just inside the pipes at most) and W A S D keeps moving you.
- New keys close to W A S D: **Shift** is L1 (V still works); hold it and tap W A S D for stick moves and checks; **Z / C** turn the camera; **F** also fakes. Shift no longer dashes (Space does), and C is no longer the stance key (Ctrl is).
- Controller: **R1 (or Triangle)** in a wind-up is the jump shot, so you can aim and pull back at the same time. Cross still works.
- Online games now have slow-mo replays of goals and penalties. Only the host can skip one. Everybody needs the new build.

## 2026-12-25 · Online multiplayer, first playtest version
- The main menu has PLAY ONLINE: type a name, then host a game or join a friend by address. In the room everybody picks a side, yours or the rival's, and the host sets 3v3 to 6v6 and starts. Bots fill the empty places.
- Everybody controls one player and can switch to a free bot on his team. Passing to a bot takes control along unless "stay off ball" is on; a pass to a person doesn't. People on the same team take turns at the face-off, and two people can take a draw against each other.
- You can join a game that is already on, change sides from the pause menu, and leave; a bot takes over. The pause menu does not stop an online game. After the game: rematch, or back to the room.
- The host's computer runs the game and costs nothing. Friends elsewhere need a way in, such as a free playit.gg tunnel (see `ONLINE.md`).
- No replays and no season online. The penalties, difficulty and game length are the host's.
- New menu item **Lacrosse -> Build For Friends (Windows)** makes the build to send.
- New package: Netcode for GameObjects 2.14.
- Tested with up to three copies of the Windows build playing together on one computer, driven by a scripted controller: both sides, 3v3 and 4v4, joining a game that is on, changing sides, a goal, results, rematch, back to the room, leaving, the host quitting. With 120 to 180 ms of added round trip and 3% loss each way, guests saw players within 0.13 m of where the host had them 99% of the time. About 35 KB a second to each guest. An offline game and a bot game ran without errors. Not yet tried over the real internet or with real people.

## 2026-12-25 · Scoop falling balls, shots out of dodges, aim that can miss
- A loose ball can be scooped while it is still falling, not only once it lies on the grass: the stick reaches down to anything below 0.9 m and comes up a little to meet it. Above that it is caught as before. The wait after a ball is knocked loose is 0.2 s (was 0.7).
- About one scoop in twelve is bobbled: the ball is pushed on the way you were going, you hop, a "!" shakes over your head, an "uh-oh" sounds and your own player also gets "BOBBLED IT!". Same for bots. Never for the player a dead ball was given to.
- Full wind-up takes 0.6 s (was 0.72) and a full-power shot leaves at 33 m/s (was 31).
- For 0.9 s after a dodge the shot comes straight off it: pull the right stick back (L1 may still be down), or tap Cross again to jump and shoot toward the cage. The leap turns toward the cage.
- Dodges burst less (split and face 9.5 m/s, was 12; roll 8, was 9), and within 28 m in front of the cage a dodge goes no farther than 65 degrees off the line to it.
- The aim goes past the frame: about 0.4 m outside each post and 0.5 m over the bar, so a shot can miss.
- The harder the wind-up, the more the aim ring shakes (up to about 0.22 m); the ball goes where the ring is when it leaves.

## 2026-12-25 · Hip-to-back curvature refinement
- Refined the visual back curve after Christian’s gameplay recording: the lower back follows hip flexion and the upper back rounds more distinctly, rather than the two intermediate joints bowing equally. All existing motion, equipment attachment and gameplay remain intact. Offline art compilation and curve checks passed; Unity visual review pending.

## 2026-12-25 · Ground ball scoops (Ground Ball Scoop V4)
- Field players now scoop ground balls with ChatGPT's approved V4 animations: running and stationary (set, slow or a dead ball). An opponent on him changes nothing: V4 also has a contested clip, but it is not used, by Christian's say. He scoops with the hand he has on top right now, R3 changes included, and a lefty is the exact mirror. A scoop never switches hands; an R3 press during one counts right after it. Both hands stay on the shaft, and he comes up into the cradle of that hand.
- No more magnet: the ball stays on the grass until the stick head touches it, then rolls from the lip into the pocket. A ball that is gone when he gets there means an empty stick. It used to jump to any player within 1.4 m.
- A ball that was just knocked loose can't be caught out of the air for 0.7 s, so more of them come down and are fought for. One that hops above 0.9 m can still be caught. Goalies pick up as before.
- You keep steering at 85% speed while he scoops, and your path bends up to 1.4 m/s to line the head up. A throw waits until the ball is seated (at most about a quarter second).
- Bots run past a ground ball on their stick side instead of standing on it.
- On the run the feet keep the live stride, with steps 40% shorter while he is bent low and the knees always pointing forward. At full length the legs did the splits; the clip's own footwork shows when he is set or slow. The body no longer leans with acceleration during a scoop, which put the stick in the ground.
- His back rounds when he bends for the ball: the hips tip forward, the back curves and the shoulders come over it. It used to tip flat like a board, because the art has one stiff joint from waist to neck. The player model now gets extra joints along the back when it loads (`ToonPlayerModel`), used only by the scoop (`FieldPlayerLocomotion.RoundBack`). Head, hands and stick stay where V4 has them.
- Tested in Unity 6000.7 in a separate copy: 74 scripted scoops, 37 per hand, both animations in both hands, with and without an opponent on him, set, jogging, sprinting, off to the side, rolling balls, dead balls, R3 during a scoop and a ball taken away. All passed: the head was at most 0.22 m from the ball when he got it, the stick never went below the turf and lefty and righty matched within 3 cm. In bot games every ground ball a field player won was a scoop. The only Console error was the known one from the Unity editor's own search. Not yet played with a controller.
- New files: AthleteScoop.cs, ScoopMotion.cs.

## 2026-12-25 · Lob to your man, fairer slashing, pushing into the crease
- The lob (L1 + pass, or a light R2) now goes to the teammate you aim nearest to, however far across the field (it stopped at 24 m and landed where you aimed, often well short of him). It climbs about 6 to 7 m, so nobody can stick it on the way up.
- After a lob your new player runs under it by himself. Let the left stick go and push it again to take over.
- Slashing from behind is only called when your stick really reaches him. A swing from behind that would have drawn the flag and never gets there is just a miss.
- Within 6.5 m of a goal a defender who drives into the carrier shoves him along, so he can be pushed over the crease line. The keeper no longer holds him out, and a foot on the line counts. A dodge slips the shove. Practice shows "IN THE CREASE".

## 2026-12-25 · Smoother movement, cradle, camera and goalie
- Shuffling backwards with the ball keeps the normal cradle going. It used to freeze, because the cradle kept time with a stride that stands still in a back-pedal.
- While you shuffle with the ball the camera leans gently toward the cage: up to 16 degrees behind the player, 7 in the wide view. You face that way a little too in the behind-player view. The right stick still turns the camera, and the view you set comes back when you let go of L2. No lean when you are looking away from the cage.
- Everyone runs his own way: stride, lean, shoulder swing, bounce and first foot differ from player to player and drift a little, and players without the ball glance at it as they run. Bots without the ball run up to 9% slower than full pace, each by a different amount; sprints, the shuffle and the ball carrier are not slowed.
- Turning is a hair slower: 540 degrees a second standing (was 650) and 310 at full speed (was 360). The body itself never comes round faster than 420, except on shots, throws and dodges. Nobody winds right round when the other way is nearly as short, and a bot that starts running laps around his spot shortens his steps and turns onto it.
- The goalie's stick gathers speed and slows into its spot, his lean and drop ease in and out, he turns more softly, and he glides between spots instead of stopping and starting. He reads shots a touch sooner (0.19 to 0.39 s, was 0.2 to 0.42) to make up for the softer stick.
- A caught ball travels into the pocket instead of jumping there, for goalies and field players, and the goalie's stick goes to meet it. Looks only: what counts as a catch is unchanged.
- Tested in Unity 6000.7 in a separate copy, before against after: bot games had about 28 full circles in 150 s (45 before), the fastest usual body turn is 420 degrees a second (about 1230 before) and players fall into step less. The biggest step the ball takes in one frame after a goalie catch is 0.29 m on average (0.72 before). Over 1200 test shots the goalie caught 910 and let in 225 (931 and 204 before), so he is a shade easier to beat. The cradle never stops in the shuffle, the camera lean works in the wide, behind-player and solo views, and solo with replays ran as before. The only Console error was the known one from the Unity editor's own search. Tested again with the crease pushes and big hits below merged in: same numbers for both (R1 knocked down 29 of 60, Cross 21 of 60; 33 and 18 without this change). Not yet played by hand.
- New file: RunStyle.cs. The V7 running clips are unchanged.

## 2026-12-25 · Crease pushes, recoil and knockdowns you can see
- A carrier who is hit or leaned on over the crease line loses the ball: whistle, other team's ball just outside. On his own feet the line still stops him. A man knocked in walks back out.
- Why the ragdoll was never seen: bot carriers sidestepped practically every body check (they rolled for it every frame), R1 could never knock anyone down, and a tap of Cross at a full sprint only did it about one time in six. Now a bot gets one read per lunge (15 to 50% by skill), R1 thrown on the run is a body check too, and a knockdown starts at a hit of 8.5 m/s (25%) and is certain from 14 (was 9.5 at 12%, and 80% at 19). Into the shielded side it is 70% as likely (was 50%).
- Recoil: a body check that leaves him standing knocks him back and folds him 22 to 42 degrees (was 16 to 24, with next to no movement), harder for a harder hit. A stick check that only touches rocks him a little.
- An orange and white burst shows how hard a body check landed. The bot sim counts hits, knockdowns and crease pushes.
- Tested in Unity 6000.7 in a separate copy: 60 scripted body checks (knockdowns, recoil), walking, leaning and hitting a carrier at the crease, and three bot games. No errors or warnings from the game; the one Console error is the Unity editor's own search code, as before. Bots themselves rarely throw body checks (about one every other game).
- New file: AthleteCrease.cs.

## 2026-12-25 · Solo play and slow-mo replays
- PLAY AS on the Play Now and Season screens: the team (as before) or one player. Solo locks you to your own player for the whole game with a closer camera behind him. Circle and passes never switch you. While you sit out a penalty the camera follows the ball and the bots take any face-off.
- Goals and penalties are shown again in slow motion from the side while everyone waits, for 4 to 5 seconds. Clocks stand still. Cross skips it, and SLOW-MO REPLAYS in Settings turns them off.
- With replays on, a goal goes cheer, replay, face-off, and a foul plays out for 0.7 s after the whistle before the replay and the walk to the box. With replays off both waits are as they were.

## 2026-12-25 · Arcing pass, dead balls and cuts
- The lob now arcs: about 4 to 4.5 m high instead of about 3 m. It is easier to get (R2 up to three quarters) and L1 + any pass button always lobs.
- On a whistle the team without the ball hustles back and picks up its men goal-side, instead of standing still.
- The bot with the ball passes to you when you stand open. A bot that finds you cuts on through, and off-ball bots take turns cutting in front of or behind the cage. A carrier with nothing on moves the ball after about 3 s.
- Tested in Unity 6000.7 in a separate copy with bot games, forced lobs (8 of 10 caught by the target) and a forced out of bounds. Not yet played with a controller.

## 2026-12-25 · Ball, stick and sprint feel
- The stick and the ball have a small cel shade that matches the players: three light steps, a hard glint and a dark outline. The strings have no outline. Your gear colours still apply.
- The ball stretches with its speed, squashes on a catch, a bounce or a hit, and rides a little loose in the pocket (3 cm at most).
- Passes and shots pull a wind trail with two thin curls. The stick head leaves a short arc of wind on a throw.
- Sprinting kicks up a dust cloud at each step and streaks of wind slide past the player. The defender chasing one-handed gets them too.
- Sprint strides are up to 28% longer, so the feet turn over slower at the same speed, and the side-to-side sway of hips, back and chest is cut by 65%. Done in code on the V7 clips; the clips are unchanged. The carry layer above the hips keeps its own sway.
- Looks only: ball physics, passing, catching, speed and stamina are unchanged.
- Fixed: the approved stick meshes are stored inside out, so they were lit from the wrong side. They are turned the right way when loaded; the files are unchanged.
- Tested in Unity 6000.7 in a separate copy: both camera modes and four minutes of a bot game. No errors or warnings from the game; the one Console error is the Unity editor's own search code, as before.
- New files: BallFeel.cs, StickSwoosh.cs, SprintWind.cs, GearLook.cs, GearToon.shader, GearOutline.shader.

## 2026-12-25 · Passing strength, open men, checks and double teams
- R2 pass strength: a light press lobs a slow, high ball where you aim; half way is the normal pass; all the way zips it to the man. Square and right click stay the normal pass.
- Bots work to get open: a covered player looks all around his spot and runs to it. The carrier feeds a teammate who has a clearly better shot, and gets rid of it under a double team.
- Bot defense reads the game. An even game: meet the carrier about 12 m out. Behind, late or against a tired carrier: press out and deny the outlets. Ahead, or with no help behind: sit in. Long wind-ups are still closed down.
- On a fast break the bots run back, a goal-side defender slows the ball and the others find a man.
- Dodging no longer makes the stick untouchable: a check lands if the stick is showing on the checker's side. Bot defenders poke at a stick left out in a dodge.
- A missed stick check costs 12% of the sprint tank.
- A check that knocks the ball out shows a star in the checker's colour with a ring of sound (GREAT CHECK!); a check that only touches shows a small white tick.
- Double teams: with two opponents on the carrier, checks are more likely to get the ball, shielding does not help, and driving into the pair can knock it out.

## 2026-12-25 · Cradles, shuffle feet and the two-point line
- The L2 shuffle with the ball keeps the upright cradle by the helmet, with a defender on you too. Protecting the stick works the same; only the stick pose changed.
- A defender sprinting after the carrier holds the stick in the one-handed sprint cradle.
- A defender moving sideways steps 30% quicker, so his feet keep up and drag less.
- The two-point arch is farther out: 13.5 m from the goal (was 9.5 m).

## 2026-12-25 · Faceoff V1 in the game (tested in Unity)
- The two players on the draw use the authored faceoff clips: ready, down, set, clamp, scrum, winner's rake and rise, loser's recovery. They replace the old procedural lean, which is kept only for when the art files are missing.
- They line up staggered, as the art was staged (0.756 m to the side and 1.064 m back from the ball each), so the helmets stay apart.
- Body, hands and stick follow the faceoff stages. The clamp lands on the button press, the two heads meet edge to edge over the ball, and the scrum pushes them toward whoever is losing it. The ball sits under the winning head and leaves with the rake.
- A bot's clamp does not show until you have pressed, so it can't be used as a cue.
- After the draw, running takes over the legs first and then the upper body. Picking up the ball, checking or dodging takes over faster. Movement never waits for the animation.
- While he gets up the crouch keeps facing the way he drew, and his head comes back quicker when the other helmet is near, so a quick turn does not swing one helmet through the other.
- Both players draw right-handed, because the pair was authored that way. A lefty goes back to left when he gets up.
- Controls, timing, violations, who wins and the ball's speed and direction off the rake are unchanged.
- Fixed: since the last shot change the ball you see had been drawn at full size. It is back to the approved half size. The physics ball never changed.
- Tested in Unity 6000.7: ten draw situations in each camera mode and a 400-second bot game with six faceoffs, three won by each team. No errors or warnings from the game; the one Console error is the Unity editor's own search window code, as before. Helmets stay about 0.5 m apart through the draw. When a bot rakes the ball across the other player, the helmets can still brush for about a tenth of a second as they get up.
- New files: FaceoffMotion.cs, AthleteFaceoff.cs.

## 2026-12-25 · Defender motion V1 in the game (tested in Unity)
- Field players without the ball use the 15 authored defense clips on defense: guard, close-out, shuffle, hip-opening drop steps, stick raise and hold, bump, poke, lift, both slaps and the trailing check. Bots use them too.
- New defense controls: L1 alone raises the stick, and L1 with a right-stick flick throws a check. Up pokes, down lifts, left and right slap that way. One check per flick. R1 bumps, or throws the trailing check when you chase the carrier from behind. L2 can be held through all of it.
- While L1 is held on defense the right stick no longer turns the camera. Let go of L1 to look around again. Offense uses of L1 and the right stick are unchanged.
- Winning the ball in the middle of a flick does not start a shot or a dodge. The right stick has to come back to the middle first.
- Strip odds, reach, cooldown and fouls are the same for every check.
- The authored shuffle covers 0.43 m a step, so it plays at slow speed. Faster than about 3 m/s the hips open and the legs run or backpedal, with the chest still on the carrier.
- Slow defensive steps turn to whatever way he is moving, so the planted foot stays planted in every direction.
- The two compile warnings from SetOffense.cs are cleared (marked to keep its stored data, no change in play).
- The tutorial has two new steps (stick up, checks). The goalie holds the ball for them. The menu control lists, on-screen hints and loading tips cover the new controls.
- Tested in Unity 6000.7 for both hands and both cameras: all checks, 120 sets of reversals and full 5v5 bot games, with no errors or warnings from the game. Still open: on some sprint strides the shaft dips up to 2 cm into the helmet under the chin, as it did before.

## 2026-12-25 · Shot charge, aim target and release (not yet run in Unity)
- A full wind-up takes 0.72 s (was 0.9 s).
- The aim ring shrinks as you charge; a full wind-up is the most precise. Quick sticks stay fairly tight up close. No more penalty for a full charge.
- The ball you see flows out of the pocket over 0.12 s instead of jumping to the release spot.

## 2026-12-24 · Faceoff motion V1 for visual review

- Added seven in-place faceoff poses/clip ranges, editable Blender master, exporter and optional 60 Hz pose reader with clamp/rake contact markers. Two-player staggered staging and visual transition toward existing running animation demonstrated in Blender. No helmet overlaps in the 223-frame staged check; exact stick-head contact needs Unity tuning. Standalone sampler passed 2,070 pose checks.
- No changes to gameplay, controls, ball physics, colliders, draw result or live pose drivers. Claude integration and Unity playtesting pending.

- Tucked the hidden upper shorts into the jersey for deep crouches; updated authored Blender mesh and runtime art adapter.

## 2026-12-24 · Defender motion V1 for review

- Added 15 in-place field defender clips, an editable Blender scene, exporter and optional pose reader. Includes the defensive L1 raise, hold and recovery, shuffle and hip turns, bump, poke, lift, both slap directions and a trailing check.
- Preview only. Gameplay, input, stick collision and the live animation drivers are unchanged. Blender and standalone sampling checks completed. Unity review pending.
- Approved defense control plan recorded in ART_DIRECTION.md and ROADMAP.md: L1 sticks up, L1 + directional right-stick flick checks, L2 stance can overlap, R1 bump, right stick alone turns the camera. Claude will connect these to gameplay and validate in Unity.

## 2026-12-24 · Knockdowns match the new speeds (not yet run in Unity)
- A knockdown now starts at a hit of 9.5 m/s (was 14), so a sprinting check can flatten someone; hardest hit 19 (was 24).
- Sprint speed carries for 0.4 s after letting go, so a tap check out of a sprint hits at that speed.

## 2026-12-24 · Sprint tuning (not yet run in Unity)
- Sprint reaches top speed in 0.9 s (was 2 s); a full tank lasts 3 s (was 4.5 s). Refill and the gassed penalty are unchanged.
- No more speed burst on a tap: a body check is thrown at the speed you already have. Dodges are unchanged.

## 2026-12-24 · V4.1 cradles and shots (tested in Unity: 26 practice shots and a full 5v5 game)
- Cradles from the approved V4.1 Blender file: regular when standing or slow, high at medium speed (2.2 to 5.2 m/s), regular at a full run, one hand only while the sprint button is down. The moving cradles keep time with the feet, and the ball stays still in the pocket.
- Shots from V4.1: one with the feet set, one on the run, blended by speed. The body now winds up and turns with the stick, and the ball leaves the pocket on frame 52. Charge time, aim window, shot power and the quick stick are unchanged; a quick stick plays the last part of the motion.
- You are no longer planted while you aim. You keep running the way you were going and the left stick places the shot. Let go of the left stick to stop and shoot planted.
- A shot on the run misses by a little more than a planted one, by the existing rule for shooting while moving.
- Overhand shots leave from the stick head, about 0.8 m farther forward and 0.4 m lower than before. With a defender right in front of you the ball leaves from as far along that reach as there is room for.
- Passes, dodges, checks, protecting, sidearm and between-the-legs keep their own motions.
- With a defender on you the stick head starts where the ball left and swings back onto the motion. Changing hands no longer skips the cradle half a cycle.
- Tested in a separate copy: every V4.1 shot left on frame 52, no grip drift, no ball drift while carrying, no compile errors or warnings. The one Console error comes from the Unity editor's own search window code.
- Known: the older protect and dodge poses put the bottom forearm into the body, so it can still show for a moment as he comes out of them.
- New files: AthleteCarryShoot.cs, CarryShootV41.cs, CarryShootV41.json, ExportCarryShootV41.py.

## 2026-12-24 · Sprint and stamina (not yet run in Unity)
- Hold Cross (Space / Shift) to sprint: a little faster at once, up to 32% faster after 2 s. A full tank lasts 4.5 s and fills in 7 s.
- Run it dry and you are gassed for 3 s: 60% speed, no sprint, a purple light blinking over your head and feet. Sprint again from 30%.
- A quick tap still dodges to the side or back with the ball, and body checks without it. A straight-ahead tap no longer bursts.
- Bots sprint and tire too. A stamina bar shows under your player.
- Cradle by pace: regular when still or running fast, high at a middling pace, one-handed while sprinting.
- New file: AthleteSprint.cs.

## 2026-12-24 · New art connected to play (not yet run in Unity)
- Carrying uses the approved motion studies: two-hand cradle, one-hand cradle above 6 m/s, the feeding position when about standing still.
- Shots and passes: charged and quick shots wind up, release on the same frame the ball leaves and follow through; passes set in the feed position. Sidearm, between-the-legs, checks, dodges, protect and sticks up keep their own poses. Ball release and timing are unchanged.
- Goalie: new high and hip saves from set, stick side and off side. Low, five-hole, bounce and low-to-high saves as before; the high ones now start at 1.45 m and hip saves cover 0.75 to 1.45 m.
- The closed gloves stay on the hands when a body is bent by a hit or leans into a cut; a thrown body shows its open gloves.
- The free hand leaves and returns to the stick over 0.18 s, and the stick head is where the ball leaves from at the moment of a pass or shot.
- New file: AthleteMotion.cs.

## Bots run a real offense, stage 2 (tested in a headless copy of the game, not yet in Unity)
- New playbook, `SetOffense.cs`: 8 set plays, a patient and an attacking one each for 3v3, 4v4, 5v5 and 6v6. Bots spread to their spots, swing the ball, run the cuts and screens in order, then shoot, dodge or set up again. Under 7.5 s on the shot clock they go to the cage. The HUD shows the play name.
- Bots play behind the cage: the man at X carries around the side and feeds cutters. Defenders wait for him in front of the cage, don't slide to him, and nobody shoots at the back of the net.
- Bot carriers step around their man before a pass, throw only when the lane is open, find a free man in front, and no longer shoot into a defender's body.
- Defenders play the receiver while a pass is in the air instead of all chasing the ball.
- Fixed: when two players could take the same ball, whoever the engine updated first always won it, which favored one team. The closer player (or the man the pass is for) now gets it.
- Fixed: a ball lying in or against the net where nobody can reach it goes to the keeper after 2.5 s.
- Stats: new row for set plays started and finished.

## 2026-12-24 · Playtest art and movement (Unity review pending)

- Replaced the loading background and added a transparent logo and progress textures. Loading logic, bottom panel and tips are unchanged.
- Added V7 forward cycles with a narrower knee track and distance-driven sprint at 7.8 m/s. V6 shuffle, ready stance and prior version options remain available.
- Fitted closed field gloves to the stick and included five approved stick motion references. Added stick-side and off-side variants for high saves from set and hip saves without renumbering V1. Claude still needs to wire shot, carry and goalie selection to gameplay. No gameplay scripts changed.

## Four compile warnings cleared (2026-12-24, not yet run in Unity)
- HudMarkers and the goalie save poses are marked to keep their stored data. One line each, including one in an art file (GoalieSaveV1.cs), no change in play.

## Bounce shots beatable again, softer dust (2026-12-24, not yet run in Unity)
- The goalie drops his stick for a bounce shot 0.22 to 0.26 s after release (was a fixed 0.2), picked per shot, so corner bounce shots go in more often.
- The plant dust is flatter and see-through, and its three compile warnings are fixed.

## Smoother movement (2026-12-23, not yet run in Unity)
- Players cut faster and keep more speed doing it: a half turn at full speed takes about 0.4 s (was about 0.5 s) and a 90 degree cut slows you less.
- The body leans into turns and drive-offs, the upper body dips as a foot plants on a hard cut, and a little dust kicks up. Visual only.
- Defenders in the stance turn faster to match (you 300 and 170 degrees a second, bots 240 to 480).
- A dodge or dash pressed up to a quarter second before it is ready now fires as soon as it is.
- New file: FootDust.cs. No art files changed. A longer sprint stride is still to do (art).

## Goalie drops his stick for bounce shots (2026-12-23, not yet run in Unity)
- On a bounce shot the goalie's stick starts down to the grass a moment after the release, in front of his feet, before he has read which way the ball comes up. It used to wait for the full read, so on most bounce shots the ball was past him with the stick still upright. His body and ChatGPT's bounce clip start with the stick. He reads the side as late as before.
- Bounce shots are easier to save than they were, most of all medium-speed ones. Hard ones into a corner still usually beat him.

## Hits that land, and the goalie's stick (2026-12-23, not yet run in Unity)
- Every body check now shows. A check into the carrier's shielded side used to do nothing to him; now he is shoved and folds at the waist, his head whips after it, and the checker bounces off. He still keeps the ball.
- Hard checks put players down much more often, and the chance grows with the speed of the hit: about 1 in 4 for a full-speed check on a standing carrier, about 6 in 10 when he is running at you. Half as likely into his shielded side. Before, only a near head-on hit could do it, about 1 time in 8.
- You can run into players without the ball: a shove, or a full hit if the ball is loose within 5 m.
- The goalie swings his stick to the shot: hands stay in front of him and the head goes down and out for a low ball, across for the off side, up for a high one. It lies along the grass instead of going into it. The pocket still ends on the same save target, so first-shot save rates stay about where they were.

## Goalie saves: body motion and recovery (2026-12-23, not yet run in Unity)
- Installed ChatGPT's Goalie Save Library V1: low, five-hole, bounce and low-to-high body motion. `PlayerPrefs LacrosseGoalieSavesV1 = 0` turns the clips off and keeps the old pose.
- New `AthleteGoalie.cs`: a save commits the goalie's body, down and sideways. Until he has recovered he is slower to go back up or back across for a new shot. A small save recovers faster than a full lunge; a catch fastest, a miss slowest; after full recovery there is no penalty.
- The same shot never counts against itself, however it bounces. `Ball.throwId` tells a rebound shot from a skip.
- The goalie stays within 45 degrees of square during a save (he used to turn sideways). Off-side catch reach is 1.1 (was 0.85) so first-shot save rates stay about where they were.
- After a catch or a whistle he brings the stick back in instead of freezing at full stretch.
- Handoff for ChatGPT: there is no clip for a high save from the ready stance, or for a hip-high save; those still use the old pose. Rise plays only when a high shot follows a low save.

## Loose-body big hits and flying sticks (not yet run in Unity)
- A player flattened by a big hit goes loose: thrown the way he was hit, he tumbles, slides and gets back to his feet, standing about when he could move again before. The harder the hit, the farther he goes (about 2.3 to 3.9 m; it was always about 3 m). How often hits knock players down, how long they are down and the ball coming loose are unchanged.
- On a yard sale the stick spins out of his hands, skips once and lies still a few steps away, then gets its ring. It lands farther off than before (4 to 6 m from the hit after a big one, about 3 m after a stick check) and cannot be picked up in the air.
- Smaller hits rock him off balance and he straightens up; he stays on his feet.
- The loose body is only what you see. It cannot push the ball, the goal or other players. Without the player model, the simple body tips over as before.
- New files: AthleteHits.cs, Tumble.cs, RagdollBody.cs, FlyingStick.cs. No art files changed.

## Fair bot games, stage 1 (run in Unity 2026-12-24)

- Fixed: Orange's sliding defender came in on the wrong side (between the carrier and the cage), and Orange's V-cut broke to the wrong side.
- Fixed: after over and back, the awarded player was always placed as if attacking Orange's way.
- Bot lane-picking now turns at the same rate at any frame rate or sim speed.
- Stats: a save or miss the other team picks up is no longer a turnover (own row). Bounce shots count as shots. Penalties are counted.

## Safe cleanup and tuning guide (2026-12-23, not yet run in Unity)
- Fixed: closing the game during a match made the next launch skip the main menu. "Skip the menu" now applies to one load only.
- Removed unused code and a build-list entry for a scene that is not in the project.
- New `TUNING.md`: where to change how the game feels. `ARCHITECTURE.md` now lists all the gameplay scripts.

## 2026-12-23 (loading screen; tested in Unity in every mode, 0 errors)
- New loading screen over every match start (Play Now, Season, Practice, Tutorial, Watch Bots, team size change), restart and rematch. The bar follows real progress: field, each player and each stick as they are dressed. Tips rotate and match the device in use. It fades into play.
- Fixed the flash of the original players and field: the art drivers only looked for a new match every 0.3 s, so the primitives were drawn first. They now dress a new match at once, behind the loading screen. The originals stay as the fallback if art is missing, fails, or takes over 12 s.
- Input, clocks and the face-off wait until the loading screen is gone.
- Background, logo, bar and tips can each be replaced in `Assets/Art/Resources/Art/Loading`. The current background is a placeholder. New file: LoadingScreen.cs.

## 2026-12-23 (field stick art V6)
- Owner-approved narrower channeled mesh pocket and three arched woven shooting strings now replace the baked field stick in the existing `StickFitV4.bytes` resource for matches and the gear preview. Same head/shaft bounds and pocket anchor; no gameplay code, goalie stick or ball changes. Blender and binary-format validation complete; live Unity import, appearance and performance review pending. Future cosmetic row selection and rear profile refinement remain planned.


## Smoother face dodge, toe drag and shoulder defend (2026-12-23, from play test, not yet played)

- Face dodge is one sweep over and back (0.46 s) with the shoulders turning along.
- Toe drag reaches out, drags low, pulls back up (0.75 s). Checks still miss for the same 0.55 s.
- L2 with the ball turns the off-stick shoulder into the nearest defender (up to 75 degrees, takes a moment).

## Stick moves and shot types (2026-12-23, not yet played in Unity)

- **Hold L1 with the ball, right stick = stick moves:** forward = face dodge, side = split dodge, back corner = roll dodge, straight back = toe drag. L1 + R3 within 9 m = between-the-legs shot. The camera does not turn while L1 is held with the ball. Keyboard: V + arrow keys, V + E.
- **Toe drag** pulls the ball back out of reach. A defender who swings and misses is beaten for 0.9 s. A fake can chain straight into a dodge.
- **L2 with the ball protects the stick:** body between the ball and the checker, slower, and no shooting until you let go. A check from the stick side still gets there.
- **Shot types:** pull back toward the stick side = sidearm (goes under raised sticks, slightly less power), Cross in the wind-up = jump shot (over sticks up close to you, but a hit in the air flattens you).
- On-screen hints now change with whether you have the ball. `Athlete.cs` is split into control, actions, AI and moves files.
- Handoff for ChatGPT (body motion): the stick poses for these are in `AthleteStick.cs`; the body needs matching clips. Timings are at the top of `AthleteMoves.cs`: face dodge 0.34 s, toe drag 0.55 s, jump 0.6 s with the ball leaving at 0.46 of it.

## Face-off contest (2026-12-23, not yet played in Unity)

- After the whistle: stop a sweeping marker closest to the middle of a bar to win the clamp; a close clamp becomes a 1.5 s mash; the winner aims the ball with the left stick. Replaces "press first".
- Only pressing before the whistle is a violation. You take the draw with the player you control.
- Feel numbers are at the top of `FaceOff.cs`.

## Yard sale off stick checks (2026-12-23)

- A landed stick check can knock the stick out of the carrier's hands (22%, 35% from a set stance). Big hits still can, as before.
- His own stick lies on the grass with a small pulsing ring; an edge arrow points to yours when it is off screen.
- He cannot be passed to, call for the ball, or pick up the ball until he has walked over his stick. A stick never lands in a crease.

## Controls and feel (2026-12-23)

- You stay on your player after a pass. Circle switches player without the ball; Square or R2 calls for it.
- Calling for the ball works more reliably (3 s window, narrower lane check, checked before the carrier's own plan).
- Bounce shot (hold L1 during a shot) now releases from the same spot as other shots and hops in front of the cage.
- Offensive L2 shuffle: stays squared to the cage, controlled pace, two-hand protective stick with the ball.
- Camera look-around eases in and out.
- Goalies stay upright and sit back on their heels, deeper when a shot is threatening.

## 2026-12-23 (goalie look)
- Goalies now use the v3 player and helmet with a new chest protector (`LaxGoalie_v1`, Blender collection `Goalie`, designed after ChatGPT's goalie V2) and ChatGPT's goalie stick V2. They wear your gear colours. PlayerPrefs `LacrosseGoaliePreview = 0` restores the old look.

## 2026-12-23 (player preview and gear colours)
- TEAM & PLAYER now shows the turning in-game player holding your stick. New GEAR COLORS screen: jersey, helmet, face mask, shorts, socks, gloves, elbow pads, cleats, stick head and stick shaft. Your team wears them in matches; rivals and goalies are unchanged. New: `Assets/Art/Runtime/PlayerPreview.cs`.

## 2026-12-23 (shared animation responsibilities)
- Added `ANIMATION_RESPONSIBILITIES.md` and linked it from `AGENTS.md` to route motion-authoring and gameplay-integration requests, coordinate handoffs and avoid duplicated work. Documentation only; no gameplay or asset changes.

## 2026-12-23 (new field player and helmet)
- New owner-approved field player and helmet (LaxPlayer_v3, LaxHelmet_v3), now the default look for field players. Goalies are unchanged.
- Flat cartoon shading with dark outlines (LaxToon.shader). Colors are in LaxPlayerPalette.json; shirt and shorts take the team color.
- Editable source: ArtSource/LaxPlayer_v3.blend. After a change, run ArtSource/ExportLaxPlayer.py inside Blender to update the game.
- New file: Assets/Art/Runtime/ToonPlayerModel.cs (merges the Blender parts at load). The earlier player and helmet stay in the project; set PlayerPrefs `LacrossePlayerModel` to 1 to see them.

## 2026-12-23 (fixes from the first bot-vs-bot run)
- Fixed: a bot could crash its own decision making when swinging the ball (NullReferenceException in PassTo).
- Fixed: the ball could stay in the net after a restart and keep counting goals.
- Shots and passes from field players aim from the new release point.
- Field players can no longer catch a fast shot out of the air; it has to hit them. Before this, many shots ended with a defender collecting them on the way to the cage.
- Bot-vs-bot stats now show where each shot ended up (goal, caught, keeper or pipe, wide or high, blocked or short).
- Fewer penalties: bots no longer lunge into a carrier's back, and only hits clearly from behind are called.

## 2026-12-23 (motions, dodges, face-offs, penalties, markers; compiles, not yet played)
- Stick motions: cradle, defensive positions, sticks up, pass target, catch give, check chop, wind-up, release and follow-through. Goalie leans, steps and drops to saves and winds up his clears.
- Dodges: with the ball, Cross sideways is a split dodge (switches hands), back is a roll dodge (spins, stick protected).
- Face-offs: press Cross / Space on the whistle; early is a violation. Replaces the popped ball.
- Penalties: illegal body check from behind (20 s) and slashing from behind (15 s), with man-up play; a goal by the other team ends them. Can be turned off in Settings.
- Marker over your player and edge arrows to you and the ball when off screen.
- New files: AthleteStick.cs, FaceOff.cs, HudMarkers.cs.

## 2026-12-22 (off-ball play, untested in Unity)
- Setting "After you pass": follow the ball (default) or stay off ball. Square / X calls for the ball; a bot carrier passes if the lane is open.

## 2026-12-22 (pause, stats, builds, season; untested in Unity)
- Pause menu (Options / Share / Esc / P): resume, restart, settings, controls, quit. Options no longer restarts a match instantly.
- Results screen with team stats and player of the game, then rematch or main menu.
- Controls screen. Player builds: balanced, speedster, shooter, defender.
- Season: five games, then a title game with three or more wins. New files: GameMenu.cs, MenuUi.cs, Season.cs.
- UI is deliberately plain; the owner will restyle it later.

## 2026-12-22 (menus, untested in Unity)
- Main menu: Play Now, Team & Player, Practice (free shoot / skills course), Tutorial, Settings, Quit.
- Team & Player: team name, team and rival colours, player name, number, stick hand.
- Settings: difficulty, game length, camera view, turn speed, invert, screen shake, volume. Camera moved here; bot vs bot is under Play Now.
- Skills course (timed, best time saved) and a skippable tutorial. New files: GameSettings.cs, Drill.cs.

## 2026-12-22 (camera and player switching, untested in Unity)
- You only switch players by pressing switch (control still follows your own passes). No more jumping to whoever is closer to the ball.
- The camera turns with the right stick in both views and stays where you leave it; no auto re-aim. Shot aim is flipped when the camera looks back the other way.

## 2026-12-17 (shuffle steering, untested in Unity)
- While shuffling on offense in the behind-player view, your body faces where the camera looks, so the right stick turns the camera (the same look-around as running) and you with it. The first attempt, which spun the body directly with the right stick, was removed.

## 2026-12-17 (shuffle rework, untested in Unity)
- Offense shuffle is free: no more turning to the nearest defender, you keep facing the cage and move any direction. Defensive stance is assisted instead of locked: the body turns toward the carrier at a limited rate, and bot defenders do the same, so a defender who is out of position can be beaten.

## 2026-12-17 (V6 defensive stance correction, untested in Unity)
- V6 run/sprint and fluid transitions plus grounded L2 ready pose. Fixed art-side zero-speed stance fallback that inherited rigid legacy forward lean; reduced shuffle torso lean to 9° while retaining timing and speed. Existing gameplay, including offensive shuffle, untouched. Blender validation only; live Unity test pending.

## 2026-12-17 (offense shuffle, untested in Unity)
- The shuffle (L2 / Ctrl) now works on offense, with or without the ball: you face the nearest defender, side-step and back-pedal, and passes still go where the left stick points. Shuffling with the ball moves at 85% of normal shuffle speed.

## 2026-12-17 (receiving passes, untested in Unity)
- Fixed: off-ball bots drifted back toward their home spots while a pass was in the air, so the receiver often walked away from the ball. Now `Ball.intended` records who a pass is for; he runs to the point on the flight he can reach, squares up to the ball and gets a slightly bigger catch reach (1.8 m, 2.7 m high). Other teammates hold their spots facing the ball, the passer cuts to the cage (give-and-go), and a receiver's cut ends when the pass is thrown. Off-ball players standing on a spot now turn to face the carrier.

## 2026-12-17 (one shared branch)
- Everything merged into `main`: offense AI, plays, bot-vs-bot sim, over-and-back, recoup, clears, shot clock rules, ball markers (Claude) plus approved art, helmet, V4 stick, Woodland Field and Run/Shuffle V2 locomotion preview (ChatGPT). Both agents now commit to `main` (see `AGENTS.md`).

## 2026-12-17 (ball markers, untested in Unity)
- New `BallMarker`: a stronger blob shadow under every loose ball, plus a yellow ground ring while the ball is above stick height (2.2 m). The ring grows with height (0.55 m to 1.6 m radius, full size at 8 m), shrinks on the way down and fades out at stick height.

## 2026-12-17 (shot clock and patience, untested in Unity)
- Shot clock resets only on pipe/goalie contact, saves, or a change of possession (not on every shot). Bots work the ball for 2-4 passes before shooting unless the clock is low or the look is wide open; tighter defensive sag. Sim table gains passes per possession.

## 2026-12-17 (rules and clear, untested in Unity)
- Over-and-back rule, 2 second recoup after dead balls (clocks held, bots give room), clear game (offense outlets/breakers/holders with mistakes, defense plans: pressure, drop, tight ride, deny the lane, slow reactions), carrier edge (dodges beat defenders for 0.6 s, less pressure slowdown, defender reaction lag). Sim stats now count clears completed/tried and over-and-backs.

## 2026-12-17 (sim)
- Bot-vs-bot simulation mode (branch `claude/offense-plays`, untested in Unity): main menu BOT vs BOT SIM, pick a team size. Both teams are bots, the camera follows the ball, + / - (or D-pad left/right) cycles 1x/2x/4x/8x. Plays 10 games back to back, then logs a per-game table and a run total (goals, shots, shooting %, saves, possessions and length, turnovers, shot-clock violations, play usage and shots within 6 s of a play) to the Console and to `sim_stats.txt` in the Unity persistent data folder. New `SimStats.cs`.
## 2026-12-17 (locomotion V2, untested in Unity)
- Updated field-player run and lateral defensive shuffle to the owner-approved faster, longer-stride V2 actions. Cadence uses measured athlete travel and a capped forward-dash run; V1 remains selectable. Gameplay unchanged; pending live Unity review.

## 2026-12-17 (locomotion art preview, untested in Unity)
- Baked the approved Blender Run V1 and Shuffle V1 body poses onto the existing field-player rig, with mirrored lateral shuffle, speed-based playback and transitions to legacy movement. Gameplay stick/ball, controls, collisions and goalie unchanged; Unity review pending.

## 2026-12-17 (art preview, untested in Unity)
- Combined fitted V1 helmet, V4 stick/0.20 m visual ball, and Woodland Field V2 runtime preview. Baked optimized mesh geometry, dynamic field-size turf tiles, procedural sky and cleat-proximity grass bending. No changes to gameplay scripts, collider sizes, goal lines, rules or controls. Pending Unity compile, visual review and profiling.

## 2026-12-17 (docs)
- Ideas list and roadmap: added next-up order, game flow and realism ideas, presentation, art briefs, and the bot-vs-bot simulation mode.
- Offense AI (branch `claude/offense-plays`, untested in Unity): new `OffenseBrain` (one per team). Off-ball bots now hold spread-out spots around the cage (wings, crease, top, low wings) instead of following the ball carrier. One player at a time runs a cut: V-cut, backdoor cut (slip behind a ball-watching defender to the doorstep), or clear-out cut (run through the crease to the weak side when the carrier is pressed). The carrier passes to a cutter who is open with a clean lane. HUD shows the current play. `Athlete.AiControl` calls the brain; old follow-the-carrier spacing remains as a fallback.

## 2026-12-16
- Camera: look-around in the behind-player view. Right stick left/right (or Left/Right arrow keys) turns the view; with the ball only a mostly sideways push counts so shooting is not affected. It eases back to the goal/ball view after 2 s, and snaps back during a shot. Hint added to the bottom bar.
- Art preview branch: rigged the approved Base Player v1.1, added editable Blender source plus reduced skinned FBX, and added an opt-out art-side runtime pose adapter with team colors. Goalie, stick/ball systems, colliders and gameplay scripts unchanged. Unity editor verification pending.
- Fix: the repo was missing the URP render pipeline assets (`Assets/SourceFiles/Settings/`: PC/Mobile pipeline and renderer assets, global settings, volume profiles) that `ProjectSettings/GraphicsSettings.asset` points to. A fresh clone rendered without URP, so players and the field could look pink or missing. Added them. If you cloned earlier, run `git pull`.
- Camera: new BEHIND PLAYER view (low, over the shoulder, looks toward the goal you attack, or the ball when defending). Pick it in the main menu (CAMERA item); BROADCAST stays the default. Stick movement is now relative to the camera view.
- Fix: scene reloads (Esc back to the menu, team-size change) left an empty scene because the startup hook only ran once. `Bootstrap` now rebuilds on every scene load.
- Repo created and published (README, scripts, project settings, packages, scene).
- Added `AGENTS.md`, `GAME_DESIGN.md`, `ARCHITECTURE.md`, `ROADMAP.md`, `ART_DIRECTION.md`, `CHANGELOG.md`.
- Ideas list rewritten with everything built and wanted.

## Before the repo (summary of the build so far)
- Goalie guard pose from the goalie tutorial; bigger goalie stick head.
- Bounce shots, NHL-style shot aiming, throw and pass animation.
- Team defense (press/force/soft, slides, rotation, switches), screens and rolls.
- Main menu, practice mode, team sizes 3v3-6v6 with growing field, bigger arch (9.5 m).
- Out-of-bounds fix, goal guard after kickoff, input event fix.
- Visual upgrades: player models, stands, crowd, ad boards, pylons, fog.

## 2026-12-25 — ChatGPT ground-ball scoop art preview (pending approval)
- Authored three scoop motions on the existing player/stick rig: running, stationary/whistle and contested. Added editable Blender timeline, data exporter, optional visual reader with separate contact/seated markers, and integration notes. No gameplay code or physics changes. Preview only; Unity import and field playtest pending.

## 2026-12-25 — ChatGPT scoop V2 correction (pending approval)
- Reauthored the stick path around a guide-hand hip anchor. Butt stays on the stick-hand side through the active scoop; head-hand drops toward the throat; lift clears the helmet before returning to cradle. Revised art data retains reader format V1. No gameplay code changed; no Unity test or push.

## 2026-12-25 — ChatGPT scoop V3 correction (pending approval)
- Corrected the guide glove to its own hip, opposite the head hand, and reauthored the rigid shaft path in front of the player. Widened the glove clearance and refined the recovery lift. Preserved V1 reader schema and the three clip timings. Art-only local preview; no gameplay code change, Unity test or push.

## 2026-12-25 — ChatGPT ground-ball scoop V4 (approved art)
- Final requested deeper bend at the hips and back, neck compensation for helmet clearance, and an outward recovery arc. Keeps the guide glove beside its own hip, the two rigid-shaft grips, and V1 contact/seated timings. Includes source, exporter, JSON and optional sampler. Claude owns gameplay integration, pickup legality, state transitions and ball synchronization. Unity import/playtesting pending. No gameplay scripts changed.

## 2026-12-25 — ChatGPT natural back curvature
- Added a restrained posture-dependent bend to existing visual-only back joints across ordinary field-player poses and the goalie jersey, fading out during the existing deep scoop arch. No animation timing, grip, limb target, equipment or gameplay changes. Offline reference-assembly compilation passed; live Unity clearance and visual review pending.

## 2026-12-26 · Goalie Athletic Motion V2 (art)
- Replaced the nine goalie save-body clips with the approved athletic set, using the existing 50 Hz resource format, asset GUIDs and live goalie receiver. Added the standalone Blender source scenes, exporter and goalmouth/contact reference targets under `Assets/Art/GoalieSource~`.
- Documented the gameplay handoff for actual pocket interception, no proximity-only catches, deflections, missed saves, fixed-handed recovery and clears. Gameplay code and physical ball behavior are unchanged; the full cradle/clear sequence is reference material pending integration.
- Blender round-trip and data validation passed. Unity playtest and final live equipment-clearance checks pending.
