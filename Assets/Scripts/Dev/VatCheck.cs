using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>A misturadora e o depósito (-parte tinta): o que entra e sai, os preços, as quatro direções, guardar e abrir.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator VatRules()
        {
            Clean();
            SetMoney(500000);
            G.warehouse.Endless = true;
            var tubes = G.tubes;
            const TubeKind soft = TubeKind.Plástico;
            int Orange = Paints.Known[0].id, Purple = Paints.Known[2].id, Brown = Paints.Known[6].id;

            // Preço e sítio.
            int money = G.Money;
            var mix = G.PlaceVat(VatKind.Misturadora, C(8, 11), 0);
            var tank = G.PlaceVat(VatKind.Depósito, C(12, 11), 0);
            Check(mix != null && tank != null && money - G.Money == 600 && mix.cells.Count == 2 && !G.grid.Free(C(9, 11)) && tank.cells.Count == 1, $"misturadora 400 € em 2 células, depósito 200 € em 1 ({money - G.Money} €)");
            Check(G.PlaceVat(VatKind.Misturadora, C(7, 11), 0) == null && G.PlaceVat(VatKind.Depósito, C(9, 11), 0) == null, "não cabem uma por cima da outra");
            Check(G.hud.WalkState(mix) == "Escolhe a cor" && G.hud.WalkState(tank) == "Vazio: escolhe a cor", "acabadas de pôr: " + G.hud.WalkState(mix) + "; " + G.hud.WalkState(tank));

            // Tubos.
            Pump red = G.PlacePump(0, C(5, 11), 0), yellow = G.PlacePump(2, C(5, 13), 0), blue = G.PlacePump(1, C(5, 9), 0);
            Check(G.PlaceTube(Way(C(5, 11), C(8, 11)), soft) && G.PlaceTube(Way(C(5, 13), C(8, 13), C(8, 11)), soft), "duas bombas ligam-se à misturadora por tubos");
            Check(tubes.Refuse(Way(C(8, 8), C(8, 14)), soft) != null, "não se passa por cima: " + tubes.Refuse(Way(C(8, 8), C(8, 14)), soft));
            Check(G.SetRecipe(mix, Orange), "escolhe-se laranja");
            Check(mix.Ink == Orange && G.hud.WalkState(mix) == "Falta o tubo de saída", "com vermelho e amarelo, faz laranja: " + G.hud.WalkState(mix));
            G.SetRecipe(mix, Purple);
            Check(mix.Ink < 0 && mix.Lacks == "azul", "para roxo falta-lhe o azul: " + G.hud.WalkState(mix));
            Check(G.PlaceTube(Way(C(5, 9), C(8, 9), C(8, 11)), soft) && mix.Ink == Purple, "com o terceiro tubo já o faz");
            Check(tubes.Refuse(new[] { C(8, 12), C(8, 11) }, soft) is string three && three.Contains("três"), "não leva um quarto: " + tubes.Refuse(new[] { C(8, 12), C(8, 11) }, soft));
            Check(tubes.Touching().Count == 0, "e os tubos não se tocam");
            G.SetRecipe(mix, Orange);

            // Da misturadora ao depósito e daí à cabine.
            var booth = G.PlaceMachine(MachineBlueprint.Booth(0), C(14, 7), 1);
            Check(G.PlaceTube(Way(C(9, 11), C(12, 11)), soft) && G.PlaceTube(Way(C(12, 11), C(15, 11), C(15, 8)), soft), "misturadora, depósito e cabine");
            yield return Run(4);
            Check(tank.Ink == Orange && tank.from != null && tank.Feeds == 1 && mix.Feeds == 1 && booth.Thirst == null && booth.bp.steps[0].color == Orange, $"a cabine pinta de laranja, pelo depósito ({booth.bp.steps[0].color})");
            Check(red.Feeds == 1 && blue.Feeds == 1, "as bombas contam a misturadora como destino");
            Check(tubes.RefusePump(C(10, 11), 0) != null, "uma bomba não se liga ao tubo da mistura: " + tubes.RefusePump(C(10, 11), 0));
            Check(!G.PlaceTube(new[] { C(12, 12), C(12, 11) }, soft), "o depósito só tem duas bocas");

            // Pintar a sério, e a encomenda reconhece as cores misturadas.
            G.PlaceBelts(Way(C(16, 7), C(18, 7)), true);
            Give(booth, C(14, 7), 1, new PartItem(Raw(RawForm.Cubo, Substance.Madeira), G.world));
            yield return Run(8, () => booth.Made > 0 && booth.Core.Empty);
            var done = booth.LastOut(C(16, 7));
            Check(done != null && done.TagShare(FaceTag.FirstPaint + Orange) > 0.999f && Paints.On(done).Single() == Orange, "a peça sai toda laranja");
            float spent = red.Used + yellow.Used;
            Check(tank.Litres > 0 && Mathf.Abs(red.Used - yellow.Used) < 0.01f && blue.Used == 0 && Mathf.Abs(spent - tank.Litres - 6 * Balance.InkPerArea) < 0.05f, $"as bombas dão metade cada uma, e o que falta nelas está no depósito ou na peça ({red.Used:0.00} e {yellow.Used:0.00} litros)");
            red.Draw(red.Litres);
            yield return Run(0.5f);
            Check(mix.Lacks == "vermelho" && booth.Thirst == null, "sem vermelho, a misturadora para, e a cabine gasta o que há no depósito");
            G.FillPump(red);
            yield return Run(5);
            Check(mix.Ink == Orange, "e volta a fazer laranja quando se enche a bomba");
            var other = Processor.Apply(Raw(RawForm.Cubo, Substance.Madeira), new ToolStep { type = ToolType.Tinta, color = Purple }).main;
            var plain = Raw(RawForm.Cubo, Substance.Madeira);
            Check(!Order.SameColours(done, other) && !Order.SameColours(done, plain) && Order.SameColours(done, done) && Order.SameColours(plain, plain), "uma encomenda não confunde laranja com roxo, nem com madeira por pintar");
            var wasGreen = Processor.Apply(plain, new ToolStep { type = ToolType.Tinta, color = 3 }).main;
            Check(Order.SameColours(wasGreen, wasGreen) && !Order.SameColours(wasGreen, plain), "e as cores antigas continuam iguais");

            // Mudar de cor custa a tinta que vai nos tubos, até ao fim.
            int cells = tubes.Net(tubes.At(C(9, 11))).Count + tubes.Net(tubes.At(C(15, 10))).Count, cost = G.FlushCost(mix, Purple);
            Check(cost == Tubes.FlushPrice(cells), $"mudar de cor perde {cost} € em {cells} células, antes e depois do depósito");
            // Fechado, guarda a cor dele.
            G.CloseTank(tank, true);
            Check(G.FlushCost(mix, Purple) == Tubes.FlushPrice(tubes.Net(tubes.At(C(9, 11))).Count), "com o depósito fechado, só perde a dos tubos dela");
            money = G.Money;
            int due = G.FlushCost(mix, Purple);
            G.SetRecipe(mix, Purple);
            yield return Run(4);
            Check(money - G.Money == due && tank.Ink == Orange && mix.Ink == Purple && booth.bp.steps[0].color == Orange, "fechado, o depósito continua a dar laranja, e a misturadora faz roxo");
            Check(G.PlaceTube(Way(C(10, 11), C(10, 7), C(14, 7)), soft), "um ramal da misturadora vai direto à cabine");
            yield return Run(4);
            Check(booth.Piped == 2 && booth.Inks.Contains(Orange) && booth.Inks.Contains(Purple), "e a cabine tem as duas cores para escolher");

            // Guardar e abrir.
            G.recipes.Keep("Pôr do sol", Orange);
            string Tell() => JsonUtility.ToJson(new FactoryData { vats = FactoryData.From(G).vats, tubes = FactoryData.From(G).tubes, recipes = FactoryData.From(G).recipes });
            string sheet = Tell();
            G.Save();
            yield return Crash();
            tubes = G.tubes;
            yield return Run(1);
            Check(Tell() == sheet, "volta a abrir igual");
            (mix, tank, booth) = (G.grid.entities.OfType<Vat>().First(v => v.Mixes), G.grid.entities.OfType<Vat>().First(v => !v.Mixes), G.grid.entities.OfType<Machine>().First());
            Check(mix.Ink == Purple && tank.Ink == Orange && tank.Closed && booth.Inks.Contains(Orange) && booth.Inks.Contains(Purple) && G.hud.InkName(Orange) == "Pôr do sol", "com as cores, o depósito fechado e a receita com nome");
            var old = JsonUtility.FromJson<FactoryData>("{\"version\":4}");
            Check((old.vats?.Count ?? 0) == 0 && (old.recipes?.Count ?? 0) == 0, "um ficheiro de antes abre sem nada disto");

            // Abrir outra vez enche com o que chega. Mudar de sítio e apagar.
            G.CloseTank(tank, false);
            yield return Run(4);
            Check(tank.Ink == Purple && booth.Inks.Count(i => i == Purple) == 2, "aberto, enche de roxo e passa-o à cabine");
            int stock = G.Money;
            var moved = G.Move(tank, C(12, 13), 2) as Vat;
            Check(moved != null && moved.Ink == Purple && G.Money == stock && G.grid[C(12, 11)] == null, "o depósito muda de sítio, grátis, e leva a cor");
            G.RemoveEntity(moved);
            G.RemoveEntity(mix);
            Check(G.Money == stock + 600, "apagar devolve o que custaram");
            yield return Run(1);
            Check(booth.Thirst != null, "sem misturadora, a cabine fica sem tinta: " + booth.Thirst);

            // As quatro direções, com os três tubos a chegarem de todas as maneiras, sem se tocarem e a acabar nas bocas.
            Clean();
            SetMoney(500000);
            string bad = "";
            int tries = 0;
            float loose = 0;
            foreach (var kind in new[] { VatKind.Misturadora, VatKind.Depósito })
                for (int rot = 0; rot < 4; rot++)
                {
                    var v = G.PlaceVat(kind, C(12, 9), rot);
                    var sides = Enumerable.Range(0, 4).Where(d => v.Out == v.cell || v.cell + Dir.Cell(d) != v.Out).ToArray();
                    // Cada tubo por um dos lados, e também dois e três pelo mesmo.
                    foreach (var plan in Plans(sides, v.Holds))
                    {
                        tries++;
                        int n = 0;
                        for (int i = 0; i < plan.Length; i++)
                        {
                            // Os que vêm pelo mesmo lado vêm lado a lado, cada um do seu sítio.
                            int d = plan[i], nth = plan.Take(i).Count(x => x == d);
                            var from = C(12, 9) + Dir.Cell(d);
                            var way = new[] { from + Dir.Cell(d) + (nth == 0 ? Dir.Cell(d) : Dir.Cell(nth == 1 ? d + 1 : d + 3)), from + Dir.Cell(d), from, C(12, 9) };
                            if (G.PlaceTube(way, soft)) n++; else bad += $"{kind} {rot} {string.Join("", plan)}: {tubes.Refuse(way, soft)}; ";
                        }
                        if (tubes.Touching().Count > 0) bad += $"{kind} {rot} {string.Join("", plan)}: tocam-se em {string.Join(" ", tubes.Touching())}; ";
                        var ends = tubes.All(C(12, 9)).Select(t => tubes.Lines(t)[0].p.Last()).ToList();
                        if (ends.Count != plan.Length) bad += $"{kind} {rot} {string.Join("", plan)}: {ends.Count} tubos; ";
                        for (int i = 0; i < ends.Count; i++) for (int k = i + 1; k < ends.Count; k++) if ((ends[i] - ends[k]).magnitude < 0.1f) bad += $"{kind} {rot} {string.Join("", plan)}: duas na mesma boca; ";
                        foreach (var e in ends) loose = Mathf.Max(loose, Mathf.Abs(e.y - 1.93f));
                        G.CutTubes(G.grid.tubes.Values.SelectMany(a => a).ToList());
                    }
                    G.RemoveEntity(v);
                }
            Check(bad == "" && loose < 0.001f, $"{tries} maneiras de chegar à misturadora e ao depósito, viradas para os quatro lados. {bad}");

            // Um forno chega ao teto.
            var oven = G.PlaceMachine(OvenTrial.Make("Copo", OvenTrial.Shapes[0].step, 0), C(12, 9), 0);
            Check(tubes.Refuse(Way(C(12, 6), C(12, 12)), soft) is string roof && roof.Contains("forno") && tubes.Route(new[] { C(12, 6) }, C(12, 12)) is List<Vector2Int> round && !round.Contains(C(12, 9)), "um tubo dá a volta ao forno: " + tubes.Refuse(Way(C(12, 6), C(12, 12)), soft));
            G.RemoveEntity(oven);
            G.PlaceTube(Way(C(12, 6), C(12, 12)), soft);
            Check(!G.CanPlace(C(12, 9), 0, OvenTrial.Make("Copo", OvenTrial.Shapes[0].step, 0)), "e um forno não se põe por baixo de um tubo");

            foreach (var (name, near, far) in Part.Made()) if (name.StartsWith("Misturadora") || name.StartsWith("Depósito")) Debug.Log($"[Jogo] certo: {name}: {near} triângulos perto, {far} longe");
        }

        static IEnumerable<int[]> Plans(int[] sides, int most)
        {
            foreach (int a in sides)
            {
                yield return new[] { a };
                foreach (int b in sides)
                {
                    if (b < a) continue;
                    yield return new[] { a, b };
                    if (most > 2) foreach (int c in sides) if (c >= b) yield return new[] { a, b, c };
                }
            }
        }
    }
}

namespace Factory
{
    public sealed partial class Hud { internal string WalkState(Entity e) => StateOf(e).text; }

    public sealed partial class AutoTest
    {
        /// <summary>A misturadora e o depósito com o rato (-parte tinta).</summary>
        IEnumerator VatClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.warehouse.Endless = true;
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.rig.LookAt(new Vector3(11, 0.6f, 9.5f), 14, -12, 42);
            yield return Wait(0.6f);
            yield return ClickUi("machine-mixer");
            Check(g.build.Mode == BuildMode.Vat, "a misturadora está na faixa das máquinas");
            yield return MoveTo(ScreenOf(C(8, 11)));
            yield return Wait(0.4f);
            Shot("tinta_na_mao");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(8, 11)));
            var mix = g.grid[C(8, 11)] as Vat;
            Check(mix != null && g.hud.Shown == mix && Seen(Root.Q("paint-panel")), "um clique põe-na, e abre o painel das cores");
            if (mix == null) yield break;
            yield return Wait(0.4f);
            Shot("tinta_painel");
            yield return Wait(0.2f);
            // Dois de amarelo e um de azul.
            foreach (var part in Enumerable.Range(0, Paints.Bases)) while (g.hud.PaintPanel.Parts[part] > 0) yield return ClickUi("paint-less-" + part);
            yield return ClickUi("paint-more-1");
            yield return ClickUi("paint-more-1");
            yield return ClickUi("paint-more-2");
            yield return ClickUi("paint-go");
            yield return Wait(0.3f);
            Check(mix.Recipe == Paints.Id(0, 2, 1, 0, 0), $"escolhem-se as partes e carrega-se em Fazer esta cor ({mix.Recipe}, {string.Join(",", g.hud.PaintPanel?.Parts ?? new int[0])}, {g.hud.Shown}, {Root.Q<Button>("paint-go").enabledInHierarchy}, {Root.Q<Button>("paint-go").worldBound})");
            Shot("tinta_faltam");
            yield return Wait(0.2f);
            g.RemoveEntity(mix);
            var (mixer, tank, booth) = VatTrial.Build(g);
            g.simSpeed = 1;
            yield return Wait(1);
            g.hud.ShowCard(mixer);
            yield return Wait(0.6f);
            Check(g.hud.WalkState(mixer).StartsWith("A fazer"), "a fábrica de ensaio mistura: " + g.hud.WalkState(mixer));
            Shot("tinta_a_fazer");
            yield return Wait(0.2f);
            g.hud.ShowCard(tank);
            yield return Wait(0.5f);
            Shot("tinta_deposito");
            yield return Wait(0.2f);
            yield return ClickUi("card-shut");
            Check(tank.Closed, "o depósito fecha-se com um clique");
            g.hud.ShowCard(booth);
            yield return Wait(0.3f);
            yield return ClickUi("card-colour");
            yield return Wait(0.4f);
            Shot("tinta_cabine");
            yield return Wait(0.2f);
            g.hud.ShowCard(null);
            g.rig.LookAt(new Vector3(8.6f, 0.9f, 11), 4.2f, 15, 18);
            yield return Wait(0.8f);
            Shot("tinta_misturadora_perto");
            yield return Wait(0.2f);
            g.rig.LookAt(new Vector3(8.6f, 1.4f, 11), 4.6f, 150, 32);
            yield return Wait(0.7f);
            Shot("tinta_misturadora_tras");
            yield return Wait(0.2f);
            g.rig.LookAt(new Vector3(12, 1.2f, 11), 4.2f, 20, 22);
            yield return Wait(0.7f);
            Shot("tinta_deposito_perto");
            yield return Wait(0.2f);
            g.rig.LookAt(new Vector3(11, 0.6f, 9.5f), 14, -12, 38);
            yield return Until(() => booth.Made > 1, 90);
            Shot("tinta_tudo");
            yield return Wait(0.3f);
            Check(booth.Made > 1, $"a cabine pinta peças com a cor misturada ({booth.Made})");
        }
    }
}
