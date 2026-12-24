using UnityEngine;

namespace Crosse
{
    /// <summary>A small pulsing ring on the grass under a dropped stick (the same ring as the high-ball marker, much smaller).</summary>
    public class StickMarker : MonoBehaviour
    {
        const float Radius = 0.75f;
        SpriteRenderer ring;

        public static void Attach(GameObject stick)
        {
            var go = new GameObject("StickRing");
            go.transform.SetParent(stick.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.07f, 0f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lies flat on the ground
            var m = go.AddComponent<StickMarker>();
            m.ring = go.AddComponent<SpriteRenderer>();
            m.ring.sprite = BallMarker.MakeRingSprite();
            m.ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m.ring.receiveShadows = false;
        }

        void LateUpdate()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            transform.localScale = Vector3.one * (Radius * (0.94f + 0.12f * pulse) / 0.46f);
            ring.color = new Color(1f, 0.92f, 0.3f, 0.7f + 0.25f * pulse);
        }

        void OnDestroy()
        {
            // the sprite and its texture were made for this one marker
            if (ring == null || ring.sprite == null) return;
            Destroy(ring.sprite.texture);
            Destroy(ring.sprite);
        }
    }
}
