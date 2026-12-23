using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>O lampião de ponta a ponta (-parte lampiao).</summary>
    public sealed partial class GameCheck
    {
        static string Cm(PartShape s) => $"{s.size.x * 100:0.#} × {s.size.z * 100:0.#} × {s.size.y * 100:0.#} cm";

        IEnumerator LanternRecipe()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var pieces = Lantern.Pieces();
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
            }
            Debug.Log("[Jogo] tempo das peças: " + clock.ElapsedMilliseconds + " ms");
            var parts = pieces.ConvertAll(p => p.Make());
            foreach (var (name, _, j) in Lantern.Build(parts))
                Check(j.Ok, $"{name}: {(j.Ok ? "encaixa" : j.problem)} Entra {j.depth * 100:0.#} cm, toca em {j.contact:0} cm², fica com {Cm(j.main)}");
            yield return null;
            // Que passos se podem esquecer sem o jogo dar por isso.
            for (int k = 0; k < pieces.Count; k++)
                for (int i = 0; i < pieces[k].steps.Length; i++)
                {
                    var s = PartShape.Raw(pieces[k].raw);
                    for (int n = 0; n < pieces[k].steps.Length; n++) if (n != i) s = Processor.Apply(s, pieces[k].steps[n]).main;
                    Debug.Log($"[Jogo] medida: {pieces[k].name} sem o passo {i + 1} ({pieces[k].steps[i].type}): {s.Similarity(parts[k]) * 100:0.0}%");
                }
            Debug.Log("[Jogo] tempo total: " + clock.ElapsedMilliseconds + " ms");
            yield return LanternLine(pieces);
        }

        PartShape came;

        /// <summary>Uma máquina a sério, com tapetes: entram estas peças e fica em came o que saiu.</summary>
        IEnumerator Work(MachineBlueprint bp, PartShape one, PartShape two = null, int ink = -1)
        {
            Clean();
            SetMoney(20000);
            came = null;
            var m = G.PlaceMachine(bp, C(9, 7), 1);
            if (m == null) { Check(false, bp.name + ": não coube"); yield break; }
            Vector2Int to = m.OutCell(0);
            G.PlaceBelts(Way(C(6, 7), C(8, 7)));
            G.PlaceBelts(Way(to, to + new Vector2Int(5, 0)), true);
            if (two != null) G.PlaceBelts(Way(C(6, 8), C(8, 8)));
            if (ink >= 0) { G.PlacePump(ink, C(10, 5), 0); G.PlaceTube(Way(C(10, 5), C(10, 7)), TubeKind.Plástico); }
            Load(one, C(7, 7), 1);
            if (two != null) Load(two, C(7, 8), 1);
            RobotArm.Longest = 1;
            yield return Run(90, () => m.Made > 0);
            if (m.Made == 0) { Check(false, $"{bp.name}: não acabou. {m.Refusing} {m.Core.Problem} {m.Thirst}"); yield break; }
            float arm = RobotArm.Longest;
            // O braço ainda estica em alguns sítios: é outra tarefa, aqui só se regista.
            if (arm > 1.02f) Debug.Log($"[Jogo] medida: {bp.name}: o braço estica até {arm:0.00}");
            yield return Run(3);
            came = m.LastOut(to);
        }

        IEnumerator LanternLine(System.Collections.Generic.List<Lantern.Piece> pieces)
        {
            var o = G.orders.Current;
            Check(o.title == Lantern.Title && o.parts.Length == 7 && o.stages.Length == 5, "o lampião é o pedido que aparece logo");
            var made = new System.Collections.Generic.List<PartShape>();
            foreach (var p in pieces)
            {
                var bp = new MachineBlueprint { name = p.name, rawForm = p.raw.form, rawOf = p.raw.substance };
                bp.steps.AddRange(p.steps);
                yield return Work(bp, PartShape.Raw(p.raw));
                var near = came != null ? Lantern.Closest(o, came, false) : default;
                Check(near.ok && near.name == p.name, $"{p.name}: sai da máquina e o jogo reconhece-a ({near.name}, {near.best * 100:0}%)");
                made.Add(came);
            }
            if (made.Contains(null)) yield break;
            IEnumerator Coat(PartShape s, int ink) => Work(MachineBlueprint.Booth(ink), s, null, ink);
            IEnumerator Add(PartShape a, PartShape b, Fixing f, string name)
            {
                var bp = new MachineBlueprint { name = name, steps = { Lantern.Fix(f) } };
                foreach (var s in new[] { a, b }) bp.pair.Add(PairPart.Generic(RawForm.Cubo, s.substance));
                yield return Work(bp, a, b);
                var near = came != null ? Lantern.Closest(o, came, true) : default;
                Check(near.ok && near.name == name, $"{name}: a máquina junta e o jogo reconhece ({near.name}, {near.best * 100:0}%)");
            }
            yield return Coat(made[0], Lantern.Green);
            Check(came != null && Coated(came, Lantern.Green) > 0.999f, "a base sai verde da cabine");
            yield return Add(came, made[1], Fixing.Encaixe, "Base com anel");
            if (came == null) yield break;
            yield return Add(came, made[2], Fixing.Encaixe, "Pé");
            var foot = came;
            yield return Add(made[5], made[6], Fixing.Pregos, "Tampa com puxador");
            if (came == null) yield break;
            yield return Coat(came, Lantern.Red);
            var top = came;
            Check(top != null && Coated(top, Lantern.Red) > 0.999f, "a tampa sai vermelha da cabine");
            yield return Add(made[3], made[4], Fixing.Encaixe, "Prato com copo");
            if (came == null || top == null) yield break;
            yield return Add(came, top, Fixing.Cola, "Cabeça");
            if (came == null || foot == null) yield break;
            yield return Add(foot, came, Fixing.Solda, Lantern.Title);
            if (came == null) yield break;
            int money = G.Money, done = G.orders.done.Count;
            Check(!G.Deliver(made[3]) && G.orders.Current == o, "uma peça solta não conta como lampião");
            Check(G.Deliver(came) && G.orders.done.Count == done + 1 && G.Money >= money + o.price, "o lampião montado é aceite e pago");
            G.Save(true);
            yield return Crash();
            Check(G.orders.Current.title != Lantern.Title && G.orders.done.Exists(d => d.title == Lantern.Title), "depois de reabrir continua feito, e não volta a aparecer");
        }
    }
}
