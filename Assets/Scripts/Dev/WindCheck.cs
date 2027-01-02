using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>A enroladora (-parte enrolar): o fio à volta da peça, o que ela recusa, e o rolo que a empilhadora troca.</summary>
    public sealed partial class GameCheck
    {
        internal static ToolStep Waist(int axis = 1) => new ToolStep { type = ToolType.Torno, axis = axis, profile = TurnProfile.Desenho, straight = true, radii = new[] { 1, 1, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 1, 1 } };
        internal static MachineBlueprint Winder(string name, PartShape from, params ToolStep[] before)
        {
            var b = new MachineBlueprint { name = name, color = 3, rawOf = Substance.Madeira, rawForm = RawForm.Cilindro };
            b.steps.AddRange(before);
            b.steps.Add(Winding.Step(from));
            return b;
        }

        IEnumerator WindRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(24, 30);
            Check((int)ToolType.Rebarbar == 12 && (int)ToolType.Enrolar == 13, "os desenhos de antes ficam com o que tinham");

            bool Shut(List<Poly> polys)
            {
                var edges = new Dictionary<(Vector3Int, Vector3Int), int>();
                Vector3Int At(V3d v) => Vector3Int.RoundToInt(v.ToVector3() * 20000);
                foreach (var p in polys)
                    for (int i = 0; i < p.v.Length; i++)
                    {
                        Vector3Int a = At(p.v[i]), b = At(p.v[(i + 1) % p.v.Length]);
                        if (a == b) continue;
                        edges[(a, b)] = edges.TryGetValue((a, b), out int n) ? n + 1 : 1;
                    }
                return edges.All(e => edges.TryGetValue((e.Key.Item2, e.Key.Item1), out int n) && n == e.Value);
            }

            foreach (var of in new[] { Substance.Madeira, Substance.Ferro, Substance.Alumínio, Substance.Cobre, Substance.Plástico })
                foreach (int axis in new[] { 1, 0, 2 })
                {
                    if (axis != 1 && of != Substance.Madeira) continue;
                    var raw = Raw(RawForm.Cubo, of);
                    var bobbin = Processor.Apply(raw, Waist(axis)).main;
                    var s = Winding.Step(bobbin);
                    Check(s.axis == axis, $"{of}: acha o eixo do rasgo, {"XYZ"[s.axis]}");
                    var f = Winding.Measure(bobbin, s);
                    var r = Processor.Apply(bobbin, s);
                    Check(f.why == null && !r.missed, $"{of}, {"XYZ"[axis]}: {f.turns} voltas em {f.layers} camadas, {f.metres:0} m ({f.why})");
                    if (r.missed) continue;
                    var coil = r.main.bodies[r.main.bodies.Count - 1];
                    double has = Solid.Volume(coil.polys), want = Mathf.PI * ((f.radius + f.height) * (f.radius + f.height) - f.radius * f.radius) * (f.to - f.from);
                    Check(coil.substance == Substance.Cobre && r.main.bodies.Count == bobbin.bodies.Count + 1 && Shut(coil.polys) && has > 0 && has < want * 1.1 && has > want * 0.4, $"o fio é de cobre, fechado e do tamanho certo ({has:0.00000} para {want:0.00000})");
                    Check((r.main.size - bobbin.size).magnitude < 2e-3f, "não sai dos batentes");
                    if (of == Substance.Madeira && axis == 1)
                    {
                        Check(ShapeText.Of(ShapeText.Read(ShapeText.Of(r.main))) == ShapeText.Of(r.main), "guarda-se com a peça");
                        for (int i = 0; i < 12; i++)
                        {
                            var now = Winding.Now(bobbin, s, i / 12f + 0.01f);
                            if (i > 0 && !Shut(now.bodies[now.bodies.Count - 1].polys)) Check(false, $"a meio ({i} de 12) o fio está aberto");
                        }
                        Check(s.Clone().Key() == s.Key() && JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(s)).Key() == s.Key(), "os números do fio guardam-se com o desenho");
                    }
                }

            // O que não se faz, e porquê.
            {
                var cube = Raw(RawForm.Cubo, Substance.Madeira);
                var bobbin = Processor.Apply(cube, Waist()).main;
                ToolStep Of(System.Action<ToolStep> change) { var s = Winding.Step(bobbin); change(s); return s; }
                foreach (var (what, shape, step, say) in new[]
                {
                    ("sem batentes", cube, Winding.Step(cube), "escorrega"),
                    ("vidro", Raw(RawForm.Cubo, Substance.Vidro), Winding.Step(cube), "vidro"),
                    ("zona por cima do batente", bobbin, Of(s => s.length = 0.95f), "escorrega"),
                    ("voltas a mais", bobbin, Of(s => { s.faces = 2; s.count = 200; s.length = 0.04f; }), "transborda")
                })
                {
                    var r = Processor.Apply(shape, step);
                    Check(r.missed && Measures.Why(shape, step) is string no && no.Contains(say), $"{what}: {Measures.Why(shape, step)}");
                }
                Check(Winding.Measure(bobbin, Of(s => s.faces = 0)).reels < Winding.Measure(bobbin, Of(s => s.faces = 2)).reels / 4, "o fio grosso gasta mais rolo");
                // Dois enrolamentos na mesma peça.
                var two = Processor.Apply(Processor.Apply(bobbin, Of(s => { s.length = 0.12f; s.pos.y -= 0.1f; })).main, Of(s => { s.length = 0.12f; s.pos.y += 0.1f; }));
                Check(!two.missed && two.main.bodies.Count == 3, "a mesma peça leva fio em duas zonas");
            }

            // Na fábrica, virada para os quatro lados.
            string wrong = "";
            var waist = Processor.Apply(Raw(RawForm.Cilindro, Substance.Madeira), Waist()).main;
            for (int rot = 0; rot < 4; rot++)
            {
                Clean();
                G.warehouse.FindSpot(out var spot, out int way);
                var rack = G.PlaceShelf(RawKind.Wire, spot, way);
                Check(rack != null && G.warehouse.Store(RawKind.Wire, 6) == 0, "a estante leva 6 rolos de fio");
                var bp = Winder("Bobinas", waist, Waist());
                Vector2Int at = C(12, 14);
                int money = G.Money;
                RobotArm.Longest = 1;
                var m = G.PlaceMachine(bp, at, rot);
                Check(m != null && money - G.Money == bp.Cost && m.cells.Count == 3 && !bp.UsesSecondOutlet, $"coloca-se por {money - G.Money} € e ocupa {m?.cells.Count} células");
                if (m == null) continue;
                G.PlaceBin(m.OutCell(0), 0);
                Give(m, m.center, rot, new PartItem(Raw(RawForm.Cilindro, Substance.Madeira), G.world));
                bool dry = false;
                yield return Run(90, () => m.Made > 0, () => dry |= m.Starved);
                float used = Winding.Measure(waist, bp.steps[1]).reels;
                if (!dry) wrong += rot + ": não esperou pelo fio; ";
                if (m.Made == 0) wrong += $"{rot}: não acabou ({m.Refusing}; {m.grain.Trouble}; {string.Join(", ", G.warehouse.trucks.Select(t => t.State))}); ";
                if (Mathf.Abs(1 - used - m.grain.Stock) > 1e-3f) wrong += $"{rot}: ficou com {m.grain.Stock:0.000} e gastou {used:0.000}; ";
                int loose = G.warehouse.Stored(RawKind.Wire) + G.warehouse.trucks.Sum(t => t.Load?.count ?? 0);
                if (loose != 5) wrong += $"{rot}: sobraram {loose} rolos e deviam ser 5; ";
                if (RobotArm.Longest > 1.001f) wrong += $"{rot}: o braço esticou {RobotArm.Longest}; ";
                if (rot == 1)
                {
                    // Quase vazio: a empilhadora traz outro, e a máquina nunca fica com mais do que um.
                    m.grain.Set(0.05f);
                    yield return Run(60, () => m.grain.Stock > 0.9f);
                    Check(m.grain.Stock > 0.9f && m.grain.Stock <= 1, $"com o rolo no fim, a empilhadora troca-o ({m.grain.Stock:0.00})");
                    yield return Run(10);
                    m.grain.Set(0.43f);
                    G.Save();
                    yield return Crash();
                    m = G.grid[at] as Machine;
                    Check(m?.grain != null && Mathf.Abs(m.grain.Stock - 0.43f) < 1e-3f && m.cells.Count == 3, $"guardar e abrir: {m?.grain?.Stock:0.00} do rolo");
                    var moved = G.Move(m, C(12, 18), 2) as Machine;
                    Check(moved?.grain != null && Mathf.Abs(moved.grain.Stock - 0.43f) < 1e-3f && G.warehouse.supplies.Count == 1, "mudada de sítio, leva o rolo");
                    var line = G.lines.Copy(0, new Entity[] { moved });
                    Check(line != null && line.machines[0].grain == 0 && line.Value == bp.Cost, $"a cópia vale {line?.Value} € e vem sem fio");
                    m = moved;
                }
                G.RemoveEntity(m);
                Check(G.warehouse.supplies.Count == 0, "apagada, a empilhadora deixa de a servir");
            }
            Check(wrong == "", "torneia e enrola, nos quatro sentidos: " + wrong);
            {
                // Sem fio, diz o que falta. Uma peça que não serve passa sem gastar fio.
                Clean();
                var m = G.PlaceMachine(Winder("Só enrola", waist), C(12, 14), 0);
                G.PlaceBin(m.OutCell(0), 0);
                yield return Run(3);
                Check(m.grain.Trouble == "Falta uma estante de fio de cobre", "sem estante, diz: " + m.grain.Trouble);
                Give(m, m.center, 0, new PartItem(Raw(RawForm.Cilindro, Substance.Madeira), G.world));
                yield return Run(40, () => m.Made > 0);
                Check(m.Made == 1 && m.grain.Stock == 0, "uma peça sem batentes passa sem fio");
                Give(m, m.center, 0, new PartItem(waist, G.world));
                yield return Run(20, () => m.Made > 1);
                Check(m.Made == 1 && m.Starved, "sem fio, a peça espera na mesa");
                m.grain.Set(1);
                yield return Run(40, () => m.Made > 1);
                Check(m.Made == 2, "com o rolo, acaba-a");
                Check(!Machine.CanAside(m.bp), "não se põe ao lado do tapete");
            }
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        IEnumerator WindClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(20, 30);
            g.warehouse.FindSpot(out var spot, out int way);
            g.PlaceShelf(RawKind.Wire, spot, way);
            g.warehouse.Store(RawKind.Wire, 6);
            g.simSpeed = 1;
            var d = new MachineBlueprint { name = "Bobinas", color = 3, rawOf = Substance.Madeira, rawForm = RawForm.Cilindro };
            d.steps.Add(Dev.GameCheck.Waist());
            g.OpenWorkshop(d);
            yield return Wait(0.8f);
            yield return ClickUi("ws-add");
            yield return Wait(0.5f);
            Shot("juntar");
            yield return Wait(0.2f);
            yield return ClickUi("tool-Enrolar");
            yield return Wait(1);
            var s = g.workshop.Draft.steps.Last();
            Check(s.type == ToolType.Enrolar && g.workshop.Draft.Winds && g.workshop.Draft.steps.Count == 2, "o passo de enrolar entra a seguir ao torno");
            Shot("oficina");
            yield return Wait(0.3f);
            s.count = 160;
            g.workshop.Changed(true);
            yield return Wait(0.8f);
            Shot("voltas");
            yield return Wait(0.3f);
            s.length = 0.95f;
            g.workshop.Changed(true);
            yield return Wait(0.8f);
            Shot("escorrega");
            yield return Wait(0.3f);
            yield return ClickUi("ws-wind-fit");
            yield return Wait(0.8f);
            s = g.workshop.Draft.steps.Last();
            Check(s.length < 0.8f && Winding.Why(Processor.Apply(PartShape.Raw(RawForm.Cilindro), g.workshop.Draft.steps[0]).main, s) == null, $"«Entre os batentes» põe a zona no sítio ({s.length * 100:0} cm)");
            g.workshop.StartTest();
            for (int i = 0; i < 14; i++) { yield return Wait(0.9f); Shot("ensaio_" + i); }
            yield return Wait(0.3f);
            var b = g.workshop.Draft.Clone(false);
            g.CloseWorkshop(null);
            b.name = "Bobinas";
            g.library.Save(b);
            yield return Wait(0.5f);
            var at = new Vector2Int(9, 10);
            g.build.SetMode(BuildMode.Machine, b);
            g.rig.LookAt(new Vector3(9, 0, 9.5f), 8, 30, 45);
            yield return Wait(0.5f);
            yield return MoveTo(ScreenOf(at, 0));
            yield return Wait(0.5f);
            Shot("colocar");
            yield return Wait(0.2f);
            yield return Click(ScreenOf(at, 0));
            yield return Wait(0.4f);
            var m = g.grid[at] as Machine;
            Check(m != null, "fica no chão com um clique");
            g.build.SetMode(BuildMode.Select);
            if (m == null) yield break;
            g.PlaceBin(m.OutCell(0), 0);
            void In() { var p = new PartItem(PartShape.Raw(RawForm.Cilindro), g.world); m.Reserve(p, at); m.Enter(p, at, m.rot, 0); }
            g.simSpeed = 4;
            yield return Until(() => m.grain.fetcher is Forklift f && f.Load != null && (f.Position - m.grain.StandWorld).magnitude < 0.5f, 30);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(9.8f, 0.5f, 8.8f), 4.2f, 60, 24);
            for (int i = 0; i < 6; i++) { yield return Wait(0.7f); Shot("trocar_" + i); }
            yield return Until(() => m.grain.Stock > 0.5f, 10);
            Check(m.grain.Stock > 0.5f, "a empilhadora pôs o rolo");
            In();
            yield return Wait(0.3f);
            yield return Click(ScreenOf(at, 0));
            yield return Wait(0.5f);
            Shot("cartao");
            g.rig.LookAt(new Vector3(9.3f, 0.8f, 10), 3f, 150, 22);
            yield return Until(() => m.Core.Step == 1, 20);
            for (int i = 0; i < 16; i++) { yield return Wait(0.7f); Shot("trabalha_" + i); }
            yield return Until(() => m.Made > 0, 15);
            Check(m.Made > 0 && m.grain.Stock < 1, $"fez {m.Made} peças e gastou fio ({m.grain.Stock:0.00})");
            yield return ClickUi("card-details");
            yield return Wait(0.6f);
            Shot("pagina");
            yield return Wait(0.2f);
        }
    }
}
