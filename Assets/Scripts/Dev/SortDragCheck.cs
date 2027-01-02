using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Value = Factory.SorterRules.Value;

namespace Factory.Dev
{
    public sealed partial class GameCheck
    {
        /// <summary>As regras do separador feitas a arrastar (-parte puxarpeca): vale a última escolha, não há duas iguais, e a máquina cumpre-as.</summary>
        IEnumerator SortDragRules()
        {
            Clean();
            G.ResizeWarehouse(26, 24);
            SetMoney(500000);
            PartShape Raw(RawForm f, Substance m) => PartShape.Raw(new RawKind(f, m));
            Value P(PartShape s) => new Value { key = "s:" + ShapeText.Of(s), name = "x", shape = ShapeText.Of(s) };
            Value M(Substance m) => new Value { key = ((int)m).ToString() };
            Value F(PartShape s) => new Value { key = SortRead.Of(s).form };
            PartShape iron = Raw(RawForm.Cubo, Substance.Ferro), wood = Raw(RawForm.Cubo, Substance.Madeira), bar = Raw(RawForm.Barra, Substance.Ferro), glass = Raw(RawForm.Chapa, Substance.Vidro);
            const int Front = Sorter.Front, Left = Sorter.Left, Right = Sorter.Right;

            // ---------- As regras ----------
            var r = new SorterRules();
            int To(PartShape s) => r.WayOf(r.Which(s));
            Check(To(iron) == Front, "sem regras, vai tudo em frente");
            r.Send(Right, SortField.Material, M(Substance.Ferro), iron);
            Check(To(iron) == Right && To(bar) == Right && To(wood) == Front && r.rules.Count == 1, "tudo de ferro para a direita: o cubo e a barra vão, a madeira não");
            r.Send(Left, SortField.Peça, P(iron), iron);
            Check(To(iron) == Left && To(bar) == Right, "só este cubo para a esquerda: a barra continua para a direita");
            r.Send(Right, SortField.Forma, F(wood), wood);
            Check(To(wood) == Right && To(iron) == Left, "todos os cubos para a direita: o que se escolheu sozinho fica onde estava");
            r.Send(Front, SortField.Material, M(Substance.Ferro), bar);
            Check(To(bar) == Front && r.Goes(Right).All(g => g.field != SortField.Material), "o ferro muda de lado, e não fica nos dois");
            r.Send(Right, SortField.Material, M(Substance.Ferro), iron);
            Check(To(iron) == Right && !r.Goes(Left).Any(), "arrastar o próprio cubo e escolher tudo de ferro leva-o também");
            r.Drop(SortField.Material, M(Substance.Ferro).key);
            r.Drop(SortField.Forma, F(wood).key);
            Check(r.rules.Count == 0 && To(iron) == Front, "tirar tudo: vai outra vez para o resto");
            r.rest = Left;
            Check(To(glass) == Left && r.Uses(Left) && !r.Uses(Front), "o resto para a esquerda");

            // Uma regra feita na página, com E e NÃO, fica como estava e vem depois das arrastadas.
            r = new SorterRules();
            r.rules.Add(new SorterRules.Rule { way = Left, groups = { new SorterRules.Group { conds = { new SorterRules.Cond { field = (int)SortField.Material, values = { M(Substance.Ferro) } }, new SorterRules.Cond { field = (int)SortField.Forma, not = true, values = { F(iron) } } } } } });
            Check(To(bar) == Left && To(iron) == Front && r.Goes(Left).Single().value == null, "regra da página: ferro que não seja cubo, à esquerda");
            r.Send(Right, SortField.Forma, F(bar), bar);
            r.Drop(SortField.Material, M(Substance.Ferro).key);
            Check(To(bar) == Right && r.rules.Count == 2 && r.rules[1].groups[0].conds.Count == 2, "a arrastada vem primeiro, e a da página não perde nada");

            // Ao acaso: a peça arrastada vai sempre para onde se mandou, e nunca há mais de oito regras nem a mesma coisa em dois lados.
            var random = new System.Random(7);
            var all = new List<PartShape>();
            foreach (var m in new[] { Substance.Madeira, Substance.Ferro, Substance.Alumínio }) foreach (var f in Warehouse.FormsOf(m)) all.Add(Raw(f, m));
            all.Add(glass);
            int wrong = 0, twice = 0, most = 0, full = 0, sent = 0;
            for (int go = 0; go < 60; go++)
            {
                r = new SorterRules();
                for (int i = 0; i < 25; i++)
                {
                    var s = all[random.Next(all.Count)];
                    int way = random.Next(3), what = random.Next(3);
                    if (r.Send(way, (SortField)(what == 0 ? 0 : what == 1 ? 1 : 3), what == 0 ? P(s) : what == 1 ? F(s) : M(s.bodies[0].substance), s)) { sent++; if (To(s) != way) wrong++; } else full++;
                    var keys = Enumerable.Range(0, 3).SelectMany(w => r.Goes(w)).Select(g => g.field + g.value.key).ToList();
                    if (keys.Distinct().Count() != keys.Count) twice++;
                    most = Mathf.Max(most, r.rules.Count);
                }
            }
            Check(wrong == 0 && twice == 0 && most <= SorterRules.Most, $"{sent} arrastadas ao acaso: {wrong} para o lado errado, {twice} repetidas, no máximo {most} regras, {full} recusadas por não caberem");

            // ---------- Na fábrica ----------
            Clean();
            var k = SorterMap.Build(G);
            var feeders = G.grid.entities.OfType<Feeder>().ToList();
            yield return Run(40, () => k.seen.Count == 4);
            Check(feeders.Count == 4 && feeders.All(f => !f.Loose && f.Refused == null) && k.seen.Count == 4, $"mapa: quatro fontes, e passaram {k.seen.Count} peças diferentes. {string.Join("; ", feeders.Select(f => G.hud.WalkState(f)))}");
            Check(k.Feeds().Count > 5 && k.Feeds()[0].belt.cell == k.FeedCell, $"os tapetes que chegam: {k.Feeds().Count}");
            k.rules.Send(Right, SortField.Material, M(Substance.Ferro), iron);
            k.rules.Send(Left, SortField.Peça, P(glass), glass);
            k.Changed();
            Bin End(int way) => (Bin)G.grid[k.cell + Dir.Cell(k.Way(way)) * 6];
            yield return Run(12);
            int[] had = (int[])k.By.Clone(), gone = { End(0).Gone, End(1).Gone, End(2).Gone };
            var bad = new List<string>();
            yield return Run(60, null, () =>
            {
                for (int w = 0; w < 3; w++)
                    foreach (var i in ((Belt)G.grid[k.OutCell(w) + Dir.Cell(k.Way(w)) * 2]).on.Select(o => o.item))
                        if ((i.Shape.Has(Substance.Ferro) ? Right : i.Shape.Has(Substance.Vidro) ? Left : Front) != w) bad.Add($"{i.Shape.bodies[0].substance} em {w}");
            });
            Check(bad.Count == 0 && Enumerable.Range(0, 3).All(w => k.By[w] > had[w]), $"na máquina: em frente {k.By[0] - had[0]}, esquerda {k.By[1] - had[1]}, direita {k.By[2] - had[2]}; fora do sítio {bad.Count} {bad.FirstOrDefault()}");
            Check(Enumerable.Range(0, 3).All(w => End(w).Gone > gone[w]), "e chegam ao fim das três saídas");
            var at = k.cell;
            G.Save();
            yield return Crash();
            k = G.grid[at] as Sorter;
            Check(k != null && k.rules.Goes(Right).Single().value.key == M(Substance.Ferro).key && k.rules.Goes(Left).Single().field == SortField.Peça, "ao sair e voltar a entrar, as regras são as mesmas");
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Arrastar peças para as saídas do separador, com o rato (-parte puxarpeca).</summary>
        IEnumerator SortDragClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            var k = SorterMap.Build(g);
            var rules = k.rules;
            g.rig.LookAt(new Vector3(14, 0.4f, 9), 9, 20, 52);
            yield return Until(() => k.seen.Count == 4, 40);
            string Says(string id) => string.Join(" ", Root.Q(id)?.Query<Label>().ToList().Select(l => l.text) ?? new string[0]);
            Vector2 Exit(int way, float far = 2.2f) => At(FactoryGrid.World(k.cell) + Vector3.up * 0.45f + Dir.World(k.Way(way)) * far);
            bool On(string id) => Root.Q(id)?.ClassListContains("on") == true;
            PartItem Coming(System.Func<PartShape, bool> like)
            {
                foreach (var (b, _) in k.Feeds(5)) foreach (var r in b.on) if (like(r.item.Shape)) return r.item;
                return null;
            }
            // Pega numa peça e leva-a até este sítio, sem largar.
            PartItem held = null;
            IEnumerator Grab(System.Func<PartShape, bool> like, System.Func<Vector2> to, Vector2 off = default)
            {
                yield return Until(() => Coming(like) != null, 25);
                held = Coming(like);
                yield return MoveTo(At(held.t.position) + off, 1);
                yield return Press(true);
                for (int i = 1; i <= 6; i++) yield return MoveTo(Vector2.Lerp(At(held.t.position) + off, to(), i / 6f), 1);
                yield return null;
            }
            bool Iron(PartShape s) => s.Has(Substance.Ferro);
            bool Glass(PartShape s) => s.Has(Substance.Vidro);
            bool Wood(PartShape s) => s.Has(Substance.Madeira);

            yield return Wait(0.6f);
            Check(!Root.Q("sort-layer").Children().Any(), "nada por cima das saídas");

            // Ferro para a direita, sem acertar na peça em cheio.
            yield return Grab(Iron, () => Exit(Sorter.Right), new Vector2(14, -10));
            Check(g.hud.Sorts && g.build.Selected.Count == 0, "a arrastar, sem selecionar nada");
            Shot("arrastar");
            yield return Wait(0.2f);
            yield return Press(false);
            yield return Wait(0.4f);
            Check(Seen(Root.Q("sortdrop")) && Says("sortdrop-piece").Contains("Cubo de ferro, 100 cm") && Says("sortdrop-material-Ferro").StartsWith("Tudo de ferro") && Says("sortdrop-form").StartsWith("Todos os cubos") && Says("sortdrop-rest").StartsWith("Tudo o resto"),
                $"largar abre o menu: {Says("sortdrop-piece")} | {Says("sortdrop-material-Ferro")} | {Says("sortdrop-form")} | {Says("sortdrop-rest")}");
            Shot("menu");
            yield return Wait(0.2f);
            yield return ClickUi("sortdrop-material-Ferro");
            yield return Wait(0.5f);
            Check(Root.Q("sortdrop") == null && rules.Goes(Sorter.Right).Single().value.key == ((int)Substance.Ferro).ToString(), "um clique e está feito: o ferro vai para a direita");

            // Só o vidro para a esquerda.
            yield return Grab(Glass, () => Exit(Sorter.Left));
            yield return Press(false);
            yield return Wait(0.4f);
            yield return ClickUi("sortdrop-piece");
            yield return Wait(0.5f);
            Check(rules.Goes(Sorter.Left).Single().field == SortField.Peça, "só esta peça, para a esquerda");
            // Os cubos também para a direita: o ferro já lá está, com o visto.
            yield return Grab(Iron, () => Exit(Sorter.Right));
            yield return Press(false);
            yield return Wait(0.4f);
            Check(On("sortdrop-material-Ferro") && !On("sortdrop-form") && !On("sortdrop-rest"), "o que já vai para lá aparece escolhido: " + Says("sortdrop-material-Ferro"));
            Shot("ja_escolhido");
            yield return Wait(0.2f);
            yield return ClickUi("sortdrop-form");
            yield return Wait(0.5f);
            Check(rules.Goes(Sorter.Right).Count() == 2, "duas coisas na mesma saída");
            // Outro clique no que já está escolhido tira-o.
            yield return Grab(Iron, () => Exit(Sorter.Right));
            yield return Press(false);
            yield return Wait(0.4f);
            yield return ClickUi("sortdrop-form");
            yield return Wait(0.4f);
            Check(Root.Q("sortdrop") == null && rules.Goes(Sorter.Right).Single().field == SortField.Material, "outro clique nos cubos tira-os, e o ferro fica");
            // O ferro muda de lado: arrasta-se para a outra saída e escolhe-se lá.
            yield return Grab(Iron, () => Exit(Sorter.Left));
            yield return Press(false);
            yield return Wait(0.4f);
            yield return ClickUi("sortdrop-material-Ferro");
            yield return Wait(0.4f);
            Check(rules.Goes(Sorter.Left).Count() == 2 && !rules.Goes(Sorter.Right).Any(), "o ferro muda para a esquerda");
            yield return Grab(Wood, () => Exit(Sorter.Right));
            yield return Press(false);
            yield return Wait(0.4f);
            yield return ClickUi("sortdrop-rest");
            yield return Wait(0.4f);
            Check(rules.rest == Sorter.Right, "o resto muda para a direita");

            // A barra de espaço para, e volta à velocidade a que ia.
            var space = UnityEngine.InputSystem.Key.Space;
            g.SetSpeed(2);
            yield return Wait(0.2f);
            yield return Tap(space);
            long still = g.Steps;
            yield return Wait(0.6f);
            Check(g.simSpeed == 0 && g.Steps == still, "espaço: a fábrica para");
            Shot("pausa");
            yield return Wait(0.2f);
            // Parada, também se fazem regras.
            int parado = k.Version;
            yield return Grab(Wood, () => Exit(Sorter.Front));
            yield return Press(false);
            yield return Wait(0.4f);
            yield return ClickUi("sortdrop-form");
            yield return Wait(0.3f);
            Check(k.Version > parado && rules.Goes(Sorter.Front).Any(o => o.field == SortField.Forma), "em pausa também se arrasta e escolhe");
            yield return Tap(space);
            yield return Wait(0.4f);
            Check(g.simSpeed == 2 && g.Steps > still, "outra vez espaço: continua a 2x");
            g.hud.ShowCard(k);
            yield return Wait(0.5f);
            yield return Tap(space);
            Check(g.hud.PageOpen && g.simSpeed == 0, "com a página do separador aberta também para");
            yield return Tap(space);
            yield return ClickUi("sorter-new");
            yield return Wait(0.4f);
            yield return ClickUi("sorter-find");
            Root.Q<TextField>("sorter-find").Focus();
            yield return Wait(0.2f);
            yield return Tap(space);
            Check(g.hud.Typing && g.simSpeed == 2, $"a escrever, o espaço é só um espaço: {g.hud.Typing}, {g.simSpeed}x");
            for (int i = 0; i < 4 && g.hud.PageOpen; i++) { yield return Tap(UnityEngine.InputSystem.Key.Escape); yield return Wait(0.2f); }
            g.hud.ShowCard(null);
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            yield return Wait(0.3f);
            bool menu = g.hud.MenuOpen;
            yield return Tap(space);
            Check(menu && g.simSpeed == 2, "com o menu do jogo aberto não mexe na velocidade");
            for (int i = 0; i < 3 && g.hud.MenuOpen; i++) { yield return Tap(UnityEngine.InputSystem.Key.Escape); yield return Wait(0.2f); }
            g.StartWalking();
            yield return Wait(1.2f);
            yield return Tap(space);
            yield return Wait(0.2f);
            bool stopped = g.Walking && g.simSpeed == 0;
            yield return Tap(space);
            yield return Wait(0.2f);
            Check(stopped && g.Walking && g.simSpeed == 2, "a andar a pé o espaço também para e continua");
            // Nos ensaios, quem anda a pé não ouve o teclado: sai-se por aqui.
            g.StopWalking();
            yield return Wait(0.8f);
            g.workshop.Open(null);
            yield return Wait(0.8f);
            yield return Tap(space);
            yield return Wait(0.2f);
            Check(g.workshop.IsOpen && g.simSpeed == 2, "na Oficina o espaço continua a ser o do ensaio");
            if (g.workshop.Testing) { yield return Tap(space); yield return Wait(0.2f); }
            g.workshop.Close();
            yield return Wait(0.5f);
            g.simSpeed = 4;
            yield return Wait(0.3f);

            // Desistir: Esc, largar no meio de nada, e o X do menu.
            int was = k.Version;
            yield return Grab(Wood, () => Exit(Sorter.Front));
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            Check(!g.hud.Sorts && !g.hud.MenuOpen, "Esc a meio larga a peça, sem abrir o menu do jogo");
            yield return Press(false);
            yield return Wait(0.2f);
            Check(Root.Q("sortdrop") == null && k.Version == was, "e nada muda");
            yield return Grab(Wood, () => At(FactoryGrid.World(k.cell) - Dir.World(k.rot) * 3 + Vector3.up * 0.45f));
            yield return Press(false);
            yield return Wait(0.2f);
            Check(Root.Q("sortdrop") == null && k.Version == was, "largar sem ser numa saída não faz nada");
            yield return Grab(Wood, () => Exit(Sorter.Front));
            yield return Press(false);
            yield return Wait(0.4f);
            yield return ClickUi("sortdrop-close");
            yield return Wait(0.2f);
            Check(Root.Q("sortdrop") == null && k.Version == was, "o X fecha o menu sem mudar nada");

            // Um clique na máquina continua a abrir a página, e um clique num tapete a linha dele.
            g.hud.ShowCard(null);
            yield return Click(ScreenOf(k.cell, 0.5f));
            yield return Wait(0.6f);
            Check(g.hud.PageOpen, "um clique na máquina abre a página das regras");
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            yield return Wait(0.3f);
            g.hud.ShowCard(null);
            g.rig.LookAt(new Vector3(16, 0.4f, 9), 14, 20, 52);
            yield return Wait(0.5f);
            yield return Click(ScreenOf(new Vector2Int(18, 9), 0.45f));
            yield return Wait(0.4f);
            Check(g.build.Selected.Count > 1 && g.build.Selected.All(e => e is Belt), "um clique num tapete escolhe a linha dele");
            g.build.Drop();
            g.hud.ShowCard(null);
            yield return Wait(0.3f);
            // Fora dos tapetes que chegam, arrastar continua a selecionar.
            yield return MoveTo(ScreenOf(new Vector2Int(20, 11)));
            yield return Press(true);
            for (int i = 1; i <= 5; i++) yield return MoveTo(Vector2.Lerp(ScreenOf(new Vector2Int(20, 11)), ScreenOf(new Vector2Int(17, 8)), i / 5f), 1);
            yield return Press(false);
            yield return Wait(0.3f);
            Check(g.build.Selected.Count >= 4 && !g.hud.Sorts, $"arrastar no chão continua a selecionar: {g.build.Selected.Count}");
            g.build.Drop();
            g.hud.ShowCard(null);
            g.rig.LookAt(new Vector3(14, 0.4f, 9), 9, 20, 52);
            yield return Wait(0.5f);

            // Sem peças a chegar: arrasta-se da máquina.
            foreach (var f in g.grid.entities.OfType<Feeder>().ToArray()) f.off = true;
            yield return Until(() => !k.Pieces.Any() && k.Feeds().All(b => b.belt.on.Count == 0), 30);
            Vector2 from = ScreenOf(k.cell, 0.45f);
            yield return MoveTo(from);
            yield return Press(true);
            for (int i = 1; i <= 6; i++) yield return MoveTo(Vector2.Lerp(from, Exit(Sorter.Front), i / 6f), 1);
            yield return Press(false);
            yield return Wait(0.5f);
            Check(Seen(Root.Q("sortdrop-pick-3")) && Seen(Root.Q("sortdrop-rest")), "sem peças no tapete, mostra as que já passaram");
            Shot("pecas_que_passaram");
            yield return Wait(0.2f);
            yield return ClickUi("sortdrop-pick-0");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("sortdrop-piece")), "escolher uma mostra as quatro opções: " + Says("sortdrop-piece"));
            yield return ClickUi("sortdrop-piece");
            yield return Wait(0.4f);
            Check(rules.Goes(Sorter.Front).Any(o => o.field == SortField.Peça), "e fica a regra");
        }
    }
}
