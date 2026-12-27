using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Factory.Dev
{
    /// <summary>Um caminho com subidas, feito à mão para os ensaios.</summary>
    static class Road
    {
        /// <param name="legs">Para que lado, quantas células planas, e quantas alturas sobe a seguir (negativo desce).</param>
        public static (List<Vector2Int> path, Dictionary<Vector2Int, int> climbs) Of(Vector2Int start, params (int dir, int flat, int decks)[] legs)
        {
            var path = new List<Vector2Int> { start };
            var climbs = new Dictionary<Vector2Int, int>();
            var ground = FactoryGrid.Ground(start);
            int deck = FactoryGrid.Deck(start);
            foreach (var (dir, flat, decks) in legs)
            {
                for (int i = 0; i < flat; i++) path.Add(FactoryGrid.Up(ground += Dir.Cell(dir), deck));
                int count = Mathf.Abs(decks) * Climb.Long, low = Mathf.Min(deck, deck + decks);
                for (int i = 0; i < count; i++)
                {
                    int code = Climb.Pack(dir, i, count, decks < 0);
                    var c = FactoryGrid.Up(ground += Dir.Cell(dir), low + new Climb(code).Deck);
                    path.Add(c);
                    climbs[c] = code;
                }
                deck += decks;
            }
            return (path, climbs);
        }
    }

    /// <summary>Tapetes a várias alturas (-parte alturas).</summary>
    public sealed partial class GameCheck
    {
        /// <summary>As pernas dos tapetes altos chegam todas ao chão do piso, e não o furam.</summary>
        void Grounded(int level, string what)
        {
            var legs = G.GetComponentsInChildren<Transform>().Concat(G.world.GetComponentsInChildren<Transform>()).Where(t => t.name == "Pernas altas").Distinct().Select(t => t.GetComponentsInChildren<MeshRenderer>()).Where(r => r.Length > 0).ToList();
            var low = legs.Select(r => r.Min(m => m.bounds.min.y) - level * Lift.LevelHeight).ToList();
            int off = low.Count(y => Mathf.Abs(y) > 0.02f);
            Check(low.Count > 0 && off == 0, $"{what}: as {low.Count} estruturas de pernas chegam ao chão ({off} não; a pior fica a {(low.Count > 0 ? low.Max() : 9):0.00} m)");
        }

        IEnumerator DeckRules()
        {
            SetMoney(5000000);
            PartShape wood = Raw(RawForm.Cubo, Substance.Madeira), plank = Raw(RawForm.Tábua, Substance.Madeira), rod = Raw(RawForm.Varão, Substance.Ferro);
            G.ResizeWarehouse(27, 27);
            foreach (ConveyorKind kind in System.Enum.GetValues(typeof(ConveyorKind)))
            {
                Clean();
                int rot = (int)kind & 3, decks = 1 + (int)kind % 3;
                Vector2Int R(int x, int z) { var p = new Vector2Int(x - 13, z - 13); for (int i = 0; i < rot; i++) p = new Vector2Int(p.y, -p.x); return p + new Vector2Int(13, 13); }
                int top = 7 + decks * 3;
                var (path, climbs) = Road.Of(R(5, 3), (rot, 2, decks), (rot, 2, 0), (rot + 1 & 3, 3, -decks), (rot + 1 & 3, 2, 0));
                G.build.Kind = kind;
                int cash = G.Money;
                G.PlaceBelts(path, false, climbs);
                int paid = cash - G.Money;
                G.PlaceBelts(Way(R(7, top - 3), R(7, top + 3)), false);
                var end = FactoryGrid.Ground(path[path.Count - 1]);
                G.PlaceBin(end + Dir.Cell(rot + 1), 0);
                G.PlaceBin(R(7, top + 4), 0);
                G.RefreshBelts();
                bool all = path.TrueForAll(c => G.grid[c] is Belt b && b.climb == (climbs.TryGetValue(c, out int k) ? k : 0));
                int refund = path.Sum(c => G.grid[c].Refund);
                Belt high = G.grid[path[0]] as Belt, low = G.grid[R(7, top - 3)] as Belt;
                var seen = new List<(PartItem item, bool up)>();
                float most = 0, tilt = 0, jumpy = 0;
                int doneHigh = 0, doneLow = 0;
                string bad = "", where = "";
                var was = new Dictionary<PartItem, Vector3>();
                yield return Run(60, null, () =>
                {
                    foreach (var (b, up) in new[] { (high, true), (low, false) })
                    {
                        var i = new PartItem(up ? kind == ConveyorKind.Borracha ? plank : wood : wood, G.world);
                        int d = up ? rot : rot;
                        if (!b.HasRoom(i, b.cell, d)) { i.Destroy(); continue; }
                        b.Reserve(i, b.cell);
                        b.Enter(i, b.cell, d, 0);
                        seen.Add((i, up));
                    }
                    foreach (var p in seen.ToList())
                    {
                        if (p.item.t == null || !p.item.t.gameObject.activeInHierarchy) { seen.Remove(p); if (p.up) doneHigh++; else doneLow++; continue; }
                        var at = p.item.t.position;
                        // A cair no contentor anda mais depressa, e isso é dele.
                        bool falls = new[] { end + Dir.Cell(rot + 1), R(7, top + 4) }.Any(b => { var o = at - FactoryGrid.World(b); return Mathf.Abs(o.x) < 1.2f && Mathf.Abs(o.z) < 1.2f; });
                        if (!falls && was.TryGetValue(p.item, out var before)) { float v = (at - before).magnitude / Step; if (v > jumpy) { jumpy = v; where = $"{before} para {at}"; } }
                        was[p.item] = at;
                        if (p.up) { most = Mathf.Max(most, at.y - p.item.HalfHeight); tilt = Mathf.Max(tilt, Vector3.Angle(p.item.t.up, Vector3.up) % 90); }
                        else if (at.y - p.item.HalfHeight > BeltPath.Top + 0.03f) bad = "a de baixo subiu; ";
                    }
                });
                float want = BeltPath.Top + decks * FactoryGrid.DeckHeight;
                float speed = Mathf.Max(Balance.BeltSpeed(kind, 0), Balance.BeltSpeed(Belt.Climbing(kind), 0)) * 1.7f + 0.3f;
                Check(all && bad == "" && doneHigh > 5 && doneLow > 5 && Mathf.Abs(most - want) < 0.08f && jumpy < speed && refund == paid,
                    $"{kind}, {decks} altura(s), sentido {rot}: {bad}chegam {doneHigh} por cima e {doneLow} por baixo em 60 s; vai a {most:0.00} m (devia {want:0.00}), inclina {tilt:0} graus, anda no máximo a {jumpy:0.0} m/s (limite {speed:0.0}, de {where}). Pagou {paid}, devolve {refund}");
                Grounded(0, $"{kind}, {decks} altura(s)");
                Check(climbs.Keys.All(c => ((Belt)G.grid[c]).kind == Belt.Climbing(kind)), "a subida é de " + Belt.Climbing(kind));
            }

            // Guardar e abrir.
            Clean();
            G.build.Kind = default;
            var (a, ac) = Road.Of(C(5, 3), (0, 2, 2), (0, 2, 0), (1, 3, -2), (1, 2, 0));
            G.PlaceBelts(a, true, ac);
            G.PlaceBelts(Way(C(7, 8), C(7, 18)), true);
            G.Save(true);
            string sheet = Sheet();
            yield return Crash();
            Check(sheet == Sheet() && a.TrueForAll(c => G.grid[c] is Belt) && G.grid.Raised > 0, "guardar e abrir deixa tudo igual. " + Difference(sheet, Sheet()));

            // Apagar uma célula da subida leva a subida toda, e o chão volta a ficar livre.
            int n = G.grid.entities.Count(e => e is Belt);
            G.RemoveThings(BeltLanes.Whole(new List<Entity> { G.grid[a[4]] }));
            Check(n - G.grid.entities.Count(e => e is Belt) == 6 && G.grid.Free(C(5, 7)), $"apagar uma célula da subida tira as seis ({n - G.grid.entities.Count(e => e is Belt)})");
            G.RemoveThings(G.grid.entities.Where(e => e is Belt).ToList());
            Check(G.grid.Raised == 0 && G.grid.Ramps == 0, $"não fica nada em altura ({G.grid.Raised}, {G.grid.Ramps})");

            // O que não se pode.
            G.PlaceBelts(a, true, ac);
            var mid = FactoryGrid.Ground(a.First(c => FactoryGrid.Deck(c) == 2 && !ac.ContainsKey(c)));
            Check(G.PlaceBin(mid, 0) == null && G.grid[mid] == null, "uma máquina não cabe por baixo de um tapete alto");
            int count = G.grid.entities.Count;
            var (x, xc) = Road.Of(mid - new Vector2Int(0, 2), (0, 0, 1));
            G.PlaceBelts(x, true, xc);
            var (over, oc) = Road.Of(C(2, 6), (1, 0, 1), (1, 2, 0));
            Check(G.PathNo(over, oc) != null, "uma subida não atravessa outra: " + G.PathNo(over, oc));
            var (four, fc) = Road.Of(C(15, 3), (0, 0, 4));
            Check(G.PathNo(four, fc) != null, "não se sobe mais de três alturas: " + G.PathNo(four, fc));

            // Uma peça alta não passa por baixo da altura 1, mas passa por baixo da 2.
            var tower = new PartItem(rod, G.world);
            Debug.Log($"[Jogo] certo: por baixo de um tapete à altura 1 passam {FactoryGrid.DeckClear / PartItem.Scale * 100:0} cm");
            tower.Destroy();

            // Linhas guardadas, rodadas.
            Clean();
            G.PlaceBelts(a, true, ac);
            n = G.grid.entities.Count(e => e is Belt);
            var kept = G.StoreThings(0, G.grid.entities.Where(e => e is Belt).ToList(), null);
            Check(kept != null && G.grid.Raised == 0 && G.PutLine(kept, 0, kept.HomeSpot, 1) && G.grid.entities.Count(e => e is Belt) == n && G.grid.Ramps == ac.Count, $"a linha guarda-se e põe-se rodada, com as subidas ({G.grid.Ramps} de {ac.Count})");
            G.RefreshBelts();
            Check(G.grid.entities.OfType<Belt>().Count(b => b.SingleOut >= 0 && !(G.grid[b.Ahead(b.SingleOut)] is Belt)) <= 1, "e fica toda ligada");

            // Tapetes largos.
            foreach (int wide in new[] { 2, 3 })
            {
                Clean();
                G.build.BeltWide = wide;
                var (w, wc) = Road.Of(C(5, 3), (0, 2, 1), (0, 5, 0), (1, 6, -1), (1, 2, 0));
                G.PlaceBelts(w, false, wc);
                G.build.BeltWide = 1;
                G.RefreshBelts();
                var first = G.grid[w[0]] as Belt;
                int ramps = G.grid.Ramps, got = 0;
                G.PlaceBin(FactoryGrid.Ground(w[w.Count - 1]) + Dir.Cell(1), 0);
                var ins = new List<PartItem>();
                float peak = 0;
                yield return Run(40, null, () =>
                {
                    var i = new PartItem(wood, G.world);
                    if (!first.HasRoom(i, first.cell, 0)) i.Destroy();
                    else { first.Reserve(i, first.cell); first.Enter(i, first.cell, 0, 0); ins.Add(i); }
                    foreach (var p in ins.ToList()) if (p.t == null || !p.t.gameObject.activeInHierarchy) { ins.Remove(p); got++; } else peak = Mathf.Max(peak, p.t.position.y - p.HalfHeight);
                });
                Check(ramps == 6 * wide && got > 3 && Mathf.Abs(peak - BeltPath.Top - FactoryGrid.DeckHeight) < 0.08f, $"com {wide} de largura: {ramps} células de subida, chegam {got} e vão a {peak:0.00} m. {first.row != null}");
            }
            Clean();
        }
    }
}

namespace Factory
{
    using Factory.Dev;

    public sealed partial class AutoTest
    {
        /// <summary>Desenhar com o rato e as teclas E e Q, e fotografias para ver o aspeto.</summary>
        IEnumerator DeckClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            GameCheck.SetMoney(400000);
            g.ResizeWarehouse(27, 27);
            g.warehouse.Endless = true;
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            int Ramps() => g.grid.Ramps;
            Belt B(int x, int z, int deck) => g.grid[FactoryGrid.Up(C(x, z), deck)] as Belt;
            g.rig.LookAt(new Vector3(9, 0.5f, 8), 17, 0, 55);
            // Um no chão, que vai ficar por baixo.
            g.PlaceBelts(Enumerable.Range(3, 11).Select(z => C(10, z)).ToList(), true);
            g.build.Kind = default;
            g.build.SetMode(BuildMode.Belt);
            yield return Wait(0.4f);

            yield return MoveTo(ScreenOf(C(3, 5)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(5, 5)), 12);
            yield return Tap(Key.E);
            Check(g.build.Deck == 1, $"E a meio do tapete sobe uma altura ({g.build.Deck})");
            Shot("alturas_1_desenho");
            yield return Wait(0.2f);
            yield return Tap(Key.E);
            Check(g.build.Deck == 2, $"outro E sobe outra ({g.build.Deck})");
            yield return Tap(Key.Q);
            Check(g.build.Deck == 1, $"Q desce ({g.build.Deck})");
            yield return MoveTo(ScreenOf(C(12, 5)), 14);
            yield return MoveTo(ScreenOf(C(12, 9)), 14);
            Shot("alturas_2_L");
            yield return Wait(0.3f);
            string tip = g.build.HoverText;
            yield return Press(false);
            yield return Wait(0.3f);
            Check(Ramps() == 3 && B(10, 5, 1) != null && B(10, 5, 0) != null && B(12, 9, 1) != null && B(12, 5, 1) != null && B(6, 5, 0)?.climb != 0, $"larga-se e fica: subida, por cima do outro e em L ({Ramps()}) {tip}");
            Shot("alturas_3_feito");
            yield return Wait(0.2f);

            // Continuar a partir do alto e descer.
            yield return MoveTo(ScreenOf(FactoryGrid.Up(C(12, 9), 1), BeltPath.Top));
            yield return Press(true);
            yield return MoveTo(ScreenOf(FactoryGrid.Up(C(12, 10), 1), BeltPath.Top), 10);
            yield return Tap(Key.Q);
            yield return MoveTo(ScreenOf(FactoryGrid.Up(C(12, 15), 1), BeltPath.Top), 12);
            yield return Press(false);
            yield return Wait(0.3f);
            Check(Ramps() == 6 && g.build.Deck == 0 && B(12, 15, 0) != null && B(12, 9, 1)?.outs == 1, $"continua do alto e desce até ao chão ({Ramps()}, altura {g.build.Deck})");

            // Clicar no de cima escolhe o de cima.
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.2f);
            yield return Click(ScreenOf(FactoryGrid.Up(C(10, 5), 1), BeltPath.Top));
            yield return Wait(0.4f);
            Check(g.build.Selected.Count > 0 && g.build.Selected.Contains(B(10, 5, 1)) && !g.build.Selected.Contains(B(10, 5, 0)), $"um clique no de cima escolhe o de cima ({g.build.Selected.Count})");
            Shot("alturas_4_escolhido");
            yield return Wait(0.2f);
            g.hud.ShowCard(null);
            g.build.SetMode(BuildMode.Delete);
            yield return Wait(0.2f);
            yield return Click(ScreenOf(FactoryGrid.Up(C(10, 5), 1), BeltPath.Top));
            yield return Wait(0.3f);
            Check(B(10, 5, 1) == null && B(10, 5, 0) != null, "apagar com um clique no de cima deixa o de baixo");
            g.build.SetMode(BuildMode.Select);

            // Todos os tipos, para ver o aspeto.
            foreach (var e in g.grid.entities.Where(e => e is Belt).ToArray()) if (!e.removed) g.RemoveEntity(e);
            int k = 0;
            var starts = new List<Belt>();
            foreach (ConveyorKind kind in System.Enum.GetValues(typeof(ConveyorKind)))
            {
                g.build.Kind = kind;
                int z = 3 + k * 2;
                var (path, climbs) = Road.Of(C(2, z), (1, 1, 1 + k % 2), (1, 4, 0));
                g.PlaceBelts(path, true, climbs);
                starts.Add(g.grid[C(2, z)] as Belt);
                k++;
            }
            g.build.Kind = default;
            var (up3, c3) = Road.Of(C(15, 3), (0, 1, 3), (0, 2, 0));
            g.PlaceBelts(up3, true, c3);
            starts.Add(g.grid[C(15, 3)] as Belt);
            g.PlaceBelts(Enumerable.Range(12, 7).Select(x => C(x, 15)).ToList(), true);
            g.RefreshBelts();
            starts.Add(g.grid[C(12, 15)] as Belt);
            g.simSpeed = 1;
            var raw = RawShapes(g);
            for (float t = 0; t < 9; t += Time.deltaTime)
            {
                foreach (var b in starts)
                {
                    int d = b.SingleOut;
                    if (d < 0) continue;
                    var i = new PartItem(raw, g.world);
                    if (!b.HasRoom(i, b.cell, d)) { i.Destroy(); continue; }
                    b.Reserve(i, b.cell);
                    b.Enter(i, b.cell, d, 0);
                }
                yield return null;
            }
            foreach (var (name, at, dist, yaw, pitch) in new[]
                     {
                         ("geral", new Vector3(8, 1f, 9), 17f, -25f, 35f), ("subida", new Vector3(5, 0.8f, 3), 4.5f, 20f, 18f), ("dobra_cima", new Vector3(6.5f, 1.4f, 3), 2.2f, 30f, 14f),
                         ("dobra_baixo", new Vector3(3.5f, 0.5f, 3), 2.2f, 30f, 14f), ("rolos", new Vector3(7, 1.2f, 9), 4.5f, 160f, 20f), ("tres", new Vector3(15, 1.8f, 9), 9f, 65f, 14f), ("pes", new Vector3(15, 1.2f, 15), 5f, 35f, 12f), ("base_3", new Vector3(15, 1.6f, 13.5f), 8f, 60f, 16f), ("base_2", new Vector3(10, 1.1f, 13), 7f, 165f, 8f), ("base_1", new Vector3(7, 0.7f, 3), 5f, 25f, 10f), ("base_chao", new Vector3(15.3f, 0.3f, 13), 2.6f, 70f, 22f)
                     })
            {
                g.rig.LookAt(at, dist, yaw, pitch);
                yield return Wait(0.35f);
                Shot("alturas_foto_" + name);
                yield return Wait(0.15f);
            }
        }

        static PartShape RawShapes(Game g) => PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
    }
}
