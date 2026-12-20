using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Mangueira ou cabo que passa por vários pontos e se dobra com eles. Com anéis fica corrugada.</summary>
    public sealed class Hose
    {
        const int Sides = 10, Fine = 160;
        readonly float r;
        readonly int rings;
        readonly bool ribs;
        readonly Mesh mesh;
        readonly Vector3[] v, n, line = new Vector3[Fine + 1];
        readonly float[] far = new float[Fine + 1];

        public int Triangles { get; }

        /// <param name="length">Comprimento aproximado, para saber quantos anéis leva.</param>
        public Hose(string name, Transform parent, Material mat, float r, float length, bool ribs)
        {
            this.r = r;
            this.ribs = ribs;
            rings = ribs ? Mathf.CeilToInt(length / 0.011f) * 4 : Mathf.CeilToInt(length / 0.02f) + 2;
            v = new Vector3[rings * (Sides + 1)];
            n = new Vector3[v.Length];
            var place = new Vector2[v.Length];
            var tr = new List<int>();
            for (int i = 0; i < rings; i++)
                for (int j = 0; j <= Sides; j++)
                {
                    int x = i * (Sides + 1) + j;
                    place[x] = new Vector2(j * r * 0.63f, i * length / rings);
                    if (i == 0 || j == 0) continue;
                    int a = x - Sides - 2, b = x - Sides - 1;
                    tr.AddRange(new[] { a, b, x, a, x, x - 1 });
                }
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.vertices = v;
            mesh.normals = n;
            mesh.SetUVs(0, place);
            mesh.SetUVs(1, place);
            mesh.colors = new Color[v.Length];
            mesh.SetTriangles(tr, 0);
            Triangles = tr.Count / 3;
            Kit.Show(name, parent, mesh, mat);
        }

        Vector3[] last;
        static readonly float[] cos = Circle(Mathf.Cos), sin = Circle(Mathf.Sin);
        const UnityEngine.Rendering.MeshUpdateFlags Quick = UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices | UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds;

        static float[] Circle(System.Func<float, float> f)
        {
            var a = new float[Sides + 1];
            for (int j = 0; j <= Sides; j++) a[j] = f(j * Mathf.PI * 2 / Sides);
            return a;
        }

        /// <summary>
        /// Passa a mangueira por estes pontos, com curvas suaves. São milhares de vértices: se os pontos não mexeram, não
        /// faz nada, e as contas estão escritas por extenso porque assim demoram muito menos.
        /// </summary>
        public void Set(params Vector3[] p)
        {
            bool same = last != null && last.Length == p.Length;
            for (int i = 0; same && i < p.Length; i++) same = (p[i] - last[i]).sqrMagnitude < 1e-9f;
            if (same) return;
            last = p;
            int spans = p.Length - 1;
            Vector3 low = p[0], high = p[0];
            for (int i = 0; i <= Fine; i++)
            {
                float u = i / (float)Fine * spans;
                int k = Mathf.Min((int)u, spans - 1);
                float t = u - k;
                Vector3 b = p[k], c = p[k + 1], a = k > 0 ? p[k - 1] : b * 2 - c, d = k + 2 <= spans ? p[k + 2] : c * 2 - b;
                line[i] = 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t));
                far[i] = i == 0 ? 0 : far[i - 1] + (line[i] - line[i - 1]).magnitude;
                low = Vector3.Min(low, line[i]);
                high = Vector3.Max(high, line[i]);
            }
            Vector3 start = (line[1] - line[0]).normalized;
            Vector3 side = Vector3.Cross(start, Mathf.Abs(start.y) > 0.8f ? Vector3.right : Vector3.up).normalized;
            for (int i = 0, k = 0, x = 0; i < rings; i++)
            {
                // Quatro cortes por anel: vale, subida, crista e descida.
                float s = far[Fine] * i / (rings - 1);
                while (k < Fine - 1 && far[k + 1] < s) k++;
                Vector3 c = Vector3.Lerp(line[k], line[k + 1], Mathf.InverseLerp(far[k], far[k + 1], s));
                Vector3 fwd = (line[Mathf.Min(k + 2, Fine)] - line[Mathf.Max(k - 1, 0)]).normalized;
                side = (side - fwd * Vector3.Dot(side, fwd)).normalized;
                Vector3 up = Vector3.Cross(fwd, side);
                int part = i & 3;
                float wide = !ribs || part == 1 || part == 2 ? r : r * 0.82f;
                float lean = !ribs ? 0 : part == 0 ? -0.5f : part == 1 ? -0.6f : part == 2 ? 0.6f : 0.5f;
                // O raio e o eixo são perpendiculares, por isso o comprimento da normal sabe-se logo.
                float unit = 1 / Mathf.Sqrt(1 + lean * lean), fx = fwd.x * lean, fy = fwd.y * lean, fz = fwd.z * lean;
                for (int j = 0; j <= Sides; j++, x++)
                {
                    float cj = cos[j], sj = sin[j], dx = side.x * cj + up.x * sj, dy = side.y * cj + up.y * sj, dz = side.z * cj + up.z * sj;
                    ref var q = ref v[x];
                    q.x = c.x + dx * wide;
                    q.y = c.y + dy * wide;
                    q.z = c.z + dz * wide;
                    ref var m = ref n[x];
                    m.x = (dx + fx) * unit;
                    m.y = (dy + fy) * unit;
                    m.z = (dz + fz) * unit;
                }
            }
            mesh.SetVertices(v, 0, v.Length, Quick);
            mesh.SetNormals(n, 0, n.Length, Quick);
            mesh.bounds = new Bounds((low + high) / 2, high - low + Vector3.one * (r * 2));
        }
    }
}
