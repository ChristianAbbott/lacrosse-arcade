# Art direction

Status: **approved concept direction v1** (2026-12-16). The field player base silhouette and helmet concept are approved by Christian. The current game still uses runtime-built primitives; no authored 3D models, rigs, animations or shaders are implemented by this art pass.

## Creative direction

- Fast-paced, stylized 3D arcade lacrosse. Exaggerated but athletic cartoon proportions with clean silhouettes and simple, readable forms.
- Visual touchstones: *Just Volleyball* for approachable stylized sports presentation and *Super Mario Strikers* for energetic poses and exaggerated athleticism. Create original characters, equipment and artwork; do not reproduce those games' assets.
- Proposed rendering: URP-friendly cel shading, bold color blocks, restrained outlines and simple highlights. Final shader treatment is not yet approved.
- Camera target: elevated behind/above the controlled player, drawing on FIFA's Pro camera and NHL-style visibility. The current high/far camera remains in place; test future assets at gameplay distance for all 3v3–6v6 modes.

## Approved designs

| Item | Status | Files |
|---|---|---|
| Base Player v1.0 (unhelmeted) | Concept approved | [Turnaround](Assets/Art/Concepts/BasePlayer_v1.png) |
| Helmeted Player v1.0 | Concept approved | [Turnaround](Assets/Art/Concepts/HelmetedPlayer_v1.png) |
| Helmet v1.0 (standalone) | Concept approved | [Front, side, back and top](Assets/Art/Concepts/Helmet_v1_Turnaround.png) |
| Goalie | Not started (authored concept) | |
| Stick and ball | Not started (authored concept) | |
| Stadium / field | Not started (authored concept) | |

### Field player

- Oversized head, compact torso, short sturdy legs and simple facial features; no hair required on the base character.
- Middle-ground arms: connected but simplified, with short forearms and minimal anatomical detail, rather than floating gloves or fully realistic arm proportions.
- Slightly oversized padded lacrosse gloves, small defender-style elbow pads, modest cleat size, jersey/shorts and socks.
- Preserve the approved body proportions when adding equipment or team colors. Neutral gray clothing is a modeling reference, not a required uniform palette.
- Use the base sheet for body shape and the helmeted sheet for scale and fit. The five-view player sheets illustrate front, side, back and oblique views; they are concept art, not exact engineering projections.

### Helmet

- Stylized lacrosse helmet with a swept shell, angular visor, simplified vents, central ridges, dark face cage and chin protection.
- White shell and dark cage are the neutral concept palette; future team-color variants may be authored.
- Preserve visibility of the face from the front and a distinct silhouette from above and behind. Make cage bars and major vent shapes readable at game-camera scale.
- No manufacturer marks; use the standalone front/side/back/top sheet for modeling and the helmeted player sheet for fit.

## Current look (code-built)

- Players: helmet with cage, shoulder pads, shorts, socks, cleats, gloves. Blue team (human) and orange team.
- Goalie: bigger, wider stick head; guard pose from goalie references.
- Field: white lines on grass, darker apron, stands with a colored crowd, ad boards, corner pylons, fog.
- Style: clean, simple, readable at a distance. The camera is high and far, so silhouettes and team colors matter more than fine detail.

## Rules for new art

- Readability first: the ball, stick head and team color must read from the game camera.
- Preserve recognizable real lacrosse equipment proportions (stick head width, goalie head, pads), with deliberate stylization to suit the approved player.
- No copyrighted logos, team names or league marks.
- Concepts under `Assets/Art/Concepts/` are reference PNGs, not runtime textures or replacement models. Keep their Unity metadata committed.
- Future assets should be modular (body, helmet, gloves, pads, sticks) and use URP-compatible materials. Coordinate with the gameplay owner on model loading as described in [ARCHITECTURE.md](ARCHITECTURE.md#adding-art-plan); retain primitives as fallback and leave physics/colliders unchanged.
- Validate scale, stick handling, team color separation and legibility at actual game-camera distance before approving production assets.

## Next art steps (proposed)

1. Draft an original field stick design; then the goalie stick and gear.
2. Create a modeling-ready neutral pose and matching 3D player/helmet meshes.
3. Establish shared rig/attachment points, customizable materials and animation requirements with the gameplay owner.
4. Test the assets in practice and full-team play before replacing primitives.
