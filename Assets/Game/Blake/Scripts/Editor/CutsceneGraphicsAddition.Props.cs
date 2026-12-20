using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TheWayBack.EditorTools;

namespace TheWayOut.Blake.EditorTools
{
    /// <summary>
    /// Real shaped props for the interview-room table (05): a water jug with a handle, two ceramic mugs with handles,
    /// and a recorder with mics and buttons instead of boxes. Meshes are lathed/swept in code (no import step) and
    /// saved to the git-ignored Generated folder. Names and positions match the old boxes.
    /// </summary>
    public static partial class CutsceneGraphicsAddition
    {
        private const float TableTop = 0.77f;

        private static void DressInterviewTable(Transform root, Material plastic, Material cup, Material steel, Material trim, Material led)
        {
            var coffee = Mat("CG_Coffee", new Color(0.09f, 0.05f, 0.03f), 0.85f);

            // jug: wide body, narrow neck with a flared lip, a loop handle on the side
            var jug = new ProfileMesh();
            jug.Lathe(new[]
            {
                (0f, 0f), (0.04f, 0f), (0.056f, 0.006f), (0.062f, 0.03f), (0.064f, 0.08f), (0.06f, 0.14f), (0.05f, 0.18f),
                (0.046f, 0.2f), (0.052f, 0.215f), (0.053f, 0.22f), (0.05f, 0.22f), (0.044f, 0.2f), (0.054f, 0.14f),
                (0.058f, 0.08f), (0.056f, 0.03f), (0.04f, 0.01f), (0f, 0.01f),
            });
            jug.Tube(HandlePath(0.058f, 0.17f, 0.06f, 0.1f), 0.007f);
            PropObject(root, "Jug", jug.Save("Jug"), plastic, new Vector3(0.1f, TableTop, 0.35f), 20f);

            MakeMug(root, "Cup 1", new Vector3(-0.1f, TableTop, 0.4f), -35f, cup, coffee, true);
            MakeMug(root, "Cup 2", new Vector3(0.28f, TableTop, 0.45f), 150f, cup, coffee, false);

            // recorder detail on top of the existing "Recorder" body (centre -0.45, 0.79, 0.1; top at 0.825)
            var topY = 0.826f;
            B(root, "Recorder Plate", new Vector3(-0.45f, topY, 0.1f), new Vector3(0.27f, 0.003f, 0.14f), trim);
            B(root, "Recorder Grille", new Vector3(-0.45f, topY + 0.002f, 0.07f), new Vector3(0.1f, 0.002f, 0.04f), steel);
            for (int i = 0; i < 2; i++)
            {
                var mic = Cyl(root, "Recorder Mic", new Vector3(-0.5f + i * 0.1f, topY + 0.012f, 0.15f), new Vector3(0.018f, 0.012f, 0.018f), steel);
                NoShadow(mic);
            }
            for (int i = 0; i < 3; i++)
                B(root, "Recorder Button", new Vector3(-0.38f - i * 0.025f, topY + 0.004f, 0.045f), new Vector3(0.016f, 0.005f, 0.012f), steel);
        }

        private static void MakeMug(Transform root, string name, Vector3 pos, float yaw, Material cup, Material coffee, bool filled)
        {
            var m = new ProfileMesh();
            m.Lathe(new[]
            {
                (0f, 0f), (0.026f, 0f), (0.032f, 0.004f), (0.035f, 0.02f), (0.038f, 0.06f), (0.04f, 0.085f), (0.0405f, 0.09f),
                (0.0375f, 0.09f), (0.0355f, 0.06f), (0.032f, 0.02f), (0.026f, 0.008f), (0f, 0.008f),
            });
            m.Tube(HandlePath(0.039f, 0.065f, 0.035f, 0.05f), 0.0045f);
            var go = PropObject(root, name, m.Save(name.Replace(" ", "")), cup, pos, yaw);
            if (filled)
            {
                var c = Cyl(go.transform, "Coffee", Vector3.zero, new Vector3(0.068f, 0.0005f, 0.068f), coffee);
                c.transform.localPosition = new Vector3(0f, 0.075f, 0f);
                NoShadow(c);
            }
        }

        /// <summary>A C-shaped handle on the +x side: leaves the body at (x, yTop), bulges out, returns at (x, yBottom).</summary>
        private static List<Vector3> HandlePath(float x, float yTop, float reach, float yBottom)
        {
            var pts = new List<Vector3>();
            float mid = (yTop + yBottom) * 0.5f, rad = (yTop - yBottom) * 0.5f;
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.PI * i / 12f;   // 0 = top, pi = bottom, bulging to +x
                pts.Add(new Vector3(x - 0.004f + Mathf.Sin(a) * reach, mid + Mathf.Cos(a) * rad, 0f));
            }
            return pts;
        }

        private static GameObject PropObject(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Tiny mesh builder: lathe (surface of revolution) and swept tube, smooth-shaded, saved as an asset.</summary>
        private sealed class ProfileMesh
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<int> _t = new List<int>();
            private const int Seg = 32;

            /// <summary>Profile of (radius, height) pairs from the outer base centre, up the outside, over the rim, down the inside.</summary>
            public void Lathe((float r, float y)[] profile)
            {
                int start = _v.Count;
                foreach (var p in profile)
                    for (int k = 0; k < Seg; k++)
                    {
                        float a = Mathf.PI * 2f * k / Seg;
                        _v.Add(new Vector3(p.r * Mathf.Cos(a), p.y, p.r * Mathf.Sin(a)));
                    }
                for (int j = 0; j < profile.Length - 1; j++)
                    for (int k = 0; k < Seg; k++)
                    {
                        int k2 = (k + 1) % Seg;
                        int a = start + j * Seg + k, b = start + (j + 1) * Seg + k, c = start + (j + 1) * Seg + k2, d = start + j * Seg + k2;
                        _t.Add(a); _t.Add(b); _t.Add(c);
                        _t.Add(a); _t.Add(c); _t.Add(d);
                    }
            }

            /// <summary>Circle of the given radius swept along a path in the xy plane.</summary>
            public void Tube(List<Vector3> path, float radius)
            {
                const int Ring = 8;
                int start = _v.Count;
                for (int i = 0; i < path.Count; i++)
                {
                    var dir = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    var side = Vector3.Cross(dir, Vector3.forward).normalized;   // in-plane normal
                    for (int k = 0; k < Ring; k++)
                    {
                        float a = Mathf.PI * 2f * k / Ring;
                        _v.Add(path[i] + (side * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a)) * radius);
                    }
                }
                for (int i = 0; i < path.Count - 1; i++)
                    for (int k = 0; k < Ring; k++)
                    {
                        int k2 = (k + 1) % Ring;
                        int a = start + i * Ring + k, b = start + (i + 1) * Ring + k, c = start + (i + 1) * Ring + k2, d = start + i * Ring + k2;
                        // checked by hand: with side = cross(dir, forward) this winding faces away from the tube axis
                        _t.Add(a); _t.Add(b); _t.Add(c);
                        _t.Add(a); _t.Add(c); _t.Add(d);
                    }
            }

            public Mesh Save(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_v);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                string dir = $"{Folder}/Props";
                ProjectPaths.EnsureFolder(dir);
                string path = $"{dir}/{name}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
        }
    }
}
