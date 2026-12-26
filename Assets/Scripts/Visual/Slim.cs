using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Factory
{
    /// <summary>
    /// Versões leves de uma malha: junta os pontos que ficam a menos de uma distância uns dos outros. Escolhe-se essa distância
    /// mais pequena do que um ponto do ecrã no sítio onde a versão se vê, e a diferença não se nota.
    /// </summary>
    static class Slim
    {
        static readonly Dictionary<(string, int), Mesh> made = new Dictionary<(string, int), Mesh>();

        /// <summary>A mesma malha com menos triângulos, com os materiais dela. Se não poupar nada, devolve a própria.</summary>
        internal static Mesh Of(Mesh m, float cell) => Get(m.GetEntityId() + " leve", cell, () => Make(m, cell, false, null));

        /// <summary>Só a forma, para a sombra: um material e mais nada.</summary>
        internal static Mesh Shade(Mesh m, float cell) => Get(m.GetEntityId() + " sombra", cell, () => Make(m, cell, true, null));

        /// <summary>Com uma cor por material, para se desenhar toda de uma vez. inks = a cor de cada parte, na paleta do Crowd.</summary>
        internal static Mesh Inked(Mesh m, float cell, Vector2[] inks) => Get(m.GetEntityId() + " cor " + string.Join(" ", Array.ConvertAll(inks, i => i.x.ToString("0.000"))), cell, () => Make(m, cell, false, inks));

        static Mesh Get(string key, float cell, Func<Mesh> make)
        {
            var k = (key, Mathf.RoundToInt(cell * 10000));
            if (!made.TryGetValue(k, out var m) || !m) { made[k] = m = make(); Kit.Share(m); }
            return m;
        }

        internal static Mesh Make(Mesh m, float cell, bool bare, Vector2[] inks)
        {
            var p = m.vertices;
            var n = m.normals;
            var uv = m.uv;
            var place = m.uv2;
            var look = m.colors32;
            var cells = new Dictionary<(int, int, int), int>();
            var of = new int[p.Length];
            var sum = new List<Vector3>();
            var many = new List<int>();
            for (int i = 0; i < p.Length; i++)
            {
                var k = (Mathf.RoundToInt(p[i].x / cell), Mathf.RoundToInt(p[i].y / cell), Mathf.RoundToInt(p[i].z / cell));
                if (!cells.TryGetValue(k, out int c)) { cells[k] = c = sum.Count; sum.Add(default); many.Add(0); }
                of[i] = c;
                sum[c] += p[i];
                many[c]++;
            }
            for (int c = 0; c < sum.Count; c++) sum[c] /= many[c];

            var op = new List<Vector3>();
            var on = new List<Vector3>();
            var ouv = new List<Vector2>();
            var oplace = new List<Vector2>();
            var olook = new List<Color32>();
            var tris = new List<List<int>>();
            var corners = new Dictionary<(int, int, int), int>();
            var seen = new HashSet<(int, int, int)>();
            int was = 0, now = 0;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                if (s == 0 || !bare && inks == null) tris.Add(new List<int>());
                var to = tris[tris.Count - 1];
                var from = m.GetTriangles(s);
                was += from.Length;
                int Corner(int v)
                {
                    var d = bare ? default : n[v];
                    int q = bare ? 0 : (Mathf.RoundToInt(d.x * 1.3f) + 1) * 9 + (Mathf.RoundToInt(d.y * 1.3f) + 1) * 3 + Mathf.RoundToInt(d.z * 1.3f) + 1;
                    var k = (of[v], q, bare ? 0 : s);
                    if (corners.TryGetValue(k, out int o)) { if (!bare) on[o] += d; return o; }
                    corners[k] = o = op.Count;
                    op.Add(sum[of[v]]);
                    if (bare) return o;
                    on.Add(d);
                    ouv.Add(inks != null ? inks[s] : uv.Length > 0 ? uv[v] : default);
                    oplace.Add(place.Length > 0 ? place[v] : default);
                    olook.Add(look.Length > 0 ? look[v] : new Color32(255, 255, 255, 255));
                    return o;
                }
                for (int i = 0; i < from.Length; i += 3)
                {
                    int a = of[from[i]], b = of[from[i + 1]], c = of[from[i + 2]];
                    if (a == b || b == c || a == c) continue;
                    // Dois triângulos que ficaram um em cima do outro, virados para o mesmo lado.
                    if (!seen.Add(a < b && a < c ? (a, b, c) : b < c ? (b, c, a) : (c, a, b))) continue;
                    for (int j = 0; j < 3; j++) to.Add(Corner(from[i + j]));
                    now += 3;
                }
            }
            // Uma malha que já era simples fica como estava.
            if (!bare && inks == null && now > was * 0.85f) return m;
            var r = new Mesh { name = m.name + (bare ? ", sombra leve" : ", leve"), indexFormat = op.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            r.SetVertices(op);
            if (!bare)
            {
                for (int i = 0; i < on.Count; i++) on[i] = on[i].normalized;
                r.SetNormals(on);
                r.SetUVs(0, ouv);
                if (place.Length > 0) r.SetUVs(1, oplace);
                if (look.Length > 0) r.SetColors(olook);
            }
            r.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) r.SetTriangles(tris[i], i);
            r.RecalculateBounds();
            return r;
        }

        // ---------- Malhas iguais ----------

        static readonly Dictionary<(int, int, int), Mesh> same = new Dictionary<(int, int, int), Mesh>();
        static readonly List<Vector3> points = new List<Vector3>();

        /// <summary>Se já houver uma malha igual a esta, troca-a por ela: as iguais desenham-se de uma vez.</summary>
        internal static void Share(MeshFilter f, HashSet<Mesh> shared)
        {
            var m = f.sharedMesh;
            if (!m || shared.Contains(m)) return;
            m.GetVertices(points);
            int h = 17, g = 31;
            unchecked
            {
                foreach (var p in points)
                {
                    int x = Mathf.RoundToInt(p.x * 2000), y = Mathf.RoundToInt(p.y * 2000), z = Mathf.RoundToInt(p.z * 2000);
                    h = h * 486187739 + x; h = h * 486187739 + y; h = h * 486187739 + z;
                    g = (g ^ x + y * 31 + z * 977) * 16777619;
                }
            }
            var k = (h, g, points.Count);
            if (same.TryGetValue(k, out var one) && one) { f.sharedMesh = one; UnityEngine.Object.Destroy(m); return; }
            same[k] = m;
            Kit.Share(m);
        }
    }
}
