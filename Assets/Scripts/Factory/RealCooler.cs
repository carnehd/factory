using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;

namespace Factory
{
    /// <summary>
    /// Túnel de arrefecer vidro (ver Conceitos/vidro-arrefecer.png). O vidro entra em brasa pela boca aberta, anda devagar numa
    /// malha de aço por cinco zonas, de 540 a 120 graus, e sai transparente do outro lado.
    /// Ocupa 2 × 1 células: x de -1 a 1, ao comprido da linha, e z de -0,5 a 0,5. Entra em x = -1 e sai em x = 1, à altura Top.
    /// A frente, com a janela, é -Z.
    /// </summary>
    public static class RealCooler
    {
        /// <summary>Cima da malha, largura dela, raio e sítio dos rolos das pontas.</summary>
        public const float Top = 0.45f, Belt = 0.64f, Roll = 0.034f, RollX = 0.945f;
        /// <summary>Passagem livre de uma ponta à outra: meia largura, entre as guias, e altura a contar da malha.</summary>
        public const float HalfOpen = 0.332f, Clear = 0.67f;
        /// <summary>
        /// A cortina de borracha da saída, onde o vidro já vai frio: sítio, comprimento e número de tiras. Só tapa a parte de cima:
        /// assim, mesmo deitadas sobre uma peça alta, as tiras não saem das duas células.
        /// </summary>
        public const float ExitX = 0.6f, StripLong = 0.38f;
        public const int Strips = 12;

        const float In = -0.5f, Out = 0.62f, Front = -0.4f, Back = 0.4f, Low = 0.35f, Eave = 1.2f;
        const float WinA = -0.41f, WinB = 0.53f, WinLow = 0.462f, WinTop = 1.1f;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static readonly Vector3 Case = V(0.82f, 0, 0.432f);
        const float CaseW = 0.31f, CaseH = 1.1f, CaseD = 0.12f, Eyes = 0.88f;
        /// <summary>Para CoolerPanel: os cinco mostradores, o ecrã do armário e a luz de baixo do sinal.</summary>
        public const float DisplayWide = 0.077f;
        public static Vector3 Display(int i) => V(-0.375f + i * 0.21f, Eave + 0.208f, 0.02f - 0.0134f);
        public static Vector3 Desk => DeskAt(Case, CaseW, CaseD, Eyes).at;
        public static float DeskWide => DeskAt(Case, CaseW, CaseD, Eyes).wide;
        public static Vector3 Lamp => LampAt(Case, CaseW, CaseH);

        /// <summary>Tudo o que está parado.</summary>
        public static void Body(On k)
        {
            Frame(k);
            Conveyor(k);
            Mouth(k);
            Shell(k);
            Window(k);
            Inside(k);
            Roof(k);
            Machines(k);
            Cabinet(k, Case, CaseW, CaseH, CaseD, Eyes, Curve, false, Dim);
            // Tubo dos cabos, do armário à caixa de cima.
            Wire(k, 0.011f, 0.03f, V(0.74f, 1.1f, 0.44f), V(0.74f, 1.42f, 0.44f), V(0.64f, 1.42f, 0.44f), V(0.64f, 1.42f, 0.36f), V(0.585f, 1.42f, 0.36f));
        }

        // ---------- Base ----------

        static void Frame(On k)
        {
            const float w = 0.045f, high = Low - w / 2, low = 0.13f, z0 = 0.365f, thin = 0.313f, foot = 0.058f;
            float[] legs = { In + 0.02f, 0.06f, Out - 0.022f };
            foreach (int s in Sides)
            {
                Bar(k, Yellow, V(In, high, s * z0), V(Out, high, s * z0), w, w);
                Bar(k, Yellow, V(legs[0], low, s * z0), V(legs[2], low, s * z0), w * 0.9f, w * 0.9f);
                foreach (float x in legs)
                {
                    Bar(k, Yellow, V(x, foot, s * z0), V(x, high, s * z0), w, w);
                    Foot(k, x, s * z0, foot);
                    Bolts(k, V(x, high, s * (z0 + w / 2)), default, 1, Z * s, 0.013f);
                }
                // Pés mais finos debaixo dos dois tapetes de fora.
                foreach (float x in new[] { -0.91f, 0.91f })
                {
                    Bar(k, Yellow, V(x, foot, s * thin), V(x, 0.385f, s * thin), 0.036f, 0.036f);
                    Foot(k, x, s * thin, foot, 0.027f);
                    Bar(k, Yellow, V(x, low, s * thin), V(x < 0 ? legs[0] : legs[2], low, s * thin), 0.03f, 0.03f);
                }
            }
            foreach (float x in legs)
            {
                Bar(k, Yellow, V(x, high, -z0), V(x, high, z0), w, w);
                Bar(k, Yellow, V(x, low, -z0), V(x, low, z0), w * 0.9f, w * 0.9f);
            }
            foreach (float x in new[] { -0.91f, 0.91f }) Bar(k, Yellow, V(x, low, -thin), V(x, low, thin), 0.03f, 0.03f);
        }

        // ---------- Tapete ----------

        static void Conveyor(On k)
        {
            foreach (int e in Sides)
            {
                float a = e < 0 ? -1 : Out, b = e < 0 ? -0.72f : 1, mid = (a + b) / 2, len = b - a;
                foreach (int s in Sides)
                {
                    // Calha de inox com a aba dobrada para fora e parafusos.
                    float z = s * (Belt / 2 + 0.018f);
                    Box(k, Inox, V(mid, Top - 0.022f, z), len - 0.004f, 0.105f, 0.006f, 0.0015f);
                    Box(k, Inox, V(mid, Top + 0.0285f, z + s * 0.009f), len - 0.004f, 0.005f, 0.024f, 0.0015f);
                    Bolts(k, V(a + 0.05f, Top - 0.03f, z + s * 0.003f), V(b - 0.05f, Top - 0.03f, z + s * 0.003f), 3, Z * s, 0.013f);
                    // Chumaceira do rolo.
                    float r = e * RollX;
                    Box(k, Inox, V(r, Top - 0.036f, z + s * 0.006f), 0.075f, 0.066f, 0.006f, 0.0015f);
                    At(k, Steel, V(r, Top - Roll - 0.003f, z + s * 0.009f), Z * s).Turn(20, (0, 0.017f), (0.005f, 0.016f), (0.005f, 0.009f), (0.008f, 0.008f), (0.008f, 0));
                    foreach (int c in Sides) At(k, Bolt, V(r + c * 0.028f, Top - 0.052f, z + s * 0.009f), Z * s).Bolt(0.01f, c);
                    // Onde a malha desliza.
                    Box(k, Steel, V(mid, Top - 0.012f, s * 0.2f), len - 0.09f, 0.008f, 0.02f, 0.001f);
                }
                Box(k, Steel, V(mid, Top - 0.012f, 0), len - 0.09f, 0.008f, 0.02f, 0.001f);
                Box(k, Dark, V(mid, Top - 0.083f, 0), len - 0.02f, 0.012f, Belt + 0.03f, 0.002f);
                Rod(k, Steel, V(e * RollX, Top - Roll - 0.004f, -Belt / 2), V(e * RollX, Top - Roll - 0.004f, Belt / 2), Roll - 0.002f, 24);
            }
            // Motor que puxa a malha, por baixo da saída, com o redutor.
            Motor(k, "RealMotorGrey", "RealGrilleGrey", V(0.77f, 0.285f, -0.1f), -Z, 0.05f, 0.17f, 0);
            Box(k, "RealMotorGrey", V(0.77f, 0.285f, 0.03f), 0.09f, 0.1f, 0.075f, 0.008f);
            Rod(k, Steel, V(0.77f, 0.285f, 0.06f), V(0.77f, 0.285f, 0.24f), 0.01f);
            Box(k, Dark, V(0.86f, 0.345f, 0.235f), 0.24f, 0.03f, 0.03f, 0.004f);
        }

        /// <summary>A malha, à volta dos dois rolos: a textura corre em V para ela andar. Tiles repetições em toda a volta.</summary>
        public const int Tiles = 7;
        public static readonly float Loop = 4 * RollX + 2 * Mathf.PI * Roll;
        public static void Mesh(On k)
        {
            int bend = Mold.Rough ? 4 : 12;
            var rows = new System.Collections.Generic.List<Vector3[]>();
            var far = new System.Collections.Generic.List<float>();
            float cy = Top - 0.0035f - Roll, half = Mathf.PI * Roll;
            void Row(float x, float y, float s) { rows.Add(new[] { V(x, y, -Belt / 2), V(x, y, Belt / 2) }); far.Add(s); }
            Row(-RollX, cy + Roll, 0);
            for (int i = 0; i <= bend; i++) { float a = i * Mathf.PI / bend; Row(RollX + Mathf.Sin(a) * Roll, cy + Mathf.Cos(a) * Roll, 2 * RollX + half * i / bend); }
            for (int i = 0; i <= bend; i++) { float a = i * Mathf.PI / bend; Row(-RollX - Mathf.Sin(a) * Roll, cy - Mathf.Cos(a) * Roll, 4 * RollX + half + half * i / bend); }
            k("BeltMesh", default, X, Y, Z).Loft(rows.ToArray(), p => V(Mathf.Abs(p.x) > RollX ? p.x - Mathf.Sign(p.x) * RollX : 0, p.y - cy, 0), true, (i, j) => new Vector2(j, -far[i] / Loop * Tiles));
        }

        /// <summary>Distância entre varões: um em cada linha da textura.</summary>
        public static readonly float Pitch = Loop / (Tiles * 16);
        /// <summary>Varões da malha e elos das bordas, só na parte de cima. Andam Pitch e voltam ao princípio, sem se notar.</summary>
        public static void Rods(On k)
        {
            if (Mold.Rough) return;
            int n = Mathf.FloorToInt((2 * RollX - 0.01f) / Pitch);
            for (int i = 0; i < n; i++)
            {
                float x = -RollX + i * Pitch;
                k(Steel, V(x, Top - 0.0034f, -Belt / 2 - 0.004f), X, Y, Z).Turn(6, (0, 0), (0, 0.0034f), (Belt + 0.008f, 0.0034f), (Belt + 0.008f, 0));
                foreach (int s in Sides) k(Steel, V(x + Pitch / 2, Top - 0.004f, s * (Belt / 2 - 0.004f)), X, Y, Z).Plate(Oblong(Pitch * 0.92f, 0.008f, 0.0038f, 2), -0.003f, 0.003f);
            }
        }

        // ---------- Entrada ----------

        static void Mouth(On k)
        {
            const float a = -0.72f, b = In, mid = (a + b) / 2, len = b - a, top = Eave + 0.035f, side = 0.377f, lintel = Top + Clear;
            foreach (int s in Sides)
            {
                Box(k, Inox, V(mid, (Low + top) / 2, s * (side + 0.34f) / 2), len, top - Low, side - 0.34f, 0.003f);
                Bolts(k, V(a + 0.022f, Low + 0.05f, s * side), V(a + 0.022f, top - 0.03f, s * side), 6, Z * s, 0.011f);
                Bolts(k, V(b - 0.022f, Low + 0.05f, s * side), V(b - 0.022f, top - 0.03f, s * side), 6, Z * s, 0.011f);
                // Aba à volta da boca.
                Box(k, Inox, V(a - 0.002f, (Low + top) / 2, s * 0.362f), 0.006f, top - Low + 0.012f, 0.046f, 0.0015f);
            }
            Box(k, Inox, V(mid, (lintel + top) / 2, 0), len, top - lintel, 0.69f, 0.002f);
            Box(k, Inox, V(mid, top + 0.003f, 0), len + 0.016f, 0.006f, 0.77f, 0.0015f);
            Box(k, Inox, V(a - 0.002f, (lintel + top) / 2, 0), 0.006f, top - lintel + 0.01f, 0.68f, 0.0015f);
            Bolts(k, V(a - 0.005f, top - 0.022f, -0.355f), V(a - 0.005f, top - 0.022f, 0.355f), 6, -X, 0.011f);
            // Por dentro vê-se o calor.
            Glow(k, V(a + 0.05f, lintel - 0.0005f, 0.34f), V(b, lintel - 0.0005f, 0.34f), V(a + 0.05f, lintel - 0.0005f, -0.34f), -Y, 0, 0.06f);
            foreach (int s in Sides) Glow(k, V(a + 0.03f, Low + 0.02f, s * 0.3394f), V(b, Low + 0.02f, s * 0.3394f), V(a + 0.03f, lintel, s * 0.3394f), -Z * s, 0, 0.06f);
        }

        /// <summary>
        /// Uma tira da cortina da saída, a pender da origem: um pouco curva, de borracha escura. A entrada não tem cortina: com o
        /// vidro a 540 graus derretia.
        /// </summary>
        public static void Strip(On k)
        {
            const float w = 0.066f;
            int across = Mold.Rough ? 2 : 6, down = Mold.Rough ? 1 : 5;
            var rows = new Vector3[down + 1][];
            for (int i = 0; i <= down; i++)
            {
                rows[i] = new Vector3[across + 1];
                for (int j = 0; j <= across; j++)
                {
                    float u = j / (float)across - 0.5f, v = i / (float)down;
                    rows[i][j] = V(-0.02f * (0.25f - u * u) * (0.6f + v) - 0.004f * Mathf.Sin(v * 5), -v * StripLong, u * w);
                }
            }
            foreach (int s in Sides) k(Rubber, default, X, Y, Z).Loft(rows, _ => X * s);
        }

        // ---------- Corpo ----------

        static void Shell(On k)
        {
            const float t = 0.014f, mid = (In + Out) / 2, len = Out - In;
            float z = Front + t / 2, h = Eave - Low;
            // Frente com o buraco da janela.
            Box(k, Dark, V(mid, (WinTop + Eave) / 2, z), len, Eave - WinTop, t, 0);
            Box(k, Dark, V(mid, (Low + WinLow) / 2, z), len, WinLow - Low, t, 0);
            // Cantoneiras a fechar os cantos, com a tinta gasta na aresta.
            foreach (float x in new[] { In, Out }) Box(k, Dark, V(x, (Low + Eave) / 2, Front + 0.004f), 0.012f, h, 0.012f, 0.002f, 1);
            Box(k, Dark, V((In + WinA) / 2, (WinLow + WinTop) / 2, z), WinA - In, WinTop - WinLow, t, 0);
            Box(k, Dark, V((WinB + Out) / 2, (WinLow + WinTop) / 2, z), Out - WinB, WinTop - WinLow, t, 0);
            foreach (float y in new[] { Low + 0.022f, Eave - 0.022f }) Bolts(k, V(In + 0.022f, y, Front), V(Out - 0.022f, y, Front), 7, -Z, 0.011f);
            foreach (float x in new[] { In + 0.022f, Out - 0.022f }) Bolts(k, V(x, Low + 0.23f, Front), V(x, Eave - 0.23f, Front), 3, -Z, 0.011f);
            // Trás, com duas portas de visita, e o fundo.
            Box(k, Dark, V(mid, (Low + Eave) / 2, Back - t / 2), len, h, t, 0.002f);
            foreach (int s in Sides)
            {
                Box(k, Dark, V(mid + s * 0.27f, 0.79f, Back + 0.003f), 0.46f, 0.74f, 0.006f, 0.002f);
                Handle(k, Black, V(mid + s * 0.27f + 0.17f, 0.79f, Back + 0.006f), Y, Z, 0.09f, 0.028f);
                foreach (int e in Sides) Bolts(k, V(mid + s * 0.27f + e * 0.21f, 0.45f, Back + 0.006f), V(mid + s * 0.27f + e * 0.21f, 1.13f, Back + 0.006f), 5, Z, 0.01f);
            }
            Box(k, Dark, V(mid, Low + 0.006f, 0), len - 0.004f, 0.012f, Back - Front - 0.02f, 0.002f);
            // Ponta da saída: a abertura com aro de inox.
            const float open = Top + Clear;
            foreach (int s in Sides)
            {
                Box(k, Dark, V(Out - t / 2, (Low + Eave) / 2, s * 0.37f), t, h, 0.06f, 0.002f);
                Box(k, Inox, V(Out + 0.022f, (Low + open) / 2 + 0.02f, s * 0.3455f), 0.044f, open - Low - 0.02f, 0.013f, 0.0015f);
                Bolts(k, V(Out, Low + 0.05f, s * 0.38f), V(Out, Eave - 0.03f, s * 0.38f), 6, X, 0.011f);
            }
            Box(k, Dark, V(Out - t / 2, (open + Eave) / 2, 0), t, Eave - open, 0.69f, 0.002f);
            Box(k, Inox, V(Out + 0.024f, open + 0.013f, 0), 0.044f, 0.007f, 0.704f, 0.0015f);
            Bolts(k, V(Out + 0.024f, open + 0.0165f, -0.32f), V(Out + 0.024f, open + 0.0165f, 0.32f), 4, Y, 0.01f);
            // Pontas do lado da entrada, por fora da boca.
            foreach (int s in Sides) Box(k, Dark, V(In + t / 2, (Low + Eave) / 2, s * 0.375f), t, h, 0.05f, 0.002f);
            Label(k, Sign, V(Out + 0.0005f, 1.165f, -0.2f), X, 0.045f, 0.045f, Danger);
            Label(k, Sign, V(0.56f, 0.4f, Front - 0.0005f), -Z, 0.07f, 0.035f, Plaque);
        }

        static void Window(On k)
        {
            const float w = 0.03f, mid = (WinA + WinB) / 2, y = (WinLow + WinTop) / 2;
            float z = Front - 0.0035f;
            foreach (int s in Sides)
            {
                Box(k, Inox, V(mid, y + s * ((WinTop - WinLow) / 2 + w / 2 - 0.006f), z), WinB - WinA + 2 * w - 0.012f, w, 0.007f, 0.0015f);
                Box(k, Inox, V(mid + s * ((WinB - WinA) / 2 + w / 2 - 0.006f), y, z), w, WinTop - WinLow - 0.012f, 0.007f, 0.0015f);
                Bolts(k, V(WinA - 0.009f, y + s * ((WinTop - WinLow) / 2 + 0.009f), z - 0.0035f), V(WinB + 0.009f, y + s * ((WinTop - WinLow) / 2 + 0.009f), z - 0.0035f), 6, -Z, 0.0095f);
                Bolts(k, V(mid + s * ((WinB - WinA) / 2 + 0.009f), y - 0.16f, z - 0.0035f), V(mid + s * ((WinB - WinA) / 2 + 0.009f), y + 0.16f, z - 0.0035f), 3, -Z, 0.0095f);
            }
            k("RealWindow", V(mid, y, Front + 0.004f), X, Y, -Z).Plate(Oblong(WinB - WinA, WinTop - WinLow, 0), 0, 0.005f);
        }

        /// <summary>
        /// Chapa de dentro, com o brilho do calor: u anda de 0 (entrada, 540 graus) a 1 (saída) e v de baixo para cima.
        /// a é um canto, b o fim ao comprido e c o fim do outro lado.
        /// </summary>
        static void Glow(On k, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, float u0, float u1)
        {
            k("RealHeat", default, X, Y, Z).Loft(new[] { new[] { a, b }, new[] { c, c + b - a } }, _ => outward, true, (i, j) => new Vector2(j == 0 ? u0 : u1, i));
        }

        static void Inside(On k)
        {
            const float ceil = 1.152f, floor = Top - 0.06f, back = 0.343f;
            Glow(k, V(In, floor, back), V(Out - 0.015f, floor, back), V(In, ceil, back), -Z, 0.06f, 1);
            Glow(k, V(In, ceil, back), V(Out - 0.015f, ceil, back), V(In, ceil, Front + 0.016f), -Y, 0.06f, 1);
            Glow(k, V(In, floor, Front + 0.016f), V(Out - 0.015f, floor, Front + 0.016f), V(In, floor, back), Y, 0.06f, 1);
            // Guias da malha e, por cima, as resistências das zonas quentes.
            foreach (int s in Sides) Box(k, Steel, V((In + Out) / 2 - 0.05f, Top + 0.004f, s * (HalfOpen + 0.003f)), Out - In + 0.3f, 0.03f, 0.006f, 0.0015f);
            if (Mold.Rough) return;
            foreach (float z in new[] { -0.2f, 0, 0.2f }) Box(k, Steel, V((In + Out) / 2 - 0.1f, Top - 0.013f, z), Out - In + 0.2f, 0.008f, 0.016f, 0.001f);
            for (int i = 0; i < 6; i++) Rod(k, "RealHeater", V(-0.42f + i * 0.085f, ceil - 0.018f, -0.33f), V(-0.42f + i * 0.085f, ceil - 0.018f, 0.33f), 0.006f, 10);
        }

        // ---------- Tampas e caixa de cima ----------

        static void Roof(On k)
        {
            const float mid = (In + Out) / 2, len = Out - In, ridge = Eave + 0.105f, box = 0.02f;
            // Chapa inclinada: o corte em (z, y), levado ao comprido.
            k(Inox, V(mid, 0, 0), Z, Y, X).Plate(new[] { new Vector2(Front - 0.004f, Eave), new Vector2(Back, Eave), new Vector2(Back, ridge), new Vector2(box, ridge), new Vector2(Front - 0.004f, Eave + 0.012f) }, -len / 2 - 0.004f, len / 2 + 0.004f, 0.002f, 0.6f);
            float run = box - Front, rise = ridge - Eave - 0.012f;
            Vector3 up = V(0, rise, run).normalized, outward = V(0, run, -rise).normalized;
            Vector3 On0(float x, float s) => V(x, Eave + 0.012f, Front - 0.004f) + up * s;
            float deep = new Vector2(run, rise).magnitude;
            const float w = 0.258f, gap = 0.274f;
            for (int i = 0; i < 4; i++)
            {
                float x = mid + (i - 1.5f) * gap;
                Vector3 c = On0(x, deep * 0.51f);
                k(Black, c, X, up, outward).Plate(Oblong(w - 0.012f, deep * 0.8f - 0.012f, 0.004f, 1), 0, 0.004f);
                k(Inox, c, X, up, outward).Plate(Oblong(w, deep * 0.8f, 0.006f, 2), 0.004f, 0.017f, 0.002f, 0.7f);
                Handle(k, Black, c + outward * 0.017f - up * 0.02f, X, outward, 0.092f, 0.032f, 0.0075f);
                foreach (int s in Sides)
                {
                    if (Mold.Rough) break;
                    // Fechos em baixo e dobradiças em cima.
                    Vector3 l = On0(x + s * 0.085f, deep * 0.1f);
                    k(Steel, l, X, up, outward).Plate(Oblong(0.018f, 0.03f, 0.003f, 1), 0, 0.012f, 0.001f, 0.6f).Plate(Oblong(0.01f, 0.04f, 0.003f, 1), 0.012f, 0.0165f, 0.001f, 0.6f);
                    At(k, Steel, l + outward * 0.018f - X * 0.012f, X).Turn(10, (0, 0), (0, 0.0035f), (0.024f, 0.0035f), (0.024f, 0));
                    Vector3 h = On0(x + s * 0.085f, deep * 0.925f);
                    k(Steel, h, X, up, outward).Plate(Oblong(0.034f, 0.03f, 0.002f, 1), 0, 0.012f, 0.001f, 0.6f);
                    At(k, Steel, h + outward * 0.013f - X * 0.019f, X).Turn(12, (0, 0), (0, 0.0045f), (0.038f, 0.0045f), (0.038f, 0));
                    foreach (int e in Sides) k(Bolt, c + X * (s * (w / 2 - 0.012f)) + up * (e * (deep * 0.4f - 0.012f)) + outward * 0.017f, X, up, outward).Bolt(0.007f, s + e);
                }
            }
            // Caixa de cima, onde se juntam os cabos e o ar quente, com os cinco mostradores.
            const float a = In + 0.03f, b = Out - 0.03f, top = Eave + 0.3f;
            Box(k, Inox, V((a + b) / 2, (ridge + top) / 2, (box + Back) / 2), b - a, top - ridge, Back - box, 0.003f);
            Box(k, Inox, V((a + b) / 2, top + 0.003f, (box + Back) / 2), b - a + 0.014f, 0.007f, Back - box + 0.014f, 0.0015f);
            Box(k, Dark, V(b + 0.002f, (ridge + top) / 2, (box + Back) / 2), 0.004f, top - ridge - 0.03f, Back - box - 0.04f, 0.0015f);
            Bolts(k, V(a + 0.015f, top - 0.018f, box), V(b - 0.015f, top - 0.018f, box), 6, -Z, 0.009f);
            Bolts(k, V(a + 0.015f, ridge + 0.02f, box), V(b - 0.015f, ridge + 0.02f, box), 6, -Z, 0.009f);
            for (int i = 0; i < 5; i++)
            {
                var c = V(-0.375f + i * 0.21f, Eave + 0.208f, box);
                Box(k, Black, c - Z * 0.006f, 0.088f, 0.108f, 0.014f, 0.004f, 0.4f);
                Label(k, Panel, Display(i), -Z, DisplayWide, 0.0965f, Zone(i));
            }
        }

        // ---------- Ventiladores e chaminé ----------

        /// <summary>Ventilador de caracol, com o motor de um lado e a grelha do outro. c é o meio do eixo.</summary>
        static void Blower(On k, Vector3 c, float r, float floor)
        {
            const string paint = "RealMotorGrey", dots = "RealGrilleGrey";
            var o = new System.Collections.Generic.List<Vector2>();
            int n = Mold.Rough ? 12 : 36;
            // O caracol abre à medida que roda e acaba a direito, para baixo.
            for (int i = 0; i <= n; i++) { float t = i / (float)n, a = Mathf.PI * (1 + 1.5f * t); float q = r * Mathf.Lerp(1.22f, 0.9f, t); o.Add(new Vector2(-Mathf.Cos(a), -Mathf.Sin(a)) * q); }
            o.Add(new Vector2(r * 0.15f, -(c.y - floor)));
            o.Add(new Vector2(r * 1.22f, -(c.y - floor)));
            // Em (z, y): z cresce para trás.
            var outline = o.ToArray();
            k(paint, c, -Z, Y, X).Fan(outline, default, 0, r * 0.95f, 0.004f, 0.6f);
            k(paint, c, -Z, Y, X).Turn(36, (r * 0.95f, r * 0.86f), (r * 1.02f, r * 0.84f), (r * 1.06f, r * 0.76f), (r * 1.06f, 0));
            k(dots, c + X * (r * 1.06f + 0.0006f), -Z, Y, X).Plate(Disc(r * 0.72f), -0.0004f, 0);
            k(Bolt, c, -Z, Y, X).Bolts(8, r * 0.8f, r * 1.02f, r * 0.08f);
            foreach (float s in new[] { 0, r * 0.95f }) k(paint, c, -Z, Y, X).Turn(36, (s - 0.002f, r * 0.7f), (s - 0.002f, r * 0.93f), (s + 0.002f, r * 0.93f), (s + 0.002f, r * 0.7f));
            Motor(k, paint, dots, c - X * (r * 0.95f), -X, r * 0.66f, r * 1.75f, c.y - floor);
            Box(k, paint, V(c.x - r * 0.35f, floor + 0.005f, c.z), r * 3.2f, 0.01f, r * 2.3f, 0.002f);
            foreach (int a in Sides) foreach (int b in Sides) At(k, Bolt, V(c.x - r * 0.35f + a * r * 1.48f, floor + 0.01f, c.z + b * r * 1.02f), Y).Bolt(r * 0.13f, a + b);
        }

        static void Machines(On k)
        {
            const float roof = Eave + 0.307f;
            Blower(k, V(0.09f, roof + 0.092f, 0.2f), 0.075f, roof);
            Blower(k, V(0.3f, roof + 0.062f, 0.2f), 0.05f, roof);
            // Chaminé de inox, com as juntas e o chapéu.
            var o = V(0.47f, roof, 0.21f);
            const float r = 0.068f;
            At(k, Inox, o, Y).Turn(44, (0, r + 0.028f), (0.006f, r + 0.028f), (0.007f, r + 0.013f), (0.028f, r + 0.011f), (0.03f, r), (0.2f, r), (0.202f, r + 0.0045f), (0.214f, r + 0.0045f), (0.216f, r), (0.4f, r), (0.402f, r + 0.0045f), (0.414f, r + 0.0045f), (0.416f, r), (0.47f, r), (0.47f, r - 0.004f), (0.44f, r - 0.004f));
            k(Bolt, o, X, -Z, Y).Bolts(8, r + 0.02f, 0.006f, 0.009f);
            At(k, Dark, o + Y * 0.44f, Y).Turn(24, (0, r - 0.003f), (0, 0));
            for (int i = 0; i < 3; i++) { float a = i * Mathf.PI * 2 / 3 + 0.5f; Bar(k, Inox, o + V(Mathf.Cos(a) * r, 0.44f, Mathf.Sin(a) * r), o + V(Mathf.Cos(a) * r, 0.53f, Mathf.Sin(a) * r), 0.014f, 0.003f, 0.0005f); }
            At(k, Inox, o + Y * 0.518f, Y).Turn(40, (0, 0), (0, r * 1.45f), (0.004f, r * 1.45f), (0.05f, r * 0.12f), (0.052f, 0));
        }

        // ---------- Vidro ----------

        /// <summary>As duas peças altas dos pedidos do jogo, no tamanho que têm na fábrica: raio de baixo para cima, e altura.</summary>
        public static readonly float[] Jug = { 0.126f, 0.1785f, 0.21f, 0.1995f, 0.1575f, 0.105f, 0.084f, 0.0945f, 0.126f }, Cup = { 0.15f, 0.15f };
        public const float JugHigh = 0.6f, CupHigh = 0.42f;

        /// <summary>Raio de uma peça torneada a uma altura h, de 0 a 1, com a curva macia entre os pontos.</summary>
        public static float Radius(float[] r, float h)
        {
            float t = Mathf.Clamp01(h) * (r.Length - 1);
            int i = Mathf.Min((int)t, r.Length - 2);
            float a = r[Mathf.Max(0, i - 1)], b = r[i], c = r[i + 1], d = r[Mathf.Min(r.Length - 1, i + 2)], u = t - i;
            return 0.5f * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u * u * u);
        }

        /// <summary>Peça oca: por fora, por dentro e a grossura do bordo e do fundo, que se vê mais.</summary>
        static void Hollow(On k, float[] r, float high)
        {
            const float wall = 0.011f, low = 0.016f, lip = 0.004f;
            int n = r.Length > 2 ? 26 : 3;
            var p = new System.Collections.Generic.List<(float, float)>();
            for (int i = 0; i <= n; i++) p.Add((Mathf.Lerp(lip, high - lip, i / (float)n), Radius(r, i / (float)n)));
            At(k, "RealGlassFace", default, Y).Turn(56, p.ToArray());
            p.Clear();
            for (int i = n; i >= 0; i--) p.Add((Mathf.Lerp(low, high - lip, i / (float)n), Radius(r, i / (float)n) - wall));
            p.Add((low, 0));
            At(k, "RealGlassFace", default, Y).Turn(56, p.ToArray());
            float a = r[0], b = r[r.Length - 1];
            At(k, "RealGlassCut", default, Y).Turn(56, (high - lip, b), (high, b - lip), (high, b - wall + lip), (high - lip, b - wall));
            At(k, "RealGlassCut", default, Y).Turn(56, (0.0004f, 0), (0.0004f, a - lip), (lip, a));
        }

        /// <summary>
        /// Uma peça de vidro para mostrar a máquina a trabalhar, pousada na origem: 0 quadrada, 1 redonda, 2 comprida, 3 a jarra,
        /// 4 o copo e 5 o vidro de janela.
        /// </summary>
        public static void Glass(On k, int kind)
        {
            const float thick = 0.017f;
            if (kind == 3) { Hollow(k, Jug, JugHigh); return; }
            if (kind == 4) { Hollow(k, Cup, CupHigh); return; }
            if (kind == 5) { Sheet(k, "RealGlassFace", "RealGlassCut", Y * 0.0002f, X, Z, Y, Oblong(0.6f, 0.6f, 0.006f, 4), 0.06f, 0.003f); return; }
            var o = kind == 1 ? Disc(0.072f, 10) : Oblong(kind == 2 ? 0.17f : 0.135f, 0.135f, 0.007f, 4);
            Sheet(k, "RealGlassFace", "RealGlassCut", Y * 0.0002f, X, Z, Y, o, thick, 0.0022f);
        }

        /// <summary>
        /// A cor do vidro em cada sítio do túnel: em brasa à entrada, transparente ao fim. Vai para _BaseColor, uma para as faces e
        /// outra para o corte, que brilha mais.
        /// </summary>
        public static Color Heat(float x, bool cut)
        {
            var steps = cut ? new (float x, Color c)[]
            {
                (-1f, new Color(1, 0.52f, 0.1f, 0.95f)), (-0.42f, new Color(1, 0.56f, 0.12f, 0.95f)), (-0.18f, new Color(1, 0.7f, 0.22f, 0.92f)), (0.02f, new Color(1, 0.82f, 0.42f, 0.85f)),
                (0.18f, new Color(0.95f, 0.88f, 0.68f, 0.7f)), (0.34f, new Color(0.62f, 0.82f, 0.77f, 0.46f)), (1f, new Color(0.58f, 0.82f, 0.77f, 0.44f))
            } : new (float x, Color c)[]
            {
                (-1f, new Color(0.98f, 0.33f, 0.04f, 0.8f)), (-0.42f, new Color(0.98f, 0.37f, 0.05f, 0.76f)), (-0.18f, new Color(0.96f, 0.5f, 0.1f, 0.66f)), (0.02f, new Color(0.92f, 0.62f, 0.22f, 0.5f)),
                (0.18f, new Color(0.8f, 0.72f, 0.52f, 0.3f)), (0.34f, new Color(0.68f, 0.79f, 0.77f, 0.12f)), (1f, new Color(0.66f, 0.8f, 0.79f, 0.1f))
            };
            for (int i = 1; i < steps.Length; i++) if (x < steps[i].x) return Color.Lerp(steps[i - 1].c, steps[i].c, Mathf.InverseLerp(steps[i - 1].x, steps[i].x, x));
            return steps[steps.Length - 1].c;
        }
    }
}
