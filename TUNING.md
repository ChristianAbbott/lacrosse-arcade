# Where to change what

Change one number, press Play, and see how it feels. If it gets worse, put the old number back.
All files are in `Assets/Scripts/Lacrosse/`. To find a line, open the file and search (Ctrl+F) for the text in the **Search for** column.

## Match rules
| What | File | Search for | Now |
|---|---|---|---|
| Points to win | `LacrosseMatch.cs` | `WinScore =` | 7 |
| Shot clock | `LacrosseMatch.cs` | `ShotClockSecs =` | 30 s |
| Pause after a dead ball | `LacrosseMatch.cs` | `RecoupSecs =` | 2 s |
| Stance and shuffle: seconds a foot is in the air (easing in, backward, sideways), and how high it skims going sideways | `ShuffleFeet.cs` | `SlowStep =`, `BackStep =`, `SideStep =`, `HighSide =` | 0.28, 0.26, 0.27 s; 0.05 m |
| Shuffle: closest and widest his feet get, and how far he moves over a foot before it glides with him | `ShuffleFeet.cs` | `Closest =`, `Widest =`, `Range =` | 0.44, 0.84, 0.34 m |
| Cutting back: braking that counts as a cut, and how long the outside foot takes to get down and stays there | `ShuffleFeet.cs` | `CutHard =`, `Stab =`, `Hold =` | 25 m/s2; 0.11, 0.10 s |
| Bot defenders: how far off his spot he sets off after it, and where he stops | `FootworkAi.cs` | `GoAt =`, `StopAt =` | 0.45, 0.12 m |
| Bot defenders: when he gets into his stance near his spot off the ball, and when he runs again; how much nearer the carrier before he squares up after a run | `AthleteAi.cs` | `SetWithin =`, `SetUntil =`, `SquareUp =` | 1.9, 3.2 m; 1 m |
| Stance: speed sideways where his hips open and his legs run instead of shuffling, and where they shuffle again | `Art/Runtime/FieldPlayerLocomotion.cs` | `StrideFrom =`, `StrideUntil =` | 2.2, 1.6 m/s |
| Stance: length of those running steps when he is slow, and how much his body bounces | `Art/Runtime/FieldPlayerLocomotion.cs` | `ShortStride =`, `StanceBounce =` | 0.7 of a full stride; 0.014 m |
| Stance: how much of the turn of his legs his hips and chest take along when he runs sideways (more chest = less twist, but the far hand may not reach the stick) | `Art/Runtime/FieldPlayerLocomotion.cs` | `HipsWithLegs =`, `ChestWithLegs =` | 0.62, 0.2 |
| Shuffle: how far his hips drop and his chest gives as he lands (all of it in a cut, `Settle =` 0.4 of it in a plain step) | `Art/Runtime/FieldPlayerLocomotion.cs` | `LandSink =` | 0.06 m, 4 degrees |
| Stance: feet from the middle, squat, how far the chest comes up (attacker, defender) | `Art/Runtime/FieldPlayerLocomotion.cs` | `FeetWide =`, `SquatDown =`, `ChestUp =` | 0.25, 0.27 m; 0.035, 0.06 m; 4, 8 degrees |
| The most his shoulders turn from his hips | `Art/Runtime/FieldPlayerLocomotion.cs` | `TwistMost =` | 42 degrees |
| Two-point arch distance | `LacrosseMatch.cs` | `ArchR =` | 13.5 m |
| Replay speed before the shot, in flight, and at the shot, goal or foul | `Replay.cs` | `LeadSpeed =` | 0.75, 0.45, 0.25 of real time |
| How long a replay takes | `Replay.cs` | `Longest =` | 5 s (it starts early enough to fill them; longer clips are sped up) |
| How much a replay shows before and after a goal, a foul | `Replay.cs` | `GoalLead =`, `FoulLead =` | 1 and 0.3 s, 1.1 and 0.6 s |
| Moment before the replay after a foul, a goal | `LacrosseMatch.cs` | `FoulPause =` | 0.7, 1.1 s |
| Game lengths in Settings | `GameSettings.cs` | `Lengths =` | 90, 180, 240 s |
| Room given on a dead ball | `MatchRestarts.cs` | `DeadBallRoom =` | 4.6 m |
| Set restart: how long everybody holds, how far past midfield the ball starts | `MatchRestarts.cs` | `SetSecs =`, `RestartPast =` | 1.2 s, 3 m |
| Ring sizes under your player and the ball carrier | `PlayerRings.cs` | `YourSize =` | 1.15, 1.75 m |
| Bot skill for Rookie, Pro, All-Star | `GameSettings.cs` | `BotSkills =` | 0.35, 0.6, 0.85 |

## Practice: the defense end
| What | File | Search for | Now |
|---|---|---|---|
| Where the bot starts: how far out from the cage, and to the side | `PracticeDefense.cs` | `BotOut =` | 15 m, 6 m |
| How near and for how long you must be set before he goes | `PracticeDefense.cs` | `ReadyNear =` | 10 m, 0.6 s |
| How long he may hold the ball, and the wait between reps | `PracticeDefense.cs` | `RepMost =`, `BetweenReps =` | 14 s, 1.6 s |
| How close he comes before a move, and how long he sizes you up | `PracticeDefense.cs` | `MoveFrom =`, `ThinkWorst =` | 3 m, 1.1 to 0.45 s by difficulty |
| When he stops waiting for a clean look and shoots | `PracticeDefense.cs` | `ForceAfter =` | 9 s, from 13 m |

## Movement
| What | File | Search for | Now |
|---|---|---|---|
| Run speed (with ball, goalie, without ball) | `Athlete.cs` | `speed = HasBall ?` | 6.6, 6.2, 7.8 |
| Shuffle speed (back, side, forward) | `Athlete.cs` | `speed = fd <` | 5.0, 5.9, 7.8 |
| Offense's side shuffle, and how hard it cuts back | `Athlete.cs` | `SideHop =` | 5.9 m/s (a tenth less with the ball), 75 |
| Defense: the slow and fast shuffle, and the stick tilt under which it is the slow one (the side run is the fast one plus sprint) | `Athlete.cs` | `SlowSlide =`, `FastSlide =`, `SlowTilt =` | 2.8, 5.3 m/s; 0.8 (0.75 to drop into the slow one, 0.85 to leave it) |
| How fast you turn (standing, at full speed) | `Athlete.cs` | `TurnRateStill =` | 540, 310 degrees per second |
| The fastest the body comes round, field player and goalie (not on shots, throws, dodges) | `Athlete.cs` | `BodyTurn =` | 420, 300 degrees per second |
| How much a bot slows when he is going round in circles | `Athlete.cs` | `CircleSlow =` | up to 65% |
| How much slower than full pace bots without the ball run (each man's own, and what comes and goes) | `AthleteSprint.cs` | `PaceSpread =` | up to 5%, up to 4% |
| Camera lean toward the cage in the ball carrier's shuffle (behind, wide view) | `CameraRig.cs` | `CageLeanBehind =` | 16, 7 degrees at most |
| How much of the way to the cage it leans, and how slowly | `CameraRig.cs` | `CageShare =`, `CageLeanSecs =` | 0.4, 0.45 s |
| Swing toward the cage in a wind-up: how soon it is there, how far short of the cage it stops (behind, wide view) | `CameraRig.cs` | `AimTurnSecs =`, `AimSlackBehind =` | 0.16 s, 10 and 32 degrees |
| How long the view stays after the shot, and how slowly it goes back | `CameraRig.cs` | `AimHold =`, `AimBackSecs =` | 0.45, 0.35 s |
| CAMERA FOLLOWS THE PLAY: how far off the middle the ball may be, the fastest it turns, how long it waits after you turn it | `CameraRig.cs` | `FollowSlackBehind =`, `FollowMost =`, `FollowRest =` | 18 (wide view 22) degrees, 80 degrees per second, 2 s |
| Cradles a second in the shuffle (before the pace below) | `AthleteCarryShoot.cs` | `ShuffleCradle =` | 1.75 |
| How fast the stick cradles against his steps (1 = one to a stride) | `AthleteCarryShoot.cs` | `CradlePace =` | 0.8 |
| How much pace the ball keeps off the bleachers, trees and so on | `Surroundings.cs` | `Bouncy =` | 0.55 |
| Time between dashes | `AthleteActions.cs` | `dashReadyAt = Time.time + 1.5f` | 1.5 s |
| Solo camera: how far back, how high, how far ahead it looks | `CameraRig.cs` | `BehindPlayer(5.6f` | 5.6, 3.2, 6 m (behind-player view: 8.5, 5.4, 7) |
| Camera turn speeds in Settings | `GameSettings.cs` | `TurnRates =` | 90, 150, 220 |

## Shooting
| What | File | Search for | Now |
|---|---|---|---|
| Shot speed (quick stick, weakest to full wind-up) | `AthleteControl.cs` | `float speed = (quick ?` | 23, 15 to 33 |
| How far a shot carries | `AthleteControl.cs` | `maxRange = quick ?` | 13 m, 10 to 44 m |
| Time to aim after releasing (quick, charged) | `AthleteControl.cs` | `AimQuick =`, `AimLight =`, `AimFull =` | 0.1 s, 0.1 to 0.18 s |
| Time to fill the wind-up | `AthleteControl.cs` | `FullChargeSecs =` | 0.36 s |
| How long before the catch a flick still counts as a quick stick | `AthleteControl.cs` | `QuickAsk =` | 0.6 s |
| Speed a wind-up costs | `AthleteControl.cs` | `WindSlow =` | 10% at full |
| How long a shot on the run or off a dodge keeps that speed, and the most it keeps | `AthleteControl.cs` | `RunShotSecs =`, `RunShotMost =` | 0.6 s, 8.5 m/s |
| How late the keeper is to a quick stick off a pass across the cage | `AthleteActions.cs` | `CrossLate =` | up to 0.24 s |
| Where bots look to shoot from: in close, inside the arch (the rest is for two) | `AthleteAi.cs` | `InsideShare =`, `MidShare =` | 30%, 40% |
| How readily a bot takes an open look: in close, inside the arch, for two | `AthleteAi.cs` | `LikeClose =` | 0.7, 0.45, 0.4 |
| Chance a bot shoots a pass out of the air, and from how far | `AthleteAi.cs` | `OneTimer =`, `OneTimerFrom =` | 65%, 8.5 m |
| Aim target size (quick stick; no charge to full charge; per metre of range) | `AthleteControl.cs` | `float err = quick ?` | 0.14; 0.22 to 0.06; 0.022 quick, 0.018 to 0.006 |
| How long the ball takes to flow out of the stick | `Ball.cs` | `FlowSecs =` | 0.12 s |
| Extra miss distance (pressure, running, corners) | `AthleteControl.cs` | `err += 0.15f` | added to the aim target size above |
| How floaty the ball is (lower is flatter) | `Ball.cs` | `gravityScale =` | 0.45 |
| Speed kept while turning, and acceleration lined up and cutting | `Athlete.cs` | `TurnSpeedKept =`, `RunAccel =` | 0.55; 32, 50 |
| Lean into a cut and the dip on the plant | `Tumble.cs` | `LeanPerAccel =`, `PlantDip =` | 0.3, up to 16 degrees (a quarter of it in the stance, `StanceLean =`); 14 degrees |
| How early a dodge or dash can be pressed | `AthleteMoves.cs` | `MoveBuffer =` | 0.25 s |
| Heights that pick the goalie's save clip | `AthleteGoalie.cs` | `LowSaveHeight =`, `HighSaveHeight =` | 0.75 m, 1.45 m |
| Sprint extra speed at first and at the top, and time to get there | `AthleteSprint.cs` | `SprintBoostStart =`, `SprintBuildSecs =` | 10% to 32%; 0.9 s |
| Seconds of sprint in a tank, seconds to refill | `AthleteSprint.cs` | `SprintLasts =`, `StaminaRefill =` | 3, 7 |
| How long and how slow when gassed | `AthleteSprint.cs` | `TiredSecs =` | 3 s at 60% |
| Speeds for the high cradle | `AthleteCarryShoot.cs` | `HighAbove =` | 2.2 to 5.2 m/s |
| Speeds for the planted and the running shot | `AthleteCarryShoot.cs` | `PlantBelow =` | 1 and 3 m/s, blended between |
| How long the follow-through lasts (charged, quick) | `AthleteCarryShoot.cs` | `FollowSecs =` | 0.62, 0.45 s |
| How long you run on after a shot before the left stick steers again | `AthleteControl.cs` | `RunOnSecs =` | 0.25 s |
| Bounce shot height and speed kept | `Ball.cs` | `BounceUp =` | 0.72, 0.88 |
| How soon the goalie drops his stick for a bounce shot, picked per shot | `AthleteGoalie.cs` | `BounceDropSoonest =`, `BounceDropLatest =` | 0.22 to 0.26 s |
| Extra time before he reads which side it comes up on | `AthleteGoalie.cs` | `BounceReadExtra =` | 0.12 s |

## Checks and big hits
| What | File | Search for | Now |
|---|---|---|---|
| Stick check strength (normal, from stance) | `AthleteAi.cs` | `stance ? 0.52f : 0.40f` | 0.40, 0.52 (the hit angle, your build and bot skill also change the odds) |
| Time between stick checks | `AthleteAi.cs` | `checkReadyAt = Time.time +` | 1 s |
| How much more open a player winding up is: added strip chance, shield angle, extra hit speed, knockdown multiplier | `AthleteHits.cs` | `LoadingStrip =`, `LoadingImpact =` | 0.15, -0.7, 1 m/s, 1.3 |
| Sprint tank every stick check costs, and the wait before it refills | `AthleteSprint.cs` | `CheckCost =`, `CheckPause =` | 0.25, 1.2 s |
| How long after losing it before a player can take back the ball, the stick, and either one after being put down | `AthleteActions.cs` | `LostBall =`, `LostStick =`, `LostGripGettingUp =` | 2.5 s, 2 s, 1 s |
| Double team: how close, and what it adds to a check | `AthleteCrowd.cs` | `DoubleReach =`, `DoubleStripBonus =` | 2.4 m, +0.2 |
| Double team: losing it without a check (how close, chance a second driving in, standing) | `AthleteCrowd.cs` | `SqueezeReach =`, `SqueezeInto =` | 2 m, 0.7, 0.2 (L2 halves) |
| How far out bot defenders meet the carrier in an even game, and how far the situation moves it | `TeamDefense.cs` | `PickUpAt =`, `PickUpSwing =` | 12 m, 7 m |
| Urgency at which bots hunt the ball and deny passes | `TeamDefense.cs` | `ChaseAt =` | 0.6 |
| Where the bots stop the ball on a fast break | `TeamDefense.cs` | `BreakPickUp =` | 10 m |
| How squarely the stick must face a checker to be reached in a dodge (higher = safer dodges) | `AthleteMoves.cs` | `ShowingDot =` | 0.3 |
| How far out off-ball defenders may stand | `TeamDefense.cs` | `ShellOut =` | 11 m |
| R2 pass: below this is a lob, above this a zip | `Controls.cs` | `LobBelow =` | 0.75, 0.95 of the trigger |
| How much better a teammate's shot must be for a bot to feed him | `AthleteAi.cs` | `BetterBy =` | 0.45 |
| How soon a check can land, and when it no longer can | `DefensePoser.cs` | `ContactAt =`, `WindowEnds =` | 0.12, 0.28 s (picture only: keep the same as `ResolveStickCheck`) |
| How fast the stick goes up and comes down | `DefensePoser.cs` | `RaiseSecs =` | 0.2, 0.24 s |
| How fast a check blends in and out | `DefensePoser.cs` | `CheckInSecs =` | 0.09, 0.12 s |
| Speed where a defender stops using short shuffle steps, and where he fully runs | `DefensePoser.cs` | `OwnFeetBelow =` | 2.35, 3 m/s |
| How fast a drop step plays, the wait before another, and how fast he must go back to start one | `DefensePoser.cs` | `TurnSpeed =`, `GiveGround =` | 75 frames a second, 1.6 s; 2.5 m/s |
| Defender's shuffle: how often his hips, chest and stick rock at most, and how much of it is left at pace (higher looks jittery) | `DefensePoser.cs` | `FastestStep =`, `BodyAtPace =` | 1.8 times a second; 0.3 from 3 m/s |
| Dropped-stick chance on a check (normal, from stance) | `AthleteActions.cs` | `by.stance ? 0.35f : 0.22f` | 22%, 35% |
| How hard a hit must be to knock someone down (softest, hardest) | `AthleteHits.cs` | `SoftestKnockdown =` | 8.5, 14 (a running check is 7.8, a sprinting one 10, head-on 14 or more) |
| How often it does (at those two; 70% as often into his shielded side, `ShieldedKnock =`) | `AthleteHits.cs` | `SoftKnockChance =` | 25%, 100% |
| How close to a loose ball a man without it can be hit | `AthleteHits.cs` | `LooseBallRange =` | 5 m |
| How far a flattened player slides (softest, hardest hit) | `AthleteHits.cs` | `ShortSlide =` | 9.5, 12.5 (about 2.3 and 3.9 m) |
| How far he comes off the ground (softest, hardest hit) | `Tumble.cs` | `SoftLift =` | 1.6, 3.0 |
| How much a hit spins him round | `Tumble.cs` | `MaxTwist =` | 2.2 |
| How long getting up takes | `Tumble.cs` | `GetUpSecs =` | 1 s (part of the 1.5 s he is down) |
| How far he folds on a hit that frees the ball (stick check, body) | `AthleteActions.cs` | `stickCheck ? 14f : HardFold` | 14, 42 degrees |
| How fast a hit knocks him back, and how far he folds, when he stays up (softest, hardest) | `AthleteHits.cs` | `SoftShove =`, `SoftFold =` | 3.5, 6.5 m/s; 22, 42 degrees |
| How long his feet do not drive after a hit | `AthleteHits.cs` | `ShoveSecs =` | 0.28 s |
| How often a bot carrier slips a body check (worst bots, added by skill) | `AthleteAi.cs` | `LungeDodge =` | 15%, 35% |
| R1 is a body check: how close, and from what speed | `AthleteHits.cs` | `BodyReach =` | 1.5 m, 6.5 m/s |
| How long the crease line does not hold a man who was hit | `AthleteCrease.cs` | `CreaseOpenSecs =` | 0.55 s |
| Shoving the carrier near a goal: how far out, how close, share of the drive, slowest and fastest | `AthleteCrease.cs` | `PushZone =`, `LeanReach =`, `PushShare =`, `PushLeast =` | 6.5 m, 1.45 m, 0.6, 1.8 and 3.5 m/s |
| Arching pass: how far it bows above a straight line (short, long), how near you must aim | `AthleteActions.cs` | `LobRiseShort =`, `LobCone =` | 1.5 and 2.5 m, 0.5 (60 degrees) |
| Arching pass: speed along the ground | `AthleteActions.cs` | `LobPace =` | 24 m/s |
| Jump shot: how long it takes, how high, seconds on the planted foot first | `AthleteMoves.cs` | `AirSecs =`, `PlantSecs =` | 0.6 s, 0.7 m, 0.1 s |
| Jump shot: the soonest and latest the ball leaves after the button | `AthleteMoves.cs` | `JumpSoonest =`, `JumpRelease =` | 0.3, 0.46 s |
| Jump shot: how far hips and chest turn, the lean, and where both feet go, frame by frame | `Art/Runtime/JumpShotPose.cs` | `Keys =` | hips 78 degrees away, then 30 past; lean 18 back, then 42 over |
| Jump shot: how long the landing foot stays put, in time and in distance | `Art/Runtime/JumpShotPose.cs` | `HoldSecs =`, `HoldPast =` | 0.08 s or 0.3 m past it |
| Hands on the stick: how far a hand slides along the shaft to be in reach (top, bottom), and how far the shoulder gives | `Art/Runtime/BasePlayerFieldPreview.cs` | `ArmTopSlide =`, `ArmLowSlide =`, `ArmShoulder =` | 0.22, 0.25, 0.075 m |
| Hands on the stick: how far a wrist bends before the elbow swings to help, and how far it may swing | `Art/Runtime/BasePlayerFieldPreview.cs` | `ArmWrist =`, `ArmSwing =` | 30, 75 degrees |
| Pass: seconds from the button to the ball leaving, and the extra for turning right round | `AthleteCarryShoot.cs` | `PassWind =`, `PassTurnWind =` | 0.2, up to 0.1 s |
| Pass: how much of the shot wind-up it uses, and how far his chest may stay off the throw | `AthleteCarryShoot.cs` | `PassCoil =`, `PassOpen =` | 0.45, 40 degrees |
| Pass follow-through: how long, how long it stays out | `AthleteCarryShoot.cs` | `PassFollowSecs =`, `PassHold =` | 0.42, 0.14 s |
| Pass follow-through: where the bottom hand ends, which way the stick points, how quickly it gets there | `Art/Runtime/CarryShootV41.cs`, `AthleteCarryShoot.cs` | `PassButt =`, `PassPush =` | by his other hip, out after the ball, 0.055 s |
| Where a receiver shows the head of his stick (side, height, ahead) | `AthleteCatch.cs` | `TargetSpot =` | 0.68, 1.85, 0.5 m |
| Catching: room kept round the drawn helmet and chest, how fast it follows the helmet, furthest reading it believes | `AthleteCatch.cs` | `0.35f - (p - helmetAt)`, `0.27f -`, `HelmetFollow =`, `HelmetAstray =` | 0.35, 0.27 m, 20 a second, 0.8 m |
| Catching: fastest the shaft of a held reach may swing (radians a second) | `AthleteCatch.cs` | `HeldTurn =` | 15 |
| Catching: how near the middle of the pocket the ball must come, how far he can reach, how fast the head moves | `AthleteCatch.cs` | `CatchWithin =`, `ReachFar =`, `ReachPace =` | 0.33 m, 1.15 m, 14 m/s |
| Catching: how early he goes for it, how long the reach takes, lowest pass he takes out of the air | `AthleteCatch.cs` | `SeeCatch =`, `ReachSecs =`, `LowestCatch =` | 0.5 s, 0.3 s, 0.35 m |
| Catching: least time to get the stick from the carry into the reach | `AthleteCatch.cs` | `LeastEnter =` | 0.1 s |
| Catching: the stick gives with the ball (how long, how far) | `AthleteCatch.cs` | `GiveSecs =`, `GiveMost =` | 0.18 s, 0.24 m |
| Catching: how far his chest opens to the ball, how fast | `AthleteCatch.cs` | `OpenMost =`, `OpenRate =` | 40 degrees, 220 a second |
| Catching: the body stays upright while he reaches (seconds to straighten, to lean again) | `AthleteCatch.cs`, `Tumble.cs` | `dt / (reachOn ?` | 0.12, 0.25 s |
| How hard a pass can bend to the receiver, and when it flies free | `BallPass.cs` | `BendMost =`, `BendUntil =` | 7 m/s2, 0.06 s |
| Keeper's arc: height over a man in the way, most bow, how long he looks for a straight clear first | `AthleteActions.cs`, `AthleteAi.cs` | `KeeperOver =`, `KeeperRiseMost =`, `ArcAfter =` | 3.1 m, 5 m, 1 s |
| How near a pass must come to a raised stick, and to a man in his stance | `AthleteAi.cs` | `UpReach =`, `ReadyReach =` | 1.4, 1.15 m |
| Chance he then catches it, or knocks it down: stick up, in his stance | `AthleteAi.cs` | `UpPick =`, `ReadyPick =` | 35% and 35%, 12% and 20% |
| A bot's share of those chances, and how far ahead a defender reads a pass | `AthleteAi.cs` | `BotPickShare =`, `PickSee =` | 0.35, 0.2 s |
| Slashing: chance from behind, how near the stick must come to his body | `AthleteAi.cs` | `SlashChance =`, `TouchBody =` | 0.15, 0.65 m |
| Leaning a carrier into the crease: how close, how hard, how long he holds, how fast he goes in | `AthleteCrease.cs` | `LeanReach =`, `LeanAfter =` | 1.35 m, 1.5 m/s, 0.3 s, 2.6 m/s |
| How far a knocked-out stick lands (stick check, big hit) | `AthleteActions.cs` | `DropStick(away, Random.Range` | 2.4 to 3.4, 4.2 to 6 m |
| How fast the stick flies and how much it spins | `FlyingStick.cs` | `FlatSpeed =`, `SpinTurns =` | 6.5, 2 turns |
| Picking his stick up: how near he goes for it, and the share of his speed he keeps | `AthleteGrab.cs` | `GrabFrom =`, `GrabPace =` | 1.1 m (further off on the run), 0.75 |
| Picking his stick up: time to bend down (running, standing), and to bring it up | `StickGrab.cs` | `DownSecs =`, `DownMost =`, `UpSecs =` | 0.36, 0.46 s; 0.55 s |

## Ball, stick and sprint feel (looks only)
| What | File | Search for | Now |
|---|---|---|---|
| Outline thickness, stick and ball | `GearLook.cs` | `StickOutline =` | 0.009, 0.013 m |
| Size and place of jersey names and numbers | `JerseyPrint.cs` | `NumberHigh =`, `NameHigh =`, `NameWide =` | 0.15, 0.05, 0.204 of a 1.794 m body |
| How much longer a fast ball gets | `BallFeel.cs` | `StretchMost =` | 0.55 at 30 m/s |
| How flat a caught or bounced ball gets | `BallFeel.cs` | `SquashMost =` | 0.38 |
| How far the ball may move in the pocket | `BallFeel.cs` | `PocketRoom =` | 0.03 m |
| How long the wind trail hangs behind a throw | `BallFeel.cs` | `WindSecs =` | 0.24, curls 0.36 s |
| Slowest throw that leaves a trail | `BallFeel.cs` | `WindAbove =` | 5 m/s |
| Sprint dust: how long, how big | `FootDust.cs` | `KickSecs =` | 0.62 s, 1.0 m |
| Sprint wind: how often, how strong, width in the wide view | `SprintWind.cs` | `Every =`, `Alpha =`, `WidthFar =` | 0.045 s, 0.75, 0.0042 |
| How much longer the sprint stride gets | `FieldPlayerLocomotion.cs` | `LongStride =` | 0.28, from 6.2 to 9.5 m/s |
| How much sideways sway is taken out of the sprint | `FieldPlayerLocomotion.cs` | `SteadyBody =` | 0.65 |
| How different the players' running is (stride, lean, tilt, shoulders, bounce) | `Art/Runtime/RunStyle.cs` | `StrideSpread =` | 9%, 4, 1.5 and 5 degrees, 1.4 cm |
| How far a head turns from the chest, how fast, and how long a turn takes to settle | `Art/Runtime/HeadLook.cs` | `NeckMost =`, `TurnSpeed =`, `TurnSecs =` | 68 degrees, 300 a second, 0.15 s |
| How far round counts as a look over the shoulder (those last 0.5 to 1 s, then he looks where he runs) | `Art/Runtime/HeadLook.cs` | `BackFrom =` | 75 degrees |
| What players look at, and how often: his way, the ball, his man, a teammate, the cage, the open field | `Art/Runtime/HeadLook.cs` | `float ahead =` | running: 1, 1.1, 0.9, 0.3 (0.7 with the ball), 0.2 (0.45), 0.35, a different mix for every player |
| How near a loose ball or the carrier must be for him to watch only that | `Art/Runtime/HeadLook.cs` | `LooseNear =`, `OnHimWithin =` | 6, 5 m |
| Arm swing without the stick: ahead and behind, jogging and sprinting; elbow bend (looks only) | `Art/Runtime/FieldPlayerFreeArms.cs` | `JogFront =`, `SprintFront =`, `JogBend =` | 24 and 42, 42 and 66 degrees; 84, 94 |
| How long a caught ball takes into the pocket | `Ball.cs` | `CatchFlowMost =` | 0.05 to 0.18 s |

## Face-off
| What | File | Search for | Now |
|---|---|---|---|
| Timing of the clamp bar, close calls, scrum and rake | `FaceOff.cs` | `SweepMin =` | 0.55 to 0.75 s a trip; 0.08; 1.5 s; 5.5 m/s |
| How far the winning stick head pushes the other back (looks only) | `FaceOff.cs` | `Drive =` | 0.18 m |
| Gap that keeps two clamped heads edge to edge (looks only) | `FaceOff.cs` | `ClampRoom =` | 0.10 m |
| How fast he comes out of the crouch when he runs: legs, then body (looks only) | `AthleteFaceoff.cs` | `LegsGoSecs =` | 0.14, 0.36 s |
| Helmets this near each other as they get up: he pulls his head back quicker (looks only) | `AthleteFaceoff.cs` | `HeadsFar =` | from 1.5 m, fully at 1.25 m |

## Ground balls
| What | File | Search for | Now |
|---|---|---|---|
| How close the stick head must come to the ball to take it | `AthleteScoop.cs` | `HeadReach =` | 0.3 m |
| How far back from the middle of the head a ball under the stick still counts | `AthleteScoop.cs` | `Rake =` | 0.65 m |
| Slower than this he sets his feet (stationary scoop) | `AthleteScoop.cs` | `SetBelow =` | 3.5 m/s |
| Speed he keeps while he scoops (not while sprinting) | `AthleteScoop.cs` | `ScoopPace =` | 0.85 |
| Help lining up: drift to the side on the run, step when set | `AthleteScoop.cs` | `SideStep =`, `StepSpeed =` | 1.4 and 2.2 m/s |
| How much the back rounds in a scoop, and how far the hips tip (looks only) | `Art/Runtime/FieldPlayerLocomotion.cs` | `BackCurl =`, `HipTip =` | 100 and 22 degrees |
| How much the hips lean along with the chest, and how round the back is (upright, bent right over); looks only | `Art/Runtime/FieldPlayerLocomotion.cs` | `HipShare =`, `BackArch =`, `BackArchBent =` | 0.75; 10 and 62 degrees |
| Face-off crouch: hips up, hips forward (share of his height), and how far the back foot comes in (looks only) | `Art/Runtime/FieldPlayerLocomotion.cs` | `DrawUp =`, `DrawFoot =` | 0.03, 0.03; 0.4 |
| Length of his running steps while bent low for a scoop (looks only) | `Art/Runtime/FieldPlayerLocomotion.cs` | `StepLength =` | 0.6 of a full stride |
| Wait after a missed scoop | `AthleteScoop.cs` | `ScoopAgain =` | 0.2 s |
| How often a scoop is bobbled, and how hard the ball is pushed on | `AthleteScoop.cs` | `BobbleChance =`, `BobblePush =` | 0.08, 4 m/s |
| How far the chest turns away from a check or a defender in his face (L2: all the way) | `AthleteMoves.cs` | `GuardTurnMax =`, `ProtectTurnMax =` | 34, 75 degrees |
| How long after a dodge a shot comes straight off it | `AthleteMoves.cs` | `DodgeShotSecs =` | 0.9 s |
| How far off the line to the cage a dodge may go | `AthleteMoves.cs` | `CageAngle =` | 65 degrees |
| Dodge burst speed (split and face; roll) | `Athlete.cs` | `float ds = Spinning` | 9.5; 8 m/s |
| How far past the posts and bar you can aim (1 = on the frame) | `AthleteControl.cs` | `AimWide =`, `AimHigh =` | 1.35, 1.2 |
| Aim shake on hard shots: wind-up where it starts, most | `AthleteControl.cs` | `ShakeFrom =`, `ShakeMost =` | 0.45, 0.22 m |
| How long a ball just knocked loose can't be caught | `AthleteScoop.cs` | `KnockedLoose =` | 0.2 s |
| Below this a loose ball is scooped, above it caught | `AthleteScoop.cs` | `CatchAgainAt =` | 0.9 m |

## Goalie
| What | File | Search for | Now |
|---|---|---|---|
| Stick on the way to a save: top speed, and how hard he can move it (higher = more saves) | `AthleteGoalie.cs` | `StickFast =`, `StickForce =` | 17 m/s, 330 m/s per second |
| How long he waits before he goes (higher = goes sooner) | `AthleteGoalie.cs` | `GoSooner =`, `GoShare =` | 0.05 s, 1.7 trips |
| How much the stick drifts to the spot while he waits | `AthleteGoalie.cs` | `WaitShare =` | 0.18 |
| How fast the stick punches out at the ball as they meet | `AthleteGoalie.cs` | `PunchOut =` | 2.2 m/s |
| How the stick gives with a caught ball: push, how far, how firm | `AthleteGoalie.cs` | `GivePush =` | 0.09, 0.009, 22 |
| How quickly the stick comes back to the guard | `AthleteGoalie.cs` | `GuardPull =` | 9 |
| How far he sinks for a low shot, and comes up for a high one | `AthleteGoalie.cs` | `SaveSink =` | 0.38, 0.12 m |
| As high as his hands go for a low save | `AthleteGoalie.cs` | `HandsHighest =` | 1.22 m |
| How softly the keeper follows the ball: normally, and while the other team swings it | `AthleteGoalie.cs` | `StandEase =`, `SlideEase =` | 0.16, 0.32 s |
| How softly he follows the ball around the goal | `AthleteGoalie.cs` | `StandEase =` | 0.16 s |
| Where the goalie's hands go for a high and a low save | `AthleteGoalie.cs` | `Vector3 hold =` | 1.3, 1.05 m up |
| Reaction time | `AthleteGoalie.cs` | `ReadSoonest =`, `ReadLatest =` | 0.13 to 0.26 s |
| First step toward a shot, before he has read it | `AthleteGoalie.cs` | `StepSoonest =`, `StepLatest =` | 0.06 to 0.12 s |
| How far the stick goes in that step, low and high shots (higher = more saves in the corners) | `AthleteGoalie.cs` | `StepLow =`, `StepHigh =` | 0.8, 0.4 |
| The least of that, picked per shot, and the share on the stick side | `AthleteGoalie.cs` | `StepLeast =`, `StepStick =` | 0.62, 0.85 |
| How far off his read is, stick side and off side | `AthleteGoalie.cs` | `StickSideMiss =`, `OffSideMiss =` | 0.55, 1.4 |
| How big the misread is, side to side and up and down (before the line above; higher = more misses) | `AthleteAi.cs` | `goalieNoiseStickX =`, `goalieNoiseStickY =` | 0.1 + 0.22, 0.12 + 0.25 m (the second part shrinks with difficulty) |
| How far out in front he meets a shot, and the least | `AthleteGoalie.cs` | `MeetAhead =`, `MeetLeast =` | 0.8, 0.6 m |
| His body for a shot: size and bounce of helmet, chest, arms, legs, feet | `GoalieBodyV1.cs` | `void Report(` | radius 0.09 to 0.37 m, bounce 0.28 to 0.5 |
| Speed a ball keeps sliding along him, and how far a hard shot rocks him back | `AthleteGoalieBody.cs` | `BodyRub =`, `JoltMost =` | 0.75, 9 degrees |
| How wide he is for a slow ball | `Athlete.cs` | `a.cc.radius =` | 0.33 m |
| How far inside the rim the ball has to be to go in (higher = more rim shots) | `AthleteGoalieContact.cs` | `MouthRub =` | 0.05 m |
| How hard the ball comes off the rim, net and gloves | `AthleteGoalieContact.cs` | `RimBounce =` | 0.45, 0.15, 0.2 of its speed |
| Loose balls he goes for: top speed, and how far past his crease spot | `AthleteGoalie.cs` | `LooseSlow =`, `LooseReach =` | 9 m/s, 0.95 m |
| Clear: wind-up, and the last part where the stick comes through | `AthleteGoalie.cs` | `ClearWind =`, `ClearWhip =` | 0.36, 0.08 s |
| The keeper's cradle: turn, pace, sway | `AthleteGoalie.cs` | `CradleTurn =` | 24 degrees, 8, 0.045 m |
| Stick speed on the way down to a low shot | `AthleteGoalie.cs` | `DropDrive =` | 1.8 times |
| The farthest out in front the goalie's stick goes to get round his mask | `AthleteGoalie.cs` | `MaskClear =` | 0.5 m |
| How far round the goalie's shaft may go for a low shot | `AthleteGoalie.cs` | `Steepest =` | 128 degrees |
| How far the goalie's chest and head may move to fit the stick (looks only) | `GoalieBodyV1.cs` | `MostLean =`, `MostNod =` | 26, 28 degrees |
| Catch reach (hard, medium, slow ball) | `AthleteActions.cs` | `float r = sp >` | 0.42, 0.6, 1.0 m |
| Stick side against off side reach | `AthleteActions.cs` | `r *= dsd` | 1.2, 1.1 |
| How far out of the goal they step | `AthleteAi.cs` | `outD = Mathf.Lerp` | 0.9 to 2.0 m |
| His steps: how wide he stands, how long a step takes (slow, quick), how far a foot is left behind before it steps (looks only) | `GoalieFeet.cs` | `Width =`, `SlowStep =`, `Behind =` | 0.23 m each side, 0.22 and 0.115 s, 0.075 to 0.15 m |
| Squat when a shot is wound up: how deep, how far the chest comes forward, from how far out | `AthleteStick.cs` | `SquatDeep =`, `SquatLean =`, `SquatFrom =` | 0.13 m, 7 degrees, 22 m |
| Turn toward a save | `AthleteGoalie.cs` | `SaveTurn =` | 45 degrees |
| Recovery after a full-stretch save (higher is slower) | `AthleteGoalie.cs` | `RecoverSecs =` | 1.8 s |
| Recovery after a tiny save, as a share of that | `AthleteGoalie.cs` | `ShallowRecover =` | 0.4 |
| Recovery speed after a catch, deflection, miss | `AthleteGoalie.cs` | `CatchRecover =` | 1.45, 1.18, 0.83 |
| Penalty for low then high (0 = none, 1 = most) | `AthleteGoalie.cs` | `RiseCost =` | 0.95 |
| Penalty for side to side (0 = none, 1 = most) | `AthleteGoalie.cs` | `ReverseCost =` | 0.75 |
| How fast he shakes the penalty off once moving (higher is easier for him) | `AthleteGoalie.cs` | `DriveBuild =` | 1.6 |

## Night game
These are in `Assets/Art/Runtime/StadiumNight.cs`.

| What | File | Search for | Now |
|---|---|---|---|
| How bright the field is at night | `StadiumNight.cs` | `Brightness =` | 0.88 (1 is about a day game) |
| Tower height, and how far outside the sideline | `StadiumNight.cs` | `Tall =`, `Outside =` | 13 m, 8.2 m |
| How dark the shadows are: the sharp one, the three soft ones | `StadiumNight.cs` | `RealShadow =`, `SoftShadow =` | 0.42, 0.95 |
| How long the soft shadows get | `StadiumNight.cs` | `LongestShadow =` | 4.2 m |

## Goal net
| What | File | Search for | Now |
|---|---|---|---|
| How far a shot pushes the net back: the most, from outside, and for each m/s | `GoalNet.cs` | `DeepMost =`, `DeepOutside =`, `DeepPerSpeed =` | 0.5, 0.22 m; 0.02 m |
| How fast the net swings back, and how soon it is still (higher is sooner) | `GoalNet.cs` | `Sway =`, `Settle =` | 95, 2.6 |
| Size of the holes, and how thick the cords are | `GoalNet.cs` | `Hole =`, `Cord =` | 0.062 m, 0.17 of a hole |
| How much the net sags (1 is a straight line to the point) | `GoalNet.cs` | `Curve =`, `Belly =` | 1.4, 0.07 m |
| How fast a goal comes back out of the net, and how much sideways speed it keeps | `Ball.cs` | `NetDrop =`, `NetDrag =` | 1.4 m/s, 0.3 |
