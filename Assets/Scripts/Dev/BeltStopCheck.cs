using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>O tapete anda com as peças e para com elas: -ensaio-jogo -parte tapeteparado.</summary>
    public sealed partial class GameCheck
    {
        /// <summary>Troca a ponta de cada tapete sem saída por um caixote do lixo.</summary>
        void Drain()
        {
            foreach (var b in G.grid.entities.OfType<Belt>().Where(b => b.outs == 0 && b.Ins != 0).ToList())
            {
                var c = b.cell;
                G.RemoveEntity(b);
                G.PlaceBin(c, 0);
            }
        }

        /// <summary>As peças que se tocam, vistas de cima: caixas viradas como elas estão, com um dedo de tolerância.</summary>
        static int Touching(List<PartItem> items, float slack, out float worst)
        {
            int n = 0;
            worst = 0;
            for (int i = 0; i < items.Count; i++)
                for (int k = 0; k < i; k++)
                {
                    float gap = -9;
                    foreach (var (p, q) in new[] { (items[i], items[k]), (items[k], items[i]) })
                        foreach (var axis in new[] { p.t.right, p.t.forward })
                        {
                            float Reach(PartItem o) => (Mathf.Abs(Vector3.Dot(o.t.right, axis)) * o.Shape.size.x + Mathf.Abs(Vector3.Dot(o.t.forward, axis)) * o.Shape.size.z) * PartItem.Scale / 2;
                            gap = Mathf.Max(gap, Mathf.Abs(Vector3.Dot(q.t.position - p.t.position, axis)) - Reach(p) - Reach(q));
                        }
                    if (gap < -slack) n++;
                    worst = Mathf.Min(worst, gap);
                }
            return n;
        }

        /// <summary>Rolos de aço e roldanas: com a ponta presa as peças avançam até encostarem, e só roda o que deve.</summary>
        IEnumerator BeltQueues()
        {
            G.simSpeed = 0;
            PartShape cube = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)), bar = PartShape.Raw(new RawKind(RawForm.Tábua, Substance.Madeira));
            Belt B(int x, int y) => (Belt)G.grid[C(x, y)];
            // Como as máquinas: guardam o lugar e a peça ainda anda meia célula até ao tapete.
            var coming = new List<(PartItem item, Belt to, int dir, float gone)>();
            var items = new List<PartItem>();
            PartItem Send(Belt to, int dir, PartShape shape)
            {
                var item = new PartItem(shape, G.world);
                if (!to.HasRoom(item, to.cell, dir)) { item.Destroy(); return null; }
                to.Reserve(item, to.cell);
                item.t.position = FactoryGrid.World(to.cell - Dir.Cell(dir)) + Vector3.up * 20;
                coming.Add((item, to, dir, 0));
                return item;
            }
            void Step(float dt = 0.02f)
            {
                for (int i = coming.Count - 1; i >= 0; i--)
                {
                    var (item, to, dir, gone) = coming[i];
                    if ((gone += dt) < 0.5f) { coming[i] = (item, to, dir, gone); continue; }
                    coming.RemoveAt(i);
                    items.Add(item);
                    to.Enter(item, to.cell, dir, 0);
                }
                G.belts.Tick(dt);
            }

            foreach (var kind in new[] { ConveyorKind.Rolos, ConveyorKind.Roldanas })
            {
                string name = Conveyor.Names[(int)kind];
                // Reta, curva e reta, com a ponta presa.
                Clear();
                items.Clear(); coming.Clear();
                G.build.Kind = kind;
                G.PlaceBelts(Way(C(2, 8), C(8, 8), C(8, 11)), true);
                G.belts.Show(0);
                yield return null;
                var first = B(2, 8);
                int hits = 0, back = 0;
                float worst = 0;
                var was = new Dictionary<PartItem, float>();
                for (int n = 0; n < 6000; n++)
                {
                    if (coming.Count == 0) Send(first, 1, cube);
                    Step();
                    if (n % 10 != 0) continue;
                    hits = Mathf.Max(hits, Touching(items, 0.012f, out float deep));
                    worst = Mathf.Min(worst, deep);
                }
                float[] gaps = Enumerable.Range(1, items.Count - 1).Select(i => (items[i].t.position - items[i - 1].t.position).magnitude).ToArray();
                float side = cube.size.z * PartItem.Scale, reach = 6.5f + Mathf.PI / 4 + 2.5f;
                Check(hits == 0, $"{name}: as peças encostam sem entrarem umas nas outras ({worst:0.000})");
                Check(gaps.Max() < side * 1.75f && gaps.Count(g => g < side + 0.02f) >= items.Count - 5 && items.Count >= Mathf.FloorToInt(reach / side) - 2, $"{name}: cheio, com {items.Count} peças de {side * 100:0} cm encostadas em {reach:0.0} m (folga maior {(gaps.Max() - side) * 100:0} cm, na curva)");
                Check(!first.HasRoom(items[0], first.cell, 1) && coming.Count == 0, $"{name}: cheio, não aceita mais");
                var last = items[items.Count - 1].t.position;
                Check(last.x - side / 2 is > 1.44f and < 2.16f, $"{name}: a última fica toda em cima do tapete, e não sobra lugar para outra ({last.x - side / 2 - 1.5f:0.00} m)");
                var there = items.Select(i => i.t.position).ToArray();
                for (int n = 0; n < 200; n++) Step();
                Check(items.Where((i, k) => i.t.position != there[k]).Count() == 0, $"{name}: cheio, está tudo quieto");

                // Tira-se a ponta a um lado: saem uma a uma, e as de trás avançam.
                G.build.Kind = default;
                G.PlaceBin(C(8, 12), 0);
                B(8, 11).outs = 1 << 0;
                B(8, 11).Rebuild(G.grid);
                G.belts.Runs.Dirty = true;
                int before = G.belts.Count;
                hits = 0;
                for (int n = 0; n < 250; n++) { Step(); items.RemoveAll(i => !G.grid.entities.OfType<Belt>().Any(b => b.on.Exists(r => r.item == i))); if (n % 10 == 0) hits = Mathf.Max(hits, Touching(items, 0.012f, out _)); }
                Check(items.Count < before && hits == 0, $"{name}: aberta a ponta, saem {before - items.Count} em 5 segundos e as outras avançam");
                for (int n = 0; n < 2000; n++) Step();
                Check(G.belts.Count == 0, $"{name}: e esvazia-se (sobram {G.belts.Count})");

                // O que roda: as rodas têm o número e a rotação no material de cada bocado.
                Clear();
                items.Clear(); coming.Clear();
                G.build.Kind = kind;
                G.PlaceBelts(Way(C(2, 8), C(9, 8)), true);
                G.belts.Show(0);
                yield return null;
                var model = G.world.Cast<Transform>().First(t => t.name == "Tapete realista");
                // Onde está cada roda, tirado da malha, e quanto rodou.
                var wheels = new List<(float x, Material m, int slot)>();
                foreach (var f in model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Tela"))
                {
                    var (v, uv, m) = (f.sharedMesh.vertices, f.sharedMesh.uv, f.GetComponent<MeshRenderer>().sharedMaterial);
                    foreach (var g in Enumerable.Range(0, v.Length).GroupBy(i => Mathf.FloorToInt((uv[i].x + 0.5f) / 2))) wheels.Add((f.transform.TransformPoint(v[g.First()]).x, m, g.Key));
                }
                float Turned((float x, Material m, int slot) w) => w.m.GetVector("_Turn" + w.slot / 4)[w.slot % 4];
                int right = 0, wrong = 0, still = 0, ran = 0;
                void Look()
                {
                    var at = wheels.ConvertAll(Turned);
                    var pos = items.ConvertAll(i => i.t.position);
                    Step();
                    G.belts.Show(0.02f);
                    // No passo em que uma entra ainda não se sabe de onde vinha.
                    if (pos.Count != items.Count) return;
                    for (int i = 0; i < wheels.Count; i++)
                    {
                        bool turned = Turned(wheels[i]) != at[i], stuck = false, passing = false;
                        for (int k = 0; k < pos.Count; k++)
                            if (Mathf.Abs(items[k].t.position.x - wheels[i].x) < side / 2 - 0.06f) { if (items[k].t.position == pos[k]) stuck = true; else passing = true; }
                            else if (Mathf.Abs(items[k].t.position.x - wheels[i].x) < side / 2 + 0.06f) goto next;
                        if (turned == (kind == ConveyorKind.Rolos ? !stuck : passing && !stuck)) right++; else wrong++;
                        if (turned) ran++; else still++;
                        next:;
                    }
                }
                Look();
                Check(kind == ConveyorKind.Rolos ? still == 0 : ran == 0, $"{name}: vazio, {(kind == ConveyorKind.Rolos ? "os rolos andam todos" : "nenhuma rodinha roda")}");
                for (int n = 0; n < 1800; n++) { if (coming.Count == 0) Send(B(2, 8), 1, cube); Look(); }
                Check(wheels.Count >= 40 && wrong == 0 && ran > 1000 && still > 1000, $"{name}: por baixo de uma peça parada nada roda, e por baixo de uma a andar roda ({wheels.Count} rolos, {right} vezes certo, {wrong} errado)");

                // Duas faixas: uma cheia, a outra a andar.
                Clear();
                items.Clear(); coming.Clear();
                G.build.Kind = kind;
                G.build.BeltWide = 2;
                SetMoney(50000);
                G.PlaceBelts(Way(C(2, 8), C(9, 8)));
                G.build.BeltWide = 1;
                G.build.Kind = default;
                G.belts.Show(0);
                yield return null;
                var pair = G.grid.entities.OfType<Belt>().Where(b => b.cell.x == 4).OrderBy(b => b.cell.y).ToList();
                if (pair.Count == 2 && pair[0].Queues)
                {
                    foreach (var b in new[] { pair[0], pair[0], pair[0] })
                        for (bool sent = false; !sent;) { sent = Send(b, 1, cube) != null; for (int n = 0; n < 60; n++) Step(); }
                    for (int n = 0; n < 600; n++) Step();
                    var one = items.Select(i => i.t.position).ToArray();
                    var other = Send(pair[1], 1, cube);
                    for (int n = 0; n < 60; n++) Step();
                    var mid = other.t.position;
                    for (int n = 0; n < 30; n++) Step();
                    Check(items.Take(3).Where((i, k) => i.t.position != one[k]).Count() == 0 && other.t.position.x > mid.x + 0.1f, $"{name}: num tapete largo cada faixa junta peças por si");
                }
                else Check(false, $"{name}: o tapete largo de ensaio não se fez ({pair.Count})");
            }

            // Mudar de tipo com a fila cheia, para um lado e para o outro, e apagar a meio.
            Clear();
            items.Clear(); coming.Clear();
            G.build.Kind = ConveyorKind.Rolos;
            G.PlaceBelts(Way(C(2, 8), C(8, 8)), true);
            G.build.Kind = default;
            G.belts.Show(0);
            for (int n = 0; n < 2500; n++) { if (coming.Count == 0) Send(B(2, 8), 1, cube); Step(); }
            int full = G.belts.Count;
            G.ChangeBelts(G.grid.entities.OfType<Belt>().ToList(), ConveyorKind.Atual, null);
            for (int n = 0; n < 300; n++) Step();
            bool kept = G.belts.Count == full && B(4, 8).Halted && !B(2, 8).CanEnter(C(2, 8), 1);
            G.ChangeBelts(G.grid.entities.OfType<Belt>().ToList(), ConveyorKind.Rolos, null);
            for (int n = 0; n < 300; n++) Step();
            Check(kept && G.belts.Count == full && Touching(items, 0.012f, out _) == 0, $"mudar de rolos para tela e outra vez para rolos, cheio, não perde nenhuma das {full}");
            G.ChangeBelts(G.grid.entities.OfType<Belt>().ToList(), ConveyorKind.Atual, null);
            G.PlaceBin(C(9, 8), 0);
            B(8, 8).outs = 1 << 1;
            B(8, 8).Rebuild(G.grid);
            G.belts.Runs.Dirty = true;
            for (int n = 0; n < 4000; n++) Step();
            Check(G.belts.Count == 0, $"mudado para tela com a fila cheia, esvazia-se na mesma (sobram {G.belts.Count})");

            // Tela antes de rolos presos: os rolos enchem primeiro, e só depois para a tela.
            Clear();
            items.Clear(); coming.Clear();
            G.PlaceBelts(Way(C(2, 8), C(5, 8)), true);
            G.build.Kind = ConveyorKind.Rolos;
            G.PlaceBelts(Way(C(6, 8), C(10, 8)), true);
            G.build.Kind = default;
            if (!B(5, 8).HasOut(1)) { B(5, 8).outs = 1 << 1; B(5, 8).Rebuild(G.grid); }
            G.belts.Runs.Dirty = true;
            int stopped = 0, rolls = 0;
            for (int n = 0; n < 4000; n++)
            {
                if (coming.Count == 0) Send(B(2, 8), 1, cube);
                Step();
                if (!B(2, 8).Halted) { stopped = n; rolls = Enumerable.Range(6, 5).Sum(x => B(x, 8).on.Count); }
            }
            Check(B(2, 8).Halted && rolls >= 6 && Touching(items, 0.012f, out _) == 0, $"uma tela antes de rolos presos só para quando os rolos enchem ({rolls} peças neles, passo {stopped})");

            // Peças de comprimentos diferentes.
            Clear();
            items.Clear(); coming.Clear();
            G.build.Kind = ConveyorKind.Rolos;
            G.PlaceBelts(Way(C(2, 8), C(8, 8), C(8, 11)), true);
            G.build.Kind = default;
            G.belts.Show(0);
            int over = 0;
            float most = 0;
            for (int n = 0; n < 5000; n++)
            {
                if (coming.Count == 0) Send(B(2, 8), 1, items.Count % 2 == 0 ? bar : cube);
                Step();
                if (n % 10 == 0) { over = Mathf.Max(over, Touching(items, 0.03f, out float deep)); most = Mathf.Min(most, deep); }
            }
            Check(over == 0 && items.Count > 6, $"tábuas e cubos misturados também encostam sem se atravessarem ({items.Count} peças, {most:0.000})");

            // Uma fila parada não gasta mais os rolos nem as roldanas. Aos outros, sim.
            foreach (var kind in new[] { ConveyorKind.Rolos, ConveyorKind.Roldanas, ConveyorKind.Atual })
            {
                var gained = new float[2];
                int cause = 0;
                foreach (bool open in new[] { true, false })
                {
                    Clear();
                    items.Clear(); coming.Clear();
                    G.build.Kind = kind;
                    G.PlaceBelts(Way(C(2, 8), C(8, 8)), true);
                    G.build.Kind = default;
                    if (open) Drain();
                    G.belts.Show(0);
                    void Feed() { if (G.belts.Count < 40 && B(2, 8).HasRoom(null, C(2, 8), 1)) B(2, 8).Enter(new PartItem(cube, G.world), C(2, 8), 1, 0); }
                    yield return Run(40, null, Feed);
                    float from = B(4, 8).wear;
                    yield return Run(60, null, Feed);
                    gained[open ? 0 : 1] = B(4, 8).wear - from;
                    if (!open) cause = B(4, 8).cause;
                }
                float times = gained[1] / gained[0];
                bool jams = !BeltRules.Queues(kind);
                Check(gained[0] > 0 && Mathf.Abs(times - (jams ? Balance.JamWear : 1)) < 0.1f && ((cause & BeltCare.Jammed) != 0) == jams, $"{Conveyor.Names[(int)kind]}: com a fila parada gasta-se {times:0.00} vezes o normal");
            }
            G.build.Kind = ConveyorKind.Rolos;
            Clear();
            G.PlaceBelts(Way(C(2, 8), C(8, 8)), true);
            G.build.Kind = default;
            G.belts.Tick(0.02f);

            // Avariados param todos.
            foreach (var b in G.grid.entities.OfType<Belt>()) b.broken = 100;
            G.belts.Tick(0.02f);
            Check(!B(2, 8).HasRoom(null, C(2, 8), 1) && B(2, 8).Speed == 0, "avariados não aceitam peças");
            Clear();
        }

        IEnumerator BeltStops()
        {
            G.simSpeed = 0;
            var cube = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            List<Transform> Named(string name) { var l = new List<Transform>(); foreach (Transform t in G.world) if (t.name == name) l.Add(t); return l; }
            // Tudo o que se mexe num modelo: a tela, os rolos e os elos.
            string Pose(Transform t) => string.Join(" ", t.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.transform.localPosition.ToString("F4") + r.transform.localRotation.ToString("F4") + (r.sharedMaterial && r.sharedMaterial.HasProperty("_BaseMap") ? r.sharedMaterial.GetTextureOffset("_BaseMap").ToString("F5") : "")));
            Belt B(int x, int y) => (Belt)G.grid[C(x, y)];

            foreach (var kind in new[] { ConveyorKind.Atual, ConveyorKind.Borracha, ConveyorKind.Laminas, ConveyorKind.Malha, ConveyorKind.Modular })
            {
                string name = Conveyor.Names[(int)kind];
                Clear();
                G.build.Kind = kind;
                G.PlaceBelts(Way(C(2, 8), C(4, 8), C(4, 10)), true);
                G.build.Kind = default;
                G.belts.Show(0);
                yield return null;
                var line = Named("Tapete realista")[0];
                var items = new List<PartItem>();
                string was = Pose(line);
                G.belts.Show(0.02f);
                Check(was != Pose(line), $"{name}: vazio, anda");
                int wrong = 0, ran = 0, stood = 0, slid = 0, apart = 0;
                bool Step(Transform model)
                {
                    var at = items.Select(i => i.t.position).ToArray();
                    string before = Pose(model);
                    G.belts.Tick(0.02f);
                    G.belts.Show(0.02f);
                    int going = items.Where((i, k) => (i.t.position - at[k]).sqrMagnitude > 1e-12f).Count();
                    if (going > 0 && going < items.Count) apart++;
                    bool moved = going > 0, turned = before != Pose(model);
                    if (turned && !moved && items.Count > 0) slid++;
                    if (moved && !turned) wrong++;
                    if (turned) ran++; else stood++;
                    return turned;
                }
                // Três peças espaçadas: quando a primeira chega à ponta sem saída, param as três onde estão.
                for (int k = 0; k < 3; k++)
                {
                    while (!B(2, 8).CanEnter(C(2, 8), 1)) Step(line);
                    // Como as máquinas: guardam o lugar e a peça ainda anda meia célula até ao tapete.
                    var item = new PartItem(cube, G.world);
                    B(2, 8).Reserve(item, C(2, 8));
                    for (float gone = 0; gone < 0.5f; gone += B(2, 8).Speed * 0.02f) Step(line);
                    items.Add(item);
                    B(2, 8).Enter(item, C(2, 8), 1, 0);
                    Step(line);
                }
                for (int n = 0; n < 600; n++) Step(line);
                var there = items.Select(i => i.t.position).ToArray();
                int left = 0;
                for (int n = 0; n < 50; n++) if (Step(line)) left++;
                Check(left == 0 && B(4, 10).inside == items[0], $"{name}: com a da ponta presa, para");
                Check(!B(2, 8).CanEnter(C(2, 8), 1), $"{name}: parado, não recebe mais nenhuma, mesmo com lugar");
                Check(slid == 0 && wrong + apart <= 3 && ran > 50, $"{name}: a tela e as peças andam e param ao mesmo tempo ({ran} passos a andar, {stood} parado, {slid} a escorregar, {wrong + apart} no passo em que chega)");
                // A frente abre: volta a andar, e as peças avançam.
                G.build.Kind = kind;
                G.PlaceBelts(Way(C(4, 10), C(4, 12)), true);
                G.build.Kind = default;
                G.belts.Show(0);
                yield return null;
                line = Named("Tapete realista")[0];
                Check(Step(line) || Step(line) || Step(line), $"{name}: quando a frente abre, volta a andar");
            }

            // Em cadeia: três tapetes de tipos diferentes seguidos, sem saída no fim.
            Clear();
            int x = 2;
            foreach (var kind in new[] { ConveyorKind.Atual, ConveyorKind.Borracha, ConveyorKind.Modular })
            {
                G.build.Kind = kind;
                G.PlaceBelts(Way(C(x, 8), C(x + 3, 8)), true);
                x += 4;
            }
            G.build.Kind = default;
            G.PlaceBelts(Way(C(2, 3), C(6, 3)), true);
            G.ChangeBelts(G.grid.entities.OfType<Belt>().Where(b => b.cell.y == 8 && b.cell.x < 6).ToList(), ConveyorKind.Atual, null);
            foreach (int end in new[] { 5, 9 }) if (!B(end, 8).HasOut(1)) G.PlaceBelts(new[] { C(end, 8), C(end + 1, 8) }, true);
            G.belts.Show(0);
            yield return null;
            var lines = new[] { B(2, 8), B(6, 8), B(10, 8) };
            Check(lines.Select(b => b.line).Distinct().Count() == 3, "três tapetes seguidos, cada um com a sua tela");
            var when = new int[3];
            int put = 0;
            for (int n = 0; n < 6000; n++)
            {
                if (n % 90 == 0 && B(2, 8).CanEnter(C(2, 8), 1)) { B(2, 8).Enter(new PartItem(cube, G.world), C(2, 8), 1, 0); put++; }
                G.belts.Tick(0.02f);
                for (int i = 0; i < 3; i++) if (!lines[i].Halted) when[i] = n;
            }
            Check(when[2] < when[1] && when[1] < when[0] && when[0] < 3000, $"param em cadeia, do fim para o princípio (passos {when[2]}, {when[1]}, {when[0]}, com {put} peças)");
            Check(!B(2, 3).Halted, "outro tapete, vazio e à parte, continua a andar");
            // Abre o fim: um caixote do lixo come as peças, e tudo volta a andar.
            Drain();
            yield return Run(40);
            Check(G.belts.Count == 0 && lines.All(b => !b.Halted), $"com saída no fim, a cadeia volta a andar e esvazia-se (sobram {G.belts.Count})");

            // Uma roda feita de dois tapetes, com peças a circular: não se pode bloquear a si própria.
            Clear();
            G.PlaceBelts(Way(C(4, 4), C(8, 4), C(8, 8), C(4, 8), C(4, 4)), true);
            G.ChangeBelts(G.grid.entities.OfType<Belt>().Where(b => b.cell.x > 6).ToList(), ConveyorKind.Borracha, null);
            G.belts.Show(0);
            yield return null;
            var ring = new List<PartItem>();
            foreach (var (cx, cy) in new[] { (5, 4), (8, 5), (7, 8), (4, 7) }) { var b = B(cx, cy); var item = new PartItem(cube, G.world); ring.Add(item); b.Enter(item, b.cell, b.From, 0); }
            for (int n = 0; n < 5000; n++) G.belts.Tick(0.02f);
            var spots = ring.Select(i => i.t.position).ToArray();
            for (int n = 0; n < 60; n++) G.belts.Tick(0.02f);
            Check(ring.Where((i, k) => (i.t.position - spots[k]).magnitude > 0.1f).Count() == 4, "numa roda de dois tapetes as peças continuam a dar a volta");

            // Num cruzamento com as duas saídas presas.
            Clear();
            G.PlaceBelts(Way(C(2, 8), C(6, 8)), true);
            G.PlaceBelts(Way(C(4, 8), C(4, 6)), true);
            G.belts.Show(0);
            yield return null;
            for (int n = 0; n < 2400; n++)
            {
                if (B(2, 8).CanEnter(C(2, 8), 1)) B(2, 8).Enter(new PartItem(cube, G.world), C(2, 8), 1, 0);
                G.belts.Tick(0.02f);
            }
            var cross = Named("Cruzamento de rolos")[0];
            var all = Named("Tapete realista");
            string crossed = Pose(cross);
            var poses = all.Select(Pose).ToArray();
            G.belts.Show(0.1f);
            Check(B(4, 8).Crossing && B(4, 8).inside != null && crossed == Pose(cross) && all.Where((t, i) => Pose(t) != poses[i]).Count() == 0, "com as duas saídas presas, param o cruzamento e os três tapetes");

            // Um canto com mecanismo, que não faz parte de um tapete inteiro.
            Clear();
            G.PlaceBelts(Way(C(2, 8), C(4, 8), C(4, 10)), true);
            var bend = B(4, 8);
            bend.corner = CornerKind.Prato;
            bend.Rebuild(G.grid);
            G.belts.Runs.Dirty = true;
            G.belts.Show(0);
            yield return null;
            for (int k = 0; k < 6; k++)
            {
                if (B(2, 8).CanEnter(C(2, 8), 1)) B(2, 8).Enter(new PartItem(cube, G.world), C(2, 8), 1, 0);
                for (int n = 0; n < 300; n++) G.belts.Tick(0.02f);
            }
            string Skins() => string.Join(" ", bend.go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.sharedMaterial.HasProperty("_BaseMap")).Select(r => r.sharedMaterial.GetTextureOffset("_BaseMap").ToString("F5")));
            G.belts.Show(0.02f);
            string skins = Skins();
            G.belts.Show(0.1f);
            Check(bend.Device != null && bend.inside != null && skins == Skins(), "um canto com mecanismo, com a peça presa, tem a tela parada");
            Clear();
        }
    }
}
