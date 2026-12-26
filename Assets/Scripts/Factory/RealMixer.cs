using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Misturadora de tintas (ver Conceitos/tinta-2-misturadora.jpg): depósito fechado de inox com uma janela, cinco
    /// entradas por cima com medidor e válvula, pás a rodar lá dentro, e a bomba que manda a cor misturada. Ocupa 2 células.
    /// Por agora só existe na zona de testes (Factory.exe -tapete-real).
    /// </summary>
    public sealed class RealMixer
    {
        const float Rad = 0.42f, Low = 0.6f, High = 1.4f, Level = 1.05f;
        /// <summary>Entradas: sítio de cada uma ao lado, o z delas e a altura onde o tubo do teto encaixa.</summary>
        public static readonly float[] InX = { -0.275f, -0.15f, -0.025f, 0.1f, 0.225f };
        public const float InZ = 0.17f, InY = 1.93f, RiserX = 0.755f;
        /// <summary>Boca da bomba, de onde sai a tinta misturada.</summary>
        public static readonly Vector3 Out = new Vector3(0.62f + RealPlumbing.Mouth, 0.196f + RealPlumbing.Axle, 0);

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Steel = RealPlumbing.Steel, Metal = RealPlumbing.Metal, Bolt = RealPlumbing.Bolt, Dark = RealPlumbing.Dark, Grey = RealPlumbing.Grey,
            Rubber = RealPlumbing.Rubber, Yellow = RealPlumbing.Yellow, Red = RealPlumbing.Red;

        internal static Vector3 LampAt => Tower + Y * 0.094f;

        public readonly Transform t;
        public int Triangles { get; private set; }
        readonly Transform paint, shaft;
        readonly Material swirl;
        readonly Texture2D screen;
        Texture2D turning;

        public RealMixer(Transform parent)
        {
            t = new GameObject("Misturadora realista").transform;
            t.SetParent(parent, false);
            var k = new Link("Depósito", t);
            Vessel(k);
            Window(k);
            Lid(k);
            Outlet(k);
            Frame(k);
            Cabinet(k);
            Triangles += RealPlumbing.Finish(k);

            var ink = new Link("Tinta", t);
            Paint(ink);
            Triangles += RealPlumbing.Finish(ink);
            paint = ink.t;
            // A tinta da janela é uma cópia, para poder mudar de cor.
            swirl = Mats.Copy("RealSwirl");
            foreach (var r in paint.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterial = swirl;
                r.receiveShadows = false;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var axis = new Link("Pás", t);
            Paddles(axis);
            Triangles += axis.Show();
            shaft = axis.t;

            // Luz de dentro do depósito, ecrã e coluna.
            var glow = new Mold().Axes(new Vector3(-0.1f, 1.375f, -0.2f), X, Z, -Y).Turn(28, (0, 0.034f), (0.008f, 0.032f), (0.014f, 0.02f), (0.016f, 0));
            glow.Show("Luz", t, RealControl.Glowing(new Color(1, 0.85f, 0.62f) * 3.2f, null)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lamp = new GameObject("Claridade").AddComponent<Light>();
            lamp.transform.SetParent(t, false);
            lamp.transform.localPosition = new Vector3(-0.05f, 1.33f, -0.16f);
            lamp.type = LightType.Point;
            lamp.range = 0.75f;
            lamp.intensity = 0.55f;
            lamp.color = new Color(1, 0.88f, 0.7f);
            lamp.shadows = LightShadows.None;
            screen = new Texture2D(320, 200, TextureFormat.RGBA32, true) { name = "Ecrã da misturadora", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            var glass = new Mold().Axes(ScreenAt, X, Y, -Z).Label(default, 0.2f, 0.125f, 0, new Rect(0, 0, 1, 1));
            glass.Show("Ecrã", t, RealControl.Glowing(Color.white * 1.1f, screen)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            RealSaw.Lamp(t, Pal.GlowWarm, LampAt);
            Fill(new[] { 1, 1, 0, 0, 0 });
        }

        /// <summary>Ponto do corpo: a é o ângulo a partir da frente, para a direita de quem olha.</summary>
        static Vector3 Round(float a, float y, float r) => new Vector3(Mathf.Sin(a) * r, y, -Mathf.Cos(a) * r);
        static Vector3 Away(Vector3 p) => new Vector3(p.x, 0, p.z);

        // ---------- Depósito ----------

        const float WinY = 0.99f, WinW = 0.5f, WinH = 0.56f, WinR = 0.075f, Sector = 0.44f;

        /// <summary>Contorno da janela, com muitos pontos para acompanhar a curva do depósito. out alarga-o.</summary>
        static Vector2[] Outline(float grow)
        {
            var o = new List<Vector2>();
            float w = WinW / 2 - WinR, h = WinH / 2 - WinR;
            void Arc(float x, float y, float from) { for (int i = 0; i <= 8; i++) { float a = (from + i * 11.25f) * Mathf.Deg2Rad; o.Add(new Vector2(x, y) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (WinR + grow)); } }
            void Side(Vector2 a, Vector2 b) { for (int i = 1; i < 14; i++) o.Add(Vector2.Lerp(a, b, i / 14f)); }
            float W = WinW / 2 + grow, H = WinH / 2 + grow;
            Arc(w, h, 0);
            Side(new Vector2(w, H), new Vector2(-w, H));
            Arc(-w, h, 90);
            Side(new Vector2(-W, h), new Vector2(-W, -h));
            Arc(-w, -h, 180);
            Side(new Vector2(-w, -H), new Vector2(w, -H));
            Arc(w, -h, 270);
            Side(new Vector2(W, -h), new Vector2(W, h));
            o.Add(o[0]);
            return o.ToArray();
        }

        static Vector3[] Wrap(Vector2[] o, float r) => System.Array.ConvertAll(o, p => Round(p.x / Rad, WinY + p.y, r));

        static void Vessel(Link k)
        {
            // Corpo: a parte de trás inteira, e à frente a chapa que contorna a janela.
            float half = Sector / Rad;
            var rows = new List<Vector3[]>();
            foreach (float y in new[] { Low, 0.8f, 1, 1.2f, High })
            {
                var row = new Vector3[61];
                for (int j = 0; j <= 60; j++) row[j] = Round(Mathf.Lerp(half, Mathf.PI * 2 - half, j / 60f), y, Rad);
                rows.Add(row);
            }
            k.On(Steel, default, X, Y, Z).Loft(rows.ToArray(), Away, true);

            var hole = Outline(0);
            var edge = new Vector2[hole.Length];
            float up = High - WinY, down = WinY - Low;
            for (int i = 0; i < hole.Length; i++)
            {
                var p = hole[i];
                float tall = p.y > 0 ? up : down, grow = Mathf.Min(Sector / Mathf.Max(1e-5f, Mathf.Abs(p.x)), tall / Mathf.Max(1e-5f, Mathf.Abs(p.y)));
                edge[i] = p * grow;
            }
            // O ponto mais perto de cada canto vai mesmo para lá, senão a chapa ficava com os cantos cortados.
            foreach (int a in Sides)
                foreach (int b in Sides)
                {
                    var corner = new Vector2(a * Sector, b > 0 ? up : -down);
                    int best = 0;
                    for (int i = 0; i < edge.Length; i++) if ((edge[i] - corner).sqrMagnitude < (edge[best] - corner).sqrMagnitude) best = i;
                    edge[best] = corner;
                }
            edge[edge.Length - 1] = edge[0];
            rows.Clear();
            for (int i = 0; i <= 6; i++)
            {
                var row = new Vector2[hole.Length];
                for (int j = 0; j < row.Length; j++) row[j] = Vector2.Lerp(hole[j], edge[j], i / 6f);
                rows.Add(Wrap(row, Rad));
            }
            k.On(Steel, default, X, Y, Z).Loft(rows.ToArray(), Away, true);

            // Parede de dentro, que se vê pela janela.
            rows.Clear();
            foreach (float y in new[] { Low, 1, High })
            {
                var row = new Vector3[49];
                for (int j = 0; j <= 48; j++) row[j] = Round(j * Mathf.PI / 24, y, Rad - 0.006f);
                rows.Add(row);
            }
            k.On(Steel, default, X, Y, Z).Loft(rows.ToArray(), p => -Away(p), true);

            // Fundo copado, cintas e a flange de baixo da tampa.
            k.On(Steel, default, X, Z, Y).Turn(80, (0.452f, 0), (0.455f, 0.09f), (0.464f, 0.18f), (0.48f, 0.26f), (0.502f, 0.33f), (0.53f, 0.38f), (0.56f, 0.407f), (0.585f, 0.417f), (Low, Rad), (Low + 0.003f, Rad + 0.002f), (Low + 0.011f, Rad + 0.002f), (Low + 0.014f, Rad))
                .Turn(80, (1.386f, Rad), (1.39f, Rad + 0.004f), (1.398f, Rad + 0.01f), (1.4f, Rad + 0.046f), (1.402f, Rad + 0.048f), (1.416f, Rad + 0.048f), (1.418f, Rad + 0.046f));
            k.On(Rubber, default, X, Z, Y).Turn(72, (1.417f, Rad + 0.043f), (1.42f, Rad + 0.044f), (1.423f, Rad + 0.043f));
        }

        static void Window(Link k)
        {
            Vector3[] Row(float grow, float lift) => Wrap(Outline(grow), Rad + lift);
            Vector3 Out(Vector3 p)
            {
                // Para fora do aro: longe do depósito e longe do meio da janela.
                var a = Mathf.Atan2(p.x, -p.z) * Rad;
                return Away(p).normalized * 2 + (Vector3.right * a + Y * (p.y - WinY)).normalized * 0.01f;
            }
            k.On(Metal, default, X, Y, Z).Loft(new[] { Row(0.05f, -0.001f), Row(0.0495f, 0.006f), Row(0.047f, 0.0085f), Row(0.02f, 0.0085f), Row(0.0175f, 0.007f), Row(0.017f, 0) }, Out);
            k.On(Rubber, default, X, Y, Z).Loft(new[] { Row(0.0185f, 0.002f), Row(0.0185f, 0.012f), Row(0.015f, 0.0155f), Row(0.004f, 0.0155f), Row(0, 0.0125f) }, Out);
            // O lado de dentro da borracha, virado para o meio da janela.
            k.On(Rubber, default, X, Y, Z).Loft(new[] { Row(0, 0.0125f), Row(-0.001f, 0.004f), Row(-0.001f, -0.008f) }, p => Away(p).normalized * 0.05f - (Vector3.right * (Mathf.Atan2(p.x, -p.z) * Rad) + Y * (p.y - WinY)).normalized);
            for (int i = 0; i < 4; i++)
            {
                // Um parafuso em cada canto do aro.
                var c = new Vector2((i % 2 * 2 - 1) * (WinW / 2 - WinR * 0.35f + 0.033f * 0.72f), (i / 2 * 2 - 1) * (WinH / 2 - WinR * 0.35f + 0.033f * 0.72f));
                Vector3 p = Round(c.x / Rad, WinY + c.y, Rad + 0.0085f);
                RealPlumbing.Along(k, Bolt, p, Away(p).normalized).Bolt(0.0105f, i);
            }
            // Vidro curvo, e os borrifos que ficaram por cima da tinta.
            var glass = new List<Vector3[]>();
            var o = Outline(0.002f);
            for (int i = 0; i <= 6; i++) glass.Add(Wrap(System.Array.ConvertAll(o, p => p * (0.01f + 0.99f * i / 6f)), Rad - 0.001f));
            k.On(RealPlumbing.Pane, default, X, Y, Z).Loft(glass.ToArray(), Away, true);
            var rows = new List<Vector3[]>();
            for (int i = 0; i <= 2; i++)
            {
                var row = new Vector3[21];
                for (int j = 0; j <= 20; j++) row[j] = Round((j / 10f - 1) * 0.24f / Rad, Level + i * 0.1f, Rad - 0.005f);
                rows.Add(row);
            }
            k.On("RealSpeck", default, X, Y, Z).Loft(rows.ToArray(), Away, true, (i, j) => new Vector2(0.1f + j * 0.02f, 0.12f + i * 0.28f));
        }

        static float Dome(float r) => 1.448f + 0.13f * Mathf.Sqrt(Mathf.Max(0, 1 - r * r / (0.41f * 0.41f)));

        static void Lid(Link k)
        {
            var lid = new List<(float, float)> { (1.422f, Rad + 0.046f), (1.424f, Rad + 0.048f), (1.438f, Rad + 0.048f), (1.44f, Rad + 0.046f), (1.442f, Rad - 0.002f), (1.448f, 0.41f) };
            for (int i = 1; i <= 16; i++) { float r = 0.41f * Mathf.Cos(i / 16f * Mathf.PI / 2); lid.Add((Dome(r), Mathf.Max(0, r))); }
            k.On(Steel, default, X, Z, Y).Turn(80, lid.ToArray());
            for (int i = 0; i < 24; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 12;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (Rad + 0.026f);
                k.On(Bolt, p, X, Z, Y).Thread(1.376f, 1.389f, 0.0062f).Thread(1.451f, 1.464f, 0.0062f).Nut(1.44f, 0.02f, 0.012f, a * 3).Nut(1.388f, 0.02f, 0.012f, a * 2);
            }

            // Motorredutor: flange, caixa, motor com alhetas a pique e capota.
            const float b = 1.57f;
            k.On(Metal, default, X, Z, Y).Turn(40, (b - 0.015f, 0.1f), (b + 0.022f, 0.1f), (b + 0.024f, 0.117f), (b + 0.036f, 0.117f), (b + 0.038f, 0.115f), (b + 0.038f, 0));
            k.On(Bolt, default, X, Z, Y).Bolts(8, 0.105f, b + 0.038f, 0.013f);
            k.On(Dark, default, X, Z, Y).Turn(44, (b + 0.038f, 0), (b + 0.038f, 0.092f), (b + 0.05f, 0.092f), (b + 0.054f, 0.078f), (b + 0.064f, 0.074f), (b + 0.15f, 0.078f), (b + 0.156f, 0.094f), (b + 0.159f, 0.097f), (b + 0.176f, 0.097f), (b + 0.179f, 0.094f), (b + 0.18f, 0.078f), (b + 0.2f, 0.078f), (b + 0.2f, 0));
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                Vector3 w = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                k.On(Dark, w * 0.074f + Y * (b + 0.105f), w, Y, Vector3.Cross(w, Y)).Plate(Mold.Rect(0.026f, 0.098f, 0.003f), -0.0035f, 0.0035f, 0.001f);
            }
            k.On(Bolt, default, X, Z, Y).Bolts(8, 0.0865f, b + 0.179f, 0.011f, 0.2f);
            const int fins = 30;
            var o = new List<Vector2>();
            for (int i = 0; i < fins; i++)
                foreach (var (q, r) in new[] { (0.1f, 0.076f), (0.3f, 0.093f), (0.55f, 0.093f), (0.75f, 0.076f) })
                {
                    float a = (i + q) * Mathf.PI * 2 / fins;
                    o.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            k.On(Dark, default, X, Z, Y).Plate(o.ToArray(), b + 0.198f, b + 0.4f, 0.0015f, 1)
                .Turn(44, (b + 0.398f, 0.07f), (b + 0.4f, 0.096f), (b + 0.404f, 0.098f), (b + 0.47f, 0.098f), (b + 0.485f, 0.09f), (b + 0.49f, 0.078f), (b + 0.49f, 0));
            Vector3 box = new Vector3(0.088f, b + 0.29f, 0);
            k.On(Dark, box, Z, Y, X).Plate(Mold.Rect(0.1f, 0.1f, 0.01f), 0, 0.034f, 0.003f, 1).Plate(Mold.Rect(0.106f, 0.106f, 0.01f), 0.034f, 0.044f, 0.002f, 1);
            foreach (int s in Sides) foreach (int e in Sides) k.On(Bolt, box + new Vector3(0.044f, s * 0.043f, e * 0.043f), Z, Y, X).Bolt(0.009f, s + e);
            k.On("RealHose", default, X, Y, Z).Pipe(0.0075f, 0.03f, box + new Vector3(0.022f, -0.05f, 0), box + new Vector3(0.022f, -0.1f, 0), new Vector3(0.11f, b + 0.19f, -0.17f), new Vector3(0.11f, 1.5f, -0.17f));
            k.On(Dark, new Vector3(0.11f, 0, -0.17f), X, Z, Y).Turn(16, (Dome(0.2f) - 0.01f, 0.013f), (Dome(0.2f) + 0.02f, 0.013f), (Dome(0.2f) + 0.03f, 0.009f), (Dome(0.2f) + 0.03f, 0));

            // Entradas: boca soldada, flange, medidor, válvula azul, e o tubo do teto.
            string[] inks = { "RealInkRed", "RealInkYellow", "RealInkBlue", "RealInkWhite", "RealInkBlack" };
            for (int i = 0; i < inks.Length; i++)
            {
                Vector3 p = new Vector3(InX[i], 0, InZ);
                float low = Dome(new Vector2(p.x, p.z).magnitude);
                k.On(Steel, p, X, Z, Y).Turn(26, (low - 0.03f, RealPlumbing.R), (1.645f, RealPlumbing.R)).Turn(26, (low - 0.012f, 0.033f), (low + 0.006f, 0.031f), (low + 0.014f, RealPlumbing.R));
                RealPlumbing.Flange(k, p + Y * 1.605f, Y);
                RealPlumbing.Meter(k, inks[i], p + Y * 1.7f, Y, -Z);
                k.On(Steel, p, X, Z, Y).Turn(26, (1.755f, RealPlumbing.R), (InY + 0.01f, RealPlumbing.R));
                // As que ficam atrás do motor viram o atuador para o outro lado.
                RealPlumbing.Actuated(k, p + Y * 1.84f, Y, i is 2 or 3 ? Z : -Z);
                RealPlumbing.Band(k, inks[i], p + Y * 2.12f, Y);
            }
            // Boca de visita, à direita e atrás.
            Vector3 v = new Vector3(0.24f, 0, 0.02f);
            k.On(Metal, v, X, Z, Y).Turn(30, (Dome(0.24f) - 0.03f, 0.042f), (1.585f, 0.042f), (1.587f, 0.056f), (1.598f, 0.056f), (1.6f, 0.053f), (1.602f, 0.056f), (1.614f, 0.056f), (1.616f, 0.053f), (1.616f, 0));
            k.On(Bolt, v, X, Z, Y).Bolts(6, 0.046f, 1.616f, 0.011f);
        }

        static void Outlet(Link k)
        {
            float axle = Out.y;
            Vector3 pump = new Vector3(0.62f, 0.196f, 0);
            k.On(Steel, default, X, Y, Z).Pipe(0.024f, 0.045f, new Vector3(0, 0.47f, 0), new Vector3(0, axle, 0), new Vector3(pump.x - RealPlumbing.Mouth, axle, 0));
            RealPlumbing.Flange(k, Y * 0.442f, Y, 0.024f, 8);
            RealPlumbing.Flange(k, new Vector3(0.17f, axle, 0), X, 0.024f, 8);
            RealPlumbing.BallValve(k, new Vector3(0.3f, axle, 0), X, Y, -Z, 0.024f);
            RealPlumbing.Pump(k, pump, -Z);
            // Torneira de purga por baixo do cotovelo, por cima do tabuleiro.
            k.On(Metal, new Vector3(0.02f, axle - 0.02f, 0), X, Z, -Y).Turn(20, (0, 0.012f), (0.026f, 0.012f), (0.028f, 0.016f), (0.044f, 0.016f), (0.047f, 0.009f), (0.056f, 0.006f), (0.056f, 0));
            RealPlumbing.Tray(k, new Vector3(0, 0.191f, 0), 0.8f, 0.58f, 0.05f);
            k.On(Dark, new Vector3(0.64f, 0.19f, 0), X, Z, Y).Plate(Mold.Rect(0.25f, 0.6f, 0.008f), 0, 0.006f, 0.0015f, 1);
            RealPlumbing.Drips(k, "RealInkOrange", new Vector3(0.02f, 0.196f, 0), 0.3f, 0.36f, 26, 12);
            RealPlumbing.Drips(k, "RealInkOrange", new Vector3(0, 0.196f, 0), 0.68f, 0.4f, 22, 13);
        }

        /// <summary>Estrutura de tubo quadrado, com pés reguláveis e os esquadros amarelos que agarram o depósito.</summary>
        static void Frame(Link k)
        {
            const float z = 0.28f, rail = 0.165f, w = 0.05f;
            var tube = Mold.Rect(w, w, 0.006f);
            void Beam(Vector3 a, Vector3 b, Vector3 up) => RealControl.Bar(k, Dark, a, b, up, tube, Vector2.one * w, false);
            foreach (int e in Sides)
            {
                Beam(new Vector3(-0.975f, rail, e * z), new Vector3(0.775f, rail, e * z), Y);
                foreach (int s in Sides)
                {
                    Beam(new Vector3(s * 0.5f, rail + w / 2, e * z), new Vector3(s * 0.5f, 1.24f, e * z), Z);
                    k.On(Rubber, new Vector3(s * 0.5f, 1.24f, e * z), X, Z, Y).Plate(tube, -0.001f, 0.004f, 0.002f);
                    foreach (float y in new[] { 1.1f, 0.71f })
                    {
                        // Esquadro amarelo entre o pilar e o depósito.
                        Vector3 c = new Vector3(s * 0.5f, y, e * (z + w / 2));
                        k.On(Yellow, c, X * -s, Y, Z * e).Plate(Mold.Round(3, (-0.024f, -0.07f, 0.006f), (0.19f, -0.07f, 0.006f), (0.19f, -0.02f, 0.006f), (0.075f, 0.07f, 0.01f), (-0.024f, 0.07f, 0.006f)), 0, 0.01f, 0.002f, 1);
                        foreach (int b in Sides) k.On(Bolt, c + new Vector3(0, b * 0.045f, e * 0.01f), X, Y, Z * e).Bolt(0.016f, b);
                        k.On(Bolt, c + new Vector3(-s * 0.15f, -0.045f, e * 0.01f), X, Y, Z * e).Bolt(0.016f, y);
                    }
                }
                foreach (float x in new[] { -0.95f, -0.5f, 0.5f, 0.75f }) RealControl.Foot(k, new Vector3(x, 0, e * z), rail - w / 2);
                foreach (float x in new[] { -0.62f, 0.4f })
                    k.On(Yellow, new Vector3(x < 0 ? -0.5f : 0.5f, rail, e * (z + w / 2)), X, Y, Z * e).Plate(Mold.Rect(0.09f, 0.046f, 0.006f), 0, 0.006f, 0.0015f, 1);
            }
            foreach (float x in new[] { -0.95f, -0.5f, 0.5f, 0.75f }) Beam(new Vector3(x, rail, -z + w / 2), new Vector3(x, rail, z - w / 2), Y);
            Beam(new Vector3(-0.475f, 1.18f, z), new Vector3(0.475f, 1.18f, z), Y);
            // Pilares do quadro elétrico, com uma travessa.
            foreach (float x in new[] { -0.95f, -0.64f }) Beam(new Vector3(x, rail + w / 2, -z + 0.055f), new Vector3(x, 0.735f, -z + 0.055f), Z);
            Beam(new Vector3(-0.925f, 0.42f, -z + 0.055f), new Vector3(-0.665f, 0.42f, -z + 0.055f), Y);
        }

        static readonly Vector3 Box = new Vector3(-0.795f, 1.035f, -0.1f), ScreenAt = new Vector3(-0.795f, 1.2f, -0.3225f), Tower = new Vector3(-0.72f, 1.333f, -0.2f);

        /// <summary>Quadro elétrico com ecrã, emergência e coluna de luzes. A porta abre para a frente.</summary>
        static void Cabinet(Link k)
        {
            const float w = 0.4f, h = 0.6f, deep = 0.19f;
            k.On(Grey, Box, X, Y, -Z).Plate(Mold.Rect(w, h, 0.008f), 0, deep, 0.0015f, 0.4f).Plate(Mold.Rect(w - 0.008f, h - 0.008f, 0.01f), deep + 0.003f, deep + 0.02f, 0.003f, 0.6f);
            k.On(Rubber, Box, X, Y, -Z).Plate(Mold.Rect(w - 0.016f, h - 0.016f, 0.006f), deep - 0.005f, deep + 0.005f);
            Vector3 face = Box - Z * (deep + 0.02f);
            foreach (int s in Sides)
                k.On(Metal, face + new Vector3(-w / 2 - 0.003f, s * 0.21f - 0.025f, 0.012f), X, Z, Y).Turn(14, (0, 0), (0, 0.0065f), (0.05f, 0.0065f), (0.05f, 0));
            // Fecho, do lado de dentro.
            Vector3 latch = face + new Vector3(0.155f, -0.07f, 0);
            k.On(Dark, latch, X, Y, -Z).Plate(Mold.Rect(0.024f, 0.076f, 0.005f), 0, 0.008f, 0.002f, 1).Plate(Mold.Rect(0.012f, 0.042f, 0.004f), 0.008f, 0.016f, 0.002f, 1);
            k.On(Bolt, latch + new Vector3(0, -0.028f, -0.008f), X, Y, -Z).Turn(14, (0, 0.006f), (0.002f, 0.005f), (0.002f, 0));
            // Moldura do ecrã.
            k.On("RealBlack", new Vector3(ScreenAt.x, ScreenAt.y, face.z), X, Y, -Z).Plate(Mold.Rect(0.228f, 0.153f, 0.008f), 0, 0.011f, 0.002f);
            Vector3 stop = face + new Vector3(0, -0.005f, 0);
            k.On(Yellow, stop, X, Y, -Z).Turn(36, (0, 0.036f), (0.008f, 0.036f), (0.01f, 0.034f), (0.01f, 0));
            k.On(Dark, stop, X, Y, -Z).Turn(24, (0.01f, 0.0195f), (0.015f, 0.0185f), (0.015f, 0));
            k.On(Red, stop, X, Y, -Z).Turn(32, (0.012f, 0.0125f), (0.024f, 0.0125f), (0.025f, 0.024f), (0.028f, 0.0262f), (0.034f, 0.0262f), (0.039f, 0.0225f), (0.0415f, 0.015f), (0.0425f, 0));
            k.On(RealPlumbing.Sign, face - Z * 0.0005f, X, Y, -Z).Label(new Vector2(-0.12f, -0.22f), 0.07f, 0.07f, 0, new Rect(0, 0, 0.5f, 1)).Label(new Vector2(0.05f, -0.225f), 0.13f, 0.065f, 0, new Rect(0.5f, 0, 0.5f, 0.5f));
            // Cabos por baixo, até à estrutura.
            for (int i = 0; i < 3; i++)
            {
                float x = Box.x + 0.05f + i * 0.035f, low = Box.y - h / 2;
                k.On(Dark, new Vector3(x, low, -0.17f), X, Z, -Y).Plate(Mold.Hex(0.024f, 0), 0, 0.009f, 0.001f, 1).Turn(16, (0.009f, 0.0115f), (0.02f, 0.0095f), (0.02f, 0));
                k.On("RealHose", default, X, Y, Z).Pipe(0.0075f, 0.04f, new Vector3(x, low, -0.17f), new Vector3(x, low - 0.1f - i * 0.022f, -0.17f), new Vector3(-0.5f, low - 0.1f - i * 0.022f, -0.17f), new Vector3(-0.5f, low - 0.1f - i * 0.022f, -0.262f));
            }
            // Coluna de luzes.
            k.On(Dark, new Vector3(Tower.x, 0, Tower.z), X, Z, Y).Turn(24, (1.333f, 0.03f), (1.34f, 0.03f), (1.345f, 0.0245f), (1.387f, 0.0245f), (1.387f, 0)).Turn(24, (1.423f, 0), (1.423f, 0.0245f), (1.427f, 0.0245f), (1.427f, 0)).Turn(24, (1.463f, 0), (1.463f, 0.0245f), (1.467f, 0.0245f), (1.467f, 0)).Turn(24, (1.503f, 0.0245f), (1.51f, 0.021f), (1.513f, 0));
            k.On("RealLens", Tower, X, Z, Y).Turn(24, (0.053f, 0.0222f), (0.091f, 0.0222f));
            k.On(Red, Tower, X, Z, Y).Turn(24, (0.133f, 0.0225f), (0.171f, 0.0225f));
        }

        // ---------- Tinta e pás ----------

        static void Paint(Link k)
        {
            const float r1 = Rad - 0.013f, twist = 1.7f, wide = 1.6f;
            var rows = new List<Vector3[]>();
            var at = new List<float>();
            for (int i = 0; i <= 26; i++)
            {
                float r = Mathf.Lerp(0.014f, r1, Mathf.Pow(i / 26f, 0.85f)), y = Level + 0.012f * r * r / (r1 * r1) - 0.085f * Mathf.Exp(-r * r / 0.011f);
                var row = new Vector3[73];
                for (int j = 0; j <= 72; j++)
                {
                    // Ondinhas em espiral, que rodam com a tinta.
                    float a = j * Mathf.PI / 36;
                    row[j] = Round(a, y + 0.0035f * Mathf.Sin(a * 3 + r * 34) * Mathf.Clamp01(r * 9), r);
                }
                rows.Add(row);
                at.Add(r);
            }
            k.On("RealSwirl", default, X, Y, Z).Loft(rows.ToArray(), _ => Y, false, (i, j) => new Vector2(j / 72f + at[i] * twist, at[i] * wide));
            rows.Clear();
            for (int i = 0; i <= 5; i++)
            {
                var row = new Vector3[73];
                for (int j = 0; j <= 72; j++) row[j] = i == 0 ? Round(j * Mathf.PI / 36, Level + 0.012f + 0.0035f * Mathf.Sin(j * Mathf.PI / 12 + r1 * 34), r1) : Round(j * Mathf.PI / 36, Level - i * 0.09f, r1);
                rows.Add(row);
            }
            k.On("RealSwirl", default, X, Y, Z).Loft(rows.ToArray(), Away, true, (i, j) => new Vector2(j / 72f + r1 * twist + i * 0.06f, r1 * wide + i * 0.09f * wide));
        }

        static void Paddles(Link k)
        {
            k.On(Steel, default, X, Z, Y).Turn(24, (0.62f, 0), (0.62f, 0.017f), (1.6f, 0.017f))
                .Turn(28, (Level - 0.07f, 0.017f), (Level - 0.066f, 0.032f), (Level - 0.01f, 0.032f), (Level - 0.006f, 0.017f));
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2;
                Vector3 w = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), s = Vector3.Cross(Y, w), tilt = (Y * 0.8f + s * 0.6f).normalized;
                // As pás andam sempre molhadas de tinta.
                k.On("RealInkOrange", w * 0.1f + Y * (Level - 0.028f), w, tilt, Vector3.Cross(w, tilt)).Plate(Mold.Round(4, (-0.08f, -0.026f, 0.004f), (0.085f, -0.036f, 0.016f), (0.085f, 0.036f, 0.016f), (-0.08f, 0.026f, 0.004f)), -0.003f, 0.003f, 0.001f, 1);
                k.On(Bolt, w * 0.031f + Y * (Level - 0.02f), s, Y, w).Bolt(0.012f, i);
            }
        }

        /// <summary>O que está lá dentro: partes de cada cor base, pela ordem de Paints.</summary>
        public void Fill(int[] parts)
        {
            swirl.SetTexture("_BaseMap", turning = Stir(turning, parts));
            Picture(screen, parts, true);
        }

        static List<int> Used(int[] parts)
        {
            var used = new List<int>();
            for (int i = 0; i < parts.Length; i++) if (parts[i] > 0) used.Add(i);
            return used;
        }

        /// <summary>A tinta a rodar com estas partes, para pôr no material.</summary>
        internal static Texture2D Stir(Texture2D into, int[] parts)
        {
            var used = Used(parts);
            int id = Paints.Id(parts);
            Color made = Paints.Of(id);
            Color C(int i) => Paints.Of(Paints.BaseId(used[Mathf.Min(i, used.Count - 1)]));
            // Os fios são das cores que entraram, já meio desfeitos na mistura.
            Color a = Color.Lerp(made, C(0), 0.8f), b = Color.Lerp(made, C(1), 0.8f), c = Color.Lerp(made, C(2), 0.7f), light = Color.Lerp(made, Color.white, 0.12f);
            return RealInk.Compose(into, "RealSwirl", m =>
            {
                var o = Color.Lerp(Color.Lerp(Color.Lerp(made, light, m.r), a, m.g), b, m.b);
                if (used.Count > 2) o = Color.Lerp(o, c, Mathf.Clamp01((m.r - 0.6f) * 9) * (1 - m.g) * (1 - m.b));
                o.a = 1;
                return o;
            });
        }

        /// <summary>Altura da tinta, de 0 (vazia) a 1.</summary>
        public float Full
        {
            set
            {
                float s = Mathf.Lerp(0.06f, 1, value);
                paint.localScale = new Vector3(1, s, 1);
                paint.localPosition = Y * (0.61f * (1 - s));
            }
        }

        /// <summary>O que o ecrã mostra: as partes de cada cor e a cor que sai.</summary>
        /// <param name="going">Falso enquanto lhe faltam cores: a cor que sai fica apagada.</param>
        internal static void Picture(Texture2D screen, int[] parts, bool going)
        {
            var used = Used(parts);
            Color made = used.Count > 0 ? Paints.Of(Paints.Id(parts)) : new Color(0.1f, 0.12f, 0.15f);
            if (!going) made = Color.Lerp(made, new Color(0.05f, 0.06f, 0.08f), 0.75f);
            const int w = 320, h = 200;
            var c = new Color[w * h];
            for (int i = 0; i < c.Length; i++) c[i] = new Color(0.035f, 0.045f, 0.06f);
            void Box(int x0, int y0, int x1, int y1, Color f) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) c[y * w + x] = f; }
            var line = new Color(0.4f, 0.45f, 0.5f);
            Box(0, h - 22, w, h, new Color(0.08f, 0.1f, 0.13f));
            Box(12, h - 14, 84, h - 9, line);
            Box(w - 30, h - 14, w - 12, h - 9, going ? new Color(0.15f, 0.75f, 0.3f) : new Color(0.85f, 0.45f, 0.1f));
            for (int i = 0; i < used.Count; i++)
            {
                int x = 34 + i * 48;
                Box(x - 2, 26, x + 28, 162, line);
                Box(x, 28, x + 26, 160, new Color(0.02f, 0.025f, 0.035f));
                Box(x, 28, x + 26, 28 + 132 * parts[used[i]] / Paints.MaxParts, Paints.Of(Paints.BaseId(used[i])));
                for (int y = 28; y < 160; y += 33) Box(x + 18, y, x + 26, y + 2, line);
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = new Vector2(x - 246, y - 94).magnitude;
                    if (r < 40) c[y * w + x] = r > 36 ? Color.Lerp(made, line, Mathf.Clamp01(r - 35)) : made;
                }
            Box(214, 28, 278, 34, line);
            screen.SetPixels(c);
            screen.Apply(true);
        }

        public void Tick(float dt)
        {
            // A tinta vai atrás das pás, mais devagar.
            shaft.localRotation *= Quaternion.Euler(0, -150 * dt, 0);
            paint.localRotation *= Quaternion.Euler(0, -38 * dt, 0);
        }
    }
}
