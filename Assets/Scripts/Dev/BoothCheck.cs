using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Cabine de pintura (-parte pintar).</summary>
    public sealed partial class GameCheck
    {
        static Machine Cabin => G.grid.entities.OfType<Machine>().FirstOrDefault(m => m.bp.IsBooth);
        static float Coated(PartShape s, int color) => s.TagShare(FaceTag.FirstPaint + color);

        /// <summary>Segue as peças também por dentro da cabine, onde Watch não as vê.</summary>
        void Follow()
        {
            foreach (var t in G.world.GetComponentsInChildren<Transform>())
            {
                // Só perto da cabine: na mesa da entrada as peças mudam de lugar de outra maneira.
                if (t.name != "Peça" || t.position.x < 6 || t.position.x > 14) continue;
                if (last.TryGetValue(t, out var p) && (t.position - p).magnitude > 0.06f && jumps++ == 0) jump = $"de {p} para {t.position}";
                last[t] = t.position;
            }
        }

        IEnumerator Painting()
        {
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(5000);
            G.BuildExample();
            G.warehouse.Endless = true;
            int kept = G.library.items.Count;

            // Pôr na linha, no lugar da máquina do exemplo.
            G.RemoveEntity(G.grid[C(9, 7)]);
            var red = MachineBlueprint.Booth(0);
            Check(G.CanPlace(C(9, 7), 1, red) && G.Under(Machine.Footprint(C(9, 7), 1, red)).Count > 0, "com um tapete numa das 2 por 2 células também cabe: fica no lugar dele");
            G.RemoveEntity(G.grid[C(10, 7)]);
            int money = G.Money;
            var m = G.PlaceMachine(red, C(9, 7), 1);
            Check(m != null && money - G.Money == Balance.BoothPrice && m.cells.Count == 4 && G.grid[C(10, 8)] == m, $"custa {Balance.BoothPrice} € e ocupa as 4 células");
            Check(!G.grid.Free(C(9, 8)) && m.OutCell(0) == C(11, 7), "a saída fica a duas células da entrada");

            // Sem tubo não pinta.
            yield return Run(20);
            Check(m.Made == 0 && m.Core.Empty && m.Thirst == "Falta o tubo de tinta", "sem tubo de tinta não pinta: " + m.Thirst);
            var pump = G.PlacePump(0, C(10, 5), 0);
            Check(G.PlaceTube(Way(C(10, 5), C(10, 7)), TubeKind.Plástico), "liga-se um tubo");

            // Pintar, ao ritmo que diz.
            jumps = 0;
            last.Clear();
            RobotArm.Longest = 1;
            yield return Run(30);
            int had = m.Made;
            long began = G.Steps;
            yield return Run(60);
            jumps = 0;
            last.Clear();
            for (int i = 0; i < 2000; i++)
            {
                G.simSpeed = 1;
                G.Simulate(Step);
                G.simSpeed = 0;
                Follow();
            }
            int leaps = jumps;
            float pace = (G.Steps - began) * Game.SimStep / Mathf.Max(1, m.Made - had);
            Check(m.Made - had > 5 && leaps == 0, $"pinta uma peça a cada {pace:0.00} s, sem saltos ({leaps} {jump})");
            Check(Mathf.Abs(pace - Booth.Cycle) < 0.35f, $"o ritmo que se mostra é o verdadeiro: {pace:0.00} s por peça, e diz {Booth.Cycle:0.00} s");
            var done = m.LastOut(C(11, 7));
            Check(done != null && Coated(done, 0) > 0.999f, $"a peça sai toda pintada de vermelho ({Coated(done, 0):0.000})");
            Check(m.Core.Empty || m.Core.HasRoom || G.accounts.Now().light > 0, "gasta luz como as outras máquinas");

            // A tinta gasta-se: um cubo de 1 m tem 6 m².
            float each = 6 * Balance.InkPerArea, level = pump.Litres;
            int painted = m.Made;
            yield return Run(30, () => m.Made >= painted + 3);
            float spent = (level - pump.Litres) / each;
            Check(pump.Used > 0 && Mathf.Abs(spent - Mathf.Round(spent)) < 0.01f && spent > 1.9f && spent < 4.1f, $"cada cubo gasta {each:0.00} L ({spent:0.00} cubos em 3 feitos)");
            pump.Draw(pump.Litres - each * 1.5f);
            yield return Run(40, () => m.Thirsty);
            painted = m.Made;
            Check(m.Thirsty && pump.Litres == 0 && m.Thirst == "Acabou a tinta da bomba" && m.DryPump == pump, "sem tinta, a cabine para: " + m.Thirst);
            yield return Run(10);
            Check(m.Made == painted && m.Thirsty && pump.Refund == Balance.PumpPrice - pump.FillPrice, "e não pinta mais nenhuma");
            money = G.Money;
            int fill = pump.FillPrice;
            Check(G.FillPump(pump) && money - G.Money == fill && pump.Used == 0 && !G.FillPump(pump), $"enche-se por {fill} €, e cheia não se paga outra vez");
            yield return Run(20, () => m.Made > painted + 1);
            Check(m.Made > painted + 1 && m.Thirst == null && Coated(m.LastOut(C(11, 7)), 0) > 0.999f, "com tinta outra vez, continua");

            // Mudar de cor a meio: a de dentro acaba com a cor antiga.
            yield return Run(10, () => !m.Core.HasRoom);
            yield return Run(1.5f);
            var was = m.LastOut(C(11, 7));
            int made = m.Made;
            G.InkPump(pump, 2);
            yield return Run(10, () => m.Made > made + 2);
            Check(Coated(m.LastOut(C(11, 7)), 2) > 0.999f && m.bp.steps[0].color == 2 && was != null, "muda de cor quando a bomba muda");

            // A saída tapada.
            G.RemoveEntity(G.grid[C(11, 7)]);
            yield return Run(15);
            made = m.Made;
            Check(m.Core.Blocked, "sem tapete à saída, para e diz que a saída está tapada");
            yield return Run(10);
            Check(m.Made <= made + 1, "e não perde peças");
            G.PlaceBelts(Way(C(11, 7), C(12, 7)), true);
            yield return Run(20);
            Check(!m.Core.Blocked && m.Made > made + 2, "com o tapete outra vez, continua");

            // Guardar e abrir.
            string sheet = Sheet();
            G.Save();
            float left = pump.Used;
            yield return Crash();
            m = Cabin;
            Check(left > 0 && Mathf.Abs(G.grid.entities.OfType<Pump>().First().Used - left) < 0.001f, "a tinta que falta guarda-se com a fábrica");
            Check(m != null && m.cells.Count == 4 && m.bp == MachineBlueprint.Booth(2) && m.Refund == Balance.BoothPrice, "volta a abrir com a cor e o sítio");
            Check(Sheet() == sheet, "e o resto da fábrica igual: " + Difference(sheet, Sheet()));
            Check(G.library.items.Count == kept && !G.library.items.Exists(b => b.IsBooth), "não entra na lista de máquinas do jogador");

            // Mudar de sítio, guardar a linha e virá-la.
            G.CutTubes(On(Way(C(10, 5), C(10, 7))));
            money = G.Money;
            foreach (int rot in new[] { 0, 2, 3, 1 })
            {
                var moved = G.Move(Cabin, C(15, 11), rot) as Machine;
                bool square = moved != null && moved.cells.Count == 4 && moved.cells.All(c => G.grid[c] == moved);
                if (!square || G.Money != money) Check(false, $"mudar de sítio virada para {rot}");
            }
            Check(Cabin.bp.steps[0].color == 2 && G.Money == money, "muda-se de sítio e vira-se de graça, com a mesma cor");
            var at = Cabin.center;
            var line = G.StoreLine(0, new RectInt(at.x - 1, at.y - 1, 4, 4));
            Check(line != null && Cabin == null && G.PutLine(line, 0, line.HomeSpot, 1) && Cabin != null && Cabin.cells.Count == 4 && Cabin.bp.steps[0].color == 2, "guarda-se com a linha e volta virada");
            money = G.Money;
            var gone = Cabin;
            G.RemoveEntity(gone);
            Check(G.Money == money + Balance.BoothPrice && gone.cells.All(c => G.grid[c] == null), "apagada, devolve o que custou e deixa as células livres");

            // Todas as formas e materiais, em todas as direções, com as seis cores.
            foreach (var e in G.grid.entities.Where(e => e.Removable && !(e is Dock)).ToList()) G.RemoveEntity(e);
            SetMoney(50000);
            var forms = ((RawForm[])System.Enum.GetValues(typeof(RawForm))).Select(f => (f.ToString(), PartShape.Raw(new RawKind(f, Substance.Madeira)))).ToList();
            forms.Add(("chapa de ferro", PartShape.Raw(new RawKind(RawForm.Chapa, Substance.Ferro))));
            forms.Add(("cubo de alumínio", PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Alumínio))));
            RobotArm.Longest = 1;
            jumps = 0;
            for (int i = 0; i < forms.Count; i++)
            {
                var (name, raw) = forms[i];
                int rot = i % 4, color = i % 6;
                last.Clear();
                var from = C(8, 8);
                var b = G.PlaceMachine(MachineBlueprint.Booth(color), from, rot);
                if (b == null) { Check(false, $"{name}: não coube virada para {rot}"); continue; }
                b.free = color;
                G.PlaceBelts(Way(b.OutCell(0), b.OutCell(0) + Dir.Cell(rot) * 3), true);
                G.tubes.Refresh();
                if (Booth.Refuses(raw) is string no) { Check(false, $"{name}: {no}"); G.RemoveEntity(b); continue; }
                var piece = new PartItem(raw, G.world);
                piece.t.position = FactoryGrid.World(from) - Dir.World(rot) * 0.5f + Vector3.up;
                b.Reserve(piece, from);
                b.Enter(piece, from, rot, 0);
                yield return Run(8, () => b.Made > 0 && b.Core.Empty);
                var made1 = b.LastOut(b.OutCell(0));
                bool ok = made1 != null && Coated(made1, color) > 0.999f && Mathf.Abs(made1.volume - raw.volume) < 1e-4f;
                if (!ok) Check(false, $"{name}, virada para {rot}: {(made1 == null ? "não saiu" : $"pintada {Coated(made1, color):0.000}")}");
                foreach (var e in G.grid.entities.Where(e => e is Belt || e is Machine).ToList()) G.RemoveEntity(e);
            }
            Check(true, $"{forms.Count} peças diferentes, nas quatro direções, saem inteiras e pintadas");
            Check(RobotArm.Longest < 1.001f, $"o braço chega a todas sem esticar ({RobotArm.Longest:0.000})");

            // Só o topo, ou só os lados.
            foreach (int faces in new[] { 1, 2 })
            {
                var half = G.PlaceMachine(MachineBlueprint.Booth(3, faces), C(8, 8), 1);
                G.PlaceBelts(Way(C(10, 8), C(13, 8)), true);
                var piece = new PartItem(PartShape.Raw(RawForm.Cubo), G.world);
                half.free = 3;
                G.tubes.Refresh();
                half.Reserve(piece, C(8, 8));
                half.Enter(piece, C(8, 8), 1, 0);
                yield return Run(6, () => half.Made > 0 && half.Core.Empty);
                float part = Coated(half.LastOut(C(10, 8)), 3);
                Check(faces == 1 ? part > 0.1f && part < 0.25f : part > 0.6f && part < 0.75f, $"pinta só {(faces == 1 ? "o topo" : "os lados")} ({part:0.00} da peça)");
                Check(MachineBlueprint.BoothOf(half.bp.id) == half.bp, "e guarda-se assim");
                foreach (var e in G.grid.entities.Where(e => e is Belt || e is Machine).ToList()) G.RemoveEntity(e);
            }

            // Areia passa sem tinta. Uma peça alta de mais fica à porta.
            var g = G.PlaceMachine(MachineBlueprint.Booth(0), C(8, 8), 1);
            G.PlaceBelts(Way(C(10, 8), C(13, 8)), true);
            var sand = new PartItem(PartShape.Raw(RawKind.Sand), G.world);
            g.free = 0;
            G.tubes.Refresh();
            g.Reserve(sand, C(8, 8));
            g.Enter(sand, C(8, 8), 1, 0);
            yield return Run(6, () => g.Made > 0 && g.Core.Empty);
            Check(g.LastOut(C(10, 8)) is PartShape s && Coated(s, 0) == 0, "a areia passa sem se pintar");
            var cube = PartShape.Raw(RawForm.Cubo);
            var joint = Joint.MakeCached(cube, cube, new ToolStep { type = ToolType.Junta, face = JointFace.Topo });
            var tower = new PartItem(joint.main, G.world);
            Check(joint.problem == null && !g.Takes(tower, C(8, 8)) && Booth.Refuses(joint.main) != null, "duas caixas empilhadas não cabem: " + Booth.Refuses(joint.main));
            g.Refuse(tower, C(8, 8));
            Check(g.Refusing != null, "e a máquina diz porquê");
            tower.Destroy();
        }
    }
}
