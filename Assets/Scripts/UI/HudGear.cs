using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O menu, à direita, das máquinas do fim da linha: o contentor de sucata e a estante de sobras.</summary>
    public sealed partial class Hud
    {
        string NameOf(Gear g)
        {
            var all = game.grid.entities.FindAll(e => e is Gear o && o.kind == g.kind);
            return Gear.Names[(int)g.kind] + (all.Count > 1 ? " " + (all.IndexOf(g) + 1) : "");
        }

        static (string kind, string icon, string text) StateOf(Gear g)
        {
            if (g.off) return ("hm", "pause", "Desligada");
            if (g.Held() is string held) return ("no", "warn", held);
            switch (g)
            {
                case Skip s:
                    return s.Away ? ("hm", "truck", "A empilhadora leva-o")
                        : s.Waiting ? ("hm", "truck", s.Full ? "Cheio: vem aí a empilhadora" : "Vem aí a empilhadora")
                        : s.Refusing != null ? ("no", "warn", "A peça não cabe")
                        : s.Busy ? ("ok", "play", "A receber") : ("ok", "check", $"{s.Count} de {Skip.Room}");
                case OffcutRack r:
                    return r.Refusing is string why ? ("no", "warn", why.StartsWith("só") ? "Outro material" : "A peça não cabe")
                        : r.Gives && !r.Opens ? ("no", "warn", "Falta um tapete à frente")
                        : r.Count == OffcutRack.Room && !r.Gives ? ("hm", "pause", "Cheia")
                        : r.Busy ? ("ok", "play", r.Gives ? "A devolver" : "A guardar") : ("ok", "check", $"{r.Count} de {OffcutRack.Room}");
                case Packing p:
                    return p.Refusing != null ? ("no", "warn", "A peça não cabe na caixa")
                        : p.Stuck ? ("no", "warn", "Falta levar a palete")
                        : p.Boxed && p.fetcher != null ? ("ok", "truck", "Vem aí a empilhadora")
                        : p.Busy ? ("ok", "play", "A embalar") : ("hm", "pause", "À espera de peças");
                default: return ("ok", "check", "");
            }
        }

        /// <summary>A máquina que está escolhida, se tem menu.</summary>
        Gear GearShown => ringKey != null && shown is Gear { removed: false } g ? g : null;

        static string Stamp(Gear g) => g switch { Skip s => $"{s.Early}{s.Away}{s.Count > 0}{s.Full}", OffcutRack r => $"{r.Gives}{r.Opens}", Packing p => $"{p.Count > 0}{p.Stacked > 0 && !p.Boxed}{p.Size}{p.Per}{p.Now == p.Size}", _ => "" };

        /// <summary>Uma medida com menos e mais.</summary>
        void PackRow(string id, string name, string value, Action<int> change, float above = 6)
        {
            var row = Line();
            (row.style.alignItems, row.style.marginTop) = (Align.Center, above);
            var says = Say(name, 20);
            (says.style.flexGrow, says.style.flexBasis) = (1, 0);
            row.Add(says);
            void Key(string key, int by)
            {
                var b = Tap(key, () => { change(by); RefreshRing(true); }, Slab, SlabOver, 7);
                (b.style.height, b.style.width) = (40, 46);
                b.Add(Say(by > 0 ? "+" : "−", 24));
                row.Add(b);
            }
            Key(id + "-less", -1);
            var n = Say(value, 20);
            (n.name, n.style.width, n.style.unityTextAlign, n.style.unityFontStyleAndWeight) = (id, 84, TextAnchor.MiddleCenter, FontStyle.Bold);
            row.Add(n);
            Key(id + "-more", 1);
            senseBox.Add(row);
        }

        void GearPanel(Gear g)
        {
            SideBox("gear", NameOf(g), () => { senseShut = true; RefreshRing(true); });
            void Live(string id, Func<string> text, float size = 20, float above = 6)
            {
                var t = LiveText(senseLive, text);
                (t.name, t.style.fontSize, t.style.marginLeft, t.style.marginRight, t.style.paddingLeft, t.style.marginTop, t.style.whiteSpace) = (id, size, 0, 0, 0, above, WhiteSpace.Normal);
                senseBox.Add(t);
            }
            switch (g)
            {
                case Skip s:
                    Live("skip-count", () => s.Away ? "Está fora: já volta" : $"{s.Count} de {Skip.Room} peças", 26);
                    Live("skip-value", () => $"Vale {Ui.Euro(Mathf.FloorToInt(s.Value + 0.001f))}. Já rendeu {Ui.Euro(s.Earned)}.");
                    if (s.Early && !s.Away) SideButton("skip-stay", "x", "Afinal fica", () => s.Call(false), Slab, SlabOver, 12);
                    else if (!s.Away && !s.Full && s.Count > 0) SideButton("skip-call", "truck", "Levar já", () => s.Call(true), Gold, GoldOver, 12);
                    SideSay("Cheio, a empilhadora leva-o para fora e ele volta vazio. Tem de haver 2 células livres atrás dele.", 17, null, 12);
                    SideSay("Por peça inteira: madeira e vidro 1 €, ferro 2 €, alumínio 3 €. Meia peça vale metade.", 17, null, 0);
                    break;
                case Packing p:
                    Live("pack-count", () => p.Count == 0 ? "Caixa vazia" : $"{p.Count} de {p.Room} na caixa", 26, 0);
                    Live("pack-pallet", () => p.Boxed ? "Palete pronta: vem aí a empilhadora" : $"{p.Stacked} de {p.Per} {(p.Per == 1 ? "caixa" : "caixas")} na palete", 20, 0);
                    Live("pack-done", () => $"{p.Boxes} {(p.Boxes == 1 ? "caixa fechada" : "caixas fechadas")}. Já rendeu {Ui.Euro(p.Earned)}.", 17, 0);
                    if (p.Count > 0 || p.Stacked > 0 && !p.Boxed)
                    {
                        var keys = new System.Collections.Generic.List<(string, string, bool, Action)>();
                        if (p.Count > 0) keys.Add(("pack-close", "Fechar caixa", false, p.CloseNow));
                        if (p.Stacked > 0 && !p.Boxed) keys.Add(("pack-call", "Levar palete", false, p.CallNow));
                        SideKeys(keys.ToArray());
                    }
                    SideSay("Tamanho da caixa", 20, null, 12);
                    SideKeys(("pack-small", "Pequena", p.Size == BoxSize.Small, () => p.Resize(BoxSize.Small)), ("pack-middle", "Média", p.Size == BoxSize.Middle, () => p.Resize(BoxSize.Middle)), ("pack-large", "Grande", p.Size == BoxSize.Large, () => p.Resize(BoxSize.Large)));
                    PackRow("pack-wide", "Comprimento", p.Size.wide + " cm", by => p.Resize(new BoxSize(p.Size.wide + by * BoxSize.Step, p.Size.deep, p.Size.high)));
                    PackRow("pack-deep", "Largura", p.Size.deep + " cm", by => p.Resize(new BoxSize(p.Size.wide, p.Size.deep + by * BoxSize.Step, p.Size.high)));
                    PackRow("pack-high", "Altura", p.Size.high + " cm", by => p.Resize(new BoxSize(p.Size.wide, p.Size.deep, p.Size.high + by * BoxSize.Step)));
                    SideSay($"Leva peças até {p.Largest}." + (p.Now != p.Size ? " A caixa que já tem peças acaba como está." : ""), 17, null, 4);
                    PackRow("pack-per", "Caixas por palete", p.Per.ToString(), by => p.SetPer(p.Per + by), 12);
                    SideSay("A palete vai quando tem estas caixas, quando acaba o pedido, ou 2 minutos depois da última. Deixa 2 células livres à direita dela.", 17, null, 4);
                    break;
                case OffcutRack r:
                    Live("rack-count", () => $"{r.Count} de {OffcutRack.Room} sobras", 26);
                    Live("rack-of", () => r.Of is Substance of ? "Tem " + of.ToString().ToLower() + ". Só leva este material." : "Vazia. Fica com o material da primeira peça.");
                    SideSay("As sobras", 20, null, 12);
                    SideKeys(("rack-keep", "Guardar", !r.Gives, () => r.Gives = false), ("rack-give", "Devolver", r.Gives, () => r.Gives = true));
                    SideSay(!r.Gives ? "Ficam aqui até escolheres devolver." : r.Opens ? "Saem para o tapete da frente, uma a uma, quando há lugar." : "Põe um tapete a sair da frente dela.", 17, r.Gives && !r.Opens ? Wrong : (Color?)null, 6);
                    break;
            }
        }
    }
}
