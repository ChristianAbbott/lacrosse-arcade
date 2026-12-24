# Art direction

Status: **Approved field player, fitted helmet V1, stick V6 and Woodland Field V2; combined runtime preview; V6 run/sprint and fluid transition test branch pending Unity review.** The original code-built visuals remain the fallback.

## Loading screen (2026-12-23)
Woodland lacrosse field background, bold white and lime-green branding, dark translucent bottom panel, lime-green progress bar. Drop finished art into `Assets/Art/Resources/Art/Loading`: `Background.png` (16:9, currently a placeholder), `Logo.png` (transparent), `BarTrack.png`, `BarFill.png`. No code change needed.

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
| Stadium / field | Woodland Field V2 approved for initial play-test; Grass Concept V1 remains the visual target | Resources/Art/WoodlandTree0–4.bytes, WoodlandSurface.shader, WoodlandSky.shader |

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
- Five optimized tree meshes derived from the approved actual Blender V2 scene; field turf and wind/cleat reaction generated at runtime for 3v3–6v6. Existing white markings, creases, goals, ground collision and dimensions stay intact. Original stadium renderers are hidden only for this preview.
- Blender masters and approval renders retained in the owner's Lacrosse Arcade - 3D Prototypes Library. Runtime preview is an approximation of the Blender lighting/grass density, not an identical render; performance and visual approval in Unity are pending.
- Field stick geometry is seated at the existing pocket transform. Visual ball diameter is 0.20 m; gameplay collider is still 0.40 m. Real release path and collision size must be coordinated with gameplay owner. Future map variants reuse this turf/vegetation style.

## Field stick V6 — channeled pocket (approved 2026-12-23)

- Same approved V4 head, shaft, grip, scale and existing pocket anchor, with a tighter diamond mesh, about 10% less maximum rearward mesh depth, and three red horseshoe-shaped woven shooting strings over black mesh. The owner approved this version for live field testing and noted that the rear mesh side profile needs later refinement.
- The editable Blender master `Lacrosse_Stick_V6_Channel.blend` is saved in the owner's Lacrosse Arcade - 3D Prototypes Library. Five independently selectable shooting-string row collections and separate materials remain in that source. The game uses a reduced, baked default three-row configuration for now; shooting-string placement/color UI is future cosmetic work.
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
