using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Medição (-so-esticar), não muda nada: em que operações e peças o braço de hoje estica, quanto, e se os 30 cm da extensão
    /// chegam. Passa por todos os pedidos fixos (Orders) e por uma grelha de operações em todas as formas de material.
    /// </summary>
    static class StretchCheck
    {
        const float Arm = (RealSaw.Link1 + RealSaw.Link2) * 0.999f;
        static float Cm(float longest) => (longest - 1) * Arm * 100;

        sealed class Sink : IMachineHost
        {
            public bool TryReserveOut(int slot, PartItem item) => true;
            public void PushOut(int slot, PartItem item) => UnityEngine.Object.Destroy(item.t.gameObject);
        }

        static Transform place;

        static void Clear() { foreach (Transform t in place) Kit.DestroyTree(t.gameObject); }

        /// <summary>O mais que o braço estica num passo, numa máquina com estes passos, a partir desta peça.</summary>
        static float One(MachineBlueprint bp, ToolStep step, PartShape shape)
        {
            Clear();
            MachineModel.Body(bp, place);
            var arm = RobotArm.For(bp, place);
            if (arm == null) return 1;
            var tool = new ToolVisual(step, place);
            RobotArm.Longest = 1;
            for (int i = 0; i <= 40; i++) tool.Pose(shape, i / 40f, arm);
            return RobotArm.Longest;
        }

        /// <summary>Uma máquina de juntar a trabalhar de ponta a ponta.</summary>
        static IEnumerator Join(ToolStep join, PartShape a, PartShape b, Action<float> got)
        {
            Clear();
            var bp = new MachineBlueprint { steps = { join } };
            RobotArm.Longest = 1;
            var core = new MachineCore(bp, place, new Sink());
            core.Receive(new PartItem(a, place));
            core.ReceiveSecond(new PartItem(b, place), 0);
            for (float time = 0; time < 40 && core.Processed == 0; time += 0.05f) core.Tick(0.05f);
            got(RobotArm.Longest);
            yield return null;
        }

        static ToolStep Blade(float tilt, float yaw, float y, float x = 0.5f) => new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = new Vector3(x, y, 0.5f) };
        static ToolStep Cut(float tilt, float yaw, float x, float y, float z) => new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = new Vector3(x, y, z) };
        static ToolStep Hole(float tilt, float yaw, float d, float x = 0.5f, float z = 0.5f) => new ToolStep { type = ToolType.Broca, tilt = tilt, yaw = yaw, diameter = d, pos = new Vector3(x, 0.5f, z) };
        static ToolStep Turn(TurnProfile p) => new ToolStep { type = ToolType.Torno, profile = p };
        static ToolStep Paint(int c) => new ToolStep { type = ToolType.Tinta, color = c };
        static RawKind Iron(RawForm f) => new RawKind(f, Substance.Ferro);

        /// <summary>Os pedidos fixos, como em Orders.Fill e Orders.Rocket (sem os do forno, que não têm braço).</summary>
        static List<(string name, RawKind raw, ToolStep[] steps)> Fixed() => new List<(string, RawKind, ToolStep[])>
        {
            ("Meio bloco", RawForm.Cubo, new[] { Blade(0, 0, 0.5f) }),
            ("Rampa", RawForm.Cubo, new[] { Blade(45, 0, 0.5f) }),
            ("Disco", RawForm.Cilindro, new[] { Blade(0, 0, 0.2f) }),
            ("Bloco furado", RawForm.Cubo, new[] { Hole(0, 0, 0.4f) }),
            ("Bola", RawForm.Cubo, new[] { Turn(TurnProfile.Esfera) }),
            ("Cunha de ferro", Iron(RawForm.Cubo), new[] { Blade(45, 0, 0.5f) }),
            ("Foguetão: corpo", RawForm.Varão, new[] { Blade(0, 0, 0.8f), Paint(4) }),
            ("Foguetão: aleta", RawForm.Cubo, new[] { Cut(90, 90, 0.5f, 0.5f, 0.9f), Blade(0, 0, 0.5f), Cut(90, 0, 0.4f, 0.5f, 0.5f), Blade(45, 0, 0.65f), Paint(0) }),
            ("Foguetão: escotilha", RawForm.Barra, new[] { Cut(90, 0, 0.4f, 0.5f, 0.5f), Blade(0, 0, 0.4f), Cut(90, 90, 0.5f, 0.5f, 0.9f), Hole(90, 90, 0.1f), Paint(1) }),
            ("Foguetão: nariz", RawForm.Varão, new[] { Blade(0, 0, 0.35f), Turn(TurnProfile.Cone), Paint(0) }),
            ("Rampa furada", RawForm.Cubo, new[] { Blade(45, 0, 0.5f), Hole(0, 0, 0.3f) }),
            ("Anilha de ferro", Iron(RawForm.Cilindro), new[] { Blade(0, 0, 0.2f), Hole(0, 0, 0.4f) }),
            ("Bola vermelha", RawForm.Cubo, new[] { Turn(TurnProfile.Esfera), Paint(0) }),
            ("Peão de xadrez", RawForm.Varão, new[] { new ToolStep { type = ToolType.Torno, profile = TurnProfile.Desenho, radii = new[] { 1, 0.9f, 0.5f, 0.4f, 0.35f, 0.35f, 0.75f, 0.7f, 0 } } }),
            ("Roda", RawForm.Cilindro, new[] { Blade(0, 0, 0.2f), Hole(0, 0, 0.4f) }),
            ("Eixo", RawForm.Cilindro, new[] { new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = 0.38f } }),
            ("Telhado azul", RawForm.Cubo, new[] { Blade(45, 0, 0.75f, 0.75f), Blade(45, 180, 0.75f, 0.25f), Paint(1) }),
            ("Cruz de furos", RawForm.Cubo, new[] { Hole(0, 0, 0.4f), Hole(90, 0, 0.4f), Hole(90, 90, 0.4f) }),
        };

        static PartShape Make(RawKind raw, IEnumerable<ToolStep> steps)
        {
            var s = PartShape.Raw(raw);
            foreach (var st in steps) s = Processor.Apply(s, st).main;
            return s;
        }

        public static IEnumerator Run(Action<string> fail)
        {
            place = new GameObject("Medir o braço").transform;
            place.position = new Vector3(0, 0, -3000);
            var lines = new List<string>();
            void Say(string s) { lines.Add(s); Debug.Log("[Tapete] Esticar: " + s); }
            float stroke = RealReach.Stroke * 100;

            // Pedidos fixos, passo a passo, na máquina com todos os passos do pedido.
            var worstFixed = 0f;
            var fixedList = Fixed();
            foreach (var (name, raw, steps) in fixedList)
            {
                var bp = new MachineBlueprint { steps = steps.ToList() };
                var shape = PartShape.Raw(raw);
                float most = 1;
                string at = "";
                foreach (var st in steps)
                {
                    float l = One(bp, st, shape);
                    if (l > most) { most = l; at = $"{st.type} tilt {st.tilt:0} yaw {st.yaw:0}"; }
                    shape = Processor.Apply(shape, st).main;
                }
                worstFixed = Mathf.Max(worstFixed, most);
                Say($"pedido {name}: {(most > 1.0005f ? $"estica {Cm(most):0.0} cm ({at})" : "não estica")}");
                yield return null;
            }
            // Pedidos de juntar.
            var parts = fixedList.ToDictionary(x => x.name, x => Make(x.raw, x.steps));
            var joins = new (string name, ToolStep join, PartShape a, PartShape b)[]
            {
                ("Foguetão: corpo e nariz", new ToolStep { type = ToolType.Junta }, parts["Foguetão: corpo"], parts["Foguetão: nariz"]),
                ("Cruz de ferro", new ToolStep { type = ToolType.Junta, turn = 90, fixing = Fixing.Solda }, PartShape.Raw(Iron(RawForm.Barra)), PartShape.Raw(Iron(RawForm.Barra))),
                ("Roda com eixo", new ToolStep { type = ToolType.Junta, fixing = Fixing.Encaixe }, parts["Roda"], parts["Eixo"]),
            };
            foreach (var (name, join, a, b) in joins)
            {
                float most = 1;
                yield return Join(join, a, b, l => most = l);
                worstFixed = Mathf.Max(worstFixed, most);
                Say($"pedido {name}: {(most > 1.0005f ? $"estica {Cm(most):0.0} cm" : "não estica")}");
            }
            Say($"pedidos fixos: o pior estica {Cm(worstFixed):0.0} cm");

            // Grelha de operações em todas as formas.
            var cases = new List<(string kind, ToolStep step)>();
            foreach (float tilt in new[] { 0f, 30, 45, 60, 90 })
                foreach (float yaw in new[] { 0f, 90, 180, 270 })
                    foreach (float y in new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f })
                        foreach (float x in new[] { 0.1f, 0.5f, 0.9f })
                            cases.Add(("Lâmina", Blade(tilt, yaw, y, x)));
            foreach (float tilt in new[] { 0f, 45, 90 })
                foreach (float yaw in new[] { 0f, 90, 180, 270 })
                    foreach (float d in new[] { 0.05f, 0.2f, 0.4f, 0.9f })
                        foreach (float x in new[] { 0.1f, 0.5f, 0.9f })
                            foreach (float z in new[] { 0.1f, 0.5f, 0.9f })
                                cases.Add(("Broca", Hole(tilt, yaw, d, x, z)));
            foreach (TurnProfile p in Enum.GetValues(typeof(TurnProfile)))
                foreach (int axis in new[] { 0, 1, 2 })
                    cases.Add(("Torno", new ToolStep { type = ToolType.Torno, profile = p, axis = axis }));
            foreach (float amount in new[] { 0.2f, 0.5f, 0.8f }) cases.Add(("Prensa", new ToolStep { type = ToolType.Prensa, amount = amount }));
            foreach (int axis in new[] { 0, 1, 2 }) cases.Add(("Rotador", new ToolStep { type = ToolType.Rotador, axis = axis }));
            foreach (int faces in new[] { 0, 1, 2 }) cases.Add(("Tinta", new ToolStep { type = ToolType.Tinta, color = 1, faces = faces }));
            foreach (MillPath path in Enum.GetValues(typeof(MillPath)))
                foreach (float tilt in new[] { 0f, 90 })
                    foreach (float yaw in new[] { 0f, 90, 180, 270 })
                        foreach (float d in new[] { 0.05f, 0.2f })
                            cases.Add(("Fresa", new ToolStep { type = ToolType.Fresa, path = path, tilt = tilt, yaw = yaw, diameter = d, depth = 0.1f, size = new Vector3(0.9f, 1, 0.9f) }));

            var byKind = new Dictionary<string, (int n, int over, float most, string worst, int beyond)>();
            int done = 0;
            foreach (RawForm form in Enum.GetValues(typeof(RawForm)))
            {
                var shape = PartShape.Raw(form);
                foreach (var (kind, step) in cases)
                {
                    var bp = new MachineBlueprint { steps = { step } };
                    float l = One(bp, step, shape);
                    string key = $"{kind} em {form}";
                    byKind.TryGetValue(key, out var v);
                    v.n++;
                    if (l > 1.0005f) v.over++;
                    if (Cm(l) > stroke) v.beyond++;
                    if (l > v.most) { v.most = l; v.worst = $"tilt {step.tilt:0}, yaw {step.yaw:0}, pos {step.pos.x:0.0}/{step.pos.y:0.0}/{step.pos.z:0.0}, d {step.diameter:0.00}, eixo {step.axis}, {step.path}"; }
                    byKind[key] = v;
                    if (++done % 40 == 0) yield return null;
                }
            }
            float all = 1;
            foreach (var kv in byKind.OrderBy(k => k.Key))
            {
                var v = kv.Value;
                all = Mathf.Max(all, v.most);
                if (v.over == 0) Say($"{kv.Key}: nunca estica ({v.n} casos)");
                else Say($"{kv.Key}: estica em {v.over} de {v.n}, até {Cm(v.most):0.0} cm ({v.worst}); {(v.beyond > 0 ? $"{v.beyond} passam dos {stroke:0} cm" : "a extensão cobre todos")}");
            }
            Say($"grelha: o pior estica {Cm(all):0.0} cm");

            // Juntar: todas as faces e fixações com cubos e barras.
            float joinMost = 1;
            foreach (JointFace f in Enum.GetValues(typeof(JointFace)))
                foreach (Fixing x in Enum.GetValues(typeof(Fixing)))
                    foreach (var (a, b) in new[] { (RawForm.Cubo, RawForm.Cubo), (RawForm.Barra, RawForm.Barra), (RawForm.Tábua, RawForm.Cubo) })
                    {
                        float most = 1;
                        yield return Join(new ToolStep { type = ToolType.Junta, face = f, fixing = x }, PartShape.Raw(a), PartShape.Raw(b), l => most = l);
                        joinMost = Mathf.Max(joinMost, most);
                        if (most > 1.0005f) Say($"Juntar {f} {x}, {a} com {b}: estica {Cm(most):0.0} cm");
                    }
            Say($"juntar: o pior estica {Cm(joinMost):0.0} cm");
            Clear();
            UnityEngine.Object.Destroy(place.gameObject);
        }
    }
}
