using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>O desenho da fresa (-parte desenhar): quanto custa cortar com muitos pontos, o que muda na base do lampião, e os desenhos de antes ficam iguais.</summary>
    public sealed partial class GameCheck
    {
        static PartShape BaseBut(ToolStep wave)
        {
            var p = Lantern.Pieces()[0];
            var s = PartShape.Raw(p.raw);
            foreach (var t in p.steps)
            {
                var use = t.type == ToolType.Fresa && t.path == MillPath.Desenho ? wave : t;
                if (use != null) s = Processor.Apply(s, use).main;
            }
            return s;
        }

        static ToolStep TheWave() => Lantern.Pieces()[0].steps.First(t => t.type == ToolType.Fresa && t.path == MillPath.Desenho);

        /// <summary>A onda feita à mão: muitos pontos, a tremer um pouco, simplificados como ao largar o rato.</summary>
        static ToolStep ByHand(float shake, float slack, int most, int seed = 1)
        {
            var s = TheWave().Clone();
            var rnd = new System.Random(seed);
            var ink = new List<Vector2>();
            float x = 0, y = 0;
            for (int i = 0; i <= 400; i++)
            {
                float a = i % 400 / 400f * Mathf.PI * 2, r = 0.18f + 0.04f * Mathf.Cos(a * 8);
                x = Mathf.Lerp(x, ((float)rnd.NextDouble() * 2 - 1) * shake, 0.1f);
                y = Mathf.Lerp(y, ((float)rnd.NextDouble() * 2 - 1) * shake, 0.1f);
                ink.Add(new Vector2(Mathf.Cos(a) * r + x, Mathf.Sin(a) * r + y));
            }
            ink[400] = ink[0];
            ink = MillDrawing.Simplify(ink, most, slack);
            s.pts = ink.Select((q, i) => new Vector3(q.x / 0.3f, q.y / 0.3f, i == 0 ? 1 : 0)).ToList();
            return s;
        }

        /// <summary>Desenhos como os que já estão guardados, com todos os modos e pontas: o que tiram, ao milímetro cúbico.</summary>
        static string Before()
        {
            var cube = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            var said = new List<string>();
            foreach (var mode in new[] { MillMode.Rasgo, MillMode.Caixa, MillMode.Recorte })
                foreach (var (n, curved, shut, tip) in new[] { (4, false, false, MillTip.Bola), (9, true, true, MillTip.Direita), (30, true, false, MillTip.Bico), (50, true, true, MillTip.Curva), (64, true, true, MillTip.Bola), (64, false, true, MillTip.Direita) })
                {
                    var s = new ToolStep { type = ToolType.Fresa, mill = mode, path = MillPath.Desenho, form = tip, diameter = 0.05f, depth = 0.03f, curved = curved };
                    for (int i = 0; i < n; i++)
                    {
                        float a = (shut ? i % (n - 1) / (n - 1f) : i / (float)n * 0.8f) * Mathf.PI * 2, r = 0.6f * (1 + 0.2f * Mathf.Sin(a * 5));
                        s.pts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, i == 0 ? 1 : 0));
                    }
                    var m = Processor.Apply(cube, s).main;
                    said.Add(m.polys.Count + ":" + Mathf.RoundToInt(m.volume * 1e6f));
                }
            return string.Join(" ", said);
        }

        /// <summary>O que os desenhos de Before() tiravam antes de haver ecrã de desenho.</summary>
        const string Always = "1088:998671 285:997052 1403:998407 2499:997401 3470:997202 333:996571 1144:994320 328:990232 1608:991119 1833:990017 2337:989917 424:989609 71:116755 166:227326 547:211673 473:232745 398:232734 201:232079";

        IEnumerator SketchRules()
        {
            var goal = BaseBut(TheWave());
            float without = BaseBut(null).Similarity(goal), exact = BaseBut(TheWave()).Similarity(goal);
            Check(exact > 0.9999f, $"a base com a onda da receita é a pedida ({exact * 100:0.00}%); sem onda fica em {without * 100:0.00}%");
            string now = Before();
            Check(now == Always, "os desenhos de antes cortam exatamente o mesmo" + (now == Always ? "" : ": " + now));
            yield return null;

            float low = 1;
            string all = "";
            foreach (var (wide, shake) in new[] { (1f, 0.01f), (1f, 0.02f), (0.84f, 0.02f), (0.92f, 0.02f), (1.05f, 0.02f) })
                for (int seed = 1; seed <= 2; seed++)
                {
                    var h = ByHand(shake, 0.003f, MillDrawing.MaxPoints, seed);
                    h.pts = h.pts.ConvertAll(q => new Vector3(q.x * wide, q.y * wide, q.z));
                    var b = BaseBut(h);
                    float like = b.Similarity(goal);
                    if (wide == 1) low = Mathf.Min(low, like);
                    all += $" {h.pts.Count}p {like * 100:0.0}% {b.size.y * 100:0.0}cm;";
                    if (Mathf.Abs(b.size.y - goal.size.y) > 1e-3f) low = 0;
                    yield return null;
                }
            Check(low > 0.985f, "a onda à mão serve, e nenhuma deixa restos por cima da peça:" + all);

            // As linhas abertas.
            var cube = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            ToolStep Open(bool shut) => new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = MillPath.Desenho, form = MillTip.Direita, diameter = 0.05f, depth = 0.03f, shut = shut, pts = new List<Vector3> { new Vector3(-0.5f, -0.5f, 1), new Vector3(0.5f, -0.5f, 0), new Vector3(0, 0.5f, 0) } };
            var old = Open(false);
            float cutOld = Processor.Apply(cube, old).main.volume, cutNew = Processor.Apply(cube, Open(true)).main.volume;
            Check(cutOld < 0.999f && Mathf.Abs(cutNew - cube.volume) < 1e-6f, "um desenho antigo fecha a linha sozinho; um feito no ecrã novo não");
            string key = old.Key();
            MillDrawing.Shut(old);
            Check(old.shut && old.pts.Count == 4 && key != old.Key() && Mathf.Abs(Processor.Apply(cube, old).main.volume - cutOld) < 1e-6f, "mexer num desenho antigo no ecrã novo não muda o que ele corta");
            var again = JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(old));
            Check(again.shut && again.Key() == old.Key(), "o desenho guarda-se e abre igual");
            string without2 = JsonUtility.ToJson(Open(false)).Replace("\"shut\":false,", "").Replace(",\"shut\":false", "");
            var early = JsonUtility.FromJson<ToolStep>(without2);
            Check(!without2.Contains("shut") && !early.shut && early.Key() == Open(false).Key(), "um desenho guardado antes desta versão abre igual");

            // Limites, e quanto demora o pior caso de cada modo.
            var lots = new ToolStep { type = ToolType.Fresa, path = MillPath.Desenho };
            int one = MillDrawing.Most(lots);
            lots.repeat = 2;
            int two = MillDrawing.Most(lots);
            lots.repeat = 8;
            Check(one == 256 && two == 128 && MillDrawing.Most(lots) == 64, $"pontos: {one} uma vez, {two} em duas, {MillDrawing.Most(lots)} em oito");
            foreach (var (mode, tip, n, around) in new[] { (MillMode.Rasgo, MillTip.Bola, 256, 1), (MillMode.Rasgo, MillTip.Bola, 128, 2), (MillMode.Rasgo, MillTip.Bola, 64, 8), (MillMode.Caixa, MillTip.Direita, 256, 1), (MillMode.Caixa, MillTip.Bola, 256, 1), (MillMode.Recorte, MillTip.Direita, 256, 1) })
            {
                var s = new ToolStep { type = ToolType.Fresa, mill = mode, path = MillPath.Desenho, form = tip, diameter = 0.05f, depth = 0.03f, curved = true, repeat = around, shut = true };
                for (int i = 0; i <= n - 1; i++)
                {
                    float a = i % (n - 1) / (n - 1f) * Mathf.PI * 2, r = (around > 1 ? 0.35f : 0.7f) * (1 + 0.15f * Mathf.Sin(a * 9));
                    s.pts.Add(new Vector3(Mathf.Cos(a) * r + (around > 1 ? 0.4f : 0), Mathf.Sin(a) * r, i == 0 ? 1 : 0));
                }
                var w = System.Diagnostics.Stopwatch.StartNew();
                var made = Processor.Apply(cube, s);
                Check(!made.missed && made.main.volume < cube.volume, $"{mode} {tip}, {n} pontos ×{around}: {w.ElapsedMilliseconds} ms, {made.main.polys.Count} faces");
                yield return null;
            }
        }
    }
}
