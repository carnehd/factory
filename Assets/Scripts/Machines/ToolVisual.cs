using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Ponta do braço robô para uma ferramenta. O eixo Y local aponta da peça para fora; o encaixe
    /// (mount) é onde o pulso agarra a ponta.
    /// </summary>
    public sealed class ToolVisual
    {
        const float S = PartItem.Scale;
        /// <summary>Fração do passo em que o braço chega ao sítio, antes de começar a trabalhar.</summary>
        const float Arrive = 0.16f;
        /// <summary>Comprimento com que a broca é modelada.</summary>
        const float Bit = 0.66f;

        public readonly GameObject root;
        readonly Transform body, spin, extra;
        readonly Transform[] fingers = new Transform[2];
        readonly ToolStep step;
        /// <summary>Motor da ponta, no espaço da ponta: é aí que o pulso agarra, do lado que der mais jeito.</summary>
        Vector3 hub;
        float hubRadius;
        Vector3 mount, mountDir = Vector3.up;

        public ToolVisual(ToolStep step, Transform parent)
        {
            this.step = step;
            root = new GameObject(Tools.Name(step.type));
            root.transform.SetParent(parent, false);
            body = new GameObject("Ponta").transform;
            body.SetParent(root.transform, false);

            switch (step.type)
            {
                case ToolType.Lamina:
                {
                    // Serra de lâmina reta: atravessa a peça toda e o motor fica de fora.
                    var k = new Kit().Box(new Vector3(-0.5f, 0, -0.01f), new Vector3(1, 0.014f, 0.09f), Pal.SteelLight);
                    for (int i = 0; i < 16; i++)
                        k.At(new Vector3(-0.03f - i * 0.0627f, 0, 0.035f), Quaternion.Euler(0, 45, 0)).Box(Vector3.zero, new Vector3(0.036f, 0.018f, 0.036f), Pal.Steel);
                    spin = k.Build("Lâmina", body).transform;
                    new Kit().Box(new Vector3(0.015f, 0, 0), new Vector3(0.05f, 0.055f, 0.12f), Pal.SteelDark, 0.01f)
                        .Box(new Vector3(0.11f, 0, 0), new Vector3(0.15f, 0.13f, 0.17f), Pal.Orange, 0.03f).Build("Motor", body);
                    hub = new Vector3(0.11f, 0, 0);
                    hubRadius = 0.07f;
                    break;
                }
                case ToolType.Broca:
                {
                    // A broca sai de dentro do motor, que fica encostado à peça.
                    float r = Mathf.Max(0.02f, step.diameter * 0.5f * S), tip = Mathf.Min(r * 0.9f, 0.2f);
                    var k = new Kit().Cyl(new Vector3(0, -Bit, 0), 0.003f, r, tip, 12, Pal.SteelLight).Cyl(new Vector3(0, tip - Bit, 0), r, r, Bit - tip, 12, Pal.Steel);
                    for (int i = 0; i < 8; i++)
                        k.At(new Vector3(0, tip - Bit + 0.04f + i * (Bit - 0.06f - tip) / 8, 0), Quaternion.Euler(0, i * 50, 24))
                         .Box(Vector3.zero, new Vector3(r * 2.12f, 0.018f, r * 0.7f), Pal.SteelLight);
                    spin = k.Build("Broca", body).transform;
                    float m = Mathf.Max(0.1f, r * 1.15f);
                    new Kit().Cyl(Vector3.zero, m * 0.8f, m, 0.05f, 12, Pal.SteelDark)
                        .Cyl(new Vector3(0, 0.05f, 0), m, m, 0.14f, 12, Pal.Orange).Build("Motor", body);
                    hub = new Vector3(0, 0.12f, 0);
                    hubRadius = 0.07f;
                    break;
                }
                case ToolType.Torno:
                    new Kit().Cyl(Vector3.zero, 0.006f, 0.04f, 0.08f, 4, Pal.SteelLight)
                        .Cyl(new Vector3(0, 0.08f, 0), 0.035f, 0.035f, 0.07f, 8, Pal.Steel)
                        .Cyl(new Vector3(0, 0.15f, 0), 0.07f, 0.07f, 0.11f, 10, Pal.Orange).Build("Cinzel", body);
                    hub = new Vector3(0, 0.205f, 0);
                    hubRadius = 0.055f;
                    break;
                case ToolType.Prensa:
                    new Kit().Box(new Vector3(0, 0.05f, 0), new Vector3(0.92f, 0.1f, 0.92f), Pal.Steel, 0.03f)
                        .Box(new Vector3(0, 0.125f, 0), new Vector3(0.42f, 0.07f, 0.42f), Pal.SteelDark, 0.025f)
                        .Cyl(new Vector3(0, 0.15f, 0), 0.11f, 0.11f, 0.1f, 12, Pal.Orange).Build("Prato", body);
                    hub = new Vector3(0, 0.2f, 0);
                    hubRadius = 0.05f;
                    break;
                case ToolType.Rotador:
                    spin = new Kit().Box(new Vector3(0, 0.03f, 0), step.axis == 2 ? new Vector3(0.76f, 0.06f, 0.14f) : new Vector3(0.14f, 0.06f, 0.76f), Pal.SteelDark, 0.02f)
                        .Cyl(new Vector3(0, 0.05f, 0), 0.1f, 0.1f, 0.08f, 12, Pal.Orange).Build("Garra", body).transform;
                    for (int i = 0; i < 2; i++)
                        fingers[i] = new Kit().Box(new Vector3(0, -0.15f, 0), step.axis == 2 ? new Vector3(0.05f, 0.34f, 0.14f) : new Vector3(0.14f, 0.34f, 0.05f), Pal.Steel, 0.012f)
                            .Box(new Vector3(0, -0.24f, 0), step.axis == 2 ? new Vector3(0.056f, 0.12f, 0.146f) : new Vector3(0.146f, 0.12f, 0.056f), Pal.Rubber, 0.01f)
                            .Build("Dedo", spin).transform;
                    Grip(PartShape.Raw(RawForm.Cubo));
                    break;
                case ToolType.Molde:
                {
                    // Chamas encostadas às paredes do forno; a peça passa pelo meio.
                    var k = new Kit();
                    foreach (int side in new[] { -1, 1 })
                        for (int i = 0; i < 5; i++)
                        {
                            float z = -0.28f + i * 0.14f, h = 0.3f + 0.1f * ((i * 3 + side + 1) % 4);
                            k.Cyl(new Vector3(side * 0.335f, 0, z), 0.045f, 0.004f, h, 6, i % 2 == 0 ? Pal.GlowWarm : Pal.GlowRed);
                        }
                    spin = k.Build("Chamas", body).transform;
                    spin.localPosition = Vector3.up * BeltPath.Top;
                    break;
                }
                default:
                {
                    var c = FaceTag.PaintColors[step.color];
                    new Kit().Cyl(new Vector3(0, 0.5f, 0), 0.02f, 0.05f, 0.08f, 10, Pal.Steel)
                        .Cyl(new Vector3(0, 0.58f, 0), 0.05f, 0.05f, 0.12f, 10, Pal.Orange)
                        .Cyl(new Vector3(0.11f, 0.55f, 0), 0.06f, 0.06f, 0.15f, 10, PaintColor(step.color))
                        .Box(new Vector3(0.05f, 0.64f, 0), new Vector3(0.09f, 0.035f, 0.035f), Pal.SteelDark).Build("Pistola", body);
                    var mesh = new Kit().Cyl(new Vector3(0, 0.12f, 0), 0.22f, 0.02f, 0.38f, 12, Pal.Cream).ToMesh("Jato", out _);
                    c.a = 0.4f;
                    extra = Kit.Show("Jato", body, mesh, Mats.Ghost(c)).transform;
                    extra.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    extra.gameObject.SetActive(false);
                    hub = new Vector3(0, 0.64f, 0);
                    hubRadius = 0.05f;
                    break;
                }
            }
            Hold(Quaternion.identity, Vector3.up);
        }

        static int PaintColor(int c) => new[] { Pal.Red, Pal.Blue, Pal.Yellow, Pal.Green, Pal.Cream, Pal.Charcoal }[c];

        static float Ease(float a, float b, float u) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, u));

        /// <summary>Centro da peça quando está pousada na câmara da máquina.</summary>
        public static Vector3 Center(PartShape s) => new Vector3(0, BeltPath.Top + s.size.y * 0.5f * S, 0);

        static Vector3 Axis(int a) => a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward;

        /// <summary>O pulso vem de cima, um pouco do lado de fora da peça.</summary>
        void Hold(Quaternion rot, Vector3 outward)
        {
            mountDir = Quaternion.Inverse(rot) * (outward * 0.5f + Vector3.up).normalized;
            mount = hub + mountDir * hubRadius;
        }

        /// <summary>Abre a garra à medida da peça.</summary>
        void Grip(PartShape shape)
        {
            int lateral = step.axis == 2 ? 0 : 2;
            float palm = shape.size[step.axis] * 0.5f * S + 0.04f, half = shape.size[lateral] * 0.5f * S + 0.03f;
            spin.localPosition = new Vector3(0, palm, 0);
            for (int i = 0; i < 2; i++) fingers[i].localPosition = Axis(lateral) * (i == 0 ? -half : half);
            hub = new Vector3(0, palm + 0.09f, 0);
            hubRadius = 0.06f;
        }

        /// <summary>Coloca a ponta e o braço no instante <paramref name="u"/> (0 a 1) do passo.</summary>
        public void Pose(PartShape shape, float u, RobotArm arm, bool travel = true)
        {
            if (step.type == ToolType.Molde) { Burn(Ease(0, 0.2f, u) - Ease(0.6f, 1, u)); return; }
            Vector3 c = Center(shape), pos = c, outward = Vector3.up;
            Quaternion rot = Quaternion.identity;
            bool working = u > Arrive && u < 0.85f;
            switch (step.type)
            {
                case ToolType.Lamina:
                {
                    // A lâmina entra pelo lado do braço, ou por cima, e avança para a entrada: deixa a saída livre.
                    Vector3 n = step.Direction, e = shape.size * 0.5f * S, side = Vector3.ProjectOnPlane(new Vector3(-0.15f, 1, 0), n);
                    side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.ProjectOnPlane(Vector3.left, n).normalized;
                    Vector3 f = Vector3.Cross(side, n);
                    if (f.x * 0.3f + f.z > 0) { n = -n; f = -f; }
                    float depth = Extent(side, e), wide = Extent(f, e) + 0.09f;
                    rot = Quaternion.LookRotation(f, n);
                    outward = side;
                    pos = c + n * Vector3.Dot(Processor.ToolPoint(shape, step) * S, n) + side * (depth + 0.03f + 0.15f * Ease(0.85f, 1, u)) + f * Mathf.Lerp(-wide, wide, Ease(Arrive, 0.8f, u));
                    spin.localScale = new Vector3(depth * 2 + 0.03f, 1, 1);
                    spin.localPosition = new Vector3(working ? Mathf.Sin(Time.time * 70) * 0.015f : 0, 0, 0);
                    break;
                }
                case ToolType.Broca:
                {
                    outward = step.Direction;
                    Processor.DrillSegment(shape, step, out var a, out var b);
                    // Um furo de lado a lado pode ser feito pelo lado que der mais jeito ao braço.
                    if (step.amount > 0.995f && Vector3.Dot(outward, RobotArm.Side) < 0) { (a, b) = (b, a); outward = -outward; }
                    rot = Quaternion.FromToRotation(Vector3.up, outward);
                    float k = Ease(Arrive, 0.5f, u) - Ease(0.55f, 0.8f, u);
                    Vector3 head = a * S + outward * Mathf.Lerp(0.16f, -0.02f, k), end = Vector3.Lerp(a, b, k) * S;
                    spin.localScale = new Vector3(1, Vector3.Dot(head - end, outward) / Bit, 1);
                    // Um motor ao lado da peça sobe no fim, para ela poder sair.
                    pos = c + head + Vector3.up * ((1 - Mathf.Abs(outward.y)) * 0.6f * Ease(0.8f, 1, u));
                    if (working) spin.Rotate(0, 1000 * Time.deltaTime, 0, Space.Self);
                    break;
                }
                case ToolType.Torno:
                {
                    // A peça roda e o cinzel percorre o perfil, de uma ponta à outra.
                    float r = Processor.TurnRadius(shape, step, Mathf.Lerp(-1, 1, Ease(0.22f, 0.5f, u)), out float along);
                    float away = 0.12f * (1 - Ease(0.1f, 0.22f, u) + Ease(0.55f, 0.75f, u));
                    outward = step.axis == 1 ? Vector3.left : Vector3.up;
                    pos = c + Axis(step.axis) * along * S + outward * (r * S + away) + Vector3.up * TurnLift(shape, u);
                    rot = Quaternion.FromToRotation(Vector3.up, outward);
                    break;
                }
                case ToolType.Prensa:
                    pos = new Vector3(0, PlateHeight(shape, u), 0);
                    break;
                case ToolType.Rotador:
                {
                    Grip(shape);
                    // De cima, do lado do braço ou do lado da entrada.
                    float sign = step.axis == 1 ? 1 : -1;
                    pos = c + Vector3.up * Lift(shape, u);
                    outward = Axis(step.axis) * sign;
                    rot = Quaternion.FromToRotation(Vector3.up, outward);
                    spin.localRotation = Quaternion.Euler(0, sign * step.angle * Turned(u), 0);
                    break;
                }
                default:
                    rot = Quaternion.Euler(0, 0, Mathf.Lerp(50, -35, Ease(Arrive, 0.85f, u)));
                    extra.gameObject.SetActive(u > Arrive + 0.02f && u < 0.85f);
                    break;
            }
            Hold(rot, outward);
            Place(arm, pos, rot, travel ? Ease(0, Arrive, u) : 1);
        }

        /// <summary>Meia largura de uma caixa numa direção.</summary>
        static float Extent(Vector3 d, Vector3 half) => Mathf.Abs(d.x) * half.x + Mathf.Abs(d.y) * half.y + Mathf.Abs(d.z) * half.z;

        /// <summary>Altura das chamas do forno: 0 é só a chama-piloto.</summary>
        void Burn(float heat) => spin.localScale = new Vector3(1, 0.3f + heat * (1 + 0.16f * Mathf.Sin(Time.time * 31)), 1);

        /// <summary>Recolhe o braço para o lado, com a ponta virada para baixo.</summary>
        public void Rest(RobotArm arm, float k)
        {
            if (step.type == ToolType.Molde) { Burn(0); return; }
            if (step.type == ToolType.Tinta) extra.gameObject.SetActive(false);
            var rot = Quaternion.FromToRotation(mountDir, Vector3.up);
            Place(arm, RobotArm.RestAt - rot * mount, rot, k);
        }

        void Place(RobotArm arm, Vector3 pos, Quaternion rot, float k)
        {
            arm.Blend(mount, mountDir, k, ref pos, ref rot);
            body.localPosition = pos;
            body.localRotation = rot;
            arm.Reach(pos + rot * mount, rot * mountDir);
        }

        float Squash => Mathf.Clamp(step.amount, 0.4f, 1);

        /// <summary>Altura do prato da prensa ao longo do passo.</summary>
        float PlateHeight(PartShape shape, float u)
        {
            float h = shape.size.y * S;
            return Mathf.Lerp(Mathf.Max(1.2f, BeltPath.Top + h + 0.12f), BeltPath.Top + h * Squash, Ease(Arrive, 0.5f, u) - Ease(0.65f, 1, u));
        }

        /// <summary>Parte da rotação já feita pela garra, de 0 a 1.</summary>
        static float Turned(float u) => Ease(0.24f, 0.9f, u);

        /// <summary>No torno deitado a peça sobe, para poder rodar sem bater na mesa.</summary>
        float TurnLift(PartShape s, float u) => step.axis == 1 ? 0 : Lift(s, u);

        static float Lift(PartShape s, float u) =>
            (s.size.magnitude - s.size.y) * 0.5f * S * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(Arrive, 1, u));

        /// <summary>Momento do passo em que a forma muda.</summary>
        public static float SwapAt(ToolType t) => t switch
        {
            ToolType.Lamina => 0.8f, ToolType.Rotador => 1f, _ => 0.5f
        };

        /// <summary>Anima a própria peça antes da troca: rodar ou esmagar.</summary>
        public void DeformPart(PartItem item, PartShape shape, float u, out Vector3 localPos, out Quaternion localRot)
        {
            localPos = Center(shape);
            localRot = Quaternion.identity;
            if (step.type == ToolType.Rotador)
            {
                localPos += Vector3.up * Lift(shape, u);
                localRot = Quaternion.AngleAxis(step.angle * Turned(u), Axis(step.axis));
            }
            else if (step.type == ToolType.Torno)
            {
                localPos += Vector3.up * TurnLift(shape, u);
                localRot = Quaternion.AngleAxis(360 * 8 * u * u, Axis(step.axis));
            }
            else if (step.type == ToolType.Prensa)
            {
                float h = shape.size.y * S;
                float k = Mathf.Clamp((PlateHeight(shape, u) - BeltPath.Top) / h, Squash, 1), w = 1 / Mathf.Sqrt(k);
                item.t.localScale = new Vector3(w, k, w) * S;
                localPos.y = BeltPath.Top + h * 0.5f * k;
            }
        }
    }
}
