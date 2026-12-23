using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Dobrar chapa (-parte dobrar): medidas, várias dobras, o que se recusa, a chapa que racha, e a fábrica nos quatro sentidos.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator BendRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(20, 16);
            var sheet = Raw(RawForm.Chapa, Substance.Alumínio);
            const float t = 0.08f, r = Bending.Wide;

            // Uma dobra de cada lado e de vários ângulos: tem de dar o que as contas dizem.
            string bad = "";
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                foreach (float angle in new[] { 5f, 45f, 85f })
                {
                    var made = Processor.Apply(sheet, BendTrial.Fold(yaw, 0.4f, angle));
                    float a = angle * Mathf.Deg2Rad, arc = (r + t / 2) * a, flat = 0.4f - arc, all = yaw % 180 == 0 ? 1 : 1.2f, other = yaw % 180 == 0 ? 1.2f : 1;
                    float high = Mathf.Max(t, r + t - r * Mathf.Cos(a) + flat * Mathf.Sin(a)), wide = all - 0.4f + Mathf.Max((r + t) * Mathf.Sin(a) + flat * Mathf.Cos(a), r * Mathf.Sin(a) + flat * Mathf.Cos(a));
                    var size = made.main.size;
                    float got = yaw % 180 == 0 ? size.x : size.z, side = yaw % 180 == 0 ? size.z : size.x;
                    // Em cima conta o canto de dentro da aba, que é o mais alto.
                    if (made.missed || Mathf.Abs(got - wide) > 0.012f || Mathf.Abs(size.y - high) > 0.012f || Mathf.Abs(side - other) > 1e-3f || Mathf.Abs(made.main.volume - sheet.volume) > sheet.volume * 0.01f)
                        bad += $"{yaw}/{angle}: {got:0.000} por {wide:0.000}, alto {size.y:0.000} por {high:0.000}, volume {made.main.volume / sheet.volume:0.000}; ";
                }
            Check(bad == "", "a peça fica com as medidas que a dobra dá, sem perder material. " + bad);

            // Está fechada: por dentro é sólida e por fora vazia.
            var one = Processor.Apply(sheet, BendTrial.Fold(0, 0.4f, 85)).main;
            float inside = 0;
            const int n = 40;
            for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) if (one.Locate(new V3d(((x + 0.5) / n - 0.5) * one.size.x, ((y + 0.5) / n - 0.5) * one.size.y, 0.013)) == Solid.Bsp.Inside) inside++;
            float solid = inside / (n * n) * one.size.x * one.size.y * one.size.z;
            Check(Mathf.Abs(solid - one.volume) < one.volume * 0.12f, $"a peça dobrada está fechada ({solid:0.000} contado contra {one.volume:0.000})");

            // Duas e quatro dobras, e a ordem.
            var u = Processor.Apply(one, BendTrial.Fold(180, 0.35f, 85));
            Check(!u.missed && u.main.size.y > 0.2f && u.main.size.x < one.size.x, $"segunda dobra do outro lado: {u.main.size * 100}");
            var box = Processor.Apply(u.main, BendTrial.Fold(90, 0.3f, 45));
            Check(box.missed && Measures.Why(u.main, BendTrial.Fold(90, 0.3f, 45)) is string high2 && high2.Contains("altura"), "uma dobra atravessada às que já estão de pé não dá: " + Measures.Why(u.main, BendTrial.Fold(90, 0.3f, 45)));
            var near = Measures.Why(one, BendTrial.Fold(180, one.size.x - 0.2f, 10));
            Check(Processor.Apply(one, BendTrial.Fold(180, one.size.x - 0.2f, 10)).missed && near.Contains("prensa bate"), "perto de uma aba já de pé, avisa que a prensa bate: " + near);

            // O que não se dobra, com o porquê.
            foreach (var (p, s, say) in new[]
                     {
                         (Raw(RawForm.Chapa, Substance.Vidro), BendTrial.Fold(0, 0.4f, 45), "ferro e alumínio"), (Raw(RawForm.Cubo, Substance.Ferro), BendTrial.Fold(0, 0.4f, 45), "só dobra chapa"),
                         (Raw(RawForm.Varão, Substance.Ferro), BendTrial.Fold(0, 0.15f, 45), "só dobra chapa"), (sheet, BendTrial.Fold(0, 0.14f, 85), "aba é curta"), (sheet, BendTrial.Fold(0, 0.95f, 30), "outro lado da linha")
                     })
                Check(Processor.Apply(p, s).missed && Measures.Why(p, s).Contains(say), "recusa: " + Measures.Why(p, s));

            // Rachar.
            var tight = BendTrial.Fold(0, 0.4f, 85, Bending.Tight);
            var cracked = Processor.Apply(sheet, tight).main;
            var thin = Processor.Apply(sheet, new ToolStep { type = ToolType.Prensa, amount = 0.45f }).main;
            var fine = Processor.Apply(thin, tight).main;
            Check(Bending.Cracked(cracked) && Sanding.Finish(cracked).Exists(f => f.text == "Rachada") && !Bending.Cracked(fine) && !Bending.Cracked(one), "a curva apertada racha a chapa de 8 cm e não a que a prensa afinou");
            var o = G.orders.Current;
            Check(!o.Accepts(cracked), "uma peça rachada não serve para nenhuma encomenda");

            // Depois de dobrada: corta-se, fura-se, roda-se, guarda-se.
            var hole = Processor.Apply(one, new ToolStep { type = ToolType.Broca, diameter = 0.1f, pos = new Vector3(0.3f, 0.5f, 0.5f) });
            var half = Processor.Apply(one, new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 90 });
            var read = ShapeText.Read(ShapeText.Of(one));
            var drilled = Processor.Apply(Processor.Apply(sheet, new ToolStep { type = ToolType.Broca, diameter = 0.15f, pos = new Vector3(0.68f, 0.5f, 0.5f) }).main, BendTrial.Fold(0, 0.4f, 85));
            Check(!hole.missed && hole.main.volume < one.volume && !half.missed && Mathf.Abs(half.main.volume + half.offcut.volume - one.volume) < one.volume * 0.02f && (read.size - one.size).magnitude < 1e-3f && !drilled.missed && drilled.main.volume < one.volume,
                "a peça dobrada fura-se, corta-se e guarda-se, e uma chapa furada dobra-se pelo furo");
            var step = BendTrial.Fold(90, 0.33f, 65);
            Check(JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(step)).Key() == step.Key() && step.Key() != BendTrial.Fold(90, 0.34f, 65).Key(), "o passo volta igual do ficheiro");
            yield return null;

            // A trabalhar, nos quatro sentidos: a chapa nunca entra na mesa nem no bloco, e acaba no sítio.
            RobotArm.Longest = 1;
            string wrong = "";
            for (int rot = 0; rot < 4; rot++)
                foreach (var (name, b) in new[]
                         {
                             ("calha", ShineTrial.Make("calha", Substance.Alumínio, RawForm.Chapa, 0, BendTrial.Fold(0, 0.35f, 85), BendTrial.Fold(180, 0.35f, 85))), ("degrau", ShineTrial.Make("degrau", Substance.Ferro, RawForm.Chapa, 0, BendTrial.Fold(270, 0.4f, 45))),
                             ("rachada", ShineTrial.Make("rachada", Substance.Ferro, RawForm.Chapa, 0, BendTrial.Fold(90, 0.5f, 60, Bending.Tight)))
                         })
                {
                    var m = G.PlaceMachine(b, C(10, 8), rot);
                    G.PlaceBin(m.OutCell(0), 0);
                    var item = new PartItem(Raw(RawForm.Chapa, b.rawOf), G.world);
                    var into = m.FeedCell + Dir.Cell(rot);
                    m.Reserve(item, into);
                    m.Enter(item, into, rot, 0);
                    PartShape last = null;
                    float time = 0, low = 9;
                    yield return Run(40, () => m.Core.Processed == 1, () =>
                    {
                        time += Step;
                        if (m.LastOut(m.OutCell(0)) is PartShape s) last = s;
                        if (item.t && item.t.GetComponent<MeshFilter>().sharedMesh is Mesh mesh && time > 0.6f && Mathf.RoundToInt(time / Step) % 9 == 0)
                            foreach (var v in mesh.vertices) low = Mathf.Min(low, item.t.TransformPoint(v).y);
                    });
                    yield return Run(2, null, () => { if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; });
                    bool cracks = name == "rachada";
                    if (m.Core.Processed != 1 || last == null || last.size.y < 0.15f || (m.Core.Skipped != null) != cracks || Bending.Cracked(last) != cracks || low < BeltPath.Top - 0.004f) wrong += $"{name} {rot}: {m.Core.Processed} {m.Core.Skipped} {last?.size} mínimo {low:0.000}; ";
                    if (rot == 0) Debug.Log($"[Jogo] certo: {name}: leva {time:0.0} s, e o cartão diz {b.CycleTime(b.rawOf):0.0} s; ponto mais baixo {low:0.000}, mesa {BeltPath.Top:0.000}. {m.Core.Skipped}");
                    G.RemoveThings(new[] { G.grid[m.OutCell(0)], (Entity)m });
                }
            Check(wrong == "", "na fábrica, nos quatro sentidos, dobram e saem. " + wrong);
            Check(RobotArm.Longest < 1.001f, $"o braço chega a tudo sem esticar ({RobotArm.Longest:0.000})");
        }
    }
}
