using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>O estado de uma máquina: a luz acesa no sinal e no canto do ecrã.</summary>
    public enum RealLight { Avaria, Parada, Trabalha }

    /// <summary>
    /// Ecrãs vivos de uma máquina: números, barras e gráfico numa só malha pequena, com o material RealScreens, que é o mesmo em
    /// todas. Quem manda dá os valores (Set de cada painel) quando eles mudam e chama Tick a cada imagem. Os números andam devagar
    /// até ao valor. Só se redesenha quando muda alguma coisa, no máximo cinco vezes por segundo, e nunca ao longe nem fora da
    /// vista: aí vê-se o ecrã impresso no corpo da máquina.
    /// O Renderer Screen tem de entrar no grupo de perto (Part.Group.Near).
    /// </summary>
    public abstract class RealPanel
    {
        // ---------- Folha de desenho: o que está em RealScreens além dos ecrãs impressos, em píxeis ----------

        public const int Sheet = 1024;
        public const string BigSet = "0123456789", SmallSet = "0123456789%kgoC";
        /// <summary>Letra grande clara, dos mostradores, e pequena escura, dos ecrãs. Altura, passo e sítio na folha.</summary>
        public const float Big = 72, Small = 56, Step = 0.78f, BigY = 276, SmallY = 180, Gap = 6;
        /// <summary>Cores lisas, em quadrados de Cell píxeis.</summary>
        public enum Ink { White, Grid, Cell, Track, Grey, Green, Orange, Amber, Red, Black, Zone0, Zone1, Zone2, Zone3, Zone4 }
        public const int Cell = 40;
        public static Vector2 InkAt(Ink i) => new Vector2(20 + (int)i * (Cell + 8), 60);
        public static float GlyphX(int i, float high) => 10 + i * (high * Step + Gap);

        // ---------- Malha ----------

        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> none = new List<Color>();
        readonly List<int> tr = new List<int>();
        readonly Mesh mesh;
        readonly Transform lens;
        readonly Renderer[] glass;
        readonly Vector3 lamp;
        public readonly MeshRenderer Screen;
        RealLight light = (RealLight)(-1);

        /// <summary>Valores pedidos, os que se veem agora e os que estão desenhados, já arredondados.</summary>
        protected readonly float[] goal, shown;
        readonly int[] drawn;
        float wait = -1;
        bool fresh = true;

        /// <summary>Um ecrã sem luz própria. Nunca chama Light.</summary>
        protected RealPanel(Transform on, int values) : this(on, null, default, values) { }

        /// <summary>on é a máquina; lens a peça RealFit.Lens já mostrada; lamp o sítio da luz de baixo (RealFit.LampAt).</summary>
        protected RealPanel(Transform on, Transform lens, Vector3 lamp, int values)
        {
            (this.lens, this.lamp) = (lens, lamp);
            glass = !lens ? null : System.Array.FindAll(lens.GetComponentsInChildren<Renderer>(true), r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly);
            (goal, shown, drawn) = (new float[values], new float[values], new int[values]);
            mesh = new Mesh { name = "Ecrãs" };
            mesh.MarkDynamic();
            var go = new GameObject("Ecrãs");
            go.transform.SetParent(on, false);
            go.layer = on.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Screen = go.AddComponent<MeshRenderer>();
            Screen.sharedMaterial = Mats.Sample("RealScreens");
            Screen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public Mesh Mesh => mesh;
        public int Triangles => tr.Count / 3;
        /// <summary>O valor que se está a ver, na ordem de Set.</summary>
        public float Reading(int i) => shown[i];
        /// <summary>Vezes que se desenhou, para os ensaios.</summary>
        public int Draws { get; private set; }

        static readonly string[] lights = { "RealTowerRed", "RealTowerAmber", "RealTowerGreen" };
        protected void Light(RealLight now)
        {
            if (now == light) return;
            light = now;
            lens.localPosition = lamp + Vector3.up * ((int)now * RealFit.LampStep);
            foreach (var r in glass) r.sharedMaterial = Mats.Sample(lights[(int)now]);
            fresh = true;
        }

        /// <summary>Uma vez por imagem. now desenha já, sem esperar nem ver se está à vista.</summary>
        public void Tick(float dt, bool now = false)
        {
            // Fora da vista não corre nada; ao voltar, os números já estão no sítio.
            // Uma malha vazia nunca está à vista: a primeira vez desenha-se sempre.
            now |= Draws == 0;
            if (!now && !Screen.isVisible) { wait = -1; return; }
            bool back = wait < 0;
            float step = back ? 1 : 1 - Mathf.Exp(-dt * 0.9f);
            for (int i = 0; i < goal.Length; i++) shown[i] = Mathf.Lerp(shown[i], goal[i], step);
            wait = Mathf.Max(0, wait) + dt;
            if (!now && !back && wait < 0.2f) return;
            wait = 0;
            bool same = !fresh;
            for (int i = 0; i < drawn.Length; i++) { int q = Mathf.RoundToInt(shown[i] * Fine(i)); if (q != drawn[i]) { drawn[i] = q; same = false; } }
            if (same) return;
            fresh = false;
            Redraw();
        }

        /// <summary>Quantos passos por unidade valem a pena desenhar.</summary>
        protected abstract float Fine(int i);
        protected abstract void Draw();

        void Redraw()
        {
            v.Clear(); n.Clear(); uv.Clear(); none.Clear(); tr.Clear();
            Draw();
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, uv);
            mesh.SetColors(none);
            mesh.SetTriangles(tr, 0);
            Draws++;
        }

        public void Dispose() { if (mesh) Object.DestroyImmediate(mesh); }

        // ---------- Desenhar ----------

        Vector3 corner;
        float px;
        /// <summary>Passa a desenhar num ecrã virado para -Z: meio, largura em metros e tamanho em píxeis.</summary>
        protected void Page(Vector3 mid, float wide, float w, float h) { px = wide / w; corner = mid - new Vector3(w, h, 0) * (px / 2); }

        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int layer, Vector2 u0, Vector2 u1)
        {
            int at = v.Count;
            void Put(Vector2 p, float s, float t)
            {
                v.Add(corner + new Vector3(p.x * px, p.y * px, -0.0003f * (layer + 1)));
                n.Add(Vector3.back);
                uv.Add(new Vector2(Mathf.Lerp(u0.x, u1.x, s), Mathf.Lerp(u0.y, u1.y, t)) / Sheet);
                none.Add(default);
            }
            Put(a, 0, 0); Put(b, 0, 1); Put(c, 1, 1); Put(d, 1, 0);
            tr.Add(at); tr.Add(at + 1); tr.Add(at + 2); tr.Add(at); tr.Add(at + 2); tr.Add(at + 3);
        }

        protected void Box(Ink ink, float x, float y, float w, float h, int layer = 0)
        {
            Vector2 u = InkAt(ink) + Vector2.one * (Cell / 2);
            Quad(new Vector2(x, y), new Vector2(x, y + h), new Vector2(x + w, y + h), new Vector2(x + w, y), layer, u, u);
        }

        protected void Stroke(Ink ink, Vector2 a, Vector2 b, float thick, int layer)
        {
            Vector2 d = (b - a).normalized, up = new Vector2(-d.y, d.x) * (thick / 2), u = InkAt(ink) + Vector2.one * (Cell / 2);
            Quad(a - up - d * 0.6f, a + up - d * 0.6f, b + up + d * 0.6f, b - up + d * 0.6f, layer, u, u);
        }

        /// <summary>Texto com o meio em x (align 0) ou a acabar em x (align 1). O fundo das letras vem com elas.</summary>
        protected void Text(string s, float x, float y, float high, bool big, float align, int layer)
        {
            float own = big ? Big : Small, k = high / own, step = high * Step, below = own * 0.14f, wide = s.Length * step;
            x -= align > 0 ? wide : (wide - high * (Step - 0.6f)) / 2;
            foreach (char c in s)
            {
                int i = (big ? BigSet : SmallSet).IndexOf(c);
                if (i >= 0)
                {
                    float gx = GlyphX(i, own), gy = big ? BigY : SmallY, w = own * Step;
                    // Um pouco de folga à esquerda, para as letras não ficarem cortadas.
                    Quad(new Vector2(x - 2 * k, y - below * k), new Vector2(x - 2 * k, y + own * 1.1f * k), new Vector2(x + (w - 2) * k, y + own * 1.1f * k), new Vector2(x + (w - 2) * k, y - below * k), layer,
                        new Vector2(gx - 2, gy - below), new Vector2(gx + w - 2, gy + own * 1.1f));
                }
                x += step;
            }
        }

        /// <summary>A luz do canto de cima do ecrã do armário.</summary>
        protected void Corner() => Box(light == RealLight.Trabalha ? Ink.Green : light == RealLight.Parada ? Ink.Amber : Ink.Red, 442, 351, 54, 16, 1);

        static readonly string[] numbers = new string[1000];
        /// <summary>Números de 0 a 999 sem criar texto novo de cada vez.</summary>
        protected static string Number(float x) { int i = Mathf.Clamp(Mathf.RoundToInt(x), 0, 999); return numbers[i] ??= i.ToString(); }
    }

    /// <summary>Os cinco mostradores e o ecrã do túnel de arrefecer (RealCooler).</summary>
    public sealed class CoolerPanel : RealPanel
    {
        /// <summary>A temperatura certa de cada zona, da entrada para a saída. As agulhas do ecrã mostram o desvio a partir daqui.</summary>
        public readonly float[] normal = { 540, 480, 380, 250, 120 };

        public CoolerPanel(Transform on, Transform lens) : base(on, lens, RealCooler.Lamp, 5) => Set(RealLight.Parada, normal[0], normal[1], normal[2], normal[3], normal[4]);

        /// <summary>O único sítio por onde entram os valores: estado e graus de cada zona, da entrada (z1) para a saída (z5).</summary>
        public void Set(RealLight light, float z1, float z2, float z3, float z4, float z5)
        {
            Light(light);
            (goal[0], goal[1], goal[2], goal[3], goal[4]) = (z1, z2, z3, z4, z5);
        }

        protected override float Fine(int i) => 4;

        protected override void Draw()
        {
            for (int i = 0; i < 5; i++)
            {
                Page(RealCooler.Display(i), RealCooler.DisplayWide, Sheet * 0.2f, Sheet * 0.25f);
                Box(Ink.Black, 12, 128, Sheet * 0.2f - 24, 96);
                Text(Number(shown[i]), Sheet * 0.1f, 140, Big, true, 0, 1);
            }
            Page(RealCooler.Desk, RealCooler.DeskWide, 512, 384);
            Corner();
            // Gráfico: a descida ao longo do túnel.
            Box(Ink.White, 21, 161, 470, 158);
            for (int i = 1; i < 5; i++) { Box(Ink.Grid, 20 + i * 94.4f, 162, 1.5f, 156, 1); Box(Ink.Grid, 22, 160 + i * 32, 468, 1.5f, 1); }
            Vector2 At(float u)
            {
                int i = Mathf.Clamp((int)u, 0, 3);
                return new Vector2(67 + u * 94, 166 + Mathf.Lerp(shown[i], shown[i + 1], Mathf.SmoothStep(0, 1, u - i)) * 0.235f);
            }
            Vector2 last = At(0);
            Stroke(Ink.Orange, new Vector2(28, last.y), last, 4.5f, 2);
            for (int i = 1; i <= 24; i++) { var p = At(i / 6f); Stroke(Ink.Orange, last, p, 4.5f, 2); last = p; }
            Stroke(Ink.Orange, last, new Vector2(484, last.y), 4.5f, 2);
            for (int i = 0; i < 5; i++)
            {
                float x = 26 + i * 94;
                var ink = (Ink)((int)Ink.Zone0 + i);
                Vector2 p = At(i);
                Box(ink, p.x - 6, p.y - 6, 12, 12, 3);
                // Graus de cada zona e, por baixo, a agulha do desvio: a escala toda são 24 graus.
                Box(Ink.Cell, x, 62, 82, 80);
                Text(Number(shown[i]), x + 41, 107, 25, false, 0, 1);
                Box(Ink.Track, x + 7, 76, 68, 12, 1);
                Box(Ink.Grey, x + 40, 72, 2, 20, 2);
                Box(ink, x + 41 + Mathf.Clamp((shown[i] - normal[i]) / 12, -1, 1) * 29 - 5, 72, 10, 20, 3);
            }
        }
    }

    /// <summary>O ecrã da máquina de reciclar (RealCrusher).</summary>    /// <summary>O ecrã da máquina de reciclar (RealCrusher).</summary>
    public sealed class CrusherPanel : RealPanel
    {
        public CrusherPanel(Transform on, Transform lens) : base(on, lens, RealCrusher.Lamp, 5) { }

        /// <summary>
        /// O único sítio por onde entram os valores: estado, carga do motor (0 a 1), graus do motor, quilos moídos ao todo, e o que
        /// está cheio da caixa de aço e do saco (0 a 1).
        /// </summary>
        public void Set(RealLight light, float load, float motor, float kilos, float bin, float bag)
        {
            Light(light);
            // Os quilos podem saltar muito de uma vez ao carregar um jogo: aí não se espera.
            if (Mathf.Abs(kilos - goal[2]) > 50) shown[2] = kilos;
            (goal[0], goal[1], goal[2], goal[3], goal[4]) = (Mathf.Clamp01(load), motor, Mathf.Repeat(kilos, 10000), Mathf.Clamp01(bin), Mathf.Clamp01(bag));
        }

        protected override float Fine(int i) => i == 1 ? 2 : i == 2 ? 1 : 200;

        protected override void Draw()
        {
            Page(RealCrusher.Desk, RealCrusher.DeskWide, 512, 384);
            Corner();
            // Quilos moídos, sempre com quatro algarismos.
            int all = Mathf.Clamp(Mathf.RoundToInt(shown[2]), 0, 9999);
            Box(Ink.Cell, 28, 74, 162, 52);
            float x = 38;
            for (int d = 1000; d > 0; d /= 10) { Text(Number(all / d % 10), x + 8, 88, 28, false, 0, 1); x += 28 * Step; }
            Text("kg", 180, 88, 28, false, 1, 1);
            Fill(206, 82, 50, 58, shown[3]);
            Fill(264, 82, 40, 40, shown[4]);
            Row(0, shown[0], Number(shown[0] * 100), "%", shown[0] > 0.9f);
            Row(1, shown[1] / 100, Number(shown[1]), "oC", shown[1] > 80);
            Row(2, shown[3], Number(shown[3] * 100), "%", shown[3] > 0.9f);
            Row(3, shown[4], Number(shown[4] * 100), "%", shown[4] > 0.9f);
        }

        void Fill(float x, float y, float w, float h, float full)
        {
            Box(Ink.Cell, x + 3, y + 3, w - 6, h - 6);
            Box(full > 0.9f ? Ink.Orange : Ink.Green, x + 3, y + 3, w - 6, (h - 6) * full, 1);
        }

        /// <summary>Linha da direita: barra, e o número por cima dela.</summary>
        void Row(int i, float full, string number, string unit, bool high)
        {
            float y = 265 - i * 65;
            Box(Ink.Track, 346, y + 8, 138, 13);
            Box(high ? Ink.Orange : Ink.Green, 346, y + 8, 138 * Mathf.Clamp01(full), 13, 1);
            Box(Ink.Cell, 412, y + 25, 76, 29);
            Text(unit, 486, y + 30, 19, false, 1, 1);
            Text(number, 486 - unit.Length * 19 * Step, y + 30, 19, false, 1, 1);
        }
    }
}
