using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>Cruzar tapetes (-parte cruzar): ninguém se mistura nem se toca, nos quatro sentidos, e o que não cabe fica à porta.</summary>
    public sealed partial class GameCheck
    {
        /// <summary>As duas linhas de um cruzamento, com peças a entrar sempre que há lugar.</summary>
        sealed class TwoLines
        {
            public Crossover x;
            public Belt[] first = new Belt[2];
            public Vector2Int[] outs = new Vector2Int[2];
            public List<(PartItem item, int lane)> all = new List<(PartItem, int)>();
            public int[] done = new int[2], ways = new int[2];
            public string bad = "";
            public float gap = 9;
        }

        TwoLines Lay(CrossKind kind, Vector2Int at, int rot, bool[] shut = null)
        {
            G.ResizeWarehouse(27, 27);
            var l = new TwoLines();
            int long0 = kind == CrossKind.Ponte ? 3 : 0;
            for (int lane = 0; lane < 2; lane++)
            {
                int d = rot + lane & 3, reach = lane == 0 ? long0 : 0;
                l.ways[lane] = d;
                Vector2Int step = Dir.Cell(d);
                G.PlaceBelts(Way(at - step * (reach + 4), at - step * (reach + 1)), true);
                if (lane == 1 && kind == CrossKind.Ponte) { G.RemoveThings(G.grid.entities.Where(e => e is Belt b && b.cell.x * step.y == at.x * step.y && b.cell.y * step.x == at.y * step.x).ToList()); G.PlaceBelts(Way(at - step * 4, at + step * 3), true); }
                else G.PlaceBelts(Way(at + step * (reach + 1), at + step * (reach + 3)), true);
                l.first[lane] = G.grid[at - step * (reach + 4)] as Belt;
                l.outs[lane] = at + step * (reach + 1);
                if (shut == null || !shut[lane]) G.PlaceBin(at + step * (reach + 4), 0);
            }
            l.x = G.PlaceCross(kind, at, rot);
            G.RefreshBelts();
            return l;
        }

        void Feed(TwoLines l, PartShape[] shapes)
        {
            for (int lane = 0; lane < 2; lane++)
            {
                if (shapes[lane] == null) continue;
                var b = l.first[lane];
                var i = new PartItem(shapes[lane], G.world);
                if (!b.HasRoom(i, b.cell, l.ways[lane])) { i.Destroy(); continue; }
                b.Reserve(i, b.cell);
                b.Enter(i, b.cell, l.ways[lane], 0);
                l.all.Add((i, lane));
            }
        }

        /// <summary>Vê onde está cada peça: não se tocam entre linhas, e saem pela linha delas.</summary>
        void Watch(TwoLines l, float time)
        {
            var here = l.all.Where(p => p.item.t != null && p.item.t.gameObject.activeInHierarchy).ToList();
            foreach (var p in l.all.Except(here).ToList()) { l.all.Remove(p); l.done[p.lane]++; }
            Vector3 mid = FactoryGrid.World(l.x.cell);
            foreach (var (item, lane) in here)
            {
                // Longe do meio, cada uma tem de estar na sua linha.
                Vector3 off = item.t.position - mid, side = Dir.World(l.ways[lane] + 1);
                if (Mathf.Abs(Vector3.Dot(off, side)) > 0.05f && l.bad.Length < 300) l.bad += $"uma peça da linha {lane} saiu dela em {off} aos {time:0.0} s; ";
            }
            foreach (var a in here)
                foreach (var b in here)
                {
                    if (a.lane != 0 || b.lane != 1) continue;
                    Vector3 d = a.item.t.position - b.item.t.position;
                    if (Mathf.Abs(d.x) > 1.2f || Mathf.Abs(d.z) > 1.2f) continue;
                    a.item.Halves(out float a0, out float a1);
                    b.item.Halves(out float b0, out float b1);
                    float along = Mathf.Abs(Vector3.Dot(d, Dir.World(l.ways[0]))) - a0 - b1, across = Mathf.Abs(Vector3.Dot(d, Dir.World(l.ways[1]))) - a1 - b0, up = Mathf.Abs(d.y) - a.item.HalfHeight - b.item.HalfHeight;
                    float free = Mathf.Max(along, across, up);
                    l.gap = Mathf.Min(l.gap, free);
                    if (free < 0.005f && l.bad.Length < 300) l.bad += $"duas peças tocam-se ({free:0.000}) aos {time:0.0} s; ";
                }
        }

        IEnumerator CrossRules()
        {
            Clean();
            SetMoney(500000);
            var mid = C(13, 13);
            PartShape wood = Raw(RawForm.Cubo, Substance.Madeira), plank = Raw(RawForm.Tábua, Substance.Madeira), rod = Raw(RawForm.Varão, Substance.Ferro), iron = Raw(RawForm.Cubo, Substance.Ferro);
            foreach (CrossKind kind in System.Enum.GetValues(typeof(CrossKind)))
            {
                string bad = "";
                float gap = 9;
                int[] rate = new int[2], most = new int[2];
                for (int rot = 0; rot < 4; rot++)
                {
                    Clean();
                    var l = Lay(kind, mid, rot);
                    if (l.x == null) { bad += $"{rot}: não coube: {G.RefuseCross(kind, mid, rot)}; "; continue; }
                    float t = 0;
                    yield return Run(15, null, () =>
                    {
                        t += Step;
                        Feed(l, new[] { iron, rot % 2 == 0 ? wood : plank });
                        Watch(l, t);
                    });
                    // Já em regime: quantas passam em 20 segundos.
                    int[] n = l.x.passed.ToArray(), d = l.done.ToArray();
                    int made = l.x.Made;
                    yield return Run(20, null, () => { t += Step; Feed(l, new[] { iron, rot % 2 == 0 ? wood : plank }); Watch(l, t); });
                    int one = kind == CrossKind.Ponte ? l.x.Made - made : l.x.passed[0] - n[0], two = kind == CrossKind.Ponte ? l.done[1] - d[1] : l.x.passed[1] - n[1];
                    (rate[0], rate[1]) = (rate[0] + one, rate[1] + two);
                    if (one < 5 || two < 5) bad += $"{rot}: em 20 s só passaram {one} e {two}; ";
                    if (l.bad != "") bad += $"{rot}: {l.bad}";
                    gap = Mathf.Min(gap, l.gap);
                }
                Check(bad == "", $"{Crossover.Names[(int)kind]}: nos quatro sentidos, cada peça segue na sua linha e nenhuma se toca. Passam {rate[0] * 60 / 80} e {rate[1] * 60 / 80} por minuto; a folga mais pequena é de {gap * 100 / 0.6f:0} cm. " + bad);
            }

            // Uma linha tapada não tapa a outra.
            foreach (CrossKind kind in System.Enum.GetValues(typeof(CrossKind)))
                for (int stop = 0; stop < 2; stop++)
                {
                    Clean();
                    var l = Lay(kind, mid, 0, new[] { stop == 0, stop == 1 });
                    float t = 0;
                    yield return Run(40, null, () => { t += Step; Feed(l, new[] { iron, wood }); Watch(l, t); });
                    int was = l.done[1 - stop];
                    yield return Run(15, null, () => { t += Step; Feed(l, new[] { iron, wood }); Watch(l, t); });
                    Check(l.done[stop] == 0 && l.done[1 - stop] - was > 5 && l.bad == "", $"{Crossover.Names[(int)kind]}: com a linha {stop} tapada, a outra continua ({l.done[1 - stop] - was} em 15 s). {l.bad}");
                }

            // O que não cabe.
            Clean();
            var tall = Processor.Apply(rod, new ToolStep { type = ToolType.Rotador, axis = 1, angle = 90 }).main;
            var tower = new PartItem(rod, G.world);
            Debug.Log($"[Jogo] certo: por baixo da ponte passam {Crossover.Clear / PartItem.Scale * 100:0} cm; o varão de pé tem {tower.HalfHeight * 2 / PartItem.Scale * 100:0} cm");
            tower.Destroy();
            var big = Joint.Make(wood, plank, new ToolStep { type = ToolType.Junta, fixing = Fixing.Cola, face = JointFace.Topo }).main;
            var stack = Joint.Make(big, wood, new ToolStep { type = ToolType.Junta, fixing = Fixing.Cola, face = JointFace.Topo }).main;
            {
                var l = Lay(CrossKind.Ponte, mid, 0);
                var high = new PartItem(stack, G.world);
                float h = high.HalfHeight * 2;
                Check(h > Crossover.Clear && (G.grid[mid] as Belt).TooTall(high) != null && !l.x.Takes(high), $"uma pilha de {h / 0.6f * 100:0} cm não cabe por baixo nem por cima: {(G.grid[mid] as Belt).TooTall(high)}");
                high.Destroy();
                float t = 0;
                yield return Run(12, null, () => { t += Step; Feed(l, new[] { null, stack }); Watch(l, t); });
                Check(l.done[1] == 0 && l.all.Count > 0 && l.all.All(p => Vector3.Dot(p.item.t.position - FactoryGrid.World(mid), Dir.World(1)) < -0.6f) && (G.grid[mid] as Belt).Refusing != null, "no tapete de baixo, fica parada antes da ponte: " + (G.grid[mid] as Belt).Refusing);
                Clean();
                l = Lay(CrossKind.Ponte, mid, 0);
                yield return Run(12, null, () => { t += Step; Feed(l, new[] { stack, null }); Watch(l, t); });
                Check(l.done[0] == 0 && l.x.Refusing != null && G.hud.WalkState(l.x) == "A peça não cabe", "e no de cima, parada antes de subir: " + l.x.Refusing);

                // Só cabe um tapete por baixo.
                foreach (var b in G.grid.entities.OfType<Belt>().ToList()) G.RemoveEntity(b);
                Check(G.grid.Free(mid) && G.PlaceBin(mid, 0) == null && G.PlaceTurner(1, mid, 0) == null && G.PlacePump(0, mid, 0) == null && !G.CanPlace(mid, 0, null) && G.PlaceVat(VatKind.Depósito, mid, 0) == null, "por baixo da ponte não se põe mais nada");
                G.PlaceBelts(Way(mid - Dir.Cell(1) * 2, mid + Dir.Cell(1) * 2), true);
                Check(G.grid[mid] is Belt, "a não ser um tapete");
            }

            // Pôr por cima dos tapetes que já se cruzavam, com o dinheiro deles de volta.
            foreach (CrossKind kind in System.Enum.GetValues(typeof(CrossKind)))
            {
                Clean();
                G.PlaceBelts(Way(C(9, 13), C(17, 13)));
                G.PlaceBelts(Way(C(13, 8), C(13, 18)));
                int belts = G.grid.entities.OfType<Belt>().Count(), money = G.Money;
                var x = G.PlaceCross(kind, mid, 0);
                int gone = belts - G.grid.entities.OfType<Belt>().Count();
                Check(x != null && gone == (kind == CrossKind.Ponte ? 6 : 1) && money - G.Money == Crossover.Price(kind) - gone * Belt.Price && (kind != CrossKind.Ponte || (G.grid[mid] as Belt).outs == 2), $"{Crossover.Names[(int)kind]}: põe-se onde dois tapetes já se cruzavam, por {Crossover.Price(kind)} €, e {gone} tapetes voltam em dinheiro ({money - G.Money}, {(G.grid[mid] as Belt)?.outs})");
                if (x == null) continue;
                // Mudar de sítio, guardar numa linha e apagar.
                money = G.Money;
                int id = x.id;
                var m = G.Move(x, C(21, 13), 1) as Crossover;
                Check(m != null && m.id == id && m.rot == 1 && G.Money == money, "muda de sítio e roda, grátis");
                G.RemoveEntity(m);
                Check(G.Money == money + Crossover.Price(kind) && G.grid.Over(C(21, 13)) == null, "apagar devolve o preço");
            }

            // Guardar e abrir.
            Clean();
            G.ResizeWarehouse(24, 30);
            G.warehouse.Endless = true;
            var trial = CrossTrial.Build(G);
            Check(trial.All(x => x != null), "a fábrica de ensaio monta-se: " + string.Join(" ", trial.Select(x => x != null)));
            string Tell() => JsonUtility.ToJson(new FactoryData { crosses = FactoryData.From(G).crosses, belts = FactoryData.From(G).belts });
            string sheet = Tell();
            G.Save();
            yield return Crash();
            Check(Tell() == sheet && G.grid.Over(C(6, 7)) != null, "volta a abrir igual");
            G.warehouse.Endless = true;
            trial = G.grid.entities.OfType<Crossover>().ToList();
            float all = 0;
            yield return Run(300, () => trial.All(x => x.Made > 8), () => all += Step);
            Check(trial.All(x => x.Made > 8), $"e trabalha com material a sério: {string.Join(" ", trial.Select(x => x.Made))} em {all:0} s");
            foreach (var (name, near, far) in Part.Made()) if (name.StartsWith("Cruzar")) Debug.Log($"[Jogo] certo: {name}: {near} triângulos perto, {far} longe");
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Os cruzamentos com o rato, e as imagens deles (-parte cruzar).</summary>
        IEnumerator CrossClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.warehouse.Endless = true;
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.PlaceBelts(Enumerable.Range(3, 9).Select(x => C(x, 5)).ToList(), true);
            g.rig.LookAt(new Vector3(7, 0.6f, 5), 12, 0, 50);
            yield return Wait(0.6f);
            yield return ClickUi("cross-bridge");
            Check(g.build.Mode == BuildMode.Cross, "a ponte está na faixa dos tapetes");
            yield return MoveTo(ScreenOf(C(7, 5)));
            yield return Wait(0.4f);
            Shot("cruzar_na_mao");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(C(7, 5)));
            var x = g.grid.Over(C(7, 5));
            Check(x != null && g.grid[C(7, 5)] is Belt, "um clique põe a ponte por cima do tapete " + g.RefuseCross(CrossKind.Ponte, C(7, 5), g.build.Rotation) + g.build.Rotation);
            g.build.SetMode(BuildMode.Select);
            if (x != null) { g.hud.ShowCard(x); yield return Wait(0.5f); Shot("cruzar_escolhida"); yield return Wait(0.2f); g.hud.ShowCard(null); g.RemoveEntity(x); }
            foreach (var e in g.grid.entities.Where(e => e is Belt).ToArray()) g.RemoveEntity(e);
            var all = CrossTrial.Build(g);
            g.simSpeed = 1;
            yield return Until(() => all.All(c => c.Made > 3), 120);
            Check(all.All(c => c.Made > 3), "os três cruzamentos trabalham: " + string.Join(" ", all.Select(c => c.Made)));
            foreach (var (name, at, dist, yaw, pitch) in new[]
                     {
                         ("ponte", new Vector3(6, 0.8f, 7), 9f, -40f, 22f), ("ponte_perto", new Vector3(6, 0.9f, 7), 4.5f, -60, 14), ("vez", new Vector3(6, 0.5f, 18), 4.2f, -30, 30), ("vez_2", new Vector3(6, 0.5f, 18), 4.2f, 140, 30), ("prato", new Vector3(8, 0.5f, 26), 4.2f, -30, 32),
                         ("prato_2", new Vector3(8, 0.5f, 26), 4.2f, 60, 32)
                     })
            {
                g.rig.LookAt(at, dist, yaw, pitch);
                yield return Wait(0.8f);
                Shot("cruzar_" + name);
                yield return Wait(0.35f);
                Shot("cruzar_" + name + "_b");
                yield return Wait(0.15f);
            }
        }
    }
}
