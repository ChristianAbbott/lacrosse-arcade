# Art direction

Status: **Approved field player, Helmet V5, Goalie V2 equipment, stick V4 and Woodland Field V2; V5/goalie runtime test branch pending Unity review. V6 run/sprint and fluid transitions remain in the field-player preview.** The original code-built visuals remain the fallback.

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
| Helmet | V5 approved design; runtime fit pending Unity review, V1 remains fallback | `HelmetFitV5.bytes`, `HeadFitV5.bytes`; editable Helmet_V5.blend in Library |
| Goalie | V2 protector and wider stick approved design; runtime preview pending Unity review | `GoalieProtectorV2.bytes`, `GoalieStickV2.bytes`; Goalie_V2.blend in Library |
| Stick and ball | V4 approved pocket/short-stick; half-size visual ball | Resources/Art/StickFitV4.bytes |
| Stadium / field | Woodland Field V2 approved for initial play-test; Grass Concept V1 remains the visual target | Resources/Art/WoodlandTree0–4.bytes, WoodlandSurface.shader, WoodlandSky.shader |

## Field preview (v1.1)

- Original exaggerated cartoon silhouette, fuller rounded side-profile head, compact connected arms, naturally outward-facing gloves, small defensive elbow pads and moderate cleat size. The fitted helmet is a separately replaceable attachment (V5 preview, V1 fallback).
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

## Field-player locomotion V6 — fluid transitions (local Unity test pending)

- V6 run: 26 frames at 60 fps (0.433 s), owner-approved longer stride, explicit cleat toe-off, forward lean and more than twice the hip bob of V5. Sprint V1: 22 frames at 60 fps (0.367 s), stronger forward lean and separate faster gait. Shuffle keeps the previously reviewed lateral timing and 1.10x playback rate (0.455 s), with torso lean reduced from 18° to 9°.
- `Assets/Art/Resources/Art/LocomotionV6.json` includes all three pose clips. The art-only driver uses measured planar travel, frame-rate-independent smoothing, shared step phase, continuously blended run/sprint/shuffle and mirrored shuffle direction. Low-speed motion eases in and stopping eases back to the legacy ready/idle pose. Forward dash uses the sprint blend; non-forward dash, backpedal and knockdown keep procedural fallback. Gameplay speeds, movement, controls, stick/ball physics and grip solver unchanged.
- V6 is default; explicit PlayerPrefs `LacrosseAuthoredLocomotionVersion` 1 or 2 select the earlier pose data with the updated blend driver. `LacrosseAuthoredLocomotionV1 = 0` remains the complete pose opt-out.
- The three Blender clips were baked and checked for finite normalized samples and loop endpoints. Simulated analog-input Blender demonstration is NOT actual gameplay. Unity compilation, controller response, retarget fit, foot sliding and dash/recovery transitions have not been verified. Test the short-lived branch before merging to main: light analog input, full running, Cross dash, stop/restart, L2 shuffle and direction reversal, both camera modes, stick grip and knockdown, Console 0 errors/0 warnings.

### Defensive stance correction (live feedback)
- L2 at rest now blends to a separate baked ready pose: wide planted cleats, bent knees and balanced 9° torso lean. At zero movement the art driver no longer returns to the forward-tilted procedural model solely because the run weight is zero. Forward/backward stance movement retains legacy footwork with its rigid visual root tilt removed; lateral movement blends into the upright shuffle. V6 run and sprint samples unchanged.
- The ready pose was rendered in Blender, both sole contacts verified near ground, ready/shuffle clips baked and checked. Unity compilation, stance, grip IK and controller testing are pending. Built on the updated main including Claude's offensive shuffle change. Gameplay scripts unchanged.

## Helmet V5 and goalie V2 — approved designs, Unity test branch (2026-12-23)

- Helmet V5 uses the owner-approved continuous vented shell, tapered crown, close-fitted cage and revised head/neck fit. This is baked from the approved actual Blender mesh, with separate shell/cage and face/neck assets. The source marker frame attaches both to the existing Head bone; the original authored head is restored when hidden. V1 remains a field-player fallback if the V5 resource or frame is invalid.
- Both goalies use the existing authored base-player rig, the V5 helmet, darker team-color jersey and the approved V2 segmented front/back chest protector attached to Spine. No field-player run/sprint/shuffle clip is applied to the goalie. The latest gameplay guard, save reach/drop/steps, mirrored stick hand, clear motion and solved glove targets are still authoritative. The source pose is a design reference, not a new gameplay animation.
- The goalie V2 crosse has the approved broad scoop, open sidewalls, diamond pocket and separate shaft. Runtime geometry is fit to the existing stick rig and pocket: approximately 0.726 m wide head, 1.50 m shaft-axis span below the ball anchor, and recessed net seating around the unchanged visual ball. The shaft below the socket is length-fitted and pocket depth offset eased from throat to seat so existing grip/release targets do not move. Ball collider, goalie catch radius, rules, AI, scoring and physics unchanged.
- All four meshes live in `Assets/Art/Resources/Art/` with Unity metadata. `Assets/Art/Tools/ExportApprovedEquipment.py` rebuilds them in Blender 4.3 from the fitted `Field_Player_V5.blend` and approved `Goalie_V2.blend` masters; run once with each source as the opened file. Original editable sources and approved turnarounds remain in the owner's Library. Runtime resources use the existing vertex-colored URP art shader. Helmet ~31.6k triangles, fitted head ~7.3k, protector ~10.2k, goalie stick ~27.0k; prototype budgets, profiling and further LOD optimization pending.
- `LacrosseGoaliePreview = 0` restores the primitive goalie (body and stick); `LacrosseHelmetPreview = 0` disables the fitted helmet for either authored player; `LacrosseAuthoredPlayerPreview = 0` restores all primitive athletes. Missing meshes or required rig markers leave legacy visuals intact. The original field stick and ball preview is unaffected.
- Validation: Blender export, source markers and packed geometry bounds/index ranges checked; **Unity compilation, visual fit, goalie animations, pocket/ball clearance and frame rate not verified**. Test practice and a full 6v6 in both camera modes, watch both handed goalies in idle, high/low saves and clears, then check zero Console errors/warnings before merging. Compare to the approved turnarounds; verify the close cage, head/neck fit and the chest protector under stretched arms. No changes to `Assets/Scripts/`.

