# Woodland V3 source / review

The owner-approved Blender review (including the source model and three posed renders) is in the owner's Lacrosse Arcade - 3D Prototypes Library, not the Unity import pipeline. No additional scenery or player model changes are part of this pass.

- Run `python BakeSkyV3.py` with numpy, scipy and Pillow to reproduce the original equirectangular daylight cloud panorama. Copy the result into `Assets/Art/Resources/Art/Woodland_Sky_V3.png` while retaining its Unity .meta. Runtime uses one panorama lookup, not volume raymarching.
- `WoodlandPressureMap.cs` is a pure C# fixed-size pressure calculation. `PressureTest.cs` is a standalone console test for the four pitch sizes, overlapping feet, recovery, edge bounds and per-update cost. Compile both into a console executable (no Unity dependencies). The file lives in this ignored source folder so it does not become a Unity entry point.
- The field driver reads two approximate sole points per foot from the existing posed foot bones. These are artistic probes, not physics contacts; check the real posed cleats in Unity and tune the heel/toe offsets or contact height if necessary. Legacy visual cleat samples remain the fallback.
- Test the default style 3 (V3) against PlayerPrefs `LacrosseWoodlandStyle = 2` (V2 on next match/scene construction). `LacrosseWoodlandPreview = 0` opts out of the woodland environment entirely. No gameplay changes are required.

## Unity review checklist
- Unity 6000.7.0f1, URP, no new Console errors/warnings, no pink/missing materials, cloud seam or visual loading regressions. Test Main Menu, Practice, Play Now, rematch, guest view and replay.
- 3v3 through 6v6: lines and goals unchanged, bleachers/table/snack bar keep their athlete scale, score digits flip on goals and reset. Check both camera modes, grass fade (no visible ring), distant forest palette, shading horizon and clear ball/athlete silhouettes.
- Run, sprint, shuffle, scoop, faceoff, goalie saves and stops: grass bends under planted cleats, recovers, does not stamp from clearly airborne or off-field feet, and never changes gameplay. Replays/pause freeze the live pressure map; no replay-specific footprint history.
- Compare GPU/CPU frame times in the same 6v6 match on the owner's laptop. Check the pressure upload and grass draw calls in the Profiler; tune fade distance/density before expanding the geometry. The CPU-only harness does not establish GPU performance or real Unity skinning/sole contact.

The preview uses the existing world-space pitch at its normal axis alignment. The Blender lighting/poses are illustrative, not a Unity screenshot.
