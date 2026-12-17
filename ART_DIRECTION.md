# Art direction

Status: **Base Player v1.1 with approved fitted placeholder helmet; field preview branch, pending Unity editor verification.** The original code-built visuals remain the fallback.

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
| Helmet | V1 fitted placeholder approved for field testing; silhouette/vent refinement deferred | [Separate FBX](Assets/Art/Resources/Art/Helmet_v1_Fitted.fbx), [editable Blender source](ArtSource/Helmet_v1_Fitted.blend) |
| Goalie | not started | |
| Stick and ball | not started | |
| Stadium / field | not started | |

## Field preview (v1.1)

- Original exaggerated cartoon silhouette, fuller rounded side-profile head, compact connected arms, naturally outward-facing gloves, small defensive elbow pads and moderate cleat size. The previously approved body/face stays unchanged. The V1 helmet is separately equipped on the Head transform; concealed ear meshes remain available when unequipped.
- Jersey and shorts tint to team colors; gloves, pads, socks and cleats are independently modeled and separately weighted. The native rig has 21 bones/markers and 32 weighted meshes. The FBX is reduced to roughly 38.7k triangles; this is a prototype, not a final optimization budget for 6v6.
- Runtime model height is fitted to the legacy visual height (2.12 m), while gameplay collider, movement, ring, stick, pocket, goalie and ball remain unchanged. Legacy arm/leg transforms provide the visual pose; preview arms stretch as needed to match the old stick grip positions. This is not final animation or hand/finger IK.
- Smooth URP-compatible team materials through Mats; the helmet has a neutral white shell, graphite cage, dark liner and adjustment hardware, with cage rows fitted to the player's eyes and smile. The placeholder's top/front/rear details remain subject to future redesign. Cel shading, animation polish and performance profiling are future work.
- The separately optimized helmet contributes 16,135 triangles across six material/render groups; 3 bind markers align it to the existing player FBX. Body scale and gameplay colliders are unchanged (the helmet raises the visual crown slightly). The Blender source preserves individually editable parts.
- See [field-preview testing and limitations](ArtSource/README.md). The posed Blender illustration is a visual test, not a Unity screenshot.
