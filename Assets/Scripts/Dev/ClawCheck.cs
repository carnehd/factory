using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>As garras de juntar (-parte garras): em que pega cada uma, quanto demora, e a trabalhar nos quatro sentidos.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator ClawRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(18, 30);
            PartShape glass = Raw(RawForm.Chapa, Substance.Vidro), iron = Raw(RawForm.Chapa, Substance.Ferro), cube = Raw(RawForm.Cubo, Substance.Ferro), wood = Raw(RawForm.Cubo, Substance.Madeira), rod = Raw(RawForm.Varão, Substance.Ferro), alu = Raw(RawForm.Chapa, Substance.Alumínio), log = Raw(RawForm.Rolo, Substance.Ferro);
            var sanded = Processor.Apply(wood, new ToolStep { type = ToolType.Lixa }).main;
            PartShape Hole(PartShape p, float x, float z) => Processor.Apply(p, new ToolStep { type = ToolType.Broca, diameter = 0.12f, pos = new Vector3(x, 0.5f, z) }).main;

            // Em que pega cada uma. null = pega.
            foreach (var (name, p, cups, magnet) in new (string, PartShape, string, string)[]
                     {
                         ("chapa de vidro", glass, null, "só pega em ferro"), ("chapa de ferro", iron, null, null), ("chapa de alumínio", alu, null, "só pega em ferro"), ("cubo de ferro", cube, null, null), ("cubo de madeira", wood, "madeira em bruto", "só pega em ferro"),
                         ("cubo de madeira lixado", sanded, null, "só pega em ferro"), ("varão de pé", rod, "precisam de uma face com", null), ("tarugo deitado", log, "precisam de uma face com", "ferro direito"),
                         ("chapa com dois furos por baixo das ventosas", Hole(Hole(glass, 0.1f, 0.285f), 0.242f, 0.167f), "sem furos", "só pega em ferro"), ("chapa furada ao meio", Hole(iron, 0.5f, 0.5f), null, null), ("tábua de ferro", Raw(RawForm.Tábua, Substance.Ferro), "precisam de uma face com", null)
                     })
            {
                string a = Claws.Refuses(p, Claw.Ventosas), b = Claws.Refuses(p, Claw.Íman);
                Check((cups == null ? a == null : a != null && a.Contains(cups)) && (magnet == null ? b == null : b != null && b.Contains(magnet)) && Claws.Refuses(p, Claw.Dedos) == null, $"{name}: ventosas {(a ?? "pegam")}; íman {(b ?? "pega")}");
            }

            var old = new ToolStep { type = ToolType.Junta, fixing = Fixing.Cola };
            var read = JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(old).Replace(",\"claw\":0", ""));
            Check(read.claw == Claw.Dedos && read.Key() == old.Key() && !old.Key().Contains("|g") && Tools.Cost(old) == 180, "um desenho de antes fica com os dedos, igual e ao mesmo preço");
            var bp = ClawTrial.Make("a", Claw.Íman, Fixing.Solda, 0);
            Check(JsonUtility.FromJson<MachineBlueprint>(JsonUtility.ToJson(bp)).steps[0].claw == Claw.Íman && bp.Cost == 360 && ClawTrial.Make("a", Claw.Ventosas, Fixing.Cola, 0).Cost == 340, "a garra guarda-se com o desenho, e conta no preço");
            float d = Tools.Duration(new ToolStep { type = ToolType.Junta, fixing = Fixing.Solda }, Substance.Ferro), v = Tools.Duration(new ToolStep { type = ToolType.Junta, fixing = Fixing.Solda, claw = Claw.Ventosas }, Substance.Ferro), m0 = Tools.Duration(bp.steps[0], Substance.Ferro);
            Check(m0 < v && v < d, $"soldar uma chapa: dedos {d:0.0} s, ventosas {v:0.0} s, íman {m0:0.0} s");

            // Quando a peça 1 é mais alta do que a 2, a garra não cabe ao lado dela.
            var beside = new ToolStep { type = ToolType.Junta, fixing = Fixing.Solda, face = JointFace.Trás, claw = Claw.Íman };
            var stub = Processor.Apply(Raw(RawForm.Barra, Substance.Ferro), new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 90, pos = new Vector3(0.5f, 0.5f, 0.25f) });
            var small = stub.main.size.z < stub.offcut.size.z ? stub.main : stub.offcut;
            var hit = Joint.Make(rod, small, beside);
            beside.claw = Claw.Dedos;
            Check(!hit.Ok && hit.problem.Contains("garra bate"), $"um toco de {small.size.z * 100:0} cm encostado a um varão de pé: {hit.problem}");

            RobotArm.Longest = 1;
            string wrong = "";
            float fingers = 0;
            foreach (var (name, claw, fix, one, two) in new[] { ("dedos", Claw.Dedos, Fixing.Solda, cube, iron), ("íman", Claw.Íman, Fixing.Solda, cube, iron), ("ventosas", Claw.Ventosas, Fixing.Cola, wood, glass) })
            {
                for (int rot = 0; rot < 4; rot++)
                    for (int way = 0; way < 2; way++)
                    {
                        var m = G.PlaceMachine(ClawTrial.Make(name, claw, fix, 0), C(9, 15), rot);
                        G.PlaceBin(m.OutCell(0), 0);
                        PartItem a = new PartItem(one, G.world), b = new PartItem(two, G.world);
                        // A peça 2 vem de trás ou pelo lado de fora.
                        int from = way == 0 ? rot : rot + 1 & 3;
                        if (!m.IsInput(m.Second, from) || !m.Takes(b, m.Second)) wrong += $"{name} {rot}/{way}: não aceita; ";
                        Give(m, m.center, rot, a);
                        Give(m, m.Second, from, b);
                        PartShape last = null;
                        float t = 0;
                        yield return Run(30, () => m.Core.Processed == 1, () => { t += Step; if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; });
                        yield return Run(2, null, () => { if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; });
                        if (m.Core.Processed != 1 || m.Core.Problem != null || last == null || last.bodies.Count != 2) wrong += $"{name} {rot}/{way}: {m.Core.Processed} {m.Core.Problem}; ";
                        if (rot == 0 && way == 0) { Debug.Log($"[Jogo] certo: {name}: junta em {t:0.0} s, e o cartão diz {m.bp.CycleTime(Substance.Ferro):0.0} s"); if (claw == Claw.Dedos) fingers = t; }
                        G.RemoveThings(new[] { G.grid[m.OutCell(0)], (Entity)m });
                    }
                if (claw == Claw.Dedos) { Debug.Log($"[Jogo] certo: com os dedos o braço vai a {RobotArm.Longest:0.000}"); RobotArm.Longest = 1; }
            }
            Check(wrong == "", "nos quatro sentidos, e com a peça 2 a vir de trás ou do lado, juntam. " + wrong);
            Check(RobotArm.Longest < 1.001f, $"com as garras novas o braço não estica ({RobotArm.Longest:0.000})");

            // O que não serve fica à porta, com o porquê, e não vai para a sucata.
            var picky = G.PlaceMachine(ClawTrial.Make("íman", Claw.Íman, Fixing.Solda, 0), C(9, 15), 1);
            var wrongOne = new PartItem(alu, G.world);
            bool takes = picky.Takes(wrongOne, picky.Second), asFirst = picky.Takes(wrongOne, picky.center);
            picky.Refuse(wrongOne, picky.Second);
            Check(!takes && asFirst && picky.Refusing.Contains("íman só pega em ferro"), "alumínio na peça 2 do íman fica à porta: " + picky.Refusing);
            wrongOne.Destroy();
            G.RemoveEntity(picky);

            // A fábrica de ensaio, com o material a chegar pelas empilhadoras.
            G.warehouse.Endless = true;
            var trial = ClawTrial.Build(G);
            float all = 0;
            yield return Run(300, () => trial.All(m => m.Core.Processed > 2), () => all += Step);
            Check(trial.All(m => m.Core.Processed > 2 && m.Core.Problem == null), $"a fábrica de ensaio junta nas três linhas em {all:0} s: " + string.Join(" ", trial.Select(m => m.Core.Processed + m.Core.Problem)));
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Escolher a garra na Oficina, que depois não se troca, e a fábrica de ensaio (-parte garras).</summary>
        IEnumerator ClawTips()
        {
            var g = Game.I;
            var w = g.workshop;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.simSpeed = 0;
            yield return NewDesign();
            yield return Wait(0.5f);
            yield return ClickUi("kind-join");
            yield return Wait(0.6f);
            Check(Seen(Root.Q("ws-claw-Ventosas")) && Root.Q("ws-claw-Dedos").ClassListContains("on"), "uma máquina nova de juntar deixa escolher a garra, e começa com os dedos");
            Shot("garras_dedos");
            yield return Wait(0.2f);
            yield return ClickUi("ws-claw-Íman");
            yield return Wait(0.6f);
            Check(w.Draft.steps[0].claw == Claw.Íman, "um clique escolhe o íman");
            Shot("garras_iman");
            yield return Wait(0.2f);
            yield return ClickUi("ws-claw-Ventosas");
            yield return Wait(0.6f);
            Shot("garras_ventosas");
            yield return Wait(0.2f);
            g.CloseWorkshop(null);
            yield return Wait(0.4f);
            g.ResizeWarehouse(18, 30);
            g.warehouse.Endless = true;
            var all = ClawTrial.Build(g);
            g.OpenWorkshop(all[1].bp, all[1]);
            yield return Wait(0.6f);
            Check(Root.Q("ws-claw-Dedos").ClassListContains("dim") && Root.Q("ws-claw-Íman").ClassListContains("on"), "numa máquina que já existe, as outras garras estão apagadas");
            yield return ClickUi("ws-claw-Dedos");
            yield return Wait(0.3f);
            Check(w.Draft.steps[0].claw == Claw.Íman, "e um clique nelas não troca");
            Shot("garras_fechadas");
            yield return Wait(0.2f);
            g.CloseWorkshop(null);
            yield return Wait(0.4f);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(6.3f, 0.7f, 7.5f), 3.4f, 20, 35);
            yield return Until(() => all[0].Core.Processed > 0, 90);
            for (int i = 0; i < 9; i++) { yield return Wait(0.6f); Shot($"garras_ventosas_{i}"); }
            g.rig.LookAt(new Vector3(6.3f, 0.7f, 15.5f), 3.4f, 20, 35);
            yield return Until(() => all[1].Core.Processed > 0, 90);
            for (int i = 0; i < 8; i++) { yield return Wait(0.5f); Shot($"garras_iman_{i}"); }
            Check(all.Take(2).All(m => m != null && m.Core.Processed > 0 && m.Core.Problem == null), "as ventosas e o íman juntam na fábrica: " + string.Join(" ", all.Select(m => m.Core.Processed + m.Core.Problem)));
            yield return Wait(0.3f);
        }
    }
}
