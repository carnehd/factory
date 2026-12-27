using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;
using static Factory.RealLine;

namespace Factory
{
    /// <summary>
    /// Pulmão à medida: uma estante de rolos que guarda peças e as devolve. O comprimento (ao longo do tapete, +Z), a largura
    /// (para o lado, -X) e a altura são à escolha; quantas peças cabem sai das medidas delas (Plan).
    /// O tapete passa em x = 0,5; a mesa dele (z = -0,5) tem tiras que sobem e levam a peça para o lado, até à fila certa da
    /// plataforma. A plataforma sobe à prateleira e os rolos metem a peça na estante, atrás das que já lá estão. Para devolver,
    /// faz o caminho ao contrário: em cada fila sai primeiro a última que entrou.
    /// A estante ocupa x de -largura a 0 e z de 0 ao comprimento; o elevador fica antes dela, z de -1 a 0.
    /// </summary>
    public static class RealBuffer
    {
        /// <summary>Linha do tapete; meio da mesa e das peças no elevador; meio dos rolos da plataforma.</summary>
        public const float Lane = 0.5f, LiftZ = -0.5f, CarZ = -0.4375f;
        /// <summary>Rolos da plataforma, de frente para trás.</summary>
        public const int Rolls = 11;
        const float MastZ = -0.96f, ChainZ = -0.945f, Edge = 0.04f;
        public const float Wheel = 0.0405f, ChainLow = 0.11f;
        public const int Teeth = 10;
        public static readonly Vector3 Lamp = V(0.9645f, 1.533f, 0.96f);

        /// <summary>As contas da estante: medidas de fora em metros e a peça maior que lá se guarda (x largura, y altura, z comprimento).</summary>
        public readonly struct Plan
        {
            /// <summary>Folga entre peças da mesma fila, e o que cada fila precisa a mais do que a peça.</summary>
            public const float Gap = 0.03f, Play = 0.05f, First = 0.05f;
            public readonly float Long, Wide, High, Pitch, LaneWide;
            public readonly int Shelves, Lanes, Deep;
            public readonly Vector3 Piece;

            public Plan(float length, float width, float height, Vector3 piece)
            {
                (Long, Wide, High, Piece) = (length, width, height, piece);
                float inside = width - Edge * 2;
                Lanes = Mathf.FloorToInt((inside + 0.0005f) / (Mathf.Max(piece.x, 0.2f) + Play));
                LaneWide = inside / Mathf.Max(1, Lanes);
                // Os postes têm um furo de 5 em 5 cm: as prateleiras ficam no primeiro onde a peça cabe.
                Pitch = Mathf.Max(0.25f, Mathf.Ceil((piece.y + 0.09f) / 0.05f - 0.001f) * 0.05f);
                float left = height - T - piece.y - 0.12f;
                Shelves = left < -0.0005f ? 0 : Mathf.FloorToInt((left + 0.0005f) / Pitch) + 1;
                Deep = Mathf.Max(0, Mathf.FloorToInt((length - 0.065f - First + Gap + 0.0005f) / (piece.z + Gap)));
            }

            /// <summary>Quantas peças destas cabem.</summary>
            public int Count => Shelves * Lanes * Deep;
            /// <summary>Até onde vai a primeira peça de cada fila, encostada ao fundo.</summary>
            public float Back => Long - 0.065f;
            /// <summary>Células que ocupa, com o tapete e o elevador.</summary>
            public int CellsX => 1 + Mathf.CeilToInt(Wide - 0.001f);
            public int CellsZ => 1 + Mathf.CeilToInt(Long - 0.001f);
            public float LaneX(int i) => -Edge - (i + 0.5f) * LaneWide;
            public float Level(int i) => i * Pitch;
            /// <summary>A plataforma: meio, meia largura, quantos troços e a largura de cada um.</summary>
            public float Mid => -Wide / 2;
            public float Half => (Wide - 0.061f) / 2;
            /// <summary>Um troço por fila, cada um com os seus rolos e tiras: assim leva uma peça por fila em cada viagem. Contam-se de -X para +X, ao contrário das filas.</summary>
            public int Bays => Lanes > 0 ? Lanes : Mathf.CeilToInt(Half * 2 / 1.05f);
            public float Bay => Half * 2 / Bays;
            public float BayX(int i) => (i - (Bays - 1) * 0.5f) * Bay;
            public float RollHalf => Bay / 2 - 0.0315f;
            public float Reach => Bay / 2 - 0.055f;
            public float ChainTop => High - 0.125f;
            /// <summary>Colunas do elevador, a contar do meio, e onde estão as correntes: uma ao meio, ou duas nas largas.</summary>
            public float Mast => Wide / 2 - 0.28f;
            public Vector3[] Chains => Wide < 1.35f ? new[] { V(Mid, 0, 0) } : new[] { V(Mid - Mast + 0.11f, 0, 0), V(Mid + Mast - 0.11f, 0, 0) };
            /// <summary>Um nome por feitio, para as peças iguais se moldarem uma só vez.</summary>
            public string Key => $"{Long:0.00}x{Wide:0.00}x{High:0.00} {Lanes}.{Pitch:0.00}.{Shelves}";
        }

        static On Shift(On k, Vector3 by) => (m, o, x, y, z) => k(m, o + by, x, y, z);

        public static void Body(On k, Plan p)
        {
            On lane = Shift(k, X * Lane);
            RealSorter.Table(lane, LiftZ);
            // Um tapete por célula, até ao fim da estante.
            for (int c = 0; c < p.CellsZ - 1; c++)
            {
                Frame(lane, c + 0.002f, c + 1);
                RealLine.Belt(lane, c + 0.002f, c + 1);
                foreach (int s in Sides) Guide(lane, s, c + 0.07f, c + 0.93f);
            }
            Eye(lane, 1, T + 0.1f, 0.035f);
            Eye(lane, -1, T + 0.1f, 0.035f, true);
            Tower(k, p);
            Lift(k, p);
            Desk(k);
        }

        // ---------- Estante ----------

        static void Tower(On k, Plan p)
        {
            float high = p.High, near = -0.0195f, back = -p.Wide + 0.0195f, end = p.Long - 0.03f;
            const float w = 0.037f, d = 0.058f;
            int spans = Mathf.Max(1, Mathf.CeilToInt((p.Long - 0.06f) / 1.55f));
            float Post(int i) => Mathf.Lerp(0.03f, end, i / (float)spans);
            float wide = near - back - w, mid = (near + back) / 2, beam = p.Wide > 1.55f ? 0.034f : 0.028f;
            foreach (float x in new[] { near, back })
            {
                int s = x == near ? 1 : -1;
                for (int i = 0; i <= spans; i++)
                {
                    float z = Post(i);
                    Box(k, Yellow, V(x, (0.075f + high) / 2, z), w, high - 0.075f, d, 0.004f, 1);
                    Box(k, Black, V(x, high + 0.002f, z), w, 0.006f, d, 0.002f, 0.4f);
                    Box(k, Black, V(x, 0.075f, z), w, 0.008f, d, 0.002f, 0.4f);
                    Foot(k, x - s * 0.016f, i == 0 ? 0.036f : i == spans ? p.Long - 0.036f : z, 0.075f, 0.034f);
                    // Furos dos postes: é neles que se muda a altura das prateleiras.
                    if (!Mold.Rough) for (float y = 0.35f; y < high - 0.16f; y += 0.05f) k(Black, V(x + s * (w / 2 + 0.0002f), y, z), Z * -s, Y, X * s).Plate(Mold.Rect(0.009f, 0.022f, 0), -0.0004f, 0);
                    foreach (float y in new[] { 0.2f, high - 0.03f })
                    {
                        // Esquadros nos cantos, do lado de quem vê.
                        if (s < 0) continue;
                        int v = y < 1 ? 1 : -1;
                        foreach (int e in Sides)
                        {
                            // Só nas pontas, virados para dentro.
                            if (i != (e > 0 ? spans : 0)) continue;
                            Vector3 o = V(near + w / 2, y, z);
                            k(Black, o, Z * -e, Y * v, X).Plate(new[] { V2(-0.027f, -0.027f), V2(0.12f, -0.027f), V2(0.12f, 0.015f), V2(0.026f, 0.11f), V2(-0.027f, 0.11f) }, 0, 0.004f, 0.001f, 1);
                            foreach (var (a, b) in new[] { (0, 0), (0.055f, -0.006f), (0.1f, -0.006f), (0, 0.045f), (0, 0.09f) }) Bolts(k, o + V(0.004f, v * b, -e * a), default, 1, X, 0.014f);
                        }
                    }
                }
                for (int i = 0; i < spans; i++)
                {
                    float a = Post(i) + d / 2, b = Post(i + 1) - d / 2;
                    foreach (float y in new[] { 0.2f, high - 0.03f }) Box(k, Yellow, V(x, y, (a + b) / 2), w - 0.002f, d, b - a, 0.004f, 1);
                    Sheet(k, V(x + s * 0.006f, 0, (a + b) / 2), Z * -s, X * s, b - a, high);
                }
            }
            for (int i = 0; i <= spans; i++) foreach (float y in new[] { 0.2f, high - 0.03f }) Box(k, Yellow, V(mid, y, Post(i)), wide, d, d - 0.002f, 0.004f, 1);
            Sheet(k, V(mid, 0, p.Long - 0.014f), X * -1, Z, wide, high);

            int rolls = Mathf.FloorToInt((p.Long - 0.075f - 0.0625f) / RealSorter.RollPitch) + 1;
            for (int i = 0; i < p.Shelves; i++)
            {
                float y = T + p.Level(i);
                // Travessas de poste a poste, com o encaixe nos furos.
                for (int j = 0; j <= spans; j++)
                {
                    // A do fundo fica para dentro da chapa que fecha a estante.
                    float z = Post(j) - (j == spans ? 0.012f : 0);
                    Box(k, Yellow, V(mid, y - 0.043f - beam / 2, z), wide, beam, 0.046f, 0.003f, 1);
                    foreach (int s in Sides)
                    {
                        float x = s > 0 ? near : back;
                        Box(k, Black, V(x - s * (w / 2 + 0.003f), y - 0.05f, z), 0.006f, 0.06f, 0.046f, 0.001f, 1);
                        if (s > 0) Bolts(k, V(x + w / 2, y - 0.065f, Post(j)), V(x + w / 2, y - 0.035f, Post(j)), 2, X, 0.012f);
                    }
                }
                // Longarinas entre as filas, com a guia que mantém as peças direitas.
                for (int l = 0; l <= p.Lanes; l++)
                {
                    float x = -Edge - l * p.LaneWide;
                    Box(k, Yellow, V(x, y - 0.029f, p.Long / 2), 0.012f, 0.05f, p.Long - 0.13f, 0.002f, 1);
                    Box(k, Alu, V(x, y + 0.022f, p.Long / 2), 0.007f, 0.05f, p.Long - 0.13f, 0.002f, 0.8f);
                }
                if (Mold.Rough) Box(k, "RealRoll", V(mid, y - 0.012f, p.Long / 2), wide - 0.04f, 0.02f, p.Long - 0.15f, 0, 0);
                for (int l = 0; l < p.Lanes; l++)
                {
                    float x = p.LaneX(l), half = p.LaneWide / 2 - 0.009f;
                    // As pontas dos rolos ficam escondidas nas longarinas: só se desenha o que se vê.
                    if (!Mold.Rough) for (int r = 0; r < rolls; r++) At(k, "RealRoll", V(x, y - RealSorter.RollR, 0.0625f + r * RealSorter.RollPitch), X).Turn(14, (-half, RealSorter.RollR), (half, RealSorter.RollR));
                    // Batente ao fundo, com borrachas.
                    foreach (int s in Sides) At(k, Rubber, V(x + s * p.LaneWide * 0.24f, y + 0.045f, p.Long - 0.041f), -Z).Turn(14, (0, 0.017f), (0.018f, 0.015f), (0.02f, 0));
                    // Sensor à entrada de cada fila.
                    Box(k, Black, V(x, y - 0.056f, 0.0f), 0.045f, 0.022f, 0.014f, 0.002f, 0.4f);
                    At(k, "RealLed", V(x + 0.014f, y - 0.05f, -0.007f), -Z).Turn(8, (0, 0.003f), (0.0015f, 0));
                }
                Box(k, Galva, V(mid, y + 0.045f, p.Long - 0.038f), wide, 0.04f, 0.006f, 0.001f, 1);
            }
        }

        /// <summary>Fecha um vão com chapa pintada: uma folha inteira por trás e painéis aparafusados por cima, com as juntas à vista.</summary>
        static void Sheet(On k, Vector3 at, Vector3 across, Vector3 face, float wide, float high)
        {
            const float low = 0.229f;
            float tall = high - 0.059f - low;
            int rows = Mathf.Max(1, Mathf.RoundToInt(tall / 0.85f)), cols = Mathf.Max(1, Mathf.CeilToInt(wide / 1.25f));
            float w = wide / cols, h = tall / rows;
            k(Galva, at + Y * (low + tall / 2), across, Y, face).Plate(Mold.Rect(wide, tall, 0), -0.0015f, 0, 0, 0);
            for (int i = 0; i < cols; i++) for (int j = 0; j < rows; j++)
            {
                Vector3 c = at + across * ((i - (cols - 1) * 0.5f) * w) + Y * (low + (j + 0.5f) * h);
                k("RealCabinet", c, across, Y, face).Plate(Mold.Rect(w - 0.006f, h - 0.006f, 0.004f, 2), 0, 0.005f, 0.0015f, 0.8f);
                int n = Mathf.Max(2, Mathf.RoundToInt(h / 0.35f) + 1);
                foreach (int s in Sides) Bolts(k, c + across * (s * (w / 2 - 0.025f)) - Y * (h / 2 - 0.03f) + face * 0.005f, c + across * (s * (w / 2 - 0.025f)) + Y * (h / 2 - 0.03f) + face * 0.005f, n, face, 0.011f);
            }
        }

        // ---------- Elevador ----------

        static void Lift(On k, Plan p)
        {
            float high = p.High, top = p.ChainTop, mid = p.Mid;
            foreach (int s in Sides)
            {
                float x = mid + s * p.Mast;
                Box(k, Alu, V(x, (0.014f + high - 0.05f) / 2, MastZ), 0.06f, high - 0.064f, 0.07f, 0.005f, 1);
                Box(k, Black, V(x, high / 2, MastZ + 0.0348f), 0.01f, high - 0.16f, 0.001f, 0, 0);
                foreach (int e in Sides) Box(k, Shine, V(x + e * 0.0305f, high / 2, MastZ), 0.002f, high - 0.16f, 0.012f, 0, 0);
                Box(k, Steel, V(x, 0.007f, -0.954f), 0.15f, 0.014f, 0.09f, 0.002f, 1);
                foreach (int e in Sides) Bolts(k, V(x + e * 0.055f, 0.014f, -0.954f), default, 1, Y, 0.018f);
                // Travessas de cima, das colunas à estante.
                Box(k, Yellow, V(s > 0 ? -0.0145f : -p.Wide + 0.0145f, high - 0.028f, -0.467f), 0.026f, 0.044f, 0.936f, 0.003f, 1);
            }
            Box(k, Yellow, V(mid, high - 0.028f, MastZ), p.Wide - 0.004f, 0.044f, 0.05f, 0.003f, 1);
            Box(k, Yellow, V(-p.Wide + 0.0145f, 0.2f, -0.467f), 0.026f, 0.044f, 0.936f, 0.003f, 1);
            Box(k, Yellow, V((-p.Wide + mid - p.Mast - 0.03f) / 2, 0.2f, MastZ), p.Wide + mid - p.Mast - 0.032f, 0.044f, 0.05f, 0.003f, 1);

            var at = p.Chains;
            foreach (var c in at)
            {
                foreach (float y in new[] { ChainLow, top }) { Sprocket(k, V(c.x, y, ChainZ), X, Y, Wheel, Teeth, 0.012f); Rod(k, Steel, V(c.x - 0.04f, y, ChainZ), V(c.x + 0.04f, y, ChainZ), 0.01f, 14); }
                foreach (int s in Sides)
                {
                    Box(k, Black, V(c.x + s * 0.034f, (0.004f + ChainLow + 0.03f) / 2, ChainZ), 0.012f, ChainLow + 0.026f, 0.07f, 0.002f, 0.8f);
                    Box(k, Black, V(c.x + s * 0.034f, (top - 0.03f + high - 0.05f) / 2, ChainZ), 0.012f, high - 0.02f - top, 0.07f, 0.002f, 0.8f);
                }
                if (Mold.Rough) foreach (int s in Sides) k(Steel, V(c.x, 0, ChainZ + s * Wheel), X, Z, -Y).Plate(Mold.Rect(0.02f, 0.01f, 0), -top, -ChainLow);
            }
            // Motor deitado no chão; nas largas, um veio leva a força às duas correntes, para a plataforma não entortar.
            float g = at.Length > 1 ? mid : mid + 0.095f;
            if (at.Length > 1) Rod(k, Shine, V(at[0].x, ChainLow, ChainZ), V(at[1].x, ChainLow, ChainZ), 0.012f, 18);
            Box(k, "RealMotorBlue", V(g, ChainLow, -0.937f), 0.09f, 0.1f, 0.1f, 0.008f, 0.7f);
            Motor(k, "RealMotorBlue", "RealGrilleBlue", V(g, ChainLow, -0.787f), Z, 0.04f, 0.2f, 0.1f);
            Box(k, Steel, V(g, 0.006f, -0.845f), 0.13f, 0.01f, 0.29f, 0.002f, 1);
        }

        /// <summary>Corrente do elevador: quantos elos dá a volta e de eixo a eixo.</summary>
        public static (int count, float pitch) Links(Plan p)
        {
            float whole = 2 * (p.ChainTop - ChainLow) + 2 * Mathf.PI * Wheel;
            int n = Mathf.RoundToInt(whole / (2 * Mathf.PI * Wheel / Teeth) / 2) * 2;
            return (n, whole / n);
        }

        /// <summary>Sítio da corrente a s do fundo do lado que sobe com a plataforma; falta somar Plan.Chains.</summary>
        public static Vector3 ChainAt(float s, Plan p)
        {
            float low = ChainLow, len = p.ChainTop - low, arc = Mathf.PI * Wheel;
            s = Mathf.Repeat(s, 2 * (len + arc));
            if (s < len) return V(0, low + s, ChainZ + Wheel);
            if (s < len + arc) { float a = (s - len) / Wheel; return V(0, low + len + Mathf.Sin(a) * Wheel, ChainZ + Mathf.Cos(a) * Wheel); }
            if (s < 2 * len + arc) return V(0, low + len - (s - len - arc), ChainZ - Wheel);
            float b = (s - 2 * len - arc) / Wheel;
            return V(0, low - Mathf.Sin(b) * Wheel, ChainZ - Mathf.Cos(b) * Wheel);
        }

        /// <summary>A plataforma, sem rolos nem tiras. A origem é o cimo dos rolos, em x = Plan.Mid e z = CarZ.</summary>
        public static void Carriage(On k, Plan p)
        {
            const float a = -0.4475f, b = 0.4075f, mid = (a + b) / 2, len = b - a;
            float half = p.Half;
            for (int i = 0; i <= p.Bays; i++)
            {
                float x = -half + i * p.Bay;
                bool side = i == 0 || i == p.Bays;
                if (side) x += i == 0 ? 0.009f : -0.009f;
                Box(k, Yellow, V(x, -0.05f, mid), 0.018f, 0.074f, len, 0.003f, 1);
                if (side) Bolts(k, V(x + (i == 0 ? -0.009f : 0.009f), -0.06f, a + 0.06f), V(x + (i == 0 ? -0.009f : 0.009f), -0.06f, b - 0.06f), 6, X * (i == 0 ? -1 : 1), 0.012f);
            }
            foreach (float z in new[] { a + 0.005f, b - 0.005f }) Box(k, Yellow, V(0, -0.05f, z), half * 2 - 0.036f, 0.074f, 0.01f, 0.002f, 1);
            for (int i = 0; i < p.Bays; i++) foreach (int s in Sides)
            {
                // Cilindros que levantam as tiras, pendurados numa travessa.
                float x = p.BayX(i) + s * 0.2f * p.Reach / RealSorter.Reach;
                Box(k, Alu, V(x, -0.205f, 0), 0.06f, 0.075f, 0.06f, 0.004f, 0.8f);
                Box(k, Black, V(x, -0.2495f, mid), 0.05f, 0.014f, len - 0.022f, 0.002f, 0.8f);
                foreach (float z in new[] { a + 0.013f, b - 0.013f }) Box(k, Black, V(x, -0.165f, z), 0.05f, 0.17f, 0.006f, 0.001f, 0.8f);
            }
            // Rolo pequeno que recebe a peça da mesa.
            Rod(k, Shine, V(half + 0.02f, -0.007f, -0.36f), V(half + 0.02f, -0.007f, 0.36f), 0.009f, 16);
            foreach (int e in Sides) Box(k, Steel, V(half + 0.012f, -0.014f, e * 0.366f), 0.034f, 0.022f, 0.008f, 0.001f, 1);
            foreach (int s in Sides)
            {
                // Chapa e rodas que correm em cada coluna.
                float x = s * p.Mast, z = -0.9125f - CarZ;
                Box(k, Black, V(x, 0.025f, z), 0.19f, 0.33f, 0.01f, 0.003f, 1);
                Box(k, Black, V(x, -0.05f, -0.896f - CarZ), 0.16f, 0.06f, 0.024f, 0.002f, 1);
                Bolts(k, V(x - 0.065f, 0.16f, z + 0.005f), V(x + 0.065f, 0.16f, z + 0.005f), 3, Z, 0.014f);
                foreach (int e in Sides) foreach (float y in new[] { -0.09f, 0.14f }) Box(k, Black, V(x + e * 0.0505f, y, -0.952f - CarZ), 0.034f, 0.07f, 0.07f, 0.003f, 0.8f);
            }
            foreach (var c in p.Chains) Box(k, Steel, V(c.x - p.Mid, -0.03f, -0.896f - CarZ), 0.032f, 0.08f, 0.026f, 0.002f, 1);
            // Motor dos rolos, por baixo.
            Motor(k, "RealMotorBlue", "RealGrilleBlue", V(-0.02f, -0.15f, 0.26f), X, 0.036f, 0.17f, 0);
            Box(k, "RealMotorBlue", V(-0.13f, -0.15f, 0.26f), 0.06f, 0.085f, 0.08f, 0.008f, 0.7f);
        }

        /// <summary>Poste do comando ao fim do tapete, do lado de quem vê, com ecrã.</summary>
        static void Desk(On k)
        {
            Box(k, Yellow, V(0.967f, 0.8f, 0.96f), 0.05f, 1.45f, 0.05f, 0.005f, 1);
            Box(k, Black, V(0.967f, 1.528f, 0.96f), 0.05f, 0.006f, 0.05f, 0.002f, 0.4f);
            Box(k, Black, V(0.967f, 0.075f, 0.96f), 0.052f, 0.008f, 0.052f, 0.002f, 0.4f);
            Foot(k, 0.963f, 0.962f, 0.075f, 0.034f);
            Box(k, Yellow, V(0.935f, 0.3f, 0.96f), 0.03f, 0.05f, 0.04f, 0.003f, 1);
            Vector3 c = V(0.956f, 1.13f, 0.81f);
            Control(k, c, 0.24f, 0.46f);
            Box(k, Black, V(c.x + 0.0265f, c.y + 0.155f, c.z), 0.004f, 0.1f, 0.15f, 0.002f, 0.4f);
            Label(k, "RealShelfScreen", V(c.x + 0.029f, c.y + 0.155f, c.z), X, 0.134f, 0.084f, new Rect(0, 0, 1, 1));
            Signal(k, Lamp);
            Wire(k, 0.007f, 0.03f, V(0.956f, 0.885f, 0.86f), V(0.956f, 0.7f, 0.87f), V(0.956f, 0.6f, 0.92f), V(0.956f, 0.24f, 0.92f), V(0.9f, 0.16f, 0.9f));
            Wire(k, 0.007f, 0.03f, V(0.956f, 0.885f, 0.76f), V(0.956f, 0.66f, 0.8f), V(0.945f, 0.56f, 0.915f), V(0.945f, 0.24f, 0.915f), V(0.88f, 0.14f, 0.88f));
        }
    }
}
