using System;
using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O braço da máquina em manutenção, só na zona de testes. É o mesmo braço de RealSaw, parado, e só três peças saem: a
    /// tampa redonda do ombro, o motor do ombro e a tampa redonda do punho. Cada uma tem quatro porcas, que uma máquina de
    /// apertar tira e põe. Ao lado há uma bancada para as peças. z para a frente do braço, x para a direita dele.
    /// O que mexe está em RealServiceWork.cs.
    /// </summary>
    public sealed partial class RealService
    {
        public const int Shoulder = 0, Motor = 1, Wrist = 2, Zones = 3, Studs = 4;
        public static readonly string[] Names = { "Tampa do ombro", "Motor", "Tampa do punho" };

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Yellow = "RealYellow", Dark = "RealFrame", Black = "RealHose", Bolt = "RealBolt", Steel = "RealSteel", Rubber = "RealRubber", Alu = "RealAlu";

        /// <summary>Faces onde assentam as três peças, medidas do meio da junta.</summary>
        const float Cheek = 0.12f, ForkFace = 0.079f;
        /// <summary>Onde o punho fica: para a frente e para cima do ombro.</summary>
        static readonly Vector2 Reach = new Vector2(0.8f, 0.07f);

        /// <summary>Porcas de cada peça: distância ao meio, entre faces, altura, grossura do que apertam e raio do perno.</summary>
        static readonly (float r, float across, float high, float seat, float stud)[] Sizes =
        {
            (0.062f, 0.024f, 0.0145f, 0.014f, 0.0072f), (0.0735f, 0.02f, 0.012f, 0.012f, 0.006f), (0.0345f, 0.012f, 0.0075f, 0.006f, 0.0033f)
        };
        const float Washer = 0.0025f;

        public readonly Transform t;
        public int Triangles { get; private set; }
        /// <summary>Aquilo em que se bate, a pé ou de empilhadora.</summary>
        public readonly List<Transform> solid = new List<Transform>();
        readonly Transform upper, hand;
        /// <summary>No jogo são a torre e o garfo do braço da máquina que está em manutenção.</summary>
        Transform turret, fore;

        public RealService(Transform parent)
        {
            t = new GameObject("Braço em manutenção").transform;
            t.SetParent(parent, false);
            var robot = new GameObject("Robô").transform;
            robot.SetParent(t, false);
            var foot = new Link("Pedestal", robot) { at = -RealSaw.Foot };
            RealSaw.Pedestal(foot);
            var a = new Link("Torre", robot);
            var b = new Link("Braço", a.t);
            var c = new Link("Antebraço", a.t);
            var d = new Link("Punho", a.t);
            var e = new Link("Disco", d.t);
            e.t.localPosition = new Vector3(-RealSaw.CutAt, -RealSaw.Drop, 0);
            Turret(a);
            RealSaw.Upper(b);
            RealSaw.Forearm(c);
            Fork(c);
            RealSaw.Knuckle(d);
            RealSaw.Motor(d);
            RealSaw.Saw(e);
            foreach (var l in new[] { foot, a, b, c, d, e }) Triangles += l.Show();
            (turret, upper, fore, hand) = (a.t, b.t, c.t, d.t);
            Pose();
            solid.Add(robot);

            var bench = new Link("Bancada", t);
            Bench(bench);
            Triangles += bench.Show();
            solid.Add(bench.t);
            Parts();
        }

        // ---------- Formas ----------

        /// <summary>Chapa como a do Mold, mas com um furo redondo ao meio. As paredes do furo fazem-se à parte.</summary>
        static Mold Ringed(Mold m, Vector2[] o, float hole, float z0, float z1, float bevel, float worn)
        {
            var p = new List<Vector2>();
            for (int i = 0; i < o.Length; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % o.Length];
                if ((b - a).sqrMagnitude < 1e-12f) continue;
                int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / Mathf.Max(0.0025f, hole * 0.16f)));
                for (int k = 0; k < n; k++) p.Add(Vector2.Lerp(a, b, k / (float)n));
            }
            int c = p.Count;
            float area = 0;
            for (int i = 0; i < c; i++) area += p[i].x * p[(i + 1) % c].y - p[(i + 1) % c].x * p[i].y;
            var flat = new Vector2[c];
            for (int i = 0; i < c; i++)
            {
                Vector2 e = (p[(i + 1) % c] - p[i]) * 1000;
                flat[i] = (area > 0 ? new Vector2(e.y, -e.x) : new Vector2(-e.y, e.x)).normalized;
            }
            Vector2 Join(int i, int j) => Vector2.Dot(flat[i], flat[(j + c) % c]) > 0.72f ? (flat[i] + flat[(j + c) % c]).normalized : flat[i];
            var small = new Vector2[c];
            for (int i = 0; i < c; i++)
            {
                Vector2 b = flat[i], s = (flat[(i + c - 1) % c] + b).normalized;
                small[i] = p[i] - s * (bevel / Mathf.Max(0.5f, Vector2.Dot(s, b)));
            }
            Vector3 At(Vector2 q, float z) => new Vector3(q.x, q.y, z);
            float around = 0;
            for (int i = 0; i < c; i++)
            {
                int j = (i + 1) % c;
                float wide = (p[j] - p[i]).magnitude;
                Vector3 a = Join(i, i - 1), b = Join(i, i + 1);
                int x = m.Put(At(p[i], z0), a, new Vector2(around, z0));
                m.Put(At(p[j], z0), b, new Vector2(around + wide, z0));
                m.Put(At(p[j], z1 - bevel), b, new Vector2(around + wide, z1));
                m.Put(At(p[i], z1 - bevel), a, new Vector2(around, z1));
                m.Quad(x, x + 1, x + 2, x + 3);
                x = m.Put(At(p[i], z1 - bevel), (a + Z).normalized, new Vector2(around, z1), worn);
                m.Put(At(p[j], z1 - bevel), (b + Z).normalized, new Vector2(around + wide, z1), worn);
                m.Put(At(small[j], z1), (b + Z).normalized, new Vector2(around + wide, z1 + bevel), worn);
                m.Put(At(small[i], z1), (a + Z).normalized, new Vector2(around, z1 + bevel), worn);
                m.Quad(x, x + 1, x + 2, x + 3);
                foreach (int s in Sides)
                {
                    float z = s > 0 ? z1 : z0;
                    Vector2 u = s > 0 ? small[i] : p[i], w = s > 0 ? small[j] : p[j], h = p[i].normalized * hole, g = p[j].normalized * hole;
                    x = m.Put(At(u, z), Z * s, u);
                    m.Put(At(w, z), Z * s, w);
                    m.Put(At(g, z), Z * s, g);
                    m.Put(At(h, z), Z * s, h);
                    m.Quad(x, x + 1, x + 2, x + 3);
                }
                around += wide;
            }
            return m;
        }

        /// <summary>Fatia de anel à volta de um ângulo, em graus.</summary>
        static Vector2[] Slice(float r0, float r1, float mid, float half)
        {
            var o = new List<Vector2>();
            Vector2 P(float r, float a) => new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * r;
            for (int i = 0; i <= 6; i++) o.Add(P(r1, mid - half + half * i / 3));
            for (int i = 6; i >= 0; i--) o.Add(P(r0, mid - half + half * i / 3));
            return o.ToArray();
        }

        static Mold Ball(Mold m, float r)
        {
            var l = new (float, float)[11];
            for (int i = 0; i < l.Length; i++)
            {
                float a = Mathf.PI * i / (l.Length - 1);
                l[i] = (-Mathf.Cos(a) * r, i == 0 || i == l.Length - 1 ? 0 : Mathf.Sin(a) * r);
            }
            return m.Turn(14, l);
        }

        /// <summary>Sítio do perno i de uma peça, no plano dela.</summary>
        static Vector2 Spot(int zone, int i)
        {
            float a = Mathf.PI / 4 + i * Mathf.PI / 2;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Sizes[zone].r;
        }

        /// <summary>Quanto o perno sai da face onde a peça assenta.</summary>
        static float Out(int zone) { var s = Sizes[zone]; return s.seat + Washer + s.high + s.stud * 0.7f; }

        // ---------- Braço ----------

        /// <summary>A torre de RealSaw, com o ombro aberto dos dois lados.</summary>
        static void Turret(Link k, bool ring = true)
        {
            Vector2[] S(float x, float z, float r) => RealSaw.S(x, z, r);
            k.On(Yellow, default, X, Z, Y).Turn(56, (0.6f, 0), (0.6f, 0.17f), (0.604f, 0.175f), (0.63f, 0.175f), (0.637f, 0.168f), (0.637f, 0))
                .Cast((0.636f, 0, S(0.32f, 0.32f, 0.158f)), (0.655f, 0.01f, S(0.296f, 0.296f, 0.13f)), (0.69f, 0.035f, S(0.262f, 0.24f, 0.07f)), (0.72f, 0.055f, S(0.244f, 0.212f, 0.035f)), (0.738f, 0.06f, S(0.238f, 0.204f, 0.025f)));
            k.On(Bolt, default, X, Z, Y).Bolts(16, 0.1655f, 0.634f, 0.01f);
            var cheek = Mold.Round(8, (-0.095f, -0.11f, 0.004f), (0.095f, -0.11f, 0.004f), (0.094f, 0.094f, 0.0925f), (-0.094f, 0.094f, 0.0925f));
            Vector3 o = RealSaw.Shoulder;
            foreach (int s in Sides)
            {
                Ringed(k.On(Yellow, o, Z, Y, X * s), cheek, s < 0 ? 0.0535f : 0.0465f, 0.067f, Cheek, 0.006f, 1);
                k.On(Steel, o, Z, Y, X * s).Turn(40, (0.0655f, 0.081f), (0.068f, 0.081f));
            }
            Bearing(k, o);
            if (ring) Race(k, o, Z, -X, false);
            Coupling(k, o);

            Vector3 box = new Vector3(0, 0.665f, -0.145f);
            k.On(Dark, box, X, Z, Y).Plate(Mold.Rect(0.2f, 0.085f, 0.01f), -0.025f, 0.05f, 0.003f, 1);
            foreach (int x in Sides) k.On(Bolt, box + new Vector3(x * 0.085f, 0.0125f, -0.0425f), X, Y, -Z).Bolt(0.011f, x);
            k.On("RealLabel", box + new Vector3(0, 0.0125f, -0.0432f), -X, Y, -Z).Label(default, 0.1f, 0.05f, 0, new Rect(0.5f, 0, 0.5f, 0.5f));
            foreach (var (x, r) in new[] { (-0.055f, 0.027f), (0.005f, 0.013f), (0.045f, 0.011f) })
                k.On(r > 0.02f ? Dark : Steel, box + new Vector3(x, 0.05f, 0), X, Z, Y).Plate(Mold.Hex(r * 2, 0.3f), 0, 0.012f, 0.0015f, 1).Turn(20, (0.012f, r * 0.9f), (0.03f, r * 0.9f), (0.032f, r * 0.8f), (0.032f, 0));
        }

        /// <summary>Lado da tampa redonda: o rolamento do ombro, com a ponta do veio.</summary>
        static void Bearing(Link k, Vector3 o)
        {
            Mold On(string mat) => k.On(mat, o, Z, Y, -X);
            On(Alu).Turn(60, (Cheek + 0.0002f, 0.0538f), (Cheek - 0.0015f, 0.052f), (0.07f, 0.052f), (0.07f, 0));
            // Ponta do veio, com a mola que segura o rolamento e os três furos roscados.
            On(Steel).Turn(48, (0.1f, 0.0256f), (0.1145f, 0.0256f), (0.1165f, 0.0236f), (0.1165f, 0.0065f), (0.1145f, 0.0052f), (0.1145f, 0));
            On(Black).Turn(48, (0.1102f, 0.0286f), (0.1118f, 0.0286f), (0.1118f, 0.0256f));
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3 + 0.5f;
                Vector3 at = o - X * 0.1166f + (Z * Mathf.Cos(a) + Y * Mathf.Sin(a)) * 0.0148f;
                k.On(Black, at, Z, Y, -X).Turn(16, (0, 0.0036f), (0, 0));
                k.On(Alu, at, Z, Y, -X).Turn(16, (0, 0.0046f), (0.0003f, 0.0041f), (0.0001f, 0.0036f));
            }
            Pegs(k, o, -X, Cheek, Shoulder);
        }

        /// <summary>O rolamento do ombro: dois anéis, a gaiola e as esferas. O gasto perdeu esferas e um bocado da gaiola.</summary>
        static void Race(Link k, Vector3 o, Vector3 u, Vector3 axis, bool worn)
        {
            Mold On(string mat) => k.On(mat, o, u, Y, axis);
            On(Steel).Turn(60, (0.09f, 0.0517f), (0.109f, 0.0517f), (0.11f, 0.0507f), (0.11f, 0.0457f), (0.109f, 0.0447f), (0.103f, 0.0437f), (0.097f, 0.0437f), (0.091f, 0.0447f))
                .Turn(60, (0.091f, 0.0335f), (0.097f, 0.0343f), (0.103f, 0.0343f), (0.109f, 0.0333f), (0.11f, 0.0323f), (0.11f, 0.0268f), (0.109f, 0.0258f));
            On(Black).Turn(48, (0.0925f, 0.0447f), (0.0925f, 0.033f));
            if (worn) On("RealBrass").Plate(Slice(0.0365f, 0.0418f, 60, 118), 0.0995f, 0.1035f);
            else On("RealBrass").Turn(60, (0.0995f, 0.0418f), (0.1035f, 0.0418f), (0.1035f, 0.0365f), (0.0995f, 0.0365f));
            for (int i = 0; i < 11; i++)
            {
                if (worn && i is 7 or 8 or 9) continue;
                float a = i * Mathf.PI * 2 / 11 + 0.2f + (worn && i > 9 ? -0.28f : 0);
                Ball(k.On(Bolt, o + axis * 0.1f + (u * Mathf.Cos(a) + Y * Mathf.Sin(a)) * 0.0391f, u, Y, axis), 0.0057f);
            }
        }

        /// <summary>Lado do motor: meio acoplamento de garras, com a estrela de borracha vermelha.</summary>
        static void Coupling(Link k, Vector3 o)
        {
            Mold On(string mat) => k.On(mat, o, Z, Y, X);
            On(Alu).Turn(60, (Cheek + 0.0002f, 0.0468f), (Cheek - 0.0015f, 0.045f), (0.069f, 0.045f), (0.069f, 0));
            On(Steel).Turn(48, (0.0692f, 0.033f), (0.085f, 0.033f), (0.086f, 0.032f), (0.086f, 0));
            for (int i = 0; i < 3; i++) On(Steel).Plate(Slice(0.0135f, 0.032f, 90 + i * 120, 21), 0.0855f, 0.1f, 0.001f, 1);
            for (int i = 0; i < 6; i++) On("RealRed").Plate(Slice(0.009f, 0.031f, i * 60, 7.5f), 0.0862f, 0.0985f, 0.0012f);
            On("RealRed").Turn(28, (0.086f, 0.0118f), (0.0975f, 0.0118f), (0.0985f, 0.0108f), (0.0985f, 0.006f), (0.088f, 0.0055f), (0.088f, 0));
            Pegs(k, o, X, Cheek, Motor);
        }

        /// <summary>Os quatro pernos roscados de uma peça.</summary>
        static void Pegs(Link k, Vector3 o, Vector3 axis, float face, int zone)
        {
            Vector3 side = Vector3.Cross(Y, axis);
            for (int i = 0; i < Studs; i++)
            {
                var q = Spot(zone, i);
                float r = Sizes[zone].stud;
                k.On(Bolt, o + side * q.x + Y * q.y + axis * face, side, Y, axis).Thread(-0.004f, Out(zone), r, r * 0.42f);
            }
        }

        /// <summary>O garfo de RealSaw, com o lado esquerdo do punho aberto. O outro lado fica fechado.</summary>
        static void Fork(Link k)
        {
            Vector2[] S(float x, float z, float r) => RealSaw.S(x, z, r);
            k.On(Yellow, default, X, Z, Y).Cast((0.573f, 0, S(0.12f, 0.112f, 0.054f)), (0.6f, 0, S(0.136f, 0.106f, 0.044f)), (0.635f, 0, S(0.154f, 0.1f, 0.026f)), (0.665f, 0, S(0.154f, 0.098f, 0.018f)));
            var fork = Mold.Round(7, (-0.05f, -0.12f, 0.006f), (0.05f, -0.12f, 0.006f), (0.05f, 0.05f, 0.049f), (-0.05f, 0.05f, 0.049f));
            Vector3 o = Y * RealSaw.Link2;
            k.On(Yellow, o, Z, Y, X).Plate(fork, 0.047f, ForkFace, 0.004f, 1);
            k.On(Dark, o + X * ForkFace, Z, Y, X).Turn(40, (0, 0.045f), (0.004f, 0.045f), (0.01f, 0.041f), (0.012f, 0.036f), (0.012f, 0.0225f), (0.015f, 0.0207f), (0.015f, 0));
            k.On(Bolt, o + X * ForkFace, Z, Y, X).Bolts(6, 0.0333f, 0.012f, 0.0058f, 0.2f);

            Mold On(string mat) => k.On(mat, o, Z, Y, -X);
            const float floor = 0.0492f;
            Ringed(On(Yellow), fork, 0.0415f, 0.047f, ForkFace, 0.004f, 1);
            On(Alu).Turn(52, (ForkFace + 0.0002f, 0.0418f), (ForkFace - 0.001f, 0.0405f), (floor, 0.0405f), (floor, 0));
            for (int i = 0; i < Studs; i++)
            {
                var q = Spot(Wrist, i);
                k.On(Alu, o + Z * q.x + Y * q.y, Z, Y, -X).Turn(20, (floor, 0.0076f), (ForkFace - 0.0012f, 0.0072f), (ForkFace - 0.0004f, 0.0064f), (ForkFace - 0.0004f, 0));
            }
            Pegs(k, o, -X, ForkFace, Wrist);
            Pulley(k, o + Y * Low, 0.0146f, 18, false);
            Pulley(k, o + Y * High, 0.0096f, 12, true);
        }

        // ---------- Correia do punho ----------

        /// <summary>Meio das duas polias do punho, ao comprido do antebraço; sítio da correia no eixo delas e meia largura dela.</summary>
        const float Low = -0.0125f, High = 0.0215f, BeltAt = 0.0632f, BeltHalf = 0.0062f;

        /// <summary>Polia dentada. lip = com aba à frente, que não deixa a correia sair.</summary>
        static void Pulley(Link k, Vector3 o, float r, int teeth, bool lip)
        {
            Mold On(string mat) => k.On(mat, o, Z, Y, -X);
            var gear = new List<Vector2>();
            for (int i = 0; i < teeth; i++)
                foreach (var (a, q) in new[] { (0f, r - 0.0017f), (0.36f, r - 0.0017f), (0.5f, r - 0.0002f), (0.86f, r - 0.0002f) })
                {
                    float w = (i + a) * Mathf.PI * 2 / teeth;
                    gear.Add(new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * q);
                }
            float front = BeltAt + BeltHalf + 0.0006f, back = BeltAt - BeltHalf - 0.0006f;
            On(Steel).Turn(36, (back - 0.004f, 0.006f), (back - 0.0016f, 0.006f), (back - 0.0016f, r + 0.0034f), (back, r + 0.0034f), (back, 0)).Plate(gear.ToArray(), back, front, 0.0002f, 1);
            if (lip) On(Steel).Turn(36, (front, 0), (front, r + 0.0032f), (front + 0.0012f, r + 0.0036f), (front + 0.0014f, r + 0.003f), (front + 0.0014f, 0));
            else for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2 / 5 + 0.3f;
                k.On(Black, o + (Z * Mathf.Cos(a) + Y * Mathf.Sin(a)) * (r * 0.66f) - X * (front + 0.0001f), Z, Y, -X).Turn(14, (0, r * 0.145f), (0, 0));
            }
            k.On(Bolt, o - X * front, Z, Y, -X).Turn(20, (0, r * 0.42f), (0.0016f, r * 0.42f), (0.002f, r * 0.38f), (0.002f, 0)).Bolt(r * 0.44f, r * 90);
        }

        /// <summary>
        /// Correia dentada já no sítio dela, à volta das duas polias: z da peça é o eixo. A gasta tem dentes a menos, gretas,
        /// a borda comida e fios à vista, e está frouxa.
        /// </summary>
        static void Belt(Link k, bool worn)
        {
            const float ra = 0.0161f, rb = 0.0111f, far = High - Low, thick = 0.0011f, tooth = 0.0016f;
            float lean = Mathf.Asin((ra - rb) / far), span = Mathf.Sqrt(far * far - (ra - rb) * (ra - rb)), arcA = (Mathf.PI + 2 * lean) * ra, arcB = (Mathf.PI - 2 * lean) * rb, all = arcA + arcB + 2 * span;
            Vector2 a0 = new Vector2(0, Low), b0 = new Vector2(0, High);
            Vector2 N(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float Slack(float u) => worn ? Mathf.Sin(u * Mathf.PI) * 0.0014f : 0;
            (Vector2 p, Vector2 n) At(float s)
            {
                s = Mathf.Repeat(s, all);
                if (s < span) { Vector2 n = N(lean); float u = s / span; return (Vector2.Lerp(a0 + n * ra, b0 + n * rb, u) + n * Slack(u), n); }
                s -= span;
                if (s < arcB) { Vector2 n = N(lean + s / rb); return (b0 + n * rb, n); }
                s -= arcB;
                if (s < span) { Vector2 n = N(Mathf.PI - lean); float u = s / span; return (Vector2.Lerp(b0 + n * rb, a0 + n * ra, u) - n * Slack(u), n); }
                Vector2 last = N(Mathf.PI - lean + (s - span) / ra);
                return (a0 + last * ra, last);
            }
            float Any(float q) => Mathf.Repeat(Mathf.Sin(q * 12.9898f) * 43758.547f, 1);
            const int teeth = 32, fine = 8, count = teeth * fine;
            var m = k.On(Rubber, default, X, Y, Z);
            var cut = new List<(float s, float inner, float outer, float z0, float z1)>();
            for (int i = 0; i <= count; i++)
            {
                int j = i % count, tip = j / fine, part = j % fine;
                bool gone = worn && (tip is 5 or 6 or 14 or 23), up = part is 2 or 3 or 4 or 5;
                float inner = thick + (up && !gone ? tooth * (worn ? 0.62f + 0.3f * Any(tip) : 1) : 0), outer = thick, z0 = -BeltHalf, z1 = BeltHalf;
                if (worn)
                {
                    // Gretas nas costas, entre dentes, e a borda da frente roída.
                    if (part == 0 && Any(tip + 0.4f) > 0.35f) outer = -thick * 0.55f;
                    float bite = Any(Mathf.Floor(j / 3f) + 0.7f);
                    z1 -= 0.0004f + (bite > 0.72f ? 0.0026f : 0.0008f) * Any(j + 0.1f);
                    z0 += 0.0007f * Any(j + 0.6f);
                }
                cut.Add((all * i / count, inner, outer, z0, z1));
            }
            Vector2 Tilt(Vector2 e, Vector2 f, Vector2 side)
            {
                Vector2 d = (f - e) * 1000, g = new Vector2(-d.y, d.x).normalized;
                return Vector2.Dot(g, side) < 0 ? -g : g;
            }
            for (int i = 0; i < count; i++)
            {
                var (a, b) = (cut[i], cut[i + 1]);
                var (p, n) = At(a.s);
                var (q, w) = At(i == count - 1 ? 0 : b.s);
                void Face(Vector2 e, Vector2 f, Vector3 u, Vector3 v)
                {
                    int x = m.Put(new Vector3(e.x, e.y, a.z0), u, new Vector2(a.s, a.z0));
                    m.Put(new Vector3(e.x, e.y, a.z1), u, new Vector2(a.s, a.z1));
                    m.Put(new Vector3(f.x, f.y, b.z1), v, new Vector2(b.s, b.z1));
                    m.Put(new Vector3(f.x, f.y, b.z0), v, new Vector2(b.s, b.z0));
                    m.Quad(x, x + 1, x + 2, x + 3);
                }
                Vector2 pi = p - n * a.inner, qi = q - w * b.inner, po = p + n * a.outer, qo = q + w * b.outer, low = Tilt(pi, qi, -n), top = Tilt(po, qo, n);
                bool flush = Mathf.Approximately(a.outer, b.outer);
                Face(pi, qi, low, low);
                Face(po, qo, flush ? n : top, flush ? w : top);
                foreach (int s in Sides)
                {
                    float za = s > 0 ? a.z1 : a.z0, zb = s > 0 ? b.z1 : b.z0;
                    int x = m.Put(new Vector3(pi.x, pi.y, za), Z * s, new Vector2(a.s, -a.inner));
                    m.Put(new Vector3(po.x, po.y, za), Z * s, new Vector2(a.s, a.outer));
                    m.Put(new Vector3(qo.x, qo.y, zb), Z * s, new Vector2(b.s, b.outer));
                    m.Put(new Vector3(qi.x, qi.y, zb), Z * s, new Vector2(b.s, -b.inner));
                    m.Quad(x, x + 1, x + 2, x + 3);
                }
            }
            if (!worn) return;
            // Fios da lona, a sair da borda.
            for (int i = 0; i < 16; i++)
            {
                var (p, n) = At(all * Any(i + 0.9f));
                Vector3 from = new Vector3(p.x, p.y, BeltHalf - 0.0016f), side = new Vector3(n.x, n.y, 0), along = new Vector3(-n.y, n.x, 0) * (Any(i) - 0.5f);
                float l = 0.002f + 0.004f * Any(i + 0.3f);
                k.On("RealPaintWhite", default, X, Y, Z).Pipe(0.00016f, 0.0004f, from, from + (Z + along) * (l * 0.6f), from + Z * (l * 0.8f) + (along + side * 0.5f) * l);
            }
        }

        // ---------- Peças que saem (z = para fora do braço, a contar da face onde assentam) ----------

        /// <summary>Furos por onde passam os pernos, à altura z.</summary>
        static void Holes(Link k, int zone, float z)
        {
            for (int i = 0; i < Studs; i++)
            {
                Vector3 q = Spot(zone, i);
                float r = Sizes[zone].stud * 1.25f;
                k.On(Black, q + Z * (z + 0.00015f), X, Y, Z).Turn(18, (0, r), (0, 0));
                k.On(Steel, q + Z * z, X, Y, Z).Turn(18, (0, r * 1.16f), (0.0003f, r * 1.08f), (0.0001f, r));
            }
        }

        static void ShoulderCap(Link k)
        {
            k.On(Dark, default, X, Y, Z).Turn(60, (0, 0.083f), (0.011f, 0.083f), (0.0135f, 0.0812f), (0.014f, 0.079f), (0.014f, 0.0475f), (0.0165f, 0.0452f), (0.034f, 0.0425f), (0.0385f, 0.04f), (0.04f, 0.036f), (0.04f, 0.0225f), (0.0375f, 0.0205f), (0.0375f, 0))
                .Turn(60, (0.004f, 0), (0.004f, 0.0395f), (-0.0088f, 0.0405f), (-0.0095f, 0.0415f), (-0.0095f, 0.0495f), (-0.0085f, 0.0505f), (0, 0.0508f), (0, 0.083f));
            k.On(Rubber, default, X, Y, Z).Turn(48, (-0.0062f, 0.0505f), (-0.0055f, 0.0516f), (-0.0035f, 0.0516f), (-0.0028f, 0.0505f));
            Holes(k, Shoulder, 0.014f);
        }

        static void MotorBody(Link k)
        {
            Mold On(string mat) => k.On(mat, default, X, Y, Z);
            On(Dark).Plate(Mold.Rect(0.134f, 0.134f, 0.015f, 6), 0, 0.012f, 0.002f, 1);
            var fins = new List<(float, float)> { (0.012f, 0.056f), (0.032f, 0.056f) };
            for (int i = 0; i < 7; i++) fins.AddRange(new[] { (0.034f + i * 0.0095f, 0.057f), (0.038f + i * 0.0095f, 0.057f), (0.0392f + i * 0.0095f, 0.049f), (0.0425f + i * 0.0095f, 0.049f) });
            fins.AddRange(new[] { (0.102f, 0.055f), (0.118f, 0.055f), (0.123f, 0.05f), (0.123f, 0f) });
            On(Dark).Turn(44, fins.ToArray());
            On(Bolt).Bolts(4, 0.041f, 0.123f, 0.0075f, 0.4f);
            On("RealLabel").Label(default, 0.05f, 0.025f, 0.1233f, new Rect(0.5f, 0, 0.5f, 0.5f));
            Holes(k, Motor, 0.012f);
            // O que fica dentro do braço: o encosto, o veio e a outra metade do acoplamento.
            On(Steel).Turn(48, (-0.004f, 0), (-0.004f, 0.0425f), (-0.003f, 0.0438f), (0, 0.0438f)).Turn(44, (-0.018f, 0), (-0.018f, 0.032f), (-0.017f, 0.033f), (-0.006f, 0.033f), (-0.005f, 0.028f), (-0.004f, 0.028f));
            for (int i = 0; i < 3; i++) k.On(Steel, default, X, Y, -Z).Plate(Slice(0.0135f, 0.032f, 30 + i * 120, 21), 0.0175f, 0.0325f, 0.001f, 1);
            k.On(Black, -Z * 0.0181f, X, Y, -Z).Turn(20, (0, 0.0075f), (0, 0));
        }

        static void WristCap(Link k)
        {
            k.On(Dark, default, X, Y, Z).Turn(48, (0, 0.045f), (0.0042f, 0.045f), (0.0056f, 0.044f), (0.006f, 0.0428f), (0.006f, 0.0268f), (0.0075f, 0.0252f), (0.0185f, 0.0236f), (0.0222f, 0.0218f), (0.024f, 0.0185f), (0.024f, 0.0115f), (0.0225f, 0.0103f), (0.0225f, 0))
                .Turn(48, (0.004f, 0), (0.004f, 0.0255f), (0, 0.0262f), (0, 0.045f));
            Holes(k, Wrist, 0.006f);
        }

        /// <summary>Porca furada, com anilha. z = 0 é onde assenta.</summary>
        static void Hexnut(Link k, int zone)
        {
            var s = Sizes[zone];
            float hole = s.stud * 0.98f, wide = s.across * 0.655f, top = Washer + s.high;
            var m = k.On(Bolt, default, X, Y, Z);
            m.Turn(28, (0, hole), (0, wide), (Washer * 0.7f, wide), (Washer, wide * 0.95f), (Washer, hole));
            Ringed(m, Mold.Hex(s.across, 0.2f), hole * 1.14f, Washer, top, s.across * 0.06f, 1);
            m.Turn(28, (top, hole * 1.14f), (top - hole * 0.16f, hole));
            k.On(Steel, default, X, Y, Z).Turn(24, (top - hole * 0.16f, hole), (0, hole));
        }

        // ---------- Máquina de apertar (z para a frente, a ponta em z = 0) ----------

        /// <summary>Comprimento da ponteira de cada peça: a do motor tem de passar ao lado dele.</summary>
        static readonly float[] Long = { 0.058f, 0.142f, 0.05f };

        static void Socket(Link k, int zone)
        {
            float r = Sizes[zone].across * 0.5774f, wall = r + (zone == Wrist ? 0.0022f : 0.0026f), len = Long[zone], deep = Sizes[zone].high * 1.1f, neck = Mathf.Min(wall, 0.0098f), cup = deep + 0.012f;
            k.On(Steel, default, X, Y, Z).Turn(36, (-len, 0), (-len, neck), (-cup - 0.006f, neck), (-cup, wall), (-0.0012f, wall), (0, wall - 0.0012f), (0, r), (-deep, r * 0.98f), (-deep, 0));
            // Os seis lados por dentro.
            for (int i = 0; i < 6; i++)
            {
                float a = 0.2f + (i + 0.5f) * Mathf.PI / 3;
                Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                k.On(Steel, d * (Sizes[zone].across * 0.5f + 0.0004f) - Z * (deep * 0.5f), Vector3.Cross(Z, d), Z, -d).Plate(Mold.Rect(r * 0.98f, deep * 0.96f, 0), -0.0008f, 0);
            }
        }

        /// <summary>Corpo sem fio: preto e cinzento, com o gatilho e a cinta cor de laranja. Começa em z = 0 e vai para trás.</summary>
        static void Gun(Link k)
        {
            Mold On(string mat) => k.On(mat, default, X, Y, Z);
            const string Shell = Dark, Orange = "RealPaintOrange";
            On(Steel).Plate(Mold.Rect(0.011f, 0.011f, 0.0015f), -0.02f, 0.004f, 0.0008f).Turn(28, (-0.03f, 0.0135f), (-0.0125f, 0.0135f), (-0.011f, 0.0122f), (-0.011f, 0));
            On(Alu).Turn(48, (-0.066f, 0.0305f), (-0.052f, 0.0305f), (-0.036f, 0.026f), (-0.026f, 0.0195f), (-0.0235f, 0.0175f), (-0.0235f, 0));
            On(Orange).Turn(48, (-0.0705f, 0.0316f), (-0.0655f, 0.0316f), (-0.0648f, 0.0305f));
            On(Shell).Turn(48, (-0.166f, 0), (-0.166f, 0.0235f), (-0.1625f, 0.0275f), (-0.156f, 0.0305f), (-0.145f, 0.032f), (-0.0725f, 0.032f), (-0.0705f, 0.0312f));
            foreach (int s in Sides)
            {
                // As grelhas por onde o motor respira, os parafusos e o risco cor de laranja.
                for (int i = 0; i < 6; i++) k.On(Black, new Vector3(s * 0.0316f, 0.007f, -0.112f - i * 0.0062f), Z, Y, X * s).Plate(Mold.Rect(0.003f, 0.019f, 0.0014f), -0.001f, 0.0009f);
                foreach (float z in new[] { -0.08f, -0.152f }) k.On(Bolt, new Vector3(s * 0.0295f, -0.0125f, z), Z, Y, X * s).Turn(14, (-0.002f, 0.003f), (0.0012f, 0.003f), (0.0016f, 0.0026f), (0.0016f, 0));
                k.On(Orange, new Vector3(s * 0.0314f, 0.004f, -0.09f), Z, Y, X * s).Plate(Mold.Rect(0.02f, 0.006f, 0.0025f), -0.001f, 0.001f, 0.0003f);
            }
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2 / 7, c = Mathf.Cos(a), n = Mathf.Sin(a);
                k.On(Black, new Vector3(c * 0.013f, n * 0.013f, -0.166f), new Vector3(c, n), new Vector3(-n, c), -Z).Plate(Mold.Rect(0.013f, 0.003f, 0.0014f), -0.001f, 0.0004f);
            }
            // Punho inclinado, com borracha, e a bateria.
            Vector2[] S(float x, float z, float r) => RealSaw.S(x, z, r);
            Vector3 grip = new Vector3(0, 0, -0.112f);
            k.On(Shell, grip, X, Z, -Y).Cast((0.012f, 0.004f, S(0.046f, 0.07f, 0.02f)), (0.032f, 0.002f, S(0.038f, 0.056f, 0.018f)), (0.05f, -0.002f, S(0.035f, 0.047f, 0.0165f)), (0.08f, -0.008f, S(0.035f, 0.046f, 0.0165f)), (0.108f, -0.012f, S(0.037f, 0.05f, 0.017f)), (0.124f, -0.012f, S(0.056f, 0.08f, 0.014f)), (0.134f, -0.01f, S(0.062f, 0.094f, 0.012f)));
            for (int i = 0; i < 8; i++)
            {
                float y = 0.052f + i * 0.0068f, z = Mathf.Lerp(-0.002f, -0.012f, (y - 0.05f) / 0.058f);
                k.On(Rubber, grip, X, Z, -Y).Cast((y, z, S(0.0372f, 0.0488f, 0.017f)), (y + 0.0012f, z, S(0.0384f, 0.05f, 0.0175f)), (y + 0.0038f, z, S(0.0384f, 0.05f, 0.0175f)), (y + 0.005f, z, S(0.0372f, 0.0488f, 0.017f)));
            }
            k.On(Orange, grip + new Vector3(0, -0.043f, 0.026f), X, Y, Z).Plate(Mold.Rect(0.015f, 0.024f, 0.005f), -0.006f, 0.0045f, 0.002f, 1);
            Vector3 pack = grip + new Vector3(0, -0.134f, -0.01f);
            k.On(Black, pack, X, Z, -Y).Plate(Mold.Rect(0.066f, 0.104f, 0.011f, 5), 0.0008f, 0.034f, 0.003f, 0.3f);
            k.On(Shell, pack, X, Z, -Y).Plate(Mold.Rect(0.0672f, 0.1052f, 0.0115f, 5), 0.013f, 0.0165f, 0.0006f, 0.4f);
            foreach (int s in Sides) k.On(Orange, pack + new Vector3(s * 0.033f, -0.0245f, 0), Z, Y, X * s).Plate(Mold.Rect(0.05f, 0.0085f, 0.002f), -0.001f, 0.0006f, 0.0002f);
            k.On(Orange, pack + new Vector3(0, -0.0245f, 0.052f), X, Y, Z).Plate(Mold.Rect(0.026f, 0.0085f, 0.002f), -0.001f, 0.0006f, 0.0002f);
        }

        // ---------- Bancada ----------

        internal const float Top = 0.8f, MatTop = Top + 0.0062f;
        internal static readonly Vector3 BenchAt = new Vector3(0, 0, -1.3f);
        const float Deep = 0.6f, Wide = 1.16f;
        /// <summary>O meio da bancada ou do carrinho que está ao lado deste braço.</summary>
        Vector3 benchAt = BenchAt;
        static readonly Vector3 DishAt = new Vector3(-0.15f, MatTop, -0.93f), BeltRest = BenchAt + new Vector3(-0.2f, MatTop + 0.0025f + BeltHalf, -0.02f);

        static void Bench(Link k)
        {
            Vector3 c = BenchAt;
            k.On("RealInox", c, X, Z, Y).Plate(Mold.Rect(Deep, Wide, 0.012f, 4), Top - 0.026f, Top, 0.003f, 1);
            k.On(Rubber, c, X, Z, Y).Plate(Mold.Rect(Deep - 0.055f, Wide - 0.055f, 0.008f), Top, Top + 0.0035f, 0.001f);
            const int ribs = 74;
            var rib = new[] { new Vector2(-0.0042f, 0), new Vector2(0.0042f, 0), new Vector2(0.003f, 0.0028f), new Vector2(-0.003f, 0.0028f) };
            for (int i = 0; i < ribs; i++) k.On(Rubber, c + new Vector3(0, Top + 0.0034f, (i - (ribs - 1) / 2f) * 0.0146f), Z, Y, X).Plate(rib, -Deep / 2 + 0.034f, Deep / 2 - 0.034f);
            foreach (int a in Sides)
            {
                k.On(Dark, c + new Vector3(a * (Deep / 2 - 0.035f), Top - 0.062f, 0), X, Y, Z).Plate(Mold.Rect(0.03f, 0.07f, 0.004f), -Wide / 2 + 0.03f, Wide / 2 - 0.03f, 0.001f, 1);
                k.On(Dark, c + new Vector3(0, Top - 0.062f, a * (Wide / 2 - 0.045f)), Z, Y, X).Plate(Mold.Rect(0.03f, 0.07f, 0.004f), -Deep / 2 + 0.03f, Deep / 2 - 0.03f, 0.001f, 1);
                k.On(Dark, c + new Vector3(0, 0.17f, a * (Wide / 2 - 0.045f)), Z, Y, X).Plate(Mold.Rect(0.026f, 0.04f, 0.004f), -Deep / 2 + 0.03f, Deep / 2 - 0.03f, 0.001f, 1);
                foreach (int b in Sides)
                {
                    Vector3 leg = c + new Vector3(a * (Deep / 2 - 0.04f), 0, b * (Wide / 2 - 0.045f));
                    k.On(Dark, leg, X, Z, Y).Plate(Mold.Rect(0.05f, 0.05f, 0.008f, 4), 0.05f, Top - 0.027f, 0.001f, 1);
                    k.On(Bolt, leg, X, Z, Y).Thread(0.016f, 0.055f, 0.0085f).Nut(0.036f, 0.025f, 0.01f, a);
                    k.On(Rubber, leg, X, Z, Y).Turn(28, (0, 0), (0, 0.033f), (0.003f, 0.035f), (0.01f, 0.035f), (0.016f, 0.024f), (0.017f, 0));
                    foreach (float y in new[] { Top - 0.046f, Top - 0.078f }) k.On(Bolt, leg + new Vector3(a * 0.025f, y, 0), Z, Y, X * a).Bolt(0.013f, y * 90 + b);
                }
            }
            k.On("RealGalva", c, X, Z, Y).Plate(Mold.Rect(Deep - 0.06f, Wide - 0.09f, 0.006f), 0.19f, 0.196f, 0.0015f, 1);
            // Duas gavetas, do lado de quem trabalha.
            Vector3 box = c + new Vector3(-0.02f, Top - 0.225f, -0.335f);
            k.On(Dark, box, X, Y, Z).Plate(Mold.Rect(0.5f, 0.27f, 0.006f), -0.185f, 0.185f, 0.0015f, 1);
            foreach (float y in new[] { 0.068f, -0.066f })
            {
                Vector3 f = box + new Vector3(-0.25f, y, 0);
                k.On("RealCabinet", f, Z, Y, -X).Plate(Mold.Rect(0.352f, 0.122f, 0.006f), 0, 0.014f, 0.003f, 0.8f);
                k.On(Steel, f, Z, Y, -X).Pipe(0.0045f, 0.012f, new Vector3(-0.07f, 0.02f, 0.012f), new Vector3(-0.07f, 0.02f, 0.036f), new Vector3(0.07f, 0.02f, 0.036f), new Vector3(0.07f, 0.02f, 0.012f));
            }
            // Cartão claro onde fica a correia que não está no braço.
            k.On("RealCard", BeltRest - Y * (BeltHalf + 0.0025f), new Vector3(0.995f, 0, 0.1f), new Vector3(-0.1f, 0, 0.995f), Y).Plate(Mold.Rect(0.125f, 0.115f, 0.004f), 0, 0.0024f, 0.0008f);
            // Prato das porcas.
            k.On("RealInox", DishAt, X, Z, Y).Turn(64, (0, 0), (0, 0.082f), (0.0015f, 0.0865f), (0.019f, 0.1045f), (0.0205f, 0.1085f), (0.0222f, 0.109f), (0.0225f, 0.1075f), (0.0215f, 0.1035f), (0.004f, 0.0855f), (0.0022f, 0.081f), (0.0018f, 0.0775f), (0.0018f, 0));
        }

        // ---------- Pose ----------

        /// <summary>Põe o punho no sítio de trabalho e passa as mangueiras. É a mesma conta de RealSaw.</summary>
        void Pose()
        {
            const float l1 = RealSaw.Link1, l2 = RealSaw.Link2;
            Vector3 s = RealSaw.Shoulder;
            Vector2 d = Reach;
            float far = d.magnitude, rise = Mathf.Atan2(d.y, d.x) + Mathf.Acos((l1 * l1 + far * far - l2 * l2) / (2 * l1 * far));
            Vector2 elbow = new Vector2(Mathf.Cos(rise), Mathf.Sin(rise)) * l1, rest = d - elbow;
            upper.localPosition = s;
            upper.localRotation = Quaternion.Euler(90 - rise * Mathf.Rad2Deg, 0, 0);
            fore.localPosition = s + new Vector3(0, elbow.y, elbow.x);
            fore.localRotation = Quaternion.Euler(90 - Mathf.Atan2(rest.y, rest.x) * Mathf.Rad2Deg, 0, 0);
            hand.localPosition = s + new Vector3(0, d.y, d.x);

            var main = new Hose("Mangueira", turret, Mats.Sample("RealHose"), 0.0215f, 2.15f, true);
            var air = new Hose("Tubo de ar", turret, Mats.Sample("RealAir"), 0.0055f, 2.2f, false);
            var cable = new Hose("Cabo", turret, Mats.Sample("RealHose"), 0.0075f, 1.2f, false);
            Vector3 U(float a, float b, float c) => upper.localPosition + upper.localRotation * new Vector3(a, b, c);
            Vector3 F(float a, float b, float c) => fore.localPosition + fore.localRotation * new Vector3(a, b, c);
            Vector3 H(float a, float b, float c) => hand.localPosition + new Vector3(a, b, c);
            main.Set(new Vector3(-0.055f, 0.74f, -0.145f), new Vector3(-0.055f, 0.82f, -0.15f), U(-0.055f, 0.19f, -0.125f), U(-0.055f, 0.35f, -0.122f), U(-0.055f, 0.5f, -0.125f), U(-0.055f, 0.69f, -0.155f),
                F(-0.05f, 0.1f, -0.15f), F(-0.045f, 0.31f, -0.12f), F(-0.045f, 0.44f, -0.11f), F(-0.045f, 0.56f, -0.108f), F(0.02f, 0.72f, -0.13f), H(0.108f, -0.02f, 0.02f), H(0.108f, -0.14f, 0), H(0.108f, -0.16f, 0));
            // O tubo do ar dá a volta pelo lado fechado do punho, para não passar à frente da tampa.
            air.Set(new Vector3(0.005f, 0.74f, -0.145f), new Vector3(0.005f, 0.82f, -0.145f), U(-0.018f, 0.19f, -0.115f), U(-0.02f, 0.35f, -0.104f), U(-0.02f, 0.5f, -0.112f), U(-0.018f, 0.7f, -0.13f),
                F(-0.012f, 0.1f, -0.125f), F(-0.01f, 0.31f, -0.105f), F(-0.014f, 0.44f, -0.088f), F(-0.01f, 0.56f, -0.095f), F(0.05f, 0.7f, -0.1f), H(0.107f, 0.03f, 0.05f), H(0.075f, -0.07f, 0.095f), H(0.01f, -0.14f, 0.085f), H(-0.012f, -0.166f, 0.067f));
            cable.Set(new Vector3(0.045f, 0.74f, -0.145f), new Vector3(0.045f, 0.82f, -0.145f), U(0.012f, 0.19f, -0.105f), U(0.012f, 0.35f, -0.094f), U(0.012f, 0.5f, -0.1f), U(0.02f, 0.72f, -0.115f),
                F(0.03f, 0.03f, -0.19f), F(0.048f, 0.07f, -0.2f), F(0.048f, 0.07f, -0.18f));
            Triangles += main.Triangles + air.Triangles + cable.Triangles;
        }
    }
}
