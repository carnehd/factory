using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>O mini elevador (-parte minielevador): três alturas, quatro sentidos, peças grandes e pequenas, por cima de tapetes no chão e altos.</summary>
    public sealed partial class GameCheck
    {
        /// <summary>Uma linha para rot com um mini elevador a meio, e por baixo um tapete em cada altura até à dele.</summary>
        static Crossover HopLine(Vector2Int at, int rot, int decks, bool open = true, int under = -1)
        {
            Vector2Int f = Dir.Cell(rot), s = Dir.Cell(rot + 1 & 3);
            for (int k = 0; k <= (under < 0 ? decks - 1 : under); k++)
                G.PlaceBelts(Enumerable.Range(-3, 7).Select(i => FactoryGrid.Up(at + s * i, k)).ToList(), true);
            G.PlaceBin(at + s * 4, 0);
            var x = G.PlaceCross(CrossKind.Elevador, at, rot, decks);
            G.PlaceBelts(Way(at - f * 5, at - f * 2), true);
            G.PlaceBelts(Way(at + f * 2, at + f * 4), true);
            if (open) G.PlaceBin(at + f * 5, 0);
            G.RefreshBelts();
            return x;
        }

        /// <summary>Para o ensaio de fechar e abrir: uma linha por altura, cheias.</summary>
        static void HopLines()
        {
            G.ResizeWarehouse(27, 27);
            for (int k = 1; k <= 3; k++)
            {
                HopLine(C(4 + k * 5, 10), 0, k, k != 2);
                for (int z = 5; z <= 7; z++) Load(k == 2 ? Raw(RawForm.Cubo, Substance.Ferro) : slope, C(4 + k * 5, z), 0);
            }
        }

        IEnumerator HopRules()
        {
            Clean();
            SetMoney(5000000);
            G.ResizeWarehouse(27, 27);
            var mid = C(13, 13);
            PartShape wood = Raw(RawForm.Cubo, Substance.Madeira), iron = Raw(RawForm.Cubo, Substance.Ferro);
            // Três cortes, e fica-se sempre com o bocado mais pequeno.
            var tiny = iron;
            foreach (var (tilt, yaw) in new[] { (0f, 0f), (90f, 0f), (90f, 90f) })
            {
                var cut = Processor.Apply(tiny, new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = Vector3.one * 0.15f });
                tiny = new[] { cut.main, cut.offcut }.Where(p => p != null).OrderBy(p => p.size.x * p.size.y * p.size.z).First();
            }
            Debug.Log($"[Jogo] certo: a peça pequena tem {tiny.size * 100}");

            for (int decks = 1; decks <= 3; decks++)
            {
                string bad = "";
                int passed = 0, below = 0;
                float worst = 9;
                int most = 0;
                for (int rot = 0; rot < 4; rot++)
                {
                    Clean();
                    var x = HopLine(mid, rot, decks);
                    if (x == null) { bad += $"{rot}: não coube: {G.RefuseCross(CrossKind.Elevador, mid, rot, null, decks)}; "; continue; }
                    Vector2Int f = Dir.Cell(rot), s = Dir.Cell(rot + 1 & 3);
                    var over = new List<PartItem>();
                    var under = new List<PartItem>();
                    var was = new Dictionary<PartItem, Vector3>();
                    int n = 0;
                    float leap = 0;
                    void Tick()
                    {
                        void Feed(Vector2Int at, int dir, PartShape shape, List<PartItem> to)
                        {
                            if (!(G.grid[at] is Belt b)) return;
                            var i = new PartItem(shape, G.world);
                            if (!b.HasRoom(i, b.cell, dir)) { i.Destroy(); return; }
                            b.Reserve(i, b.cell);
                            b.Enter(i, b.cell, dir, 0);
                            to.Add(i);
                            n++;
                        }
                        Feed(mid - f * 5, rot, n % 3 == 0 ? tiny : wood, over);
                        for (int k = 0; k < decks; k++) Feed(FactoryGrid.Up(mid - s * 3, k), rot + 1 & 3, iron, under);
                        over.RemoveAll(i => i.t == null || !i.t.gameObject.activeInHierarchy);
                        under.RemoveAll(i => i.t == null || !i.t.gameObject.activeInHierarchy);
                        most = Mathf.Max(most, x.Riding.Count());
                        foreach (var i in over)
                        {
                            Vector3 p = i.t.position, off = p - FactoryGrid.World(mid);
                            if (Mathf.Abs(Vector3.Dot(off, Dir.World(rot + 1))) > 0.02f && bad.Length < 300) bad += $"{rot}: saiu da linha; ";
                            if (was.TryGetValue(i, out var q)) leap = Mathf.Max(leap, (p - q).magnitude);
                            was[i] = p;
                            // No tapete da entrada elas encostam-se: só conta de onde ele as recebe até onde as entrega.
                            if (Mathf.Abs(Vector3.Dot(off, Dir.World(rot))) > 1.7f) continue;
                            i.Halves(out float a, out float c);
                            foreach (var o in over.Concat(under))
                            {
                                if (o == i) continue;
                                Vector3 d = o.t.position - p;
                                if (Mathf.Abs(d.x) > 1.2f || Mathf.Abs(d.z) > 1.2f) continue;
                                o.Halves(out float oa, out float oc);
                                bool same = over.Contains(o);
                                float along = Mathf.Abs(Vector3.Dot(d, Dir.World(rot))) - a - (same ? oa : oc), across = Mathf.Abs(Vector3.Dot(d, Dir.World(rot + 1))) - c - (same ? oc : oa), up = Mathf.Abs(d.y) - i.HalfHeight - o.HalfHeight;
                                float free = Mathf.Max(along, across, up);
                                worst = Mathf.Min(worst, free);
                                if (free < 0.003f && bad.Length < 300) bad += $"{rot}: tocam-se {free:0.000} em {off}; ";
                            }
                        }
                    }
                    yield return Run(15, null, Tick);
                    int made = x.Made, sunk = (G.grid[mid + s * 4] as Bin).Gone;
                    yield return Run(30, null, Tick);
                    passed += x.Made - made;
                    below += (G.grid[mid + s * 4] as Bin).Gone - sunk;
                    if (x.Made - made < 4) bad += $"{rot}: só passaram {x.Made - made}; ";
                    if (leap > 0.05f) bad += $"{rot}: deu um salto de {leap:0.00} m; ";
                    if (x.Made > 0 && (G.grid[mid + f * 5] as Bin).Gone < x.Made - 4) bad += $"{rot}: perderam-se peças; ";
                }
                Check(bad == "" && most >= 2, $"altura {decks}: nos quatro sentidos passam {passed * 60 / 120} por minuto por cima e {below * 60 / 120} por baixo; leva até {most} de cada vez; a folga mais pequena é {worst / 0.6f * 100:0.0} cm. {bad}");
            }

            // Saída tapada, desligar, apagar com peças lá dentro.
            Clean();
            var stop = HopLine(mid, 0, 1, false);
            for (int z = 8; z <= 11; z++) Load(iron, C(13, z), 0);
            yield return Run(10);
            for (int z = 8; z <= 11; z++) Load(iron, C(13, z), 0);
            yield return Run(30);
            for (int z = 8; z <= 11; z++) Load(iron, C(13, z), 0);
            yield return Run(30);
            Check(stop.Blocked && stop.Riding.Count() == 3 && G.hud.WalkState(stop) == "Saída tapada", $"com a saída tapada, para com 3 peças lá dentro ({stop.Riding.Count()}, {G.hud.WalkState(stop)})");
            var held = stop.Riding.Select(i => i.t.position).ToList();
            G.PlaceBin(mid + Vector2Int.up * 5, 0);
            G.RefreshBelts();
            G.SwitchThings(new Entity[] { stop }, false);
            yield return Run(5);
            Check(stop.Riding.Count() == 3 && stop.Riding.Select(i => i.t.position).SequenceEqual(held), "desligado, fica tudo parado");
            G.SwitchThings(new Entity[] { stop }, true);
            int had = stop.Made;
            yield return Run(25);
            Check(stop.Made >= had + 3 && !stop.Blocked, $"e ligado, despacha-as ({stop.Made - had})");

            // Mudar a altura com peças a meio: não se perde nenhuma, e paga-se a diferença.
            for (int z = 8; z <= 11; z++) Load(iron, C(13, z), 0);
            yield return Run(6);
            int inside = stop.Riding.Count(), cash = G.Money, id = stop.id, made0 = stop.Made;
            int to2 = G.NextHop(stop);
            var taller = G.SetHop(stop, to2);
            Check(to2 == 2 && taller != null && taller.id == id && taller.decks == 2 && taller.Riding.Count() == inside && inside > 0 && cash - G.Money == Balance.HopDeck && taller.Made == made0, $"passa para a altura 2 com {inside} peças a meio, por {cash - G.Money} €");
            yield return Run(25);
            Check(taller.Made > made0 && taller.Riding.Count() == 0, "e elas saem pelo outro lado");
            cash = G.Money;
            var lower = G.SetHop(taller, 1);
            Check(lower != null && G.Money - cash == Balance.HopDeck && lower.Refund == Crossover.Price(CrossKind.Elevador), "voltar a baixar devolve-a");

            // Onde não cabe.
            Clean();
            G.ResizeWarehouse(27, 27);
            G.PlaceBelts(Way(mid - Vector2Int.right * 3, mid + Vector2Int.right * 3), true);
            G.PlaceBelts(Enumerable.Range(-3, 7).Select(i => FactoryGrid.Up(mid + Vector2Int.right * i, 1)).ToList(), true);
            Check(G.RefuseCross(CrossKind.Elevador, mid, 0, null, 1) != null && G.RefuseCross(CrossKind.Elevador, mid, 0, null, 2) == null && G.HopNeeds(mid) == 2, "por cima de um tapete à altura 1, só a partir da 2: " + G.RefuseCross(CrossKind.Elevador, mid, 0, null, 1));
            Check(G.RefuseCross(CrossKind.Elevador, mid, 1, null, 2) != null, "ao longo do tapete não cabe: " + G.RefuseCross(CrossKind.Elevador, mid, 1, null, 2));
            var high = G.PlaceCross(CrossKind.Elevador, mid, 0, 2);
            Check(high != null && G.NextHop(high) == 3 && G.RefuseCross(CrossKind.Elevador, mid, 0, high, 1) != null, "e a altura dele não desce até ao tapete");
            Check(G.grid.HighNo(FactoryGrid.Up(mid, 2)) != null && G.grid.HighNo(FactoryGrid.Up(mid, 3)) != null, "à altura dele, ou por cima, não passa outro tapete: " + G.grid.HighNo(FactoryGrid.Up(mid, 2)));
            Check(G.PlaceBin(mid + Vector2Int.up, 0) == null && !G.CanPlace(mid, 0, null), "nem se põe lá mais nada");
            // Mudar de sítio, copiar com a linha e apagar.
            cash = G.Money;
            var moved = G.Move(high, C(20, 20), 1) as Crossover;
            Check(moved != null && moved.decks == 2 && G.Money == cash && G.grid.Over(mid) == null && G.grid.Over(C(20, 20)) == moved, "muda de sítio com a mesma altura, grátis");
            G.RemoveEntity(moved);
            Check(G.Money - cash == Crossover.Price(CrossKind.Elevador, 2) && G.grid.Over(C(20, 20)) == null && G.grid[C(20, 21)] == null, "apagar devolve o preço");
            G.PlaceBelts(Enumerable.Range(-2, 5).Select(i => FactoryGrid.Up(C(20, 20) + Vector2Int.right * i, 2)).ToList(), true);
            Check(G.grid[FactoryGrid.Up(C(20, 20), 2)] is Belt, "e deixa passar tapetes altos onde ele estava");

            // O botão num cruzamento, nos quatro sentidos.
            string knots = "";
            for (int d = 0; d < 4; d++)
                foreach (int e in new[] { d + 1 & 3, d + 3 & 3 })
                {
                    Clean();
                    Vector2Int f = Dir.Cell(d), s = Dir.Cell(e);
                    G.PlaceBelts(Way(mid - f * 4, mid + f * 3), true);
                    G.PlaceBelts(Way(mid - s * 4, mid), true);
                    G.PlaceBelts(Way(mid + s, mid + s * 3), true);
                    G.PlaceBin(mid + f * 4, 0);
                    G.PlaceBin(mid + s * 4, 0);
                    G.RefreshBelts();
                    var x = G.HopOver(mid);
                    if (x == null) { knots += $"{d}/{e}: não coube; "; continue; }
                    int low = x.rot == d ? e : d;
                    if (x.rot != d && x.rot != e) knots += $"{d}/{e}: virou-se para {x.rot}; ";
                    Load(wood, mid - Dir.Cell(x.rot) * 4, x.rot);
                    Load(iron, mid - Dir.Cell(low) * 4, low);
                    for (int w = 0; w < 40 && ((G.grid[mid + Dir.Cell(x.rot) * 4] as Bin).Gone < 1 || (G.grid[mid + Dir.Cell(low) * 4] as Bin).Gone < 1); w++) yield return Run(1);
                    int a = (G.grid[mid + Dir.Cell(x.rot) * 4] as Bin).Gone, b = (G.grid[mid + Dir.Cell(low) * 4] as Bin).Gone;
                    if (a != 1 || b != 1 || x.Made != 1) knots += $"{d}/{e}: chegaram {a} e {b}, {string.Join(" ", G.grid.entities.SelectMany(q => q.Pieces).Select(q => q.t.position - FactoryGrid.World(mid)))}; ";
                }
            Check(knots == "", "o botão «Mini elevador» de um cruzamento põe-no virado para uma das linhas, e as duas seguem em frente. " + knots);

            // O que não cabe nas mesas.
            Clean();
            var plank = Raw(RawForm.Tábua, Substance.Madeira);
            var big = Joint.Make(wood, plank, new ToolStep { type = ToolType.Junta, fixing = Fixing.Cola, face = JointFace.Topo }).main;
            var stack = Joint.Make(big, wood, new ToolStep { type = ToolType.Junta, fixing = Fixing.Cola, face = JointFace.Topo }).main;
            var full = HopLine(mid, 0, 1);
            Load(stack, C(13, 9), 0);
            for (int w = 0; w < 30 && full.Refusing == null; w++) yield return Run(1);
            Check(full.Made == 0 && full.Riding.Count() == 0 && G.hud.WalkState(full) == "A peça não cabe", "uma pilha alta demais fica à porta: " + full.Refusing);
            Clean();
            string sizes = "";
            foreach (RawForm form in Enum.GetValues(typeof(RawForm)))
            {
                var i = new PartItem(Raw(form, Substance.Madeira), G.world);
                i.Halves(out float along, out float across);
                sizes += $"{form} {along * 2 / 0.6f * 100:0}×{across * 2 / 0.6f * 100:0}×{i.HalfHeight * 2 / 0.6f * 100:0} {(full.Takes(i) ? "sim" : "NÃO")}, ";
                i.Destroy();
            }
            Debug.Log("[Jogo] certo: leva " + sizes);

            // Guardar a linha e pô-la noutro lado, rodada.
            HopLine(C(9, 9), 0, 2);
            cash = G.Money;
            var kept = G.StoreThings(0, G.grid.entities.Where(e => Lines.Keeps(e) && !(e is Delivery)).ToList(), null);
            var again = JsonUtility.FromJson<StoredLine>(JsonUtility.ToJson(kept));
            bool put = again.crosses[0].decks == 2 && G.PutLine(kept, 0, kept.HomeSpot + new Vector2Int(3, 3), 1);
            var copy = G.grid.entities.OfType<Crossover>().SingleOrDefault();
            Check(put && copy != null && copy.decks == 2 && copy.rot == 1 && G.Money == cash && G.grid[copy.cell] is Belt && G.grid[FactoryGrid.Up(copy.cell, 1)] is Belt, $"guarda-se com a linha e volta a pôr-se rodado, com os tapetes de baixo ({copy?.decks}, {G.Money - cash})");
            if (copy != null)
            {
                Load(tiny, copy.cell - Dir.Cell(1) * 5, 1);
                for (int w = 0; w < 40 && copy.Made < 1; w++) yield return Run(1);
                Check(copy.Made == 1, "e trabalha");
            }
            Clean();

            // Gravar e abrir.
            HopLines();
            string Tell() => JsonUtility.ToJson(new FactoryData { crosses = FactoryData.From(G).crosses, belts = FactoryData.From(G).belts });
            string sheet = Tell();
            G.Save();
            yield return Crash();
            Check(Tell() == sheet && G.grid.entities.OfType<Crossover>().Select(x => x.decks).OrderBy(k => k).SequenceEqual(new[] { 1, 2, 3 }), "volta a abrir igual, com as três alturas");
            foreach (var (name, near, far) in Part.Made()) if (name.Contains("mini elevador")) Debug.Log($"[Jogo] certo: {name}: {near} triângulos perto, {far} longe");
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>O mini elevador com o rato, e as imagens dele (-parte minielevador).</summary>
        IEnumerator HopClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.warehouse.Endless = true;
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.build.Kind = ConveyorKind.Modular;
            g.PlaceBelts(Enumerable.Range(3, 9).Select(x => C(x, 6)).ToList(), true);
            g.PlaceBin(C(12, 6), 0);
            g.PlaceBelts(Enumerable.Range(2, 3).Select(z => C(7, z)).ToList(), true);
            g.PlaceBelts(Enumerable.Range(8, 3).Select(z => C(7, z)).ToList(), true);
            g.PlaceBin(C(7, 11), 0);
            g.rig.LookAt(new Vector3(7, 0.6f, 6), 11, 20, 45);
            yield return Wait(0.6f);
            yield return ClickUi("bar-belts");
            yield return ClickUi("belt-tab-2");
            yield return Wait(0.3f);
            Shot("faixa");
            yield return Wait(0.2f);
            var card = Root.Q("cross-hop");
            Check(Seen(card) && card.worldBound.xMax < Root.worldBound.xMax, "o mini elevador vê-se na faixa dos tapetes, sem a correr para o lado");
            yield return ClickUi("cross-hop");
            Check(g.build.Mode == BuildMode.Cross && g.build.HopNow == 1, "e fica na mão");
            yield return MoveTo(ScreenOf(C(7, 6)));
            yield return Wait(0.4f);
            Shot("na_mao");
            yield return Wait(0.2f);
            yield return Tap(Key.E);
            yield return Wait(0.2f);
            Check(g.build.HopNow == 2, $"E sobe-o ({g.build.HopNow})");
            yield return MoveTo(ScreenOf(C(7, 6)));
            yield return Wait(0.3f);
            Shot("na_mao_2");
            yield return Wait(0.2f);
            yield return Tap(Key.Q);
            yield return Wait(0.2f);
            Check(g.build.HopNow == 1, "e Q desce-o");
            yield return Click(ScreenOf(C(7, 6)));
            var x = g.grid.Over(C(7, 6));
            Check(x is { Hops: true, decks: 1 } && g.grid[C(7, 6)] is Belt, "um clique põe-no por cima do tapete");
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.3f);
            if (x == null) yield break;
            PartShape cube = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)), iron = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Ferro));
            float fed = 0;
            void Feed()
            {
                if (Time.time - fed < 0.2f) return;
                fed = Time.time;
                foreach (var (at, dir, s) in new[] { (C(7, 2), 0, cube), (C(3, 6), 1, iron) })
                    if (g.grid[at] is Belt b) { var i = new PartItem(s, g.world); if (b.HasRoom(i, at, dir)) { b.Reserve(i, at); b.Enter(i, at, dir, 0); } else i.Destroy(); }
            }
            IEnumerator For(float secs) { for (float t = Time.time + secs; Time.time < t;) { Feed(); yield return null; } }
            g.simSpeed = 1;
            yield return For(9);
            float slid = x.Slid;
            yield return For(3);
            Check(x.Made > 0 && Mathf.Abs(x.Slid - slid) > 0.01f, $"passam peças ({x.Made}) e a tela anda");
            foreach (var (name, dist, yaw, pitch, wait) in new[] { ("a", 5.2f, 48f, 32f, 0.4f), ("b", 5.2f, 128f, 28f, 0.7f), ("c", 3.6f, 62f, 20f, 0.6f), ("d", 3.2f, 100f, 12f, 0.8f), ("e", 3.6f, 230f, 24f, 0.8f) })
            {
                g.rig.LookAt(new Vector3(7, 0.85f, 6), dist, yaw, pitch);
                yield return For(wait);
                Shot("anda_" + name);
                yield return For(0.2f);
            }
            g.rig.LookAt(new Vector3(7, 0.6f, 6), 9, 30, 42);
            yield return For(0.4f);
            g.hud.ShowCard(x);
            yield return Wait(0.5f);
            Shot("cartao");
            yield return Wait(0.2f);
            yield return ClickUi("card-height");
            yield return Wait(0.5f);
            x = g.grid.Over(C(7, 6));
            Check(x is { decks: 2 }, "o botão da altura passa-o à altura 2");
            Shot("altura_2");
            yield return Wait(0.2f);
            // Um tapete alto por baixo dele.
            g.hud.ShowCard(null);
            g.build.Kind = ConveyorKind.Borracha;
            g.PlaceBelts(Enumerable.Range(3, 9).Select(i => FactoryGrid.Up(C(i, 6), 1)).ToList(), true);
            Check(g.grid[FactoryGrid.Up(C(7, 6), 1)] is Belt, "passa um tapete alto entre ele e o do chão");
            g.RefreshBelts();
            g.rig.LookAt(new Vector3(7.5f, 0.4f, 5.6f), 2.4f, 130, 22);
            yield return For(1);
            Shot("pes");
            yield return For(0.2f);
            foreach (var (name, yaw) in new[] { ("alto_a", 48f), ("alto_b", 130f) })
            {
                g.rig.LookAt(new Vector3(7, 1.4f, 6), 6.2f, yaw, 24);
                yield return For(1.2f);
                Shot(name);
                yield return For(0.2f);
            }
            g.RemoveEntity(x);
            // O botão num cruzamento.
            foreach (var e in g.grid.entities.Where(e => e is Belt or Factory.Bin).ToArray()) if (!e.removed) g.RemoveEntity(e);
            g.PlaceBelts(Enumerable.Range(2, 11).Select(i => C(i, 6)).ToList(), true);
            g.PlaceBelts(Enumerable.Range(3, 4).Select(i => C(7, i)).ToList(), true);
            g.PlaceBelts(Enumerable.Range(7, 3).Select(i => C(7, i)).ToList(), true);
            g.RefreshBelts();
            g.rig.LookAt(new Vector3(7, 0.5f, 6), 9, 20, 45);
            yield return Wait(0.6f);
            yield return Click(ScreenOf(C(7, 6)));
            yield return Wait(0.4f);
            Shot("botao");
            yield return Wait(0.2f);
            yield return ClickUi("card-hop");
            yield return Wait(0.5f);
            Shot("botao_posto");
            yield return Wait(0.2f);
            Check(g.grid.Over(C(7, 6)) is { Hops: true }, "um clique no cruzamento e no botão põe-no lá");
            g.hud.ShowCard(null);
        }
    }
}
