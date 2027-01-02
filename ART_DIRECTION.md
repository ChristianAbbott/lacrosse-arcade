# Art direction

The playtest art uses the toon player, fitted helmet, V6 field stick and Woodland Field V3 (owner-approved preview; Unity review pending). The V7 forward cycles, closed gloves and goalie additions await Unity review. Earlier animation versions remain available for comparison.

## Defender motion V1 (2026-12-24, connected to gameplay and tested in Unity 2026-12-25)

The red defender in [the footwork drill](https://www.youtube.com/shorts/0VNIh8BzfZw) plants before changing direction and opens the hips while tracking the dodger. The [checking demonstration](https://www.youtube.com/watch?v=KCH7T5UQnM0) informed glove height, lift direction and the shorter trailing reach. Both were reviewed from Christian’s recordings. These are hand-authored poses on the V4.1 field player. The stick and both closed gloves share one shaft.

### Editing and sampling

- Edit `Assets/Art/DefenderSource~/Defender_V1.blend` in Blender. The tilde keeps Blender sources outside Unity's import pipeline. Timeline markers name the clips. The scene property `defense` stores first frame, sample count, loop flag, zero-based contact cue and preview travel in Blender coordinates. The rig stays in place.
- From the project root run `blender -b Assets/Art/DefenderSource~/Defender_V1.blend --python-exit-code 1 -P Assets/Art/DefenderSource~/ExportDefenderV1.py` to regenerate `Assets/Art/Resources/Art/DefenderV1.json`.
- `Assets/Art/Runtime/DefenderV1.cs` is an optional reader. Cache one `DefenderV1.Load()` result for the team, keep the current fallback if null and use the same fractional 60 Hz frame for `Stick` and `Body`. The latter uses the ten V4.1 bones, full offsets from rest and the existing source-side convention. Left grip mirrors the arms and exchanges the legs. Shuffle and drop names always refer to the player's direction. The reader has no update loop.

| Motion | Frames in Blender | Playback and visual intent |
| --- | --- | --- |
| Guard, Close | 1–72, 73–120 | Loop in guard. Close ends there after braking. Use a single close on approach. |
| ShuffleRight, ShuffleLeft | 121–144, 145–168 | Loop each 24-frame cycle over 0.431 m of lateral travel at the current player scale. The lead foot plants before the trail foot catches up. |
| DropRight, DropLeft | 169–216, 217–264 | Open the lead hip, let the back foot follow, then square up. The pelvis turns farther than the chest. |
| Raise, Deny, Lower | 265–279, 280–339, 340–354 | Defensive L1. Raise outside the cage, loop above the helmet, then recover. For a short tap, reverse from the current raise fraction. |
| Bump, Poke, Lift | 355–391, 392–428, 429–465 | Each has a visual contact cue at local frame 13. Brace across the body, extend along the shaft or lift from under the gloves. |
| SlapIn, SlapOut | 466–502, 503–539 | Local frame 14. Sweep from the stick side inward or from across the body outward. |
| Trail | 540–588 | Local frame 22. Open the hips, reach from behind and reset. |

### Approved defensive controls and integration handoff (2026-12-24)

Christian approved the following design for Claude to implement. These are now in the game code. `DefensePoser` picks the clips, `AthleteDefense` reads the checks, and `DefenderMotion` samples stick and body at one frame. The art files themselves do not change input or gameplay behavior. The authored shuffle steps play only at slow speed, turned to the way he is really moving. Above about 3 m/s the V7 stride runs or backpedals under open hips, because a 0.431 m step cannot cover that ground without sliding.

| Defensive input | Action |
| --- | --- |
| L2 | Athletic stance and shuffle; can remain held through L1 and checks. |
| L1 alone | Raise, hold sticks up to cover a passing lane, and lower when released. |
| L1 + right stick up | Poke. |
| L1 + right stick down | Lift. |
| L1 + right stick left | Leftward slap. |
| L1 + right stick right | Rightward slap. |
| R1 | Bump check. |
| Right stick without L1 | Existing look-around in both camera modes. |
| R3 (and existing L3 equivalent) | Existing hand switch. |

Implement defensive input only for an eligible field player on the defending team. Preserve all existing offensive uses of L1 (screens, dodges, bounce shots and the R3 trick shot), offensive shots, and the sprint / tap-body-check controls. Preserve face-off, goalie and menu inputs. Update the existing controller and keyboard mappings, HUD, control help and tutorial together.

- **Input and camera:** one directional check per deliberate right-stick flick while L1 is held. Require a return to neutral to rearm, including when entering the modifier with the stick already deflected. A held stick must not keep throwing checks. Suppress camera turn and its accumulated turn speed/acceleration during the defensive modifier in both camera modes; release L1 to restore look-around without jumping the view. Keep left-stick movement available throughout.
- **L1 and L2 together:** the current defensive `sticksUp` condition excludes stance. Allow the two held states to coexist. While actively checking, the check pose takes priority over the raised stick. If L1 remains held after recovery, blend back to raised; otherwise return to guard, locomotion or the new possession state. Keep stance footwork when L2 is held.
- **Pose selection:** load one `DefenderV1` reader and sample body and stick at the same fractional 60 Hz frame. Use the existing shared authoritative stick and pocket path; synchronize the two grip targets to it. No animation root motion or independent visual stick. Blend upper-body checks on top of the live leg motion when moving. Use displacement to advance the shuffle; use the drop-step clips for hip-opening changes of direction and smoothly transition into pursuit. For a right-handed player use `SlapIn` for a sweeping left check and `SlapOut` for a sweeping right check. Swap those choices for a left-handed player. Verify the physical swing direction in both camera modes. `Trail` is a situational check from a trailing position; selection and legal contact are gameplay decisions.
- **Transitions and contact:** all checks begin and end near guard in the source. Blend from the current raised or moving pose to the check, reaching its local contact cue when the gameplay check resolves. Map the existing check window to the clip; do not delay gameplay contact until a clip has finished. Return through a safe arm path around the helmet and jersey. Interrupt cleanly when a player gains possession, loses the stick, is stunned, is knocked down, is substituted or enters a face-off. The sampler never changes rates, colliders, scoring or possession. Retain current check eligibility, cooldown, reach and foul rules during the first integration. The approved directional variants and R1 bump require selection in gameplay; no art-side automatic hit detection. Save interception-height and arcing-pass mechanics for subsequent gameplay work.

**Validation before calling the update playable:** run Unity 6000.7 with zero new Console errors and warnings. Check both grips and camera modes; right-stick look alone; L1 tap, hold, release and all four fresh flicks; L1+L2 while shuffling; R1 bump; sprint-to-check; possession changes with L1 still held; no repeated checks from a held stick. Verify both gloves, helmet clearance, hips and foot planting at gameplay speed. Regress existing offense L1 inputs and R3 hand switching. The art preview uses a moving field to show reference travel. The Blender samples and standalone sampler have been checked; no Unity playtest was performed for these clips by the art agent.

## Carries and shots V4.1 (approved, 2026-12-24)

- Source: `ArtSource/Carry_Shoot_V4_1.blend`, approved by the owner. Rebuild `Assets/Art/Resources/Art/CarryShootV41.json` with `ArtSource/ExportCarryShootV41.py`. Edit the Blender file, not the JSON.
- Six clips at 60 fps: `Idle` (52 frames), `Run` (26), `High` (34), `Sprint` (26), and the shots `Drive` (on the run) and `Plant` (feet set), 108 frames each. In both shots the ball leaves on frame 52.
- The hips lead the shoulders: hips start to unwind at frame 39, shoulders at 44. The V4.1 hip and shoulder rotation is baked in as authored; the game adds no twist of its own.
- `CarryShootV41` samples the stick, hands, elbows and body and mirrors them for a lefty. `FieldPlayerLocomotion` lays the hips, chest and head over the V7 stride. V7 still drives the feet from distance covered; only the standing carry and the planted shot use their own feet. When the run and the shot point different ways, the feet follow the run and the chest stays on the cage.
- The stick, the ball and the grips use the authored pocket. If the asset is missing the game falls back to `FieldStickV3`, which still supplies the passing motion.

## Loading screen · 2026-12-24

The background and white/lime crossed-stick logo are separate textures in `Assets/Art/Resources/Art/Loading`. The existing screen crops the landscape, fits the transparent logo and draws the dark bottom panel, rotating tips and real progress. Keep text and the progress percentage out of the background. The bar track stretches across the panel and the fill reveals from the left.

## Movement and equipment · 2026-12-24

- `ForwardV7.json` supplies the run and sprint. The 5.35 m/s run takes 0.45 s for two steps. The 7.8 m/s sprint takes 0.42 s and covers 3.276 m per cycle. Use measured forward displacement to advance both. Preserve the V6 ready stance and shuffle. Explicit `LacrosseAuthoredLocomotionVersion` values 1, 2 and 6 select the older sets. The default is now 7.
- The field model uses the closed grip on the fitted shaft with the existing glove palette. Dropped sticks and unavailable equipment revert to the original open gloves. Goalies and the gear preview retain their previous models. The art driver reads the stick and never moves the gameplay pocket or ball.
- `FieldStickV3.json` and the `FieldStickV3` component expose five approved motion studies at 60 Hz. Source frames are zero-based within each clip. The two-hand cradle, one-hand sprint and feed loop over 32, 26 and 44 frames. Quick and full shots clamp over 56 and 112 frames, with reference releases at 22 and 52. Use the actual release event for gameplay. Source positions are in metres in a level player frame, with +Z forward. The sampler reflects physical left-handed play.
- Claude owns the selection and timing of these poses. Cache the component on the dressed player, call `TrySample` with the chosen motion, fractional frame and handedness, and call `Present` on the result before the visual LateUpdate. Only submit the sprint when its free hand is appropriate. The default is two live grips. Neither the sampler nor the art driver changes the stick target or game controls.
- `HighHip.json` complements the four V1 goalie saves. Use `HighStick` or `HighOff` for a high shot from set, and `HipStick` or `HipOff` for a hip-height shot. The historical V1 contact samples were 19, 23, 20 and 24 at 50 Hz; V2 supersedes those samples below. Claude chooses the variant at the goalie commitment point and passes the physical side and time until interception to `Begin`. Keep separate low-to-high rebound and bounce responses.
- `GoalieLowOff.json` (2026-12-25, made by Claude at Christian's request) is the low save on the off-stick side, `LowOff`, contact on sample 24 at 50 Hz. `ArtSource/MakeGoalieLowOff.pl` built the historical clip from `HipOff`; the authored V2 clip supersedes it, so do not rerun the legacy generator.
- `GoalieBodyV1.cs` (2026-12-25, made by Claude at Christian's request) runs after the goalie clips. It closes both gloves round the shaft, and leans the chest, turns the head, places the elbows and bends the knees so nothing passes through anything else. New goalie clips need no hand or elbow work. Its sizes are for the 2.12 m model.

### Review still required

Test in 6000.7.0f1 with zero Console errors and warnings. Check match start, rematch and tips, both camera modes, 5.35 and 7.8 m/s straight travel, starts, cuts, stops, dash, shuffle, knockdown, a dropped stick, hand swaps, gear tint and two-hand shot contact. The motion handoff needs testing on both physical sides after the gameplay calls are connected. Earlier entries below describe the historical prototypes.

## Current look (code-built)
- Players: helmet with cage, shoulder pads, shorts, socks, cleats, gloves. Blue team (human) and orange team.
- Goalie: bigger, wider stick head; guard pose from goalie references.
- Field: white lines on grass, darker apron, stands with a colored crowd, ad boards, corner pylons, fog.
- Style: clean, simple, readable at a distance. The camera is high and far, so silhouettes and team colors matter more than fine detail.

## Rules for new art
- Readability first: the ball, stick head and team color must read from the game camera.
- Keep proportions close to real lacrosse equipment (stick head width, goalie head, pads).
- No copyrighted logos, team names or league marks.

## Approved designs
The approved field-player turnaround and helmet concepts are also recorded in the separate [art direction PR #1](https://github.com/ChristianAbbott/lacrosse-arcade/pull/1). This branch is based on main and does not require that PR to be merged.

| Item | Status | Files |
|---|---|---|
| Field player and helmet (current) | v3 approved by the owner 2026-12-23 | [Blender source](ArtSource/LaxPlayer_v3.blend), LaxPlayer_v3.fbx, LaxHelmet_v3.fbx, LaxPlayerPalette.json, LaxToon.shader |
| Field player (earlier) | v1.1, kept as fallback | [FBX](Assets/Art/Resources/Art/BasePlayer_v1_1.fbx), [Blender master](ArtSource/BasePlayer_v1_1_Rigged.blend) |
| Helmet (earlier) | V1 fitted placeholder, kept as fallback | Helmet_v1_Fitted.fbx and Blender master |
| Goalie | not started | |
| Stick and ball | V6 approved channeled pocket; half-size visual ball | Resources/Art/StickFitV4.bytes (stable runtime resource name) |
| Stadium / field | Woodland V3 style approved for implementation; V2 available for comparison; Grass Concept V1 remains the visual target | Resources/Art/WoodlandTree0–4.bytes, WoodlandSurface.shader, WoodlandSky.shader, Woodland_Sky_V3.png |

## Field player v3 (current)
- Built by Claude from the owner's turnarounds; the owner approved the look and will fine-tune it in Blender. Do not reshape it without asking the owner.
- Edit `ArtSource/LaxPlayer_v3.blend`, save, then run `ArtSource/ExportLaxPlayer.py` from Blender's Scripting tab. Keep object, material and bone names. Never edit the FBX files directly.
- Same 21-bone rig names as v1.1, so the locomotion clips, arm solver and stick work without changes. Arm and leg joints moved slightly to fit the new body.
- With the helmet on, the face uses the `HelmetOn` shape key, which moves it up to sit between the cage bars.
- About 87k triangles per player before the outline pass. A lighter version for 6v6 is future work.

## Field preview (v1.1)

- Original exaggerated cartoon silhouette, fuller rounded side-profile head, compact connected arms, naturally outward-facing gloves, small defensive elbow pads and moderate cleat size. The approved fitted V1 helmet is a separately replaceable attachment.
- Jersey and shorts tint to team colors; gloves, pads, socks and cleats are independently modeled and separately weighted. The native rig has 21 bones/markers and 32 weighted meshes. The FBX is reduced to roughly 38.7k triangles; this is a prototype, not a final optimization budget for 6v6.
- Runtime model height is fitted to the legacy visual height (2.12 m), while gameplay collider, movement, ring, stick, pocket, goalie and ball remain unchanged. Authored Run and Shuffle V1 drive the pelvis, torso, head and legs during movement; preview arms retain gameplay stick grip targets and stretch as needed. This is not final animation or hand/finger IK.
- Smooth URP-compatible team materials through Mats; cel shading, helmet, animation polish and performance profiling are future work.
- See [field-preview testing and limitations](ArtSource/README.md). The posed Blender illustration is a visual test, not a Unity screenshot.

## Woodland Field V2 — initial outdoor map

- Owner-approved starting point, not final visual quality. Master reference remains Grass Concept V1: cozy woodland, soft lush grass, clean mowing stripes, natural layered foliage and soft daylight.
- Woodland Community Add-ons V1.1 (athlete-scale pass, 2026-12-26): three short, three-row aluminum bleachers are centered on one sideline at longitudinal offsets −8.8, 0, +8.8 m; each is approximately 6.8 m wide, with equal 2 m clear gaps. Width and depth are enlarged by 40%, height by 15%; seat and footrest heights account for the toon athlete’s short legs. The table and chair are 40% wider/deeper and the tabletop 20% higher; chair seat height stays appropriate for the short legs. The snack bar is 35% larger in all dimensions. The folding scorer’s table and chair sit at midfield on the opposite sideline, with blue HOME and orange GUEST flip-number cards reading the actual match score. A low cedar snack bar with a green gable roof sits off one end. All placement scales from HalfWid/HalfLen. Only nearby trees are moved outward. The art-only groups have no colliders and are temporarily hidden when they would obstruct the camera’s view of the ball or players. The scorekeeper flips each changed digit on a score increase; resets snap. Unity visual and performance validation pending.
- Five optimized tree meshes derived from the approved actual Blender V2 scene; field turf and wind/cleat reaction generated at runtime for 3v3–6v6. Existing white markings, creases, goals, ground collision and dimensions stay intact. Original stadium renderers are hidden only for this preview.
- Blender masters and approval renders retained in the owner's Lacrosse Arcade - 3D Prototypes Library. Runtime preview is an approximation of the Blender lighting/grass density, not an identical render; performance and visual approval in Unity are pending.
- Field stick geometry is seated at the existing pocket transform. Visual ball diameter is 0.20 m; gameplay collider is still 0.40 m. Real release path and collision size must be coordinated with gameplay owner. Future map variants reuse this turf/vegetation style.

## Woodland Field V3 — cohesive daylight and reactive grass (2026-12-26)

- Christian approved the Blender preview: softer greens and mowing stripes, warm daylight, layered forest palette and dimensional cloud sky, with the existing cozy, uncluttered layout. Reuses the five existing tree meshes; their silhouette and geometry are unchanged. The athlete-scale bleachers, opposite-side live-score table and end-line snack bar remain unchanged.
- Original 2048×1024 baked equirectangular cloud sky at `Resources/Art/Woodland_Sky_V3.png`; one sampled texture, no runtime volumetrics. Softer surface lighting and distance haze are specific to woodland materials; no scene light, player material or camera changes.
- Existing budget of 32 attempted blades/m², 8 m tiles, and three triangles per blade. Subtle root-to-tip colour, fine ground grain, gentler stripes, wind and 17–27 m distance fade. CPU skips tiles beyond 29 m; no blade shadows or colliders. The existing flat ground shadow-casting fix remains intact.
- `WoodlandPressureMap.cs`: one 256×256 linear RGBA32 texture, updated up to 24 Hz; bounded pressure, directional bending and exponential recovery (90% in ~0.43 s). Reads approximate heel/toe points on the final authored foot bones (legacy sole fallback), ignores lifted feet, maps from the match dimensions, and visibly compresses/bends blade tips with a mild temporary surface colour change. No per-blade loop over athletes in V3. Pause/replay freezes the map; match teardown clears it. No physics, ball, gameplay script, scoring, lines or field dimension changes.
- PlayerPrefs `LacrosseWoodlandStyle=2` restores V2 on next match/scene construction; V3 is default when the sky resource and texture format are available. Existing `LacrosseWoodlandPreview=0` opt-out retained. Source sky generator and test/checklist: [WoodlandSource~](Assets/Art/WoodlandSource~/README.md).
- Offline C# compiled against Unity reference assemblies with gameplay interface stubs; pressure harness passed all four pitch sizes. Actual URP shader compilation, visual/sole contact review, replay, and laptop profiling require Unity; the approved Blender previews are not gameplay.

## Woodland Grass V4 — ring clarity and mowing bands (2027-01-01, local review)

- Keep the short brushed texture. Lift the darker greens and restore contrast across the existing 16 mowing bands. Preserve the scenery, pitch, gameplay and indicator sprites.
- In perspective views above 1.25 m, the grass shader compresses blade depth along the view ray to keep tips below the rings while preserving their projected shape. Ground-level views retain full depth. Check cleat overlap, crease edges, replay transitions and ring clarity on device.

## Woodland Grass V4 — soft turf revision (2027-01-01, local review)

- At the behind-player camera's ~10 m cleat distance, the dense layer has faded out. The field should read as continuous short, brushed turf at this distance. Retain discrete curved blades up close. Follow Christian's recorded feedback on the bright isolated flecks in V4.
- The linear 512² WoodlandNap texture holds fine fibres, tufts and soft swaths. The shader uses two overlapping scales, reduces individual leaf contrast over 2.8–8.8 m, and shades both sides like the pitch. The same wind and sole pressure move the underlying grain through the blade fades. Keep the existing blade counts, culling, field markings and pressure upload budget.
- Before sign-off, check the real Unity Solo, Behind and Broadcast cameras in motion at target resolution. Check shimmer during orbits, lines, daylight, night, footprints, and GPU cost in 6v6.

### Earlier V4 fuller refinement (2027-01-01)

- Christian's four reference photos informed the maintained, living-grass look: 4–9 cm swept, curved leaf-shaped blades, darker roots, brighter tips, natural green variation, understated mowing stripes and gentle waves of wind. This is the next grass pass on the same Woodland V3 environment, **fuller offline preview approved by Christian; Unity testing pending**.
- The initial V4 sparse, upright triangles were rejected as spiky. The fuller refinement uses narrow, swept profiles with 96 attempted base blades/m² on ~6 m tiles (five vertices / three triangles), plus 1,000 close blades/m² on ~3 m tiles (seven vertices / five triangles). Four shared mesh patterns per layer, smooth height/width fade at 21–34 m and 5–10 m respectively, and camera-translation-gated tile culling outside the fades. The close layer is intentionally restricted to a small camera neighbourhood; the full field never renders at this density. Grass uses the existing woodland light/haze and night path; no extra lights, individual grass objects, grass colliders or blade shadow casters.
- The base colour and blade palette share world-space patches and stripes. A conservative mask keeps the existing sidelines, midfield, circles, crease and arch markings readable; no field geometry, goals or props are replaced. Keep the V3 environment root name because the existing surroundings system finds it by name.
- A 384×384 RGBA32 direction/pressure map runs at up to 24 Hz. Paired heel/toe stamps and bounded sweeps from consecutive grounded sole probes bend and compress nearby grass, with ~0.56 s to 90% recovery. Airborne probes and excessive travel do not sweep. Pause/loading/replay clear the history and freeze pressure. Sparse active cells limit CPU work. Visual feedback only: no changes to ball, player movement, collisions, scoring, input or match flow.
- Default style becomes 4 for new scene construction if V3 resources are available. PlayerPrefs `LacrosseWoodlandStyle=3` restores V3, =2 restores V2; `LacrosseWoodlandGrassDetail=0` removes the extra near blade layer in V4. Existing preview opt-out retained.
- Standalone C# tests passed on all four field sizes; actual Unity shader compilation, contact alignment, camera transitions and performance still need verification. Offline review uses actual C# blade records/pressure frames rendered with transcribed shader equations and the previous approved Blender scene; not live gameplay. See [WoodlandSource~](Assets/Art/WoodlandSource~/README.md).

## Woodland night game (2026-12-30, awaiting Unity review)

- Same Woodland V3 field at night, asked for by Christian. Four 13 m towers with 15 lamps each at the corners, cool white light on the pitch, dark woods, moon and stars, warm light only at the snack bar.
- The pitch and players stay about as bright as by day, so the ball and team colours read the same. The dark is kept off the field.

## Goal and net (2026-12-30, awaiting Unity review)

- Made by Claude in code (`GoalNet.cs`, `GoalNet.shader`) from Christian's three photos. Round orange pipes, dark flat base in a V, white square mesh laced to the back of the pipes, a cord down each back edge, everything coming down to one point behind the goal.
- Keep the mouth 2.4 m square and the point 2.3 m behind the line: play depends on them. The net is see-through, so players and the ball stay readable behind it.

## Field stick V6 — channeled pocket (approved 2026-12-23)

- Same approved V4 head, shaft, grip, scale and existing pocket anchor, with a tighter diamond mesh, about 10% less maximum rearward mesh depth, and three red horseshoe-shaped woven shooting strings over black mesh. The owner approved this version for live field testing and noted that the rear mesh side profile needs later refinement.
- The editable Blender master `Lacrosse_Stick_V6_Channel.blend` is saved in the owner's Lacrosse Arcade - 3D Prototypes Library. Five independently selectable shooting-string row collections and separate materials remain in that source. The game uses a reduced, baked default three-row configuration for now; shooting-string placement is future cosmetic work (each of the three rows has its own colour in Gear Colors since 2026-12-30; `StickPaint` finds them by baked colour and shape, so check it when the mesh is rebaked).
- Replaced the geometry inside the existing `Assets/Art/Resources/Art/StickFitV4.bytes` LAM1 resource (stable name and GUID for match and Team & Player preview). Existing head/shaft color behavior, fallback, goalie art, gameplay scripts, physical ball and stick/ball attachment transforms are unchanged.
- Validated decoded vertex/triangle counts, index ranges, bounds, and unchanged pocket anchor; the Blender master clears the sampled existing ball-release demonstration with all five rows enabled. Reduced runtime mesh about 67.5k triangles versus 56.2k in V4. Unity import, live play, and performance have not yet been tested; the rear mesh profile and lower-detail gameplay LOD remain future polish.

## Field-player locomotion V1

- Approved hand-authored Blender loops: forward run (18 frames at 24 fps; 0.75 s) and defensive right shuffle (24 frames; 1 s). Baked body poses retain their authored head, torso, hip, knee and foot motions. Left shuffle reflects the same action and swaps leg channels.
- Runtime art adapter blends movement based on actual athlete velocity, defensive stance and lateral direction. It preserves the gameplay-driven stick, hand solver, ball, helmet attachment and colliders; no root motion or input changes. Idle/backpedal and dash/knockdown use the prior procedural visuals.
- The sample source can be rebuilt with `ArtSource/export_locomotion.py` from the two approved editable Blender files in the owner's Library. `LacrosseAuthoredLocomotionV1` PlayerPrefs set to 0 disables just the new pose playback.
- Blender bake and loop seam checked; Unity editor compilation, retarget fit, foot sliding and stick grip during gameplay have not been tested. Stride distance/playback and hand reach may need tuning for arcade-scale speeds.

## Field-player locomotion V2 — approved field test

- Run V2: 12 frames at 30 fps (0.40 s cycle, 5 steps/s at nominal running speed), 27-degree torso lean and extended leg swing. Shuffle V2: 15 frames at 30 fps (0.50 s cycle, 4 steps/s at nominal lateral speed), lower stance, wider travel and grounded reach-limited hips. Both actions are owner-approved Blender previews; Unity visual review is pending.
- Default runtime asset is `LocomotionV2.json`. Playback follows measured planar athlete displacement, with a capped faster run for forward dashes. Lateral dashes, knockdowns and backpedal retain the procedural fallback. Neither action changes gameplay speeds, collision, stick or ball state. Full foot locking and a dedicated sprint/dodge action remain future work.
- Original V1 can be selected by setting PlayerPrefs `LacrosseAuthoredLocomotionVersion` to 1 before scene startup (restart Play Mode); default is 2. `LacrosseAuthoredLocomotionV1 = 0` disables either authored set.
- Blender cycle endpoints and normalized baked values verified. No Unity compilation, retarget visual review or foot-slide measurements performed on this iteration.

## Field-player locomotion V6 — fluid transitions (local Unity test pending)

- V6 run: 26 frames at 60 fps (0.433 s), owner-approved longer stride, explicit cleat toe-off, forward lean and more than twice the hip bob of V5. Sprint V1: 22 frames at 60 fps (0.367 s), stronger forward lean and separate faster gait. Shuffle keeps the previously reviewed lateral timing and 1.10x playback rate (0.455 s), with torso lean reduced from 18° to 9°.
- `Assets/Art/Resources/Art/LocomotionV6.json` includes all three pose clips. The art-only driver uses measured planar travel, frame-rate-independent smoothing, shared step phase, continuously blended run/sprint/shuffle and mirrored shuffle direction. Low-speed motion eases in and stopping eases back to the legacy ready/idle pose. Forward dash uses the sprint blend; non-forward dash, backpedal and knockdown keep procedural fallback. Gameplay speeds, movement, controls, stick/ball physics and grip solver unchanged.
- V6 is default; explicit PlayerPrefs `LacrosseAuthoredLocomotionVersion` 1 or 2 select the earlier pose data with the updated blend driver. `LacrosseAuthoredLocomotionV1 = 0` remains the complete pose opt-out.
- The three Blender clips were baked and checked for finite normalized samples and loop endpoints. Simulated analog-input Blender demonstration is NOT actual gameplay. Unity compilation, controller response, retarget fit, foot sliding and dash/recovery transitions have not been verified. Test the short-lived branch before merging to main: light analog input, full running, Cross dash, stop/restart, L2 shuffle and direction reversal, both camera modes, stick grip and knockdown, Console 0 errors/0 warnings.

### Defensive stance correction (live feedback)
- L2 at rest now blends to a separate baked ready pose: wide planted cleats, bent knees and balanced 9° torso lean. At zero movement the art driver no longer returns to the forward-tilted procedural model solely because the run weight is zero. Forward/backward stance movement retains legacy footwork with its rigid visual root tilt removed; lateral movement blends into the upright shuffle. V6 run and sprint samples unchanged.
- The ready pose was rendered in Blender, both sole contacts verified near ground, ready/shuffle clips baked and checked. Unity compilation, stance, grip IK and controller testing are pending. Built on the updated main including Claude's offensive shuffle change. Gameplay scripts unchanged.

## Goalie (owner asked Claude to build it, 2026-12-23)

- Field player v3 plus a fitted chest protector (`LaxGoalie_v1.fbx`, collection `Goalie` in `ArtSource/LaxPlayer_v3.blend`) and goalie stick V2. This supersedes the runtime use of `GoalieProtectorV2` and Helmet V5 on branch `chatgpt/helmet-v5-goalie-preview`; do not merge that branch as it is.

## Faceoff stance and exit V1 — in the game (2026-12-25)

- Live in Unity. How the clips are driven is in ARCHITECTURE.md, the numbers are in TUNING.md. The lines below are the original art handoff.
- For ChatGPT to refine, none of it blocking: (1) in Clamp and Scrum the two stick heads overlap about 17 cm at the documented placement, so the game holds each stick 10 cm back; (2) Set and Scrum hardly move, the stick 1 to 2 cm, so the scrum could use visible torque and shoulder drive; (3) there is no left-handed pair, so a lefty draws right-handed; (4) from frame 30 to 42 Win and Lose turn the stick face right over, so the game goes back to its own stick motion at frame 30.

- Hand-authored on the existing field-player equipment rig from Christian's three reference photos. Standing ready, staggered down, deep athletic set over the shaft, quick clamp, loopable contested torque, winner's rake/rise and loser's recovery. Seven in-place 60 Hz pose clips, with both hands tracking the same rigid shaft. Existing run pose is included as preview reference only.
- Editable source and exporter: `Assets/Art/FaceoffSource~/`; optional sampler `Assets/Art/Runtime/FaceoffV1.cs`, data `Assets/Art/Resources/Art/FaceoffV1.json`. Integration/staging contract in the source README. The two-player Blender preview uses opposing root offsets ±0.756 m lateral and ±1.064 m depth, not the existing collinear faceoff placement. Both draws use right-hand orientation; mixed handedness has not been validated.
- At handoff, gameplay scripts and rules were unchanged. Claude to coordinate two-player staging, body/stick pose presentation, clamp/rake events and animation-to-locomotion transition. Offline helmet check: no intersections at all 223 staged source frames; conservative separation ≥0.457 game m. Mesh contact during clamp/scrum still requires tuning. Unity import and live playtesting pending; Blender preview is not gameplay.

- Faceoff waist fit: tuck the hidden upper shorts under the jersey in the baked preview and merged runtime art; no changes to cleats, shorts legs, rig, or gameplay. Blender set/clamp checked; Unity review pending.

## Ball, stick and sprint feel (2026-12-25, requested by Christian)
- The stick and ball use the players' cel look: stepped light, a hard glint and a dark outline, from `GearToon` and `GearOutline`. Strings stay without an outline. The approved V4 stick and goalie stick files are unchanged; `GearLook` turns the meshes right side out and adds the outline when they load. New stick meshes work either way round.
- Wind and dust are flat, see-through white and cream shapes, never on top of the ball.
- For ChatGPT: Christian asked for longer sprint strides with less waddle. `FieldPlayerLocomotion` now stretches the V7 stride by up to 28% and takes out 65% of the sideways sway, in code. A new sprint clip authored with the longer stride can replace this; set `LongStride` and `SteadyBody` to 0 then.

## Ground ball scoop V4 — approved for integration (2026-12-25)
- Three non-looping right-handed source clips, also sampleable mirrored: Running (40 samples; contact 17, seated 24), Stationary (53; 20, 27), Contested (46; 19, 26). All at 60 Hz. Deeper bend through the hips and back, plus neck compensation to maintain equipment clearance; two closed grips on a single rigid shaft. The guide hand anchors the butt in front of its own hip, opposite the head hand (left hip on a right-handed scoop; mirrored for left-handed), so the shaft travels diagonally in front of the torso. The top hand drops toward the throat, low open scoop lip, then lifts outward past the helmet and recovers to the existing cradle. Sampling API/filenames are V1; this is a motion revision. Preview ball begins on the ground; Blender travel and ball path are illustrative only.
- Editable source, exporter and integration contract: `Assets/Art/ScoopSource~/`. Optional art sampler `Assets/Art/Runtime/GroundBallScoopV1.cs`, `Assets/Art/Resources/Art/GroundBallScoopV1.json`. Claude owns legal pickup, dead-ball recoup, contact/acquisition, actual ball motion and transitions; no gameplay scripts changed. Christian approved V3 with the deeper V4 back bend on 2026-12-25.
- Offline validation: all 139 authored frames checked for stick/helmet/clothing/cleat intersections and glove/jersey/shorts intersections (none detected); seven entry/exit guide-forearm/jersey contacts remain to inspect during live blending. Art reader compiled against Unity references and sampled 1,166 poses across handednesses. Unity Editor was not available; no live testing or gameplay integration claimed.
- In the game since 2026-12-25 (`AthleteScoop.cs`, `ScoopMotion.cs`, `FieldPlayerLocomotion.ApplyScoop`). On the run the legs keep the live V7 stride and the clip drives hips, back, neck, arms and stick; its own footwork shows when he is set or slow. The Contested clip is not used: Christian wants a contested scoop to look like the running one (2026-12-25). Bent low the live stride is 40% shorter with the knees forward (`StepLength`), or the legs look pulled apart. The acceleration lean is off during a scoop so the head stays on the grass.
- Back arch (asked for by Christian 2026-12-25, made by Claude at his request while ChatGPT was out of usage): `ToonPlayerModel` shares the jersey's single Spine weight over three joints up the back at load, plus one for arms and sleeves; `FieldPlayerLocomotion.RoundBack` curves them and tips the hips on top of the V4 pose. The clip files, FBX and bone list are unchanged. The hidden top of the arm is slimmer so no skin shows through the sleeve. A re-authored clip with its own rounded back should set `BackCurl` and `HipTip` to 0.

## Natural spinal curvature (2026-12-25)
- A small visual-only dorsal bow over the existing intermediate back skinning joints follows the final animated pose (idle, running, sprinting, carry, shots, defense, faceoff, scoop and goalie). Stronger in forward-leaning poses, subdued when upright and on goalies. The waist and upper chest endpoints and their tangents remain unchanged. No original pose channels, stick/grip targets, foot placement, timing, collisions or gameplay are changed. The existing deep-scoop arch is retained and the added curve fades out as it takes over. Goalie jersey uses the back weights; chest protector, arms, helmet and stick retain their original anchoring.
- Offline art compilation against Unity reference assemblies passed with gameplay interface stubs; curve bounds and unchanged endpoints checked numerically. Unity Editor/playtesting pending.

### Hip-to-back curvature refinement — gameplay recording feedback (2026-12-25)
- Replaces the symmetrical shallow bow with a posture-driven S-profile: a restrained inward lumbar curve that eases as the hips flex, and a visibly rounder upper back. The sagittal bend follows the existing animated pelvis and chest; lateral tilt alone does not trigger forward curvature. Upper helper displacement ranges from 9.5% to 18.5% of the existing back-helper span (formerly up to 6.7%). Intermediate helper rotations are capped at 15 degrees; waist, upper chest, sleeves, original pose channels, equipment, and all gameplay remain unchanged. Deep scoop curl continues to take priority and goalies remain subdued.
- Offline art C# compilation against Unity references and numerical endpoint/profile checks passed; actual Unity skinning, clearance and controller playtest are pending.

### Posture pass — running and face-off (2027-01-01, made by Claude at Christian's request)
- Playtesters said the runner sticks his seat out and his lower back caves in. In the clips the pelvis is turned only 8 degrees (18 in the face-off) under a chest at 30 (76). `FieldPlayerLocomotion.Posture` tips the pelvis about the hip joints with the chest and bends the back joints into one convex curve. It replaces the S-profile above for field players; goalies keep it.
- In the face-off it also raises the hips and brings the back foot in, from Christian's photo of a real draw. Ankles (except that foot), neck, head, arms and stick keep their authored places.
- For ChatGPT: clips re-authored with the pelvis following the chest need no change here, because only the remaining bend is corrected. Set `DrawUp`, `DrawIn` and `DrawFoot` to 0 for a new face-off clip with its own crouch.

## Athletic Motion V1 — field players (2026-12-25)

- Christian's reference is the red defender's plant, hip turn and steady view of the dodger, plus the gameplay recording of the V2 back. The existing V7 stride and V2 spinal curve are the base. A small load through the pelvis and ribs follows acceleration, braking and cuts. The chest responds to hip rotation. The neck shares the correction and the helmet settles after turns. There is no extra idle bob or random head shake.
- The ball carrier glances toward the opposing cage when it is in front. A defending player looks toward the opposing carrier's chest. A loose ball draws the gaze down. Other runners keep their occasional ball glances. These are head turns only. The focus fades near the edge of the field of view and the response eases back in after the stick passes close to the helmet.
- Replaced 2027-01-01 by `HeadLook.cs` (made by Claude at Christian's request): each field player picks for himself what to look at and turns head and neck up to 68 degrees. `AthleticMotion` keeps the turn lag, nod and roll.
- `Assets/Art/Runtime/AthleticMotion.cs` and `FieldPlayerLocomotion.cs` apply this after the V7 body mix, before the faceoff and scoop overlays. The visual leg solver retains the sampled ankle targets. `BasePlayerFieldPreview.cs` keeps the live grips and wrist targets, with extra elbow clearance when the jersey is close. The free elbow can move outward by at most 4.9 cm on a 2.12 m player. Full shot, check and raised-stick poses retain their authored motion. No new controls or game state. Goalies keep their dedicated rig.
- For an A/B comparison in Unity, set PlayerPrefs `LacrosseAthleticMotionV1` to 0 for the prior look or 1 for this pass (default). Use the same V7 player and camera in both runs. No FBX or clip rebake is required.
- Claude should keep the gameplay stick, possession, clocks, controls and switching unchanged. Please check both hands in Unity through a sprint-to-two-hand transition, hard stop, L2 reversal, L1 raise and check, running shot, scoop entry, faceoff exit and a knockdown. Inspect helmet/shaft clearance, elbow pads and mirrored grips in close view, and confirm the feet and head read well in broadcast. Review the Console, guest playback and replays before release.
- Offline checks covered the carry and defender sources in `ArtSource/Carry_Shoot_V4_1.blend` and `Assets/Art/DefenderSource~/Defender_V1.blend`. Sampled ankle targets and spine lengths stayed fixed relative to the input poses. Review the existing V4.1 forearm overlap during running and planted shot follow-through separately. The experimental wrist and elbow changes for those shots are excluded from this pass. Unity validation is pending.

## Goalie Athletic Motion V2 — owner-approved 2026-12-26

- Replaced all nine body-pose libraries in their original Resources paths and GUIDs: `GoalieSavesV1.json`, `HighHip.json`, and `GoalieLowOff.json`. Same GoaliePoseV1 version-1 format: 50 Hz, 65 samples, ten bones, normalized bind deltas. The existing commands, physical-side reflection, phase matching, glove and body fitting remain unchanged. No independent stick animation runs over the gameplay rig.
- Authored compact set stance, step and weight transfer, coordinated hips/chest/head, low and off-stick reaches, and controlled recovery. The goalie keeps one fixed dominant top hand; the current procedural fitting remains authoritative. Contact samples (zero-based): Low 25, FiveHole 24, Bounce 28, Rise 19, HighStick 21, HighOff 23, HipStick 23, HipOff 24, LowOff 25. The runtime uses actual incoming shot timing rather than hard-coded flight lengths.
- Editable `Assets/Art/GoalieSource~/Goalie_Save_Library_V2.blend`, `Goalie_Athletic_V2.blend`, exporter, sampled preview sequences, and [Claude contact integration handoff](Assets/Art/GoalieSource~/README.md). The preview-only full high-save-to-cradle-to-clear and catch-versus-miss paths establish intended contact and release; they are not a new live goalie stick/ball system.
- Physical contact and ball possession are a separate gameplay task for Claude: replace the current goalie pickup radius with swept real ball/head contact; distinguish mesh catches, rim/body deflections, misses and appropriate recovery; do not award catches or shot-clock resets from proximity alone. Match the game ball collider to the visible equipment, preserve existing rules and network authority, and align clear timing. See the source README for specifics.
- Blender export round-trip and data checks passed. Unity runtime, clipping, live saves and both cameras still require playtesting. Some extreme off-stick arm transitions in the authored source remain stylized. Nothing here changes save probability, collider, gameplay stick targets, scoring, or the current catch smoothing.
