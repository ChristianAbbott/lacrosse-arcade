using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// The face-off: one player from each team gets down on the line, "DOWN"... "SET"... whistle. Fastest hands win the
    /// clamp and rake the ball to their own side. Going before the whistle is a violation and gives the other team the ball.
    /// </summary>
    public class FaceOff
    {
        enum Stage { Ready, Down, Set, Whistle }

        readonly LacrosseMatch match;
        Stage stage;
        float next, whistleAt;
        readonly float[] react = new float[2];
        Athlete[] centre = new Athlete[2];

        public string Banner { get; private set; }

        public FaceOff(LacrosseMatch m) { match = m; }

        public void Begin()
        {
            stage = Stage.Ready;
            next = Time.time + 1.2f;
            Banner = "FACE-OFF";
            for (int t = 0; t < 2; t++)
            {
                centre[t] = null;
                foreach (var a in match.athletes)
                    if (a.team == t && !a.isGoalie && !a.Out) { centre[t] = a; break; }
                if (centre[t] == null) continue;
                centre[t].Teleport(new Vector3(0f, 0f, t == 0 ? -0.95f : 0.95f), centre[t].AttackDir);
                centre[t].drawSet = true;
            }
            // bots react after the whistle; sharper on harder settings
            for (int t = 0; t < 2; t++) react[t] = Random.Range(0.24f, 0.46f) - 0.07f * match.botSkill;
        }

        static bool Pressed()
        {
            var g = Gamepad.current;
            if (g != null && g.buttonSouth.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && k.spaceKey.wasPressedThisFrame;
        }

        bool Human { get { return !LacrosseMatch.Sim && centre[0] != null; } }

        /// <summary>Returns true once the ball is live.</summary>
        public bool Tick()
        {
            if (Human && (stage == Stage.Down || stage == Stage.Set) && Pressed()) { Violation(); return true; }

            if (stage == Stage.Whistle)
            {
                float since = Time.time - whistleAt;
                if (Human)
                {
                    if (Pressed() && since < react[1]) { Win(0, react[1] - since); return true; }
                    if (since >= react[1]) { Win(1, 1f); return true; }
                }
                else
                {
                    int w = react[0] <= react[1] ? 0 : 1;
                    if (since >= react[w]) { Win(w, Mathf.Abs(react[0] - react[1])); return true; }
                }
                return false;
            }

            if (Time.time < next) return false;
            if (stage == Stage.Ready) { stage = Stage.Down; next = Time.time + 0.9f; Banner = "DOWN"; }
            else if (stage == Stage.Down) { stage = Stage.Set; next = Time.time + Random.Range(0.7f, 1.7f); Banner = "SET"; }
            else
            {
                stage = Stage.Whistle;
                whistleAt = Time.time;
                Banner = Human ? (Gamepad.current == null ? "SPACE!" : Controls.IsPlayStation() ? "CROSS!" : "A!") : "GO!";
                Sfx.Play(Sfx.Whistle);
            }
            return false;
        }

        void Release()
        {
            Banner = "";
            foreach (var c in centre) if (c != null) c.drawSet = false;
        }

        void Win(int t, float margin)
        {
            Release();
            Athlete w = centre[t], l = centre[1 - t];
            int side = t;
            if (margin < 0.035f) side = Random.value < 0.5f ? 0 : 1; // dead even: it squirts out either way
            float back = side == 0 ? -1f : 1f;                        // rake it toward that team's own end
            match.ball.ResetTo(new Vector3(0f, 0.45f, 0f));
            match.ball.Release(new Vector3(Random.Range(-4.5f, 4.5f), 3.2f, back * Random.Range(3.2f, 5f)));
            if (l != null && margin >= 0.035f) l.Beaten(0.7f); // clamped out: he can't get at it for a moment
            if (w != null && margin >= 0.035f) match.Flash(TeamSetup.Name(t) + " WINS THE DRAW", 1.4f);
            else match.Flash("SCRUM!", 1.2f);
        }

        void Violation()
        {
            Release();
            Sfx.Play(Sfx.Whistle);
            Athlete other = centre[1];
            match.ball.ResetTo(new Vector3(0f, 0.45f, 0f));
            if (other != null) other.TakeFreeBall();
            match.Flash("FACE-OFF VIOLATION - " + TeamSetup.Name(1) + " BALL", 2.0f);
        }
    }
}
