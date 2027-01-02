using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    public sealed partial class GameCheck
    {
        /// <summary>
        /// A mesa de rodas das divisões e junções (-parte rodas): as peças saem para os três lados sem saltos, viradas com o caminho, e as
        /// rodas que têm uma peça em cima apontam sempre para onde ela vai.
        /// </summary>
        IEnumerator SwivelRules()
        {
            Crowd.Everything = true;
            var plank = Processor.Apply(PartShape.Raw(new RawKind(RawForm.Tábua, Substance.Madeira)), new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 35, pos = new Vector3(0.6f, 0.5f, 0.6f) }).main;
            Vector3 Lean(PartItem i) => i.t.rotation * Heart(i.Shape);
            var at = C(10, 7);
            RealSwivel Table() => G.belts.Runs.TableAt(at);

            // Uma entrada e três saídas, como na imagem dele, para os quatro lados.
            foreach (var kind in new[] { ConveyorKind.Atual, ConveyorKind.Rolos, ConveyorKind.Borracha, ConveyorKind.Modular })
            {
                var bad = new List<string>();
                var left = new HashSet<int>();
                int fine = 0;
                for (int d = 0; d < 4; d++)
                {
                    Clean();
                    SetMoney(9000);
                    G.build.Kind = kind;
                    Vector2Int f = Dir.Cell(d), g = Dir.Cell(d + 1);
                    G.PlaceBelts(Way(at - f * 3, at + f * 3), true);
                    G.PlaceBelts(Way(at, at + g * 3), true);
                    G.PlaceBelts(Way(at, at - g * 3), true);
                    G.build.Kind = default;
                    G.RefreshBelts();
                    G.belts.Runs.Dirty = true;
                    for (int n = 0; n < 3; n++)
                    {
                        var item = Load(plank, at - f * 3, d);
                        Vector3 first = Lean(item), last = first, was = item.t.position;
                        float hop = 0, turn = 0, off = 0;
                        int seen = 0, way = -1;
                        yield return Run(12, () => way >= 0, () =>
                        {
                            G.belts.Show(Step);
                            var now = Lean(item);
                            var p = item.t.position;
                            hop = Mathf.Max(hop, Vector3.Distance(p, was));
                            turn = Mathf.Max(turn, Vector3.Angle(now, last));
                            var go = p - was;
                            go.y = 0;
                            // A roda debaixo do meio da peça aponta para onde ele vai. Logo ao passar o meio ainda se está a virar.
                            if (Table() is RealSwivel t && go.magnitude > 0.002f && Mathf.Abs(p.x - at.x) < 0.42f && Mathf.Abs(p.z - at.y) < 0.42f && (p - was).normalized is var heading)
                            {
                                float face = t.Facing(p, out float away), wrong = Mathf.Abs(Mathf.DeltaAngle(face * 2, Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg * 2)) / 2;
                                if (away < 0.1f && Vector3.Distance(p, new Vector3(at.x, p.y, at.y)) > 0.12f) { off = Mathf.Max(off, wrong); seen++; }
                            }
                            (last, was) = (now, p);
                            for (int e = 0; e < 4; e++) if (e != Dir.Opposite(d) && Vector3.Dot(p - FactoryGrid.World(at), Dir.World(e)) > 1.6f) way = e;
                        });
                        float rest = way < 0 ? 180 : Vector3.Angle(Quaternion.Euler(0, Mathf.DeltaAngle(d * 90, way * 90), 0) * first, Lean(item));
                        left.Add(way < 0 ? -1 : (way - d) & 3);
                        if (way >= 0 && rest < 2 && turn < 16 && hop < 0.09f && off < 25 && seen > 3) fine++;
                        else bad.Add($"{d}, saída {way}: fica a {rest:0.0}°, {turn:0.0}° e {hop:0.000} m por passo, rodas a {off:0.0}° em {seen} passos");
                        G.belts.DropFrom((Belt)G.grid[FactoryGrid.On(0, new Vector2Int(Mathf.RoundToInt(item.t.position.x), Mathf.RoundToInt(item.t.position.z)))]);
                    }
                }
                Check(fine == 12 && left.SetEquals(new[] { 0, 1, 3 }), $"{kind}: sai para os três lados, e as rodas apontam para onde a peça vai ({fine} de 12) {string.Join(" | ", bad.Take(3))}");
            }

            // Vazia, as rodas esperam viradas para quem chega.
            G.belts.Show(3);
            Check(Mathf.Abs(Mathf.DeltaAngle(Table().Facing(FactoryGrid.World(at), out _) * 2, 3 * 90 * 2)) < 2, "sem peças, as rodas voltam a virar-se para a entrada");

            // Junção: de lado e de trás para a mesma saída.
            Clean();
            G.PlaceBelts(Way(at - Dir.Cell(1) * 3, at + Dir.Cell(1) * 3), true);
            G.PlaceBelts(Way(at - Dir.Cell(0) * 3, at), true);
            G.RefreshBelts();
            G.belts.Runs.Dirty = true;
            var side = Load(plank, at - Dir.Cell(0) * 3, 0);
            Vector3 lean = Lean(side), old = side.t.position;
            float worst = 0, most = 0;
            yield return Run(12, () => side.t.position.x > at.x + 1.6f, () =>
            {
                G.belts.Show(Step);
                var go = side.t.position - old;
                most = Mathf.Max(most, go.magnitude);
                if (go.magnitude > 0.002f && Vector3.Distance(side.t.position, new Vector3(at.x, side.t.position.y, at.y)) < 0.4f)
                {
                    float face = Table().Facing(side.t.position, out float away);
                    if (away < 0.1f) worst = Mathf.Max(worst, Mathf.Abs(Mathf.DeltaAngle(face * 2, Mathf.Atan2(go.x, go.z) * Mathf.Rad2Deg * 2)) / 2);
                }
                old = side.t.position;
            });
            Check(side.t.position.x > at.x + 1.5f && worst < 25 && most < 0.09f && Vector3.Angle(Quaternion.Euler(0, 90, 0) * lean, Lean(side)) < 2, $"numa junção também: rodas a {worst:0.0}° no máximo");

            // Quanto custa com muitas à vista.
            Clean();
            for (int z = 2; z < 14; z += 2) for (int x = 3; x < 19; x += 3) { G.PlaceBelts(Way(C(x - 1, z), C(x + 1, z)), true); G.PlaceBelts(Way(C(x, z), C(x, z + 1)), true); }
            G.RefreshBelts();
            G.belts.Show(0.02f);
            int tables = G.grid.entities.OfType<Belt>().Count(b => b.Crossing);
            // A vez mais rápida: as outras medem também o que mais está a correr no computador.
            float Cost()
            {
                float best = 999;
                for (int k = 0; k < 20; k++)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < 10; i++) G.belts.Show(0.02f);
                    best = Mathf.Min(best, (float)watch.Elapsed.TotalMilliseconds / 10);
                }
                return best;
            }
            float with = Cost();
            Crowd.Everything = false;
            float without = Cost();
            Crowd.Everything = true;
            Debug.Log($"[Jogo] {tables} mesas de rodas à vista: {with - without:0.00} ms por imagem, em {with:0.00}");
            Clean();
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A divisão da imagem dele, de perto e de longe, com peças a sair para os três lados (-parte rodas).</summary>
        IEnumerator SwivelLook()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            void Cross(int x, int z, ConveyorKind kind, RawForm form)
            {
                g.PlaceFeeder(new RawKind(form, Substance.Madeira), 30, C(x - 4, z), 1);
                g.build.Kind = kind;
                g.PlaceBelts(Enumerable.Range(-3, 7).Select(k => C(x + k, z)).ToList(), true);
                g.PlaceBelts(Enumerable.Range(0, 4).Select(k => C(x, z + k)).ToList(), true);
                g.PlaceBelts(Enumerable.Range(0, 4).Select(k => C(x, z - k)).ToList(), true);
                g.build.Kind = default;
                foreach (var (c, d) in new[] { (C(x + 4, z), 1), (C(x, z + 4), 0), (C(x, z - 4), 2) }) g.PlaceBin(c, d);
            }
            Cross(7, 8, ConveyorKind.Atual, RawForm.Cubo);
            Cross(17, 8, ConveyorKind.Borracha, RawForm.Tábua);
            Cross(7, 17, ConveyorKind.Rolos, RawForm.Cubo);
            Cross(17, 17, ConveyorKind.Modular, RawForm.Tábua);
            g.RefreshBelts();
            g.SetSpeed(1);
            g.rig.LookAt(new Vector3(7, 0.4f, 8), 3.4f, 45, 50);
            yield return Wait(1);
            Shot("vazia");
            yield return Wait(5);
            for (int n = 0; n < 8; n++) { Shot("cubos_" + n); yield return Wait(0.35f); }
            g.rig.LookAt(new Vector3(17, 0.4f, 8), 3.4f, 45, 50);
            yield return Wait(0.6f);
            for (int n = 0; n < 8; n++) { Shot("tabuas_" + n); yield return Wait(0.35f); }
            g.rig.LookAt(new Vector3(12, 0.4f, 12), 14, 45, 50);
            yield return Wait(1);
            Shot("longe");
            yield return Wait(0.3f);
            g.rig.LookAt(new Vector3(7, 0.4f, 17), 5, 45, 50);
            yield return Wait(1);
            Shot("rolos");
            yield return Wait(0.3f);
            Check(true, "imagens da mesa de rodas");
        }
    }
}
