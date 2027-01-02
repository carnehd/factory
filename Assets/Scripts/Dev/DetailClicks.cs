using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>As páginas de uma máquina: Detalhes, Melhorar e Reparar (-parte detalhes).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator DetailClicks()
        {
            var g = Game.I;
            void Clean()
            {
                g.CutTubes(g.grid.tubes.Values.SelectMany(t => t).ToList());
                foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
                typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 50000);
            }
            List<string> In(string id) => Root.Q(id)?.Query<Label>().ToList().Where(Seen).Select(l => l.text).ToList() ?? new List<string>();
            string State() => In("page-state").FirstOrDefault() ?? "";
            string Why() => Root.Q<Label>("page-why")?.text ?? "";
            // Os consumos: o valor antes de cada nome.
            string Cost(string name) { var all = In("page-spends"); int i = all.IndexOf(name); return i > 0 ? all[i - 1] : "–"; }
            bool Page() => Root.Q("page-side") is VisualElement v && Seen(v);
            VisualElement Window() { var v = Root.Q("page-side"); while (v != null && v.resolvedStyle.borderTopWidth < 1.5f) v = v.parent; return v; }
            void Drop(Substance m, RawForm f, Vector2Int cell, int dir)
            {
                var item = new PartItem(PartShape.Raw(m == Substance.Areia ? RawKind.Sand : new RawKind(f, m)), g.world);
                g.grid[cell].Reserve(item, cell);
                g.grid[cell].Enter(item, cell, dir, 0);
            }
            // Nada fica cortado nem sai da página, e a página não tapa a barra.
            string Look()
            {
                var bad = new List<string>();
                var w = Window();
                if (w == null) return "não há página";
                var r = w.worldBound;
                foreach (var l in w.Query<Label>().ToList())
                {
                    if (!Seen(l) || l.text == "") continue;
                    if (l.resolvedStyle.fontSize < 15.9f) bad.Add($"«{l.text}» pequeno");
                    bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                    var need = l.MeasureTextSize(l.text, wraps ? l.contentRect.width + 1 : 0, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    if (!wraps && need.x > l.contentRect.width + 1.5f || need.y > l.contentRect.height + 2 || l.worldBound.xMax > r.xMax || l.worldBound.yMax > r.yMax) bad.Add($"«{l.text}» não cabe");
                }
                if (Root.Q(className: "bar") is VisualElement bar && bar.worldBound.Overlaps(r)) bad.Add("a barra por baixo");
                return string.Join("; ", bad);
            }
            IEnumerator Open(Machine m) { g.hud.Open(Hud.Window.None); g.hud.ShowCard(m); g.hud.Details = true; yield return Wait(0.5f); }
            Clean();
            g.simSpeed = 0;
            g.rig.LookAt(new Vector3(12, 0.8f, 7f), 17, 0, 58);
            yield return Wait(1);

            // Uma máquina de braço sem tapete à saída.
            var cut = new MachineBlueprint { id = "ensaio-corte", name = "Corte ao meio", steps = { new ToolStep { type = ToolType.Lamina } } };
            g.library.Save(cut);
            var m = g.PlaceMachine(cut, C(12, 7), 1);
            yield return Wait(0.3f);
            yield return Click(ScreenOf(C(12, 7), BeltPath.Top));
            yield return Wait(0.5f);
            string Gems() => string.Join(" ", Root.Q("ring").Query<Gem>().ToList().ConvertAll(b => b.Q<Label>().text));
            Check(g.hud.Shown == m && !Page() && Gems() == "Editar Duplicar Vender Reparar Melhorar Parar Mover Ao lado Detalhes Automático", "clicar numa máquina mostra só os dez losangos: " + Gems());
            yield return ClickUi("card-repair");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("about-care-hand")) && Seen(Root.Q("about-wear")), "Reparar mostra o desgaste e as duas manutenções, ao lado da máquina");
            Shot("maq_reparar");
            yield return Wait(0.3f);
            yield return ClickUi("card-power");
            yield return Wait(0.3f);
            Check(m.off && Gems().Contains("Arrancar"), "Parar pára a máquina, e passa a Arrancar: " + Gems());
            yield return ClickUi("card-power");
            yield return Wait(0.3f);
            Check(!m.off && Gems().Contains("Parar"), "e arranca outra vez");
            yield return ClickUi("card-details");
            yield return Wait(0.6f);
            Check(Page() && State() == "À espera de peças", "Detalhes abre a página dela: " + State());
            Check(Cost("Luz") == "3 €" && Cost("Manutenção") == "0 €" && Cost("Por peça") == "–", $"parada, gasta 3 € de luz: {Cost("Luz")}, {Cost("Manutenção")}, {Cost("Por peça")}");
            Check(In("page-step-0").Contains("Lâmina") && In("page-step-13").Contains("14"), "os passos, com lugar para 14");
            Check(Look() == "", "tudo no sítio: " + Look());
            Shot("maq_espera");
            yield return Wait(0.3f);

            // O cursor da velocidade: onde está, e quanto gasta o braço.
            int usual = Pace();
            int Pace() => int.Parse(string.Concat(In("page-speed").First(t => t.EndsWith("por minuto")).TakeWhile(char.IsDigit)));
            var rail = Root.Q("page-drive").worldBound;
            Vector2 At(float k) => new Vector2((rail.xMin + 11 + (rail.width - 22) * k) / Root.worldBound.width * Screen.width, Screen.height - rail.center.y / Root.worldBound.height * Screen.height);
            yield return Click(At(1));
            yield return Wait(0.3f);
            Check(m.Drive == 100 && Pace() > usual && In("page-speed").Any(t => t.Contains("quatro vezes")), $"no fim anda mais depressa e gasta quatro vezes mais: {m.Drive}, {Pace()} em vez de {usual}");
            Shot("maq_depressa");
            yield return Wait(0.3f);
            yield return Click(At(0));
            yield return Wait(0.3f);
            Check(m.Drive == 30 && Pace() < usual && In("page-speed").Contains("Desgaste normal"), $"no princípio anda devagar: {m.Drive}, {Pace()}");
            yield return Click(At(50 / 70f));
            yield return Wait(0.3f);
            Check(m.Drive == 80 && Pace() == usual, $"e volta à normal: {m.Drive}, {Pace()}");

            // Melhorar: a árvore.
            yield return ClickUi("page-improve");
            yield return Wait(0.5f);
            Shot("maq_melhorar");
            yield return Wait(0.3f);
            int cash = g.Money;
            yield return ClickUi("improve-0");
            yield return Wait(0.3f);
            yield return ClickUi("improve-0");
            yield return Wait(0.3f);
            yield return ClickUi("improve-1");
            yield return Wait(0.3f);
            yield return ClickUi("about-extend");
            yield return Wait(0.3f);
            Check(m.levels[0] == 2 && m.levels[1] == 1 && m.levels[2] == 0 && m.Extended && g.Money == cash - 200 - 400 - 150 - Balance.ExtendPrice, $"quatro melhorias compradas por {cash - g.Money} €");
            Check(Root.Q("improve-0") == null && Seen(Root.Q("improve-1")) && Root.Q("about-extend") == null, "a linha completa deixa de vender");
            Shot("maq_melhorada");
            yield return Wait(0.3f);
            yield return ClickUi("page-back");
            yield return Wait(0.5f);
            Check(Page() && Pace() > usual && In("page-side").Contains("4 compradas"), $"a seta volta aos Detalhes, mais rápida: {Pace()} por minuto");
            yield return ClickUi("window-close");
            yield return Wait(0.3f);
            Check(!Page() && g.hud.Shown == m && Seen(Root.Q("card-edit")), "o X fecha a página, e a máquina continua escolhida");
            // Mudada de sítio, fica com o que se comprou.
            m = g.Move(m, C(12, 8), 1) as Machine;
            Check(m != null && m.levels[0] == 2 && m.levels[1] == 1 && m.Extended && m.Paid == cut.Cost + 750 + Balance.ExtendPrice, "mudar de sítio não perde as melhorias");
            g.RemoveEntity(m);
            m = g.PlaceMachine(cut, C(12, 7), 1);

            // A trabalhar, e depois com a saída tapada.
            Drop(Substance.Ferro, RawForm.Cubo, C(12, 7), 1);
            g.simSpeed = 1;
            yield return Wait(1);
            g.simSpeed = 0;
            yield return Open(m);
            Check(State() == "A trabalhar" && Cost("Luz") == "30 €", $"a trabalhar, a luz passa a 30 €: {State()}, {Cost("Luz")}");
            int day = Pace() * 10;
            string each = ((30 + Balance.ArmDay) / day).ToString("0.00", new System.Globalization.CultureInfo("pt-PT")) + " €";
            Check(Cost("Por peça") == each, $"por peça é o dia a dividir por {day} peças: {Cost("Por peça")} e {each}");
            Shot("maq_trabalha");
            yield return Wait(0.3f);
            g.simSpeed = 4;
            yield return Wait(4);
            g.simSpeed = 0;
            yield return Wait(0.4f);
            Check(State() == "Saída tapada" && Why() == "Falta um tapete à saída." && Seen(Root.Q("band-belt")), $"sem tapete, vermelha, com o motivo: {State()}, {Why()}");
            Check(Look() == "", "parada, tudo no sítio: " + Look());
            Shot("maq_parada");
            yield return Wait(0.3f);
            yield return ClickUi("band-belt");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Belt && !Page(), "Pôr tapete põe um tapete na mão e fecha a página");
            yield return DragCells(C(13, 7), C(16, 7));
            g.build.SetMode(BuildMode.Select);
            g.simSpeed = 2;
            yield return Wait(1.5f);
            g.simSpeed = 0;
            yield return Open(m);
            Check(m.Made == 1 && In("page-side").Contains("1") && State() != "Saída tapada", "com ele, a peça sai e fica contada");

            // Muito gasta: Reparar passa a botão principal.
            m.wear[0] = 0.95f;
            m.wear[2] = 0.7f;
            yield return Wait(0.4f);
            Check(In("about-wear").Contains("Muito gasto") && In("about-wear").Contains("Gasto"), "o desgaste diz-se por palavras: " + string.Join(" ", In("about-wear")));
            Shot("maq_gasta");
            yield return Wait(0.3f);
            yield return ClickUi("about-care-auto");
            yield return Wait(0.4f);
            Check(m.wear[0] < 0.1f && m.wear[2] < 0.1f, "e um clique repara as duas");

            // Fechar.
            g.hud.Back();
            yield return Wait(0.2f);
            Check(!Page() && !g.hud.MenuOpen && g.hud.Shown == m, "o Esc fecha a página, e a máquina continua escolhida");
            yield return ClickUi("card-move");
            yield return Wait(0.2f);
            Check(g.build.Mode == BuildMode.Move && !Page(), "enquanto se move, não está");
            g.build.SetMode(BuildMode.Select);

            // Com a Fábrica aberta, os números ficam na faixa. Abrir fecha-a e mostra os detalhes.
            g.hud.ShowCard(null);
            yield return Drawer(1);
            yield return ClickUi("placed-machine-0");
            yield return Wait(0.8f);
            Check(g.hud.DrawerOpen && !Page() && Seen(Root.Q("band-name")), "com a Fábrica aberta, a máquina escolhida fica na faixa");
            yield return ClickUi("band-open");
            yield return Wait(0.4f);
            Check(Page() && !g.hud.DrawerOpen, "Abrir fecha a Fábrica e mostra os detalhes");
            g.hud.Open(Hud.Window.None);

            // Os outros tipos de máquina.
            Clean();
            var oven = g.PlaceMachine(g.library.Find("modelo-forno"), C(12, 7), 1);
            Drop(Substance.Areia, RawForm.Cubo, C(12, 7), 1);
            g.simSpeed = 1;
            yield return Wait(1);
            g.simSpeed = 0;
            yield return Open(oven);
            Check(Cost("Luz") == "80 €" && Cost("Água") == "30 €" && Cost("Manutenção") == "20 €" && Root.Q("page-drive") == null, $"o forno junta a água e não tem cursor: {Cost("Luz")}, {Cost("Água")}, {Cost("Manutenção")}");
            Check(In("page-in").Contains("Caixa de areia") && Look() == "", "entra areia: " + Look());
            Shot("maq_forno");
            yield return Wait(0.3f);

            var join = new MachineBlueprint { id = "ensaio-junta", name = "Colar por cima com nome comprido", steps = { new ToolStep { type = ToolType.Junta } }, pair = { PairPart.Generic(RawForm.Cubo, Substance.Madeira), PairPart.Generic(RawForm.Cubo, Substance.Ferro) } };
            g.library.Save(join);
            var j = g.PlaceMachine(join, C(12, 3), 1);
            Drop(Substance.Madeira, RawForm.Cubo, C(12, 3), 1);
            g.simSpeed = 1;
            yield return Wait(1);
            g.simSpeed = 0;
            yield return Open(j);
            Check(In("page-in").Contains("Madeira com ferro") && State() == "Falta a peça 2" && Why() != "" && Look() == "", $"juntar mostra os dois materiais e o que falta: {State()}, {Why()} {Look()}");
            Shot("maq_juntar");
            yield return Wait(0.3f);

            var booth = g.PlaceMachine(MachineBlueprint.Booth(0), C(16, 8), 1);
            yield return Open(booth);
            Check(In("page-in").Contains("Qualquer peça") && State() == "Falta o tubo de tinta" && Look() == "", "a cabine aceita todas e diz que falta o tubo: " + State() + " " + Look());
            Shot("maq_cabine");
            yield return Wait(0.3f);
            g.SwitchThings(new Entity[] { booth }, false);
            yield return Wait(0.5f);
            Check(State() == "Desligada" && Cost("Luz") == "0 €", "desligada não gasta luz: " + State() + " " + Cost("Luz"));
            g.hud.Open(Hud.Window.None);
            g.hud.ShowCard(null);
            Clean();
        }
    }
}
