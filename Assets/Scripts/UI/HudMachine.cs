using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Os detalhes da máquina escolhida, à esquerda: o que está a fazer, o que falta, quanto faz e quanto gasta.
    /// Os botões continuam à volta dela. Folha em Conceitos/ux/folha-maquina.md, na primeira versão, só com o que o jogo já calcula.
    /// </summary>
    public sealed partial class Hud
    {
        /// <summary>O que se abriu à esquerda, com os botões da máquina. Fica aberto ao passar para outra, até se fechar.</summary>
        enum Sheet { None, Details, Repair, Improve }
        Sheet sheet;
        /// <summary>Os Detalhes abertos. Para os ensaios.</summary>
        internal bool Details { get => sheet == Sheet.Details; set { sheet = value ? Sheet.Details : Sheet.None; RefreshRing(true); } }

        VisualElement about;
        Machine aboutOf;
        string aboutKey;
        float aboutAt;
        /// <summary>Os Consumos ficam abertos ou fechados como se deixaram, ao passar de uma máquina para outra.</summary>
        bool spending;
        readonly List<Action> aboutLive = new List<Action>();
        /// <summary>O último passo em que se viu a máquina a trabalhar.</summary>
        long workedAt;
        /// <summary>Entre duas peças a máquina para um instante. Só conta como parada ao fim de três segundos, para os números não saltarem.</summary>
        const int Pause = 300;

        /// <summary>Os detalhes estão à vista.</summary>
        public bool AboutOpen => aboutOf != null || inspected != null || checking != null;

        void BuildAbout()
        {
            about = Ui.Box("panel", "dk", "about");
            about.name = "about";
            about.style.display = DisplayStyle.None;
            factoryUi.Add(about);
            BuildInspect();
        }

        void RefreshAbout()
        {
            RefreshInspect();
            var m = ringKey != null ? shown as Machine : null;
            // Com a lista da Fábrica aberta, ou a andar a pé, os Detalhes abrem sozinhos.
            var page = sheet == Sheet.None && (DrawerOpen || game.Walking) ? Sheet.Details : sheet;
            if (page == Sheet.None || m != null && !m.HasArm && page != Sheet.Details) m = null;
            if (m != aboutOf)
            {
                aboutOf = m;
                aboutKey = null;
                workedAt = m != null && Accounts.Working(m) ? game.Steps : -Pause;
                about.style.display = m != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (m == null) { about.Clear(); aboutLive.Clear(); return; }
            }
            if (m == null) return;
            if (Accounts.Working(m)) workedAt = game.Steps;
            about.EnableInClassList("beside", DrawerOpen);
            string key = $"{page}{m.Arm}{m.bp.id}{m.bp.color}{m.bp.Accepts}{spending}{m.Paid}";
            if (key != aboutKey && (aboutKey == null || !Pressing))
            {
                aboutKey = key;
                FillAbout(m, page);
            }
            else if (Time.unscaledTime - aboutAt > 0.2f) foreach (var a in aboutLive) a();
            else return;
            aboutAt = Time.unscaledTime;
        }

        void FillAbout(Machine m, Sheet page)
        {
            about.Clear();
            aboutLive.Clear();

            var top = Ui.Box("about-top");
            var pic = thumbs.Machine(m.bp);
            pic.AddToClassList("about-pic");
            top.Add(pic);
            var names = Ui.Box("about-names");
            names.Add(LiveText(aboutLive, () => NameOf(m), "about-name"));
            names.Add(page == Sheet.Details ? LiveText(aboutLive, () => MaterialOf(m), "about-material") : Ui.Text(page == Sheet.Repair ? "Reparar" : "Melhorar", "about-material"));
            top.Add(names);
            var close = Ui.IconButton("x", null, () =>
            {
                // Fecha só esta página. A máquina continua escolhida, com os botões à volta.
                if (sheet == Sheet.None || game.Walking) ShowCard(null); else { sheet = Sheet.None; RefreshRing(true); }
            }, 14, "about-close");
            close.name = "about-close";
            close.tooltip = "Fechar";
            top.Add(close);
            about.Add(top);

            var body = Ui.Box("about-body");
            if (page != Sheet.Details)
            {
                var row = page == Sheet.Repair ? WearRow(m) : ArmRow(m);
                row.style.marginTop = 0;
                body.Add(row);
                about.Add(body);
                return;
            }
            body.Add(LiveBox(aboutLive, () => { var s = StateOf(m); return s.text + WhyOf(m) + (NoBelt(m) != null); }, () => Band(m)));

            var three = Ui.Box("about-three");
            void Number(string say, Func<string> value)
            {
                var c = Ui.Box("about-number");
                c.Add(LiveText(aboutLive, value, "about-value"));
                c.Add(Ui.Text(say, "about-say"));
                three.Add(c);
            }
            Number("por minuto", () => PaceOf(m).ToString());
            Number("feitas", () => m.Made.ToString("N0", Pt));
            Number("luz por dia", () => Ui.Euro(Whole(SpendsOf(m).light)));
            body.Add(three);
            if (m.HasArm) { body.Add(ArmRow(m)); body.Add(WearRow(m)); }
            body.Add(Spending(m));
            about.Add(body);
        }

        /// <summary>O braço: até onde chega, e a extensão que se pode comprar.</summary>
        VisualElement ArmRow(Machine m)
        {
            var row = Ui.Box("about-state");
            row.style.backgroundColor = new Color(0.14f, 0.19f, 0.25f);
            row.name = "about-arm";
            row.style.marginTop = 6;
            row.Add(new Icon("route", 18));
            var words = Ui.Box("about-words");
            words.Add(Ui.Text(m.Extended ? "Braço com extensão" : "Braço normal", "about-what"));
            words.Add(Ui.Text(m.Extended ? "Chega mais 30 cm." : "A extensão chega mais 30 cm.", "about-why"));
            row.Add(words);
            if (m.Extended || game.Walking) return row;
            var buy = Ui.IconButton("plus", Ui.Euro(Balance.ExtendPrice), () => { game.ExtendArm(m); aboutKey = null; RefreshRing(true); }, 16, "about-fix");
            buy.name = "about-extend";
            buy.tooltip = "Comprar a extensão do braço desta máquina";
            row.Add(buy);
            return row;
        }

        /// <summary>O desgaste do braço, e as duas maneiras de o tratar. O que está gasto só se vê ao abrir.</summary>
        VisualElement WearRow(Machine m)
        {
            var box = Ui.Box("about-state");
            box.name = "about-wear";
            box.style.backgroundColor = new Color(0.14f, 0.19f, 0.25f);
            (box.style.marginTop, box.style.flexDirection, box.style.alignItems) = (6, FlexDirection.Column, Align.Stretch);
            (box.style.paddingTop, box.style.paddingBottom, box.style.paddingRight) = (7, 7, 11);
            var top = Ui.Box("row");
            top.style.alignItems = Align.Center;
            top.Add(new Icon("wrench", 18));
            var words = Ui.Box("about-words");
            words.Add(LiveText(aboutLive, () => $"Desgaste do braço: {Mathf.RoundToInt(m.Wear * 100)}%", "about-what"));
            words.Add(LiveText(aboutLive, () => { int s = Balance.WearState(m.Wear); return s == 0 ? "Trabalha à velocidade normal." : $"{Balance.WearNames[s]}: trabalha a {Mathf.RoundToInt(Balance.WearSpeed(s) * 100)}% da velocidade."; }, "about-why"));
            top.Add(words);
            box.Add(top);
            box.Add(WearBar(aboutLive, () => m.Wear));
            if (game.Walking) return box;
            var row = Ui.Box("row");
            row.style.marginTop = 4;
            Button Do(string name, bool hand, Action act, string tip)
            {
                var b = Ui.Button(name, act, "about-fix");
                b.name = hand ? "about-care-hand" : "about-care-auto";
                b.tooltip = tip;
                (b.style.flexGrow, b.style.flexBasis, b.style.marginLeft) = (1, 0, hand ? 8 : 0);
                b.style.justifyContent = Justify.Center;
                void Read()
                {
                    var due = ArmCare.Due(m.wear);
                    string say = due.Count > 0 ? $"{name} {Ui.Euro(ArmCare.Price(due, hand))}" : name;
                    if (b.text != say) b.text = say;
                    if (!hand) b.SetEnabled(due.Count > 0);
                }
                Read();
                aboutLive.Add(Read);
                row.Add(b);
                return b;
            }
            Do("Automática", false, () => { if (game.CareArm(m)) { aboutKey = null; RefreshRing(true); } }, "Troca já as peças gastas, pelo preço inteiro");
            Do("À mão", true, () => game.StartServing(m), "Abre o braço e troca tu as peças, por metade do preço");
            box.Add(row);
            return box;
        }

        /// <summary>A faixa do estado: o que se passa, porquê e o botão que resolve.</summary>
        VisualElement Band(Machine m)
        {
            var (kind, icon, text) = StateOf(m);
            var band = Ui.Box("about-state", kind);
            band.name = "about-state";
            band.Add(new Icon(icon, 18));
            var words = Ui.Box("about-words");
            words.Add(Ui.Text(text, "about-what"));
            if (WhyOf(m) is string why && why != "") words.Add(Ui.Text(why, "about-why"));
            band.Add(words);
            if (kind == "no" && NoBelt(m) != null && !game.Walking)
            {
                var fix = Ui.IconButton("belt", "Pôr tapete", () => { game.build.SetMode(BuildMode.Belt); OpenStrip(Strip.Belts, false); }, 18, "about-fix");
                fix.name = "about-belt";
                band.Add(fix);
            }
            return band;
        }

        // ---------- Consumos ----------

        static int Whole(double v) => Mathf.RoundToInt((float)v);
        bool Runs(Machine m) => !m.off && game.Steps - workedAt < Pause;

        /// <summary>O que a máquina gasta por dia como está agora, a contar com o chão onde assenta.</summary>
        Accounts.Rates SpendsOf(Machine m)
        {
            var r = Accounts.Of(m, Runs(m));
            var floor = Balance.Floors[game.floors[m.cells[0]]];
            if (m.off) r.light = r.water = 0;
            r.light *= floor.light;
            // As peças do braço pagam-se quando se trocam: aqui é a média de um dia.
            if (m.HasArm) r.upkeep = Runs(m) ? Balance.ArmDay : 0;
            r.upkeep *= floor.upkeep;
            return r;
        }

        /// <summary>As peças que faz num dia inteiro a este ritmo, ou 0 se está parada.</summary>
        int DayOf(Machine m) => Runs(m) ? Mathf.RoundToInt(PaceOf(m) * Accounts.DaySteps * Game.SimStep / 60) : 0;

        static string Cents(double v) => v.ToString("0.00", Pt) + " €";
        string Each(Machine m, double day) => DayOf(m) is int n && n > 0 ? Cents(day / n) : "–";
        double AllOf(Machine m) { var r = SpendsOf(m); return r.light + r.water + r.upkeep; }

        VisualElement Spending(Machine m)
        {
            var box = Ui.Box("about-fold");
            var head = Ui.Button("", () => { spending = !spending; aboutKey = null; RefreshAbout(); }, "about-head");
            head.name = "about-spending";
            head.Add(new Icon("bolt", 20));
            head.Add(Ui.Text("Consumos", "about-title"));
            head.Add(LiveText(aboutLive, () => DayOf(m) > 0 ? Each(m, AllOf(m)) + " por peça" : Ui.Euro(Whole(AllOf(m))) + " por dia", "about-cost"));
            var arrow = new Icon("play", 11);
            arrow.AddToClassList("about-arrow");
            arrow.EnableInClassList("open", spending);
            head.Add(arrow);
            box.Add(head);
            if (!spending) return box;

            var table = Ui.Box("about-table");
            table.name = "about-table";
            void Row(string name, Func<string> day, Func<string> each, string look = null)
            {
                var r = Ui.Box("about-row");
                if (look != null) r.AddToClassList(look);
                r.Add(Ui.Text(name, "about-cell", "first"));
                r.Add(LiveText(aboutLive, day, "about-cell"));
                r.Add(LiveText(aboutLive, each, "about-cell"));
                table.Add(r);
            }
            void Cost(string name, Func<Accounts.Rates, double> of, string look = null) => Row(name, () => Ui.Euro(Whole(of(SpendsOf(m)))), () => Each(m, of(SpendsOf(m))), look);
            Row("", () => "por dia", () => "por peça", "titles");
            Cost("Luz", r => r.light);
            if (m.bp.IsFurnace || m.bp.IsGlass) Cost("Água", r => r.water);
            Cost("Manutenção", r => r.upkeep);
            Cost("Total", r => r.light + r.water + r.upkeep, "total");
            void Line(string name, Func<string> value)
            {
                var r = Ui.Box("about-line");
                r.Add(Ui.Text(name, "about-line-name"));
                r.Add(LiveText(aboutLive, value, "about-line-value"));
                table.Add(r);
            }
            if (m.bp.IsFurnace) Line("Cada caixa de areia dá", () => "1 peça");
            if (m.Paid > 0) Line("Se a venderes, recebes", () => Ui.Euro(m.Refund));
            box.Add(table);
            return box;
        }

        // ---------- O que se diz de uma máquina ----------

        /// <summary>O material que trabalha: o da última peça que fez ou, se ainda não fez nenhuma, o que está na linha.</summary>
        Substance Working(Machine m)
        {
            if (m.bp.IsFurnace) return Substance.Areia;
            if (m.bp.IsGlass) return Substance.Vidro;
            var s = m.LastOut(m.OutCell(0))?.substance ?? game.warehouse.Wanted.substance;
            return s == Substance.Areia ? Substance.Vidro : s;
        }

        string MaterialOf(Machine m) => m.bp.IsBooth ? "Aceita todos" : m.bp.IsAssembler ? m.bp.Accepts is string pair ? Capital(pair) : "Aceita todos" : Working(m).ToString();

        /// <summary>Peças por minuto a trabalhar sem parar.</summary>
        int PaceOf(Machine m)
        {
            float t = m.bp.CycleTime(Working(m), m.bp.IsGlass ? PairPart.Input(m.bp, game.orders, game.library) : null);
            if (m.HasArm) t = 0.7f + (t - 0.7f) / Balance.WearSpeed(Balance.WearState(m.Wear));
            return Mathf.Max(1, Mathf.FloorToInt(60 / t));
        }

        /// <summary>A saída parada por não ter tapete, ou null.</summary>
        Vector2Int? NoBelt(Machine m)
        {
            if (!m.Core.Blocked || m.Refused != null) return null;
            for (int s = 0; s < (m.bp.UsesSecondOutlet ? 2 : 1); s++)
                if (game.grid[m.OutCell(s)] == null) return m.OutCell(s);
            return null;
        }

        /// <summary>O que falta dizer sobre uma máquina parada, ou "".</summary>
        string WhyOf(Machine m) =>
            m.off ? ""
            : m.Thirsty ? m.DryPump != null ? "Clica na bomba e carrega em Encher." : m.Piped == 0 ? "Puxa um tubo de uma bomba até à cabine." : m.Chosen < 0 ? "Tem mais do que um tubo: escolhe em Cor." : "O tubo ainda vem vazio."
            : (m.Core.Far ?? m.Refusing) is string far && far.StartsWith("o braço") ? $"{Capital(far)}. {m.ArmFix}"
            : m.Refusing is string big ? $"Está uma peça parada à entrada: {big}."
            : m.Cooling > 0 && m.Core.Empty ? $"O vidro só se trabalha frio, abaixo de {Balance.Hot:0} graus. O que está à entrada arrefece ao ar em {Mathf.CeilToInt(m.Cooling)} s. Um túnel de arrefecer antes desta máquina é mais rápido."
            : m.Core.Problem != null ? Capital(m.Core.Problem.TrimEnd('.')) + "."
            : m.Core.Blocked && ColdAhead(m) ? "O vidro que já saiu ainda está a arrefecer à porta da máquina seguinte. Um túnel de arrefecer pelo meio despacha a linha."
            : m.Core.Blocked ? m.Refused is string no ? $"Na saída: {no}." : NoBelt(m) != null ? "Falta um tapete à saída." : "O tapete da saída está cheio ou virado para outro lado."
            : m.Core.Skipped is string left ? Capital(left) + (left.Contains(MachineCore.Cracking) ? "." : ". Passou sem ser trabalhada.")
            : m.Core.Waiting ? "Não chegam peças do lado do braço."
            : m.Core.WaitingFirst ? "Não chegam peças pela frente."
            : "";
    }
}
