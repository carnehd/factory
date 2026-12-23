using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>
    /// O vidro quente e as máquinas de arrefecer e de reciclar. Em -parte vidrofrio, o calor, o túnel nos quatro sentidos e a espera à
    /// porta das máquinas; em -parte vidroareia, a de reciclar até à estante, encher sem lugar, mudar de sítio e fechar e abrir.
    /// </summary>
    public sealed partial class GameCheck
    {
        PartItem HotPlate(bool hot = true)
        {
            var oven = G.library.items.Find(b => b.IsFurnace);
            var p = new PartItem(Processor.Apply(PartShape.Raw(RawKind.Sand), oven.steps[0]).main, G.world);
            if (hot) p.Fire();
            return p;
        }

        void Give(Entity to, Vector2Int cell, int dir, PartItem p) { to.Reserve(p, cell); to.Enter(p, cell, dir, 0); }

        IEnumerator ColdRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(26, 14);
            // Ao ar.
            var air = HotPlate();
            Check(Mathf.Abs(air.Heat - Balance.OvenHeat) < 1 && air.Hot && Mathf.Abs(air.ColdIn - Balance.AirSeconds) < 0.05f, $"sai do forno a {air.Heat:0} graus e diz que faltam {air.ColdIn:0.0} s");
            float t = 0;
            yield return Run(30, () => !air.Hot, () => t += Step);
            Check(Mathf.Abs(t - 16) < 0.6f, $"parada ao ar, arrefece em {t:0.0} s");
            air.Destroy();
            var bought = new PartItem(PartShape.Raw(new RawKind(RawForm.Chapa, Substance.Vidro)), G.world);
            Check(!bought.Hot && bought.ColdIn == 0, "a chapa comprada já vem fria");

            // O túnel e a de reciclar, virados para os quatro lados.
            for (int rot = 0; rot < 4; rot++)
            {
                var at = C(12, 7);
                var cooler = G.PlacePlant(PlantKind.Arrefecer, at, rot);
                InspectorTrial.Line(G, at + Dir.Cell(rot) * 2, at + Dir.Cell(rot) * 4);
                G.RefreshBelts();
                var p = HotPlate();
                Check(cooler != null && cooler.cells.SequenceEqual(new[] { at, at + Dir.Cell(rot) }) && cooler.CanEnter(at, rot) && !cooler.CanEnter(at, rot + 1 & 3) && cooler.Takes(p), $"virada {rot}: 2 células, e só entra pela ponta dela");
                Give(cooler, at, rot, p);
                float cold = -1, through = 0;
                bool level = true;
                var end = G.grid[at + Dir.Cell(rot) * 2] as Belt;
                yield return Run(12, () => cooler.Made == 1, () =>
                {
                    through += Step;
                    if (cold < 0 && !p.Hot) cold = through;
                    var off = p.t.position - FactoryGrid.World(at);
                    level &= Mathf.Abs(Vector3.Dot(off, Dir.World(rot + 1 & 3))) < 0.01f && Mathf.Abs(off.y - BeltPath.Top - p.HalfHeight) < 0.01f;
                });
                Check(cooler.Made == 1 && cold > 0 && cold < 4 && Mathf.Abs(through - 4) < 0.1f && level && end != null && end.occupant != null | end.inside != null, $"virada {rot}: frio aos {cold:0.0} s e fora aos {through:0.0} s, a {p.Heat:0} graus, no tapete da frente");
                G.RemoveThings(G.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray());

                var crusher = G.PlacePlant(PlantKind.Reciclar, at, rot);
                p = HotPlate();
                Check(crusher.Takes(p) && crusher.CanEnter(at, rot), $"virada {rot}: a de reciclar aceita vidro quente");
                Give(crusher, at, rot, p);
                yield return Run(12, () => crusher.Ground > 0.499f);
                Check(Mathf.Abs(crusher.Ground - 0.5f) < 0.002f && crusher.Made == 1 && crusher.KilosDone > 1, $"virada {rot}: uma placa dá {crusher.Ground:0.000} de areia e {crusher.KilosDone:0} kg de vidro moído");
                G.RemoveEntity(crusher);
            }

            // Sem saída: o túnel pára, o vidro continua a arrefecer, e volta a andar.
            {
                var at = C(12, 7);
                var cooler = G.PlacePlant(PlantKind.Arrefecer, at, 1);
                Give(cooler, at, 1, HotPlate());
                yield return Run(8);
                Check(cooler.Blocked && !cooler.Busy && cooler.Made == 0, "sem tapete à saída, o túnel pára e avisa");
                yield return Run(2);
                Check(cooler.CanEnter(at, 1), "e ainda leva outra peça atrás");
                Give(cooler, at, 1, HotPlate());
                yield return Run(4);
                InspectorTrial.Line(G, at + new Vector2Int(2, 0), at + new Vector2Int(4, 0));
                G.PlaceBin(at + new Vector2Int(5, 0), 0);
                G.RefreshBelts();
                yield return Run(8, () => cooler.Made == 2);
                Check(cooler.Made == 2, $"com o tapete, saem as duas ({cooler.Made}, tapada {cooler.Blocked}, {cooler.Refused}, {string.Join(" ", cooler.Data(default).parts.Select(x => $"{x.x:0.00}/{x.heat:0}"))})");
                var wood = new PartItem(PartShape.Raw(new RawKind(RawForm.Tábua, Substance.Madeira)), G.world);
                var tall = new PartItem(PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Vidro)), G.world);
                cooler.Refuse(wood);
                Check(!cooler.Takes(wood) && cooler.Refusing != null && cooler.Takes(tall), "recusa madeira, com o porquê: " + cooler.Refusing);
                wood.Destroy();
                tall.Destroy();
                G.RemoveThings(G.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray());
            }

            // Quem espera e quem não espera.
            MachineBlueprint Arm(ToolStep s) { var b = new MachineBlueprint { name = s.type.ToString(), rawOf = Substance.Vidro }; b.steps.Add(s); return b; }
            var plate = G.library.items.Find(b => b.IsFurnace);
            var join = new MachineBlueprint { name = "Juntar" };
            join.steps.Add(new ToolStep { type = ToolType.Junta });
            var hot = HotPlate();
            foreach (var (name, bp, waits) in new[]
                     {
                         ("jato", GlassTrial.Make("j", MachineKind.Jato, plate.id, 0, GlassTrial.Jet(MillPath.Circulo, 0.4f, 0.4f)), true), ("broca de diamante", GlassTrial.Make("d", MachineKind.Diamante, plate.id, 0, GlassTrial.Hole(0.5f, 0.5f, 6)), true),
                         ("cabine", MachineBlueprint.Booth(2), true), ("juntar", join, true), ("lâmina", Arm(new ToolStep { type = ToolType.Lamina }), true), ("broca", Arm(new ToolStep { type = ToolType.Broca }), true),
                         ("torno", Arm(new ToolStep { type = ToolType.Torno }), true), ("rodar", Arm(new ToolStep { type = ToolType.Rotador }), false)
                     })
            {
                var m = G.PlaceMachine(bp, C(12, 7), 1);
                if (m == null) { Check(false, name + ": não se pôs"); continue; }
                var into = m.FeedCell + Dir.Cell(1);
                hot.Heat = Balance.OvenHeat;
                bool takes = m.Takes(hot, into);
                if (!takes) m.Refuse(hot, into);
                bool told = m.Cooling > 15 && m.Refusing == null;
                hot.Heat = 149;
                Check(waits ? !takes && told && m.Takes(hot, into) && m.Cooling == 0 : takes, waits ? $"{name}: o vidro quente espera ({(told ? "diz quanto falta, sem ser recusado" : "NÃO DIZ")}), e frio entra" : $"{name}: trabalha com vidro quente");
                G.RemoveEntity(m);
            }
            var look = G.PlaceInspector(C(12, 7), 1);
            var spin = G.PlaceTurner(1, C(12, 9), 1);
            hot.Heat = Balance.OvenHeat;
            Check(look.Takes(hot) && spin.Takes(hot), "a inspeção e a mesa giratória aceitam vidro quente");
            hot.Destroy();
            bought.Destroy();
            G.RemoveEntity(look);
            G.RemoveEntity(spin);

            // As duas linhas, uma com túnel e outra ao ar.
            var (tunnel, _, cold1, open) = ColdTrial.Build(G);
            G.warehouse.Endless = true;
            Check(tunnel != null && cold1 != null && open != null, "a fábrica de ensaio monta-se");
            float waited = 0, worst = 0, shutA = 0, shutB = 0, idleA = 0, idleB = 0;
            int hotIn = 0;
            // Primeiro enche-se tudo, para a chegada da areia não contar.
            yield return Run(60, null, () => { if (open.Cooling > 0 && open.Core.Empty) waited += Step; });
            int hadA = cold1.Core.Processed, hadB = open.Core.Processed;
            yield return Run(240, null, () =>
            {
                if (open.Cooling > 0 && open.Core.Empty) waited += Step;
                if (cold1.Core.Blocked) shutA += Step;
                if (open.Core.Blocked) shutB += Step;
                if (cold1.Core.Empty) idleA += Step;
                if (open.Core.Empty) idleB += Step;
                worst = Mathf.Max(worst, cold1.Cooling);
                foreach (var m in new[] { cold1, open }) if (m.Core.AloneFirst is PartItem i && i.Hot) hotIn++;
            });
            Check(open.Core.Processed - hadB > 14 && waited > 10 && open.Refusing == null, $"sem túnel, a primeira placa espera {waited:0} s à porta do jato, e depois ele faz {open.Core.Processed - hadB} placas");
            Check(cold1.Core.Processed - hadA > 14 && worst == 0 && hotIn == 0, $"com túnel nunca espera, e faz {cold1.Core.Processed - hadA} (tapados {shutA:0} e {shutB:0} s, vazios {idleA:0} e {idleB:0} s)");

            // O pior caso: uma máquina rápida logo a seguir ao forno, com um só tapete pelo meio, e a mesma com o túnel.
            var made = new int[2];
            for (int i = 0; i < 2; i++)
            {
                G.RemoveThings(G.grid.entities.Where(e => e.Removable && !(e is Dock) && !(e is Shelf)).ToArray());
                void Way(int a, int b) { InspectorTrial.Line(G, C(a, 7), C(b, 7)); for (int x = a; x <= b; x++) (G.grid[C(x, 7)] as Belt).kind = ConveyorKind.Malha; }
                G.PlaceMachine(plate, C(4, 7), 1);
                Way(2, 3);
                Way(5, 5);
                int x0 = 6;
                if (i == 1) { G.PlacePlant(PlantKind.Arrefecer, C(6, 7), 1); Way(8, 8); x0 = 9; }
                var fast = G.PlaceMachine(Arm(new ToolStep { type = ToolType.Lamina }), C(x0, 7), 1);
                InspectorTrial.Line(G, C(x0 + 1, 7), C(x0 + 2, 7));
                G.PlaceBin(C(x0 + 3, 7), 0);
                G.RefreshBelts();
                yield return Run(60);
                int n = fast.Core.Processed;
                yield return Run(180);
                made[i] = fast.Core.Processed - n;
            }
            Check(made[1] >= made[0] && made[0] > 0, $"uma lâmina logo a seguir ao forno faz {made[0]} placas em 180 s ao ar e {made[1]} com o túnel");
        }

        /// <summary>
        /// Uma cópia de uma fábrica gravada (-parte copia): mede o que cada máquina faz em 4 minutos, com a regra do vidro quente e
        /// com o vidro sempre frio, que é como era antes.
        /// </summary>
        IEnumerator CopyRules()
        {
            G.warehouse.Endless = true;
            yield return Run(60);
            foreach (bool cool in new[] { false, true })
            {
                var all = G.grid.entities.OfType<Machine>().ToList();
                var had = all.ConvertAll(m => m.Core.Processed);
                var wait = new float[all.Count];
                yield return Run(240, null, () =>
                {
                    if (cool) foreach (var e in G.grid.entities) if (e is Belt b && b.occupant != null) b.occupant.Heat = 20;
                    for (int i = 0; i < all.Count; i++) if (all[i].Cooling > 0 && all[i].Core.Empty) wait[i] += Step;
                });
                for (int i = 0; i < all.Count; i++) Debug.Log($"[Jogo] {(cool ? "como era" : "agora")}: {all[i].bp.name}: {all[i].Core.Processed - had[i]} em 240 s, à espera {wait[i]:0} s");
            }
            Check(true, "medido");
        }

        IEnumerator CulletRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(26, 14);
            var (cooler, crusher, cold, _) = ColdTrial.Build(G);
            int before = G.warehouse.Stowed;

            // Até sair uma caixa e chegar à estante.
            float t = 0;
            for (int i = 0; i < 12; i++)
            {
                yield return Run(8, () => crusher.CanEnter(crusher.cell, 1));
                Give(crusher, crusher.cell, 1, HotPlate(i % 2 == 0));
            }
            bool ready = false;
            int had = 0;
            yield return Run(20, () => ready, () => { if (crusher.Ready) { ready = true; had = G.warehouse.Stored(RawKind.Sand); } });
            Check(ready && crusher.Ground < 1, $"12 placas inteiras dão uma caixa de {GlassPlant.Box} ({crusher.Ground:0.00} de sobra)");
            yield return Run(90, () => !crusher.Ready && G.warehouse.Stowed > before, () => t += Step);
            Check(!crusher.Ready && G.warehouse.Stowed > before && crusher.fetcher == null, $"a empilhadora levou-a para a estante em {t:0} s");

            // Os bocados de uma placa contam como a placa.
            var whole = HotPlate(false);
            var cut = Processor.Apply(whole.Shape, GlassTrial.Jet(MillPath.Circulo, 0.4f, 0.4f));
            whole.SetShape(cut.main);
            float rest = whole.share * cut.offcut.volume / cut.main.volume;
            Check(whole.share < 0.95f && rest > 0.05f && whole.share + rest is > 0.97f and <= 1.001f, $"cortada, a placa reparte-se: {whole.share:0.00} e {rest:0.00}");
            whole.Destroy();

            // Sem estante: enche, diz porquê e pára.
            var shelf = G.warehouse.shelves.Find(s => s.kind == RawKind.Sand);
            foreach (var s in G.warehouse.shelves.FindAll(s => s.kind == RawKind.Sand)) G.RemoveEntity(s);
            yield return Run(30, () => !G.warehouse.trucks.Exists(f => f.Load != null));
            for (int i = 0; i < 30 && !crusher.Full; i++)
            {
                yield return Run(8, () => crusher.Full || crusher.CanEnter(crusher.cell, 1));
                if (!crusher.Full) Give(crusher, crusher.cell, 1, HotPlate(false));
            }
            yield return Run(3);
            Check(crusher.Ready && crusher.Full && !crusher.CanEnter(crusher.cell, 1) && crusher.Held() == "Falta uma estante de areia", $"sem estante pára cheia e diz porquê: {crusher.Held()}");
            float kept = crusher.Ground;
            G.PlaceBelts(new System.Collections.Generic.List<Vector2Int> { crusher.BoxCell, crusher.BoxCell + Vector2Int.up });
            yield return Run(1);
            Check(!crusher.Ready && Mathf.Abs(crusher.Ground - kept - GlassPlant.Box) < 0.01f && crusher.Held() == "Falta a célula livre à frente", $"com um tapete em cima, a caixa volta para dentro: {crusher.Held()}");
            G.RemoveThings(new[] { G.grid[crusher.BoxCell], G.grid[crusher.BoxCell + Vector2Int.up] });
            yield return Run(1);
            Check(crusher.Ready, "tirado o tapete, volta a pô-la");

            // Mudar de sítio, guardar a linha e voltar a pô-la: nada se perde.
            float all = crusher.Data(default).sand;
            var moved = G.Move(crusher, C(17, 12), 1) as GlassPlant;
            Check(moved != null && Mathf.Abs(moved.Data(default).sand - all) < 0.01f && G.warehouse.crushers.Count == 1, $"mudada de sítio, leva a areia ({all:0.0})");
            var line = G.lines.Store(0, new Entity[] { moved });
            Check(line != null && line.plants.Count == 1 && G.warehouse.crushers.Count == 0 && line.Value == Balance.CrusherPrice, "guarda-se com uma linha");
            Check(G.lines.Put(line, 0, C(17, 12), 0) && G.warehouse.crushers.Count == 1 && Mathf.Abs(G.warehouse.crushers[0].Data(default).sand - all) < 0.01f, "e volta com a mesma areia");
            crusher = G.warehouse.crushers[0];

            // Fechar e abrir: o calor, a areia e o que vai no túnel.
            foreach (var e in G.grid.entities.OfType<Dock>().ToArray()) e.Halt(true);
            var look = G.PlaceInspector(C(20, 5), 1);
            look.Set(true);
            Give(look, look.cell, 1, HotPlate());
            yield return Run(6);
            yield return Run(40, () => cooler.CanEnter(cooler.cell, 1) && !cooler.Busy);
            Give(cooler, cooler.cell, 1, HotPlate());
            yield return Run(1);
            var was = FactoryData.From(G);
            G.Save(true);
            yield return Crash();
            var now = FactoryData.From(G);
            string Tell(FactoryData d) => string.Join(" ", d.plants.Select(p => $"{p.kind}:{p.sand:0.00}:{p.kilos:0}:{p.made}:{string.Join(",", p.parts.Select(x => $"{x.heat:0}/{x.x:0.00}/{x.share:0.00}"))}")) + $" inspeção {d.inspectors[0].heat:0}";
            Check(Tell(was) == Tell(now) && was.plants.Exists(p => p.parts.Count == 1 && p.parts[0].heat > 200) && was.inspectors[0].heat > 250, $"tudo volta igual: {Tell(was)} | {Tell(now)}");
            cooler = G.grid.entities.OfType<GlassPlant>().First(p => p.Cools);
            int made = cooler.Made;
            yield return Run(8, () => cooler.Made > made);
            Check(cooler.Made > made, "a peça que ia no túnel acaba de passar");
        }
    }
}
