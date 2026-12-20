using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Mão com luva de trabalho (ver Conceitos/andar-1-bracos.png): malha cinzenta e borracha preta na palma e nas pontas.
    /// A forma é um volume só, com a palma, o polegar e os dedos fundidos uns nos outros, por isso não há peças encostadas;
    /// depois tira-se-lhe a superfície. Tem ossos, e os dedos abrem e fecham. O pulso fica em zero, os dedos vão para +Z e o
    /// polegar para +Y. Faz-se uma vez: a outra mão é o espelho.
    /// </summary>
    public sealed class WalkHand
    {
        const float Step = 0.0021f;
        const int Palm = 5, Bones = 16, B = 4;
        static readonly Vector3 Low = new Vector3(-0.1f, -0.066f, -0.062f), High = new Vector3(0.032f, 0.092f, 0.214f);

        /// <summary>Troço de um dedo ou da palma. Aqui x são as costas da mão. bone = osso que o leva, group = dedo.</summary>
        struct Part
        {
            public Vector3 a, b;
            public float ra, rb, from, length;
            public int bone, group, step;
        }

        static Part[] parts, everything;
        /// <summary>Por cada bloco do espaço, só os troços que lá contam: é o que faz isto depressa.</summary>
        static Part[][] close;
        static int bx, by, bz;
        static readonly Vector3[] joints = new Vector3[Bones], ways = new Vector3[Bones];
        static Mesh right, left;

        public readonly Transform t;
        public int Triangles { get; }
        /// <summary>Tempo que as mãos levaram a fazer, em milésimos.</summary>
        public static long Took { get; private set; }
        readonly Transform[] bones = new Transform[Bones];
        readonly Vector3[] axes = new Vector3[Bones];

        /// <param name="s">1 = direita, -1 = esquerda.</param>
        public WalkHand(Transform parent, int s)
        {
            if (!right)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                (right, left) = Build();
                Took = clock.ElapsedMilliseconds;
            }
            t = new GameObject("Luva").transform;
            t.SetParent(parent, false);
            Vector3 Own(Vector3 v) => new Vector3(v.x * s, v.y, v.z);
            for (int i = 0; i < Bones; i++)
            {
                var b = bones[i] = new GameObject("Osso " + i).transform;
                int up = i == 0 ? -1 : (i - 1) % 3 == 0 ? 0 : i - 1;
                b.SetParent(up < 0 ? t : bones[up], false);
                b.localPosition = Own(joints[i] - (up < 0 ? default : joints[up]));
                // O polegar fecha para cima do indicador, os outros para a palma.
                axes[i] = Vector3.Cross(Own(ways[i]), Own(i > 12 ? new Vector3(-0.45f, -0.8f, 0) : Vector3.left)).normalized;
            }
            var mesh = s > 0 ? right : left;
            var go = new GameObject("Mão");
            go.transform.SetParent(t, false);
            go.layer = parent.gameObject.layer;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = bones;
            r.rootBone = bones[0];
            r.sharedMaterials = new[] { Mats.Sample("RealKnit"), Mats.Sample("RealLatex") };
            r.localBounds = new Bounds(new Vector3(0, 0.01f, 0.07f), Vector3.one * 0.32f);
            r.quality = SkinQuality.Bone4;
            Triangles = (int)(mesh.GetIndexCount(0) + mesh.GetIndexCount(1)) / 3;
        }

        /// <summary>0 = aberta e descontraída, 1 = quase fechada.</summary>
        public void Close(float k)
        {
            for (int i = 1; i < Bones; i++)
            {
                int f = (i - 1) / 3, j = (i - 1) % 3;
                float most = f == 4 ? (j == 0 ? 8 : j == 1 ? 22 : 34) : j == 0 ? 46 : j == 1 ? 66 : 40;
                // O mindinho fecha primeiro.
                float own = f == 4 ? k : Mathf.Clamp01(k * (0.86f + f * 0.1f) + k * (1 - k) * f * 0.12f);
                bones[i].localRotation = Quaternion.AngleAxis(most * own, axes[i]);
            }
        }

        // ---------- A forma ----------

        static void Shape()
        {
            var made = new List<Part>();
            void Add(int bone, int group, int step, Vector3 a, Vector3 b, float ra, float rb, float from = 0) =>
                made.Add(new Part { bone = bone, group = group, step = step, a = a, b = b, ra = ra, rb = rb, from = from, length = (b - a).magnitude });
            // Nó, comprimentos, grossuras e abertura de cada dedo, do indicador ao mindinho.
            var knuckle = new[] { new Vector3(0.003f, 0.0315f, 0.094f), new Vector3(0.0055f, 0.0095f, 0.099f), new Vector3(0.0035f, -0.012f, 0.0945f), new Vector3(-0.001f, -0.0315f, 0.084f) };
            var length = new[,] { { 0.045f, 0.027f, 0.021f }, { 0.05f, 0.031f, 0.022f }, { 0.046f, 0.029f, 0.022f }, { 0.036f, 0.021f, 0.019f } };
            var wide = new[,] { { 0.0116f, 0.0104f, 0.0096f, 0.0084f }, { 0.0118f, 0.0106f, 0.0098f, 0.0086f }, { 0.0113f, 0.0101f, 0.0094f, 0.0082f }, { 0.0102f, 0.009f, 0.0083f, 0.0073f } };
            var open = new[] { 5f, 0.5f, -4f, -10f };
            var bend = new[] { 10f, 22f, 29f };
            joints[0] = default;
            ways[0] = Vector3.forward;
            for (int f = 0; f < 4; f++)
            {
                Vector3 p = knuckle[f], root = new Vector3(0, p.y * 0.5f, 0.012f);
                Add(0, Palm, 0, root, p - new Vector3(0.0015f, 0, 0.002f), 0.0148f, f == 3 ? 0.012f : 0.0132f);
                float along = 0;
                for (int j = 0; j < 3; j++)
                {
                    float a = (bend[j] + f * 1.5f) * Mathf.Deg2Rad, o = open[f] * Mathf.Deg2Rad;
                    Vector3 way = new Vector3(-Mathf.Sin(a), Mathf.Sin(o) * Mathf.Cos(a), Mathf.Cos(o) * Mathf.Cos(a)), q = p + way * length[f, j];
                    int bone = 1 + f * 3 + j;
                    (joints[bone], ways[bone]) = (p, way);
                    Add(bone, f, j, p, q, wide[f, j], wide[f, j + 1], along);
                    along += length[f, j];
                    p = q;
                }
            }
            // Polegar, a almofada dele e a do outro lado da palma.
            var thumb = new[] { new Vector3(-0.0075f, 0.0165f, 0.022f), new Vector3(-0.0165f, 0.0455f, 0.053f), new Vector3(-0.021f, 0.0635f, 0.078f), new Vector3(-0.0235f, 0.0715f, 0.1025f) };
            var fat = new[] { 0.0165f, 0.0142f, 0.0115f, 0.0094f };
            float far = 0;
            for (int j = 0; j < 3; j++)
            {
                (joints[13 + j], ways[13 + j]) = (thumb[j], (thumb[j + 1] - thumb[j]).normalized);
                Add(13 + j, 4, j, thumb[j], thumb[j + 1], fat[j], fat[j + 1], far);
                far += (thumb[j + 1] - thumb[j]).magnitude;
            }
            Add(0, Palm, 0, new Vector3(-0.006f, -0.0225f, 0.02f), new Vector3(-0.0055f, -0.0265f, 0.066f), 0.0135f, 0.0125f);
            // Pulso.
            foreach (float y in new[] { -0.0115f, 0.0115f }) Add(0, Palm, 1, new Vector3(0, y, -0.065f), new Vector3(0, y, 0.016f), 0.0205f, 0.0185f);
            everything = parts = made.ToArray();
        }

        static float Round(in Part q, Vector3 p, out float h)
        {
            // Por extenso: passa aqui centenas de milhares de vezes.
            float wx = q.b.x - q.a.x, wy = q.b.y - q.a.y, wz = q.b.z - q.a.z, x = p.x - q.a.x, y = p.y - q.a.y, z = p.z - q.a.z;
            h = (x * wx + y * wy + z * wz) / (q.length * q.length);
            h = h < 0 ? 0 : h > 1 ? 1 : h;
            x -= wx * h;
            y -= wy * h;
            z -= wz * h;
            return Mathf.Sqrt(x * x + y * y + z * z) - q.ra - (q.rb - q.ra) * h;
        }

        /// <summary>Mínimo que funde as duas formas numa curva, em vez de um vinco.</summary>
        static float Melt(float a, float b, float k)
        {
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        static Part[] Nearby(Vector3 p)
        {
            if (close == null) return everything;
            int x = (int)((p.x - Low.x) / (Step * B)), y = (int)((p.y - Low.y) / (Step * B)), z = (int)((p.z - Low.z) / (Step * B));
            return x < 0 || y < 0 || z < 0 || x >= bx || y >= by || z >= bz ? everything : close[(z * by + y) * bx + x] ?? everything;
        }

        /// <summary>Distância à superfície lisa, e o troço mais perto.</summary>
        static float Smooth(Vector3 p, out Part near, out float at)
        {
            System.Span<float> chain = stackalloc float[6];
            for (int i = 0; i < 6; i++) chain[i] = 1;
            var some = Nearby(p);
            float least = 9;
            int best = 0;
            at = 0;
            for (int i = 0; i < some.Length; i++)
            {
                ref Part q = ref some[i];
                float d = Round(q, p, out float h);
                chain[q.group] = Melt(chain[q.group], d, q.group == Palm ? 0.013f : 0.0035f);
                if (d < least) (least, best, at) = (d, i, h);
            }
            near = some[best];
            float all = Melt(chain[Palm], chain[4], 0.016f);
            for (int f = 0; f < 4; f++) all = Melt(all, chain[f], 0.0075f);
            return all;
        }

        /// <summary>Maior que zero onde há borracha: palma, lado de dentro dos dedos e as pontas inteiras.</summary>
        static float Coat(Vector3 p, in Part q, float at)
        {
            Vector3 v = p - Vector3.Lerp(q.a, q.b, at);
            float inside = -v.x / Mathf.Max(v.magnitude, 1e-5f), edge = (Mathf.PerlinNoise(p.y * 130 + 40, (p.z + p.x) * 130 + 40) - 0.5f) * 0.42f;
            if (q.group == Palm) return Mathf.Min(inside * 1.1f - 0.12f, (p.z - 0.03f) * 45) + edge;
            float far = (q.from + at * q.length) / (q.group == 4 ? 0.095f : 0.095f);
            if (q.group == 4 && q.step == 0) return Mathf.Min(inside * 1.1f - 0.1f, (p.z - 0.03f) * 45) + edge;
            return inside - 0.15f + Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.42f, 0.74f, far)) * 1.75f + edge;
        }

        /// <summary>A superfície verdadeira, com a grossura da borracha, as pregas das articulações e as rugas da malha.</summary>
        static float Field(Vector3 p, out Part q, out float at)
        {
            float d = Smooth(p, out q, out at);
            if (Mathf.Abs(d) > 0.005f) return d;
            d -= 0.0007f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.06f, 0.06f, Coat(p, q, at)));
            if (q.group != Palm)
            {
                // Pregas finas dos dois lados de cada articulação.
                float a = at * q.length, b = q.length - a;
                if (q.step > 0) d += 0.00042f * Mathf.Cos(a * 1750) * Mathf.Exp(-a * a / 0.00003f);
                if (q.step < 2) d += 0.00042f * Mathf.Cos(b * 1750) * Mathf.Exp(-b * b / 0.00003f);
            }
            // Rugas à largura, mais fortes junto ao pulso, e altos e baixos do tecido.
            float loose = 0.0011f * Mathf.Clamp01(1 - (p.z - 0.01f) / 0.06f) + 0.00035f;
            d += loose * (Mathf.PerlinNoise(p.y * 32 + p.x * 20 + 30, p.z * 190 + 30) - 0.5f) * 2;
            d += 0.0005f * (Mathf.PerlinNoise(p.y * 95 + 60, p.z * 95 + p.x * 80 + 60) - 0.5f) * 2;
            // Punho canelado.
            if (p.z < 0.012f) d += 0.00055f * Mathf.Clamp01((0.012f - p.z) / 0.006f) * Mathf.Cos(Mathf.Atan2(p.x * 1.4f, p.y) * 34);
            return d;
        }

        static float Field(Vector3 p) => Field(p, out _, out _);

        static Vector3 Slope(Vector3 p)
        {
            const float e = 0.0005f;
            return new Vector3(Field(p + Vector3.right * e) - Field(p - Vector3.right * e), Field(p + Vector3.up * e) - Field(p - Vector3.up * e), Field(p + Vector3.forward * e) - Field(p - Vector3.forward * e)) / (2 * e);
        }

        // ---------- Tirar a superfície ----------

        static (Mesh right, Mesh left) Build()
        {
            Shape();
            (bx, by, bz) = (Mathf.CeilToInt((High.x - Low.x) / Step / B), Mathf.CeilToInt((High.y - Low.y) / Step / B), Mathf.CeilToInt((High.z - Low.z) / Step / B));
            int nx = bx * B + 1, ny = by * B + 1, nz = bz * B + 1;
            var f = new float[nx * ny * nz];
            for (int i = 0; i < f.Length; i++) f[i] = 1;
            int At(int x, int y, int z) => (z * ny + y) * nx + x;
            Vector3 Spot(float x, float y, float z) => Low + new Vector3(x, y, z) * Step;
            // Só se fazem as contas ao pé da superfície, e em cada bloco só com os troços que lá chegam.
            float half = B * Step * 0.87f, reach = half + 0.003f;
            var lists = new Part[bx * by * bz][];
            Parallel.For(0, lists.Length, o =>
            {
                int x = o % bx * B, y = o / bx % by * B, z = o / (bx * by) * B;
                Vector3 c = Spot(x + B / 2f, y + B / 2f, z + B / 2f);
                float mid = Smooth(c, out _, out _);
                if (Mathf.Abs(mid) > reach + 0.004f) { if (mid < 0) lists[o] = System.Array.Empty<Part>(); return; }
                float least = 9;
                foreach (var q in everything) least = Mathf.Min(least, Round(q, c, out _));
                lists[o] = System.Array.FindAll(everything, q => Round(q, c, out _) < least + half * 2 + 0.017f);
            });
            // Os blocos todos por dentro.
            for (int o = 0; o < lists.Length; o++)
            {
                if (lists[o] == null || lists[o].Length > 0) continue;
                lists[o] = null;
                int x = o % bx * B, y = o / bx % by * B, z = o / (bx * by) * B;
                for (int k = z; k <= z + B; k++) for (int j = y; j <= y + B; j++) for (int n = x; n <= x + B; n++) f[At(n, j, k)] = -1;
            }
            close = lists;
            Parallel.For(0, nz, k =>
            {
                for (int j = 0; j < ny; j++)
                    for (int n = 0; n < nx; n++)
                    {
                        // Um ponto na borda é de vários blocos: basta um deles ter contas.
                        bool any = false;
                        for (int c = 0; c < 8 && !any; c++)
                        {
                            int x = (n - (c & 1)) / B, y = (j - (c >> 1 & 1)) / B, z = (k - (c >> 2)) / B;
                            if (n - (c & 1) >= 0 && j - (c >> 1 & 1) >= 0 && k - (c >> 2) >= 0 && x < bx && y < by && z < bz) any = lists[(z * by + y) * bx + x] != null;
                        }
                        if (any) f[At(n, j, k)] = Field(Spot(n, j, k));
                    }
            });

            // Um ponto por cada cubo atravessado, levado depois à superfície.
            var id = new int[f.Length];
            var v = new List<Vector3>();
            for (int z = 0; z < nz - 1; z++)
                for (int y = 0; y < ny - 1; y++)
                    for (int x = 0; x < nx - 1; x++)
                    {
                        int o = At(x, y, z), inside = 0, cuts = 0;
                        id[o] = -1;
                        for (int c = 0; c < 8; c++) if (f[At(x + (c & 1), y + (c >> 1 & 1), z + (c >> 2))] < 0) inside++;
                        if (inside == 0 || inside == 8) continue;
                        Vector3 sum = default;
                        for (int c = 0; c < 8; c++)
                            for (int b = 1; b < 8; b <<= 1)
                            {
                                if ((c & b) != 0) continue;
                                int e = c | b;
                                float g = f[At(x + (c & 1), y + (c >> 1 & 1), z + (c >> 2))], h = f[At(x + (e & 1), y + (e >> 1 & 1), z + (e >> 2))];
                                if (g < 0 == h < 0) continue;
                                sum += Vector3.Lerp(new Vector3(c & 1, c >> 1 & 1, c >> 2), new Vector3(e & 1, e >> 1 & 1, e >> 2), g / (g - h));
                                cuts++;
                            }
                        sum /= cuts;
                        id[o] = v.Count;
                        v.Add(Spot(x + sum.x, y + sum.y, z + sum.z));
                    }

            var points = new Skin.Point[v.Count];
            Parallel.For(0, points.Length, o =>
            {
                Vector3 p = v[o], up = Slope(p);
                if (up.sqrMagnitude > 0.05f) p -= Vector3.ClampMagnitude(up * (Field(p) / up.sqrMagnitude), Step * 0.6f);
                points[o] = Skin.Know(p);
            });
            var skin = new Skin(points);
            for (int z = 1; z < nz - 1; z++)
                for (int y = 1; y < ny - 1; y++)
                    for (int x = 1; x < nx - 1; x++)
                    {
                        bool a = f[At(x, y, z)] < 0;
                        if (a != f[At(x + 1, y, z)] < 0) Quad(a, id[At(x, y - 1, z - 1)], id[At(x, y, z - 1)], id[At(x, y, z)], id[At(x, y - 1, z)]);
                        if (a != f[At(x, y + 1, z)] < 0) Quad(a, id[At(x - 1, y, z - 1)], id[At(x - 1, y, z)], id[At(x, y, z)], id[At(x, y, z - 1)]);
                        if (a != f[At(x, y, z + 1)] < 0) Quad(a, id[At(x - 1, y - 1, z)], id[At(x, y - 1, z)], id[At(x, y, z)], id[At(x - 1, y, z)]);
                    }
            void Quad(bool way, int a, int b, int c, int d)
            {
                if (a < 0 || b < 0 || c < 0 || d < 0) return;
                if (!way) (b, d) = (d, b);
                skin.Add(a, b, c);
                skin.Add(a, c, d);
            }
            close = null;
            return (skin.Make(1), skin.Make(-1));
        }

        /// <summary>Junta os pontos e sabe, para cada sítio, o tecido, o osso e o lugar na textura.</summary>
        sealed class Skin
        {
            public struct Point { public Vector3 p, n; public float coat; public int group; public float turn, along, wide; public BoneWeight w; }

            readonly Dictionary<(int, int), int> cut = new Dictionary<(int, int), int>();
            readonly List<Point> all;
            readonly Dictionary<(int, int, int), int> placed = new Dictionary<(int, int, int), int>();
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<BoneWeight> w = new List<BoneWeight>();
            readonly List<int>[] tr = { new List<int>(), new List<int>() };

            public Skin(Point[] points) => all = new List<Point>(points);

            public static Point Know(Vector3 p)
            {
                Field(p, out var q, out float at);
                var o = new Point { p = p, n = Slope(p).normalized, coat = Coat(p, q, at), group = q.group, w = Weigh(p, q.group) };
                (o.turn, o.along, o.wide) = Around(p, q.group);
                return o;
            }

            /// <summary>Volta em torno do dedo ou da mão, e distância ao longo dele.</summary>
            static (float, float, float) Around(Vector3 p, int group)
            {
                if (group == Palm) return (Mathf.Atan2(p.x * 1.9f, p.y), p.z, 0.036f);
                int best = 0;
                float least = 9, at = 0;
                for (int i = 0; i < parts.Length; i++)
                    if (parts[i].group == group) { float d = Round(parts[i], p, out float h); if (d < least) (least, best, at) = (d, i, h); }
                var q = parts[best];
                Vector3 way = (q.b - q.a) / q.length, back = (Vector3.right - way * way.x).normalized, side = Vector3.Cross(way, back), o = p - q.a;
                return (Mathf.Atan2(Vector3.Dot(o, back), Vector3.Dot(o, side)), q.from + Vector3.Dot(o, way) + 0.1f, 0.0112f);
            }

            static BoneWeight Weigh(Vector3 p, int group)
            {
                var (one, two) = ((b: 0, d: 9f), (b: 0, d: 9f));
                for (int i = 0; i < parts.Length; i++)
                {
                    var q = parts[i];
                    if (q.group != group && q.bone != 0 && !(group == Palm && q.step == 0)) continue;
                    float d = Round(q, p, out _);
                    if (q.bone == one.b && one.d < 9) { one.d = Mathf.Min(one.d, d); continue; }
                    if (d < one.d) { two = one; one = (q.bone, d); }
                    else if (d < two.d) two = (q.bone, d);
                }
                float k = two.d > 8 ? 0 : 0.5f * Mathf.Clamp01(1 - (two.d - one.d) / 0.005f);
                return new BoneWeight { boneIndex0 = one.b, weight0 = 1 - k, boneIndex1 = two.b, weight1 = k };
            }

            public void Add(int i, int j, int k)
            {
                float x = all[i].coat, y = all[j].coat, z = all[k].coat;
                if (x > 0 == y > 0 && y > 0 == z > 0) { Put(x > 0 ? 1 : 0, i, j, k); return; }
                // A borda da borracha passa a meio: corta-se o triângulo por ela.
                while (!(x > 0 != y > 0 && x > 0 != z > 0)) { (i, j, k) = (j, k, i); (x, y, z) = (y, z, x); }
                int p = Between(i, j), q = Between(i, k);
                int own = x > 0 ? 1 : 0;
                Put(own, i, p, q);
                Put(1 - own, p, j, k);
                Put(1 - own, p, k, q);
            }

            int Between(int a, int b)
            {
                // Sempre pela mesma ordem, para os vizinhos darem com o mesmo ponto.
                if (a > b) (a, b) = (b, a);
                if (cut.TryGetValue((a, b), out int x)) return x;
                cut[(a, b)] = x = all.Count;
                all.Add(Know(Vector3.Lerp(all[a].p, all[b].p, Mathf.Clamp(all[a].coat / (all[a].coat - all[b].coat), 0.04f, 0.96f))));
                return x;
            }

            void Put(int mat, int a, int b, int c)
            {
                int group = all[a].group == all[b].group || all[a].group == all[c].group ? all[a].group : all[b].group;
                float first = all[a].group == group ? all[a].turn : Around(all[a].p, group).Item1;
                foreach (int i in new[] { a, b, c })
                {
                    var o = all[i];
                    var (turn, along, wide) = o.group == group ? (o.turn, o.along, o.wide) : Around(o.p, group);
                    int lap = Mathf.RoundToInt((first - turn) / (Mathf.PI * 2));
                    var key = (i, group, lap);
                    if (!placed.TryGetValue(key, out int x))
                    {
                        placed[key] = x = v.Count;
                        v.Add(o.p);
                        n.Add(o.n);
                        w.Add(o.w);
                        uv.Add(new Vector2((turn + lap * Mathf.PI * 2) * wide, along));
                    }
                    tr[mat].Add(x);
                }
            }

            public Mesh Make(int s)
            {
                var mesh = new Mesh { name = s > 0 ? "Mão direita" : "Mão esquerda", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                Vector3 Own(Vector3 p) => new Vector3(p.x * s, p.y, p.z);
                mesh.SetVertices(v.ConvertAll(Own));
                mesh.SetNormals(n.ConvertAll(Own));
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, uv);
                mesh.SetColors(new List<Color>(new Color[v.Count]));
                mesh.boneWeights = w.ToArray();
                var bind = new Matrix4x4[Bones];
                for (int i = 0; i < Bones; i++) bind[i] = Matrix4x4.Translate(-Own(joints[i]));
                mesh.bindposes = bind;
                mesh.subMeshCount = 2;
                for (int m = 0; m < 2; m++)
                {
                    var list = tr[m];
                    if (s < 0)
                    {
                        list = new List<int>(list);
                        for (int i = 0; i < list.Count; i += 3) (list[i + 1], list[i + 2]) = (list[i + 2], list[i + 1]);
                    }
                    mesh.SetTriangles(list, m);
                }
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
