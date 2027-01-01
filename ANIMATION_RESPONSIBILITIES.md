# Lacrosse Arcade — Animation Responsibility Chart

Owner-approved working agreement (2026-12-23). Use this chart to route requests between ChatGPT/Codex and Claude, reduce duplicated work and conserve Christian's usage allowances. It is a division of responsibilities, not a claim that either assistant is objectively better at a task.

## Who does what

| Movement | Default owner | Responsibility |
|---|---|---|
| Running and sprinting | ChatGPT | Create and refine body motion, natural stride, forward lean, ankle extension/toe-off and bounce. |
| Defensive shuffling | ChatGPT | Create athletic footwork, weight transfer, stance and lateral movement. |
| Lacrosse shooting | Both | ChatGPT authors the body mechanics and visual motion; Claude synchronizes stick and ball release with gameplay. |
| Passing and cradling | Both | ChatGPT authors natural upper-body and stick-hand motion references; Claude integrates the responsive gameplay stick targets, timing and passing/cradling states. |
| Goalie saves | Both | ChatGPT authors believable save poses and movement; Claude handles reactions, tracking, positioning, save logic and stick targets. |
| Face-offs | Both | ChatGPT authors the stance and physical motion; Claude implements the contest, input timing and possession outcome. |
| Animation transitions | Claude | Controller responsiveness, animation state management, gameplay integration and smooth transitions between idle, running, sprinting and shuffling. ChatGPT can supply compatible clips and visual feedback. |

**Overall:** ChatGPT is the 3D artist and animation author (models, rigs, clips, body mechanics, previews and visual polish). Claude is the gameplay and animation systems engineer (controls, state, game-driven motion, timing, physics and integration). Both collaborate on authentic lacrosse-specific moves. The folder ownership and review rules in [AGENTS.md](AGENTS.md) still apply; do not independently edit the other assistant's area or move the gameplay stick, pocket or collider to match art.

## Routing requests

1. Before starting an animation-related task, read this chart and AGENTS.md, and check the latest repository documentation for existing work.
2. If the request belongs primarily to the other assistant, pause before making changes. Tell Christian which assistant owns it, why, and offer a short copy/paste handoff prompt. For example: "Hey Christian, according to our Animation Responsibility Chart, this is ChatGPT's animation-authoring task. I'd recommend taking it there; Claude can integrate the approved clip afterward."
3. For shared tasks, explain the split, complete only your assigned portion, and leave a handoff for the other assistant. Identify the relevant reference, files or commit, rig/clip requirements, event timing or input/state requirements, and pending tests. Do not assume that the other assistant can see your conversation or memory.
4. If Christian explicitly chooses a different assignment, honor that override, while retaining the repository's file-ownership, review and testing rules. Ask only when the scope/ownership remains unclear or a cross-owner change needs coordination.
5. Do not treat a redirect as a hard refusal. Help Christian get to the right workflow, and provide feedback or review when requested without duplicating the other assistant's work.

## Preferred motion-authoring workflow

1. Study real lacrosse movement references supplied or approved by Christian.
2. Identify and reconstruct key poses/timing, or explore video-based motion capture where feasible. Do not claim motion capture was performed if poses were authored manually.
3. Retarget the motion to the current stylized player or goalie rig, preserving agreed proportions, equipment clearance and existing gameplay grip/pocket constraints.
4. Preview at intended gameplay speed and obtain Christian's visual approval. Check stride length, foot planting, weight transfer, direction changes and stick/hand alignment as applicable.
5. Claude integrates the approved motion with the game-driven rig, input, animation states, release/save/face-off events and transitions. ChatGPT reviews visual behavior and revises art assets as needed. Follow AGENTS.md for Unity tests and report actual test limitations before merging risky changes.

Keep the original reference, editable art source and relevant runtime asset paths in the handoff so the two assistants can iterate without rebuilding work unnecessarily.

## Overrides so far

- 2026-12-27: Christian had Claude do the shuffle footwork, defensive stance, wind-up twist and pass follow-through in `FieldPlayerLocomotion.cs` and `CarryShootV41.cs`. In the stance the feet now come from code (`ShuffleFeet.cs`), not from the shuffle clips. ChatGPT: please pull before editing those two files, and review how it looks. The default assignments above have not changed.

- 2027-01-01: Christian had Claude fix the running posture and the face-off crouch (`FieldPlayerLocomotion.Posture`). The clips are unchanged. ChatGPT: please pull before editing that file, and review how it looks. The default assignments above have not changed.

- 2027-01-01: Christian had Claude make the legs run, hips open, when he moves sideways in the stance (`FieldPlayerLocomotion.Apply`), so no foot drags. The clips are unchanged. ChatGPT: please pull before editing that file, and review how it looks. The default assignments above have not changed.

- 2027-01-01: Christian had Claude do the body of the jump shot from his footage (`JumpShotPose.cs`, `FieldPlayerLocomotion.Jump`). The V4.1 clips are unchanged and still carry the stick. ChatGPT: please pull before editing those files, and review how it looks. The default assignments above have not changed.
- 2027-01-01: Christian had Claude fix how field players' arms hold the stick (`BasePlayerFieldPreview.Arm`). The clips are unchanged. ChatGPT: please pull before editing that file, and review how it looks. The default assignments above have not changed.
- 2027-01-01: Christian had Claude make the field players' heads turn on their own (`HeadLook.cs`, called from `FieldPlayerLocomotion.Apply`; the old glances in `AthleticMotion` and `RunStyle` are gone). The clips are unchanged. ChatGPT: please pull before editing those files, and review how it looks. The default assignments above have not changed.
- 2027-01-01: Christian had Claude do the run without a stick and the one-handed stick pickup (`FieldPlayerFreeArms.cs`, `StickGrab.cs`, `BasePlayerFieldPreview`). The clips are unchanged. ChatGPT: please pull before editing those files, and review how it looks. The default assignments above have not changed.
- 2027-01-01: Christian had Claude keep the waist on the hips when he runs sideways in the stance (`FieldPlayerLocomotion`: `Apply`, `Defend`, `Untwist`, `CurveBack`). The clips are unchanged. ChatGPT: please pull before editing that file, and review how it looks. The default assignments above have not changed.

## Recall phrase

In either assistant's project chat, Christian can say: **"Bring up the Lacrosse Arcade animation responsibility chart."** Read this file from the shared repository and display the current chart. The repository is the source of truth; no shared chat memory or automatic agent-to-agent messaging is assumed.
