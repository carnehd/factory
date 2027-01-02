using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Os Tapetes: a fila por cima da barra, com os quatro separadores, e o painel à esquerda de uma linha ou de um elevador escolhidos.
    /// O aspeto e os nomes são os do desenho "Tapetes" do documento "Factory: páginas e funcionalidades". Os cartões têm as medidas dos das máquinas.
    /// </summary>
    public sealed partial class Hud
    {
        // ---------- A fila ----------

        /// <summary>0 são os tapetes, 1 os cantos, 2 os cruzamentos, 3 os elevadores, 4 o tapete oval e 5 os acessórios.</summary>
        int beltTab;
        static readonly string[] BeltTabs = { "Tapetes", "Cantos", "Cruzar", "Elevadores", "Oval", "Acessórios" }, BeltTabIcons = { "belt", "corner", "plus", "lift", "rot", "gauge" };
        /// <summary>Os nomes que cabem num cartão. Por cima fica o nome por inteiro.</summary>
        static readonly string[] ShortKinds = { "Simples", "Borracha", "Rolos", "Roldanas", "Lâminas", "Malha", "Modular" };
        static readonly string[] ShortCorners = { "Curva", "Elevação", "Prato", "Esferas", "Braço" };
        static readonly (string id, CrossKind kind, string name)[] Crosses =
        {
            ("cross-hop", CrossKind.Elevador, "Mini elevador"), ("cross-bridge", CrossKind.Ponte, "Ponte"), ("cross-turns", CrossKind.Vez, "Com vez"), ("cross-plate", CrossKind.Prato, "Prato")
        };
        static readonly Color Fine = new Color32(0x6E, 0xCF, 0x85, 255), Wrong = new Color32(0xFF, 0x84, 0x74, 255);

        bool Filed => strip is Strip.Machines or Strip.Belts or Strip.Change or Strip.Store or Strip.Space or Strip.Orders;

        /// <summary>O separador do que se tem na mão.</summary>
        int TabInHand => game.build.Mode switch { BuildMode.Cross => 2, BuildMode.Lift => 3, BuildMode.Oval or BuildMode.Load => 4, BuildMode.Gauge or BuildMode.Sense => 5, _ => 0 };

        /// <summary>O que se escolhe na fila fica logo na mão, e a fila continua aberta até o rato sair dela.</summary>
        void Grip(Action pick)
        {
            pick();
            if (strip != Strip.Belts) OpenStrip(Strip.Belts, false);
            else RefreshStrip();
        }

        void GripTab(int tab)
        {
            var build = game.build;
            beltTab = tab;
            Grip(() =>
            {
                if (tab < 2 && build.Mode != BuildMode.Belt) build.SetMode(BuildMode.Belt);
                else if (tab == 2 && build.Mode != BuildMode.Cross) build.StartCross(build.CrossInHand);
                else if (tab == 3 && build.Mode != BuildMode.Lift) build.SetMode(BuildMode.Lift);
                else if (tab == 4 && TabInHand != 4) build.SetMode(BuildMode.Oval);
                else if (tab == 5 && TabInHand != 5) build.SetMode(BuildMode.Gauge);
            });
        }

        /// <summary>Os tapetes novos, ou, com uma linha escolhida, o tipo e os cantos dela.</summary>
        void BeltsFile(List<Belt> change)
        {
            var build = game.build;
            float wide = FileWide;
            if (!(wide > 100)) wide = 1560;
            stripBox.style.width = wide;
            if (change != null) beltTab = Mathf.Min(beltTab, 1);
            int? Same(Func<Belt, int> of) => change.TrueForAll(b => of(b) == of(change[0])) ? of(change[0]) : (int?)null;
            int? kind = change != null ? Same(b => (int)b.kind) : (int)build.Kind, level = change != null ? Same(b => b.level) : build.BeltLevel, corner = change != null ? Same(b => (int)b.corner) : (int)build.Corner;
            bool held = change == null && GroupInHand == Strip.Belts;

            // ---------- A explicação e as escolhas ----------
            var about = Ui.Box("row");
            about.name = "belt-about";
            about.pickingMode = PickingMode.Position;
            (about.style.alignSelf, about.style.backgroundColor, about.style.maxWidth, about.style.marginBottom) = (Align.Center, Glassy, wide, 7);
            (about.style.paddingLeft, about.style.paddingRight, about.style.paddingTop, about.style.paddingBottom) = (14, 10, 9, 9);
            Round(about, D(12));
            var says = Ui.Box();
            (says.style.flexShrink, says.style.marginRight, says.style.minHeight, says.style.justifyContent) = (1, 24, 52, Justify.Center);
            void Tell(string icon, Color colour, string text)
            {
                var l = Line();
                if (icon != null)
                {
                    var m = Mark(icon, 14, 8);
                    (m.style.color, m.style.flexShrink) = (colour, 0);
                    l.Add(m);
                }
                var t = Say(text, 16, colour == Faint && icon == null ? Faint : (Color?)null);
                (t.style.whiteSpace, t.style.flexShrink) = (WhiteSpace.Normal, 1);
                l.Add(t);
                says.Add(l);
            }
            VisualElement Pickers(string title)
            {
                var box = Ui.Box();
                (box.style.flexShrink, box.style.marginRight) = (0, 16);
                box.Add(Say(title, 16, Faint));
                var row = Line();
                row.style.marginTop = 4;
                box.Add(row);
                about.Add(box);
                return row;
            }
            void Pick(VisualElement to, string id, string text, bool on, Action click, float least, string tip = null)
            {
                var b = Choice(id, on, click, Slab, SlabOver, 30, 8, 5);
                (b.style.minWidth, b.tooltip) = (least, tip);
                if (to.childCount > 0) b.style.marginLeft = 4;
                b.Add(Say(text, 16));
                to.Add(b);
            }
            about.Add(says);
            if (beltTab == 0)
            {
                if (kind is int k)
                {
                    Tell("check", Fine, $"{Conveyor.Names[k]}, {Ui.Euro(Balance.BeltPrice((ConveyorKind)k))} por célula. Bom para: {Lower(BeltRules.Good[k])}");
                    Tell("warn", Gold, BeltRules.Bad[k]);
                    Tell("pause", Faint, "Se a saída tapar: " + Lower(BeltRules.Blocked((ConveyorKind)k)));
                }
                else Tell(null, Faint, "Há tipos misturados. O que escolheres fica em todos.");
                var speeds = Pickers("Velocidade, em células por segundo");
                for (int i = 0; i < Balance.BeltLevels; i++)
                {
                    int ii = i;
                    string pace = kind is int s ? Balance.BeltSpeed((ConveyorKind)s, i).ToString("0.0", Pt) : (i + 1).ToString();
                    Pick(speeds, (change != null ? "group-level-" : "belt-level-") + i, pace, level == i, () =>
                    {
                        if (change != null) { game.ChangeBelts(change, null, null, ii); RefreshStrip(); RefreshBulk(true); }
                        else Grip(() => build.BeltLevel = ii);
                    }, 62, kind != null ? $"Nível {i + 1}: {pace} células/s" : $"Nível {i + 1}");
                }
                if (change == null)
                {
                    var wides = Pickers("Largura");
                    for (int w = 1; w <= 3; w++)
                    {
                        int ww = w;
                        Pick(wides, "belt-new-wide-" + (w - 1), w.ToString(), build.BeltWide == w, () => Grip(() => build.BeltWide = ww), 32, w == 1 ? "1 célula" : w + " células");
                    }
                    if (build.BeltWide > 1)
                        foreach (int s in new[] { -1, 1 })
                            Pick(wides, s < 0 ? "belt-side-left" : "belt-side-right", s < 0 ? "Esq." : "Dir.", build.BeltSide == s, () => Grip(() => build.BeltSide = s), 44, s < 0 ? "Cresce para a esquerda" : "Cresce para a direita");
                }
            }
            else if (beltTab == 1)
            {
                Tell(null, Words, corner is int c ? c == 0 ? "O próprio tapete faz a curva. A peça não para." : Factory.Corner.About[c - 1] : "Há cantos misturados. O que escolheres fica em todos.");
                Tell(null, Faint, change != null ? "Grátis. Só se vê onde a linha vira." : "Grátis. É o canto que o tapete usa quando vira, até escolheres outro.");
            }
            else if (beltTab == 2)
            {
                Tell(null, Words, build.CrossInHand switch
                {
                    CrossKind.Elevador => "Uma mesa sobe a peça, um tapete curto passa-a por cima, e outra mesa desce-a. Para peças pequenas.",
                    CrossKind.Ponte => "Um tapete passa por cima do outro, e nenhum para.",
                    CrossKind.Vez => "Dois tapetes cruzam-se na mesma célula, e passa uma peça de cada vez. É o mais barato.",
                    _ => "Um prato roda para a linha que tem a vez."
                });
                Tell(null, Faint, build.CrossInHand switch
                {
                    CrossKind.Elevador => "Ocupa 3 células, com o outro tapete no meio. E e Q mudam a altura.",
                    CrossKind.Ponte => $"Precisa de 7 células a direito. Por baixo passam peças até {Crossover.Clear / PartItem.Scale * 100:0} cm de altura.",
                    _ => "Ocupa 1 célula."
                });
            }
            else if (beltTab == 5)
            {
                if (build.Mode == BuildMode.Sense)
                {
                    Tell(null, Words, build.SenseInHand == SenseKind.Laser ? "Um laser que atravessa o tapete. Liga quando há uma peça à frente, ou só quando ela lá fica parada."
                        : build.SenseInHand == SenseKind.Contador ? "Conta as peças que passam e liga quando chega ao número que escolheres." : "Olha para cada peça que passa e liga quando é a que procuras: material, cor, forma ou peça do pedido.");
                    Tell(null, Faint, "Clica na célula onde o queres. R passa-o para o outro lado. As máquinas esperam por ele no Automático delas.");
                }
                else Tell(null, Words, "Um ecrã preso à berma do tapete. Mostra a velocidade e as peças que passam por minuto, e lê-se dos dois lados.");
                if (build.Mode != BuildMode.Sense) Tell(null, Faint, "Clica na célula onde o queres. R passa-o para o outro lado. Outro clique num ecrã tira-o.");
            }
            else if (beltTab == 4)
            {
                bool load = build.Mode == BuildMode.Load;
                Tell(null, Words, load ? "A empilhadora pousa aqui o material, seja qual for, e os rolos levam-no para o oval." : "As empilhadoras abastecem-no, e cada saída tira só o material que lhe escolheres.");
                Tell(null, Faint, load ? "Ocupa 3 por 2 células, encostada a um lado direito do oval. A empilhadora vai à que estiver vazia." : "Para fazer uma saída, encosta-lhe um tapete que ande para fora. Depois clica nela para escolheres o material.");
                if (!load)
                {
                    var longs = Pickers("Comprimento, em células");
                    foreach (int n in new[] { 8, 12, 16, 20, 24 })
                        Pick(longs, "oval-long-" + n, n.ToString(), build.OvalLong == n, () => Grip(() => build.OvalLong = n), 38, Ui.Euro(Oval.Price(n)));
                }
            }
            else
            {
                var l = build.Lifting;
                Tell(null, Words, l switch
                {
                    LiftKind.Mesa => "Leva uma peça de cada vez. É o mais simples e o mais lento.",
                    LiftKind.Garfos => "Os garfos andam sempre à roda: apanham e largam peças em qualquer nível.",
                    LiftKind.Espiral => "Nunca para. Só anda num sentido: para subir e descer são precisas duas.",
                    _ => "Um tapete inclinado. Cada rampa só liga um nível ao seguinte."
                });
                var cells = LiftStation.Footprint(l, Vector2Int.zero, 0);
                int Span(Func<Vector2Int, int> of) => cells.Max(of) - cells.Min(of) + 1;
                Tell(null, Faint, $"Até {Balance.LiftRate(l, 0)} peças por minuto. {Takes(Span(c => c.y), Span(c => c.x))} Mais {Ui.Euro(Balance.LiftPrice(l, 3) - Balance.LiftPrice(l, 2))} por nível a mais.");
                if (Lift.OneWay(l))
                {
                    var ways = Pickers("Sentido");
                    Pick(ways, "liftway-0", "Sobe", !build.LiftDown, () => Grip(() => build.LiftDown = false), 60);
                    Pick(ways, "liftway-1", "Desce", build.LiftDown, () => Grip(() => build.LiftDown = true), 60);
                }
            }
            var put = Tap(change != null ? "change-done" : "belt-put", () => { if (change == null && !held) GripTab(beltTab); CloseStrip(); }, Gold, GoldOver, D(12));
            (put.style.height, put.style.paddingLeft, put.style.paddingRight, put.style.color, put.style.marginLeft) = (44, 14, 16, Panel, 2);
            put.Add(Mark(change != null ? "check" : "plus", 16, 8));
            put.Add(Say(change != null ? "Pronto" : "Pôr no chão", 18));
            about.Add(put);
            stripBox.Add(about);

            // ---------- Os separadores ----------
            var tabs = Ui.Box("row");
            (tabs.style.justifyContent, tabs.style.height, tabs.style.marginBottom) = (Justify.Center, D(84), D(22));
            for (int i = 0; i < (change != null ? 2 : BeltTabs.Length); i++)
            {
                int t = i;
                var b = Choice("belt-tab-" + i, beltTab == i, () => { if (change != null) { beltTab = t; RefreshStrip(); } else GripTab(t); }, Glassy, Inset, D(84), D(32), D(12));
                b.Add(Mark(BeltTabIcons[i], D(40), D(17)));
                b.Add(Say(change != null && i == 0 ? "Tipo" : BeltTabs[i], D(43)));
                if (i > 0) b.style.marginLeft = D(15);
                tabs.Add(b);
            }
            stripBox.Add(tabs);

            // ---------- Os cartões ----------
            var row = Ui.Box("row");
            row.name = "belt-cards";
            row.style.justifyContent = Justify.Center;
            void Card(string id, string name, string price, VisualElement pic, bool on, Action choose, string full = null)
            {
                // Outra vez no que já está escolhido: vai para o chão.
                var c = Tap(id, () => { if (on && held) CloseStrip(); else choose(); }, on ? Gold : Dark, on ? Gold : Dark, D(15));
                (c.style.width, c.style.height, c.style.flexDirection, c.style.alignItems, c.style.justifyContent, c.style.overflow, c.tooltip) = (D(221), D(275), FlexDirection.Column, Align.Stretch, Justify.FlexStart, Overflow.Hidden, Costs(full ?? name, price));
                Border(c, D(3), on ? Gold : Edge);
                if (on) c.AddToClassList("on");
                else
                {
                    c.RegisterCallback<PointerEnterEvent>(_ => Border(c, D(3), EdgeOver));
                    c.RegisterCallback<PointerLeaveEvent>(_ => Border(c, D(3), Edge));
                }
                if (row.childCount > 0) c.style.marginLeft = D(14);
                var back = Ui.Box();
                (back.style.height, back.style.backgroundColor, back.style.flexShrink) = (D(207), Shade, 0);
                pic.AddToClassList("piece-pic");
                pic.style.bottom = 0;
                Fill(pic);
                back.Add(pic);
                c.Add(back);
                var l = Cut(Say(name, D(29), on ? Panel : (Color?)null));
                (l.style.unityTextAlign, l.style.marginTop) = (TextAnchor.UpperCenter, D(11));
                c.Add(l);
                row.Add(c);
            }
            if (beltTab == 0)
                for (int i = 0; i < Conveyor.Names.Length; i++)
                {
                    int ii = i;
                    Card((change != null ? "group-kind-" : "belt-") + i, ShortKinds[i], Ui.Euro(Balance.BeltPrice((ConveyorKind)i)) + " por célula", thumbs.Surface((ConveyorKind)i), kind == i, () =>
                    {
                        if (change != null) { game.ChangeBelts(change, (ConveyorKind)ii, null); RefreshStrip(); RefreshBulk(true); }
                        else Grip(() => { build.Kind = (ConveyorKind)ii; if (build.Mode != BuildMode.Belt) build.SetMode(BuildMode.Belt); });
                    }, Conveyor.Names[i]);
                }
            else if (beltTab == 1)
                for (int i = 0; i < ShortCorners.Length; i++)
                {
                    int ii = i;
                    Card((change != null ? "group-corner-" : "corner-") + i, ShortCorners[i], "Grátis", thumbs.Near(() => thumbs.Corner((CornerKind)ii)), corner == i, () =>
                    {
                        if (change != null) { game.ChangeBelts(change, null, (CornerKind)ii); RefreshStrip(); RefreshBulk(true); }
                        else Grip(() => { build.Corner = (CornerKind)ii; if (build.Mode != BuildMode.Belt) build.SetMode(BuildMode.Belt); });
                    }, i == 0 ? "Curva" : Factory.Corner.Names[i - 1]);
                }
            else if (beltTab == 2)
                foreach (var (id, cross, name) in Crosses)
                    Card(id, name, Ui.Euro(Crossover.Price(cross)), thumbs.Near(() => thumbs.Cross(cross)), build.CrossInHand == cross, () => Grip(() => build.StartCross(cross)));
            else if (beltTab == 5)
            {
                Card("belt-gauge", "Ecrã", Ui.Euro(Balance.GaugePrice), thumbs.Near(thumbs.Gauge), build.Mode != BuildMode.Sense, () => Grip(() => build.SetMode(BuildMode.Gauge)));
                foreach (var k in new[] { SenseKind.Laser, SenseKind.Contador, SenseKind.Câmara })
                    Card("belt-sense-" + (int)k, Sense.Names[(int)k], Ui.Euro(Sense.Price(k)), thumbs.Near(() => thumbs.Sense(k)), build.Mode == BuildMode.Sense && build.SenseInHand == k, () => Grip(() => build.StartSense(k)));
            }
            else if (beltTab == 4)
            {
                Card("oval-belt", "Tapete oval", Ui.Euro(Oval.Price(build.OvalLong)), thumbs.Near(thumbs.Oval), build.Mode != BuildMode.Load, () => Grip(() => build.SetMode(BuildMode.Oval)));
                Card("oval-load", "Área de carga", Ui.Euro(Balance.OvalTable), thumbs.Near(thumbs.Load), build.Mode == BuildMode.Load, () => Grip(() => build.SetMode(BuildMode.Load)));
            }
            else
                for (int i = 0; i < Lift.Names.Length; i++)
                {
                    int ii = i;
                    Card("lift-" + i, Lift.Names[i], Ui.Euro(Balance.LiftPrice((LiftKind)i, 2)), thumbs.Near(() => thumbs.Elevator((LiftKind)ii)), (int)build.Lifting == i, () => Grip(() =>
                    {
                        build.Lifting = (LiftKind)ii;
                        if (build.Mode != BuildMode.Lift) build.SetMode(BuildMode.Lift);
                    }));
                }
            stripBox.Add(row);
        }

        // ---------- O painel ----------

        /// <summary>Os valores do painel que mudam sozinhos.</summary>
        readonly List<Action> bulkLive = new List<Action>();

        /// <summary>Uma linha escolhida com um clique, ou um elevador: têm um painel só deles.</summary>
        bool Alone => opened == Window.None && game.build.Mode == BuildMode.Select && (shown is LiftStation { removed: false } or Shelf { removed: false } or Dock { removed: false, open: false } or BufferRack { removed: false } || shownTruck != null || shownZone != null || Belts != null && !Bulk);

        string AloneKey()
        {
            if (shown is LiftStation l) return $"lift{l.GetHashCode()}{l.level}{l.broken > 0}{l.wear > 0.005f}{l.Levels}{string.Join(",", Enumerable.Range(0, l.Levels).Select(l.Route))}";
            if (shown is Shelf s) return $"shelf{s.GetHashCode()}{s.least}{game.Restock}";
            if (shown is Dock d) return $"dock{d.GetHashCode()}{EntryKey(d)}";
            if (shown is BufferRack r) return $"rack{r.GetHashCode()}{r.Mode}{r.off}";
            if (shownTruck != null) return $"truck{shownTruck.GetHashCode()}";
            if (shownZone != null) return $"zone{shownZone.id}{shownZone.name}{shownZone.color}{ZoneOff(shownZone)}{zoneNaming}";
            var b = Belts;
            return $"line{b.Count}|{b[0].GetHashCode()}|{b[b.Count - 1].GetHashCode()}|{onlyOne}{beltAt?.gauge}{game.build.Clip != null}{TuneKey(b)}";
        }

        static string TuneKey(List<Belt> l) =>
            string.Join("", l.GroupBy(b => ((int)b.kind, b.level, b.resist, b.Wide, b.Side)).Select(g => g.Key + ":" + g.Count())) + l.Exists(b => b.broken > 0) + l.Exists(b => b.wear > 0.005f);

        void FillAlone()
        {
            if (shown is LiftStation l) LiftPanel(l);
            else if (shown is Shelf s) ShelfPanel(s);
            else if (shown is Dock d) DockPanel(d);
            else if (shown is BufferRack r) RackPanel(r);
            else if (shownTruck != null) TruckPanel(shownTruck);
            else if (shownZone != null) ZonePanel(shownZone);
            else LinePanel(Belts);
        }

        void Head(string name, Func<(string kind, string icon, string text)> state, string aside)
        {
            var top = Line();
            top.style.height = 30;
            var title = Cut(Say(name, 21));
            (title.name, title.style.unityFontStyleAndWeight, title.style.flexShrink, title.style.flexGrow) = ("bulk-title", FontStyle.Bold, 1, 1);
            top.Add(title);
            top.Add(Small("bulk-drop", "x", "Largar", () => { if (shown != null) ShowCard(null); else game.build.Drop(); }));
            bulk.Add(top);
            var under = Line();
            (under.style.height, under.style.marginTop, under.style.justifyContent) = (24, 2, Justify.SpaceBetween);
            var chip = LiveBox(bulkLive, () => state().text, () =>
            {
                var (kind, icon, text) = state();
                var c = Line();
                c.style.color = kind == "ok" ? Fine : kind == "no" ? Wrong : Gold;
                c.Add(Mark(icon, 14, 7));
                c.Add(Cut(Say(text, 16)));
                return c;
            });
            (chip.name, chip.style.flexShrink) = ("belt-stat-state", 1);
            under.Add(chip);
            under.Add(Say(aside, 16, Faint));
            bulk.Add(under);
        }

        /// <summary>Um quadrado com um número. Dois por linha.</summary>
        VisualElement Stat(VisualElement to, string id, string name, Func<string> value)
        {
            var s = Ui.Box();
            s.name = "belt-stat-" + id;
            (s.style.width, s.style.height, s.style.backgroundColor, s.style.marginRight, s.style.marginBottom) = ((BulkWide - 24 - 6) / 2, 50, Inset, 6, 6);
            (s.style.paddingLeft, s.style.paddingRight, s.style.justifyContent) = (9, 9, Justify.Center);
            Round(s, 5);
            s.Add(Say(name, 16, Faint));
            var v = Cut(Say(value(), 17));
            v.style.unityFontStyleAndWeight = FontStyle.Bold;
            bulkLive.Add(() => { string now = value(); if (v.text != now) v.text = now; });
            s.Add(v);
            to.Add(s);
            return s;
        }

        static VisualElement Tiles()
        {
            var t = Line();
            (t.style.flexWrap, t.style.marginRight, t.style.marginTop) = (Wrap.Wrap, -6, 6);
            return t;
        }

        /// <summary>O desgaste por palavras, com uma barra por baixo.</summary>
        void WearStat(VisualElement to, Func<float> wear)
        {
            var s = Stat(to, "wear", "Desgaste", () => Balance.WearNames[Balance.WearState(wear())]);
            var bar = WearBar(bulkLive, wear);
            Place(bar, 9, right: 9, bottom: 4);
            (bar.style.height, bar.style.marginTop, bar.style.marginBottom, bar.style.backgroundColor) = (4, 0, 0, Dark);
            s.style.paddingBottom = 6;
            s.Add(bar);
        }

        /// <summary>O ritmo: verde é o normal, amarelo gasta 2 vezes mais e vermelho 4.</summary>
        void PaceLine(string id, Func<int> now, Action<int> set)
        {
            var head = Line();
            (head.style.justifyContent, head.style.marginTop) = (Justify.SpaceBetween, 2);
            head.Add(Say("Ritmo", 16, Faint));
            var say = LiveText(bulkLive, () => Balance.PaceWear(now()) is int w && w == 1 ? "gasto normal" : $"gasta {Balance.PaceWear(now())} vezes mais", "pace-say");
            say.style.marginLeft = say.style.marginRight = 0;
            head.Add(say);
            bulk.Add(head);
            var box = Ui.Box("slide", "pace");
            (box.style.width, box.style.height, box.style.marginTop) = (Length.Percent(100), 28, 0);
            var zones = PaceZones();
            zones.style.top = 9;
            box.Add(zones);
            var slider = new Slider(Balance.MinPace, 100) { name = id };
            slider.SetValueWithoutNotify(now());
            slider.RegisterValueChangedCallback(e => { set(Mathf.RoundToInt(e.newValue)); foreach (var a in bulkLive) a(); });
            bulkLive.Add(() => { if (Mathf.RoundToInt(slider.value) != now()) slider.SetValueWithoutNotify(now()); });
            box.Add(slider);
            bulk.Add(box);
        }

        /// <summary>Uma linha de níveis: o que está escolhido a claro, e nos outros o preço.</summary>
        VisualElement Steps(string name, params (string id, string text, string price, bool on, bool works, Action click)[] all)
        {
            var head = Line();
            (head.style.justifyContent, head.style.marginTop, head.style.height) = (Justify.SpaceBetween, 4, 22);
            head.Add(Say(name, 16, Faint));
            bulk.Add(head);
            var row = Line();
            (row.style.marginTop, row.style.marginRight) = (2, -5);
            foreach (var (id, text, price, on, works, click) in all)
            {
                var b = on ? Choice(id, true, click, Slab, SlabOver, 30, 4, 5) : Tap(id, click, Slab, SlabOver, 5, works);
                (b.style.height, b.style.flexGrow, b.style.flexBasis, b.style.marginRight) = (30, 1, 0, 5);
                b.SetEnabled(on || works);
                b.Add(Say(text, 16));
                if (price != null && !on)
                {
                    var p = Say(price, 16, Gold);
                    p.style.marginLeft = 6;
                    b.Add(p);
                }
                row.Add(b);
            }
            bulk.Add(row);
            return head;
        }

        void Doing(params (string id, string icon, string text, bool works, Action click)[] all)
        {
            var row = Line();
            (row.style.marginTop, row.style.marginRight) = (8, -6);
            foreach (var (id, icon, text, works, click) in all)
            {
                var b = Tap(id, click, Slab, SlabOver, 5, works);
                (b.style.height, b.style.flexGrow, b.style.flexBasis, b.style.flexDirection, b.style.marginRight) = (52, 1, 0, FlexDirection.Column, 6);
                b.SetEnabled(works);
                b.Add(Mark(icon, 19));
                var l = Say(text, 16);
                (l.style.unityFontStyleAndWeight, l.style.marginTop) = (FontStyle.Bold, 2);
                b.Add(l);
                row.Add(b);
            }
            bulk.Add(row);
        }

        void Trouble(Func<string> what)
        {
            var l = LiveText(bulkLive, what, "belt-trouble");
            (l.style.fontSize, l.style.whiteSpace, l.style.color, l.style.marginTop) = (16, WhiteSpace.Normal, Gold, 5);
            l.style.marginLeft = l.style.marginRight = l.style.marginBottom = l.style.paddingLeft = l.style.paddingRight = 0;
            void See() => l.style.display = l.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
            See();
            bulkLive.Add(See);
            bulk.Add(l);
        }

        void OpenKinds() { beltTab = 0; if (strip == Strip.Change) CloseStrip(); else OpenStrip(Strip.Change, true); RefreshBulk(true); }

        void LinePanel(List<Belt> l)
        {
            Head(onlyOne ? "Um tapete" : LineName(l), () => StateOf(l), OneKind(l, Conveyor.Names) ?? "Vários tipos");
            if (beltAt != null && l.Contains(beltAt))
            {
                var who = Line();
                (who.style.marginTop, who.style.marginRight) = (6, -5);
                foreach (bool one in new[] { false, true })
                {
                    var b = Choice(one ? "belt-one" : "belt-whole", onlyOne == one, () => { if (onlyOne != one) OnlyThis(); }, Inset, SlabOver, 30, 4, 5);
                    (b.style.flexGrow, b.style.flexBasis, b.style.marginRight) = (1, 0, 5);
                    b.Add(Say(one ? "Só este" : onlyOne ? "Linha toda" : $"Linha toda ({l.Count})", 16));
                    who.Add(b);
                }
                bulk.Add(who);
            }
            BeltTune(l);
            bool down = l.Exists(b => b.broken > 0);
            Doing(("belt-kinds", "belt", "Tipo", true, OpenKinds),
                (down ? "belt-repair" : "belt-care", "wrench", down ? "Reparar" : "Manutenção", down || l.Exists(b => b.wear > 0.005f), () =>
                {
                    if (down) game.RepairBelts(l); else game.CareBelts(l);
                    RefreshRing(true);
                }),
                ("belt-move", "move", "Mover", true, () => game.build.StoreSelected(true)));
            Doing(("belt-clip", "copy", "Copiar", true, () => { game.build.CopyToClip(); RefreshBulk(true); }), ("belt-paste", "paste", "Colar", game.build.Clip != null, game.build.Paste));
            // O ecrã é só da célula em que se clicou.
            if (beltAt is Belt at && l.Contains(at) && (at.gauge != 0 || ScreenSide(at) >= 0))
            {
                var b = Tap("belt-screen", () =>
                {
                    if (at.gauge != 0) game.RemoveGauge(at); else game.PlaceGauge(at, ScreenSide(at));
                    RefreshBulk(true);
                }, Slab, SlabOver, 5);
                (b.style.height, b.style.marginTop, b.style.justifyContent) = (36, 6, Justify.Center);
                b.Add(Mark("gauge", 17, 8));
                var t = Say(at.gauge != 0 ? "Tirar o ecrã desta célula" : $"Pôr um ecrã nesta célula, {Ui.Euro(Balance.GaugePrice)}", 16);
                t.style.unityFontStyleAndWeight = FontStyle.Bold;
                b.Add(t);
                bulk.Add(b);
            }
        }

        /// <summary>O lado onde o ecrã ficava nesta célula, ou -1 se não cabe.</summary>
        int ScreenSide(Belt b)
        {
            var looking = game.rig.cam.transform.forward;
            looking.y = 0;
            int side = Gauge.Best(game.grid, b, looking);
            return Gauge.Refuse(game.grid, b, side) == null ? side : -1;
        }

        /// <summary>Os números de uma linha ou de um grupo, e o que se regula neles.</summary>
        void BeltTune(List<Belt> l)
        {
            var tiles = Tiles();
            Stat(tiles, "speed", "Anda a", () => Range(l, b => b.Speed, v => v.ToString("0.0", Pt)) + " cél./s");
            WearStat(tiles, () => l.Max(b => b.wear));
            Stat(tiles, "life", "Ainda dura", () => LifeOf(l));
            Stat(tiles, "weight", "Sem gastar mais", () => WeightOf(l));
            bulk.Add(tiles);
            if (OneKind(l, BeltRules.Good) is string good)
            {
                var use = Note($"Bom para: {Lower(good)}. {BeltRules.Blocked(l[0].kind)}, se a saída tapar.");
                use.AddToClassList("belt-use");
                use.style.marginTop = 0;
                bulk.Add(use);
            }
            PaceLine("belt-pace", () => l[0].Pace, v => game.PaceBelts(l, v));

            Steps("Resistência", Enumerable.Range(0, Balance.ResistLevels).Select(i =>
            {
                int cost = Game.ToughPrice(l, i);
                bool on = l.TrueForAll(t => t.resist == i);
                // Não se baixa o que já se pagou.
                return ("belt-tough-" + i, (i + 1).ToString(), cost > 0 ? Ui.Euro(cost) : null, on, cost > 0, (Action)(() => { if (game.ToughenBelts(l, i)) RefreshBulk(true); }));
            }).ToArray());

            var build = game.build;
            int now = l.TrueForAll(b => b.Wide == l[0].Wide) ? l[0].Wide : 0, side = l.Find(b => b.lanes != 0)?.Side ?? build.BeltSide;
            void Set(int wide, int to)
            {
                build.BeltSide = to;
                if (wide > 1 || now != 1) if (!game.WidenBelts(l, wide, to)) { RefreshBulk(true); return; }
                var (at, one) = (beltAt, onlyOne);
                build.Select(BeltLanes.Whole(l.FindAll(b => !b.removed)), build.Boxed);
                if (at is { removed: false }) (beltAt, onlyOne) = (at, one);
                RefreshRing(true);
            }
            var head = Steps("Largura", Enumerable.Range(1, 3).Select(w =>
            {
                string price = w > 1 && w != now && BeltLanes.Widen(game.grid, l, w, side) is var plan && plan.no == null && plan.cost > 0 ? Ui.Euro(plan.cost) : null;
                return ("belt-wide-" + w, w.ToString(), price, w == now, true, (Action)(() => Set(w, side)));
            }).ToArray());
            var ways = Line();
            foreach (int s in new[] { -1, 1 })
            {
                var b = Choice(s < 0 ? "belt-side-left" : "belt-side-right", side == s, () => Set(now > 1 ? now : 1, s), Slab, SlabOver, 22, 9, 4);
                (b.style.marginLeft, b.tooltip) = (4, s < 0 ? "Cresce para a esquerda" : "Cresce para a direita");
                b.Add(Say(s < 0 ? "Esq." : "Dir.", 16));
                ways.Add(b);
            }
            head.Add(ways);
            Trouble(() => l.Exists(b => b.removed) ? "" : TroubleOf(l));
        }

        void LiftPanel(LiftStation l)
        {
            Head(NameOf(l), () => StateOf(l), Lift.OneWay(l.kind) ? l.down ? "A descer" : "A subir" : "");
            var tiles = Tiles();
            Stat(tiles, "speed", "Leva", () => PerMinute(l.Rate));
            WearStat(tiles, () => l.wear);
            Stat(tiles, "life", "Ainda dura", () =>
            {
                float left = Mathf.Max(0, 1 - l.wear) * Balance.BeltLife / (Balance.PaceWear(l.Pace) * ((l.cause & BeltCare.Jammed) != 0 ? Balance.JamWear : 1));
                return game.care.Auto ? "não se gasta" : left < 1 ? "menos de 1 dia" : $"{Mathf.FloorToInt(left)} dias";
            });
            Stat(tiles, "worth", "Valor", () => Ui.Euro(l.Refund));
            bulk.Add(tiles);
            PaceLine("lift-pace", () => l.Pace, v => game.PaceLift(l, v));
            Steps("Peças por minuto", Enumerable.Range(0, Balance.LiftLevels).Select(i =>
            {
                // Um elevador de antes já pode andar mais depressa do que este nível dá.
                bool gains = i > l.level && l.RateAt(i) > l.RateAt(l.level);
                return ("lift-level-" + i, Mathf.RoundToInt(l.RateAt(i)).ToString(), gains ? Ui.Euro(Balance.LiftUpgrade(l.kind, l.level, i)) : null, i == l.level, gains, (Action)(() => { if (game.RaiseLift(l, i)) RefreshBulk(true); }));
            }).ToArray());
            for (int f = 0; f < l.Levels; f++)
            {
                int from = f;
                var to = l.Choices(f);
                if (to.Count == 0) continue;
                var ways = to.Select(o =>
                {
                    // Com mais de dois níveis, diz-se qual.
                    string way = l.Levels > 2 ? "Nível " + (o + 1) : o > from ? "Sobe" : "Desce";
                    return ($"route-{from}-{o}", way, (string)null, l.Route(from) == o, true, (Action)(() => { game.SetRoute(l, from, o); RefreshBulk(true); }));
                }).ToList();
                ways.Add(($"route-{from}--1", "Fechada", null, l.Route(from) == -1, true, () => { game.SetRoute(l, from, -1); RefreshBulk(true); }));
                Steps($"O que entra no nível {f + 1}", ways.ToArray());
            }
            Trouble(() => l.removed ? "" : TroubleOf(l));
            bool down = l.broken > 0;
            Doing((down ? "lift-repair" : "lift-care", "wrench", down ? "Reparar" : "Manutenção", down || l.wear > 0.005f, () =>
            {
                if (down) game.RepairLift(l); else game.CareLift(l);
                RefreshRing(true);
            }), ("lift-move", "move", "Mover", true, () => game.build.StartMove(l, true)));
        }
    }
}
