# Field player v3 (current)

1. Open `LaxPlayer_v3.blend` in Blender (made with the 5.x file format; use a current Blender).
2. Change shapes in the `Body` and `Helmet` collections. Keep object, material and bone names.
3. Save, open the Scripting tab, open `ExportLaxPlayer.py`, press Run.
4. Go back to Unity. It re-imports `LaxPlayer_v3.fbx` and `LaxHelmet_v3.fbx`; press Play.

Colors are in `Assets/Art/Resources/Art/LaxPlayerPalette.json`, not in Blender.

---

# Base Player v1.1 — field test and V1 helmet

This branch is an art-side experiment to see the approved player proportions in the actual gameplay camera. It does not change any file under Assets/Scripts/, the generated scene, controls, collision, score/ball/goalie logic or existing stick/pocket transforms.

## V1 placeholder helmet preview

The approved fitted placeholder is a separate optional asset. The original Base Player FBX is byte-for-byte unchanged, and the goalie stays code-built.

- `Helmet_v1_Fitted.blend`: helmet-only editable Blender 4.3.2 source (world-space fitted geometry, separate shell/padding/cage/hardware, three reference marker empties). The player's rigged master remains a separate file.
- `../Assets/Art/Resources/Art/Helmet_v1_Fitted.fbx`: optimized static export, 16,135 triangles in six named single-material render groups, with three marker empties; no colliders or animation.
- `../Assets/Art/Runtime/FieldPlayerHelmetPreview.cs`: optional art-side attachment. After the base player is aligned, the helper aligns the three imported markers to Head, CrownMarker and FrontMarker, checks their positions and material groups, parents rigidly to Head and applies cached Mats materials. It hides only the authored ear renderers while equipped. If the optional resource cannot bind, the unhelmeted authored player is retained.

### Test the helmet branch in Unity 6000.7

1. Preserve local work (commit/stash if necessary); stop Play mode and close Unity before switching. In the cloned repository run `git fetch origin` and `git switch --track origin/chatgpt/helmet-field-preview` (or switch to the existing local branch if already created).
2. Open the project, wait for import, and check that the helmet FBX has six MeshRenderers and three named bind empties. It should be a static model with no colliders or animation.
3. Use **Lacrosse -> Practice Field - Open And Play** and verify the helmet fits the blue field player. The goalie should remain unchanged.
4. Play Now in 3v3 and 6v6; inspect both teams in broadcast and behind-player camera modes, switching players, shooting, checking, dropping/recovering sticks and returning to the menu. Check that the helmet follows head/facing and is not interfering with the stick/camera.
5. Confirm zero Console errors and warnings; profile 6v6 before treating this as production art. The separate helmet adds about 16k triangles and six renderers per field player; final optimization/LOD and top/front/rear shell refinement are deferred.
6. Optional comparison: set `PlayerPrefs.SetInt("LacrosseHelmetPreview", 0)` via an editor/debug tool, then set 1 or delete the key to re-enable. The helper applies the toggle during play and restores hidden ear renderers. The existing `LacrosseAuthoredPlayerPreview` still controls the complete authored body experiment.

### Helmet validation

- Reopened the fitted Blender player, checked the 21 original rig bones and 32 weighted meshes, and verified that the helmet's relative transform tracks Head rotation.
- Re-imported the exported helmet and exact main-branch base FBX into Blender: all three marker positions matched within 0.000001 source units; six expected material/render groups, 16,135 triangles, no nonfinite vertices. A Blender render of the optimized export retained the approved fitted appearance.
- **No Unity import, compile, or play test was performed**: Unity is unavailable in the authoring environment. The draft PR must not be merged until the local editor test passes.

## Base player files

- `BasePlayer_v1_1_Rigged.blend`: Blender 4.3.2 source, including the packed approved concept, separate gear, studio cameras and hierarchical FK armature. Open directly in Blender; select PlayerRig, use Pose Mode. No animation clips are baked. The neutral rest pose is the approved v1.1.
- `../Assets/Art/Resources/Art/BasePlayer_v1_1.fbx`: reduced, skinned Generic rig with 21 bones/markers, 32 separate weighted meshes (~38,720 triangles). No cameras, lights, physics or animations exported.
- [Carry pose preview](BasePlayer_v1_1_CarryPosePreview.png): actual Blender pose check on a simplified field, using approximate legacy carry targets. **Not a Unity screenshot.**
- `../Assets/Art/Runtime/BasePlayerFieldPreview.cs`: opt-out runtime adapter. Loads the FBX automatically into each non-goalie athlete, matches the existing legacy visual height (2.12 m), colorizes jerseys/shorts per team, and reads the existing leg and glove transforms after Athlete.LateUpdate. Only the known body renderers are hidden; the stick, selection ring, ball pocket, collision and underlying preview pose transforms continue to exist. Missing model/bind nodes leave the primitives visible.

The rig is a first-pass FK deform skeleton, with smooth skinning at joints and rigid gloves/cleats. The runtime copy separates the arm bone transform hierarchy for nonuniform axial stretch while keeping the original source hierarchy editable. Compact arms need extra reach to meet the oversized code-built stick; reach is clamped in extreme poses. The grip marker checks contact location, not finger curl/grip orientation. The goalie stays code-built (including helmet); the base field player remains unhelmeted when the optional helmet is removed. Final animation, IK refinement, foot-planting, weights for extreme poses, helmet refinement, URP toon shader and profiling/LOD are still pending.

## Original base-player test notes (Unity 6000.7.0f1)

1. Commit or stash any local work first. Close Unity to avoid importing an incomplete branch switch. Fetch and switch to `chatgpt/base-player-field-preview` (created from the main snapshot at which work began). Open the project and wait for import.
2. Select the FBX under Assets/Art/Resources/Art. Check Rig: Generic (no animation clips), preserve the bone hierarchy and all named markers. The model is intended to be an imported SkinnedMeshRenderer hierarchy, not an Animator-driven humanoid. If Unity changes import settings, confirm the asset still exposes all bones.
3. Use **Lacrosse -> Practice Field - Open And Play**. Check the blue field player looks like v1.1, sticks/ball align in idle, movement, shot wind-up/release, hand switch and defensive sticks-up. The opposing goalie should still be the old primitive design.
4. Play Now in both camera modes (broadcast and behind player). Test opponent color, switching controlled players, team size 3v3 and 6v6, knockdown/dropped-stick recovery, menu/scene reload and game reset.
5. Inspect the Console for zero errors and warnings, then visually check clipping/arm reach, camera visibility and performance. The adapter logs a statement if a model cannot bind and keeps the original visuals in that case. No debug warnings are intentionally emitted.
6. Optional: for comparison, set `PlayerPrefs.SetInt("LacrosseAuthoredPlayerPreview", 0)` using an editor or debugger tool while running; set 1 to re-enable. Deleting the key also restores the default preview-on behavior. No new gameplay bindings are added.

## Original base-player validation performed

- Created and reopened the Blender rig; all 32 meshes have normalized bone weights.
- Re-imported the exported FBX using Blender's FBX importer: 21 expected skeleton bones/markers, 32 skinned meshes, 38,720 triangles, about 1.794 m source height. No unweighted vertices or material/mesh merge; 10 modular wardrobe/equipment objects remain separate.
- Posed both hands at approximate default carry targets in a Blender field illustration (grip marker error below 0.001 model units).
- Inspected the current Athlete/Mats/LacrosseMatch code and checked that this branch modifies no gameplay script.
- **Unity import, compile and play tests not performed**: Unity is unavailable in the authoring environment. The first Unity test requires the owner's local editor. Do not merge or open a ready PR until the project-required zero-error/zero-warning check is confirmed.

## Combined art branch: Woodland Field and V4 stick

Use `chatgpt/approved-art-field-preview` instead of the older separate preview branches. The stick and five tree variants are baked from approved Blender masters in the owner's Library into gzipped LAM1 TextAssets (millimeter coordinates, vertex color, triangles); `ArtSource/ExportApprovedArt.py` documents the export process. The trees are reduced to roughly 8,152 triangles each; the stick is 56,150 triangles and needs optimization before production. No Unity test has been performed.

### Local editor smoke test
1. Stop play and close Unity. Check `git status`; preserve any local work. `git fetch origin`, then `git switch --track origin/chatgpt/approved-art-field-preview` (if tracking branch already exists, `git switch chatgpt/approved-art-field-preview`). Open Unity 6000.7 and wait for import.
2. Check Console for shader/import/compile errors and warnings. Do not merge before clean verification. Use Lacrosse -> Practice Field - Open And Play. Confirm fitted helmet, V4 stick seated at existing pocket, small visual ball, woodland terrain/sky/grass. Shoot, cradle, switch hands, knock down/drop/recover stick. Goalies continue with old stick/model.
3. Test Play Now 3v3, 4v4, 5v5 and 6v6 in both camera modes; verify field dimensions, unobscured markings, both goals and ball, turf response when feet move, changes after restarting/returning to menu, and profile 6v6. Check no pink materials. If needed use PlayerPrefs LacrosseWoodlandPreview, LacrosseStickPreview, LacrosseHelmetPreview, LacrosseAuthoredPlayerPreview (0 off, 1 on). Give Claude feedback on ball physical diameter and release path: these were deliberately NOT changed by art adapter.
4. Capture actual gameplay screenshots from both views for design review. Do not treat Blender renders as Unity results.

## Locomotion V1

The two approved editable action sources are `Lacrosse_Run_V1.blend` and `Lacrosse_Shuffle_V1.blend` (owner's Library, not duplicated here). Rebuild the baked sample data with Blender 4.3:

```sh
blender -b -t 1 -P ArtSource/export_locomotion.py -- Lacrosse_Run_V1.blend Lacrosse_Shuffle_V1.blend Assets/Art/Resources/Art/LocomotionV1.json
```

Verify in Unity Play Mode (broadcast and behind-player cameras): forward run with/without ball, lateral defense in both directions, diagonal transitions, stationary idle, backwards defense, dash, check and knockdown; both teams and 3v3–6v6. Watch the gloves, helmet, feet and pocket. Reset/reload and compare with PlayerPrefs `LacrosseAuthoredLocomotionV1 = 0`. Unity was not available for this commit; the bake checks the loop endpoints and finite sample data, not the runtime appearance or compilation.

## Locomotion V2

Run and Shuffle V2 Blender masters are retained in the owner's 3D Prototypes Library. Rebuild with:
```sh
blender -b -t 1 -P ArtSource/export_locomotion.py -- Lacrosse_Run_V2.blend Lacrosse_Shuffle_V2.blend Assets/Art/Resources/Art/LocomotionV2.json 2
```
V2 defaults to 5 run footsteps/s and 4 shuffle footsteps/s at the nominal full movement speeds. Actual movement cadence follows measured horizontal displacement; forward dash playback is capped to avoid excessive cadence. The shorter character legs and arcade speed may still cause foot slide (no world-space foot locking). No gameplay speed, controls or gameplay state changed. V1 selection: PlayerPrefs `LacrosseAuthoredLocomotionVersion = 1` before entering Play Mode; default 2. Opt-out remains `LacrosseAuthoredLocomotionV1 = 0`. Blender baking checks passed; run the existing Unity test checklist before merging.
