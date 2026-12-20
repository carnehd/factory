using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Ecrã tátil e botões do posto de condução, iguais nas seis empilhadoras. Carrega-se neles com o rato, no próprio
    /// modelo. A face olha para -Z, x é a direita do condutor.
    /// </summary>
    public sealed class ForkliftConsole
    {
        public enum Key { Nenhum = -1, Sobe, Desce, Menos, Mais, Modo, Velocidade, Luzes, Buzina, Emergência, Auto, Manual, Lenta, Média, Rápida, Fora, Sair }
        const int Pads = 8, First = (int)Key.Auto;

        public const float Wide = 0.36f, High = 0.38f;
        const float ScreenW = 0.32f, ScreenH = 0.2f, PxW = 640, PxH = 400;
        static readonly Vector2 ScreenAt = new Vector2(0, 0.07f), StopAt = new Vector2(0.128f, -0.112f);
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, N = Vector3.back;

        /// <summary>Sítio de cada botão que se desenha no ecrã, em pontos, a partir do canto de cima à esquerda.</summary>
        static readonly Rect[] Touch =
        {
            new Rect(322, 74, 148, 66), new Rect(478, 74, 148, 66),
            new Rect(322, 182, 96, 60), new Rect(426, 182, 96, 60), new Rect(530, 182, 96, 60),
            new Rect(322, 260, 304, 56), new Rect(322, 328, 304, 56)
        };
        static readonly string[] TouchNames = { "Auto", "Manual", "Lenta", "Média", "Rápida", "Vista de fora", "Sair" };

        public readonly Transform t;
        public int Triangles { get; }
        public readonly List<Renderer> Small = new List<Renderer>();
        readonly Link[] keys = new Link[Pads];
        readonly GameObject[] lit = new GameObject[Pads], dark = new GameObject[Pads];
        readonly Link stop;
        readonly UIDocument doc;
        readonly RenderTexture picture;
        readonly Label[] buttons = new Label[Touch.Length];
        readonly Label mode, lift, speed, state, load;
        readonly VisualElement bar;
        readonly bool second;
        string shown;

        public ForkliftConsole(Transform parent, RealForklift.Spec spec, PanelSettings panel)
        {
            second = spec.extra != null;
            t = new GameObject("Consola").transform;
            t.SetParent(parent, false);
            var k = new Link("Caixa", t);
            // Caixa com a moldura do ecrã e duas filas de botões.
            k.On("RealHose", default, X, Y, N).Plate(Mold.Rect(Wide, High, 0.028f, 6), -0.034f, 0, 0.007f, 0.5f);
            k.On("RealFrame", default, X, Y, N).Plate(Mold.Rect(Wide - 0.08f, High - 0.1f, 0.02f, 4), -0.058f, -0.03f, 0.006f, 0.5f);
            foreach (int s in new[] { -1, 1 })
            {
                k.On("RealBlack", new Vector3(0, ScreenAt.y + s * (ScreenH / 2 + 0.006f), 0), X, Y, N).Plate(Mold.Rect(ScreenW + 0.024f, 0.012f, 0.004f), 0, 0.006f, 0.002f);
                k.On("RealBlack", new Vector3(s * (ScreenW / 2 + 0.006f), ScreenAt.y, 0), X, Y, N).Plate(Mold.Rect(0.012f, ScreenH, 0.004f), 0, 0.006f, 0.002f);
                foreach (int e in new[] { -1, 1 }) k.On("RealBolt", new Vector3(s * (Wide / 2 - 0.013f), e * (High / 2 - 0.013f), 0), X, Y, N).Turn(12, (0, 0.006f), (0.002f, 0.005f), (0.002f, 0.0025f), (0.0008f, 0));
            }
            k.On("RealYellow", StopAt, X, Y, N).Plate(Mold.Rect(0.082f, 0.112f, 0.014f, 4), 0, 0.003f, 0.001f, 0.5f);
            Triangles = k.Show();

            for (int i = 0; i < Pads; i++)
            {
                var b = keys[i] = new Link("Botão", t);
                Vector2 at = PadAt(i);
                b.t.localPosition = at;
                b.On("RealBlack", default, X, Y, N).Plate(Mold.Rect(0.05f, 0.05f, 0.009f, 4), -0.002f, 0.01f, 0.003f, 0.4f);
                Triangles += b.Show();
                foreach (bool on in new[] { true, false })
                {
                    var g = new Mold().Axes(N * 0.0103f, X, Y, N).Label(default, 0.04f, 0.04f, 0, new Rect(i / 8f, 0, 0.125f, 1)).Show("Luz", b.t, Icons(on));
                    g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    (on ? lit : dark)[i] = g;
                }
                Small.AddRange(b.t.GetComponentsInChildren<Renderer>());
            }
            stop = new Link("Emergência", t);
            stop.t.localPosition = StopAt;
            stop.On("RealHose", default, X, Y, N).Turn(28, (0, 0.026f), (0.014f, 0.026f), (0.016f, 0.02f));
            stop.On("RealRed", default, X, Y, N).Turn(36, (0.012f, 0.014f), (0.013f, 0.029f), (0.019f, 0.034f), (0.027f, 0.034f), (0.033f, 0.029f), (0.036f, 0.018f), (0.037f, 0));
            Triangles += stop.Show();

            // Nas miniaturas dos menus, e nos ensaios sem placa gráfica, o ecrã fica apagado.
            if (panel == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            // O ecrã é uma interface a sério, desenhada numa textura.
            picture = new RenderTexture((int)PxW, (int)PxH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Ecrã da empilhadora", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            picture.Create();
            var own = Object.Instantiate(panel);
            own.name = "Ecrã " + spec.name;
            own.targetTexture = picture;
            own.scaleMode = PanelScaleMode.ConstantPixelSize;
            own.scale = 1;
            // O rato não chega a este painel: quem lhe acerta é o raio da câmara (ver Pick).
            own.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN));
            own.clearColor = true;
            own.colorClearValue = new Color(0.02f, 0.03f, 0.045f);
            doc = new GameObject("Imagem do ecrã").AddComponent<UIDocument>();
            // Fora do modelo: se ficasse nele, esconder a empilhadora apagava o que está no ecrã.
            doc.transform.SetParent(t.root, false);
            doc.panelSettings = own;
            var glass = RealControl.Glowing(Color.white * 1.1f, null);
            glass.SetTexture("_BaseMap", picture);
            glass.SetTexture("_EmissionMap", picture);
            glass.SetFloat("_Smoothness", 0.8f);
            var face = new Mold().Axes((Vector3)ScreenAt + N * 0.0015f, X, Y, N).Label(default, ScreenW, ScreenH, 0, new Rect(0, 0, 1, 1)).Show("Ecrã", t, glass);
            face.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var root = doc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.style.width = PxW;
            root.style.height = PxH;
            VisualElement Put(VisualElement e, float x, float y, float w, float h)
            {
                e.style.position = Position.Absolute;
                (e.style.left, e.style.top, e.style.width, e.style.height) = (x, y, w, h);
                root.Add(e);
                return e;
            }
            Label Text(string s, float x, float y, float w, float h, int size, Color c, bool bold = true, TextAnchor to = TextAnchor.MiddleLeft)
            {
                var l = new Label(s);
                (l.style.fontSize, l.style.color, l.style.unityTextAlign) = (size, c, to);
                l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
                l.style.whiteSpace = WhiteSpace.Normal;
                (l.style.marginLeft, l.style.paddingLeft, l.style.marginTop, l.style.paddingTop, l.style.paddingBottom, l.style.paddingRight) = (0, 0, 0, 0, 0, 0);
                return (Label)Put(l, x, y, w, h);
            }
            Put(new VisualElement(), 0, 0, PxW, 56).style.backgroundColor = new Color(0.07f, 0.1f, 0.14f);
            Text(spec.name, 16, 0, 300, 56, 28, Color.white);
            mode = Text("", 322, 0, 304, 56, 26, Color.white, to: TextAnchor.MiddleRight);
            Text("Garfos", 16, 66, 130, 26, 20, Soft, false);
            lift = Text("", 16, 88, 150, 56, 38, Color.white);
            Text("Velocidade", 166, 66, 140, 26, 20, Soft, false);
            speed = Text("", 166, 88, 146, 56, 42, Color.white);
            Put(new VisualElement(), 16, 152, 280, 12).style.backgroundColor = new Color(0.13f, 0.18f, 0.24f);
            bar = Put(new VisualElement(), 16, 152, 10, 12);
            bar.style.backgroundColor = Accent;
            load = Text("", 16, 176, 290, 60, 22, Soft, false, TextAnchor.UpperLeft);
            state = Text("", 16, 244, 290, 140, 26, Color.white, to: TextAnchor.LowerLeft);
            Text("Rapidez", 322, 152, 200, 26, 20, Soft, false);
            for (int i = 0; i < Touch.Length; i++)
            {
                var r = Touch[i];
                var b = buttons[i] = Text(TouchNames[i], r.x, r.y, r.width, r.height, 24, Color.white, to: TextAnchor.MiddleCenter);
                foreach (var set in new System.Action<float>[] { v => b.style.borderTopLeftRadius = v, v => b.style.borderTopRightRadius = v, v => b.style.borderBottomLeftRadius = v, v => b.style.borderBottomRightRadius = v }) set(12);
                b.style.backgroundColor = Idle;
            }
            Show(true, false, 1, false, false, false, 0.05f, 1, 0, "", "");
        }

        static readonly Color Soft = new Color(0.62f, 0.7f, 0.78f), Idle = new Color(0.2f, 0.27f, 0.35f), Accent = new Color(0.2f, 0.78f, 0.4f), Warm = new Color(0.95f, 0.6f, 0.1f), Alarm = new Color(0.85f, 0.14f, 0.1f);

        static Vector2 PadAt(int i) => new Vector2(-0.139f + i % 4 * 0.058f, i < 4 ? -0.082f : -0.142f);

        /// <summary>Atualiza o ecrã e as luzes dos botões. Só mexe quando muda alguma coisa.</summary>
        public void Show(bool auto, bool stopped, int gear, bool lights, bool horn, bool outside, float height, float highest, float metres, string what, string doing)
        {
            if (doc == null) return;
            string now = $"{auto}{stopped}{gear}{lights}{horn}{outside}{height:0.00}{metres * 3.6f:0.0}{what}{doing}";
            if (now == shown) return;
            shown = now;
            mode.text = stopped ? "EMERGÊNCIA" : auto ? "AUTOMÁTICO" : "MANUAL";
            mode.style.color = stopped ? Alarm : auto ? Accent : Warm;
            lift.text = $"{height:0.00} m".Replace('.', ',');
            speed.text = $"{metres * 3.6f:0.0} km/h".Replace('.', ',');
            speed.style.fontSize = 32;
            bar.style.width = 6 + 274 * Mathf.Clamp01(height / highest);
            load.text = what;
            state.text = doing;
            void Set(Key key, bool on, Color c) => buttons[(int)key - First].style.backgroundColor = on ? c : Idle;
            Set(Key.Auto, auto, new Color(0.1f, 0.5f, 0.25f));
            Set(Key.Manual, !auto, new Color(0.7f, 0.4f, 0.04f));
            for (int i = 0; i < 3; i++) Set(Key.Lenta + i, gear == i, new Color(0.12f, 0.4f, 0.72f));
            Set(Key.Fora, outside, new Color(0.12f, 0.4f, 0.72f));
            for (int i = 0; i < Pads; i++)
            {
                bool on = (Key)i switch { Key.Modo => auto, Key.Luzes => lights, Key.Buzina => horn, Key.Velocidade => gear == 2, Key.Menos or Key.Mais => second && !auto, _ => !auto };
                lit[i].SetActive(on);
                dark[i].SetActive(!on);
            }
            stop.t.localPosition = (Vector3)StopAt - N * (stopped ? 0.009f : 0);
        }

        /// <summary>Apaga a imagem do ecrã, quando a empilhadora sai da fábrica.</summary>
        public void Dispose()
        {
            if (doc == null) return;
            Object.Destroy(doc.panelSettings);
            Object.Destroy(doc.gameObject);
            picture.Release();
            Object.Destroy(picture);
        }

        /// <summary>Botão por baixo do rato, ou Nenhum.</summary>
        public Key Pick(Ray world)
        {
            Vector3 o = t.InverseTransformPoint(world.origin), d = t.InverseTransformDirection(world.direction);
            // Só conta visto de frente.
            if (d.z < 0.05f) return Key.Nenhum;
            Vector2 At(float z) { float far = (z - o.z) / d.z; return far > 0 ? (Vector2)(o + d * far) : Vector2.one * 99; }
            if ((At(-0.03f) - StopAt).magnitude < 0.038f) return Key.Emergência;
            var p = At(-0.01f);
            for (int i = 0; i < Pads; i++)
            {
                var q = p - PadAt(i);
                if (Mathf.Abs(q.x) < 0.028f && Mathf.Abs(q.y) < 0.029f) return (Key)i;
            }
            p = At(-0.0015f) - ScreenAt;
            var px = new Vector2((p.x / ScreenW + 0.5f) * PxW, (0.5f - p.y / ScreenH) * PxH);
            for (int i = 0; i < Touch.Length; i++) if (Touch[i].Contains(px)) return (Key)(First + i);
            return Key.Nenhum;
        }

        /// <summary>O botão carregado vai para dentro; o que está debaixo do rato fica mais claro no ecrã.</summary>
        public void Press(Key held, Key over)
        {
            if (doc == null) return;
            for (int i = 0; i < Pads; i++) keys[i].t.localPosition = (Vector3)PadAt(i) - N * ((int)held == i ? 0.006f : (int)over == i ? 0.0015f : 0);
            for (int i = 0; i < buttons.Length; i++) buttons[i].style.opacity = (int)held - First == i ? 0.6f : (int)over - First == i ? 1 : 0.88f;
        }

        /// <summary>Meio de um botão, no mundo, para os ensaios.</summary>
        public Vector3 Where(Key key)
        {
            if (key == Key.Emergência) return t.TransformPoint((Vector3)StopAt + N * 0.03f);
            if ((int)key < Pads) return t.TransformPoint((Vector3)PadAt((int)key) + N * 0.01f);
            var c = Touch[(int)key - First].center;
            return t.TransformPoint(new Vector3((c.x / PxW - 0.5f) * ScreenW, ScreenAt.y + (0.5f - c.y / PxH) * ScreenH, -0.0015f));
        }

        public RenderTexture Picture => picture;

        // ---------- Desenho dos botões ----------

        static Texture2D icons;
        static Material bright, dull;
        static Material Icons(bool on)
        {
            if (!icons) icons = Draw();
            if (!bright)
            {
                bright = RealControl.Glowing(new Color(0.5f, 1, 0.65f) * 1.5f, icons);
                dull = RealControl.Glowing(new Color(0.75f, 0.8f, 0.85f) * 0.5f, icons);
            }
            return on ? bright : dull;
        }

        /// <summary>Oito desenhos brancos: sobe, desce, menos, mais, automático, rapidez, farol e buzina.</summary>
        static Texture2D Draw()
        {
            const int n = 128;
            static float Seg(Vector2 p, Vector2 a, Vector2 b) { Vector2 d = b - a; return (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).magnitude; }
            static Vector2 V(float x, float y) => new Vector2(x, y);
            var all = new Color[n * 8 * n];
            for (int i = 0; i < 8; i++)
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        var p = V((x + 0.5f) / n * 2 - 1, (y + 0.5f) / n * 2 - 1);
                        float d = 9, w = 0.1f;
                        void Line(float ax, float ay, float bx, float by) => d = Mathf.Min(d, Seg(p, V(ax, ay), V(bx, by)));
                        if (i < 4)
                        {
                            // Seta; sobe e desce levam a risca do chão.
                            var q = i == 0 ? p : i == 1 ? -p : i == 2 ? V(p.y, -p.x) : V(p.y, p.x);
                            p = q;
                            Line(0, -0.35f, 0, 0.55f);
                            Line(-0.36f, 0.2f, 0, 0.58f);
                            Line(0.36f, 0.2f, 0, 0.58f);
                            if (i < 2) Line(-0.5f, i == 0 ? -0.68f : 0.82f, 0.5f, i == 0 ? -0.68f : 0.82f);
                        }
                        else if (i == 4)
                        {
                            // Duas setas em círculo.
                            float a = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg, half = Mathf.Repeat(a, 180);
                            if (half < 135) d = Mathf.Abs(p.magnitude - 0.55f);
                            foreach (int s in new[] { -1, 1 })
                            {
                                var tip = V(Mathf.Cos(135 * Mathf.Deg2Rad), Mathf.Sin(135 * Mathf.Deg2Rad)) * (0.55f * s);
                                Line(tip.x, tip.y, tip.x + 0.02f * s, tip.y + 0.32f * s);
                                Line(tip.x, tip.y, tip.x + 0.32f * s, tip.y - 0.0f * s);
                            }
                        }
                        else if (i == 5) for (int c = -1; c <= 1; c++) { float at = c * 0.42f - 0.12f; Line(at - 0.14f, 0.45f, at + 0.2f, 0); Line(at - 0.14f, -0.45f, at + 0.2f, 0); }
                        else if (i == 6)
                        {
                            // Farol com raios.
                            float bowl = p.x > 0.1f ? 9 : Mathf.Abs(V((p.x - 0.1f) * 0.85f, p.y).magnitude - 0.5f);
                            d = bowl;
                            Line(0.1f, -0.5f, 0.1f, 0.5f);
                            for (int c = -1; c <= 1; c++) Line(0.34f, c * 0.36f, 0.8f, c * 0.36f - 0.08f);
                        }
                        else
                        {
                            // Corneta com ondas.
                            Line(-0.7f, 0.18f, -0.7f, -0.18f);
                            Line(-0.7f, 0.18f, -0.4f, 0.18f);
                            Line(-0.7f, -0.18f, -0.4f, -0.18f);
                            Line(-0.4f, 0.18f, 0, 0.52f);
                            Line(-0.4f, -0.18f, 0, -0.52f);
                            Line(0, 0.52f, 0, -0.52f);
                            float a = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
                            if (Mathf.Abs(a) < 42) d = Mathf.Min(d, Mathf.Min(Mathf.Abs(p.magnitude - 0.38f), Mathf.Abs(p.magnitude - 0.7f)));
                            w = 0.08f;
                        }
                        float ink = Mathf.Clamp01((w - d) * n / 2 + 0.5f);
                        all[y * n * 8 + i * n + x] = new Color(ink, ink, ink, 1);
                    }
            var t = new Texture2D(n * 8, n, TextureFormat.RGBA32, true) { name = "Botões da empilhadora", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            t.SetPixels(all);
            t.Apply(true, true);
            return t;
        }
    }
}
