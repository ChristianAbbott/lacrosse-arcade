using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// The turning player on the TEAM &amp; PLAYER screens: the in-game model in your colours, holding your stick.
    /// Sits to the right of the menu rows in front of the menu camera. Looks only; no gameplay.
    /// </summary>
    public sealed class PlayerPreview : MonoBehaviour
    {
        const float StickOut = 0.7f;           // how far to the side the stick stands, clear of the helmet and gloves
        const float Height = 2.12f, Distance = 7.6f, FieldOfView = 30f, TurnRate = 35f;

        ToonPlayerModel toon;
        Transform turntable;
        GameObject player;
        Mesh stick, paintedStick;
        int[] stickParts, stickTriangles;   // for painting it and for the eyedropper
        Vector3[] stickPoints;
        Color32[] stickBaked;
        Transform body, stickAt;
        Material paint;                     // the player's own, repainted in place while a colour is being mixed
        Material stickMaterial;
        Material[] stickLook; // the cel shade and outline; null = the plain material
        string look, stance;
        float angle = 160f, idleAt;

        /// <summary>Stand still: the eyedropper is out.</summary>
        internal bool Still { get; set; }

        /// <summary>Null if the player model is not available.</summary>
        public static PlayerPreview Create()
        {
            var model = ToonPlayerModel.Load(true);
            if (model == null) return null;
            var p = new GameObject("PlayerPreview").AddComponent<PlayerPreview>();
            p.toon = model;
            var shader = Resources.Load<Shader>("Art/WoodlandSurface");
            if (shader != null && shader.isSupported)
            {
                p.stickMaterial = new Material(shader);
                p.stick = ApprovedArtMesh.Load("StickFitV4");
                p.stickLook = GearLook.Stick();
                if (p.stickLook != null) GearLook.Outlined(p.stick);
                if (p.stick != null)
                {
                    p.stickParts = StickPaint.Parts(p.stick);
                    p.stickTriangles = p.stick.GetTriangles(0);
                    p.stickPoints = p.stick.vertices;
                    p.stickBaked = p.stick.colors32;
                    p.paintedStick = Instantiate(p.stick);
                }
            }
            if (FindAnyObjectByType<Light>() == null)
            {
                var sun = new GameObject("PreviewLight").AddComponent<Light>();
                sun.transform.SetParent(p.transform, false);
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(40f, -25f, 0f);
            }
            p.turntable = new GameObject("Turntable").transform;
            p.turntable.SetParent(p.transform, false);
            return p;
        }

        public void Show(bool show)
        {
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
            if (!show) return;

            string hand = TeamSetup.LeftHanded ? "L" : "R", now = TeamSetup.Signature;
            if (now != look)
            {
                look = now;
                var kit = ToonPlayerModel.Kit.For(0, 0, false);
                if (paint == null) paint = toon.MakeMaterial(kit); else toon.Repaint(paint, kit);
                if (paintedStick != null) StickPaint.Put(paintedStick, stickParts, stickBaked);
            }
            if (hand != stance) { stance = hand; Build(); }
            Turn();
        }

        /// <summary>The colour a piece has on the player now.</summary>
        internal Color Shown(TeamSetup.Gear g)
        {
            return System.Array.IndexOf(TeamSetup.Groups[TeamSetup.Groups.Length - 1], g) >= 0 ? StickPaint.Shown(g) : toon.Shown(g, ToonPlayerModel.Kit.For(0, 0, false));
        }

        /// <summary>The colour of the piece under a point on the screen (pixels, from the bottom left), without light or shade.</summary>
        internal bool Pick(Vector2 screen, out Color color, out string what)
        {
            color = Color.white; what = "";
            var cam = Camera.main;
            if (cam == null || body == null) return false;
            Ray ray = cam.ScreenPointToRay(screen);
            bool hit = toon.Pick(body.InverseTransformPoint(ray.origin), body.InverseTransformVector(ray.direction), ToonPlayerModel.Kit.For(0, 0, false), out color, out what, out float at);
            if (stickAt == null || !StickPaint.Pick(stickPoints, stickTriangles, stickParts, stickAt.InverseTransformPoint(ray.origin), stickAt.InverseTransformVector(ray.direction), ref at, out var gear)) return hit;
            color = StickPaint.Shown(gear);
            what = TeamSetup.Of(gear).Label;
            return true;
        }

        void Build()
        {
            if (player != null) { player.SetActive(false); Destroy(player); }
            body = stickAt = null;
            turntable.localRotation = Quaternion.identity;

            player = new GameObject("Player");
            player.transform.SetParent(turntable, false);
            var model = Instantiate(toon.Prefab, player.transform, false);
            var nodes = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (!nodes.ContainsKey(t.name)) nodes.Add(t.name, t);
            if (!nodes.TryGetValue("Root", out var feet) || !nodes.TryGetValue("CrownMarker", out var crown) ||
                !nodes.TryGetValue("Head", out var head) || !nodes.TryGetValue("FrontMarker", out var front)) return;

            // face +Z, stand the right size with the feet on the turntable
            Vector3 forward = player.transform.InverseTransformVector(front.position - head.position);
            forward.y = 0f;
            model.transform.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(forward, Vector3.forward, Vector3.up), Vector3.up) * model.transform.localRotation;
            float up = player.transform.InverseTransformVector(crown.position - feet.position).y;
            if (up > 0.001f) model.transform.localScale *= Height / up;
            model.transform.localPosition -= player.transform.InverseTransformPoint(feet.position);
            foreach (var anim in model.GetComponentsInChildren<Animator>(true)) anim.enabled = false;

            // the stick stands on its butt, out to the side of the hand that carries it
            Vector3 grip = Vector3.zero;
            bool wantRight = !TeamSetup.LeftHanded, haveGrip = false;
            foreach (string n in new[] { "Grip_L", "Grip_R" })
            {
                if (!nodes.TryGetValue(n, out var g)) continue;
                Vector3 at = player.transform.InverseTransformPoint(g.position);
                if ((at.x > 0f) == wantRight) { grip = at; haveGrip = true; }
            }
            if (toon.Dress(model, nodes, ToonPlayerModel.Kit.For(0, 0, false), own: paint) != null) body = model.transform;
            if (haveGrip && paintedStick != null)
            {
                var s = ApprovedArtMesh.Place("Stick", player.transform, paintedStick, stickMaterial);
                if (stickLook != null) s.GetComponent<MeshRenderer>().sharedMaterials = stickLook;
                s.transform.localPosition = new Vector3(Mathf.Sign(grip.x) * StickOut, -stick.bounds.min.y, grip.z);
                stickAt = s.transform;
            }
        }

        void Turn()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.fieldOfView = FieldOfView;
            float visible = 2f * Distance * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
            Transform c = cam.transform;
            transform.position = c.position + c.forward * Distance + c.right * (visible * cam.aspect * 0.25f) - c.up * (Height * 0.56f);
            transform.rotation = Quaternion.LookRotation(c.forward, c.up);

            float input = 0f;
            var g = Gamepad.current;
            var k = Keyboard.current;
            var m = Mouse.current;
            if (g != null && Mathf.Abs(g.rightStick.x.ReadValue()) > 0.2f) input = -g.rightStick.x.ReadValue() * 180f;
            if (k != null) input += ((k.qKey.isPressed ? 1f : 0f) - (k.eKey.isPressed ? 1f : 0f)) * 180f;
            if (!Still) angle += input * Time.unscaledDeltaTime;
            if (Still) input = 0f;
            else if (m != null && m.leftButton.isPressed && m.position.ReadValue().x > Screen.width * 0.55f)
            {
                input = 1f;
                angle -= m.delta.ReadValue().x * 0.4f;
            }
            if (input != 0f || Still) idleAt = Time.unscaledTime + 2f; // wait a moment before turning by itself again
            else if (Time.unscaledTime >= idleAt) angle += TurnRate * Time.unscaledDeltaTime;
            turntable.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        void OnDestroy()
        {
            toon?.Release();
            ToonPlayerModel.Free(paint);
            if (paintedStick != null) Destroy(paintedStick);
            if (stick != null) Destroy(stick);
            if (stickMaterial != null) Destroy(stickMaterial);
        }
    }
}
