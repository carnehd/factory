using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>A semelhança com o pedido (-parte semelhanca): certa ao milímetro, e depressa.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator LikenessRules()
        {
            ToolStep Cut(float at) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, at, 0.5f) };
            ToolStep Far(float at) => new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 270, pos = new Vector3(0.5f, 0.5f, at) };
            ToolStep Lathe(float w, int axis = 1) => new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, axis = axis, amount = w };
            ToolStep Roll(int axis, float a) => new ToolStep { type = ToolType.Rotador, axis = axis, angle = a };
            PartShape Do(RawForm f, params ToolStep[] l) { var s = PartShape.Raw(new RawKind(f, Substance.Madeira)); foreach (var t in l) s = Processor.Apply(s, t).main; return s; }
            void Near(string name, PartShape s, PartShape goal, double want, double by = 0.006)
            {
                float got = s.Similarity(goal), back = goal.Similarity(s);
                Check(System.Math.Abs(got - want) < by && Mathf.Abs(got - back) < 0.006f, $"{name}: {got * 100:0.0}% (certo {want * 100:0.0}%, ao contrário {back * 100:0.0}%)");
            }
            var column = ShapesTower.Pieces().Find(p => p.name == "Coluna").Make();
            double Round(double cm) => System.Math.Min(cm, 21.89) * System.Math.Min(cm, 21.89) / (System.Math.Max(cm, 21.89) * System.Math.Max(cm, 21.89));
            // A de uma barra, deitada e cortada aos 60: a que dava 86%.
            Near("coluna de 22 feita de uma barra", Do(RawForm.Barra, Lathe(0.44f, 2), Far(0.5f)), column, Round(22));
            foreach (float cm in new[] { 20f, 21f, 22.5f, 23f, 24f }) Near($"coluna de {cm}", Do(RawForm.Barra, Lathe(cm / 50, 2), Far(0.5f)), column, Round(cm));
            foreach (float cm in new[] { 57f, 59f, 61f, 65f }) Near($"coluna de {cm} de comprido", Do(RawForm.Varão, Lathe(0.55f), Cut(cm / 120)), column, System.Math.Min(cm, 60) / System.Math.Max(cm, 60));
            foreach (int axis in new[] { 0, 1, 2 }) foreach (float a in new[] { 90f, 180f, 270f }) Near($"rodada {a} no eixo {axis}", Processor.Apply(column, Roll(axis, a)).main, column, 1, 0.0005);
            // Uma chapa fina: um milímetro na espessura conta um milímetro.
            foreach (float cm in new[] { 4f, 3.9f, 3.5f, 3f }) Near($"chapa de {cm}", Do(RawForm.Chapa, Cut(cm / 8)), Do(RawForm.Chapa, Cut(0.5f)), cm / 4);

            // Cada peça da torre e do lampião é ela própria, e nenhuma se confunde com outra.
            var all = ShapesTower.Pieces().Concat(Lantern.Pieces()).Select(p => (p.name, shape: p.Make())).ToList();
            foreach (var (name, s) in all) { float q = Processor.Apply(s, Roll(1, 90)).main.Similarity(s); if (q < 0.999f) Check(false, $"{name} rodada devia ser igual: {q * 100:0.0}%"); }
            var mixed = (from a in all from b in all where string.CompareOrdinal(a.name, b.name) < 0 let q = a.shape.Similarity(b.shape) where q >= Order.MinSimilarity select $"{a.name} e {b.name} {q * 100:0.0}%").ToList();
            Check(mixed.Count == 0, "as peças não se confundem umas com as outras " + string.Join("; ", mixed));

            // Saltar as que já não podem ganhar dá a mesma resposta que medir todas.
            var goals = ShapesTower.Pieces().Select(p => (p.name, shape: p.Make())).ToList();
            var order = new Order { title = "Ensaio", parts = goals.Select(p => p.shape).ToArray(), partNames = goals.Select(p => p.name).ToArray() };
            var tries = new[] { 0.2f, 0.35f, 0.5f, 0.65f, 0.8f }.SelectMany(at => new[] { 0f, 20f, 45f, 70f, 90f }.Select(tilt => Do(RawForm.Cubo, new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = 30, pos = Vector3.one * at }))).ToList();
            float off = 0; int wrongName = 0; double fast = 0, most = 0;
            foreach (var s in tries)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var near = Lantern.Closest(order, s, false);
                double ms = clock.Elapsed.TotalMilliseconds;
                fast += ms; most = System.Math.Max(most, ms);
                var each = order.parts.Select(p => s.Similarity(p)).ToList();
                off = Mathf.Max(off, Mathf.Abs(each.Max() - near.best));
                if (each[System.Array.IndexOf(order.partNames, near.name)] < each.Max() - 0.0001f) wrongName++;
            }
            Check(off < 0.0001f && wrongName == 0, $"a peça mais parecida é a mesma que a medir as {goals.Count} todas: {tries.Count} cortes, diferença {off * 100:0.00}%, {wrongName} trocadas. {fast / tries.Count:0} ms em média, {most:0} a pior");

            double worst = 0, sum = 0; int n = 0; string slow = "";
            foreach (var (name, s) in all)
            {
                var t = Processor.Apply(s, Roll(2, 90)).main;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                t.Similarity(s);
                double ms = clock.Elapsed.TotalMilliseconds;
                sum += ms; n++;
                if (ms > worst) (worst, slow) = (ms, $"{name}, {s.polys.Count} faces");
            }
            Check(worst < 40, $"é rápida: {sum / n:0.0} ms em média, {worst:0.0} ms a pior ({slow})");
            yield return null;
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Arrastar um corte na Oficina não prende o ecrã (-parte arrastar), com o pedido que tem mais peças para comparar.</summary>
        IEnumerator SmoothDrag()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            yield return NewDesign();
            yield return Wait(0.8f);
            yield return ClickUi("tool-Broca");
            yield return ClickUi("tool-Lamina");
            yield return Wait(0.5f);
            Check(w.Draft.steps.Count == 2, "dois passos: furo e lâmina");
            foreach (var (grip, handle, say) in new[] { ("ws-grip-Rodar", "handle-aim", "inclinar"), ("ws-grip-Mover", "handle-move", "mover") })
            {
                yield return ClickUi(grip);
                yield return Wait(0.3f);
                yield return MoveTo(ScreenOf(Root.Q(handle)));
                yield return Press(true);
                Vector2 from = at;
                var frames = new System.Collections.Generic.List<float>();
                for (int i = 0; i < 120; i++)
                {
                    float t = i / 119f;
                    // Um rato a sério manda várias posições em cada imagem.
                    for (int k = 0; k < 4; k++) Send(from + new Vector2(Mathf.Sin((t + k * 0.002f) * 9) * 90, Mathf.Sin((t + k * 0.002f) * 6) * 70));
                    yield return null;
                    if (i > 2) frames.Add(Time.unscaledDeltaTime * 1000);
                }
                yield return Wait(0.6f);
                var (says, real) = w.Compared();
                Check(says == real, $"{say}: com o rato parado, a comparação está em dia: «{says}», «{real}»");
                yield return Press(false);
                frames.Sort();
                float mid = frames[frames.Count / 2], late = frames[frames.Count * 95 / 100];
                Check(late < 25, $"{say}: cada imagem leva {mid:0.0} ms, as piores {late:0.0} e {frames[frames.Count - 1]:0.0} ms");
                yield return Wait(0.6f);
                Shot("arrastar_" + say);
                yield return Wait(0.3f);
            }
        }
    }
}
