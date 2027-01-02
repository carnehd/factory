using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Chapa com qualquer contorno simples (com reentrâncias, ou com furos ligados à borda por um rasgo fino), deitada em XZ
    /// e com a grossura em Y. O Plate do Mold só serve quando o meio vê o contorno todo; aqui corta-se o contorno em
    /// triângulos pelas orelhas.
    /// </summary>
    public static class Slab
    {
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static float Area(Vector2[] o)
        {
            float s = 0;
            for (int i = 0; i < o.Length; i++) s += Cross(o[i], o[(i + 1) % o.Length]);
            return s / 2;
        }

        static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            const float e = 1e-9f;
            return Cross(b - a, p - a) > e && Cross(c - b, p - b) > e && Cross(a - c, p - c) > e;
        }

        /// <summary>Triângulos do contorno, que tem de andar ao contrário dos ponteiros (em x, z).</summary>
        public static List<int> Ears(Vector2[] p)
        {
            var idx = new List<int>();
            for (int i = 0; i < p.Length; i++) idx.Add(i);
            var t = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 100000)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count && !cut; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (Cross(p[b] - p[a], p[c] - p[b]) <= 1e-10f) continue;
                    bool blocked = false;
                    foreach (int j in idx)
                    {
                        if (j == a || j == b || j == c) continue;
                        if (Inside(p[j], p[a], p[b], p[c])) { blocked = true; break; }
                    }
                    if (blocked) continue;
                    t.AddRange(new[] { a, b, c });
                    idx.RemoveAt(i);
                    cut = true;
                }
                if (!cut) break;
            }
            if (idx.Count == 3) t.AddRange(new[] { idx[0], idx[1], idx[2] });
            return t;
        }

        /// <summary>A malha da chapa: de y = 0 a y = h, com as faces de cima e de baixo e as paredes à volta.</summary>
        public static Mesh Make(string name, Vector2[] o, float h, float uv = 2)
        {
            if (Area(o) < 0) { o = (Vector2[])o.Clone(); System.Array.Reverse(o); }
            var ears = Ears(o);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var u = new List<Vector2>();
            var t = new List<int>();
            int n0 = o.Length;
            // Em cima e em baixo.
            foreach (float y in new[] { h, 0f })
            {
                int start = v.Count;
                foreach (var p in o) { v.Add(new Vector3(p.x, y, p.y)); n.Add(y > 0 ? Vector3.up : Vector3.down); u.Add(p * uv); }
                for (int i = 0; i < ears.Count; i += 3)
                {
                    if (y > 0) t.AddRange(new[] { start + ears[i], start + ears[i + 2], start + ears[i + 1] });
                    else t.AddRange(new[] { start + ears[i], start + ears[i + 1], start + ears[i + 2] });
                }
            }
            // As paredes, cada uma com a sua normal para fora.
            float run = 0;
            for (int i = 0; i < n0; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % n0], d = b - a;
                if (d.sqrMagnitude < 1e-12f) continue;
                var out3 = new Vector3(d.y, 0, -d.x).normalized;
                int s = v.Count;
                v.Add(new Vector3(a.x, 0, a.y)); v.Add(new Vector3(b.x, 0, b.y)); v.Add(new Vector3(b.x, h, b.y)); v.Add(new Vector3(a.x, h, a.y));
                for (int k = 0; k < 4; k++) n.Add(out3);
                float len = d.magnitude;
                u.Add(new Vector2(run, 0) * uv); u.Add(new Vector2(run + len, 0) * uv); u.Add(new Vector2(run + len, h) * uv); u.Add(new Vector2(run, h) * uv);
                run += len;
                t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            }
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, u);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A chapa como objeto com o material dado.</summary>
        public static Transform Show(string name, Transform parent, Vector2[] o, float h, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Make(name, o, h);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
