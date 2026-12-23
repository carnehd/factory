using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Desenhar em cima da peça o caminho da fresa. Um clique na face marca um ponto, arrastar desenha à mão, puxar um ponto muda-o
    /// e o botão direito apaga-o. Os pontos encostam aos cantos, às arestas e a uma grelha de 5 cm; com Shift ficam onde se larga.
    /// </summary>
    public sealed partial class Workshop
    {
        const float DrawGrid = 0.05f, Near = 0.035f;

        VisualElement trace;
        readonly List<VisualElement> dots = new List<VisualElement>();
        int dragDot = -1;
        /// <summary>O próximo ponto começa uma linha nova.</summary>
        bool fresh;
        /// <summary>O botão do rato desceu com o desenho ativo; penOn: em cima da face, onde arrastar desenha.</summary>
        bool penDown, penOn;
        Vector2 penFrom;
        List<Vector2> ink;
        Vector2? aim;
        long drawCost;

        PartShape faceOf;
        (float, float) faceSide;
        Mill.Frame face;
        List<(Vector2 a, Vector2 b)> rim;

        /// <summary>O passo de fresa que se está a desenhar, ou null.</summary>
        ToolStep Drawn
        {
            get
            {
                if (Testing || Draft == null || Draft.IsAssembler || Selected < 0 || Selected >= Draft.steps.Count || Selected >= chain.Count) return null;
                var s = Draft.steps[Selected];
                return s.type == ToolType.Fresa && s.path == MillPath.Desenho ? s : null;
            }
        }

        void Face(ToolStep s)
        {
            var input = chain[Selected].input;
            if (input == faceOf && faceSide == (s.tilt, s.yaw)) return;
            (faceOf, faceSide) = (input, (s.tilt, s.yaw));
            face = Mill.FrameOf(input, s);
            rim = Mill.Edges(input, face);
        }

        Vector2 Half => new Vector2(face.eu, face.ew);

        Vector3 FaceWorld(Vector2 q) => Stage + ToolVisual.Center(faceOf) + face.At(q, face.top) * S;

        Vector2 FacePanel(Vector2 q) => RuntimePanelUtils.CameraTransformWorldToPanel(ui.panel, FaceWorld(q), game.rig.cam);

        /// <summary>Sítio do ecrã (em píxeis, a contar de baixo) de um ponto da face, de -1 a 1. Para os ensaios.</summary>
        public Vector2 DrawSpot(Vector2 part)
        {
            Face(Drawn);
            return game.rig.cam.WorldToScreenPoint(FaceWorld(Vector2.Scale(part, Half)));
        }

        /// <summary>Ponto da face debaixo do rato. Fora da peça só conta se o rato não estiver em cima de outro lado dela.</summary>
        bool Hit(Vector2 panelPos, out Vector2 q, out bool onPiece)
        {
            q = default;
            onPiece = false;
            var ray = PanelRay(panelPos);
            Vector3 zero = FaceWorld(Vector2.zero);
            if (Vector3.Dot(ray.direction, face.n) > -0.06f || !new Plane(face.n, zero).Raycast(ray, out float d)) return false;
            Vector3 v = (ray.GetPoint(d) - zero) / S;
            q = new Vector2(Vector3.Dot(v, face.u), Vector3.Dot(v, face.w));
            if (Mathf.Abs(q.x) <= face.eu + 0.02f && Mathf.Abs(q.y) <= face.ew + 0.02f) return onPiece = true;
            if (Mathf.Abs(q.x) > face.eu * MillDrawing.Beyond || Mathf.Abs(q.y) > face.ew * MillDrawing.Beyond) return false;
            return !new Bounds(Stage + ToolVisual.Center(faceOf), faceOf.size * S).IntersectRay(ray);
        }

        /// <summary>Encosta aos cantos e pontos, depois às arestas, e por fim à grelha.</summary>
        Vector2 Settle(ToolStep s, Vector2 q, bool free, int skip = -1)
        {
            if (free) return Fence(q);
            float best = Near;
            Vector2 at = q;
            void Try(Vector2 p) { float d = Vector2.Distance(p, q); if (d < best) (best, at) = (d, p); }
            for (int i = 0; i < s.pts.Count; i++) if (i != skip) Try(Vector2.Scale(s.pts[i], Half));
            foreach (var (a, b) in rim) { Try(a); Try(b); if (Vector2.Distance(a, b) > 0.15f) Try((a + b) / 2); }
            Try(Vector2.zero);
            if (best < Near) return at;
            var g = new Vector2(Snap(q.x, DrawGrid), Snap(q.y, DrawGrid));
            foreach (var (a, b) in rim)
            {
                var d = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(g - a, d) / d.sqrMagnitude), was = Mathf.Clamp01(Vector2.Dot(q - a, d) / d.sqrMagnitude);
                float off = Vector2.Distance(q, a + d * was);
                if (off < best) (best, at) = (off, a + d * t);
            }
            return best < Near ? at : Fence(g);
        }

        Vector2 Fence(Vector2 q) => new Vector2(Mathf.Clamp(q.x, -face.eu * MillDrawing.Beyond, face.eu * MillDrawing.Beyond), Mathf.Clamp(q.y, -face.ew * MillDrawing.Beyond, face.ew * MillDrawing.Beyond));

        Vector3 Part(Vector2 q, bool starts) => new Vector3(q.x / Mathf.Max(0.01f, face.eu), q.y / Mathf.Max(0.01f, face.ew), starts ? 1 : 0);

        bool LastClosed(ToolStep s)
        {
            if (s.pts.Count == 0) return true;
            var (a, b) = MillDrawing.LineOf(s.pts, s.pts.Count - 1);
            return MillDrawing.Closed(s.pts, a, b);
        }

        bool Room(ToolStep s, int more = 1)
        {
            if (s.pts.Count + more <= MillDrawing.MaxPoints) return true;
            game.hud.Toast($"Este desenho já tem {MillDrawing.MaxPoints} pontos. Junta outro passo de Fresa para continuar.", true);
            return false;
        }

        void AddPoint(ToolStep s, Vector2 q)
        {
            if (!Room(s)) return;
            bool start = fresh || LastClosed(s);
            var p = Part(q, start);
            if (!start && Vector2.Distance(Vector2.Scale(s.pts[s.pts.Count - 1], Half), q) < 5e-3f) return;
            fresh = false;
            Do(() => s.pts.Add(p));
        }

        /// <summary>Liga o fim da última linha ao início dela.</summary>
        void CloseLine(ToolStep s)
        {
            if (s.pts.Count == 0 || LastClosed(s)) return;
            var (a, b) = MillDrawing.LineOf(s.pts, s.pts.Count - 1);
            if (b - a < 2) { game.hud.Toast("Marca pelo menos três pontos para fechar a linha.", true); return; }
            if (Room(s)) Do(() => s.pts.Add(new Vector3(s.pts[a].x, s.pts[a].y, 0)));
        }

        void RemovePoint(ToolStep s, int i)
        {
            Do(() =>
            {
                var (a, b) = MillDrawing.LineOf(s.pts, i);
                // Sem o primeiro ponto, uma linha fechada passa a fechar no seguinte.
                if (i == a && MillDrawing.Closed(s.pts, a, b)) s.pts[b] = new Vector3(s.pts[a + 1].x, s.pts[a + 1].y, 0);
                if (i == a && b > a) s.pts[a + 1] = new Vector3(s.pts[a + 1].x, s.pts[a + 1].y, 1);
                bool closed = MillDrawing.Closed(s.pts, a, b);
                s.pts.RemoveAt(i);
                // Um triângulo fechado sem um dos pontos é só uma linha.
                if (closed && b - 1 - a < 3 && b - 1 > a) s.pts.RemoveAt(b - 1);
            });
        }

        /// <summary>O rato no desenho. Devolve true quando está a desenhar, para a vista não rodar.</summary>
        bool TickDraw(Mouse mouse, bool pointerFree)
        {
            var s = Drawn;
            if (s == null || mouse == null) { penDown = false; ink = null; aim = null; return false; }
            Face(s);
            var m = mouse.position.ReadValue();
            var at = RuntimePanelUtils.ScreenToPanel(ui.panel, new Vector2(m.x, Screen.height - m.y));
            bool free = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            bool hit = Hit(at, out var q, out bool onPiece);
            aim = pointerFree && hit && !mouse.leftButton.isPressed ? Settle(s, q, free) : (Vector2?)null;
            if (mouse.leftButton.wasPressedThisFrame && pointerFree)
            {
                (penDown, penOn, penFrom, ink) = (true, hit && onPiece, at, null);
                return penOn;
            }
            if (!penDown) return false;
            bool moved = Vector2.Distance(at, penFrom) > 7;
            if (mouse.leftButton.isPressed)
            {
                if (!penOn) { if (moved) penDown = false; return false; }
                if (ink == null && !moved) return true;
                if (ink == null)
                {
                    Hit(penFrom, out var first, out _);
                    ink = new List<Vector2> { Settle(s, first, free) };
                }
                if (hit && Vector2.Distance(ink[ink.Count - 1], q) > 0.006f) ink.Add(Fence(q));
                return true;
            }
            penDown = false;
            if (ink != null) { EndInk(s, free); return true; }
            if (Hit(penFrom, out q, out _)) AddPoint(s, Settle(s, q, free));
            return true;
        }

        void EndInk(ToolStep s, bool free)
        {
            var line = ink;
            ink = null;
            if (line.Count < 2) return;
            line[line.Count - 1] = Settle(s, line[line.Count - 1], free);
            // Acabar onde se começou fecha a linha.
            bool closed = line.Count > 8 && Vector2.Distance(line[0], line[line.Count - 1]) < 0.06f;
            if (closed) line[line.Count - 1] = line[0];
            int left = MillDrawing.MaxPoints - s.pts.Count;
            if (left < 4) { Room(s, 4); return; }
            line = MillDrawing.Simplify(line, Mathf.Min(left, 40));
            // Continua a linha anterior quando pega no fim dela.
            bool joins = !fresh && !LastClosed(s) && Vector2.Distance(Vector2.Scale(s.pts[s.pts.Count - 1], Half), line[0]) < 5e-3f;
            fresh = false;
            Do(() => { for (int i = joins ? 1 : 0; i < line.Count; i++) s.pts.Add(Part(line[i], i == 0)); });
        }

        // ---------- O que se vê ----------

        void BuildTrace()
        {
            trace = new VisualElement { pickingMode = PickingMode.Ignore, name = "ws-trace" };
            trace.AddToClassList("ws-trace");
            trace.generateVisualContent += DrawTrace;
            handles.Insert(0, trace);
        }

        VisualElement Dot(int i)
        {
            var d = Ui.Box("ws-point");
            d.name = "ws-point-" + i;
            d.tooltip = "Arrasta para mudar. Botão direito apaga. Clicar no primeiro fecha a linha";
            bool moved = false;
            Vector2 from = default;
            d.RegisterCallback<PointerDownEvent>(e =>
            {
                e.StopPropagation();
                var s = Drawn;
                if (s == null || i >= s.pts.Count) return;
                if (e.button == 1) { RemovePoint(s, i); return; }
                if (e.button != 0) return;
                (moved, from, dragDot) = (false, e.position, i);
                d.CapturePointer(e.pointerId);
            });
            d.RegisterCallback<PointerMoveEvent>(e =>
            {
                var s = Drawn;
                if (s == null || !d.HasPointerCapture(e.pointerId) || i >= s.pts.Count) return;
                if (!moved && Vector2.Distance(e.position, from) < 5) return;
                if (!moved) Mark();
                moved = true;
                if (!Hit(e.position, out var q, out _) && q == default) return;
                var (a, b) = MillDrawing.LineOf(s.pts, i);
                bool closed = MillDrawing.Closed(s.pts, a, b);
                q = Settle(s, q, e.shiftKey, i);
                var p = Part(q, false);
                s.pts[i] = new Vector3(p.x, p.y, s.pts[i].z);
                if (closed && i == a) s.pts[b] = new Vector3(p.x, p.y, 0);
                // Um desenho pesado só se recalcula ao largar.
                if (drawCost < 45)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    Changed(false);
                    drawCost = watch.ElapsedMilliseconds;
                }
                Say(e.position, $"{q.x * 100:0} · {q.y * 100:0} cm");
            });
            d.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!d.HasPointerCapture(e.pointerId)) return;
                d.ReleasePointer(e.pointerId);
                dragDot = -1;
                drawCost = 0;
                says.style.display = DisplayStyle.None;
                var s = Drawn;
                if (moved) Changed(true);
                else if (s != null && !fresh && i < s.pts.Count && !LastClosed(s) && i == MillDrawing.LineOf(s.pts, s.pts.Count - 1).first) CloseLine(s);
            });
            handles.Add(d);
            return d;
        }

        /// <summary>Mostra os pontos e a linha do passo que se está a desenhar.</summary>
        void PlaceDots()
        {
            var s = Drawn;
            trace.style.display = s == null ? DisplayStyle.None : DisplayStyle.Flex;
            int n = s?.pts.Count ?? 0;
            while (dots.Count < n) dots.Add(Dot(dots.Count));
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = i < n;
                if (on)
                {
                    var (a, b) = MillDrawing.LineOf(s.pts, i);
                    // O último de uma linha fechada é o mesmo que o primeiro.
                    on = i == a || i != b || !MillDrawing.Closed(s.pts, a, b);
                    dots[i].EnableInClassList("first", i == a);
                }
                dots[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (on) PutAt(dots[i], FaceWorld(Vector2.Scale(s.pts[i], Half)));
            }
            if (s != null) trace.MarkDirtyRepaint();
        }

        void DrawTrace(MeshGenerationContext c)
        {
            var s = Drawn;
            if (s == null || faceOf == null) return;
            var g = c.painter2D;
            g.lineCap = LineCap.Round;
            g.lineJoin = LineJoin.Round;
            void Path(List<Vector2> pts, bool closed, Color color, float width)
            {
                if (pts.Count < 2) return;
                g.strokeColor = color;
                g.lineWidth = width;
                g.BeginPath();
                g.MoveTo(FacePanel(pts[0]));
                for (int i = 1; i < pts.Count; i++) g.LineTo(FacePanel(pts[i]));
                if (closed) g.ClosePath();
                g.Stroke();
            }
            var dark = new Color(0.05f, 0.08f, 0.12f, 0.65f);
            var yellow = new Color(1, 0.76f, 0.14f);
            // A face onde se desenha.
            foreach (var (a, b) in rim) Path(new List<Vector2> { a, b }, false, new Color(1, 1, 1, 0.55f), 1.5f);
            var show = s.Clone();
            show.mill = MillMode.Rasgo;
            foreach (var l in MillDrawing.Strokes(show, Half)) { Path(l.pts, l.closed, dark, 6); Path(l.pts, l.closed, yellow, 3); }
            if (ink != null) { Path(ink, false, dark, 6); Path(ink, false, yellow, 3); }
            if (!(aim is Vector2 q)) return;
            // Onde o próximo clique marca, e a linha que vai fazer.
            if (!fresh && !LastClosed(s)) Path(new List<Vector2> { Vector2.Scale(s.pts[s.pts.Count - 1], Half), q }, false, new Color(1, 0.76f, 0.14f, 0.45f), 2);
            g.strokeColor = Color.white;
            g.lineWidth = 2;
            g.BeginPath();
            g.Arc(FacePanel(q), 6, 0, 360);
            g.Stroke();
        }

        /// <summary>Roda a vista para o lado que se vai desenhar.</summary>
        void LookAtFace(ToolStep s)
        {
            if (s.path != MillPath.Desenho) return;
            Vector3 n = s.Direction;
            if (n.y > 0.7f) game.rig.FaceWorkshop(-34, 52);
            // Do lado do braço vê-se de esguelha, para ele não tapar a face.
            else if (n.x < -0.7f) game.rig.FaceWorkshop(38, 34);
            else if (n.x > 0.7f) game.rig.FaceWorkshop(-68, 18);
            else if (n.z > 0.7f) game.rig.FaceWorkshop(196, 18);
            else game.rig.FaceWorkshop(-14, 18);
        }

        /// <summary>Passa o desenho para o lado contrário da peça, no mesmo sítio visto através dela.</summary>
        void NearSide(ToolStep s)
        {
            var input = chain[Selected].input;
            var from = Mill.FrameOf(input, s);
            s.yaw = Mathf.Repeat(s.yaw + 180, 360);
            var to = Mill.FrameOf(input, s);
            for (int i = 0; i < s.pts.Count; i++)
            {
                Vector3 p = from.u * (s.pts[i].x * from.eu) + from.w * (s.pts[i].y * from.ew);
                s.pts[i] = new Vector3(Vector3.Dot(p, to.u) / to.eu, Vector3.Dot(p, to.w) / to.ew, s.pts[i].z);
            }
        }

        /// <summary>Opções do desenho, na faixa de baixo.</summary>
        void DrawOptions(ToolStep s)
        {
            var line = Family(optMiddle, "Traço");
            line.AddToClassList("ws-lines");
            Option(line, null, "Reto", !s.curved, () => Do(() => s.curved = false), "Liga os pontos com linhas retas");
            Option(line, null, "Curvo", s.curved, () => Do(() => s.curved = true), "Passa pelos pontos com uma curva");
            Option(line, null, "Nova linha", fresh, () => { fresh = !fresh; BuildPanels(); }, "O próximo ponto começa outra linha: a ponta levanta e vai até lá");
            Option(line, null, "Fechar", false, () => CloseLine(s), "Liga o último ponto ao primeiro");
            Option(line, null, "Limpar", false, () => { if (s.pts.Count > 0) Do(() => s.pts.Clear()); }, "Apaga o desenho todo");
        }
    }
}
