using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>Shared, optional baked meshes from the approved V5 helmet and V2 goalie masters.</summary>
    internal sealed class ApprovedEquipmentV5
    {
        internal readonly Mesh Helmet, FittedHead, Protector, GoalieStick;
        internal readonly Material Material;

        internal ApprovedEquipmentV5()
        {
            var shader = Resources.Load<Shader>("Art/WoodlandSurface");
            if (shader == null || !shader.isSupported) return;
            Material = new Material(shader) { name = "Approved equipment vertex colors" };
            Helmet = ApprovedArtMesh.Load("HelmetFitV5");
            FittedHead = ApprovedArtMesh.Load("HeadFitV5");
            Protector = ApprovedArtMesh.Load("GoalieProtectorV2");
            GoalieStick = ApprovedArtMesh.Load("GoalieStickV2");
        }

        internal bool CanFitHelmet => Material != null && Helmet != null && FittedHead != null;
        internal bool CanFitGoalie => CanFitHelmet && Protector != null && GoalieStick != null;

        // Only instantiate visuals. The existing rig, pocket, grip targets, colliders and
        // save poses remain authoritative, including the left-handed mirrored stick.
        internal bool TryAttachGoalie(Athlete athlete, Transform spine,
            List<Renderer> legacy, out GameObject stickVisual)
        {
            stickVisual = null;
            if (!CanFitGoalie || spine == null || athlete == null ||
                athlete.facingRoot == null || athlete.stickRig == null || athlete.pocket == null)
                return false;
            Transform rig = athlete.stickRig;
            Transform head = rig.Find("Head");
            Transform shaft = rig.Find("StickShaft");
            if (head == null || shaft == null || athlete.pocket.parent != rig) return false;
            var shaftRenderer = shaft.GetComponent<Renderer>();
            var headRenderers = head.GetComponentsInChildren<Renderer>(true);
            if (shaftRenderer == null || headRenderers.Length == 0) return false;

            // Protector shares the existing base-player rest space. Bake scale once, attach
            // rigidly to Spine and inherit goalie tilt, saves and body movement.
            var chest = ApprovedArtMesh.Place("Goalie V2 chest protector", athlete.facingRoot, Protector, Material);
            chest.transform.localScale = Vector3.one * (2.12f / 1.794f);
            chest.transform.SetParent(spine, true);

            // Source shaft is +Y and cup opens toward +Z. Fit pocket at local origin, with
            // shaft spanning the original 1.5 m grip axis. Parent to the existing mirrored rig.
            stickVisual = ApprovedArtMesh.Place("Goalie V2 crosse", rig, GoalieStick, Material);
            stickVisual.transform.localPosition = athlete.pocket.localPosition;
            stickVisual.transform.localRotation = head.localRotation;
            if (shaftRenderer.enabled) legacy.Add(shaftRenderer);
            foreach (var r in headRenderers) if (r.enabled) legacy.Add(r);
            return true;
        }

        internal void Release()
        {
            if (Helmet != null) Object.Destroy(Helmet);
            if (FittedHead != null) Object.Destroy(FittedHead);
            if (Protector != null) Object.Destroy(Protector);
            if (GoalieStick != null) Object.Destroy(GoalieStick);
            if (Material != null) Object.Destroy(Material);
        }
    }
}
