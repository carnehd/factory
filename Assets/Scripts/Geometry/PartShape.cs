using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    public enum RawForm { Cubo, Cilindro, Barra, Varão }
    public enum Substance { Madeira, Ferro, Vidro, Areia }

    /// <summary>Matéria-prima: um material numa das formas em que chega à fábrica.</summary>
    public readonly struct RawKind : System.IEquatable<RawKind>
    {
        public readonly RawForm form;
        public readonly Substance substance;
        public RawKind(RawForm form, Substance substance) { this.form = form; this.substance = substance; }

        /// <summary>A areia só chega em caixas, e só o forno a aceita.</summary>
        public static readonly RawKind Sand = new RawKind(RawForm.Cubo, Substance.Areia);
        public static implicit operator RawKind(RawForm f) => new RawKind(f, Substance.Madeira);
        public bool Equals(RawKind o) => form == o.form && substance == o.substance;
        public override bool Equals(object o) => o is RawKind k && Equals(k);
        public override int GetHashCode() => (int)form * 16 + (int)substance;
        public static bool operator ==(RawKind a, RawKind b) => a.Equals(b);
        public static bool operator !=(RawKind a, RawKind b) => !a.Equals(b);
        public override string ToString() => substance == Substance.Areia ? "Caixa de areia" : form + " de " + substance.ToString().ToLower();
    }

    /// <summary>De que é feita cada face de uma peça.</summary>
    public static class FaceTag
    {
        public const int Raw = 0;
        public const int Cut = 1;
        public const int FirstPaint = 2;
        public const int Sand = 99;

        public static readonly string[] PaintNames = { "Vermelho", "Azul", "Amarelo", "Verde", "Branco", "Preto" };
        public static readonly Color[] PaintColors =
        {
            Hex(0xC8402F), Hex(0x2F6FB5), Hex(0xE9B22E), Hex(0x4C9A52), Hex(0xEFEAE0), Hex(0x2B2D33)
        };
        static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
    }

    /// <summary>
    /// Forma imutável de uma peça, centrada na sua caixa envolvente.
    /// Peças iguais partilham a mesma instância, por isso também partilham o modelo 3D.
    /// </summary>
    public sealed class PartShape
    {
        public readonly List<Poly> polys;
        public readonly Vector3 size;
        public readonly float volume;
        public readonly Substance substance;

        Mesh mesh;
        int[] submeshTags;
        readonly Dictionary<int, byte[]> occupancy = new Dictionary<int, byte[]>();

        public PartShape(List<Poly> source, out Vector3 center, Substance substance = Substance.Madeira)
        {
            this.substance = substance;
            Solid.Bounds(source, out var min, out var max);
            V3d c = (min + max) * 0.5;
            center = c.ToVector3();
            polys = c.Length < 1e-9 ? source : Solid.Map(source, v => v - c);
            size = (max - min).ToVector3();
            volume = (float)Solid.Volume(polys);
        }

        public static PartShape Raw(RawKind kind)
        {
            if (!raws.TryGetValue(kind, out var s))
            {
                List<Poly> p = kind.substance == Substance.Areia ? SandBox() : kind.form switch
                {
                    RawForm.Cilindro => Solid.Cylinder(new V3d(0, -0.5, 0), new V3d(0, 0.5, 0), 0.5, 32, FaceTag.Raw),
                    RawForm.Varão => Solid.Cylinder(new V3d(0, -0.6, 0), new V3d(0, 0.6, 0), 0.2, 32, FaceTag.Raw),
                    RawForm.Barra => Solid.Box(0.5, 0.5, 1.2, FaceTag.Raw),
                    _ => Solid.Box(1, 1, 1, FaceTag.Raw)
                };
                raws[kind] = s = new PartShape(p, out _, kind.substance);
            }
            return s;
        }
        static readonly Dictionary<RawKind, PartShape> raws = new Dictionary<RawKind, PartShape>();

        /// <summary>Caixote de madeira aberto, cheio de areia quase até cima.</summary>
        static List<Poly> SandBox()
        {
            const double w = 0.95, h = 0.6, t = 0.07;
            var r = new List<Poly>();
            void Add(double x, double y, double z, double sx, double sy, double sz, int tag) =>
                r.AddRange(Solid.Map(Solid.Box(sx, sy, sz, tag), v => v + new V3d(x, y, z)));
            for (int s = -1; s <= 1; s += 2)
            {
                Add(s * (w - t) / 2, 0, 0, t, h, w, FaceTag.Raw);
                Add(0, 0, s * (w - t) / 2, w - 2 * t, h, t, FaceTag.Raw);
            }
            Add(0, -0.04, 0, w - 2 * t, h - 0.08, w - 2 * t, FaceTag.Sand);
            return r;
        }

        // ---------- Modelo 3D ----------

        public Mesh Mesh { get { if (mesh == null) BuildMesh(); return mesh; } }
        /// <summary>Etiqueta de face de cada submesh, pela mesma ordem.</summary>
        public int[] SubmeshTags { get { if (mesh == null) BuildMesh(); return submeshTags; } }

        void BuildMesh()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new SortedDictionary<int, List<int>>();
            var corners = SmoothCorners();
            foreach (var p in polys)
            {
                if (!tris.TryGetValue(p.tag, out var t)) tris[p.tag] = t = new List<int>();
                int b = verts.Count;
                Vector3 n = p.plane.n.ToVector3();
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                foreach (var q in p.v)
                {
                    Vector3 v = q.ToVector3();
                    verts.Add(v);
                    normals.Add(p.smooth ? SmoothNormal(corners[Cell(q)], n) : n);
                    uvs.Add(ay >= ax && ay >= az ? new Vector2(v.x, v.z) : ax >= az ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y));
                }
                for (int i = 1; i < p.v.Length - 1; i++) { t.Add(b); t.Add(b + i); t.Add(b + i + 1); }
            }
            mesh = new Mesh { name = "Peça" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris.Count;
            submeshTags = new int[tris.Count];
            int k = 0;
            foreach (var kv in tris)
            {
                submeshTags[k] = kv.Key;
                mesh.SetTriangles(kv.Value, k++);
            }
            mesh.RecalculateBounds();
        }

        static (long, long, long) Cell(V3d p) =>
            ((long)System.Math.Round(p.x * 1e4), (long)System.Math.Round(p.y * 1e4), (long)System.Math.Round(p.z * 1e4));

        /// <summary>Faces curvas que se encontram em cada vértice, com o ângulo que lá ocupam.</summary>
        Dictionary<(long, long, long), List<(Vector3 n, float angle)>> SmoothCorners()
        {
            var corners = new Dictionary<(long, long, long), List<(Vector3, float)>>();
            foreach (var p in polys)
            {
                if (!p.smooth) continue;
                for (int i = 0; i < p.v.Length; i++)
                {
                    V3d q = p.v[i], a = p.v[(i + p.v.Length - 1) % p.v.Length] - q, b = p.v[(i + 1) % p.v.Length] - q;
                    if (!corners.TryGetValue(Cell(q), out var l)) corners[Cell(q)] = l = new List<(Vector3, float)>();
                    l.Add((p.plane.n.ToVector3(), Vector3.Angle(a.Normalized.ToVector3(), b.Normalized.ToVector3())));
                }
            }
            return corners;
        }

        /// <summary>Média das faces vizinhas. Acima de 40° é uma aresta a sério e fica marcada.</summary>
        static Vector3 SmoothNormal(List<(Vector3 n, float angle)> around, Vector3 n)
        {
            Vector3 sum = n * 0.001f;
            foreach (var c in around) if (Vector3.Dot(c.n, n) > 0.766f) sum += c.n * c.angle;
            return sum.normalized;
        }

        /// <summary>Só para formas temporárias da Oficina; as da fábrica ficam em cache.</summary>
        public void ReleaseMesh()
        {
            if (mesh != null) Object.Destroy(mesh);
            mesh = null;
        }

        // ---------- Comparação ----------

        const int N = 24;

        float LongestSide => Mathf.Max(size.x, Mathf.Max(size.y, size.z));

        /// <summary>Amostra a peça numa grelha que vai de -alcance a +alcance, em meios milésimos.</summary>
        byte[] Occupancy(int key)
        {
            if (occupancy.TryGetValue(key, out var grid)) return grid;
            if (occupancy.Count > 16) occupancy.Clear();
            occupancy[key] = grid = new byte[N * N * N];
            var bsp = Solid.Bsp.Build(polys);
            if (bsp == null) return grid;
            float range = key / 2000f, h = 2 * range / N;
            Vector3 e = size * 0.5f;
            for (int x = 0, i = 0; x < N; x++)
                for (int y = 0; y < N; y++)
                    for (int z = 0; z < N; z++, i++)
                    {
                        var p = new Vector3((x + 0.5f) * h - range, (y + 0.5f) * h - range, (z + 0.5f) * h - range);
                        if (Mathf.Abs(p.x) <= e.x && Mathf.Abs(p.y) <= e.y && Mathf.Abs(p.z) <= e.z)
                            grid[i] = bsp.Locate(new V3d(p));
                    }
            return grid;
        }

        /// <summary>Semelhança de 0 a 1, na melhor das 24 orientações possíveis da peça.</summary>
        public float Similarity(PartShape other)
        {
            if (ReferenceEquals(this, other)) return 1;
            // A grelha ajusta-se à maior das duas, para as peças pequenas também serem bem comparadas.
            int key = Mathf.CeilToInt(Mathf.Max(LongestSide, other.LongestSide) * 0.51f * 2000);
            byte[] a = Occupancy(key), b = other.Occupancy(key);
            float best = 0;
            foreach (var r in Rotations)
            {
                int inter = 0, union = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    // Um ponto em cima da superfície tanto podia ser dentro como fora: não conta.
                    int both = a[i] | b[r[i]];
                    if (both == 0 || (both & Solid.Bsp.Surface) != 0) continue;
                    union++;
                    if (a[i] == b[r[i]]) inter++;
                }
                if (union > 0) best = Mathf.Max(best, inter / (float)union);
            }
            return best;
        }

        /// <summary>Fração da superfície com esta etiqueta.</summary>
        public float TagShare(int tag)
        {
            double all = 0, t = 0;
            foreach (var p in polys)
            {
                double a = p.Area();
                all += a;
                if (p.tag == tag) t += a;
            }
            return all > 0 ? (float)(t / all) : 0;
        }

        static int[][] rotations;
        static int[][] Rotations
        {
            get
            {
                if (rotations != null) return rotations;
                var list = new List<int[]>();
                int[][] perms = { new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 0, 2, 1 }, new[] { 2, 1, 0 }, new[] { 1, 0, 2 } };
                for (int pi = 0; pi < 6; pi++)
                    for (int s = 0; s < 8; s++)
                    {
                        // Só rotações próprias: uma peça espelhada não é a mesma peça.
                        int det = (pi < 3 ? 1 : -1) * ((s & 1) != 0 ? -1 : 1) * ((s & 2) != 0 ? -1 : 1) * ((s & 4) != 0 ? -1 : 1);
                        if (det < 0) continue;
                        var map = new int[N * N * N];
                        var c = new int[3];
                        for (c[0] = 0; c[0] < N; c[0]++)
                            for (c[1] = 0; c[1] < N; c[1]++)
                                for (c[2] = 0; c[2] < N; c[2]++)
                                {
                                    int x = c[perms[pi][0]], y = c[perms[pi][1]], z = c[perms[pi][2]];
                                    if ((s & 1) != 0) x = N - 1 - x;
                                    if ((s & 2) != 0) y = N - 1 - y;
                                    if ((s & 4) != 0) z = N - 1 - z;
                                    map[(c[0] * N + c[1]) * N + c[2]] = (x * N + y) * N + z;
                                }
                        list.Add(map);
                    }
                return rotations = list.ToArray();
            }
        }
    }
}
