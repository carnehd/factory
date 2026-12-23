using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Polir e gravar (-parte polir): cada material, de cada lado, sem mudar a forma, e na fábrica nos quatro sentidos.</summary>
    public sealed partial class GameCheck
    {
        static PartShape Raw(RawForm f, Substance m) => PartShape.Raw(new RawKind(f, m));

        IEnumerator ShineRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(24, 16);
            var cup = Processor.Apply(PartShape.Raw(RawKind.Sand), new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro, size = new Vector3(0.6f, 0.8f, 0.6f), hollow = true }).main;
            var shapes = new[] { ("chapa de vidro", Raw(RawForm.Chapa, Substance.Vidro)), ("copo", cup), ("cubo de ferro", Raw(RawForm.Cubo, Substance.Ferro)), ("varão de ferro", Raw(RawForm.Varão, Substance.Ferro)), ("tarugo de alumínio", Raw(RawForm.Rolo, Substance.Alumínio)), ("chapa de alumínio", Raw(RawForm.Chapa, Substance.Alumínio)) };
            bool Same(PartShape a, PartShape b) => (a.size - b.size).magnitude < 1e-4f && Mathf.Abs(a.volume - b.volume) < 1e-4f && a.Similarity(b) > 0.9999f;

            foreach (var (name, p) in shapes)
            {
                var r = Processor.Apply(p, ShineTrial.Shine());
                var top = Processor.Apply(p, ShineTrial.Shine(1));
                float all = r.main.TagShare(FaceTag.Polished), some = top.main.TagShare(FaceTag.Polished);
                Check(!r.missed && Same(p, r.main) && all > 0.999f && (some > 0 && some < all) && Sanding.Finish(r.main)[0].text == "Polida" && Sanding.Finish(top.main)[0].text == "Polida em parte" && Processor.Apply(r.main, ShineTrial.Shine()).missed,
                    $"{name}: pule-se com {Sanding.TipFor(p, ShineTrial.Shine())}, sem mudar a forma, e à segunda não há nada a fazer");
                var cut = Processor.Apply(r.main, new ToolStep { type = ToolType.Lamina });
                Check(cut.missed || cut.main.TagShare(FaceTag.Cut) > 0.01f && Sanding.Finish(cut.main)[0].text == "Polida em parte", name + ": cortada depois, a face nova fica por polir");
            }
            Check(Sanding.TipFor(shapes[0].Item2, ShineTrial.Shine()) == Sanding.Rub.Feltro && Sanding.TipFor(cup, ShineTrial.Shine()) == Sanding.Rub.Almofada && Sanding.TipFor(shapes[2].Item2, ShineTrial.Shine()) == Sanding.Rub.Pano, "feltro na chapa, almofada no copo e pano no metal");
            var wood = Raw(RawForm.Cubo, Substance.Madeira);
            Check(Processor.Apply(wood, ShineTrial.Shine()).missed && Processor.Apply(wood, Engraving.Step()).missed, $"a madeira não: {Measures.Why(wood, ShineTrial.Shine())}; {Measures.Why(wood, Engraving.Step())}");
            yield return null;

            // Gravar de cada lado.
            int most = 0;
            double slow = 0;
            foreach (var (name, p) in shapes)
            {
                string bad = "";
                foreach (var (tilt, yaw) in new[] { (0f, 0f), (90f, 180f), (90f, 90f), (90f, 0f), (90f, 270f) })
                    foreach (var path in new[] { MillPath.Reta, MillPath.Retangulo, MillPath.Circulo, MillPath.Desenho })
                    {
                        var s = path == MillPath.Desenho ? ShineTrial.Flower() : Engraving.Step();
                        (s.path, s.tilt, s.yaw) = (path, tilt, yaw);
                        Measures.Take(s, p);
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        var r = Processor.Apply(p, s);
                        slow = System.Math.Max(slow, watch.Elapsed.TotalMilliseconds);
                        most = Mathf.Max(most, r.main.polys.Count);
                        if (!Same(p, r.main) || r.main.TagShare(FaceTag.Engraved) is not (> 0.0002f and < 0.2f) && !(p == cup && tilt == 0)) bad += $"{path} {tilt}/{yaw}: {(r.missed ? "nada" : r.main.TagShare(FaceTag.Engraved).ToString("0.0000"))} {r.main.volume - p.volume:0.0E0}; ";
                    }
                Check(bad == "", $"{name}: grava-se dos cinco lados com os quatro caminhos, sem mudar a forma. {bad}");
                yield return null;
            }
            Debug.Log($"[Jogo] certo: o desenho mais pesado deixa {most} faces e leva {slow:0} ms");

            // O desenho acompanha a peça, e guarda-se.
            var sheet = shapes[0].Item2;
            var drawn = Processor.Apply(sheet, ShineTrial.Flower()).main;
            float share = drawn.TagShare(FaceTag.Engraved);
            var turned = Processor.Apply(drawn, new ToolStep { type = ToolType.Rotador, axis = 1, angle = 90 }).main;
            var half = Processor.Apply(drawn, new ToolStep { type = ToolType.Lamina, tilt = 90 });
            var read = ShapeText.Read(ShapeText.Of(drawn));
            Check(Mathf.Abs(turned.TagShare(FaceTag.Engraved) - share) < 1e-4f && !half.missed && Engraving.On(half.main) && Engraving.On(half.offcut) && Mathf.Abs(read.TagShare(FaceTag.Engraved) - share) < 1e-3f, $"rodada, cortada ao meio e lida do ficheiro, a peça leva o desenho ({share:0.0000}, {read.TagShare(FaceTag.Engraved):0.0000})");
            var flower = ShineTrial.Make("a", Substance.Vidro, RawForm.Chapa, 0, ShineTrial.Shine(1), ShineTrial.Flower());
            var back = JsonUtility.FromJson<MachineBlueprint>(JsonUtility.ToJson(flower));
            Check(back.steps[0].Key() == flower.steps[0].Key() && back.steps[1].Key() == flower.steps[1].Key() && flower.Cost == 250 && flower.NeedsCold, $"o desenho da máquina volta igual do ficheiro, e custa {flower.Cost} €");

            // Na fábrica, nos quatro sentidos, com cada ponta e dos lados que obrigam o braço a chegar mais longe.
            RobotArm.Longest = 1;
            string wrong = "";
            var side = ShineTrial.Flower(0.5f);
            (side.tilt, side.yaw) = (90, 180);
            var front = side.Clone();
            front.yaw = 90;
            var behind = Engraving.Step();
            (behind.path, behind.tilt, behind.yaw) = (MillPath.Circulo, 90, 0);
            for (int rot = 0; rot < 4; rot++)
                foreach (var (name, p) in shapes)
                {
                    var b = ShineTrial.Make(name, p.substance, RawForm.Cubo, 0, ShineTrial.Shine(), p == cup ? front.Clone() : ShineTrial.Flower(), side.Clone(), behind.Clone());
                    foreach (var s in b.steps) Measures.Take(s, p);
                    var m = G.PlaceMachine(b, C(12, 8), rot);
                    G.PlaceBin(m.OutCell(0), 0);
                    var item = new PartItem(p, G.world);
                    m.Reserve(item, m.FeedCell + Dir.Cell(rot));
                    m.Enter(item, m.FeedCell + Dir.Cell(rot), rot, 0);
                    PartShape last = null;
                    float t = 0;
                    yield return Run(60, () => m.Core.Processed == 1, () => { t += Step; if (m.LastOut(m.OutCell(0)) is PartShape o) last = o; });
                    yield return Run(2, null, () => { if (m.LastOut(m.OutCell(0)) is PartShape o) last = o; });
                    if (m.Core.Processed != 1 || m.Core.Skipped != null || last == null || !Same(p, last) || !Engraving.On(last) || last.TagShare(FaceTag.Polished) < 0.8f) wrong += $"{name} {rot}: {m.Core.Processed} {m.Core.Skipped} {last?.TagShare(FaceTag.Polished):0.00}; ";
                    if (rot == 0) Debug.Log($"[Jogo] certo: {name}: polir tudo e três gravações levam {t:0.0} s, e o cartão diz {b.CycleTime(p.substance):0.0} s");
                    G.RemoveThings(new[] { G.grid[m.OutCell(0)], (Entity)m });
                }
            Check(wrong == "", "na fábrica, nos quatro sentidos, saem polidas e gravadas. " + wrong);
            Check(RobotArm.Longest < 1.001f, $"o braço chega a tudo sem esticar ({RobotArm.Longest:0.000})");
        }
    }
}
