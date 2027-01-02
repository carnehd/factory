using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Cores partilhadas por todos os modelos. Cada cor é um quadrado da textura Palette.png.</summary>
    public static class Pal
    {
        public const int Charcoal = 0, Steel = 1, SteelDark = 2, SteelLight = 3, Yellow = 4, Orange = 5, Red = 6, Blue = 7,
            Green = 8, Cream = 9, WoodLight = 10, WoodMid = 11, WoodDark = 12, Concrete = 13, ConcreteDark = 14, WallDark = 15,
            WallLight = 16, Rubber = 17, GlowWarm = 18, GlowGreen = 19, GlowRed = 20, GlowBlue = 21, Window = 22, Purple = 23,
            Teal = 24, Cardboard = 25, Navy = 26;

        public const int Grid = 8;

        public static readonly int[] Hex =
        {
            0x2B2F36, 0x8B939C, 0x565D66, 0xC9CED3, 0xF2B233, 0xE2711D, 0xC8402F, 0x2F6FB5,
            0x4C9A52, 0xEDE6D6, 0xC99A5E, 0xA8743F, 0x7A5230, 0xA7A49C, 0x7F7D77, 0x4E6A70,
            0xCFC9BA, 0x1D1F23, 0xFFD890, 0x63E07F, 0xFF5440, 0x5CC8FF, 0xBFD9DE, 0x7A5BA6,
            0x2E9A94, 0xB58A5A, 0x22364F
        };

        /// <summary>Cores que o jogador pode dar às máquinas.</summary>
        public static readonly int[] MachineColors = { Yellow, Blue, Red, Green, Teal, Purple, Cream };

        public static Color Get(int i) =>
            new Color(((Hex[i] >> 16) & 255) / 255f, ((Hex[i] >> 8) & 255) / 255f, (Hex[i] & 255) / 255f);

        /// <summary>0 = mate, 1 = metal, 2 = luminoso, 3 = madeira, 4 = parede.</summary>
        public static int Finish(int i) => i is Steel or SteelDark or SteelLight ? 1 : i >= GlowWarm && i <= GlowBlue ? 2 : i is WoodLight or WoodMid or WoodDark ? 3 : i is WallDark or WallLight ? 4 : 0;

        /// <summary>Tinta sobre metal: nas arestas vê-se o metal por baixo. Cartão, borracha e vidro não.</summary>
        public static bool Chips(int i) => i is not (Cardboard or Rubber or Window or Concrete or ConcreteDark);
    }

    public static class Mats
    {
        /// <summary>
        /// A borracha das telas é preta e mate: o brilho, as manchas de brilho e o tom por que se multiplica a cor da textura. Com o brilho de
        /// origem as lâmpadas do teto punham-na cinzenta. As telas de jogo são todas cópias destas (Belts.Surface, RealBelt), que já saem assim.
        /// </summary>
        internal static readonly Dictionary<string, (float gloss, float uneven, float tone)> Dull = new Dictionary<string, (float, float, float)>
        {
            ["RealBelt"] = (0, 0, 0.52f), ["RealBeltRubber"] = (0, 0, 0.6f), ["Belt"] = (0, 0, 0.56f)
        };
        static readonly HashSet<string> dulled = new HashSet<string>();
        static Material Load(string n)
        {
            var m = Resources.Load<Material>("Mats/" + n);
            // No editor ficava gravado no ficheiro.
            if (m && !Application.isEditor && Dull.TryGetValue(n, out var d) && dulled.Add(n)) Flat(m, d);
            return m;
        }
        internal static void Flat(Material m, (float gloss, float uneven, float tone) d)
        {
            m.SetFloat("_Smoothness", d.gloss);
            m.SetFloat("_Uneven", d.uneven);
            m.SetColor("_BaseColor", new Color(d.tone, d.tone, d.tone));
        }
        static Material matte, metal, glow, wall, wood, woodCut, paint, paintMetal, belt, floor, ghost, iron, ironCut, glass, sand;

        public static Material Matte => matte ? matte : matte = Load("Matte");
        public static Material Metal => metal ? metal : metal = Load("Metal");
        public static Material Glow => glow ? glow : glow = Load("Glow");
        public static Material Wall => wall ? wall : wall = Load("Wall");
        public static Material Wood => wood ? wood : wood = Load("Wood");
        public static Material WoodCut => woodCut ? woodCut : woodCut = Load("WoodCut");
        static Material woodSanded;
        public static Material WoodSanded => woodSanded ? woodSanded : woodSanded = Load("WoodSanded");
        public static Material Iron => iron ? iron : iron = Load("Iron");
        public static Material IronCut => ironCut ? ironCut : ironCut = Load("IronCut");
        public static Material Glass => glass ? glass : glass = Load("Glass");
        public static Material Sand => sand ? sand : sand = Load("Sand");
        static Material aluminium, aluminiumCut, bark;
        public static Material Aluminium => aluminium ? aluminium : aluminium = Load("Aluminium");
        public static Material AluminiumCut => aluminiumCut ? aluminiumCut : aluminiumCut = Load("AluminiumCut");
        public static Material Bark => bark ? bark : bark = Load("Bark");
        /// <summary>Material de uma amostra do mostruário de matérias-primas, pelo nome do ficheiro.</summary>
        public static Material Sample(string name) => Load(name);
        public static Material Floor => floor ? floor : floor = Load("Floor");
        /// <summary>Cópia em memória de um material, para a textura correr sem alterar o ficheiro nem as outras cópias.</summary>
        public static Material Copy(string name) => new Material(Load(name));
        /// <summary>Cópia em memória, para o desenho correr sem alterar o ficheiro.</summary>
        public static Material Belt => belt ? belt : belt = new Material(Load("Belt"));
        static Material Paint => paint ? paint : paint = Load("Paint");
        static Material PaintMetal => paintMetal ? paintMetal : paintMetal = Load("PaintMetal");
        static Material GhostBase => ghost ? ghost : ghost = Load("Ghost");

        static readonly Dictionary<Color, Material> ghosts = new Dictionary<Color, Material>();
        public static Material Ghost(Color c)
        {
            if (!ghosts.TryGetValue(c, out var m) || !m)
            {
                m = new Material(GhostBase);
                m.SetColor("_BaseColor", c);
                ghosts[c] = m;
            }
            return m;
        }

        static Material ironShine, copperShine, glassShine, frost;
        static Material Copper => Load("RealCopper");
        /// <summary>O risco no vidro: branco e fosco. Transparente, quase não se via.</summary>
        static Material Frost
        {
            get
            {
                if (frost) return frost;
                frost = Copy("RealBurnt");
                frost.SetColor("_BaseColor", new Color(0.93f, 0.97f, 0.97f));
                return frost;
            }
        }
        /// <summary>O brilho de uma face polida: o ferro fica escuro como um espelho, o alumínio claro, e o vidro sem nada que o embacie.</summary>
        static Material Polished(Substance m)
        {
            if (m == Substance.Alumínio) return Load("RealPolished");
            if (m == Substance.Ferro)
            {
                if (ironShine) return ironShine;
                ironShine = Copy("RealPolished");
                ironShine.SetColor("_BaseColor", new Color(0.56f, 0.575f, 0.6f));
                return ironShine;
            }
            if (m == Substance.Cobre)
            {
                if (copperShine) return copperShine;
                copperShine = Copy("RealPolished");
                copperShine.SetColor("_BaseColor", new Color(0.93f, 0.56f, 0.4f));
                return copperShine;
            }
            if (glassShine) return glassShine;
            glassShine = new Material(Glass);
            glassShine.SetFloat("_Smoothness", 1);
            glassShine.SetFloat("_Relief", 0);
            glassShine.SetColor("_BaseColor", new Color(0.72f, 0.95f, 0.99f, 0.2f));
            return glassShine;
        }

        static readonly Dictionary<(int, Substance), Material> tags = new Dictionary<(int, Substance), Material>();
        public static Material ForTag(int tag, Substance m)
        {
            if (tag == FaceTag.Sand) return Sand;
            if (tag == FaceTag.Bark) return Bark;
            if (tag == FaceTag.Sanded) return WoodSanded;
            if (tag == FaceTag.Engraved) return m == Substance.Vidro ? Frost : Load("RealBurnt");
            if (tag == FaceTag.Polished) return Polished(m);
            if (tag == FaceTag.Cracked) return Load("RealBurnt");
            if (tag == FaceTag.Clean) return m == Substance.Ferro ? Iron : m == Substance.Cobre ? Copper : Aluminium;
            if (tag == FaceTag.Raw || tag == FaceTag.Cut)
                return m switch
                {
                    Substance.Ferro => tag == FaceTag.Raw ? Iron : IronCut,
                    Substance.Alumínio => tag == FaceTag.Raw ? Aluminium : AluminiumCut,
                    Substance.Vidro => Glass,
                    Substance.Cobre => tag == FaceTag.Raw ? Copper : Load("RealCopperCut"),
                    Substance.Plástico => Load("RealPlasticBlue"),
                    _ => tag == FaceTag.Raw ? Wood : WoodCut
                };
            if (!tags.TryGetValue((tag, m), out var p) || !p)
            {
                // Só por baixo da tinta da madeira é que se nota o veio.
                p = new Material(m == Substance.Madeira ? Paint : PaintMetal);
                if (m == Substance.Vidro) p.SetFloat("_Smoothness", 0.85f);
                p.SetColor("_BaseColor", Paints.Of(tag - FaceTag.FirstPaint));
                tags[(tag, m)] = p;
            }
            return p;
        }

        static readonly Dictionary<(Material, int), Material> wets = new Dictionary<(Material, int), Material>();
        /// <summary>A mesma tinta ainda molhada, de 1 (quase seca) a 4 (acabada de pintar): brilha mais.</summary>
        static Material Wet(Material dry, int level)
        {
            if (wets.TryGetValue((dry, level), out var m) && m) return m;
            m = new Material(dry);
            float k = level / 4f;
            // Na madeira a tinta fresca tapa o relevo do veio. O shader dela só usa três quartos do brilho.
            bool grain = m.HasProperty("_Paint");
            m.SetFloat("_Smoothness", Mathf.Lerp(dry.GetFloat("_Smoothness"), grain ? 1.26f : 0.95f, Mathf.Sqrt(k)));
            if (grain) m.SetFloat("_Bump", dry.GetFloat("_Bump") * (1 - 0.9f * k));
            Color c = dry.GetColor("_BaseColor");
            float a = c.a;
            c *= 1 - 0.18f * k;
            c.a = a;
            m.SetColor("_BaseColor", c);
            return wets[(dry, level)] = m;
        }
        public static bool Painted(PartShape s) => System.Array.Exists(s.SubmeshTags, IsPaint);
        static bool IsPaint(int t) { t %= 1000; return t >= FaceTag.FirstPaint && Paints.Exists(t - FaceTag.FirstPaint); }
        /// <summary>Os materiais de uma peça com a tinta molhada. Só muda o que está pintado.</summary>
        public static Material[] Wet(PartShape s, int level)
        {
            var r = ForShape(s);
            for (int i = 0; i < r.Length; i++) if (IsPaint(s.SubmeshTags[i])) r[i] = Wet(r[i], level);
            return r;
        }

        public static Material[] ForShape(PartShape s)
        {
            var r = new Material[s.SubmeshTags.Length];
            for (int i = 0; i < r.Length; i++) r[i] = ForTag(s.SubmeshTags[i] % 1000, (Substance)(s.SubmeshTags[i] / 1000));
            return r;
        }

        /// <summary>Pela ordem de Pal.Finish.</summary>
        public static Material ForFinish(int f) => f switch { 1 => Metal, 2 => Glow, 3 => Wood, 4 => Wall, _ => Matte };
    }

    /// <summary>Constrói modelos low poly por código: caixas chanfradas, cilindros e cones numa só malha.</summary>
    public sealed class Kit
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] tris = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        Matrix4x4 m = Matrix4x4.identity;

        // Textura das superfícies, presa ao modelo. Na madeira: sítio no tronco e, na cor, topo, tom e desgaste.
        // No resto: coordenadas ao comprido da face e, no vermelho, se é uma aresta.
        readonly List<Vector3> place = new List<Vector3>();
        readonly List<Color> look = new List<Color>();
        Matrix4x4 plank = Matrix4x4.identity;
        float shade, edge;

        public Kit At(Vector3 pos, Quaternion rot) { m = Matrix4x4.TRS(pos, rot, Vector3.one); return this; }
        public Kit At(Vector3 pos) => At(pos, Quaternion.identity);
        public Kit Reset() { m = Matrix4x4.identity; return this; }

        public Kit Face(int color, params Vector3[] p)
        {
            var normal = Unit(Vector3.Cross(p[1] - p[0], p[2] - p[0]));
            int b = v.Count;
            int finish = Pal.Finish(color);
            if (finish == 3)
            {
                float tone = color == Pal.WoodLight ? 0.1f : color == Pal.WoodMid ? 0.3f : 0.62f;
                var c = new Color(Mathf.Abs(plank.MultiplyVector(normal).normalized.z), Mathf.Clamp01(tone + shade), 0.25f + tone * 0.6f);
                foreach (var q in p) { place.Add(plank.MultiplyPoint3x4(q)); look.Add(c); }
            }
            normal = Unit(m.MultiplyVector(normal));
            if (finish != 3) Unwrap(finish == 4, normal, p, Pal.Chips(color) ? edge : 0);
            var t = new Vector2((color % Pal.Grid + 0.5f) / Pal.Grid, (color / Pal.Grid + 0.5f) / Pal.Grid);
            foreach (var q in p) { v.Add(m.MultiplyPoint3x4(q)); n.Add(normal); uv.Add(t); }
            var list = tris[finish];
            for (int i = 1; i < p.Length - 1; i++) { list.Add(b); list.Add(b + i); list.Add(b + i + 1); }
            return this;
        }

        /// <summary>
        /// Vetor de tamanho 1. O do Unity dá zero nas faces de poucos milímetros, e uma face sem direção estraga a luz:
        /// aparece um ponto preto com um clarão branco à volta.
        /// </summary>
        static Vector3 Unit(Vector3 a)
        {
            float size = Mathf.Max(Mathf.Abs(a.x), Mathf.Max(Mathf.Abs(a.y), Mathf.Abs(a.z)));
            return size > 0 ? (a / size).normalized : Vector3.up;
        }

        /// <summary>Estende a textura ao comprido da face. Nas paredes fica sempre de pé, a contar do chão.</summary>
        void Unwrap(bool wall, Vector3 normal, Vector3[] p, float worn)
        {
            Vector3 along = default;
            for (int i = 0; i < p.Length; i++)
            {
                Vector3 e = m.MultiplyVector(p[(i + 1) % p.Length] - p[i]);
                if (e.sqrMagnitude > along.sqrMagnitude * 1.01f) along = e;
            }
            // Cada face começa noutro sítio da textura, para não se repetirem.
            Vector2 from = new Vector2(Any(1), Any(2)) * 8;
            if (wall && Mathf.Abs(normal.y) < 0.5f) { along = Vector3.Cross(Vector3.up, normal); from = Vector2.zero; }
            along = Unit(along);
            Vector3 side = Vector3.Cross(normal, along);
            foreach (var q in p)
            {
                Vector3 w = m.MultiplyPoint3x4(q);
                place.Add(new Vector3(Vector3.Dot(w, along) + from.x, Vector3.Dot(w, side) + from.y));
                look.Add(new Color(worn, 0, 0));
            }
        }

        /// <summary>Número de 0 a 1 ao acaso, sempre igual para o mesmo sítio do modelo.</summary>
        float Any(int k) => Mathf.Repeat(Mathf.Sin((v.Count + k * 7.3f) * 12.9898f) * 43758.547f, 1);

        /// <summary>Face virada para longe de <paramref name="inside"/>, seja qual for a ordem dos pontos.</summary>
        void Out(int color, Vector3 inside, params Vector3[] p)
        {
            if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), p[0] - inside) < 0) System.Array.Reverse(p);
            Face(color, p);
        }

        public Kit Box(Vector3 c, Vector3 s, int color, float bevel = 0)
        {
            if (Pal.Finish(color) == 3) SawPlank(c, s);
            Vector3 h = s * 0.5f;
            float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            for (int a = 0; a < 3; a++)
            {
                int a1 = (a + 1) % 3, a2 = (a + 2) % 3;
                for (int s0 = -1; s0 <= 1; s0 += 2)
                {
                    var p = new Vector3[4];
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 q = default;
                        q[a] = s0 * h[a];
                        q[a1] = (i == 0 || i == 3 ? -1 : 1) * (h[a1] - b);
                        q[a2] = (i < 2 ? -1 : 1) * (h[a2] - b);
                        p[i] = c + q;
                    }
                    Out(color, c, p);
                    if (b <= 0) continue;
                    edge = 1;
                    // Aresta entre a face "a" e a face "a1".
                    for (int s1 = -1; s1 <= 1; s1 += 2)
                    {
                        var e = new Vector3[4];
                        for (int i = 0; i < 4; i++)
                        {
                            Vector3 q = default;
                            bool first = i < 2;
                            q[a] = s0 * (first ? h[a] : h[a] - b);
                            q[a1] = s1 * (first ? h[a1] - b : h[a1]);
                            q[a2] = (i == 0 || i == 3 ? -1 : 1) * (h[a2] - b);
                            e[i] = c + q;
                        }
                        Out(color, c, e);
                    }
                    edge = 0;
                }
            }
            edge = 1;
            if (b > 0)
                for (int i = 0; i < 8; i++)
                {
                    var g = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    Out(color, c,
                        c + Vector3.Scale(g, new Vector3(h.x, h.y - b, h.z - b)),
                        c + Vector3.Scale(g, new Vector3(h.x - b, h.y, h.z - b)),
                        c + Vector3.Scale(g, new Vector3(h.x - b, h.y - b, h.z)));
                }
            edge = 0;
            return this;
        }

        /// <summary>Escolhe um bocado de tronco para esta tábua: veio no comprido, face larga virada para os anéis.</summary>
        void SawPlank(Vector3 c, Vector3 s)
        {
            int z = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2, x = (z + 1) % 3, y = (z + 2) % 3;
            if (s[x] > s[y]) (x, y) = (y, x);
            plank = Matrix4x4.zero;
            plank[0, x] = plank[1, y] = plank[2, z] = 1 / PartItem.Scale;
            plank[3, 3] = 1;
            plank.SetColumn(3, plank * new Vector4(-c.x, -c.y, -c.z, 0) + new Vector4(0.5f + Any(1), Any(2) - 0.5f, Any(3) * 60, 1));
            shade = (Any(4) - 0.5f) * 0.22f;
        }

        /// <summary>Tampo feito de várias tábuas encostadas ao longo do lado maior.</summary>
        public Kit Planks(Vector3 c, Vector3 s, int count, int color, float bevel = 0)
        {
            const float gap = 0.012f;
            int across = s.x < s.z ? 0 : 2;
            float w = s[across] / count;
            var one = s;
            one[across] = w - gap;
            for (int i = 0; i < count; i++)
            {
                var p = c;
                p[across] += (i - (count - 1) * 0.5f) * w;
                Box(p, one, color, bevel);
            }
            return this;
        }

        /// <summary>Cilindro (ou cone) ao longo de Y, a partir da base.</summary>
        public Kit Cyl(Vector3 basePos, float r0, float r1, float height, int sides, int color)
        {
            Vector3 mid = basePos + Vector3.up * height * 0.5f;
            var a = new Vector3[sides];
            var b = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float t = (i + 0.5f) * Mathf.PI * 2 / sides;
                var d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                a[i] = basePos + d * r0;
                b[i] = basePos + d * r1 + Vector3.up * height;
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                if (r1 < 1e-4f) Out(color, mid, a[i], a[j], b[i]);
                else if (r0 < 1e-4f) Out(color, mid, a[i], b[j], b[i]);
                else Out(color, mid, a[i], a[j], b[j], b[i]);
            }
            if (r0 > 1e-4f) Out(color, mid, a);
            if (r1 > 1e-4f) Out(color, mid, b);
            return this;
        }

        /// <summary>
        /// Peça torneada à volta do eixo X, com a volta lisa: rolos, rodas e veios. Cada ponto dá o sítio no eixo,
        /// o raio e a cor do troço que começa nele. chips = a tinta salta nos chanfros.
        /// </summary>
        public Kit Lathe(int sides, bool chips, params (float x, float r, int color)[] p)
        {
            float wide = 0;
            foreach (var q in p) wide = Mathf.Max(wide, q.r);
            for (int s = 0; s + 1 < p.Length; s++)
            {
                float x0 = p[s].x, r0 = p[s].r, x1 = p[s + 1].x, r1 = p[s + 1].r;
                var d = new Vector2(x1 - x0, r1 - r0);
                if (d.sqrMagnitude < 1e-10f) continue;
                d.Normalize();
                int color = p[s].color, b = v.Count;
                bool cap = Mathf.Abs(d.x) < 0.01f;
                var t = new Vector2((color % Pal.Grid + 0.5f) / Pal.Grid, (color / Pal.Grid + 0.5f) / Pal.Grid);
                var worn = new Color(chips && !cap && Mathf.Abs(d.y) > 0.01f && Pal.Chips(color) ? 1 : 0, 0, 0);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                    Vector3 normal = Unit(m.MultiplyVector(new Vector3(-d.y, d.x * c, d.x * sn)));
                    for (int e = 0; e < 2; e++)
                    {
                        float x = e == 0 ? x0 : x1, r = e == 0 ? r0 : r1;
                        v.Add(m.MultiplyPoint3x4(new Vector3(x, r * c, r * sn)));
                        n.Add(normal);
                        uv.Add(t);
                        place.Add(cap ? new Vector3(x + r * c, r * sn) : new Vector3(x, a * wide));
                        look.Add(worn);
                    }
                }
                // A ordem dos triângulos depende de para que lado o troço avança.
                Vector3 turn = Vector3.Cross(v[b + 1] - v[b], v[b + 3] - v[b]) + Vector3.Cross(v[b + 3] - v[b], v[b + 2] - v[b]);
                bool flip = Vector3.Dot(turn, n[b] + n[b + 2]) < 0;
                var list = tris[Pal.Finish(color)];
                for (int i = 0; i < sides; i++)
                {
                    int q = b + i * 2, a0 = q, a1 = q + 1, b0 = q + 2, b1 = q + 3;
                    if (flip) { list.Add(a0); list.Add(b1); list.Add(a1); list.Add(a0); list.Add(b0); list.Add(b1); }
                    else { list.Add(a0); list.Add(a1); list.Add(b1); list.Add(a0); list.Add(b1); list.Add(b0); }
                }
            }
            return this;
        }

        /// <summary>Cilindro entre dois pontos.</summary>
        public Kit Rod(Vector3 a, Vector3 b, float r, int sides, int color)
        {
            var keep = m;
            m = keep * Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, b - a), Vector3.one);
            Cyl(Vector3.zero, r, r, (b - a).magnitude, sides, color);
            m = keep;
            return this;
        }

        /// <summary>Seta deitada no chão, a apontar para +Z.</summary>
        public Kit Arrow(Vector3 c, float yaw, float size, int color)
        {
            var keep = m;
            m = keep * Matrix4x4.TRS(c, Quaternion.Euler(0, yaw, 0), Vector3.one * size);
            Face(color, new Vector3(-0.5f, 0, 0), new Vector3(0, 0, 0.5f), new Vector3(0.5f, 0, 0));
            Face(color, new Vector3(-0.2f, 0, -0.5f), new Vector3(-0.2f, 0, 0), new Vector3(0.2f, 0, 0), new Vector3(0.2f, 0, -0.5f));
            m = keep;
            return this;
        }

        public Mesh ToMesh(string name, out Material[] mats)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, place);
            mesh.SetColors(look);
            var ms = new List<Material>();
            var used = new List<List<int>>();
            for (int i = 0; i < tris.Length; i++)
            {
                if (tris[i].Count == 0) continue;
                used.Add(tris[i]);
                ms.Add(Mats.ForFinish(i));
            }
            mesh.subMeshCount = used.Count;
            for (int i = 0; i < used.Count; i++) mesh.SetTriangles(used[i], i);
            mesh.RecalculateBounds();
            mats = ms.ToArray();
            return mesh;
        }

        public GameObject Build(string name, Transform parent)
        {
            var mesh = ToMesh(name, out var mats);
            return Show(name, parent, mesh, mats);
        }

        /// <summary>Malhas usadas por vários modelos ao mesmo tempo. Nunca se apagam com um deles.</summary>
        static readonly HashSet<Mesh> shared = new HashSet<Mesh>();
        internal static HashSet<Mesh> Shared => shared;
        public static void Share(Mesh mesh) { if (mesh) shared.Add(mesh); }
        internal static void Unshare(Mesh mesh) => shared.Remove(mesh);

        /// <summary>Apaga um modelo e as malhas feitas só para ele.</summary>
        public static void DestroyTree(GameObject go)
        {
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh && !shared.Contains(f.sharedMesh)) Object.Destroy(f.sharedMesh);
            Object.Destroy(go);
        }

        public static GameObject Show(string name, Transform parent, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            // Fica na camada do nível onde está, para se esconder com ele.
            if (parent) go.layer = parent.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }
    }
}
