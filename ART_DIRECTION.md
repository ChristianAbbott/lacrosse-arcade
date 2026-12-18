# Art direction

Status: **Approved field player, fitted helmet V1, stick V4 and Woodland Field V2; combined runtime preview; Run V3 and faster Shuffle V2 pending Unity review.** The original code-built visuals remain the fallback.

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
| Field player | v1.1 approved silhouette; rigged preview pending editor testing | [FBX](Assets/Art/Resources/Art/BasePlayer_v1_1.fbx), [Blender master](ArtSource/BasePlayer_v1_1_Rigged.blend) |
| Helmet | V1 fitted placeholder approved | Helmet_v1_Fitted.fbx and Blender master |
| Goalie | not started | |
| Stick and ball | V4 approved pocket/short-stick; half-size visual ball | Resources/Art/StickFitV4.bytes |
| Stadium / field | Woodland Field V2 approved for initial play-test; Grass Concept V1 remains the visual target | Resources/Art/WoodlandTree0–4.bytes, WoodlandSurface.shader, WoodlandSky.shader |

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
- V4 stick geometry is seated at the existing pocket transform. Visual ball diameter is 0.20 m; gameplay collider is still 0.40 m. Real release path and collision size must be coordinated with gameplay owner. Future map variants reuse this turf/vegetation style.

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

## Field-player locomotion V3 — live comparison

- Run V3 uses a taller hip position, less exaggerated recovery knee lift, 19-degree torso lean and 5 steps/s at nominal speed. The 12-frame, 30 fps Blender loop keeps the 0.40 s cycle and the wider stride relative to V1.
- Shuffle retains the exact V2 poses, with 10% quicker playback (0.4545 s cycle; 4.4 steps/s nominal). V3 runtime asset is `LocomotionV3.json`. Measured planar displacement still drives cadence; no gameplay speed, stick, ball or collision changes.
- Set `LacrosseAuthoredLocomotionVersion` to 1 or 2 before Play Mode to compare older clips; default 3. The existing opt-out remains `LacrosseAuthoredLocomotionV1 = 0`.
- Source master: `Lacrosse_Run_V3.blend` and `Lacrosse_Shuffle_V2.blend` in the owner's 3D Prototypes Library. Export the poses at their original frame rates, set JSON version to 3, and divide shuffle duration by 1.1; sample values are unchanged. Blender leg reach, grip and loop validation passed; Unity compile and play-test pending. A separate sprint action and world-space foot planting remain planned.
