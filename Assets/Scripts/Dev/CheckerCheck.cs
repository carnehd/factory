using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>O controlo final (-parte controlo): compara, separa pelas três saídas, diz o que está mal, e nada se atravessa.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator CheckerRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(30, 30);
            PartShape cube = Raw(RawForm.Cubo, Substance.Madeira);
            PartShape Do(PartShape s, params ToolStep[] steps) { foreach (var t in steps) s = Processor.Apply(s, t).main; return s; }
            ToolStep Cut(float y) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) };
            PartShape half = Do(cube, Cut(0.5f)), low = Do(cube, Cut(0.3f)), iron = Do(Raw(RawForm.Cubo, Substance.Ferro), Cut(0.5f));
            var model = G.orders.Models().Find(m => m.Ok(half));
            Check(model != null, $"o meio cubo é uma peça conhecida: {model?.name}; ao todo {G.orders.Models().Count} para escolher");
            G.orders.Bring(model.name == OrderBook.SimpleTitle ? "Meio bloco" : model.name);

            // O primeiro é grátis, e não se ganha dinheiro com isso.
            int money = G.Money;
            var free = G.PlaceChecker(C(8, 20), 1);
            int first = money - G.Money;
            var build = System.Diagnostics.Stopwatch.StartNew();
            var paid = G.PlaceChecker(C(15, 20), 1);
            Debug.Log($"[Jogo] certo: montar outro demora {build.ElapsedMilliseconds} ms");
            Check(first == 0 && money - G.Money == 300 && free.Refund == 0 && paid.Refund == 300, "o primeiro é grátis e o segundo custa 300 €");
            G.RemoveEntity(paid);
            G.RemoveEntity(free);
            Check(G.Money == money, "apagar devolve só o que se pagou");

            // Nos quatro sentidos, cada um com os destinos trocados de outra maneira: 4 para vender, 2 para o armazém e 4 para o lixo, sem nada se tocar.
            var orders = new[] { new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };
            string bad = "";
            float pace = 0;
            for (int rot = 0; rot < 4; rot++)
            {
                var at = C(15, 15);
                var k = G.PlaceChecker(at, rot);
                if (k.Dest(0) != Checker.Sell || k.Dest(1) != Checker.Stock || k.Dest(2) != Checker.Wrong) bad += "novo, não vem com os destinos de sempre; ";
                var to = orders[rot];
                for (int w = 0; w < 3; w++) k.Send(w, to[w]);
                k.AcceptCurrent(false);
                k.Accept(model.name, true);
                k.Keep(model.name, 2);
                var feed = new List<Vector2Int>();
                for (int i = 6; i >= 2; i--) feed.Add(at - Dir.Cell(rot) * i);
                G.PlaceBelts(feed);
                for (int w = 0; w < 3; w++)
                {
                    var o = k.OutCell(w);
                    G.PlaceBelts(new List<Vector2Int> { o, o + Dir.Cell(k.Way(w)), o + Dir.Cell(k.Way(w)) * 2 });
                    G.PlaceBin(o + Dir.Cell(k.Way(w)) * 3, 0);
                }
                G.RefreshBelts();
                var send = new Queue<PartShape>(new[] { half, low, half, cube, half, half, low, low, half, half });
                var ends = new[] { new List<PartShape>(), new List<PartShape>(), new List<PartShape>() };
                var met = new HashSet<PartItem>();
                string hit = "";
                float time = 0, done = 0, began = 0;
                void Look()
                {
                    time += Game.SimStep;
                    var start = (Belt)G.grid[feed[0]];
                    if (send.Count > 0 && start.on.Count == 0) Give(start, feed[0], rot, new PartItem(send.Dequeue(), G.world));
                    for (int w = 0; w < 3; w++)
                    {
                        var end = (Belt)G.grid[k.OutCell(w) + Dir.Cell(k.Way(w)) * 2];
                        foreach (var r in end.on) if (met.Add(r.item)) { ends[w].Add(r.item.Shape); done = time; if (began == 0) began = time; }
                    }
                    var (under, blade) = k.Blade;
                    var all = k.Riding.ToList();
                    foreach (var r in all)
                    {
                        if (r.s + r.half < 1.335f || r.s - r.half > 1.705f || under >= r.tall) continue;
                        if (Mathf.Abs(blade - (r.aside ? r.d : 0)) < r.wide + 0.004f) hit += $"a pá a {under:0.00} está dentro de uma peça de {r.tall:0.00}; ";
                    }
                    for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++)
                    {
                        Vector3 p = all[i].t.position - all[j].t.position;
                        if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 0.59f) hit += $"duas peças a {Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)):0.00}; ";
                    }
                }
                yield return Run(60, () => ends.Sum(e => e.Count) == 10, Look);
                string got = string.Join(" ", ends.Select(e => e.Count)), due = string.Join(" ", to.Select(d => d == Checker.Stock ? 2 : 4));
                if (got != due || Enumerable.Range(0, 3).Any(w => ends[w].Any(s => s == half == (to[w] == Checker.Wrong)))) bad += $"{rot}: saíram {got}, e deviam sair {due}; ";
                yield return Run(4, () => k.log.Count(true, Checker.Wrong) == 10);
                if (hit != "") bad += $"{rot}: {hit.Substring(0, Mathf.Min(140, hit.Length))}";
                // Acabam todas no triturador: contam como lixo, sem dinheiro.
                if (k.log.Count(false, 0) != 0 || k.log.Count(false, 1) != 0 || k.log.Count(false, 2) != 10 || k.log.Won(true) != 0 || k.Want(model.name).sent != 2) bad += $"{rot}: contou {k.log.Count(false, 0)} {k.log.Count(false, 1)} {k.log.Count(false, 2)}; ";
                if (k.End(0) != LineEnd.Triturador || k.log.last.Count(e => e.why != null && e.why.EndsWith("acaba no triturador")) != 6) bad += $"{rot}: não disse que acabam no triturador; ";
                pace = 9 / (done - began) * 60;
                foreach (var e in G.grid.entities.Where(e => e is Belt || e is Checker || e is Bin).ToArray()) G.RemoveEntity(e);
            }
            Check(bad == "", $"nos quatro sentidos, com os destinos trocados: 4 para vender, 2 para o armazém e 4 para o lixo, cada uma na sua saída, sem nada se tocar. Cerca de {pace:0} por minuto. " + bad);

            // O que está mal.
            {
                var k = G.PlaceChecker(C(15, 15), 1);
                string Why(PartShape s) { k.Judge(s); return k.Why; }
                k.AcceptCurrent(false);
                Check(Why(low).Contains("Não escolheste") && Why(half) == Checker.Unlisted, "sem nada escolhido: " + k.Why);
                k.Accept(model.name, true);
                Check(k.Judge(half) == Checker.Sell, "a peça certa vende-se");
                Check(Why(low).StartsWith("Forma errada"), "cortada baixa: " + k.Why);
                Check(Why(iron).StartsWith("Material errado"), "de ferro: " + k.Why);
                var red = new OrderBook.Model { name = "Telhado azul", order = G.orders.Find("Telhado azul") };
                var plain = Do(cube, ReachTrial.Slope(0), ReachTrial.Half(), ReachTrial.Slope(0));
                Check(red.Wrong(plain).StartsWith("Falta a cor"), "sem tinta: " + red.Wrong(plain));
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 1000; i++) k.Judge(low);
                Check(watch.ElapsedMilliseconds < 50, $"comparar mil peças iguais: {watch.ElapsedMilliseconds} ms");
                // O pedido muda, e ele muda com ele.
                k.Accept(model.name, false);
                k.AcceptCurrent(true);
                Check(k.Judge(G.orders.Current.target) == Checker.Sell && k.Judge(cube) == Checker.Wrong, $"o pedido de agora, «{G.orders.Current.title}», vende-se");
                var other = G.orders.Upcoming.First(o => o.title != G.orders.Current.title);
                G.orders.Bring(other.title);
                Check(G.orders.Current == other && k.Judge(other.target) == Checker.Sell, $"e quando o pedido muda para «{other.title}», também");
                G.orders.Bring(model.name == OrderBook.SimpleTitle ? "Meio bloco" : model.name);

                // Uma saída sem tapete para a linha e diz qual é.
                G.PlaceBin(k.OutCell(Checker.Sell), 0);
                k.Accept(model.name, true);
                Give(k, C(14, 15), 1, new PartItem(low, G.world));
                yield return Run(8, () => k.Lacking >= 0);
                yield return Run(3);
                Check(k.Lacking == Checker.Wrong && k.Riding.Count() == 1 && k.log.last.Count == 0 && G.hud.WalkState(k) == "Parada: nenhum tapete para o lixo", $"sem tapete para o lixo, para com a peça lá dentro: {G.hud.WalkState(k)}");
                G.PlaceBin(k.OutCell(Checker.Wrong), 0);
                yield return Run(8, () => !k.Riding.Any());
                Check(!k.Riding.Any() && k.Lacking < 0 && k.log.Count(false, Checker.Wrong) == 1, "posto lá o triturador, segue sozinho");

                // Peças altas.
                var tall = new PartItem(Joint.Make(cube, cube, new ToolStep { type = ToolType.Junta, face = JointFace.Topo }).main, G.world);
                Check(!k.Takes(tall) && k.Takes(new PartItem(cube, G.world)), "um cubo inteiro cabe, e dois empilhados ficam à porta");
                k.Refuse(tall);
                Debug.Log("[Jogo] certo: " + k.Refusing);
                tall.Destroy();

                // Mudar de sítio, e arrumar a linha e voltar a pôr, leva a lista e as contas.
                k.Keep(model.name, 5);
                k.Judge(half);
                k.Judge(low);
                string before = JsonUtility.ToJson(k.Data(default));
                var moved = G.Move(k, C(20, 20), 2) as Checker;
                Check(moved != null && JsonUtility.ToJson(moved.Data(default)).Replace("\"rot\":2", "\"rot\":1") == before, "ao mudar de sítio leva a lista e as contas");
                Check(G.grid[C(20, 20)] == moved && G.grid[C(20, 21)] == moved && G.grid[C(20, 19)] == null && moved.cells.Count == 6, "e ocupa 3 × 2 células, com o pórtico do lado da entrada");
            }

            // Guardar e abrir a fábrica de ensaio.
            Clean();
            G.warehouse.Endless = true;
            var c = CheckerTrial.Build(G);
            G.Save();
            string was = JsonUtility.ToJson(c.Data(c.cell));
            yield return Crash();
            c = G.grid.entities.OfType<Checker>().Single();
            Check(JsonUtility.ToJson(c.Data(c.cell)) == was && c.wants.Count == 1 && c.wants[0].stock == 5, "guarda-se com a lista, as contas e o último erro");
            G.warehouse.Endless = true;
            int had = G.Money;
            yield return Run(200, () => c.log.Count(true, 0) > 3 && c.log.Count(true, 2) > 4);
            Check(c.log.Count(true, 1) == 5 && c.log.Count(true, 0) > 3 && c.log.Count(true, 2) > 4 && c.log.Won(true) > 0 && c.End(0) == LineEnd.Camiões && c.End(1) == LineEnd.Nada && c.End(2) == LineEnd.Triturador,
                $"na fábrica de ensaio: {c.log.Count(true, 0)} vendidas por {c.log.Won(true)} €, {c.log.Count(true, 1)} no armazém e {c.log.Count(true, 2)} no lixo. {c.Why} {G.hud.WalkState(c)}; {string.Join(", ", G.grid.entities.OfType<Machine>().Select(m => G.hud.WalkState(m)))}; {G.Money} €; {string.Join(" ", G.grid.entities.OfType<Belt>().Where(b => b.on.Count > 0).Select(b => b.cell + "" + b.on.Count))}");
            var sum = Part.Made().Where(p => p.name.StartsWith("Controlo")).ToList();
            Debug.Log($"[Jogo] certo: peso do modelo: {sum.Sum(p => p.near)} triângulos ao perto e {sum.Sum(p => p.far)} ao longe, sem rolos, cabos e tapetes");
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Pôr o controlo pela barra, e escolher o que aceita nos detalhes (-parte controlo).</summary>
        IEnumerator CheckerClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.warehouse.Endless = true;
            var k = CheckerTrial.Build(g);
            string name = k.wants[0].name;
            g.simSpeed = 2;
            g.rig.LookAt(new Vector3(13, 0.6f, 7.5f), 7, -28, 34);
            g.hud.ShowCard(k);
            yield return Until(() => k.log.Count(true, 1) == 5 && k.log.Count(true, 2) > 2 && k.log.Count(true, 0) > 1, 90);
            yield return Wait(0.5f);
            Check(g.hud.PageOpen && Seen(Root.Q("checker")) && GameObject.Find("Câmara do controlo") != null && g.rig.cam.targetTexture == null, "um clique abre a página, com a máquina lá dentro e a fábrica por trás");
            {
                var bad = new List<string>();
                var r = Root.Q("checker").worldBound;
                foreach (var l in Root.Q("checker").Query<Label>().ToList().Where(l => Seen(l) && l.text != ""))
                {
                    bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                    if (l.resolvedStyle.fontSize < 15.9f) bad.Add($"«{l.text}» pequeno");
                    if (!wraps && l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x > l.contentRect.width + 1.5f || l.worldBound.xMax > r.xMax || l.worldBound.yMax > r.yMax) bad.Add($"«{l.text}» não cabe");
                }
                if (Root.Q(className: "bar") is VisualElement bar && bar.worldBound.Overlaps(r)) bad.Add("tapa a barra");
                Check(bad.Count == 0, "tudo no sítio: " + string.Join("; ", bad));
            }
            foreach (int i in new[] { 0, 1, 2 }) Check(Seen(Root.Q("checker-exit-" + i)), $"o cartão da saída {Checker.Sides[i]} está à vista");
            string Says(string id) => string.Join(" ", Root.Q(id)?.Query<Label>().ToList().Select(l => l.text) ?? new string[0]);
            Check(Says("checker-end-0") == "Acaba nos camiões" && Says("checker-end-1") == "Não acaba em lado nenhum" && Says("checker-end-2") == "Acaba no triturador", $"diz onde acaba cada tapete: {Says("checker-end-0")}, {Says("checker-end-1")}, {Says("checker-end-2")}");
            Check(Root.Q("checker-end-0").ClassListContains("bad") == false && !Root.Q("checker-end-1").ClassListContains("bad"), "e nenhum está a vermelho: o do armazém ainda não tem onde acabar");
            Shot("controlo_pagina");
            yield return Wait(0.2f);

            // Os destinos.
            yield return ClickUi("checker-dest-2-0");
            yield return Wait(0.3f);
            Check(k.Dest(2) == Checker.Sell && Root.Q("checker-end-2").ClassListContains("bad") && Says("checker-state").StartsWith("Falta um tapete para o lixo") | Says("checker-state").StartsWith("Parada"), $"um clique muda o destino, e avisa: {Says("checker-end-2")} {Says("checker-state")}");
            yield return Until(() => k.Lacking == Checker.Wrong, 20);
            yield return Wait(0.4f);
            Check(Says("checker-state") == "Parada: nenhum tapete para o lixo", "sem tapete para o lixo, para: " + Says("checker-state"));
            Shot("controlo_parada");
            yield return Wait(0.2f);
            yield return ClickUi("checker-dest-2-2");
            yield return Until(() => k.Lacking < 0 && k.Busy, 10);
            Check(k.Dest(2) == Checker.Wrong && k.Lacking < 0, "outro clique, e continua");

            // Os objetos.
            yield return ClickUi("checker-mine");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("checker-row-0")) && Says("checker-row-0").Contains("5 de 5 no armazém"), "as peças que aceita: " + Says("checker-row-0"));
            yield return ClickUi("checker-less-0");
            yield return Wait(0.2f);
            Check(k.wants[0].stock == 4, "um clique no menos guarda menos uma: " + k.wants[0].stock);
            yield return ClickUi("checker-more-0");
            yield return ClickUi("checker-more-0");
            yield return Wait(0.2f);
            Check(k.wants[0].stock == 10 && k.wants.Count == 1, "e no mais guarda mais, sem a tirar da lista");
            yield return ClickUi("checker-every-0");
            yield return Wait(0.2f);
            bool everything = k.wants[0].stock == Checker.All && Says("checker-row-0").Contains("Não vende");
            yield return ClickUi("checker-every-0");
            yield return Wait(0.2f);
            Check(everything && k.wants[0].stock == 10, "«Todas» guarda todas, e outro clique volta às 10");
            Root.Q<TextField>("checker-number-0").value = "37";
            yield return Wait(0.4f);
            Check(k.wants[0].stock == 37 && Root.Q<TextField>("checker-number-0").value == "37", "o número também se escreve: " + k.wants[0].stock);
            Root.Q<TextField>("checker-number-0").value = "5";
            yield return Wait(0.4f);
            yield return ClickUi("checker-all");
            yield return Wait(0.3f);
            Shot("controlo_todos");
            yield return Wait(0.2f);
            int off = Enumerable.Range(0, 12).First(i => Root.Q("checker-on-" + i) != null && !Root.Q("checker-on-" + i).ClassListContains("on"));
            yield return ClickUi("checker-on-" + off);
            yield return Wait(0.2f);
            Check(k.wants.Count == 2, "um clique no interruptor passa a aceitá-la");
            yield return ClickUi("checker-on-" + off);
            yield return ClickUi("checker-current-on");
            yield return Wait(0.2f);
            Check(k.wants.Count == 1 && !k.Current && k.wants[0].name == name, "outro clique deixa de a aceitar, e o pedido de agora também se tira");
            if (Root.Q("checker-accept-next") != null) { yield return ClickUi("checker-accept-next"); yield return Wait(0.3f); Check(Seen(Root.Q("checker-row-0")), "a segunda folha da lista"); }
            yield return ClickUi("checker-current-on");

            // As contas e o histórico.
            yield return Until(() => k.log.Count(false, 0) > 2 && k.log.last.Count > 12, 60);
            yield return Wait(0.5f);
            Check(Says("checker-sum").Replace("\u00a0", " ") == Ui.Euro(k.log.Won(false)).Replace("\u00a0", " ") && k.log.Won(false) > 0, "vendido hoje: " + Says("checker-sum"));
            yield return ClickUi("checker-count-2");
            yield return Wait(0.3f);
            Check(Root.Q("checker-past").Children().Count() > 0 && Root.Q("checker-past").Query<Label>(className: "ck-how").ToList().All(l => l.text == "Forma errada"), "só as do lixo, com o motivo: " + Says("checker-past-0"));
            yield return ClickUi("checker-past-0");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("checker-big")) && Says("checker-big").Contains("são precisos"), "um clique abre a peça: " + Says("checker-big"));
            Shot("controlo_peca");
            yield return Wait(0.2f);
            string still = Says("checker-past-1");
            int seenThen = k.log.Version;
            yield return Until(() => k.log.Version > seenThen + 3, 20);
            yield return Wait(0.4f);
            Check(Says("checker-past-1") == still, "com o rato em cima, a lista não foge");
            yield return ClickUi("checker-big-close");
            yield return ClickUi("checker-count-2");
            yield return ClickUi("checker-kinds");
            yield return Wait(0.3f);
            Shot("controlo_por_objeto");
            Check(Says("checker-past").Contains("+"), "por objeto: " + Says("checker-past"));
            yield return ClickUi("checker-total");
            yield return ClickUi("checker-one");
            if (Root.Q("checker-history-next") != null) { yield return ClickUi("checker-history-next"); yield return Wait(0.2f); Check(Says("checker-history").Contains("2 de"), "a segunda folha do histórico"); }
            yield return ClickUi("checker-costs");
            yield return Wait(0.3f);
            Shot("controlo_consumos");
            Check(Seen(Root.Q("checker-costs-box")), "Desgaste e consumos abre: " + Says("checker-costs-box"));
            yield return ClickUi("checker-costs");
            yield return ClickUi("checker-power");
            yield return Wait(0.5f);
            Check(k.off && Says("checker-state") == "Desligada", "desliga-se");
            yield return ClickUi("checker-power");
            yield return Wait(0.5f);
            Check(!k.off, "e liga-se");
            // O Esc fecha primeiro a peça aberta, e só depois a página.
            IEnumerator Esc()
            {
                keys ??= UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("Teclado de teste");
                keys.MakeCurrent();
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
                yield return null;
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return Wait(0.3f);
            }
            yield return ClickUi("checker-past-0");
            yield return Wait(0.3f);
            bool big = Root.Q("checker-big") != null;
            yield return Esc();
            bool only = Root.Q("checker-big") == null && g.hud.PageOpen;
            yield return Esc();
            Check(big && only && !g.hud.PageOpen && Seen(Root.Q("card-move")), "o Esc fecha a peça, e depois a página, sem largar a máquina");
            g.hud.ShowCard(null);
            g.hud.ShowCard(k);
            yield return Wait(0.4f);
            yield return ClickUi("checker-close");
            yield return Wait(0.4f);
            Check(!g.hud.PageOpen && Root.Q("checker") == null && GameObject.Find("Câmara do controlo") == null && Seen(Root.Q("card-move")), "o X fecha, e a máquina fica escolhida, com Mover à mão");
            Shot("controlo_fechada");
            yield return Wait(0.2f);
            g.hud.ShowCard(null);
            // Com um clique na própria máquina.
            g.rig.LookAt(new Vector3(13, 0.6f, 7.5f), 9, -28, 40);
            yield return Wait(0.5f);
            yield return Click(g.rig.cam.WorldToScreenPoint(FactoryGrid.World(new Vector2Int(12, 7)) + Vector3.up * 0.5f));
            yield return Wait(0.5f);
            Check(g.hud.PageOpen, "um clique na máquina abre a página");
            g.hud.ShowCard(null);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(12.6f, 0.9f, 7), 4.2f, -40, 24);
            for (int i = 0; i < 8; i++) { yield return Wait(0.3f); Shot("controlo_perto_" + i); }
            g.rig.LookAt(new Vector3(12.6f, 0.9f, 7), 4.2f, 130, 24);
            yield return Wait(0.4f);
            Shot("controlo_tras");
            g.rig.LookAt(new Vector3(13, 0.6f, 9), 22, -28, 38);
            yield return Wait(0.4f);
            Shot("controlo_longe");
            yield return Wait(0.2f);
            // Pela barra, com o preço do segundo.
            g.rig.LookAt(new Vector3(20, 0, 16), 9, 0, 60);
            yield return ClickUi("bar-machines");
            yield return Wait(0.4f);
            Shot("controlo_barra");
            yield return ClickUi("machine-checker");
            int n = g.grid.entities.OfType<Checker>().Count();
            yield return MoveTo(g.rig.cam.WorldToScreenPoint(FactoryGrid.World(new Vector2Int(20, 16))));
            yield return Wait(0.3f);
            Shot("controlo_na_mao");
            yield return Click(g.rig.cam.WorldToScreenPoint(FactoryGrid.World(new Vector2Int(20, 16))));
            yield return Wait(0.4f);
            Check(g.grid.entities.OfType<Checker>().Count() == n + 1 && Seen(Root.Q("checker")), "pela barra põe-se outro, e abrem logo os detalhes");
            Shot("controlo_posto");
            yield return Wait(0.2f);
            // A pé também se abrem os detalhes.
            g.hud.ShowCard(null);
            g.StartWalking();
            yield return Wait(0.4f);
            g.Stroll.forced = default(Stroll.Controls);
            g.Stroll.Put(new Vector3(12, 0, 5), 0, 6);
            yield return Wait(0.5f);
            Shot("controlo_a_pe");
            Check(g.Stroll.Ahead is Checker && g.Stroll.Read(), "a pé, com o controlo à frente, E abre os detalhes dele");
            yield return Wait(0.6f);
            Check(Seen(Root.Q("checker")) && g.Stroll.Reading, "e aparecem");
            yield return ClickUi("checker-close");
            yield return Wait(0.5f);
            Check(g.Walking && !g.Stroll.Reading, "fechá-los volta a pôr a andar");
            g.StopWalking();
        }
    }
}
