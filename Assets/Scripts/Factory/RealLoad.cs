using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Carga realista para a estante: seis peças numa palete, presas como chegam da fábrica, com as medidas das peças do
    /// jogo. Os bidões são quatro por palete. As malhas fazem-se uma vez por cada tipo de carga.
    /// </summary>
    public sealed class RealLoad
    {
        public const string Cubos = "Cubos", Cilindros = "Cilindros", Barras = "Barras", Varões = "Varões", Rolos = "Rolos", Tábuas = "Tábuas", Chapas = "Chapas", Tubos = "Tubos", Fio = "Rolos de fio", Caixas = "Caixas", Sacos = "Sacos", Bidões = "Bidões";

        /// <summary>Altura de uma palete, e lado de uma unidade do jogo.</summary>
        const float Pallet = 0.114f, S = PartItem.Scale;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly Dictionary<(string, string, int), RealLoad> made = new Dictionary<(string, string, int), RealLoad>();

        public readonly Transform t;
        public readonly string substance, form;
        public int Pieces { get; private set; }
        public int Triangles { get; }
        /// <summary>Comprimento, altura e largura, com a palete ao centro.</summary>
        public Vector3 Size { get; }
        /// <summary>Peças a desenhar, quando a carga já vai a meio.</summary>
        readonly int want;
        readonly Link k, small;
        readonly Kit wood = new Kit();
        readonly Turned rounds = new Turned(), logs = new Turned();
        /// <summary>Pontos por onde a cinta passa, no plano dela.</summary>
        readonly List<Vector2> hull = new List<Vector2>();
        readonly string side, cut;
        readonly bool timber;
        /// <summary>Altura do tampo da palete.</summary>
        float top = Pallet;
        /// <summary>A cinta passa entre os tacos da palete, por baixo do tampo.</summary>
        float Under => top - 0.038f;

        /// <summary>Os tipos de carga que já foram feitos.</summary>
        public static IEnumerable<RealLoad> All => made.Values;

        public static Transform Make(string substance, string form, Transform parent) => Make(substance, form, 6, parent, out _);

        public static Transform Make(string substance, string form, int count, Transform parent, out RealLoad mould)
        {
            if (!made.TryGetValue((substance, form, count), out mould) || !mould.t) made[(substance, form, count)] = mould = new RealLoad(substance, form, count);
            return RealShelf.Copy(mould.t, parent);
        }

        RealLoad(string substance, string form, int count)
        {
            (this.substance, this.form, want) = (substance, form, count);
            timber = substance == "Madeira";
            (side, cut) = substance switch { "Ferro" => ("RealIron", "RealIronCut"), "Alumínio" => ("RealAluRaw", "RealAluCut"), "Vidro" => ("Glass", "Glass"), _ => ("RealCopper", "RealCopperCut") };
            // As barras e tábuas de ferro já vêm cortadas há tempo: os topos escureceram como o resto.
            if (substance == "Ferro" && form is Barras or Tábuas) cut = side;
            t = new GameObject($"{form} de {substance}").transform;
            (k, small) = (new Link("Carga", t), new Link("Miúdos", t));
            switch (form)
            {
                case Cubos: case Cilindros: Blocks(); break;
                case Barras: Bars(0.5f * S, 0.5f * S, 3, 2, 0); break;
                case Tábuas: Bars(0.5f * S, 0.12f * S, 2, 3, timber ? 0.024f : 0.004f); break;
                case Varões: Pyramid(0.2f * S, 0); break;
                case Rolos: Pyramid(0.3f * S, 0); break;
                case Tubos: Pyramid(0.25f * S, 0.18f * S); break;
                case Chapas: Sheets(); break;
                case Fio: Reels(); break;
                case Caixas: Boxes(); break;
                case Sacos: Sacks(); break;
                default: Drums(); break;
            }
            Triangles = k.Show() + small.Show();
            var g = wood.Build("Madeira", k.t);
            g.GetComponent<MeshRenderer>().sharedMaterial = Mats.Sample("RealPine");
            Triangles += g.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3 + rounds.Show("Madeira redonda", k.t, Mats.Sample("RealPine")) + logs.Show("Madeira dos topos", k.t, Mats.Sample("RealLog"));
            foreach (var r in small.t.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            RealShelf.Detail(t, new[] { k.t, small.t }, new[] { k.t }, 0.11f);
            Vector3 size = default;
            foreach (var f in k.t.GetComponentsInChildren<MeshFilter>())
            {
                var b = f.sharedMesh.bounds;
                size = Vector3.Max(size, new Vector3(Mathf.Max(-b.min.x, b.max.x) * 2, b.max.y, Mathf.Max(-b.min.z, b.max.z) * 2));
            }
            Size = size;
            RealShelf.Keep(t);
        }

        /// <summary>Número de 0 a 1 ao acaso, sempre igual para o mesmo.</summary>
        static float Any(float i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + 4.1f) * 43758.547f, 1);

        /// <summary>Molde de uma peça nova, com as suas próprias manchas.</summary>
        Mold One(string mat, Vector3 o, Vector3 x, Vector3 y, Vector3 z) => k.On(mat, o, x, y, z).Other(Any(Pieces + 0.5f) * 5, Any(Pieces + 0.8f) * 5);

        // ---------- Paletes, tabuleiros e cintas ----------

        /// <summary>Palete: três patins, nove tacos, três travessas e o tampo de tábuas, pregado.</summary>
        void Base(float lx, float lz)
        {
            float y = top - Pallet, bx = lx / 2 - 0.05f, bz = lz / 2 - 0.07f;
            for (int i = -1; i <= 1; i++)
            {
                wood.Box(new Vector3(i * bx, y + 0.01f, 0), new Vector3(0.1f, 0.02f, lz), Pal.WoodMid, 0.003f);
                wood.Box(new Vector3(i * bx, y + 0.087f, 0), new Vector3(0.1f, 0.018f, lz), Pal.WoodMid, 0.002f);
                for (int j = -1; j <= 1; j++) wood.Box(new Vector3(i * bx, y + 0.049f, j * bz), new Vector3(0.098f, 0.058f, 0.138f), Pal.WoodDark, 0.005f);
            }
            int n = Mathf.RoundToInt(lz / 0.135f);
            for (int i = 0; i < n; i++)
            {
                float z = ((i + 0.5f) / n - 0.5f) * (lz - 0.004f);
                wood.Box(new Vector3((Any(i + lx) - 0.5f) * 0.006f, y + 0.105f, z), new Vector3(lx, 0.018f, lz / n - 0.016f - Any(i) * 0.008f), Pal.WoodMid, 0.003f);
                for (int j = -1; j <= 1; j++)
                    foreach (int s in Sides) small.On("RealSteel", new Vector3(j * bx + (Any(i + j * 3 + s) - 0.5f) * 0.02f, top, z + s * 0.03f), X, Z, Y).Turn(6, (0, 0.0045f), (0.0007f, 0.004f), (0.0007f, 0));
            }
        }

        /// <summary>Tabuleiro de chapa zincada por baixo da palete, para apanhar a areia ou a tinta que cai.</summary>
        void Tray()
        {
            // Os garfos têm de caber por baixo.
            const float floor = 0.1f, lx = 0.64f, lz = 0.61f, rim = 0.18f;
            k.On("RealGalva", new Vector3(0, floor - 0.0015f, 0), X, -Z, Y).Plate(Mold.Rect(lx * 2, lz * 2, 0.004f, 1), -0.0015f, 0.0015f, 0, 1);
            foreach (int s in Sides)
            {
                foreach (var (p, u, n, l) in new[] { (Z * (s * lz), X, Z * s, lx), (X * (s * lx), Z, X * s, lz) })
                {
                    k.On("RealGalva", p + Y * ((floor - 0.003f + rim) / 2), u, Y, n).Plate(Mold.Rect(l * 2 + 0.003f, rim - floor + 0.003f, 0.002f, 1), -0.0015f, 0.0015f, 0, 1);
                    k.On("RealGalva", p + Y * rim - n * 0.011f, u, n, Y).Plate(Mold.Rect(l * 2 + 0.003f, 0.025f, 0.003f, 1), -0.0015f, 0.0015f, 0.0005f, 1);
                }
                // Pés, para os garfos entrarem por baixo.
                k.On("RealGalva", new Vector3(s * 0.5f, (floor - 0.003f) / 2, 0), X, Y, Z).Plate(Mold.Rect(0.1f, floor - 0.003f, 0.003f, 1), -lz + 0.02f, lz - 0.02f, 0.001f, 1);
            }
            top = floor + Pallet;
        }

        void Box(float a, float b, float y0, float y1)
        {
            foreach (float y in new[] { y0, y1 }) foreach (int s in Sides) hull.Add(new Vector2(a + s * b, y));
        }

        void Ring(float a, float y, float r)
        {
            for (int i = 0; i < 24; i++) hull.Add(new Vector2(a + Mathf.Cos(i * Mathf.PI / 12) * r, y + Mathf.Sin(i * Mathf.PI / 12) * r));
        }

        /// <summary>
        /// Cinta esticada à volta do que está em hull; u e v são os eixos desse plano. Laranja com fivela de roquete, ou fita
        /// de aço com o selo cravado.
        /// </summary>
        void Strap(Vector3 at, Vector3 u, Vector3 v, bool steel)
        {
            Vector3 w = Vector3.Cross(u, v);
            float half = steel ? 0.0085f : 0.019f, thick = steel ? 0.0014f : 0.0026f;
            var h = Hull(hull);
            var corners = new (float, float, float)[h.Count];
            for (int i = 0; i < corners.Length; i++) corners[i] = (h[i].x, h[i].y, 0.007f);
            var o = Mold.Round(3, corners);
            Vector2 mid = default;
            foreach (var p in o) mid += p / o.Length;
            var rows = new Vector3[4][];
            for (int r = 0; r < 4; r++)
            {
                rows[r] = new Vector3[o.Length + 1];
                for (int i = 0; i <= o.Length; i++)
                {
                    Vector2 a = o[(i + o.Length - 1) % o.Length], b = o[(i + 1) % o.Length], n = ((b - a) * 100).normalized, q = o[i % o.Length];
                    n = new Vector2(n.y, -n.x);
                    if (Vector2.Dot(n, q - mid) < 0) n = -n;
                    q += n * (r is 1 or 2 ? thick : -0.0005f);
                    rows[r][i] = at + u * q.x + v * q.y + w * (r < 2 ? -half : half);
                }
            }
            Vector3 centre = at + u * mid.x + v * mid.y;
            k.On(steel ? "RealSteel" : "RealStrap", default, X, Y, Z).Loft(rows, p => { var d = p - centre; return d - w * Vector3.Dot(d, w); });

            // A fivela fica no troço direito mais alto.
            int best = 0;
            float score = -99;
            for (int i = 0; i < o.Length; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % o.Length];
                float s = (a.y + b.y) / 2 + Mathf.Min((b - a).magnitude, 0.2f) * 3;
                if ((b - a).magnitude > 0.05f && s > score) (best, score) = (i, s);
            }
            Vector2 from = o[best], to = o[(best + 1) % o.Length], dir = (to - from).normalized, up = new Vector2(dir.y, -dir.x), c = Vector2.Lerp(from, to, (to - from).magnitude > 0.5f ? 0.3f : 0.5f);
            if (Vector2.Dot(up, c - mid) < 0) up = -up;
            Vector3 D = u * dir.x + v * dir.y, N = u * up.x + v * up.y, P = at + u * c.x + v * c.y + N * thick;
            if (steel) { small.On("RealGalva", P, D, w, N).Plate(Mold.Rect(0.03f, half * 2 + 0.004f, 0.002f, 1), -0.0005f, 0.002f, 0.0006f, 1); return; }
            // Roquete: duas faces de chapa, o veio onde a cinta enrola e o manípulo.
            foreach (int s in Sides) small.On("RealGalva", P + w * (s * (half + 0.003f)), D, N, w).Plate(Mold.Round(3, (-0.05f, 0, 0.003f), (0.05f, 0, 0.003f), (0.056f, 0.016f, 0.006f), (0.012f, 0.026f, 0.01f), (-0.05f, 0.014f, 0.005f)), -0.0012f, 0.0012f, 0.0004f, 1);
            small.On("RealBolt", P + N * 0.012f + D * 0.018f, D, N, w).Turn(12, (-half - 0.007f, 0), (-half - 0.007f, 0.0065f), (half + 0.007f, 0.0065f), (half + 0.007f, 0));
            small.On("RealStrap", P + N * 0.013f + D * 0.018f, D, N, w).Turn(14, (-half + 0.002f, 0), (-half + 0.002f, 0.011f), (half - 0.002f, 0.011f), (half - 0.002f, 0));
            small.On("RealFrame", P + N * 0.022f - D * 0.016f, D, w, N).Plate(Mold.Rect(0.058f, half * 2, 0.005f, 2), -0.002f, 0.003f, 0.001f, 1);
        }

        /// <summary>Contorno de fora de um monte de pontos.</summary>
        static List<Vector2> Hull(List<Vector2> points)
        {
            var p = new List<Vector2>(points);
            p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                foreach (var q in p)
                {
                    while (h.Count >= start + 2)
                    {
                        Vector2 a = h[h.Count - 2], b = h[h.Count - 1];
                        if ((b.x - a.x) * (q.y - a.y) - (b.y - a.y) * (q.x - a.x) > 1e-6f) break;
                        h.RemoveAt(h.Count - 1);
                    }
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
                p.Reverse();
            }
            return h;
        }

        // ---------- Peças ----------

        /// <summary>Uma peça a direito ao longo de z, com os topos acabados de cortar. o é o meio.</summary>
        void Bar(Vector3 o, float w, float h, float length)
        {
            if (timber) wood.Box(o, new Vector3(w, h, length), Pal.WoodLight, 0.004f);
            else
            {
                var shape = Mold.Rect(w, h, Mathf.Min(0.012f, h * 0.2f), 3);
                One(side, o, X, Y, Z).Plate(shape, -length / 2 + 0.002f, length / 2 - 0.002f);
                foreach (int s in Sides) One(cut, o + Z * (s * (length / 2 - 0.002f)), X, Y, Z * s).Plate(shape, -0.001f, 0.002f, 0.002f, 0.4f);
            }
            Pieces++;
        }

        /// <summary>Peça redonda, maciça ou furada, ao longo de z.</summary>
        void Round(Vector3 o, Vector3 x, Vector3 y, Vector3 z, float r, float bore, float length)
        {
            const int n = 44;
            float e = length / 2, b = Mathf.Min(0.004f, r * 0.03f);
            if (timber) rounds.Turn(n, o, x, y, z, 1 / S, new Vector3(0.12f + Any(Pieces) * 0.16f, Any(Pieces + 9) * 0.2f - 0.1f, Pieces * 1.7f), false, (-e, 0), (-e, r - b), (-e + b, r), (e - b, r), (e, r - b), (e, 0));
            else
            {
                One(side, o, x, y, z).Turn(n, (-e + b, r), (e - b, r));
                if (bore > 0) One(side, o, x, y, z).Turn(n, (e - b, bore), (-e + b, bore));
                foreach (int s in Sides)
                {
                    var end = One(cut, o, x * s, y, z * s);
                    if (bore > 0) end.Turn(n, (e - b, r), (e, r - b), (e, bore + b), (e - b, bore));
                    else end.Turn(n, (e - b, r), (e, r - b), (e, 0));
                }
            }
            Pieces++;
        }

        /// <summary>Tronco: casca torta com placas, e nos topos a madeira com os anéis à volta da medula.</summary>
        void Log(Vector3 o, float r, float length)
        {
            const int around = 60, along = 18;
            float seed = Pieces * 7.3f, turn = Any(Pieces) * 6;
            int no = Pieces;
            var rows = new Vector3[along + 3][];
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = new Vector3[around + 1];
                float u = Mathf.Clamp01((i - 1) / (float)along), z = (u - 0.5f) * length;
                bool rim = i == 0 || i == rows.Length - 1;
                for (int j = 0; j <= around; j++)
                {
                    float a = j % around * Mathf.PI * 2 / around + turn, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                    float big = Mathf.PerlinNoise(cs * 0.9f + seed + 20, sn * 0.9f + z * 1.1f + 30), rough = Mathf.PerlinNoise(cs * 5 + seed + 50, sn * 5 + z * 4 + 70);
                    float q = r * (0.9f + big * 0.07f + rough * 0.03f) * (rim ? 0.935f : 1);
                    rows[i][j] = o + new Vector3(cs * q, sn * q, z);
                }
            }
            k.On("RealBark", default, X, Y, Z).Loft(rows, p => new Vector3(p.x - o.x, p.y - o.y, 0), false, (i, j) => new Vector2(j / (float)around, Mathf.Clamp01((i - 1) / (float)along) * length / (Mathf.PI * 2 * r) + no * 0.31f));
            var pith = new Vector3(0.03f, 0.02f, Pieces * 1.7f);
            logs.Face(rows[0], o - Z * (length / 2), Vector3.back, o, 3.4f / S, pith);
            logs.Face(rows[rows.Length - 1], o + Z * (length / 2), Vector3.forward, o, 3.4f / S, pith);
            Pieces++;
        }

        // ---------- Cargas ----------

        /// <summary>Onde ficam seis blocos: quatro em baixo e dois em cima, atrás, para se verem os de baixo.</summary>
        Vector3 Six(int i, float cell, float h) => new Vector3((i % 2 - 0.5f) * cell, top + h * (i < 4 ? 0.5f : 1.5f), (i < 2 ? 0.5f : -0.5f) * cell);

        void StrapColumns(float cell, float h, bool steel)
        {
            foreach (int s in Sides)
            {
                // Nesta coluna: a de trás de tudo, a da frente e a de cima, se ainda lá estiverem.
                int i = s < 0 ? 0 : 1;
                if (i >= want) continue;
                hull.Clear();
                Box(0, cell, Under, top);
                Box(cell / 2, cell / 2, top, top + h);
                if (i + 2 < want) Box(-cell / 2, cell / 2, top, top + h);
                if (i + 4 < want) Box(-cell / 2, cell / 2, top, top + h * 2);
                Strap(X * (s * cell * 0.46f), Z, Y, steel);
            }
        }

        /// <summary>Cubos, ou cilindros de pé.</summary>
        void Blocks()
        {
            const float a = 0.99f * S, cell = a + 0.014f;
            Base(1.2f, 1.2f);
            for (int i = 0; i < want; i++)
            {
                var p = Six(i, cell, a);
                if (form == Cilindros) { Round(p, X, -Z, Y, a / 2, 0, a); continue; }
                if (timber) { wood.At(p, Quaternion.Euler(0, i % 3 == 1 ? 0 : 90, 0)).Box(default, Vector3.one * a, Pal.WoodLight, 0.006f); wood.Reset(); }
                else One(side, p, X, Y, Z).Plate(Mold.Rect(a, a, 0.018f, 4), -a / 2, a / 2, 0.007f, 0.6f);
                Pieces++;
            }
            StrapColumns(cell, a, !timber);
        }

        /// <summary>Barras ou tábuas em camadas, com os topos para a frente. Na madeira serrada há ripas entre elas.</summary>
        void Bars(float w, float h, int across, int rows, float gap)
        {
            const float length = 1.2f * S;
            float step = w + 0.006f, wide = across * step, lx = Mathf.Max(0.8f, wide + 0.12f);
            Base(lx, 0.8f);
            rows = Mathf.CeilToInt(want / (float)across);
            for (int i = 0; i < want; i++)
                Bar(new Vector3((i % across - (across - 1) / 2f) * step, top + h / 2 + i / across * (h + gap + 0.001f), (Any(i + w) - 0.5f) * 0.02f), w * 0.99f, h, length);
            float high = top + rows * h + (rows - 1) * (gap + 0.001f);
            if (gap > 0.01f) for (int r = 1; r < rows; r++) foreach (int s in Sides) wood.Box(new Vector3(0, top + r * (h + gap + 0.001f) - gap / 2, s * 0.25f), new Vector3(wide + 0.02f, gap, 0.035f), Pal.WoodMid, 0.002f);
            foreach (int s in Sides)
            {
                hull.Clear();
                Box(0, lx / 2, Under, top);
                // A última camada pode estar a meio.
                float last = (want - (rows - 1) * across) * step;
                if (rows > 1) Box(0, wide / 2, top, high - h - gap);
                Box((last - wide) / 2, last / 2, top, high);
                Strap(Z * (s * 0.165f), X, Y, !timber);
            }
        }

        /// <summary>Varões, tarugos, troncos ou tubos: três, dois e um, com calços dos lados.</summary>
        void Pyramid(float r, float bore)
        {
            const float length = 1.2f * S;
            float d = r * 2 + 0.002f, rise = d * 0.8661f, lx = Mathf.Max(0.8f, d * 3 + 0.1f);
            Base(lx, 0.8f);
            hull.Clear();
            Box(0, lx / 2, Under, top);
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 3 - row && Pieces < want; i++)
                {
                    var p = new Vector3((i - (2 - row) / 2f) * d, top + r + row * rise, (Any(Pieces + r) - 0.5f) * 0.03f);
                    Ring(p.x, p.y, r);
                    if (timber && form == Rolos) { Log(p, r, length); continue; }
                    float a = Pieces * 1.3f;
                    Round(p, new Vector3(Mathf.Cos(a), Mathf.Sin(a)), new Vector3(-Mathf.Sin(a), Mathf.Cos(a)), Z, r, bore, length);
                }
            foreach (int s in Sides)
            {
                foreach (int z in Sides)
                {
                    // Calço encostado à peça de fora, deitado para ela.
                    wood.At(new Vector3(s * r * 0.86f + (s < 0 ? -d : (Mathf.Min(want, 3) - 2) * d), top + r * 0.2f, z * 0.28f), Quaternion.Euler(0, 0, s * 38)).Box(default, new Vector3(r * 0.5f, r * 0.34f, 0.1f), Pal.WoodMid, 0.004f);
                    wood.Reset();
                }
                Strap(Z * (s * 0.165f), X, Y, !timber);
            }
        }

        /// <summary>Chapas ou placas empilhadas, com cantoneiras de cartão por baixo das cintas.</summary>
        void Sheets()
        {
            const float lx = 1.2f * S, lz = S, h = 0.08f * S, gap = 0.0012f;
            Base(0.84f, 0.7f);
            for (int i = 0; i < want; i++)
            {
                var p = new Vector3((Any(i + 2) - 0.5f) * 0.012f, top + h / 2 + i * (h + gap), (Any(i + 5) - 0.5f) * 0.01f);
                if (timber) wood.Box(p, new Vector3(lx, h, lz), Pal.WoodLight, 0.003f);
                else One(side, p, X, -Z, Y).Plate(Mold.Rect(lx, lz, 0.004f, 2), -h / 2, h / 2, 0.003f, 0.8f);
                Pieces++;
            }
            float high = top + want * (h + gap);
            foreach (int s in Sides)
            {
                float x = s * 0.2f;
                hull.Clear();
                Box(0, 0.35f, Under, top);
                Box(0, lz / 2 + 0.013f, top, high + 0.005f);
                foreach (int z in Sides)
                {
                    k.On("RealCard", new Vector3(x, (top + high) / 2, z * (lz / 2 + 0.009f)), X, Y, Z).Plate(Mold.Rect(0.085f, high - top + 0.006f, 0.002f, 1), -0.0025f, 0.0025f, 0.0005f);
                    k.On("RealCard", new Vector3(x, high + 0.0025f, z * (lz / 2 - 0.029f)), X, Z, Y).Plate(Mold.Rect(0.085f, 0.081f, 0.002f, 1), -0.0022f, 0.0022f, 0.0005f);
                }
                Strap(X * x, Z, Y, !timber);
            }
        }

        /// <summary>Rolos de fio em carretos de madeira.</summary>
        void Reels()
        {
            const float r = 0.285f, h = 0.4f, flange = 0.02f, cell = r * 2 + 0.014f;
            const int turns = 15;
            Base(1.2f, 1.2f);
            for (int i = 0; i < want; i++)
            {
                // Um rolo sozinho vai ao meio da palete.
                var p = want == 1 ? Y * (top + h / 2) : Six(i, cell, h);
                foreach (int s in Sides)
                    rounds.Turn(36, p + Y * (s * (h / 2 - flange / 2)), X, -Z, Y, 1 / S, new Vector3(0.4f + Any(i) * 0.3f, 0.2f, i * 2.3f + s), true, (-flange / 2, 0), (-flange / 2, r - 0.003f), (-flange / 2 + 0.003f, r), (flange / 2 - 0.003f, r), (flange / 2, r - 0.003f), (flange / 2, 0));
                small.On("RealBlack", p + Y * (h / 2), X, -Z, Y).Turn(18, (0, 0.035f), (0.0008f, 0.035f), (0.0008f, 0));
                for (int b = 0; b < 4; b++) small.On("RealBolt", p + new Vector3(Mathf.Cos(b * 1.571f + i), 0, Mathf.Sin(b * 1.571f + i)) * 0.1f + Y * (h / 2), X, -Z, Y).Bolt(0.018f, b);
                // Cada volta do fio é uma onda no perfil.
                float low = -h / 2 + flange, pitch = (h - flange * 2) / turns;
                var line = new List<(float, float)>();
                for (int w = 0; w < turns; w++)
                {
                    line.Add((low + w * pitch, r - 0.034f));
                    line.Add((low + (w + 0.28f) * pitch, r - 0.0255f));
                    line.Add((low + (w + 0.72f) * pitch, r - 0.0255f));
                }
                line.Add((low + turns * pitch, r - 0.034f));
                One("RealCopper", p, X, -Z, Y).Turn(36, line.ToArray());
                Pieces++;
            }
            if (want > 1) StrapColumns(cell, h, true);
        }

        /// <summary>Caixas de areia: tábuas com cantos de aço, cheias quase até cima, num tabuleiro que apanha a que cai.</summary>
        void Boxes()
        {
            const float a = 0.95f * S, h = 0.6f * S, wall = 0.026f, cell = a + 0.016f;
            Tray();
            Base(1.2f, 1.14f);
            for (int i = 0; i < want; i++)
            {
                var p = Six(i, cell, h);
                for (int b = -1; b <= 1; b++)
                    foreach (int s in Sides)
                    {
                        float y = p.y + b * h / 3;
                        wood.Box(new Vector3(p.x, y, p.z + s * (a - wall) / 2), new Vector3(a, h / 3 - 0.003f, wall), Pal.WoodLight, 0.003f);
                        wood.Box(new Vector3(p.x + s * (a - wall) / 2, y, p.z), new Vector3(wall, h / 3 - 0.003f, a - wall * 2), Pal.WoodLight, 0.003f);
                    }
                foreach (int sx in Sides)
                    foreach (int sz in Sides)
                        foreach (int b in Sides)
                        {
                            Vector3 c = new Vector3(p.x + sx * a / 2, p.y + b * h / 3, p.z + sz * a / 2);
                            foreach (var (q, n, u) in new[] { (c - X * (sx * 0.032f), Z * sz, X), (c - Z * (sz * 0.032f), X * sx, Z) })
                            {
                                k.On("RealFrame", q, u, Y, n).Plate(Mold.Rect(0.066f, 0.052f, 0.003f, 1), -0.0005f, 0.0022f, 0.0006f, 1);
                                foreach (int e in Sides) small.On("RealBolt", q + u * (e * 0.018f) + n * 0.0022f, u, Y, n).Turn(8, (0, 0.006f), (0.002f, 0.005f), (0.003f, 0));
                            }
                        }
                // As caixas que têm outra por cima estão rasas.
                Sand(p + Y * (h / 2 - 0.03f), a / 2 - wall - 0.0005f, i is 2 or 3 && i + 2 < want ? 0.004f : 0.055f, i);
                Pieces++;
            }
            StrapColumns(cell, h, false);
        }

        void Sand(Vector3 o, float half, float heap, int seed)
        {
            const int n = 16;
            var rows = new Vector3[n + 1][];
            for (int i = 0; i <= n; i++)
            {
                rows[i] = new Vector3[n + 1];
                for (int j = 0; j <= n; j++)
                {
                    float x = j * 2f / n - 1, z = i * 2f / n - 1, far = Mathf.Clamp01(1 - new Vector2(x + 0.1f, z - 0.08f).magnitude * 0.86f);
                    float y = heap * Mathf.SmoothStep(0, 1, far) * 1.3f + (Mathf.PerlinNoise(x * 2.2f + seed * 3 + 9, z * 2.2f + 5) - 0.5f) * Mathf.Min(heap, 0.03f);
                    rows[i][j] = o + new Vector3(x * half, y, z * half);
                }
            }
            k.On("RealSand", default, X, Y, Z).Loft(rows, _ => Vector3.up, false, (i, j) => new Vector2(rows[i][j].x + seed * 0.37f, rows[i][j].z));
        }

        /// <summary>Grão de plástico em sacos transparentes, três camadas de dois.</summary>
        void Sacks()
        {
            const float length = 1.14f, deep = 0.575f, high = 0.215f, step = 0.178f;
            const int along = 34, around = 40;
            Base(1.2f, 1.2f);
            for (int n = 0; n < want; n++)
            {
                int no = n;
                var o = new Vector3((Any(n) - 0.5f) * 0.02f, top + high * 0.41f + n / 2 * step, (n % 2 == 0 ? 0.293f : -0.293f) + (Any(n + 4) - 0.5f) * 0.01f);
                var rows = new Vector3[along + 1][];
                for (int i = 0; i <= along; i++)
                {
                    rows[i] = new Vector3[around + 1];
                    // Mais pontos junto às pontas, que é onde o saco curva.
                    float u = Mathf.Sin((i / (float)along - 0.5f) * Mathf.PI), x = u * length / 2, body = Mathf.Pow(Mathf.Max(0, 1 - Mathf.Pow(Mathf.Abs(u), 7)), 0.55f);
                    for (int j = 0; j <= around; j++)
                    {
                        float a = j % around * Mathf.PI * 2 / around, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                        float lump = 1 + (Mathf.PerlinNoise(x * 5 + n * 5 + 9, cs * 1.4f + sn + 7) - 0.5f) * 0.13f, pucker = Mathf.Sin(a * 11 + n) * 0.003f * Mathf.Pow(Mathf.Abs(u), 6);
                        float z = Mathf.Sign(cs) * Mathf.Pow(Mathf.Abs(cs), 0.62f) * deep / 2 * Mathf.Lerp(0.93f, 1, body), y = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 0.72f) * (high / 2 * body * lump + 0.0025f);
                        rows[i][j] = o + new Vector3(x, Mathf.Clamp(y + pucker, -high * 0.41f, high * 0.46f), z);
                    }
                }
                k.On("RealGrain", default, X, Y, Z).Other(0, 0).Loft(rows, p => new Vector3(0, (p.y - o.y) * 2.5f, p.z - o.z), false, (i, j) => new Vector2(rows[i][j].x + no * 0.43f, j / (float)around * 1.5f + no * 0.21f));
                // Pontas soldadas.
                foreach (int s in Sides) k.On("RealGrain", o + X * (s * (length / 2 + 0.01f)), X, -Z, Y).Other(n * 0.3f, 0).Plate(Mold.Rect(0.034f, deep * 0.93f, 0.004f, 1), -0.0014f, 0.0014f, 0.0005f);
                Pieces++;
            }
            float high2 = top + high * 0.87f + (want - 1) / 2 * step;
            hull.Clear();
            Box(0, 0.6f, Under, top);
            Box(0, 0.585f, top + 0.05f, high2 - 0.06f);
            Box(0, 0.5f, top, high2);
            // Com um saco a mais de um lado, a cinta já foi cortada.
            if (want % 2 == 0) foreach (int s in Sides) Strap(X * (s * 0.27f), Z, Y, false);
        }

        /// <summary>Quatro bidões com a faixa da cor da tinta, numa palete dentro de um tabuleiro que apanha os pingos.</summary>
        void Drums()
        {
            const float r = 0.272f, h = 0.86f, q = r - 0.009f;
            Tray();
            Base(1.2f, 1.14f);
            string ink = "RealInk" + form.Substring(Bidões.Length + 1) switch { "vermelhos" => "Red", "amarelos" => "Yellow", "azuis" => "Blue", "brancos" => "White", _ => "Black" };
            hull.Clear();
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3((i % 2 - 0.5f) * 0.562f, top, (i / 2 - 0.5f) * -0.562f);
                float turn = Any(i + 3) * 6, b1 = h * 0.335f, b2 = h * 0.665f;
                Vector3 a = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)), b = Vector3.Cross(a, Y);
                // Chapa com nervuras e dois aros salientes, e a tampa metida para dentro.
                One("RealDrum", p, a, b, Y).Turn(52, (0.014f, 0), (0.014f, q - 0.004f))
                    .Turn(52, (0, q - 0.004f), (0, q + 0.004f), (0.012f, q + 0.005f), (0.016f, q), (0.04f, q), (0.048f, q + 0.003f), (0.056f, q), (0.066f, q), (0.074f, q + 0.003f), (0.082f, q), (b1 - 0.016f, q), (b1 - 0.006f, r), (b1 + 0.006f, r), (b1 + 0.016f, q))
                    .Turn(52, (b2 - 0.016f, q), (b2 - 0.006f, r), (b2 + 0.006f, r), (b2 + 0.016f, q), (h - 0.082f, q), (h - 0.074f, q + 0.003f), (h - 0.066f, q), (h - 0.03f, q))
                    .Turn(52, (h - 0.004f, q + 0.002f), (h, q - 0.002f), (h, q - 0.008f), (h - 0.012f, q - 0.012f), (h - 0.012f, 0));
                One(ink, p, a, b, Y).Turn(52, (b1 + 0.016f, q), (b2 - 0.016f, q));
                // Aro de aperto com o fecho, e os dois bujões.
                k.On("RealGalva", p, a, b, Y).Turn(52, (h - 0.03f, q), (h - 0.028f, q + 0.006f), (h - 0.02f, q + 0.0085f), (h - 0.012f, q + 0.0085f), (h - 0.004f, q + 0.006f), (h - 0.002f, q + 0.001f));
                foreach (int s in Sides) small.On("RealGalva", p + a * (q + 0.016f) + b * (s * 0.022f) + Y * (h - 0.016f), Y, a, b).Plate(Mold.Rect(0.022f, 0.02f, 0.003f, 1), -0.002f, 0.002f, 0.0005f, 1);
                small.On("RealBolt", p + a * (q + 0.018f) + Y * (h - 0.016f), Y, a, b).Turn(8, (-0.04f, 0), (-0.04f, 0.0045f), (0.04f, 0.0045f), (0.04f, 0)).Nut(0.024f, 0.013f, 0.008f).Nut(-0.034f, 0.013f, 0.008f);
                foreach (var (s, size) in new[] { (1, 0.031f), (-1, 0.018f) }) small.On("RealGalva", p + b * (s * 0.17f) + Y * (h - 0.012f), a, b, Y).Turn(20, (0, size), (0.006f, size), (0.008f, size - 0.003f), (0.005f, size - 0.006f), (0.005f, 0));
                for (int c = 0; c < 24; c++) hull.Add(new Vector2(p.x + Mathf.Cos(c * Mathf.PI / 12) * r, p.z + Mathf.Sin(c * Mathf.PI / 12) * r));
                Pieces++;
            }
            Strap(Y * (top + h * 0.5f), X, Z, false);
        }

        // ---------- Madeira torneada ----------

        /// <summary>Peças redondas para o material da madeira, que precisa de saber onde cada ponto estava dentro do tronco.</summary>
        sealed class Turned
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(), trunk = new List<Vector3>();
            readonly List<Color> look = new List<Color>();
            readonly List<int> tr = new List<int>();

            /// <param name="across">O veio vai de lado a lado do disco, e não ao longo do eixo.</param>
            public void Turn(int sides, Vector3 o, Vector3 x, Vector3 y, Vector3 z, float rings, Vector3 pith, bool across, params (float z, float r)[] p)
            {
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    Vector2 e = (new Vector2(p[i + 1].z - p[i].z, p[i + 1].r - p[i].r) * 100).normalized;
                    for (int j = 0; j <= sides; j++)
                    {
                        float a = j * Mathf.PI * 2 / sides, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                        Vector3 g = new Vector3(e.x * cs, e.x * sn, -e.y);
                        foreach (var (h, r) in new[] { p[i], p[i + 1] })
                        {
                            Vector3 q = new Vector3(r * cs, r * sn, h);
                            Put(o + x * q.x + y * q.y + z * q.z, x * g.x + y * g.y + z * g.z, (across ? new Vector3(q.z, q.y, q.x) : q) * rings + pith, Mathf.Abs(across ? g.x : g.z));
                        }
                        int c = v.Count;
                        if (j > 0) { Tri(c - 4, c - 3, c - 1); Tri(c - 4, c - 1, c - 2); }
                    }
                }
            }

            /// <summary>Topo de um tronco com o contorno dado.</summary>
            public void Face(Vector3[] rim, Vector3 middle, Vector3 normal, Vector3 o, float rings, Vector3 pith)
            {
                int c = v.Count;
                Put(middle, normal, (middle - o) * rings + pith, 1);
                foreach (var p in rim)
                {
                    Put(p, normal, (p - o) * rings + pith, 1);
                    if (v.Count - c > 2) Tri(c, v.Count - 2, v.Count - 1);
                }
            }

            void Put(Vector3 p, Vector3 normal, Vector3 at, float end)
            {
                v.Add(p);
                n.Add(normal.normalized);
                trunk.Add(at);
                look.Add(new Color(end, 0.06f, 0.1f));
            }

            void Tri(int a, int b, int c)
            {
                Vector3 g = Vector3.Cross((v[b] - v[a]) * 100, (v[c] - v[a]) * 100);
                if (g.sqrMagnitude < 1e-10f) return;
                if (Vector3.Dot(g, n[a] + n[b] + n[c]) < 0) (b, c) = (c, b);
                tr.Add(a); tr.Add(b); tr.Add(c);
            }

            public int Show(string name, Transform parent, Material mat)
            {
                if (tr.Count == 0) return 0;
                var mesh = new Mesh { name = name };
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetUVs(1, trunk);
                mesh.SetColors(look);
                mesh.SetTriangles(tr, 0);
                mesh.RecalculateBounds();
                Kit.Show(name, parent, mesh, mat);
                return tr.Count / 3;
            }
        }
    }
}
