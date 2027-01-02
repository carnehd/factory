using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O pavilhão do mapa de testes visto de fora. À volta: pátio de alcatrão com riscas, lugares de estacionamento,
    /// lancis, canteiros com sebes e arbustos, relva e candeeiros. O edifício: muro de betão, chapa antracite com pilares,
    /// faixa de janelas altas, dois portões de camião com batentes e pilaretes, a porta de entrada com pala, e o telhado
    /// com platibanda, máquinas do ar e painéis solares. A roda afasta para lá do costume; a partir de Show metros o
    /// edifício fecha-se, e de perto volta a abrir para se ver lá dentro.
    /// </summary>
    public sealed class HallOutside
    {
        public readonly Transform t, shell;
        public int Triangles { get; private set; }
        /// <summary>Distância a que o edifício aparece fechado, e a mais longe a que a roda leva.</summary>
        public const float Show = 35, Far = 110;
        /// <summary>Até onde vai o alcatrão, para lá das paredes, e a altura das paredes de fora.</summary>
        public const float Yard = 14, High = 7.2f, Plinth = 1.0f, In = 0.25f, Out = 0.42f;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        /// <summary>Portões de camião na frente (-Z), em x.</summary>
        public static readonly float[] Doors = { 3.0f, 10.0f };
        public const float DoorW = 4.2f, DoorH = 4.6f, EntryX = -5.5f;

        readonly Rect hall;
        readonly List<(string name, Material mat)> own = new List<(string, Material)>();
        float before;
        bool far;

        public HallOutside(Transform stage, Rect hall)
        {
            this.hall = hall;
            t = new GameObject("Lado de fora").transform;
            t.SetParent(stage, false);
            shell = new GameObject("Edifício por fora").transform;
            shell.SetParent(t, false);

            own.Add(("Asphalt", Surface("RealWallConcrete", Asphalt(), 4, new Color(1, 1, 1))));
            own.Add(("Lawn", Surface("RealBitGround", Leaves(new Color(0.2f, 0.33f, 0.12f), new Color(0.36f, 0.46f, 0.18f), 3), 2.5f, Color.white)));
            own.Add(("Bush", Surface("RealBitGround", Leaves(new Color(0.07f, 0.2f, 0.06f), new Color(0.22f, 0.38f, 0.12f), 9), 0.8f, Color.white)));
            own.Add(("BushLight", Surface("RealBitGround", Leaves(new Color(0.16f, 0.28f, 0.07f), new Color(0.42f, 0.5f, 0.16f), 9), 0.8f, Color.white)));

            Make("Chão de fora", Ground, t);
            Make("Verdes", Green, t);
            Make("Candeeiros", Lamps, t);
            Make("Paredes de fora", Walls, shell);
            Make("Telhado", Roof, shell);
            shell.gameObject.SetActive(false);
        }

        void Make(string name, System.Action<Link> build, Transform parent)
        {
            var k = new Link(name, parent);
            build(k);
            Triangles += k.Show();
            foreach (var r in k.t.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var (n, m) in own) if (r.name == n) r.sharedMaterial = m;
        }

        // ---------- Texturas feitas aqui ----------

        static Material Surface(string from, Texture2D color, float metres, Color tone)
        {
            var m = Mats.Copy(from);
            m.SetTexture("_BaseMap", color);
            m.SetTextureScale("_BaseMap", Vector2.one / metres);
            m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetColor("_BaseColor", tone);
            m.SetFloat("_Metallic", 0);
            m.SetFloat("_Smoothness", 0.12f);
            return m;
        }

        static float Hash(int x, int y, int s)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 982451653);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        /// <summary>Ruído suave que repete nas bordas.</summary>
        static float Noise(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float H(int a, int b) => Hash(((a % cells) + cells) % cells, ((b % cells) + cells) % cells, seed);
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }

        /// <summary>Alcatrão: preto acinzentado, com pedrinhas claras e manchas mais gastas.</summary>
        static Texture2D Asphalt()
        {
            const int n = 512;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Alcatrão" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n, v = (float)y / n;
                    float big = Noise(u, v, 4, 1) * 0.6f + Noise(u, v, 16, 2) * 0.4f;
                    float grit = Hash(x, y, 3);
                    float g = 0.15f + (big - 0.5f) * 0.06f + (grit - 0.5f) * 0.05f;
                    if (grit > 0.965f) g += 0.16f * Noise(u, v, 64, 4);
                    if (grit < 0.03f) g -= 0.05f;
                    byte c = (byte)(Mathf.Clamp01(g) * 255);
                    px[y * n + x] = new Color32(c, c, (byte)Mathf.Min(255, c + 3), 255);
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Folhas ou relva: duas cores misturadas em manchas, com pontos claros e escuros.</summary>
        static Texture2D Leaves(Color dark, Color light, int seed)
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Folhas" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n, v = (float)y / n;
                    float m = Noise(u, v, 8, seed) * 0.5f + Noise(u, v, 32, seed + 1) * 0.35f + Hash(x, y, seed + 2) * 0.15f;
                    var c = Color.Lerp(dark, light, Mathf.SmoothStep(0.2f, 0.85f, m));
                    float dot = Hash(x, y, seed + 3);
                    if (dot > 0.97f) c *= 1.25f;
                    else if (dot < 0.04f) c *= 0.6f;
                    c.a = 1;
                    px[y * n + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------- Ajudas ----------

        static void Box(Link k, string m, Vector3 c, float w, float h, float d, float r = 0.01f)
        {
            r = Mathf.Min(r, Mathf.Min(w, d) * 0.3f);
            k.On(m, c, X, Z, Y).Plate(Mold.Rect(w, d, r), -h / 2, h / 2, Mathf.Min(r, h * 0.3f), 0.4f);
        }

        /// <summary>Placa deitada de (x0, z0) a (x1, z1), de y0 a y1.</summary>
        static void Flat(Link k, string m, float x0, float x1, float z0, float z1, float y0, float y1, float r = 0.02f) =>
            Box(k, m, new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), x1 - x0, y1 - y0, z1 - z0, r);

        static void Rod(Link k, string m, Vector3 a, Vector3 b, float r, int sides = 10)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            var x = Vector3.Cross(d / len, Mathf.Abs(d.y) < 0.9f * len ? Y : X).normalized;
            k.On(m, a, x, Vector3.Cross(d / len, x), d / len).Turn(sides, (0, 0), (0, r), (len, r), (len, 0));
        }

        /// <summary>Arbusto: uma bola amassada, mais larga do que alta.</summary>
        static void Bush(Link k, string m, Vector3 at, float r, float squash = 0.75f)
        {
            float h = r * 2 * squash;
            k.On(m, at, X, Z, Y).Turn(11, (0, r * 0.45f), (h * 0.18f, r * 0.92f), (h * 0.45f, r), (h * 0.75f, r * 0.82f), (h * 0.93f, r * 0.45f), (h, 0));
        }

        /// <summary>Sebe: arbustos juntos ao longo de uma linha.</summary>
        static void Hedge(Link k, Vector3 a, Vector3 b, float r)
        {
            float len = (b - a).magnitude;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / (r * 1.3f)));
            for (int i = 0; i <= n; i++)
            {
                float j = Hash(i, (int)(a.x * 10 + a.z * 7), 5);
                Bush(k, j > 0.5f ? "RealBush" : "RealBushLight", Vector3.Lerp(a, b, (float)i / n), r * (0.85f + j * 0.3f), 0.7f);
            }
        }

        // ---------- Chão de fora ----------

        void Ground(Link k)
        {
            float x0 = hall.xMin - Yard, x1 = hall.xMax + Yard, z0 = hall.yMin - Yard, z1 = hall.yMax + Yard;
            // Relva até longe, e o alcatrão por cima.
            const float lawn = 130;
            Flat(k, "RealLawn", hall.center.x - lawn, hall.center.x + lawn, hall.center.y - lawn, hall.center.y + lawn, -0.06f, -0.03f, 0);
            Flat(k, "RealAsphalt", x0, x1, z0, z1, -0.03f, -0.008f, 0.05f);
            // Lancis à volta do alcatrão.
            foreach (int s in Sides)
            {
                Flat(k, "RealWallConcrete", x0 - 0.15f, x1 + 0.15f, (s < 0 ? z0 : z1) - 0.075f, (s < 0 ? z0 : z1) + 0.075f, -0.03f, 0.1f, 0.01f);
                Flat(k, "RealWallConcrete", (s < 0 ? x0 : x1) - 0.075f, (s < 0 ? x0 : x1) + 0.075f, z0, z1, -0.03f, 0.1f, 0.01f);
            }
            // Canteiros junto às paredes da esquerda (-X) e do fundo (+Z), com lancil.
            void Bed(float a0, float a1, float b0, float b1)
            {
                Flat(k, "RealLawn", a0, a1, b0, b1, -0.008f, 0.05f, 0.02f);
                Flat(k, "RealWallConcrete", a0 - 0.08f, a1 + 0.08f, b0 - 0.08f, b0, -0.008f, 0.1f, 0.01f);
                Flat(k, "RealWallConcrete", a0 - 0.08f, a1 + 0.08f, b1, b1 + 0.08f, -0.008f, 0.1f, 0.01f);
                Flat(k, "RealWallConcrete", a0 - 0.08f, a0, b0, b1, -0.008f, 0.1f, 0.01f);
                Flat(k, "RealWallConcrete", a1, a1 + 0.08f, b0, b1, -0.008f, 0.1f, 0.01f);
            }
            Bed(hall.xMin - Out - 1.8f, hall.xMin - Out - 0.2f, hall.yMin + 2, hall.yMax - 2);
            Bed(hall.xMin + 2, hall.xMax - 2, hall.yMax + Out + 0.2f, hall.yMax + Out + 1.8f);
            // Frente (-Z): canteiros entre os portões e a entrada.
            Bed(hall.xMin + 1, EntryX - 1.6f, hall.yMin - Out - 1.6f, hall.yMin - Out - 0.2f);
            Bed(EntryX + 1.6f, Doors[0] - DoorW / 2 - 1.2f, hall.yMin - Out - 1.6f, hall.yMin - Out - 0.2f);
            Bed(Doors[1] + DoorW / 2 + 1.2f, hall.xMax - 1, hall.yMin - Out - 1.6f, hall.yMin - Out - 0.2f);

            // Estacionamento à esquerda: riscas brancas e uma ilha de relva em cada ponta.
            float px0 = hall.xMin - Out - 2.4f - 5, px1 = hall.xMin - Out - 2.4f;
            for (int i = 0; i <= 10; i++)
            {
                float z = hall.yMin + 4 + i * 2.6f;
                Flat(k, "RealPaintWhite", px0, px1, z - 0.06f, z + 0.06f, -0.008f, -0.002f, 0);
            }
            Flat(k, "RealPaintWhite", px0 - 0.06f, px0 + 0.06f, hall.yMin + 4, hall.yMin + 30, -0.008f, -0.002f, 0);
            foreach (float z in new[] { hall.yMin + 4 - 1.6f, hall.yMin + 30 + 1.6f })
            {
                Flat(k, "RealLawn", px0, px1, z - 1.3f, z + 1.3f, -0.008f, 0.06f, 0.4f);
                Flat(k, "RealWallConcrete", px0 - 0.08f, px1 + 0.08f, z - 1.38f, z - 1.3f, -0.008f, 0.12f, 0.01f);
                Flat(k, "RealWallConcrete", px0 - 0.08f, px1 + 0.08f, z + 1.3f, z + 1.38f, -0.008f, 0.12f, 0.01f);
            }
            // Em frente dos portões: duas riscas amarelas para o camião e uma passadeira para quem vai a pé.
            foreach (float d in Doors)
                foreach (int s in Sides)
                    Flat(k, "RealYellow", d + s * 1.9f - 0.07f, d + s * 1.9f + 0.07f, hall.yMin - Out - 12, hall.yMin - Out - 0.5f, -0.008f, -0.002f, 0);
            for (int i = 0; i < 8; i++)
            {
                float x = EntryX - 1.4f + i * 0.4f;
                Flat(k, "RealPaintWhite", x - 0.12f, x + 0.12f, hall.yMin - Out - 8, hall.yMin - Out - 4.5f, -0.008f, -0.002f, 0);
            }
            // Setas e grelhas de escoamento.
            foreach (float d in Doors) Flat(k, "RealBitDark", d - 2.2f, d + 2.2f, hall.yMin - Out - 0.45f, hall.yMin - Out - 0.25f, -0.008f, 0.0f, 0.01f);
        }

        void Green(Link k)
        {
            // Sebes nos canteiros.
            Hedge(k, new Vector3(hall.xMin - Out - 1.0f, 0, hall.yMin + 2.6f), new Vector3(hall.xMin - Out - 1.0f, 0, hall.yMax - 2.6f), 0.55f);
            Hedge(k, new Vector3(hall.xMin + 2.6f, 0, hall.yMax + Out + 1.0f), new Vector3(hall.xMax - 2.6f, 0, hall.yMax + Out + 1.0f), 0.55f);
            float fz = hall.yMin - Out - 0.9f;
            Hedge(k, new Vector3(hall.xMin + 1.5f, 0, fz), new Vector3(EntryX - 2.1f, 0, fz), 0.5f);
            Hedge(k, new Vector3(EntryX + 2.1f, 0, fz), new Vector3(Doors[0] - DoorW / 2 - 1.7f, 0, fz), 0.5f);
            Hedge(k, new Vector3(Doors[1] + DoorW / 2 + 1.7f, 0, fz), new Vector3(hall.xMax - 1.5f, 0, fz), 0.5f);
            // Arbustos soltos nas ilhas do estacionamento e na relva à volta do alcatrão.
            float px = hall.xMin - Out - 4.9f;
            foreach (float z in new[] { hall.yMin + 4 - 1.6f, hall.yMin + 30 + 1.6f })
                for (int i = -1; i <= 1; i++) Bush(k, i == 0 ? "RealBushLight" : "RealBush", new Vector3(px + i * 1.5f, 0.05f, z + (i == 0 ? 0.3f : -0.2f)), 0.6f + 0.1f * i * i);
            float x0 = hall.xMin - Yard, x1 = hall.xMax + Yard, z0 = hall.yMin - Yard, z1 = hall.yMax + Yard;
            int seed = 0;
            for (float x = x0 - 2; x < x1 + 2; x += 3.1f)
                foreach (float z in new[] { z0 - 1.6f, z1 + 1.6f })
                {
                    float j = Hash(seed++, 7, 11);
                    if (j < 0.35f) continue;
                    Bush(k, j > 0.7f ? "RealBushLight" : "RealBush", new Vector3(x + j, 0, z + (j - 0.5f)), 0.5f + j * 0.5f);
                }
            for (float z = z0 + 1; z < z1; z += 3.4f)
                foreach (float x in new[] { x0 - 1.6f, x1 + 1.6f })
                {
                    float j = Hash(seed++, 13, 11);
                    if (j < 0.35f) continue;
                    Bush(k, j > 0.7f ? "RealBushLight" : "RealBush", new Vector3(x + (j - 0.5f), 0, z + j), 0.5f + j * 0.5f);
                }
        }

        /// <summary>Candeeiros altos à volta do pátio, com o braço virado para o edifício.</summary>
        void Lamps(Link k)
        {
            var at = new List<(Vector3 p, Vector3 to)>();
            float x0 = hall.xMin - Yard + 1, x1 = hall.xMax + Yard - 1, z0 = hall.yMin - Yard + 1, z1 = hall.yMax + Yard - 1;
            for (int i = 0; i < 4; i++) at.Add((new Vector3(Mathf.Lerp(x0 + 4, x1 - 4, i / 3f), 0, z0), Z));
            for (int i = 0; i < 3; i++) at.Add((new Vector3(x0, 0, Mathf.Lerp(z0 + 8, z1 - 6, i / 2f)), X));
            foreach (var (p, to) in at)
            {
                Box(k, "RealWallConcrete", p + Y * 0.15f, 0.5f, 0.3f, 0.5f, 0.03f);
                k.On("RealGalva", p + Y * 0.3f, X, Z, Y).Turn(12, (0, 0.09f), (7.2f, 0.055f), (7.2f, 0));
                Rod(k, "RealGalva", p + Y * 7.0f, p + Y * 7.35f + to * 1.4f, 0.04f);
                var head = p + Y * 7.32f + to * 1.6f;
                k.On("RealGalva", head, Vector3.Cross(Y, to), Y, to).Plate(Mold.Rect(0.32f, 0.1f, 0.03f), -0.35f, 0.35f, 0.02f);
                k.On("RealLens", head - Y * 0.052f, Vector3.Cross(Y, to), Y, to).Plate(Mold.Rect(0.26f, 0.008f, 0.01f), -0.3f, 0.3f, 0.003f);
            }
        }

        // ---------- O edifício ----------

        /// <summary>Uma parede de fora: o origem num canto, A ao comprido, N para fora.</summary>
        void Side(Link k, Vector3 o, Vector3 A, Vector3 N, float length, bool front)
        {
            Mold On(string m, Vector3 c) => k.On(m, c, A, Y, N);
            void Slab(string m, float s0, float s1, float y0, float y1, float n0, float n1, float r = 0.004f) =>
                On(m, o).Plate(new[] { new Vector2(s0, y0), new Vector2(s1, y0), new Vector2(s1, y1), new Vector2(s0, y1) }, n0, n1, r, 0.4f);
            float s0 = -Out, s1 = length + Out;
            // Muro de betão em baixo, e a chapa por cima, com a faixa de janelas altas.
            Slab("RealWallConcrete", s0, s1, 0, Plinth, In, Out + 0.04f, 0.01f);
            Slab("RealFrame", s0, s1, Plinth, Plinth + 0.04f, In, Out + 0.06f);
            var gaps = new List<(float a, float b, float top)>();
            if (front)
            {
                foreach (float d in Doors) gaps.Add((d - hall.xMin - DoorW / 2, d - hall.xMin + DoorW / 2, DoorH));
                gaps.Add((EntryX - hall.xMin - 0.8f, EntryX - hall.xMin + 0.8f, 2.4f));
            }
            const float win0 = 5.6f, win1 = 6.3f;
            // Chapa: de Plinth a win0, partida à volta dos portões, e de win1 até cima.
            float s = s0;
            gaps.Sort((p, q) => p.a.CompareTo(q.a));
            foreach (var g in gaps)
            {
                Slab("RealWallRib", s, g.a, Plinth + 0.04f, win0, In, Out);
                Slab("RealWallRib", g.a, g.b, g.top, win0, In, Out);
                s = g.b;
            }
            Slab("RealWallRib", s, s1, Plinth + 0.04f, win0, In, Out);
            Slab("RealWallRib", s0, s1, win1, High, In, Out);
            // Janelas: vidro recolhido e caixilho em cima e em baixo, com montantes.
            Slab("Glass", s0, s1, win0, win1, In, Out - 0.04f, 0);
            Slab("RealFrame", s0, s1, win0 - 0.04f, win0, In, Out + 0.03f);
            Slab("RealFrame", s0, s1, win1, win1 + 0.04f, In, Out + 0.03f);
            for (float m = 1.2f; m < length; m += 1.2f) Slab("RealFrame", m - 0.025f, m + 0.025f, win0, win1, In, Out - 0.02f);
            // Pilares claros de 4,8 em 4,8 m, os cantos e o remate de cima.
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / 4.8f));
            for (int i = 0; i <= bays; i++)
            {
                float a = length * i / bays;
                if (gaps.Exists(g => a > g.a - 0.2f && a < g.b + 0.2f)) continue;
                Slab("RealGalva", a - 0.12f, a + 0.12f, Plinth + 0.04f, High, Out, Out + 0.07f);
            }
            Slab("RealFrame", s0 - 0.05f, s1 + 0.05f, High, High + 0.12f, In, Out + 0.08f);
            // Tubos de queda, de três em três pilares.
            for (int i = 1; i < bays; i += 3)
            {
                float a = length * i / bays + 0.35f;
                if (gaps.Exists(g => a > g.a - 0.4f && a < g.b + 0.4f)) continue;
                var p = o + A * a + N * (Out + 0.12f);
                Rod(k, "RealFrame", p + Y * 0.1f, p + Y * (High - 0.1f), 0.05f);
                Rod(k, "RealFrame", p + Y * (High - 0.1f), p + Y * (High + 0.05f) - N * 0.15f, 0.05f);
            }
            if (!front) return;
            foreach (float d in Doors) Door(k, o, A, N, d - hall.xMin);
            Entry(k, o, A, N, EntryX - hall.xMin);
        }

        /// <summary>Portão seccionado fechado, com aro, batentes pretos e dois pilaretes amarelos e pretos.</summary>
        static void Door(Link k, Vector3 o, Vector3 A, Vector3 N, float at)
        {
            Mold On(string m) => k.On(m, o, A, Y, N);
            void Slab(string m, float s0, float s1, float y0, float y1, float n0, float n1, float r = 0.004f) =>
                On(m).Plate(new[] { new Vector2(s0, y0), new Vector2(s1, y0), new Vector2(s1, y1), new Vector2(s0, y1) }, n0, n1, r, 0.4f);
            float a = at - DoorW / 2, b = at + DoorW / 2;
            Slab("RealGalva", a, b, 0, DoorH, In, Out - 0.06f, 0.002f);
            for (float y = 0.55f; y < DoorH; y += 0.55f) Slab("RealFrame", a, b, y - 0.012f, y + 0.012f, Out - 0.06f, Out - 0.045f, 0.002f);
            Slab("RealPaintWhite", a + 0.3f, b - 0.3f, 2.35f, 2.75f, Out - 0.06f, Out - 0.05f, 0.002f);
            Slab("RealLens", a + 0.5f, b - 0.5f, 2.42f, 2.68f, Out - 0.05f, Out - 0.04f, 0.002f);
            foreach (int s in Sides)
            {
                float e = s < 0 ? a : b;
                Slab("RealFrame", e - 0.1f, e + 0.1f, 0, DoorH + 0.1f, In, Out + 0.06f);
                Slab("RealRubber", at + s * 1.2f - 0.13f, at + s * 1.2f + 0.13f, 0.75f, 1.25f, Out + 0.04f, Out + 0.2f, 0.02f);
                var p = o + A * (e + s * 0.45f) + N * (Out + 0.6f);
                for (int i = 0; i < 4; i++)
                    k.On(i % 2 == 0 ? "RealYellow" : "RealBlack", p + Y * i * 0.25f, X, Z, Y).Turn(16, (0, 0.08f), (0.25f, 0.08f), (0.25f, 0));
                k.On("RealYellow", p + Y, X, Z, Y).Turn(16, (0, 0.08f), (0.03f, 0.06f), (0.04f, 0));
            }
            Slab("RealFrame", a - 0.1f, b + 0.1f, DoorH, DoorH + 0.12f, In, Out + 0.06f);
            // Luz por cima do portão.
            var l = o + A * at + Y * (DoorH + 0.45f) + N * Out;
            k.On("RealFrame", l, A, Y, N).Plate(Mold.Rect(0.3f, 0.16f, 0.02f), 0, 0.14f, 0.01f);
            k.On("RealLens", l + N * 0.14f, A, Y, N).Plate(Mold.Rect(0.24f, 0.1f, 0.02f), 0, 0.01f, 0.004f);
        }

        /// <summary>Porta de vidro de duas folhas, pala por cima e a placa da fábrica em branco.</summary>
        static void Entry(Link k, Vector3 o, Vector3 A, Vector3 N, float at)
        {
            Mold On(string m) => k.On(m, o, A, Y, N);
            void Slab(string m, float s0, float s1, float y0, float y1, float n0, float n1, float r = 0.004f) =>
                On(m).Plate(new[] { new Vector2(s0, y0), new Vector2(s1, y0), new Vector2(s1, y1), new Vector2(s0, y1) }, n0, n1, r, 0.4f);
            Slab("Glass", at - 0.8f, at + 0.8f, 0, 2.4f, In, Out - 0.1f, 0);
            foreach (float s in new[] { -0.8f, 0, 0.8f }) Slab("RealAlu", at + s - 0.035f, at + s + 0.035f, 0, 2.4f, In, Out - 0.04f, 0.002f);
            Slab("RealAlu", at - 0.8f, at + 0.8f, 2.4f, 2.48f, In, Out - 0.04f, 0.002f);
            Slab("RealAlu", at - 0.8f, at + 0.8f, 0, 0.1f, In, Out - 0.04f, 0.002f);
            foreach (int s in Sides) Slab("RealInox", at + s * 0.1f - 0.012f, at + s * 0.1f + 0.012f, 0.9f, 1.4f, Out - 0.1f, Out - 0.02f, 0.006f);
            // Pala de chapa com dois tirantes.
            Slab("RealFrame", at - 1.5f, at + 1.5f, 2.75f, 2.9f, Out, Out + 1.6f, 0.01f);
            foreach (int s in Sides) Rod(k, "RealInox", o + A * (at + s * 1.3f) + Y * 3.9f + N * Out, o + A * (at + s * 1.3f) + Y * 2.9f + N * (Out + 1.5f), 0.015f, 8);
            Slab("RealPaintWhite", at - 1.8f, at + 1.8f, 3.4f, 4.1f, Out, Out + 0.05f, 0.01f);
            Slab("RealFrame", at - 1.8f, at + 1.8f, 3.4f, 3.46f, Out + 0.05f, Out + 0.06f, 0.002f);
            // Tapete à porta e um extintor numa caixa vermelha.
            Slab("RealVinyl", at - 0.9f, at + 0.9f, -0.006f, 0.004f, Out, Out + 1.2f, 0.004f);
            Slab("RealRed", at + 1.7f, at + 2.15f, 1.0f, 1.75f, Out, Out + 0.22f, 0.01f);
            Slab("RealLens", at + 1.75f, at + 2.1f, 1.08f, 1.68f, Out + 0.22f, Out + 0.225f, 0.002f);
        }

        void Walls(Link k)
        {
            float w = hall.width, d = hall.height;
            Side(k, new Vector3(hall.xMin, 0, hall.yMin), X, -Z, w, true);
            Side(k, new Vector3(hall.xMax, 0, hall.yMin), Z, X, d, false);
            Side(k, new Vector3(hall.xMax, 0, hall.yMax), -X, Z, w, false);
            Side(k, new Vector3(hall.xMin, 0, hall.yMax), -Z, -X, d, false);
        }

        /// <summary>Telhado de chapa com platibanda, três máquinas do ar, chaminés de ventilação e painéis solares.</summary>
        void Roof(Link k)
        {
            float x0 = hall.xMin - Out, x1 = hall.xMax + Out, z0 = hall.yMin - Out, z1 = hall.yMax + Out;
            Flat(k, "RealGalva", x0, x1, z0, z1, High - 0.5f, High - 0.38f, 0.02f);
            // Platibanda por dentro.
            foreach (int s in Sides)
            {
                Flat(k, "RealWallRib", x0, x1, (s < 0 ? z0 + 0.06f : z1 - 0.12f), (s < 0 ? z0 + 0.12f : z1 - 0.06f), High - 0.38f, High, 0);
                Flat(k, "RealWallRib", (s < 0 ? x0 + 0.06f : x1 - 0.12f), (s < 0 ? x0 + 0.12f : x1 - 0.06f), z0, z1, High - 0.38f, High, 0);
            }
            // Nervuras da chapa do telhado.
            for (float x = x0 + 0.5f; x < x1; x += 1.0f) Flat(k, "RealGalva", x - 0.03f, x + 0.03f, z0 + 0.2f, z1 - 0.2f, High - 0.38f, High - 0.33f, 0.01f);
            float top = High - 0.38f;
            // Máquinas do ar.
            foreach (var c in new[] { new Vector2(hall.xMin + 6, hall.yMax - 6), new Vector2(hall.xMin + 13, hall.yMax - 6), new Vector2(hall.xMax - 5, hall.yMin + 9) })
            {
                var p = new Vector3(c.x, top, c.y);
                Box(k, "RealWallConcrete", p + Y * 0.1f, 2.6f, 0.2f, 1.6f, 0.02f);
                Box(k, "RealGalva", p + Y * 0.75f, 2.3f, 1.1f, 1.3f, 0.03f);
                foreach (int s in Sides)
                {
                    k.On("RealBitDark", p + new Vector3(s * 0.55f, 1.305f, 0), X, Z, Y).Turn(20, (0, 0.42f), (0.005f, 0.42f), (0.005f, 0));
                    k.On("RealGalva", p + new Vector3(s * 0.55f, 1.3f, 0), X, Z, Y).Turn(20, (0, 0.47f), (0.04f, 0.47f), (0.04f, 0.42f), (0, 0.42f));
                    Rod(k, "RealGalva", p + new Vector3(s * 0.55f, 1.33f, -0.42f), p + new Vector3(s * 0.55f, 1.33f, 0.42f), 0.012f, 6);
                }
                Box(k, "RealGalva", p + new Vector3(-0.8f, 0.35f, 0.9f), 0.5f, 0.5f, 0.6f, 0.02f);
            }
            // Chaminés de ventilação.
            for (int i = 0; i < 6; i++)
            {
                var p = new Vector3(hall.xMin + 4 + i * 4.2f, top, hall.center.y + (i % 2 == 0 ? 2 : -3));
                k.On("RealGalva", p, X, Z, Y).Turn(16, (0, 0.2f), (0.8f, 0.18f), (0.8f, 0.3f), (0.95f, 0.32f), (1.05f, 0.05f), (1.05f, 0));
            }
            // Painéis solares em filas, inclinados para a frente.
            var tilt = Quaternion.Euler(-15, 0, 0);
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 9; c++)
                {
                    var p = new Vector3(hall.xMin + 3 + c * 2.25f, top + 0.45f, hall.yMin + 3 + r * 2.6f);
                    k.On("RealBitDark", p, X, tilt * Z, tilt * Y).Plate(Mold.Rect(2.1f, 1.1f, 0.01f), -0.02f, 0.02f, 0.005f);
                    k.On("RealAlu", p - tilt * Y * 0.022f, X, tilt * Z, tilt * Y).Plate(Mold.Rect(2.14f, 1.14f, 0.012f), -0.012f, 0, 0.004f);
                    foreach (int s in Sides) Rod(k, "RealAlu", p + new Vector3(s * 0.9f, -0.45f, -0.25f), p + new Vector3(s * 0.9f, -0.05f, -0.25f), 0.02f, 6);
                }
        }

        // ---------- A cada instante ----------

        /// <summary>Antes de a câmara andar: a distância a que estava.</summary>
        public void Before(CameraRig rig) => before = rig.Seen.dist;

        /// <summary>
        /// Depois de a câmara andar. A roda leva até Far, para lá do costume; o edifício fecha-se de longe e abre de perto, e
        /// nunca se fecha com quem anda a pé ou conduz.
        /// </summary>
        public void After(CameraRig rig, bool roaming, bool pointerFree)
        {
            if (roaming && pointerFree && Mouse.current != null)
            {
                float wheel = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 20) wheel /= 120;
                if (wheel != 0)
                {
                    float want = before * Mathf.Pow(0.86f, Mathf.Clamp(wheel, -4, 4));
                    if (want > 34 || before > 34.01f) Away(rig, Mathf.Clamp(want, 34, Far));
                }
            }
            bool seen = roaming && rig.Seen.dist > Show;
            if (seen != shell.gameObject.activeSelf) shell.gameObject.SetActive(seen);
            if (seen != far)
            {
                far = seen;
                if (far) rig.cam.farClipPlane = Mathf.Max(rig.cam.farClipPlane, 400);
            }
        }

        /// <summary>Põe a câmara a uma distância, mantendo o sítio para onde olha e o ângulo.</summary>
        public static void Away(CameraRig rig, float dist)
        {
            var e = rig.cam.transform.eulerAngles;
            rig.ShowFrom(rig.Seen.pivot, dist, e.y, e.x > 180 ? e.x - 360 : e.x);
        }
    }
}
