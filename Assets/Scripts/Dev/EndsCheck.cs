using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>Rebites, parafusos e pinça macia na máquina de juntar (-parte fixar): o que cada um aceita, e a trabalhar nos quatro sentidos.</summary>
    public sealed partial class GameCheck
    {
        internal static PartShape Simple(RawForm f, Substance m, float x, float y, float z)
        {
            var p = PairPart.Generic(f, m);
            p.size = new Vector3(x, y, z);
            return p.Flat(null, null);
        }

        internal static ToolStep With(Fixing f, Claw c = Claw.Dedos, JointFace at = JointFace.Topo) => new ToolStep { type = ToolType.Junta, fixing = f, face = at, claw = c };
        internal static MachineBlueprint Joiner(string name, Fixing f, Claw c = Claw.Dedos) { var b = new MachineBlueprint { name = name, color = 1 }; b.steps.Add(With(f, c)); return b; }

        IEnumerator FixRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(18, 30);
            PartShape sheet = Simple(RawForm.Chapa, Substance.Alumínio, 0.6f, 0.04f, 0.6f), strip = Simple(RawForm.Chapa, Substance.Alumínio, 0.6f, 0.04f, 0.3f), thick = Raw(RawForm.Chapa, Substance.Alumínio),
                iron = Simple(RawForm.Chapa, Substance.Ferro, 0.6f, 0.04f, 0.3f), block = Simple(RawForm.Cubo, Substance.Madeira, 0.3f, 0.3f, 0.3f), plate = Simple(RawForm.Chapa, Substance.Ferro, 0.6f, 0.06f, 0.6f),
                cup = Simple(RawForm.Cilindro, Substance.Vidro, 0.2f, 0.3f, 0.2f), jar = Simple(RawForm.Cilindro, Substance.Vidro, 0.4f, 0.3f, 0.4f), pane = Simple(RawForm.Chapa, Substance.Vidro, 0.6f, 0.06f, 0.6f);
            void Says(string what, PartShape a, PartShape b, ToolStep s, string no)
            {
                var j = Joint.Make(a, b, s);
                Check(no == null ? j.Ok : !j.Ok && j.problem.Contains(no), $"{what}: {j.problem ?? "junta"}");
            }
            Says("rebites, duas chapas de 4 cm", sheet, strip, With(Fixing.Rebites), null);
            Says("rebites, chapas inteiras", thick, thick, With(Fixing.Rebites), "até 8 cm de grossura, e as duas juntas têm 16");
            Says("rebites com ferro", sheet, iron, With(Fixing.Rebites), "só juntam chapas de alumínio");
            Says("rebites de lado", sheet, strip, With(Fixing.Rebites, Claw.Dedos, JointFace.Frente), "por cima");
            Says("parafusos, madeira em ferro", plate, block, With(Fixing.Parafusos), null);
            Says("parafusos, alumínio em madeira", block, strip, With(Fixing.Parafusos), null);
            Says("parafusos no vidro", plate, cup, With(Fixing.Parafusos), "não entram no vidro");
            Says("pinça macia, copo", pane, cup, With(Fixing.Cola, Claw.Macia), null);
            Says("pinça macia, frasco largo", pane, jar, With(Fixing.Cola, Claw.Macia), "abre até 26 cm");
            Says("pinça macia, madeira", pane, block, With(Fixing.Cola, Claw.Macia), "só pega em vidro");
            Check(Claws.Refuses(cup, Claw.Ventosas) != null, "as ventosas não pegam no copo, a pinça macia pega");

            var rv = Joint.Make(sheet, strip, With(Fixing.Rebites)).rivets;
            Check(rv.at.Count == 3 && rv.pins.Count == 4 && rv.thick.All(t => Mathf.Abs(t - 0.08f) < 0.001f), $"três rebites e quatro pinos; a pilha mede {rv.thick[0] * 100:0.00} cm");
            Check(rv.at.All(p => Mathf.Abs(p.x) < 0.3f && Mathf.Abs(p.z) < 0.15f), "os rebites ficam dentro das duas chapas: " + string.Join(" ", rv.at.Select(p => $"({p.x:0.00};{p.z:0.00})")));

            int glue = Tools.Cost(With(Fixing.Cola));
            Check(Tools.Cost(With(Fixing.Rebites)) == glue + 90 && Tools.Cost(With(Fixing.Parafusos)) == glue + 60 && Tools.Cost(With(Fixing.Cola, Claw.Macia)) == glue + 70, "os preços: mais 90, 60 e 70 €");
            var read = JsonUtility.FromJson<MachineBlueprint>(JsonUtility.ToJson(Joiner("a", Fixing.Rebites, Claw.Macia)));
            Check(read.steps[0].fixing == Fixing.Rebites && read.steps[0].claw == Claw.Macia, "a fixação e a garra guardam-se com o desenho");
            Check((int)Fixing.Encaixe == 3 && (int)Claw.Íman == 2, "os desenhos de antes ficam com o que tinham");

            string wrong = "";
            foreach (var (name, fix, claw, one, two) in new[] { ("rebites", Fixing.Rebites, Claw.Dedos, sheet, strip), ("parafusos", Fixing.Parafusos, Claw.Dedos, plate, block), ("macia", Fixing.Cola, Claw.Macia, pane, cup) })
            {
                RobotArm.Longest = 1;
                for (int rot = 0; rot < 4; rot++)
                {
                    var m = G.PlaceMachine(Joiner(name, fix, claw), C(9, 15), rot);
                    G.PlaceBin(m.OutCell(0), 0);
                    PartItem a = new PartItem(one, G.world), b = new PartItem(two, G.world);
                    if (!m.Takes(b, m.Second)) wrong += $"{name} {rot}: não aceita {m.Refusing}; ";
                    Give(m, m.center, rot, a);
                    Give(m, m.Second, rot, b);
                    PartShape last = null;
                    float t = 0;
                    yield return Run(30, () => m.Core.Processed == 1, () => { t += Step; if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; });
                    yield return Run(2, null, () => { if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; });
                    if (m.Core.Processed != 1 || m.Core.Problem != null || last == null || last.bodies.Count != 2) wrong += $"{name} {rot}: {m.Core.Processed} {m.Core.Problem} {m.Core.Far}; ";
                    if (rot == 0) Debug.Log($"[Jogo] certo: {name}: junta em {t:0.0} s, e o cartão diz {m.bp.CycleTime(Substance.Ferro):0.0} s");
                    G.RemoveThings(new[] { G.grid[m.OutCell(0)], (Entity)m });
                }
                Check(RobotArm.Longest < 1.001f, $"{name}: o braço não estica ({RobotArm.Longest:0.000})");
            }
            Check(wrong == "", "nos quatro sentidos juntam. " + wrong);
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Escolher rebites, parafusos e a pinça macia na Oficina, e vê-los a trabalhar (-parte fixar).</summary>
        IEnumerator FixClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.simSpeed = 0;
            yield return NewDesign();
            yield return Wait(0.5f);
            yield return ClickUi("kind-join");
            yield return Wait(0.6f);
            foreach (var f in new[] { Fixing.Parafusos, Fixing.Rebites })
            {
                int before = w.Draft.Cost;
                yield return ClickUi("ws-fix-" + f);
                yield return Wait(0.8f);
                Check(w.Draft.steps[0].fixing == f && Root.Q("ws-fix-" + f).ClassListContains("on"), $"um clique escolhe {f}: {before} € e agora {w.Draft.Cost} €");
                Shot("oficina_" + f);
                yield return Wait(0.2f);
            }
            yield return ClickUi("ws-claw-Macia");
            yield return Wait(0.6f);
            Check(w.Draft.steps[0].claw == Claw.Macia, "e a pinça macia");
            Shot("oficina_macia");
            yield return Wait(0.2f);
            g.CloseWorkshop(null);
            yield return Wait(0.4f);

            PartShape S(RawForm f, Substance m, float x, float y, float z) => Dev.GameCheck.Simple(f, m, x, y, z);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            var all = new[]
            {
                ("rebites", Fixing.Rebites, Claw.Dedos, S(RawForm.Chapa, Substance.Alumínio, 0.6f, 0.04f, 0.6f), S(RawForm.Chapa, Substance.Alumínio, 0.6f, 0.04f, 0.3f)),
                ("parafusos", Fixing.Parafusos, Claw.Dedos, S(RawForm.Chapa, Substance.Ferro, 0.6f, 0.06f, 0.6f), S(RawForm.Cubo, Substance.Madeira, 0.3f, 0.3f, 0.3f)),
                ("macia", Fixing.Cola, Claw.Macia, S(RawForm.Chapa, Substance.Vidro, 0.6f, 0.06f, 0.6f), S(RawForm.Cilindro, Substance.Vidro, 0.2f, 0.3f, 0.2f))
            };
            g.ResizeWarehouse(26, 24);
            foreach (var (name, fix, claw, one, two) in all)
            {
                var m = g.PlaceMachine(Dev.GameCheck.Joiner(name, fix, claw), C(9, 9), 0);
                g.PlaceBin(m.OutCell(0), 0);
                PartItem a = new PartItem(one, g.world), b = new PartItem(two, g.world);
                m.Reserve(a, m.center); m.Enter(a, m.center, 0, 0);
                m.Reserve(b, m.Second); m.Enter(b, m.Second, 0, 0);
                // De frente, do lado da entrada.
                g.rig.LookAt(new Vector3(8.8f, 0.3f, 8.55f), 2.1f, 24, 22);
                yield return Wait(0.6f);
                g.simSpeed = 1;
                for (int i = 0; i < 22 && m.Core.Processed == 0; i++) { yield return Wait(0.42f); Shot($"{name}_{i}"); }
                yield return Until(() => m.Core.Processed > 0, 20);
                Check(m.Core.Processed == 1 && m.Core.Problem == null, $"{name}: juntou. {m.Core.Problem}");
                g.simSpeed = 0;
                g.RemoveThings(new[] { g.grid[m.OutCell(0)], (Entity)m });
                yield return Wait(0.2f);
            }
        }
    }
}
