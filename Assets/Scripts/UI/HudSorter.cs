using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Cond = Factory.SorterRules.Cond;
using Value = Factory.SorterRules.Value;
using Known = Factory.SortPieces.Known;

namespace Factory
{
    /// <summary>
    /// A página do separador: à esquerda a máquina e as três saídas, ao meio as regras, e à direita as peças ou o que se pode escolher para a
    /// condição que está aberta. O aspeto e os textos são os do desenho aprovado, na página "Separador" dos menus.
    /// </summary>
    public sealed partial class Hud
    {
        Sorter sorting;
        VisualElement sortPage, sortMid, sortSide, sortSaid, sortInfo, sortScene;
        readonly List<Action> sortLive = new List<Action>();
        const int NoRule = -2, Rest = -1;
        /// <summary>A regra aberta, ou a lista (NoRule), e a condição escolhida nela: o grupo e o lugar.</summary>
        int sortOpen = NoRule, sortGroup, sortCond;
        SortField sortTab;
        string sortFind = "", sortKey;
        float sortSaidLeft;
        List<Known> sortKnown = new List<Known>();
        Camera sortCam;
        RenderTexture sortImage;
        GameObject sortArrows;
        string sortArrowsKey;

        // O desenho está feito num ecrã de 1920 por 1080, e o jogo mede-se em 1600 por 900. Esta página é do tamanho do desenho.
        static float Z(float drawn) => drawn * 5 / 6;
        static readonly int[] sortWays = { Sorter.Left, Sorter.Front, Sorter.Right };
        static readonly string[] sortNames = { "Em frente", "Esquerda", "Direita" };
        static readonly Color[] sortColours = { new Color32(0x4F, 0xD0, 0xC8, 255), new Color32(0xB7, 0x9B, 0xFF, 255), new Color32(0xFF, 0x9C, 0x5A, 255) };
        static readonly string[] sortTabs = { "Peças", "Forma", "Cor", "Material", "Peso", "Estado", "Pedido", "Sinal" };
        static readonly Color SortBack = new Color32(0x1D, 0x20, 0x25, 255), SortRow = new Color32(0x24, 0x27, 0x2C, 255), SortDeep = new Color32(0x14, 0x17, 0x1B, 255), SortLit = new Color32(0x3C, 0x37, 0x2A, 255), SortBad = new Color32(0x4D, 0x28, 0x26, 255);

        void RefreshSorter()
        {
            var k = ringKey != null && !pageShut && !DrawerOpen ? shown as Sorter : null;
            var eye = eyeOpen && !DrawerOpen && SenseShown is { kind: SenseKind.Câmara } s ? s : null;
            if (k != sorting || eye != eyeing)
            {
                if (Ruling != null) LeaveSorter();
                (sorting, eyeing) = (k, eye);
                if (Ruling != null) OpenSorter();
            }
            if (Ruling == null) return;
            foreach (var a in sortLive) a();
            // Uma máquina mudou, ou passou uma peça nova: a lista refaz-se, mas nunca a meio de um clique ou da escrita.
            if (Clicking || Typing) return;
            string key = SortPieces.Key(SeenHere);
            if (key == sortKey) return;
            sortKey = key;
            sortKnown = SortPieces.All(SeenHere);
            FillSorter();
        }

        /// <summary>As regras que a página está a mostrar: as do separador, ou a da câmara, que tem só uma e não tem saídas.</summary>
        SorterRules Ruling => sorting?.rules ?? eyeing?.rules;
        List<(string name, PartShape shape)> SeenHere => sorting != null ? sorting.seen : eyeing.seen;

        void CloseSorter()
        {
            if (game.Walking) { ShowCard(null); return; }
            if (eyeing != null) eyeOpen = false; else pageShut = true;
            RefreshRing(true);
        }

        void LeaveSorter()
        {
            // As linhas em que não se escolheu nada não ficam.
            Ruling.Tidy();
            sorting?.Changed();
            eyeing?.Changed();
            sortPage?.RemoveFromHierarchy();
            (sortPage, sortInfo, sortScene) = (null, null, null);
            sortLive.Clear();
            if (sortCam) { sortCam.targetTexture = null; UnityEngine.Object.Destroy(sortCam.gameObject); }
            if (sortImage) { sortImage.Release(); UnityEngine.Object.Destroy(sortImage); }
            if (sortArrows) Kit.DestroyTree(sortArrows);
            (sortCam, sortImage, sortArrows, sortArrowsKey) = (null, null, null, null);
        }

        void OpenSorter()
        {
            var k = sorting;
            (sortOpen, sortFind, sortSaidLeft) = (NoRule, "", 0);
            if (eyeing != null)
            {
                // Abre logo na regra dela.
                if (Ruling.rules.Count == 0) Ruling.rules.Add(new SorterRules.Rule { groups = { new SorterRules.Group { conds = { new Cond() } } } });
                sortOpen = 0;
                PickCond(0, 0);
            }
            sortKey = SortPieces.Key(SeenHere);
            sortKnown = SortPieces.All(SeenHere);
            ClearToast();
            sortPage = new VisualElement { name = "sorter", pickingMode = PickingMode.Position };
            Place(sortPage, top: Z(24), width: Z(1872), height: Z(807));
            (sortPage.style.left, sortPage.style.marginLeft) = (Length.Percent(50), -Z(936));
            (sortPage.style.backgroundColor, sortPage.style.color) = (SortBack, Words);
            Border(sortPage, Z(4), Gold);
            Round(sortPage, Z(14));
            // As setas e W, A, S e D não saltam entre os botões.
            sortPage.RegisterCallback<NavigationMoveEvent>(e => { e.StopPropagation(); sortPage.focusController?.IgnoreEvent(e); }, TrickleDown.TrickleDown);
            root.Insert(root.IndexOf(factoryUi) + 1, sortPage);
            if (k != null) { Head(k); LeftSide(k); } else { EyeHead(eyeing); EyeSide(eyeing); }
            sortPage.Add(sortMid = Place(new VisualElement { name = "sorter-rules" }, Z(484), Z(112), width: Z(640), height: Z(669)));
            sortPage.Add(sortSide = Place(new VisualElement { name = "sorter-side" }, Z(1142), Z(112), width: Z(702), height: Z(669)));
            var said = Say("", Z(30));
            sortSaid = Place(Ui.Box("row"), top: Z(36));
            (sortSaid.style.left, sortSaid.style.right, sortSaid.style.justifyContent, sortSaid.style.display) = (0, 0, Justify.Center, DisplayStyle.None);
            sortSaid.pickingMode = PickingMode.Ignore;
            (said.name, said.style.backgroundColor, said.style.paddingLeft, said.style.paddingRight, said.style.paddingTop, said.style.paddingBottom) = ("sorter-said", SortBack, Z(26), Z(26), Z(12), Z(12));
            Border(said, Z(3), Gold);
            Round(said, Z(12));
            sortSaid.Add(said);
            sortPage.Add(sortSaid);
            FillSorter();
            if (k != null) SorterScene(k.cell, k.rot, 0.45f); else SorterScene(eyeing.belt.cell, Gauge.Way(eyeing.belt), 0.95f);
        }

        // ---------- A página da câmara ----------

        void EyeHead(Sense s)
        {
            var top = Place(Ui.Box("row"), Z(26), Z(24), Z(24), height: Z(70));
            top.style.alignItems = Align.Center;
            var title = Bold(s.Name, 50);
            title.style.marginRight = Z(24);
            top.Add(title);
            top.Add(LiveBox(sortLive, () => s.On + (s.Last == null ? "?" : ""), () =>
            {
                var pill = Ui.Box("row");
                pill.name = "eye-state";
                (pill.style.height, pill.style.alignItems, pill.style.paddingLeft, pill.style.paddingRight) = (Z(62), Align.Center, Z(28), Z(28));
                (pill.style.backgroundColor, pill.style.color) = s.On ? ((Color)new Color32(0x27, 0x3D, 0x2F, 255), Fine) : ((Color)new Color32(0x40, 0x3A, 0x26, 255), Gold);
                Round(pill, Z(31));
                pill.Add(Mark(s.On ? "check" : "pause", Z(30), Z(18)));
                pill.Add(Say(s.Last == null ? "À espera de peças" : s.On ? "Ligada" : "Desligada", Z(35)));
                return pill;
            }));
            top.Add(Ui.Box("grow"));
            var close = Tap("sorter-close", CloseSorter, SortBack, Inset, Z(9));
            (close.style.width, close.style.height, close.style.marginLeft, close.tooltip) = (Z(56), Z(56), Z(24), "Fechar (Esc)");
            close.Add(new Icon("x", Z(34)));
            top.Add(close);
            sortPage.Add(top);
        }

        void EyeSide(Sense s)
        {
            var left = Place(new VisualElement { name = "sorter-left" }, Z(26), Z(112), width: Z(440), height: Z(669));
            sortScene = new VisualElement { name = "sorter-scene" };
            (sortScene.style.height, sortScene.style.overflow, sortScene.style.backgroundColor) = (Z(420), Overflow.Hidden, (Color)new Color32(0x3A, 0x49, 0x58, 255));
            Round(sortScene, Z(14));
            left.Add(sortScene);
            left.Add(LiveBox(sortLive, () => (s.Last == null ? "" : ShapeText.Of(s.Last).GetHashCode() + "|" + s.On) + sortKey?.Length, () =>
            {
                var r = Ui.Box("row");
                r.name = "eye-last";
                (r.style.height, r.style.marginTop, r.style.alignItems, r.style.paddingLeft, r.style.paddingRight, r.style.backgroundColor) = (Z(130), Z(12), Align.Center, Z(12), Z(16), SortRow);
                Round(r, Z(12));
                if (s.Last == null) { var none = Say("Ainda não passou nenhuma peça", Z(27), Faint); none.style.marginLeft = Z(10); r.Add(none); return r; }
                r.Add(Sized(PieceImage(s.Last), 100, 92, 14));
                var text = Ui.Box();
                (text.style.flexGrow, text.style.flexShrink, text.style.flexBasis) = (1, 1, 0);
                text.Add(Say("Última peça", Z(25), Faint));
                text.Add(Cut(Bold(SeenName(s), 30)));
                r.Add(text);
                var i = Mark(s.On ? "check" : "x", Z(40));
                i.style.color = s.On ? Fine : Wrong;
                r.Add(i);
                return r;
            }));
            sortPage.Add(left);
        }

        void Told(string text)
        {
            ((Label)sortSaid[0]).text = text;
            sortSaid.style.display = DisplayStyle.Flex;
            sortSaidLeft = 2.4f;
        }

        // ---------- Peças pequenas ----------

        static VisualElement ZBtn(string name, string icon, string text, Action click, float tall, float font, Color back, Color over, bool works = true, float side = 26)
        {
            var b = Tap(name, click, back, over, Z(10), works);
            b.style.height = Z(tall);
            b.style.paddingLeft = b.style.paddingRight = Z(side);
            if (icon != null) b.Add(Mark(icon, Z(font - 3), text == null ? 0 : Z(14)));
            if (text != null) b.Add(Say(text, Z(font)));
            return b;
        }

        static VisualElement ZBtn(string name, string icon, string text, Action click, float tall = 64, float font = 33, bool works = true, float side = 26) => ZBtn(name, icon, text, click, tall, font, Slab, SlabOver, works, side);

        static Icon WayIcon(int way, float size)
        {
            var i = new Icon("up", Z(size));
            i.style.rotate = new Rotate(way == Sorter.Front ? 0 : way == Sorter.Left ? -90 : 90);
            return i;
        }

        /// <summary>O quadrado com a seta da saída, na cor dela.</summary>
        static VisualElement WayMark(int way, float size = 50)
        {
            var b = Ui.Box();
            (b.style.width, b.style.height, b.style.flexShrink, b.style.alignItems, b.style.justifyContent) = (Z(size), Z(size), 0, Align.Center, Justify.Center);
            (b.style.backgroundColor, b.style.color) = (sortColours[way], Dark);
            Round(b, Z(10));
            b.Add(WayIcon(way, 30));
            return b;
        }

        static VisualElement Sized(VisualElement pic, float wide, float tall, float after = 0)
        {
            (pic.style.width, pic.style.height, pic.style.flexShrink, pic.style.flexGrow, pic.style.alignSelf, pic.style.marginRight) = (Z(wide), Z(tall), 0, 0, Align.Center, Z(after));
            pic.style.backgroundColor = Color.clear;
            pic.pickingMode = PickingMode.Ignore;
            return pic;
        }

        VisualElement PieceImage(PartShape s) => s == null ? new Icon("box", 20) : thumbs.Made("sort" + ShapeText.Of(s).GetHashCode(), "", s);

        static readonly Dictionary<string, PartShape> plains = new Dictionary<string, PartShape>();
        /// <summary>Uma peça simples só para mostrar uma forma ou um material.</summary>
        static PartShape PlainShape(string form, Substance of)
        {
            string key = form + of;
            if (plains.TryGetValue(key, out var s)) return s;
            List<Poly> Drum(float r, float h) => Solid.Cylinder(new V3d(0, -h / 2, 0), new V3d(0, h / 2, 0), r, 40, FaceTag.Raw);
            List<Poly> p;
            if (form == "Rampa")
            {
                V3d a = new V3d(-.5, -.5, -.5), b = new V3d(.5, -.5, -.5), c = new V3d(-.5, .5, -.5), z = new V3d(0, 0, 1);
                Poly Face(params V3d[] v) => new Poly(v, FaceTag.Raw);
                p = new List<Poly> { Face(a, c, b), Face(a + z, b + z, c + z), Face(a, b, b + z, a + z), Face(a, a + z, c + z, c), Face(b, c, c + z, b + z) };
                // Todas têm de olhar para fora.
                for (int i = 0; i < p.Count; i++) if (p[i].plane.Distance(new V3d(-.2, -.2, 0)) > 0) { var v = (V3d[])p[i].v.Clone(); Array.Reverse(v); p[i] = new Poly(v, FaceTag.Raw); }
            }
            else p = form switch
            {
                "Placa" => Solid.Box(1, 0.14, 1, FaceTag.Raw), "Barra" => Solid.Box(1.3, 0.2, 0.2, FaceTag.Raw), "Cilindro" => Drum(0.3f, 1), "Disco" => Drum(0.5f, 0.26f), "Varão" => Drum(0.09f, 1.2f), _ => Solid.Box(1, 1, 1, FaceTag.Raw)
            };
            return plains[key] = new PartShape(p, out _, of);
        }

        /// <summary>A imagem de uma coisa que se escolhe.</summary>
        VisualElement Mini(SortField f, Value v, float wide, float tall, float after = 0)
        {
            switch (f)
            {
                case SortField.Peça: return Sized(PieceImage(SortPieces.Find(v)), wide, tall, after);
                case SortField.Forma:
                    var like = v.key == SortRead.Other ? sortKnown.Find(p => SortRead.Of(p.shape).form == v.key)?.shape : PlainShape(v.key, Substance.Alumínio);
                    return Sized(like == null ? new Icon("box", 20) : thumbs.Made("forma" + v.key, "", like), wide, tall, after);
                case SortField.Material:
                    var of = (Substance)int.Parse(v.key);
                    return Sized(thumbs.Made("material" + of, "", PlainShape("Cubo", of)), wide, tall, after);
                case SortField.Cor:
                    int ink = int.Parse(v.key);
                    var c = Ui.Box();
                    Sized(c, wide, tall, after);
                    Round(c, Z(wide > 60 ? 12 : 8));
                    Border(c, Z(2), new Color(1, 1, 1, 0.2f));
                    c.style.overflow = Overflow.Hidden;
                    if (ink >= 0) { c.style.backgroundColor = Paints.Of(ink); return c; }
                    // Sem tinta: às riscas.
                    c.style.backgroundColor = Slab;
                    c.generateVisualContent += g =>
                    {
                        var r = c.contentRect;
                        var pen = g.painter2D;
                        (pen.strokeColor, pen.lineWidth) = (new Color32(0x77, 0x7C, 0x83, 255), Z(6));
                        for (float x = -r.height; x < r.width + r.height; x += Z(17)) { pen.BeginPath(); pen.MoveTo(new Vector2(x, r.height)); pen.LineTo(new Vector2(x + r.height, 0)); pen.Stroke(); }
                    };
                    return c;
                case SortField.Pedido:
                case SortField.Sinal:
                    var p = new Icon(f == SortField.Pedido ? v.key == "1" ? "box" : "shelf" : game.senses.Find(int.Parse(v.key)) is Sense s ? senseIcons[(int)s.kind] : "warn", Z(tall > 50 ? 60 : 32));
                    (p.style.color, p.style.marginRight, p.style.flexShrink) = (Gold, Z(after), 0);
                    return p;
                case SortField.Estado:
                    var i = new Icon(v.key == "1" ? "check" : "x", Z(tall > 50 ? 60 : 34));
                    (i.style.color, i.style.marginRight, i.style.flexShrink) = (v.key == "1" ? Fine : Wrong, Z(after), 0);
                    return i;
                default:
                    var w = new Icon("gauge", Z(34));
                    (w.style.marginRight, w.style.flexShrink) = (Z(after), 0);
                    return w;
            }
        }

        string NameOf(SortField f, Value v) => (f switch
        {
            SortField.Peça => sortKnown.Find(p => p.key == v.key)?.name ?? v.name ?? "Peça",
            SortField.Forma => v.key == SortRead.Other ? "Outra forma" : v.key,
            SortField.Cor => v.key == "-1" ? "Sem tinta" : Paints.Name(int.Parse(v.key)),
            SortField.Material => ((Substance)int.Parse(v.key)).ToString(),
            SortField.Pedido => v.key == "1" ? "Peça do pedido" : "Material do pedido",
            SortField.Sinal => game.senses.Find(int.Parse(v.key))?.Name ?? "Sinal apagado",
            _ => v.key == "1" ? "Certa" : "Errada"
        }).Replace('<', '‹');

        const string InGold = "<color=#FFC420>";
        /// <summary>O que a condição diz: «Azul ou Verde», «mais de 50 kg».</summary>
        string Says(Cond c, bool weigh = true)
        {
            if (c.Field == SortField.Peso) return (!weigh ? "" : c.not ? "até " : "mais de ") + c.kilos + " kg";
            bool signal = c.Field == SortField.Sinal;
            string or = $" {InGold}{(!c.not ? "ou" : signal ? "e" : "nem")}</color> ";
            var names = c.values.ConvertAll(v => NameOf(c.Field, v));
            string says = names.Count > 2 ? names[0] + $"{or}+{names.Count - 1}" : string.Join(or, names);
            return signal && weigh ? says + (c.not ? " desligado" : " ligado") : says;
        }

        static string RuleName(int i) => i < 0 ? "O resto" : "Regra " + (i + 1);

        // ---------- O cimo ----------

        void Head(Sorter k)
        {
            var top = Place(Ui.Box("row"), Z(26), Z(24), Z(24), height: Z(70));
            top.style.alignItems = Align.Center;
            var title = LiveText(sortLive, () => NameOf(k));
            (title.style.fontSize, title.style.unityFontStyleAndWeight, title.style.marginRight, title.style.color) = (Z(50), FontStyle.Bold, Z(20), Words);
            top.Add(title);
            top.Add(LiveBox(sortLive, () => StateOf(k).text + WhyOf(k), () =>
            {
                var (kind, icon, text) = StateOf(k);
                var pill = Ui.Box("row");
                (pill.name, pill.tooltip, pill.pickingMode) = ("sorter-state", WhyOf(k), PickingMode.Position);
                (pill.style.height, pill.style.alignItems, pill.style.paddingLeft, pill.style.paddingRight) = (Z(62), Align.Center, Z(28), Z(28));
                (pill.style.backgroundColor, pill.style.color) = kind == "ok" ? ((Color)new Color32(0x27, 0x3D, 0x2F, 255), Fine) : kind == "no" ? ((Color)SortBad, Wrong) : (new Color32(0x40, 0x3A, 0x26, 255), Gold);
                Round(pill, Z(31));
                pill.Add(Mark(icon, Z(30), Z(18)));
                pill.Add(Say(text, Z(35)));
                return pill;
            }));
            top.Add(Ui.Box("grow"));
            top.Add(ZBtn("sorter-details", "list", "Detalhes", () => SorterInfo(k)));
            var power = LiveBox(sortLive, () => k.shut.ToString(), () =>
            {
                var b = k.shut ? ZBtn("sorter-power", "play", "Ligar", Power, 64, 33, Gold, GoldOver) : ZBtn("sorter-power", "pause", "Parar", Power, 64, 33, Stop, new Color32(0xF2, 0x5C, 0x3F, 255));
                if (k.shut) b.style.color = Panel;
                return b;
            });
            void Power() { game.SwitchThings(new[] { k }, k.shut); foreach (var a in sortLive) a(); }
            power.style.marginLeft = Z(20);
            top.Add(power);
            var close = Tap("sorter-close", CloseSorter, SortBack, Inset, Z(9));
            (close.style.width, close.style.height, close.style.marginLeft, close.tooltip) = (Z(56), Z(56), Z(24), "Fechar (Esc)");
            close.Add(new Icon("x", Z(34)));
            top.Add(close);
            sortPage.Add(top);
        }

        /// <summary>O que gasta e o que devolve.</summary>
        void SorterInfo(Sorter k)
        {
            if (sortInfo != null) { sortInfo.RemoveFromHierarchy(); sortInfo = null; return; }
            sortInfo = Place(new VisualElement { name = "sorter-info", pickingMode = PickingMode.Position }, right: Z(24), top: Z(106), width: Z(560));
            sortInfo.style.backgroundColor = Inset;
            sortInfo.style.paddingLeft = sortInfo.style.paddingRight = Z(26);
            sortInfo.style.paddingTop = sortInfo.style.paddingBottom = Z(18);
            Border(sortInfo, Z(3), Gold);
            Round(sortInfo, Z(14));
            void Row(string name, string value)
            {
                var r = Line(Say(name, Z(29), Faint), Ui.Box("grow"), Say(value, Z(29)));
                (r.style.height, r.style.alignItems) = (Z(50), Align.Center);
                sortInfo.Add(r);
            }
            Row("Luz a trabalhar", Ui.Euro((int)Balance.SorterLight) + " por dia");
            Row("Luz à espera de peças", Ui.Euro((int)Balance.SorterIdle) + " por dia");
            Row("Desgaste", "Nenhum");
            Row("Maior peça", "143 × 143 × 143 cm");
            Row("Recebes, se a venderes", Ui.Euro(k.Refund));
            sortPage.Add(sortInfo);
        }

        // ---------- À esquerda ----------

        void LeftSide(Sorter k)
        {
            var left = Place(new VisualElement { name = "sorter-left" }, Z(26), Z(112), width: Z(440), height: Z(669));
            sortScene = new VisualElement { name = "sorter-scene" };
            (sortScene.style.height, sortScene.style.overflow, sortScene.style.backgroundColor) = (Z(318), Overflow.Hidden, (Color)new Color32(0x3A, 0x49, 0x58, 255));
            Round(sortScene, Z(14));
            left.Add(sortScene);
            foreach (int w in sortWays)
            {
                int way = w;
                var box = LiveBox(sortLive, () => k.End(way) + k.rules.Uses(way), () =>
                {
                    string end = k.End(way);
                    bool bad = end == null && k.rules.Uses(way);
                    var r = Ui.Box("row");
                    r.name = "sorter-exit-" + way;
                    (r.style.height, r.style.marginTop, r.style.alignItems, r.style.paddingLeft, r.style.paddingRight, r.style.backgroundColor) = (Z(66), Z(8), Align.Center, Z(8), Z(16), bad ? SortBad : SortRow);
                    Round(r, Z(12));
                    if (bad) r.AddToClassList("bad");
                    r.Add(WayMark(way));
                    var name = Say(sortNames[way], Z(30));
                    (name.style.marginLeft, name.style.unityFontStyleAndWeight, name.style.flexShrink) = (Z(12), FontStyle.Bold, 0);
                    r.Add(name);
                    var where = Cut(Say(end ?? "Sem tapete", Z(23), bad ? Wrong : Faint));
                    (where.style.marginLeft, where.style.marginRight, where.style.flexGrow, where.style.flexShrink, where.style.flexBasis, where.tooltip) = (Z(10), Z(8), 1, 1, 0, end);
                    r.Add(where);
                    var many = Say(k.By[way].ToString("N0", Pt), Z(30));
                    (many.name, many.style.unityFontStyleAndWeight) = ("sorter-count-" + way, FontStyle.Bold);
                    r.Add(many);
                    return r;
                });
                sortLive.Add(() => { if (left.Q<Label>("sorter-count-" + way) is Label l && k.By[way].ToString("N0", Pt) is string n && l.text != n) l.text = n; });
                left.Add(box);
            }
            left.Add(LiveBox(sortLive, () => (k.Last == null ? "" : ShapeText.Of(k.Last).GetHashCode() + "|" + k.Rule(k.Last)) + sortKey?.Length, () =>
            {
                var r = Ui.Box("row");
                r.name = "sorter-last";
                (r.style.height, r.style.marginTop, r.style.alignItems, r.style.paddingLeft, r.style.paddingRight, r.style.backgroundColor) = (Z(113), Z(8), Align.Center, Z(10), Z(14), SortRow);
                Round(r, Z(12));
                if (k.Last == null) { var none = Say("Ainda não passou nenhuma peça", Z(27), Faint); none.style.marginLeft = Z(10); r.Add(none); return r; }
                r.Add(Sized(PieceImage(k.Last), 84, 76, 14));
                var text = Ui.Box();
                (text.style.flexGrow, text.style.flexShrink, text.style.flexBasis) = (1, 1, 0);
                text.Add(Say("Última peça", Z(23), Faint));
                string now = ShapeText.Of(k.Last);
                var name = Cut(Say((sortKnown.Find(p => p.text == now)?.name ?? NameOf(k.Last)).Replace('<', '‹'), Z(30)));
                name.style.unityFontStyleAndWeight = FontStyle.Bold;
                text.Add(name);
                text.Add(Say($"{BeltRules.Kg(BeltRules.Kilos(k.Last))}, {RuleName(k.Rule(k.Last)).ToLower()}", Z(23)));
                r.Add(text);
                return r;
            }));
            sortPage.Add(left);
        }

        // ---------- As regras ----------

        SorterRules.Rule OpenRule => Ruling is SorterRules all && sortOpen >= 0 && sortOpen < all.rules.Count ? all.rules[sortOpen] : null;
        Cond OpenCond => OpenRule is SorterRules.Rule r && sortGroup < r.groups.Count && sortCond < r.groups[sortGroup].conds.Count ? r.groups[sortGroup].conds[sortCond] : null;

        /// <summary>Abre a condição escolhida: o lado direito mostra o que ela pergunta.</summary>
        void PickCond(int g, int c)
        {
            (sortGroup, sortCond, sortFind) = (g, c, "");
            if (OpenCond is Cond now) sortTab = now.Field;
        }

        void OpenRuleAt(int i)
        {
            sortOpen = i;
            PickCond(0, 0);
            FillSorter();
        }

        /// <summary>Depois de cada mudança: a máquina volta a olhar para as peças, e a página acerta-se.</summary>
        void RulesChanged()
        {
            sorting?.Changed();
            eyeing?.Changed();
            FillSorter();
            foreach (var a in sortLive) a();
        }

        void NewRule()
        {
            var all = sorting.rules;
            all.Tidy();
            if (all.rules.Count >= SorterRules.Most) return;
            all.rules.Add(new SorterRules.Rule { way = all.rest == Sorter.Left ? Sorter.Front : Sorter.Left, groups = { new SorterRules.Group { conds = { new Cond() } } } });
            sortOpen = all.rules.Count - 1;
            PickCond(0, 0);
            RulesChanged();
        }

        void BackToRules()
        {
            if (sorting.rules.Tidy() > 0) Told("A regra vazia não ficou");
            sortOpen = NoRule;
            RulesChanged();
        }

        void FillSorter()
        {
            if (Ruling == null || sortPage == null) return;
            if (sortOpen >= 0 && OpenRule == null) sortOpen = NoRule;
            var at = sortMid.Q<ScrollView>()?.scrollOffset ?? default;
            bool same = sortMid.userData is int was && was == sortOpen;
            sortMid.Clear();
            sortMid.userData = sortOpen;
            if (sortOpen == NoRule) RuleList(); else RuleOpen();
            if (same && sortMid.Q<ScrollView>() is ScrollView s) s.schedule.Execute(() => s.scrollOffset = at);
            FillSide();
        }

        static ScrollView ZScroll()
        {
            var s = Scroll();
            (s.style.flexGrow, s.style.flexShrink, s.style.flexBasis) = (1, 1, 0);
            s.verticalScroller.style.width = Z(12);
            return s;
        }

        static VisualElement Bar(params VisualElement[] all)
        {
            var r = Line(all);
            (r.style.height, r.style.alignItems, r.style.flexShrink) = (Z(56), Align.Center, 0);
            return r;
        }

        static Label Bold(string text, float size) { var l = Say(text, Z(size)); l.style.unityFontStyleAndWeight = FontStyle.Bold; return l; }

        void RuleList()
        {
            var k = sorting;
            sortMid.Add(Bar(Bold("Para onde vai cada peça", 35)));
            var list = ZScroll();
            for (int i = 0; i <= k.rules.rules.Count; i++)
            {
                int n = i < k.rules.rules.Count ? i : Rest;
                var b = Tap("sorter-rule-" + (n < 0 ? "rest" : n.ToString()), () => OpenRuleAt(n), Inset, Slab, Z(14));
                (b.style.minHeight, b.style.marginTop, b.style.paddingLeft, b.style.paddingRight, b.style.paddingTop, b.style.paddingBottom, b.style.justifyContent) = (Z(88), Z(9), Z(14), Z(14), Z(9), Z(12), Justify.FlexStart);
                var num = Say(n < 0 ? "" : (n + 1).ToString(), Z(32), Faint);
                (num.style.width, num.style.unityTextAlign, num.style.marginRight, num.style.flexShrink) = (Z(34), TextAnchor.MiddleCenter, Z(12), 0);
                b.Add(num);
                var say = Ui.Box();
                (say.style.flexGrow, say.style.flexShrink, say.style.flexBasis, say.style.marginRight) = (1, 1, 0, Z(12));
                if (n < 0) say.Add(Bold(k.rules.rules.Count > 0 ? "O resto" : "Todas as peças", 30)); else Phrase(say, k.rules.rules[n]);
                b.Add(say);
                b.Add(WayMark(k.rules.WayOf(n)));
                list.Add(b);
            }
            sortMid.Add(list);
            var add = ZBtn("sorter-new", "plus", "Nova regra", NewRule, 60, 33, Gold, GoldOver, k.rules.rules.Count < SorterRules.Most);
            (add.style.color, add.style.marginTop, add.tooltip) = (Panel, Z(10), k.rules.rules.Count < SorterRules.Most ? null : $"Cabem {SorterRules.Most} regras");
            sortMid.Add(add);
        }

        static Label Joined(string word)
        {
            var l = Say(word, Z(28), Gold);
            (l.style.marginRight, l.style.marginTop, l.style.flexShrink) = (Z(9), Z(3), 0);
            return l;
        }

        /// <summary>A regra numa frase, com uma linha por grupo.</summary>
        void Phrase(VisualElement to, SorterRules.Rule r)
        {
            var groups = r.groups.Where(g => g.conds.Exists(c => c.Full)).ToList();
            if (groups.Count == 0) { to.Add(Say("Ainda sem nada escolhido", Z(30), Faint)); return; }
            for (int g = 0; g < groups.Count; g++)
            {
                var row = Line();
                (row.style.flexWrap, row.style.alignItems) = (Wrap.Wrap, Align.Center);
                if (g > 0) row.Add(Joined("ou"));
                bool first = true;
                foreach (var c in groups[g].conds.Where(c => c.Full))
                {
                    if (!first) row.Add(Joined("e"));
                    first = false;
                    var chip = Ui.Box("row");
                    (chip.style.height, chip.style.maxWidth, chip.style.alignItems, chip.style.paddingLeft, chip.style.paddingRight, chip.style.marginRight, chip.style.marginTop, chip.style.backgroundColor) =
                        (Z(50), Z(470), Align.Center, Z(9), Z(14), Z(9), Z(4), Panel);
                    Round(chip, Z(10));
                    chip.style.overflow = Overflow.Hidden;
                    if (c.not && c.Field is not (SortField.Peso or SortField.Sinal)) { var no = Say("não", Z(27), Gold); no.style.marginRight = Z(9); chip.Add(no); }
                    chip.Add(Mini(c.Field, c.values.FirstOrDefault(), 36, 34, 9));
                    var text = Cut(Say(Says(c), Z(28)));
                    text.style.flexShrink = 1;
                    chip.Add(text);
                    row.Add(chip);
                }
                to.Add(row);
            }
        }

        void RuleOpen()
        {
            var all = Ruling;
            bool rest = sortOpen < 0, eye = eyeing != null;
            var r = OpenRule;

            // ---------- O nome e a ordem ----------
            var back = ZBtn("sorter-back", "back", "Regras", BackToRules, 54, 29, true, 14);
            var name = Bold(rest && all.rules.Count == 0 ? "Todas as peças" : RuleName(sortOpen), 35);
            name.style.marginLeft = Z(18);
            var bar = eye ? Bar(Bold("Liga quando a peça", 35)) : Bar(back, name, Ui.Box("grow"));
            if (!rest && !eye)
            {
                VisualElement Square(string id, string icon, string tip, Action click, bool works = true)
                {
                    var b = ZBtn(id, icon, null, click, 54, 29, works, 0);
                    (b.style.width, b.style.marginLeft, b.tooltip) = (Z(54), Z(10), tip);
                    return b;
                }
                void Move(int by) { (all.rules[sortOpen], all.rules[sortOpen + by]) = (all.rules[sortOpen + by], all.rules[sortOpen]); sortOpen += by; RulesChanged(); }
                bar.Add(Square("sorter-up", "up", "Vale antes", () => Move(-1), sortOpen > 0));
                var down = Square("sorter-down", "up", "Vale depois", () => Move(1), sortOpen < all.rules.Count - 1);
                down[0].style.rotate = new Rotate(180);
                bar.Add(down);
                bar.Add(Square("sorter-trash", "trash", "Apagar a regra", () => { all.rules.RemoveAt(sortOpen); sortOpen = NoRule; Told("Regra apagada"); RulesChanged(); }));
            }
            sortMid.Add(bar);

            // ---------- As condições ----------
            var list = ZScroll();
            list.style.marginTop = Z(9);
            if (rest)
            {
                var say = Say(all.rules.Count > 0 ? "As peças que não entram em nenhuma regra saem por aqui." : "Sem regras, todas as peças saem por aqui.", Z(30), Faint);
                (say.style.whiteSpace, say.style.marginTop, say.style.marginLeft) = (WhiteSpace.Normal, Z(12), Z(4));
                list.Add(say);
            }
            else for (int g = 0; g < r.groups.Count; g++)
            {
                if (g > 0) { var or = Say("ou", Z(28), Gold); (or.style.marginLeft, or.style.marginTop, or.style.marginBottom) = (Z(14), Z(5), Z(5)); list.Add(or); }
                var box = Ui.Box();
                (box.style.backgroundColor, box.style.paddingTop, box.style.paddingLeft, box.style.paddingRight) = (SortRow, Z(7), Z(7), Z(7));
                Round(box, Z(14));
                for (int c = 0; c < r.groups[g].conds.Count; c++) box.Add(CondRow(r, g, c));
                list.Add(box);
            }
            sortMid.Add(list);

            // ---------- Juntar ----------
            if (!rest)
            {
                var more = Line();
                (more.style.marginTop, more.style.flexShrink) = (Z(9), 0);
                void Join(string id, string text, Action click, float left)
                {
                    var b = ZBtn(id, "plus", text, click, 54, 28);
                    (b.style.flexGrow, b.style.flexBasis, b.style.marginLeft) = (1, 0, Z(left));
                    more.Add(b);
                }
                Join("sorter-and", $"{InGold}E</color> também", () =>
                {
                    int g = Mathf.Min(sortGroup, r.groups.Count - 1);
                    r.groups[g].conds.Add(new Cond { field = (int)SortField.Cor });
                    PickCond(g, r.groups[g].conds.Count - 1);
                    RulesChanged();
                    ShowCond();
                }, 0);
                Join("sorter-or", $"{InGold}OU</color> então", () =>
                {
                    r.groups.Add(new SorterRules.Group { conds = { new Cond() } });
                    PickCond(r.groups.Count - 1, 0);
                    RulesChanged();
                    ShowCond();
                }, 9);
                sortMid.Add(more);
            }

            // ---------- A saída ----------
            var ways = Line();
            if (eye) ways.style.display = DisplayStyle.None;
            (ways.style.marginTop, ways.style.flexShrink) = (Z(10), 0);
            foreach (int w in sortWays)
            {
                int way = w;
                bool on = (rest ? all.rest : r.way) == way;
                var b = Tap("sorter-way-" + way, () => { if (rest) all.rest = way; else r.way = way; RulesChanged(); }, on ? sortColours[way] : Inset, on ? sortColours[way] : Slab, Z(12));
                (b.style.height, b.style.flexGrow, b.style.flexBasis, b.style.marginLeft) = (Z(80), 1, 0, way == sortWays[0] ? 0 : Z(9));
                var arrow = WayIcon(way, 32);
                (arrow.style.color, arrow.style.marginRight) = (on ? Dark : sortColours[way], Z(12));
                b.Add(arrow);
                b.Add(Say(sortNames[way], Z(29), on ? Dark : Words));
                if (on) b.AddToClassList("on");
                ways.Add(b);
            }
            sortMid.Add(ways);

            // ---------- O que apanha ----------
            var got = Ui.Box("row");
            got.name = "sorter-gets";
            (got.style.height, got.style.marginTop, got.style.paddingLeft, got.style.paddingRight, got.style.alignItems, got.style.flexShrink, got.style.backgroundColor, got.style.overflow) = (Z(84), Z(10), Z(14), Z(14), Align.Center, 0, SortRow, Overflow.Hidden);
            Round(got, Z(12));
            var fits = sortKnown.Where(p => rest ? all.Which(p.shape) < 0 : SorterRules.Fits(r, p.shape)).ToList();
            // As que uma regra de cima já apanhou ficam no fim, apagadas.
            var mine = fits.Where(p => all.Which(p.shape) == sortOpen).ToList();
            var order = mine.Concat(fits.Except(mine)).ToList();
            var what = Say(order.Count > 0 ? "Apanha" : "Não apanha nenhuma peça", Z(25), Faint);
            what.style.marginRight = Z(14);
            got.Add(what);
            foreach (var p in order.Take(order.Count > 8 ? 7 : 8))
            {
                var pic = Sized(PieceImage(p.shape), 54, 52, 6);
                bool taken = !mine.Contains(p);
                (pic.style.opacity, pic.pickingMode, pic.tooltip) = (taken ? 0.25f : 1, PickingMode.Position, taken ? $"{p.name}: já foi na {RuleName(all.Which(p.shape)).ToLower()}" : p.name);
                if (taken) pic.AddToClassList("taken");
                got.Add(pic);
            }
            if (order.Count > 8) got.Add(Bold("+" + (order.Count - 7), 25));
            sortMid.Add(got);
        }

        /// <summary>A linha acabada de juntar pode ficar fora do que se vê.</summary>
        void ShowCond() => sortMid.schedule.Execute(() => { if (sortMid.Q<ScrollView>() is ScrollView s && s.Q("sorter-cond-on") is VisualElement e) s.ScrollTo(e); }).StartingIn(30);

        VisualElement CondRow(SorterRules.Rule r, int g, int i)
        {
            var c = r.groups[g].conds[i];
            bool on = g == sortGroup && i == sortCond, kilos = c.Field == SortField.Peso;
            var row = Line();
            (row.style.marginBottom, row.style.alignItems) = (Z(7), Align.Center);
            if (on) row.name = "sorter-cond-on";
            var word = Say(i == 0 ? "se" : "e", Z(28), Gold);
            (word.style.width, word.style.unityTextAlign, word.style.marginRight, word.style.flexShrink) = (Z(42), TextAnchor.MiddleCenter, Z(7), 0);
            row.Add(word);
            var no = Tap($"sorter-not-{g}-{i}", () => { c.not = !c.not; PickCond(g, i); RulesChanged(); }, c.not ? Gold : Slab, c.not ? GoldOver : SlabOver, Z(10));
            bool signal = c.Field == SortField.Sinal;
            (no.style.width, no.style.height, no.style.marginRight) = (Z(signal ? 150 : 106), Z(58), Z(7));
            no.Add(Say(kilos ? c.not ? "até" : "mais de" : signal ? c.not ? "desligado" : "ligado" : c.not ? "não é" : "é", Z(27), c.not ? Panel : Words));
            row.Add(no);
            var what = Tap($"sorter-cond-{g}-{i}", () => { PickCond(g, i); FillSorter(); }, on ? SortLit : Inset, on ? SortLit : Slab, Z(10));
            (what.style.height, what.style.flexGrow, what.style.flexShrink, what.style.flexBasis, what.style.paddingLeft, what.style.paddingRight, what.style.justifyContent, what.style.overflow) = (Z(58), 1, 1, 0, Z(12), Z(12), Justify.FlexStart, Overflow.Hidden);
            Border(what, Z(3), on ? Gold : Color.clear);
            if (!c.Full) what.Add(Say("Escolhe ao lado", Z(29), Faint));
            else
            {
                what.Add(Mini(c.Field, c.values.FirstOrDefault(), 40, 38, 10));
                var text = Cut(Say(Says(c, false), Z(29)));
                text.style.flexShrink = 1;
                what.Add(text);
            }
            row.Add(what);
            var x = Tap($"sorter-drop-{g}-{i}", () =>
            {
                r.groups[g].conds.RemoveAt(i);
                if (r.groups[g].conds.Count == 0) r.groups.RemoveAt(g);
                if (r.groups.Count == 0) r.groups.Add(new SorterRules.Group { conds = { new Cond() } });
                PickCond(0, 0);
                RulesChanged();
            }, SortRow, Slab, Z(10));
            (x.style.width, x.style.height, x.style.marginLeft, x.style.color, x.tooltip) = (Z(46), Z(58), Z(7), Faint, "Tirar");
            x.Add(new Icon("x", Z(24)));
            row.Add(x);
            return row;
        }

        // ---------- À direita ----------

        void FillSide()
        {
            var at = sortSide.Q<ScrollView>()?.scrollOffset ?? default;
            var c = OpenCond;
            string now = c == null ? "all" : sortTab + sortFind;
            bool same = sortSide.userData as string == now;
            sortSide.Clear();
            sortSide.userData = now;
            if (c == null) PieceList(); else Choices(c);
            if (same && sortSide.Q<ScrollView>() is ScrollView s) s.schedule.Execute(() => s.scrollOffset = at);
        }

        void PieceList()
        {
            var hint = Say("clica numa para ver a regra dela", Z(28), Faint);
            (hint.style.marginLeft, hint.style.marginTop) = (Z(10), Z(3));
            sortSide.Add(Bar(Bold("Peças", 35), hint));
            var list = ZScroll();
            list.style.marginTop = Z(9);
            for (int i = 0; i < sortKnown.Count; i++)
            {
                var p = sortKnown[i];
                int rule = sorting.rules.Which(p.shape);
                var b = Tap("sorter-piece-" + i, () => OpenRuleAt(rule), SortRow, Inset, Z(11));
                (b.style.height, b.style.marginBottom, b.style.paddingLeft, b.style.paddingRight, b.style.justifyContent) = (Z(62), Z(7), Z(10), Z(9), Justify.FlexStart);
                b.Add(Sized(PieceImage(p.shape), 54, 50, 12));
                var name = Cut(Bold(p.name.Replace('<', '‹'), 29));
                (name.style.flexGrow, name.style.flexShrink, name.style.flexBasis) = (1, 1, 0);
                b.Add(name);
                var of = Say(RuleName(rule), Z(25), Faint);
                of.style.marginLeft = of.style.marginRight = Z(12);
                b.Add(of);
                b.Add(WayMark(sorting.rules.WayOf(rule), 46));
                list.Add(b);
            }
            if (sortKnown.Count == 0) list.Add(Say("Aqui aparecem as peças das tuas máquinas.", Z(28), Faint));
            sortSide.Add(list);
        }

        void Choices(Cond c)
        {
            // A câmara não pergunta por outros sinais.
            int many = eyeing != null ? sortTabs.Length - 1 : sortTabs.Length;
            var tabs = Line();
            (tabs.style.backgroundColor, tabs.style.flexShrink, tabs.style.flexWrap) = (SortRow, 0, Wrap.Wrap);
            tabs.style.paddingLeft = tabs.style.paddingRight = tabs.style.paddingTop = tabs.style.paddingBottom = Z(4);
            Round(tabs, Z(12));
            for (int i = 0; i < many; i++)
            {
                var f = (SortField)i;
                bool on = f == sortTab;
                var b = Tap("sorter-tab-" + i, () => { (sortTab, sortFind) = (f, ""); FillSide(); }, on ? Gold : SortRow, on ? Gold : Inset, Z(9));
                (b.style.height, b.style.width) = (Z(54), Z((702 - 8) / 4f - 0.1f));
                b.Add(Say(sortTabs[i], Z(28), on ? Panel : Faint));
                if (on) b.AddToClassList("on");
                tabs.Add(b);
            }
            sortSide.Add(tabs);
            if (sortTab == SortField.Peso) { Weight(c); return; }

            var grid = ZScroll();
            grid.style.marginTop = Z(9);
            if (sortTab == SortField.Peça)
            {
                var find = new TextField { name = "sorter-find", maxLength = 28 };
                find.AddToClassList("mark-field");
                find.SetValueWithoutNotify(sortFind);
                find.textEdition.placeholder = "Procurar peça";
                (find.style.height, find.style.marginTop, find.style.marginLeft, find.style.marginRight, find.style.flexShrink) = (Z(56), Z(9), 0, 0, 0);
                var input = find.Q(className: "unity-text-field__input");
                (input.style.backgroundColor, input.style.color, input.style.fontSize, input.style.paddingLeft) = (SortDeep, Words, Z(29), Z(18));
                Border(input, 0, Color.clear);
                Round(input, Z(11));
                find.textSelection.cursorColor = Words;
                find.RegisterValueChangedCallback(e => { sortFind = e.newValue; Options(grid, c); });
                sortSide.Add(find);
            }
            Options(grid, c);
            sortSide.Add(grid);
        }

        /// <summary>O que há para escolher: só o que existe nas peças do jogador, e o que a condição já tem.</summary>
        List<Value> Choosable(SortField f, Cond c)
        {
            var had = c.Field == f ? c.values : new List<Value>();
            List<Value> Keys(IEnumerable<string> keys) => keys.Concat(had.Select(v => v.key)).Distinct().Select(x => new Value { key = x }).ToList();
            switch (f)
            {
                case SortField.Peça:
                    var all = sortKnown.ConvertAll(p => p.Value);
                    all.AddRange(had.Where(v => !all.Exists(o => o.key == v.key)).ToList());
                    return all;
                case SortField.Forma: return Keys(sortKnown.Select(p => SortRead.Of(p.shape).form)).OrderBy(v => Array.IndexOf(SortRead.Forms, v.key)).ToList();
                case SortField.Cor:
                    var inks = sortKnown.SelectMany(p => SortRead.Of(p.shape).colours).ToList();
                    foreach (var e in game.grid.entities) if (e is Pump p) inks.Add(p.Ink); else if (e is Vat { Ink: >= 0 } v) inks.Add(v.Ink);
                    inks.Add(-1);
                    return Keys(inks.Where(i => i < 0 || Paints.Exists(i)).Select(i => i.ToString())).OrderBy(v => int.Parse(v.key)).ToList();
                case SortField.Material:
                    var of = sortKnown.SelectMany(p => p.shape.bodies.Select(b => b.substance)).Concat(game.warehouse.shelves.Select(s => s.kind.substance)).Where(s => s != Substance.Areia);
                    return Keys(of.Select(s => ((int)s).ToString())).OrderBy(v => int.Parse(v.key)).ToList();
                case SortField.Pedido: return new List<Value> { new Value { key = "1" }, new Value { key = "2" } };
                case SortField.Sinal: return Keys(game.senses.All.Select(s => s.id.ToString()));
                default: return new List<Value> { new Value { key = "1" }, new Value { key = "0" } };
            }
        }

        void Options(ScrollView grid, Cond c)
        {
            grid.Clear();
            var f = sortTab;
            string want = Plain(sortFind.Trim());
            var all = Choosable(f, c).Where(v => f != SortField.Peça || Plain(NameOf(f, v)).Contains(want)).ToList();
            if (f == SortField.Pedido && !game.senses.HasReader) { var miss = Say("Falta um leitor de pedidos na fábrica. Está em Máquinas, Controlo.", Z(28), Gold); (miss.style.whiteSpace, miss.style.marginBottom, miss.style.marginLeft) = (WhiteSpace.Normal, Z(12), Z(6)); grid.Add(miss); }
            if (all.Count == 0 && f == SortField.Sinal) { var bare = Say("Ainda não há sinais. Põe um laser, um contador, uma câmara ou um botão.", Z(28), Faint); (bare.style.whiteSpace, bare.style.marginTop, bare.style.marginLeft) = (WhiteSpace.Normal, Z(12), Z(6)); grid.Add(bare); return; }
            if (all.Count == 0) { var none = Say(sortFind == "" ? "Ainda não há peças. Desenha uma máquina na Oficina." : "Nenhuma peça com esse nome.", Z(28), Faint); none.style.marginTop = none.style.marginLeft = Z(20); grid.Add(none); }
            VisualElement row = null;
            const float wide = (702 - 14 - 27) / 4f;
            for (int i = 0; i < all.Count; i++)
            {
                if (i % 4 == 0) { grid.Add(row = Line()); row.style.marginBottom = Z(9); }
                var v = all[i];
                bool on = c.Field == f && c.Has(v.key);
                var b = Tap($"sorter-pick-{i}", () =>
                {
                    // Escolher noutro separador muda o que a condição pergunta.
                    if (c.Field != f) { (c.field, c.not) = ((int)f, false); c.values.Clear(); }
                    if (c.values.RemoveAll(o => o.key == v.key) == 0) c.values.Add(v);
                    RulesChanged();
                }, on ? SortLit : Inset, on ? SortLit : Slab, Z(13));
                (b.style.width, b.style.height, b.style.marginRight, b.style.flexDirection, b.style.overflow, b.tooltip) = (Z(wide), Z(142), i % 4 == 3 ? 0 : Z(9), FlexDirection.Column, Overflow.Hidden, NameOf(f, v));
                Border(b, Z(4), on ? Gold : Color.clear);
                var (w, h) = f == SortField.Cor ? (72, 66) : (86, 76);
                b.Add(Mini(f, v, w, h));
                var name = Cut(Say(NameOf(f, v), Z(26)));
                (name.style.marginTop, name.style.maxWidth) = (Z(9), Z(wide - 16));
                b.Add(name);
                if (on)
                {
                    b.AddToClassList("on");
                    var tick = Place(new Icon("check", Z(28)), right: Z(6), top: Z(6));
                    tick.style.color = Gold;
                    b.Add(tick);
                }
                row.Add(b);
            }
        }

        void Weight(Cond c)
        {
            bool mine = c.Field == SortField.Peso;
            void Set(Action change)
            {
                if (c.Field != SortField.Peso) { (c.field, c.not, c.kilos) = ((int)SortField.Peso, false, SorterRules.FirstKilos); c.values.Clear(); }
                change();
                RulesChanged();
            }
            VisualElement Key(string id, string text, Action click, bool on = false)
            {
                var b = ZBtn(id, null, text, click, 76, 34, on ? Gold : Slab, on ? GoldOver : SlabOver);
                (b.style.minWidth, b.style.marginLeft, b.style.marginRight) = (Z(92), Z(4.5f), Z(4.5f));
                if (on) b.style.color = Panel;
                return b;
            }
            var limit = Line(Key("sorter-more", "Mais de", () => Set(() => c.not = false), mine && !c.not), Key("sorter-upto", "Até", () => Set(() => c.not = true), mine && c.not));
            (limit.style.justifyContent, limit.style.marginTop) = (Justify.Center, Z(40));
            sortSide.Add(limit);
            void By(int n) => Set(() => c.kilos = Mathf.Clamp(c.kilos + n, 0, SorterRules.MostKilos));
            var kilos = Bold((mine ? c.kilos : SorterRules.FirstKilos) + " kg", 64);
            (kilos.name, kilos.style.width, kilos.style.unityTextAlign) = ("sorter-kilos", Z(230), TextAnchor.MiddleCenter);
            var keys = Line(Key("sorter-kg-m10", "−10", () => By(-10)), Key("sorter-kg-m1", "−1", () => By(-1)), kilos, Key("sorter-kg-1", "+1", () => By(1)), Key("sorter-kg-10", "+10", () => By(10)));
            (keys.style.justifyContent, keys.style.alignItems, keys.style.marginTop) = (Justify.Center, Align.Center, Z(26));
            sortSide.Add(keys);
        }

        // ---------- A máquina ----------

        /// <summary>A máquina de verdade, vista de cima e de lado: a entrada fica em baixo à esquerda, e as saídas como no desenho.</summary>
        void SorterScene(Vector2Int cell, int rot, float high)
        {
            float dots = root.panel?.scaledPixelsPerPoint ?? 1;
            int w = Mathf.Clamp(Mathf.RoundToInt(Z(440) * dots), 64, 1400), h = Mathf.Clamp(Mathf.RoundToInt(Z(sorting != null ? 318 : 420) * dots), 64, 1000);
            sortImage = new RenderTexture(w, h, 24) { antiAliasing = 4, name = "Página do separador" };
            sortCam = new GameObject("Câmara do separador").AddComponent<Camera>();
            sortCam.CopyFrom(game.rig.cam);
            var data = sortCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = true;
            const float fov = 24;
            float dist = sorting != null ? 9.2f : 6.4f;
            (sortCam.targetTexture, sortCam.fieldOfView, sortCam.nearClipPlane, sortCam.farClipPlane, sortCam.depth) = (sortImage, fov, 0.3f, 24, -60);
            sortCam.ResetAspect();
            var q = Quaternion.Euler(sorting != null ? 50 : 24, rot * 90 - 38, 0);
            var at = FactoryGrid.World(cell) - Dir.World(rot) * (sorting != null ? 0.35f : 0) + Vector3.up * high;
            sortCam.transform.SetPositionAndRotation(at - q * Vector3.forward * dist, q);
            sortScene.style.backgroundImage = Background.FromRenderTexture(sortImage);
        }

        /// <summary>Uma seta em cada saída, na cor dela, ou a vermelho se falta o tapete.</summary>
        void SorterArrows(Sorter k)
        {
            string key = $"{k.Fitted(0)}{k.Fitted(1)}{k.Fitted(2)}{k.rules.Uses(0)}{k.rules.Uses(1)}{k.rules.Uses(2)}";
            if (key == sortArrowsKey) return;
            sortArrowsKey = key;
            if (sortArrows) Kit.DestroyTree(sortArrows);
            sortArrows = new GameObject("Setas do separador");
            foreach (int way in sortWays)
            {
                bool there = k.Fitted(way);
                if (!there && !k.rules.Uses(way)) continue;
                var a = new Kit().Arrow(Vector3.zero, k.Way(way) * 90, 0.62f, Pal.Green).Build("Seta", sortArrows.transform);
                a.transform.localPosition = FactoryGrid.World(k.OutCell(way)) + Dir.World(k.Way(way)) * 0.3f + Vector3.up * (there ? BeltPath.Top + 0.014f : 0.03f);
                foreach (var r in a.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterial = Mats.Ghost(there ? new Color(sortColours[way].r, sortColours[way].g, sortColours[way].b, 0.95f) : new Color(1, 0.35f, 0.28f, 0.95f));
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        /// <summary>A cada imagem: as setas, o recado que passa, e o Esc.</summary>
        void TickSorter()
        {
            var k = sorting;
            if (Ruling == null || sortPage == null || k is { removed: true }) return;
            if (k != null) SorterArrows(k);
            if (Pressing) pressedAt = Time.unscaledTime;
            if (sortSaidLeft > 0 && (sortSaidLeft -= Time.unscaledDeltaTime) <= 0) sortSaid.style.display = DisplayStyle.None;
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (Typing) { Focused.Blur(); return; }
            if (sortInfo != null) { SorterInfo(k); return; }
            if (sortOpen != NoRule && k != null) { BackToRules(); return; }
            CloseSorter();
        }

        // ---------- O nome e o estado ----------

        string NameOf(Sorter k)
        {
            var all = game.grid.entities.FindAll(e => e is Sorter);
            return all.Count > 1 ? "Separador " + (all.IndexOf(k) + 1) : "Separador";
        }

        static (string kind, string icon, string text) StateOf(Sorter k) =>
            k.held && !k.shut ? Waiting(k)
            : k.off ? ("hm", "pause", "Parado")
            : k.Refusing != null ? ("no", "warn", "A peça não cabe")
            : k.Missing >= 0 ? ("no", "warn", "Falta um tapete")
            : k.Blocked >= 0 ? ("no", "warn", k.Refused != null ? "O tapete não serve" : $"Saída {Sorter.Sides[k.Blocked]} tapada")
            : k.Busy ? ("ok", "play", "A trabalhar")
            : ("hm", "pause", "À espera de peças");

        string WhyOf(Sorter k) =>
            k.off ? ""
            : k.Refusing is string big ? Capital(big) + "."
            : k.Missing >= 0 ? $"As regras mandam peças pela saída {Sorter.Sides[k.Missing]}, e lá não há nenhum tapete. Liga um, ou muda a saída nas regras."
            : k.Blocked < 0 ? ""
            : k.Refused is string no ? $"Na saída {Sorter.Sides[k.Blocked]}: {no}."
            : "O tapete dessa saída está cheio ou parado.";
    }
}
