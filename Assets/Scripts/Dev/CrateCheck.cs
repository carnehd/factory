using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>A embalagem (-parte caixote): a caixa parada, os dois braços, a palete e a empilhadora, com caixas de vários tamanhos.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator CrateRules()
        {
            Clean();
            G.ResizeWarehouse(30, 30);
            SetMoney(500000);
            var known = G.orders.Known.ToList();
            foreach (var s in new[] { BoxSize.Small, BoxSize.Middle, BoxSize.Large })
            {
                var fits = known.Where(o => Packing.Fit(s, new PartItem(o.target, G.world), out _) > 0).ToList();
                Debug.Log($"[Jogo] caixa de {s}, {s.OnPallet} por palete: cabem {fits.Count} dos {known.Count} pedidos");
            }
            ToolStep Half(float tilt, float yaw) => new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw };
            PartShape Do(PartShape s, params ToolStep[] steps) { foreach (var t in steps) s = Processor.Apply(s, t).main; return s; }
            PartShape cube = PartShape.Raw(RawForm.Cubo), half = Do(cube, Half(0, 0)), across = Do(cube, Half(90, 90), Half(90, 90)), eighth = Do(half, Half(90, 0), Half(90, 90)), tiny = Do(eighth, Half(0, 0), Half(90, 0), Half(90, 90));
            void Give(Entity to, Vector2Int c, int dir, PartItem p) { to.Reserve(p, c); to.Enter(p, c, dir, 0); }
            Check(Packing.Fit(BoxSize.Large, new PartItem(cube, G.world), out _) == 1 && Packing.Fit(BoxSize.Large, new PartItem(half, G.world), out _) == 2, "a maior leva um cubo inteiro, ou dois meios um em cima do outro");
            for (int w = 30; w <= 110; w += 10) for (int d = 30; d <= 110; d += 40) { var z = new BoxSize(w, d, 140 - w); if (BoxSize.Of(z.Code) != z || z.OnPallet < 1 || z.OnPallet > 24) Check(false, $"a caixa {z} guarda-se mal"); }

            foreach (var (rot, size, shape, name) in new[]
            {
                (0, BoxSize.Large, cube, "cubo inteiro"), (1, BoxSize.Large, across, "fatia atravessada"), (2, BoxSize.Middle, eighth, "oitavo de cubo"), (3, BoxSize.Small, tiny, "peça pequena"),
                (0, BoxSize.Large, tiny, "peça pequena na caixa maior"), (1, new BoxSize(110, 60, 110), across, "fatia numa caixa comprida"), (2, new BoxSize(30, 30, 30), tiny, "a caixa mais pequena")
            })
            {
                Clean();
                Vector2Int d = Dir.Cell(rot), at = C(15, 15);
                G.PlaceBelts(Way(at - d * 4, at - d).ToList(), true);
                int money = G.Money;
                var p = (Packing)G.PlaceGear(GearKind.EmbalarGrande, at, rot);
                Check(p != null && p.cells.Count == 6 && money - G.Money == 450, $"{name}: posta, virada para {rot}");
                if (p == null) continue;
                p.Resize(size);
                p.SetPer(shape == tiny && size == BoxSize.Large ? 1 : Mathf.Min(4, p.Per));
                G.RefreshBelts();
                int most = 0, n = p.Per;
                string wrong = null;
                bool big = PackBody.Big(size);
                float reach = big ? RealCrate.Wide + RealCrate.WideEdge : RealCrate.Near + RealCrate.NearEdge;
                Vector3? still = null;
                Vector3 on = Dir.World(rot), side = Dir.World(rot + 1);
                var from = (Belt)G.grid[at - d * 4];
                yield return Run(230, () => p.Earned > 0, () =>
                {
                    if (from.HasRoom(null, from.cell, rot)) Give(from, from.cell, rot, new PartItem(shape, G.world));
                    most = Mathf.Max(most, p.Stacked);
                    foreach (var i in p.Pieces) if (float.IsNaN(i.t.position.x) || i.t.position.y < 0.4f || i.t.position.y + i.HalfHeight > RealCrate.High + 0.01f) wrong ??= "altura " + i.t.position;
                    // A caixa não sai do sítio enquanto se enche.
                    if (p.Filling is Vector3 f) { if (still is Vector3 was && (was - f).magnitude > 0.0001f) wrong ??= "a caixa andou " + (was - f).magnitude; still = f; } else still = null;
                    if (still is Vector3 box && p.Cups.y < BeltPath.Top + p.Now.H)
                    {
                        // Lá em baixo, as ventosas ficam dentro da caixa.
                        var c = p.Cups - box;
                        float a = Mathf.Abs(Vector3.Dot(c, side)) + reach - p.Now.W / 2, b = Mathf.Abs(Vector3.Dot(c, on)) + reach - p.Now.D / 2;
                        if (Vector3.Dot(c, on) > -p.Now.D / 2 - 0.1f && Mathf.Max(a, b) > 0) wrong ??= $"ventosas contra a parede, {a} {b}";
                    }
                    if (p.Lifted is Transform l)
                        foreach (var o in p.OnPallet)
                        {
                            var g = l.position - o.position;
                            if (Mathf.Abs(Vector3.Dot(g, side)) < p.Now.W - 0.001f && Mathf.Abs(Vector3.Dot(g, on)) < p.Now.D - 0.001f && Mathf.Abs(g.y) < p.Now.H - 0.001f) wrong ??= "uma caixa bate noutra da palete " + g;
                        }
                    foreach (var o in p.OnPallet) if (Mathf.Abs(Vector3.Dot(o.position - p.LoadWorld, side)) + p.Now.W / 2 > RealCrate.PalletSide / 2 + 0.02f) wrong ??= "fora da palete";
                });
                Check(p.Earned > 0 && most == n && wrong == null, $"{name}, caixa de {size}: {p.Room} por caixa, {most} de {n} na palete, rendeu {p.Earned} € ({wrong})");
            }
            {
                // Quantas por minuto.
                Clean();
                G.PlaceBelts(Way(C(15, 11), C(15, 14)).ToList(), true);
                var p = (Packing)G.PlaceGear(GearKind.EmbalarGrande, C(15, 15), 0);
                G.RefreshBelts();
                var from = (Belt)G.grid[C(15, 11)];
                yield return Run(120, () => false, () => { if (from.HasRoom(null, from.cell, 0)) Give(from, from.cell, 0, new PartItem(cube, G.world)); });
                Debug.Log($"[Jogo] em dois minutos fecha {p.Boxes} caixas de um cubo, com {G.warehouse.trucks.Count} empilhadoras");
                Check(p.Boxes >= 6, $"fecha {p.Boxes} caixas em dois minutos");
                string sheet = Sheet();
                var was = p.Packed;
                G.Save();
                yield return Crash();
                p = (Packing)G.grid[C(15, 15)];
                Check(Difference(sheet, Sheet()) == "igual" && p.Packed.ready + p.Packed.away == was.ready + was.away, $"guardar e abrir: {Difference(sheet, Sheet())}");
                p.Resize(new BoxSize(50, 40, 30));
                p.SetPer(3);
                var moved = G.Move(p, C(20, 20), 1) as Packing;
                Check(moved != null && moved.cells.Count == 6 && moved.Size == new BoxSize(50, 40, 30) && moved.Per == 3, "muda de sítio com as medidas dela");
                int before = G.Money;
                G.RemoveEntity(moved);
                Check(G.Money - before >= 450, $"apagada, devolve {G.Money - before} €");
            }
            {
                // Nada por cima: nem andar, nem tapete alto, nem tubo.
                Clean();
                var p = G.PlaceGear(GearKind.EmbalarGrande, C(15, 15), 0);
                Check(G.grid.HighNo(FactoryGrid.Up(C(15, 15), 1)) != null, "por cima não passa um tapete alto");
                Check(!G.BuySpace(1, new RectInt(12, 12, 8, 8)) && FactoryGrid.Levels == 1, "com ela por baixo não se compra lá o andar");
                Check(G.PlaceGear(GearKind.EmbalarGrande, C(29, 15), 0) == null, "fora do armazém não fica");
                G.RemoveEntity(p);
                Check(G.SetLevels(2) && G.RefuseGear(GearKind.EmbalarGrande, C(15, 15), 0) is string no && no.Contains("andar"), "debaixo de um andar não fica");
                Check(G.RefuseGear(GearKind.EmbalarGrande, FactoryGrid.On(1, C(15, 15)), 0) != null, "e no andar de cima também não");
                G.SetLevels(1);
            }
        }
    }
}

namespace Factory
{
    /// <summary>A embalagem com o rato (-autotest caixote): pôr pela lista, escolher o tamanho da caixa no menu, e ver a palete a sair.</summary>
    public sealed partial class AutoTest
    {
        IEnumerator CrateClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            Vector2Int P(int x, int z) => new Vector2Int(x, z);
            string Says(string id) => string.Join(" ", Root.Q(id)?.Query<Label>().ToList().Select(l => l.text) ?? new string[0]);
            g.PlaceBelts(Enumerable.Range(4, 5).Select(x => P(x, 12)).ToList(), true);
            g.RefreshBelts();
            g.rig.LookAt(new Vector3(9.5f, 0.6f, 12), 9, 20, 50);
            yield return Wait(1);
            g.hud.Reach("machine-packing");
            yield return Wait(0.8f);
            Check(Root.Q("machine-crate") == null, "só há uma embalagem na lista");
            Shot("lista");
            yield return Wait(0.2f);
            yield return ClickUi("machine-packing");
            yield return Wait(0.3f);
            for (int i = 0; i < 4 && g.build.Rotation != 1; i++) { yield return Tap(Key.R); yield return Wait(0.15f); }
            yield return MoveTo(ScreenOf(P(9, 12), 0));
            yield return Wait(0.5f);
            Shot("na_mao");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(P(9, 12), 0));
            yield return Wait(0.3f);
            for (int i = 0; i < 3 && g.build.Mode != BuildMode.Select; i++) { yield return Tap(Key.Escape); yield return Wait(0.3f); }
            var b = g.grid[P(9, 12)] as Packing;
            Check(b != null && b.rot == 1 && b.Size == BoxSize.Large, "fica no fim do tapete, com a caixa grande");
            if (b == null) yield break;
            ToolStep Half(float tilt, float yaw) => new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw };
            PartShape Do(PartShape s, params ToolStep[] steps) { foreach (var t in steps) s = Processor.Apply(s, t).main; return s; }
            PartShape cube = PartShape.Raw(RawForm.Cubo), block = Do(cube, Half(0, 0), Half(90, 0), Half(90, 90)), now = block;
            // O tamanho, pelo menu.
            yield return Click(ScreenOf(P(9, 12), 0));
            yield return Wait(0.6f);
            yield return ClickUi("pack-small");
            yield return Wait(0.3f);
            Check(b.Size == BoxSize.Small, "«Pequena» muda a caixa: " + b.Size);
            yield return ClickUi("pack-middle");
            yield return Wait(0.3f);
            yield return ClickUi("pack-wide-more");
            yield return Wait(0.2f);
            yield return ClickUi("pack-high-less");
            yield return Wait(0.3f);
            Check(b.Size == new BoxSize(70, 60, 50), "o mais e o menos mudam 10 cm: " + b.Size);
            yield return ClickUi("pack-middle");
            yield return Wait(0.2f);
            yield return ClickUi("pack-per-less");
            yield return Wait(0.2f);
            yield return ClickUi("pack-per-less");
            yield return Wait(0.3f);
            Check(b.Per == BoxSize.Middle.OnPallet - 2, $"menos duas caixas por palete: {b.Per}");
            Shot("menu");
            yield return Wait(0.2f);
            yield return Tap(Key.Escape);
            b.SetPer(4);
            bool feeding = true;
            IEnumerator Feed()
            {
                while (feeding)
                {
                    if (g.grid[P(4, 12)] is Belt from && from.HasRoom(null, from.cell, 1)) { var i = new PartItem(now, g.world); from.Reserve(i, from.cell); from.Enter(i, from.cell, 1, 0); }
                    yield return null;
                }
            }
            StartCoroutine(Feed());
            g.SetSpeed(1);
            g.rig.LookAt(new Vector3(9.6f, 0.9f, 12), 4.6f, 325, 32);
            yield return Until(() => b.Pieces.Any(i => i.t.position.y > 0.8f), 30);
            for (int i = 0; i < 4; i++) { Shot("enche_" + i); yield return Wait(0.5f); }
            yield return Wait(0.2f);
            g.SetSpeed(4);
            yield return Until(() => b.Stacked >= 2, 60);
            g.SetSpeed(1);
            yield return Until(() => b.Lifted != null, 30);
            g.rig.LookAt(new Vector3(9.6f, 0.8f, 11.2f), 4.6f, 25, 26);
            for (int i = 0; i < 4; i++) { Shot("empilha_" + i); yield return Wait(0.6f); }
            g.SetSpeed(4);
            yield return Until(() => b.fetcher != null && b.fetcher.Load != null, 80);
            g.SetSpeed(1);
            yield return Wait(0.5f);
            Shot("leva_0");
            yield return Wait(1.6f);
            Shot("leva_1");
            yield return Wait(1.2f);
            Shot("palete_nova");
            yield return Wait(0.2f);
            g.SetSpeed(4);
            yield return Until(() => b.Earned > 0, 60);
            Check(b.Earned > 0, $"a palete rende {b.Earned} €");
            // A maior, com cubos inteiros.
            feeding = false;
            g.SetSpeed(1);
            foreach (var e in g.grid.entities.Where(e => e is Belt).ToArray()) g.RemoveEntity(e);
            g.RemoveEntity(b);
            b = (Packing)g.PlaceGear(GearKind.EmbalarGrande, P(9, 12), 1);
            g.SetSpeed(4);
            for (int i = 0; i < 3; i++)
            {
                yield return Until(() => b.HasRoom(null, b.cell, 1), 20);
                var c = new PartItem(cube, g.world);
                b.Reserve(c, b.cell);
                b.Enter(c, b.cell, 1, 0);
            }
            g.rig.LookAt(new Vector3(9.6f, 0.9f, 11.6f), 5.5f, 340, 24);
            yield return Until(() => b.Stacked >= 1 && b.Lifted != null, 60);
            g.SetSpeed(1);
            for (int i = 0; i < 4; i++) { Shot("grande_" + i); yield return Wait(0.6f); }
        }
    }
}
