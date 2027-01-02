using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>
    /// A automatização (-parte automatizacao): o laser, o contador, a câmara, o leitor de pedidos, o semáforo e o botão, com as regras do
    /// separador, as esperas e as fontes que seguem o pedido. E guardar, abrir, mover e copiar.
    /// </summary>
    public sealed partial class GameCheck
    {
        static readonly RawKind SenseWood = new RawKind(RawForm.Cubo, Substance.Madeira), SenseIron = new RawKind(RawForm.Cubo, Substance.Ferro);

        IEnumerator SenseRules()
        {
            Clean();
            G.ResizeWarehouse(30, 30);
            SetMoney(500000);
            Belt At(Vector2Int c) => (Belt)G.grid[c];
            (Feeder f, Belt b) Put(RawKind k, int rate, int rot, bool end = true)
            {
                Clean();
                var f = G.PlaceFeeder(k, rate, C(15, 15), rot);
                Vector2Int d = Dir.Cell(rot);
                G.PlaceBelts(Way(f.cell + d, f.cell + d * 7).ToList(), true);
                if (end) G.PlaceBin(f.cell + d * 8, rot);
                G.RefreshBelts();
                return (f, At(f.cell + d * 4));
            }
            SorterRules Ask(SortField field, string key, bool not = false, int way = 0) => new SorterRules { rest = 1, rules = { new SorterRules.Rule { way = way, groups = { new SorterRules.Group { conds = {
                new SorterRules.Cond { field = (int)field, not = not, values = { new SorterRules.Value { key = key, name = key } } } } } } } } };

            // ---------- Laser e contador ----------
            for (int rot = 0; rot < 4; rot++)
            {
                var (f, b) = Put(SenseWood, 20, rot);
                int before = G.Money;
                var s = G.PlaceSense(SenseKind.Laser, b, rot + 1 & 3);
                Check(s != null && before - G.Money == Sense.Price(SenseKind.Laser) && s.Name == "Laser 1" && !s.On, $"laser posto por {before - G.Money} €: {s?.Name}");
                int rises = 0, wrong = 0;
                bool was = false;
                yield return Run(20, null, () =>
                {
                    bool there = b.on.Concat(new[] { b.Behind(rot), b.Ahead(rot) }.SelectMany(c => At(c).on)).Any(r => Mathf.Abs(Vector3.Dot(r.item.t.position - FactoryGrid.World(b.cell), Dir.World(rot))) < r.item.Shape.size.z * PartItem.Scale / 2 - 0.02f);
                    if (there && !s.On) wrong++;
                    if (s.On && !was) rises++;
                    was = s.On;
                });
                Check(rises is >= 5 and <= 7 && wrong <= 2, $"virado para {rot}, viu {rises} peças de 6, e falhou {wrong} vezes");
            }
            {
                var (f, b) = Put(SenseWood, 30, 1, false);
                var s = G.PlaceSense(SenseKind.Laser, At(b.cell + new Vector2Int(3, 0)), 0);
                s.limit = 5;
                yield return Run(30, () => s.Cut);
                Check(s.Cut && !s.On, "com 5 segundos de espera, a peça que acaba de chegar ainda não conta");
                yield return Run(4);
                bool early = s.On;
                yield return Run(1.5f);
                Check(!early && s.On, "parada 5 segundos, conta: é o tapete cheio");
                Check(G.PlaceSense(SenseKind.Contador, b, 0) is Sense, "há lugar para um contador noutra célula");
                Check(!G.PlaceGauge(b, 2) && G.PlaceSense(SenseKind.Laser, b, 2) == null, "e nessa já não cabe um ecrã nem outro sensor");
                Check(Sense.Refuse(G.grid, At(b.cell + new Vector2Int(1, 0)), 1, SenseKind.Laser) != null, "na ponta do tapete não fica");
            }
            {
                var (f, b) = Put(SenseWood, 30, 0);
                var s = G.PlaceSense(SenseKind.Contador, b, 1);
                s.limit = 4;
                yield return Run(60, () => s.Count == 3);
                Check(!s.On, "às 3 de 4 ainda não chegou");
                yield return Run(10, () => s.Count == 4);
                Check(s.On, "às 4 liga");
                G.senses.Show(0.1f);
                Check(s.Body.Digits == 4, $"e o mostrador diz {s.Body.Digits}");
                s.Zero();
                Check(!s.On && s.Count == 0, "posto a zero, desliga");
                s.again = true;
                yield return Run(30, () => s.Count == 4);
                yield return Run(10, () => s.Count != 4);
                Check(s.Count == 1 && !s.On, $"a voltar a zero sozinho, a peça a seguir é a {s.Count}");
            }

            // ---------- Esperar por um sinal ----------
            {
                var (f, b) = Put(SenseWood, 30, 1);
                var s = G.PlaceSense(SenseKind.Contador, b, 0);
                s.limit = 5;
                G.senses.Set(f, new Gate { off = { s.id } });
                yield return Run(60, () => s.On);
                yield return Run(3);
                int sent = f.Sent;
                yield return Run(8);
                Check(s.On && f.held && !f.shut && f.Sent == sent, $"a fonte para quando o contador chega a 5: largou {f.Sent}");
                Check(G.senses.Waits(f) == "Espera: Contador 1 desligado", $"e diz porquê: {G.senses.Waits(f)}");
                s.Zero();
                yield return Run(5);
                Check(f.Sent > sent && !f.held, "a zero, volta a largar");
                var gone = At(b.cell);
                G.senses.Set(f, new Gate { on = { s.id } });
                yield return Run(1);
                Check(f.held, "à espera de o contador ligar");
                G.RemoveSense(gone);
                yield return Run(1);
                Check(!f.held, "um sinal que já não existe não prende ninguém");
            }
            {
                // Um tapete que espera é uma cancela.
                var (f, b) = Put(SenseWood, 30, 0);
                var box = G.PlaceSense(SenseKind.Botão, C(10, 10), 0);
                G.senses.Set(b, new Gate { on = { box.id } });
                yield return Run(14);
                var bin = (Bin)G.grid[f.cell + Dir.Cell(0) * 8];
                int fits = BeltSystem.Fits;
                Check(bin.Gone == 0 && b.held && At(b.Behind(0)).on.Count > 0, $"com o botão desligado não passa nada: {bin.Gone}");
                box.sense.Press();
                yield return Run(10);
                Check(bin.Gone > 2 && !b.held, $"ligado, passam: {bin.Gone}");
                box.sense.Press();
                yield return Run(3);
                Check(b.held && BeltSystem.Fits == fits, $"e abrir e fechar não refaz os tapetes: {BeltSystem.Fits - fits}");
            }

            // ---------- Câmara e semáforo ----------
            {
                var (f, b) = Put(SenseWood, 60, 0);
                var eye = G.PlaceSense(SenseKind.Câmara, b, 1);
                eye.rules = Ask(SortField.Material, ((int)Substance.Ferro).ToString());
                eye.Changed();
                var tower = G.PlaceSense(SenseKind.Semáforo, C(10, 10), 0);
                tower.sense.red.Clear();
                tower.sense.amber.Add(eye.id);
                yield return Run(8);
                Check(eye.Last != null && !eye.On && tower.sense.Light == 2, "com madeira à frente a câmara está apagada e o semáforo verde");
                f.Choose(SenseIron);
                yield return Run(12);
                Check(eye.On && eye.seen.Count == 2 && tower.sense.Light == 1, $"com ferro acende, e o semáforo fica amarelo. Já viu {eye.seen.Count} peças diferentes");
                tower.sense.red.Add(eye.id);
                yield return Run(0.2f);
                Check(tower.sense.Light == 0 && tower.sense.On, "o vermelho manda sobre o amarelo");
                G.SwitchThings(new Entity[] { b }, false);
                yield return Run(0.2f);
                Check(!eye.On && tower.sense.Light == 2, "numa zona desligada não há sinal");
                G.SwitchThings(new Entity[] { b }, true);
            }

            // ---------- Separador com o pedido e com um botão ----------
            {
                Clean();
                G.orders.TakeSimple();
                var o = G.orders.Current;
                var f = G.PlaceFeeder(o.raw, 60, C(15, 12), 0);
                G.PlaceBelts(Way(C(15, 13), C(15, 14)).ToList(), true);
                var k = G.PlaceSorter(C(15, 16), 0);
                var ends = new Bin[3];
                foreach (int way in new[] { Sorter.Left, Sorter.Front, Sorter.Right })
                {
                    int d = k.Way(way);
                    var c = k.OutCell(way);
                    G.PlaceBelts(new[] { c, c + Dir.Cell(d) }.ToList(), true);
                    ends[way] = G.PlaceBin(c + Dir.Cell(d) * 2, d);
                }
                G.RefreshBelts();
                void Give(SorterRules r) { k.rules.rules.Clear(); k.rules.rules.AddRange(r.rules); k.rules.rest = Sorter.Front; k.Changed(); }
                Give(Ask(SortField.Pedido, "2", false, Sorter.Left));
                yield return Run(8);
                Check(ends[Sorter.Front].Gone > 0 && ends[Sorter.Left].Gone == 0, "sem leitor de pedidos, a regra do pedido não apanha nada");
                var reader = G.PlaceSense(SenseKind.Leitor, C(10, 10), 0);
                Check(!G.senses.Knows, "o leitor ainda está a ler");
                yield return Run(12);
                Check(G.senses.Knows && ends[Sorter.Left].Gone > 0, $"lido o pedido, o material dele sai pela esquerda: {ends[Sorter.Left].Gone}");
                f.Choose(o.raw == SenseIron ? SenseWood : SenseIron);
                yield return Run(8);
                int left = ends[Sorter.Left].Gone, front = ends[Sorter.Front].Gone;
                yield return Run(8);
                Check(ends[Sorter.Left].Gone == left && ends[Sorter.Front].Gone > front, "outro material segue em frente");
                var key = G.PlaceSense(SenseKind.Botão, C(12, 10), 0);
                Give(Ask(SortField.Sinal, key.id.ToString(), false, Sorter.Right));
                yield return Run(8);
                Check(ends[Sorter.Right].Gone == 0, "com o botão desligado a regra não vale");
                key.sense.Press();
                yield return Run(10);
                Check(ends[Sorter.Right].Gone > 2, $"com ele ligado, vai tudo para a direita: {ends[Sorter.Right].Gone}");
            }

            // ---------- A fonte que segue o pedido ----------
            {
                var o = G.orders.Current;
                int asked = o.quantity;
                o.quantity = 4;
                o.delivered = 0;
                var (f, b) = Put(SenseIron, 60, 1, false);
                f.Follow = 2;
                yield return Run(4);
                Check(f.Sent == 0 && f.Enough, "sem leitor não larga nada");
                G.PlaceSense(SenseKind.Leitor, C(10, 10), 0);
                yield return Run(20);
                Check(f.Kind == o.raw && f.Sent == 4 && f.Enough && G.flow.Coming(0) == 4, $"passa sozinha para {f.Kind} e larga só as {f.Sent} que faltam");
                var item = At(b.cell + new Vector2Int(3, 0)).on[0].item;
                G.PlaceBin(b.cell + new Vector2Int(4, 0), 1);
                G.RefreshBelts();
                yield return Run(6);
                Check(f.Sent > 4 && G.flow.Coming(0) <= 4, $"uma peça que se perde é largada outra vez: {f.Sent}");
                var a = new PartItem(PartShape.Raw(o.raw), G.world);
                var c = new PartItem(PartShape.Raw(o.raw), G.world);
                int had = G.flow.Coming(0);
                G.flow.Tag(a, 1);
                G.flow.Tag(c, 1);
                G.flow.Join(a, c);
                c.Destroy();
                Check(G.flow.Coming(0) == had + 1, "duas peças que se juntam contam por uma");
                a.Destroy();
                Check(G.flow.Coming(0) == had, "e destruída deixa de contar");
                // Material fixo: só a quantidade.
                f.Follow = 1;
                f.Choose(o.raw == SenseIron ? SenseWood : SenseIron);
                int sent = f.Sent;
                yield return Run(6);
                Check(f.Sent - sent <= 1 && f.Enough && f.Kind != o.raw, "com o material fixo, não larga o que o pedido não pede");
                o.quantity = asked;
            }

            // ---------- Guardar, abrir, mover e copiar ----------
            {
                var (f, b) = Put(SenseWood, 30, 0);
                var s = G.PlaceSense(SenseKind.Laser, b, 1);
                var eye = G.PlaceSense(SenseKind.Câmara, At(b.cell + Dir.Cell(0) * 2), 3);
                eye.rules = Ask(SortField.Material, "0");
                var box = G.PlaceSense(SenseKind.Botão, C(12, 16), 2);
                var tower = G.PlaceSense(SenseKind.Semáforo, C(12, 18), 1);
                tower.sense.amber.Add(s.id);
                box.sense.Press();
                f.Follow = 1;
                G.senses.Set(f, new Gate { on = { box.id }, off = { s.id } });
                yield return Run(5);
                int sid = s.id, bid = box.id;
                var (at, seat) = (b.cell, f.cell);
                string sheet = Sheet();
                G.Save();
                yield return Crash();
                Check(Difference(sheet, Sheet()) == "igual", $"guardar e abrir: {Difference(sheet, Sheet())}");
                s = At(at).Sense;
                f = (Feeder)G.grid[seat];
                Check(s != null && s.id == sid && s.side == 1 && s.Name == "Laser 1" && f.gate.on[0] == bid && f.gate.off[0] == sid && f.Follow == 1, "o laser, a espera e o seguir o pedido voltam");
                Check(G.senses.Find(bid) is { On: true } && G.senses.All.Count == 4, $"o botão continua ligado, e há {G.senses.All.Count} peças");

                var away = (SenseBox)G.Move(G.grid[C(12, 16)], C(9, 9), 1);
                Check(away != null && away.id == bid && away.sense.On && G.senses.Find(bid) == away.sense, "mudado de sítio, é o mesmo botão");
                G.Move(away, C(12, 16), 2);
                var moved = (Feeder)G.Move(f, C(15, 15), 0);
                Check(moved.gate != null && moved.gate.on[0] == bid && moved.Follow == 1, "a fonte mudada de sítio continua à espera do mesmo");

                int money = G.Money, senses = G.senses.All.Count;
                var set = G.grid.entities.Where(e => e is Belt or Feeder or SenseBox).ToList();
                var line = G.lines.Copy(0, set);
                int worth = new[] { SenseKind.Laser, SenseKind.Câmara, SenseKind.Botão, SenseKind.Semáforo }.Sum(Sense.Price);
                var old = new HashSet<Entity>(G.grid.entities);
                Vector2Int free = default;
                foreach (var c in FactoryGrid.Bounds(0).allPositionsWithin) if (G.lines.Fits(line, 0, c, 1)) { free = c; break; }
                bool put = line.Value >= worth && G.PutLine(line, 0, free, 1);
                var fresh = G.grid.entities.Where(e => !old.Contains(e)).ToList();
                var f2 = fresh.OfType<Feeder>().FirstOrDefault();
                var s2 = fresh.OfType<Belt>().Select(x => x.Sense).FirstOrDefault(x => x is { kind: SenseKind.Laser });
                var t2 = fresh.OfType<SenseBox>().FirstOrDefault(x => x.sense.kind == SenseKind.Semáforo);
                Check(put && money - G.Money == line.Value && G.senses.All.Count == senses + 4, $"a cópia custa {money - G.Money} € de {line.Value}, e traz as 4 peças: {G.senses.All.Count - senses}, em {free}");
                Check(s2 != null && s2.id != sid && s2.Name == "Laser 2" && f2.gate.off[0] == s2.id && f2.gate.on[0] != bid && t2.sense.amber[0] == s2.id, $"e espera pelos sinais dela, não pelos de antes: {s2?.Name}");
                Check(s2 != null && s2.side == 2, $"rodada com a cópia: {s2?.side}");

                money = G.Money;
                var kept = G.lines.Store(0, fresh);
                Check(kept != null && G.senses.All.Count == senses, "guardada, os sinais dela saem");
                Check(kept != null && G.PutLine(kept, 0, free, 0) && G.senses.Find(s2.id) != null && G.Money == money, "e voltam os mesmos, sem pagar");
                money = G.Money;
                G.RemoveThings(new Entity[] { At(at) });
                Check(G.Money - money == Sense.Price(SenseKind.Laser), $"apagar o tapete devolve o laser: {G.Money - money} €");
            }
            Clean();
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A automatização com o rato: pôr cada peça, escolher o que faz, e uma linha que muda sozinha com o pedido.</summary>
        IEnumerator SenseClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            Vector2Int P(int x, int z) => new Vector2Int(x, z);
            Belt Cell(int x, int z) => (Belt)g.grid[P(x, z)];
            bool On(string id) => Root.Q(id)?.ClassListContains("on") == true;
            string Says(string id) => string.Join(" ", Root.Q(id)?.Query<Label>().ToList().Select(l => l.text) ?? new string[0]);
            // Uma fonte, um tapete comprido, um separador, e um lixo em cada saída.
            var f = g.PlaceFeeder(new RawKind(RawForm.Cubo, Substance.Madeira), 30, P(5, 9), 1);
            g.PlaceBelts(Enumerable.Range(6, 9).Select(x => P(x, 9)).ToList(), true);
            var k = g.PlaceSorter(P(16, 9), 1);
            foreach (int way in new[] { Sorter.Left, Sorter.Front, Sorter.Right })
            {
                int d = k.Way(way);
                var c = k.OutCell(way);
                g.PlaceBelts(new[] { c, c + Dir.Cell(d) }.ToList(), true);
                g.PlaceBin(c + Dir.Cell(d) * 2, d);
            }
            g.RefreshBelts();
            g.SetSpeed(2);
            g.rig.LookAt(new Vector3(11, 0.4f, 9), 9, 20, 44);
            yield return Wait(1);

            // ---------- Laser, contador e câmara, pela página dos tapetes ----------
            IEnumerator OnBelt(int kind, int x)
            {
                yield return Tap(UnityEngine.InputSystem.Key.Digit2);
                yield return Wait(0.4f);
                yield return ClickUi("belt-tab-5");
                yield return Wait(0.4f);
                if (kind == 0) { Shot("acessorios"); yield return Wait(0.2f); }
                yield return ClickUi("belt-sense-" + kind);
                yield return Wait(0.2f);
                yield return ClickUi("belt-put");
                yield return MoveTo(ScreenOf(P(x, 9), BeltPath.Top));
                yield return Wait(0.4f);
                if (kind == 2) { Shot("na_mao"); yield return Wait(0.2f); }
                yield return Click(ScreenOf(P(x, 9), BeltPath.Top));
                yield return Wait(0.6f);
                var s = Cell(x, 9).Sense;
                Check(s != null && (int)s.kind == kind && Seen(Root.Q("sense")) && g.build.Mode == BuildMode.Select, $"{Sense.Names[kind]}: um clique prende-o ao tapete e abre o menu dele: {s?.Name}");
            }
            yield return OnBelt(0, 7);
            yield return ClickUi("sense-wait-5");
            yield return Wait(0.3f);
            Check(Cell(7, 9).Sense.limit == 5 && On("sense-wait-5"), "o laser espera 5 segundos");
            Shot("laser");
            yield return Wait(0.2f);
            yield return ClickUi("sense-wait-0");
            yield return OnBelt(1, 9);
            yield return ClickUi("sense-less");
            yield return ClickUi("sense-less");
            yield return ClickUi("sense-again");
            yield return Wait(0.3f);
            var count = Cell(9, 9).Sense;
            Check(count.limit == Sense.FirstCount - 2 && count.again && Says("sense-limit") == "8", $"o contador conta até {count.limit} e recomeça");
            yield return Until(() => count.Count > 1, 10);
            Shot("contador");
            yield return Wait(0.2f);
            yield return ClickUi("sense-zero");
            Check(count.Count <= 1, "e põe-se a zero");
            yield return OnBelt(2, 12);
            var eye = Cell(12, 9).Sense;
            yield return Until(() => eye.Last != null, 10);
            yield return Wait(0.3f);
            Shot("camara");
            yield return Wait(0.2f);
            yield return ClickUi("sense-seek");
            yield return Wait(0.6f);
            Check(Seen(Root.Q("sorter")) && g.hud.PageOpen && Root.Q("sorter-way-1")?.resolvedStyle.display != DisplayStyle.None == false || !Seen(Root.Q("sorter-way-1")), "a câmara usa a página das regras, sem as saídas");
            yield return ClickUi("sorter-tab-3");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-pick-0");
            yield return Wait(0.4f);
            Shot("camara_regra");
            yield return Wait(0.2f);
            Check(eye.rules.rules.Count == 1 && eye.rules.rules[0].groups[0].conds[0].Field == SortField.Material && eye.On, "procura madeira, e já está ligada");
            yield return ClickUi("sorter-close");
            yield return Wait(0.4f);
            Check(!g.hud.PageOpen && Seen(Root.Q("sense-seeks")), "fechada a página, volta ao menu dela: " + Says("sense-seeks"));
            Shot("camara_menu");
            yield return Wait(0.2f);
            yield return Tap(UnityEngine.InputSystem.Key.Escape);

            // ---------- Leitor, semáforo e botão, pela lista das máquinas ----------
            IEnumerator OnFloor(string id, int x, int z)
            {
                g.hud.Reach(id);
                yield return Wait(0.6f);
                if (id == "machine-reader") { Shot("lista"); yield return Wait(0.2f); }
                yield return ClickUi(id);
                yield return Wait(0.3f);
                yield return MoveTo(ScreenOf(P(x, z)));
                yield return Wait(0.3f);
                yield return Click(ScreenOf(P(x, z)));
                yield return Wait(0.6f);
                Check(g.grid[P(x, z)] is SenseBox && Seen(Root.Q("sense")), $"{id}: fica no chão e abre o menu: {Says("sense-title")}");
            }
            g.rig.LookAt(new Vector3(10, 0.4f, 6.6f), 11, 20, 52);
            yield return OnFloor("machine-reader", 7, 6);
            yield return ClickUi("sense-follow-all");
            yield return Wait(0.4f);
            Check(f.Follow == 2 && Says("sense-follow").StartsWith(g.grid.entities.Count(e => e is Feeder or Dock { open: false }) + " de"), "um clique põe todas as fontes a seguir o pedido: " + Says("sense-follow"));
            Shot("leitor");
            yield return Wait(0.2f);
            yield return Until(() => g.senses.Knows, 10);
            yield return OnFloor("machine-button", 9, 6);
            var key = ((SenseBox)g.grid[P(9, 6)]).sense;
            yield return ClickUi("sense-press");
            yield return Wait(0.3f);
            Check(key.On, "o botão liga-se no menu");
            Shot("botao");
            yield return Wait(0.2f);
            yield return OnFloor("machine-beacon", 11, 6);
            var tower = ((SenseBox)g.grid[P(11, 6)]).sense;
            yield return ClickUi("sense-amber-" + key.id);
            yield return Wait(0.5f);
            Check(tower.amber.Contains(key.id) && tower.Light != 2, "o semáforo fica amarelo com o botão ligado");
            Shot("semaforo");
            yield return Wait(0.2f);
            yield return Tap(UnityEngine.InputSystem.Key.Escape);

            // ---------- Automático ----------
            f.Follow = 0;
            yield return Click(ScreenOf(f.cell, 0.7f));
            yield return Wait(0.5f);
            yield return ClickUi("card-auto");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("auto")) && !Seen(Root.Q("feeder")), "a fonte tem o Automático, e o outro menu dá-lhe o lugar");
            yield return ClickUi("auto-on-" + key.id);
            yield return Wait(0.4f);
            Check(f.gate != null && f.gate.on.Contains(key.id) && On("auto-on-" + key.id), "a fonte espera pelo botão");
            Shot("automatico");
            yield return Wait(0.2f);
            key.Press();
            yield return Wait(0.5f);
            Check(f.held && Says("auto-now").Contains("Espera: Botão 1 ligado"), "desligado o botão, para e diz porquê: " + Says("auto-now"));
            yield return ClickUi("auto-on-" + key.id);
            yield return Wait(0.3f);
            Check(f.gate == null && !f.held, "outro clique tira a espera");
            yield return ClickUi("auto-follow-2");
            yield return Wait(0.3f);
            Check(f.Follow == 2, "e segue o pedido");
            Shot("segue_pedido");
            yield return Wait(0.2f);
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            yield return Click(ScreenOf(P(14, 9), BeltPath.Top));
            yield return Wait(0.5f);
            yield return ClickUi("card-auto");
            yield return Wait(0.3f);
            yield return ClickUi("auto-off-" + key.id);
            yield return Wait(0.4f);
            Check(Cell(14, 9).gate != null && Cell(13, 9).gate == null, "uma célula de tapete também espera, só ela");
            Shot("tapete");
            yield return Wait(0.2f);
            yield return Tap(UnityEngine.InputSystem.Key.Escape);

            // ---------- O separador ----------
            g.hud.ShowCard(k);
            yield return Wait(0.6f);
            yield return ClickUi("sorter-new");
            yield return Wait(0.3f);
            yield return ClickUi("sorter-tab-6");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-pick-1");
            yield return Wait(0.4f);
            Shot("separador_pedido");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-and");
            yield return Wait(0.3f);
            yield return ClickUi("sorter-tab-7");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-pick-4");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-not-0-1");
            yield return Wait(0.4f);
            var conds = k.rules.rules[0].groups[0].conds;
            Check(conds.Count == 2 && conds[0].Field == SortField.Pedido && conds[1].Field == SortField.Sinal && conds[1].not, $"regra com o pedido e com um sinal: {Says("sorter-cond-0-0")}, e {Says("sorter-cond-0-1")} {Says("sorter-not-0-1")}");
            Shot("separador_sinal");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-back");
            yield return Wait(0.3f);
            Shot("separador_frase");
            yield return Wait(0.2f);
            g.hud.ShowCard(null);
            g.rig.LookAt(new Vector3(9.5f, 0.7f, 7.8f), 5.2f, 20, 24);
            yield return Wait(2);
            Shot("de_perto");
            yield return Wait(0.3f);
            key.Press();
            foreach (var (name, at, high, dist) in new[] { ("ver_leitor", P(7, 6), 1.1f, 2.6f), ("ver_semaforo", P(11, 6), 1.5f, 2.8f), ("ver_contador", P(9, 9), 1.1f, 2.6f), ("ver_botao", P(9, 6), 1, 2) })
            {
                g.rig.LookAt(FactoryGrid.World(at) + Vector3.up * high, dist, 10, 16);
                yield return Wait(0.7f);
                Shot(name);
                yield return Wait(0.2f);
            }
        }
    }
}
