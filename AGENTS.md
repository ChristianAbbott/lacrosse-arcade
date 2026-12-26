# Instructions for AI agents (Claude, ChatGPT/Codex, others)

Read this first, then `GAME_DESIGN.md`, `ARCHITECTURE.md` and `ROADMAP.md`. For animation or movement work, also read `ANIMATION_RESPONSIBILITIES.md` before starting.

## Project
3D arcade lacrosse game, Unity 6000.7 (URP, new Input System only). Owner: ChristianAbbott. Easy to pick up, hard to master. Follow PLL rules as closely as possible while staying arcadey.

## Source of truth
The files in this repo are the single source of truth. Do not rely on chat history. If you change behavior, update the matching doc in the same commit and add a line to `CHANGELOG.md`.

| File | Purpose |
|---|---|
| `GAME_DESIGN.md` | Vision, rules, controls, feel |
| `ART_DIRECTION.md` | Approved looks for players, equipment, field |
| `ANIMATION_RESPONSIBILITIES.md` | Shared ChatGPT/Claude animation assignments, redirects, handoffs and reference workflow |
| `ARCHITECTURE.md` | Systems and how they interact |
| `ROADMAP.md` | Milestones and open work |
| `CHANGELOG.md` | What changed and when |
| `ONLINE.md` | Online games: how to play, how it works, rules for new code |
| `Lacrosse_Ideas.md` | Idea backlog, tuning numbers, done list |

## Who owns what (to avoid edit collisions)
| Area | Default owner |
|---|---|
| `Assets/Scripts/**` (gameplay code) | Claude |
| `Assets/Art/**`, `Assets/Shaders/**`, `Assets/Materials/**`, `ART_DIRECTION.md` | ChatGPT / art agent |
| Docs | Whoever changes the thing they describe |

Do not edit files in another agent's area without a pull request that the owner reviews. Never edit the same script at the same time as another agent.

## Animation coordination

Follow [ANIMATION_RESPONSIBILITIES.md](ANIMATION_RESPONSIBILITIES.md). If Christian asks for work assigned to the other assistant, flag it before editing and provide a short handoff prompt. For shared animation tasks, complete your allocated portion and record what the other assistant needs to integrate or review. Christian may explicitly override the default assignment; the existing folder-ownership, review and testing rules remain in effect. Check the repository rather than assuming the other assistant can see your memory or conversation.

## Git workflow (updated 2026-12-17: one shared branch)
- The owner plays one branch, `main`, so that everyone's work shows up together. Both agents commit straight to `main`.
- Before you start and before every push: `git pull --rebase origin main`. Push small commits often so the other agent sees them. If a push is rejected, pull --rebase again, never force-push `main`.
- Stay in your own area (table above). Docs are the usual collision spot: `CHANGELOG.md` gets a new dated section per change and both agents keep each other's lines when merging.
- Keep `main` compiling. Anything risky or unfinished goes on a short-lived branch (`claude/<topic>`, `chatgpt/<topic>`) and is merged to `main` as soon as it compiles and runs.
- Keep commits small and messages specific. Commit `.meta` files with their assets. Never commit `Library/`, `Temp/`, `Logs/` or `UserSettings/`.
- Do not commit secrets, tokens, personal paths or Unity cloud IDs.

## Hard rules for the code
- The scene `Assets/Scenes/Lacrosse.unity` is empty on purpose. `Bootstrap` builds everything at runtime from code and primitives. Art that replaces primitives must be loaded by code (see `ARCHITECTURE.md`, "Adding art").
- Namespace `Crosse`. New Input System only: read `Gamepad.current`, `Mouse.current`, `Keyboard.current`, never the old `Input` class.
- Use `FindAnyObjectByType`, `rb.linearVelocity`, `PhysicsMaterial` (Unity 6 names).
- Static classes `Controls`, `Mats`, `Sfx`, `SimStats` carry `[NoAutoStaticsCleanup]`.
- Controller (PlayStation) comes first. Every feature must work on a controller.
- Keep the game arcadey: one clear rule per mechanic, no hidden stats.

## Testing
Open the project in Unity 6000.7, use the menu **Lacrosse -> Open Game Scene And Play (Main Menu)** or **Lacrosse -> Practice Field - Open And Play**. The Console must show 0 errors and 0 warnings before you open a pull request.
