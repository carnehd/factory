using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O que se sabe de um tapete, de um grupo ou de tudo o que está selecionado, e o que se pode regular nele.</summary>
    public sealed partial class Hud
    {
        /// <summary>Valores da barra de seleção que mudam sozinhos.</summary>
        readonly List<Action> optionLive = new List<Action>();

        static (string kind, string icon, string text) StateOf(List<Belt> l)
        {
            if (l.Exists(b => b.broken > 0)) return ("no", "warn", "Avariado");
            if (l.Exists(b => b.Refusing != null)) return ("no", "warn", "Peça que não serve");
            if (l.TrueForAll(b => b.off)) return ("hm", "pause", "Desligado");
            int worst = l.Max(b => Balance.WearState(b.wear));
            return (worst < 2 ? "ok" : worst == 2 ? "hm" : "no", worst < 2 ? "check" : "warn", Balance.WearNames[worst]);
        }

        /// <summary>O valor comum a todos, ou os dois extremos.</summary>
        static string Range(List<Belt> l, Func<Belt, float> of, Func<float, string> say)
        {
            float low = l.Min(of), high = l.Max(of);
            string a = say(low), b = say(high);
            return a == b ? a : $"{a} a {b}";
        }

        static string SpeedOf(List<Belt> l) => Range(l, b => b.Speed, v => v.ToString("0.0", Pt)) + " células/s";
        static string WearOf(List<Belt> l) => Range(l, b => b.wear, v => Mathf.RoundToInt(v * 100) + "%");
        static string WeightOf(List<Belt> l) => "até " + Range(l, b => Balance.BeltMaxWeight(b.kind, b.resist), BeltRules.Kg);
        static string WideOf(List<Belt> l) => Range(l, b => b.Wide, v => v == 1 ? "1 célula" : v + " células");

        /// <summary>Quantas vezes mais se gasta do que no normal, pelo cursor, pelos erros e pela resistência.</summary>
        static float Wearing(Belt b) => Balance.PaceWear(b.Pace) * Balance.BeltResist(b.resist) * ((b.cause & BeltCare.WrongPart) != 0 ? Balance.RoughWear : 1) * ((b.cause & BeltCare.Jammed) != 0 ? Balance.JamWear : 1);

        static string LifeOf(List<Belt> l)
        {
            if (Game.I.care.Auto) return "não se gasta";
            float left = l.Min(b => Mathf.Max(0, 1 - b.wear) * Balance.BeltLife / Wearing(b));
            return left < 1 ? "menos de 1 dia" : $"{Mathf.FloorToInt(left)} dias a trabalhar";
        }

        static string OneKind(List<Belt> l, string[] of) => l.TrueForAll(b => b.kind == l[0].kind) ? of[(int)l[0].kind] : null;

        /// <summary>O que está mal, ou vazio: a avaria, a peça recusada, e o que o gasta depressa.</summary>
        static string TroubleOf(List<Belt> l)
        {
            if (l.Find(b => b.broken > 0) is Belt down) return $"Está avariado e parado. Repara-se sozinho em {Mathf.CeilToInt(down.broken / 60)} min, ou já, com um clique em \"Reparar\".";
            if (l.Find(b => b.Refusing != null) is Belt shut) return $"Está uma peça parada antes do tapete: {shut.Refusing}.";
            int cause = 0;
            foreach (var b in l) cause |= b.cause;
            if (cause != 0)
            {
                float times = l.Where(b => b.cause != 0).Max(b => Wearing(b) / Balance.BeltResist(b.resist));
                return $"Está a gastar-se {times:0} vezes mais depressa: {BeltCare.CauseOf(cause)}.";
            }
            int worst = l.Max(b => Balance.WearState(b.wear));
            return worst > 0 ? $"Por estar {Balance.WearNames[worst].ToLower()}, anda a {Mathf.RoundToInt(Balance.WearSpeed(worst) * 100)}% da velocidade. A manutenção põe-no como novo." : "";
        }

        /// <summary>Uma barra que se enche e muda de cor com o desgaste.</summary>
        static VisualElement WearBar(List<Action> live, Func<float> wear)
        {
            var track = Ui.Box("track", "wear-track");
            var fill = Ui.Box("fill");
            track.Add(fill);
            void Read()
            {
                float w = wear();
                int state = Balance.WearState(w);
                fill.style.width = Length.Percent(Mathf.Max(2, w * 100));
                fill.style.backgroundColor = state == 3 ? PaceRed : state == 2 ? PaceYellow : PaceGreen;
            }
            Read();
            live.Add(Read);
            return track;
        }

        static readonly Color PaceGreen = new Color(0.13f, 0.63f, 0.53f), PaceYellow = new Color(1, 0.76f, 0.13f), PaceRed = new Color(0.86f, 0.3f, 0.24f);

        /// <summary>Os detalhes em linhas, para o cartão de um tapete.</summary>
        void DescribeBelt(VisualElement to, List<Action> live, Belt b)
        {
            var l = new List<Belt> { b };
            to.Add(StateChip(live, () => StateOf(l)));
            to.Add(LiveFact(live, "Velocidade", () => $"{SpeedOf(l)} ({b.Pace}%)"));
            to.Add(LiveFact(live, "Desgaste", () => WearOf(l)));
            to.Add(WearBar(live, () => b.wear));
            to.Add(LiveFact(live, "Ainda dura", () => LifeOf(l)));
            to.Add(Ui.Fact("Peso máximo", WeightOf(l)));
            to.Add(Ui.Fact("Nível e resistência", $"{b.level + 1} de {Balance.BeltLevels} e {b.resist + 1} de {Balance.ResistLevels}"));
            to.Add(Ui.Fact("Largura", WideOf(l)));
            // Avariado, conta mais o que fazer do que para que serve.
            to.Add(LiveText(live, () => b.broken > 0 ? "" : "Bom para: " + Lower(BeltRules.Good[(int)b.kind]) + ".", "muted", "wrap", "belt-use"));
            to.Add(LiveText(live, () => b.broken > 0 ? "" : (b.kind == ConveyorKind.Atual ? "Atenção: " : "Não serve para: ") + Lower(BeltRules.Bad[(int)b.kind]) + ".", "muted", "wrap"));
            to.Add(LiveText(live, () => TroubleOf(l), "warning", "wrap"));
        }

        static string Lower(string t) => char.ToLower(t[0]) + t.Substring(1);

        /// <summary>Os detalhes lado a lado, para a barra do que está selecionado.</summary>
        void BeltDetails(VisualElement to, List<Action> live, List<Belt> l)
        {
            var row = Ui.Box("row", "belt-stats");
            VisualElement Stat(string id, string name, Func<string> value)
            {
                var s = Ui.Box("belt-stat");
                s.name = "belt-stat-" + id;
                s.Add(Ui.Text(name, "muted"));
                s.Add(LiveText(live, value, "value"));
                row.Add(s);
                return s;
            }
            var state = Ui.Box("belt-stat");
            state.name = "belt-stat-state";
            state.Add(Ui.Text("Estado", "muted"));
            state.Add(StateChip(live, () => StateOf(l)));
            row.Add(state);
            Stat("speed", "Velocidade", () => SpeedOf(l));
            Stat("wear", "Desgaste", () => WearOf(l)).Add(WearBar(live, () => l.Max(b => b.wear)));
            Stat("life", "Ainda dura", () => LifeOf(l));
            Stat("weight", "Peso máximo", () => WeightOf(l));
            Stat("wide", "Largura", () => WideOf(l));
            Stat("worth", "Valor", () => Ui.Euro(l.Sum(b => b.Refund)));
            to.Add(row);
            string good = OneKind(l, BeltRules.Good), bad = OneKind(l, BeltRules.Bad);
            to.Add(Ui.Text((good == null ? "" : $"Bom para: {Lower(good)}. {(l[0].kind == ConveyorKind.Atual ? "Atenção" : "Não serve para")}: {Lower(bad)}. ") + "Cada nível de resistência tira 25% ao desgaste e junta 25% ao peso máximo.", "muted", "wrap", "belt-use"));
            to.Add(LiveText(live, () => TroubleOf(l), "warning", "wrap", "belt-trouble"));
        }

        /// <summary>O cursor da velocidade, com a zona verde, a amarela e a vermelha por trás.</summary>
        void PaceRow(VisualElement row, List<Action> live, List<Belt> l)
        {
            row.Add(Ui.Text("Cursor", "option-name", "option-next"));
            var box = Ui.Box("slide", "pace");
            var zones = Ui.Box("pace-zones");
            foreach (var (span, color) in new[] { (Balance.GreenPace - Balance.MinPace, PaceGreen), (Balance.YellowPace - Balance.GreenPace, PaceYellow), (100 - Balance.YellowPace, PaceRed) })
            {
                var z = Ui.Box("pace-zone");
                z.style.flexGrow = span;
                z.style.backgroundColor = color;
                zones.Add(z);
            }
            box.Add(zones);
            var slider = new Slider(Balance.MinPace, 100) { name = "belt-pace" };
            slider.SetValueWithoutNotify(l[0].Pace);
            slider.RegisterValueChangedCallback(e =>
            {
                game.PaceBelts(l, Mathf.RoundToInt(e.newValue));
                foreach (var a in live) a();
            });
            box.Add(slider);
            row.Add(box);
            row.Add(LiveText(live, () =>
            {
                int wear = l.Max(b => Balance.PaceWear(b.Pace));
                return $"{Range(l, b => b.Pace, v => v.ToString("0") + "%")}: {(wear == 1 ? "desgaste normal" : $"gasta-se {wear} vezes mais")}";
            }, "value", "pace-say"));
        }

        /// <summary>Resistência e peso máximo: as duas sobem juntas.</summary>
        VisualElement ToughRow(List<Belt> l)
        {
            var row = Ui.Box("row", "option-row");
            row.Add(Ui.Text("Resist.", "option-name"));
            for (int i = 0; i < Balance.ResistLevels; i++)
            {
                int ii = i, cost = Game.ToughPrice(l, i);
                var b = Ui.Button($"Nível {i + 1}" + (cost > 0 ? ": " + Ui.Euro(cost) : ""), () => { if (game.ToughenBelts(l, ii)) RefreshOptions(); }, "small");
                b.name = "belt-tough-" + i;
                b.EnableInClassList("on", l.TrueForAll(t => t.resist == ii));
                // Não se baixa o que já se pagou.
                b.SetEnabled(cost > 0 || l.TrueForAll(t => t.resist == ii));
                row.Add(b);
            }
            WideRow(row, l);
            return row;
        }

        void WideRow(VisualElement row, List<Belt> l)
        {
            var build = game.build;
            row.Add(Ui.Text("Largura", "option-name", "option-next"));
            int now = l.TrueForAll(b => b.Wide == l[0].Wide) ? l[0].Wide : 0, side = l.Find(b => b.lanes != 0)?.Side ?? build.BeltSide;
            void Set(int wide, int to)
            {
                build.BeltSide = to;
                if (wide > 1 || now != 1) if (!game.WidenBelts(l, wide, to)) { RefreshOptions(); return; }
                build.Select(BeltLanes.Whole(l.FindAll(b => !b.removed)));
                RefreshOptions();
            }
            for (int w = 1; w <= 3; w++)
            {
                int ww = w;
                string price = "";
                if (w > 1 && w != now && BeltLanes.Widen(game.grid, l, w, side) is var plan && plan.no == null && plan.cost > 0) price = ": " + Ui.Euro(plan.cost);
                var b = Ui.Button((w == 1 ? "1 célula" : w + " células") + price, () => Set(ww, side), "small");
                b.name = "belt-wide-" + w;
                b.EnableInClassList("on", w == now);
                row.Add(b);
            }
            SideButtons(row, side, to => Set(now > 1 ? now : 1, to), "para a");
        }

        /// <summary>Para que lado cresce um tapete largo, visto de quem anda com ele.</summary>
        static void SideButtons(VisualElement row, int side, Action<int> pick, string say = "Cresce para a")
        {
            row.Add(Ui.Text(say, "muted", "side-name"));
            foreach (int s in new[] { -1, 1 })
            {
                var b = Ui.Button(s < 0 ? "Esquerda" : "Direita", () => pick(s), "small");
                b.name = s < 0 ? "belt-side-left" : "belt-side-right";
                b.EnableInClassList("on", side == s);
                row.Add(b);
            }
        }

        // ---------- Manutenção, nas janelas ----------

        /// <summary>O estado dos tapetes todos e o botão que trata deles de uma vez.</summary>
        void CareRow(ScrollView list)
        {
            var all = game.grid.entities.OfType<Belt>().ToList();
            var dot = Ui.Box("fork-dot", "upgrade-dot");
            dot.Add(new Icon("gear", 34));
            var r = Row(dot, false, null);
            var about = Names("Manutenção dos tapetes", "Deixa todos como novos e repara o que estiver avariado.");
            about.AddToClassList("wide");
            r.Add(about);
            r.Add(Ui.Box("grow"));
            int In(int state) => all.Count(b => Balance.WearState(b.wear) == state);
            r.Add(LiveText(windowLive, () => string.Join(", ", new[] { all.Exists(b => b.broken > 0) ? "1 avaria" : null }.Concat(Enumerable.Range(0, 4).Select(s => Count(In(s), Balance.WearNames[s].ToLower(), Balance.WearNames[s].ToLower().Replace("gasto", "gastos").Replace("novo", "novos").Replace("usado", "usados")))).Where(t => t != null)), "muted", "care-count"));
            var go = Ui.IconButton("check", "Manutenção de tudo", () => { game.CareBelts(); Rebuild(); }, 18, "primary");
            go.name = "belts-care";
            void Allow() => go.SetEnabled(all.Exists(b => b.wear > 0.005f || b.broken > 0));
            Allow();
            windowLive.Add(Allow);
            r.Add(Inner(go));
            list.Add(r);
        }
    }
}
