using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O lampião: um pedido só para experimentar todas as máquinas, com sete peças e todos os materiais.
    /// Só existe quando o jogo abre com -lampiao. As medidas são as que se escolhem à mão na Oficina.
    /// </summary>
    public static class Lantern
    {
        public const string Title = "Lampião";
        public const int Green = 3, Red = 0;
        /// <summary>Os ensaios ligam-no sem a linha de comandos.</summary>
        public static bool forced;
        public static bool On => forced || SketchTrial.On || Array.IndexOf(Environment.GetCommandLineArgs(), "-lampiao") >= 0;

        public sealed class Piece
        {
            public string name, how;
            public RawKind raw;
            public ToolStep[] steps;
            public PartShape Make()
            {
                var s = PartShape.Raw(raw);
                foreach (var t in steps) s = Processor.Apply(s, t).main;
                return s;
            }
        }

        static ToolStep Blade(float y) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) };
        static ToolStep Hole(float d, float tilt = 0, float yaw = 0, float y = 0.5f, float deep = 1) =>
            new ToolStep { type = ToolType.Broca, diameter = d, tilt = tilt, yaw = yaw, amount = deep, pos = new Vector3(0.5f, y, 0.5f) };
        static ToolStep Mill(MillMode mode, MillPath path, MillTip tip, float wide, float deep) =>
            new ToolStep { type = ToolType.Fresa, mill = mode, path = path, form = tip, diameter = wide, depth = deep };

        static ToolStep Ring(MillMode mode, float size, float wide, float deep, float x = 0.5f, int around = 1)
        {
            var s = Mill(mode, MillPath.Circulo, MillTip.Direita, wide, deep);
            s.size = new Vector3(size, size, size);
            s.pos = new Vector3(x, 0.5f, 0.5f);
            s.repeat = around;
            return s;
        }

        /// <summary>A onda da base: oito voltas entre 14 e 22 cm do meio, numa face com 30 de raio.</summary>
        static ToolStep Wave()
        {
            var s = Mill(MillMode.Rasgo, MillPath.Desenho, MillTip.Bola, 0.05f, 0.02f);
            s.curved = true;
            for (int i = 0; i <= 32; i++)
            {
                float a = i % 32 / 32f * Mathf.PI * 2, r = (0.18f + 0.04f * Mathf.Cos(a * 8)) / 0.3f;
                s.pts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, i == 0 ? 1 : 0));
            }
            return s;
        }

        static ToolStep Slots()
        {
            var s = Mill(MillMode.Rasgo, MillPath.Reta, MillTip.Direita, 0.05f, 0.02f);
            s.tilt = 90;
            s.size = new Vector3(0.5f, 0.5f, 0.5f);
            s.repeat = 12;
            return s;
        }

        public static List<Piece> Pieces() => new List<Piece>
        {
            new Piece { name = "Base", raw = new RawKind(RawForm.Cubo, Substance.Madeira),
                how = "Lâmina a 20 cm de altura. Fresa: recorte em círculo, 70 cm, ponta 10. Contorno, ponta curva 10, 5 cm. Desenho em onda, ponta bola 5, 2 cm. Caixa em círculo, 22,4 cm, ponta direita 5, 4 cm. Broca de 10 ao centro. Fresa do lado: reta ao alto, 10 cm, ponta 5, 2 cm, 12 à volta.",
                steps = new[] { Blade(0.2f), Ring(MillMode.Recorte, 0.7f, 0.1f, 1), Mill(MillMode.Rasgo, MillPath.Contorno, MillTip.Curva, 0.1f, 0.05f), Wave(), Ring(MillMode.Caixa, 0.32f, 0.05f, 0.04f), Hole(0.1f), Slots() } },
            new Piece { name = "Anel", raw = new RawKind(RawForm.Varão, Substance.Alumínio), how = "Lâmina a 6 cm de altura. Torno em cilindro, 18 cm de diâmetro. Broca de 10 ao centro.",
                steps = new[] { Blade(0.05f), new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = 0.45f }, Hole(0.1f) } },
            new Piece { name = "Haste", raw = new RawKind(RawForm.Barra, Substance.Ferro), how = "Rodar para a frente, 90°. Lâmina a 36 cm de altura. Torno em cilindro, 10 cm de diâmetro.",
                steps = new[] { new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 }, Blade(0.3f), new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = 0.2f } } },
            new Piece { name = "Prato", raw = new RawKind(RawForm.Varão, Substance.Ferro),
                how = "Lâmina a 24 cm de altura. Prensa a 12 cm. Serra de copo de 30, até 6 cm. Fresa: contorno, ponta em bico 5, 2,5 cm. Caixa em círculo, 6,8 cm, ponta direita 5, 3 cm, lado a 20,9 do meio, 8 à volta.",
                steps = new[] { Blade(0.2f), new ToolStep { type = ToolType.Prensa, amount = 0.5f }, Hole(0.3f, deep: 0.5f), Mill(MillMode.Rasgo, MillPath.Contorno, MillTip.Bico, 0.05f, 0.025f), Ring(MillMode.Caixa, 0.12f, 0.05f, 0.03f, 0.87f, 8) } },
            new Piece { name = "Copo", raw = RawKind.Sand, how = "Forno: cilindro oco, 28 de diâmetro e 30 de altura.",
                steps = new[] { new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro, hollow = true, size = new Vector3(0.28f, 0.3f, 0.28f) } } },
            new Piece { name = "Tampa", raw = new RawKind(RawForm.Varão, Substance.Madeira), how = "Lâmina a 24 cm de altura. Torno em cone, bico de 20 cm. Broca de 5 do lado e outra de frente, 4,8 cm abaixo do meio.",
                steps = new[] { Blade(0.2f), new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cone, tip = 0.5f }, Hole(0.05f, 90, 0, 0.3f), Hole(0.05f, 90, 90, 0.3f) } },
            new Piece { name = "Puxador", raw = new RawKind(RawForm.Varão, Substance.Madeira), how = "Lâmina a 12 cm de altura. Torno em desenho: segue o tracejado.",
                steps = new[] { Blade(0.1f), new ToolStep { type = ToolType.Torno, profile = TurnProfile.Desenho, radii = new[] { 0.5f, 0.48f, 0.33f, 0.25f, 0.35f, 0.43f, 0.38f, 0.25f, 0 } } } }
        };

        public static ToolStep Fix(Fixing f) => new ToolStep { type = ToolType.Junta, fixing = f };
        public static PartShape Paint(PartShape s, int colour) => Processor.Apply(s, new ToolStep { type = ToolType.Tinta, color = colour }).main;

        /// <summary>A montagem, passo a passo: que peças entram e o que sai. Null se alguma não encaixar.</summary>
        public static List<(string name, string how, JointResult joint)> Build(IList<PartShape> p)
        {
            var l = new List<(string, string, JointResult)>();
            PartShape Do(string name, string how, PartShape a, PartShape b, Fixing f)
            {
                var j = Joint.Make(a, b, Fix(f));
                l.Add((name, how, j));
                return j.main;
            }
            var foot = Do("Base com anel", "Pinta a base de verde na cabine. Peça 1: base. Peça 2: anel. Encaixe.", Paint(p[0], Green), p[1], Fixing.Encaixe);
            foot = Do("Pé", "Peça 1: base com anel. Peça 2: haste. Encaixe.", foot, p[2], Fixing.Encaixe);
            var top = Do("Tampa com puxador", "Peça 1: tampa. Peça 2: puxador. Pregos. Depois pinta de vermelho na cabine.", p[5], p[6], Fixing.Pregos);
            var glass = Do("Prato com copo", "Peça 1: prato. Peça 2: copo. Encaixe.", p[3], p[4], Fixing.Encaixe);
            var head = Do("Cabeça", "Peça 1: prato com copo. Peça 2: tampa vermelha. Cola.", glass, Paint(top, Red), Fixing.Cola);
            Do(Title, "Peça 1: pé. Peça 2: cabeça. Solda.", foot, head, Fixing.Solda);
            return l;
        }

        /// <summary>Que peça ou conjunto da encomenda é este, ou o mais parecido. As cores não contam: põem-se na cabine, a meio da montagem.</summary>
        /// <param name="joined">Saiu de uma máquina de juntar: só se compara com os conjuntos.</param>
        public static (string name, float best, bool ok) Closest(Order o, PartShape s, bool joined)
        {
            var last = closest.GetOrCreateValue(s);
            if (last.Value is Near n && n.order == o && n.goals == (joined ? o.stages : o.parts) && n.joined == joined) return n.found;
            var goals = new List<(string name, PartShape shape, bool same, float most)>();
            void Add(string name, PartShape t) => goals.Add((name, t, Order.SameMaterials(s, t), s.MostLike(t)));
            if (!joined) for (int i = 0; i < o.parts.Length; i++) Add(o.partNames[i], o.parts[i]);
            else
            {
                for (int i = 0; i < o.stages.Length; i++) Add(o.stageNames[i], o.stages[i]);
                Add(o.title, o.target);
            }
            // As do mesmo material passam à frente. Das que podem ser mais parecidas para as que podem menos: quase todas já nem se medem.
            if (goals.Exists(g => g.same)) goals.RemoveAll(g => !g.same);
            (string name, float best, bool ok) r = (null, 0, false);
            foreach (var g in goals.OrderByDescending(g => g.most))
            {
                float q = s.Similarity(g.shape, r.best);
                if (r.name == null || q > r.best) r = (g.name, q, g.same && q >= Order.MinSimilarity);
            }
            last.Value = new Near { order = o, goals = joined ? o.stages : o.parts, joined = joined, found = r };
            return r;
        }

        /// <summary>A última resposta para cada peça.</summary>
        sealed class Near { public Order order; public PartShape[] goals; public bool joined; public (string, float, bool) found; }
        static readonly ConditionalWeakTable<PartShape, StrongBox<Near>> closest = new ConditionalWeakTable<PartShape, StrongBox<Near>>();

        /// <summary>O tracejado do puxador, à escala do varão de onde ele sai.</summary>
        public static float[] Guide(Order o, Func<PartShape, float[]> outline)
        {
            var knob = o.parts[o.parts.Length - 1];
            float k = knob.size.x / PartShape.Raw(o.partRaws[o.parts.Length - 1]).size.x;
            return Array.ConvertAll(outline(knob), r => r * k);
        }

        public static Order Make()
        {
            var all = Pieces();
            var parts = all.ConvertAll(p => p.Make());
            var steps = Build(parts);
            var last = steps[steps.Count - 1];
            steps.RemoveAt(steps.Count - 1);
            return new Order
            {
                title = Title, hint = "Sete peças, de todos os materiais. Faz cada uma na sua máquina, pinta a base de verde e a tampa de vermelho, e junta-as pela ordem da lista.",
                raw = all[0].raw, quantity = 1, price = 1500, join = Fix(Fixing.Solda), target = last.joint.main, lastHint = last.how,
                parts = parts.ToArray(), partNames = all.ConvertAll(p => p.name).ToArray(), partRaws = all.ConvertAll(p => p.raw).ToArray(), partHints = all.ConvertAll(p => p.how).ToArray(), partTools = all.ConvertAll(p => p.steps).ToArray(),
                stages = steps.ConvertAll(s => s.joint.main).ToArray(), stageNames = steps.ConvertAll(s => s.name).ToArray(), stageHints = steps.ConvertAll(s => s.how).ToArray()
            };
        }
    }
}
