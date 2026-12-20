using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    public enum ForkliftKind { Contrapeso, Automática, Retrátil, Corredor, Rasteira, Bidões }

    /// <summary>
    /// Os seis tipos de empilhadora (ver Conceitos/empilhadora-1 a 6), cada um com o seu posto de condução: sentado ou de pé,
    /// com volante, alavancas, ecrã e botões. A origem fica no chão, a meio das rodas que levam o peso, e é em volta dela que
    /// a empilhadora roda. Os garfos estão em +Z.
    /// </summary>
    public sealed partial class RealForklift
    {
        /// <summary>O que muda de um tipo para outro. Distâncias em metros, velocidades em metros por segundo.</summary>
        public sealed class Spec
        {
            public string name, text;
            public bool seated;
            /// <summary>Meia largura, ponta de trás e distância às rodas que viram.</summary>
            public float half, rear, axle;
            /// <summary>Encosto dos garfos e meio da carga, em z.</summary>
            public float face, load;
            /// <summary>Garfos no chão, a andar, e no máximo.</summary>
            public float low, carry, high;
            public float speed;
            public Vector3 eye, console;
            /// <summary>O que Q e E fazem, ou null.</summary>
            public string extra;
            /// <summary>Posição de repouso desse movimento, e os limites.</summary>
            public float rest, least, most = 1;
        }

        public static readonly Spec[] Specs =
        {
            new Spec { name = "Contrapeso", text = "A clássica, com banco e volante. Leva paletes a todo o lado.", seated = true, half = 0.57f, rear = -1.75f, axle = 1.3f, face = 0.62f, load = 1.21f, low = 0.056f, carry = 0.26f, high = 3, speed = 3, eye = new Vector3(0, 1.78f, -0.8f), console = new Vector3(0.37f, 1.2f, -0.04f), extra = "Garfos para o lado", least = -1 },
            new Spec { name = "Automática", text = "Alta e estreita. Conduz-se de pé, na plataforma de trás.", half = 0.79f, rear = -2.02f, axle = 1.35f, face = -0.72f, load = -0.13f, low = 0.056f, carry = 0.26f, high = 3.2f, speed = 2, eye = new Vector3(0.14f, 1.8f, -1.8f), console = new Vector3(0.39f, 1.3f, -1.2f), extra = "Garfos para o lado", least = -1 },
            new Spec { name = "Retrátil", text = "O mastro avança para pôr a carga na estante, e recolhe para andar.", seated = true, half = 0.64f, rear = -2, axle = 1.5f, face = -0.42f, load = 0.17f, low = 0.056f, carry = 0.42f, high = 3.5f, speed = 2.6f, eye = new Vector3(0, 1.6f, -1.42f), console = new Vector3(0.32f, 1.22f, -0.9f), extra = "Mastro recolhe e avança" },
            new Spec { name = "Corredor", text = "Os garfos rodam para os dois lados: trabalha em corredores muito estreitos.", seated = true, half = 0.6f, rear = -2.35f, axle = 1.9f, face = 0.99f, load = 1.58f, low = 0.056f, carry = 0.26f, high = 3.4f, speed = 2.2f, eye = new Vector3(0, 1.6f, -0.68f), console = new Vector3(0.32f, 1.26f, -0.06f), extra = "Garfos rodam", least = -1 },
            new Spec { name = "Rasteira", text = "Baixa e rápida, para levar paletes pelo chão. Conduz-se de pé.", half = 0.47f, rear = -2.36f, axle = 1.55f, face = -1.08f, load = -0.49f, low = 0.084f, carry = 0.2f, high = 0.22f, speed = 2.4f, eye = new Vector3(0, 1.74f, -2.12f), console = new Vector3(0.17f, 1.3f, -1.45f) },
            new Spec { name = "Bidões", text = "Agarra bidões com quatro braços de borracha.", seated = true, half = 0.57f, rear = -1.75f, axle = 1.3f, face = 0.62f, load = 1.1f, low = 0.02f, carry = 0.25f, high = 2.4f, speed = 2.6f, eye = new Vector3(0, 1.78f, -0.8f), console = new Vector3(0.37f, 1.2f, -0.04f), extra = "Braços abrem e fecham", rest = 0 }
        };

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly Rect Danger = new Rect(0, 0, 0.5f, 1), Plaque = new Rect(0.5f, 0, 0.5f, 0.5f);
        const string Dark = "RealFrame", Plastic = "RealHose", Bolt = "RealBolt", Steel = "RealSteel", Rubber = "RealRubber", Grey = "RealCabinet",
            Black = "RealBlack", Alu = "RealAlu", Sign = "RealLabel", Red = "RealRed", Lens = "RealLens", Yellow = "RealYellow", Orange = "RealPaintOrange",
            Blue = "RealPaintBlue", White = "RealPaintWhite", Green = "RealPaintGreen", Vinyl = "RealVinyl", Tan = "RealTan", Roll = "RealRoll";

        public readonly ForkliftKind kind;
        public readonly Spec spec;
        public readonly Transform t;
        public ForkliftConsole Console { get; }
        public int Triangles { get; private set; }

        /// <summary>Corpo, mastro (só mexe na retrátil), segundo andar do mastro e carro dos garfos.</summary>
        readonly Link body, mast, inner, carriage;
        /// <summary>Parafusos e outras coisas pequenas, que de longe não se desenham.</summary>
        readonly List<Link> tiny = new List<Link>();
        /// <summary>Roda de mão, alavancas, calha e torre dos garfos que rodam, braços dos bidões.</summary>
        Link wheel, slide, tower;
        readonly List<Link> levers = new List<Link>(), arms = new List<Link>();
        /// <summary>Rodas que rolam, com o raio, e os eixos que viram.</summary>
        readonly List<(Transform t, float r)> rollers = new List<(Transform, float)>();
        readonly List<Transform> turners = new List<Transform>();
        readonly List<(Mesh mesh, int each, int most, bool below)> chains = new List<(Mesh, int, int, bool)>();
        readonly List<GameObject> greens = new List<GameObject>(), ambers = new List<GameObject>(), beams = new List<GameObject>(), dims = new List<GameObject>();
        readonly Light lamp;
        Hose hoseA, hoseB;
        Vector3 wheelTilt = Y;
        float mastTop = 2.1f, posedLift = -9, posedExtra = -9, rolled;
        bool bar;

        /// <summary>Altura dos garfos, e o outro movimento: avanço, rotação, lado ou braços.</summary>
        public float Lift { get; private set; }
        public float Extra { get; private set; }

        public RealForklift(Transform parent, ForkliftKind kind, UnityEngine.UIElements.PanelSettings panel)
        {
            this.kind = kind;
            spec = Specs[(int)kind];
            t = new GameObject("Empilhadora " + spec.name).transform;
            t.SetParent(parent, false);
            body = new Link("Corpo", t);
            mast = kind == ForkliftKind.Retrátil ? new Link("Mastro", t) : body;
            inner = kind == ForkliftKind.Rasteira ? null : new Link("Mastro de dentro", mast.t);
            carriage = new Link("Carro dos garfos", mast.t);
            switch (kind)
            {
                case ForkliftKind.Contrapeso: Counter(Orange, false); break;
                case ForkliftKind.Bidões: Counter(Blue, true); break;
                case ForkliftKind.Automática: Stacker(); break;
                case ForkliftKind.Retrátil: Reach(); break;
                case ForkliftKind.Corredor: Aisle(); break;
                default: Pallet(); break;
            }
            foreach (var k in new[] { body, inner, carriage, wheel, slide, tower }) if (k != null) Triangles += k.Show();
            if (mast != body) Triangles += mast.Show();
            foreach (var k in levers) Triangles += k.Show();
            foreach (var k in arms) Triangles += k.Show();
            var near = new List<Renderer>();
            foreach (var k in tiny) { Triangles += k.Show(); near.AddRange(k.t.GetComponentsInChildren<Renderer>()); }
            foreach (var r in near) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Console = new ForkliftConsole(t, spec, panel);
            Console.t.localPosition = spec.console;
            Console.t.localRotation = Quaternion.LookRotation(spec.console - spec.eye);
            if (kind is ForkliftKind.Rasteira or ForkliftKind.Automática) Console.t.localScale = Vector3.one * 0.9f;
            Triangles += Console.Triangles;
            near.AddRange(Console.Small);
            if (near.Count > 0)
            {
                var g = t.gameObject.AddComponent<LODGroup>();
                g.SetLODs(new[] { new LOD(0.13f, near.ToArray()) });
                g.RecalculateBounds();
            }

            // Uma luz só para os dois faróis. Só se acende na que se está a conduzir, e não faz sombra.
            lamp = new GameObject("Faróis").AddComponent<Light>();
            lamp.transform.SetParent(t, false);
            lamp.transform.localPosition = new Vector3(0, 1.6f, spec.face + (kind == ForkliftKind.Retrátil ? 0.1f : 0));
            lamp.transform.localRotation = Quaternion.Euler(14, 0, 0);
            lamp.type = LightType.Spot;
            lamp.spotAngle = 75;
            lamp.innerSpotAngle = 30;
            lamp.range = 14;
            lamp.intensity = 26;
            lamp.color = new Color(1, 0.96f, 0.88f);
            lamp.shadows = LightShadows.None;
            Lights(false);
            Status(true, false);
            Set(spec.low, spec.rest);
        }

        // ---------- Mexer ----------

        /// <summary>Põe os garfos a uma altura e o outro movimento onde se pede.</summary>
        public void Set(float lift, float extra)
        {
            (Lift, Extra) = (lift, extra);
            if (Mathf.Abs(lift - posedLift) < 0.0004f && Mathf.Abs(extra - posedExtra) < 0.0004f) return;
            (posedLift, posedExtra) = (lift, extra);
            if (mast != body) mast.t.localPosition = Z * Forward(extra);
            carriage.t.localPosition = new Vector3(Shift(extra), lift, 0);
            if (inner != null)
            {
                // O segundo andar sobe metade, puxado pelas correntes.
                float up = Mathf.Max(0, (lift - 0.06f) / 2);
                inner.t.localPosition = Y * up;
                foreach (var (mesh, each, most, below) in chains)
                {
                    float len = below ? mastTop * 0.45f + up : mastTop + up - lift - 0.5f;
                    int n = Mathf.Clamp(Mathf.FloorToInt(len / ChainStep), 0, most);
                    mesh.SetSubMesh(0, new UnityEngine.Rendering.SubMeshDescriptor(0, n * each), UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
                }
            }
            if (tower != null)
            {
                var (s, a) = Turret(extra);
                slide.t.localPosition = X * s;
                tower.t.localRotation = Quaternion.Euler(0, a, 0);
            }
            for (int i = 0; i < arms.Count; i++) arms[i].t.localPosition = X * (Sides[i] * Open * (1 - extra));
            if (hoseA != null)
            {
                int i = 0;
                foreach (var h in new[] { hoseA, hoseB })
                {
                    float s = Sides[i++], y = lift + 0.42f;
                    h.Set(new Vector3(s * 0.4f, 1.5f, 0.36f), new Vector3(s * 0.42f, (1.5f + y) / 2 - 0.25f, 0.52f), new Vector3(s * 0.42f, y - 0.1f, 0.6f), new Vector3(s * 0.33f, y, 0.64f));
                }
            }
        }

        /// <summary>Quanto cada braço abre para o lado.</summary>
        const float Open = 0.15f;
        float Forward(float e) => kind == ForkliftKind.Retrátil ? e * 0.64f : 0;
        float Shift(float e) => kind is ForkliftKind.Contrapeso or ForkliftKind.Automática ? e * 0.1f : 0;

        /// <summary>
        /// Garfos da de corredor: primeiro rodam e encolhem ao mesmo tempo, para a carga não bater nas estantes; depois
        /// avançam para o lado a que ficaram virados.
        /// </summary>
        static (float slide, float angle) Turret(float e)
        {
            float a = Mathf.Abs(e), s = Mathf.Sign(e);
            return a <= 0.5f ? (-s * a * 1.3f, e * 180) : (s * (-0.65f + (a - 0.5f) * 2.6f), s * 90);
        }

        /// <summary>Sítio do eixo onde a torre roda, e daí ao encosto.</summary>
        const float PivotZ = 0.64f, Neck = 0.35f;

        /// <summary>Onde a carga fica nos garfos, visto da empilhadora, e para onde está virada.</summary>
        public (Vector3 at, float yaw) Hold(float lift, float extra)
        {
            if (tower == null) return (new Vector3(Shift(extra), lift, spec.load + Forward(extra)), 0);
            var (s, a) = Turret(extra);
            return (new Vector3(s, lift, PivotZ) + Quaternion.Euler(0, a, 0) * new Vector3(0, 0, spec.load - PivotZ), a);
        }

        /// <summary>Roda de mão e rodas que viram, rodas a rolar, e alavancas. angle em graus; go é o que se andou.</summary>
        public void Steer(float angle, float go, float lever, float lever2)
        {
            wheel.t.localRotation = bar ? Quaternion.AngleAxis(Mathf.Clamp(angle * 0.45f, -38, 38), wheelTilt) : Quaternion.AngleAxis(angle * 3.2f, wheelTilt) * Quaternion.FromToRotation(Z, wheelTilt);
            foreach (var a in turners) a.localRotation = Quaternion.Euler(0, -angle, 0);
            rolled += go;
            foreach (var (w, r) in rollers) w.localRotation = Quaternion.Euler(rolled / r * Mathf.Rad2Deg % 360, 0, 0);
            for (int i = 0; i < levers.Count; i++) levers[i].t.localRotation = Quaternion.Euler((i == 0 ? -lever : i == 1 ? lever2 : 0) * 16, 0, 0);
        }

        public void Lights(bool on)
        {
            lamp.enabled = on;
            foreach (var b in beams) b.SetActive(on);
        }

        /// <summary>Verde quando anda sozinha, âmbar quando espera ou quando vai alguém a conduzir.</summary>
        public void Status(bool auto, bool waiting)
        {
            foreach (var g in greens) g.SetActive(auto && !waiting);
            foreach (var g in ambers) g.SetActive(waiting || !auto);
            foreach (var g in dims) g.SetActive(!waiting && auto);
        }

        // ---------- Onde ocupa ----------

        /// <summary>Uma caixa da empilhadora, vista dela. Os garfos podem entrar numa palete.</summary>
        public readonly struct Block
        {
            public readonly Vector3 min, max;
            public readonly float yaw;
            public readonly Vector2 pivot;
            public readonly bool fork;
            public Block(float x0, float x1, float y0, float y1, float z0, float z1, bool fork = false, float yaw = 0, Vector2 pivot = default)
            {
                (min, max, this.fork, this.yaw, this.pivot) = (new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), fork, yaw, pivot);
            }
        }

        /// <summary>Comprimento dos garfos.</summary>
        public const float Reachable = 1.07f;

        public void Blocks(float lift, float e, List<Block> all)
        {
            all.Clear();
            float h = spec.half, f = spec.face + Forward(e), x = Shift(e), up = mastTop + Mathf.Max(0, lift / 2);
            void Forks(float y0)
            {
                foreach (int s in Sides) all.Add(new Block(x + s * 0.27f - 0.055f, x + s * 0.27f + 0.055f, lift - 0.045f, lift, f, f + Reachable, true));
                all.Add(new Block(x - 0.5f, x + 0.5f, lift + y0, lift + 1.05f, f - 0.14f, f));
            }
            switch (kind)
            {
                case ForkliftKind.Contrapeso:
                case ForkliftKind.Bidões:
                    all.Add(new Block(-h, h, 0, 2.15f, spec.rear, 0.31f));
                    all.Add(new Block(-0.38f, 0.38f, 0, up, 0.31f, 0.54f));
                    if (kind == ForkliftKind.Contrapeso) { Forks(-0.05f); break; }
                    all.Add(new Block(-0.48f, 0.48f, lift, lift + 0.85f, f - 0.14f, f + 0.05f));
                    foreach (int s in Sides) { float a = s * (0.335f + Open * (1 - e)); all.Add(new Block(a - 0.055f, a + 0.055f, lift + 0.18f, lift + 0.72f, f, f + 0.58f)); }
                    break;
                case ForkliftKind.Automática:
                    all.Add(new Block(-0.6f, 0.6f, 0, 2.2f, spec.rear, -1.05f));
                    all.Add(new Block(-0.38f, 0.38f, 0, up, -1.05f, -0.8f));
                    foreach (int s in Sides) all.Add(new Block(s * 0.735f - 0.05f, s * 0.735f + 0.05f, 0, 0.19f, -1.2f, 0.09f));
                    Forks(-0.05f);
                    break;
                case ForkliftKind.Retrátil:
                    all.Add(new Block(-h, h, 0, 2.2f, spec.rear, -0.84f));
                    all.Add(new Block(-0.38f, 0.38f, 0, up, f - 0.34f, f - 0.1f));
                    foreach (int s in Sides) all.Add(new Block(s * 0.565f - 0.075f, s * 0.565f + 0.075f, 0, 0.31f, -0.9f, 0.15f));
                    Forks(-0.05f);
                    break;
                case ForkliftKind.Corredor:
                    all.Add(new Block(-h, h, 0, 2.2f, spec.rear, 0.4f));
                    all.Add(new Block(-0.36f, 0.36f, 0, up, 0.1f, 0.4f));
                    all.Add(new Block(-0.74f, 0.74f, lift, lift + 0.65f, 0.4f, 0.54f));
                    var (slideX, a2) = Turret(e);
                    var p = new Vector2(slideX, PivotZ);
                    foreach (int s in Sides) all.Add(new Block(s * 0.27f - 0.055f, s * 0.27f + 0.055f, lift - 0.045f, lift, Neck, Neck + Reachable, true, a2, p));
                    all.Add(new Block(-0.45f, 0.45f, lift, lift + 0.6f, 0.12f, Neck, false, a2, p));
                    break;
                default:
                    all.Add(new Block(-h, h, 0, 1.35f, spec.rear, f));
                    foreach (int s in Sides) all.Add(new Block(s * 0.27f - 0.08f, s * 0.27f + 0.08f, 0, lift, f, 0.1f, true));
                    break;
            }
        }
    }
}
