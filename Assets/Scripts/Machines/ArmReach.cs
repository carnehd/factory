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

        /// <summary>O que se diz de um trabalho que fica longe.</summary>
        public static string Say(float need, bool extended) => Beyond(need) ? $"o braço não chega, nem com a extensão: faltam {Cm(need)}" : extended || !Lacks(need) ? null : $"o braço não chega: faltam {Cm(need)}";
        static string Cm(float v) => Measures.Cm(Mathf.Ceil(v * 100 - 0.05f) / 100);

        static Transform place;
        static readonly Dictionary<string, (RobotArm arm, List<ToolVisual> tools)> rigs = new Dictionary<string, (RobotArm, List<ToolVisual>)>();
        static readonly Dictionary<(string, PartShape, PartShape), float> known = new Dictionary<(string, PartShape, PartShape), float>();

        /// <summary>Tudo o que conta no desenho para saber até onde o braço tem de ir.</summary>
        public static string Key(MachineBlueprint bp) => bp.IsFurnace || bp.IsGlass || bp.IsBooth ? null : (int)bp.rawOf + string.Join("/", bp.steps.ConvertAll(s => s.Key() + s.length));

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
            if (known.Count > 4000) known.Clear();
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
                if (!r.missed) need = Mathf.Max(need, Step(rig.tools[i], rig.arm, shape));
                shape = r.main;
            }
            return known[id] = need;
        }

        /// <summary>O mesmo, só para um passo, com a ponta e o braço que já lá estão. Ficam onde o passo acaba.</summary>
        public static float Step(ToolVisual tool, RobotArm arm, PartShape shape)
        {
            arm.Mark();
            arm.Lacked = 0;
            for (int u = 0; u <= Moments; u++) tool.Pose(shape, u / (float)Moments, arm);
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
            }
            Kit.DestroyTree(hold.gameObject);
            return known[id] = need;
        }
    }
}
