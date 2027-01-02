using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Até onde o braço chega. Nunca estica: quando um trabalho fica mais longe do que ele alcança, a máquina não o faz. A extensão, que se
    /// compra para uma máquina já posta, dá-lhe mais 30 cm.
    /// </summary>
    static class ArmReach
    {
        /// <summary>Isto o punho ainda dá, a deslizar no antebraço, sem se ver.</summary>
        public const float Slack = 0.016f;
        public const float More = RealReach.Stroke;
        /// <summary>Quantos momentos de um passo se experimentam.</summary>
        const int Moments = 40;

        /// <summary>Falta alguma coisa a um braço normal, e chega com a extensão?</summary>
        public static bool Lacks(float need) => need > Slack;
        public static bool Beyond(float need) => need > Slack + More;

        /// <summary>Um trabalho que fica longe: quanto falta, em que passo, e se é por a peça ser alta.</summary>
        public readonly struct Gap
        {
            public readonly float need, tall;
            public readonly bool above;
            /// <summary>O passo, a contar de 1. Zero se a máquina só tem um.</summary>
            public readonly int number;
            public readonly ToolStep step;
            public Gap(float need, ToolStep step, int number, bool above, float tall) => (this.need, this.step, this.number, this.above, this.tall) = (need, step, number, above, tall);
        }

        static string Verb(ToolStep s) => s.type switch
        {
            ToolType.Lamina => "cortar", ToolType.Broca => "furar", ToolType.Fresa => s.Marks ? "gravar" : "fresar", ToolType.Torno => "tornear", ToolType.Prensa => "prensar", ToolType.Rotador => "rodar",
            ToolType.Lixa => "lixar", ToolType.Polir => "polir", ToolType.Dobrar => "dobrar", ToolType.Rebarbar => "rebarbar", ToolType.Enrolar => "enrolar", _ => "pintar"
        };

        /// <summary>O que se diz de um trabalho que fica longe: o que o braço não alcança e quanto falta, e o que se pode fazer. Nada se chega.</summary>
        /// <param name="limit">A altura da peça a que o braço já chega, ou zero se não se sabe.</param>
        public static (string why, string fix) Say(Gap g, bool extended, float limit = 0)
        {
            bool beyond = Beyond(g.need);
            if (!Lacks(g.need) || extended && !beyond) return default;
            string no = beyond ? "o braço não chega, nem com a extensão," : "o braço não chega", at = g.number > 0 ? $" no passo {g.number}" : "", why, fix;
            if (g.step.type == ToolType.Junta) (why, fix) = ($"{no} para juntar estas duas peças. Ao braço faltam {Cm(g.need)}", "Roda uma das peças antes");
            else if (g.above) (why, fix) = ($"{no} ao cimo da peça para a {Verb(g.step)}{at}. A peça tem {Measures.Cm(g.tall)} de altura e ao braço faltam {Cm(g.need)}", limit > 0 ? $"Corta-a antes para {Measures.Cm(limit)} ou menos" : "Corta-a antes, para ficar mais baixa");
            else (why, fix) = ($"{no} ao sítio que ia {Verb(g.step)}{at}. Ao braço faltam {Cm(g.need)}", "Roda a peça antes desta máquina");
            return (why, fix + (beyond ? ", ou muda o desenho." : $", ou compra a extensão do braço ({Balance.ExtendPrice} €), que chega mais {More * 100:0} cm."));
        }

        /// <summary>O mesmo, para esta máquina com esta peça, ou com estas duas. Diz também até que altura a peça pode ir.</summary>
        public static (string why, string fix) Words(MachineBlueprint bp, string key, PartShape a, PartShape b, bool extended)
        {
            var id = (key, a, b);
            if (said.TryGetValue((id, extended), out var words)) return words;
            if (said.Count > 400) said.Clear();
            if (!gaps.TryGetValue(id, out var g)) return default;
            return said[(id, extended)] = Say(g, extended, b == null && g.above && Mathf.Abs(a.size.y - g.tall) < 0.001f ? Limit(bp, key, a, extended ? Slack + More : Slack) : 0);
        }

        /// <summary>A maior altura, de 5 em 5 cm, a que esta peça pode ser cortada para o braço chegar a tudo. Zero se nem assim.</summary>
        static float Limit(MachineBlueprint bp, string key, PartShape s, float most)
        {
            int low = 0, high = Mathf.CeilToInt(s.size.y * 20 - 0.01f);
            while (high - low > 1)
            {
                int mid = (low + high) / 2;
                var cut = Processor.Apply(s, new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, mid * 0.05f / s.size.y, 0.5f) });
                if (!cut.missed && Need(bp, key, cut.main) <= most) low = mid; else high = mid;
            }
            return low * 0.05f;
        }
        static readonly Dictionary<(string, PartShape, PartShape), Gap> gaps = new Dictionary<(string, PartShape, PartShape), Gap>();
        static readonly Dictionary<((string, PartShape, PartShape), bool), (string, string)> said = new Dictionary<((string, PartShape, PartShape), bool), (string, string)>();
        static string Cm(float v) => Measures.Cm(Mathf.Ceil(v * 100 - 0.05f) / 100);

        static Transform place;
        static readonly Dictionary<string, (RobotArm arm, List<ToolVisual> tools)> rigs = new Dictionary<string, (RobotArm, List<ToolVisual>)>();
        static readonly Dictionary<(string, PartShape, PartShape), float> known = new Dictionary<(string, PartShape, PartShape), float>();

        /// <summary>Tudo o que conta no desenho para saber até onde o braço tem de ir.</summary>
        public static string Key(MachineBlueprint bp) => bp.IsFurnace || bp.IsGlass || bp.IsPlastic || bp.IsBooth ? null : (int)bp.rawOf + string.Join("/", bp.steps.ConvertAll(s => s.Key() + s.length));

        static Transform Place()
        {
            if (place) return place;
            rigs.Clear();
            place = new GameObject("Medir o alcance").transform;
            place.gameObject.SetActive(false);
            return place;
        }

        /// <summary>Quantos metros faltam a um braço normal para trabalhar esta peça toda. Zero se chega.</summary>
        public static float Need(MachineBlueprint bp, string key, PartShape shape)
        {
            if (key == null || bp.IsAssembler) return 0;
            var id = (key, shape, (PartShape)null);
            if (known.TryGetValue(id, out float need)) return need;
            if (known.Count > 4000) { known.Clear(); gaps.Clear(); said.Clear(); }
            Place();
            if (!rigs.TryGetValue(key, out var rig))
            {
                if (rigs.Count > 24) { foreach (var r in rigs.Values) { Kit.DestroyTree(r.arm.Root); foreach (var t in r.tools) Kit.DestroyTree(t.root); } rigs.Clear(); }
                var steps = bp.Clone(false).steps;
                rigs[key] = rig = (RobotArm.For(bp, place), steps.ConvertAll(s => new ToolVisual(s, place, bp.rawOf)));
            }
            for (int i = 0; i < rig.tools.Count; i++)
            {
                var r = Processor.ApplyCached(shape, bp.steps[i]);
                float far = r.missed ? 0 : Step(rig.tools[i], rig.arm, shape);
                if (far > need)
                {
                    need = far;
                    if (Lacks(need)) gaps[id] = new Gap(need, bp.steps[i], rig.tools.Count > 1 ? i + 1 : 0, rig.arm.LackedAbove, shape.size.y);
                }
                shape = r.main;
            }
            return known[id] = need;
        }

        /// <summary>O mesmo, só para um passo, com a ponta e o braço que já lá estão. Ficam onde o passo acaba.</summary>
        public static float Step(ToolVisual tool, RobotArm arm, PartShape shape)
        {
            arm.Mark();
            arm.Lacked = 0;
            // Só o trabalho conta. A viagem até à peça depende de onde o braço estava, e com ela a mesma peça ora passava ora ficava à porta.
            for (int u = 0; u <= Moments; u++) tool.Pose(shape, u / (float)Moments, arm, false);
            return arm.Lacked;
        }

        /// <summary>O mesmo, para juntar estas duas peças.</summary>
        public static float Join(MachineBlueprint bp, string key, PartShape a, PartShape b)
        {
            var id = (key, a, b);
            if (known.TryGetValue(id, out float need)) return need;
            var hold = new GameObject("Juntar").transform;
            hold.SetParent(Place(), false);
            var arm = RobotArm.For(bp, hold);
            var join = new Assembly(bp.steps[0], hold, arm);
            PartItem one = new PartItem(a, hold), two = new PartItem(b, hold);
            var made = Joint.MakeCached(a, b, bp.steps[0]);
            if (made.Ok)
            {
                join.Begin(one, two, made);
                arm.Lacked = 0;
                for (float t = 0; t < 30 && !join.Advance(0.04f); t += 0.04f) { }
                need = arm.Lacked;
                if (Lacks(need)) gaps[id] = new Gap(need, bp.steps[0], 0, false, 0);
            }
            Kit.DestroyTree(hold.gameObject);
            return known[id] = need;
        }
    }
}
