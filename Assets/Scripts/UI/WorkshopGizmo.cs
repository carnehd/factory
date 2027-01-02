using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using H = Factory.Hud;

namespace Factory
{
    /// <summary>
    /// Mexer no acessório em cima da máquina. Três ícones ao pé dele escolhem o que se puxa: as setas X, Y e Z para o mover, as argolas para o
    /// rodar e os quadrados para as medidas. Cada pega é um dos números do painel: tem os mesmos limites e muda-o ao mesmo tempo.
    /// </summary>
    public sealed partial class Workshop
    {
        internal enum Grip { Nada, Mover, Rodar, Medidas }

        /// <summary>Vermelho, verde e azul: os eixos X, Y e Z, na máquina e nos números.</summary>
        internal static readonly Color[] AxisInk = { new Color32(0xFF, 0x5A, 0x4D, 255), new Color32(0x5B, 0xD6, 0x5B, 255), new Color32(0x4C, 0x9B, 0xFF, 255) };
        static readonly Color Edge = new Color(0.04f, 0.05f, 0.06f, 0.6f);

        /// <summary>Uma coisa que se puxa: uma seta, uma argola ou um quadrado.</summary>
        sealed class Pull
        {
            public string key;
            public Dial dial;
            public Color ink;
            public string letter;
            public bool arrow, ring, wrap, dead, silent;
            /// <summary>De que eixo da peça é a posição, para encostar às formas dos pedidos.</summary>
            public int axis = -1;
            /// <summary>Por onde passa, para onde o número cresce e quanto anda no mundo por cada unidade dele.</summary>
            public Vector3 from, dir;
            public float per;
            /// <summary>A argola roda à volta de dir, e o zero fica para este lado.</summary>
            public Vector3 zero;
            public Func<float> get;
            public Action<float> put;
            public float step = 1;
            // No ecrã.
            public readonly List<Vector2> line = new List<Vector2>();
            public readonly List<bool> back = new List<bool>();
            public Vector2 tip;
            public Vector2? tail;
        }

        /// <summary>O desenho das pegas. Só apanha o rato em cima delas.</summary>
        sealed class PullLayer : VisualElement
        {
            public Func<Vector2, bool> over;
            public override bool ContainsPoint(Vector2 p) => over(p);
        }

        Grip grip = Grip.Mover;
        PullLayer layer;
        VisualElement grips;
        readonly List<Pull> pulls = new List<Pull>();
        readonly List<Label> tags = new List<Label>();
        string heldKey, hotKey;
        /// <summary>A pega como estava quando se lhe pegou: a linha por onde se mede não anda com o acessório.</summary>
        Pull heldPull;
        float heldFrom, heldAt, heldLast;
        bool pulled;
        /// <summary>O painel dos números fez-se de novo: falta marcar os que se puxam.</summary>
        bool unmarked = true;

        void BuildPulls()
        {
            layer = new PullLayer { name = "ws-pulls", over = p => Over(p) != null };
            (layer.style.position, layer.style.left, layer.style.right, layer.style.top, layer.style.bottom) = (UnityEngine.UIElements.Position.Absolute, 0, 0, 0, 0);
            layer.generateVisualContent += c => DrawPulls(c.painter2D);
            layer.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || Over(e.localPosition) is not Pull p) return;
                (heldPull, heldKey, pulled, heldFrom, heldAt, heldLast) = (p, p.key, false, p.get(), 0, 0);
                if (!At(p, e.position, out heldLast)) heldKey = null; else { Grab(e.position); layer.CapturePointer(e.pointerId); }
                e.StopPropagation();
            });
            layer.RegisterCallback<PointerMoveEvent>(e =>
            {
                Vector2 at = e.position;
                bool fine = e.shiftKey;
                if (layer.HasPointerCapture(e.pointerId)) follow = () => PullTo(at, fine);
                else hotKey = Over(e.localPosition)?.key;
            });
            layer.RegisterCallback<PointerLeaveEvent>(_ => hotKey = null);
            layer.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!layer.HasPointerCapture(e.pointerId)) return;
                Follow();
                layer.ReleasePointer(e.pointerId);
                heldKey = null;
                says.style.display = DisplayStyle.None;
                if (pulled) Changed(true);
            });
            handles.Add(layer);

            grips = Ui.Box();
            grips.name = "ws-grips";
            (grips.style.position, grips.style.flexDirection) = (UnityEngine.UIElements.Position.Absolute, FlexDirection.Row);
            foreach (var (g, icon, say) in new[] { (Grip.Mover, "move", "Mover: puxa as setas X, Y e Z"), (Grip.Rodar, "rot", "Rodar: puxa as argolas"), (Grip.Medidas, "stretch", "Medidas: puxa os quadrados") })
            {
                var b = new Knob(() => { grip = NowGrip() == g ? Grip.Nada : g; unmarked = true; }, 19) { name = "ws-grip-" + g, back = new Color32(0x33, 0x38, 0x3F, 255), lit = H.Gold, litInk = new Color32(0x23, 0x1A, 0x00, 255), tooltip = say, userData = g };
                (b.style.width, b.style.height, b.style.marginRight, b.style.paddingLeft, b.style.paddingRight) = (38, 38, 6, 0, 0);
                H.Border(b, 2, Color.white);
                b.Add(new Icon(icon, 19));
                grips.Add(b);
            }
            handles.Add(grips);
        }

        bool Pulling => layer != null && layer.HasPointerCapture(PointerId.mousePointerId);

        // ---------- O que se pode puxar ----------

        static readonly Vector3[] Units = { Vector3.right, Vector3.up, Vector3.forward };
        static int Main(Vector3 v) => Mathf.Abs(v.x) > Mathf.Abs(v.y) && Mathf.Abs(v.x) > Mathf.Abs(v.z) ? 0 : Mathf.Abs(v.y) > Mathf.Abs(v.z) ? 1 : 2;

        Dial Num(string name) => numbers.Q<Dial>("num-" + name) is { put: not null } d ? d : null;

        /// <summary>A ponta entra ao longo deste eixo: mudar a posição nele não muda o corte.</summary>
        static bool Idle(ToolStep s, int a) => s.type == ToolType.Enrolar ? a != s.axis : s.type is ToolType.Fresa or ToolType.Broca && Mathf.Abs(s.Direction[a]) > 0.99f;

        /// <summary>O sítio onde o acessório trabalha, no mundo. Na fresa e na broca é à face da peça.</summary>
        Vector3 WorkPoint()
        {
            var s = Draft.steps[Selected];
            if (Draft.IsAssembler) return StepPoint();
            // Estes mexem na peça toda, e a do forno já está cá fora.
            if (s.type is ToolType.Molde or ToolType.Torno or ToolType.Prensa && main != null) return Stage + main.t.localPosition;
            var input = chain[Selected].input;
            Vector3 mid = Stage + ToolVisual.Center(input);
            if (s.type == ToolType.Fresa) { var f = Mill.FrameOf(input, s); return mid + (f.c + f.n * f.top) * S; }
            if (s.type != ToolType.Broca) return StepPoint();
            Vector3 p = Processor.ToolPoint(input, s), n = s.Direction;
            return mid + (p + n * (Processor.Thick(input, s) * 0.5f - Vector3.Dot(p, n))) * S;
        }

        /// <summary>Quanto mede no mundo, ali, um ponto do ecrã.</summary>
        float PerDot(Vector3 at)
        {
            var cam = game.rig.cam;
            return 2 * Mathf.Max(0.1f, Vector3.Dot(at - cam.transform.position, cam.transform.forward)) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, ui.layout.height);
        }

        List<Pull> PullsOf(Grip g)
        {
            var all = new List<Pull>();
            if (!HasHandles || Open_ is not (Sheet.Options or Sheet.None)) return all;
            var s = Draft.steps[Selected];
            const float cm = 0.01f * S;
            Vector3 o = WorkPoint(), n = s.Direction;
            void Arrow(int a, Dial d, bool dead) => all.Add(new Pull { key = "eixo" + "XYZ"[a], dial = d, ink = AxisInk[a], letter = "XYZ"[a].ToString(), arrow = true, dead = dead, axis = Draft.IsAssembler ? -1 : a, from = o, dir = Units[a], per = cm, get = d?.get, put = d?.put, step = 1 });
            void Ring(string name, Vector3 axis, Vector3 zero, bool wrap, Vector3? at = null) { if (Num(name) is Dial d) all.Add(new Pull { key = name, dial = d, ink = AxisInk[Main(axis)], ring = true, wrap = wrap, from = at ?? o, dir = axis, zero = zero, get = d.get, put = d.put, step = 5 }); }
            // part: 0,5 se o número é a largura toda e o quadrado está a meio dela. Então há um de cada lado.
            void Box(string name, Vector3 from, Vector3 dir, float part, bool both = false, Dial d = null)
            {
                if ((d ??= Num(name)) == null) return;
                all.Add(new Pull { key = name, dial = d, ink = H.Gold, from = from, dir = dir, per = cm * part, get = d.get, put = d.put, step = Mathf.Max(d.step, 0.5f) });
                if (both) all.Add(new Pull { key = name + "-", dial = d, ink = H.Gold, from = from, dir = -dir, per = cm * part, get = d.get, put = d.put, step = Mathf.Max(d.step, 0.5f), silent = true });
            }
            switch (g)
            {
                case Grip.Mover when Draft.IsAssembler:
                    bool top = s.face == JointFace.Topo;
                    if (Num("Para o lado") == null) break;
                    Arrow(0, Num("Para o lado"), false);
                    Arrow(1, top ? null : Num("Altura"), top);
                    Arrow(2, top ? Num("Fundo") : null, !top);
                    break;
                case Grip.Mover:
                    if (Num(Places[0]) == null) break;
                    for (int a = 0; a < 3; a++) Arrow(a, Num(Places[a]), Num(Places[a]) == null || Idle(s, a));
                    break;
                case Grip.Rodar when s.type is ToolType.Lamina or ToolType.Broca:
                    var turned = Quaternion.Euler(0, s.yaw, 0);
                    Ring("Inclinar", turned * Vector3.back, Vector3.up, false);
                    Ring("Virar", Vector3.up, Vector3.right, true);
                    break;
                case Grip.Rodar when s.type == ToolType.Fresa:
                    Solid.Basis(new V3d(n), out var side, out _);
                    Ring("Rodar", n, side.ToVector3(), true);
                    break;
                case Grip.Rodar when s.type == ToolType.Junta: Ring("Rodar", Vector3.up, Vector3.right, true); break;
                case Grip.Rodar when s.type == ToolType.Dobrar:
                    Vector3 way = Bending.Way(s);
                    Ring("Ângulo", Vector3.Cross(way, Vector3.up), way, false, BendEdge(s) - way * s.depth * S);
                    break;
                case Grip.Medidas:
                    var shown = main?.Shape;
                    if (shown == null) break;
                    Vector3 mid = Stage + main.t.localPosition;
                    float half = shown.size.y * 0.5f * S;
                    switch (s.type)
                    {
                        case ToolType.Fresa:
                            var f = Mill.FrameOf(chain[Selected].input, s);
                            Box("Comprido", o, f.u, 0.5f, true);
                            Box("Largo", o, f.w, 0.5f, true);
                            Box("Diâmetro", o, f.u, 0.5f, true);
                            Box("Fundura", o, -n, 1);
                            break;
                        case ToolType.Broca:
                            Solid.Basis(new V3d(n), out var over, out _);
                            // As coroas de diamante têm larguras certas, de dois em dois.
                            int least = GlassCell.Bores[0], most = GlassCell.Bores[^1];
                            Dial core = Draft.IsGlass ? new Dial { min = least, max = most, step = least, get = () => s.diameter * 100, put = v => { s.diameter = Mathf.Clamp(v, least, most) / 100; Changed(false); } } : null;
                            if (core != null) core.value = new Label($"{s.diameter * 100:0} cm");
                            Box("Largura", o, over.ToVector3(), 0.5f, true, core);
                            Box("Fura até", o, -n, 1);
                            break;
                        case ToolType.Torno:
                            Vector3 across = s.axis == 0 ? Vector3.forward : Vector3.right;
                            Box("Diâmetro", mid, across, 0.5f, true);
                            Box("Bico", mid + Units[s.axis] * shown.size[s.axis] * 0.5f * S, across, 0.5f);
                            break;
                        case ToolType.Enrolar: Box("Largura", o, Units[s.axis], 0.5f, true); break;
                        case ToolType.Prensa: Box("Altura final", mid + Vector3.down * half, Vector3.up, 1); break;
                        case ToolType.Molde:
                            Box("Altura", mid + Vector3.down * half, Vector3.up, 1);
                            Box("Largura", mid, Vector3.right, 0.5f, true);
                            Box("Diâmetro", mid, Vector3.right, 0.5f, true);
                            Box("Fundo", mid, Vector3.forward, 0.5f, true);
                            Box("Topo", mid + Vector3.up * half, Vector3.right, 0.5f);
                            break;
                        case ToolType.Dobrar: Box("Aba", BendEdge(s), -Bending.Way(s), 1); break;
                    }
                    break;
            }
            return all;
        }

        /// <summary>A borda da chapa do lado que sobe, à face de cima.</summary>
        Vector3 BendEdge(ToolStep s)
        {
            var input = chain[Selected].input;
            Vector3 way = Bending.Way(s);
            float end = (Mathf.Abs(way.x) * input.size.x + Mathf.Abs(way.z) * input.size.z) * 0.5f;
            return Stage + ToolVisual.Center(input) + (way * end + Vector3.up * input.size.y * 0.5f) * S;
        }

        bool Can(Grip g) => PullsOf(g).Count > 0;

        /// <summary>O que está escolhido, ou o primeiro que este acessório tenha.</summary>
        Grip NowGrip()
        {
            if (grip == Grip.Nada || Can(grip)) return grip;
            foreach (var g in new[] { Grip.Mover, Grip.Rodar, Grip.Medidas }) if (Can(g)) return g;
            return Grip.Nada;
        }

        // ---------- Puxar ----------

        const float ArrowLong = 112, RingWide = 100;

        /// <summary>Em que ponto da linha ou da argola está o rato: em unidades do número, a contar de um sítio qualquer.</summary>
        bool At(Pull p, Vector2 panel, out float v)
        {
            v = 0;
            var ray = PanelRay(panel);
            if (p.ring)
            {
                if (Mathf.Abs(Vector3.Dot(ray.direction, p.dir)) > 0.15f && new Plane(p.dir, p.from).Raycast(ray, out float d))
                {
                    v = Vector3.SignedAngle(p.zero, ray.GetPoint(d) - p.from, p.dir);
                    return true;
                }
                // De perfil, a argola é uma linha: conta o ângulo no ecrã.
                Vector2 c = ToPanel(p.from), at = panel - c;
                v = Mathf.Atan2(at.y, at.x) * Mathf.Rad2Deg * (Vector3.Dot(p.dir, game.rig.cam.transform.forward) > 0 ? -1 : 1);
                return at.magnitude > 4;
            }
            float b = Vector3.Dot(ray.direction, p.dir), q = 1 - b * b;
            // A olhar ao longo da seta não se sabe onde está o rato.
            if (q < 0.003f) return false;
            Vector3 w = ray.origin - p.from;
            v = (Vector3.Dot(p.dir, w) - b * Vector3.Dot(ray.direction, w)) / q / p.per;
            return true;
        }

        void PullTo(Vector2 panel, bool fine)
        {
            var p = heldPull;
            if (p == null || heldKey == null || !At(p, panel, out float v)) return;
            heldAt += p.ring ? Mathf.DeltaAngle(heldLast, v) : v - heldLast;
            heldLast = v;
            float step = p.ring ? fine ? 1 : p.step : fine ? 0.1f : p.step, to = Snap(heldFrom + heldAt, step);
            float min = p.dial.min, max = p.dial.max;
            if (p.axis >= 0)
            {
                // O meio e as bordas das formas dos pedidos também contam, mesmo que não sejam números certos.
                float all = max - min, at = Mathf.Clamp(heldFrom + heldAt - min, 0, all), on = Mathf.Clamp(to - min, 0, all);
                if (Mathf.Abs(at - all * 0.5f) < Mathf.Abs(at - on)) on = all * 0.5f;
                to = min + ToMark(p.axis, at / 100, all / 100, on / 100) * 100;
            }
            to = p.wrap ? min + Mathf.Repeat(to - min, max - min) : Mathf.Clamp(to, min, max);
            if (Draft.IsAssembler && p.arrow) DragAlong(p.letter == "X" ? 0 : 1, Mathf.Clamp(heldFrom + heldAt, min, max) / 100);
            if (Mathf.Abs(to - p.get()) > 1e-3f)
            {
                if (!pulled) Mark();
                pulled = true;
                p.put(to);
            }
            string unit = p.ring ? "°" : " cm";
            Say(panel, (p.letter != null ? p.letter + "  " : "") + (Mathf.Abs(p.get()) < 0.05f ? 0 : p.get()).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-PT")) + unit);
        }

        // ---------- No ecrã ----------

        Vector2 ToPanel(Vector3 w) => RuntimePanelUtils.CameraTransformWorldToPanel(ui.panel, w, game.rig.cam);

        /// <summary>A pega que está por baixo deste ponto. As pontas ganham às linhas.</summary>
        Pull Over(Vector2 p)
        {
            Pull best = null;
            float near = 15;
            foreach (var x in pulls) if (!x.dead && (x.tip - p).magnitude < near) (near, best) = ((x.tip - p).magnitude, x);
            if (best != null) return best;
            near = 9;
            foreach (var x in pulls)
            {
                if (x.dead) continue;
                for (int i = 1; i < x.line.Count && (x.ring || x.arrow); i++)
                {
                    Vector2 a = x.line[i - 1], b = x.line[i] - a;
                    float d = (p - a - b * Mathf.Clamp01(Vector2.Dot(p - a, b) / Mathf.Max(1e-3f, b.sqrMagnitude))).magnitude;
                    if (d < near) (near, best) = (d, x);
                }
            }
            return best;
        }

        /// <summary>Chamado sempre, com a Oficina aberta: põe as pegas e os ícones no sítio.</summary>
        void PlacePulls()
        {
            pulls.Clear();
            bool any = HasHandles && Open_ is (Sheet.Options or Sheet.None) && ui.layout.height > 0;
            var now = any ? NowGrip() : Grip.Nada;
            if (any) pulls.AddRange(PullsOf(now));
            Vector3 o = any ? WorkPoint() : default;
            float dot = any ? PerDot(o) : 1;
            foreach (var p in pulls)
            {
                if (p.arrow)
                {
                    p.line.Add(ToPanel(p.from));
                    p.line.Add(ToPanel(p.from + p.dir * ArrowLong * dot));
                    p.tail = ToPanel(p.from - p.dir * ArrowLong * 0.75f * dot);
                    Vector2 d = p.line[1] - p.line[0];
                    p.tip = p.line[1] + d.normalized * 15;
                }
                else if (p.ring)
                {
                    float r = RingWide * PerDot(p.from);
                    Vector3 other = Vector3.Cross(p.dir, p.zero), look = game.rig.cam.transform.forward;
                    for (int i = 0; i <= 64; i++)
                    {
                        float a = i / 32f * Mathf.PI;
                        Vector3 v = (p.zero * Mathf.Cos(a) + other * Mathf.Sin(a)) * r;
                        p.line.Add(ToPanel(p.from + v));
                        p.back.Add(Vector3.Dot(v, look) > 0);
                    }
                    p.tip = ToPanel(p.from + Quaternion.AngleAxis(p.get(), p.dir) * p.zero * r);
                }
                else
                {
                    // O quadrado fica um pouco para lá da borda, para não tapar o corte nem os outros.
                    Vector2 a = ToPanel(p.from), b = ToPanel(p.from + p.dir * p.get() * p.per), way = ToPanel(p.from + p.dir * 40 * dot) - a;
                    p.line.Add(a);
                    p.line.Add(b);
                    p.line.Add(p.tip = b + (way.magnitude > 1 ? way.normalized : Vector2.down) * 24);
                }
            }
            layer.style.display = pulls.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            layer.MarkDirtyRepaint();
            PlaceTags();
            PlaceGrips(any, now, o);

            bool free = now == Grip.Mover && pulls.Count > 0, ball = now == Grip.Rodar && Draft.steps[Selected].type is ToolType.Lamina or ToolType.Broca && pulls.Count > 0;
            moveHandle.style.display = free ? DisplayStyle.Flex : DisplayStyle.None;
            aimHandle.style.display = ball ? DisplayStyle.Flex : DisplayStyle.None;
            if (free) PutAt(moveHandle, o);
            if (ball) PutAt(aimHandle, o + Draft.steps[Selected].Direction * (aimLong = RingWide * dot));
            if (!unmarked) return;
            unmarked = false;
            numbers.Query<Dial>().ForEach(d =>
            {
                bool on = pulls.Exists(p => p.dial == d && !p.dead);
                d.style.backgroundColor = on ? Chosen : Color.clear;
                (d.style.marginLeft, d.style.paddingLeft) = (-4, 4);
                H.Round(d, 4);
            });
        }

        /// <summary>A que distância do acessório está a bola azul.</summary>
        float aimLong = 0.85f;

        /// <summary>As letras nas pontas das setas e os valores ao pé das outras pegas.</summary>
        void PlaceTags()
        {
            int used = 0;
            foreach (var p in pulls)
            {
                if (p.silent) continue;
                if (used == tags.Count)
                {
                    var made = H.Say("", F(26));
                    made.pickingMode = PickingMode.Ignore;
                    (made.style.position, made.style.unityTextAlign) = (UnityEngine.UIElements.Position.Absolute, TextAnchor.MiddleCenter);
                    layer.Add(made);
                    tags.Add(made);
                }
                var t = tags[used++];
                t.style.display = DisplayStyle.Flex;
                bool letter = p.letter != null;
                t.text = letter ? p.letter : p.ring ? $"{p.dial.label.text} {p.dial.value.text}" : p.dial.value.text;
                (t.style.color, t.style.backgroundColor, t.style.opacity) = (letter ? (Color)new Color32(0x14, 0x17, 0x1B, 255) : p.ink, letter ? p.ink : new Color(0.08f, 0.09f, 0.106f, 0.92f), p.dead ? 0.4f : 1);
                H.Round(t, letter ? 12 : 5);
                (t.style.width, t.style.height) = (letter ? 24 : StyleKeyword.Auto, 24);
                t.style.paddingLeft = t.style.paddingRight = letter ? 0 : 7;
                (t.style.left, t.style.top) = letter ? (p.tip.x - 12, p.tip.y - 12) : (p.tip.x + 17, p.tip.y - 12);
            }
            for (int i = used; i < tags.Count; i++) tags[i].style.display = DisplayStyle.None;
        }

        void PlaceGrips(bool any, Grip now, Vector3 o)
        {
            int seen = 0;
            foreach (var c in grips.Children())
            {
                var b = (Knob)c;
                var g = (Grip)b.userData;
                bool can = any && Can(g);
                b.style.display = can ? DisplayStyle.Flex : DisplayStyle.None;
                b.On = g == now;
                if (can) seen++;
            }
            grips.style.display = seen > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            // Enquanto se puxa ficam quietos.
            if (seen == 0 || Pulling || moveHandle.HasPointerCapture(PointerId.mousePointerId) || aimHandle.HasPointerCapture(PointerId.mousePointerId)) return;
            Vector2 p = ToPanel(o);
            float wide = seen * 44, left = Side + ListWide + 12 + (fly.resolvedStyle.display == DisplayStyle.Flex ? fly.layout.width + 8 : 0), right = ui.layout.width - Side - NumbersWide - 12 - wide;
            // Por cima do acessório; se aí não couber, por baixo.
            float top = p.y - ArrowLong - 86;
            if (top < Side + D(102) + 6) top = p.y + 70;
            grips.style.left = Mathf.Clamp(p.x - wide * 0.5f, left, Mathf.Max(left, right));
            grips.style.top = Mathf.Clamp(top, Side + D(102) + 6, ui.layout.height - BarHigh - 90);
        }

        void DrawPulls(Painter2D g)
        {
            (g.lineCap, g.lineJoin) = (LineCap.Round, LineJoin.Round);
            void Line(Vector2 a, Vector2 b, float w, Color c) { (g.lineWidth, g.strokeColor) = (w, c); g.BeginPath(); g.MoveTo(a); g.LineTo(b); g.Stroke(); }
            void Dots(Vector2 a, Vector2 b, Color c)
            {
                float all = (b - a).magnitude;
                for (float t = 0; t < all && t < 900; t += 10) Line(Vector2.Lerp(a, b, t / all), Vector2.Lerp(a, b, Mathf.Min(1, (t + 5) / all)), 2, c);
            }
            foreach (var p in pulls)
            {
                bool hot = (heldKey ?? hotKey) == p.key;
                Color ink = hot ? Color.Lerp(p.ink, Color.white, 0.4f) : p.ink;
                float w = hot ? 6 : 4;
                if (p.arrow)
                {
                    Vector2 a = p.line[0], b = p.line[1], d = b - a;
                    if (p.tail is Vector2 tail) Dots(a, tail, new Color(ink.r, ink.g, ink.b, p.dead ? 0.3f : 0.7f));
                    if (d.magnitude < 6) continue;
                    if (p.dead) { Dots(a, b, new Color(ink.r, ink.g, ink.b, 0.4f)); continue; }
                    d.Normalize();
                    Vector2 side = new Vector2(-d.y, d.x) * 8, neck = b - d * 14;
                    Line(a, neck, w + 3, Edge);
                    Line(a, neck, w, ink);
                    g.fillColor = ink;
                    g.BeginPath(); g.MoveTo(b); g.LineTo(neck + side); g.LineTo(neck - side); g.ClosePath(); g.Fill();
                }
                else if (p.ring)
                {
                    // O lado de trás vê-se mais apagado.
                    foreach (bool back in new[] { true, false })
                        for (int i = 1; i < p.line.Count; i++)
                            if (p.back[i] == back) Line(p.line[i - 1], p.line[i], w, back ? new Color(ink.r, ink.g, ink.b, 0.38f) : ink);
                    Knot(p.tip, 10, ink);
                }
                else
                {
                    Line(p.line[0], p.line[1], w + 2, Edge);
                    Line(p.line[0], p.line[1], w - 1, ink);
                    Dots(p.line[1], p.line[2], ink);
                    float r = hot ? 10 : 8.5f;
                    (g.fillColor, g.strokeColor, g.lineWidth) = (ink, Color.white, 2.5f);
                    g.BeginPath();
                    g.MoveTo(p.tip + new Vector2(-r, -r)); g.LineTo(p.tip + new Vector2(r, -r)); g.LineTo(p.tip + new Vector2(r, r)); g.LineTo(p.tip + new Vector2(-r, r));
                    g.ClosePath(); g.Fill(); g.Stroke();
                }
            }
            void Knot(Vector2 at, float r, Color c)
            {
                (g.fillColor, g.strokeColor, g.lineWidth) = (c, Color.white, 2.5f);
                g.BeginPath(); g.Arc(at, r, 0, 360); g.ClosePath(); g.Fill(); g.Stroke();
            }
        }

        /// <summary>A letra e a cor do eixo, antes do nome do número. Apagado, quando daqui não muda nada.</summary>
        Dial Lettered(Dial d, int axis, bool idle = false)
        {
            var l = H.Say("XYZ"[axis].ToString(), F(26), new Color32(0x14, 0x17, 0x1B, 255));
            (l.style.width, l.style.height, l.style.marginRight, l.style.flexShrink, l.style.unityTextAlign, l.style.backgroundColor) = (19, 19, 7, 0, TextAnchor.MiddleCenter, AxisInk[axis]);
            H.Round(l, 4);
            d.Insert(0, l);
            if (idle) (d.style.opacity, d.label.tooltip) = (0.5f, "Deste lado a ponta entra ao longo deste eixo: quem manda é a fundura");
            return d;
        }

        /// <summary>Para os ensaios: onde está no ecrã a ponta de uma pega, e o meio do acessório.</summary>
        internal Vector2? PullAt(string key)
        {
            if (key == null) return game.rig.cam.WorldToScreenPoint(WorkPoint());
            if (pulls.Find(p => p.key == key) is not { dead: false } x) return null;
            return new Vector2(x.tip.x / ui.layout.width * Screen.width, (1 - x.tip.y / ui.layout.height) * Screen.height);
        }

        /// <summary>Para os ensaios: as duas peças, e onde se vê a de cima.</summary>
        internal (PartShape a, PartShape b) PairNow => (first, joint.second);
        internal Vector2 PairOnScreen => game.rig.cam.WorldToScreenPoint(Stage + offcut.t.localPosition);
        /// <summary>A peça de cima está no sítio que as contas dão, e estas são as mesmas que se fariam de novo.</summary>
        internal bool PairSettled
        {
            get
            {
                var again = Joint.Make(first, second, Draft.steps[0]);
                return !gliding && (joinHandle - joiner.RestAt(Apart)).magnitude < 1e-3f && (again.at - joint.at).magnitude < 1e-5f && again.problem == joint.problem && Mathf.Abs(again.contact - joint.contact) < 0.01f;
            }
        }
        internal void PutPair(float a, float b) { (Draft.steps[0].shiftA, Draft.steps[0].shiftB) = (a, b); Changed(true); }

        /// <summary>Para que lado se puxa uma pega, no ecrã.</summary>
        internal Vector2 PullWay(string key) => pulls.Find(p => p.key == key) is { } x && (x.tip - x.line[0]).magnitude > 1 ? Vector2.Scale(x.tip - x.line[0], new Vector2(1, -1)).normalized : Vector2.right;
    }
}
