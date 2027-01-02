using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Os detalhes da inspeção, no sítio dos detalhes das máquinas: parar ou deixar seguir, a peça parada em 3D com as medidas,
    /// e todas as peças que passaram, da mais recente para a mais antiga. Clicar numa mostra-a em grande.
    /// </summary>
    public sealed partial class Hud
    {
        VisualElement inspect, inspectBody, inspectPiece, inspectOf;
        Inspector inspected;
        string inspectShown;
        PieceView inspectView;
        /// <summary>A peça que está em grande, ou null.</summary>
        PartShape inspectLarge;
        Label inspectSay, inspectCount, inspectNone;
        VisualElement inspectParts;
        ListView inspectList;
        VisualElement inspectPages;
        Label inspectPage;
        Button inspectNewer, inspectOlder;
        /// <summary>Quantas peças o histórico mostra ao todo e em cada página.</summary>
        const int PastShown = 100, PastPage = 20;
        /// <summary>A página, a contar de 0, e quantas peças tinham passado na altura em que se saiu da primeira.</summary>
        int pastPage, pastEnd;
        (InspectionLog log, int end, int page) pastSeen;
        /// <summary>As peças desta página, pela ordem em que se veem: a mais recente primeiro.</summary>
        readonly List<InspectionLog.Entry> passed = new List<InspectionLog.Entry>();
        /// <summary>A peça do histórico que se escolheu, a contar da primeira que passou, ou -1. E se nessa altura havia uma parada.</summary>
        int chosenPiece = -1;
        bool wasHolding;
        readonly List<Action> inspectLive = new List<Action>();
        const int PieceRow = 58;

        void BuildInspect()
        {
            inspect = Ui.Box("panel", "dk", "about", "inspect");
            inspect.name = "inspect";
            inspect.style.display = DisplayStyle.None;
            factoryUi.Add(inspect);
        }

        void RefreshInspect()
        {
            var v = ringKey != null && !DrawerOpen ? shown as Inspector : null;
            if (v != inspected)
            {
                inspected = v;
                chosenPiece = -1;
                inspect.style.display = v != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (v == null) { inspectLarge = null; inspectView?.Hide(); return; }
                FillInspect(v);
            }
            if (v == null) return;
            foreach (var a in inspectLive) a();

            // Quando para outra peça, é essa que interessa ver.
            if (v.Holding && !wasHolding) chosenPiece = -1;
            wasHolding = v.Holding;

            int n = v.log.entries.Count;
            // Fora da primeira página fica tudo quieto, para as peças não fugirem enquanto se leem.
            if (pastPage == 0 || pastEnd > n) pastEnd = n;
            int most = Mathf.Min(pastEnd, PastShown), pages = Mathf.Max(1, Mathf.CeilToInt(most / (float)PastPage));
            pastPage = Mathf.Min(pastPage, pages - 1);
            if (pastSeen != (v.log, pastEnd, pastPage))
            {
                bool same = pastSeen.log == v.log && pastSeen.page == pastPage;
                int fresh = pastEnd - pastSeen.end;
                pastSeen = (v.log, pastEnd, pastPage);
                passed.Clear();
                for (int i = pastPage * PastPage; i < Mathf.Min(most, (pastPage + 1) * PastPage); i++) passed.Add(v.log.entries[pastEnd - 1 - i]);
                inspectList.RefreshItems();
                // Quem está a ver mais abaixo continua a ver as mesmas. Noutra página começa-se de cima.
                var scroll = inspectList.Q<ScrollView>();
                if (scroll != null) scroll.scrollOffset = same && scroll.scrollOffset.y > 1 ? scroll.scrollOffset + new Vector2(0, fresh * PieceRow) : Vector2.zero;
            }
            inspectPages.style.display = pages > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            inspectPage.text = $"{pastPage * PastPage + 1} a {pastPage * PastPage + passed.Count} de {most}";
            inspectNewer.SetEnabled(pastPage > 0);
            inspectOlder.SetEnabled(pastPage < pages - 1);
            inspectCount.text = n == 1 ? "1 peça" : n > PastShown ? $"Últimas {PastShown} de {n.ToString("N0", Pt)}" : n + " peças";
            inspectNone.style.display = n == 0 ? DisplayStyle.Flex : DisplayStyle.None;

            var kind = chosenPiece >= 0 && chosenPiece < n ? v.log.kinds[v.log.entries[chosenPiece].kind] : v.Look;
            inspectPiece.style.display = kind != null ? DisplayStyle.Flex : DisplayStyle.None;
            // Com a peça à vista a lista fica mais baixa, para caber tudo sem deslizar o painel.
            inspectList.style.height = Mathf.Min(passed.Count * PieceRow, kind != null ? PieceRow * 3 : PieceRow * 7);
            inspectList.style.display = passed.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            inspectLarge = kind?.shape;
            if (kind == null) { inspectView.Hide(); inspectShown = null; return; }
            string key = $"{v.log.kinds.IndexOf(kind)}{kind.name}{chosenPiece}{v.Holding}{v.Here}";
            if (key != inspectShown)
            {
                inspectShown = key;
                if (chosenPiece < 0) inspectSay.text = v.Holding ? "Peça parada" : v.Here ? "Na máquina" : "Última que passou";
                else
                {
                    var (day, time) = InspectionLog.When(v.log.entries[chosenPiece].at);
                    inspectSay.text = $"Passou no dia {day}, aos {time}";
                }
                inspectOf.Clear();
                PieceView.Stuff(inspectOf, kind.shape);
                PieceView.Chip(inspectOf, new Icon("min", 15), BeltRules.Kg(BeltRules.Kilos(kind.shape)));
                PieceView.Chip(inspectOf, new Icon("list", 15), kind.name ?? "Sem pedido igual");
                int n2 = kind.shape.bodies.Count;
                inspectParts.Q<Label>().text = n2 > 1 ? $"Elementos ({n2})" : "Ver em grande";
                inspectParts.tooltip = n2 > 1 ? "Separa a peça e mostra cada elemento com as medidas" : "Esta peça é de um só elemento";
            }
            inspectView.Show(kind.shape);
        }

        /// <summary>Em cada imagem, para a peça acompanhar o rato.</summary>
        void TurnInspect() { if (inspectLarge != null) inspectView.Show(inspectLarge); }

        void FillInspect(Inspector v)
        {
            inspect.Clear();
            inspectLive.Clear();
            passed.Clear();
            (pastPage, pastSeen) = (0, default);
            inspectShown = null;
            wasHolding = v.Holding;

            var top = Ui.Box("about-top");
            var pic = thumbs.Inspector();
            pic.AddToClassList("about-pic");
            top.Add(pic);
            var names = Ui.Box("about-names");
            names.Add(LiveText(inspectLive, () => NameOf(v), "about-name"));
            names.Add(Ui.Text("Mostra cada peça que passa", "about-material"));
            top.Add(names);
            var close = Ui.IconButton("x", null, () => ShowCard(null), 14, "about-close");
            close.name = "inspect-close";
            close.tooltip = "Fechar (Esc)";
            top.Add(close);
            inspect.Add(top);

            inspectBody = Ui.Box("about-body");
            inspect.Add(inspectBody);
            inspectBody.Add(LiveBox(inspectLive, () => StateOf(v).text + WhyOf(v), () =>
            {
                var (kind, icon, text) = StateOf(v);
                var band = Ui.Box("about-state", kind);
                band.name = "inspect-state";
                band.Add(new Icon(icon, 18));
                var words = Ui.Box("about-words");
                words.Add(Ui.Text(text, "about-what"));
                if (WhyOf(v) is string why && why != "") words.Add(Ui.Text(why, "about-why"));
                band.Add(words);
                if (v.Holding && !v.off)
                {
                    var free = Ui.IconButton("play", "Soltar peça", () => { v.Release(); RefreshInspect(); }, 16, "about-fix");
                    free.name = "inspect-release";
                    free.tooltip = "Esta segue, e a seguinte para também";
                    band.Add(free);
                }
                return band;
            }));

            var modes = Ui.Box("inspect-modes");
            void Mode(string name, string icon, string text, bool stop, string say)
            {
                var b = Ui.IconButton(icon, text, () => { v.Set(stop); RefreshInspect(); }, 16, "inspect-mode");
                b.name = name;
                b.tooltip = say;
                inspectLive.Add(() => b.EnableInClassList("on", v.Stopping == stop));
                modes.Add(b);
            }
            Mode("inspect-stop", "pause", "Parar", true, "Cada peça para aqui até a soltares");
            Mode("inspect-pass", "play", "Deixar seguir", false, "As peças passam sem parar e ficam no histórico");
            inspectBody.Add(modes);

            inspectPiece = Ui.Box("inspect-piece");
            inspectPiece.name = "inspect-piece";
            var head = Ui.Box("row", "inspect-head");
            head.Add(inspectSay = Ui.Text("", "inspect-title"));
            inspectView ??= new PieceView("inspect-view", "Peça na inspeção", 288, 196);
            var face = Ui.IconButton("undo", null, () => inspectView.Face(), 14, "about-close");
            face.name = "inspect-face";
            face.tooltip = "Voltar à vista do princípio";
            head.Add(face);
            inspectPiece.Add(head);
            inspectPiece.Add(inspectView.view);
            inspectPiece.Add(inspectOf = Ui.Box("ws-look-of"));
            // Abrem a peça em grande: uma já separada, a outra com a régua na mão.
            var more = Line();
            more.style.marginTop = 5;
            void Large(bool split, bool measure)
            {
                if (inspectLarge == null) return;
                string called = v.log.kinds.Find(k => k.shape == inspectLarge)?.name;
                OpenLarge(called ?? "Peça na inspeção", inspectLarge, split, measure);
            }
            inspectParts = PageButton("inspect-parts", "zoom", "Elementos", () => Large(true, false), Slab, true, 36);
            var rule = PageButton("inspect-measure", "ruler", "Medir", () => Large(false, true), Slab, true, 36);
            rule.tooltip = "Mede a distância entre dois pontos da peça";
            foreach (var b in new[] { inspectParts, rule }) (b.style.paddingLeft, b.style.paddingRight, b.style.flexGrow) = (8, 8, 1);
            inspectParts.style.marginRight = 6;
            more.Add(inspectParts);
            more.Add(rule);
            inspectPiece.Add(more);
            inspectBody.Add(inspectPiece);

            var past = Ui.Box("inspect-past");
            var line = Ui.Box("row", "inspect-head");
            line.Add(Ui.Text("Histórico", "inspect-title"));
            line.Add(inspectCount = Ui.Text("", "inspect-count"));
            past.Add(line);
            past.Add(inspectNone = Ui.Text("Ainda não passou nenhuma peça.", "inspect-none"));
            // Só existem as linhas que se veem.
            inspectList = new ListView(passed, PieceRow, PassedRow, (row, i) => Passed(row, v, i)) { selectionType = SelectionType.None, horizontalScrollingEnabled = false };
            inspectList.name = "inspect-list";
            inspectList.AddToClassList("inspect-list");
            past.Add(inspectList);
            inspectPages = Ui.Box("row", "inspect-pages");
            void Page(int by) { pastPage += by; RefreshInspect(); }
            inspectNewer = Ui.IconButton("left", null, () => Page(-1), 14, "inspect-step");
            inspectNewer.name = "inspect-newer";
            inspectNewer.tooltip = "Mais recentes";
            inspectOlder = Ui.IconButton("right", null, () => Page(1), 14, "inspect-step");
            inspectOlder.name = "inspect-older";
            inspectOlder.tooltip = "Mais antigas";
            inspectPages.Add(inspectNewer);
            inspectPages.Add(inspectPage = Ui.Text("", "inspect-count"));
            inspectPages.Add(inspectOlder);
            past.Add(inspectPages);
            inspectBody.Add(past);
        }

        static VisualElement PassedRow()
        {
            var row = Ui.Button("", null, "inspect-row");
            row.Add(Ui.Box("inspect-pic"));
            var words = Ui.Box("inspect-words");
            foreach (string look in new[] { "inspect-size", "inspect-stuff", "inspect-order" }) words.Add(Ui.Text("", look));
            row.Add(words);
            var when = Ui.Box("inspect-when");
            when.Add(Ui.Text("", "inspect-time"));
            when.Add(Ui.Text("", "inspect-day"));
            when.Add(new Icon("pause", 12));
            row.Add(when);
            row.clicked += () => (row.userData as Action)?.Invoke();
            return row;
        }

        void Passed(VisualElement row, Inspector v, int i)
        {
            var e = passed[i];
            var kind = v.log.kinds[e.kind];
            // Conta-se da primeira, para a escolha não mudar quando passam outras.
            int n = pastEnd - 1 - pastPage * PastPage - i;
            row.name = "inspect-row-" + i;
            row.userData = (Action)(() => { chosenPiece = chosenPiece == n ? -1 : n; inspectList.RefreshItems(); RefreshInspect(); });
            row.EnableInClassList("on", chosenPiece == n);
            var pic = row[0];
            pic.Clear();
            var small = thumbs.Part("inspecao" + ShapeText.Of(kind.shape), kind.shape);
            small.AddToClassList("inspect-small");
            pic.Add(small);
            var s = kind.shape.size * 100;
            ((Label)row[1][0]).text = $"{s.x:0} × {s.z:0} × {s.y:0} cm";
            ((Label)row[1][1]).text = string.Join(", ", PieceView.Of(kind.shape).Select(m => m.ToString()).Concat(Sanding.Finish(kind.shape).Select(f => f.text.ToLower())).Concat(PieceView.Paint(kind.shape).Select(p => FaceTag.PaintNames[p].ToLower()))) + " · " + BeltRules.Kg(BeltRules.Kilos(kind.shape));
            ((Label)row[1][2]).text = kind.name ?? "Sem pedido igual";
            row[1][2].EnableInClassList("none", kind.name == null);
            var (day, time) = InspectionLog.When(e.at);
            ((Label)row[2][0]).text = time;
            ((Label)row[2][1]).text = "Dia " + day;
            row[2][2].style.visibility = e.held ? Visibility.Visible : Visibility.Hidden;
            row.tooltip = e.held ? "Esteve parada. Clica para a ver em grande" : "Seguiu sem parar. Clica para a ver em grande";
        }

        string NameOf(Inspector v)
        {
            var all = game.grid.entities.FindAll(e => e is Inspector);
            return all.Count > 1 ? "Inspeção " + (all.IndexOf(v) + 1) : "Inspeção";
        }

        static (string kind, string icon, string text) StateOf(Inspector v) =>
            v.off ? ("hm", "pause", "Desligada")
            : v.Holding ? ("hm", "pause", "Peça parada")
            : v.Blocked ? ("no", "warn", v.Refused != null ? "O tapete não serve" : "Saída tapada")
            : v.Busy ? ("ok", "play", "A trabalhar")
            : ("hm", "pause", "À espera de peças");

        string WhyOf(Inspector v) =>
            v.off || v.Holding || !v.Blocked ? ""
            : v.Refused is string no ? $"Na saída: {no}."
            : game.grid[v.OutCell] == null ? "Falta um tapete à saída." : "O tapete da saída está cheio ou virado para outro lado.";
    }
}
