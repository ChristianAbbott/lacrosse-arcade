# Base Player v1.1 — first field test

This branch is an art-side experiment to see the approved player proportions in the actual gameplay camera. It does not change any file under Assets/Scripts/, the generated scene, controls, collision, score/ball/goalie logic or existing stick/pocket transforms.

## Files

- `BasePlayer_v1_1_Rigged.blend`: Blender 4.3.2 source, including the packed approved concept, separate gear, studio cameras and hierarchical FK armature. Open directly in Blender; select PlayerRig, use Pose Mode. No animation clips are baked. The neutral rest pose is the approved v1.1.
- `../Assets/Art/Resources/Art/BasePlayer_v1_1.fbx`: reduced, skinned Generic rig with 21 bones/markers, 32 separate weighted meshes (~38,720 triangles). No cameras, lights, physics or animations exported.
- [Carry pose preview](BasePlayer_v1_1_CarryPosePreview.png): actual Blender pose check on a simplified field, using approximate legacy carry targets. **Not a Unity screenshot.**
- `../Assets/Art/Runtime/BasePlayerFieldPreview.cs`: opt-out runtime adapter. Loads the FBX automatically into each non-goalie athlete, matches the existing legacy visual height (2.12 m), colorizes jerseys/shorts per team, and reads the existing leg and glove transforms after Athlete.LateUpdate. Only the known body renderers are hidden; the stick, selection ring, ball pocket, collision and underlying preview pose transforms continue to exist. Missing model/bind nodes leave the primitives visible.

The rig is a first-pass FK deform skeleton, with smooth skinning at joints and rigid gloves/cleats. The runtime copy separates the arm bone transform hierarchy for nonuniform axial stretch while keeping the original source hierarchy editable. Compact arms need extra reach to meet the oversized code-built stick; reach is clamped in extreme poses. The grip marker checks contact location, not finger curl/grip orientation. The goalie stays code-built (including helmet); the field-player prototype is intentionally bald/unhelmeted. Final animation, IK refinement, foot-planting, weights for extreme poses, helmet modeling, URP toon shader and profiling/LOD are still pending.

## Test in Unity 6000.7.0f1

1. Commit or stash any local work first. Close Unity to avoid importing an incomplete branch switch. Fetch and switch to `chatgpt/base-player-field-preview` (created from the main snapshot at which work began). Open the project and wait for import.
2. Select the FBX under Assets/Art/Resources/Art. Check Rig: Generic (no animation clips), preserve the bone hierarchy and all named markers. The model is intended to be an imported SkinnedMeshRenderer hierarchy, not an Animator-driven humanoid. If Unity changes import settings, confirm the asset still exposes all bones.
3. Use **Lacrosse -> Practice Field - Open And Play**. Check the blue field player looks like v1.1, sticks/ball align in idle, movement, shot wind-up/release, hand switch and defensive sticks-up. The opposing goalie should still be the old primitive design.
4. Play Now in both camera modes (broadcast and behind player). Test opponent color, switching controlled players, team size 3v3 and 6v6, knockdown/dropped-stick recovery, menu/scene reload and game reset.
5. Inspect the Console for zero errors and warnings, then visually check clipping/arm reach, camera visibility and performance. The adapter logs a statement if a model cannot bind and keeps the original visuals in that case. No debug warnings are intentionally emitted.
6. Optional: for comparison, set `PlayerPrefs.SetInt("LacrosseAuthoredPlayerPreview", 0)` using an editor or debugger tool while running; set 1 to re-enable. Deleting the key also restores the default preview-on behavior. No new gameplay bindings are added.

## Validation performed

- Created and reopened the Blender rig; all 32 meshes have normalized bone weights.
- Re-imported the exported FBX using Blender's FBX importer: 21 expected skeleton bones/markers, 32 skinned meshes, 38,720 triangles, about 1.794 m source height. No unweighted vertices or material/mesh merge; 10 modular wardrobe/equipment objects remain separate.
- Posed both hands at approximate default carry targets in a Blender field illustration (grip marker error below 0.001 model units).
- Inspected the current Athlete/Mats/LacrosseMatch code and checked that this branch modifies no gameplay script.
- **Unity import, compile and play tests not performed**: Unity is unavailable in the authoring environment. The first Unity test requires the owner's local editor. Do not merge or open a ready PR until the project-required zero-error/zero-warning check is confirmed.
