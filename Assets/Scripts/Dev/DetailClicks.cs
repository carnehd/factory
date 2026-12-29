using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Os detalhes da máquina escolhida (-parte detalhes).</summary>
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
            VisualElement About() => Root.Q("about");
            List<string> All(string cls) => About().Query<Label>(className: cls).ToList().Select(l => l.text).ToList();
            string First(string cls) => All(cls).FirstOrDefault() ?? "";
            string Kind() => new[] { "ok", "hm", "no" }.FirstOrDefault(k => Root.Q("about-state").ClassListContains(k));
            void Drop(Substance m, RawForm f, Vector2Int cell, int dir)
            {
                var item = new PartItem(PartShape.Raw(m == Substance.Areia ? RawKind.Sand : new RawKind(f, m)), g.world);
                g.grid[cell].Reserve(item, cell);
                g.grid[cell].Enter(item, cell, dir, 0);
            }
            // Nada desliza, se tapa, sai do sítio ou fica cortado.
            string Look()
            {
                var bad = new List<string>();
                var r = About().worldBound;
                float left = g.hud.DrawerOpen ? 332 : 20;
                if (Mathf.Abs(r.xMin - left) > 1 || Mathf.Abs(r.yMin - 90) > 1 || Mathf.Abs(r.width - 304) > 1 || r.height > 697) bad.Add($"está em {r}");
                if (About().Q<ScrollView>() != null) bad.Add("desliza");
                foreach (var l in About().Query<Label>().ToList())
                {
                    if (!Seen(l) || l.text == "") continue;
                    bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                    var need = l.MeasureTextSize(l.text, wraps ? l.contentRect.width + 1 : 0, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    if (!wraps && need.x > l.contentRect.width + 1.5f || need.y > l.contentRect.height + 2 || l.worldBound.xMax > r.xMax || l.worldBound.yMax > r.yMax) bad.Add($"«{l.text}» não cabe");
                }
                foreach (var b in Root.Q("ring").Query<Gem>().ToList()) if (b.worldBound.Overlaps(r)) bad.Add(b.name + " por cima");
                if (Root.Q(className: "who") is VisualElement who && who.worldBound.Overlaps(r)) bad.Add("a etiqueta por cima");
                if (g.hud.DrawerOpen && Root.Q("drawer").worldBound.Overlaps(r)) bad.Add("a gaveta por baixo");
                if (Root.Q(className: "bar") is VisualElement bar && bar.worldBound.Overlaps(r)) bad.Add("a barra por baixo");
                return string.Join("; ", bad);
            }
            Clean();
            g.simSpeed = 0;
            g.rig.LookAt(new Vector3(12, 0.8f, 7f), 17, 0, 58);
            yield return Wait(1);

            // Uma máquina de braço sem tapete à saída.
            var cut = new MachineBlueprint { id = "ensaio-corte", name = "Corte ao meio", steps = { new ToolStep { type = ToolType.Lamina } } };
            g.library.Save(cut);
            var m = g.PlaceMachine(cut, C(12, 7), 1);
            yield return Click(ScreenOf(C(12, 7), BeltPath.Top));
            yield return Wait(0.5f);
            string Gems() => string.Join(" ", Root.Q("ring").Query<Gem>().ToList().ConvertAll(b => b.Q<Label>().text));
            Check(g.hud.Shown == m && !Seen(About()) && Gems() == "Editar Duplicar Vender Reparar Melhorar Parar Mover Detalhes", "clicar numa máquina mostra só os oito losangos: " + Gems());
            yield return MoveTo(ScreenOf(Root.Q("card-improve")));
            yield return Wait(0.2f);
            Shot("losangos");
            yield return Wait(0.3f);
            yield return ClickUi("card-improve");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("about-extend")) && Root.Q("about-wear") == null, "Melhorar mostra a extensão do braço");
            Shot("losangos_melhorar");
            yield return Wait(0.3f);
            yield return ClickUi("card-repair");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("about-care-hand")) && Root.Q("about-extend") == null, "Reparar mostra o desgaste e as duas manutenções");
            yield return ClickUi("card-power");
            yield return Wait(0.3f);
            Check(m.off && Gems().Contains("Arrancar"), "Parar pára a máquina, e passa a Arrancar: " + Gems());
            yield return ClickUi("card-power");
            yield return Wait(0.3f);
            Check(!m.off && Gems().Contains("Parar"), "e arranca outra vez");
            yield return ClickUi("card-details");
            yield return Wait(0.5f);
            Check(g.hud.Shown == m && Seen(About()) && Seen(Root.Q("card-edit")), "Detalhes abre a página dela, com os losangos à volta");
            var gems = Root.Q("ring").Query<Gem>().ToList();
            Check(gems.TrueForAll(b => b.worldBound.xMin >= About().worldBound.xMax && b.worldBound.yMin > 60 && b.worldBound.yMax < Root.Q("ring").Q(className: "who").worldBound.yMin + 1), "nenhum losango fica por baixo da página, nem o nome por baixo deles");
            Check(First("about-name") == "Corte ao meio" && First("about-material") == g.warehouse.Wanted.substance.ToString() && About().Q<TextField>() == null, $"em cima, o nome e o material: {First("about-name")}, {First("about-material")}");
            Check(Kind() == "hm" && First("about-what") == "À espera de peças" && Root.Q("about-belt") == null, "sem peças, a faixa é amarela: " + First("about-what"));
            Check(string.Join(" ", All("about-value")) == $"{Mathf.FloorToInt(60 / cut.CycleTime(g.warehouse.Wanted.substance))} 0 3 €", "três números: " + string.Join(" / ", All("about-value")));
            Check(First("about-cost") == "3 € por dia", "parada, os Consumos dizem o valor do dia: " + First("about-cost"));
            Check(Look() == "", "tudo no sítio: " + Look());
            Shot("det_espera");
            yield return Wait(0.3f);

            // Consumos.
            yield return ClickUi("about-spending");
            yield return Wait(0.2f);
            var cells = All("about-cell");
            Check(Seen(Root.Q("about-table")) && string.Join("|", cells) == "|por dia|por peça|Luz|3 €|–|Manutenção|0 €|–|Total|3 €|–", "a tabela, parada: " + string.Join("|", cells));
            Check(All("about-line-value").SequenceEqual(new[] { Ui.Euro(m.Refund) }), "e quanto se recebe ao apagar: " + string.Join(" ", All("about-line-value")));
            Check(Look() == "", "aberta, tudo no sítio: " + Look());

            // A trabalhar, e depois com a saída tapada.
            Drop(Substance.Ferro, RawForm.Cubo, C(12, 7), 1);
            g.simSpeed = 1;
            yield return Wait(1);
            g.simSpeed = 0;
            yield return Wait(0.4f);
            Check(Kind() == "ok" && All("about-value")[2] == "30 €", "a trabalhar, a faixa fica verde e a luz passa a 30 €");
            int day = int.Parse(All("about-value")[0]) * 10;
            Check(First("about-cost") == ((30 + Balance.ArmDay) / day).ToString("0.00", new System.Globalization.CultureInfo("pt-PT")) + " € por peça", $"por peça é o dia a dividir por {day} peças: {First("about-cost")}");
            Shot("det_trabalha");
            yield return Wait(0.3f);
            g.simSpeed = 4;
            yield return Wait(4);
            g.simSpeed = 0;
            yield return Wait(0.4f);
            Check(Kind() == "no" && First("about-what") == "Saída tapada" && First("about-why") == "Falta um tapete à saída." && Seen(Root.Q("about-belt")), $"sem tapete, vermelha, com o motivo: {First("about-what")}, {First("about-why")}");
            Check(First("about-material") == "Ferro", "e o material passa a ser o da peça que fez: " + First("about-material"));
            Check(Look() == "", "parada, tudo no sítio: " + Look());
            Shot("det_parada");
            yield return Wait(0.3f);
            yield return ClickUi("about-belt");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Belt && !Seen(About()), "Pôr tapete põe um tapete na mão e fecha os detalhes");
            yield return DragCells(C(13, 7), C(16, 7));
            g.build.SetMode(BuildMode.Select);
            g.simSpeed = 2;
            yield return Wait(1.5f);
            g.simSpeed = 0;
            g.hud.ShowCard(m);
            yield return Wait(0.4f);
            Check(m.Made == 1 && All("about-value")[1] == "1" && Kind() != "no", "com ele, a peça sai e fica contada");

            // Fechar.
            yield return ClickUi("about-close");
            yield return Wait(0.2f);
            Check(g.hud.Shown == m && !Seen(About()) && Seen(Root.Q("card-edit")), "o X fecha a página, e a máquina continua escolhida");
            g.hud.ShowCard(m);
            g.hud.Details = true;
            yield return Wait(0.3f);
            g.hud.Back();
            yield return Wait(0.2f);
            Check(!Seen(About()) && !g.hud.MenuOpen, "o Esc também");
            g.hud.ShowCard(m);
            yield return Wait(0.3f);
            yield return Click(ScreenOf(C(17, 11)));
            yield return Wait(0.3f);
            Check(!Seen(About()), "e um clique no chão");
            g.hud.ShowCard(m);
            yield return Wait(0.3f);
            yield return ClickUi("card-move");
            yield return Wait(0.2f);
            Check(g.build.Mode == BuildMode.Move && !Seen(About()), "enquanto se move, não está");
            g.build.SetMode(BuildMode.Select);
            g.hud.ShowCard(m);
            yield return Wait(0.3f);
            g.hud.Open(Hud.Window.Material);
            yield return Wait(0.3f);
            Check(!Seen(About()), "abrir o Material fecha os detalhes");
            g.hud.Open(Hud.Window.None);

            // Encostada à esquerda, os botões não tapam os detalhes.
            g.rig.LookAt(new Vector3(26, 0.8f, 7f), 17, 0, 58);
            yield return Wait(0.8f);
            g.hud.ShowCard(m);
            yield return Wait(0.4f);
            Check(Look() == "", "com a máquina à esquerda, os botões ficam ao lado: " + Look());

            // Ao lado da gaveta, e em vez da ficha.
            g.hud.ShowCard(null);
            yield return Drawer(1);
            yield return ClickUi("placed-machine-0");
            yield return Wait(0.8f);
            Check(g.hud.DrawerOpen && Seen(About()) && Root.Q("drawer").Q(className: "sheet") == null, "com a Fábrica aberta ficam ao lado, e a ficha da lista sai");
            Check(Look() == "", "ao lado da gaveta, tudo no sítio: " + Look());
            Shot("det_gaveta");
            yield return Wait(0.3f);
            g.hud.ToggleFactory();
            yield return Wait(0.2f);
            Check(Seen(About()) && Look() == "", "ao fechar a Fábrica, voltam para a margem: " + Look());

            // Os outros tipos de máquina.
            Clean();
            g.rig.LookAt(new Vector3(12, 0.8f, 7f), 17, 0, 58);
            var oven = g.PlaceMachine(g.library.Find("modelo-forno"), C(12, 7), 1);
            Drop(Substance.Areia, RawForm.Cubo, C(12, 7), 1);
            g.simSpeed = 1;
            yield return Wait(1);
            g.simSpeed = 0;
            g.hud.ShowCard(oven);
            yield return Wait(0.5f);
            cells = All("about-cell");
            Check(First("about-material") == "Areia" && string.Join("|", cells.Where((_, i) => i % 3 != 2)) == "|por dia|Luz|80 €|Água|30 €|Manutenção|20 €|Total|130 €", "o forno junta a água: " + string.Join("|", cells));
            Check(All("about-line-value")[0] == "1 peça" && Look() == "", "e quantas peças dá uma caixa de areia: " + Look());
            Shot("det_forno");
            yield return Wait(0.3f);

            var join = new MachineBlueprint { id = "ensaio-junta", name = "Colar por cima com nome comprido", steps = { new ToolStep { type = ToolType.Junta } }, pair = { PairPart.Generic(RawForm.Cubo, Substance.Madeira), PairPart.Generic(RawForm.Cubo, Substance.Ferro) } };
            g.library.Save(join);
            var j = g.PlaceMachine(join, C(12, 3), 1);
            Drop(Substance.Madeira, RawForm.Cubo, C(12, 3), 1);
            g.simSpeed = 1;
            yield return Wait(1);
            g.simSpeed = 0;
            g.hud.ShowCard(j);
            yield return Wait(0.5f);
            Check(First("about-material") == "Madeira com ferro" && First("about-what") == "Falta a peça 2" && First("about-why") != "", $"juntar mostra os dois materiais e o que falta: {First("about-material")}, {First("about-what")}");
            Shot("det_juntar");
            yield return Wait(0.3f);
            g.RemoveEntity(j);
            j = g.PlaceMachine(join, C(12, 3), 1);
            Drop(Substance.Madeira, RawForm.Cubo, j.Second, 1);
            g.simSpeed = 1;
            yield return Wait(1);
            g.simSpeed = 0;
            g.hud.ShowCard(j);
            yield return Wait(0.5f);
            Check(First("about-what") == "Falta a peça 1" && Kind() == "hm" && All("about-value")[2] == "3 €", "só com a peça 2, falta a 1: " + First("about-what"));

            var booth = g.PlaceMachine(MachineBlueprint.Booth(0), C(16, 8), 1);
            g.hud.ShowCard(booth);
            yield return Wait(0.5f);
            Check(First("about-material") == "Aceita todos" && First("about-what") == "Falta o tubo de tinta" && Look() == "", "a cabine aceita todos e diz que falta o tubo: " + First("about-what") + " " + Look());
            Shot("det_cabine");
            yield return Wait(0.3f);
            g.SwitchThings(new Entity[] { booth }, false);
            yield return Wait(0.5f);
            Check(First("about-what") == "Desligada" && All("about-value")[2] == "0 €", "desligada não gasta luz: " + First("about-what") + " " + All("about-value")[2]);
            yield return ClickUi("about-spending");
            yield return Wait(0.2f);
            Check(Root.Q("about-table") == null, "um clique volta a fechar os Consumos");
            g.hud.ShowCard(null);
            Clean();
        }
    }
}
