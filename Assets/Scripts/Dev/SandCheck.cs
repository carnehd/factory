using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>A lixa (-parte lixa): só madeira, por faces, sem mudar medidas, e a peça volta igual depois de guardada.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator SandRules()
        {
            PartShape Raw(RawForm f, Substance m = Substance.Madeira) => PartShape.Raw(new RawKind(f, m));
            PartShape Do(PartShape p, ToolStep s) => Processor.Apply(p, s).main;
            ToolStep Lixa(int faces = 0) => new ToolStep { type = ToolType.Lixa, faces = faces };
            ToolStep Ink(int faces) => new ToolStep { type = ToolType.Tinta, faces = faces, color = 1 };
            double Area(PartShape p, int tag) => p.polys.Where(q => q.tag == tag).Sum(q => q.Area());
            double All(PartShape p) => p.polys.Sum(q => q.Area());
            bool Same(PartShape a, PartShape b) => (a.size - b.size).sqrMagnitude < 1e-10f && Mathf.Abs(a.volume - b.volume) < 1e-6f && a.Similarity(b) > 0.9999f;
            var cube = Raw(RawForm.Cubo);

            string bad = "";
            foreach (RawForm f in System.Enum.GetValues(typeof(RawForm)))
            {
                var p = Raw(f);
                var r = Processor.Apply(p, Lixa());
                if (r.missed || Sanding.Of(r.main) != 2 || !Same(p, r.main) || Mathf.Abs((float)(All(p) - Area(r.main, FaceTag.Sanded))) > 1e-6f) bad += f + " ";
            }
            Check(bad == "", "todas as formas de madeira ficam lixadas por inteiro, com as mesmas medidas " + bad);
            var top = Do(cube, Lixa(1));
            var sides = Do(cube, Lixa(2));
            Check(System.Math.Abs(Area(top, FaceTag.Sanded) - 1) < 1e-6 && System.Math.Abs(Area(sides, FaceTag.Sanded) - 4) < 1e-6 && Sanding.Of(top) == 1 && Sanding.Say(top) == "Lixada em parte", "só o topo é uma face, só os lados são quatro");
            Check(Sanding.Of(cube) == 0 && Sanding.Say(cube) == null && !Processor.Apply(top, Lixa()).missed && Processor.Apply(top, Lixa(1)).missed && Sanding.Why(top, Lixa(1)) == "a peça já está lixada", "o que já está liso não se lixa outra vez");

            foreach (var m in new[] { Substance.Ferro, Substance.Alumínio, Substance.Vidro })
            {
                var p = Raw(RawForm.Cubo, m);
                var r = Processor.Apply(p, Lixa());
                if (!r.missed || r.main != p || !Measures.Why(p, Lixa()).StartsWith("a lixa só trabalha madeira e a peça é de")) bad += m + " ";
            }
            Check(bad == "" && Processor.Apply(PartShape.Raw(RawKind.Sand), Lixa()).missed, $"ferro, alumínio, vidro e areia passam sem ser trabalhados: {Measures.Why(Raw(RawForm.Cubo, Substance.Ferro), Lixa())} {bad}");

            // Madeira e ferro na mesma peça: só a madeira fica lisa.
            var iron = Raw(RawForm.Cubo, Substance.Ferro);
            var mixed = new PartShape(new List<SolidPart> { cube.bodies[0], iron.bodies[0].Moved(new V3d(0, 1, 0)) }, out _);
            var half = Do(mixed, Lixa());
            Check(half.bodies[0].polys.All(q => q.tag == FaceTag.Sanded) && half.bodies[1].polys.All(q => q.tag == FaceTag.Raw) && Sanding.Of(half) == 2 && Mathf.Abs(half.Share(Substance.Ferro) - 0.5f) < 1e-4f, "numa peça de madeira e ferro só a madeira é lixada");

            // Tinta.
            var red = Do(cube, Ink(0));
            var cap = Do(Do(cube, Ink(1)), Lixa());
            Check(Processor.Apply(red, Lixa()).missed && Sanding.Why(red, Lixa()) == "a madeira está tapada com tinta" && Mathf.Abs(cap.TagShare(FaceTag.FirstPaint + 1) - 1 / 6f) < 1e-3f && Mathf.Abs((float)Area(cap, FaceTag.Sanded) - 5) < 1e-5f,
                "a tinta fica: só se lixa a madeira à vista");
            Check(Sanding.Of(Do(Do(cube, Lixa()), Ink(0))) == 0, "pintar por cima tapa a madeira lixada");

            // Cortar e furar depois.
            var cut = Processor.Apply(Do(cube, Lixa()), new ToolStep { type = ToolType.Lamina });
            var hole = Do(Do(cube, Lixa()), new ToolStep { type = ToolType.Broca, diameter = 0.2f });
            Check(System.Math.Abs(Area(cut.main, FaceTag.Cut) - 1) < 1e-6 && System.Math.Abs(Area(cut.main, FaceTag.Sanded) - 3) < 1e-6 && Sanding.Of(cut.offcut) == 1 && Area(hole, FaceTag.Cut) > 0.5 && Sanding.Of(hole) == 1, "cortada ou furada depois, a face nova fica por lixar");
            var turned = Do(Do(top, new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 }), new ToolStep { type = ToolType.Prensa, amount = 0.6f });
            Check(Sanding.Of(turned) == 1 && turned.polys.Count(q => q.tag == FaceTag.Sanded && System.Math.Abs(q.plane.n.y) < 0.1) == 1, "rodada e prensada, a face lixada vai com a peça");

            // Os pedidos aceitam o mesmo que aceitavam.
            var orders = G.orders.Upcoming.Append(G.orders.Current).Where(o => o != null && o.target != null).ToList();
            int woods = 0;
            foreach (var o in orders)
            {
                var s = Do(o.target, Lixa());
                if (Sanding.Of(s) > 0) woods++;
                if (o.Accepts(o.target) != o.Accepts(s) || o.target.Similarity(s) < 0.9999f) bad += o.title + " ";
            }
            Check(bad == "" && woods > 3, $"{woods} pedidos com madeira aceitam a peça lixada tal como a por lixar {bad}");

            // Guardada e aberta outra vez.
            foreach (var p in new[] { Do(cube, Lixa()), top, cap, cut.main, hole, half, Do(Raw(RawForm.Rolo), Lixa(2)) })
                if (ShapeText.Of(ShapeText.Read(ShapeText.Of(p))) != ShapeText.Of(p) || Sanding.Of(ShapeText.Read(ShapeText.Of(p))) != Sanding.Of(p)) bad += "peça ";
            var step = JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(Lixa(2)));
            Check(bad == "" && step.type == ToolType.Lixa && step.faces == 2 && Lixa(1).Key() != Lixa(2).Key() && Tools.Cost(ToolType.Lixa) == 50, "as peças e o passo leem-se do ficheiro como estavam, e a lixa custa 50 €");

            // O caminho: passa por todas as faces, acaba com a peça que a regra dá, e o prato nunca entra nela.
            var cone = Do(cube, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cone, amount = 1, tip = 0.3f });
            var ball = Do(cube, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Esfera });
            var ramp = Do(cube, new ToolStep { type = ToolType.Lamina, tilt = 45 });
            foreach (var (name, p) in new[] { ("cubo", cube), ("cilindro", Raw(RawForm.Cilindro)), ("varão", Raw(RawForm.Varão)), ("tábua", Raw(RawForm.Tábua)), ("rolo", Raw(RawForm.Rolo)), ("cone", cone), ("bola", ball), ("rampa", ramp), ("furo", Do(cube, new ToolStep { type = ToolType.Broca, diameter = 0.4f })) })
                foreach (int faces in new[] { 0, 1, 2 })
                {
                    var path = Sanding.Path.For(p, faces);
                    var want = Do(p, Lixa(faces));
                    var last = path.Now(1);
                    float before = 0;
                    int steps = 0;
                    PartShape was = null;
                    for (float x = 0; x <= 1; x += 0.004f)
                    {
                        var k = path.At(x);
                        var now = path.Now(x);
                        if (now != was) { float a = (float)Area(now, FaceTag.Sanded); if (a < before - 1e-5f) bad += $"{name}/{faces} anda para trás; "; before = a; was = now; steps++; }
                        if (float.IsNaN(k.at.x) || k.at.magnitude > 1.6f) bad += $"{name}/{faces} fora em {x}; ";
                        if (!k.on) continue;
                        // O meio e a borda do prato, um pouco acima da lixa, têm de estar fora da peça.
                        var back = Quaternion.Euler(0, -k.angle, 0);
                        var q = Quaternion.FromToRotation(Vector3.up, k.normal);
                        for (int i = 0; i < 9; i++)
                        {
                            var v = back * (k.at + k.normal * 0.06f + (i == 0 ? Vector3.zero : q * Quaternion.Euler(0, i * 45, 0) * Vector3.right * Sanding.Pad * 0.8f));
                            if (p.bodies.Exists(b => b.polys.Count < 400 && Convex(name) && b.polys.All(f => f.plane.Distance(new V3d(v)) < 0))) { bad += $"{name}/{faces} entra na peça em {x:0.00}; "; break; }
                        }
                    }
                    if (last == null) { if (!Processor.Apply(p, Lixa(faces)).missed) bad += $"{name}/{faces} sem caminho; "; continue; }
                    if (Mathf.Abs((float)(Area(last, FaceTag.Sanded) - Area(want, FaceTag.Sanded))) > 1e-4f || Mathf.Abs((float)(All(last) - All(p))) > 1e-4f) bad += $"{name}/{faces} acaba com {Area(last, FaceTag.Sanded):0.000} em vez de {Area(want, FaceTag.Sanded):0.000}; ";
                    if (faces == 0 && steps < 8) bad += $"{name} só muda {steps} vezes; ";
                }
            static bool Convex(string n) => n != "furo";
            Check(bad == "", "a lixa passa por todas as faces, a peça fica lisa aos poucos, e o prato não entra nela " + bad);
            yield return null;

            // A linha de ensaio, a andar.
            Clean();
            SetMoney(200000);
            G.ResizeWarehouse(24, 14);
            G.warehouse.Endless = true;
            var (plain, sanded, wood, metal) = SandTrial.Build(G);
            Check(plain != null && sanded != null && wood != null && metal != null, "a linha de ensaio monta-se toda");
            G.belts.Moments = G.belts.Slips = 0;
            int rides = 0, halts = 0;
            yield return Run(150, () => plain.log.entries.Count >= 12 && sanded.log.entries.Count >= 12 && metal.Core.Processed >= 2, () => { rides += G.belts.Count; halts += G.belts.Runs.Lines.Count(l => l.halted); });
            Check(rides > 1000 && G.belts.Slips * 200 < rides, $"as peças não escorregam a meio dos tapetes ({G.belts.Slips} em {rides} passos de peça; {halts} passos de tapete parado)");
            Check(plain.log.kinds.Count == 1 && sanded.log.kinds.Count == 1 && plain.log.entries.Count >= 12 && sanded.log.entries.Count >= 12 && Sanding.Of(plain.log.kinds[0].shape) == 0 && Sanding.Of(sanded.log.kinds[0].shape) == 2 && Same(plain.log.kinds[0].shape, sanded.log.kinds[0].shape),
                $"passam {plain.log.entries.Count} por lixar e {sanded.log.entries.Count} lixadas, com as mesmas medidas ({sanded.log.kinds.FirstOrDefault()?.shape.size * 100})");
            Check(metal.Core.Processed >= 2 && metal.Core.Skipped == "a lixa só trabalha madeira e a peça é de alumínio" && wood.Core.Skipped == null, $"o alumínio passa inteiro e a máquina diz: {metal.Core.Skipped}");

            // A fábrica fecha e abre com as peças lixadas nas inspeções e nos tapetes.
            // O que ia nos garfos volta para a estante, e os cêntimos da luz arredondam-se na última casa ao passar pelo texto.
            string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s, "(\"light\": [0-9]+\\.[0-9]{0,6})[0-9]*", "$1");
            string text = Plain(Sheet());
            G.Save(true);
            yield return Crash();
            string again = Plain(Sheet());
            var back2 = G.grid.entities.OfType<Inspector>().ToList();
            Check(again == text && back2.Count == 2 && back2.Exists(i => i.log.kinds.Exists(k => Sanding.Of(k.shape) == 2)), "a fábrica volta igual, com a peça lixada na inspeção: " + Difference(text, again));
        }
    }
}
