using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Optional art-only head equipment. The separate FBX carries three bind-position
    /// markers from BasePlayer v1.1 rather than assuming Unity's FBX axis/pivot convention.
    /// The shell, cage and padding are rigid: no colliders, gameplay or animation changes.
    /// </summary>
    internal sealed class FieldPlayerHelmetPreview
    {
        internal const string ResourcePath = "Art/Helmet_v1_Fitted";
        internal const string Preference = "LacrosseHelmetPreview";
        readonly GameObject model;
        readonly List<Renderer> ears;
        readonly List<bool> earStates;
        bool visible;

        FieldPlayerHelmetPreview(GameObject instance, List<Renderer> earRenderers)
        {
            model = instance;
            ears = earRenderers;
            earStates = new List<bool>(ears.Count);
            foreach (var ear in ears) earStates.Add(ear.enabled);
        }

        static Transform FindMarker(GameObject instance, string name)
        {
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static bool TryFrame(Vector3 head, Vector3 crown, Vector3 front, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            Vector3 up = crown - head;
            if (up.sqrMagnitude < 1e-8f) return false;
            Vector3 forward = Vector3.ProjectOnPlane(front - head, up);
            if (forward.sqrMagnitude < 1e-8f) return false;
            rotation = Quaternion.LookRotation(forward, up);
            return true;
        }

        static Material MaterialFor(string name)
        {
            // Neutral approved prototype palette. Cached Mats supplies the project's URP
            // shader; we do not depend on FBX-generated material shaders or textures.
            switch (name)
            {
                case "HelmetShell": return Mats.Get(new Color32(241, 238, 241, 255), .38f);
                case "HelmetEdge": return Mats.Get(new Color32(212, 209, 219, 255), .28f);
                case "HelmetCage": return Mats.Get(new Color32(104, 104, 116, 255), .38f);
                case "HelmetLiner": return Mats.Get(new Color32(36, 37, 46, 255), .12f);
                case "HelmetHardware": return Mats.Get(new Color32(215, 211, 219, 255), .30f);
                case "HelmetFastener": return Mats.Get(new Color32(57, 57, 68, 255), .28f);
                default: return null;
            }
        }

        internal static FieldPlayerHelmetPreview TryAttach(GameObject prefab, Transform modelRoot,
            Transform head, Transform crown, Transform front)
        {
            if (prefab == null || modelRoot == null || head == null || crown == null || front == null)
                return null;

            // Capture only the authored base model's ear renderers before instantiation.
            // They are restored when the separate helmet is hidden.
            var ears = new List<Renderer>();
            foreach (var r in modelRoot.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Ear ") || r.name.StartsWith("Ear_"))
                    ears.Add(r);

            var instance = Object.Instantiate(prefab, modelRoot, false);
            instance.name = "Helmet_v1_Fitted_Visual";
            instance.SetActive(false);
            Transform bindHead = FindMarker(instance, "HelmetBindHead");
            Transform bindCrown = FindMarker(instance, "HelmetBindCrown");
            Transform bindFront = FindMarker(instance, "HelmetBindFront");
            if (bindHead == null || bindCrown == null || bindFront == null ||
                !TryFrame(bindHead.position, bindCrown.position, bindFront.position, out var from) ||
                !TryFrame(head.position, crown.position, front.position, out var to))
            {
                Object.Destroy(instance);
                return null;
            }

            // Match the two source marker frames, including import scale. The base player
            // has already been aligned and scaled to the legacy runtime visual height.
            float sourceHeight = Vector3.Distance(bindHead.position, bindCrown.position);
            float targetHeight = Vector3.Distance(head.position, crown.position);
            float ratio = targetHeight / sourceHeight;
            if (float.IsNaN(ratio) || float.IsInfinity(ratio) || ratio <= 0f)
            {
                Object.Destroy(instance);
                return null;
            }

            Transform t = instance.transform;
            t.rotation = to * Quaternion.Inverse(from) * t.rotation;
            t.localScale *= ratio;
            t.position += head.position - bindHead.position;

            // A malformed or incompatible resource must not conceal the base player.
            // All three authored anchors should coincide after the similarity transform.
            float tolerance = Mathf.Max(.002f, targetHeight * .015f);
            if (Vector3.Distance(bindHead.position, head.position) > tolerance ||
                Vector3.Distance(bindCrown.position, crown.position) > tolerance ||
                Vector3.Distance(bindFront.position, front.position) > tolerance)
            {
                Object.Destroy(instance);
                return null;
            }

            // One material per combined renderer, preserving all six material regions.
            var seen = new HashSet<string>();
            var renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length != 6)
            {
                Object.Destroy(instance);
                return null;
            }
            foreach (var renderer in renderers)
            {
                var mat = MaterialFor(renderer.name);
                var filter = renderer.GetComponent<MeshFilter>();
                if (mat == null || filter == null || filter.sharedMesh == null || !seen.Add(renderer.name))
                {
                    Object.Destroy(instance);
                    return null;
                }
                renderer.sharedMaterials = new[] { mat };
            }

            // Preserve approved bind fit while moving the equipment as a rigid Head child.
            // The prefab can be independently replaced without changing the player FBX.
            t.SetParent(head, true);
            return new FieldPlayerHelmetPreview(instance, ears);
        }

        // V5 and the reversible fitted head use the exact same source anchor frame as
        // the base FBX: Head->Crown is 0.559014 m and Front is (0,.193256,.244389)
        // in its orthonormal local frame. The baked head is separate from the shell.
        internal static FieldPlayerHelmetPreview TryAttachV5(ApprovedEquipmentV5 assets,
            Transform modelRoot, Transform head, Transform crown, Transform front)
        {
            if (assets == null || !assets.CanFitHelmet || modelRoot == null ||
                head == null || crown == null || front == null ||
                !TryFrame(head.position, crown.position, front.position, out var rotation))
                return null;

            float ratio = Vector3.Distance(head.position, crown.position) / .5590143f;
            if (float.IsNaN(ratio) || float.IsInfinity(ratio) || ratio <= 0f ||
                Vector3.Distance(front.position, head.position + rotation *
                    (new Vector3(0f, .1932562f, .2443891f) * ratio)) > .012f)
                return null;

            // The fitting pass changes cheeks, eyes and neck. Hide all original corresponding
            // renderers only while the matching fitted shell/head are shown; never alter skin data.
            var original = new List<Renderer>();
            bool haveHead = false, haveNeck = false;
            foreach (var r in modelRoot.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("Head")) haveHead = true;
                if (n.StartsWith("Neck")) haveNeck = true;
                if (n.StartsWith("Head") || n.StartsWith("Neck") || n.StartsWith("Ear") ||
                    n.StartsWith("Eye") || n.StartsWith("Nose") || n.StartsWith("Smile"))
                    original.Add(r);
            }
            if (!haveHead || !haveNeck) return null;

            var instance = new GameObject("Helmet_V5_Fitted_Visual");
            instance.SetActive(false);
            instance.transform.SetPositionAndRotation(head.position, rotation);
            instance.transform.localScale = Vector3.one * ratio;
            instance.transform.SetParent(head, true);
            ApprovedArtMesh.Place("Helmet V5 shell and cage", instance.transform, assets.Helmet, assets.Material);
            ApprovedArtMesh.Place("V5 fitted face and neck", instance.transform, assets.FittedHead, assets.Material);
            return new FieldPlayerHelmetPreview(instance, original);
        }

        internal void SetVisible(bool show)
        {
            if (model == null || visible == show) return;
            visible = show;
            model.SetActive(show);
            for (int i = 0; i < ears.Count; i++)
                if (ears[i] != null) ears[i].enabled = !show && earStates[i];
        }
    }
}

