using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// O catálogo das peças: a área, a peça e os componentes dela, com o material de onde se parte e as ferramentas que a fazem.
    /// São as peças dos pedidos fixos, e abre em Mais, Peças.
    /// </summary>
    public sealed partial class Hud
    {
        sealed class Made
        {
            public string name;
            public PartShape shape;
            public int price;
            public readonly List<Bit> bits = new List<Bit>();
        }

        sealed class Bit
        {
            public string name;
            public PartShape shape;
            public RawKind raw;
            public int times = 1;
            public ToolStep[] tools;
        }

        int partArea, partPick, partBit = -1;

        /// <summary>As peças de cada área. As de um projeto fazem uma só, com os componentes todos.</summary>
        List<(string name, PartShape pic, List<Made> all)> Catalog()
        {
            var book = game.orders;
            var areas = new List<(string name, PartShape pic, List<Made> all)>();
            foreach (var m in new[] { Substance.Madeira, Substance.Vidro, Substance.Ferro, Substance.Alumínio, Substance.Cobre, Substance.Plástico }) areas.Add((m.ToString(), PartShape.Raw(new RawKind(RawForm.Cubo, m)), new List<Made>()));
            var build = new List<Made>();
            foreach (var o in book.Known)
            {
                if (o.project != null)
                {
                    var whole = build.Find(p => p.name == o.project);
                    if (whole == null) build.Add(whole = new Made { name = o.project, shape = book.Find("Foguetão: corpo e nariz")?.target ?? o.target });
                    whole.bits.Add(new Bit { name = o.part, shape = o.target, raw = o.raw, times = o.perObject, tools = o.tools });
                    whole.price += o.price * o.perObject;
                    continue;
                }
                var one = new Made { name = o.title, shape = o.target, price = o.price };
                if (o.parts == null)
                {
                    one.bits.Add(new Bit { name = o.title, shape = o.target, raw = o.raw, tools = o.tools });
                    // O vidro parte de areia, e conta na área do vidro.
                    string of = o.target.substance.ToString();
                    var to = areas.Find(a => a.name == of);
                    (to.all ?? areas[0].all).Add(one);
                    continue;
                }
                for (int i = 0; i < o.parts.Length; i++) one.bits.Add(new Bit { name = o.partNames[i], shape = o.parts[i], raw = o.partRaws[i], tools = o.partTools?[i] });
                build.Add(one);
            }
            areas.RemoveAll(a => a.all.Count == 0);
            if (build.Count > 0) areas.Add(("Para montar", (build.Find(b => b.name == "Roda com eixo") ?? build[0]).shape, build));
            return areas;
        }

        void BuildParts()
        {
            var areas = Catalog();
            partArea = Mathf.Clamp(partArea, 0, areas.Count - 1);
            var all = areas[partArea].all;
            partPick = Mathf.Clamp(partPick, 0, all.Count - 1);
            var it = all[partPick];
            if (partBit >= it.bits.Count) partBit = -1;
            var body = Page("Peças");

            VisualElement Head(VisualElement to, string text)
            {
                var h = Line();
                (h.style.height, h.style.flexShrink, h.style.justifyContent) = (28, 0, Justify.SpaceBetween);
                h.Add(Say(text, 16, Faint));
                to.Add(h);
                return h;
            }
            VisualElement Next(VisualElement tile)
            {
                var i = new Icon("right", 16);
                (i.style.position, i.style.right, i.style.top, i.style.marginTop, i.style.color) = (Position.Absolute, -19, Length.Percent(50), -8, Gold);
                tile.Add(i);
                return tile;
            }
            VisualElement Tile(string id, VisualElement pic, float size, string name, string under, bool on, Action click)
            {
                var b = Tap(id, click, on ? Gold : Slab, on ? Gold : SlabOver, 6);
                (b.style.flexDirection, b.style.alignItems, b.style.justifyContent, b.style.paddingLeft, b.style.paddingRight, b.style.color) = (FlexDirection.Row, Align.Center, Justify.FlexStart, 10, 8, on ? Panel : Words);
                b.EnableInClassList("on", on);
                (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.flexShrink, pic.style.marginRight, pic.style.alignSelf) = (size, size, 0, 0, 10, Align.Center);
                b.Add(pic);
                var says = Ui.Box();
                (says.style.flexGrow, says.style.flexShrink, says.style.flexBasis) = (1, 1, 0);
                var n = Big(name, 18, on ? Panel : Words);
                n.style.whiteSpace = WhiteSpace.Normal;
                says.Add(n);
                if (under != null)
                {
                    var u = Say(under, 16, on ? Panel : Faint);
                    u.style.whiteSpace = WhiteSpace.Normal;
                    says.Add(u);
                }
                b.Add(says);
                return b;
            }
            // Quadros em colunas, todos da mesma altura.
            void Grid(VisualElement to, List<VisualElement> tiles, int wide, float tall, float gap)
            {
                for (int i = 0; i < tiles.Count; i += wide)
                {
                    var r = Line();
                    (r.style.height, r.style.marginBottom, r.style.alignItems, r.style.flexShrink) = (tall, gap, Align.Stretch, 0);
                    for (int j = 0; j < wide; j++)
                    {
                        var t = i + j < tiles.Count ? tiles[i + j] : Ui.Box();
                        (t.style.flexGrow, t.style.flexShrink, t.style.flexBasis, t.style.marginRight) = (1, 1, 0, j < wide - 1 ? 8 : 0);
                        r.Add(t);
                    }
                    to.Add(r);
                }
            }
            const float High = 446;
            (body.style.height, body.style.flexGrow, body.style.flexShrink) = (High + 28, 0, 0);

            var one = Column(body, 232, false, 26);
            Head(one, "Área");
            var list = new List<VisualElement>();
            for (int i = 0; i < areas.Count; i++)
            {
                int ii = i;
                var a = areas[i];
                var t = Tile("parts-area-" + i, Bare(thumbs.Part("area" + ShapeText.Of(a.pic), a.pic)), 56, a.name, a.all.Count == 1 ? "1 peça" : a.all.Count + " peças", i == partArea, () => { (partArea, partPick, partBit) = (ii, 0, -1); Rebuild(); });
                list.Add(i == partArea ? Next(t) : t);
            }
            Grid(one, list, 1, 78, 8);

            var two = Column(body, 420, false, 26);
            Head(two, "Peça");
            list = new List<VisualElement>();
            bool built = areas[partArea].name == "Para montar";
            int cols = all.Count > 5 ? 2 : 1, lines = (all.Count + cols - 1) / cols;
            for (int i = 0; i < all.Count; i++)
            {
                int ii = i;
                var p = all[i];
                var t = Tile("parts-item-" + i, Bare(thumbs.Part("peca" + p.name, p.shape)), cols == 2 ? 50 : 64, p.name, built ? p.bits.Count + " componentes" : null, i == partPick, () => { (partPick, partBit) = (ii, -1); Rebuild(); });
                list.Add(i == partPick && (cols == 1 || i % 2 == 1) ? Next(t) : t);
            }
            Grid(two, list, cols, Mathf.Min(84, (High - 8 * (lines - 1)) / lines), 8);

            var three = Column(body, 0, false);
            three.name = "parts-made";
            var top = Head(three, it.bits.Count > 1 ? "Componentes" : "A peça");
            var worth = Line();
            worth.Add(Big(it.name, 18));
            var price = Big(Ui.Euro(it.price), 18, Gold);
            (price.name, price.style.marginLeft) = ("parts-price", 10);
            worth.Add(price);
            top.Add(worth);
            var bit = it.bits.Count == 1 ? it.bits[0] : partBit >= 0 ? it.bits[partBit] : null;
            float room = High - (bit != null ? 112 : 0);
            if (it.bits.Count == 1)
            {
                var show = Tap("parts-big", () => OpenLarge(it.name, it.shape), Slab, SlabOver, 6);
                (show.style.height, show.style.flexDirection, show.style.alignItems, show.style.justifyContent, show.tooltip) = (room, FlexDirection.Column, Align.Center, Justify.Center, "Ver em grande e rodar");
                var pic = Bare(thumbs.Part("peca" + it.name, it.shape));
                (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.alignSelf) = (250, 250, 0, Align.Center);
                show.Add(pic);
                show.Add(Say("Uma só peça", 16, Faint));
                three.Add(show);
            }
            else
            {
                list = new List<VisualElement>();
                cols = it.bits.Count <= 4 ? 1 : it.bits.Count <= 8 ? 2 : 3;
                lines = (it.bits.Count + cols - 1) / cols;
                for (int i = 0; i < it.bits.Count; i++)
                {
                    int ii = i;
                    var b = it.bits[i];
                    var t = Tile("parts-bit-" + i, Bare(thumbs.Part("peca" + it.name + b.name, b.shape)), cols == 1 ? 60 : cols == 2 ? 50 : 40, b.name, RawName(b.raw), i == partBit, () => { partBit = partBit == ii ? -1 : ii; Rebuild(); });
                    if (b.times > 1) t.Add(Big("× " + b.times, 20, i == partBit ? Panel : Gold));
                    list.Add(t);
                }
                float gap = lines > 4 ? 5 : 8;
                Grid(three, list, cols, Mathf.Min(102, (room - (bit != null ? 0 : gap * (lines - 1)) - (bit != null ? gap * lines : 0)) / lines), gap);
                var rest = Ui.Box();
                rest.style.flexGrow = 1;
                three.Add(rest);
            }
            if (bit == null) return;
            var how = Line();
            how.name = "parts-how";
            (how.style.height, how.style.marginTop, how.style.flexShrink, how.style.backgroundColor, how.style.justifyContent, how.style.paddingLeft, how.style.paddingRight) = (104, 8, 0, new Color(0, 0, 0, 0.45f), Justify.Center, 8, 8);
            Round(how, 6);
            three.Add(how);
            VisualElement Stop(VisualElement pic, float size, string name)
            {
                var c = Ui.Box();
                (c.style.alignItems, c.style.marginLeft, c.style.marginRight) = (Align.Center, 10, 10);
                (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.alignSelf) = (size, size, 0, Align.Center);
                var holder = Ui.Box();
                (holder.style.height, holder.style.justifyContent) = (56, Justify.Center);
                holder.Add(pic);
                c.Add(holder);
                c.Add(Big(name, 16));
                how.Add(c);
                return c;
            }
            Stop(Bare(bit.raw.substance == Substance.Areia ? thumbs.Load(RawKind.Sand) : thumbs.Part("area" + ShapeText.Of(PartShape.Raw(bit.raw)), PartShape.Raw(bit.raw))), 54, RawName(bit.raw));
            var steps = new List<(string icon, string name, int times)>();
            foreach (var s in bit.tools ?? Array.Empty<ToolStep>())
            {
                string name = s.Marks ? "Gravar" : Tools.Name(s.type);
                if (steps.Count > 0 && steps[steps.Count - 1].name == name) steps[steps.Count - 1] = (steps[steps.Count - 1].icon, name, steps[steps.Count - 1].times + 1);
                else steps.Add((ToolIcon(s), name, 1));
            }
            foreach (var (icon, name, times) in steps)
            {
                var a = new Icon("right", 14);
                (a.style.color, a.style.flexShrink) = (Faint, 0);
                how.Add(a);
                Stop(new Icon(icon, 34), 34, times > 1 ? $"{name} × {times}" : name);
            }
        }

        static string RawName(RawKind k) => k.substance == Substance.Areia ? "Areia" : Capital(k.ToString());
    }
}
