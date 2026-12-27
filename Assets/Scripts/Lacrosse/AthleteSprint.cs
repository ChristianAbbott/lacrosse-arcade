using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Sprinting and stamina. Hold the sprint button to build speed; it drains stamina. Run it dry and you are gassed for a
    /// few seconds: slow legs, no sprint, and a blinking marker so everyone can see who to attack.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        const float SprintBoostStart = 0.1f, SprintBoostTop = 0.32f; // share of extra speed: at first, and fully wound up
        const float SprintBuildSecs = 0.9f;   // holding this long reaches the top
        const float SprintLasts = 3f;         // seconds of sprint in a full tank
        const float StaminaRefill = 7f;       // seconds to fill an empty tank
        const float RefillPause = 0.6f;       // breather before it starts to come back
        const float TiredSecs = 3f, TiredSpeed = 0.6f;
        const float SprintAgainAt = 0.3f;     // after being gassed he needs this much back before he can sprint
        const float CheckCost = 0.25f;        // share of the tank every stick check uses, hit or miss: four and he is spent
        const float CheckPause = 1.2f;        // no refill for this long after a check (swings come 1 s apart at most)

        const float DigEvery = 20f;           // how often a team's bot sells out on the carrier
        float digUntil, digAt = -100f;

        const float CoastSecs = 0.4f;        // after letting go he still has that speed this long, so a tap check lands with it
        float coastMul = 1f, coastUntil;

        public float stamina = 1f;
        float sprintBuild, tiredUntil, refillAt;
        bool wantSprint, winded;             // winded = ran dry and has not got SprintAgainAt back yet
        GameObject tiredDisc, tiredBulb;

        public bool Sprinting { get { return sprintBuild > 0f; } }
        public bool Gassed { get { return Time.time < tiredUntil; } }

        float SprintMul
        {
            get
            {
                if (Gassed) return TiredSpeed;
                if (Sprinting) return 1f + Mathf.Lerp(SprintBoostStart, SprintBoostTop, sprintBuild);
                return Time.time < coastUntil ? coastMul : 1f;
            }
        }

        const float PaceSpread = 0.05f, PaceDrift = 0.04f; // how different two bots' running speeds are, and how much one man's comes and goes
        float paceSeed = -1f;

        /// <summary>No two bots run back at the same speed. You, the goalies, the man with the ball, the shuffle and a sprint keep the full pace.</summary>
        float BotPace()
        {
            if (paceSeed < 0f) paceSeed = Random.Range(1f, 900f);
            if (isControlled || isGoalie || HasBall || stance || Sprinting) return 1f;
            float own = Mathf.Repeat(paceSeed * 7.31f, 1f), drift = Mathf.PerlinNoise(paceSeed, Time.time * 0.35f);
            return 1f - PaceSpread * own - PaceDrift * Mathf.Clamp01(drift);
        }

        /// <summary>Every frame of live play, after this player has decided what he wants.</summary>
        void UpdateSprint(Vector3 desired, float dt)
        {
            bool can = wantSprint && !winded && !Gassed && !isGoalie && (!stance || Defending) && !screening && !Airborne && !Stunned && shotPhase == ShotPhase.None
                       && desired.sqrMagnitude > 0.25f;
            wantSprint = false;
            if (can)
            {
                sprintBuild = Mathf.Min(1f, Mathf.Max(0.001f, sprintBuild + dt / SprintBuildSecs));
                stamina = Mathf.Max(0f, stamina - dt / SprintLasts);
                refillAt = Mathf.Max(refillAt, Time.time + RefillPause);
                if (stamina <= 0f)
                {
                    winded = true;
                    sprintBuild = 0f;
                    tiredUntil = Time.time + TiredSecs;
                    if (isControlled) match.Tell(this, "GASSED!", 1.0f);
                }
            }
            else
            {
                if (Sprinting) { coastMul = SprintMul; coastUntil = Time.time + CoastSecs; }
                sprintBuild = 0f;
                if (Time.time >= refillAt) stamina = Mathf.Min(1f, stamina + dt / StaminaRefill);
                if (winded && stamina >= SprintAgainAt) winded = false;
            }
        }

        bool CanPayForCheck { get { return stamina > CheckCost - 0.001f; } }

        /// <summary>Every stick check comes out of the tank, so swinging all the time leaves no legs and then no checks.</summary>
        void PayForCheck()
        {
            stamina = Mathf.Max(0f, stamina - CheckCost);
            refillAt = Time.time + CheckPause;
            if (stamina <= 0f) winded = true; // no sprint until some of it is back
        }

        /// <summary>A whistle or a new line-up: fresh legs.</summary>
        void ResetSprint()
        {
            stamina = 1f;
            digUntil = 0f;
            sprintBuild = tiredUntil = coastUntil = 0f;
            wantSprint = winded = false;
            ShowTired();
        }

        // a purple light blinking over his head and under his feet
        void ShowTired()
        {
            bool on = Gassed && Mathf.Repeat(Time.time * 4f, 1f) < 0.6f;
            if (tiredDisc == null)
            {
                if (!Gassed) return;
                Color c = new Color(0.75f, 0.25f, 1f);
                tiredDisc = Mats.Prim(PrimitiveType.Cylinder, transform, "TiredDisc", new Vector3(0f, 0.035f, 0f), new Vector3(1.5f, 0.01f, 1.5f), c, false);
                tiredBulb = Mats.Prim(PrimitiveType.Sphere, transform, "TiredLight", new Vector3(0f, 2.55f, 0f), Vector3.one * 0.28f, c, false);
            }
            if (tiredDisc.activeSelf != on) { tiredDisc.SetActive(on); tiredBulb.SetActive(on); }
        }
    }
}
