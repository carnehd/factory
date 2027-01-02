using System;
using System.Collections.Generic;
using UnityEngine;
using static Factory.RealFit;
using Link = Factory.RealSaw.Link;
using On = Factory.RealGrab.On;

namespace Factory
{
    /// <summary>
    /// O teto da fábrica, em módulos que se repetem: chapa ondulada com faixas translúcidas, madres, treliças, lâmpadas compridas em calha,
    /// condutas de insuflação e de extração de ar, extratores, tubos em suportes, calha de cabos e a rede de incêndio. O zero de cada módulo
    /// é o meio dele, na face de baixo da chapa. Quem os põe é o Overhead.
    /// </summary>
    public static class RealRoof
    {
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        /// <summary>Medidas do módulo: de treliça a treliça, e a fundura em que se repetem os serviços.</summary>
        public const float Bay = 4.8f, Deep = 7.2f, Least = 6.6f;
        /// <summary>Alturas a contar da chapa: fundo das madres, meio dos dois banzos da treliça, lâmpadas, condutas e suporte dos tubos.</summary>
        const float Purlin = 0.16f, Upper = -0.24f, Lower = -1.35f, Lamp = -1.62f, Duct = -1.95f, Rack = -1.64f;
        const float Big = 0.36f, LampZ = 1.65f, RackZ = 2.75f, WetZ = -2.95f;
        const string Steel = "RealCabinet", Tin = "Chapa do teto", Rib = "Chapa do teto, nervura", Zinc = "Galvanizado";

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // ---------- Materiais e malhas ----------

        static readonly Dictionary<string, Material> skins = new Dictionary<string, Material>();
        static Material Skin(string name)
        {
            if (skins.TryGetValue(name, out var m) && m) return m;
            Material Glow(Color c)
            {
                var g = Mats.Copy("Glow");
                g.SetTexture("_BaseMap", null);
                g.SetTexture("_EmissionMap", null);
                g.SetColor("_BaseColor", Color.black);
                g.SetColor("_EmissionColor", c);
                return g;
            }
            switch (name)
            {
                // Parte da claridade da chapa é dela própria: o escuro dos cantos do jogo é forte, e deixava as nervuras pretas.
                case Tin: m = Sheeting(0.5f, 0.42f); break;
                case Rib: m = Sheeting(0.42f, 0.27f); break;
                // O galvanizado das máquinas reflete a sala; aqui em cima refletia o chão e ficava cinzento-escuro.
                case Zinc:
                    m = Mats.Copy("RealGalva");
                    m.SetFloat("_Metallic", 0.35f);
                    m.SetFloat("_Smoothness", 0.5f);
                    m.SetColor("_BaseColor", new Color(0.8f, 0.82f, 0.84f));
                    break;
                // A faixa translúcida é da mesma chapa: as nervuras, de lado, deixam passar menos luz.
                case "Claridade": m = Glow(new Color(0.9f, 0.96f, 1) * 1.45f); break;
                case "Claridade, nervura": m = Glow(new Color(0.84f, 0.92f, 1) * 0.95f); break;
                case "Lâmpada": m = Glow(new Color(0.96f, 0.98f, 1) * 2.2f); break;
                default: return Mats.Sample(name);
            }
            m.name = name;
            return skins[name] = m;
        }

        static Material Sheeting(float paint, float shine)
        {
            var m = Mats.Copy("Glow");
            foreach (string map in new[] { "_BaseMap", "_EmissionMap" }) { m.SetTexture(map, Stains); m.SetTextureScale(map, Vector2.one / 4); }
            m.SetColor("_BaseColor", new Color(0.93f, 0.95f, 0.96f) * paint);
            m.SetColor("_EmissionColor", new Color(0.95f, 0.975f, 1) * shine);
            m.SetFloat("_Smoothness", 0.35f);
            return m;
        }

        static Texture2D stains;
        /// <summary>Chapa lacada com pó, escorridos ao comprido e pintas de ferrugem, feita por código. Repete-se de quatro em quatro metros.</summary>
        static Texture2D Stains
        {
            get
            {
                if (stains) return stains;
                const int n = 512;
                float Wave(float x, float y, int cells, int seed)
                {
                    float u = x * cells, v = y * cells;
                    int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
                    float a = Mathf.SmoothStep(0, 1, u - i), b = Mathf.SmoothStep(0, 1, v - j);
                    float D(int p, int q) => Dice((p % cells + cells) % cells, (q % cells + cells) % cells, seed);
                    return Mathf.Lerp(Mathf.Lerp(D(i, j), D(i + 1, j), a), Mathf.Lerp(D(i, j + 1), D(i + 1, j + 1), a), b);
                }
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                        float cloud = Wave(u, v, 5, 1) * 0.5f + Wave(u, v, 13, 2) * 0.3f + Wave(u, v, 41, 3) * 0.2f;
                        float streak = Mathf.Pow(Wave(u, v * 0.125f, 96, 4) * 0.6f + Wave(u, v, 7, 5) * 0.4f, 3);
                        float rust = Mathf.Clamp01((Wave(u, v, 60, 6) * Wave(u, v, 11, 7) - 0.72f) * 6);
                        float l = 1 - 0.16f * cloud - 0.22f * streak + 0.04f * Dice(x, y, 8);
                        var c = Color.Lerp(new Color(l, l * 0.995f, l * 0.98f), new Color(0.5f, 0.34f, 0.2f), rust * 0.55f);
                        px[y * n + x] = c;
                    }
                stains = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Chapa do teto", anisoLevel = 8 };
                stains.SetPixels32(px);
                stains.Apply(true, true);
                return stains;
            }
        }

        /// <summary>Uma malha de perto e outra leve, para ao longe, com os materiais delas.</summary>
        public sealed class Model
        {
            internal Mesh near, far;
            internal Material[] nearMats, farMats;
            public int Near => Count(near);
            public int Far => Count(far);
            static int Count(Mesh m) { int n = 0; for (int i = 0; m && i < m.subMeshCount; i++) n += (int)m.GetIndexCount(i) / 3; return n; }
        }
        static readonly Dictionary<string, Model> made = new Dictionary<string, Model>();
        public static IEnumerable<(string name, Model model)> Made() { foreach (var p in made) yield return (p.Key, p.Value); }

        static Model Get(string name, Action<On> make)
        {
            if (made.TryGetValue(name, out var m) && m.near) return m;
            m = new Model();
            m.near = Cast(name, make, false, out m.nearMats);
            m.far = Cast(name, make, true, out m.farMats);
            return made[name] = m;
        }

        static Mesh Cast(string name, Action<On> make, bool rough, out Material[] mats)
        {
            var link = new Link();
            Mold.Rough = rough;
            try { make(link.On); } finally { Mold.Rough = false; }
            var skin = new List<Material>();
            var bits = new List<CombineInstance>();
            long points = 0;
            foreach (var p in link.Molds)
            {
                if (p.Value.Triangles == 0) continue;
                var one = p.Value.Mesh(name);
                points += one.vertexCount;
                skin.Add(Skin(p.Key));
                bits.Add(new CombineInstance { mesh = one });
            }
            mats = skin.ToArray();
            var mesh = new Mesh { name = name };
            if (points > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.CombineMeshes(bits.ToArray(), false, false);
            foreach (var b in bits) UnityEngine.Object.Destroy(b.mesh);
            Kit.Share(mesh);
            return mesh;
        }

        // ---------- Peças soltas ----------

        static void Face(Mold m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            Vector2 At(Vector3 p) => new Vector2(p.x + p.y * 0.7f, p.z + p.y * 0.7f);
            int i = m.Put(a, n, At(a));
            m.Put(b, n, At(b));
            m.Put(c, n, At(c));
            m.Put(d, n, At(d));
            m.Quad(i, i + 1, i + 2, i + 3);
        }

        /// <summary>Chapa de nervuras vista de baixo: along é para onde elas correm e side para onde se repetem.</summary>
        static void Sheet(On k, string flat, string rib, Vector3 o, Vector3 side, Vector3 along, Vector3 inward, float wide, float length, float pitch, float rise)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(wide / pitch));
            float p = wide / n;
            for (int i = 0; i < n; i++)
            {
                Vector3 At(float s, float up, float l) => o + side * (p * (i + s)) - inward * up + along * l;
                void Run(string mat, float s0, float u0, float s1, float u1)
                {
                    Vector3 across = side * (p * (s1 - s0)) - inward * (u1 - u0), normal = Vector3.Cross(across, along).normalized;
                    if (Vector3.Dot(normal, inward) < 0) normal = -normal;
                    Face(k(mat, default, X, Y, Z), At(s0, u0, 0), At(s1, u1, 0), At(s1, u1, length), At(s0, u0, length), normal);
                }
                Run(flat, 0, 0, 0.56f, 0);
                Run(rib, 0.56f, 0, 0.66f, rise);
                Run(flat, 0.66f, rise, 0.9f, rise);
                Run(rib, 0.9f, rise, 1, 0);
            }
        }

        /// <summary>Viga em H de a até b.</summary>
        static void Beam(On k, string m, Vector3 a, Vector3 b, float high, float wide, float thick = 0.012f)
        {
            Vector3 d = (b - a).normalized, up = Mathf.Abs(d.y) > 0.9f ? Z : Vector3.ProjectOnPlane(Y, d).normalized;
            foreach (int s in Sides) { Vector3 o = up * (s * (high - thick) / 2); At(k, m, a + o, d, up).Plate(Mold.Rect(wide, thick, 0), 0, (b - a).magnitude, 0, 0.3f); }
            At(k, m, a, d, up).Plate(Mold.Rect(thick * 0.75f, high - thick * 2, 0), 0, (b - a).magnitude);
        }

        /// <summary>Varão roscado de um suporte até às madres, com a porca.</summary>
        static void Hang(On k, float x, float z, float low, float high = -Purlin)
        {
            k(Zinc, V(x, low, z), X, -Z, Y).Turn(Mold.Rough ? 12 : 8, (0, 0.006f), (high - low, 0.006f));
            if (Mold.Rough) return;
            k("RealBolt", V(x, low, z), X, -Z, Y).Nut(-0.012f, 0.022f, 0.012f);
            Box(k, Zinc, V(x, high - 0.004f, z), 0.07f, 0.008f, 0.05f, 0);
        }

        /// <summary>Tubo direito ao longo de x, com uma cinta de cor e uma união em cada módulo.</summary>
        static void Line(On k, string mat, float y, float z, float r, string band = null, bool flange = false)
        {
            k(mat, V(-Bay / 2, y, z), Z, Y, X).Turn(16, (0, r), (Bay, r));
            if (Mold.Rough) return;
            if (band != null) k(band, V(0.7f, y, z), Z, Y, X).Turn(16, (0, r), (0, r + 0.0015f), (0.12f, r + 0.0015f), (0.12f, r));
            if (!flange) { k(mat, V(-Bay / 2 + 0.3f, y, z), Z, Y, X).Turn(16, (0, r), (0.004f, r * 1.22f), (0.08f, r * 1.22f), (0.084f, r)); return; }
            foreach (int s in Sides) k(mat, V(-Bay / 2 + 0.34f + s * 0.012f, y, z), Z, Y, X * s).Turn(18, (-0.0115f, r), (-0.0115f, r + 0.045f), (0.006f, r + 0.045f), (0.008f, r));
            k("RealBolt", V(-Bay / 2 + 0.36f, y, z), Z, Y, X).Bolts(6, r + 0.028f, 0, 0.018f);
        }

        // ---------- Estrutura ----------

        /// <summary>A chapa e as madres de um módulo. Com o extrator não há faixa translúcida.</summary>
        internal static Model Deck(bool fan) => Get(fan ? "Teto, chapa com extrator" : "Teto, chapa", k =>
        {
            const float day = 2.4f, half = Bay / 2, long_ = Deep / 2, pitch = 0.3f, rise = 0.045f;
            void Tile(string a, string b, float x0, float x1, float z0, float z1) => Sheet(k, a, b, V(x0, 0, z0), X, Z, -Y, x1 - x0, z1 - z0, pitch, rise);
            if (fan) Tile(Tin, Rib, -half, half, -long_, long_);
            else
            {
                Tile(Tin, Rib, -half, -0.6f, -long_, long_);
                Tile(Tin, Rib, 0.6f, half, -long_, long_);
                Tile(Tin, Rib, -0.6f, 0.6f, -long_, -day);
                Tile(Tin, Rib, -0.6f, 0.6f, day, long_);
                Tile("Claridade", "Claridade, nervura", -0.6f, 0.6f, -day, day);
            }
            for (int i = 0; i < 6; i++)
            {
                float z = -3 + i * 1.2f;
                // Madre em Z, de chapa galvanizada dobrada.
                Box(k, Zinc, V(0, -Purlin / 2, z), Bay, Purlin, 0.004f, 0);
                Box(k, Zinc, V(0, -0.003f, z + 0.03f), Bay, 0.004f, 0.06f, 0);
                Box(k, Zinc, V(0, -Purlin + 0.002f, z - 0.03f), Bay, 0.004f, 0.06f, 0);
                if (Mold.Rough) continue;
                Box(k, Zinc, V(0, -Purlin + 0.012f, z - 0.058f), Bay, 0.02f, 0.004f, 0);
                foreach (int s in Sides) Box(k, Steel, V(s * (half - 0.05f), -Purlin / 2 - 0.01f, z + 0.012f), 0.09f, 0.14f, 0.01f, 0);
            }
            // Tirantes entre as madres, para não tombarem.
            foreach (float x in new[] { -1.2f, 1.2f }) if (!Mold.Rough) Rod(k, Zinc, V(x, -0.11f, -3), V(x, -0.11f, 3), 0.007f, 6);
        });

        /// <summary>Um tramo de treliça ao longo de z, no meio de x.</summary>
        internal static Model Truss() => Get("Teto, treliça", k =>
        {
            const float half = Deep / 2, step = Deep / 3;
            Beam(k, Steel, V(0, Upper, -half), V(0, Upper, half), 0.16f, 0.16f);
            Beam(k, Steel, V(0, Lower, -half), V(0, Lower, half), 0.14f, 0.14f);
            float a = Upper - 0.08f, b = Lower + 0.07f;
            for (int i = 0; i < 3; i++)
            {
                float z = -half + i * step;
                Bar(k, Steel, V(0, b, z), V(0, a, z), 0.07f, 0.07f, 0.004f);
                Bar(k, Steel, V(0, a, z + 0.06f), V(0, b, z + step / 2 - 0.05f), 0.08f, 0.08f, 0.004f);
                Bar(k, Steel, V(0, b, z + step / 2 + 0.05f), V(0, a, z + step - 0.06f), 0.08f, 0.08f, 0.004f);
                if (Mold.Rough) continue;
                // Chapas de nó, com os parafusos.
                foreach (var (y, at, high) in new[] { (a - 0.07f, z, 0.17f), (b + 0.07f, z + step / 2, 0.17f), (b + 0.05f, z, 0.12f) })
                    foreach (int s in Sides)
                    {
                        float w = high > 0.15f ? 0.4f : 0.18f;
                        k(Steel, V(s * 0.046f, y, at), Z * s, Y, X * s).Plate(Mold.Rect(w, high, 0.02f, 1), -0.004f, 0.004f, 0.001f, 0.4f);
                        for (int j = -1; j <= 1; j++) k("RealBolt", V(s * 0.05f, y, at + j * w * 0.36f), Z * s, Y, X * s).Nut(0, 0.024f, 0.011f);
                    }
            }
        });

        /// <summary>Pilar curto do topo da parede à treliça, e a esquadra que a segura. O zero é em cima; low é o topo da parede.</summary>
        internal static Model Stub(float low) => Get($"Teto, pilar {low:0.00}", k =>
        {
            Beam(k, Steel, V(0, low - 0.1f, 0), V(0, -0.2f, 0), 0.2f, 0.2f);
            Box(k, Steel, V(0, Lower - 0.09f, 0), 0.26f, 0.02f, 0.26f);
            Box(k, Steel, V(0, -0.19f, 0), 0.26f, 0.02f, 0.26f);
        });

        /// <summary>Cruz de contraventamento, no plano da cobertura.</summary>
        internal static Model Brace() => Get("Teto, cruz", k =>
        {
            const float y = -Purlin - 0.05f, w = Bay / 2 - 0.12f, l = Deep / 2 - 0.1f;
            Rod(k, Zinc, V(-w, y, -l), V(w, y, l), 0.011f, 8);
            Rod(k, Zinc, V(-w, y - 0.024f, l), V(w, y - 0.024f, -l), 0.011f, 8);
            if (Mold.Rough) return;
            k(Zinc, V(0, y - 0.012f, 0), X, Z, -Y).Turn(20, (-0.004f, 0), (-0.004f, 0.09f), (0.004f, 0.09f), (0.004f, 0));
            foreach (int s in Sides) foreach (int e in Sides)
            {
                // Esticador perto de cada ponta.
                Vector3 to = V(s * w, y, e * l), dir = to.normalized;
                dir.y = 0;
                Rod(k, "RealBolt", V(to.x, s == e ? y : y - 0.024f, to.z) - dir * 0.75f, V(to.x, s == e ? y : y - 0.024f, to.z) - dir * 0.5f, 0.02f, 8);
            }
        });

        // ---------- Extrator ----------

        /// <summary>Extrator de cobertura entre duas madres: caixa, boca redonda, grelha e motor. A hélice é à parte, para rodar.</summary>
        internal static Model Fan() => Get("Teto, extrator", k =>
        {
            const float r = 0.47f, low = -Purlin - 0.02f;
            Box(k, Zinc, V(0, low / 2, 0), 1.16f, -low, 1.12f, 0.004f);
            // Boca com a borda enrolada, e o escuro lá dentro.
            k(Zinc, V(0, low, 0), X, Z, -Y).Turn(36, (-0.004f, r + 0.07f), (0.02f, r + 0.045f), (0.045f, r + 0.018f), (0.05f, r), (0.04f, r - 0.016f), (0.002f, r - 0.03f));
            k("RealBlack", V(0, low - 0.001f, 0), X, Z, -Y).Turn(36, (0, 0), (0.001f, r));
            if (Mold.Rough) return;
            for (int i = 1; i <= 7; i++) Ring(k, "RealBolt", low - 0.088f, r * i / 7.2f, 0.0028f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 d = Quaternion.Euler(0, i * 60, 0) * X;
                Rod(k, "RealBolt", V(0, low - 0.094f, 0) - d * (r + 0.03f), V(0, low - 0.094f, 0) + d * (r + 0.03f), 0.005f, 6);
            }
            k("RealMotorBlue", V(0, low - 0.03f, 0), X, Z, -Y).Turn(24, (0, 0.085f), (0.045f, 0.085f), (0.055f, 0.07f), (0.056f, 0));
            foreach (int a in Sides) foreach (int b in Sides) k("RealBolt", V(a * 0.52f, low, b * 0.5f), X, Z, -Y).Nut(0, 0.022f, 0.012f);
        });

        static void Ring(On k, string mat, float y, float r, float thin)
        {
            var row = new (float, float)[5];
            for (int i = 0; i < 5; i++) { float a = i * Mathf.PI / 2; row[i] = (Mathf.Sin(a) * thin, r - Mathf.Cos(a) * thin); }
            // Torneado em dois bocados, porque o z tem sempre de crescer.
            k(mat, V(0, y, 0), X, Z, -Y).Turn(36, (-thin, r), (0, r + thin), (thin, r));
            k(mat, V(0, y, 0), X, Z, -Y).Turn(36, (-thin, r), (0, r - thin), (thin, r));
        }

        /// <summary>O extrator fica no vão entre o tubo de incêndio e as lâmpadas.</summary>
        internal const float FanZ = -2.4f;
        internal const float BladeY = -Purlin - 0.045f;
        internal static Model Blades() => Get("Teto, hélice", k =>
        {
            for (int i = 0; i < 6; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 60, 0), tilt = q * Quaternion.Euler(28, 0, 0);
                k("RealAlu", q * V(0.265f, 0, 0), tilt * X, tilt * Z, tilt * -Y).Plate(new[] { new Vector2(-0.19f, -0.05f), new Vector2(0.17f, -0.1f), new Vector2(0.17f, 0.09f), new Vector2(-0.19f, 0.05f) }, -0.002f, 0.002f, 0, 0.4f);
            }
            k("RealAlu", V(0, 0, 0), X, Z, -Y).Turn(20, (-0.03f, 0), (-0.03f, 0.09f), (0.02f, 0.09f), (0.021f, 0));
        });

        // ---------- Serviços ao longo de x ----------

        /// <summary>
        /// O que corre pendurado num módulo: extração e tubos, ou insuflação e cabos. As lâmpadas e a rede de incêndio vão nos dois.
        /// No primeiro módulo de uma fila a conduta começa com uma tampa; no último vira para cima e sai pela cobertura.
        /// </summary>
        internal static Model Services(bool pull, bool first, bool last) => Get((pull ? "Teto, extração e tubos" : "Teto, insuflação e cabos") + (first ? ", início" : "") + (last ? ", fim" : ""), k =>
        {
            Lamps(k);
            float from = first ? -Bay / 2 + 0.5f : -Bay / 2, to = last ? Bay / 2 - Turned : Bay / 2;
            Spiral(k, from, to);
            if (first) Cap(k, from);
            if (last) Riser((m, o, x, y, z) => k(m, o + X * Bay / 2, x, y, z), pull);
            if (pull) { if (!last) Hood(k); Pipes(k); } else { Grilles(k, last); Tray(k); }
            Wet(k);
        });
        /// <summary>A que distância do fim da fila a conduta começa a virar.</summary>
        const float Turned = 1.03f;

        static void Lamps(On k)
        {
            foreach (int s in Sides)
            {
                float z = s * LampZ;
                // Calha contínua, e duas armaduras em cada módulo.
                Box(k, "RealPaintWhite", V(0, Lamp, z), Bay, 0.05f, 0.062f, 0.002f, 0);
                foreach (float x in new[] { -1.2f, 1.2f })
                {
                    const float l = 1.62f;
                    k("RealPaintWhite", V(x, Lamp - 0.025f, z), Z, Y, X).Plate(new[] { new Vector2(-0.045f, 0), new Vector2(0.045f, 0), new Vector2(0.13f, -0.075f), new Vector2(0.13f, -0.09f), new Vector2(-0.13f, -0.09f), new Vector2(-0.13f, -0.075f) }, -l / 2, l / 2, 0, 0.2f);
                    Box(k, "Lâmpada", V(x, Lamp - 0.1165f, z), l - 0.05f, 0.004f, 0.215f, 0, 0);
                    if (Mold.Rough) continue;
                    foreach (int e in Sides) Box(k, "RealPanelGrey", V(x + e * (l / 2 + 0.006f), Lamp - 0.07f, z), 0.014f, 0.1f, 0.268f, 0.003f, 0);
                }
                foreach (float x in new[] { -2f, 0, 2 }) Hang(k, x, z, Lamp + 0.03f);
            }
        }

        /// <summary>Conduta em espiral de x0 a x1: a costura é um anel um pouco inclinado.</summary>
        static void Spiral(On k, float x0, float x1)
        {
            const float seam = 0.3f, lean = 0.12f;
            var ring = new List<(float, float)> { (0, Big) };
            int n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / seam));
            if (!Mold.Rough) for (int i = 0; i < n; i++) { float at = (x1 - x0) * (i + 0.5f) / n; ring.Add((at - 0.006f, Big)); ring.Add((at, Big + 0.006f)); ring.Add((at + 0.006f, Big)); }
            ring.Add((x1 - x0, Big));
            k(Zinc, V(x0, Duct, 0), Z + X * (Mold.Rough ? 0 : lean), Y, X).Turn(Mold.Rough ? 48 : 28, ring.ToArray());
            for (float x = Mathf.Ceil((x0 + 0.2f) / 2.4f - 0.5f) * 2.4f + 1.2f - 2.4f; x < x1; x += 2.4f)
            {
                if (x < x0 + 0.1f) continue;
                // Cinta com dois varões.
                k(Zinc, V(x - 0.02f, Duct, 0), Z, Y, X).Turn(Mold.Rough ? 48 : 28, (0, Big + 0.004f), (0.001f, Big + 0.01f), (0.039f, Big + 0.01f), (0.04f, Big + 0.004f));
                foreach (int s in Sides) { Hang(k, x, s * (Big + 0.035f), Duct - 0.02f); if (!Mold.Rough) Box(k, Zinc, V(x, Duct, s * (Big + 0.028f)), 0.04f, 0.006f, 0.06f, 0); }
            }
            // União entre dois tubos.
            // Tapa também a ponta inclinada da espiral.
            k(Zinc, V(x0 - 0.05f, Duct, 0), Z, Y, X).Turn(Mold.Rough ? 48 : 28, (0, Big), (0, Big + 0.02f), (0.006f, Big + 0.024f), (0.104f, Big + 0.024f), (0.11f, Big + 0.02f), (0.11f, Big));
        }

        /// <summary>Boca de captação: desce da conduta, com o registo, e abre em campânula.</summary>
        static void Hood(On k)
        {
            const float r = 0.15f, wide = 0.36f, top = Duct - Big + 0.03f, neck = top - 0.42f, lip = neck - 0.26f;
            k(Zinc, V(0, top, 0), X, Z, -Y).Turn(28, (-0.02f, r + 0.07f), (0.03f, r + 0.02f), (0.05f, r), (top - neck, r), (top - neck + 0.02f, r + 0.012f), (top - lip, wide), (top - lip + 0.025f, wide + 0.004f), (top - lip + 0.028f, wide - 0.008f));
            // Por dentro vê-se a chapa e o escuro do tubo.
            k(Zinc, V(0, neck, 0), X, Z, -Y).Turn(28, (0.02f, r), (neck - lip + 0.027f, wide - 0.009f));
            k("RealBlack", V(0, neck - 0.025f, 0), X, Z, -Y).Turn(20, (0, 0), (0.001f, r + 0.004f));
            if (Mold.Rough) return;
            foreach (float y in new[] { top - 0.12f, neck + 0.06f }) k(Zinc, V(0, y, 0), X, Z, -Y).Turn(28, (0, r), (0, r + 0.016f), (0.03f, r + 0.016f), (0.03f, r));
            Rod(k, "RealBolt", V(0, top - 0.22f, 0), V(0, top - 0.22f, r + 0.05f), 0.007f, 8);
            Box(k, "RealRed", V(0.05f, top - 0.22f, r + 0.045f), 0.14f, 0.022f, 0.008f);
        }

        /// <summary>Grelhas de insuflação, para um lado e para o outro.</summary>
        static void Grilles(On k, bool last)
        {
            foreach (int s in Sides)
                foreach (float at in new[] { -1.35f, 1.05f })
                {
                    if (last && at > 0) continue;
                    float x = at + s * 0.15f, w = 0.62f, h = 0.2f;
                    Vector3 dir = (Vector3.down + Z * (s * 0.9f)).normalized, up = Vector3.Cross(X, dir) * s;
                    Vector3 o = V(x, Duct, 0) + dir * Big;
                    k(Zinc, o, X, up, dir).Plate(Mold.Rect(w + 0.05f, h + 0.05f, 0), -0.05f, 0.028f, 0.003f, 0.3f);
                    k("RealBlack", o, X, up, dir).Plate(Mold.Rect(w, h, 0), 0.028f, 0.0285f);
                    if (Mold.Rough) continue;
                    for (int i = 0; i < 7; i++)
                    {
                        Vector3 tilt = (dir + up * 0.7f).normalized, flat = Vector3.Cross(tilt, X);
                        k("RealAlu", o + dir * 0.034f + up * (-h / 2 + (i + 0.5f) * h / 7), X, tilt, flat).Plate(Mold.Rect(w, 0.024f, 0), -0.0008f, 0.0008f);
                    }
                }
        }

        /// <summary>Tubos em cima de um suporte: água quente isolada, água, ar comprimido e gás.</summary>
        static void Pipes(On k)
        {
            var all = new[] { (-0.3f, 0.085f, "RealAlu", (string)null), (-0.05f, 0.05f, "RealPaintGreen", "RealPaintWhite"), (0.13f, 0.034f, "RealAir", "RealPaintWhite"), (0.27f, 0.027f, "RealYellow", "RealBlack") };
            foreach (var (z, r, mat, band) in all) Line(k, mat, Rack + 0.022f + r, RackZ + z, r, band, r > 0.045f && r < 0.08f);
            // O isolamento é forrado a alumínio, com as cintas à vista.
            if (!Mold.Rough) for (int i = 0; i < 8; i++) k(Zinc, V(-Bay / 2 + 0.3f + i * 0.6f, Rack + 0.107f, RackZ - 0.3f), Z, Y, X).Turn(18, (0, 0.085f), (0.001f, 0.0875f), (0.016f, 0.0875f), (0.017f, 0.085f));
            foreach (float x in new[] { -1.2f, 1.2f })
            {
                Box(k, Zinc, V(x, Rack, RackZ), 0.041f, 0.041f, 0.92f, 0.002f);
                foreach (int s in Sides) Hang(k, x, RackZ + s * 0.42f, Rack - 0.02f);
                if (!Mold.Rough) foreach (var (z, r, _, _) in all) k(Zinc, V(x - 0.012f, Rack + 0.022f + r, RackZ + z), Z, Y, X).Turn(16, (0, r), (0, r + 0.004f), (0.024f, r + 0.004f), (0.024f, r));
            }
        }

        /// <summary>Calha de cabos em escada.</summary>
        static void Tray(On k)
        {
            const float half = 0.24f;
            foreach (int s in Sides)
            {
                Box(k, Zinc, V(0, Rack + 0.055f, RackZ + s * half), Bay, 0.07f, 0.004f, 0);
                Box(k, Zinc, V(0, Rack + 0.022f, RackZ + s * (half - 0.012f)), Bay, 0.004f, 0.026f, 0);
            }
            if (!Mold.Rough) for (int i = 0; i < 16; i++) Box(k, Zinc, V(-Bay / 2 + 0.15f + i * 0.3f, Rack + 0.026f, RackZ), 0.03f, 0.012f, half * 2, 0);
            float at = -half + 0.05f;
            int n = 0;
            foreach (float r in new[] { 0.02f, 0.02f, 0.014f, 0.024f, 0.016f, 0.012f, 0.02f, 0.012f, 0.012f })
            {
                at += r;
                string mat = n is 5 or 7 ? "RealPaintOrange" : "RealHose";
                if (Mold.Rough) Box(k, mat, V(0, Rack + 0.03f + r, RackZ + at), Bay, r * 1.6f, r * 1.8f, 0);
                else k(mat, V(-Bay / 2, Rack + 0.032f + r, RackZ + at), Z, Y, X).Turn(8, (0, r), (Bay, r));
                at += r + 0.004f;
                n++;
            }
            foreach (float x in new[] { -1.2f, 1.2f })
            {
                Box(k, Zinc, V(x, Rack, RackZ), 0.041f, 0.041f, 0.62f, 0.002f);
                foreach (int s in Sides) Hang(k, x, RackZ + s * 0.29f, Rack - 0.02f);
            }
        }

        /// <summary>Rede de incêndio: o tubo grande por baixo das treliças, e um ramal com os aspersores.</summary>
        static void Wet(On k)
        {
            const float y = Lower - 0.14f, r = 0.054f, high = -0.52f, thin = 0.021f, x = 0.35f;
            k("RealRed", V(-Bay / 2, y, WetZ), Z, Y, X).Turn(16, (0, r), (Bay, r));
            if (!Mold.Rough) foreach (float at in new[] { -Bay / 2 + 0.45f, x })
                k("RealRed", V(at - 0.045f, y, WetZ), Z, Y, X).Turn(16, (0, r), (0.004f, r + 0.018f), (0.086f, r + 0.018f), (0.09f, r));
            // Sobe da união e corre para os dois lados.
            k("RealRed", V(x, y, WetZ), X, -Z, Y).Turn(12, (0, thin), (high - y, thin));
            k("RealRed", V(x, high, -3.3f), X, Y, Z).Turn(12, (0, 0), (0, thin), (6.6f, thin), (6.6f, 0));
            foreach (float z in new[] { -1.6f, 0.8f, 3.1f })
            {
                Hang(k, x, z - 0.5f, high + thin);
                if (Mold.Rough) continue;
                k("RealRed", V(x - 0.03f, high, z), Z, Y, X).Turn(10, (0, 0), (0, thin * 0.9f), (0.06f, thin * 0.9f), (0.06f, 0));
                k("RealBrass", V(x, high - thin, z), X, Z, -Y).Turn(10, (-0.01f, 0.016f), (0.02f, 0.016f), (0.022f, 0.008f), (0.052f, 0.006f), (0.053f, 0.024f), (0.056f, 0.024f), (0.057f, 0));
            }
        }

        // ---------- Pontas das condutas ----------

        /// <summary>Tampa de uma conduta, virada para -x.</summary>
        static void Cap(On k, float x) => k(Zinc, V(x, Duct, 0), Z, Y, X).Turn(28, (-0.025f, 0), (-0.02f, Big + 0.008f), (0.06f, Big + 0.008f), (0.061f, Big));

        /// <summary>A conduta vira para cima e atravessa a cobertura. Na extração passa antes por um ventilador.</summary>
        static void Riser(On k, bool pull)
        {
            // O zero é no fim da fila.
            const float bend = 0.55f, x = -Turned;
            void Joint(float at) => k("RealRubber", V(at - 0.06f, Duct, 0), Z, Y, X).Turn(28, (0, Big + 0.02f), (0.02f, Big + 0.032f), (0.04f, Big + 0.02f), (0.06f, Big + 0.034f), (0.08f, Big + 0.02f), (0.1f, Big + 0.032f), (0.12f, Big + 0.02f));
            if (pull)
            {
                float mid = x - 1.35f;
                Box(k, Steel, V(mid, Duct, 0), 1.3f, 1.02f, 1.02f, 0.012f);
                foreach (int s in Sides)
                {
                    Joint(mid + s * 0.71f);
                    foreach (int e in Sides) Box(k, "RealPanelGrey", V(mid, Duct + s * 0.5f, e * 0.5f), 1.32f, 0.05f, 0.05f, 0.004f);
                    foreach (int e in Sides) Hang(k, mid + s * 0.5f, e * 0.53f, Duct - 0.55f);
                }
                foreach (int s in Sides) Box(k, Zinc, V(mid + s * 0.5f, Duct - 0.53f, 0), 0.041f, 0.041f, 1.16f, 0.002f);
                // Porta de visita com fechos, e o motor por fora.
                Box(k, Steel, V(mid - 0.05f, Duct, -0.515f), 0.8f, 0.78f, 0.02f, 0.006f);
                if (!Mold.Rough) foreach (int s in Sides) Box(k, "RealBlack", V(mid - 0.05f + 0.35f, Duct + s * 0.22f, -0.535f), 0.05f, 0.11f, 0.03f, 0.006f);
                k("RealMotorBlue", V(mid + 0.1f, Duct - 0.1f, 0.51f), X, Y, Z).Turn(28, (0, 0.17f), (0.02f, 0.17f), (0.021f, 0.125f), (0.26f, 0.125f), (0.27f, 0.135f), (0.33f, 0.13f), (0.34f, 0.1f), (0.341f, 0));
                if (!Mold.Rough) for (int i = 0; i < 18; i++)
                {
                    Vector3 d = Quaternion.Euler(0, 0, i * 20) * Y;
                    k("RealMotorBlue", V(mid + 0.1f, Duct - 0.1f, 0.65f) + d * 0.133f, Vector3.Cross(d, Z), d, Z).Plate(Mold.Rect(0.004f, 0.024f, 0), -0.11f, 0.11f);
                }
                Box(k, "RealMotorBlue", V(mid + 0.1f, Duct + 0.06f, 0.62f), 0.13f, 0.08f, 0.13f, 0.006f);
            }
            // Cotovelo em gomos, como se faz em chapa.
            const int parts = 5;
            Vector3 At(int i) { float a = i * Mathf.PI / 2 / parts; return V(x + Mathf.Sin(a) * bend, Duct + (1 - Mathf.Cos(a)) * bend, 0); }
            for (int i = 0; i < parts; i++)
            {
                Vector3 a = At(i), b = At(i + 1), d = (b - a).normalized;
                RealFit.At(k, Zinc, a - d * 0.02f, d, Z).Turn(28, (0, Big + 0.003f), (0.006f, Big + 0.014f), (0.012f, Big + 0.003f), ((b - a).magnitude + 0.045f, Big + 0.003f));
            }
            k(Zinc, V(x + bend, Duct + bend, 0), X, -Z, Y).Turn(28, (0, Big), (-Duct - bend + 0.04f, Big));
            // Remate onde passa a chapa.
            k(Zinc, V(x + bend, -Purlin - 0.02f, 0), X, Z, -Y).Turn(28, (-0.2f, Big + 0.16f), (0, Big + 0.16f), (0.004f, Big + 0.15f), (0.03f, Big + 0.02f), (0.05f, Big + 0.004f));
            Box(k, Zinc, V(x + bend, -Purlin / 2 - 0.01f, 0), 0.92f, Purlin + 0.016f, 1.12f, 0.003f);
        }

        /// <summary>
        /// Continuação da conduta de uma cabine de pintura: da flange dela para cima, e ou entra na conduta de extração que lá passa ou
        /// atravessa a cobertura. O zero é na flange.
        /// </summary>
        internal static Model Stack(float high, bool joins) => Get($"Teto, saída da cabine {high:0.00}{(joins ? ", à conduta" : "")}", k =>
        {
            const float r = 0.18f;
            var ring = new List<(float, float)> { (0.001f, r), (0.001f, r + 0.05f), (0.012f, r + 0.05f), (0.013f, r) };
            if (!Mold.Rough) for (float y = 0.2f; y < high - 0.1f; y += 0.2f) { ring.Add((y - 0.004f, r)); ring.Add((y, r + 0.003f)); ring.Add((y + 0.004f, r)); }
            ring.Add((high, r));
            k(Zinc, default, X, -Z, Y).Turn(Mold.Rough ? 40 : 32, ring.ToArray());
            k("RealBolt", default, X, -Z, Y).Bolts(8, r + 0.03f, 0.012f, 0.017f);
            if (joins) k(Zinc, V(0, high - 0.1f, 0), X, -Z, Y).Turn(Mold.Rough ? 40 : 32, (-0.06f, r), (0, r + 0.02f), (0.1f, r + 0.09f), (0.3f, r + 0.1f));
            else
            {
                k(Zinc, V(0, high - Purlin - 0.02f, 0), X, Z, -Y).Turn(28, (-0.12f, r + 0.16f), (0, r + 0.16f), (0.004f, r + 0.15f), (0.05f, r + 0.02f), (0.07f, r + 0.003f));
                Box(k, Zinc, V(0, high - Purlin / 2, 0), 0.72f, Purlin, 0.72f, 0.003f);
            }
        });
        /// <summary>Altura do meio e do fundo da conduta grande, a contar da cobertura, e meia largura dela.</summary>
        internal const float DuctLow = Duct - Big, DuctHalf = Big;

        // ---------- Por cima das paredes, e por baixo dos pisos de cima ----------

        /// <summary>Chapa ao alto entre o topo de uma parede e a cobertura.</summary>
        internal static void Gable(On k, Edge e, float low)
        {
            float a = e.from - 0.5f, b = e.to + 0.5f, far = 0.02f;
            Vector3 o = e.Point(a, far, 0);
            Sheet(k, Tin, Rib, o + Y * low, e.Way, Y, -e.Out, b - a, -low + 0.05f, 0.25f, 0.03f);
            Vector3 mid = e.Point((a + b) / 2, far, 0);
            void Rail(float y, float high, float deep, string mat) => Box(k, mat, mid - e.Out * deep / 2 + Y * y, e.along ? b - a : deep, high, e.along ? deep : b - a, 0.003f);
            Rail(low + 0.06f, 0.14f, 0.24f, "RealPanelGrey");
            foreach (float f in new[] { 0.36f, 0.7f }) Rail(low * (1 - f), 0.12f, 0.05f, Zinc);
            Rail(-0.06f, 0.12f, 0.07f, Zinc);
            // Por fora, para quem está no pátio: a mesma chapa e o remate da cobertura.
            Sheet(k, Tin, Rib, o + e.Out * 0.09f + Y * low, e.Way, Y, e.Out, b - a, -low + 0.05f, 0.25f, 0.03f);
            Box(k, "RealPanelGrey", mid + e.Out * 0.1f + Y * 0.03f, e.along ? b - a + 0.3f : 0.3f, 0.2f, e.along ? 0.3f : b - a + 0.3f, 0.006f);
        }

        /// <summary>
        /// A face de baixo de um piso de cima, num retângulo sem buracos: chapa colaborante, vigas baixas, réguas de luz, uma conduta espalmada e um
        /// tubo de incêndio. Só há dois metros e meio até lá, por isso tudo é baixo. O zero é a face de baixo da laje.
        /// </summary>
        internal static void Under(On k, Rect r)
        {
            const float rise = 0.045f, low = -rise;
            Sheet(k, Tin, Rib, V(r.xMin, low, r.yMin), X, Z, -Y, r.width, r.height, 0.3f, rise);
            float mid = r.center.x;
            // As linhas são as mesmas em toda a fábrica: num retângulo cortado por um elevador continuam as do vizinho.
            IEnumerable<int> Rows(float step, float shift, float edge)
            {
                for (int i = Mathf.CeilToInt((r.yMin + edge - shift) / step); i * step + shift < r.yMax - edge; i++) yield return i;
            }
            foreach (int i in Rows(2.4f, 0.5f, 0.08f)) Beam(k, Steel, V(r.xMin, low - 0.05f, i * 2.4f + 0.5f), V(r.xMax, low - 0.05f, i * 2.4f + 0.5f), 0.1f, 0.1f, 0.009f);
            foreach (int i in Rows(2.4f, 1.7f, 0.1f))
                for (int j = Mathf.CeilToInt((r.xMin + 0.8f) / 2.4f); j * 2.4f < r.xMax - 0.8f; j++)
                {
                    var c = V(j * 2.4f, low - 0.028f, i * 2.4f + 1.7f);
                    Box(k, "RealPaintWhite", c, 1.5f, 0.055f, 0.11f, 0.006f, 0);
                    Box(k, "Lâmpada", c - Y * 0.029f, 1.44f, 0.004f, 0.085f, 0, 0);
                }
            foreach (int i in Rows(7.2f, 3.5f, 0.35f))
            {
                float z = i * 7.2f + 3.5f;
                Box(k, Zinc, V(mid, low - 0.055f, z), r.width, 0.11f, 0.44f, 0.003f);
                for (float x = Mathf.Ceil(r.xMin / 1.2f) * 1.2f; x < r.xMax; x += 1.2f)
                {
                    if (x < r.xMin + 0.4f || x > r.xMax - 0.4f) continue;
                    Box(k, Zinc, V(x, low - 0.055f, z), 0.03f, 0.13f, 0.47f, 0.002f);
                    if (Mathf.RoundToInt(x / 1.2f) % 2 != 0) continue;
                    Box(k, "RealBlack", V(x + 0.5f, low - 0.1115f, z), 0.4f, 0.004f, 0.2f, 0);
                    for (int s = 0; s < 6; s++) Box(k, "RealAlu", V(x + 0.5f, low - 0.114f, z - 0.083f + s * 0.033f), 0.4f, 0.005f, 0.014f, 0);
                }
            }
            foreach (int i in Rows(4.8f, 2.2f, 0.1f))
            {
                float z = i * 4.8f + 2.2f, y = low - 0.03f;
                k("RealRed", V(r.xMin, y, z), Z, Y, X).Turn(12, (0, 0.021f), (r.width, 0.021f));
                k(Zinc, V(r.xMin, y + 0.012f, z + 0.09f), Z, Y, X).Turn(10, (0, 0.012f), (r.width, 0.012f));
                k(Zinc, V(r.xMin, y + 0.012f, z + 0.125f), Z, Y, X).Turn(10, (0, 0.012f), (r.width, 0.012f));
                for (float x = Mathf.Ceil((r.xMin + 0.3f) / 2.4f) * 2.4f + 0.3f; x < r.xMax - 0.2f; x += 2.4f)
                {
                    k("RealBrass", V(x, y - 0.018f, z), X, Z, -Y).Turn(10, (0, 0.013f), (0.012f, 0.013f), (0.013f, 0.006f), (0.032f, 0.006f), (0.033f, 0.019f), (0.036f, 0.019f), (0.037f, 0));
                    Box(k, Zinc, V(x + 0.6f, y + 0.012f, z + 0.05f), 0.025f, 0.03f, 0.2f, 0);
                }
            }
        }

        // ---------- Mostrar ----------

        static MaterialPropertyBlock bounce;
        /// <summary>
        /// A luz que o chão claro devolve para cima. A luz geral do jogo quase não chega às faces viradas para baixo, e o teto ficava preto.
        /// </summary>
        static MaterialPropertyBlock Bounce
        {
            get
            {
                if (bounce != null) return bounce;
                var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
                sh.AddAmbientLight(new Color(0.4f, 0.41f, 0.42f));
                sh.AddDirectionalLight(Vector3.down, new Color(1, 0.985f, 0.96f), 0.32f);
                bounce = new MaterialPropertyBlock();
                bounce.CopySHCoefficientArraysFrom(new[] { sh });
                return bounce;
            }
        }

        static MeshRenderer Dress(GameObject g, int layer)
        {
            g.layer = layer;
            var r = g.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.CustomProvided;
            r.SetPropertyBlock(Bounce);
            return r;
        }

        /// <summary>Uma cópia deste módulo. A versão leve entra a partir de uns passos de distância.</summary>
        internal static Transform Show(Model m, Transform parent, int layer, Vector3 at, float yaw = 0, float wide = 1, float deep = 1)
        {
            var t = new GameObject(m.near.name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            t.localScale = new Vector3(wide, 1, deep);
            t.gameObject.layer = layer;
            MeshRenderer One(string name, Mesh mesh, Material[] mats) => Dress(Kit.Show(name, t, mesh, mats), layer);
            var near = One("Perto", m.near, m.nearMats);
            if (m.Far > m.Near * 0.7f) return t;
            var far = One("Longe", m.far, m.farMats);
            var g = t.gameObject.AddComponent<LODGroup>();
            g.SetLODs(new[] { new LOD(0.5f, new Renderer[] { near }), new LOD(0, new Renderer[] { far }) });
            g.RecalculateBounds();
            g.SetLODs(new[] { new LOD(Until(g, 12), new Renderer[] { near }), new LOD(0, new Renderer[] { far }) });
            return t;
        }

        /// <summary>
        /// Um bocado de teto com alguns módulos: de perto desenham-se um a um, com o pormenor todo; de longe é uma malha só. Sem isto a
        /// fábrica maior pedia milhares de desenhos por imagem.
        /// </summary>
        internal sealed class Block
        {
            readonly Transform parent;
            readonly Vector3 middle;
            readonly List<Renderer> near = new List<Renderer>();
            readonly List<(Model m, Matrix4x4 at)> all = new List<(Model, Matrix4x4)>();
            Transform root;
            public Block(Transform parent, Vector3 middle) => (this.parent, this.middle) = (parent, middle);
            public bool Empty => all.Count == 0;

            public Transform Lay(Model m, Vector3 at, float yaw = 0, float wide = 1, float deep = 1)
            {
                if (!root)
                {
                    root = new GameObject("Bocado de teto").transform;
                    root.SetParent(parent, false);
                    root.localPosition = middle;
                    root.gameObject.layer = parent.gameObject.layer;
                }
                var g = Kit.Show(m.near.name, root, m.near, m.nearMats);
                var t = g.transform;
                (t.localPosition, t.localRotation, t.localScale) = (at - middle, Quaternion.Euler(0, yaw, 0), new Vector3(wide, 1, deep));
                near.Add(Dress(g, parent.gameObject.layer));
                all.Add((m, Matrix4x4.TRS(at - middle, t.localRotation, t.localScale)));
                return t;
            }

            /// <param name="joined">As malhas de longe já feitas: num teto grande os bocados são quase todos iguais.</param>
            public void Close(Dictionary<string, (Mesh, Material[])> joined)
            {
                if (Empty) return;
                var key = new System.Text.StringBuilder();
                foreach (var (m, at) in all) key.Append(m.near.name).Append(at.GetColumn(3).ToString("0.00")).Append(at.lossyScale.ToString("0.000")).Append(at.m02.ToString("0"));
                if (!joined.TryGetValue(key.ToString(), out var far)) joined[key.ToString()] = far = Join();
                var one = Dress(Kit.Show("Longe", root, far.Item1, far.Item2), parent.gameObject.layer);
                var g = root.gameObject.AddComponent<LODGroup>();
                g.SetLODs(new[] { new LOD(0.5f, near.ToArray()), new LOD(0, new Renderer[] { one }) });
                g.RecalculateBounds();
                g.SetLODs(new[] { new LOD(Until(g, 17), near.ToArray()), new LOD(0, new Renderer[] { one }) });
            }

            (Mesh, Material[]) Join()
            {
                var by = new Dictionary<Material, List<CombineInstance>>();
                foreach (var (m, at) in all)
                    for (int i = 0; i < m.farMats.Length; i++)
                    {
                        if (!by.TryGetValue(m.farMats[i], out var l)) by[m.farMats[i]] = l = new List<CombineInstance>();
                        l.Add(new CombineInstance { mesh = m.far, subMeshIndex = i, transform = at });
                    }
                var mats = new List<Material>();
                var bits = new List<CombineInstance>();
                foreach (var p in by)
                {
                    var part = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    part.CombineMeshes(p.Value.ToArray(), true, true);
                    mats.Add(p.Key);
                    bits.Add(new CombineInstance { mesh = part });
                }
                var mesh = new Mesh { name = "Teto ao longe", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(bits.ToArray(), false, false);
                foreach (var b in bits) UnityEngine.Object.Destroy(b.mesh);
                return (mesh, mats.ToArray());
            }
        }

        /// <summary>Altura no ecrã em que se troca para a versão leve, a esta distância. Quem anda a pé vê com um campo largo.</summary>
        static float Until(LODGroup g, float away) => Mathf.Clamp(g.size * QualitySettings.lodBias / (2 * away * Mathf.Tan(32 * Mathf.Deg2Rad)), 0.02f, 0.98f);

        /// <summary>Uma peça única, feita à medida.</summary>
        internal static void Show(string name, Transform parent, int layer, Vector3 at, Action<On> make)
        {
            var mesh = Cast(name, make, false, out var mats);
            Kit.Unshare(mesh);
            if (mesh.vertexCount == 0) { UnityEngine.Object.Destroy(mesh); return; }
            var g = Kit.Show(name, parent, mesh, mats);
            g.transform.localPosition = at;
            Dress(g, layer);
        }
    }
}
