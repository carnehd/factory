using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A Saliência da fresa: entra no furo feito pela Caixa com os mesmos números? (-parte saliencia)</summary>
        IEnumerator BossClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            // O bloco da imagem: 100 × 40 × 20 cm.
            var block = Processor.Apply(PartShape.Raw(RawForm.Cubo), new ToolStep { type = ToolType.Lamina, tilt = 0, pos = new Vector3(0.5f, 0.2f, 0.5f) }).main;
            block = Processor.Apply(block, new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 90, pos = new Vector3(0.5f, 0.5f, 0.4f) }).main;
            if (Mathf.Abs(block.size.z - 0.4f) > 0.01f) block = Processor.Apply(Processor.Apply(PartShape.Raw(RawForm.Cubo), new ToolStep { type = ToolType.Lamina, tilt = 0, pos = new Vector3(0.5f, 0.2f, 0.5f) }).main, new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 90, pos = new Vector3(0.5f, 0.5f, 0.6f) }).main;
            Check((block.size - new Vector3(1, 0.2f, 0.4f)).magnitude < 0.01f, $"o bloco tem {block.size.x * 100:0} × {block.size.z * 100:0} × {block.size.y * 100:0} cm");
            var cube = PartShape.Raw(RawForm.Cubo);

            List<Vector3> Round(System.Func<float, float> r, int n, float x = 0) => Enumerable.Range(0, n + 1).Select(i => { float a = i % n * Mathf.PI * 2 / n; return new Vector3(x + Mathf.Cos(a) * r(a), Mathf.Sin(a) * r(a), i == 0 ? 1 : 0); }).ToList();
            ToolStep Mills(MillPath path, float wide, float deep, float a, float b = 0, float at = 0.5f, float turn = 0) => new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = path, diameter = wide, depth = deep, size = new Vector3(a, 1, b), pos = new Vector3(at, 0.5f, 0.5f), turn = turn };
            ToolStep Drawn(float wide, float deep, bool curved, List<Vector3> pts) => new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = MillPath.Desenho, diameter = wide, depth = deep, shut = true, curved = curved, pts = pts };
            var all = new List<(string name, PartShape from, ToolStep step)>
            {
                ("círculo no bloco", block, Mills(MillPath.Circulo, 0.05f, 0.1f, 0.7f)),
                ("círculo, ponta de 10", block, Mills(MillPath.Circulo, 0.1f, 0.05f, 0.7f)),
                ("círculo, ponta de 20", cube, Mills(MillPath.Circulo, 0.2f, 0.3f, 0.6f)),
                ("círculo ao lado", block, Mills(MillPath.Circulo, 0.05f, 0.1f, 0.7f, at: 0.28f)),
                ("retângulo", block, Mills(MillPath.Retangulo, 0.05f, 0.1f, 0.6f, 0.5f)),
                ("retângulo, ponta de 20", cube, Mills(MillPath.Retangulo, 0.2f, 0.2f, 0.7f, 0.5f)),
                ("desenho em estrela", cube, Drawn(0.05f, 0.1f, true, Round(a => 0.5f + 0.15f * Mathf.Cos(a * 4), 32))),
                ("desenho em cruz", cube, Drawn(0.1f, 0.15f, false, new List<Vector3> { new(-0.2f, -0.6f, 1), new(0.2f, -0.6f), new(0.2f, -0.2f), new(0.6f, -0.2f), new(0.6f, 0.2f), new(0.2f, 0.2f), new(0.2f, 0.6f), new(-0.2f, 0.6f), new(-0.2f, 0.2f), new(-0.6f, 0.2f), new(-0.6f, -0.2f), new(-0.2f, -0.2f), new(-0.2f, -0.6f) })),
                ("dois círculos desenhados", cube, Drawn(0.05f, 0.1f, true, Round(_ => 0.25f, 16, -0.5f).Concat(Round(_ => 0.25f, 16, 0.5f)).ToList())),
            };
            var fits = new ToolStep { type = ToolType.Junta, face = JointFace.Topo, fixing = Fixing.Encaixe };
            foreach (var (name, from, hole) in all)
            {
                var boss = hole.Clone();
                boss.mill = MillMode.Saliencia;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var stands = Processor.Apply(from, boss);
                long took = watch.ElapsedMilliseconds;
                var dug = Processor.Apply(from, hole);
                // O que uma tira e o que a outra deixa são a mesma forma: juntos, dão a fatia toda.
                float slab = from.volume * hole.depth / from.size.y, both = from.volume - dug.main.volume + from.volume - stands.main.volume;
                Check(!stands.missed && !dug.missed && stands.offcut == null && Mathf.Abs(slab - both) < 2e-4f, $"{name}: o que fica de pé é o que a caixa tira ({(slab - both) * 1e6f:0.0} cm³ de diferença, {took} ms)");
                Check((stands.main.size - from.size).magnitude < 1e-3f, $"{name}: a peça fica com as medidas de fora ({stands.main.size.x * 100:0.#} × {stands.main.size.z * 100:0.#} × {stands.main.size.y * 100:0.#})");
                // Vira-se ao contrário e desce para o furo. Ao comprido, para uma saliência ao lado ficar do mesmo lado.
                var over = Processor.Apply(stands.main, new ToolStep { type = ToolType.Rotador, axis = 0, angle = 180 }).main;
                var j = Joint.Make(dug.main, over, fits);
                Check(j.Ok && Mathf.Abs(j.depth - hole.depth) < 1e-3f, $"{name}: virada, entra {j.depth * 100:0.0} cm de {hole.depth * 100:0.0} e encaixa {j.problem}");
                var tight = Joint.Make(dug.main, over, new ToolStep { type = ToolType.Junta, face = JointFace.Topo, fixing = Fixing.Cola });
                Check(tight.Ok, $"{name}: e cola-se {tight.problem}");

                // O que se vê a cortar nunca tira da forma que há de ficar.
                var live = new Mill.Live(from, boss, false);
                float Left(int i) => live.Make(i) is PartShape p ? (float)p.bodies.Sum(b => Solid.Volume(b.polys)) : 0;
                float was = from.volume, least = stands.main.volume;
                string bad = null;
                for (int i = 1; i <= live.Moments; i += Mathf.Max(1, live.Moments / 6))
                {
                    float v = Left(i);
                    if (v < least - 3e-4f || v > was + 3e-4f) bad += $" {i}/{live.Moments}: {v:0.0000} (antes {was:0.0000}, fim {least:0.0000})";
                    was = v;
                }
                float end = Left(live.Moments);
                Check(bad == null && Mathf.Abs(end - least) < 2e-3f, $"{name}: a cortar vai sempre a descer até à peça final, falta {(end - least) * 1e6f:0} cm³{bad}");
                yield return null;
            }
            // De lado, e mais fundo do que a peça.
            foreach (float yaw in new[] { 180f, 90f, 0f, 270f })
            {
                var s = Mills(MillPath.Circulo, 0.1f, 0.2f, 0.5f);
                (s.tilt, s.yaw, s.mill) = (90, yaw, MillMode.Saliencia);
                var r = Processor.Apply(cube, s).main;
                float ring = 12 * Mathf.Sin(Mathf.PI / 12) * 0.0625f * 0.2f;
                Check(Mathf.Abs(r.volume - (0.8f + ring)) < 1e-3f, $"de lado ({yaw}°) também: {r.volume:0.000} de {0.8f + ring:0.000}");
            }
            {
                var s = Mills(MillPath.Circulo, 0.1f, 1, 0.5f);
                s.mill = MillMode.Saliencia;
                var r = Processor.Apply(cube, s).main;
                Check(Mathf.Abs(r.size.x - 0.5f) < 0.01f && Mathf.Abs(r.size.y - 1) < 1e-3f, $"com a fundura toda, fica só a forma ({r.size.x * 100:0} × {r.size.y * 100:0} cm)");
            }

            // Na Oficina, com cliques.
            var w = g.workshop;
            var bp = ReachTrial.Make("Saliente", 2, new ToolStep { type = ToolType.Lamina, tilt = 0, pos = new Vector3(0.5f, 0.3f, 0.5f) }, new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = MillPath.Circulo, diameter = 0.05f, depth = 0.1f, size = new Vector3(0.5f, 1, 0.5f), pos = Vector3.one * 0.5f, repeat = 3 });
            g.library.Save(bp);
            g.OpenWorkshop(bp);
            yield return Wait(0.6f);
            yield return ClickUi("ws-frame-1");
            yield return Wait(0.5f);
            Shot("caixa");
            yield return Wait(0.3f);
            VisualElement Line(string says) => Root.Query<Label>().ToList().FirstOrDefault(l => Seen(l) && l.text == says);
            for (var e = Line("Corte"); e != null; e = e.parent) if (e is Button b) { log.Add("abre " + b.name); yield return ClickUi(b.name); break; }
            yield return Wait(0.4f);
            Shot("modos");
            yield return Wait(0.3f);
            yield return ClickText("Saliência");
            yield return Wait(0.6f);
            var m = w.Draft.steps[1];
            Check(m.mill == MillMode.Saliencia && m.repeat == 1, $"clicar em Saliência escolhe-a ({m.mill}, à volta {m.repeat})");
            Shot("saliencia");
            yield return Wait(0.3f);
            m.path = MillPath.Desenho;
            m.pts = Round(a => 0.5f + 0.15f * Mathf.Cos(a * 5), 40);
            (m.shut, m.curved) = (true, true);
            w.Changed(true);
            yield return Wait(0.6f);
            Shot("desenho");
            yield return Wait(0.3f);
            m.path = MillPath.Circulo;
            w.Changed(true);
            yield return Wait(0.5f);
            g.CloseWorkshop(null);
            yield return Wait(0.3f);
            var again = JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(m));
            Check(again.Stands, "guardada e lida, continua a ser Saliência");

            // O braço a cortar, a meio.
            bp.steps[1] = m.Clone();
            g.library.Save(bp);
            g.OpenWorkshop(bp);
            yield return Wait(0.4f);
            yield return ClickUi("ws-frame-1");
            yield return ClickText("Testar");
            yield return ClickUi("ws-rate-50");
            for (int i = 0; i < 4; i++) { yield return Wait(1.3f); Shot("corta" + i); }
            yield return Wait(0.3f);
        }
    }
}
