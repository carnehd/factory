using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Braço robô de uma máquina. É sempre o mesmo; só muda a ponta que leva no pulso (ToolVisual).
    /// As posições são no espaço da máquina.
    /// </summary>
    public sealed class RobotArm
    {
        /// <summary>Normalmente o pé ocupa a célula ao lado do tapete.</summary>
        static readonly Vector3 beside = new Vector3(-1.05f, 0.28f, 0);
        /// <summary>Para juntar peças fica na faixa entre as duas mesas, para chegar às duas.</summary>
        static readonly Vector3 between = new Vector3(-0.5f, 0.28f, 0.32f);
        public readonly Vector3 foot;
        readonly Vector3 shoulder;
        /// <summary>Sítio do pulso quando não há nada para fazer: por cima da borda do tapete.</summary>
        public readonly Vector3 restAt;
        /// <summary>De onde o braço chega melhor à peça: de cima, do lado do pé e da entrada.</summary>
        public static readonly Vector3 Side = new Vector3(-0.35f, 1, -0.35f);

        const float Link = 0.95f, Flange = 0.13f;

        readonly Transform turret, upper, fore, wrist;
        Vector3 at, dir = Vector3.up, fromAt, fromDir;

        public static RobotArm For(MachineBlueprint bp, Transform parent) => bp.IsFurnace ? null : new RobotArm(bp.color, parent, bp.IsAssembler);

        RobotArm(int machineColor, Transform parent, bool twoTables)
        {
            foot = twoTables ? between : beside;
            shoulder = foot + Vector3.up * 0.42f;
            at = restAt = twoTables ? new Vector3(-0.5f, 1.75f, -0.1f) : new Vector3(-0.5f, 1.7f, 0);
            // Entre as mesas há menos espaço: a base é mais estreita.
            float w = twoTables ? 0.72f : 1;
            int c = Pal.MachineColors[Mathf.Clamp(machineColor, 0, Pal.MachineColors.Length - 1)];
            var root = new GameObject("Braço robô").transform;
            root.SetParent(parent, false);

            new Kit().Cyl(foot, 0.27f * w, 0.25f * w, 0.07f, 16, Pal.SteelDark)
                .Cyl(foot + Vector3.up * 0.07f, 0.21f * w, 0.21f * w, 0.05f, 16, Pal.Charcoal).Build("Pé", root);

            var k = new Kit().Cyl(new Vector3(0, -0.3f, 0), 0.23f * w, 0.2f * w, 0.12f, 16, c);
            foreach (int s in new[] { -1, 1 }) k.Box(new Vector3(s * 0.17f, -0.07f, 0), new Vector3(0.055f, 0.34f, 0.24f), c, 0.02f);
            k.Rod(new Vector3(-0.22f, 0, 0), new Vector3(0.22f, 0, 0), 0.1f, 12, Pal.Charcoal);
            k.Box(new Vector3(0, -0.1f, -0.15f), new Vector3(0.22f, 0.17f, 0.12f), Pal.SteelDark, 0.025f);
            turret = k.Build("Torre", root).transform;
            turret.localPosition = shoulder;
            // Tudo lá dentro roda à volta do X, por isso estreitar não deforma nada.
            turret.localScale = new Vector3(Mathf.Lerp(1, w, 0.6f), 1, 1);

            // Duas chapas, para o antebraço poder dobrar-se pelo meio.
            k = new Kit();
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(new Vector3(s * 0.1f, Link / 2, 0), new Vector3(0.045f, Link + 0.12f, 0.16f), c, 0.02f);
                k.Box(new Vector3(s * 0.128f, Link / 2, 0), new Vector3(0.015f, Link * 0.55f, 0.07f), Pal.Charcoal);
            }
            k.Rod(new Vector3(-0.155f, Link, 0), new Vector3(0.155f, Link, 0), 0.09f, 12, Pal.Charcoal);
            k.Rod(new Vector3(0.16f, 0.08f, -0.045f), new Vector3(0.16f, Link - 0.08f, -0.045f), 0.016f, 6, Pal.Rubber);
            upper = k.Build("Braço", turret).transform;

            fore = new Kit().Box(new Vector3(0, 0.09f, 0), new Vector3(0.14f, 0.32f, 0.18f), Pal.SteelDark, 0.025f)
                .Box(new Vector3(0, Link * 0.6f, 0), new Vector3(0.1f, Link * 0.72f, 0.115f), c, 0.02f)
                .Box(new Vector3(0, Link * 0.82f, 0), new Vector3(0.112f, 0.05f, 0.127f), Pal.Charcoal, 0.008f)
                .Rod(new Vector3(-0.075f, Link, 0), new Vector3(0.075f, Link, 0), 0.064f, 12, Pal.Charcoal).Build("Antebraço", turret).transform;

            wrist = new Kit().Cyl(new Vector3(0, -0.05f, 0), 0.06f, 0.06f, 0.1f, 12, Pal.SteelDark)
                .Cyl(new Vector3(0, -Flange + 0.03f, 0), 0.042f, 0.042f, Flange - 0.06f, 10, Pal.Steel)
                .Cyl(new Vector3(0, -Flange, 0), 0.07f, 0.07f, 0.035f, 12, Pal.SteelLight).Build("Pulso", root).transform;
            Reach(at, dir);
        }

        /// <summary>Guarda a posição atual, para a ponta seguinte partir daqui em vez de saltar.</summary>
        public void Mark() { fromAt = at; fromDir = dir; }

        /// <summary>Mistura a posição guardada com a pedida. Com k = 1 é a pedida.</summary>
        public void Blend(Vector3 mount, Vector3 mountDir, float k, ref Vector3 pos, ref Quaternion rot)
        {
            if (k >= 1) return;
            Vector3 to = pos + rot * mount;
            rot = Quaternion.Slerp(Quaternion.FromToRotation(mountDir, fromDir), rot, k);
            // Passa por cima em vez de atravessar a peça.
            Vector3 p = Vector3.Lerp(fromAt, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.25f);
            pos = p - rot * mount;
        }

        /// <summary>Leva o pulso ao encaixe da ponta. <paramref name="outward"/> aponta da ponta para o braço.</summary>
        public void Reach(Vector3 mount, Vector3 outward)
        {
            at = mount;
            dir = outward;
            Vector3 w = mount + outward * Flange;
            // Por baixo da mesa o braço não chega: fica à espera.
            if (mount.y < BeltPath.Top) { w = restAt; outward = Vector3.up; }
            Vector3 d = w - shoulder;
            float flat = new Vector2(d.x, d.z).magnitude, len = d.magnitude;
            // Para lá do alcance o braço estica um pouco, em vez de largar a ponta.
            float link = Mathf.Max(Link, len * 0.505f);
            float bend = Mathf.Acos(Mathf.Clamp01(len / 2 / link)) * Mathf.Rad2Deg, rise = Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg;
            if (flat > 0.02f) turret.localRotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
            upper.localRotation = Quaternion.Euler(90 - rise - bend, 0, 0);
            fore.localPosition = upper.localRotation * Vector3.up * link;
            fore.localRotation = Quaternion.Euler(90 - rise + bend, 0, 0);
            upper.localScale = fore.localScale = new Vector3(1, link / Link, 1);
            wrist.localPosition = w;
            wrist.localRotation = Quaternion.FromToRotation(Vector3.up, outward);
        }
    }
}
