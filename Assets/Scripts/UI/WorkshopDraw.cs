using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using H = Factory.Hud;

namespace Factory
{
    /// <summary>
    /// O ecrã de desenho da fresa: o pedido à esquerda e a peça à direita, do mesmo lado e à mesma escala. Desenha-se livre em cima da peça,
    /// sem nada que puxe os pontos nem corrija o traço; só com Shift é que encostam à grelha de 5 cm.
    /// Folha em Conceitos/ux/folha-desenho.md.
    /// </summary>
    public sealed partial class Workshop
    {
        const float DrawGrid = 0.05f;
        /// <summary>Quanto um traço à mão pode mudar ao largar o rato: 3 mm.</summary>
        const float InkSlack = 0.003f;
        /// <summary>Em pontos do ecrã: apanhar um ponto, continuar a linha anterior, fechar o traço no início dele.</summary>
        const float GrabNear = 9, JoinNear = 10, CloseNear = 14;
        const float TitleHigh = 38, RuleWide = 30, RuleHigh = 24;

        VisualElement sketch, skOptions, skStep, skMine, skOrderBar, skFill;
        Label skName, skShare, skFoot;
        Knob skUndo, skRedo, skStraight, skAll, skRule;
        /// <summary>O que cada coluna de opções tem de largo por dentro.</summary>
        const float SideWide = 204, LeftRoom = SideWide - 10;
        FaceView skOrderView, skPieceView;
        VisualElement skOrderLines, skPieceLines;
        readonly List<Label> skOrderMarks = new List<Label>(), skPieceMarks = new List<Label>();
        /// <summary>O ecrã de desenho está aberto.</summary>
        public bool Sketching { get; private set; }

        /// <summary>O próximo ponto começa uma linha nova.</summary>
        bool fresh;
        PartShape faceOf;
        (float, float) faceSide;
        Mill.Frame face;
        /// <summary>Os eixos do ecrã, na peça.</summary>
        Vector3 faceRight, faceUp;
        Quaternion faceTurn;

        /// <summary>O que o pedido quer deste lado, escolhido ao abrir, para não saltar a meio do desenho.</summary>
        PartShape goal;
        /// <summary>Quanto o pedido está rodado: à volta da face e deitado para trás.</summary>
        Vector2 orbit;
        float zoom = 1, reach;
        Vector2 middle;
        bool rule;
        /// <summary>Passos de voltar atrás que já havia ao abrir: daqui para trás não se volta neste ecrã.</summary>
        int undoFrom;

        // O rato
        List<Vector2> ink;
        Vector2? penAt, orderAt;
        Vector2 penFrom, penStart, panFrom, panLook, orbitFrom, orbitWas;
        int penPointer = -1, overDot = -1, dragDot = -1;
        bool penMoved, panning, turning;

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

        // ---------- Montar ----------

        void BuildSketch(VisualElement root)
        {
            sketch = Ui.Narrow(Ui.Box("workshop", "dk"));
            sketch.name = "sketch";
            sketch.pickingMode = PickingMode.Position;
            (sketch.style.display, sketch.style.backgroundColor, sketch.style.color) = (DisplayStyle.None, new Color(0.13f, 0.155f, 0.185f), H.Words);

            var top = Pane("sk-head", H.Panel, D(10));
            H.Place(top, Side, Side, null, null, SideWide, D(84));
            (top.style.flexDirection, top.style.alignItems, top.style.paddingLeft, top.style.paddingRight) = (FlexDirection.Row, Align.Center, D(18), D(8));
            var named = Ui.Box();
            named.style.flexGrow = 1;
            named.Add(skStep = Ui.Box());
            named.Add(H.Say("Desenho", D(40)));
            top.Add(named);
            Knob Small(VisualElement to, string id, string icon, string say, Action click)
            {
                var b = Btn(id, icon, null, click, D(62), 0, 0, D(36));
                (b.style.width, b.back, b.tooltip) = (D(58), Color.clear, say);
                to.Add(b.Paint());
                return b;
            }
            skUndo = Small(top, "sk-undo", "undo", "Voltar atrás (Ctrl+Z)", SketchBack);
            skRedo = Small(top, "sk-redo", "redo", "Refazer (Ctrl+Y)", () => Back(redo, undo));
            sketch.Add(top);
            sketch.Add(skOptions = new VisualElement { name = "sk-options" });
            H.Place(skOptions, Side, D(120), null, null, SideWide);
            var done = Btn("sk-done", "check", "Pronto", EndSketch, D(92), 0, D(43), D(44));
            (done.back, done.over, done.ink, done.tooltip) = (H.Gold, H.GoldOver, H.Panel, "Volta à Oficina, com o passo feito (Esc)");
            H.Place(done.Paint(), Side, null, null, Side, SideWide);
            sketch.Add(done);

            var pair = Row("sk-pair");
            H.Place(pair, Side * 2 + SideWide, Side, Side, Side);
            (pair.style.alignItems, pair.style.justifyContent) = (Align.Stretch, Justify.SpaceBetween);
            sketch.Add(pair);
            VisualElement Half(FaceView v, string id, out VisualElement lines, out VisualElement title, List<Label> marks)
            {
                var box = Pane(id, H.Panel, D(10));
                (box.style.width, box.style.overflow) = (Length.Percent(49.2f), Overflow.Hidden);
                box.Add(v.view);
                lines = Ui.Box("sk-lines");
                box.Add(lines);
                for (int i = 0; i < 56; i++) { var l = Ui.Text("", "sk-mark"); l.style.fontSize = H.Least; l.style.display = DisplayStyle.None; marks.Add(l); lines.Add(l); }
                title = Row();
                H.Place(title, 0, 0, 0, null, null, TitleHigh);
                (title.style.paddingLeft, title.style.paddingRight, title.style.backgroundColor) = (D(22), D(14), H.Glassy);
                box.Add(title);
                pair.Add(box);
                return box;
            }
            Knob Word(VisualElement to, string id, string icon, string name, string say, Action click)
            {
                var b = Btn(id, icon, name, click, D(54), D(16), D(28), D(28));
                (b.tooltip, b.style.marginLeft) = (say, D(10));
                to.Add(b);
                return b;
            }
            static Label Named(string id, Label l) { l.name = id; return l; }
            skOrderView = new FaceView("sk-order-view", "Pedido, para desenhar");
            Half(skOrderView, "sk-order", out skOrderLines, out var left, skOrderMarks);
            left.Add(H.Say("Pedido", D(40)));
            left.Add(skName = Named("sk-order-name", H.Cut(H.Say("", D(30), H.Faint))));
            (skName.style.flexGrow, skName.style.flexShrink, skName.style.marginLeft) = (1, 1, D(16));
            skStraight = Word(left, "sk-straight", "holeT", "De cima", "Volta a pôr o pedido direito", () => { orbit = default; ShowBars(); });
            skOrderBar = Row();
            (skOrderBar.style.marginLeft, skOrderBar.style.marginRight) = (D(16), D(8));
            skOrderBar.pickingMode = PickingMode.Position;
            skOrderBar.tooltip = "O quanto a peça toda já é igual ao pedido, como na Oficina";
            var track = Ui.Box();
            (track.style.width, track.style.height, track.style.backgroundColor, track.style.overflow) = (D(96), D(14), H.Edge, Overflow.Hidden);
            H.Round(track, D(4));
            track.Add(skFill = Ui.Box());
            H.Place(skFill, 0, 0, null, 0);
            var limit = Ui.Box();
            H.Place(limit, null, 0, null, 0, 2);
            (limit.style.left, limit.style.backgroundColor) = (Length.Percent(Order.MinSimilarity * 100), Color.white);
            track.Add(limit);
            skOrderBar.Add(track);
            skOrderBar.Add(skShare = Named("sk-share", H.Say("–", D(36))));
            (skShare.style.minWidth, skShare.style.marginLeft, skShare.style.unityTextAlign) = (D(74), D(12), TextAnchor.MiddleRight);
            left.Add(skOrderBar);

            skPieceView = new FaceView("sk-piece-view", "Peça, para desenhar");
            skMine = Half(skPieceView, "sk-piece", out skPieceLines, out var right, skPieceMarks);
            var mine = H.Say("A tua peça", D(40));
            mine.style.flexGrow = 1;
            right.Add(mine);
            skAll = Word(right, "sk-all", "min", "Ver toda", "Volta a ver as duas inteiras", () => { (zoom, middle) = (1, default); ShowBars(); });
            skRule = Word(right, "sk-rule", "ruler", "Régua", "Mostra centímetros nos dois lados (R)", () => { rule = !rule; ShowBars(); });
            skMine.Add(skFoot = Named("sk-foot", H.Say("", D(29), H.Faint)));
            H.Place(skFoot, 0, null, 0, 8);
            skFoot.style.unityTextAlign = TextAnchor.MiddleCenter;

            skOrderLines.generateVisualContent += c => { if (Sketching && rule && orbit == default) Rules(c.painter2D, skOrderView.Size, orderAt); };
            skPieceLines.generateVisualContent += DrawLines;
            OrderMouse(skOrderView.view);
            PieceMouse(skPieceView.view);
            root.Insert(1, sketch);
        }

        // ---------- Abrir e fechar ----------

        /// <summary>Abre o ecrã no passo escolhido, se for um desenho da fresa.</summary>
        public void OpenSketch()
        {
            if (Sketching || !(Drawn is ToolStep s)) return;
            Sketching = true;
            (undoFrom, fresh, ink, orbit, zoom, middle, penAt, orderAt, shownCut, cutting, again) = (undo.Count, false, null, default, 1, default, null, null, null, null, false);
            pop = Pop.None;
            goal = Goal(out string name);
            skName.text = name;
            ui.style.display = DisplayStyle.None;
            sketch.style.display = DisplayStyle.Flex;
            skOrderView.Studio();
            skPieceView.Studio();
            Face(s);
            skOrderView.Piece(goal, Vector3.zero);
            var r = chain[Selected].result;
            shownCut = new Cut { step = s, input = chain[Selected].input, first = r, like = -1 };
            ShowCut();
            BuildSketchOptions();
            Recut();
        }

        /// <summary>O que o pedido quer: a peça que se tem em grande na Oficina, ou a mais parecida com a que se está a fazer.</summary>
        PartShape Goal(out string name)
        {
            var o = game.orders.Current;
            if (looking >= 0 && looking < Wanted(o).Count && o.project == null && (o.stages == null || looking > 0)) { var w = Wanted(o)[looking]; name = w.name; return w.shape; }
            var now = Draft.steps.Count > 0 ? chain[chain.Count - 1].result.main : TestPiece();
            if (o.stages != null)
            {
                string best = name = Lantern.Closest(o, now, false).name;
                int i = Array.IndexOf(o.partNames, best);
                if (i >= 0) return o.parts[i];
            }
            else if (o.parts != null)
            {
                int near = now.Similarity(o.parts[0]) >= now.Similarity(o.parts[1]) ? 0 : 1;
                name = o.partNames[near];
                return o.parts[near];
            }
            name = o.title;
            return o.target;
        }

        /// <summary>Pronto: volta à Oficina com o passo feito.</summary>
        void EndSketch()
        {
            if (!Sketching) return;
            HideSketch();
            ui.style.display = DisplayStyle.Flex;
            if (Drawn is ToolStep s) LookAtFace(s);
            Changed(true);
        }

        void HideSketch()
        {
            if (!Sketching) return;
            // O que já se cortou aqui serve para a Oficina: não se faz outra vez.
            try { cutting?.work?.Wait(); } catch (AggregateException) { }
            Harvest(cutting);
            Harvest(shownCut);
            Sketching = false;
            (cutting, shownCut, ink, penAt, orderAt, dragDot, overDot) = (null, null, null, null, null, -1, -1);
            sketch.style.display = DisplayStyle.None;
            skOrderView.Hide();
            skPieceView.Hide();
            UnityEngine.Cursor.visible = true;
        }

        void SketchBack() { if (undo.Count > undoFrom) Back(undo, redo); }

        // ---------- Cortar, fora do ciclo do jogo ----------

        sealed class Cut
        {
            public ToolStep step;
            public PartShape input, goal;
            public List<ToolStep> rest;
            public StepResult first;
            public List<(PartShape input, string key, StepResult result)> made = new List<(PartShape, string, StepResult)>();
            public float like = -1;
            public volatile bool cut, done, stop;
            public bool seen;
            public Task work;
        }

        Cut cutting, shownCut;
        /// <summary>Ainda está a cortar o que se desenhou, ou a contar a percentagem.</summary>
        public bool Cutting => cutting != null;
        /// <summary>Volume da peça que está à vista, e passos que se podem desfazer. Para os ensaios.</summary>
        public float SketchVolume => shownCut.first.main.volume;
        public int UndoSteps => undo.Count;
        bool again;
        /// <summary>Passos já cortados no ecrã de desenho, para a Oficina não os repetir ao abrir.</summary>
        readonly Dictionary<(PartShape, string), StepResult> baked = new Dictionary<(PartShape, string), StepResult>();

        void Harvest(Cut c)
        {
            if (c == null) return;
            foreach (var (input, key, result) in c.made) baked[(input, key)] = result;
        }

        /// <summary>Corta outra vez a peça: primeiro este passo, que se vê logo, e depois os seguintes, para a percentagem.</summary>
        void Recut()
        {
            if (cutting != null) { again = true; cutting.stop = true; return; }
            if (!(Drawn is ToolStep s)) return;
            var input = chain[Selected].input;
            Measures.Move(s, input);
            var c = cutting = new Cut { step = s.Clone(), input = input, goal = goal, rest = Draft.steps.GetRange(Selected + 1, Draft.steps.Count - Selected - 1).ConvertAll(x => x.Clone()) };
            c.work = Task.Run(() =>
            {
                try
                {
                    c.first = Processor.Apply(c.input, c.step);
                    c.made.Add((c.input, c.step.Key(), c.first));
                    c.cut = true;
                    var shape = c.first.main;
                    float best = 0;
                    foreach (var t in c.rest)
                    {
                        if (c.stop) return;
                        if (Measures.Missing(t)) Measures.Take(t, shape);
                        var r = Processor.Apply(shape, t);
                        c.made.Add((shape, t.Key(), r));
                        if (r.offcut != null && t.offcut != Offcut.Lixo) best = Mathf.Max(best, r.offcut.Similarity(c.goal));
                        shape = r.main;
                    }
                    if (c.stop) return;
                    if (c.first.offcut != null && c.step.offcut != Offcut.Lixo) best = Mathf.Max(best, c.first.offcut.Similarity(c.goal));
                    c.like = Mathf.Max(best, shape.Similarity(c.goal));
                }
                catch (Exception e) { Debug.LogException(e); if (c.first.main == null) c.first = new StepResult { main = c.input, missed = true }; c.cut = true; }
                finally { c.done = true; }
            });
        }

        void TickCut()
        {
            if (cutting == null) return;
            if (cutting.cut && !cutting.seen)
            {
                cutting.seen = true;
                // A percentagem fica a de antes até a nova estar feita.
                if (cutting.like < 0 && shownCut != null) skShown = shownCut.like >= 0 ? shownCut.like : skShown;
                var was = shownCut;
                shownCut = cutting;
                ShowCut();
                if (was != null && was.first.main != cutting.first.main && was.first.main != chain[Selected].result.main && was.first.main != cutting.input) was.first.main.ReleaseMesh();
            }
            if (!cutting.done) return;
            if (cutting.like >= 0) skShown = cutting.like;
            cutting = null;
            ShowBars();
            if (again) { again = false; Recut(); }
        }
        float skShown;

        void ShowCut()
        {
            var r = shownCut.first;
            // No jato, a peça é o que sai da chapa.
            if (Draft.Nests && r.offcut != null) skPieceView.Piece(r.offcut, r.offcutCenter); else skPieceView.Piece(r.main, r.mainCenter);
            ShowRest();
            skPieceLines.MarkDirtyRepaint();
        }

        /// <summary>No recorte, o que sai vê-se quase transparente enquanto o rato está na peça.</summary>
        void ShowRest()
        {
            if (shownCut == null) return;
            var r = shownCut.first;
            bool on = r.offcut != null && penAt != null;
            skPieceView.Rest(!on ? null : Draft.Nests ? r.main : r.offcut, !on ? default : Draft.Nests ? r.mainCenter : r.offcutCenter, new Color(0.93f, 0.88f, 0.8f, 0.22f));
        }

        // ---------- A face, o ecrã e as contas entre eles ----------

        void Face(ToolStep s)
        {
            var input = chain[Selected].input;
            if (input == faceOf && faceSide == (s.tilt, s.yaw)) return;
            (faceOf, faceSide) = (input, (s.tilt, s.yaw));
            face = Mill.FrameOf(input, s);
            // De cima, o cimo do ecrã é o fundo da máquina. Dos lados, é o cimo da peça.
            faceUp = Mathf.Abs(face.n.y) < 0.9f ? face.w : face.u;
            faceRight = Vector3.Cross(faceUp, -face.n);
            faceTurn = Quaternion.Inverse(Quaternion.LookRotation(-face.n, faceUp));
            float Wide(PartShape p, Vector3 d) { Vector3 e = p.size * 0.5f; return Mathf.Abs(d.x) * e.x + Mathf.Abs(d.y) * e.y + Mathf.Abs(d.z) * e.z; }
            reach = 0;
            foreach (var p in new[] { input, goal }) if (p != null) reach = Mathf.Max(reach, Mathf.Max(Wide(p, faceRight), Wide(p, faceUp)));
            reach *= 1.04f;
        }

        Vector2 Half => new Vector2(face.eu, face.ew);

        /// <summary>Pontos do ecrã por metro: igual nos dois lados.</summary>
        float DrawScale => Mathf.Max(1, Mathf.Min(skPieceView.Size.x, skPieceView.Size.y - 92) / (2 * reach) * zoom);

        /// <summary>Da face para o que se vê, em metros a contar do meio.</summary>
        Vector2 Seen(Vector2 q) { Vector3 v = face.u * q.x + face.w * q.y; return new Vector2(Vector3.Dot(v, faceRight), Vector3.Dot(v, faceUp)); }
        Vector2 Unseen(Vector2 p) { Vector3 v = faceRight * p.x + faceUp * p.y; return new Vector2(Vector3.Dot(v, face.u), Vector3.Dot(v, face.w)); }

        Vector2 OnView(Vector2 seen) { var size = skPieceView.Size; float k = DrawScale; return new Vector2((seen.x - middle.x) * k + size.x / 2, (middle.y - seen.y) * k + size.y / 2); }
        Vector2 FromView(Vector2 at) { var size = skPieceView.Size; float k = DrawScale; return new Vector2((at.x - size.x / 2) / k + middle.x, middle.y - (at.y - size.y / 2) / k); }

        /// <summary>Sítio do ecrã (em píxeis, a contar de baixo) de um ponto da face, de -1 a 1. Para os ensaios.</summary>
        public Vector2 DrawSpot(Vector2 part)
        {
            Face(Drawn);
            Vector2 p = skPieceView.view.LocalToWorld(OnView(Seen(Vector2.Scale(part, Half)))), size = sketch.panel.visualTree.layout.size;
            return new Vector2(p.x / size.x * Screen.width, (1 - p.y / size.y) * Screen.height);
        }

        Vector2 Fence(Vector2 q) => new Vector2(Mathf.Clamp(q.x, -face.eu * MillDrawing.Beyond, face.eu * MillDrawing.Beyond), Mathf.Clamp(q.y, -face.ew * MillDrawing.Beyond, face.ew * MillDrawing.Beyond));

        static bool Shift => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

        /// <summary>Onde o ponto fica: onde se larga. Só com Shift vai para a grelha.</summary>
        Vector2 Settle(Vector2 at, bool grid)
        {
            var q = Unseen(FromView(at));
            return Fence(grid ? new Vector2(Snap(q.x, DrawGrid), Snap(q.y, DrawGrid)) : q);
        }

        Vector3 Part(Vector2 q, bool starts) => new Vector3(q.x / Mathf.Max(0.01f, face.eu), q.y / Mathf.Max(0.01f, face.ew), starts ? 1 : 0);
        Vector2 Spot(ToolStep s, int i) => Vector2.Scale(s.pts[i], Half);

        void Centre()
        {
            float most = reach * (1 - 1 / zoom);
            middle = new Vector2(Mathf.Clamp(middle.x, -most, most), Mathf.Clamp(middle.y, -most, most));
        }

        // ---------- Mudar o desenho ----------

        bool LastClosed(ToolStep s)
        {
            if (s.pts.Count == 0) return true;
            var (a, b) = MillDrawing.LineOf(s.pts, s.pts.Count - 1);
            return MillDrawing.Closed(s.pts, a, b);
        }

        bool Room(ToolStep s, int more = 1)
        {
            int most = MillDrawing.Most(s);
            if (s.pts.Count + more <= most) return true;
            game.hud.Toast($"Este desenho já tem {s.pts.Count} pontos{(most < MillDrawing.MaxPoints ? $", e repetido à volta leva até {most}" : "")}. Junta outro passo de Fresa para continuar.", true);
            return false;
        }

        /// <summary>Uma mudança ao desenho. A partir daqui, uma caixa ou um recorte só cortam as linhas que se fecharem.</summary>
        void Sketch(Action<ToolStep> change)
        {
            Mark();
            var s = Drawn;
            MillDrawing.Shut(s);
            change(s);
            Changed(true);
        }

        void AddPoint(ToolStep s, Vector2 q)
        {
            if (!Room(s)) return;
            bool start = fresh || LastClosed(s);
            if (!start && Vector2.Distance(Spot(s, s.pts.Count - 1), q) < InkSlack) return;
            fresh = false;
            Sketch(x => x.pts.Add(Part(q, start)));
        }

        /// <summary>Liga o fim da última linha ao início dela.</summary>
        void CloseLine(ToolStep s)
        {
            if (s.pts.Count == 0 || LastClosed(s)) return;
            var (a, b) = MillDrawing.LineOf(s.pts, s.pts.Count - 1);
            if (b - a < 2) { game.hud.Toast("Marca pelo menos três pontos para fechar a linha.", true); return; }
            if (Room(s)) Sketch(x => { if (!LastClosed(x)) x.pts.Add(new Vector3(x.pts[a].x, x.pts[a].y, 0)); });
        }

        void RemovePoint(int i) => Sketch(s =>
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

        void EndInk(ToolStep s)
        {
            var line = ink;
            ink = null;
            if (line.Count < 2) return;
            float k = DrawScale;
            // Acabar onde se começou fecha a linha.
            bool closed = line.Count > 8 && Vector2.Distance(line[0], line[line.Count - 1]) < CloseNear / k;
            if (closed) line[line.Count - 1] = line[0];
            int left = MillDrawing.Most(s) - s.pts.Count;
            if (left < 4) { Room(s, 4); return; }
            line = MillDrawing.Simplify(line, left, InkSlack);
            if (closed && line.Count < 4) return;
            // Continua a linha anterior quando pega no fim dela.
            bool joins = !fresh && !LastClosed(s) && Vector2.Distance(Spot(s, s.pts.Count - 1), line[0]) < JoinNear / k;
            fresh = false;
            Sketch(x => { for (int i = joins ? 1 : 0; i < line.Count; i++) x.pts.Add(Part(line[i], i == 0)); });
        }

        int DotAt(ToolStep s, Vector2 at)
        {
            float best = GrabNear;
            int hit = -1;
            for (int i = 0; i < s.pts.Count; i++) { float d = Vector2.Distance(OnView(Seen(Spot(s, i))), at); if (d < best) (best, hit) = (d, i); }
            if (hit < 0) return -1;
            // O último de uma linha fechada é o mesmo que o primeiro.
            var (a, b) = MillDrawing.LineOf(s.pts, hit);
            return hit == b && MillDrawing.Closed(s.pts, a, b) ? a : hit;
        }

        // ---------- O rato ----------

        void PieceMouse(VisualElement v)
        {
            v.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!(Drawn is ToolStep s) || penPointer >= 0) return;
                Vector2 at = e.localPosition;
                if (e.button == 1) { int i = DotAt(s, at); if (i >= 0) RemovePoint(i); return; }
                if (e.button > 2) return;
                penPointer = e.pointerId;
                v.CapturePointer(e.pointerId);
                panning = e.button == 2;
                (panFrom, panLook) = (at, middle);
                if (panning) return;
                (penFrom, penStart, penMoved, dragDot) = (at, Settle(at, Shift), false, DotAt(s, at));
            });
            v.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!(Drawn is ToolStep s)) return;
                Vector2 at = e.localPosition;
                bool came = penAt == null;
                penAt = at;
                if (came) ShowRest();
                skPieceLines.MarkDirtyRepaint();
                if (penPointer != e.pointerId || !v.HasPointerCapture(e.pointerId)) { overDot = DotAt(s, at); return; }
                if (panning) { Pan(at); return; }
                if (!penMoved && Vector2.Distance(at, penFrom) <= 4) return;
                if (dragDot >= 0)
                {
                    if (dragDot >= s.pts.Count) return;
                    if (!penMoved) { Mark(); MillDrawing.Shut(s); }
                    penMoved = true;
                    var (a, b) = MillDrawing.LineOf(s.pts, dragDot);
                    bool closed = MillDrawing.Closed(s.pts, a, b);
                    var p = Part(Settle(at, Shift), false);
                    s.pts[dragDot] = new Vector3(p.x, p.y, s.pts[dragDot].z);
                    if (closed && dragDot == a) s.pts[b] = new Vector3(p.x, p.y, 0);
                    Changed(false);
                    return;
                }
                if (!penMoved) { ink = new List<Vector2> { penStart }; penMoved = true; ShowBars(); }
                var q = Settle(at, false);
                if (Vector2.Distance(q, ink[ink.Count - 1]) > 1.5f / DrawScale) ink.Add(q);
            });
            v.RegisterCallback<PointerUpEvent>(e =>
            {
                if (penPointer != e.pointerId) return;
                penPointer = -1;
                v.ReleasePointer(e.pointerId);
                bool panned = panning;
                panning = false;
                int dot = dragDot;
                dragDot = overDot = -1;
                if (panned || !(Drawn is ToolStep s)) return;
                skPieceLines.MarkDirtyRepaint();
                if (ink != null) { if (Shift) ink[ink.Count - 1] = Settle(e.localPosition, true); EndInk(s); ShowBars(); return; }
                if (penMoved) { Changed(true); return; }
                if (dot < 0) AddPoint(s, penStart);
                else if (!fresh && !LastClosed(s) && dot == MillDrawing.LineOf(s.pts, s.pts.Count - 1).first) CloseLine(s);
            });
            v.RegisterCallback<PointerLeaveEvent>(_ => { if (penPointer >= 0) return; penAt = null; overDot = -1; ShowRest(); skPieceLines.MarkDirtyRepaint(); });
            v.RegisterCallback<PointerCaptureOutEvent>(_ => { if (penPointer < 0) return; penPointer = -1; panning = false; dragDot = -1; ink = null; });
            v.RegisterCallback<WheelEvent>(e => { Zoom(e.localMousePosition, e.delta.y); e.StopPropagation(); });
        }

        void OrderMouse(VisualElement v)
        {
            v.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 1 || e.button > 2 || turning || panning) return;
                v.CapturePointer(e.pointerId);
                panning = e.button == 2;
                turning = !panning;
                (panFrom, panLook, orbitFrom, orbitWas) = (e.localPosition, middle, e.localPosition, orbit);
            });
            v.RegisterCallback<PointerMoveEvent>(e =>
            {
                Vector2 at = e.localPosition;
                orderAt = at;
                skOrderLines.MarkDirtyRepaint();
                if (!v.HasPointerCapture(e.pointerId)) return;
                if (panning) { Pan(at); return; }
                bool was = orbit == default;
                orbit = new Vector2(orbitWas.x + (at.x - orbitFrom.x) * 0.4f, Mathf.Clamp(orbitWas.y + (at.y - orbitFrom.y) * 0.4f, 0, 83));
                if (was != (orbit == default)) ShowBars();
            });
            v.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!v.HasPointerCapture(e.pointerId)) return;
                v.ReleasePointer(e.pointerId);
                // Quase direito, endireita-se.
                if (turning && orbit.y < 7 && Mathf.Abs(Mathf.DeltaAngle(0, orbit.x)) < 7) orbit = default;
                turning = panning = false;
                ShowBars();
            });
            v.RegisterCallback<PointerCaptureOutEvent>(_ => turning = panning = false);
            v.RegisterCallback<PointerLeaveEvent>(_ => { orderAt = null; skOrderLines.MarkDirtyRepaint(); });
            v.RegisterCallback<WheelEvent>(e => { Zoom(e.localMousePosition, e.delta.y); e.StopPropagation(); });
        }

        void Pan(Vector2 at)
        {
            var by = (at - panFrom) / DrawScale;
            middle = panLook + new Vector2(-by.x, by.y);
            Centre();
            Repaint();
        }

        void Zoom(Vector2 at, float turn)
        {
            if (turn == 0) return;
            var under = FromView(at);
            float was = zoom;
            zoom = Mathf.Clamp(zoom * (turn < 0 ? 1.18f : 1 / 1.18f), 1, 6);
            middle = under + (middle - under) * (was / zoom);
            Centre();
            ShowBars();
        }

        void Repaint() { skOrderLines.MarkDirtyRepaint(); skPieceLines.MarkDirtyRepaint(); }

        /// <summary>Em cada imagem, com o ecrã de desenho aberto.</summary>
        void TickSketch()
        {
            foreach (var a in sync) a();
            if (!(Drawn is ToolStep s)) { EndSketch(); return; }
            Face(s);
            TickCut();
            skOrderView.Show(Quaternion.AngleAxis(orbit.y, Vector3.right) * Quaternion.AngleAxis(orbit.x, Vector3.forward) * faceTurn, middle, DrawScale);
            skPieceView.Show(faceTurn, middle, DrawScale);
            UnityEngine.Cursor.visible = penAt == null || panning || !Application.isFocused;
            Marks(skOrderMarks, skOrderView.Size, rule && orbit == default ? orderAt : null, rule && orbit == default);
            Marks(skPieceMarks, skPieceView.Size, rule ? penAt : null, rule);

            if (game.hud.Typing) typedAt = Time.unscaledTime;
            var kb = Keyboard.current;
            if (kb == null || Time.unscaledTime - typedAt < 0.15f) return;
            if (kb.ctrlKey.isPressed) { if (kb[Key.Z].wasPressedThisFrame) SketchBack(); else if (kb[Key.Y].wasPressedThisFrame) Back(redo, undo); }
            else if (kb[Key.R].wasPressedThisFrame) { rule = !rule; ShowBars(); }
            else if (kb[Key.Escape].wasPressedThisFrame) EndSketch();
        }

        // ---------- O que se vê ----------

        /// <summary>As opções da Oficina que mudam o corte, no sítio delas, e por baixo o Traço e as Medidas.</summary>
        void BuildSketchOptions()
        {
            if (!(Drawn is ToolStep s)) return;
            var (l, m, r) = (optLeft, optMiddle, optRight);
            (optLeft, optMiddle, optRight) = (skOptions, skOptions, skOptions);
            skOptions.Clear();
            sync.Clear();
            try { MillOptions(s); } finally { (optLeft, optMiddle, optRight) = (l, m, r); }
            Arrange(skOptions, LeftRoom);
            skStep.Clear();
            skStep.Add(H.Say($"Passo {Selected + 1}: {(Draft.IsGlass ? "jato de água" : s.Marks ? "gravar" : "fresa, " + s.mill.ToString().ToLower().Replace("saliencia", "saliência"))}", D(23), H.Faint));
            ShowBars();
        }

        void ShowBars()
        {
            if (!Sketching || !(Drawn is ToolStep s)) return;
            skUndo.SetEnabled(undo.Count > undoFrom);
            skRedo.SetEnabled(redo.Count > 0);
            bool any = s.pts.Count > 1, serves = any && skShown >= Order.MinSimilarity;
            skShare.text = any && skShown > 0 ? Mathf.FloorToInt(skShown * 100) + "%" : "–";
            skFill.style.width = Length.Percent(any ? skShown * 100 : 0);
            skFill.style.backgroundColor = serves ? Good : H.Gold;
            skShare.style.color = serves ? Good : H.Words;
            skStraight.style.display = orbit == default ? DisplayStyle.None : DisplayStyle.Flex;
            skStraight.label.text = face.n.y > 0.7f ? "De cima" : "Endireitar";
            skAll.style.display = zoom > 1.01f ? DisplayStyle.Flex : DisplayStyle.None;
            skRule.On = rule;
            bool open = !s.Loose && any && !LastClosed(s) && s.shut;
            bool misses = any && ink == null && !open && !Cutting && shownCut != null && shownCut.first.missed;
            skFoot.text = open ? "Fecha a linha para ela cortar" : misses ? "O desenho não chega a tocar na peça" : any || ink != null ? "" : "Arrasta para desenhar, ou clica para pôr pontos";
            skFoot.style.color = open || misses ? H.Gold : H.Faint;
            Repaint();
        }

        /// <summary>O traço do desenho, na lista de opções.</summary>
        void DrawOptions(ToolStep s)
        {
            var line = Family(optMiddle, "Traço", null, 3);
            line.AddToClassList("sk-strokes");
            Option(line, null, "Reto", !s.curved, () => Do(() => s.curved = false), "Liga os pontos com linhas retas");
            Option(line, null, "Curvo", s.curved, () => Do(() => s.curved = true), "Passa pelos pontos com uma curva");
            Option(line, null, "Nova linha", fresh, () => { fresh = !fresh; BuildSketchOptions(); }, "O próximo ponto começa outra linha: a ponta levanta e vai até lá");
            Option(line, null, "Fechar", false, () => CloseLine(s), "Liga o último ponto ao primeiro");
            Option(line, null, "Limpar", false, () => { fresh = false; if (s.pts.Count > 0) Sketch(x => x.pts.Clear()); }, "Apaga o desenho todo");
        }

        static readonly Color Ink = new Color(1, 0.765f, 0.122f), InkUnder = new Color(0.05f, 0.08f, 0.12f, 0.6f);

        void DrawLines(MeshGenerationContext c)
        {
            if (!Sketching || !(Drawn is ToolStep s) || faceOf == null) return;
            var g = c.painter2D;
            g.lineCap = LineCap.Round;
            g.lineJoin = LineJoin.Round;
            SketchMarks(g);
            void Path(List<Vector2> pts, bool closed, Color color, float width, Func<Vector2, Vector2> turn = null)
            {
                if (pts.Count < 2) return;
                g.strokeColor = color;
                g.lineWidth = width;
                g.BeginPath();
                for (int i = 0; i < pts.Count; i++) { var p = OnView(Seen(turn != null ? turn(pts[i]) : pts[i])); if (i == 0) g.MoveTo(p); else g.LineTo(p); }
                if (closed) g.ClosePath();
                g.Stroke();
            }
            // Com o rato fora da peça as linhas saem, para se comparar o corte limpo com o pedido.
            if (penAt is Vector2 at)
            {
                var plain = s.Clone();
                plain.mill = MillMode.Rasgo;
                var lines = MillDrawing.Strokes(plain, Half);
                if (s.Turns && face.n.y > 0.9f)
                    for (int k = 1; k < Mill.Copies(s); k++)
                    {
                        var f = Mill.FrameOf(faceOf, s, k);
                        Vector2 Turned(Vector2 q) { Vector3 v = f.u * q.x + f.w * q.y; return new Vector2(Vector3.Dot(v, face.u), Vector3.Dot(v, face.w)); }
                        foreach (var l in lines) Path(l.pts, l.closed, new Color(Ink.r, Ink.g, Ink.b, 0.35f), 1.5f, Turned);
                    }
                foreach (var l in lines) { Path(l.pts, l.closed, InkUnder, 4.5f); Path(l.pts, l.closed, Ink, 2); }
                if (ink != null) { Path(ink, false, InkUnder, 4.5f); Path(ink, false, Ink, 2); }
                void Round(Vector2 p, float r) { g.BeginPath(); g.Arc(p, r, 0, 360); }
                for (int i = 0; i < s.pts.Count; i++)
                {
                    var (a, b) = MillDrawing.LineOf(s.pts, i);
                    if (i == b && i != a && MillDrawing.Closed(s.pts, a, b)) continue;
                    bool on = i == (dragDot >= 0 ? dragDot : overDot);
                    Round(OnView(Seen(Spot(s, i))), on ? 8 : i == a ? 5 : 3.5f);
                    g.fillColor = on ? new Color(0.886f, 0.443f, 0.114f) : i == a ? new Color(0.184f, 0.49f, 0.82f) : Ink;
                    g.Fill();
                    g.lineWidth = on ? 2.5f : 1.2f;
                    g.strokeColor = on || i == a ? Color.white : new Color(0.05f, 0.08f, 0.12f, 0.7f);
                    g.Stroke();
                }
                if (overDot < 0 && dragDot < 0 && !panning)
                {
                    var q = ink != null ? ink[ink.Count - 1] : Settle(at, Shift);
                    var p = OnView(Seen(q));
                    if (ink == null && !fresh && !LastClosed(s)) Path(new List<Vector2> { Spot(s, s.pts.Count - 1), q }, false, new Color(Ink.r, Ink.g, Ink.b, 0.4f), 2);
                    // O rato é a ponta da fresa, do tamanho verdadeiro.
                    float r = Mathf.Max(3, s.diameter / 2 * DrawScale);
                    foreach (var (color, width) in new[] { (InkUnder, 3f), (Color.white, 1.5f) }) { g.strokeColor = color; g.lineWidth = width; Round(p, r); g.Stroke(); }
                    foreach (var d in new[] { new Vector2(6, 0), new Vector2(0, 6) }) { g.BeginPath(); g.MoveTo(p - d); g.LineTo(p + d); g.Stroke(); }
                }
            }
            if (rule) Rules(g, skPieceView.Size, penAt);
        }

        // ---------- Régua ----------

        float RuleStep => DrawScale > 1600 ? 0.01f : DrawScale > 700 ? 0.02f : 0.05f;

        void Rules(Painter2D g, Vector2 size, Vector2? mouse)
        {
            g.fillColor = new Color(0.078f, 0.106f, 0.141f, 0.85f);
            foreach (var r in new[] { new Rect(0, TitleHigh, size.x, RuleHigh), new Rect(0, TitleHigh + RuleHigh, RuleWide, size.y) })
            {
                g.BeginPath();
                g.MoveTo(r.min);
                g.LineTo(new Vector2(r.xMax, r.y));
                g.LineTo(r.max);
                g.LineTo(new Vector2(r.x, r.yMax));
                g.ClosePath();
                g.Fill();
            }
            void Line(Vector2 a, Vector2 b) { g.BeginPath(); g.MoveTo(a); g.LineTo(b); g.Stroke(); }
            g.strokeColor = new Color(0.765f, 0.816f, 0.863f);
            g.lineWidth = 1;
            float step = RuleStep, low = TitleHigh + RuleHigh;
            int big = step == 0.05f ? 2 : 5;
            for (int i = -75; i <= 75; i++)
            {
                var p = OnView(Vector2.one * (i * step));
                bool tall = i % big == 0;
                if (p.x > RuleWide && p.x < size.x) Line(new Vector2(p.x, low), new Vector2(p.x, low - (tall ? 7 : 4)));
                if (p.y > low && p.y < size.y) Line(new Vector2(RuleWide, p.y), new Vector2(RuleWide - (tall ? 6 : 3), p.y));
            }
            if (!(mouse is Vector2 m)) return;
            g.strokeColor = Ink;
            g.lineWidth = 2;
            Line(new Vector2(m.x, TitleHigh), new Vector2(m.x, low));
            Line(new Vector2(0, m.y), new Vector2(RuleWide, m.y));
        }

        /// <summary>Os números da régua, a contar do meio, e a medida ao pé do rato.</summary>
        void Marks(List<Label> all, Vector2 size, Vector2? mouse, bool on)
        {
            int used = 0;
            void Say(string text, Vector2 at, bool big)
            {
                if (used == all.Count) return;
                var l = all[used++];
                if (l.text != text) l.text = text;
                l.EnableInClassList("big", big);
                l.style.left = at.x;
                l.style.top = at.y;
                l.style.display = DisplayStyle.Flex;
            }
            if (on)
            {
                if (mouse is Vector2 m)
                {
                    var q = FromView(m);
                    Say($"{Mathf.Abs(q.x * 100).ToString("0.0", pt)} · {Mathf.Abs(q.y * 100).ToString("0.0", pt)} cm", new Vector2(m.x + 78 > size.x - 60 ? m.x - 78 : m.x + 78, Mathf.Max(TitleHigh + RuleHigh + 18, m.y - 25)), true);
                }
                float step = RuleStep;
                int big = step == 0.05f ? 2 : 5;
                for (int i = -75 / big; i <= 75 / big; i++)
                {
                    float v = i * big * step;
                    var p = OnView(Vector2.one * v);
                    string text = Mathf.Abs(Mathf.RoundToInt(v * 100)).ToString();
                    if (p.x > RuleWide + 6 && p.x < size.x - 6) Say(text, new Vector2(p.x, TitleHigh + 9), false);
                    if (p.y > TitleHigh + RuleHigh + 6 && p.y < size.y - 6) Say(text, new Vector2(12, p.y), false);
                }
            }
            for (int i = used; i < all.Count; i++) all[i].style.display = DisplayStyle.None;
        }

        // ---------- Na Oficina ----------

        /// <summary>Roda a vista para o lado que se desenhou.</summary>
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
    }
}
