# Changelog

Newest first. Add a line for every change that affects play, code structure or art.

## 2026-12-16
- Art: fitted V1 removable placeholder helmet for the authored field-player preview; added separately editable Blender source, 16,135-triangle static FBX, and marker-aligned Head attachment with neutral URP materials and independent opt-out. Existing player FBX, goalie, gameplay scripts and colliders unchanged. Blender export round-trip validated; Unity editor testing pending.
- Camera: look-around in the behind-player view. Right stick left/right (or Left/Right arrow keys) turns the view; with the ball only a mostly sideways push counts so shooting is not affected. It eases back to the goal/ball view after 2 s, and snaps back during a shot. Hint added to the bottom bar.
- Art preview branch: rigged the approved Base Player v1.1, added editable Blender source plus reduced skinned FBX, and added an opt-out art-side runtime pose adapter with team colors. Goalie, stick/ball systems, colliders and gameplay scripts unchanged. Unity editor verification pending.
- Fix: the repo was missing the URP render pipeline assets (`Assets/SourceFiles/Settings/`: PC/Mobile pipeline and renderer assets, global settings, volume profiles) that `ProjectSettings/GraphicsSettings.asset` points to. A fresh clone rendered without URP, so players and the field could look pink or missing. Added them. If you cloned earlier, run `git pull`.
- Camera: new BEHIND PLAYER view (low, over the shoulder, looks toward the goal you attack, or the ball when defending). Pick it in the main menu (CAMERA item); BROADCAST stays the default. Stick movement is now relative to the camera view.
- Fix: scene reloads (Esc back to the menu, team-size change) left an empty scene because the startup hook only ran once. `Bootstrap` now rebuilds on every scene load.
- Repo created and published (README, scripts, project settings, packages, scene).
- Added `AGENTS.md`, `GAME_DESIGN.md`, `ARCHITECTURE.md`, `ROADMAP.md`, `ART_DIRECTION.md`, `CHANGELOG.md`.
- Ideas list rewritten with everything built and wanted.

## Before the repo (summary of the build so far)
- Goalie guard pose from the goalie tutorial; bigger goalie stick head.
- Bounce shots, NHL-style shot aiming, throw and pass animation.
- Team defense (press/force/soft, slides, rotation, switches), screens and rolls.
- Main menu, practice mode, team sizes 3v3-6v6 with growing field, bigger arch (9.5 m).
- Out-of-bounds fix, goal guard after kickoff, input event fix.
- Visual upgrades: player models, stands, crowd, ad boards, pylons, fog.
