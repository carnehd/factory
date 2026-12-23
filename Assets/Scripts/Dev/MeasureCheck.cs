using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>As máquinas em centímetros (-parte medidas).</summary>
    public sealed partial class GameCheck
    {
        IEnumerator MeasureRules()
        {
            PartShape Raw(RawForm f, Substance m = Substance.Madeira) => PartShape.Raw(new RawKind(f, m));
            MachineBlueprint Bp(string name, RawForm f, params ToolStep[] steps) => new MachineBlueprint { name = name, rawForm = f, steps = steps.Select(s => s.Clone()).ToList() };
            ToolStep On(PartShape p, ToolStep s) { Measures.Take(s, p); return s; }
            PartShape Do(PartShape p, ToolStep s) => Processor.Apply(p, s).main;
            bool Is(float units, float cm) => Mathf.Abs(units * 100 - cm) < 0.02f;
            var cube = Raw(RawForm.Cubo);

            // O caso do jogador: a mesma lâmina, a 20 cm, quatro vezes seguidas.
            var slice = On(cube, new ToolStep { type = ToolType.Lamina, tilt = 180, yaw = 180, offcut = Offcut.Saida2, pos = new Vector3(0.5f, 0.2f, 0.45f) });
            var rest = Raw(RawForm.Cilindro, Substance.Alumínio);
            var cuts = new List<float>();
            for (int i = 0; i < 4; i++) { var r = Processor.Apply(rest, slice); cuts.Add(r.offcut.size.y); rest = r.main; }
            Check(cuts.All(c => Is(c, 20)) && Is(rest.size.y, 20) && Processor.Apply(rest, slice).missed, $"quatro cortes de 20 cm dão {string.Join(", ", cuts.Select(c => $"{c * 100:0.##}"))} e sobram {rest.size.y * 100:0.##}; a quinta não corta: {Measures.Why(rest, slice)}");

            // O mesmo na fábrica, com máquinas a sério, e uma quinta que já não tem o que cortar.
            Clean();
            SetMoney(50000);
            var same = new MachineBlueprint { name = "Fatia", rawForm = RawForm.Cilindro, rawOf = Substance.Alumínio, steps = { new ToolStep { type = ToolType.Lamina, tilt = 180, yaw = 180, offcut = Offcut.Lixo, pos = new Vector3(0.5f, 0.2f, 0.45f) } } };
            G.PlaceBelts(Way(C(2, 9), C(3, 9)));
            var line = new List<Machine>();
            for (int i = 0; i < 5; i++) { line.Add(G.PlaceMachine(same, C(4 + i * 2, 9), 1)); G.PlaceBelts(Way(C(5 + i * 2, 9), C(5 + i * 2, 9))); }
            var look = G.PlaceInspector(C(14, 9), 1);
            G.PlaceBelts(Way(C(15, 9), C(16, 9)));
            Load(Raw(RawForm.Cilindro, Substance.Alumínio), C(2, 9), 1);
            yield return Run(60, () => look.log.entries.Count == 1);
            Check(look.log.kinds.Count == 1 && Is(look.log.kinds[0].shape.size.y, 20) && line.Take(4).All(m => m.Core.Skipped == null) && line[4].Core.Skipped != null, $"na fábrica sai com {(look.log.kinds.Count > 0 ? look.log.kinds[0].shape.size.y * 100 : 0):0.##} cm, e a quinta máquina avisa: {line[4].Core.Skipped}");

            var thin = Raw(RawForm.Varão);
            var flat = On(cube, new ToolStep { type = ToolType.Lamina });
            Check(Processor.ToolPoint(thin, flat).x == 0 && Is(Do(thin, flat).size.y, 50), "numa peça mais estreita a lâmina horizontal continua ao meio, à mesma altura");

            // Cada ponta, medida numa peça e usada noutra maior ou menor.
            var tall = Do(cube, On(cube, new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 }));
            PartShape bar = Raw(RawForm.Barra), high = Do(bar, new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 }), low = Do(cube, new ToolStep { type = ToolType.Lamina });
            var press = On(cube, new ToolStep { type = ToolType.Prensa, amount = 0.6f });
            Check(Is(Do(cube, press).size.y, 60) && Is(Do(high, press).size.y, 60) && Processor.Apply(low, press).missed, $"a prensa deixa sempre 60 cm; uma peça de 50 passa sem ser prensada: {Measures.Why(low, press)}");
            var deep = On(cube, new ToolStep { type = ToolType.Prensa, amount = 0.4f });
            Check(Processor.Apply(high, deep).missed && Processor.Squash(high, deep) == 1, "uma alta de mais também: " + Measures.Why(high, deep));
            foreach (var profile in new[] { TurnProfile.Cilindro, TurnProfile.Esfera })
            {
                var turn = On(cube, new ToolStep { type = ToolType.Torno, profile = profile, amount = 0.4f });
                Check(Is(Do(cube, turn).size.x, 40) && Is(Do(high, turn).size.x, 40) && Is(Do(low, turn).size.x, 40) && Is(Do(high, turn).size.y, profile == TurnProfile.Esfera ? 40 : 120), $"o torno em {profile} deixa 40 cm de diâmetro em peças de 100, 120 e 50 de altura");
            }
            var ball = On(cube, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Esfera });
            Check(Processor.Apply(low, ball).missed, "uma bola de 100 não se faz numa peça de 50");
            var cone = On(cube, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cone, amount = 0.5f, tip = 0.4f });
            var longCone = Do(high, cone);
            Check(Is(longCone.size.y, 120) && Is(longCone.size.x, 50) && Mathf.Abs(longCone.volume - Mathf.PI * 1.2f / 3 * (0.0625f + 0.025f + 0.01f)) < 0.002f, $"um cone fica com 50 cm em baixo e 20 em cima, da base ao topo da peça ({longCone.volume:0.0000})");
            var drill = On(cube, new ToolStep { type = ToolType.Broca, diameter = 0.2f, amount = 0.3f, pos = new Vector3(0.7f, 0.5f, 0.5f) });
            float Gone(PartShape p, ToolStep s) => p.volume - Do(p, s).volume;
            Check(Mathf.Abs(Gone(cube, drill) - Gone(tall, drill)) < 1e-4f && Mathf.Abs(Gone(cube, drill) - Gone(low, drill)) < 1e-4f && Is(Processor.ToolPoint(bar, drill).x, 20), "a broca fura sempre 30 cm de fundo, a 20 cm do meio");
            var through = On(cube, new ToolStep { type = ToolType.Broca, diameter = 0.2f });
            Check(Processor.DrillThrough(high, through) && Processor.DrillThrough(low, through) && Processor.DrillThrough(low, On(cube, new ToolStep { type = ToolType.Broca, diameter = 0.2f, amount = 0.6f })), "um furo de lado a lado atravessa qualquer peça, e um de 60 cm atravessa uma de 50");
            ToolStep Box(MillPath path) => new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = path, diameter = 0.05f, depth = 0.1f, size = new Vector3(0.3f, 1, 0.2f), pts = { new Vector3(-0.2f, -0.2f, 1), new Vector3(0.2f, -0.2f, 0), new Vector3(0, 0.3f, 0), new Vector3(-0.2f, -0.2f, 0) } };
            var plate = Raw(RawForm.Chapa);
            foreach (var path in new[] { MillPath.Retangulo, MillPath.Circulo, MillPath.Desenho })
            {
                var box = On(cube, Box(path));
                box.depth = 0.05f;
                float a = Gone(cube, box), b = Gone(high, box), c = Gone(plate, box);
                Check(a > 0.0005f && Mathf.Abs(a - b) < 2e-4f && Mathf.Abs(a - c) < 2e-4f, $"a fresa em {path} escava o mesmo em três peças ({a * 1e6f:0}, {b * 1e6f:0} e {c * 1e6f:0} cm³)");
            }
            yield return null;

            // Desenhos de antes: na peça deles, o resultado é o mesmo até ao último número.
            var old = Lantern.Pieces().Where(p => p.steps[0].type != ToolType.Molde).Select(p => new MachineBlueprint { name = p.name, rawForm = p.raw.form, rawOf = p.raw.substance, steps = p.steps.Select(s => s.Clone()).ToList() }).ToList();
            foreach (var p in new[] { TurnProfile.Esfera, TurnProfile.Cone, TurnProfile.Desenho }) old.Add(Bp("Torno " + p, RawForm.Barra, new ToolStep { type = ToolType.Torno, profile = p, amount = 0.7f, tip = 0.3f }));
            old.Add(Bp("Telhado", RawForm.Cubo, new ToolStep { type = ToolType.Lamina, tilt = 45, pos = new Vector3(0.75f, 0.75f, 0.5f) }, new ToolStep { type = ToolType.Lamina, tilt = 45, yaw = 180, pos = new Vector3(0.25f, 0.75f, 0.5f) }));
            List<string> Chain(MachineBlueprint b)
            {
                var l = new List<string>();
                var p = PairPart.Input(b, G.orders, G.library);
                foreach (var s in b.steps) { var r = Processor.Apply(p, s); p = r.main; l.Add(ShapeText.Of(p) + (r.offcut != null ? ShapeText.Of(r.offcut) : "")); }
                return l;
            }
            string bad = "";
            foreach (var b in old)
            {
                var was = Chain(b);
                Measures.Fix(b, G.orders, G.library);
                if (!was.SequenceEqual(Chain(b)) || b.steps.Exists(Measures.Missing) || Measures.Fix(b, G.orders, G.library)) bad += b.name + " ";
            }
            Check(bad == "", $"{old.Count} desenhos antigos convertidos fazem exatamente as mesmas peças {bad}");

            // Escolher na Oficina um passo com outra peça: os centímetros não mudam.
            bad = "";
            int moves = 0;
            foreach (var b in old)
                foreach (var s in b.steps.Where(Measures.Needs))
                    foreach (var p in new[] { cube, high, bar, low, Raw(RawForm.Varão), plate })
                    {
                        var to = s.Clone();
                        Measures.Move(to, p, true);
                        StepResult x = Processor.Apply(p, s), y = Processor.Apply(p, to);
                        moves++;
                        // Um perfil desenhado passa a ter os pontos noutras alturas: fica muito parecido, mas não igual.
                        float slack = s.type == ToolType.Torno && s.profile == TurnProfile.Desenho ? 0.06f * p.volume : 2e-4f;
                        if (x.missed != y.missed && slack < 1e-3f || Mathf.Abs(x.main.volume - y.main.volume) > slack) bad += $"{b.name}/{s.type} em {p.size * 100}: {x.main.volume:0.0000} {y.main.volume:0.0000}; ";
                    }
            Check(bad == "", $"medir outra vez noutra peça não muda nada ({moves} casos) {bad}");
            yield return null;

            // As receitas dos pedidos, feitas à mão com os centímetros que o texto diz.
            PartShape Hand(RawKind raw, params Func<PartShape, ToolStep>[] steps)
            {
                var p = PartShape.Raw(raw);
                foreach (var f in steps) { var s = f(p); Measures.Take(s, p); p = Do(p, s); }
                return p;
            }
            Func<PartShape, ToolStep> Blade(float tilt, float yaw, float? x, float? y, float? z) => p => new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = new Vector3(x / 100 / p.size.x ?? 0.5f, y / 100 / p.size.y ?? 0.5f, z / 100 / p.size.z ?? 0.5f) };
            Func<PartShape, ToolStep> Hole(float tilt, float yaw, float d) => _ => new ToolStep { type = ToolType.Broca, tilt = tilt, yaw = yaw, diameter = d / 100 };
            Func<PartShape, ToolStep> Turn(TurnProfile f, float cm) => p => { var s = new ToolStep { type = ToolType.Torno, profile = f }; s.amount = cm / 200 / Processor.TurnWide(p.size, s); return s; };
            Func<PartShape, ToolStep> Ink(int c) => _ => new ToolStep { type = ToolType.Tinta, color = c };
            RawKind W(RawForm f) => new RawKind(f, Substance.Madeira);
            var made = new (string order, PartShape shape)[]
            {
                ("Meio bloco", Hand(W(RawForm.Cubo), Blade(0, 0, null, 50, null))), ("Disco", Hand(W(RawForm.Cilindro), Blade(0, 0, null, 20, null))),
                ("Rampa", Hand(W(RawForm.Cubo), Blade(45, 0, 50, 50, null))), ("Bola", Hand(W(RawForm.Cubo), Turn(TurnProfile.Esfera, 100))),
                ("Anilha de ferro", Hand(new RawKind(RawForm.Cilindro, Substance.Ferro), Blade(0, 0, null, 20, null), Hole(0, 0, 40))),
                ("Foguetão: corpo", Hand(W(RawForm.Varão), Blade(0, 0, null, 96, null), Ink(4))),
                ("Foguetão: aleta", Hand(W(RawForm.Cubo), Blade(90, 90, null, null, 90), Blade(0, 0, null, 50, null), Blade(90, 0, 40, null, null), Blade(45, 0, null, 32.5f, null), Ink(0))),
                ("Foguetão: escotilha", Hand(W(RawForm.Barra), Blade(90, 0, 20, null, null), Blade(0, 0, null, 20, null), Blade(90, 90, null, null, 108), Hole(90, 90, 10), Ink(1))),
                ("Foguetão: nariz", Hand(W(RawForm.Varão), Blade(0, 0, null, 42, null), Turn(TurnProfile.Cone, 40), Ink(0))),
            };
            bad = "";
            foreach (var (order, shape) in made)
            {
                var o = G.orders.Find(order) ?? G.orders.Upcoming.Append(G.orders.Current).FirstOrDefault(x => x != null && x.title == order);
                if (o == null) bad += order + " não existe; ";
                else if (!o.Accepts(shape)) bad += $"{order} {shape.Similarity(o.target):0.00} ({shape.size * 100} e {o.target.size * 100}); ";
            }
            var both = G.orders.Find("Roda com eixo");
            if (both == null || !both.PartOk(0, Hand(W(RawForm.Cilindro), Blade(0, 0, null, 20, null), Hole(0, 0, 40))) || !both.PartOk(1, Hand(W(RawForm.Cilindro), Turn(TurnProfile.Cilindro, 38)))) bad += "Roda com eixo; ";
            Check(bad == "", $"{made.Length + 1} pedidos aceitam as peças feitas com os centímetros do texto {bad}");

            // O ficheiro das máquinas de antes: converte-se uma vez, com uma cópia ao lado.
            string store = Path.Combine(Application.temporaryCachePath, "medidas.json"), copy = store + ".antes-cm";
            File.Delete(store);
            File.Delete(copy);
            var args = Environment.GetCommandLineArgs();
            int mine = Array.IndexOf(args, "-desenhos");
            if (mine >= 0) File.Copy(args[mine + 1], store);
            else
            {
                var fresh = new BlueprintLibrary(store);
                fresh.Save(Bp("Furo ao lado", RawForm.Barra, new ToolStep { type = ToolType.Broca, tilt = 90, amount = 0.5f }));
            }
            string before = File.ReadAllText(store);
            var lib = new BlueprintLibrary(store);
            string Print() => string.Join("|", lib.items.Select(b => b.name + ":" + (b.IsFurnace || PairPart.Final(b, G.orders, lib) is not PartShape f ? "" : ShapeText.Of(f))));
            string first = Print();
            int unmeasured = lib.items.Sum(b => b.steps.Count(Measures.Missing));
            lib.ToCentimetres(G.orders);
            string text = File.ReadAllText(store);
            Check(unmeasured > 0 && Print() == first && File.ReadAllText(copy) == before && text != before, $"{lib.items.Count} desenhos do ficheiro, {unmeasured} passos convertidos, com as mesmas peças; a cópia ficou como estava");
            lib = new BlueprintLibrary(store);
            lib.ToCentimetres(G.orders);
            Check(File.ReadAllText(store) == text && File.ReadAllText(copy) == before && Print() == first && !lib.items.Exists(b => b.Kind == MachineKind.Braço && b.steps.Exists(Measures.Missing)), "abrir outra vez não mexe em mais nada");
        }
    }
}
