using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>O pulmão (-parte pulmao): guarda um só tipo com a linha parada, devolve quando há lugar, e nada se atravessa nem se perde.</summary>
    public sealed partial class GameCheck
    {
        /// <summary>Peças que se tocam agora, nos tapetes e no pulmão. Vazio se nenhuma.</summary>
        static string Touching(BufferRack r)
        {
            var all = new List<(PartItem item, Bounds b)>();
            void Add(PartItem i)
            {
                if (all.Exists(a => a.item == i)) return;
                i.Halves(out float along, out float across);
                bool z = r.rot % 2 == 0;
                all.Add((i, new Bounds(i.t.position, new Vector3(z ? across : along, i.HalfHeight, z ? along : across) * 2 - Vector3.one * 0.004f)));
            }
            foreach (var i in r.Everything()) Add(i);
            foreach (var e in G.grid.entities) if (e is Belt b) foreach (var on in b.on) Add(on.item);
            for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++) if (all[i].b.Intersects(all[j].b)) return $"duas peças tocam-se em {all[i].b.center} e {all[j].b.center} ({r.State}); ";
            return "";
        }

        IEnumerator RackRules()
        {
            Clean();
            SetMoney(5000000);
            G.ResizeWarehouse(34, 34);
            PartShape cube = Raw(RawForm.Cubo, Substance.Madeira);
            PartShape Cut(PartShape s, float y) => Processor.Apply(s, new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) }).main;
            PartShape half = Cut(cube, 0.5f), low = Cut(cube, 0.2f);
            void Line(BufferRack r, bool bin)
            {
                var feed = new List<Vector2Int>();
                for (int i = 5; i >= 1; i--) feed.Add(r.cell - Dir.Cell(r.rot) * i);
                G.PlaceBelts(feed);
                G.PlaceBelts(new List<Vector2Int> { r.OutCell, r.OutCell + Dir.Cell(r.rot) });
                if (bin) G.PlaceBin(r.OutCell + Dir.Cell(r.rot) * 2, 0);
                G.RefreshBelts();
            }
            Belt First(BufferRack r) => (Belt)G.grid[r.cell - Dir.Cell(r.rot) * 5];
            void Wipe() { foreach (var e in G.grid.entities.Where(e => e is Belt || e is Bin || e is BufferRack).ToArray()) G.RemoveEntity(e); }

            // Preço e lugar.
            int money = G.Money;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var one = G.PlaceRack(RackSize.First, C(20, 10), 0);
            long ms = watch.ElapsedMilliseconds;
            Check(one != null && money - G.Money == BufferRack.Price(RackSize.First) && one.cells.Count == 9 && G.grid[C(18, 12)] == one && G.PlaceRack(RackSize.First, C(20, 12), 0) == null, $"custa {money - G.Money} €, ocupa 3 × 3 células e não deixa pôr outro em cima. Montar: {ms} ms");
            G.RemoveEntity(one);
            Check(G.Money == money && G.grid[C(18, 12)] == null, "apagar devolve tudo e liberta o lugar");

            string bad = "";
            for (int rot = 0; rot < 4; rot++)
            {
                var r = G.PlaceRack(RackSize.First, C(17, 17), rot);
                Line(r, false);
                int sent = 0;
                string hit = "";
                void Look()
                {
                    if (sent < 14 && First(r).on.Count == 0) { Give(First(r), First(r).cell, rot, new PartItem(half, G.world)); sent++; }
                    if (hit == "") hit = Touching(r);
                }
                yield return Run(420, () => sent == 14 && !r.Busy && r.Kept > 0 && !First(r).on.Any(), Look);
                yield return Run(12, () => false, Look);
                int kept = r.Kept, here = r.Kept + r.Riding + G.grid.entities.OfType<Belt>().Sum(b => b.on.Count);
                if (kept < 4 || here != sent) bad += $"{rot}: guardou {kept} e há {here} de {sent} ({r.State}; {string.Join(" ", G.grid.entities.OfType<Belt>().Select(b => b.on.Count))}); ";
                // Abre-se a saída: sai tudo.
                var bin = G.PlaceBin(r.OutCell + Dir.Cell(rot) * 2, 0);
                yield return Run(420, () => bin.Gone == sent, Look);
                if (bin.Gone != sent || r.Kept != 0) bad += $"{rot}: saíram {bin.Gone} de {sent}, com {r.Kept} lá dentro ({r.State}); ";
                if (hit != "") bad += $"{rot}: {hit}";
                if (rot == 0) Debug.Log($"[Jogo] certo: guardou {kept} de {r.Room}, e devolveu-as");
                Wipe();
            }
            Check(bad == "", "nos quatro sentidos: com a saída parada guarda, com ela aberta devolve tudo, sem nada se tocar nem se perder. " + bad);

            // O ritmo, com peças sempre à porta.
            bad = "";
            string rate = "";
            foreach (var (size, shape, name) in new[] { (new RackSize(200, 200, 300), low, "200 x 200 x 300, 20 cm"), (new RackSize(200, 200, 300), cube, "200 x 200 x 300, 100 cm"), (new RackSize(300, 300, 300), half, "300 x 300 x 300, 50 cm"), (new RackSize(100, 100, 300), half, "100 x 100 x 300, 50 cm") })
            {
                var r = G.PlaceRack(size, C(17, 17), 0);
                Line(r, true);
                r.Set(RackMode.Guardar);
                string hit = "";
                float from = 0, begun = 0;
                void Look()
                {
                    if (First(r).CanEnter(First(r).cell, 0) && First(r).on.Count == 0) Give(First(r), First(r).cell, 0, new PartItem(shape, G.world));
                    if (hit == "") hit = Touching(r);
                }
                yield return Run(60, () => r.Kept >= 1, Look);
                begun = G.Steps * Game.SimStep;
                int had = r.Kept, goal = Mathf.Min(r.Room, had + 24);
                yield return Run(120, () => r.Kept >= goal, Look);
                from = G.Steps * Game.SimStep - begun;
                float store = (r.Kept - had) / from * 60;
                // Devolver, sem chegar mais nenhuma.
                yield return Run(20, () => r.Riding == 0, () => { if (hit == "") hit = Touching(r); });
                r.Set(RackMode.Devolver);
                int full = r.Kept;
                begun = G.Steps * Game.SimStep;
                yield return Run(150, () => r.Kept == 0, () => { if (hit == "") hit = Touching(r); });
                float give = full / (G.Steps * Game.SimStep - begun) * 60;
                rate += $"{name}: guarda {store:0} e devolve {give:0}; ";
                if (hit != "" || r.Kept != 0 || store < 25 || give < 25) bad += $"{name}: {store:0} por minuto, ficaram {r.Kept}, {hit}{r.State}; ";
                Wipe();
            }
            Check(bad == "", "peças por minuto. " + rate + bad);

            // Só guardar, com três peças a chegar à vez: a do tipo dele, a mesma atravessada, e outra. O ecrã e a luz de cima dizem quanto está cheio.
            bad = "";
            PartShape along = Cut(Processor.QuarterTurn(Raw(RawForm.Barra, Substance.Madeira), 0), 0.4f), across = Processor.QuarterTurn(along, 1);
            if (along.size.x > along.size.z) (along, across) = (across, along);
            for (int rot = 0; rot < 4; rot++)
            {
                var r = G.PlaceRack(new RackSize(100, 100, 210), C(17, 17), rot);
                Line(r, true);
                r.Set(RackMode.Guardar);
                var bin = G.grid.entities.OfType<Bin>().Last();
                int sent = 0, other = 0;
                string hit = "";
                var reads = new List<string>();
                void Look()
                {
                    if (First(r).on.Count == 0 && First(r).CanEnter(First(r).cell, rot))
                    {
                        Give(First(r), First(r).cell, rot, new PartItem(sent % 3 == 2 ? low : sent % 3 == 1 ? across : along, G.world));
                        if (sent++ % 3 == 2) other++;
                    }
                    if (hit == "") hit = Touching(r);
                    string now = $"{r.Reads.percent}% {r.Reads.light}";
                    if (reads.Count == 0 || reads[reads.Count - 1] != now) reads.Add(now);
                }
                yield return Run(400, () => r.Full, Look);
                int went = bin.Gone;
                yield return Run(8, () => false, Look);
                bool single = r.Stock().All(k => k.shape.size.x < k.shape.size.z && Mathf.Abs(k.shape.volume - along.volume) < 1e-4f);
                if (r.Kept < 4 || r.Kept != r.Room || !single || went == 0 || bin.Gone <= went || hit != "" || reads[0] != "0% 0" || reads[reads.Count - 1] != "100% 1" || reads.Exists(s => s.EndsWith("1") && !s.StartsWith("100"))) bad += $"{rot}: {r.Kept} de {r.Room}, um só tipo {single}, seguiram {went} e {bin.Gone}, {string.Join(" ", reads)}, {hit}{r.State}; ";
                if (rot == 0) Debug.Log($"[Jogo] certo: ecrã: {string.Join(", ", reads)}");
                // Vazio, passa a aceitar outro tipo.
                r.Set(RackMode.Devolver);
                yield return Run(200, () => r.Kept == 0 && r.Riding == 0 && !G.grid.entities.OfType<Belt>().Any(b => b.on.Count > 0), () => { if (hit == "") hit = Touching(r); });
                bool empty = r.Kind == null && r.Reads == (0, 0) && bin.Gone == sent;
                r.Set(RackMode.Guardar);
                Give(First(r), First(r).cell, rot, new PartItem(low, G.world));
                yield return Run(20, () => r.Kept == 1);
                if (!empty || r.Kept != 1 || r.Kind != low || hit != "") bad += $"{rot}: ao esvaziar, {bin.Gone} de {sent}, tipo {r.Kind != null}, {r.Reads}, {hit}{r.State}; ";
                Wipe();
            }
            Check(bad == "", "aceita um só tipo, mesmo atravessado, até 100%; o resto segue em frente. Vazio, aceita outro. " + bad);

            // Uma peça de outro tipo com a saída parada, e o vidro quente que arrefece lá dentro.
            {
                var r = G.PlaceRack(RackSize.First, C(17, 17), 0);
                Line(r, false);
                Give(First(r), First(r).cell, 0, new PartItem(Raw(RawForm.Cubo, Substance.Vidro), G.world) { Heat = 600 });
                r.Set(RackMode.Guardar);
                yield return Run(20, () => r.Kept == 1);
                float hot = r.Stock().Single().heat;
                yield return Run(30, () => false);
                float later = r.Stock().Single().heat, should = 20 + (hot - 20) * Mathf.Exp(-30 / Balance.Cooling);
                r.Set(RackMode.Devolver);
                yield return Run(10, () => r.Kept == 0 && r.Everything().Any());
                float after = r.Everything().Single().Heat;
                Check(hot > 300 && Mathf.Abs(later - should) < 2 && after < later + 0.1f && after > later - 20, $"o vidro entra a {hot:0} graus, 30 segundos depois tem {later:0} e sai com {after:0}");
                Wipe();
            }

            // Um pulmão gravado antes, com 150 cm de alto e peças de três tipos misturadas: não se perde nenhuma.
            {
                var d = new FactoryData.RackData { length = 200, width = 200, height = 150, paid = 700, mode = (int)RackMode.Guardar, fit = half.size * PartItem.Scale };
                foreach (var s in new[] { low, half, cube }) d.shapes.Add(ShapeText.Of(s));
                for (int i = 0; i < 9; i++) d.parts.Add(new FactoryData.RackPart { s = i % 3 == 0 ? 0 : i == 4 ? 2 : 1, shelf = i / 4, lane = i % 4, share = 1, heat = 20 });
                d.parts.Add(new FactoryData.RackPart { s = 1, lane = -1, z = 1.2f, share = 1, heat = 20 });
                var r = new BufferRack(d, C(17, 17), 0, G.world);
                G.grid.Add(r);
                Line(r, true);
                var bin = G.grid.entities.OfType<Bin>().Last();
                var order = r.Stock().Select(k => Mathf.RoundToInt(k.shape.size.y * 100)).ToList();
                bool mine = order.Count == 9 && order.Take(4).All(y => y != 50) && order.Skip(4).All(y => y == 50) && r.Riding == 1 && r.size.height == 210 && r.Refund == 700;
                Give(First(r), First(r).cell, 0, new PartItem(half, G.world));
                yield return Run(20, () => r.Kept == 10);
                int had = r.Kept;
                r.Set(RackMode.Devolver);
                string hit = "";
                yield return Run(120, () => bin.Gone == 11, () => { if (hit == "") hit = Touching(r); });
                Check(mine && had == 10 && bin.Gone == 11 && hit == "", $"um pulmão de antes, com três tipos: aceita o que tem mais, os outros saem primeiro ({string.Join(" ", order)}), e saem todas: {bin.Gone} de 11. " + hit);
                Wipe();
            }

            // Mudar de sítio, arrumar a linha e voltar a pôr, guardar e abrir: leva as peças.
            {
                var r = G.PlaceRack(RackSize.First, C(17, 17), 1);
                Line(r, false);
                int sent = 0;
                yield return Run(300, () => r.Kept >= 5, () => { if (First(r).on.Count == 0) { sent++; Give(First(r), First(r).cell, 1, new PartItem(half, G.world)); } });
                yield return Run(60, () => r.Storing);
                string Of(BufferRack k) { var d = k.Data(default); d.rot = 0; return JsonUtility.ToJson(d); }
                string before = Of(r);
                int count = r.Data(default).parts.Count;
                var moved = G.Move(r, C(24, 24), 2) as BufferRack;
                Check(count > 5 && moved != null && Of(moved) == before, $"ao mudar de sítio, a meio de guardar, leva as {count} peças");
                var stored = G.lines.Store(0, new Entity[] { moved });
                Check(stored != null && stored.racks.Count == 1 && stored.Value == moved.Refund && G.lines.Put(stored, 0, new Vector2Int(10, 20), 1), "arruma-se com uma linha e volta a pôr-se");
                r = G.grid.entities.OfType<BufferRack>().Single();
                Check(Of(r) == before, "com as mesmas peças");
                G.Save();
                yield return Crash();
                r = G.grid.entities.OfType<BufferRack>().Single();
                Check(Of(r) == before && r.Kept == count - r.Riding, "ao guardar e abrir a fábrica, também");
                Check(r.Reads == (VaultPanel.Percent(r.Kept, r.Room), 0) && r.Reads.percent > 0, $"e o ecrã diz logo {r.Reads.percent}%, mesmo em pausa");
                Wipe();
            }

            // Mais alto do que o andar.
            {
                G.SetLevels(2);
                var size = new RackSize(200, 100, 450);
                var r = G.PlaceRack(size, C(17, 17), 0);
                Check(r != null && r.cells.Count == 6 + 3 && r.Pierces(1) && Floors.Holes(G.grid, 1).Count == 1 && G.grid[FactoryGrid.On(1, C(16, 18))] == r, "com 450 cm fura o andar de cima e ocupa lá o lugar da estante");
                Check(G.SetLevels(1) && r.cells.Count == 6 && G.grid[FactoryGrid.On(1, C(16, 18))] == null, "sem o andar de cima, fica só com as células dele");
                G.SetLevels(2);
                Check(r.cells.Count == 9 && Floors.Holes(G.grid, 1).Count == 1, "com o andar outra vez, volta a furá-lo");
                G.RemoveEntity(r);
                Check(Floors.Holes(G.grid, 1).Count == 0 && G.grid[FactoryGrid.On(1, C(16, 18))] == null, "apagado, o buraco fecha");
                G.SetLevels(1);
                Check(G.RefuseRack(new RackSize(100, 100, 500), C(17, 17), 0) != null, "com um só andar, 500 cm batia no telhado: " + G.RefuseRack(new RackSize(100, 100, 500), C(17, 17), 0));
            }

            // O maior, cheio de peças pequenas.
            {
                watch.Restart();
                var big = new RackSize(300, 300, 450);
                var r = G.PlaceRack(big, C(17, 17), 1);
                ms = watch.ElapsedMilliseconds;
                var d = r.Data(r.cell);
                d.fit = low.size * PartItem.Scale;
                d.shapes.Add(ShapeText.Of(low));
                for (int i = 0; i < BufferRack.Most; i++) d.parts.Add(new FactoryData.RackPart { share = 1, heat = 20 });
                G.RemoveEntity(r);
                r = new BufferRack(d, C(17, 17), 1, G.world);
                r.Set(RackMode.Guardar);
                G.grid.Add(r);
                watch.Restart();
                for (int i = 0; i < 1000; i++) r.Tick(Game.SimStep);
                double each = watch.Elapsed.TotalMilliseconds / 1000;
                Check(r.Kept == BufferRack.Most && !r.Everything().Any(), $"o maior leva {r.Kept} peças de 20 cm, e não desenha nenhuma. Montar: {ms} ms; andar: {each:0.0000} ms por passo");
                Wipe();
            }
            var sum = Part.Made().Where(p => p.name.StartsWith("Pulmão")).ToList();
            Debug.Log("[Jogo] certo: modelo: " + string.Join("; ", sum.Where(p => p.near > 0).Select(p => $"{p.name} {p.near}/{p.far}")));
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Comprar o pulmão pela barra, escolher as medidas, pousá-lo e escolher o que faz (-parte pulmao).</summary>
        IEnumerator RackClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.simSpeed = 1;
            var b = FactoryGrid.Bounds(0);
            var at = new Vector2Int(b.xMin + 6, b.yMin + 5);
            g.rig.LookAt(FactoryGrid.World(at) + new Vector3(0, 0.6f, 1), 9, 150, 38);
            yield return Wait(0.5f);
            yield return ClickUi("bar-machines");
            yield return Wait(0.3f);
            g.hud.Reach("machine-rack");
            yield return Wait(0.2f);
            Check(Root.Q("machine-rack") != null, "o pulmão está em Máquinas");
            Shot("pulmao_barra");
            yield return ClickUi("machine-rack");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Rack && Seen(Root.Q("rack-length-0")), "um clique pega nele e mostra as medidas");
            yield return ClickUi("rack-width-0");
            yield return ClickUi("rack-height-2");
            yield return Wait(0.3f);
            Check(g.build.RackInHand.width == 100 && g.build.RackInHand.height == 300 && Seen(Root.Q("rack-width-0")) && Root.Q("rack-width-0").ClassListContains("on"), "e as medidas mudam com um clique");
            yield return ClickUi("rack-width-2");
            yield return ClickUi("rack-height-1");
            while (g.build.Rotation != 0) { typeof(BuildController).GetProperty("Rotation").SetValue(g.build, 0); yield return null; }
            yield return MoveTo(g.rig.cam.WorldToScreenPoint(FactoryGrid.World(at)));
            yield return Wait(0.4f);
            Shot("pulmao_na_mao");
            yield return Click(g.rig.cam.WorldToScreenPoint(FactoryGrid.World(at)));
            yield return Wait(0.5f);
            var r = g.grid.entities.OfType<BufferRack>().SingleOrDefault();
            Check(r != null && r.cell == at && g.build.Mode == BuildMode.Select && Seen(Root.Q("rack-mode-0")), "pousado, fica escolhido e mostra o que faz");
            if (r == null) yield break;
            yield return ClickUi("rack-mode-1");
            Check(r.Mode == RackMode.Guardar && Root.Q("rack-mode-1").ClassListContains("on"), "Só guardar");
            var feed = new List<Vector2Int>();
            for (int i = 4; i >= 1; i--) feed.Add(at - Dir.Cell(0) * i);
            g.PlaceBelts(feed);
            g.PlaceBelts(new List<Vector2Int> { r.OutCell, r.OutCell + Dir.Cell(0) });
            g.RefreshBelts();
            var shape = Processor.Apply(PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)), new ToolStep { type = ToolType.Lamina, pos = Vector3.one * 0.5f }).main;
            g.simSpeed = 3;
            float until = Time.unscaledTime + 60;
            var first = (Belt)g.grid[feed[0]];
            while (r.Kept < 7 && Time.unscaledTime < until)
            {
                if (first.on.Count == 0 && first.CanEnter(feed[0], 0)) { var p = new PartItem(shape, g.world); first.Reserve(p, feed[0]); first.Enter(p, feed[0], 0, 0); }
                yield return null;
            }
            Check(r.Kept >= 7, "guarda as que chegam: " + r.Kept);
            Check(r.Reads == (VaultPanel.Percent(r.Kept, r.Room), 0) && r.Reads.percent > 0, $"o ecrã diz {r.Reads.percent}% e a luz de cima está verde");
            g.simSpeed = 1;
            until = Time.unscaledTime + 10;
            while (!r.Storing && Time.unscaledTime < until)
            {
                if (first.on.Count == 0) { var p = new PartItem(shape, g.world); first.Reserve(p, feed[0]); first.Enter(p, feed[0], 0, 0); }
                yield return null;
            }
            Shot("pulmao_escolhido");
            yield return Wait(0.3f);
            g.hud.ShowCard(null);
            g.simSpeed = 1;
            foreach (var (turn, name) in new[] { (-90f, "frente"), (-50f, "entrada"), (60f, "tras") })
            {
                g.rig.LookAt(FactoryGrid.World(at) + new Vector3(-0.7f, 0.9f, 0.7f), 5.2f, turn, 30);
                yield return Wait(0.5f);
                Shot("pulmao_" + name);
                yield return Wait(0.2f);
            }
            // Cheio.
            g.simSpeed = 3;
            until = Time.unscaledTime + 60;
            while (r.Kept < r.Room && Time.unscaledTime < until)
            {
                if (first.on.Count == 0) { var p = new PartItem(shape, g.world); first.Reserve(p, feed[0]); first.Enter(p, feed[0], 0, 0); }
                yield return null;
            }
            g.simSpeed = 1;
            Check(r.Reads == (100, 1), $"cheio, com {r.Kept}, o ecrã diz {r.Reads.percent}% e a luz de cima fica vermelha");
            foreach (var (turn, far, name) in new[] { (-120f, 5.2f, "perto"), (-60f, 13f, "longe") })
            {
                g.rig.LookAt(FactoryGrid.World(at) + new Vector3(-0.7f, 1.2f, 0.7f), far, turn, 30);
                yield return Wait(0.5f);
                Shot("pulmao_cheio_" + name);
                yield return Wait(0.2f);
            }
            g.rig.LookAt(FactoryGrid.World(at) + new Vector3(0, 0.6f, 1), 9, 150, 38);
            yield return Wait(0.5f);
            yield return Click(g.rig.cam.WorldToScreenPoint(FactoryGrid.World(at + new Vector2Int(-1, 1)) + Vector3.up * 1.2f));
            yield return Wait(0.4f);
            Check(Seen(Root.Q("rack-mode-2")), "um clique na caixa volta a escolhê-lo");
        }
    }
}
