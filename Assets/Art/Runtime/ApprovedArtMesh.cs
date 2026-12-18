using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace Crosse
{
    // Quantized, gzip-compressed baked geometry from the approved Blender masters.
    internal static class ApprovedArtMesh
    {
        internal static Mesh Load(string name)
        {
            var asset = Resources.Load<TextAsset>("Art/" + name);
            if (asset == null) return null;
            try
            {
                using var stream = new GZipStream(new MemoryStream(asset.bytes), CompressionMode.Decompress);
                using var reader = new BinaryReader(stream);
                if (reader.ReadUInt32() != 0x314d414c) return null; // LAM1
                int count = reader.ReadInt32(), indices = reader.ReadInt32();
                if (count < 3 || count > 200000 || indices < 3 || indices > 1200000 || indices % 3 != 0) return null;
                var vertices = new Vector3[count]; var colors = new Color32[count];
                for (int i = 0; i < count; i++)
                {
                    vertices[i] = new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * .001f;
                    colors[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
                }
                var triangles = new int[indices];
                for (int i = 0; i < indices; i++)
                {
                    triangles[i] = reader.ReadInt32();
                    if (triangles[i] < 0 || triangles[i] >= count) return null;
                }
                var mesh = new Mesh { name = name, indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.vertices = vertices; mesh.colors32 = colors; mesh.triangles = triangles;
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                return mesh;
            }
            catch (Exception e) { Debug.Log("Optional art geometry unavailable: " + name + " (" + e.GetType().Name + ")"); return null; }
        }

        internal static GameObject Place(string name, Transform parent, Mesh mesh, Material material)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            return obj;
        }
    }
}
