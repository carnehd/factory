using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>A torre de formas de ponta a ponta (-parte torre).</summary>
    public sealed partial class GameCheck
    {
        IEnumerator TowerRecipe()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var pieces = ShapesTower.Pieces();
            foreach (var p in pieces)
            {
                var s = PartShape.Raw(p.raw);
                string missed = "";
                for (int i = 0; i < p.steps.Length; i++)
                {
                    var r = Processor.Apply(s, p.steps[i]);
                    if (r.missed) missed += " passo " + (i + 1);
                    s = r.main;
                }
                Check(missed == "", $"{p.name}: todos os passos mudam a peça{(missed == "" ? "" : ", menos" + missed)}. {Cm(s)}, {s.polys.Count} faces");
                Debug.Log($"[Jogo] medida: {p.name} {Cm(s)}, {s.volume * 1000:0.0} l");
            }
            var parts = pieces.ConvertAll(p => p.Make());
            var stages = ShapesTower.Build(parts);
            foreach (var t in stages)
            {
                Check(t.joint.Ok, $"{t.name}: {(t.joint.Ok ? "encaixa" : t.joint.problem)} Entra {t.joint.depth * 100:0.#} cm, toca em {t.joint.contact:0} cm², fica com {Cm(t.made)}");
                float inside = Joint.Overlap(t.a, t.joint.second, t.joint.at);
                Debug.Log($"[Jogo] medida: {t.name}: entra {t.joint.depth * 100:0.#}, toca {t.joint.contact:0} cm², {Cm(t.made)}, sobreposto {inside * 1e6:0} cm³");
            }
            Debug.Log("[Jogo] tempo: " + clock.ElapsedMilliseconds + " ms");
            yield return null;
            yield return TowerLine(pieces, stages);
        }

        /// <summary>Tudo outra vez, agora em máquinas a sério: cada uma recebe o que a anterior fez.</summary>
        IEnumerator TowerLine(List<Lantern.Piece> pieces, List<ShapesTower.Stage> stages)
        {
            var o = G.orders.Current;
            Check(o.title == ShapesTower.Title && o.parts.Length == 14 && o.stages.Length == 12, "a torre é o pedido que aparece logo");
            int machines = 0, steps = 0;
            var made = new List<PartShape>();
            foreach (var p in pieces)
            {
                var bp = new MachineBlueprint { name = p.name, rawForm = p.raw.form, rawOf = p.raw.substance };
                bp.steps.AddRange(p.steps);
                machines++;
                steps += p.steps.Length;
                yield return Work(bp, PartShape.Raw(p.raw));
                var near = came != null ? Lantern.Closest(o, came, false) : default;
                Check(near.ok && near.name == p.name, $"{p.name}: sai da máquina e o jogo reconhece-a ({near.name}, {near.best * 100:0}%)");
                made.Add(came);
            }
            if (made.Contains(null)) yield break;
            foreach (int i in new[] { 4, 2, 5, 7, 6 })
            {
                int ink = i switch { 4 => ShapesTower.Blue, 2 => ShapesTower.Red, 5 => ShapesTower.Green, 7 => ShapesTower.White, _ => ShapesTower.Yellow };
                machines++;
                yield return Work(MachineBlueprint.Booth(ink), made[i], null, ink);
                Check(came != null && Coated(came, ink) > 0.999f, $"{pieces[i].name}: sai pintada da cabine");
                made[i] = came;
            }
            if (made.Contains(null)) yield break;
            // A mesma montagem, agora com as peças que saíram das máquinas: os sítios de cada uma já vêm da receita.
            var order = new[] { (11, 10), (8, 12), (-1, -2), (-3, 9), (4, -4), (2, 3), (0, -6), (-7, 1), (-8, 5), (-9, 7), (-10, 6), (-11, 13), (-12, -5) };
            var done = new List<PartShape>();
            for (int k = 0; k < stages.Count; k++)
            {
                PartShape Take(int i) => i >= 0 ? made[i] : done[-i - 1];
                var t = stages[k];
                var bp = new MachineBlueprint { name = t.name, steps = { t.step } };
                PartShape a = Take(order[k].Item1), b = Take(order[k].Item2);
                foreach (var s in new[] { a, b }) bp.pair.Add(PairPart.Generic(RawForm.Cubo, s.substance));
                machines++;
                yield return Work(bp, a, b);
                if (came == null) yield break;
                if (t.roll != null)
                {
                    var turn = new MachineBlueprint { name = t.name + ", a rodar", rawForm = RawForm.Cubo, rawOf = came.substance, steps = { t.roll } };
                    machines++;
                    steps++;
                    yield return Work(turn, came);
                    if (came == null) yield break;
                }
                var near = Lantern.Closest(o, came, true);
                Check(near.ok && near.name == t.name, $"{t.name}: a máquina junta e o jogo reconhece ({near.name}, {near.best * 100:0}%)");
                done.Add(came);
            }
            Debug.Log($"[Jogo] medida: {machines} máquinas, {steps} passos de braço ou forno, {stages.Count} juntas, 5 pinturas");
            int money = G.Money, before = G.orders.done.Count;
            Check(!G.Deliver(made[3]) && G.orders.Current == o, "uma peça solta não conta como torre");
            Check(G.Deliver(came) && G.orders.done.Count == before + 1 && G.Money >= money + o.price, "a torre montada é aceite e paga");
            G.Save(true);
            yield return Crash();
            Check(G.orders.Current.title != ShapesTower.Title && G.orders.done.Exists(d => d.title == ShapesTower.Title), "depois de reabrir continua feita, e não volta a aparecer");
        }
    }
}
