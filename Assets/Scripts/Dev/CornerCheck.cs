using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    public sealed partial class GameCheck
    {
        /// <summary>
        /// Os cantos (-parte cantos): onde a peça não roda, segue virada como vinha até à máquina; nos outros vira com o caminho.
        /// Em nenhum se endireita ou salta depois de sair.
        /// </summary>
        IEnumerator CornerRules()
        {
            var cube = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            PartShape Do(PartShape s, params ToolStep[] steps) { foreach (var t in steps) s = Processor.Apply(s, t).main; return s; }
            // Uma pequena, para ver se salta para o meio do tapete ao sair das esferas.
            var small = Do(cube, new ToolStep { type = ToolType.Lamina, tilt = 90, pos = Vector3.one * 0.35f }, new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 90, pos = Vector3.one * 0.35f }, new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 35, pos = new Vector3(0.6f, 0.5f, 0.6f) });
            // A tábua com um bico cortado: comprida, e diferente de todos os lados.
            var plank = Do(PartShape.Raw(new RawKind(RawForm.Tábua, Substance.Madeira)), new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 35, pos = new Vector3(0.6f, 0.5f, 0.6f) });
            Debug.Log($"[Ensaio] peças: {plank.size} com o peso em {Heart(plank):0.000}, e {small.size} em {Heart(small):0.000}");
            Vector3 Lean(PartItem i) => i.t.rotation * Heart(i.Shape);
            foreach (CornerKind kind in System.Enum.GetValues(typeof(CornerKind)))
            {
                bool spins = kind != CornerKind.Elevacao && kind != CornerKind.Esferas;
                var bad = new List<string>();
                int fine = 0, tried = 0;
                foreach (var belt in new[] { ConveyorKind.Atual, ConveyorKind.Rolos, ConveyorKind.Borracha })
                foreach (var shape in new[] { plank, small })
                foreach (int side in new[] { 1, -1 })
                for (int d = 0; d < 4; d += belt == ConveyorKind.Atual ? 1 : 3)
                {
                    // As pequenas não andam nos rolos.
                    if (shape == small && belt == ConveyorKind.Rolos) continue;
                    tried++;
                    Clean();
                    SetMoney(9000);
                    int o = d + side & 3;
                    Vector2Int at = C(10, 7), f = Dir.Cell(d), g = Dir.Cell(o);
                    G.build.Kind = belt;
                    G.build.Corner = kind;
                    G.PlaceBelts(Way(at - f * 3, at, at + g * 3), true);
                    G.build.Kind = default;
                    G.build.Corner = default;
                    var m = G.PlaceMachine(new MachineBlueprint { id = "ensaio-canto", name = "Corte", steps = { new ToolStep { type = ToolType.Lamina, made = Vector3.one } } }, at + g * 4, o);
                    G.RefreshBelts();
                    G.belts.Runs.Dirty = true;
                    var item = Load(shape, at - f * 3, d);
                    Vector3 first = Lean(item), last = first, was = item.t.position;
                    float hop = 0, turn = 0, late = 0;
                    PartShape got = null;
                    Vector3 leaving = first;
                    yield return Run(18, () => got != null, () =>
                    {
                        got = m.Core.came[0];
                        if (got != null) return;
                        var now = Lean(item);
                        hop = Mathf.Max(hop, Vector3.Distance(item.t.position, was));
                        turn = Mathf.Max(turn, Vector3.Angle(now, last));
                        // Já fora do canto não roda mais nada.
                        if (Vector3.Dot(item.t.position - FactoryGrid.World(at), Dir.World(o)) > 0.52f) { if (late < 0) late = 0; else late = Mathf.Max(late, Vector3.Angle(now, leaving)); }
                        else leaving = now;
                        (last, was) = (now, item.t.position);
                    });
                    var want = spins ? Quaternion.Euler(0, side * 90, 0) * first : first;
                    float off = Vector3.Angle(last, want), into = got == null ? 180 : Vector3.Angle(Dir.Yaw(o) * Heart(got), last);
                    if (got != null && off < 2 && late < 2 && turn < 12 && hop < 0.09f && into < 2) fine++;
                    else bad.Add($"{belt}, {(shape == plank ? "tábua" : "pequena")}, {(side == 1 ? "direita" : "esquerda")}, {d}: fica a {off:0.0}°, roda {late:0.0}° depois de sair, {turn:0.0}° e {hop:0.00} m por passo, {into:0.0}° na máquina{(got == null ? ", não chegou" : "")}");
                }
                Check(fine == tried, $"{kind}: {(spins ? "a peça vira com o caminho" : "a peça não roda, e entra na máquina virada como vinha")} ({fine} de {tried}) {string.Join(" | ", bad.Take(3))}");
            }

            // Dois cantos seguidos, sem tapete no meio.
            Clean();
            G.build.Corner = CornerKind.Elevacao;
            G.PlaceBelts(Way(C(6, 6), C(9, 6), C(9, 7), C(13, 7)), true);
            G.build.Corner = default;
            G.RefreshBelts();
            var two = Load(plank, C(6, 6), 1);
            Vector3 start = Lean(two);
            yield return Run(12, () => two.t.position.x > 11.5f);
            Check(two.t.position.x > 11.4f && Vector3.Angle(start, Lean(two)) < 2, $"dois cantos seguidos deixam-na na mesma ({Vector3.Angle(start, Lean(two)):0.0}°)");

            // Gravar com a peça a meio do canto, e abrir.
            foreach (bool old in new[] { false, true })
            {
                Clean();
                G.build.Corner = CornerKind.Esferas;
                G.PlaceBelts(Way(C(6, 6), C(9, 6), C(9, 10)), true);
                G.build.Corner = default;
                G.RefreshBelts();
                var one = Load(plank, C(6, 6), 1);
                yield return Run(12, () => one.t.position.x > 8.8f);
                Vector3 lean = Lean(one), spot = one.t.position;
                // As versões de antes gravavam a forma por virar.
                if (old) { one.Settle(-Mathf.RoundToInt(-one.twist / 90)); one.twist = 0; }
                G.Save(true);
                yield return Crash();
                yield return null;
                var back = ((Belt)G.grid[C(9, 6)]).on.Select(r => r.item).FirstOrDefault();
                bool same = back != null && Vector3.Angle(Lean(back), lean) < 2 && Vector3.Distance(back.t.position, spot) < 0.05f;
                if (back != null) yield return Run(12, () => back.t.position.z > 8.5f);
                Check(same && Vector3.Angle(Lean(back), lean) < 2 && back.twist == 0, old ? "uma gravação de antes, com a peça a meio do canto, também sai sem rodar" : "gravada a meio do canto, abre no mesmo sítio e sai sem rodar");
            }
            Clean();
        }

        /// <summary>O meio da pele da peça, em relação ao meio dela: diz para onde está virada.</summary>
        static Vector3 Heart(PartShape s)
        {
            if (hearts.TryGetValue(s, out var known)) return known;
            var v = s.Mesh.vertices;
            var tr = s.Mesh.triangles;
            Vector3 sum = Vector3.zero;
            float all = 0;
            for (int i = 0; i < tr.Length; i += 3)
            {
                Vector3 a = v[tr[i]], b = v[tr[i + 1]], c = v[tr[i + 2]];
                float area = Vector3.Cross(b - a, c - a).magnitude;
                sum += (a + b + c) / 3 * area;
                all += area;
            }
            sum /= all;
            return hearts[s] = new Vector3(sum.x, 0, sum.z);
        }
        static readonly Dictionary<PartShape, Vector3> hearts = new Dictionary<PartShape, Vector3>();
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Os quatro cantos lado a lado, como na imagem que ele mandou (-parte cantos), em quatro momentos.</summary>
        IEnumerator CornerLook()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            var kinds = new[] { CornerKind.Elevacao, CornerKind.Prato, CornerKind.Esferas, CornerKind.Desviador };
            for (int i = 0; i < 4; i++)
            {
                int x = 5 + i * 3, z = 5 + i;
                g.PlaceFeeder(new RawKind(RawForm.Tábua, Substance.Madeira), 12, C(x, z + 7), 2);
                g.build.Kind = ConveyorKind.Borracha;
                g.build.Corner = kinds[i];
                g.PlaceBelts(Enumerable.Range(0, 7).Select(k => C(x, z + 6 - k)).Concat(Enumerable.Range(1, 21 - x).Select(k => C(x + k, z))).ToList(), true);
                g.PlaceBin(C(22, z), 1);
            }
            g.build.Kind = default;
            g.build.Corner = default;
            g.RefreshBelts();
            g.rig.LookAt(new Vector3(11.5f, 0.4f, 7), 11, 20, 52);
            g.SetSpeed(1);
            yield return Wait(9);
            for (int n = 0; n < 4; n++) { Shot("cantos_" + n); yield return Wait(0.45f); }
            g.rig.LookAt(new Vector3(5.6f, 0.5f, 5.2f), 4, 20, 46);
            yield return Wait(1);
            for (int n = 0; n < 4; n++) { Shot("elevacao_" + n); yield return Wait(0.55f); }
            g.rig.LookAt(new Vector3(11.6f, 0.5f, 7.2f), 4, 20, 46);
            yield return Wait(1);
            for (int n = 0; n < 4; n++) { Shot("esferas_" + n); yield return Wait(0.55f); }
            Check(true, "imagens dos cantos");
        }
    }
}
