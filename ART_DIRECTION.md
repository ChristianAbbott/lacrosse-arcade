# Art direction

Status: **Approved field player, fitted helmet V1, stick V4 and Woodland Field V2; combined runtime preview pending Unity review.** The original code-built visuals remain the fallback.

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
- Runtime model height is fitted to the legacy visual height (2.12 m), while gameplay collider, movement, ring, stick, pocket, goalie and ball remain unchanged. Legacy arm/leg transforms provide the visual pose; preview arms stretch as needed to match the old stick grip positions. This is not final animation or hand/finger IK.
- Smooth URP-compatible team materials through Mats; cel shading, helmet, animation polish and performance profiling are future work.
- See [field-preview testing and limitations](ArtSource/README.md). The posed Blender illustration is a visual test, not a Unity screenshot.

## Woodland Field V2 — initial outdoor map

- Owner-approved starting point, not final visual quality. Master reference remains Grass Concept V1: cozy woodland, soft lush grass, clean mowing stripes, natural layered foliage and soft daylight.
- Five optimized tree meshes derived from the approved actual Blender V2 scene; field turf and wind/cleat reaction generated at runtime for 3v3–6v6. Existing white markings, creases, goals, ground collision and dimensions stay intact. Original stadium renderers are hidden only for this preview.
- Blender masters and approval renders retained in the owner's Lacrosse Arcade - 3D Prototypes Library. Runtime preview is an approximation of the Blender lighting/grass density, not an identical render; performance and visual approval in Unity are pending.
- V4 stick geometry is seated at the existing pocket transform. Visual ball diameter is 0.20 m; gameplay collider is still 0.40 m. Real release path and collision size must be coordinated with gameplay owner. Future map variants reuse this turf/vegetation style.
