using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// As páginas grandes de uma máquina, pelos desenhos de Documentos/paginas-e-funcionalidades.html: os detalhes, com o que entra e sai,
    /// os passos, a velocidade e o desgaste, e a árvore das melhorias. O X volta à máquina escolhida, com os losangos à volta.
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>A máquina da página aberta, e a que se está a reparar à mão, para a página voltar quando se acaba.</summary>
        Machine paged, serviced;

        void TickServiced()
        {
            if (serviced == null || game.Serving) return;
            var m = serviced;
            serviced = null;
            if (!m.removed && opened == Window.None && !game.Walking) OpenMachine(m, Window.Machine);
        }

        /// <summary>Os Detalhes abertos. Para os ensaios.</summary>
        internal bool Details { get => opened == Window.Machine; set { if (value) OpenMachine(shown as Machine, Window.Machine); else if (opened == Window.Machine) LeaveMachine(); } }

        void OpenMachine(Machine m, Window page)
        {
            if (m == null || m.removed) return;
            sheet = Sheet.None;
            paged = m;
            Open(page);
        }

        void LeaveMachine()
        {
            var m = paged;
            Open(Window.None);
            if (m != null && !m.removed) ShowCard(m);
        }

        string MachineKey() => paged.removed ? "x" : $"{paged.Arm}{string.Join("", paged.levels)}{paged.bp.id}{paged.bp.steps.Count}{paged.Paid}{game.grid.Version}{paged.LastOut(paged.OutCell(0))?.GetHashCode()}";

        /// <summary>Segundos por peça sem parar, com esta melhoria da velocidade. Sem nível, conta também com o desgaste e com o cursor.</summary>
        float CycleOf(Machine m, int level = -1)
        {
            float t = m.bp.CycleTime(Working(m), m.bp.IsGlass ? PairPart.Input(m.bp, game.orders, game.library) : null);
            if (!m.HasArm) return t;
            float pace = level < 0 ? Balance.WearSpeed(Balance.WearState(m.Wear)) * m.Gear : Balance.ImproveSpeed[level];
            return 0.7f + (t - 0.7f - m.ClampSaves(Working(m))) / pace;
        }

        static string Seconds(float s) => s.ToString("0.0", Pt) + " s";

        /// <summary>O estado, numa pastilha com a cor dele.</summary>
        VisualElement Chip(Func<(string kind, string icon, string text)> state) => LiveBox(windowLive, () => { var s = state(); return s.kind + s.text; }, () =>
        {
            var (kind, icon, text) = state();
            Color c = kind == "ok" ? Fine : kind == "no" ? Wrong : Gold;
            var b = Line();
            b.name = "page-state";
            (b.style.height, b.style.paddingLeft, b.style.paddingRight, b.style.color, b.style.backgroundColor, b.style.flexShrink) = (32, 12, 14, c, new Color(c.r, c.g, c.b, 0.2f), 0);
            Round(b, 16);
            b.Add(Mark(icon, 15, 8));
            b.Add(Big(text, 17, c));
            return b;
        });

        // ---------- Detalhes ----------

        void BuildMachine()
        {
            var m = paged;
            if (m.removed) { Open(Window.None); return; }
            var after = Line();
            (after.style.flexShrink, after.style.flexGrow) = (1, 1);
            after.Add(Chip(() => StateOf(m)));
            var why = Live(Say("", 16), () => WhyOf(m));
            why.name = "page-why";
            (why.style.whiteSpace, why.style.marginLeft, why.style.flexShrink, why.style.flexGrow, why.style.flexBasis) = (WhiteSpace.Normal, 14, 1, 1, 0);
            after.Add(why);
            after.Add(LiveBox(windowLive, () => { var f = FixOf(m); return f.id + f.text; }, () =>
            {
                var (id, icon, text, click, _) = FixOf(m);
                // Reparar já tem os botões dele ao lado do desgaste.
                if (id == null || id == "band-repair") return Ui.Box();
                var b = PageButton(id, icon, text, click, Gold, true, 40);
                b.style.marginLeft = 12;
                return b;
            }));
            var body = Page(NameOf(m), null, after);
            // O motivo ocupa o que sobrar do cabeçalho.
            after.parent.Children().First().style.flexShrink = 0;
            foreach (var gap in after.parent.Children()) if (gap != after && gap.childCount == 0 && gap.GetType() == typeof(VisualElement)) gap.style.flexGrow = 0;

            var left = Column(body, 0, false, 12);
            var flow = Line();
            (flow.style.height, flow.style.alignItems) = (196, Align.Stretch);
            left.Add(flow);
            VisualElement Card(string top, List<VisualElement> pics, string name, Func<string> under, string id)
            {
                var c = Ui.Box();
                c.name = id;
                (c.style.width, c.style.flexShrink, c.style.backgroundColor, c.style.alignItems, c.style.justifyContent) = (218, 0, Slab, Align.Center, Justify.SpaceBetween);
                (c.style.paddingTop, c.style.paddingBottom, c.style.paddingLeft, c.style.paddingRight) = (9, 9, 10, 10);
                Round(c, 6);
                c.Add(Say(top, 16, Faint));
                var row = Line();
                foreach (var p in pics) { (p.style.width, p.style.height, p.style.flexGrow) = (pics.Count > 1 ? 88 : 104, 88, 0); row.Add(p); }
                c.Add(row);
                var says = Ui.Box();
                says.style.alignItems = Align.Center;
                var n = Big(name, 18);
                (n.style.whiteSpace, n.style.unityTextAlign) = (WhiteSpace.Normal, TextAnchor.MiddleCenter);
                says.Add(n);
                says.Add(Live(Say("", 16, Faint), under));
                c.Add(says);
                flow.Add(c);
                return c;
            }
            void Next()
            {
                var a = Ui.Box();
                (a.style.width, a.style.flexShrink, a.style.alignItems, a.style.justifyContent, a.style.color) = (30, 0, Align.Center, Justify.Center, Faint);
                a.Add(new Icon("right", 16));
                flow.Add(a);
            }
            // As peças que estão no tapete que chega e no que sai.
            var lines = BeltLinesNow();
            Func<string> On(Vector2Int cell, string none, string some)
            {
                var line = lines.Find(l => l.belts.Exists(b => b.cell == cell))?.belts;
                return () => { int n = line?.Sum(b => b.Pieces.Count()) ?? 0; return line == null ? "Sem tapete" : n == 0 ? none : n + some; };
            }
            var (comes, inName) = ComesIn(m);
            Card("Entra", comes, inName, m.bp.IsPlastic && m.grain != null ? () => $"{m.grain.Stock.ToString("0.#", Pt)} de {m.grain.most} no depósito" : m.bp.IsFurnace ? () => "" : On(m.FeedCell, "Nada à espera", " à espera"), "page-in");
            Next();
            var big = Ui.Box();
            (big.style.flexGrow, big.style.flexShrink, big.style.flexBasis, big.style.backgroundColor, big.style.alignItems, big.style.justifyContent) = (1, 1, 0, Inset, Align.Center, Justify.Center);
            Round(big, 6);
            var pic = Bare(thumbs.Machine(m.bp));
            (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.alignSelf) = (250, 184, 0, Align.Center);
            big.Add(pic);
            flow.Add(big);
            Next();
            var goes = GoesOut(m);
            Card("Sai", new List<VisualElement> { goes == null ? new Icon("box", 60) : Bare(thumbs.Part("sai" + ShapeText.Of(goes), goes)) }, goes == null ? m.bp.IsBooth ? "A mesma peça, pintada" : "As peças juntas" : game.orders.NameFor(goes) ?? "Peça de " + goes.substance.ToString().ToLower(),
                On(m.OutCell(0), "Nada para levar", " no tapete"), "page-out");

            if (m.bp.Shapes)
            {
                var head = Line();
                (head.style.justifyContent, head.style.marginTop, head.style.marginBottom) = (Justify.SpaceBetween, 10, 6);
                head.Add(Big("Passos", 18));
                head.Add(Say($"{m.bp.steps.Count} de {MachineBlueprint.MaxSteps}", 16, Faint));
                left.Add(head);
                var row = Line();
                row.style.marginRight = -4;
                for (int i = 0; i < Mathf.Max(MachineBlueprint.MaxSteps, m.bp.steps.Count); i++)
                {
                    var s = i < m.bp.steps.Count ? m.bp.steps[i] : null;
                    var c = Ui.Box();
                    c.name = "page-step-" + i;
                    (c.style.flexGrow, c.style.flexShrink, c.style.flexBasis, c.style.height, c.style.marginRight, c.style.alignItems, c.style.justifyContent) = (1, 1, 0, 62, 4, Align.Center, Justify.Center);
                    c.style.backgroundColor = s != null ? Slab : new Color(1, 1, 1, 0.03f);
                    Round(c, 4);
                    if (s == null) c.Add(Say((i + 1).ToString(), 16, new Color(1, 1, 1, 0.3f)));
                    else
                    {
                        c.Add(new Icon(ToolIcon(s), 26));
                        var n = Say(s.Marks ? "Gravar" : Tools.Name(s.type), 16);
                        n.style.marginTop = 2;
                        c.Add(n);
                        c.tooltip = $"Passo {i + 1}: {(s.Marks ? "Gravar" : Tools.Name(s.type))}";
                    }
                    row.Add(c);
                }
                left.Add(row);
            }

            var foot = Line();
            (foot.style.marginTop, foot.style.alignItems) = (10, Align.Stretch);
            left.Add(foot);
            if (m.HasArm) foot.Add(SpeedBox(m));
            var spends = Column(foot, 0, true);
            spends.name = "page-spends";
            spends.Add(Say("Consumos por dia", 16, Faint));
            var three = Line();
            (three.style.justifyContent, three.style.marginTop) = (Justify.SpaceBetween, 6);
            void Cost(string name, Func<string> value)
            {
                var c = Ui.Box();
                c.Add(Live(Big("", 20), value));
                c.Add(Say(name, 16, Faint));
                three.Add(c);
            }
            Cost("Luz", () => Ui.Euro(Whole(SpendsOf(m).light)));
            if (m.bp.IsFurnace || m.bp.IsGlass || m.bp.IsPlastic) Cost("Água", () => Ui.Euro(Whole(SpendsOf(m).water)));
            Cost("Manutenção", () => Ui.Euro(Whole(SpendsOf(m).upkeep)));
            Cost("Por peça", () => Each(m, AllOf(m)));
            spends.Add(three);

            var side = Column(body, 344, true);
            side.name = "page-side";
            var two = Line();
            two.style.alignItems = Align.FlexStart;
            var made = Ui.Box();
            made.style.width = 120;
            made.Add(Say("Peças feitas", 16, Faint));
            var many = Live(Big("", 28), () => m.Made.ToString("N0", Pt));
            many.name = "page-made";
            made.Add(many);
            two.Add(made);
            var ask = Ui.Box();
            (ask.style.flexGrow, ask.style.flexShrink, ask.style.flexBasis) = (1, 1, 0);
            ask.Add(Say("Pedido de agora", 16, Faint));
            ask.Add(Live(Big("", 18), () => $"{game.orders.Current.delivered} de {game.orders.Current.quantity}"));
            var bar = Bar(Gold, 7, 0, true);
            bar.style.marginTop = 4;
            windowLive.Add(() => bar[0].style.width = Length.Percent(100f * game.orders.Current.delivered / Mathf.Max(1, game.orders.Current.quantity)));
            ask.Add(bar);
            two.Add(ask);
            side.Add(two);
            if (m.HasArm)
            {
                side.Add(Rule());
                side.Add(WearRows(m, windowLive));
                side.Add(CareButtons(m, windowLive));
            }
            side.Add(Rule());
            Live(Fact(side, "Tempo por peça", ""), () => Seconds(CycleOf(m)));
            if (m.bp.Winds && m.grain != null) Live(Fact(side, "Fio no rolo", ""), () => WireLeft(m));
            var since = Line();
            (since.style.justifyContent, since.style.marginTop, since.style.marginBottom) = (Justify.SpaceBetween, 3, 3);
            since.Add(Live(Say("", 16, Faint), () => m.Running ? "A trabalhar há" : StateOf(m).kind == "no" || m.off ? "Parada há" : "À espera há"));
            since.Add(Live(Big("", 17), () => Ago(m.Since < 0 ? 0 : (game.Steps - m.Since) * Game.SimStep)));
            side.Add(since);
            if (m.HasArm)
            {
                int n = m.levels.Sum() + (m.Extended ? 1 : 0);
                Fact(side, "Melhorias", n == 0 ? "Nenhuma" : n == 1 ? "1 comprada" : n + " compradas");
            }
            Fact(side, "Preço", m.Paid > 0 ? Ui.Euro(m.Paid) : "Grátis");
            if (m.Paid > 0) Live(Fact(side, "Se venderes, recebes", ""), () => Ui.Euro(m.Refund));
            if (!m.HasArm) return;
            var up = PageButton("page-improve", "up", "Melhorar", () => OpenMachine(m, Window.Improve), Slab, true, 40);
            up.style.marginTop = 8;
            side.Add(up);
        }

        static string Ago(float seconds)
        {
            int min = Mathf.FloorToInt(seconds / 60);
            return min < 1 ? "menos de 1 min" : min < 60 ? min + " min" : $"{min / 60} h {min % 60} min";
        }

        /// <summary>Os metros de fio que o rolo da enroladora ainda tem: do fino cabem mais do que do grosso.</summary>
        static string WireLeft(Machine m)
        {
            float full = Winding.Reel / Mathf.Pow(Winding.Gauge(m.bp.steps.Find(s => s.type == ToolType.Enrolar)) / Winding.Gauges[1], 2);
            return $"{m.grain.Stock * full:0} de {full:0} m";
        }

        /// <summary>O que entra na máquina: as imagens e o nome.</summary>
        (List<VisualElement> pics, string name) ComesIn(Machine m)
        {
            VisualElement Of(PartShape s, string key) => Bare(thumbs.Part("entra" + key, s));
            var bp = m.bp;
            if (bp.IsBooth) return (new List<VisualElement> { new Icon("box", 60) }, "Qualquer peça");
            if (bp.IsPlastic) return (new List<VisualElement> { Bare(thumbs.Load(RawKind.Grain)) }, "Sacos de grão");
            if (bp.IsFurnace) return (new List<VisualElement> { Bare(thumbs.Load(RawKind.Sand)) }, "Caixa de areia");
            if (bp.IsAssembler)
            {
                if (bp.pair.Count < 2) return (new List<VisualElement> { new Icon("join", 60) }, "Duas peças");
                return (bp.pair.ConvertAll(p => { var s = p.Flat(game.orders, game.library); return s == null ? new Icon("box", 50) : Of(s, ShapeText.Of(s)); }), MaterialOf(m));
            }
            if (game.library.After(bp) is MachineBlueprint before) return (new List<VisualElement> { PairPart.Input(bp, game.orders, game.library) is PartShape p ? Of(p, ShapeText.Of(p)) : new Icon("box", 60) }, "De «" + before.name + "»");
            if (bp.IsGlass) return (new List<VisualElement> { PairPart.Input(bp, game.orders, game.library) is PartShape g ? Of(g, ShapeText.Of(g)) : new Icon("box", 60) }, "Vidro");
            var kind = new RawKind(bp.rawForm, Working(m));
            var raw = PartShape.Raw(kind);
            return (new List<VisualElement> { Of(raw, ShapeText.Of(raw)) }, Capital(kind.ToString()));
        }

        /// <summary>A peça que sai: a última que fez ou, se ainda não fez nenhuma, a do desenho. Null na cabine, que aceita todas.</summary>
        PartShape GoesOut(Machine m) => m.LastOut(m.OutCell(0)) ?? (m.bp.IsBooth ? null : PairPart.Final(m.bp, game.orders, game.library));

        /// <summary>O desgaste das três peças do braço.</summary>
        static VisualElement WearRows(Machine m, List<Action> live)
        {
            var box = Ui.Box();
            box.name = "about-wear";
            box.Add(Say("Desgaste do braço", 16, Faint));
            string[] names = { "Rolamento", "Motor", "Correia" };
            for (int i = 0; i < names.Length; i++)
            {
                int z = i;
                var r = Line();
                r.style.marginTop = 5;
                var n = Big(names[i], 17);
                (n.style.width, n.style.flexShrink) = (88, 0);
                r.Add(n);
                var bar = Bar(Fine, 8, 0, true);
                (bar.style.flexGrow, bar.style.flexBasis) = (1, 0);
                r.Add(bar);
                var say = Say("", 16);
                (say.style.width, say.style.flexShrink, say.style.unityTextAlign) = (96, 0, TextAnchor.MiddleRight);
                r.Add(say);
                void See()
                {
                    int s = Balance.WearState(m.wear[z]);
                    Color c = s == 3 ? Wrong : s == 2 ? Gold : Fine;
                    (bar[0].style.width, bar[0].style.backgroundColor, say.style.color) = (Length.Percent(Mathf.Max(3, m.wear[z] * 100)), c, s >= 2 ? c : Words);
                    if (say.text != Balance.WearNames[s]) say.text = Balance.WearNames[s];
                }
                See();
                live.Add(See);
                box.Add(r);
            }
            return box;
        }

        /// <summary>Reparar já, pelo preço inteiro, ou à mão, por metade.</summary>
        VisualElement CareButtons(Machine m, List<Action> live)
        {
            var row = Line();
            row.style.marginTop = 10;
            void Do(bool hand, Action act, string tip)
            {
                var b = PageButton(hand ? "about-care-hand" : "about-care-auto", hand ? "pen" : "wrench", "", act, Slab, true, 42);
                (b.style.flexGrow, b.style.flexBasis, b.style.marginLeft, b.style.paddingLeft, b.style.paddingRight, b.tooltip) = (hand ? 1 : 1.3f, 0, hand ? 8 : 0, 6, 6, tip);
                var say = b.Q<Label>();
                void See()
                {
                    var due = ArmCare.Due(m.wear);
                    string name = hand ? "À mão" : "Reparar", now = due.Count > 0 ? $"{name}: {Ui.Euro(ArmCare.Price(due, hand))}" : name;
                    if (say.text != now) say.text = now;
                    if (hand) return;
                    bool main = Balance.WearState(m.Wear) >= 2;
                    b.SetEnabled(due.Count > 0);
                    (b.style.opacity, b.style.backgroundColor, b.style.color) = (due.Count > 0 ? 1 : 0.4f, main ? Gold : Slab, main ? Panel : Words);
                }
                See();
                live.Add(See);
                row.Add(b);
            }
            Do(false, () => { if (!game.CareArm(m)) return; aboutKey = null; if (opened == Window.None) RefreshRing(true); }, "Troca já as peças gastas, pelo preço inteiro");
            Do(true, () => { serviced = opened == Window.Machine ? m : null; if (opened != Window.None) LeaveMachine(); game.StartServing(m); }, "Abre o braço e troca tu as peças, por metade do preço");
            return row;
        }

        /// <summary>O cursor da velocidade: verde onde o desgaste é o normal, amarelo onde é o dobro e vermelho onde é quatro vezes maior.</summary>
        VisualElement SpeedBox(Machine m)
        {
            var box = Ui.Box();
            box.name = "page-speed";
            (box.style.flexGrow, box.style.flexShrink, box.style.flexBasis, box.style.marginRight) = (1, 1, 0, 10);
            (box.style.backgroundColor, box.style.paddingLeft, box.style.paddingRight, box.style.paddingTop, box.style.paddingBottom) = (Inset, 16, 16, 12, 12);
            Round(box, 6);
            var top = Line();
            top.style.justifyContent = Justify.SpaceBetween;
            top.Add(Say("Velocidade", 16, Faint));
            top.Add(Live(Big("", 18), () => PaceOf(m) + " por minuto"));
            box.Add(top);
            var rail = Ui.Box();
            rail.name = "page-drive";
            rail.pickingMode = PickingMode.Position;
            (rail.style.height, rail.style.marginTop) = (28, 2);
            const float Edge = 11;
            const int Least = Balance.DriveLeast, Most = Balance.DriveMost;
            rail.generateVisualContent += c =>
            {
                var g = c.painter2D;
                float wide = rail.layout.width - 2 * Edge, y = rail.layout.height / 2;
                float At(int d) => Edge + wide * (d - Least) / (Most - Least);
                (g.lineWidth, g.lineCap) = (6, LineCap.Round);
                void Piece(int from, int to, Color colour)
                {
                    if (to <= from) return;
                    g.strokeColor = colour;
                    g.BeginPath();
                    g.MoveTo(new Vector2(At(from), y));
                    g.LineTo(new Vector2(At(to), y));
                    g.Stroke();
                }
                Color Dim(Color k) => new Color(k.r, k.g, k.b, 0.35f);
                var parts = new[] { (Balance.DriveHard, Most, Wrong), (Balance.DriveUsual, Balance.DriveHard, Gold), (Least, Balance.DriveUsual, Fine) };
                foreach (var (from, to, colour) in parts) Piece(from, to, Dim(colour));
                foreach (var (from, to, colour) in parts) Piece(from, Mathf.Min(to, m.Drive), colour);
                g.fillColor = Words;
                g.BeginPath();
                g.Arc(new Vector2(At(m.Drive), y), 10, 0, 360);
                g.Fill();
                g.fillColor = Panel;
                g.BeginPath();
                g.Arc(new Vector2(At(m.Drive), y), 4, 0, 360);
                g.Fill();
            };
            void Set(float x)
            {
                float k = Mathf.Clamp01((x - Edge) / Mathf.Max(1, rail.layout.width - 2 * Edge));
                m.SetDrive(Mathf.RoundToInt((Least + k * (Most - Least)) / 5) * 5);
                rail.MarkDirtyRepaint();
            }
            rail.RegisterCallback<PointerDownEvent>(e => { rail.CapturePointer(e.pointerId); Set(e.localPosition.x); e.StopPropagation(); });
            rail.RegisterCallback<PointerMoveEvent>(e => { if (rail.HasPointerCapture(e.pointerId)) Set(e.localPosition.x); });
            rail.RegisterCallback<PointerUpEvent>(e => { if (rail.HasPointerCapture(e.pointerId)) rail.ReleasePointer(e.pointerId); });
            box.Add(rail);
            var say = Live(Say("", 16), () => Balance.DriveWear(m.Drive) switch { 1 => "Desgaste normal", 2 => "O braço gasta-se duas vezes mais depressa", _ => "O braço gasta-se quatro vezes mais depressa" },
                () => Balance.DriveWear(m.Drive) switch { 1 => Faint, 2 => Gold, _ => Wrong });
            say.name = "page-strain";
            box.Add(say);
            return box;
        }

        // ---------- Melhorar ----------

        /// <summary>A caixa à direita de um acessório que já se tem.</summary>
        VisualElement Extra(VisualElement row, string id, Action click)
        {
            var join = Ui.Box();
            (join.style.width, join.style.height, join.style.flexShrink, join.style.backgroundColor) = (34, 2, 0, Fine);
            row.Add(join);
            var node = Tap(id, click, Slab, SlabOver, 6);
            (node.style.width, node.style.height, node.style.flexShrink, node.style.flexDirection, node.style.alignItems, node.style.justifyContent) = (190, 80, 0, FlexDirection.Column, Align.Center, Justify.Center);
            row.Add(node);
            return node;
        }

        void OilNode(VisualElement row, Machine m)
        {
            var node = Extra(row, "oil-fill", () => { if (game.FillOil(m)) Rebuild(); });
            Live(Add2(node, Big("", 18)), () => m.oil <= 0 ? "Vazio" : $"{m.oil.ToString("0.0", new System.Globalization.CultureInfo("pt-PT"))} L de {Balance.OilTank} L");
            Live(Add2(node, Big("", 17, Gold)), () => Game.OilCost(m) is int price && price > 0 ? "Encher " + Ui.Euro(price) : "Cheio");
            node.tooltip = "Com óleo, cortar metal gasta metade do braço. Sem ele a máquina trabalha na mesma.";
        }

        void EyeNode(VisualElement row, Machine m)
        {
            var node = Extra(row, "eye-mode", () => { m.eye = (m.eye + 1) % 3; Rebuild(); });
            node.Add(Big(m.eye switch { 0 => "Só avisa", 1 => "Pára a máquina", _ => "Deita fora" }, 18));
            Live(Add2(node, Big("", 17, Gold)), () => m.caught == 1 ? "1 peça errada" : m.caught + " peças erradas");
            node.tooltip = "O que faz a uma peça errada. Clica para mudar.";
        }

        /// <summary>Em vez de vender o grampo, diz porque é que ele não serve aqui.</summary>
        void NoClamp(VisualElement row, string why, bool had)
        {
            var box = Ui.Box();
            box.name = "no-clamp";
            (box.style.width, box.style.marginLeft, box.style.justifyContent) = (460, 18, Justify.Center);
            box.Add(Say((had ? "Está guardado: não serve neste desenho. " : "") + why, 17, Gold));
            row.Add(box);
        }

        void BuildImprove()
        {
            var m = paged;
            if (m.removed) { Open(Window.None); return; }
            var money = Line();
            money.style.color = Gold;
            money.Add(Mark("coin", 20, 8));
            Live(Add2(money, Big("", 20, Gold)), () => Levels.Free ? "Sem limite" : Ui.Euro(game.Money));
            var body = Page("Melhorar máquina", null, money);
            var back = Tap("page-back", () => OpenMachine(m, Window.Machine), Slab, SlabOver, 6);
            (back.style.width, back.style.height, back.style.marginRight, back.style.flexShrink, back.tooltip) = (40, 38, 14, 0, "Detalhes da máquina");
            back.Add(new Icon("left", 18));
            money.parent.Insert(0, back);

            const float Join = 34;
            var rates = Accounts.Of(m, true);
            var floor = Balance.Floors[game.floors[m.cells[0]]];
            double light = rates.light / Balance.ImproveLight[m.levels[1]] * floor.light, care = Balance.ArmDay * Balance.DriveWear(m.Drive) * floor.upkeep;
            var rows = new List<(string icon, string name, string under, int have, string[] values, int[] prices, Action buy, string id)>();
            void Kind(int which, string icon, string name, string under, Func<int, string> value) =>
                rows.Add((icon, name, under, m.levels[which], new[] { value(0), value(1), value(2) }, Balance.ImprovePrice[which], () => { if (game.Improve(m, which)) Rebuild(); }, "improve-" + which));
            Kind(0, "bolt", "Velocidade", "por peça", l => Seconds(CycleOf(m, l)));
            Kind(1, "coin", "Energia", "por dia", l => Ui.Euro(Whole(light * Balance.ImproveLight[l])));
            Kind(2, "gear", "Manutenção", "por dia", l => Ui.Euro(Whole(care * Balance.ImproveCare[l])));
            rows.Add(("route", "Alcance", "do braço", m.Extended ? 1 : 0, new[] { "Normal", "Mais 30 cm" }, new[] { 0, Balance.ExtendPrice }, () => { if (game.ExtendArm(m)) Rebuild(); }, "about-extend"));
            if (Machine.CanOil(m.bp)) rows.Add(("drop", "Óleo de corte", "para metal", m.Oils ? 1 : 0, new[] { "Sem óleo", "Com óleo" }, new[] { 0, Balance.OilPrice }, () => { if (game.FitExtra(m, true)) Rebuild(); }, "fit-oil"));
            if (m.CanSee) rows.Add(("eye", "Câmara", "no braço", m.Sees ? 1 : 0, new[] { "Sem câmara", "Com câmara" }, new[] { 0, Balance.EyePrice }, () => { if (game.FitExtra(m, false)) Rebuild(); }, "fit-eye"));
            string noClamp = m.ClampNo;
            if (noClamp != "") rows.Add(("clamp", "Grampo", "corta e fura", m.clamp ? 1 : 0, new[] { "Sem grampo", noClamp != null ? "Não serve" : Seconds(m.ClampSaves(Working(m), true) / (Balance.WearSpeed(Balance.WearState(m.Wear)) * m.Gear)) + " a menos" }, new[] { 0, Balance.ClampPrice }, () => { if (game.FitClamp(m)) Rebuild(); }, "fit-clamp"));
            float High = rows.Count > 6 ? 88 : rows.Count > 4 ? 92 : 104;

            body.style.alignItems = Align.Center;
            var card = Ui.Box();
            (card.style.width, card.style.height, card.style.flexShrink, card.style.alignItems, card.style.justifyContent, card.style.backgroundColor) = (210, 200, 0, Align.Center, Justify.Center, new Color(Gold.r, Gold.g, Gold.b, 0.13f));
            Border(card, 2, Gold);
            Round(card, 8);
            var pic = Bare(thumbs.Machine(m.bp));
            (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.alignSelf) = (170, 126, 0, Align.Center);
            card.Add(pic);
            var title = Big(NameOf(m), 19);
            (title.style.whiteSpace, title.style.unityTextAlign, title.style.marginLeft, title.style.marginRight) = (WhiteSpace.Normal, TextAnchor.MiddleCenter, 8, 8);
            card.Add(title);
            body.Add(card);

            Color path = new Color(1, 1, 1, 0.35f);
            VisualElement Stroke(VisualElement to, float left, float top, float wide, float tall, Color colour)
            {
                var l = Ui.Box();
                l.style.backgroundColor = colour;
                to.Add(Place(l, left, top, width: wide, height: tall));
                return l;
            }
            var trunk = Ui.Box();
            (trunk.style.width, trunk.style.height, trunk.style.flexShrink) = (44, High * rows.Count, 0);
            Stroke(trunk, 0, High * rows.Count / 2 - 1, 22, 2, path);
            Stroke(trunk, 21, High / 2 - 1, 2, High * (rows.Count - 1) + 2, path);
            for (int i = 0; i < rows.Count; i++) Stroke(trunk, 21, High * i + High / 2 - 1, 23, 2, path);
            body.Add(trunk);

            var tree = Column(body, 0, false);
            foreach (var row in rows)
            {
                var r = Line();
                r.style.height = High;
                var head = Line();
                (head.style.width, head.style.height, head.style.flexShrink, head.style.backgroundColor, head.style.paddingLeft) = (196, 78, 0, Slab, 18);
                Round(head, 6);
                var mark = Mark(row.icon, 24, 14);
                mark.style.color = Gold;
                head.Add(mark);
                var names = Ui.Box();
                names.Add(Big(row.name, 18));
                names.Add(Say(row.under, 16, Faint));
                head.Add(names);
                r.Add(head);
                for (int l = 0; l < row.values.Length; l++)
                {
                    if (l == 1 && row.id == "fit-clamp" && noClamp != null) { NoClamp(r, noClamp, m.clamp); break; }
                    bool got = l <= row.have, next = l == row.have + 1;
                    var join = Ui.Box();
                    (join.style.width, join.style.height, join.style.flexShrink, join.style.backgroundColor) = (Join, 2, 0, got ? Fine : path);
                    r.Add(join);
                    var buy = row.buy;
                    var tint = got ? new Color(Fine.r, Fine.g, Fine.b, 0.2f) : new Color(Gold.r, Gold.g, Gold.b, 0.16f);
                    var node = next ? Tap(row.id, buy, tint, new Color(Gold.r, Gold.g, Gold.b, 0.32f), 6) : Ui.Box();
                    (node.style.width, node.style.height, node.style.flexShrink, node.style.flexDirection, node.style.alignItems, node.style.justifyContent) = (190, 86, 0, FlexDirection.Column, Align.Center, Justify.Center);
                    if (got) { node.style.backgroundColor = tint; Border(node, 2, Fine); Round(node, 6); }
                    else if (next) Border(node, 2, Gold);
                    else { Dashed(node, new Color(1, 1, 1, 0.3f), 2, 6); node.style.color = Faint; }
                    node.Add(Big(row.values[l], 20, got || next ? Words : Faint));
                    var under = Line();
                    under.style.color = got ? Fine : next ? Gold : Faint;
                    under.Add(Mark(got ? "check" : next ? "up" : "lock", 14, 7));
                    under.Add(Big(l == row.have ? "Atual" : got && row.id.StartsWith("fit-") ? "Antes" : got ? "Nível " + (l + 1) : next ? "Melhorar " + Ui.Euro(row.prices[l]) : Ui.Euro(row.prices[l]), 17, got ? Fine : next ? Gold : Faint));
                    node.Add(under);
                    r.Add(node);
                    if (!next) continue;
                    int price = row.prices[l];
                    void See() => node.style.opacity = game.Money >= price ? 1 : 0.5f;
                    See();
                    windowLive.Add(See);
                    node.tooltip = game.Money >= price ? null : game.Short(price);
                }
                if (row.id == "fit-oil" && m.Oils) OilNode(r, m);
                if (row.id == "fit-eye" && m.Sees) EyeNode(r, m);
                tree.Add(r);
            }
        }
    }
}
