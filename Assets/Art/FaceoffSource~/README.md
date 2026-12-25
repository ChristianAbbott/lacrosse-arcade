# Faceoff V1 (art review; not wired)

An editable 60 Hz in-place pose library on the existing field player, helmet, glove and stick rig. This is hand-authored from Christian's three faceoff photos, not mocap. The two-player preview demonstrates visual intent rather than simulating match rules.

## Source and runtime

- `Faceoff_V1.blend`: seven named ranges, contact markers and an existing V4.1 run reference after the exported ranges. Use the marker names on the timeline.
- `PreviewPair.py`: repeat the two-player Blender preview with `blender -b Assets/Art/FaceoffSource~/Faceoff_V1.blend -P Assets/Art/FaceoffSource~/PreviewPair.py -- animate`. Set FACE_RENDER_DIR to choose a scratch output directory.
- `ExportFaceoffV1.py`: run from repo root with Blender: `blender -b Assets/Art/FaceoffSource~/Faceoff_V1.blend --python-exit-code 1 -P Assets/Art/FaceoffSource~/ExportFaceoffV1.py`.
- `Assets/Art/Resources/Art/FaceoffV1.json`: seven 60 Hz body + stick samples; no root motion, no result logic.
- `Assets/Art/Runtime/FaceoffV1.cs`: optional pure reader; `Load()`, `Count/Loops/Contact`, `Body` and `Stick`. Same sample and coordinate conventions as DefenderV1/FieldStickV3. No runtime submission until Claude integrates it.

| Move | Frames | Loop | Visual cue |
| --- | ---: | --- | --- |
| Ready | 2 | yes | standing, gloves on shaft |
| Down | 55 | no | stagger feet, hips down, bend torso, lower shaft |
| Set | 48 | yes | stable planted lean, helmet facing draw |
| Clamp | 16 | no | rotate head from set; contact at index 5 |
| Scrum | 36 | yes | restrained competing torque and weight shift |
| Win | 43 | no | rake at index 9, rotate/open hips, rise |
| Lose | 43 | no | release pressure, recover and re-enter locomotion |

## Integration contract for Claude

1. Map the existing FaceOff stage clock to the poses. Ready/Set/Scrum loop, Down/Clamp play once, Win/Lose play once. Keep the existing button timing, random set delay, scoring/violations, clamp resolution, optional scrum, ball release and ownership. The contact indices are art cues, not new physics events. Use actual winner and actual rake event; do not grant possession just because Win is played. A loser can still pick up the loose ball.
2. During the draw use the same right-hand orientation for both competitors (or mirror **both** placements/poses as a separately validated variant). The demonstrated root staging has half offsets **0.756 m lateral, 1.064 m along the field**, opposite signs for the two roots (~2.61 m diagonal root separation). For right-hand poses, if team 0 faces +Z, stage at (-0.756, 0, -1.064), team 1 (+0.756, 0, +1.064). Confirm this in Unity against actual body/helmet dimensions, collisions and the midfield center. Do not merely face the two players along a center line with the current 1.9 m separation; the diagonal offset places their stick heads by the draw.
3. Present both Body and Stick in the same frame in **level facing space**. The posed hips/spine/head already include lowering/lean; disable the legacy 34-degree visual lean and 0.28 m drop for the authored faceoff. Do not double-apply the legacy drawSet pose. Keep the rig, equipment and live pocket in sync, both hands on the shaft. Confirm the head can clear the turf and the two helmets never merge. Keep actual collider/ball authority in gameplay, not the art data.
4. Follow the real release to blend to locomotion. Win/Lose become an open, staggered rising pose and blend toward the existing V4.1 running pose near the end. The preview shows a small separation/backstep while rising before turning into divergent run lanes. The turn, travel and ball path are illustrative only; keep helmet clearance during the live transition and avoid imposing a scripted run direction. Blend on actual input/velocity to run, idle or shuffle, keep the gameplay-facing root responsible for direction, don't force a movement or stop a player to finish the animation. Preserve preferred hand after the draw. Handle reset, early violation, no-scrum case, human and AI.
5. Validate Unity Console, actual grip, ball pickup/release, no ground penetration, helmet clearance at all stages, both cameras, all modes, both teams, and existing controls. If contact/ball height needs adjustment, make that change on the gameplay side and preserve rules. Standalone sampling checks do not constitute Unity testing.

## Offline validation (Blender / standalone C#)

- Full helmet mesh projection across all 223 preview source frames (including the run exit): minimum conservative gap **0.457 game metres**, zero helmet overlaps at those sampled frames after delaying the turning pivot and separating during the rise. Reproduce with `ValidateHelmetPair.py`. This is specific to the preview model and authored placement, not a Unity collision guarantee.
- Exporter verifies both hands' grip centers lie on the same authored shaft at every source sample. Standalone C# compiled against UnityEngine reference assemblies (warnings treated as errors); 2,070 fractional-frame poses sampled across both handedness options, with normalized directions/quaternions and rigid shaft grips checked. No Unity editor or gameplay test was performed.
- The mesh heads contact/intersect in the clamp/scrum poses in the initial mesh-pair check. This is a visual contested-contact placeholder, not exact head-on-head collision. Game integration needs to tune contact offsets at the actual draw and confirm that the ball and stick heads are readable from both cameras.

- Rear waistband correction: tapered and lowered the hidden upper section of `Shorts` in the Blender master; the same correction is applied at merge time in `ToonPlayerModel.cs` to the imported `Shorts` mesh using body markers for scale and orientation. No leg opening, rig, collider or gameplay changes. The set and clamp renders show the waistband under the jersey; some internal intersection at the layered garment seam is normal. Unity visual review remains pending.
