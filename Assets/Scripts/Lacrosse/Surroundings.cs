using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Makes the things round the field solid, so a ball thrown at them comes back off instead of going through: the
    /// bleachers, the scorer's table, the snack bar, the light poles, the trees and the meadow they stand on. The art
    /// builds those with no colliders, so this finds them by name once they are up and gives them invisible ones.
    /// The sizes are read off WoodlandCommunityProps and StadiumNight: move something there, move it here.
    /// </summary>
    public class Surroundings : MonoBehaviour
    {
        public const string Solid = "Scenery";
        const float Bouncy = 0.55f;          // how much of its pace a ball keeps off them
        const float SettleFor = 0.5f;        // s: the night game hides the trees by its light poles after the venue is up
        const float PoleOutside = 8.2f, PoleHigh = 14f;

        Transform venue, done;
        float since;
        PhysicsMaterial material;

        void Update()
        {
            var now = transform.Find("Woodland V3 visual environment") ?? transform.Find("Woodland V2 visual environment");
            if (now != venue) { venue = now; since = Time.time; }
            if (venue == null || venue == done || Time.time - since < SettleFor) return;
            done = venue;
            Build();
        }

        void Build()
        {
            if (material == null)
                material = new PhysicsMaterial("SceneryMat") { bounciness = Bouncy, bounceCombine = PhysicsMaterialCombine.Maximum };

            // the list is taken first: the colliders go in as new children while we walk it
            var things = venue.GetComponentsInChildren<Transform>(true);
            foreach (var t in things)
            {
                if (t.name.StartsWith("Aluminum bleachers")) Bleachers(Copy(t));
                else if (t.name.StartsWith("Midfield scorer's table")) Table(Copy(t));
                else if (t.name.StartsWith("Woodland snack bar")) SnackBar(Copy(t));
                else if (t.name == "Woodland tree") Tree(t);
                else if (t.name.StartsWith("Rolling meadow")) Meadow(t);
                else if (t.name.StartsWith("Stadium lights")) Poles();
            }
        }

        /// <summary>An empty stand-in where the prop is. The prop itself is switched off when it blocks the camera's view;
        /// the ball still has to bounce off it then.</summary>
        GameObject Copy(Transform of)
        {
            var go = new GameObject(Solid);
            go.transform.SetParent(of.parent, false);
            go.transform.localPosition = of.localPosition;
            go.transform.localRotation = of.localRotation;
            go.transform.localScale = of.localScale;
            return go;
        }

        void Box(GameObject on, Vector3 center, Vector3 size)
        {
            var c = on.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
            c.sharedMaterial = material;
        }

        void Bleachers(GameObject on)
        {
            for (int row = 0; row < 3; row++)
            {
                float seat = 0.47f + row * 0.38f;
                Box(on, new Vector3(0f, seat * 0.5f, 0.15f - row * 0.74f), new Vector3(4.8f, seat, 0.74f));
            }
            Box(on, new Vector3(0f, 1.58f, -1.82f), new Vector3(4.6f, 0.45f, 0.1f)); // the back rails
        }

        void Table(GameObject on)
        {
            Box(on, new Vector3(0f, 0.74f, 0f), new Vector3(2.15f, 0.2f, 0.77f));
            Box(on, new Vector3(0f, 1.18f, -0.04f), new Vector3(1.15f, 0.59f, 0.1f)); // the scoreboard
        }

        void SnackBar(GameObject on)
        {
            Box(on, new Vector3(0f, 1.08f, 0f), new Vector3(4.44f, 2.16f, 2.53f));
            Box(on, new Vector3(0f, 0.97f, 1.41f), new Vector3(2.57f, 0.13f, 0.54f)); // the counter
            foreach (float side in new[] { -1f, 1f })
            {
                var roof = new GameObject(Solid);
                roof.transform.SetParent(on.transform, false);
                roof.transform.localPosition = new Vector3(0f, 2.40f, side * 0.72f);
                roof.transform.localRotation = Quaternion.Euler(side * 17.7f, 0f, 0f);
                Box(roof, Vector3.zero, new Vector3(4.74f, 0.11f, 1.51f));
            }
        }

        void Tree(Transform tree)
        {
            var look = tree.GetComponent<MeshRenderer>();
            var mesh = tree.GetComponent<MeshFilter>();
            if (look == null || !look.enabled || mesh == null || mesh.sharedMesh == null) return; // not there tonight
            var on = Copy(tree);
            var trunk = on.AddComponent<CapsuleCollider>();
            trunk.center = new Vector3(0f, 1.5f, 0f);
            trunk.radius = 0.25f;
            trunk.height = 3f;
            trunk.sharedMaterial = material;
            var crown = on.AddComponent<SphereCollider>(); // the thick of the leaves, not every tip
            crown.center = new Vector3(0f, mesh.sharedMesh.bounds.max.y - 2.8f, 0f);
            crown.radius = 2.8f;
            crown.sharedMaterial = material;
        }

        // the ground the field is on stops a few metres past the lines: beyond that a ball needs this to land on
        void Meadow(Transform meadow)
        {
            var mesh = meadow.GetComponent<MeshFilter>();
            if (mesh != null) meadow.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
        }

        void Poles()
        {
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var on = new GameObject(Solid);
                    on.transform.SetParent(venue, false);
                    on.transform.localPosition = new Vector3(x * (LacrosseMatch.HalfWid + PoleOutside), 0f, z * LacrosseMatch.HalfLen);
                    var pole = on.AddComponent<CapsuleCollider>();
                    pole.center = new Vector3(0f, PoleHigh * 0.5f, 0f);
                    pole.radius = 0.3f;
                    pole.height = PoleHigh;
                    pole.sharedMaterial = material;
                }
        }
    }
}
