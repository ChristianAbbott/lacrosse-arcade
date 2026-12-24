# Where to change what

Change one number, press Play, and see how it feels. If it gets worse, put the old number back.
All files are in `Assets/Scripts/Lacrosse/`. To find a line, open the file and search (Ctrl+F) for the text in the **Search for** column.

## Match rules
| What | File | Search for | Now |
|---|---|---|---|
| Points to win | `LacrosseMatch.cs` | `WinScore =` | 7 |
| Shot clock | `LacrosseMatch.cs` | `ShotClockSecs =` | 30 s |
| Pause after a dead ball | `LacrosseMatch.cs` | `RecoupSecs =` | 2 s |
| Two-point arch distance | `LacrosseMatch.cs` | `ArchR =` | 9.5 m |
| Game lengths in Settings | `GameSettings.cs` | `Lengths =` | 90, 150, 240 s |
| Bot skill for Rookie, Pro, All-Star | `GameSettings.cs` | `BotSkills =` | 0.35, 0.6, 0.85 |

## Movement
| What | File | Search for | Now |
|---|---|---|---|
| Run speed (with ball, goalie, without ball) | `Athlete.cs` | `speed = HasBall ?` | 6.6, 6.2, 7.8 |
| Shuffle speed (back, side, forward) | `Athlete.cs` | `speed = fd <` | 5.0, 5.9, 7.8 |
| How fast you turn (standing, at full speed) | `Athlete.cs` | `turnRate = Mathf.Lerp` | 520, 210 degrees per second |
| Time between dashes | `Athlete.cs` | `dashReadyAt = Time.time + 1.5f` | 1.5 s |
| Camera turn speeds in Settings | `GameSettings.cs` | `TurnRates =` | 90, 150, 220 |

## Shooting
| What | File | Search for | Now |
|---|---|---|---|
| Shot speed (quick stick, weakest to full wind-up) | `Athlete.cs` | `float speed = (quick ?` | 19, 15 to 31 |
| How far a shot carries | `Athlete.cs` | `maxRange = quick ?` | 13 m, 10 to 44 m |
| Time to aim after releasing (quick, charged) | `Athlete.cs` | `aimEndAt =` | 0.14 s, 0.2 to 0.4 s |
| Time to fill the wind-up | `Athlete.cs` | `dt / 0.9f` | 0.9 s |
| Base shot miss distance | `Athlete.cs` | `float err = 0.10f` | 0.10 m, plus penalties on the lines below it |
| How floaty the ball is (lower is flatter) | `Ball.cs` | `gravityScale =` | 0.45 |
| Bounce shot height and speed kept | `Ball.cs` | `BounceUp =` | 0.72, 0.88 |

## Checks and big hits
| What | File | Search for | Now |
|---|---|---|---|
| Stick check strength (normal, from stance) | `Athlete.cs` | `stance ? 0.52f : 0.40f` | 0.40, 0.52 (the hit angle, your build and bot skill also change the odds) |
| Time between stick checks | `Athlete.cs` | `checkReadyAt = Time.time +` | 1 s |
| Dropped-stick chance on a check (normal, from stance) | `Athlete.cs` | `by.stance ? 0.35f : 0.22f` | 22%, 35% |
| How hard a hit must be to knock someone down | `Athlete.cs` | `bool knockdown =` | 16 (rare), 21.5 (likely) |

## Goalie
| What | File | Search for | Now |
|---|---|---|---|
| Reaction time | `Athlete.cs` | `Random.Range(0.2f, 0.42f)` | 0.2 to 0.42 s |
| Catch reach (hard, medium, slow ball) | `Athlete.cs` | `float r = sp >` | 0.42, 0.6, 1.0 m |
| Stick side against off side reach | `Athlete.cs` | `r *= dsd` | 1.2, 1.1 |
| How far out of the goal they step | `Athlete.cs` | `outD = Mathf.Lerp` | 0.9 to 2.0 m |
| Turn toward a save | `AthleteGoalie.cs` | `SaveTurn =` | 45 degrees |
| Recovery after a full-stretch save (higher is slower) | `AthleteGoalie.cs` | `RecoverSecs =` | 1.8 s |
| Recovery after a tiny save, as a share of that | `AthleteGoalie.cs` | `ShallowRecover =` | 0.4 |
| Recovery speed after a catch, deflection, miss | `AthleteGoalie.cs` | `CatchRecover =` | 1.45, 1.18, 0.83 |
| Penalty for low then high (0 = none, 1 = most) | `AthleteGoalie.cs` | `RiseCost =` | 0.95 |
| Penalty for side to side (0 = none, 1 = most) | `AthleteGoalie.cs` | `ReverseCost =` | 0.75 |
| How fast he shakes the penalty off once moving (higher is easier for him) | `AthleteGoalie.cs` | `DriveBuild =` | 1.6 |
