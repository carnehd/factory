using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A cola passa no fundo do buraco, e a pistola chega lá sem atravessar a peça (-parte cola).</summary>
        IEnumerator GlueLook()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            g.simSpeed = 0;
            PartShape S(RawForm f, float x, float y, float z) => Dev.GameCheck.Simple(f, Substance.Madeira, x, y, z);
            PartShape block = S(RawForm.Cubo, 0.6f, 0.4f, 0.6f), beam = S(RawForm.Barra, 0.4f, 0.2f, 1f);
            ToolStep Mills(MillPath path, float wide, float deep, float a, float b = 0, float at = 0.5f, float turn = 0) => new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = path, diameter = wide, depth = deep, size = new Vector3(a, 1, b), pos = new Vector3(at, 0.5f, 0.5f), turn = turn };
            PartShape Dug(PartShape from, float wide, float deep, MillPath path = MillPath.Circulo) => Processor.Apply(from, Mills(path, 0.05f, deep, wide, wide)).main;
            var all = new[]
            {
                // nome, peça 1, peça 2, face, quanto entra (0: até bater), fundo do furo
                ("plano", block, S(RawForm.Cubo, 0.3f, 0.2f, 0.3f), JointFace.Topo, 0f, 0f),
                ("raso", Dug(block, 0.7f, 0.07f), S(RawForm.Cilindro, 0.4f, 0.4f, 0.4f), JointFace.Topo, 0f, 0.07f),
                ("fundo", Dug(block, 0.7f, 0.3f), S(RawForm.Cilindro, 0.4f, 0.5f, 0.4f), JointFace.Topo, 0f, 0.3f),
                ("apertado", Dug(block, 0.3f, 0.3f), S(RawForm.Cilindro, 0.16f, 0.5f, 0.16f), JointFace.Topo, 0f, 0.3f),
                ("quadrado", Dug(block, 0.6f, 0.2f, MillPath.Retangulo), S(RawForm.Cubo, 0.3f, 0.4f, 0.3f), JointFace.Topo, 0f, 0.2f),
                ("tampa", Dug(block, 0.7f, 0.2f), S(RawForm.Cubo, 0.56f, 0.1f, 0.56f), JointFace.Topo, 0f, 0f),
                ("barra", Dug(beam, 0.5f, 0.07f), S(RawForm.Cubo, 0.12f, 0.5f, 0.12f), JointFace.Topo, 0f, 0.07f),
                ("frente", block, S(RawForm.Cubo, 0.3f, 0.3f, 0.3f), JointFace.Frente, 0f, 0f),
                ("trás", block, S(RawForm.Cubo, 0.3f, 0.3f, 0.3f), JointFace.Trás, 0f, 0f),
            };
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            foreach (var (name, one, two, face, goes, floor) in all)
            {
                var bp = Dev.GameCheck.Joiner(name, Fixing.Cola, Claw.Dedos);
                (bp.steps[0].face, bp.steps[0].depth) = (face, goes);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var j = Joint.Make(one, two, bp.steps[0]);
                long took = watch.ElapsedMilliseconds;
                Vector3 n = Joint.Normal(face);
                float rim = Mathf.Abs(Vector3.Dot(one.size, n)) * 0.5f;
                float low = j.bead.Max(p => rim - Vector3.Dot(p, n)), high = j.bead.Min(p => rim - Vector3.Dot(p, n));
                log.Add($"      {name}: {j.problem ?? "junta"}, entra {j.depth * 100:0.0}; cola entre {high * 100:0.0} e {low * 100:0.0} cm abaixo da face; a direito {j.upright}, desce {j.sunk * 100:0} e fica a {j.lift * 100:0} cm; {took} ms");
                Check(j.Ok && Mathf.Abs(low - floor) < 0.002f && Mathf.Abs(high - floor) < 0.002f, $"{name}: a cola fica toda a {floor * 100:0} cm de fundo");
                if (!j.Ok) continue;
                // Visto em ponto pequeno, a cola está onde a peça 2 assenta.
                Check(j.bead.All(p => one.Locate(new V3d(p - n * 0.01f)) == Solid.Bsp.Inside), $"{name}: por baixo da cola há sempre peça");

                var m = g.PlaceMachine(bp, C(9, 9), 0);
                g.PlaceBin(m.OutCell(0), 0);
                PartItem a = new PartItem(one, g.world), b = new PartItem(two, g.world);
                m.Reserve(a, m.center); m.Enter(a, m.center, 0, 0);
                m.Reserve(b, m.Second); m.Enter(b, m.Second, 0, 0);
                g.rig.LookAt(new Vector3(9.4f, 0.6f, 9f), 1.25f, 275, 52);
                Root.style.display = UnityEngine.UIElements.DisplayStyle.None;
                yield return Wait(0.4f);
                g.simSpeed = 1;
                bool shows = name is "raso" or "fundo" or "apertado" or "barra" or "frente" or "plano";
                for (int i = 0; i < 16 && m.Core.Processed == 0 && shows; i++) { yield return Wait(0.1f); Shot($"{name}_{i}"); }
                if (shows) { yield return Wait(0.45f); Shot(name + "_feito"); yield return Wait(0.1f); }
                g.simSpeed = 6;
                yield return Until(() => m.Core.Processed > 0, 20);
                Check(m.Core.Processed == 1 && m.Core.Problem == null, $"{name}: juntou. {m.Core.Problem} {m.Core.Far}");
                g.simSpeed = 0;
                g.RemoveThings(new[] { g.grid[m.OutCell(0)], (Entity)m });
                yield return Wait(0.1f);
            }
            // Um furo que atravessa a peça não tem fundo: a cola vai à parede, logo abaixo da borda.
            var holed = Processor.Apply(block, new ToolStep { type = ToolType.Broca, pos = Vector3.one * 0.5f, diameter = 0.24f, amount = 1 }).main;
            var step = new ToolStep { type = ToolType.Junta, fixing = Fixing.Cola, depth = 0.2f };
            var t = Joint.Make(holed, S(RawForm.Cilindro, 0.238f, 0.5f, 0.238f), step);
            log.Add($"      passante: {t.problem ?? "junta"}; cola de {t.bead.Min(p => 0.2f - p.y) * 100:0.0} a {t.bead.Max(p => 0.2f - p.y) * 100:0.0} cm abaixo da face, a {t.bead.Min(p => new Vector2(p.x, p.z).magnitude) * 100:0.0} cm do meio; manchas {t.patches.Count}");
            Check(t.bead.All(p => 0.2f - p.y is > 0.01f and < 0.03f), "furo passante: a cola vai à parede, logo abaixo da borda");
        }
    }
}
