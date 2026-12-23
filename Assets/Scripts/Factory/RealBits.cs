using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Brocas como as verdadeiras, em metros. Até 10 cm de largura é uma broca em espiral, com ponta para madeira (bico no meio
    /// e esporas na borda) ou para metal (cone de 118°); acima é uma serra de copo, com broca-guia no meio. Nas duas, y = 0 é o
    /// pé, que entra na bucha, e a ponta fica para -Y.
    /// Crescem sem esticar: a espiral tem sempre o mesmo ângulo (30°), por isso numa broca mais larga cada volta é mais
    /// comprida; num copo maior há mais dentes, todos do mesmo tamanho.
    /// </summary>
    public static class RealBits
    {
        public enum Tip { Madeira, Metal }

        const string Dark = "RealBitDark", Ground = "RealBitGround", Steel = "RealSteel";
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        /// <summary>Acima desta largura já não há broca em espiral: é serra de copo.</summary>
        public const float MaxTwist = 0.1f;
        /// <summary>Comprimento verdadeiro de uma broca em espiral com esta largura: 20 cm com 2 cm, 50 cm com 10 cm.</summary>
        public static float Length(float wide) => Mathf.Lerp(0.2f, 0.5f, Mathf.InverseLerp(0.02f, 0.1f, wide));

        // ---------- Broca em espiral ----------

        /// <summary>Parte da volta (0 a 1, de meia volta) onde acaba a fita, e onde o canal é mais fundo.</summary>
        const float Land = 0.4f, Deep = 0.56f;

        /// <summary>
        /// Corte da broca, meia volta de cada vez: a fita (com a guia rente à parede do furo e o resto um pouco mais fino), o
        /// canal com o calcanhar redondo, e a face da frente quase a pique, que acaba na aresta que corta. t vai de 0 a 1 em
        /// cada meia volta; a aresta fica em t = 0. Os pontos repetidos fazem as arestas vivas.
        /// </summary>
        static List<(float t, float r)> Half(float R, float c)
        {
            bool rough = Mold.Rough;
            float body = R * 0.968f;
            var half = new List<(float, float)>();
            float T(float u) => Land + (1 - Land) * u;
            half.Add((0, R));
            if (!rough) half.Add((0.05f, R));
            half.Add((0.056f, body));
            if (!rough) { half.Add((0.11f, body)); half.Add((0.2f, body)); half.Add((0.3f, body)); }
            half.Add((Land, body));
            foreach (float u in rough ? new[] { 0.3f } : new[] { 0.08f, 0.18f, 0.3f, 0.42f, 0.5f })
            {
                float q = Mathf.Cos(Mathf.PI * 0.5f * u / Deep);
                half.Add((T(u), c + (body - c) * q * q));
            }
            half.Add((T(Deep), c));
            foreach (float w in rough ? new[] { 0.5f, 0.87f } : new[] { 0.25f, 0.45f, 0.62f, 0.76f, 0.87f, 0.94f, 0.98f })
                half.Add((T(Deep + (1 - Deep) * w), c + (R - c) * (1 - Mathf.Sqrt(Mathf.Max(0, 1 - w * w)))));
            half.Add((1, R));
            return half;
        }

        /// <summary>Onde está a aresta que corta, a esta distância do meio. Mais para dentro do que o canal, é o fundo dele.</summary>
        static float LipAt(float rr, float R, float c)
        {
            if (rr <= c) return Land + (1 - Land) * Deep;
            float f = Mathf.Clamp01((rr - c) / (R - c)), w = Mathf.Sqrt(Mathf.Max(0, 1 - (1 - f) * (1 - f)));
            return Land + (1 - Land) * (Deep + (1 - Deep) * w);
        }

        /// <summary>Quanto um ponto da ponta fica atrás da aresta, em radianos.</summary>
        static float Behind(float t, float rr, float R, float c)
        {
            float d = t - LipAt(rr, R, c);
            if (d < -1e-4f) d += 1;
            return Mathf.Max(0, d) * Mathf.PI;
        }

        /// <summary>
        /// Quanto a ponta desce abaixo da aresta, neste sítio. Metal: cone de 118°, que sobe atrás da aresta para ela cortar.
        /// Madeira: arestas direitas, o bico no meio que centra o furo, e as esporas na borda que cortam as fibras.
        /// </summary>
        static float Lift(Tip tip, float rr, float behind, float R)
        {
            if (tip == Tip.Metal) return 0.6f * (R - rr) - behind * rr * 0.2f;
            float p = -behind * rr * 0.12f, spur = 0.24f * R;
            if (rr < spur) p += 0.5f * R * (1 - rr / spur);
            if (rr > 0.8f * R && behind < 0.4f) p += 0.24f * R * ((rr - 0.8f * R) / (0.2f * R)) * (1 - behind / 0.4f);
            return p;
        }

        static Vector3 At(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);

        /// <summary>Raio da haste: nas brocas largas é mais fina, para caber na bucha.</summary>
        public static float ShankR(float r) => Mathf.Min(r, 0.016f);
        /// <summary>Comprimento da parte com canais: 64% da broca inteira, e nas finas no máximo 11 vezes a largura.</summary>
        public static float Flute(float r) => Mathf.Min(0.64f * Length(2 * r), 22 * r);
        /// <summary>Da ponta até onde começa a haste, em Head. most corta os canais, para caber num comprimento mais curto.</summary>
        public static float HeadLength(float r, float most = 9)
        {
            float s = ShankR(r);
            return Fluted(r, most) + r * 0.9f + (s < r ? 0.002f + (r - s) * 1.2f : 0);
        }

        static float Fluted(float r, float most)
        {
            float s = ShankR(r), extra = r * 0.9f + (s < r ? 0.002f + (r - s) * 1.2f : 0);
            return Mathf.Clamp(most - extra, Mathf.Min(r * 2, Flute(r)), Flute(r));
        }

        /// <summary>Broca em espiral de raio r, inteira, do pé em y = 0 até à ponta em y = -length. A haste lisa é um terço.</summary>
        internal static void Twist(Link k, float r, float length, Tip tip) => Body(k, r, length, Mathf.Min(length * 0.64f, length - 0.025f), tip, true);

        /// <summary>
        /// Para o jogo: só a parte com canais, sempre do mesmo tamanho. O pé (y = 0) é onde começa a haste; a ponta fica em
        /// y = -HeadLength(r, most). A haste vem à parte (Shank), para se poder esticar. Com most, os canais encurtam até
        /// caber (nunca menos que a largura): dá jeito numa broca que vai pouco abaixo da bucha.
        /// </summary>
        internal static void Head(Link k, float r, Tip tip, float most = 9) => Body(k, r, HeadLength(r, most), Fluted(r, most), tip, false);

        /// <summary>Haste lisa de y = 0 a y = 1, para esticar em y por cima de Head.</summary>
        internal static void Shank(Link k, float r) => k.On(Dark, default, X, Z, Y).Turn(Mold.Rough ? 8 : 28, (0, ShankR(r)), (1, ShankR(r)));

        static void Body(Link k, float r, float length, float flute, Tip tip, bool whole)
        {
            float c = r * 0.19f, turn = Mathf.Tan(30 * Mathf.Deg2Rad) / r;
            var half = Half(r, c);
            int h = half.Count, n = h * 2;
            var th = new float[n];
            var tl = new float[n];
            var rho = new float[n];
            for (int j = 0; j < n; j++) (tl[j], rho[j], th[j]) = (half[j % h].t, half[j % h].r, (half[j % h].t + j / h) * Mathf.PI);
            Vector3 P(int j, float rr, float y) => At(th[j] + (y + length) * turn, rr, y);

            float top = -length + flute, run = r * 0.9f;
            var low = new float[n];
            for (int j = 0; j < n; j++) low[j] = -length - Lift(tip, rho[j], Behind(tl[j], rho[j], r, c), r);
            int along = Mold.Rough ? 4 : Mathf.Clamp(Mathf.CeilToInt(flute * turn / (Mathf.PI * 2) * (r < 0.006f ? 12 : 30)), 6, 60), blend = Mold.Rough ? 1 : 6;
            var rows = new Vector3[along + 1 + blend][];
            for (int i = 0; i <= along; i++)
            {
                rows[i] = new Vector3[n];
                for (int j = 0; j < n; j++) rows[i][j] = P(j, rho[j], Mathf.Lerp(low[j], top, i / (float)along));
            }
            // O canal acaba numa curva e a broca fica redonda até à haste.
            for (int b = 1; b <= blend; b++)
            {
                float q = b / (float)blend, y = top + run * q, e = q * q * (3 - 2 * q);
                rows[along + b] = new Vector3[n];
                for (int j = 0; j < n; j++) rows[along + b][j] = P(j, Mathf.Lerp(rho[j], r, e), y);
            }
            System.Func<Vector3, Vector3> side = p => new Vector3(p.x, 0, p.z);
            if (Mold.Rough) k.On(Dark, default, X, Y, Z).Loft(rows, side);
            else
                // A guia de cada fita é retificada e brilha; o resto é aço escurecido.
                for (int f = 0; f < 2; f++)
                {
                    k.On(Ground, default, X, Y, Z).Loft(Columns(rows, f * h, f * h + 1), side);
                    k.On(Dark, default, X, Y, Z).Loft(Columns(rows, f * h + 1, f * h + h - 1), side);
                }

            // A ponta, afiada: os anéis vão da borda até ao meio, cada um com a altura da ponta naquele sítio.
            var rings = Mold.Rough ? new[] { 1, 0.6f, 0.25f, 0 } : new[] { 1, 0.97f, 0.93f, 0.88f, 0.82f, 0.76f, 0.66f, 0.52f, 0.4f, 0.3f, 0.24f, 0.18f, 0.12f, 0.06f, 0 };
            var cap = new Vector3[rings.Length][];
            for (int i = 0; i < rings.Length; i++)
            {
                cap[i] = new Vector3[n + 1];
                for (int j = 0; j <= n; j++)
                {
                    int q = j % n;
                    float rr = rings[i] * rho[q], y = -length - Lift(tip, rr, Behind(tl[q], rr, r, c), r);
                    cap[i][j] = P(q, rr, y);
                }
            }
            // Do meio para a borda, para a face ficar virada para baixo.
            System.Array.Reverse(cap);
            k.On(Ground, default, X, Y, Z).Loft(cap, p => new Vector3(p.x, -r, p.z));
            // Haste lisa, com a ponta chanfrada. Nas brocas largas a haste é mais fina, para caber na bucha.
            float shank = ShankR(r), neck = top + run + (shank < r ? 0.002f + (r - shank) * 1.2f : 0);
            var line = new List<(float z, float r)> { (top + run - 0.001f, r) };
            if (shank < r) { line.Add((top + run + 0.002f, r)); line.Add((neck, shank)); }
            if (whole) { line.Add((-0.0015f, shank)); line.Add((0, shank - 0.0015f)); line.Add((0, 0)); }
            else if (shank == r) line.Add((neck + 0.0005f, r));
            k.On(Dark, default, X, Z, Y).Turn(Mold.Rough ? 8 : 28, line.ToArray());
        }

        /// <summary>Só as colunas de a até b, inclusive.</summary>
        static Vector3[][] Columns(Vector3[][] rows, int a, int b) =>
            System.Array.ConvertAll(rows, row => { var o = new Vector3[b - a + 1]; System.Array.Copy(row, a, o, 0, o.Length); return o; });

        // ---------- Serra de copo ----------

        /// <summary>Do pé ao prato (o veio e a flange), e do prato aos dentes.</summary>
        public const float ArborH = 0.07f, CupDeep = 0.044f;
        /// <summary>Faixa dos dentes (aço rápido soldado ao copo), parede, passo e altura dos dentes. Iguais em todos os copos.</summary>
        const float Band = 0.0045f, Wall = 0.0015f, Pitch = 0.0055f, Gullet = 0.0032f, Set = 0.00035f;
        /// <summary>Do pé às pontas dos dentes; a broca-guia passa 12 mm.</summary>
        public static float CupReach => ArborH + CupDeep;
        public const float Pilot = 0.012f;

        /// <summary>Quantos dentes tem um copo com este raio.</summary>
        public static int Teeth(float r) => Mathf.Max(8, Mathf.RoundToInt(Mathf.PI * 2 * r / Pitch));
        /// <summary>Quantas ranhuras de lado, por onde sai a serradura: mais num copo maior, sempre da mesma largura.</summary>
        public static int Slots(float r) => r < 0.02f ? 0 : r < 0.035f ? 1 : r < 0.07f ? 2 : r < 0.095f ? 3 : 4;

        /// <summary>Um bocado da parede: de a0 a a1 (radianos), de yTop a yLow.</summary>
        static void Arc(Mold m, float rad, float a0, float a1, float yTop, float yLow, bool inner)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) / ((Mold.Rough ? 15 : 4) * Mathf.Deg2Rad)) + 1);
            var rows = new Vector3[2][];
            for (int i = 0; i < 2; i++)
            {
                rows[i] = new Vector3[n];
                for (int j = 0; j < n; j++) rows[i][j] = At(Mathf.Lerp(a0, a1, j / (float)(n - 1)), rad, i == 0 ? yLow : yTop);
            }
            // A ordem das linhas diz de que lado a face se vê.
            if (inner) System.Array.Reverse(rows);
            m.Loft(rows, p => inner ? new Vector3(-p.x, 0, -p.z) : new Vector3(p.x, 0, p.z));
        }

        /// <summary>A espessura da parede, à volta, a esta altura: em cima ou em baixo de uma ranhura.</summary>
        static void Rim(Mold m, float ri, float ro, float a0, float a1, float y, bool up)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) / (6 * Mathf.Deg2Rad)) + 1);
            var rows = new Vector3[2][];
            for (int i = 0; i < 2; i++)
            {
                rows[i] = new Vector3[n];
                for (int j = 0; j < n; j++) rows[i][j] = At(Mathf.Lerp(a0, a1, j / (float)(n - 1)), i == 0 ? ri : ro, y);
            }
            if (up) System.Array.Reverse(rows);
            m.Loft(rows, p => new Vector3(0, up ? 1 : -1, 0));
        }

        /// <summary>A espessura da parede, de lado, no fim de uma ranhura. dir diz para que lado fica o vazio.</summary>
        static void Cheek(Mold m, float ri, float ro, float a, float yTop, float yLow, float dir)
        {
            var rows = new[] { new[] { At(a, ri, yTop), At(a, ro, yTop) }, new[] { At(a, ri, yLow), At(a, ro, yLow) } };
            var g = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * dir;
            if (dir < 0) System.Array.Reverse(rows);
            m.Loft(rows, p => g);
        }

        /// <summary>Do pé de CupHead (cima do colar) ao prato.</summary>
        const float Collar = 0.016f;
        /// <summary>Do pé de CupHead às pontas dos dentes.</summary>
        public static float CupHeadReach => Collar + CupDeep;

        /// <summary>Serra de copo de raio r (até à ponta dos dentes), inteira, com a haste sextavada. Pé em y = 0.</summary>
        internal static void Cup(Link k, float r)
        {
            var keep = k.at;
            k.at += Y * (Collar - ArborH);
            CupHead(k, r);
            k.at = keep;
            k.On(Steel, default, X, Z, Y).Plate(Mold.Hex(0.011f, 0), Collar - ArborH - 0.001f, 0, 0.0006f, 1);
        }

        /// <summary>Haste sextavada de y = 0 a y = 1, para esticar em y por cima de CupHead: num furo mais fundo que o copo, é ela que entra.</summary>
        internal static void Arbor(Link k) => k.On(Steel, default, X, Z, Y).Plate(Mold.Hex(0.011f, 0), 0, 1, 0, 1);

        /// <summary>
        /// Para o jogo: o copo, o prato, a flange e a broca-guia, sempre do mesmo tamanho. O pé (y = 0) é o cimo do colar, onde
        /// começa a haste (Arbor); os dentes ficam em y = -CupHeadReach.
        /// </summary>
        internal static void CupHead(Link k, float r)
        {
            CupTop(k, r);
            CupWall(k, r, -Collar, -Collar - CupDeep + CupRim, 0.009f, 0.005f);
            CupTeeth(k, r, -Collar - CupDeep, CupDeep - 0.012f);
        }

        /// <summary>Altura dos dentes com a faixa onde estão presos: o que fica por baixo da parede.</summary>
        public const float CupRim = Gullet + Band;
        /// <summary>Do cimo do colar ao prato.</summary>
        public const float CupCollar = Collar;

        /// <summary>O prato, a flange e o colar. Pé (y = 0) no cimo do colar; o prato fica em y = -CupCollar.</summary>
        internal static void CupTop(Link k, float r)
        {
            float ro = r - Set, plate = -Collar;
            // Prato: fecha o copo por cima, com o rebordo chanfrado.
            k.On(Dark, default, X, Z, Y).Turn(Mold.Rough ? 16 : 72, (plate, 0), (plate, ro), (plate + 0.0028f, ro), (plate + 0.0038f, ro - 0.001f), (plate + 0.0038f, 0));
            // Veio: flange redonda em cima do prato, e a haste sextavada que entra na bucha.
            k.On(Steel, default, X, Z, Y).Turn(Mold.Rough ? 10 : 40, (plate + 0.0038f, 0), (plate + 0.0038f, 0.021f), (plate + 0.0108f, 0.021f), (plate + 0.0118f, 0.02f), (plate + 0.0118f, 0.0095f), (plate + 0.016f, 0.0075f), (plate + 0.016f, 0));
            if (!Mold.Rough)
                for (int s = -1; s <= 1; s += 2)
                    k.On(Dark, new Vector3(s * 0.0145f, plate + 0.0108f, 0), X, Z, Y).Turn(14, (0, 0.0028f), (0.0012f, 0.0028f), (0.0016f, 0.0022f), (0.0016f, 0));

        }

        /// <summary>A parede do copo, de plate até band, com as ranhuras de lado. Feita de 0 a -1, pode esticar-se em y.</summary>
        internal static void CupWall(Link k, float r, float plate, float band, float above, float below)
        {
            float ro = r - Set, ri = ro - Wall;
            var dark = k.On(Dark, default, X, Y, Z);
            int slots = Slots(r);
            float hw = 0.0045f / ro, sTop = plate - above, sLow = band + below;
            if (slots == 0) { Arc(dark, ro, 0, Mathf.PI * 2, plate, band, false); Arc(dark, ri, 0, Mathf.PI * 2, plate, band, true); }
            for (int i = 0; i < slots; i++)
            {
                float a = i * Mathf.PI * 2 / slots + 0.4f, b = (i + 1) * Mathf.PI * 2 / slots + 0.4f;
                foreach (bool inner in new[] { false, true })
                {
                    float rad = inner ? ri : ro;
                    Arc(dark, rad, a + hw, b - hw, plate, band, inner);
                    Arc(dark, rad, a - hw, a + hw, plate, sTop, inner);
                    Arc(dark, rad, a - hw, a + hw, sLow, band, inner);
                }
                Rim(dark, ri, ro, a - hw, a + hw, sTop, false);
                Rim(dark, ri, ro, a - hw, a + hw, sLow, true);
                Cheek(dark, ri, ro, a - hw, sTop, sLow, 1);
                Cheek(dark, ri, ro, a + hw, sTop, sLow, -1);
            }

        }

        /// <summary>Os dentes, com as pontas em y = tip, e a broca-guia, que sobe pilot acima delas.</summary>
        internal static void CupTeeth(Link k, float r, float tip, float pilot)
        {
            float ro = r - Set, ri = ro - Wall, band = tip + CupRim;
            // Faixa dos dentes: a face da frente a pique, o vão redondo e as costas em rampa. Os dentes vão tortos para um lado
            // e para o outro, e um em cada três direito, para o corte ser mais largo que a parede.
            int count = Teeth(r);
            var shape = Mold.Rough ? new[] { (0f, 0f), (0.1f, 1f), (0.5f, 0.45f) } : new[] { (0f, 0f), (0.03f, 0.7f), (0.09f, 1f), (0.18f, 0.9f), (0.6f, 0.35f) };
            int m = count * shape.Length + 1;
            var outer = new Vector3[2][];
            var inside = new Vector3[2][];
            var edge = new Vector3[2][];
            for (int i = 0; i < 2; i++) (outer[i], inside[i], edge[i]) = (new Vector3[m], new Vector3[m], new Vector3[m]);
            for (int j = 0; j < m; j++)
            {
                int tooth = j / shape.Length % count;
                var (u, g) = j == m - 1 ? shape[0] : shape[j % shape.Length];
                float a = ((j == m - 1 ? count : j / shape.Length) + u) * Mathf.PI * 2 / count;
                float lean = (tooth % 3 == 0 ? 0 : tooth % 3 == 1 ? 1 : -1) * Set * (1 - g), y = tip + Gullet * g;
                outer[0][j] = At(a, ro, band);
                outer[1][j] = At(a, ro + lean, y);
                inside[0][j] = At(a, ri, band);
                inside[1][j] = At(a, ri + lean, y);
                edge[0][j] = outer[1][j];
                edge[1][j] = inside[1][j];
            }
            var teeth = k.On(Ground, default, X, Y, Z);
            System.Array.Reverse(outer);
            System.Array.Reverse(edge);
            teeth.Loft(outer, p => new Vector3(p.x, 0, p.z));
            teeth.Loft(inside, p => new Vector3(-p.x, 0, -p.z));
            teeth.Loft(edge, p => -Y);

            // Broca-guia, presa no veio, que passa 12 mm à frente dos dentes.
            var keep = k.at;
            k.at += Y * (tip + pilot);
            Twist(k, 0.00325f, pilot + Pilot, Tip.Metal);
            k.at = keep;
        }
    }
}
