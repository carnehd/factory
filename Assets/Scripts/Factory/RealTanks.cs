using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>Peças de canalização que os tanques, a misturadora e a cabine têm em comum.</summary>
    internal static class RealPlumbing
    {
        /// <summary>Altura a que os tubos andam por cima da fábrica, o teto, e o raio dos tubos.</summary>
        public const float High = 2.75f, Roof = 5, R = 0.022f;
        public const string Steel = "RealRoll", Metal = "RealSteel", Galva = "RealGalva", Bolt = "RealBolt", Dark = "RealFrame", Grey = "RealCabinet",
            Rubber = "RealRubber", Yellow = "RealYellow", Red = "RealRed", Blue = "RealAir", Brass = "RealBrass", Pane = "RealPane", Sign = "RealLabel";
        public static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        public static readonly int[] Sides = { -1, 1 };

        /// <summary>Molde com o eixo Z ao longo de uma direção.</summary>
        public static Mold Along(Link k, string mat, Vector3 p, Vector3 d)
        {
            Vector3 x = Vector3.Cross(Mathf.Abs(d.y) > 0.8f ? Z : Y, d).normalized;
            return k.On(mat, p, x, Vector3.Cross(d, x), d);
        }

        /// <summary>Mostra a peça. Os vidros e as peças miúdas não fazem sombra.</summary>
        public static int Finish(Link k)
        {
            int sum = k.Show();
            foreach (var r in k.t.GetComponentsInChildren<MeshRenderer>())
                if (r.name is "Pane" or "Strip" or "Speck" or "Bolt" or "Label" or "Lens" or "Brass" || r.name.StartsWith("Ink")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return sum;
        }

        /// <summary>Par de flanges aparafusadas, com a junta ao meio.</summary>
        public static void Flange(Link k, Vector3 p, Vector3 d, float r = R, int bolts = 6)
        {
            float o = r + 0.024f;
            Along(k, Metal, p, d).Turn(32, (-0.014f, r * 0.9f), (-0.013f, o - 0.002f), (-0.011f, o), (-0.002f, o), (-0.0015f, o - 0.003f), (0.0015f, o - 0.003f), (0.002f, o), (0.011f, o), (0.013f, o - 0.002f), (0.014f, r * 0.9f));
            Along(k, Bolt, p, d).Bolts(bolts, r + 0.0135f, 0.0125f, 0.01f);
            Along(k, Bolt, p, -d).Bolts(bolts, r + 0.0135f, 0.0125f, 0.01f);
        }

        /// <summary>Anel de cor à volta de um tubo.</summary>
        public static void Band(Link k, string ink, Vector3 p, Vector3 d, float r = R, float length = 0.075f) =>
            Along(k, ink, p, d).Turn(28, (-length / 2, r * 0.98f), (-length / 2, r + 0.0011f), (length / 2, r + 0.0011f), (length / 2, r * 0.98f));

        /// <summary>Válvula de bola com alavanca vermelha. side = para onde sai o veio; way = para onde aponta a alavanca.</summary>
        public static void BallValve(Link k, Vector3 p, Vector3 d, Vector3 side, Vector3 way, float r)
        {
            Along(k, Metal, p, d).Turn(28, (-0.05f, r), (-0.05f, r + 0.007f), (-0.036f, r + 0.007f), (-0.034f, r + 0.003f), (-0.028f, r + 0.009f), (-0.012f, r + 0.015f), (0.012f, r + 0.015f), (0.028f, r + 0.009f), (0.034f, r + 0.003f), (0.036f, r + 0.007f), (0.05f, r + 0.007f), (0.05f, r))
                .Plate(Mold.Hex((r + 0.011f) * 2, 0), -0.048f, -0.037f, 0.0015f, 1).Plate(Mold.Hex((r + 0.011f) * 2, 0), 0.037f, 0.048f, 0.0015f, 1);
            Along(k, Metal, p, side).Turn(18, (r, 0.0125f), (r + 0.022f, 0.0125f), (r + 0.024f, 0.008f), (r + 0.036f, 0.008f), (r + 0.036f, 0));
            Vector3 top = p + side * (r + 0.034f), across = Vector3.Cross(side, way);
            k.On(Red, top, way, across, side).Plate(Mold.Round(5, (-0.016f, -0.012f, 0.009f), (0.12f, -0.0085f, 0.008f), (0.12f, 0.0085f, 0.008f), (-0.016f, 0.012f, 0.009f)), 0, 0.009f, 0.003f, 0.6f);
            k.On(Bolt, top + side * 0.008f, way, across, side).Bolt(0.011f, 0.4f);
        }

        /// <summary>Válvula automática: corpo de aço no tubo e atuador azul à frente dela.</summary>
        public static void Actuated(Link k, Vector3 p, Vector3 d, Vector3 front, float r = R)
        {
            Along(k, Metal, p, d).Turn(28, (-0.058f, r), (-0.058f, r + 0.01f), (-0.046f, r + 0.01f), (-0.044f, r + 0.004f), (-0.026f, r + 0.012f), (0.026f, r + 0.012f), (0.044f, r + 0.004f), (0.046f, r + 0.01f), (0.058f, r + 0.01f), (0.058f, r));
            Vector3 side = Vector3.Cross(d, front);
            k.On(Metal, p, side, d, front).Turn(18, (r, 0.014f), (r + 0.022f, 0.014f), (r + 0.022f, 0));
            k.On(Blue, p, side, d, front).Plate(Mold.Rect(0.074f, 0.08f, 0.01f, 4), r + 0.016f, r + 0.06f, 0.004f, 0.5f).Plate(Mold.Rect(0.06f, 0.06f, 0.014f, 5), r + 0.058f, r + 0.074f, 0.004f, 0.5f);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, p + side * (a * 0.029f) + d * (b * 0.032f) + front * (r + 0.06f), side, d, front).Bolt(0.0075f, a + b);
            k.On("RealInkWhite", p + front * (r + 0.074f), side, d, front).Turn(20, (0, 0.016f), (0.0015f, 0.015f), (0.0015f, 0));
            k.On("RealInkBlack", p + front * (r + 0.0755f), side, d, front).Plate(Mold.Rect(0.005f, 0.026f, 0.002f), -0.0005f, 0.0008f);
            // Bucim do cabo, e o cabo que volta ao tubo.
            k.On(Dark, p + front * (r + 0.038f) - d * 0.04f, side, front, -d).Turn(14, (0, 0.009f), (0.01f, 0.009f), (0.016f, 0.0065f), (0.016f, 0));
            k.On("RealHose", default, X, Y, Z).Pipe(0.0035f, 0.012f, p + front * (r + 0.038f) - d * 0.05f, p + front * (r + 0.038f) - d * 0.078f, p + front * (r * 0.9f) - d * 0.078f);
        }

        /// <summary>Medidor de caudal: um troço de vidro onde se vê a tinta a passar, entre duas flanges com tirantes.</summary>
        public static void Meter(Link k, string ink, Vector3 p, Vector3 d, Vector3 front, float r = R)
        {
            foreach (int s in Sides) Along(k, Metal, p + d * (s * 0.052f), d * s).Turn(28, (-0.006f, 0), (-0.006f, r + 0.013f), (0.006f, r + 0.013f), (0.009f, r + 0.006f), (0.009f, 0));
            Along(k, ink, p, d).Turn(20, (-0.047f, r * 0.72f), (0.047f, r * 0.72f));
            Along(k, Pane, p, d).Turn(24, (-0.047f, r * 0.95f), (0.047f, r * 0.95f));
            Vector3 side = Vector3.Cross(d, front);
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * (0.25f + i * 0.5f);
                Along(k, Bolt, p + (side * Mathf.Cos(a) + front * Mathf.Sin(a)) * (r + 0.008f), d).Turn(8, (-0.05f, 0.0028f), (0.05f, 0.0028f));
            }
            // Placa com a escala, ao lado.
            Vector3 o = p - side * (r + 0.026f);
            k.On("RealInkWhite", o, side, d, front).Plate(Mold.Rect(0.026f, 0.088f, 0.003f), -0.002f, 0.002f, 0.0006f);
            for (int i = 0; i <= 8; i++) k.On("RealInkBlack", o + d * (i * 0.009f - 0.036f) + side * (i % 4 == 0 ? 0 : 0.004f) + front * 0.002f, side, d, front).Plate(Mold.Rect(i % 4 == 0 ? 0.018f : 0.01f, 0.0014f, 0), 0, 0.0004f);
        }

        /// <summary>Altura do eixo da bomba por cima da base, e distância do meio dela a cada boca.</summary>
        public const float Axle = 0.135f, Mouth = 0.085f;

        /// <summary>Bomba com motor de alhetas. p = por baixo da cabeça; d = para onde fica a ventoinha; as bocas são dos lados.</summary>
        public static void Pump(Link k, Vector3 p, Vector3 d)
        {
            Vector3 side = Vector3.Cross(Y, d), c = p + Y * Axle;
            k.On(Galva, p + d * 0.1f, side, d, Y).Plate(Mold.Rect(0.17f, 0.28f, 0.008f), 0, 0.006f, 0.001f, 1);
            // Cabeça da bomba, em caracol, com a tampa aparafusada.
            k.On(Dark, c, side, Y, d).Turn(40, (-0.05f, 0), (-0.05f, 0.04f), (-0.044f, 0.048f), (-0.04f, 0.066f), (-0.034f, 0.072f), (0.026f, 0.072f), (0.034f, 0.064f), (0.04f, 0.05f), (0.062f, 0.05f), (0.066f, 0.058f), (0.076f, 0.058f), (0.076f, 0));
            k.On(Bolt, c, side, Y, -d).Bolts(8, 0.057f, 0.0415f, 0.0105f);
            foreach (int s in Sides)
            {
                Along(k, Dark, c, side * s).Turn(24, (0.04f, 0.03f), (0.064f, 0.026f), (0.066f, 0.041f), (Mouth - 0.011f, 0.041f), (Mouth - 0.011f, 0));
                Along(k, Metal, c, side * s).Turn(28, (Mouth - 0.011f, 0), (Mouth - 0.011f, 0.042f), (Mouth, 0.042f), (Mouth + 0.002f, 0.024f), (Mouth + 0.002f, 0));
                Along(k, Bolt, c, side * s).Bolts(6, 0.0335f, Mouth, 0.01f);
            }
            // Motor com alhetas ao comprido.
            const int fins = 26;
            var o = new List<Vector2>();
            for (int i = 0; i < fins; i++)
                foreach (var (a, r) in new[] { (0.1f, 0.0545f), (0.3f, 0.066f), (0.55f, 0.066f), (0.75f, 0.0545f) })
                {
                    float q = (i + a) * Mathf.PI * 2 / fins;
                    o.Add(new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * r);
                }
            k.On(Dark, c, side, Y, d).Plate(o.ToArray(), 0.074f, 0.2f, 0.001f, 1)
                .Turn(36, (0.198f, 0), (0.198f, 0.066f), (0.2f, 0.0695f), (0.24f, 0.0695f), (0.25f, 0.064f), (0.2505f, 0.058f), (0.247f, 0.056f), (0.2505f, 0.053f), (0.2505f, 0.047f), (0.247f, 0.045f), (0.2505f, 0.042f), (0.2505f, 0.036f), (0.247f, 0.034f), (0.2505f, 0.031f), (0.2505f, 0.025f), (0.247f, 0.023f), (0.2505f, 0.019f), (0.2505f, 0));
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * (i + 0.5f) / 2;
                Vector3 w = side * Mathf.Cos(a) + Y * Mathf.Sin(a);
                k.On(Dark, c + w * 0.038f, w, Vector3.Cross(d, w), d).Plate(Mold.Rect(0.05f, 0.005f, 0), 0.246f, 0.2515f, 0.0006f);
            }
            k.On(Dark, c + Y * 0.06f + d * 0.13f, side, d, Y).Plate(Mold.Rect(0.066f, 0.076f, 0.008f), -0.004f, 0.028f, 0.003f, 1).Plate(Mold.Rect(0.07f, 0.08f, 0.008f), 0.028f, 0.036f, 0.002f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, c + Y * 0.096f + d * (0.13f + b * 0.032f) + side * (a * 0.027f), side, d, Y).Bolt(0.0075f, a + b);
            k.On(Sign, c + Y * 0.0965f + d * 0.13f, Vector3.Cross(d, Y), -d, Y).Label(default, 0.04f, 0.02f, 0, new Rect(0.5f, 0, 0.5f, 0.5f));
            foreach (int s in Sides)
                foreach (float z in new[] { 0.095f, 0.175f })
                {
                    k.On(Dark, c + side * (s * 0.045f) + d * z, side, Y, d).Plate(Mold.Rect(0.034f, Axle - 0.012f, 0.003f), -0.008f, 0.008f, 0.001f);
                    k.On(Bolt, p + Y * 0.006f + side * (s * 0.072f) + d * z, side, d, Y).Bolt(0.012f, z * 30);
                }
            foreach (int s in Sides) k.On(Dark, p + Y * 0.01f + side * (s * 0.062f) + d * 0.135f, side, d, Y).Plate(Mold.Rect(0.05f, 0.11f, 0.004f), -0.004f, 0.002f, 0.001f);
        }

        /// <summary>Tabuleiro de aparar pingos, com a chapa de corte à vista. c = meio do fundo.</summary>
        public static void Tray(Link k, Vector3 c, float w, float d, float h)
        {
            k.On(Galva, c, X, Z, Y).Plate(Mold.Rect(w - 0.004f, d - 0.004f, 0), 0, 0.005f);
            foreach (int s in Sides)
            {
                // Abas que abrem um pouco para fora, com o rebordo dobrado.
                var side = Mold.Thick(Mold.Bend(0.004f, 2, new Vector2(-0.012f, 0.0025f), new Vector2(0, 0.0025f), new Vector2(0.012f, h), new Vector2(0.026f, h)), 0.004f);
                k.On(Galva, c, X, Y, Z).Sweep(System.Array.ConvertAll(side, q => new Vector2((w / 2 - 0.026f + q.x) * s, q.y)), new List<(Vector3, Vector3, float)> { (new Vector3(0, 0, -d / 2), X, 0), (new Vector3(0, 0, d / 2), X, d) });
                k.On(Galva, c, X, Y, Z).Sweep(System.Array.ConvertAll(side, q => new Vector2((d / 2 - 0.026f + q.x) * s, q.y)), new List<(Vector3, Vector3, float)> { (new Vector3(-w / 2, 0, 0), Z, 0), (new Vector3(w / 2, 0, 0), Z, w) });
            }
        }

        /// <summary>Pingos e manchas secas num sítio plano.</summary>
        public static void Drips(Link k, string ink, Vector3 c, float w, float d, int count, int seed)
        {
            var r = new System.Random(seed);
            float A() => (float)r.NextDouble();
            for (int i = 0; i < count; i++)
            {
                float size = i < 3 ? 0.022f + A() * 0.03f : 0.003f + 0.012f * A() * A();
                var o = new Vector2[i < 3 ? 22 : 10];
                float p1 = A() * 6, p2 = A() * 6;
                for (int j = 0; j < o.Length; j++)
                {
                    float a = j * Mathf.PI * 2 / o.Length, q = size * (1 + 0.22f * Mathf.Sin(a * 3 + p1) + 0.12f * Mathf.Sin(a * 5 + p2));
                    o[j] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * q;
                }
                k.On(ink, c + new Vector3((A() - 0.5f) * (w - size * 2.6f), 0, (A() - 0.5f) * (d - size * 2.6f)), X, Z, Y).Plate(o, -0.001f, 0.0011f + size * 0.015f, 0.0008f);
            }
        }

        /// <summary>Abraçadeira de um tubo, com o braço que a prende a outro sítio.</summary>
        public static void Clamp(Link k, Vector3 p, Vector3 d, Vector3 to, float r = R)
        {
            Along(k, Galva, p, d).Turn(24, (-0.016f, r), (-0.016f, r + 0.0045f), (0.016f, r + 0.0045f), (0.016f, r));
            Vector3 v = to - p, way = v.normalized, side = Vector3.Cross(d, way);
            k.On(Galva, p, side, d, way).Plate(Mold.Rect(0.026f, 0.026f, 0.004f), r, v.magnitude, 0.001f, 1);
            foreach (int s in Sides)
            {
                k.On(Galva, p + side * (s * (r + 0.012f)), way, d, side).Plate(Mold.Rect(0.016f, 0.03f, 0.003f), -0.01f, 0.01f, 0.001f);
                k.On(Bolt, p + side * (s * (r + 0.013f)) - way * 0.008f, side, d, -way).Bolt(0.0095f, s);
            }
        }
    }

    /// <summary>
    /// Fila de tanques das cores de base (ver Conceitos/tinta-1-tanques.jpg) e os tubos que andam por cima: vermelho,
    /// amarelo, azul, branco e preto para a misturadora, e a cor misturada para a cabine de pintura. Um tanque por célula.
    /// Por agora só existe na zona de testes (Factory.exe -tapete-real).
    /// </summary>
    public sealed class RealTanks
    {
        /// <summary>More = o que os tanques cresceram em altura, sem ocuparem mais chão: 2,2 m até à tampa.</summary>
        internal const float Rad = 0.37f, Tray = 0.005f, Beam = 2.42f;
        /// <summary>No jogo são mais baixos, para caberem debaixo dos tubos do teto.</summary>
        internal static float More = 0.74f;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly string[] Inks = { "RealInkRed", "RealInkYellow", "RealInkBlue", "RealInkWhite", "RealInkBlack" };
        const string Steel = RealPlumbing.Steel, Metal = RealPlumbing.Metal, Bolt = RealPlumbing.Bolt, Dark = RealPlumbing.Dark, Galva = RealPlumbing.Galva;

        public readonly Transform t;
        public int Triangles { get; private set; }

        /// <param name="first">Meio da célula do primeiro tanque. Os outros seguem para +X, e a frente é -Z.</param>
        public RealTanks(Transform parent, Vector3 first, Vector3 mixer, Vector3 booth)
        {
            t = new GameObject("Tanques realistas").transform;
            t.SetParent(parent, false);
            for (int i = 0; i < Inks.Length; i++)
            {
                var k = new Link("Tanque " + (i + 1), t);
                k.t.localPosition = first + X * i;
                Tank(k, Inks[i], 1.12f + More - i * 37 % 5 * 0.07f, i);
                Triangles += RealPlumbing.Finish(k);
                new Hose("Cabo da sonda", k.t, Mats.Sample("RealHose"), 0.005f, 0.3f, false).Set(new Vector3(-0.132f, 1.632f + More, 0.05f), new Vector3(-0.095f, 1.655f + More, 0.05f), new Vector3(-0.05f, 1.63f + More, 0.04f), new Vector3(-0.036f, 1.57f + More, 0.025f), new Vector3(-0.036f, 1.535f + More, 0.02f));
            }
            var rack = new Link("Estrutura", t);
            Rack(rack, first);
            Triangles += RealPlumbing.Finish(rack);
            var pipes = new Link("Tubos", t);
            Pipes(pipes, first, mixer, booth);
            Triangles += RealPlumbing.Finish(pipes);
        }

        /// <summary>Altura da tampa a uma distância do meio.</summary>
        static float Lid(float r) => 1.345f + More + 0.115f * Mathf.Sqrt(Mathf.Max(0, 1 - r * r / (0.362f * 0.362f)));

        /// <summary>O tanque do jogo tem o corpo em vidro, para se ver a tinta de qualquer lado. Estas são as alturas do vidro e da tinta.</summary>
        internal static bool Window;
        internal const float Low = 0.7f, Full = 1.38f, High = 1.42f;

        /// <summary>O corpo em vidro: dois aros de aço com vedante, tirantes, e uma régua à frente e outra atrás.</summary>
        static void Barrel(Link k)
        {
            k.On(Steel, default, X, Z, Y).Turn(72, (0.56f, Rad), (0.566f, Rad + 0.0018f), (0.574f, Rad + 0.0018f), (0.58f, Rad), (Low - 0.03f, Rad), (Low - 0.028f, Rad + 0.018f), (Low - 0.002f, Rad + 0.018f), (Low, Rad + 0.016f), (Low, Rad - 0.012f))
                .Turn(72, (High, Rad - 0.012f), (High, Rad + 0.016f), (High + 0.002f, Rad + 0.018f), (High + 0.028f, Rad + 0.018f), (High + 0.03f, Rad), (1.3f + More, Rad), (1.302f + More, Rad + 0.016f), (1.304f + More, Rad + 0.018f), (1.317f + More, Rad + 0.018f), (1.319f + More, Rad + 0.016f));
            k.On(RealPlumbing.Rubber, default, X, Z, Y).Turn(64, (Low, Rad + 0.006f), (Low + 0.008f, Rad + 0.005f), (Low + 0.009f, Rad - 0.002f)).Turn(64, (High - 0.009f, Rad - 0.002f), (High - 0.008f, Rad + 0.005f), (High, Rad + 0.006f));
            // Quase sem cor, para a tinta se ver viva lá dentro.
            k.On("RealGuard", default, X, Z, Y).Turn(72, (Low, Rad - 0.003f), (High, Rad - 0.003f));
            // Tirantes que apertam os dois aros contra o vidro.
            for (int i = 0; i < 6; i++)
            {
                float a = (30 + i * 60) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (Rad + 0.011f);
                k.On(Metal, p, X, Z, Y).Turn(14, (Low - 0.045f, 0), (Low - 0.045f, 0.0065f), (High + 0.045f, 0.0065f), (High + 0.045f, 0));
                foreach (float y in new[] { Low - 0.028f, High + 0.028f }) k.On(Bolt, p + Y * y, X, Z, y < 1 ? -Y : Y).Plate(Mold.Hex(0.022f, a), 0, 0.011f, 0.001f, 1);
            }
            // Réguas: um risco por cada 5 litros, e um maior por cada 25.
            foreach (int s in Sides)
            {
                Vector3 n = Z * s, w = X * s;
                k.On("RealInkWhite", n * (Rad - 0.001f) + Y * ((Low + High) / 2), w, Y, n).Plate(Mold.Rect(0.062f, High - Low - 0.024f, 0.006f), 0, 0.004f, 0.001f);
                for (int i = 0; i <= 20; i++)
                {
                    bool big = i % 5 == 0;
                    k.On("RealInkBlack", n * (Rad + 0.003f) + Y * Mathf.Lerp(Low, Full, i / 20f) + w * (big ? 0 : 0.014f), w, Y, n).Plate(Mold.Rect(big ? 0.046f : 0.018f, big ? 0.0045f : 0.0025f, 0), 0, 0.0004f);
                }
            }
            // A vareta da sonda de nível, que desce da tampa.
            k.On(Metal, new Vector3(-0.17f, 0, 0.05f), X, Z, Y).Turn(12, (0.6f, 0), (0.6f, 0.007f), (1.4f + More, 0.007f));
        }

        internal static void Tank(Link k, string ink, float level, int seed)
        {
            RealPlumbing.Tray(k, new Vector3(0, 0, -0.035f), 0.95f, 0.87f, 0.085f);
            RealPlumbing.Drips(k, ink, new Vector3(0, Tray, -0.035f), 0.84f, 0.76f, 46, 30 + seed);
            RealPlumbing.Drips(k, ink, new Vector3(-0.1f, Tray, -0.25f), 0.26f, 0.24f, 16, 60 + seed);

            // Três pernas de tubo, com sapata.
            foreach (float a in new[] { -40f, 220f, 90f })
            {
                Vector3 p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * 0.335f;
                k.On(Steel, p, X, Z, Y).Turn(26, (Tray, 0), (Tray, 0.052f), (Tray + 0.007f, 0.052f), (Tray + 0.009f, 0.028f), (Tray + 0.014f, 0.0255f), (0.6f, 0.0255f), (0.615f, 0.018f), (0.62f, 0));
                k.On(Bolt, p, X, Z, Y).Bolts(3, 0.04f, Tray + 0.007f, 0.011f, a);
                // Chapa soldada entre a perna e o tanque.
                Vector3 o = p.normalized;
                k.On(Steel, o * (Rad - 0.002f) + Y * 0.62f, Vector3.Cross(Y, o), Y, o).Plate(Mold.Round(4, (-0.04f, -0.1f, 0.012f), (0.04f, -0.1f, 0.012f), (0.04f, 0.07f, 0.03f), (-0.04f, 0.07f, 0.03f)), -0.012f, 0.005f, 0.0015f);
            }

            // Fundo copado, corpo, e a junta da tampa.
            k.On(Steel, default, X, Z, Y).Turn(72, (0.402f, 0), (0.405f, 0.08f), (0.414f, 0.16f), (0.43f, 0.23f), (0.452f, 0.29f), (0.48f, 0.334f), (0.51f, 0.358f), (0.545f, 0.3685f), (0.56f, Rad));
            if (Window) Barrel(k);
            else k.On(Steel, default, X, Z, Y).Turn(72, (0.56f, Rad), (0.566f, Rad + 0.0018f), (0.574f, Rad + 0.0018f), (0.58f, Rad), (1.234f, Rad), (1.238f, Rad + 0.0018f), (1.246f, Rad + 0.0018f), (1.25f, Rad), (1.3f + More, Rad), (1.302f + More, Rad + 0.016f), (1.304f + More, Rad + 0.018f), (1.317f + More, Rad + 0.018f), (1.319f + More, Rad + 0.016f));
            k.On(RealPlumbing.Rubber, default, X, Z, Y).Turn(64, (1.318f + More, Rad + 0.014f), (1.324f + More, Rad + 0.0145f), (1.33f + More, Rad + 0.014f));
            var lid = new List<(float, float)> { (1.329f + More, Rad + 0.016f), (1.331f + More, Rad + 0.018f), (1.342f + More, Rad + 0.018f), (1.344f + More, Rad + 0.015f), (1.3455f + More, 0.362f) };
            for (int i = 1; i <= 14; i++) { float r = 0.362f * Mathf.Cos(i / 14f * Mathf.PI / 2); lid.Add((Lid(r), Mathf.Max(0, r))); }
            k.On(Steel, default, X, Z, Y).Turn(72, lid.ToArray());

            // Grampos que apertam a tampa.
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 4;
                Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), w = Vector3.Cross(Y, o), c = o * (Rad + 0.018f) + Y * (1.323f + More);
                k.On(Metal, c, o, Y, w).Plate(Mold.Round(2, (-0.034f, 0.02f, 0.002f), (0.004f, 0.02f, 0.002f), (0.004f, -0.06f, 0.002f), (0.013f, -0.06f, 0.002f), (0.016f, 0.03f, 0.005f), (-0.034f, 0.03f, 0.002f)), -0.013f, 0.013f, 0.001f);
                k.On(Metal, c + new Vector3(0, -0.045f, 0) - o * 0.016f, w, Y, o).Plate(Mold.Rect(0.034f, 0.05f, 0.004f), -0.003f, 0.018f, 0.001f);
                k.On(Bolt, c + o * -0.022f + Y * 0.028f, o, w, Y).Thread(0, 0.032f, 0.0042f).Nut(0.003f, 0.013f, 0.008f, a).Turn(12, (0.02f, 0), (0.02f, 0.008f), (0.031f, 0.009f), (0.033f, 0.007f), (0.033f, 0));
            }

            // Faixa de cor.
            float band = 1.4f + Mathf.Min(0, More - 0.74f) * 0.7f;
            float tall = 0.32f;
            if (Window) (band, tall) = (High + 0.045f, 0.085f);
            k.On(ink, default, X, Z, Y).Turn(72, (band, Rad), (band, Rad + 0.0013f), (band + tall, Rad + 0.0013f), (band + tall, Rad));

            // Boca do meio, com abraçadeira, por onde entram os cabos, e a sonda de nível.
            Vector3 top = Y * More;
            k.On(Steel, top, X, Z, Y).Turn(32, (1.44f, 0.052f), (1.474f, 0.052f), (1.476f, 0.064f), (1.486f, 0.067f), (1.496f, 0.064f), (1.498f, 0.055f), (1.505f, 0.05f), (1.505f, 0));
            k.On(Metal, top, X, Z, Y).Turn(32, (1.478f, 0.067f), (1.48f, 0.071f), (1.492f, 0.071f), (1.494f, 0.067f));
            k.On(Metal, new Vector3(0, 1.486f + More, -0.07f), Y, Z, X).Plate(Mold.Rect(0.02f, 0.022f, 0.004f), -0.012f, 0.012f, 0.0015f).Turn(10, (-0.026f, 0.004f), (0.026f, 0.004f));
            k.On(Dark, new Vector3(-0.036f, 1.505f + More, 0.02f), X, Z, Y).Plate(Mold.Hex(0.022f, 0.2f), 0, 0.01f, 0.001f, 1).Turn(16, (0.01f, 0.0095f), (0.022f, 0.0075f), (0.022f, 0));
            Vector3 s = new Vector3(-0.17f, More, 0.05f);
            k.On(Metal, s, X, Z, Y).Turn(24, (1.41f, 0.018f), (1.46f, 0.018f), (1.462f, 0.027f), (1.478f, 0.027f), (1.48f, 0.016f), (1.53f, 0.016f)).Plate(Mold.Hex(0.044f, 0), 1.49f, 1.51f, 0.002f, 1);
            k.On(Dark, s, X, Z, Y).Turn(28, (1.526f, 0.016f), (1.53f, 0.03f), (1.536f, 0.033f), (1.6f, 0.033f), (1.603f, 0.0355f), (1.625f, 0.0355f), (1.63f, 0.031f), (1.648f, 0.031f), (1.653f, 0.026f), (1.653f, 0));
            k.On(Dark, s + new Vector3(0.03f, 1.617f, 0), Z, Y, X).Turn(14, (0, 0.0085f), (0.012f, 0.0085f), (0.016f, 0.0065f), (0.016f, 0));
            k.On("RealLens", s + new Vector3(0, 1.585f, -0.0325f), X, Y, -Z).Turn(12, (0, 0.005f), (0.002f, 0.004f), (0.002f, 0));
            // Respiro, do outro lado da tampa.
            k.On(Metal, new Vector3(0.13f, More, 0.17f), X, Z, Y).Turn(20, (1.4f, 0.014f), (1.475f, 0.014f), (1.478f, 0.024f), (1.498f, 0.026f), (1.504f, 0.02f), (1.507f, 0));

            // Visor de nível: placa branca com riscos, tubo de vidro e a tinta lá dentro.
            if (!Window)
            {
            const float low = 0.655f, reach = Rad + 0.034f;
            float high = 1.2f + More;
            k.On("RealInkWhite", new Vector3(0, (low + high) / 2, -Rad - 0.004f), X, Y, -Z).Plate(Mold.Rect(0.052f, high - low - 0.03f, 0.006f), 0, 0.004f, 0.001f);
            for (int i = 0; i <= 50 && low + 0.04f + i * 0.0241f < high - 0.035f; i++)
                foreach (int e in Sides)
                    k.On("RealInkBlack", new Vector3(e * (i % 5 == 0 ? 0.0175f : 0.0205f), low + 0.04f + i * 0.0241f, -Rad - 0.008f), X, Y, -Z).Plate(Mold.Rect(i % 5 == 0 ? 0.013f : 0.007f, 0.0018f, 0), 0, 0.0004f);
            foreach (float y in new[] { low, high })
            {
                float up = y == low ? 1 : -1;
                k.On(Metal, new Vector3(0, y, -Rad), X, Y, -Z).Turn(26, (-0.004f, 0.03f), (0.004f, 0.03f), (0.007f, 0.019f), (0.05f, 0.019f), (0.054f, 0.014f), (0.062f, 0.014f), (0.062f, 0));
                k.On(Metal, new Vector3(0, y, -reach), X, Z, Y * up).Turn(22, (-0.03f, 0), (-0.03f, 0.012f), (-0.026f, 0.015f), (0.018f, 0.015f), (0.02f, 0.0165f), (0.034f, 0.0165f), (0.036f, 0.013f));
            }
            k.On(ink, new Vector3(0, 0, -reach), X, Z, Y).Turn(18, (low, 0.0085f), (level, 0.0085f), (level + 0.001f, 0));
            k.On(RealPlumbing.Pane, new Vector3(0, 0, -reach), X, Z, Y).Turn(22, (low + 0.03f, 0.0118f), (high - 0.03f, 0.0118f));

            }

            // Saída por baixo, válvula e bomba.
            float axle = Tray + RealPlumbing.Axle;
            Vector3 pump = new Vector3(0.08f, Tray, -0.12f), exit = new Vector3(-0.11f, 0, -0.27f);
            RealPlumbing.Pump(k, pump, -Z);
            k.On(Steel, default, X, Y, Z).Pipe(0.019f, 0.045f, exit + Y * 0.46f, exit + Y * axle, new Vector3(exit.x, axle, pump.z), new Vector3(pump.x - RealPlumbing.Mouth, axle, pump.z));
            RealPlumbing.Flange(k, exit + Y * 0.418f, Y, 0.019f);
            RealPlumbing.BallValve(k, exit + Y * 0.325f, Y, -Z, X, 0.019f);
            // O tubo que sobe vem preso ao tanque.
            Vector3 up2 = Riser;
            foreach (float y in Window ? new[] { 0.61f, 1.49f } : new[] { 0.68f, 1.31f, 1.94f }) if (y < 1.2f + More) RealPlumbing.Clamp(k, up2 + Y * y, Y, Vector3.Lerp(up2, default, 1 - Rad / up2.magnitude) + Y * y);
            foreach (float y in new[] { 0.42f, 1.6f }) RealPlumbing.Flange(k, up2 + Y * y, Y);
        }

        /// <summary>Sítio do tubo que sobe, a contar do meio do tanque.</summary>
        internal static readonly Vector3 Riser = new Vector3(0.425f, 0, -0.12f);

        static void Rack(Link k, Vector3 first)
        {
            float z = first.z + 0.452f, left = first.x - 0.45f, right = first.x + 4.45f;
            var post = RealControl.Extrusion(0.08f, 0.08f, 1, 1, 0.014f, 0.022f);
            var arm = RealControl.Extrusion(0.04f, 0.04f, 1, 1, 0.007f, 0.011f);
            foreach (float x in new[] { left, (left + right) / 2, right })
            {
                Vector3 p = new Vector3(x, 0, z);
                k.On(Galva, p, X, Z, Y).Plate(post, 0.01f, Beam + 0.14f).Plate(Mold.Rect(0.085f, 0.085f, 0.004f), Beam + 0.14f, Beam + 0.144f, 0.0006f);
                // A sapata fica dentro da célula: só sobra para trás e para os lados.
                k.On(Galva, p, X, Z, Y).Plate(Mold.Rect(0.1f, 0.094f, 0.006f), 0, 0.01f, 0.0015f, 1);
            }
            foreach (float y in new[] { Beam, 1.45f }) RealControl.Bar(k, Galva, new Vector3(left - 0.04f, y, z - 0.06f), new Vector3(right + 0.04f, y, z - 0.06f), Y, arm, Vector2.one * 0.04f);
            foreach (float x in new[] { left, (left + right) / 2, right })
                foreach (float y in new[] { Beam, 1.45f }) k.On(Bolt, new Vector3(x, y, z - 0.08f), X, Y, -Z).Bolt(0.02f, x);
            for (int i = 0; i < Inks.Length; i++)
            {
                Vector3 p = first + X * i + Riser + Y * Beam;
                RealControl.Bar(k, Galva, new Vector3(p.x + 0.05f, Beam + 0.04f, z - 0.04f), new Vector3(p.x + 0.05f, Beam + 0.04f, p.z - 0.05f), Y, arm, Vector2.one * 0.04f);
                RealPlumbing.Clamp(k, p + Y * 0.04f, Y, p + new Vector3(0.032f, 0.04f, 0));
            }
        }

        /// <summary>Suporte pendurado do teto: dois varões e uma calha por baixo dos tubos.</summary>
        static void Hanger(Link k, Vector3 a, Vector3 b, params Vector3[] pipes)
        {
            Vector3 d = (b - a).normalized;
            float y = RealPlumbing.High - RealPlumbing.R - 0.0245f;
            RealControl.Bar(k, Galva, new Vector3(a.x, y, a.z), new Vector3(b.x, y, b.z), Y, RealControl.Extrusion(0.04f, 0.04f, 1, 1, 0.007f, 0.011f), Vector2.one * 0.04f);
            foreach (var p in new[] { a + d * 0.04f, b - d * 0.04f })
            {
                Vector3 o = new Vector3(p.x, 0, p.z);
                k.On(Bolt, o, X, Z, Y).Turn(10, (y - 0.05f, 0), (y - 0.05f, 0.005f), (RealPlumbing.Roof, 0.005f)).Nut(y - 0.034f, 0.018f, 0.012f).Nut(y + 0.021f, 0.018f, 0.012f);
                k.On(Galva, o, X, Z, Y).Plate(Mold.Rect(0.09f, 0.09f, 0.006f), RealPlumbing.Roof - 0.008f, RealPlumbing.Roof, 0.001f);
            }
            Vector3 along = Vector3.Cross(Y, d);
            foreach (var p in pipes)
            {
                Vector3 c = new Vector3(p.x, RealPlumbing.High, p.z);
                RealPlumbing.Along(k, Galva, c, along).Turn(24, (-0.014f, RealPlumbing.R), (-0.014f, RealPlumbing.R + 0.004f), (0.014f, RealPlumbing.R + 0.004f), (0.014f, RealPlumbing.R));
                foreach (int s in Sides) k.On(Bolt, new Vector3(c.x, y + 0.02f, c.z) + d * (s * (RealPlumbing.R + 0.014f)), X, Z, Y).Bolt(0.011f, s);
            }
        }

        static void Pipes(Link k, Vector3 first, Vector3 mixer, Vector3 booth)
        {
            const float high = RealPlumbing.High, r = RealPlumbing.R;
            Vector3 up = Y * high;
            Mold Steely() => k.On(Steel, default, X, Y, Z);
            float row = mixer.z + RealMixer.InZ;
            for (int i = 0; i < Inks.Length; i++)
            {
                Vector3 p = first + X * i + Riser, port = first + X * i + new Vector3(0.08f + RealPlumbing.Mouth, Tray + RealPlumbing.Axle, -0.12f);
                var path = new List<Vector3> { port, new Vector3(p.x, port.y, p.z), p + up };
                // Cada tubo vira num sítio diferente, o de mais longe por fora, para nunca se cruzarem.
                float x = mixer.x + RealMixer.InX[i], turn = row + 0.17f * (Inks.Length - i);
                if (Mathf.Abs(x - p.x) > 0.01f)
                {
                    path.Add(new Vector3(p.x, high, turn));
                    path.Add(new Vector3(x, high, turn));
                }
                path.Add(new Vector3(x, high, row));
                path.Add(new Vector3(x, RealMixer.InY, row));
                Steely().Pipe(r, 0.07f, path.ToArray());
                RealPlumbing.Band(k, Inks[i], p + Y * 2.6f, Y);
                RealPlumbing.Band(k, Inks[i], new Vector3(p.x, high, first.z - 0.9f), Z);
                RealPlumbing.Flange(k, new Vector3(p.x, high, first.z - 0.6f), Z);
            }
            float over = first.z - 1.5f;
            Hanger(k, new Vector3(first.x + 0.25f, 0, over), new Vector3(first.x + 2.6f, 0, over), first + Riser, first + Riser + X, first + Riser + X * 2);
            // Os anéis têm de ficar por cima da calha, no z dela.
            Hanger(k, new Vector3(first.x + 3.2f, 0, over), new Vector3(first.x + 4.6f, 0, over), first + Riser + X * 3, first + Riser + X * 4);

            // A cor misturada: da bomba da misturadora, por cima dela, até ao telhado da cabine.
            Vector3 from = mixer + RealMixer.Out, to = booth;
            float lane = to.z;
            Steely().Pipe(r, 0.045f, from, new Vector3(mixer.x + RealMixer.RiserX, from.y, from.z), new Vector3(mixer.x + RealMixer.RiserX, high, from.z), new Vector3(mixer.x + RealMixer.RiserX, high, lane), new Vector3(to.x, high, lane), to);
            Vector3 rise = new Vector3(mixer.x + RealMixer.RiserX, 0, from.z);
            foreach (float y in new[] { 0.8f, 2.05f }) RealPlumbing.Band(k, "RealInkOrange", rise + Y * y, Y);
            foreach (float y in new[] { 0.5f, 1.6f }) RealPlumbing.Flange(k, rise + Y * y, Y);
            foreach (float x in new[] { mixer.x - 0.3f, to.x + 0.5f }) RealPlumbing.Band(k, "RealInkOrange", new Vector3(x, high, lane), X);
            RealPlumbing.Flange(k, new Vector3(mixer.x - 0.9f, high, lane), X);
            foreach (float x in new[] { mixer.x - 1.2f, to.x + 0.9f }) Hanger(k, new Vector3(x, 0, lane - 0.14f), new Vector3(x, 0, lane + 0.14f), new Vector3(x, 0, lane));
            RealPlumbing.Band(k, "RealInkOrange", to + Y * 0.42f, Y);
        }
    }
}
