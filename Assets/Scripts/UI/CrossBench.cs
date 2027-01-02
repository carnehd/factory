using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Cruzar tapetes na zona de testes: três cruzamentos de duas linhas, cada uma com peças a andar.
    /// <list type="bullet">
    /// <item>Ponte: a B passa por cima da A e nenhuma das duas para.</item>
    /// <item>Com vez: rolos para a A e tiras que sobem para a B, com uma cancela em cada linha.</item>
    /// <item>Prato: uma mesa que roda para a linha que tem a vez.</item>
    /// </list>
    /// Nas duas últimas passa uma peça de cada vez; o painel diz quantas peças por minuto passa cada linha.
    /// </summary>
    public sealed class CrossBench
    {
        public enum View { Ponte, Vez, Prato }
        static readonly string[] Names = { "Ponte", "Com vez", "Prato" };
        static readonly Vector3[] Spots = { new Vector3(-6.4f, 0, -8.2f), new Vector3(-6.2f, 0, -15f), new Vector3(16f, 0, -15f) };
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        const float T = BeltPath.Top, Speed = 0.5f, Half = RealCross.PartLong / 2, Gap = RealCross.PartLong + 0.12f;
        /// <summary>Da linha ao meio do cruzamento, e onde fica a cancela antes dele.</summary>
        const float Mid = 2.5f, GateAt = Mid - 0.62f, StopAt = GateAt - 0.03f - Half;
        /// <summary>Tempo entre peças em cada linha, e distância entre taliscas na ponte.</summary>
        const float Every = 2.4f, Pitch = 0.6f;

        sealed class Part { public Transform t; public float s; }

        /// <summary>Uma linha: o caminho, as peças, quantas saíram e quando sai a próxima.</summary>
        sealed class Lane
        {
            public Vector3[] p;
            public float[] at;
            public float L, next;
            public int done;
            public readonly List<Part> parts = new List<Part>();

            public Lane(Vector3[] p)
            {
                this.p = p;
                at = new float[p.Length];
                for (int i = 1; i < p.Length; i++) at[i] = at[i - 1] + Vector3.Distance(p[i - 1], p[i]);
                L = at[p.Length - 1];
            }

            public void Place(float s, out Vector3 pos, out Vector3 dir)
            {
                int i = 0;
                while (i < p.Length - 2 && s > at[i + 1]) i++;
                dir = (p[i + 1] - p[i]).normalized;
                pos = p[i] + dir * (s - at[i]);
            }

            /// <summary>A primeira peça que ainda não passou a cancela, se já lá chegou.</summary>
            public Part Waiting()
            {
                Part w = null;
                foreach (var q in parts) if (q.s <= StopAt + 1e-4f && (w == null || q.s > w.s)) w = q;
                return w != null && w.s >= StopAt - 0.01f ? w : null;
            }
        }

        /// <summary>Um cruzamento: as duas linhas, os tapetes e o que mexe.</summary>
        sealed class Cross
        {
            public View kind;
            public Transform t;
            public Lane[] lanes;
            public readonly List<RealBelt> belts = new List<RealBelt>();
            /// <summary>Quem está a passar, de que linha, e a última linha que passou.</summary>
            public Part who;
            public int whose = -1, last = 1;
            /// <summary>Taliscas da ponte e o avanço delas.</summary>
            public readonly List<Transform> cleats = new List<Transform>();
            public float phase;
            public int cleatsSeen;
            /// <summary>Rolos e tiras do cruzamento com vez; prato.</summary>
            public readonly List<Transform> rollers = new List<Transform>();
            public Transform lifter, top;
            public float lift = RealCross.StripDown, angle;
            /// <summary>Cancelas: braço, luz verde e vermelha, e quanto estão abertas (0 a 1).</summary>
            public readonly Transform[] arms = new Transform[2], greens = new Transform[2], reds = new Transform[2];
            public readonly float[] open = new float[2];
            public bool Ready => who != null && open[whose] > 0.97f && (kind != View.Prato || Mathf.Abs(Mathf.DeltaAngle(angle, whose == 0 ? 90 : 0)) < 0.5f)
                && (kind != View.Vez || Mathf.Abs(lift - (whose == 1 ? RealCross.StripUp : RealCross.StripDown)) < 1e-4f);
        }

        public readonly Transform t;
        public readonly List<Transform> solid = new List<Transform>();
        readonly Cross[] crosses = new Cross[3];
        readonly Transform partShape;
        readonly List<Transform> spare = new List<Transform>();
        readonly System.Random dice = new System.Random(7);
        float clock;

        readonly CameraRig rig;
        readonly Action changed;
        readonly Light lamp;
        VisualElement panel;
        Label info;
        readonly List<Button> views = new List<Button>();

        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        float near;
        bool turning;

        public bool On { get; private set; }
        public View Now { get; private set; }
        public int Triangles { get; private set; }
        /// <summary>Para os ensaios: peças de linhas diferentes que estiveram ao mesmo tempo no cruzamento.</summary>
        public int Clashes { get; private set; }
        /// <summary>Para os ensaios: a peça mais baixa que passou por cima da A na ponte, e a mais alta da A.</summary>
        public float LowestOver { get; private set; } = 9;

        public CrossBench(Transform stage, CameraRig rig, Action changed)
        {
            (this.rig, this.changed) = (rig, changed);
            t = new GameObject("Cruzar").transform;
            t.SetParent(stage, false);

            var shape = new Link("Peça", t);
            RealCross.Part(shape);
            shape.Show();
            partShape = shape.t;
            partShape.gameObject.SetActive(false);

            for (int i = 0; i < 3; i++)
            {
                var c = crosses[i] = new Cross { kind = (View)i };
                c.t = new GameObject(Names[i]).transform;
                c.t.SetParent(t, false);
                c.t.localPosition = Spots[i];
                solid.Add(c.t);
                var a = new Lane(new[] { new Vector3(-Mid, T, 0), new Vector3(Mid, T, 0) });
                var b = new Lane(c.kind == View.Ponte ? RealCross.BridgePath : new[] { new Vector3(0, T, -Mid), new Vector3(0, T, Mid) });
                c.lanes = new[] { a, b };
                a.next = 0.3f;
                b.next = 1.1f;
                if (c.kind == View.Ponte) Bridge(c);
                else Crossing(c);
            }
            Reset();

            lamp = new GameObject("Luz do cruzar").AddComponent<Light>();
            lamp.transform.SetParent(rig.cam.transform, false);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.range, lamp.shadows) = (LightType.Spot, 62, 20, 18, LightShadows.None);
            lamp.color = new Color(1, 0.97f, 0.92f);
            lamp.enabled = false;
        }

        static Vector2Int[] Cells(int from, int to, bool alongX)
        {
            var l = new List<Vector2Int>();
            for (int i = from; i <= to; i++) l.Add(alongX ? new Vector2Int(i, 0) : new Vector2Int(0, i));
            return l.ToArray();
        }

        void Bridge(Cross c)
        {
            c.belts.Add(new RealBelt(Cells(-2, 2, true), c.t));
            var k = new Link("Ponte", c.t);
            RealCross.Bridge(k);
            Triangles += k.Show();
            var cleat = new Link("Talisca", c.t);
            RealCross.Cleat(cleat);
            Triangles += cleat.Show() * Mathf.CeilToInt(c.lanes[1].L / Pitch);
            c.cleats.Add(cleat.t);
            for (int i = 1; i < Mathf.CeilToInt(c.lanes[1].L / Pitch); i++) c.cleats.Add(UnityEngine.Object.Instantiate(cleat.t, c.t, false));
            foreach (var b in c.belts) Triangles += b.Triangles;
        }

        void Crossing(Cross c)
        {
            bool open = c.kind == View.Vez;
            c.belts.Add(new RealBelt(Cells(-2, -1, true), c.t, false, open));
            c.belts.Add(new RealBelt(Cells(1, 2, true), c.t, open, false));
            c.belts.Add(new RealBelt(Cells(-2, -1, false), c.t, false, open));
            c.belts.Add(new RealBelt(Cells(1, 2, false), c.t, open, false));
            foreach (var b in c.belts) Triangles += b.Triangles;
            if (c.kind == View.Vez)
            {
                var k = new Link("Transferidor", c.t);
                RealCross.Transfer(k);
                Triangles += k.Show();
                var roller = new Link("Rolo", c.t);
                RealCross.Roller(roller);
                Triangles += roller.Show() * RealCross.Rollers.Length;
                foreach (float x in RealCross.Rollers)
                {
                    var r = x == RealCross.Rollers[0] ? roller.t : UnityEngine.Object.Instantiate(roller.t, c.t, false);
                    r.localPosition = new Vector3(x, T - 0.024f, 0);
                    c.rollers.Add(r);
                }
                var lifter = new Link("Tiras", c.t);
                RealCross.Lifter(lifter);
                Triangles += lifter.Show();
                c.lifter = lifter.t;
            }
            else
            {
                var k = new Link("Base do prato", c.t);
                RealCross.TurnBase(k);
                Triangles += k.Show();
                var top = new Link("Prato", c.t);
                RealCross.TurnTop(top);
                Triangles += top.Show();
                c.top = top.t;
            }
            // Cancelas: a da A do lado de +Z dela, a da B do lado de -X; a luz olha para as peças que chegam e o braço fechado atravessa o tapete.
            for (int l = 0; l < 2; l++)
            {
                var post = new Link("Cancela", c.t);
                var arm = new Link("Braço", post.t);
                var green = new Link("Luz verde", post.t);
                var red = new Link("Luz vermelha", post.t);
                RealCross.Gate(post, arm, green, red);
                foreach (var x in new[] { post, arm, green, red }) Triangles += x.Show();
                if (l == 0)
                {
                    post.t.localPosition = new Vector3(GateAt - Mid, 0, 0.56f);
                    post.t.localRotation = Quaternion.Euler(0, -90, 0);
                }
                else
                {
                    post.t.localPosition = new Vector3(-0.56f, 0, GateAt - Mid);
                    post.t.localRotation = Quaternion.Euler(0, 180, 0);
                }
                arm.t.localPosition = new Vector3(0, T + 0.08f, 0.06f);
                (c.arms[l], c.greens[l], c.reds[l]) = (arm.t, green.t, red.t);
            }
        }

        // ---------- Trabalho ----------

        /// <summary>Volta tudo ao princípio: sem peças, cancelas fechadas.</summary>
        public void Reset()
        {
            clock = 0;
            Clashes = 0;
            LowestOver = 9;
            foreach (var c in crosses)
            {
                foreach (var l in c.lanes)
                {
                    foreach (var q in l.parts) Free(q.t);
                    l.parts.Clear();
                    l.done = 0;
                }
                c.lanes[0].next = 0.3f;
                c.lanes[1].next = 1.1f;
                (c.who, c.whose, c.phase, c.cleatsSeen) = (null, -1, 0, 0);
                c.angle = 0;
                c.lift = RealCross.StripDown;
                c.open[0] = c.open[1] = 0;
            }
            Run(0);
        }

        Transform Take()
        {
            Transform p;
            if (spare.Count > 0) { p = spare[spare.Count - 1]; spare.RemoveAt(spare.Count - 1); }
            else p = UnityEngine.Object.Instantiate(partShape, t, false);
            p.gameObject.SetActive(true);
            return p;
        }

        void Free(Transform p)
        {
            p.gameObject.SetActive(false);
            spare.Add(p);
        }

        float Jitter() => (float)dice.NextDouble() * 0.6f - 0.3f;

        /// <summary>Anda o trabalho dt segundos.</summary>
        public void Run(float dt)
        {
            clock += dt;
            foreach (var c in crosses)
            {
                if (c.kind == View.Ponte) Over(c, dt);
                else Turn(c, dt);
                for (int l = 0; l < 2; l++) Advance(c, l, dt);
                Pose(c);
                foreach (var b in c.belts) b.Move(Speed * dt);
            }
            if (info != null) Write();
        }

        /// <summary>Ponte: as taliscas andam com a tela, e cada peça da B sai encostada à frente de uma delas.</summary>
        void Over(Cross c, float dt)
        {
            var b = c.lanes[1];
            c.phase += Speed * dt;
            int seen = Mathf.FloorToInt(c.phase / Pitch);
            if (seen > c.cleatsSeen)
            {
                c.cleatsSeen = seen;
                if (clock >= b.next) { b.parts.Add(new Part { t = Take(), s = c.phase - seen * Pitch + Half + 0.012f }); b.next = clock + Every - 0.2f; }
            }
            for (int i = 0; i < c.cleats.Count; i++)
            {
                float s = Mathf.Repeat(c.phase + i * Pitch, c.cleats.Count * Pitch);
                var ct = c.cleats[i];
                bool on = s < b.L;
                if (ct.gameObject.activeSelf != on) ct.gameObject.SetActive(on);
                if (!on) continue;
                b.Place(s, out var p, out var d);
                ct.localPosition = p;
                ct.localRotation = Quaternion.LookRotation(d, RealCross.Up(d));
            }
        }

        /// <summary>Com vez e prato: dá a vez a uma linha quando o cruzamento fica livre, e põe tudo na posição para ela.</summary>
        void Turn(Cross c, float dt)
        {
            if (c.who != null && (c.who.s - Half > Mid + 0.5f || !c.lanes[c.whose].parts.Contains(c.who))) { c.last = c.whose; (c.who, c.whose) = (null, -1); }
            if (c.who == null)
            {
                Part a = c.lanes[0].Waiting(), b = c.lanes[1].Waiting();
                int pick = a != null && b != null ? 1 - c.last : a != null ? 0 : b != null ? 1 : -1;
                if (pick >= 0) (c.who, c.whose) = (pick == 0 ? a : b, pick);
            }
            int want = c.whose;
            if (c.kind == View.Vez && want >= 0) c.lift = Mathf.MoveTowards(c.lift, want == 1 ? RealCross.StripUp : RealCross.StripDown, 0.07f * dt);
            if (c.kind == View.Prato && want >= 0) c.angle = Mathf.MoveTowardsAngle(c.angle, want == 0 ? 90 : 0, 75 * dt);
            bool placed = c.kind == View.Vez ? want >= 0 && Mathf.Abs(c.lift - (want == 1 ? RealCross.StripUp : RealCross.StripDown)) < 1e-4f
                : want >= 0 && Mathf.Abs(Mathf.DeltaAngle(c.angle, want == 0 ? 90 : 0)) < 0.5f;
            for (int l = 0; l < 2; l++)
            {
                // A cancela abre quando está tudo pronto para essa linha, e fecha mal a peça a passa.
                bool go = l == want && placed && c.who.s - Half < GateAt + 0.05f;
                c.open[l] = Mathf.MoveTowards(c.open[l], go ? 1 : 0, dt / 0.45f);
            }
        }

        /// <summary>Anda as peças de uma linha: cada uma não passa a da frente, nem a cancela sem ter a vez.</summary>
        void Advance(Cross c, int l, float dt)
        {
            var lane = c.lanes[l];
            lane.parts.Sort((p, q) => q.s.CompareTo(p.s));
            float ahead = float.MaxValue;
            for (int i = 0; i < lane.parts.Count; i++)
            {
                var q = lane.parts[i];
                float most = Mathf.Min(lane.L + Half + 0.05f, ahead - Gap);
                if (c.kind != View.Ponte && q.s <= StopAt + 1e-4f && !(c.who == q && c.Ready)) most = Mathf.Min(most, StopAt);
                if (c.kind == View.Ponte && l == 1) most = float.MaxValue;
                q.s = Mathf.Max(q.s, Mathf.Min(q.s + Speed * dt, most));
                ahead = q.s;
            }
            for (int i = lane.parts.Count - 1; i >= 0; i--)
                if (lane.parts[i].s - Half > lane.L) { Free(lane.parts[i].t); lane.parts.RemoveAt(i); lane.done++; }
            // Uma peça nova quando chega a hora e há espaço no princípio.
            if (c.kind == View.Ponte && l == 1) return;
            float first = float.MaxValue;
            foreach (var q in lane.parts) first = Mathf.Min(first, q.s);
            if (clock >= lane.next && first > Half + Gap)
            {
                lane.parts.Add(new Part { t = Take(), s = Half + 0.02f });
                lane.next = clock + Every + Jitter();
            }
        }

        void Pose(Cross c)
        {
            for (int l = 0; l < 2; l++)
                foreach (var q in c.lanes[l].parts)
                {
                    c.lanes[l].Place(q.s, out var p, out var d);
                    var n = RealCross.Up(d);
                    // Nas tiras da B a peça sobe com elas.
                    if (c.kind == View.Vez && l == 1 && Mathf.Abs(q.s - Mid) < 0.5f) p += n * Mathf.Max(0, c.lift);
                    q.t.position = c.t.TransformPoint(p);
                    q.t.rotation = c.t.rotation * Quaternion.LookRotation(d, n);
                    if (c.kind == View.Ponte && l == 1 && Mathf.Abs(p.z) < 0.5f) LowestOver = Mathf.Min(LowestOver, p.y - T - RealCross.PartHigh);
                }
            // Duas peças de linhas diferentes dentro da célula do cruzamento ao mesmo tempo é um choque.
            if (c.kind != View.Ponte)
            {
                bool a = false, b = false;
                foreach (var q in c.lanes[0].parts) a |= Mathf.Abs(q.s - Mid) < 0.5f + Half - 0.02f;
                foreach (var q in c.lanes[1].parts) b |= Mathf.Abs(q.s - Mid) < 0.5f + Half - 0.02f;
                if (a && b) Clashes++;
            }
            if (c.lifter) c.lifter.localPosition = Y * (T + c.lift);
            if (c.top) c.top.localRotation = Quaternion.Euler(0, c.angle, 0);
            if (c.kind == View.Vez && c.whose == 0 && c.Ready)
                foreach (var r in c.rollers) r.localRotation *= Quaternion.Euler(0, 0, -Speed * Time.deltaTime / 0.024f * Mathf.Rad2Deg);
            for (int l = 0; l < 2; l++)
            {
                if (!c.arms[l]) continue;
                c.arms[l].localRotation = Quaternion.Euler(0, 0, -88 * Mathf.SmoothStep(0, 1, c.open[l]));
                c.greens[l].gameObject.SetActive(c.open[l] > 0.97f);
                c.reds[l].gameObject.SetActive(c.open[l] <= 0.97f);
            }
        }

        /// <summary>Peças por minuto que saíram de uma linha.</summary>
        public float Rate(View v, int lane) => clock < 1 ? 0 : crosses[(int)v].lanes[lane].done / clock * 60;
        public float Clock => clock;

        // ---------- Entrar, sair e ver ----------

        public void Enter()
        {
            if (!On)
            {
                near = rig.cam.nearClipPlane;
                rig.cam.nearClipPlane = 0.02f;
            }
            On = lamp.enabled = true;
            Look(View.Ponte, true);
            changed();
        }

        public void Leave()
        {
            if (!On) return;
            On = lamp.enabled = false;
            rig.cam.nearClipPlane = near;
            changed();
        }

        Eye Wanted(View v) => new Eye
        {
            pivot = t.TransformPoint(Spots[(int)v] + Y * (v == View.Ponte ? 0.8f : 0.5f)),
            dist = v == View.Ponte ? 8.5f : 6.5f, yaw = 225, pitch = v == View.Ponte ? 24 : 32,
        };

        public void Look(View v, bool cut = false)
        {
            Now = v;
            want = Wanted(v);
            if (cut) now = want;
            for (int i = 0; i < views.Count; i++) views[i].EnableInClassList("on", i == (int)v);
            Aim();
        }

        public void Peek(Vector3 pivot, float dist, float yaw, float pitch)
        {
            want = now = new Eye { pivot = pivot, dist = dist, yaw = yaw, pitch = pitch };
            Aim();
        }

        /// <summary>Para os ensaios: o meio de um cruzamento, no mundo.</summary>
        public Vector3 Center(View v) => t.TransformPoint(Spots[(int)v]);

        void Aim()
        {
            Vector3 aside = Quaternion.Euler(0, now.yaw, 0) * Vector3.right * (now.dist * 0.1f);
            lamp.intensity = 0.6f * now.dist * now.dist;
            lamp.transform.localPosition = new Vector3(-0.35f, 0.3f, 0) * now.dist;
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0.35f, -0.3f, 1));
            rig.ShowFrom(now.pivot + aside, now.dist, now.yaw, now.pitch);
        }

        // ---------- A cada instante ----------

        public void Tick(float dt, bool blocked, bool deaf)
        {
            if (!On) return;
            Run(dt);
            var mouse = deaf ? null : Mouse.current;
            if (mouse != null)
            {
                if ((mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && !blocked) turning = true;
                if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) turning = false;
                else if (turning)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    want.yaw += d.x * 0.25f;
                    want.pitch = Mathf.Clamp(want.pitch - d.y * 0.2f, -12, 85);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 20) wheel /= 120;
                if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.3f, 20);
            }
            float a = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, a);
            now.dist = Mathf.Lerp(now.dist, want.dist, a);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, a);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, a);
            Aim();
        }

        // ---------- Interface ----------

        public static string Size(View v) => v == View.Ponte ? $"5 × {RealCross.BridgeEnd * 2:0} células" : "5 × 5 células";

        void Write()
        {
            var lines = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                var v = (View)i;
                string extra = v == View.Ponte ? $"a B passa {RealCross.Clearance * 100:0} cm por cima da A, nenhuma para" : "uma peça de cada vez";
                lines.Add($"{Names[i]}: A {Rate(v, 0):0} e B {Rate(v, 1):0} peças por minuto; {Size(v)}; {extra}.");
            }
            lines.Add($"Cada linha manda uma peça a cada {Every:0.0} s ({60 / Every:0} por minuto).");
            info.text = string.Join("\n", lines);
        }

        public void BuildUi(VisualElement ui, Action leave)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Cruzar tapetes", "title"));
            panel.Add(Ui.Text("Três maneiras de a linha B atravessar a linha A, com as mesmas peças a chegar às duas.", "muted", "wrap"));
            panel.Add(Ui.Text("Ver", "section"));
            var row = Ui.Box("row", "segment", "tight");
            panel.Add(row);
            foreach (View v in Enum.GetValues(typeof(View)))
            {
                var b = Ui.Button(Names[(int)v], () => Look(v), "small");
                views.Add(b);
                row.Add(b);
            }
            info = Ui.Text("", "muted", "wrap");
            info.style.marginTop = 6;
            panel.Add(info);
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
