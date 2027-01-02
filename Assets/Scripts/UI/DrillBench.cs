using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Link = Factory.RealSaw.Link;
using Tip = Factory.RealBits.Tip;

namespace Factory
{
    /// <summary>
    /// Brocas novas na zona de testes: uma mesa com as brocas em espiral (madeira à frente, metal atrás, e a antiga para
    /// comparar), as serras de copo de pé, e um engenho de furar com a broca escolhida no painel, a rodar e a entrar num
    /// bloco de pinho. Tudo com as medidas verdadeiras.
    /// </summary>
    public sealed class DrillBench
    {
        /// <summary>Sítio no pavilhão: à frente do braço da manutenção.</summary>
        static readonly Vector3 Spot = new Vector3(6.3f, 0, -11.6f);
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        public static readonly float[] Sizes = { 0.02f, 0.04f, 0.06f, 0.08f, 0.1f };
        public static readonly float[] Cups = { 0.12f, 0.16f, 0.2f };
        public static readonly float[] Choices = { 0.02f, 0.03f, 0.04f, 0.05f, 0.06f, 0.08f, 0.1f, 0.12f, 0.16f, 0.2f };
        const float Top = 0.86f, Wide = 2.1f, Deep = 0.72f, Front = 0.045f, Back = 0.12f;
        /// <summary>O engenho de furar fica à esquerda da mesa. Cima do bloco de pinho e altura da bucha.</summary>
        static readonly Vector3 PressAt = new Vector3(-1.75f, 0, 0);
        const float Block = 0.99f, Chuck = Block + 0.56f;

        public enum View { Todas, Madeira, Metal, Copo, Antiga, Furar, Ponta }

        public readonly Transform t;
        /// <summary>O que é sólido, para as empilhadoras e para quem anda a pé.</summary>
        public readonly List<Transform> solid = new List<Transform>();
        /// <summary>As brocas da mesa, pela ordem: madeira, metal, copos.</summary>
        public readonly List<(string name, Transform t, int triangles)> shown = new List<(string, Transform, int)>();
        public Transform Old { get; private set; }
        public int OldTriangles { get; private set; }

        readonly CameraRig rig;
        readonly Action changed;
        readonly Transform head, spin;
        Transform tool;
        readonly Light lamp;
        VisualElement panel;
        Label info;
        Button run;
        readonly List<Button> views = new List<Button>(), sizes = new List<Button>(), tips = new List<Button>();

        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        float near, plunge;
        bool turning;

        public bool On { get; private set; }
        public View Now { get; private set; }
        public float Width { get; private set; } = 0.06f;
        public Tip Point { get; private set; } = Tip.Madeira;
        public bool Running { get; private set; } = true;
        public int ToolTriangles { get; private set; }
        /// <summary>Onde está a ponta da broca do engenho, no mundo, e até onde ela já entrou no bloco.</summary>
        public float TipY => spin.position.y - Reach;
        public float BlockY => t.position.y + Block;
        float Reach => Width > RealBits.MaxTwist ? RealBits.CupReach + RealBits.Pilot : RealBits.Length(Width);

        public DrillBench(Transform stage, CameraRig rig, Action changed)
        {
            (this.rig, this.changed) = (rig, changed);
            t = new GameObject("Brocas").transform;
            t.SetParent(stage, false);
            t.localPosition = Spot;

            var table = new Link("Mesa das brocas", t);
            Table(table);
            table.Show();
            solid.Add(table.t);
            Rack();

            var press = new Link("Engenho de furar", t);
            Press(press);
            press.Show();
            press.t.localPosition = PressAt;
            solid.Add(press.t);
            head = new GameObject("Cabeça").transform;
            head.SetParent(press.t, false);
            var motor = new Link("Motor", head);
            RealTips.Drill(motor, 0.03f);
            Arm(motor);
            motor.Show();
            spin = new GameObject("Bucha").transform;
            spin.SetParent(head, false);
            Fit();

            lamp = new GameObject("Luz das brocas").AddComponent<Light>();
            lamp.transform.SetParent(rig.cam.transform, false);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.range, lamp.shadows) = (LightType.Spot, 62, 20, 9, LightShadows.None);
            lamp.color = new Color(1, 0.97f, 0.92f);
            lamp.enabled = false;
        }

        // ---------- Modelos ----------

        /// <summary>Mesa de oficina com tampo de aço e duas réguas furadas onde as brocas ficam de pé: a da frente baixa, a de trás alta.</summary>
        static void Table(Link k)
        {
            k.On("RealBed", default, X, Z, Y).Plate(Mold.Rect(Wide, Deep, 0.01f, 4), Top - 0.03f, Top, 0.003f, 1);
            foreach (int a in Sides)
            {
                k.On("RealFrame", new Vector3(0, Top - 0.065f, a * (Deep / 2 - 0.04f)), Z, Y, X).Plate(Mold.Rect(0.03f, 0.07f, 0.004f), -Wide / 2 + 0.04f, Wide / 2 - 0.04f, 0.001f, 1);
                k.On("RealFrame", new Vector3(0, 0.16f, a * (Deep / 2 - 0.04f)), Z, Y, X).Plate(Mold.Rect(0.026f, 0.04f, 0.004f), -Wide / 2 + 0.04f, Wide / 2 - 0.04f, 0.001f, 1);
                foreach (int b in Sides)
                {
                    var leg = new Vector3(a * (Wide / 2 - 0.05f), 0, b * (Deep / 2 - 0.04f));
                    k.On("RealFrame", leg, X, Z, Y).Plate(Mold.Rect(0.05f, 0.05f, 0.008f, 4), 0.017f, Top - 0.03f, 0.001f, 1);
                    k.On("RealRubber", leg, X, Z, Y).Turn(24, (0, 0), (0, 0.033f), (0.003f, 0.035f), (0.01f, 0.035f), (0.016f, 0.024f), (0.017f, 0));
                }
            }
            // As réguas, de alumínio, com a medida de cada furo.
            k.On("RealAlu", new Vector3(-0.3f, Top, -0.13f), X, Z, Y).Plate(Mold.Rect(1.18f, 0.12f, 0.008f), 0, Front, 0.002f, 1);
            k.On("RealAlu", new Vector3(-0.3f, Top, 0.13f), X, Z, Y).Plate(Mold.Rect(1.18f, 0.14f, 0.008f), 0, Back, 0.002f, 1);
        }

        /// <summary>Sítio de cada broca na régua, da esquerda para a direita, com a antiga primeiro.</summary>
        static float[] Slots()
        {
            var x = new float[Sizes.Length + 1];
            float at = -0.86f;
            for (int i = 0; i <= Sizes.Length; i++)
            {
                float d = i == 0 ? 0.06f : Sizes[i - 1];
                x[i] = at + d / 2;
                at += d + (i == 0 ? 0.1f : 0.06f);
            }
            return x;
        }

        /// <summary>As brocas de pé, com a ponta para cima: a haste entra 3 cm na régua.</summary>
        void Rack()
        {
            var x = Slots();
            var up = Quaternion.Euler(180, 0, 0);
            Transform Stand(string name, Action<Link> make, Vector3 foot, Quaternion turn, out int tris)
            {
                var k = new Link(name, t);
                make(k);
                tris = k.Show();
                k.t.localPosition = foot;
                k.t.localRotation = turn;
                return k.t;
            }
            for (int i = 0; i < Sizes.Length; i++)
            {
                float d = Sizes[i], len = RealBits.Length(d);
                foreach (Tip tip in new[] { Tip.Madeira, Tip.Metal })
                {
                    bool wood = tip == Tip.Madeira;
                    var foot = new Vector3(x[i + 1], Top + (wood ? Front : Back) - 0.03f, wood ? -0.13f : 0.13f);
                    string name = $"Broca {(wood ? "madeira" : "metal")} {d * 100:0} cm";
                    var o = Stand(name, k => RealBits.Twist(k, d / 2, len, tip), foot, up * Quaternion.Euler(0, i * 47, 0), out int tris);
                    shown.Add((name, o, tris));
                }
            }
            Old = Stand("Broca antiga 6 cm", k => RealTips.Bit(k, 0.03f, RealBits.Length(0.06f)), new Vector3(x[0], Top + Front - 0.03f, -0.13f), up, out int old);
            OldTriangles = old;
            // Os copos de pé no tampo, com os dentes virados para quem vê, um pouco para cima.
            // Rodados de lado, para se verem as ranhuras.
            var face = Quaternion.FromToRotation(Vector3.down, new Vector3(-0.55f, 0.2f, -1).normalized);
            float cx = 0.36f;
            foreach (float d in Cups)
            {
                float r = d / 2;
                cx += r;
                Vector3 axis = face * Vector3.down;
                var foot = new Vector3(cx, Top + r * 0.98f + 0.004f, 0.04f) - axis * RealBits.ArborH;
                string name = $"Serra de copo {d * 100:0} cm";
                var o = Stand(name, k => RealBits.Cup(k, r), foot, face, out int tris);
                shown.Add((name, o, tris));
                cx += r + 0.075f;
            }
        }

        /// <summary>Engenho de furar: base, coluna, a mesa com o bloco de pinho e a cremalheira da cabeça.</summary>
        static void Press(Link k)
        {
            k.On("RealCast", default, X, Z, Y).Plate(Mold.Rect(0.5f, 0.56f, 0.02f, 4), 0, 0.06f, 0.006f, 1);
            k.On("RealBolt", default, X, Z, Y).Bolts(4, 0.3f, 0.06f, 0.024f);
            k.On("RealSteel", new Vector3(-0.25f, 0, 0), X, Z, Y).Turn(32, (0.06f, 0.045f), (0.075f, 0.045f), (0.075f, 0.04f), (2.05f, 0.04f), (2.06f, 0.035f), (2.06f, 0));
            // Mesa de trabalho, presa à coluna por um anel.
            k.On("RealCast", new Vector3(-0.25f, 0, 0), X, Z, Y).Turn(32, (Block - 0.22f, 0.055f), (Block - 0.12f, 0.055f), (Block - 0.12f, 0));
            k.On("RealCast", new Vector3(-0.12f, Block - 0.18f, 0), X, Y, Z).Plate(Mold.Rect(0.22f, 0.06f, 0.01f), -0.04f, 0.04f, 0.003f, 1);
            k.On("RealCast", default, X, Z, Y).Turn(40, (Block - 0.16f, 0), (Block - 0.16f, 0.17f), (Block - 0.12f, 0.19f), (Block - 0.12f, 0));
            k.On("RealPine", default, X, Z, Y).Plate(Mold.Rect(0.27f, 0.27f, 0.003f), Block - 0.12f, Block, 0.002f, 1);
        }

        /// <summary>O braço que segura a cabeça à coluna: anel à volta da coluna e uma travessa até à chapa do motor.</summary>
        static void Arm(Link k)
        {
            k.On("RealCast", new Vector3(-0.25f, 0, 0), X, Z, Y).Turn(32, (0.12f, 0.06f), (0.24f, 0.06f), (0.24f, 0));
            k.On("RealCast", new Vector3(-0.155f, 0.18f, 0), X, Y, Z).Plate(Mold.Rect(0.19f, 0.1f, 0.01f), -0.035f, 0.035f, 0.003f, 1);
            k.On("RealRed", new Vector3(-0.25f, 0.18f, 0.065f), X, Y, Z).Turn(20, (0, 0.012f), (0.09f, 0.012f), (0.1f, 0.02f), (0.13f, 0.02f), (0.13f, 0));
        }

        /// <summary>Troca a broca do engenho pela escolhida no painel.</summary>
        void Fit()
        {
            if (tool) Kit.DestroyTree(tool.gameObject);
            var k = new Link("Broca do engenho", spin);
            if (Width > RealBits.MaxTwist) RealBits.Cup(k, Width / 2);
            else RealBits.Twist(k, Width / 2, RealBits.Length(Width), Point);
            ToolTriangles = k.Show();
            tool = k.t;
            plunge = 0;
            Place();
            Write();
        }

        public void Choose(float width, Tip tip)
        {
            (Width, Point) = (width, tip);
            Fit();
        }

        /// <summary>A cabeça desce até a ponta entrar 3 cm no bloco, e volta a subir.</summary>
        void Place()
        {
            float travel = Chuck - Reach - Block + 0.03f, k = Mathf.Sin(plunge * Mathf.PI);
            head.localPosition = new Vector3(0, Chuck - travel * Mathf.Max(0, k) * k, 0);
        }

        // ---------- Entrar, sair e ver ----------

        public void Enter()
        {
            if (!On)
            {
                near = rig.cam.nearClipPlane;
                rig.cam.nearClipPlane = 0.02f;
            }
            On = lamp.enabled = true;
            Look(View.Todas, true);
            changed();
        }

        public void Leave()
        {
            if (!On) return;
            On = lamp.enabled = false;
            rig.cam.nearClipPlane = near;
            changed();
        }

        public void Look(View v, bool cut = false)
        {
            Now = v;
            var x = Slots();
            Vector3 P(float a, float b, float c) => t.TransformPoint(new Vector3(a, b, c));
            want = v switch
            {
                View.Madeira => new Eye { pivot = P(-0.5f, Top + 0.24f, -0.13f), dist = 1.05f, yaw = 0, pitch = 14 },
                View.Metal => new Eye { pivot = P(-0.5f, Top + 0.33f, 0.13f), dist = 1.1f, yaw = 0, pitch = 22 },
                View.Copo => new Eye { pivot = P(0.75f, Top + 0.09f, 0), dist = 0.95f, yaw = -8, pitch = 16 },
                View.Furar => new Eye { pivot = P(PressAt.x, Block + 0.12f, 0), dist = 1.05f, yaw = 24, pitch = 8 },
                View.Ponta => new Eye { pivot = TipPoint, dist = Mathf.Max(0.14f, Width * (Width > RealBits.MaxTwist ? 3.2f : 3.6f)), yaw = 32, pitch = Width > RealBits.MaxTwist ? 6 : -10 },
                View.Antiga => new Eye { pivot = P((x[0] + x[3]) / 2, Top + 0.2f, -0.13f), dist = 0.75f, yaw = 0, pitch = 8 },
                _ => new Eye { pivot = P(-0.55f, 0.95f, 0), dist = 3.1f, yaw = 14, pitch = 17 }
            };
            if (cut) now = want;
            for (int i = 0; i < views.Count; i++) views[i].EnableInClassList("on", i == (int)v);
            Aim();
        }

        /// <summary>Onde a vista Ponta olha: um pouco acima da ponta da broca do engenho, ou o meio dos dentes do copo.</summary>
        Vector3 TipPoint => spin.position + Vector3.down * (Width > RealBits.MaxTwist ? RealBits.CupReach : RealBits.Length(Width) - Width * 0.45f);

        /// <summary>Para os ensaios: olhar de perto para um sítio, já.</summary>
        public void Peek(Vector3 pivot, float dist, float yaw, float pitch)
        {
            want = now = new Eye { pivot = pivot, dist = dist, yaw = yaw, pitch = pitch };
            Aim();
        }

        /// <summary>A broca que está no engenho.</summary>
        public Transform Tool => tool;

        void Aim()
        {
            Vector3 aside = Quaternion.Euler(0, now.yaw, 0) * Vector3.right * (now.dist * 0.1f);
            lamp.intensity = 0.85f * now.dist * now.dist;
            lamp.transform.localPosition = new Vector3(-0.35f, 0.3f, 0) * now.dist;
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0.35f, -0.3f, 1));
            rig.ShowFrom(now.pivot + aside, now.dist, now.yaw, now.pitch);
        }

        // ---------- A cada instante ----------

        public void Tick(float dt, bool blocked, bool deaf)
        {
            if (Running)
            {
                // Uma volta por segundo numa de 6 cm: as maiores rodam mais devagar, como as verdadeiras.
                spin.Rotate(0, -360 * Mathf.Clamp(0.06f / Width, 0.4f, 2.5f) * dt, 0, Space.Self);
                plunge = (plunge + dt / 4.5f) % 1;
                Place();
            }
            if (!On) return;
            // A ponta sobe e desce com a cabeça: a vista acompanha.
            if (Now == View.Ponta) want.pivot = TipPoint;
            var mouse = deaf ? null : Mouse.current;
            if (mouse != null)
            {
                if ((mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && !blocked) turning = true;
                if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) turning = false;
                else if (turning)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    want.yaw += d.x * 0.25f;
                    want.pitch = Mathf.Clamp(want.pitch - d.y * 0.2f, -12, 80);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 20) wheel /= 120;
                if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.15f, 6);
            }
            float k = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, k);
            now.dist = Mathf.Lerp(now.dist, want.dist, k);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, k);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, k);
            Aim();
        }

        /// <summary>Para os ensaios: a cabeça num sítio certo, sem esperar.</summary>
        public void Hold(float at)
        {
            Running = false;
            plunge = at;
            Place();
            Write();
        }

        // ---------- Interface ----------

        static string Cm(float w) => $"{w * 100:0} cm";

        void Write()
        {
            if (info == null) return;
            bool cup = Width > RealBits.MaxTwist;
            float r = Width / 2;
            info.text = cup
                ? $"Serra de copo de {Cm(Width)}: {RealBits.Teeth(r)} dentes, {RealBits.Slots(r)} ranhuras e broca-guia de 6,5 mm."
                : $"Broca em espiral para {(Point == Tip.Madeira ? "madeira" : "metal")}, {Cm(Width)} de largura e {Cm(RealBits.Length(Width))} de comprimento.";
            for (int i = 0; i < sizes.Count; i++) sizes[i].EnableInClassList("on", Mathf.Abs(Choices[i] - Width) < 1e-4f);
            for (int i = 0; i < tips.Count; i++)
            {
                tips[i].EnableInClassList("on", !cup && i == (int)Point);
                tips[i].SetEnabled(!cup);
            }
            run.text = Running ? "Parar" : "Rodar";
        }

        public void BuildUi(VisualElement ui, Action leave)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Brocas", "title"));
            panel.Add(Ui.Text("Até 10 cm é broca em espiral; mais larga, é serra de copo. Medidas verdadeiras.", "muted", "wrap"));
            panel.Add(Ui.Text("Ver", "section"));
            VisualElement row = null;
            foreach (View v in Enum.GetValues(typeof(View)))
            {
                if ((int)v % 3 == 0) panel.Add(row = Ui.Box("row", "segment", "tight"));
                var b = Ui.Button(v.ToString(), () => Look(v), "small");
                views.Add(b);
                row.Add(b);
            }
            panel.Add(Ui.Text("Engenho de furar", "section"));
            panel.Add(row = Ui.Box("row", "segment", "tight"));
            foreach (Tip tip in new[] { Tip.Madeira, Tip.Metal })
            {
                var b = Ui.Button("Ponta " + tip.ToString().ToLower(), () => { Choose(Width, tip); Look(View.Furar); }, "small");
                tips.Add(b);
                row.Add(b);
            }
            for (int i = 0; i < Choices.Length; i++)
            {
                if (i % 5 == 0) panel.Add(row = Ui.Box("row", "segment", "tight"));
                float w = Choices[i];
                var b = Ui.Button($"{w * 100:0}", () => { Choose(w, Point); Look(View.Furar); }, "small");
                sizes.Add(b);
                row.Add(b);
            }
            info = Ui.Text("", "muted", "wrap");
            info.style.marginTop = 6;
            panel.Add(info);
            panel.Add(run = Ui.Button("Parar", () => { Running = !Running; Write(); }, "small"));
            var help = Ui.Text("Arrastar roda a vista. A roda aproxima.", "muted", "wrap");
            help.style.marginTop = 8;
            panel.Add(help);
            var back = Ui.Button("Voltar ao mapa", leave, "small");
            back.style.marginTop = 8;
            panel.Add(back);
            ui.Add(panel);
            Write();
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
