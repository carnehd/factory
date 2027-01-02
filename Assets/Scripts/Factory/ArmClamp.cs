using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>O que o grampo faz num passo: não pode lá estar, fica aberto para o disco passar, ou aperta a peça.</summary>
    public enum ClampGrip { Fora, Aberto, Aperta }

    /// <summary>
    /// O grampo da mesa do braço: dois mordentes que apertam a peça pelos lados enquanto se corta ou se fura. Com ela presa o braço pode
    /// carregar mais, e esses passos fazem-se mais depressa. Aqui estão as contas: até onde cada mordente chega, e se a serra ou a broca
    /// passam por onde eles estão.
    /// </summary>
    static class Clamping
    {
        const float S = PartItem.Scale;
        /// <summary>Altura e meio comprimento dos mordentes, e onde a borracha começa.</summary>
        const float Top = 0.118f, Low = 0.012f, Half = RealClamp.JawLong / 2;

        internal static bool Works(ToolStep s) => s.type is ToolType.Lamina or ToolType.Broca;

        /// <summary>O passo trabalha só por cima da mesa, sem precisar dos lados.</summary>
        static bool Above(ToolStep s) => Works(s) || s.type == ToolType.Prensa || s.type is ToolType.Lixa or ToolType.Polir && s.faces == 1
            || s.type == ToolType.Fresa && !s.Turns && !s.Far && Mathf.Abs(s.Direction.x) < 0.3f;

        /// <summary>A máquina corta ou fura na mesa do braço: o grampo interessa-lhe, mesmo que não caiba.</summary>
        internal static bool Offers(MachineBlueprint bp) => bp.Kind == MachineKind.Braço && !bp.IsAssembler && bp.steps.Exists(Works);

        /// <summary>Porque é que o grampo não serve neste desenho, ou null. Em grips fica o que ele faz em cada passo.</summary>
        internal static string Why(MachineBlueprint bp, PartShape shape, List<ClampGrip> grips)
        {
            grips.Clear();
            if (bp.UsesSecondOutlet) return "As sobras saem por onde ele aperta. Manda-as pela frente ou para o lixo.";
            bool any = false;
            for (int i = 0; i < bp.steps.Count; i++)
            {
                var s = bp.steps[i];
                if (!Above(s)) return $"No passo {i + 1}, {Tools.Name(s.type).ToLower()}, o braço precisa dos lados da mesa.";
                var g = shape == null || !Works(s) ? ClampGrip.Aberto : Of(shape, s);
                if (g == ClampGrip.Fora) return $"No passo {i + 1}, {(s.type == ToolType.Broca ? "a broca" : "a serra")} passa por onde ele fica.";
                grips.Add(g);
                any |= g == ClampGrip.Aperta;
                if (shape != null) shape = Processor.ApplyCached(shape, s).main;
            }
            return any ? null : "A serra passa por onde ele aperta. Vira o corte, ou corta mais acima.";
        }

        internal static ClampGrip Of(PartShape shape, ToolStep s)
        {
            if (!Works(s) || Processor.ApplyCached(shape, s).missed) return ClampGrip.Aberto;
            if (Hits(shape, s, (RealClamp.Open, RealClamp.Open))) return ClampGrip.Fora;
            return Hits(shape, s, Faces(shape)) ? ClampGrip.Aberto : ClampGrip.Aperta;
        }

        /// <summary>A que distância do meio cada mordente toca na peça: primeiro o lado de fora, depois o do braço.</summary>
        internal static (float right, float left) Faces(PartShape shape)
        {
            float right = 0, left = 0, lift = shape.size.y * S / 2;
            var a = new List<Vector3>();
            var b = new List<Vector3>();
            foreach (var p in shape.polys)
            {
                a.Clear();
                foreach (var v in p.v) a.Add(new Vector3((float)v.x * S, (float)v.y * S + lift, (float)v.z * S));
                // Só conta o que está à altura dos mordentes e em frente deles.
                Cut(a, b, 1, 1, Low + RealClamp.JawHigh); Cut(b, a, 1, -1, -Low); Cut(a, b, 2, 1, Half); Cut(b, a, 2, -1, Half);
                foreach (var v in a) { right = Mathf.Max(right, v.x); left = Mathf.Max(left, -v.x); }
            }
            return (Mathf.Clamp(right, RealClamp.Shut, RealClamp.Open), Mathf.Clamp(left, RealClamp.Shut, RealClamp.Open));
        }

        /// <summary>Guarda em to a parte do polígono com sign * v[axis] até max.</summary>
        static void Cut(List<Vector3> from, List<Vector3> to, int axis, int sign, float max)
        {
            to.Clear();
            for (int i = 0; i < from.Count; i++)
            {
                Vector3 p = from[i], q = from[(i + 1) % from.Count];
                float dp = sign * p[axis] - max, dq = sign * q[axis] - max;
                if (dp <= 1e-5f) to.Add(p);
                if (dp < -1e-5f && dq > 1e-5f || dp > 1e-5f && dq < -1e-5f) to.Add(Vector3.Lerp(p, q, dp / (dp - dq)));
            }
        }

        static float Extent(Vector3 d, Vector3 half) => Mathf.Abs(d.x) * half.x + Mathf.Abs(d.y) * half.y + Mathf.Abs(d.z) * half.z;

        static IEnumerable<Bounds> Boxes((float right, float left) face)
        {
            Bounds Of(float x0, float x1, float y0, float y1, float z0, float z1, int side)
            {
                var b = new Bounds();
                b.SetMinMax(new Vector3(side > 0 ? x0 : -x1, y0, side > 0 ? z0 : -z1), new Vector3(side > 0 ? x1 : -x0, y1, side > 0 ? z1 : -z0));
                return b;
            }
            for (int side = 1; side >= -1; side -= 2)
            {
                yield return Of(side > 0 ? face.right : face.left, 0.49f, 0, Top, -Half - 0.003f, Half + 0.003f, side);
                yield return Of(0.402f, 0.49f, -0.01f, 0.072f, -0.363f, 0.28f, side);
                yield return Of(0.445f, 0.46f, 0, 0.12f, -0.33f, -0.18f, side);
            }
        }

        /// <summary>Quanto a serra de corrente começa antes da peça, e meia largura da régua dela.</summary>
        internal const float ChainFree = 0.028f;
        const float Blade = 0.034f, Motor = 0.07f;

        /// <summary>A serra ou a broca, no caminho todo que fazem, tocam no grampo com os mordentes aqui?</summary>
        static bool Hits(PartShape shape, ToolStep s, (float, float) face)
        {
            Vector3 c = Vector3.up * shape.size.y * S / 2;
            if (s.type == ToolType.Broca)
            {
                Vector3 outward = Processor.DrillPath(shape, s, out var a, out var b);
                float bit = s.diameter * S / 2, body = Mathf.Max(Motor, bit + 0.02f);
                foreach (var box in Boxes(face))
                {
                    for (float d = body; d < 0.6f; d += 0.02f) if (Mathf.Sqrt(box.SqrDistance(c + a * S + outward * d)) < body - 0.002f) return true;
                    // Do outro lado a ponta espreita.
                    if (Processor.DrillThrough(shape, s) && Mathf.Sqrt(box.SqrDistance(c + b * S - outward * 0.02f)) < bit) return true;
                }
                return false;
            }
            // As mesmas contas de ToolVisual.Pose.
            Vector3 n = s.Direction, e = shape.size * 0.5f * S, side = Vector3.ProjectOnPlane(new Vector3(-0.15f, 1, 0), n);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.ProjectOnPlane(Vector3.left, n).normalized;
            float depth = Extent(side, e);
            bool disc = ToolVisual.Round(depth, out float r);
            Vector3 f = Vector3.Cross(side, n), at = c + n * Vector3.Dot(Processor.ToolPoint(shape, s) * S, n);
            if (disc ? Vector3.Dot(n, new Vector3(-0.4f, 0.2f, -1)) < 0 : f.x * 0.3f + f.z > 0) { n = -n; f = -f; }
            float wide = disc ? Mathf.Max(0, Extent(f, e) - 0.03f) : Extent(f, e) + ChainFree;
            foreach (var box in Boxes(face))
            {
                Vector3 k = box.center - at, h = box.extents;
                float a = Vector3.Dot(side, k), ha = Extent(side, h), b = Mathf.Abs(Vector3.Dot(f, k)) - Extent(f, h), m = Vector3.Dot(n, k), hn = Extent(n, h);
                if (!disc)
                {
                    // O corpo da serra de corrente, com o motor deitado para um dos lados do corte.
                    if (b < wide + 0.075f && a + ha > depth + 0.02f && a - ha < depth + 0.4f && m + hn > -Motor && m - hn < 0.145f) return true;
                    if (Mathf.Abs(m) < hn + 0.006f && b < wide + Blade && a + ha > -depth - 0.05f) return true;
                    continue;
                }
                // O motor vai ao lado do disco, à altura do meio dele.
                if (m + hn > 0.008f && m - hn < (r > 0.19f ? 0.295f : 0.225f) && b < wide + 0.066f && a + ha > r - depth - 0.07f) return true;
                if (Mathf.Abs(m) > hn + 0.006f || b > wide + r) continue;
                // O disco vai subindo para lá da ponta da peça.
                float past = Mathf.Clamp(b - wide, 0, r), low = -depth - 0.004f + r - Mathf.Sqrt(r * r - past * past);
                if (a + ha > low) return true;
            }
            return false;
        }
    }

    /// <summary>O grampo à vista: os dois lados, e a mesa sem a régua de encosto.</summary>
    sealed class ClampBody
    {
        sealed class Side { public Transform jaw, pinion, pin, rod; public readonly Transform[] carriers = new Transform[2], shoes = new Transform[2], links = new Transform[4]; public float face = -1; }

        readonly Side[] sides = { new Side(), new Side() };
        readonly GameObject go;
        readonly Transform old;
        /// <summary>Para os ensaios: a folga entre os dois mordentes.</summary>
        internal float Free => sides[0].face + sides[1].face;

        internal ClampBody(MachineBlueprint bp, Transform root)
        {
            go = new GameObject("Grampo");
            go.transform.SetParent(root, false);
            var g = new Part.Group();
            Transform Show(string name, System.Action<Link> make, Transform on, bool both = true) => Part.Get("Grampo, " + name, make).Show(on, g, 0, both);
            // A mesma mesa, sem a régua onde a peça encostava.
            old = root.Find("Corpo");
            if (old)
            {
                Part.Get("Corpo com grampo", k => RealTips.Body(k, false, true)).Show(go.transform, g, bp.color);
                old.gameObject.SetActive(false);
            }
            Show("ar e fio", k => RealClamp.Supply(k.On), go.transform).localPosition = Vector3.up * BeltPath.Top;
            for (int n = 0; n < 2; n++)
            {
                var s = sides[n];
                var t = new GameObject(n == 0 ? "Lado de fora" : "Lado do braço").transform;
                t.SetParent(go.transform, false);
                (t.localPosition, t.localRotation) = (Vector3.up * BeltPath.Top, Quaternion.Euler(0, n * 180, 0));
                Show("apoio", k => RealClamp.Bracket(k.On), t);
                s.jaw = Show("mordente", k => RealClamp.JawGuided(k.On), t);
                (s.pinion = Show("roda", k => RealClamp.Pinion(k.On), t, false)).localPosition = new Vector3(RealClamp.Rail, RealClamp.Low, 0);
                s.pin = Show("perno", k => RealClamp.GuidePin(k.On), t, false);
                s.rod = Show("haste", k => RealClamp.Stem(k.On), t, false);
                for (int i = 0; i < 2; i++)
                {
                    s.shoes[i] = Show("sapata", k => RealClamp.Shoe(k.On), t, false);
                    (s.carriers[i] = Show("patim", k => RealClamp.Carrier(k.On), t)).localRotation = Quaternion.Euler(0, i * 180, 0);
                }
                for (int i = 0; i < 4; i++) s.links[i] = Show("barra", k => RealClamp.Link(k.On), t);
            }
            g.Close(go);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.gameObject.layer;
            Open();
        }

        internal void Remove()
        {
            if (old) old.gameObject.SetActive(true);
            if (go) Kit.DestroyTree(go);
        }

        internal void Open() => Set(RealClamp.Open, RealClamp.Open);

        /// <summary>Aperta (k = 1) até às faces da peça, ou abre (k = 0).</summary>
        internal void Shut((float right, float left) at, float k) => Set(Mathf.Lerp(RealClamp.Open, at.right, k), Mathf.Lerp(RealClamp.Open, at.left, k));

        void Set(float right, float left) { Set(sides[0], right); Set(sides[1], left); }

        static void Set(Side s, float face)
        {
            if (Mathf.Abs(face - s.face) < 1e-5f) return;
            s.face = face;
            float turn = RealClamp.Angle(face), d = RealClamp.LinkLong * Mathf.Sin(turn), h = RealClamp.Half(face);
            s.jaw.localPosition = new Vector3(face, 0, 0);
            for (int i = 0; i < 2; i++)
            {
                s.carriers[i].localPosition = new Vector3(RealClamp.Rail, RealClamp.Low, i == 0 ? h : -h);
                s.shoes[i].localPosition = new Vector3(face + RealClamp.JawBack, RealClamp.JawRail, i == 0 ? h : -h);
            }
            for (int i = 0; i < 4; i++)
            {
                int sign = i % 2 == 0 ? 1 : -1;
                s.links[i].localPosition = new Vector3(RealClamp.Rail - d * (i / 2 + 0.5f), RealClamp.Low + (sign > 0 ? RealClamp.Under : RealClamp.Over), 0);
                s.links[i].localRotation = Quaternion.LookRotation(new Vector3(-d, 0, -2 * h * sign));
            }
            float z = -h - RealClamp.CylEnd;
            s.rod.localPosition = new Vector3(RealClamp.Rail, RealClamp.Bore, RealClamp.CylEnd);
            s.rod.localScale = new Vector3(1, 1, Mathf.Max(0.001f, z));
            s.pinion.localRotation = Quaternion.Euler(0, RealClamp.PinionTurn(face), 0);
            s.pin.localPosition = new Vector3(RealClamp.Crossing(face), 0, 0);
        }
    }

    public sealed partial class Machine
    {
        /// <summary>Tem o grampo comprado. Se o desenho mudar e ele deixar de caber, fica guardado e volta quando couber.</summary>
        internal bool clamp;
        readonly List<ClampGrip> grips = new List<ClampGrip>();
        /// <summary>Porque é que o grampo não serve nesta máquina, ou null.</summary>
        public string ClampNo => Clamping.Offers(bp) ? Clamping.Why(bp, PairPart.Input(bp, Game.I.orders, Game.I.library), grips) : "";
        /// <summary>O grampo está montado e a trabalhar.</summary>
        public bool Clamps => core.Clamped;
        internal void FitClamp() { paid += Balance.ClampPrice; clamp = true; core.Fit(this); }

        /// <summary>Segundos que o grampo poupa em cada peça, com o braço à velocidade normal.</summary>
        internal float ClampSaves(Substance of, bool even = false)
        {
            if (!even && !Clamps || ClampNo != null) return 0;
            float t = 0;
            for (int i = 0; i < grips.Count; i++) if (grips[i] == ClampGrip.Aperta) t += Tools.Duration(bp.steps[i], of);
            return t * (1 - 1 / Balance.ClampSpeed);
        }
    }
}
