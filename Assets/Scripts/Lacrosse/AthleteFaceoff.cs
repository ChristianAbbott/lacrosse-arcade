using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The two men on the line show the Faceoff V1 clips. FaceOff says which clip and frame while they are down; once the ball
    /// is live each gets up on his own, and running, or doing anything with the stick, takes over at once. Only what you see:
    /// movement, controls and who gets the ball never wait for it.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        const float RiseFrom = 16f, RiseTo = 40f;     // frames of Win and Lose over which he goes back to his normal pose
        const float StickBackAt = 30f;                // the stick goes back to normal play from this frame
        const float LegsGoSecs = 0.14f, BodyGoSecs = 0.36f; // sooner when he runs: legs, then hips and chest
        const float ActSecs = 0.16f;                  // and all of him when he picks up the ball, checks, dodges...
        const float StandSecs = 0.4f;                 // straightening up when the draw is called off
        const float ClipBlendSecs = 0.08f;
        const float HeadsFar = 1.5f, HeadsNear = 1.25f, ClearSecs = 0.08f; // metres between the helmets: nearer than this he pulls his head back quicker

        enum DrawState { Off, Line, Rising, Standing }

        FaceoffMotion faceoffArt;
        FaceoffMotion.Mix drawMix;
        FieldStickV3.Sample drawSample, drawFlat; // drawFlat = before it is turned
        DrawState draw;
        bool drawStick;       // the stick is on a face-off pose this frame
        bool drawLefty;       // give him his left hand back afterwards
        float drawReach;      // metres the stick is pushed forward (+) or driven back (-) over the ball

        float drawYaw, drawTurn; // where he faced on the line, and how far the pose is still turned back to it, degrees

        bool FaceoffArt
        {
            get
            {
                if (faceoffArt == null && draw != DrawState.Off) faceoffArt = facingRoot.GetComponentInChildren<FaceoffMotion>();
                return faceoffArt != null;
            }
        }

        Athlete drawFoe;

        /// <summary>Down on the line for a draw. Call after he has been put in his place.</summary>
        public void StartDraw(Athlete foe = null)
        {
            EndDraw();
            drawSet = true;
            drawFoe = foe;
            draw = DrawState.Line;
            drawLefty = !rightHanded;
            rightHanded = true;
            handT = 1f;
            drawReach = drawTurn = 0f;
            drawYaw = facingRoot.eulerAngles.y;
            drawMix = new FaceoffMotion.Mix { move = FaceoffV1.Move.Ready, blend = 1f, body = 1f, legs = 1f };
            ShowNow();
        }

        // this frame, whichever of him and the match runs first: no flash of the old pose, and the rake is on the ball as it goes
        void ShowNow()
        {
            if (PoseFaceoff(0f, 0f)) ApplyStick();
            PresentStudy();
        }

        /// <summary>Where the draw has got to, every frame while he is on the line.</summary>
        public void ShowDraw(FaceoffV1.Move move, float frame, float reach)
        {
            if (draw != DrawState.Line) return;
            SetDrawClip(move);
            drawMix.frame = frame;
            drawReach = reach;
        }

        /// <summary>The ball is live: the winner carries on from the rake, the other man lets go and gets up.</summary>
        public void LeaveDraw(bool won)
        {
            drawSet = false;
            if (draw != DrawState.Line) return;
            draw = DrawState.Rising;
            SetDrawClip(won ? FaceoffV1.Move.Win : FaceoffV1.Move.Lose);
            drawMix.frame = won && FaceoffArt ? faceoffArt.clips.Contact(FaceoffV1.Move.Win) : 0f;
            ShowNow();
        }

        /// <summary>Called off by a violation: he straightens up from wherever he was.</summary>
        public void StandFromDraw()
        {
            drawSet = false;
            if (draw == DrawState.Line) draw = DrawState.Standing;
        }

        void EndDraw()
        {
            GiveHandBack();
            drawSet = drawStick = false;
            draw = DrawState.Off;
            drawMix.body = drawMix.legs = 0f;
        }

        void GiveHandBack()
        {
            if (drawLefty) rightHanded = false;
            drawLefty = false;
        }

        void SetDrawClip(FaceoffV1.Move move)
        {
            if (drawMix.move == move) return;
            drawMix.from = drawMix.move;
            drawMix.fromFrame = drawMix.frame;
            drawMix.move = move;
            drawMix.blend = 0f;
        }

        /// <summary>Puts the stick on the face-off pose. False = he is not on one, or the art is missing.</summary>
        bool PoseFaceoff(float dt, float speed)
        {
            if (draw == DrawState.Off) return false;
            if (!FaceoffArt) { if (!drawSet) EndDraw(); return false; }

            drawMix.blend = Mathf.MoveTowards(drawMix.blend, 1f, dt / ClipBlendSecs);
            drawStick = draw == DrawState.Line;
            if (draw != DrawState.Line) GetUp(dt, speed);
            if (draw == DrawState.Off || !drawStick) return false;

            // nothing else has a say in the stick or the body meanwhile
            v41On = v41Shooting = false;
            mix.carryBody = shotIn = 0f;
            level = 1f;

            drawSample = faceoffArt.StickPose(drawMix);
            float reach = drawReach * (draw == DrawState.Line ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 24f, drawMix.frame)));
            Vector3 push = Vector3.forward * reach;
            drawSample.pocket += push; drawSample.top += push; drawSample.guide += push;
            drawSample.topElbow += push; drawSample.guideElbow += push; drawSample.topWrist += push; drawSample.guideWrist += push;

            drawFlat = drawSample;
            TurnDraw();
            return true;
        }

        /// <summary>He turns to run at once, but a crouched man's head is far out in front of his feet: turned that fast it would
        /// swing through the other helmet. So the pose keeps facing the way he drew and comes round as it fades. Again after he
        /// has turned this frame, so it never trails him.</summary>
        void TurnDraw()
        {
            Vector3 f = Vector3.ProjectOnPlane(facingRoot.forward, Vector3.up);
            float back = Mathf.DeltaAngle(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, drawYaw);
            drawTurn = draw == DrawState.Line ? 0f : drawTurn + Mathf.DeltaAngle(drawTurn, back); // never jumps over at half a turn
            drawMix.turn = drawTurn * Mathf.SmoothStep(0f, 1f, drawMix.body);
            if (!drawStick) return;
            drawSample = drawFlat;
            Turn(ref drawSample, Quaternion.AngleAxis(drawMix.turn, Vector3.up));
            Vector3 d = drawSample.shaft, face = Quaternion.FromToRotation(RigShaft, d) * RigFace;
            stickC = drawSample.pocket - d * RigPocket.magnitude;
            stickD = d;
            stickRoll = Vector3.SignedAngle(face, Vector3.ProjectOnPlane(drawSample.face, d), d);
        }

        static void Turn(ref FieldStickV3.Sample s, Quaternion q)
        {
            s.pocket = q * s.pocket; s.top = q * s.top; s.guide = q * s.guide; s.shaft = q * s.shaft; s.face = q * s.face;
            s.topPalm = q * s.topPalm; s.guidePalm = q * s.guidePalm; s.topElbow = q * s.topElbow; s.guideElbow = q * s.guideElbow;
            s.topWrist = q * s.topWrist; s.guideWrist = q * s.guideWrist;
        }

        void GetUp(float dt, float speed)
        {
            bool acting = HasBall || Stunned || !hasStick || Dashing || stance || sticksUp || Swinging || screening || pendingThrow || scoopAsk;
            bool moving = speed > 0.4f;
            float up = 1f;
            if (draw == DrawState.Rising)
            {
                drawMix.frame = Mathf.Min(drawMix.frame + dt * FaceoffV1.Fps, faceoffArt.LastFrame(drawMix.move));
                up = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RiseFrom, RiseTo, drawMix.frame));
                drawStick = !acting && drawMix.frame < StickBackAt;
            }
            float body = acting ? ActSecs : moving ? BodyGoSecs : 0f, legs = acting ? ActSecs : moving ? LegsGoSecs : 0f;
            if (draw == DrawState.Standing) { body = acting ? ActSecs : StandSecs; legs = moving ? LegsGoSecs : body; }
            if (body > 0f) drawMix.body = Mathf.MoveTowards(drawMix.body, 0f, dt / body);
            if (legs > 0f) drawMix.legs = Mathf.MoveTowards(drawMix.legs, 0f, dt / legs);
            if (drawFoe != null && drawFoe.faceoffArt != null)
            {
                float apart = Vector3.Distance(faceoffArt.Head, drawFoe.faceoffArt.Head);
                drawMix.body = Mathf.MoveTowards(drawMix.body, 0f, dt / ClearSecs * Mathf.InverseLerp(HeadsFar, HeadsNear, apart));
            }
            drawMix.body = Mathf.Min(drawMix.body, up);
            drawMix.legs = Mathf.Min(drawMix.legs, up);
            if (!drawStick) GiveHandBack();
            if (drawMix.body <= 0f && drawMix.legs <= 0f && !drawStick) draw = DrawState.Off;
        }

        /// <summary>Every frame, for the body and the hands. True = the hands are on a face-off pose.</summary>
        bool PresentFaceoff()
        {
            if (draw == DrawState.Off || !FaceoffArt) return false;
            faceoffArt.Submit(drawMix);
            if (!drawStick || study == null && (study = facingRoot.GetComponentInChildren<FieldStickV3>()) == null) return false;
            study.Present(drawSample);
            return true;
        }
    }
}
