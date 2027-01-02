using System;
using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Trabalho de juntar duas peças: o braço vai buscar a peça 2 à mesa do lado, encosta-a à peça 1
    /// e fixa-a. As posições são no espaço da máquina, com a peça 1 em x = 0 e a peça 2 em x = -1.
    /// </summary>
    public sealed class Assembly
    {
        const float S = PartItem.Scale;
        // Duração de cada movimento, em segundos.
        const float Travel = 0.35f, Down = 0.22f, Close = 0.12f, Lift = 0.28f, Swing = 0.6f, Align = 0.3f, Insert = 0.45f, Open = 0.12f, Up = 0.22f;
        const float Spread = 0.9f, PerNail = 0.26f, Weld = 1.5f, Refuse = 0.5f, PerRivet = 1.1f, PerScrew = 0.75f, Raise = 0.4f;
        /// <summary>Distância a que a peça 2 pára antes de encostar devagar.</summary>
        const float Gap = 0.07f;
        const int Gripper = 0, Fixer = 1;

        public static readonly Vector3 Station = new Vector3(-1, BeltPath.Top, 0);

        static float Press(Fixing f) => f == Fixing.Cola ? 0.9f : f == Fixing.Encaixe ? 0.35f : 0.15f;

        public static float Duration(Fixing f, Claw c = Claw.Dedos) => (Travel + Down + Close + Lift + Swing + Align + Insert + Press(f) + Open + Up) * Claws.Pace(c) + f switch
        {
            Fixing.Cola => Travel + Spread, Fixing.Pregos => Travel + Joint.Nails.Length * PerNail + Up, Fixing.Solda => Travel + Weld + Up, Fixing.Rebites => Travel + Raise + 3 * PerRivet + Up,
            Fixing.Parafusos => Travel + Joint.Nails.Length * PerScrew + Up, _ => 0
        };

        sealed class Move
        {
            public int tool;
            public float time;
            /// <summary>Primeiro movimento de uma ponta: parte de onde o braço estava.</summary>
            public bool travel;
            public Func<float, Pose> at;
            public Action<float> act;
        }

        readonly ToolStep step;
        readonly Transform root;
        readonly RobotArm arm;
        readonly GameObject[] tools = new GameObject[2];
        readonly float[] length = { 0.13f, 0 };
        readonly Transform[] fingers = new Transform[2];
        readonly Transform palm;
        GameObject flame;
        readonly List<Transform> beads = new List<Transform>();
        /// <summary>Fio que cai da pistola quando ela não cabe até ao fundo do furo.</summary>
        Transform drip;
        Mesh hot, cold;
        Material[] hotMats, coldMats;
        readonly Clamp[] clamps;

        readonly List<Move> moves = new List<Move>();
        int index;
        float clock, sparkClock;
        PartItem main, held;
        JointResult joint;
        Vector3 baseFrom, baseAt, final, before;
        bool holding;

        /// <summary>A peça 2 já saiu da mesa: pode chegar a seguinte.</summary>
        public bool Lifted { get; private set; }
        /// <summary>As peças não encaixam e o braço vai deitar a peça 2 fora.</summary>
        public bool Refusing { get; private set; }

        public Assembly(ToolStep step, Transform parent, RobotArm arm)
        {
            this.step = step;
            this.arm = arm;
            root = new GameObject("Montagem").transform;
            root.SetParent(parent, false);
            tools[Gripper] = new GameObject("Garra");
            tools[Gripper].transform.SetParent(root, false);
            var g = new Part.Group();
            if (step.claw == Claw.Macia) SoftHand(g);
            else if (step.claw != Claw.Dedos) Head(g);
            else palm = Part.Get("Trave da montagem", RealTips.Palm).Show(tools[Gripper].transform, g);
            if (step.claw == Claw.Dedos) Part.Get("Cubo da montagem", RealTips.PalmHub).Show(tools[Gripper].transform, g);
            for (int i = 0; i < 2 && step.claw == Claw.Dedos; i++)
            {
                // O dedo é feito do lado direito: o da esquerda fica virado.
                var holder = new GameObject("Dedo").transform;
                holder.SetParent(tools[Gripper].transform, false);
                var f = Part.Get("Dedo da montagem", RealTips.AsmFinger).Show(holder, g);
                if (i == 0) f.localRotation = Quaternion.Euler(0, 180, 0);
                fingers[i] = holder;
            }
            g.Close(tools[Gripper]);
            if (step.fixing != Fixing.Encaixe) BuildFixer();
            clamps = new[] { new Clamp(root, -1), new Clamp(root, 1), new Clamp(root, -1), new Clamp(root, 1) };
            Fingers(default, 0.1f, 0);
            Reset();
        }

        /// <summary>A pinça macia e os quatro dedos. A origem da garra é a altura das pontas.</summary>
        readonly Transform[] soft = new Transform[4];
        void SoftHand(Part.Group g)
        {
            length[Gripper] = RealEnds.SoftLen;
            var on = Part.Get("Pinça macia, corpo", k => RealEnds.Soft(k.On)).Show(tools[Gripper].transform, g);
            // Um quarto de volta a meio: cada dedo fica virado para um lado da peça, e não para o canto.
            (on.localPosition, on.localRotation) = (Vector3.up * RealEnds.SoftLen, Quaternion.Euler(0, 45, 0));
            for (int i = 0; i < 4; i++)
            {
                soft[i] = Part.Get("Pinça macia, dedo", k => RealEnds.Finger(k.On)).Show(tools[Gripper].transform, g);
                soft[i].localPosition = Vector3.up * RealEnds.SoftLen + Quaternion.Euler(0, i * 90, 0) * new Vector3(RealEnds.FingerOut, RealEnds.FingerTop, 0);
            }
        }

        /// <summary>A parte das ventosas ou do íman que recua ao encostar, e as molas.</summary>
        Transform head, springs;

        /// <summary>As ventosas ou o íman. A origem da garra é a face que encosta à peça.</summary>
        void Head(Part.Group g)
        {
            bool cups = step.claw == Claw.Ventosas;
            length[Gripper] = Claws.Length(step.claw) - RealGrab.Give;
            var on = new GameObject("Flange").transform;
            on.SetParent(tools[Gripper].transform, false);
            on.localPosition = Vector3.up * length[Gripper];
            Transform Show(string n, Action<RealSaw.Link> make) => Part.Get(Claws.Name(step.claw) + ", " + n, make).Show(on, g);
            if (cups) Show("corpo", k => RealGrab.CupBody(k.On)); else Show("corpo", k => RealGrab.MagBody(k.On));
            head = cups ? Show("cabeça", k => RealGrab.CupHead(k.On)) : Show("cabeça", k => RealGrab.MagHead(k.On));
            springs = cups ? Show("molas", k => RealGrab.CupSprings(k.On)) : Show("molas", k => RealGrab.MagSprings(k.On));
            springs.localPosition = cups ? RealGrab.CupSpringAt : RealGrab.MagSpringAt;
            Touch(1);
        }

        /// <summary>A cabeça recua contra as molas quando a peça está a menos do que a folga dela.</summary>
        void Touch(float gap)
        {
            if (!head) return;
            float give = Mathf.Clamp(RealGrab.Give - gap, 0, RealGrab.Give);
            head.localPosition = Vector3.up * give;
            springs.localScale = new Vector3(1, step.claw == Claw.Ventosas ? RealGrab.CupSpringScale(give) : RealGrab.MagSpringScale(give), 1);
        }

        /// <summary>O punção da rebitadora ou a chave da aparafusadora.</summary>
        Transform moving;
        /// <summary>Os pinos que levantam a peça para a bigorna passar por baixo.</summary>
        readonly List<Transform> pins = new List<Transform>();
        /// <summary>O tubo por onde chegam os parafusos, aos troços: faz um arco por cima da peça.</summary>
        Transform[] hose;
        /// <summary>Onde fica o alimentador de parafusos: entre as mesas, do lado da entrada, em cima do quadro elétrico.</summary>
        static readonly Vector3 FeederAt = new Vector3(-0.5f, 0.4f, -0.34f);
        static readonly Vector3 FeedFrom = FeederAt + new Vector3(-RealEnds.FeederOut.x, RealEnds.FeederOut.y, 0);
        float raised;

        void BuildFixer()
        {
            var t = tools[Fixer] = new GameObject(step.fixing.ToString());
            t.transform.SetParent(root, false);
            var g = new Part.Group();
            switch (step.fixing)
            {
                case Fixing.Cola:
                    Part.Get("Pistola de cola", RealTips.Glue).Show(t.transform, g);
                    length[Fixer] = 0.31f;
                    cold = new Kit().Cyl(new Vector3(0, -0.004f, 0), 0.02f, 0.008f, 0.014f, 8, Pal.Cream).ToMesh("Cola", out coldMats);
                    drip = Kit.Show("Fio de cola", root, new Kit().Cyl(Vector3.zero, 0.005f, 0.005f, 1, 8, Pal.Cream).ToMesh("Fio de cola", out var dripMats), dripMats).transform;
                    drip.gameObject.SetActive(false);
                    break;
                case Fixing.Pregos:
                    Part.Get("Pistola de pregos", RealTips.Nailer).Show(t.transform, g);
                    length[Fixer] = 0.23f;
                    cold = new Kit().Cyl(Vector3.zero, 0.017f, 0.017f, 0.012f, 8, Pal.SteelLight).ToMesh("Prego", out coldMats);
                    break;
                case Fixing.Rebites:
                {
                    length[Fixer] = RealEnds.RivetLen;
                    var on = Part.Get("Rebitadora, corpo", k => RealEnds.Riveter(k.On)).Show(t.transform, g);
                    on.localPosition = Vector3.up * RealEnds.RivetLen;
                    moving = Part.Get("Rebitadora, punção", k => RealEnds.Ram(k.On)).Show(t.transform, g);
                    var high = new Part.Group();
                    for (int i = 0; i < 4; i++)
                    {
                        var p = Part.Get("Pino de levantar", k => { RealFit.Rod(k.On, RealFit.Steel, Vector3.down * 0.16f, Vector3.down * 0.006f, 0.011f); RealFit.Rod(k.On, RealFit.Black, Vector3.down * 0.008f, default, 0.014f); }).Show(root, high);
                        pins.Add(p);
                    }
                    high.Close(root.gameObject);
                    cold = new Kit().Cyl(Vector3.up * 0.002f, 0.0078f, 0.005f, 0.004f, 12, Pal.SteelLight).ToMesh("Rebite", out coldMats);
                    break;
                }
                case Fixing.Parafusos:
                {
                    length[Fixer] = RealEnds.ScrewLen;
                    var on = Part.Get("Aparafusadora, corpo", k => RealEnds.Screwdriver(k.On)).Show(t.transform, g);
                    on.localPosition = Vector3.up * RealEnds.ScrewLen;
                    moving = Part.Get("Aparafusadora, chave", k => RealEnds.Driver(k.On)).Show(t.transform, g);
                    var side = new Part.Group();
                    Part.Get("Alimentador de parafusos", k => RealEnds.Feeder(k.On)).Show(root, side).SetLocalPositionAndRotation(FeederAt, Quaternion.Euler(0, 180, 0));
                    hose = new Transform[9];
                    for (int i = 0; i < hose.Length; i++) hose[i] = Part.Get("Tubo dos parafusos", k => RealFit.Rod(k.On, "RealClearTube", default, Vector3.forward, 0.008f, 8)).Show(root, side);
                    side.Close(root.gameObject);
                    break;
                }
                default:
                    Part.Get("Maçarico", RealTips.Torch).Show(t.transform, g);
                    length[Fixer] = 0.29f;
                    flame = new Kit().Cyl(new Vector3(0, -0.012f, 0), 0.004f, 0.014f, 0.034f, 8, Pal.GlowBlue).Build("Arco", t.transform);
                    cold = new Kit().Box(Vector3.zero, new Vector3(0.03f, 0.026f, 0.03f), Pal.SteelDark, 0.006f).ToMesh("Solda", out coldMats);
                    hot = new Kit().Box(Vector3.zero, new Vector3(0.032f, 0.028f, 0.032f), Pal.GlowWarm, 0.006f).ToMesh("Solda quente", out hotMats);
                    break;
            }
            g.Close(t);
            if (step.fixing == Fixing.Parafusos)
            {
                var all = new Part.Group();
                foreach (float _ in Joint.Nails) beads.Add(Part.Get("Parafuso", k => RealEnds.Screw(k.On)).Show(root, all));
                all.Close(root.gameObject);
                return;
            }
            int count = step.fixing == Fixing.Rebites ? 3 : step.fixing == Fixing.Pregos ? Joint.Nails.Length : Joint.SeamPoints + 1;
            for (int i = 0; i < count; i++) beads.Add(Kit.Show("Marca", root, cold, coldMats).transform);
        }

        public void Destroy()
        {
            // As marcas partilham a mesma malha: a árvore da máquina só apaga as outras.
            if (hot) UnityEngine.Object.Destroy(hot);
        }

        // ---------- Pontas e apertos ----------

        void ShowTool(int which)
        {
            for (int i = 0; i < 2; i++) if (tools[i] && tools[i].activeSelf != (i == which)) tools[i].SetActive(i == which);
        }

        int Shown => tools[Fixer] && tools[Fixer].activeSelf ? Fixer : Gripper;
        int First => step.fixing == Fixing.Cola ? Fixer : Gripper;

        void Place(int which, Pose p, float k)
        {
            ShowTool(which);
            Vector3 mount = Vector3.up * length[which];
            arm.Blend(mount, Vector3.up, k, ref p.position, ref p.rotation);
            tools[which].transform.localPosition = p.position;
            tools[which].transform.localRotation = p.rotation;
            if (which == Gripper && head) arm.Reach(p.position + p.rotation * mount, p.rotation * Vector3.up, p.position + p.rotation * (mount + RealGrab.Plug), p.rotation * Vector3.up);
            else arm.Reach(p.position + p.rotation * mount, p.rotation * Vector3.up);
            if (hose == null) return;
            bool on = which == Fixer;
            foreach (var h in hose) if (h.gameObject.activeSelf != on) h.gameObject.SetActive(on);
            if (!on) return;
            // Sai direito da calha, sobe, e entra na ponta pelo lado da porta dela.
            Vector3 a = FeedFrom, d = p.position + p.rotation * (mount + RealEnds.ScrewFeed), b = a + new Vector3(0.1f, 0.3f, 0), c = d + p.rotation * new Vector3(0.12f, 0.2f, 0), from = a;
            for (int i = 1; i <= hose.Length; i++)
            {
                float t = i / (float)hose.Length, r = 1 - t;
                Vector3 to = r * r * r * a + 3 * r * r * t * b + 3 * r * t * t * c + t * t * t * d, way = to - from;
                hose[i - 1].SetLocalPositionAndRotation(from, Quaternion.LookRotation(way));
                hose[i - 1].localScale = new Vector3(1, 1, way.magnitude + 0.004f);
                from = to;
            }
        }

        /// <summary>Recolhe o braço. Com k = 1 já leva a ponta com que vai começar a seguir.</summary>
        public void Rest(float k)
        {
            if (flame) flame.SetActive(false);
            int which = k >= 1 ? First : Shown;
            Place(which, new Pose(arm.restAt - Vector3.up * length[which], Quaternion.identity), k);
        }

        void Fingers(Grip g, float open, float slide)
        {
            if (step.claw == Claw.Macia)
            {
                for (int i = 0; i < 4; i++)
                {
                    // +X, -Z, -X e +Z, pela volta do relógio.
                    float half = i == 0 ? g.right : i == 1 ? g.near : i == 2 ? g.left : g.ahead;
                    soft[i].localRotation = Quaternion.Euler(0, i * 90, 0) * Quaternion.Euler(0, 0, Mathf.Min(RealEnds.FingerOpen + 2, Claws.SoftAngle(half) + open * 200));
                }
                return;
            }
            if (step.claw != Claw.Dedos) return;
            fingers[0].localPosition = new Vector3(-g.left * S - open, slide, 0);
            fingers[1].localPosition = new Vector3(g.right * S + open, slide, 0);
            float a = fingers[0].localPosition.x - 0.05f, b = fingers[1].localPosition.x + 0.05f;
            palm.localPosition = new Vector3((a + b) * 0.5f, 0, 0);
            palm.localScale = new Vector3(b - a, 1, 1);
        }

        /// <summary>Um aperto da mesa: sobe ao lado da peça e encosta-lhe uma borracha.</summary>
        sealed class Clamp
        {
            readonly Transform post, bar, pad;
            readonly int side;
            readonly float edge;
            float x, y, z;
            bool used;

            public Clamp(Transform parent, int side)
            {
                this.side = side;
                edge = side < 0 ? -0.37f : 0.42f;
                var g = new Part.Group();
                post = Part.Get("Haste", RealTips.ClampPost).Show(parent, g);
                bar = Part.Get("Barra", RealTips.ClampBar).Show(parent, g);
                pad = new GameObject("Borracha").transform;
                pad.SetParent(parent, false);
                var p = Part.Get("Sapata", RealTips.ClampPad).Show(pad, g);
                if (side < 0) p.localRotation = Quaternion.Euler(0, 180, 0);
                g.Close(pad.gameObject);
            }

            public void Aim(float x, float y, float z, bool used)
            {
                this.used = used;
                if (used) { this.x = x; this.y = y; this.z = z; }
                Set(0);
            }

            public void Set(float k)
            {
                if (!used) k = 0;
                float py = Mathf.Lerp(BeltPath.Top - 0.06f, y, Mathf.SmoothStep(0, 1, k * 2)), px = Mathf.Lerp(edge, x, Mathf.SmoothStep(0, 1, k * 2 - 1));
                post.localPosition = new Vector3(edge, 0, z);
                post.localScale = new Vector3(1, py, 1);
                bar.localPosition = new Vector3((edge + px) * 0.5f, py, z);
                bar.localScale = new Vector3(Mathf.Max(0.01f, Mathf.Abs(edge - px)), 1, 1);
                pad.localPosition = new Vector3(px, py, z);
            }
        }

        /// <param name="above">Abaixo desta altura a peça está metida na outra.</param>
        void AimPair(int i, PartShape s, Vector3 at, float z, float above = -1)
        {
            float y = Mathf.Max(Mathf.Max(-0.35f * s.size.y * 0.5f, 0.05f / S - s.size.y * 0.5f), above);
            for (int k = 0; k < 2; k++)
            {
                int side = k == 0 ? -1 : 1;
                // Do lado esquerdo, mais à frente, está o pé do braço.
                float zz = side < 0 ? Mathf.Min(at.z + z, 0.06f) : at.z + z, local = (zz - at.z) / S;
                bool fits = y < s.size.y * 0.5f - 0.03f && (Mathf.Abs(local) < s.size.z * 0.5f - 0.04f || Mathf.Abs(zz - at.z) < 0.07f);
                clamps[i + k].Aim(at.x + Joint.ClampAt(s, y, local, side) * S, at.y + y * S, zz, fits);
            }
        }

        // ---------- Sequência ----------

        static float Ease(float u) => Mathf.SmoothStep(0, 1, u);
        static readonly Quaternion front = Quaternion.Euler(0, -90, 0);

        void Add(int tool, float time, Func<float, Pose> at, Action<float> act = null, bool travel = false) =>
            moves.Add(new Move { tool = tool, time = tool == Gripper ? time * Claws.Pace(step.claw) : time, at = at, act = act, travel = travel });

        /// <summary>Calcula onde ficam as peças. Devolve o sítio da peça 2 antes de encostar.</summary>
        void Layout(PartItem main, JointResult j, bool centred)
        {
            this.main = main;
            joint = j;
            baseFrom = main.t.localPosition;
            // A peça 1 pára um pouco antes ou depois, para o conjunto ficar a meio da máquina.
            baseAt = ToolVisual.Center(main.Shape) + (centred ? new Vector3(-j.mainCenter.x, 0, -j.mainCenter.z) * S : Vector3.zero);
            final = baseAt + j.at * S;
            before = final + Joint.Normal(step.face) * (j.depth * S + Gap);
            bool two = Clamps;
            AimPair(0, main.Shape, baseAt, two && step.face == JointFace.Topo ? -0.05f : 0);
            AimPair(2, j.second, final, step.face == JointFace.Topo ? 0.05f : 0, step.face == JointFace.Topo ? j.depth - j.second.size.y * 0.5f + 0.06f : -1);
        }

        /// <summary>As fixações que empurram: a mesa aperta também a peça 2.</summary>
        bool Clamps => step.fixing is Fixing.Pregos or Fixing.Solda or Fixing.Parafusos;

        public void Begin(PartItem main, PartItem second, JointResult j)
        {
            Layout(main, j, j.Ok);
            held = second;
            holding = Lifted = Refusing = false;
            moves.Clear();
            index = 0;
            clock = 0;
            arm.Mark();

            var g = j.grip;
            float turn = Mathf.DeltaAngle(0, step.turn), half = second.Shape.size.y * 0.5f * S;
            Quaternion end = g.front ? front : Quaternion.identity;
            Vector3 up = Vector3.up, start = Station + up * half;
            // Passa por cima da peça 1, dos apertos e do comando.
            float high = Mathf.Max(Mathf.Max(main.Shape.size.y * S + 0.08f, 0.38f) + BeltPath.Top + half, before.y);
            Vector3 over = new Vector3(before.x, high, before.z), lifted = new Vector3(start.x, high, start.z);
            Pose Hold(Vector3 piece, float k)
            {
                var spin = Quaternion.Euler(0, turn * (k - 1), 0);
                return new Pose(piece + up * (g.palm * S) + spin * g.from * S, spin * end);
            }

            if (j.Ok && step.fixing == Fixing.Cola)
            {
                Add(Fixer, Travel, _ => Nozzle(0), Settle, true);
                Add(Fixer, Spread, Nozzle, Pour);
                Add(Gripper, Travel, _ => Hold(start + up * 0.12f, 0), _ => Fingers(g, 0.04f, 0), true);
            }
            else Add(Gripper, Travel, _ => Hold(start + up * 0.12f, 0), u => { Fingers(g, 0.04f, 0); Settle(u); }, true);
            Add(Gripper, Down, u => Hold(start + up * (0.12f * (1 - Ease(u))), 0), u => Touch(0.12f * (1 - Ease(u))));
            Add(Gripper, Close, _ => Hold(start, 0), u => { Fingers(g, 0.04f * (1 - u), 0); if (u >= 1) holding = true; });
            Add(Gripper, Lift, u => Hold(Vector3.Lerp(start, lifted, Ease(u)), 0), u => { if (u >= 1) Lifted = true; });
            // Roda à volta do pé, como um braço a sério, e vira a peça pelo caminho.
            Add(Gripper, Swing, u => Hold(Arc(lifted, over, Ease(u)), Ease(u)));
            Add(Gripper, Align, u => Hold(Vector3.Lerp(over, before, Ease(u)), 1));
            if (!j.Ok)
            {
                Add(Gripper, Refuse, u => Hold(before + Vector3.right * (Mathf.Sin(u * 25) * 0.008f), 1), u =>
                {
                    Refusing = true;
                    if (u < 1) return;
                    holding = false;
                    Fx.Scrap(held, root.TransformVector(Vector3.back + Vector3.right * 0.4f));
                    held = null;
                });
                Add(Gripper, Up, u => Hold(before + up * (0.2f * Ease(u)), 1), u => { Fingers(g, 0.04f * u, 0); Touch(0.2f * Ease(u)); Release(u); });
                return;
            }
            // Quanto mais fundo entra, mais tempo leva.
            Add(Gripper, Insert + j.depth * 0.7f, u => Hold(Vector3.Lerp(before, final, u), 1), u => { Fingers(g, 0, Slide(Vector3.Lerp(before, final, u))); Beads(u < 0.9f ? 1 : 0, false); });
            bool fixes = Clamps;
            Add(Gripper, Press(step.fixing), _ => Hold(final, 1), u => { if (fixes) Second(u); });
            Add(Gripper, Open, _ => Hold(final, 1), u => { holding = false; Fingers(g, 0.04f * u, Slide(final)); });
            Add(Gripper, Up, u => Hold(final + up * (0.2f * Ease(u)), 1), u => { Touch(0.2f * Ease(u)); if (!fixes) Release(u); });
            if (step.fixing == Fixing.Pregos)
            {
                Add(Fixer, Travel, _ => Shoot(0, 0.06f), null, true);
                for (int i = 0; i < Joint.Nails.Length; i++)
                {
                    int n = i;
                    Add(Fixer, PerNail, u => Shoot(n, u < 0.55f ? Mathf.Lerp(0.06f, 0.004f, Ease(u / 0.55f)) : 0.004f + 0.03f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.55f, 1, u)), n == 0 ? 1 : Ease(u / 0.45f)),
                        u => Nail(n, u >= 0.55f));
                }
                Add(Fixer, Up, u => Shoot(Joint.Nails.Length - 1, 0.004f + 0.15f * Ease(u)), Release);
            }
            else if (step.fixing == Fixing.Parafusos)
            {
                Add(Fixer, Travel, _ => Drive(0, 0), _ => Carry(0), true);
                for (int i = 0; i < Joint.Nails.Length; i++)
                {
                    int n = i;
                    Add(Fixer, PerScrew, u => Drive(n, u), u => Screw(n, u));
                }
                Add(Fixer, Up, u => { var p = Drive(Joint.Nails.Length - 1, 1); p.position += p.rotation * Vector3.up * (0.13f * Ease(u)); return p; }, Release);
            }
            else if (step.fixing == Fixing.Rebites && j.rivets != null)
            {
                var v = j.rivets;
                int last = v.at.Count - 1;
                // O C chega por cima e desce por fora da beira: a direito, cortava a peça.
                Pose Above(Pose p, float k) => new Pose(p.position + up * (0.28f * k), p.rotation);
                Add(Fixer, Travel, _ => Above(Rivet(0, 1, 0, 0), 1), null, true);
                Add(Fixer, Raise, u => Above(Rivet(0, 1, 0, u), 1 - Ease(u)), u => Hoist(Ease(u)));
                // Com dois rebites demora o mesmo que com três: o tempo do cartão não muda com a peça.
                float each = PerRivet * 3 / v.at.Count;
                for (int i = 0; i <= last; i++)
                {
                    int n = i;
                    Add(Fixer, each, u => Squeeze(n, u), u => { if (u >= 0.55f) Set(n); });
                }
                Add(Fixer, Up, u => Above(Rivet(last, 1, 0, 1 - u), Ease(u)), u => Hoist(1 - Ease(u)));
            }
            else if (step.fixing == Fixing.Solda)
            {
                Add(Fixer, Travel, _ => Torch(0, 0.03f), null, true);
                Add(Fixer, Weld, u => Torch(u, 0.012f), u => Beads(u, true));
                Add(Fixer, Up, u => Torch(1, 0.012f + 0.15f * Ease(u)), u => { Beads(1 + u, true); Release(u); });
            }
        }

        /// <summary>Avança o trabalho. Devolve true quando acaba.</summary>
        public bool Advance(float dt)
        {
            clock += dt;
            while (index < moves.Count)
            {
                var m = moves[index];
                float u = Mathf.Min(1, clock / m.time);
                m.act?.Invoke(u);
                var pose = m.at(u);
                Place(m.tool, pose, m.travel ? Ease(u) : 1);
                if (holding && held != null)
                {
                    var spin = pose.rotation * Quaternion.Inverse(joint.grip.front ? front : Quaternion.identity);
                    held.t.localPosition = pose.position - Vector3.up * (joint.grip.palm * S) - spin * joint.grip.from * S;
                    held.t.localRotation = pose.rotation * Quaternion.Inverse(HeldAtStart);
                }
                if (clock < m.time) return false;
                clock -= m.time;
                index++;
                if (index < moves.Count && moves[index].tool != m.tool) arm.Mark();
            }
            return true;
        }

        /// <summary>Rotação da garra quando agarrou a peça.</summary>
        Quaternion HeldAtStart => Quaternion.Euler(0, -Mathf.DeltaAngle(0, step.turn), 0) * (joint.grip.front ? front : Quaternion.identity);

        /// <summary>Esconde tudo o que só se vê durante o trabalho.</summary>
        public void Reset()
        {
            foreach (var b in beads) b.gameObject.SetActive(false);
            if (drip) drip.gameObject.SetActive(false);
            foreach (var c in clamps) c.Set(0);
            if (flame) flame.SetActive(false);
            foreach (var p in pins) p.gameObject.SetActive(false);
            raised = 0;
            if (moving && step.fixing == Fixing.Rebites) moving.localPosition = Vector3.up * RealEnds.RivetStroke;
            main = held = null;
            Refusing = false;
        }

        /// <summary>Vista da Oficina: as duas peças no sítio, com a segunda ainda afastada.</summary>
        public void Preview(PartItem main, PartItem second, JointResult j, float apart)
        {
            Reset();
            Layout(main, j, false);
            Settle(1);
            Vector3 at = final + Joint.Normal(step.face) * apart;
            Hold(second, j.grip, at);
        }

        /// <summary>A peça 2 na garra, neste sítio da vista.</summary>
        public void Hold(PartItem second, Grip g, Vector3 at)
        {
            second.t.localPosition = at;
            second.t.localRotation = Quaternion.identity;
            Fingers(g, 0, 0);
            Touch(0);
            Place(Gripper, new Pose(at + Vector3.up * (g.palm * S) + g.from * S, g.front ? front : Quaternion.identity), 1);
        }

        /// <summary>Onde a peça 2 espera, afastada, na vista da Oficina.</summary>
        public Vector3 RestAt(float apart) => final + Joint.Normal(step.face) * apart;

        /// <summary>Centro da peça 1 na vista da Oficina.</summary>
        public Vector3 BaseAt => baseAt;

        // ---------- Movimentos ----------

        Vector3 Arc(Vector3 a, Vector3 b, float k)
        {
            Vector2 o = new Vector2(arm.foot.x, arm.foot.z), p = new Vector2(a.x, a.z) - o, q = new Vector2(b.x, b.z) - o;
            float from = Mathf.Atan2(p.y, p.x), to = Mathf.Atan2(q.y, q.x);
            // Sempre pelo lado da entrada, longe da torre do braço.
            while (to < from) to += 2 * Mathf.PI;
            float ang = Mathf.Lerp(from, to, k), r = Mathf.Lerp(p.magnitude, q.magnitude, k);
            return new Vector3(o.x + Mathf.Cos(ang) * r, Mathf.Lerp(a.y, b.y, k), o.y + Mathf.Sin(ang) * r);
        }

        void Settle(float u)
        {
            main.t.localPosition = Vector3.Lerp(baseFrom, baseAt, Ease(u * 1.6f));
            clamps[0].Set(u);
            clamps[1].Set(u);
        }

        void Second(float u)
        {
            clamps[2].Set(u);
            clamps[3].Set(u);
        }

        void Release(float u)
        {
            clamps[0].Set(1 - u);
            clamps[1].Set(1 - u);
            if (Clamps && !Refusing) Second(1 - u);
        }

        /// <summary>Quando a peça entra fundo, os dedos ficam à porta e a palma empurra.</summary>
        float Slide(Vector3 piece)
        {
            if (step.face != JointFace.Topo || joint.grip.slide <= 0) return 0;
            float top = baseAt.y + main.Shape.size.y * 0.5f * S + 0.01f;
            return Mathf.Max(0, top - (piece.y + joint.grip.tip * S));
        }

        Pose Glue(float u)
        {
            Vector3 p = GlueBed.At(joint, step, u, out var outward);
            return new Pose(baseAt + p * S + outward * 0.008f, Quaternion.FromToRotation(Vector3.up, outward));
        }

        /// <summary>Parte da volta gasta a descer ao furo, e outra igual a sair.</summary>
        const float Dip = 0.2f;
        float Poured(float u) => joint.sunk > 0 ? Mathf.InverseLerp(Dip, 1 - Dip, u) : u;

        /// <summary>A pistola: num furo desce a direito, dá a volta lá em baixo e volta a subir.</summary>
        Pose Nozzle(float u)
        {
            var p = Glue(Poured(u));
            if (joint.sunk <= 0) return p;
            float away = Mathf.Max(1 - Ease(Mathf.Min(1, u / Dip)), Ease(Mathf.Clamp01((u - 1 + Dip) / Dip)));
            p.position += Joint.Normal(step.face) * Mathf.Lerp(joint.lift, joint.sunk + 0.03f, away);
            return p;
        }

        void Pour(float u)
        {
            float k = Poured(u);
            Beads(k, false);
            bool falls = joint.lift > 0.01f && u < 1 && k > 0 && k < 1;
            if (drip.gameObject.activeSelf != falls) drip.gameObject.SetActive(falls);
            if (!falls) return;
            var p = Glue(k);
            drip.SetLocalPositionAndRotation(p.position, p.rotation);
            drip.localScale = new Vector3(1, joint.lift, 1);
        }

        Pose Torch(float u, float away)
        {
            Vector3 p = Joint.Along(joint, step, u, out var d);
            return new Pose(baseAt + p * S + d * away, Quaternion.FromToRotation(Vector3.up, d));
        }

        Pose Shoot(int nail, float away, float k = 1)
        {
            var to = Torch(Joint.Nails[nail], away);
            if (k >= 1 || nail == 0) return to;
            var from = Torch(Joint.Nails[nail - 1], 0.06f);
            // De um prego para o outro passa por fora e por cima, sem atravessar a peça.
            return new Pose(Vector3.Lerp(from.position, to.position, k) + Vector3.up * (0.22f * Mathf.Sin(Mathf.PI * k)), Quaternion.Slerp(from.rotation, to.rotation, k));
        }

        void Nail(int n, bool on)
        {
            var b = beads[n];
            if (!on || b.gameObject.activeSelf) return;
            Vector3 p = Joint.Along(joint, step, Joint.Nails[n], out var d);
            b.localPosition = baseAt + p * S;
            b.localRotation = Quaternion.FromToRotation(Vector3.up, d);
            b.gameObject.SetActive(true);
        }

        // ---------- Parafusos ----------

        /// <summary>A aparafusadora no parafuso n: vem do anterior com um parafuso novo na ponta, aparafusa-o e recua.</summary>
        Pose Drive(int n, float u)
        {
            const float clear = RealEnds.ScrewHigh + 0.012f;
            float away = u < 0.35f ? clear : u < 0.85f ? Mathf.Lerp(clear, 0, Mathf.InverseLerp(0.4f, 0.82f, u)) : 0.03f * Ease(Mathf.InverseLerp(0.85f, 1, u));
            var to = Feeding(Torch(Joint.Nails[n], away));
            if (n == 0 || u >= 0.35f) return to;
            var from = Feeding(Torch(Joint.Nails[n - 1], Mathf.Lerp(0.03f, clear, u / 0.1f)));
            float k = Ease(u / 0.35f);
            return new Pose(Vector3.Lerp(from.position, to.position, k) + Vector3.up * (0.14f * Mathf.Sin(Mathf.PI * k)), Quaternion.Slerp(from.rotation, to.rotation, k));
        }

        /// <summary>A mesma ponta, rodada sobre si até a porta dos parafusos ficar do lado do alimentador.</summary>
        static Pose Feeding(Pose p)
        {
            Vector3 up = p.rotation * Vector3.up, x = Vector3.ProjectOnPlane(FeedFrom - p.position, up);
            return x.sqrMagnitude < 1e-5f ? p : new Pose(p.position, Quaternion.LookRotation(Vector3.Cross(x.normalized, up), up));
        }

        /// <summary>O parafuso que vai na ponta da chave.</summary>
        void Carry(int n)
        {

            (beads[n].localPosition, beads[n].localRotation) = (tools[Fixer].transform.localPosition, tools[Fixer].transform.localRotation);
            if (!beads[n].gameObject.activeSelf) beads[n].gameObject.SetActive(true);
        }

        void Screw(int n, float u)
        {
            float turn = Mathf.InverseLerp(0.4f, 0.82f, u) * 360 * 7;
            moving.localRotation = Quaternion.Euler(0, turn, 0);
            var p = Drive(n, Mathf.Min(u, 0.84f));
            (beads[n].localPosition, beads[n].localRotation) = (p.position, p.rotation * Quaternion.Euler(0, turn, 0));
            if (!beads[n].gameObject.activeSelf) beads[n].gameObject.SetActive(true);
        }

        // ---------- Rebites ----------

        /// <summary>Quanto a peça sobe para a bigorna caber entre ela e a mesa.</summary>
        float High(Rivets v)
        {
            float most = 0;
            for (int i = 0; i < v.at.Count; i++) most = Mathf.Max(most, 0.088f - (v.at[i].y - v.thick[i] - v.low) * S);
            return most;
        }

        /// <summary>A rebitadora no rebite n. away: 1 por fora da beira, 0 em cima dele; grip: 1 com a bigorna encostada; up: quanto a peça já subiu.</summary>
        Pose Rivet(int n, float away, float grip, float up)
        {
            var v = joint.rivets;
            Vector3 p = baseAt + (v.at[n] + Vector3.down * v.thick[n]) * S;
            float slack = (RealEnds.RivetStroke + RealEnds.RivetSheets - v.thick[n] * S) * 0.5f;
            p.y += High(v) * Ease(up) + RealEnds.RivetSheets - slack * (1 - grip);
            p += v.way * ((v.outside[n] * S + 0.045f) * away);
            return new Pose(p, Quaternion.LookRotation(-v.way, Vector3.up));
        }

        /// <summary>Um rebite: entra pela beira, encosta a bigorna, o punção desce, sobe, e volta a sair a caminho do seguinte.</summary>
        Pose Squeeze(int n, float u)
        {
            float away = 1 - Ease(Mathf.InverseLerp(0.02f, 0.28f, u)) + Ease(Mathf.InverseLerp(0.74f, 0.98f, u)), grip = Mathf.Min(Mathf.InverseLerp(0.28f, 0.36f, u), 1 - Mathf.InverseLerp(0.66f, 0.74f, u));
            float press = Mathf.Min(Mathf.InverseLerp(0.36f, 0.55f, u), 1 - Mathf.InverseLerp(0.58f, 0.68f, u));
            moving.localPosition = Vector3.up * (RealEnds.RivetStroke - (RealEnds.RivetStroke + RealEnds.RivetSheets - joint.rivets.thick[n] * S - 0.003f) * press);
            var at = Rivet(n, away, grip, 1);
            // De fora de um para fora do outro, na última parte do percurso.
            if (n + 1 < joint.rivets.at.Count && u > 0.9f) at.position = Vector3.Lerp(at.position, Rivet(n + 1, 1, 0, 1).position, Ease(Mathf.InverseLerp(0.9f, 1, u)));
            return at;
        }

        /// <summary>Os pinos sobem com as duas peças em cima, ou descem-nas.</summary>
        void Hoist(float k)
        {
            raised = High(joint.rivets) * k;
            main.t.localPosition = baseAt + Vector3.up * raised;
            if (held != null) held.t.localPosition = final + Vector3.up * raised;
            for (int i = 0; i < pins.Count; i++)
            {
                bool on = raised > 0.002f && i < joint.rivets.pins.Count;
                if (pins[i].gameObject.activeSelf != on) pins[i].gameObject.SetActive(on);
                if (on) pins[i].localPosition = baseAt + joint.rivets.pins[i] * S + Vector3.up * raised;
            }
            for (int i = 0; i < beads.Count; i++) if (beads[i].gameObject.activeSelf) beads[i].localPosition = Head(i);
        }

        Vector3 Head(int n) => baseAt + joint.rivets.at[n] * S + Vector3.up * raised;

        void Set(int n)
        {
            if (beads[n].gameObject.activeSelf) return;
            (beads[n].localPosition, beads[n].localRotation) = (Head(n), Quaternion.identity);
            beads[n].gameObject.SetActive(true);
        }

        /// <summary>Cordão de cola ou de solda já feito até <paramref name="u"/>. O fim da solda ainda está quente.</summary>
        void Beads(float u, bool weld)
        {
            if (step.fixing != (weld ? Fixing.Solda : Fixing.Cola)) return;
            for (int i = 0; i < beads.Count; i++)
            {
                float at = i / (float)(beads.Count - 1);
                bool on = u > 0 && at <= u;
                if (beads[i].gameObject.activeSelf != on) beads[i].gameObject.SetActive(on);
                if (!on) continue;
                if (weld)
                {
                    beads[i].localPosition = baseAt + Joint.Along(joint, step, at, out var d) * S;
                    beads[i].localRotation = Quaternion.FromToRotation(Vector3.up, d);
                    bool glows = u - at < 0.3f;
                    beads[i].GetComponent<MeshFilter>().sharedMesh = glows ? hot : cold;
                    beads[i].GetComponent<MeshRenderer>().sharedMaterials = glows ? hotMats : coldMats;
                }
                else
                {
                    var p = Glue(at);
                    beads[i].localPosition = p.position;
                    beads[i].localRotation = p.rotation;
                }
            }
            if (!weld) return;
            flame.SetActive(u < 1);
            if (u >= 1 || clock - sparkClock < 0.05f && clock >= sparkClock) return;
            sparkClock = clock;
            Fx.Sparks(root.TransformPoint(baseAt + Joint.Along(joint, step, u, out _) * S));
        }
    }
}
