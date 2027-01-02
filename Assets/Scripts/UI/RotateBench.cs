using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Rodar peças com setas, na zona de testes (Factory.exe -tapete-real -rodar). A máquina, o braço e a garra são os do
    /// jogo; o que é novo são as seis setas à volta da peça. Cada clique roda a peça um quarto de volta para o lado da seta:
    /// quatro tombam-na (para a frente, para trás e para os dois lados) e duas giram-na como um prato.
    /// <list type="bullet">
    /// <item>As setas não rodam com a peça: são os eixos da máquina, os mesmos do passo Rodar do jogo (0, 1 e 2).</item>
    /// <item>Cada clique é um passo Rodar de 90° ou de −90°, feito pelo Processor do jogo. O painel junta os seguidos.</item>
    /// <item>As duas setas de girar ficam paradas do lado de fora da máquina, o contrário do braço.</item>
    /// </list>
    /// </summary>
    public sealed class RotateBench
    {
        /// <summary>Sítio no pavilhão: entre a linha e os cruzamentos, virado para a linha.</summary>
        public static readonly Vector3 Spot = new Vector3(-2.2f, 0, -13.2f);
        const float Facing = 180;
        const float S = PartItem.Scale;
        /// <summary>Graus de cada clique, e quanto demora a volta e a recolha do braço.</summary>
        public const float Quarter = 90, Seconds = 1.1f, RestSeconds = 0.4f;
        /// <summary>A que distância do rato uma seta ainda conta, em píxeis de um ecrã com 900 de altura.</summary>
        const float Near = 26;
        /// <summary>Fita das setas: meia largura, meia grossura, meia largura da ponta e graus que a ponta ocupa.</summary>
        const float Half = 0.028f, Thin = 0.007f, Head = 0.064f, HeadDeg = 17, From = 21, To = 68, Room = 0.09f;
        /// <summary>Folga entre a peça e os rolos a meio da volta.</summary>
        const float Hop = 0.04f;
        public static readonly string[] Pieces = { "Bloco furado", "Tábua", "Barra", "Varão" };
        static readonly string[] Ways = { "Para a frente", "Girar", "Para o lado" };
        static readonly Color[] Tints = { new Color(0.06f, 0.42f, 1f), new Color(1f, 0.6f, 0.02f), new Color(0.08f, 0.75f, 0.22f) };

        public sealed class Arrow
        {
            public string name;
            /// <summary>Eixo do passo Rodar e sentido: o clique roda sign × 90°.</summary>
            public int axis, sign;
            public Transform t;
            public MeshFilter filter;
            public MeshRenderer skin;
            /// <summary>O meio da fita, do princípio à ponta, no espaço da seta.</summary>
            public readonly List<Vector3> line = new List<Vector3>();
        }

        public readonly Transform t, machine;
        /// <summary>O que é sólido, para as empilhadoras e para quem anda a pé.</summary>
        public readonly List<Transform> solid = new List<Transform>();
        public readonly List<Arrow> arrows = new List<Arrow>();
        readonly CameraRig rig;
        readonly Action changed;
        readonly RobotArm arm;
        readonly ToolStep[] steps = new ToolStep[3];
        readonly ToolVisual[] tools = new ToolVisual[3];
        readonly Transform part, marks, round;
        readonly MeshFilter filter;
        readonly MeshRenderer skin;
        readonly Material[] dull = new Material[3], bright = new Material[3];
        readonly Light lamp;
        readonly PartShape[] raws = new PartShape[Pieces.Length];
        /// <summary>Os cliques feitos, pela ordem: eixo e sentido.</summary>
        readonly List<(int axis, int sign)> done = new List<(int, int)>();
        PartShape before, after;
        int shown, moving = -1;
        float u, resting = RestSeconds;
        Arrow over;
        VisualElement panel;
        Label info, size, list;
        Button back, again;
        readonly List<Button> pieces = new List<Button>();

        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        float near;
        bool turning;

        public bool On { get; private set; }
        public int Piece { get; private set; }
        public PartShape Shape { get; private set; }
        /// <summary>A garra está a rodar a peça.</summary>
        public bool Busy => moving >= 0;
        public int Clicks => done.Count;
        public Transform Part => part;
        public Arrow Over => over;
        /// <summary>Altura da mesa, no mundo.</summary>
        public float Table => machine.position.y + BeltPath.Top;

        public RotateBench(Transform stage, CameraRig rig, Action changed)
        {
            (this.rig, this.changed) = (rig, changed);
            t = new GameObject("Rodar").transform;
            t.SetParent(stage, false);
            t.localPosition = Spot;
            t.localRotation = Quaternion.Euler(0, Facing, 0);
            // O braço do jogo fica em -X: aqui fica atrás, como na Oficina vista de lado.
            machine = new GameObject("Máquina de rodar").transform;
            machine.SetParent(t, false);
            machine.localRotation = Quaternion.Euler(0, 90, 0);

            for (int i = 0; i < 3; i++) steps[i] = new ToolStep { type = ToolType.Rotador, axis = i, angle = Quarter };
            var bp = new MachineBlueprint { name = "Rodar", steps = { steps[1] } };
            solid.Add(MachineModel.Body(bp, machine).transform);
            arm = RobotArm.For(bp, machine);
            for (int i = 0; i < 3; i++)
            {
                tools[i] = new ToolVisual(steps[i], machine, Substance.Madeira);
                tools[i].root.SetActive(i == 1);
            }
            shown = 1;

            var go = new GameObject("Peça");
            part = go.transform;
            part.SetParent(machine, false);
            part.localScale = Vector3.one * S;
            filter = go.AddComponent<MeshFilter>();
            skin = go.AddComponent<MeshRenderer>();

            marks = new GameObject("Setas").transform;
            marks.SetParent(machine, false);
            round = new GameObject("Girar").transform;
            round.SetParent(marks, false);
            // Paradas como as outras, do lado de fora da máquina, que é o de quem vê na vista do início.
            round.localRotation = Quaternion.Euler(0, 90, 0);
            for (int i = 0; i < 3; i++)
            {
                dull[i] = RealControl.Glowing(Tints[i] * 0.9f, null);
                bright[i] = RealControl.Glowing(Color.Lerp(Tints[i], Color.white, 0.3f) * 2.2f, null);
            }
            foreach (var (name, axis, sign) in new[] { ("para a saída", 0, 1), ("para a entrada", 0, -1), ("para o braço", 2, 1), ("para fora", 2, -1), ("para a esquerda", 1, 1), ("para a direita", 1, -1) })
            {
                var o = new GameObject("Seta " + name);
                o.transform.SetParent(axis == 1 ? round : marks, false);
                var a = new Arrow { name = name, axis = axis, sign = sign, t = o.transform, filter = o.AddComponent<MeshFilter>(), skin = o.AddComponent<MeshRenderer>() };
                a.skin.sharedMaterial = dull[axis];
                a.skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                a.skin.receiveShadows = false;
                arrows.Add(a);
            }

            lamp = new GameObject("Luz de rodar").AddComponent<Light>();
            lamp.transform.SetParent(rig.cam.transform, false);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.range, lamp.shadows) = (LightType.Spot, 62, 20, 9, LightShadows.None);
            lamp.color = new Color(1, 0.97f, 0.92f);
            lamp.enabled = false;

            Put(Raw(0));
            arm.Mark();
            tools[shown].Rest(arm, 1);
        }

        // ---------- A peça ----------

        /// <summary>O bloco da fotografia do pedido: 56 × 49 × 40 cm, com um furo grande por cima e um pequeno de lado.</summary>
        static PartShape Block()
        {
            var s = new PartShape(Solid.Box(0.56, 0.40, 0.49, FaceTag.Raw), out _, Substance.Madeira);
            foreach (var hole in new[] { new ToolStep { type = ToolType.Broca, diameter = 0.3f, amount = 0.7f }, new ToolStep { type = ToolType.Broca, tilt = 90, diameter = 0.07f, amount = 0.3f, pos = new Vector3(0.5f, 0.55f, 0.72f) } })
            {
                var r = Processor.Apply(s, hole);
                if (!r.missed && r.main != null) s = r.main;
            }
            return s;
        }

        PartShape Raw(int i) => raws[i] ??= i switch
        {
            1 => PartShape.Raw(RawForm.Tábua),
            2 => PartShape.Raw(RawForm.Barra),
            3 => PartShape.Raw(RawForm.Varão),
            _ => Block()
        };

        /// <summary>Pousa a peça na mesa com esta forma, e põe as setas à medida dela.</summary>
        void Put(PartShape s)
        {
            Shape = s;
            filter.sharedMesh = s.Mesh;
            skin.sharedMaterials = Mats.ForShape(s);
            part.localPosition = ToolVisual.Center(s);
            part.localRotation = Quaternion.identity;
            Fit();
            Write();
        }

        /// <summary>Troca a peça por outra das do painel, inteira.</summary>
        public void Choose(int i)
        {
            if (Busy) return;
            Piece = i;
            done.Clear();
            Put(Raw(i));
        }

        public void Reset() => Choose(Piece);

        // ---------- As setas ----------

        /// <summary>Faz as seis setas à volta da peça como está agora.</summary>
        void Fit()
        {
            Vector3 e = Shape.size * 0.5f * S, c = ToolVisual.Center(Shape);
            marks.localPosition = c;
            // As de girar ficam a meio da peça, mas nunca metidas nos rolos.
            round.localPosition = Vector3.up * Mathf.Max(0, BeltPath.Top + Head + 0.02f - c.y);
            foreach (var a in arrows)
            {
                Vector3 axis = a.axis == 0 ? Vector3.right : a.axis == 1 ? Vector3.up : Vector3.forward;
                // De onde se contam os graus: de cima nas que tombam, do lado de fora da máquina nas que giram.
                Vector3 zero = a.axis == 1 ? Vector3.forward : Vector3.up;
                float r = Room + (a.axis == 0 ? Mathf.Sqrt(e.y * e.y + e.z * e.z) : a.axis == 1 ? Mathf.Sqrt(e.x * e.x + e.z * e.z) : Mathf.Sqrt(e.x * e.x + e.y * e.y));
                r = Mathf.Max(r, 0.2f);
                if (a.filter.sharedMesh) UnityEngine.Object.Destroy(a.filter.sharedMesh);
                a.filter.sharedMesh = Band(axis, zero, r, a.sign * From, a.sign * (a.axis == 1 ? To - 6 : To), a.line);
            }
            Light(null);
        }

        /// <summary>Uma fita em arco à volta de um eixo, com ponta de seta no fim. Os graus crescem no sentido em que a peça roda.</summary>
        static Mesh Band(Vector3 axis, Vector3 zero, float r, float from, float to, List<Vector3> line)
        {
            Vector3 side = Vector3.Cross(axis, zero);
            float way = Mathf.Sign(to - from), neck = to - way * HeadDeg;
            var vs = new List<Vector3>();
            var ns = new List<Vector3>();
            var ts = new List<int>();
            Vector3 Out(float deg) => zero * Mathf.Cos(deg * Mathf.Deg2Rad) + side * Mathf.Sin(deg * Mathf.Deg2Rad);
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), n) < 0) (b, d) = (d, b);
                int i = vs.Count;
                vs.Add(a); vs.Add(b); vs.Add(c); vs.Add(d);
                for (int k = 0; k < 4; k++) ns.Add(n);
                ts.Add(i); ts.Add(i + 1); ts.Add(i + 2); ts.Add(i); ts.Add(i + 2); ts.Add(i + 3);
            }
            void Cap(float deg, float w)
            {
                Vector3 n = Out(deg), p = n * r;
                Quad(p - axis * w - n * Thin, p + axis * w - n * Thin, p + axis * w + n * Thin, p - axis * w + n * Thin, Vector3.Cross(n, axis) * way);
            }
            void Piece(float a, float b, float wa, float wb)
            {
                Vector3 na = Out(a), nb = Out(b), pa = na * r, pb = nb * r, mid = (na + nb).normalized;
                Quad(pa + na * Thin - axis * wa, pa + na * Thin + axis * wa, pb + nb * Thin + axis * wb, pb + nb * Thin - axis * wb, mid);
                Quad(pa - na * Thin - axis * wa, pa - na * Thin + axis * wa, pb - nb * Thin + axis * wb, pb - nb * Thin - axis * wb, -mid);
                Quad(pa + axis * wa - na * Thin, pa + axis * wa + na * Thin, pb + axis * wb + nb * Thin, pb + axis * wb - nb * Thin, axis);
                Quad(pa - axis * wa - na * Thin, pa - axis * wa + na * Thin, pb - axis * wb + nb * Thin, pb - axis * wb - nb * Thin, -axis);
            }
            line.Clear();
            int n1 = Mathf.CeilToInt(Mathf.Abs(neck - from) / 5), n2 = 4;
            Cap(from, Half);
            for (int i = 0; i < n1; i++)
            {
                float a = Mathf.Lerp(from, neck, i / (float)n1), b = Mathf.Lerp(from, neck, (i + 1f) / n1);
                Piece(a, b, Half, Half);
                line.Add(Out(a) * r);
            }
            Cap(neck, Head);
            for (int i = 0; i < n2; i++)
            {
                float a = Mathf.Lerp(neck, to, i / (float)n2), b = Mathf.Lerp(neck, to, (i + 1f) / n2);
                Piece(a, b, Head * (1 - i / (float)n2), Head * (1 - (i + 1f) / n2));
                line.Add(Out(a) * r);
            }
            line.Add(Out(to) * r);
            var m = new Mesh { name = "Seta" };
            m.SetVertices(vs);
            m.SetNormals(ns);
            m.SetTriangles(ts, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A seta que está debaixo deste ponto do ecrã, ou nenhuma. Enquanto a garra trabalha não há setas.</summary>
        public Arrow Pick(Vector2 screen)
        {
            if (Busy) return null;
            float best = Near * Screen.height / 900f;
            Arrow hit = null;
            foreach (var a in arrows)
                foreach (var p in a.line)
                {
                    Vector3 s = rig.cam.WorldToScreenPoint(a.t.TransformPoint(p));
                    if (s.z <= 0) continue;
                    float d = Vector2.Distance(s, screen);
                    if (d < best) (best, hit) = (d, a);
                }
            return hit;
        }

        /// <summary>Onde uma seta está no ecrã: o meio da fita.</summary>
        public Vector2 Screen2(Arrow a) => rig.cam.WorldToScreenPoint(a.t.TransformPoint(a.line[a.line.Count / 2]));

        /// <summary>Acende a seta que tem o rato em cima.</summary>
        void Light(Arrow a)
        {
            over = a;
            foreach (var x in arrows)
            {
                x.skin.sharedMaterial = (x == a ? bright : dull)[x.axis];
                x.t.localScale = Vector3.one * (x == a ? 1.06f : 1);
            }
            if (info != null) info.text = a == null ? "Clica numa seta para rodar a peça." : $"{Ways[a.axis]}, {(a.sign < 0 ? "−" : "")}{Quarter:0}°: {a.name}.";
        }

        /// <summary>Um clique no ecrã: roda se acertou numa seta.</summary>
        public bool Click(Vector2 screen)
        {
            var a = Pick(screen);
            return a != null && Turn(a.axis, a.sign, true);
        }

        // ---------- Rodar ----------

        /// <summary>Começa um quarto de volta. A garra do jogo agarra, levanta, roda e pousa.</summary>
        public bool Turn(int axis, int sign, bool keep)
        {
            if (Busy) return false;
            steps[axis].angle = sign * Quarter;
            before = Shape;
            after = Processor.Apply(before, steps[axis]).main;
            if (keep) done.Add((axis, sign));
            tools[shown].root.SetActive(false);
            tools[shown = axis].root.SetActive(true);
            arm.Mark();
            (moving, u) = (axis, 0);
            marks.gameObject.SetActive(false);
            Light(null);
            Move();
            Write();
            return true;
        }

        /// <summary>Desfaz o último clique, rodando ao contrário.</summary>
        public bool Undo()
        {
            if (Busy || done.Count == 0) return false;
            var (axis, sign) = done[done.Count - 1];
            done.RemoveAt(done.Count - 1);
            return Turn(axis, -sign, false);
        }

        void Move()
        {
            float at = Mathf.Min(1, u);
            var held = before;
            tools[moving].DeformPart(null, before, at, out var p, out var q);
            if (moving != 1)
            {
                // A garra do jogo conta a altura pela peça de antes, e ao tombar a peça entrava na mesa ou ficava no ar. Aqui
                // pede-se à garra a altura de uma caixa com a mesma base e a altura que falta: o ponto mais baixo da peça
                // inclinada fica sempre acima dos rolos, e no fim da volta ela está pousada com a altura nova.
                Vector3 size = before.size;
                float room = (size.magnitude - size.y) * 0.5f * S;
                float up = room > 1e-5f ? Mathf.Clamp01((p.y - ToolVisual.Center(before).y) / room) : 0;
                float turn = Quaternion.Angle(Quaternion.identity, q) * Mathf.Deg2Rad, flat = moving == 0 ? size.z : size.x;
                float need = (size.y * Mathf.Abs(Mathf.Cos(turn)) + flat * Mathf.Abs(Mathf.Sin(turn))) * 0.5f * S + Hop * up;
                float High(float y) => y * 0.5f * S + (Mathf.Sqrt(size.x * size.x + y * y + size.z * size.z) - y) * 0.5f * S * up;
                float lo = 0.01f, hi = 4;
                for (int i = 0; i < 24; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (High(mid) < need) lo = mid; else hi = mid;
                }
                held = new PartShape(Solid.Box(size.x, hi, size.z, FaceTag.Raw), out _, before.substance);
                tools[moving].DeformPart(null, held, at, out p, out _);
            }
            tools[moving].Pose(held, at, arm);
            part.localPosition = p;
            part.localRotation = q;
        }

        /// <summary>O ponto mais baixo da peça como está agora, no mundo. Para os ensaios.</summary>
        public float Lowest()
        {
            float low = float.MaxValue;
            foreach (var v in filter.sharedMesh.vertices) low = Mathf.Min(low, part.TransformPoint(v).y);
            return low;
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
            Look(true);
            changed();
        }

        public void Leave()
        {
            if (!On) return;
            On = lamp.enabled = false;
            rig.cam.nearClipPlane = near;
            changed();
        }

        /// <summary>A vista do pedido: a máquina de lado, com o braço atrás.</summary>
        public void Look(bool cut = false)
        {
            want = new Eye { pivot = machine.TransformPoint(new Vector3(0, BeltPath.Top + 0.2f, 0)), dist = 2.5f, yaw = Facing + 24, pitch = 24 };
            if (cut) now = want;
            Aim();
        }

        /// <summary>Para os ensaios: ver de outro lado, já. O ângulo conta-se a partir da vista do pedido.</summary>
        public void Peek(float yaw, float pitch, float dist)
        {
            Look(true);
            want.yaw = now.yaw = Facing + yaw;
            (want.pitch, now.pitch, want.dist, now.dist) = (pitch, pitch, dist, dist);
            Aim();
        }

        void Aim()
        {
            lamp.intensity = 0.85f * now.dist * now.dist;
            lamp.transform.localPosition = new Vector3(-0.35f, 0.3f, 0) * now.dist;
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0.35f, -0.3f, 1));
            rig.ShowFrom(now.pivot, now.dist, now.yaw, now.pitch);
        }

        // ---------- A cada instante ----------

        public void Tick(float dt, bool blocked, bool deaf)
        {
            if (Busy)
            {
                u += dt / Seconds;
                Move();
                if (u >= 1)
                {
                    moving = -1;
                    arm.Mark();
                    resting = 0;
                    marks.gameObject.SetActive(true);
                    Put(after);
                }
            }
            else if (resting < RestSeconds)
            {
                resting += dt;
                tools[shown].Rest(arm, Mathf.SmoothStep(0, 1, resting / RestSeconds));
            }
            if (!On) return;
            var mouse = deaf ? null : Mouse.current;
            if (mouse != null)
            {
                var hit = blocked || turning ? null : Pick(mouse.position.ReadValue());
                if (hit != over) Light(hit);
                if (mouse.leftButton.wasPressedThisFrame && !blocked)
                {
                    if (hit != null) Turn(hit.axis, hit.sign, true);
                    else turning = true;
                }
                if (mouse.rightButton.wasPressedThisFrame && !blocked) turning = true;
                if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) turning = false;
                else if (turning)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    want.yaw += d.x * 0.25f;
                    want.pitch = Mathf.Clamp(want.pitch - d.y * 0.2f, -5, 80);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 20) wheel /= 120;
                if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.8f, 6);
            }
            float k = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, k);
            now.dist = Mathf.Lerp(now.dist, want.dist, k);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, k);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, k);
            Aim();
        }

        // ---------- Interface ----------

        /// <summary>Os cliques como passos Rodar do jogo: os seguidos no mesmo eixo somam-se, e os que se anulam saem.</summary>
        public List<(int axis, int angle)> Steps()
        {
            var l = new List<(int axis, int angle)>();
            foreach (var (axis, sign) in done)
            {
                if (l.Count > 0 && l[l.Count - 1].axis == axis)
                {
                    int sum = (int)Mathf.Repeat(l[l.Count - 1].angle + sign * Quarter + 179, 360) - 179;
                    if (sum == 0) l.RemoveAt(l.Count - 1); else l[l.Count - 1] = (axis, sum);
                }
                else l.Add((axis, sign * (int)Quarter));
            }
            return l;
        }

        void Write()
        {
            if (info == null) return;
            // Vista do pedido: a largura é ao comprido da linha, o fundo é para o lado do braço.
            size.text = $"Largura {Measures.Cm(Shape.size.z)} · Fundo {Measures.Cm(Shape.size.x)} · Altura {Measures.Cm(Shape.size.y)}";
            var l = Steps();
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < l.Count; i++) text.Append($"{i + 1}. {Ways[l[i].axis]} {(l[i].angle < 0 ? "−" : "")}{Mathf.Abs(l[i].angle)}°\n");
            list.text = l.Count == 0 ? (done.Count == 0 ? "Ainda não rodaste a peça." : "A peça voltou a estar como chegou.") : text.ToString().TrimEnd();
            back.SetEnabled(done.Count > 0 && !Busy);
            again.SetEnabled(done.Count > 0 && !Busy);
            for (int i = 0; i < pieces.Count; i++)
            {
                pieces[i].EnableInClassList("on", i == Piece);
                pieces[i].SetEnabled(!Busy);
            }
        }

        public void BuildUi(VisualElement ui, Action leave)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Rodar peças", "title"));
            panel.Add(Ui.Text("Cada clique numa seta roda a peça um quarto de volta para esse lado.", "muted", "wrap"));
            info = Ui.Text("", "wrap");
            info.style.marginTop = 6;
            panel.Add(info);
            panel.Add(Ui.Text("Peça", "section"));
            VisualElement row = null;
            for (int i = 0; i < Pieces.Length; i++)
            {
                int n = i;
                if (i % 2 == 0) panel.Add(row = Ui.Box("row", "segment", "tight"));
                var b = Ui.Button(Pieces[i], () => Choose(n), "small");
                pieces.Add(b);
                row.Add(b);
            }
            size = Ui.Text("", "muted", "wrap");
            size.style.marginTop = 6;
            panel.Add(size);
            panel.Add(Ui.Text("Passos que ficavam na máquina", "section"));
            list = Ui.Text("", "wrap");
            panel.Add(list);
            panel.Add(row = Ui.Box("row", "segment", "tight"));
            row.Add(back = Ui.Button("Desfazer", () => Undo(), "small"));
            row.Add(again = Ui.Button("Recomeçar", Reset, "small"));
            var help = Ui.Text("Arrastar fora das setas roda a vista. A roda aproxima.", "muted", "wrap");
            help.style.marginTop = 8;
            panel.Add(help);
            row = Ui.Box("row", "segment", "tight");
            row.style.marginTop = 8;
            row.Add(Ui.Button("Vista do início", () => Look(), "small"));
            row.Add(Ui.Button("Voltar ao mapa", leave, "small"));
            panel.Add(row);
            ui.Add(panel);
            Light(null);
            Write();
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
