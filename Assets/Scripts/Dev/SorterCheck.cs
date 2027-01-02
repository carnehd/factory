using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Factory.Dev;
using Cond = Factory.SorterRules.Cond;
using Rule = Factory.SorterRules.Rule;
using Group = Factory.SorterRules.Group;
using Value = Factory.SorterRules.Value;

namespace Factory.Dev
{
    /// <summary>O separador (-parte separador): as regras, as três saídas nos quatro sentidos, a saída sem tapete, e guardar e abrir.</summary>
    public sealed partial class GameCheck
    {
        static Cond When(SortField f, bool not, params string[] keys) => new Cond { field = (int)f, not = not, values = keys.Select(k => new Value { key = k, name = k }).ToList() };
        static Cond Piece(PartShape s) => new Cond { values = { new Value { key = "s:", name = "peça", shape = ShapeText.Of(s) } } };
        static Group And(params Cond[] c) => new Group { conds = c.ToList() };
        static Rule To(int way, params Group[] g) => new Rule { way = way, groups = g.ToList() };

        IEnumerator SorterRulesCheck()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(30, 30);
            PartShape Do(PartShape s, params ToolStep[] steps) { foreach (var t in steps) s = Processor.Apply(s, t).main; return s; }
            ToolStep Cut(float y) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) };
            PartShape cube = Raw(RawForm.Cubo, Substance.Madeira), half = Do(cube, Cut(0.5f)), thin = Do(cube, Cut(0.2f)), iron = Raw(RawForm.Cubo, Substance.Ferro), slope = Do(cube, ReachTrial.Slope(0));

            // ---------- As regras ----------
            string wood = ((int)Substance.Madeira).ToString(), fe = ((int)Substance.Ferro).ToString();
            bool Fit(PartShape s, params Group[] g) => SorterRules.Fits(To(0, g), s);
            string F(PartShape s) => SortRead.Of(s).form;
            Check(F(cube) == "Cubo" && F(thin) == "Placa" && F(slope) == "Rampa", $"as formas: {F(cube)}, {F(half)}, {F(thin)}, {F(slope)}");
            foreach (RawForm f in Enum.GetValues(typeof(RawForm)))
                try { Debug.Log($"[Jogo] certo: {f} lê-se {F(Raw(f, Substance.Alumínio))}"); } catch (Exception e) { Debug.Log($"[Jogo] certo: {f} não se lê aqui: {e.GetType().Name}"); }
            Check(Fit(iron, And(When(SortField.Material, false, fe))) && !Fit(cube, And(When(SortField.Material, false, fe))) && Fit(cube, And(When(SortField.Material, true, fe))), "material, e a negação");
            Check(Fit(cube, And(When(SortField.Material, false, fe, wood))) && !Fit(cube, And(When(SortField.Material, true, fe, wood))), "vários valores contam como ou; negados, nenhum deles");
            Check(Fit(half, And(Piece(half))) && !Fit(cube, And(Piece(half))) && !Fit(thin, And(Piece(half))), "peça criada");
            Check(!Fit(iron, And(When(SortField.Material, false, fe), When(SortField.Forma, false, "Placa"))) && Fit(iron, And(When(SortField.Material, false, fe), When(SortField.Forma, false, "Cubo"))), "E: têm de dar todas");
            Check(Fit(thin, And(When(SortField.Material, false, fe)), And(When(SortField.Forma, false, "Placa"))) && !Fit(cube, And(When(SortField.Material, false, fe)), And(When(SortField.Forma, false, "Placa"))), "OU: basta um grupo");
            Check(Fit(iron, And(When(SortField.Material, false, fe), new Cond())) && !Fit(iron, And(new Cond())), "uma linha por preencher não conta");
            Cond Kg(int n, bool upto) => new Cond { field = (int)SortField.Peso, kilos = n, not = upto };
            float kg = BeltRules.Kilos(cube);
            Check(Fit(cube, And(Kg((int)kg - 1, false))) && !Fit(cube, And(Kg((int)kg + 1, false))) && Fit(cube, And(Kg((int)kg + 1, true))), $"mais de e até, com {kg:0.0} kg");
            Check(Fit(cube, And(When(SortField.Cor, false, "-1"))), "sem tinta");
            var good = G.orders.Models().Select(m => m.order?.target).First(t => t != null);
            Check(Fit(good, And(When(SortField.Estado, false, "1"))) && Fit(thin, And(When(SortField.Estado, false, "0"))), "certa é a de um pedido; errada é outra");
            var order = new SorterRules { rest = Sorter.Right, rules = { To(Sorter.Left, And(When(SortField.Forma, false, "Cubo"))), To(Sorter.Front, And(When(SortField.Material, false, fe))) } };
            Check(order.Which(iron) == 0 && order.Which(thin) == -1 && order.WayOf(-1) == Sorter.Right, "vale a primeira que der certo, e o resto vai para o resto");
            var empty = new SorterRules { rules = { To(1, And(new Cond())), To(2, And(new Cond(), Kg(5, false))) } };
            Check(empty.Tidy() == 1 && empty.rules.Count == 1 && empty.rules[0].groups[0].conds.Count == 1, "a regra vazia não fica");

            // ---------- Pelas três saídas, nos quatro sentidos ----------
            string bad = "";
            float pace = 0;
            for (int rot = 0; rot < 4; rot++)
            {
                var at = C(15, 15);
                int cash = G.Money;
                var k = G.PlaceSorter(at, rot);
                if (cash - G.Money != Balance.SorterPrice || k.Refund != Balance.SorterPrice || k.cells.Count != 2) bad += "preço ou células; ";
                k.rules.rest = Sorter.Front;
                k.rules.rules.Add(To(Sorter.Left, And(Piece(half))));
                k.rules.rules.Add(To(Sorter.Right, And(When(SortField.Material, false, fe)), And(When(SortField.Forma, false, "Rampa"))));
                k.Changed();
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
                var list = new[] { half, iron, cube, slope, half, thin, iron, half, cube, slope, cube, half };
                var due = new[] { new[] { cube, thin }, new[] { half }, new[] { iron, slope } };
                var send = new Queue<PartShape>(list);
                var ends = new[] { new List<PartShape>(), new List<PartShape>(), new List<PartShape>() };
                var met = new HashSet<PartItem>();
                var was = new Dictionary<Transform, Vector3>();
                string hit = "";
                float time = 0, began = 0, done = 0, leap = 0;
                void Look()
                {
                    time += Game.SimStep;
                    var start = (Belt)G.grid[feed[0]];
                    if (send.Count > 0 && start.on.Count == 0) Give(start, feed[0], rot, new PartItem(send.Dequeue(), G.world));
                    for (int w = 0; w < 3; w++)
                        foreach (var r in ((Belt)G.grid[k.OutCell(w) + Dir.Cell(k.Way(w)) * 2]).on) if (met.Add(r.item)) { ends[w].Add(r.item.Shape); done = time; if (began == 0) began = time; }
                    var near = k.Riding.Select(r => r.t).Concat(Enumerable.Range(0, 3).SelectMany(w => ((Belt)G.grid[k.OutCell(w)]).on.Select(r => r.item.t))).ToList();
                    var now = near.ToDictionary(t => t, t => t.position);
                    foreach (var kv in now) if (was.TryGetValue(kv.Key, out var p)) leap = Mathf.Max(leap, (kv.Value - p).magnitude);
                    was = now;
                    for (int i = 0; i < near.Count; i++) for (int j = i + 1; j < near.Count; j++)
                    {
                        Vector3 p = near[i].position - near[j].position;
                        if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 0.59f) hit += $"duas peças a {Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)):0.00}; ";
                    }
                }
                yield return Run(70, () => ends.Sum(e => e.Count) == list.Length, Look);
                for (int w = 0; w < 3; w++) if (ends[w].Count != list.Count(s => due[w].Contains(s)) || ends[w].Any(s => !due[w].Contains(s))) bad += $"{rot}: pela saída {Sorter.Sides[w]} saíram {ends[w].Count}; ";
                if (hit != "") bad += $"{rot}: {hit.Substring(0, Mathf.Min(140, hit.Length))}";
                if (leap > 0.06f) bad += $"{rot}: uma peça saltou {leap * 100:0} cm; ";
                if (k.By.Sum() != list.Length || k.Last == null) bad += $"{rot}: contou {string.Join(" ", k.By)}; ";
                if (k.End(1) != "Acaba no lixo") bad += $"{rot}: diz «{k.End(1)}»; ";
                pace = (list.Length - 1) / (done - began) * 60;
                foreach (var e in G.grid.entities.Where(e => e is Belt || e is Sorter || e is Bin).ToArray()) G.RemoveEntity(e);
            }
            Check(bad == "", $"nos quatro sentidos, cada peça sai pela saída da regra dela, sem se tocarem nem saltarem. Cerca de {pace:0} por minuto. " + bad);

            // ---------- Uma saída sem tapete ----------
            {
                var k = G.PlaceSorter(C(15, 15), 1);
                k.rules.rules.Add(To(Sorter.Left, And(When(SortField.Material, false, fe))));
                k.Changed();
                G.PlaceBin(k.OutCell(Sorter.Front), 0);
                Give(k, C(14, 15), 1, new PartItem(cube, G.world));
                yield return Run(5);
                Check(k.Missing == Sorter.Left && k.Riding.Count() == 1 && k.By.Sum() == 0 && G.hud.WalkState(k).Contains("Falta um tapete") && k.Shows.lamp == 2, $"sem tapete numa saída que se usa, para: «{G.hud.WalkState(k)}», luz {k.Shows.lamp}");
                k.rules.rules[0].way = Sorter.Front;
                k.Changed();
                yield return Run(6, () => k.By.Sum() == 1);
                Check(k.Missing < 0 && k.By[Sorter.Front] == 1, "mudada a saída na regra, segue sozinho; a saída que não se usa não precisa de tapete");

                // A saída cheia: a peça espera e nada se perde.
                G.RemoveEntity(G.grid[k.OutCell(Sorter.Front)]);
                G.PlaceBelts(new List<Vector2Int> { k.OutCell(Sorter.Front), k.OutCell(Sorter.Front) + Dir.Cell(1) });
                G.RefreshBelts();
                int put = 0;
                yield return Run(12, null, () => { if (k.CanEnter(C(14, 15), 1) && put < 9) { Give(k, C(14, 15), 1, new PartItem(cube, G.world)); put++; } });
                int there = k.Riding.Count() + G.grid.entities.OfType<Belt>().Sum(b => b.on.Count);
                Check(there == put && k.Blocked == Sorter.Front && put < 9, $"com o tapete da saída cheio, espera: entraram {put} e estão lá {there}");
                var tall = new PartItem(Joint.Make(cube, cube, new ToolStep { type = ToolType.Junta, face = JointFace.Topo }).main, G.world);
                Check(!k.Takes(tall) && k.Takes(new PartItem(cube, G.world)), "um cubo inteiro cabe, e dois empilhados ficam à porta");
                k.Refuse(tall);
                Debug.Log("[Jogo] certo: " + k.Refusing);
                tall.Destroy();

                // Mudar de sítio leva as regras e as contas.
                string before = JsonUtility.ToJson(k.Data(default));
                var moved = G.Move(k, C(20, 20), 2) as Sorter;
                Check(moved != null && JsonUtility.ToJson(moved.Data(default)).Replace("\"rot\":2", "\"rot\":1") == before && moved.rules.rules.Count == 1, "ao mudar de sítio leva as regras e as contas");
            }

            // ---------- Dois encostados, sem tapete pelo meio ----------
            PartShape plank = Do(Raw(RawForm.Cubo, Substance.Madeira), new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 90, pos = Vector3.one * 0.35f });
            Check(Mathf.Abs(plank.size.x - plank.size.z) > 0.2f, $"a peça comprida mede {plank.size * 100}");
            for (int by = 0; by < 3; by++)
            {
                Clean();
                SetMoney(500000);
                G.ResizeWarehouse(30, 30);
                var a = G.PlaceSorter(C(13, 13), 1);
                int dir = a.Way(by), other = by == Sorter.Front ? Sorter.Left : Sorter.Front;
                // O segundo começa logo na célula a seguir à mesa do primeiro.
                var b = G.PlaceSorter(C(13, 13) + Dir.Cell(dir) * 2, dir);
                a.rules.rest = by;
                a.rules.rules.Add(To(other, And(Piece(half))));
                b.rules.rules.Add(To(Sorter.Left, And(When(SortField.Material, false, fe))));
                b.rules.rest = Sorter.Front;
                a.Changed();
                b.Changed();
                G.PlaceBelts(Way(C(6, 13), C(11, 13)));
                foreach (var (k, w) in new[] { (a, other), (b, Sorter.Left), (b, Sorter.Front) })
                {
                    G.PlaceBelts(new List<Vector2Int> { k.OutCell(w), k.OutCell(w) + Dir.Cell(k.Way(w)) });
                    G.PlaceBin(k.OutCell(w) + Dir.Cell(k.Way(w)) * 2, 0);
                }
                G.RefreshBelts();
                var list = new List<PartShape>();
                for (int i = 0; i < 4; i++) list.AddRange(new[] { plank, half, iron, half });
                var send = new Queue<PartShape>(list);
                var was = new Dictionary<PartItem, (Vector3 p, Quaternion q)>();
                float leap = 0, spin = 0, near = 9;
                void Watch()
                {
                    var start = (Belt)G.grid[C(6, 13)];
                    if (send.Count > 0 && start.on.Count == 0) Give(start, C(6, 13), 1, new PartItem(send.Dequeue(), G.world));
                    var all = a.Pieces.Concat(b.Pieces).ToList();
                    foreach (var i in all)
                    {
                        if (was.TryGetValue(i, out var o)) { leap = Mathf.Max(leap, (i.t.position - o.p).magnitude); spin = Mathf.Max(spin, Quaternion.Angle(i.t.rotation, o.q)); }
                        was[i] = (i.t.position, i.t.rotation);
                    }
                    for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++)
                    {
                        Bounds p = all[i].t.GetComponentInChildren<Renderer>().bounds, q = all[j].t.GetComponentInChildren<Renderer>().bounds;
                        near = Mathf.Min(near, Mathf.Max(Mathf.Abs(p.center.x - q.center.x) - p.extents.x - q.extents.x, Mathf.Abs(p.center.z - q.center.z) - p.extents.z - q.extents.z));
                    }
                }
                yield return Run(30, () => a.By.Sum() == list.Count && b.By.Sum() == 8, Watch);
                string flow = $"{string.Join(" ", a.By)} e {string.Join(" ", b.By)}";
                Check(a.By[by] == 8 && a.By[other] == 8 && b.By[Sorter.Left] == 4 && b.By[Sorter.Front] == 4, $"dois encostados, o segundo na saída {Sorter.Sides[by]}: {flow}");
                Check(leap < 0.06f && spin < 1 && near > -0.002f, $"sem saltos ({leap * 100:0.0} cm), sem rodar ({spin:0}°) e sem se tocarem (folga {near * 100:0.0} cm)");
                // Cheio à frente: o segundo fica sem uma saída, para, e o primeiro continua a mandar para o outro lado enquanto pode.
                G.RemoveEntity(G.grid[b.OutCell(Sorter.Front)]);
                G.RefreshBelts();
                for (int i = 0; i < 3; i++) { send.Enqueue(plank); send.Enqueue(half); }
                near = 9;
                yield return Run(16, null, Watch);
                Check(b.Missing == Sorter.Front && near > -0.002f, $"com o segundo parado nada se atravessa (folga {near * 100:0.0} cm): {string.Join(" ", a.By)} e {string.Join(" ", b.By)}");
                G.PlaceBin(b.OutCell(Sorter.Front), 0);
                yield return Run(25, () => a.By.Sum() == list.Count + 6 && b.By.Sum() == 11, Watch);
                Check(a.By.Sum() == list.Count + 6 && b.By.Sum() == 11 && near > -0.002f, $"e com o tapete de volta, segue tudo: {string.Join(" ", a.By)} e {string.Join(" ", b.By)}");
            }

            // ---------- Guardar e abrir, com peças lá dentro ----------
            Clean();
            var c = SorterTrial.Build(G);
            yield return Run(60, () => c.By.All(n => n > 0) && c.Riding.Count() > 1);
            Check(c.By.All(n => n > 0), $"numa fábrica com máquinas, saem pelas três: {string.Join(" ", c.By)}, {G.hud.WalkState(c)}");
            G.Save();
            string old = JsonUtility.ToJson(c.Data(c.cell));
            var pieces = c.Riding.Select(r => (r.s, r.d, r.way, r.phase)).ToList();
            yield return Crash();
            c = G.grid.entities.OfType<Sorter>().Single();
            Check(JsonUtility.ToJson(c.Data(c.cell)) == old && c.rules.rules.Count == 2, "guarda-se com as regras, as contas e a última peça");
            var again = c.Riding.Select(r => (r.s, r.d, r.way, r.phase)).ToList();
            Check(again.Count == pieces.Count && again.Zip(pieces, (a, b) => Mathf.Abs(a.s - b.s) + Mathf.Abs(a.d - b.d) < 0.1f && a.phase == b.phase).All(x => x), $"e com as {pieces.Count} peças onde estavam");
            G.warehouse.Endless = true;
            int sum = c.By.Sum();
            yield return Run(40, () => c.By.Sum() > sum + 5);
            Check(c.By.Sum() > sum + 5, $"depois de abrir continua a separar: {string.Join(" ", c.By)}");
            var weigh = Part.Made().Where(p => p.name.StartsWith("Separador")).ToList();
            Debug.Log($"[Jogo] certo: peso do modelo: {weigh.Sum(p => p.near)} triângulos ao perto e {weigh.Sum(p => p.far)} ao longe");
        }
    }

    /// <summary>Uma fábrica com três máquinas numa linha só e um separador, para os ensaios.</summary>
    static class SorterTrial
    {
        internal static Sorter Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.warehouse.Endless = true;
            g.ResizeWarehouse(26, 24);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            for (int i = 0; i < 2; i++) if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(wood, at, rot, g.world); g.warehouse.Store(wood, Warehouse.LoadSize * 2); }
            g.SetRaw(wood);
            ToolStep Cut(float y) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) };
            var all = new[] { ReachTrial.Make("Meio bloco", 0, Cut(0.5f)), ReachTrial.Make("Tampo fino", 2, Cut(0.2f)), ReachTrial.Make("Rampa", 1, ReachTrial.Slope(0)) };
            foreach (var b in all) g.library.Save(b);
            g.PlaceDock(wood, C(1, 13), 1);
            if (g.PlaceDock(wood, C(1, 10), 1) == null) Debug.Log("[Jogo] FALHA: a entrada do meio não coube");
            InspectorTrial.Line(g, C(2, 7), C(4, 7));
            g.PlaceMachine(all[0], C(5, 7), 1);
            InspectorTrial.Line(g, C(2, 10), C(4, 10));
            g.PlaceMachine(all[1], C(5, 10), 1);
            InspectorTrial.Line(g, C(2, 13), C(4, 13));
            g.PlaceMachine(all[2], C(5, 13), 1);
            InspectorTrial.Line(g, C(6, 13), C(9, 13), C(9, 8));
            InspectorTrial.Line(g, C(6, 10), C(9, 10), C(9, 9));
            InspectorTrial.Line(g, C(6, 7), C(11, 7));
            var k = g.PlaceSorter(C(13, 7), 1);
            Value P(int i) => new Value { key = $"m:{all[i].id}#0", name = all[i].name };
            k.rules.rules.Add(new Rule { way = Sorter.Left, groups = { new Group { conds = { new Cond { values = { P(0) } } } } } });
            k.rules.rules.Add(new Rule { way = Sorter.Right, groups = { new Group { conds = { new Cond { field = (int)SortField.Forma, values = { new Value { key = "Rampa" } } } } } } });
            k.Changed();
            InspectorTrial.Line(g, C(14, 7), C(18, 7));
            g.PlaceBin(C(19, 7), 0);
            InspectorTrial.Line(g, C(13, 8), C(13, 11));
            g.PlaceBin(C(13, 12), 0);
            InspectorTrial.Line(g, C(13, 6), C(13, 4));
            g.PlaceBin(C(13, 3), 0);
            g.RefreshBelts();
            return k;
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>O separador com o rato (-parte separador): pôr no chão, abrir a página com um clique, e fazer uma regra do princípio ao fim.</summary>
        IEnumerator SorterClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            var k = SorterTrial.Build(g);
            string Says(string id) => string.Join(" ", Root.Q(id)?.Query<Label>().ToList().Select(l => l.text) ?? new string[0]);
            bool On(string id) => Root.Q(id)?.ClassListContains("on") == true;
            var rules = k.rules.rules;
            g.simSpeed = 2;

            // Pôr no chão.
            g.rig.LookAt(FactoryGrid.World(new Vector2Int(17, 14)), 12);
            yield return Wait(0.6f);
            g.hud.Reach("machine-sorter");
            yield return Wait(0.8f);
            Shot("menu");
            yield return ClickUi("machine-sorter");
            yield return Wait(0.3f);
            yield return MoveTo(ScreenOf(new Vector2Int(17, 14)));
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Sorter, "o separador escolhe-se no menu das máquinas e fica na mão");
            Shot("na_mao");
            yield return Click(ScreenOf(new Vector2Int(17, 14)));
            yield return Wait(0.4f);
            var second = g.grid.entities.OfType<Sorter>().FirstOrDefault(s => s != k);
            Check(second != null, "um clique põe-no no chão");
            if (second != null) g.RemoveEntity(second);
            g.hud.ShowCard(null);

            // Um clique na máquina abre a página.
            g.rig.LookAt(new Vector3(13, 0.6f, 7), 10, 25, 40);
            yield return Until(() => k.By.All(n => n > 0), 25);
            Shot("maquina");
            yield return Click(ScreenOf(k.cell, 0.5f));
            yield return Wait(0.6f);
            if (!g.hud.PageOpen) Check(false, "um clique na máquina não abriu a página"); else Check(Seen(Root.Q("sorter")), "um clique na máquina abre a página das regras");
            if (!g.hud.PageOpen) g.hud.ShowCard(k);
            yield return Wait(0.6f);
            Check(Seen(Root.Q("sorter-rule-0")) && Seen(Root.Q("sorter-rule-1")) && Seen(Root.Q("sorter-rule-rest")) && Seen(Root.Q("sorter-piece-0")), "mostra as regras, o resto e as peças: " + Says("sorter-state"));
            Check(Says("sorter-exit-1").Contains("Acaba no lixo") && Says("sorter-last").Contains("kg"), $"as saídas e a última peça: {Says("sorter-exit-1")}; {Says("sorter-last")}");
            Shot("regras");
            yield return Wait(0.2f);

            // Uma regra nova.
            yield return ClickUi("sorter-new");
            yield return Wait(0.5f);
            Check(rules.Count == 3 && Says("sorter-cond-0-0") == "Escolhe ao lado" && On("sorter-tab-0"), "nova regra: a primeira condição pergunta pela peça");
            yield return ClickUi("sorter-pick-1");
            yield return ClickUi("sorter-pick-0");
            yield return Wait(0.3f);
            Check(rules[2].groups[0].conds[0].values.Count == 2 && On("sorter-pick-0"), "dois cliques escolhem duas peças: " + Says("sorter-cond-0-0"));
            yield return ClickUi("sorter-and");
            yield return Wait(0.3f);
            yield return ClickUi("sorter-tab-3");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-pick-0");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-not-0-1");
            yield return Wait(0.3f);
            var c = rules[2].groups[0].conds;
            Check(c.Count == 2 && c[1].Field == SortField.Material && c[1].not && Says("sorter-not-0-1") == "não é", "E também, com o material, e negada: " + Says("sorter-cond-0-1"));
            yield return ClickUi("sorter-or");
            yield return Wait(0.3f);
            yield return ClickUi("sorter-tab-4");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-kg-10");
            yield return ClickUi("sorter-kg-m1");
            yield return Wait(0.2f);
            Check(rules[2].groups.Count == 2 && rules[2].groups[1].conds[0].Field == SortField.Peso && rules[2].groups[1].conds[0].kilos == 29, "OU então, com o peso: " + Says("sorter-cond-1-0"));
            yield return ClickUi("sorter-way-2");
            yield return Wait(0.3f);
            Check(rules[2].way == Sorter.Right && On("sorter-way-2"), "e a saída da direita");
            Shot("regra_aberta");
            yield return Wait(0.2f);
            foreach (int t in new[] { 1, 2, 5 }) { yield return ClickUi("sorter-tab-" + t); yield return Wait(0.6f); Shot("separador_" + t); yield return Wait(0.2f); }
            yield return ClickUi("sorter-tab-0");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-find");
            Root.Q<TextField>("sorter-find").value = "tampo";
            yield return Wait(0.3f);
            Check(Seen(Root.Q("sorter-pick-0")) && Says("sorter-pick-0").StartsWith("Tampo") && rules.Count == 3, "procurar pelo nome: " + Says("sorter-pick-0"));
            yield return ClickUi("sorter-up");
            yield return Wait(0.3f);
            Check(rules[1].groups.Count == 2, "subir a regra põe-na antes");
            yield return ClickUi("sorter-back");
            yield return Wait(0.5f);
            Check(rules.Count == 3 && Seen(Root.Q("sorter-new")), "de volta à lista");
            Shot("tres_regras");
            yield return Wait(0.2f);

            // Uma regra vazia não fica, e apagar.
            yield return ClickUi("sorter-new");
            yield return Wait(0.3f);
            yield return ClickUi("sorter-back");
            yield return Wait(0.3f);
            Check(rules.Count == 3 && Root.Q<Label>("sorter-said").text == "A regra vazia não ficou", "a regra vazia não fica, e diz-se");
            yield return ClickUi("sorter-rule-1");
            yield return Wait(0.3f);
            yield return ClickUi("sorter-trash");
            yield return Wait(0.3f);
            Check(rules.Count == 2, "o caixote apaga a regra");

            // Uma peça abre a regra dela, o resto muda de saída, e sem tapete avisa.
            yield return ClickUi("sorter-piece-0");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("sorter-back")), "clicar numa peça abre a regra dela");
            yield return ClickUi("sorter-back");
            yield return Wait(0.2f);
            foreach (var e in g.grid.entities.Where(e => e is Belt && e.cells[0] == k.OutCell(Sorter.Left)).ToArray()) g.RemoveEntity(e);
            g.RefreshBelts();
            yield return Wait(0.6f);
            Check(Says("sorter-state") == "Falta um tapete" && Root.Q("sorter-exit-1").ClassListContains("bad"), "sem tapete numa saída: " + Says("sorter-state") + "; " + Says("sorter-exit-1"));
            Shot("falta_tapete");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-details");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("sorter-info")), "Detalhes: " + Says("sorter-info"));
            Shot("detalhes");
            yield return Wait(0.2f);
            yield return ClickUi("sorter-details");
            yield return ClickUi("sorter-power");
            yield return Wait(0.3f);
            Check(k.off && Says("sorter-state") == "Parado", "Parar: " + Says("sorter-state"));
            yield return ClickUi("sorter-power");
            yield return Wait(0.2f);
            Check(!k.off, "e Ligar");
            yield return ClickUi("sorter-close");
            yield return Wait(0.5f);
            Check(!g.hud.PageOpen && Seen(Root.Q("card-edit")), "o X fecha a página e deixa os losangos da máquina");
            Shot("losangos");
            yield return Wait(0.2f);
        }
    }
}
