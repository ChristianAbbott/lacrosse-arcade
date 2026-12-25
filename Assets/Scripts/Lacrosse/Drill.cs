using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// The guided sessions that run on top of practice mode (you and one goalie):
    ///   TUTORIAL     : one move at a time; D-pad right / N skips a step.
    ///   SKILLS COURSE: run through the gates, then score from each marked spot. Timed; the best time is saved.
    /// </summary>
    public class Drill
    {
        public const string Pref = "LacrosseDrill";
        public const int Free = 0, Course = 1, Tutorial = 2;
        public static int Kind { get { return PlayerPrefs.GetInt(Pref, Free); } }
        const string BestPref = "LacrosseCourseBest";
        const float GateRadius = 1.8f, SpotRadius = 2.5f;

        readonly LacrosseMatch match;
        readonly int kind;
        int step;
        float meter;              // progress inside the current tutorial step
        Vector3 lastPos;
        float startedAt = -1f, finishedTime = -1f;
        bool shotFromSpot;
        bool scored;
        GameObject marker;

        public Drill(LacrosseMatch m, int drillKind)
        {
            match = m;
            kind = drillKind;
        }

        // ---------------- course layout: gates first, then shooting spots (all measured back from the goal you attack)
        static Vector3 Station(int i)
        {
            float g = LacrosseMatch.GoalZ;
            switch (i)
            {
                case 0: return new Vector3(-6f, 0f, g - 22f);
                case 1: return new Vector3(6f, 0f, g - 18f);
                case 2: return new Vector3(-6f, 0f, g - 14f);
                case 3: return new Vector3(0f, 0f, g - 11f);
                case 4: return new Vector3(0f, 0f, g - 9f);
                case 5: return new Vector3(-6f, 0f, g - 8f);
                default: return new Vector3(6f, 0f, g - 8f);
            }
        }
        const int Gates = 4, Stations = 7;

        static readonly string[] PadLessons = {
            "MOVE: run around with the left stick",
            "DASH: press Cross",
            "CAMERA: turn the view with the right stick (left / right)",
            "HANDS: click a stick (L3 / R3) to switch hands",
            "SHUFFLE: hold L2 and side-step",
            "WIND UP: pull the right stick back",
            "SCORE: push forward to shoot, then aim with the left stick",
            "STICK UP: the goalie has the ball. Hold L1 to raise your stick",
            "CHECKS: hold L1 and flick the right stick (up poke, down lift, sideways slap)" };
        const int FirstDefenseLesson = 7;
        static readonly string[] KeyLessons = {
            "MOVE: run around with W A S D",
            "DASH: press Space",
            "CAMERA: turn the view with the Left / Right arrows",
            "HANDS: press E to switch hands",
            "SHUFFLE: hold Ctrl or C and side-step",
            "WIND UP: hold the left mouse button",
            "SCORE: release to shoot, then aim with W A S D",
            "STICK UP: the goalie has the ball. Hold V to raise your stick",
            "CHECKS: hold V and press an arrow key (up poke, down lift, sideways slap)" };

        /// <summary>The defense lessons: the goalie keeps the ball, so you play without it.</summary>
        public bool GoalieBall { get { return kind == Tutorial && !Done && step >= FirstDefenseLesson; } }

        bool Done { get { return kind == Course ? finishedTime >= 0f : step >= PadLessons.Length; } }

        /// <summary>Where the ball and player go when practice resets (the last station reached).</summary>
        public Vector3 ResetSpot(Vector3 normal)
        {
            if (kind != Course) return normal;
            if (step == 0) return new Vector3(0f, 0f, LacrosseMatch.GoalZ - 26f);
            return Station(Mathf.Min(step, Stations - 1) - (step <= Gates ? 1 : 0));
        }

        /// <summary>Start over (Options / R).</summary>
        public void Restart()
        {
            step = 0;
            meter = 0f;
            startedAt = -1f;
            finishedTime = -1f;
            scored = false;
        }

        public void OnShot(Vector3 from)
        {
            if (kind != Course || Done || step < Gates) return;
            Vector3 d = from - Station(step);
            d.y = 0f;
            shotFromSpot = d.magnitude < SpotRadius;
            if (!shotFromSpot) match.Flash("SHOOT FROM INSIDE THE RING", 1.5f);
        }

        public void OnGoal() { scored = true; }

        public void Update(Athlete p)
        {
            UpdateMarker();
            if (Done || p == null) return;
            if (kind == Course) UpdateCourse(p); else UpdateLesson(p);
        }

        void UpdateCourse(Athlete p)
        {
            Vector3 d = p.Pos - Station(Mathf.Min(step, Stations - 1));
            d.y = 0f;
            if (startedAt < 0f && Controls.Move().sqrMagnitude > 0.1f) startedAt = Time.time;

            if (step < Gates)
            {
                if (d.magnitude < GateRadius) { step++; Sfx.Play(Sfx.Whoosh); }
            }
            else if (scored && shotFromSpot)
            {
                step++;
                shotFromSpot = false;
                if (step >= Stations) Finish();
            }
            scored = false;
        }

        void Finish()
        {
            finishedTime = Time.time - startedAt;
            float best = PlayerPrefs.GetFloat(BestPref, 0f);
            if (best <= 0f || finishedTime < best) { PlayerPrefs.SetFloat(BestPref, finishedTime); PlayerPrefs.Save(); }
            Sfx.Play(Sfx.Whistle);
        }

        void UpdateLesson(Athlete p)
        {
            bool skip = (Gamepad.current != null && Gamepad.current.dpad.right.wasPressedThisFrame)
                        || (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame);
            bool pass = false;
            switch (step)
            {
                case 0:
                    if (Controls.Move().sqrMagnitude > 0.1f) meter += Vector3.Distance(p.Pos, lastPos);
                    pass = meter > 8f;
                    break;
                case 1: pass = Controls.DashPressed(); break;
                case 2:
                    if (!p.DefenseModifier && Mathf.Abs(Controls.CameraTurn(p.HasBall)) > 0.1f) meter += Time.deltaTime;
                    pass = meter > 0.6f;
                    break;
                case 3: pass = Controls.HandSwitchPressed(); break;
                case 4:
                    if (p.stance && Controls.Move().sqrMagnitude > 0.1f) meter += Time.deltaTime;
                    pass = meter > 1.5f;
                    break;
                case 5: pass = p.shotPhase == Athlete.ShotPhase.Winding; break;
                case 6: pass = scored; break;
                case 7:
                    if (p.sticksUp) meter += Time.deltaTime;
                    pass = meter > 0.6f;
                    break;
                case 8: pass = p.FlickChecked; break;
            }
            lastPos = p.Pos;
            scored = false;
            if (pass || skip)
            {
                step++;
                meter = 0f;
                if (!skip) Sfx.Play(Sfx.Whoosh);
                if (Done) Sfx.Play(Sfx.Whistle);
            }
        }

        // a flat ring on the grass at the next gate (blue) or shooting spot (yellow)
        void UpdateMarker()
        {
            if (kind != Course) return;
            if (marker == null)
            {
                marker = Mats.Prim(PrimitiveType.Cylinder, match.transform, "CourseMarker", Vector3.zero, Vector3.one, Color.cyan, false);
            }
            marker.SetActive(!Done);
            if (Done) return;
            float r = step < Gates ? GateRadius : SpotRadius;
            marker.transform.position = Station(step) + Vector3.up * 0.02f;
            marker.transform.localScale = new Vector3(r * 2f, 0.01f, r * 2f);
            marker.GetComponent<Renderer>().sharedMaterial = Mats.Get(step < Gates ? new Color(0.2f, 0.85f, 1f) : new Color(1f, 0.85f, 0.2f));
        }

        public string Title { get { return kind == Course ? "SKILLS COURSE" : "TUTORIAL"; } }

        public string Instruction(bool pad)
        {
            if (kind == Tutorial)
                return Done ? "Tutorial complete! Options / R to repeat, Share / Esc for the menu."
                            : (step + 1) + " of " + PadLessons.Length + "   " + (pad ? PadLessons : KeyLessons)[step];
            float best = PlayerPrefs.GetFloat(BestPref, 0f);
            string bestText = best > 0f ? "   best " + best.ToString("F1") + " s" : "";
            if (Done) return "FINISHED in " + finishedTime.ToString("F1") + " s" + bestText + "   (Options / R: run it again)";
            string time = startedAt < 0f ? "0.0" : (Time.time - startedAt).ToString("F1");
            string what = step < Gates ? "run through gate " + (step + 1) + " of " + Gates
                                       : "score from ring " + (step - Gates + 1) + " of " + (Stations - Gates);
            return time + " s   " + what + bestText;
        }

        public string SkipHint(bool pad) { return kind == Tutorial && !Done ? (pad ? "D-pad right: skip this step" : "N: skip this step") : ""; }
    }
}
