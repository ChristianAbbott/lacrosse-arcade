# Lacrosse game: ideas and to-do list

Style goal: quick to learn, hard to master (like Just Volleyball), but with the real skills a lacrosse player has.
Add to this list whenever you think of something. Mark things done by moving them to "Done".

## Ideas not built yet

- [ ] **Penalty box / man-up:** a hard hit to the head or repeated fouls send a player off for 30 s, and the other team plays a man up. (Right now a foul from behind only freezes the checker for 1.5 s.)
- [ ] **Bounce shots:** aim low and the ball skips off the grass. A low shot should beat the goalie more often than a high one.
- [ ] **Quick-stick shots:** catch and shoot in one motion without stopping.
- [ ] **Coordinated slides:** a second defender steps up when the carrier beats his man, leaving the open man a good look. (Bots only do a simple version now.)
- [ ] **Fast-break outlet after saves:** the goalie gets a short window to throw a quick outlet pass, and the defense pushes up the field in a clear.
- [ ] **More fouls with whistles:** pushes, slashes, illegal screens.
- [ ] **Stick tilt on the model:** hold the stick on a diagonal like in the reference photos, so the hands and stick look more natural.

## Tuning numbers (where to change feel)

| Feel | Where | Current |
|---|---|---|
| Shot clock length | `LacrosseMatch.ShotClockSecs` | 30 s |
| Points to win | `LacrosseMatch.WinScore` | 7 |
| Two-point arch radius | `LacrosseMatch.ArchR` | 7.5 m |
| Goal size (square) | `FieldBuilder` GoalHalfW / GoalHeight | 2.4 m x 2.4 m |
| Bot skill | `LacrosseMatch.botSkill` | 0.6 |
| Goalie catch reach | `Athlete.TryPickup` (goalie) | 0.42 / 0.6 / 1.0 m |
| Stance speeds | `Athlete.Locomote` | forward 7.8, side 5.9, back-pedal 5.0 |
| Stick check strip chance | `Athlete.ResolveStickCheck` | 40% (52% from the stance) |
| Run turn rate | `Athlete.Locomote` | 520 to 210 deg/s |

## Done

- Square PLL-style goal, crease, white-line field, two-point arch
- Twin-stick aim, charge-and-release shooting, stick hand switch
- Knockdowns and yard sales
- Defensive stance, manual stick checks, sticks-up blocks
- Out-of-bounds possession rules (pass vs shot, carrier out of bounds)
- Goalie clears to open teammates
- Face-offs, shot clock, ground-ball scoops and scrums, cradling, pocket passes
- Foul for a body check from behind
- Generated sound effects (whistle, crack, hit, horn, whoosh)
- Directional running, back-pedal and side shuffle
