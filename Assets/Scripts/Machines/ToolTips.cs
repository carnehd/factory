using System;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// As pontas que se escolhem sozinhas pelo material da peça: feltro, almofada e roda de pano para polir, diamante e laser para
    /// gravar. Foram moldadas no espaço da flange do punho e penduram para -Y; aqui ficam com o sítio que toca na peça na origem da ponta.
    /// </summary>
    public sealed partial class ToolVisual
    {
        enum Point { Nenhuma, Feltro, Almofada, Pano, Diamante, Laser, Prensa, Lima, Fio }
        Point worn;
        /// <summary>O que recua contra a mola e a mola; o feixe do laser e o clarão.</summary>
        Transform head, coil, beam, spark;
        RobotArm.Lead[] leads;
        /// <summary>Da flange ao sítio que toca na peça.</summary>
        float drop;

        static readonly RobotArm.Lead[] dust = { new RobotArm.Lead { mat = "RealHose", r = 0.0235f, length = 2.3f, ribs = true, x = -0.05f, end = RealBuff.Dust, way = Vector3.forward } };
        static readonly RobotArm.Lead[] light =
        {
            new RobotArm.Lead { mat = "RealFibre", r = 0.0046f, length = 2.4f, x = -0.036f, wide = 0.126f, end = RealLaser.Fibre, way = Vector3.up },
            new RobotArm.Lead { mat = "RealHose", r = 0.0205f, length = 2.4f, ribs = true, x = -0.07f, wide = 0.185f, end = RealLaser.Fume, way = RealLaser.FumeWay }
        };

        static readonly RobotArm.Lead[] oil = { new RobotArm.Lead { mat = "RealHose", r = 0.0215f, length = 2.3f, ribs = true, x = 0.05f, wide = 0.178f, end = RealBend.OilBack + Vector3.up * 0.004f, way = Vector3.up } };

        void Wear(Point p)
        {
            if (worn == p) return;
            worn = p;
            if (cutter) Kit.DestroyTree(cutter.gameObject);
            cutter = new GameObject("Acessório").transform;
            cutter.SetParent(body, false);
            cutter.gameObject.layer = root.layer;
            var g = new Part.Group();
            Transform On(string n, Action<Link> make, Transform on = null) => Part.Get(p + ", " + n, make).Show(on ? on : cutter, g);
            head = coil = beam = spark = null;
            leads = null;
            switch (p)
            {
                case Point.Feltro:
                    drop = RealPolish.FeltLen - RealPolish.FeltGive;
                    On("corpo", k => RealPolish.FeltBody(k.On));
                    head = On("cabeça", k => RealPolish.FeltHead(k.On));
                    spin = On("disco", k => RealPolish.FeltDisc(k.On), head);
                    coil = On("mola", k => RealPolish.FeltCoil(k.On));
                    coil.localPosition = RealPolish.FeltSpringAt;
                    break;
                case Point.Almofada:
                    drop = RealPolish.PadLen;
                    On("corpo", k => RealPolish.PadBody(k.On));
                    var joint = On("braço", k => RealPolish.PadArm(k.On));
                    joint.localPosition = RealPolish.PadPivot;
                    spin = On("disco", k => RealPolish.PadDisc(k.On), joint);
                    break;
                case Point.Pano:
                    drop = RealBuff.R - RealBuff.Press;
                    On("corpo", k => RealBuff.Body(k.On));
                    spin = On("roda", k => RealBuff.Wheel(k.On));
                    leads = dust;
                    break;
                case Point.Diamante:
                    drop = RealPolish.BitLen - RealPolish.BitGive;
                    On("corpo", k => RealPolish.BitBody(k.On));
                    head = On("cabeça", k => RealPolish.BitHead(k.On));
                    spin = On("bico", k => RealPolish.BitPoint(k.On), head);
                    coil = On("mola", k => RealPolish.BitCoil(k.On));
                    coil.localPosition = RealPolish.BitSpringAt;
                    break;
                case Point.Lima:
                    drop = RealEnds.BurrLen;
                    On("corpo", k => RealEnds.Deburrer(k.On));
                    spin = new GameObject("Lima").transform;
                    spin.SetParent(cutter, false);
                    spin.localPosition = Vector3.down * RealEnds.BurrLen;
                    On("lima", k => RealEnds.Burr(k.On), spin);
                    grit = On("faíscas", k => RealEnds.Sparks(k.On));
                    grit.localPosition = Vector3.down * RealEnds.BurrLen;
                    foreach (var r in grit.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    break;
                case Point.Fio:
                    drop = RealWinder.Tip;
                    On("corpo", k => RealWinder.Guide(k.On));
                    Guide(g);
                    spin = null;
                    break;
                case Point.Prensa:
                    drop = RealBend.PressLen;
                    On("corpo", k => RealBend.PressBody(k.On));
                    ram = On("lâmina", k => RealBend.PressRam(k.On));
                    spin = null;
                    leads = oil;
                    break;
                default:
                    drop = RealLaser.LensAt + RealLaser.Focus;
                    On("cabeça", k => RealLaser.Head(k.On));
                    beam = On("feixe", k => RealLaser.Beam(k.On));
                    beam.localPosition = Vector3.down * RealLaser.LensAt;
                    spark = On("clarão", k => RealLaser.Spark(k.On));
                    foreach (var q in new[] { beam, spark }) foreach (var r in q.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    spin = null;
                    leads = light;
                    break;
            }
            if (p == Point.Pano)
            {
                // Trabalha deitada: a roda toca por baixo e o motor fica do lado do braço.
                cutter.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.left);
                cutter.localPosition = new Vector3(-RealBuff.At, drop, 0);
                (plug, plugDir, plugged) = (cutter.localPosition + cutter.localRotation * RealPolish.Plug, Vector3.left, true);
            }
            else
            {
                cutter.localPosition = Vector3.up * drop;
                (plug, plugDir, plugged) = (cutter.localPosition + RealPolish.Plug, Vector3.up, true);
            }
            (hub, hubRadius, backed, aligned) = (cutter.localPosition, 0, p == Point.Pano, p != Point.Pano);
            g.Close(cutter.gameObject);
            Recoil(false);
            Dark();
            Layer();
        }

        /// <summary>A cabeça recua contra a mola enquanto está encostada.</summary>
        void Recoil(bool on)
        {
            if (!head) return;
            float give = !on ? 0 : worn == Point.Feltro ? RealPolish.FeltGive : RealPolish.BitGive;
            head.localPosition = Vector3.up * give;
            coil.localScale = new Vector3(1, worn == Point.Feltro ? RealPolish.FeltSpringScale(give) : RealPolish.BitSpringScale(give), 1);
        }

        // ---------- Dobrar ----------

        /// <summary>O que desce na prensa, e o bloco em V por baixo da chapa, que é da máquina e fica sempre à vista.</summary>
        Transform ram, die;
        /// <summary>Quando a chapa sobe ao bloco, as duas pancadas, e quando ela volta a ficar deitada.</summary>
        const float DieUp = 0.2f, HitA = 0.24f, HitB = 0.42f, HitC = 0.52f, HitD = 0.7f, FoldBack = 0.78f, FoldEnd = 0.92f;
        /// <summary>Quanto o bloco se esconde por baixo dos rolos, e a folga entre a lâmina e a chapa.</summary>
        const float DieHide = 0.17f, PressGap = 0.007f;

        void Block()
        {
            die = new GameObject("Bloco de dobrar").transform;
            die.SetParent(root.transform, false);
            var g = new Part.Group();
            Part.Get("Prensa, bloco", k => RealBend.PressDie(k.On)).Show(die, g);
            g.Close(die.gameObject);
            Lower(0);
            Layer();
        }

        void Lower(float up) => die.localPosition = new Vector3(die.localPosition.x, BeltPath.Top - DieHide * (1 - up), die.localPosition.z);

        static float Risen(float u) => Ease(0.06f, DieUp, u) - Ease(FoldBack, FoldEnd - 0.01f, u);

        /// <summary>Que parte do ângulo já está feita. Uma linha mais comprida do que a lâmina leva duas pancadas, uma ao lado da outra.</summary>
        static float Bent(Bending.Fold f, float u) => Twice(f) ? 0.5f * Ease(HitA, HitB, u) + 0.5f * Ease(HitC, HitD, u) : Ease(HitA, HitD, u);
        static bool Twice(Bending.Fold f) => f.wide * S > RealBend.BladeWide + 0.005f;

        /// <summary>Altura a que fica o vinco, na face de cima, a contar da base do bloco, quando cada lado já subiu a.</summary>
        static float Low(Bending.Fold f, float a) => RealBend.Crease(a, (float)f.thick * S) + (float)f.inner * S * (1 / Mathf.Cos(a) - 1);

        /// <summary>O meio da curva, na máquina, sem a altura.</summary>
        static Vector3 LineAt(Bending.Fold f) => f.way * (float)(f.from + f.Arc / 2) * S;

        void Fold(PartShape shape, float u, out Vector3 pos, out Quaternion rot)
        {
            var show = Bending.Show.For(shape, step);
            var f = show.fold;
            rot = Quaternion.LookRotation(f.along);
            if (f.no != null) { pos = Center(shape) + Vector3.up * (shape.size.y * 0.5f * S + 0.25f); ram.localPosition = Vector3.zero; Lower(0); return; }
            die.localRotation = rot;
            var at = LineAt(f);
            die.localPosition = new Vector3(at.x, die.localPosition.y, at.z);
            Lower(Risen(u));
            show.At(Bent(f, u), out float real);
            float still = die.localPosition.y + RealBend.DieHigh + (float)f.thick * S + PressGap, now = die.localPosition.y + Low(f, real * (float)f.angle / 2);
            // A lâmina só encosta durante cada pancada; entre as duas recolhe e o braço anda para o lado.
            bool two = Twice(f);
            float hold = two ? Ease(HitA - 0.02f, HitA, u) - Ease(HitB, HitB + 0.04f, u) + Ease(HitC - 0.02f, HitC, u) - Ease(HitD, HitD + 0.04f, u) : Ease(HitA - 0.02f, HitA, u) - Ease(HitD, HitD + 0.04f, u);
            ram.localPosition = Vector3.down * Mathf.Clamp((still - now) * hold, 0, RealBend.PressStroke);
            float off = two ? (f.wide * S - RealBend.BladeWide) / 2 * Mathf.Lerp(-1, 1, Ease(HitB + 0.03f, HitC - 0.02f, u)) : 0, clear = 0.22f * (1 - Ease(0.12f, DieUp + 0.02f, u) + Ease(HitD + 0.03f, FoldBack + 0.04f, u));
            pos = at + f.along * off + Vector3.up * (still + clear);
        }

        /// <summary>A chapa neste momento da dobra.</summary>
        public PartShape Folding(PartShape shape, float u) => Bending.Show.For(shape, step) is var show && show.fold.no != null ? shape : show.At(Bent(show.fold, u), out _);

        /// <summary>
        /// Onde está a chapa: sobe com o bloco, os dois lados levantam-se à volta da lâmina, e no fim a base volta a deitar-se na mesa.
        /// </summary>
        void Folded(PartShape shape, float u, ref Vector3 pos, ref Quaternion rot)
        {
            var show = Bending.Show.For(shape, step);
            var f = show.fold;
            if (f.no != null) return;
            show.At(Bent(f, u), out float real);
            float turn = real * (float)f.angle, lean = turn / 2 * (1 - Ease(HitD + 0.02f, FoldBack + 0.06f, u)), up = Risen(u);
            rot = Quaternion.FromToRotation(f.way, f.way * Mathf.Cos(lean) - Vector3.up * Mathf.Sin(lean));
            // O fundo da curva por dentro: é onde a lâmina encosta.
            Vector3 inside = f.way * (float)(f.from + f.inner * Mathf.Sin(turn / 2)) + Vector3.up * (float)(f.low + f.thick + f.inner * (1 - Mathf.Cos(turn / 2)));
            float table = BeltPath.Top + (float)(f.thick + f.inner * (1 - Mathf.Cos(turn / 2))) * S, block = BeltPath.Top - DieHide * (1 - up) + Low(f, lean);
            Vector3 there = LineAt(f) * (turn / (float)f.angle * up) + f.way * (float)(f.from + f.inner * Mathf.Sin(turn / 2)) * S * (1 - turn / (float)f.angle * up);
            there.y = Mathf.Max(table, block);
            pos = there - rot * (inside * S);
        }

        void Dark()
        {
            // Encolhe-se em vez de se esconder: a versão de longe troca-se com isso.
            if (beam) beam.localScale = spark.localScale = Vector3.zero;
            if (grit) grit.localScale = Vector3.zero;
        }
        /// <summary>As faíscas da lima.</summary>
        Transform grit;

        /// <summary>Quanto a superfície fica abaixo do cimo da peça ao longo do desenho: numa face curva, a ponta desce com ela.</summary>
        float[][] dips;
        const int DipCuts = 120;

        float Dip(PartShape shape, int copy, float go)
        {
            dips ??= new float[millFrames.Length][];
            if (dips[copy] == null)
            {
                var d = dips[copy] = new float[DipCuts + 1];
                var f = millFrames[copy];
                for (int i = 0; i <= DipCuts; i++)
                    d[i] = Sanding.Path.Ray(shape, f.At(millRoutes[copy].At(i / (float)DipCuts, out _), 0), f.n, out float h, out _) ? Mathf.Clamp(f.top - h, 0, Engraving.Deep) : i > 0 ? d[i - 1] : 0;
            }
            float x = go * DipCuts;
            int a = Mathf.Min((int)x, DipCuts - 1);
            return Mathf.Lerp(dips[copy][a], dips[copy][a + 1], x - a);
        }

        /// <summary>
        /// Gravar: o diamante anda encostado à superfície. No laser é o feixe que anda, e a cabeça só se mexe quando o desenho é maior
        /// do que o que ele alcança.
        /// </summary>
        void Score(PartShape shape, Mill.Frame f, int copy, Vector2 spot, float go, float level, float top, Vector3 centre, Quaternion rot, bool on, ref Vector3 pos)
        {
            float dip = Dip(shape, copy, go), near = Mathf.Clamp01(1 - (level - top) / 0.03f);
            if (worn == Point.Diamante)
            {
                pos -= f.n * (dip * near * S);
                Recoil(on);
                return;
            }
            Vector2 still = spot - Vector2.ClampMagnitude(spot, RealLaser.Reach * 0.9f / S);
            pos += (f.At(still, level) - f.At(spot, level)) * S;
            if (!on) { Dark(); return; }
            Vector3 hit = Quaternion.Inverse(cutter.localRotation) * (Quaternion.Inverse(rot) * (centre + f.At(spot, top - dip) * S - pos) - cutter.localPosition), way = hit - beam.localPosition;
            beam.localScale = new Vector3(1, way.magnitude, 1);
            beam.localRotation = Quaternion.FromToRotation(Vector3.down, way);
            spark.localPosition = hit;
            spark.localScale = Vector3.one * (0.85f + 0.3f * Mathf.Abs(Mathf.Sin(Time.time * 97)));
            spark.localRotation = Quaternion.Euler(0, Time.time * 1400 % 360, 0);
        }
    }
}
