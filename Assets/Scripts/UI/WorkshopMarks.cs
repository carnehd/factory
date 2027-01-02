using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using H = Factory.Hud;

namespace Factory
{
    /// <summary>
    /// Ajuda de corte: as formas dos pedidos, em tamanho real, pousadas em cima das faces da peça. Só servem de guia: não cortam nem se guardam
    /// com a máquina. Arrastam-se e rodam-se na face onde estão, e um clique noutra face leva-as para lá.
    /// </summary>
    public sealed partial class Workshop
    {
        /// <summary>Uma forma pousada. O sítio conta-se na peça que entra na máquina, para ficar onde está de um passo para o outro.</summary>
        internal sealed class Pattern
        {
            public string name;
            public PartShape shape;
            public int side, colour;
            /// <summary>O meio do contorno, na face, e para onde a face está virada.</summary>
            public Vector3 at, n;
            public float turn;
            public GameObject go;
            public Transform t;
            public MeshRenderer line;
            public float wide;
            public Contour Shown => Contour.Of(shape)[side];
            public Fit fit;

            public Vector3 Right => Turned(true);
            public Vector3 Up => Turned(false);
            Vector3 Turned(bool right)
            {
                Contour.Axes(n, out var r, out var u);
                return Quaternion.AngleAxis(turn, n) * (right ? r : u);
            }
            /// <summary>Da peça pedida para a peça que entra.</summary>
            public Matrix4x4 Place
            {
                get
                {
                    var o = Shown;
                    var to = Quaternion.LookRotation(n, Up) * Quaternion.Inverse(Quaternion.LookRotation(o.face, o.up));
                    return Matrix4x4.TRS(at - n * (o.deep * 0.5f), to, Vector3.one);
                }
            }
        }

        internal enum Fit { Cabe, Fora, Fundo, Sobre, Tirada }

        static readonly Color[] MarkTints = { new Color(0.1f, 0.8f, 1f), new Color(1f, 0.3f, 0.85f), new Color(1f, 0.85f, 0.1f), new Color(0.45f, 1f, 0.35f), new Color(1f, 0.55f, 0.15f), new Color(0.7f, 0.55f, 1f) };
        static readonly Color MarkBad = new Color(1f, 0.16f, 0.1f);
        const int MostMarks = 6;

        internal List<Pattern> marks = new List<Pattern>();
        /// <summary>As de cada desenho, enquanto o jogo está aberto.</summary>
        readonly Dictionary<string, List<Pattern>> marksOf = new Dictionary<string, List<Pattern>>();
        readonly Dictionary<Color, Material> markInk = new Dictionary<Color, Material>();
        Transform markRoot;
        VisualElement markBox, markPlaced, markTurn;
        ScrollView markList;
        Knob markOpen;
        internal bool markPanel;
        string markKey;
        /// <summary>A que está escolhida, ou -1.</summary>
        internal int marked = -1;
        /// <summary>O rato pegou numa forma, e por onde.</summary>
        bool onMark;
        Vector3 markGrab;
        Vector2? markPress;
        /// <summary>Da peça do passo escolhido para a que entra na máquina.</summary>
        Matrix4x4 markFrom = Matrix4x4.identity;

        /// <summary>Um passo que corta, ou a peça por cortar.</summary>
        internal bool Marking => IsOpen && !Testing && !Sketching && Draft != null && !Draft.IsAssembler && !Draft.IsBooth && !Draft.IsFurnace && !Draft.IsPlastic
            && (Selected < 0 || Selected < chain.Count && Selected < Draft.steps.Count && Draft.steps[Selected] is var s && !s.Marks && s.type is ToolType.Lamina or ToolType.Fresa or ToolType.Broca);
        /// <summary>Com formas pousadas, as duas metades de um corte ficam encostadas, para o contorno bater certo.</summary>
        bool Together => marks.Count > 0 && Marking;

        PartShape MarkInput => Selected >= 0 && Selected < chain.Count ? chain[Selected].input : TestPiece();

        // ---------- Abrir e fechar ----------

        void OpenMarks()
        {
            marks = marksOf.TryGetValue(Draft.id, out var kept) ? kept : new List<Pattern>();
            (marked, markPanel, markKey) = (-1, false, null);
        }

        void CloseMarks()
        {
            foreach (var m in marks) { if (m.go) Object.Destroy(m.go); m.go = null; }
            if (marks.Count > 0) marksOf[Draft.id] = marks; else marksOf.Remove(Draft.id);
            marks = new List<Pattern>();
            onMark = false;
        }

        // ---------- O que se pode pousar ----------

        /// <summary>As peças dos pedidos: o de agora, os que vêm a seguir e os já feitos. Dos que levam várias, cada uma delas.</summary>
        List<(string group, string id, string name, PartShape shape)> Markable()
        {
            var all = new List<(string, string, string, PartShape)>();
            var seen = new HashSet<string>();
            var book = game.orders;
            void Add(string group, Order o)
            {
                if (o == null || !seen.Add(o.title)) return;
                if (o.parts == null) { all.Add((group, o.title, o.title, o.target)); return; }
                for (int i = 0; i < o.parts.Length; i++) if (o.parts[i] != null) all.Add((group, o.title + (o.stages != null ? "p" : "") + i, o.partNames[i], o.parts[i]));
            }
            Add("Pedido de agora", book.Current);
            if (book.Current.project != null) foreach (var o in book.projectParts) Add("Pedido de agora", o);
            foreach (var o in book.Upcoming) Add("A seguir", o);
            foreach (var o in book.Past()) Add("Já feitos", o);
            Add("Sempre", book.simple);
            return all;
        }

        /// <summary>Pousa a forma no primeiro sítio onde caiba sem tapar outra: primeiro em cima, depois dos lados.</summary>
        internal void AddMark(string name, PartShape shape)
        {
            if (marks.Count >= MostMarks) { game.hud.Toast($"Até {MostMarks} formas ao mesmo tempo. Tira uma primeiro.", true); return; }
            int colour = 0;
            while (marks.Exists(x => x.colour == colour)) colour++;
            var m = new Pattern { name = name, shape = shape, colour = colour };
            FindRoom(m);
            marks.Add(m);
            marked = marks.Count - 1;
            MarksChanged();
        }

        void FindRoom(Pattern m)
        {
            var piece = MarkInput;
            var sides = Contour.Of(m.shape);
            Vector3 look = -stage.InverseTransformDirection(game.rig.cam.transform.forward);
            var faces = new List<Vector3> { Vector3.up, look.x > 0 ? Vector3.right : Vector3.left, look.z > 0 ? Vector3.forward : Vector3.back };
            (int side, Vector3 n, float turn, Vector3 at)? tight = null;
            for (int k = 0; k < sides.Count; k++)
                foreach (var f in faces)
                    foreach (float turn in new[] { 0f, 90f })
                    {
                        (m.side, m.turn, m.n) = (k, turn, markFrom.MultiplyVector(f).normalized);
                        var (min, max, high) = Reach(piece, f);
                        if (max.x <= min.x) continue;
                        Contour.Axes(f, out var r, out var u);
                        Vector2 half = HalfOf(m), room = max - min;
                        if (half.x * 2 > room.x + 0.002f || half.y * 2 > room.y + 0.002f) continue;
                        const float step = 0.05f;
                        for (float y = half.y; y <= room.y - half.y + 0.001f; y += step)
                            for (float x = half.x; x <= room.x - half.x + 0.001f; x += step)
                            {
                                m.at = markFrom.MultiplyPoint3x4(f * high + r * (min.x + x) + u * (min.y + y));
                                m.fit = Judge(m);
                                if (m.fit == Fit.Cabe) return;
                                if (m.fit == Fit.Sobre) tight ??= (k, m.n, turn, m.at);
                            }
                    }
            if (tight is var (s2, n2, t2, at2)) { (m.side, m.n, m.turn, m.at) = (s2, n2, t2, at2); return; }
            // Não cabe em lado nenhum: fica a meio de cima, a vermelho.
            (m.side, m.turn, m.n) = (0, 0, markFrom.MultiplyVector(Vector3.up).normalized);
            var top = Reach(piece, Vector3.up);
            Contour.Axes(Vector3.up, out var tr, out var tu);
            m.at = markFrom.MultiplyPoint3x4(Vector3.up * top.high + (tr * (top.min.x + top.max.x) + tu * (top.min.y + top.max.y)) * 0.5f);
        }

        /// <summary>Até onde vai uma face da peça, nos eixos dela, e a que distância do meio está.</summary>
        static (Vector2 min, Vector2 max, float high) Reach(PartShape s, Vector3 n)
        {
            Contour.Axes(n, out var r, out var u);
            float high = float.MinValue;
            foreach (var q in s.polys) if (Vector3.Dot(q.plane.n.ToVector3(), n) > 0.99f) foreach (var v in q.v) high = Mathf.Max(high, Vector3.Dot(v.ToVector3(), n));
            // Uma face curva não tem nada virado mesmo para lá: conta a peça toda.
            bool flat = high > float.MinValue;
            if (!flat) foreach (var q in s.polys) foreach (var v in q.v) high = Mathf.Max(high, Vector3.Dot(v.ToVector3(), n));
            return Reach(s, n, high, r, u, flat);
        }

        static (Vector2 min, Vector2 max, float high) Reach(PartShape s, Vector3 n, float high, Vector3 r, Vector3 u, bool flat)
        {
            Vector2 min = Vector2.one * 1e6f, max = -min;
            foreach (var q in s.polys)
            {
                if (flat && Vector3.Dot(q.plane.n.ToVector3(), n) < 0.99f) continue;
                foreach (var v in q.v)
                {
                    var p = v.ToVector3();
                    if (flat && Mathf.Abs(Vector3.Dot(p, n) - high) > 0.002f) continue;
                    var at = new Vector2(Vector3.Dot(p, r), Vector3.Dot(p, u));
                    (min, max) = (Vector2.Min(min, at), Vector2.Max(max, at));
                }
            }
            return (min, max, high);
        }

        /// <summary>Metade do que a forma ocupa nos eixos da face, com a volta que tem.</summary>
        static Vector2 HalfOf(Pattern m)
        {
            if (Mathf.Abs(Mathf.Repeat(m.turn, 180)) < 0.01f) return m.Shown.half;
            var q = Quaternion.Euler(0, 0, m.turn);
            Vector2 max = Vector2.zero;
            foreach (var (a, _) in m.Shown.lines) { Vector2 p = q * a; max = Vector2.Max(max, new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y))); }
            return max;
        }

        // ---------- Cabe ou não cabe ----------

        /// <summary>Põe a peça pedida inteira para dentro da face e vê se fica toda dentro da que entra, sem se meter noutra forma pousada.</summary>
        Fit Judge(Pattern m)
        {
            var piece = TestPiece();
            var place = m.Place;
            var inside = Contour.Stuff(m.shape);
            foreach (var p in inside)
                if (piece.Locate(new V3d(place.MultiplyPoint3x4(p))) == Solid.Bsp.Outside)
                {
                    float low = float.MaxValue, top = Vector3.Dot(m.at, m.n);
                    foreach (var q in piece.polys) foreach (var v in q.v) low = Mathf.Min(low, Vector3.Dot(v.ToVector3(), m.n));
                    return top - low < m.Shown.deep - 0.002f ? Fit.Fundo : Fit.Fora;
                }
            foreach (var o in marks)
            {
                if (o == m) continue;
                if (Meets(place, inside, o) || Meets(o.Place, Contour.Stuff(o.shape), m)) return Fit.Sobre;
            }
            var now = MarkInput;
            if (now == piece) return Fit.Cabe;
            var to = markFrom.inverse * place;
            foreach (var p in inside) if (now.Locate(new V3d(to.MultiplyPoint3x4(p))) == Solid.Bsp.Outside) return Fit.Tirada;
            return Fit.Cabe;
        }

        static bool Meets(Matrix4x4 place, Vector3[] inside, Pattern other)
        {
            var to = other.Place.inverse * place;
            Vector3 e = other.shape.size * 0.5f;
            foreach (var p in inside)
            {
                var q = to.MultiplyPoint3x4(p);
                if (Mathf.Abs(q.x) < e.x && Mathf.Abs(q.y) < e.y && Mathf.Abs(q.z) < e.z && other.shape.Locate(new V3d(q)) == Solid.Bsp.Inside) return true;
            }
            return false;
        }

        string FitText(Pattern m)
        {
            string say = m.fit switch
            {
                Fit.Cabe => "Cabe",
                Fit.Fundo => $"Não cabe: precisa de {Measures.Cm(m.Shown.deep)} de grossura",
                Fit.Sobre => "Está por cima de outra",
                Fit.Tirada => "Um corte de antes já lhe tocou",
                _ => "Não cabe: sai da peça"
            };
            var of = m.shape.substance;
            return of == TestPiece().substance ? say : say + $". O pedido é de {of.ToString().ToLower()}";
        }

        // ---------- Na vista 3D ----------

        /// <summary>Depois de mudar uma forma: contas, vista e quadro.</summary>
        void MarksChanged()
        {
            ShowStep();
            markKey = null;
            PlaceMarkUi();
        }

        /// <summary>Põe os contornos no sítio, na peça do passo que está à vista.</summary>
        void ShowMarks()
        {
            bool on = Together;
            if (markRoot) markRoot.gameObject.SetActive(on);
            markFrom = Matrix4x4.identity;
            if (!Marking) return;
            var input = MarkInput;
            markFrom = TestPiece().bodies[0].trunk.inverse * input.bodies[0].trunk;
            if (!on) return;
            if (!markRoot)
            {
                markRoot = new GameObject("Formas dos pedidos").transform;
                markRoot.SetParent(stage, false);
            }
            markRoot.localPosition = ToolVisual.Center(input);
            markRoot.localScale = Vector3.one * S;
            foreach (var m in marks) { m.fit = Judge(m); SetMark(m); }
        }

        void SetMark(Pattern m)
        {
            var back = markFrom.inverse;
            // Quanto vale um píxel em cima da forma: a linha tem sempre a mesma espessura no ecrã, de longe ou de muito perto.
            var cam = game.rig.cam;
            float deep = Mathf.Max(0.2f, Vector3.Dot(markRoot.TransformPoint(back.MultiplyPoint3x4(m.at)) - cam.transform.position, cam.transform.forward));
            float pixel = 2 * deep * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 900 / S;
            if (!m.go || Mathf.Abs(pixel / m.wide - 1) > 0.06f) Draw(m, pixel);
            Vector3 n = back.MultiplyVector(m.n).normalized;
            m.t.localPosition = back.MultiplyPoint3x4(m.at);
            m.t.localRotation = Quaternion.LookRotation(n, back.MultiplyVector(m.Up));
            Color c = m.fit is Fit.Cabe or Fit.Tirada ? MarkTints[m.colour] : MarkBad;
            bool lit = marked >= 0 && marked < marks.Count && marks[marked] == m;
            if (!markInk.TryGetValue(c, out var ink)) markInk[c] = ink = RealControl.Glowing(c * 1.1f, null);
            m.line.sharedMaterials = new[] { Mats.Ghost(new Color(0.03f, 0.05f, 0.08f, 0.75f)), ink, Mats.Ghost(new Color(c.r, c.g, c.b, lit ? 0.26f : 0.12f)) };
        }

        /// <summary>O contorno: uma fita da cor da forma com um rebordo escuro, para se ver em qualquer material, e o meio quase transparente.</summary>
        void Draw(Pattern m, float pixel)
        {
            if (m.go) { Object.Destroy(m.go.GetComponent<MeshFilter>().sharedMesh); Object.Destroy(m.go); }
            m.wide = pixel;
            m.go = new GameObject("Forma: " + m.name) { layer = stage.gameObject.layer };
            m.t = m.go.transform;
            m.t.SetParent(markRoot, false);
            var vs = new List<Vector3>();
            var ts = new[] { new List<int>(), new List<int>(), new List<int>() };
            // No espaço da forma, x e y são os eixos do contorno e z sai da face.
            Vector3 On(Vector2 p, float h) => new Vector3(p.x, p.y, h);
            void Ribbon(int sub, float half, float h)
            {
                var corners = m.Shown.Corners;
                for (int l = 0; l < corners.Count; l++)
                {
                    var (a, b) = m.Shown.lines[l];
                    Vector2 p = corners[l].a * half, q = corners[l].b * half;
                    int i = vs.Count;
                    vs.Add(On(a + p, h)); vs.Add(On(b + q, h)); vs.Add(On(b - q, h)); vs.Add(On(a - p, h));
                    ts[sub].AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2, i, i + 1, i + 2, i, i + 2, i + 3 });
                }
            }
            // Quase encostado à face, para não parecer ao lado do sítio quando se vê de esguelha.
            Ribbon(0, pixel * 1.9f, pixel * 0.5f);
            Ribbon(1, pixel * 1.05f, pixel * 0.8f);
            foreach (var f in m.Shown.fill)
            {
                int i = vs.Count;
                foreach (var p in f) vs.Add(On(p, pixel * 0.3f));
                for (int k = 1; k < f.Length - 1; k++) ts[2].AddRange(new[] { i, i + k, i + k + 1, i, i + k + 1, i + k });
            }
            var mesh = new Mesh { name = "Contorno", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vs);
            mesh.SetNormals(vs.ConvertAll(_ => Vector3.forward));
            mesh.subMeshCount = 3;
            for (int i = 0; i < 3; i++) mesh.SetTriangles(ts[i], i);
            mesh.RecalculateBounds();
            m.go.AddComponent<MeshFilter>().sharedMesh = mesh;
            m.line = m.go.AddComponent<MeshRenderer>();
            m.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m.line.receiveShadows = false;
        }

        // ---------- Rato ----------

        /// <summary>Um raio do ecrã, na peça que está à vista e em metros dela.</summary>
        (Vector3 o, Vector3 d) MarkRay(Vector2 screen)
        {
            var ray = game.rig.cam.ScreenPointToRay(screen);
            return ((ray.origin - Stage - ToolVisual.Center(MarkInput)) / S, ray.direction);
        }

        /// <summary>Onde o raio bate na peça, e a face.</summary>
        static bool Hit(PartShape s, Vector3 o, Vector3 d, out Vector3 at, out Vector3 n)
        {
            float near = float.MaxValue;
            (at, n) = (default, default);
            foreach (var q in s.polys)
            {
                Vector3 m = q.plane.n.ToVector3().normalized;
                float face = Vector3.Dot(m, d);
                if (face > -1e-5f) continue;
                float t = Vector3.Dot(q.v[0].ToVector3() - o, m) / face;
                if (t <= 0 || t >= near) continue;
                Vector3 p = o + d * t;
                bool inside = true;
                for (int i = 0; i < q.v.Length && inside; i++)
                {
                    Vector3 a = q.v[i].ToVector3(), b = q.v[(i + 1) % q.v.Length].ToVector3();
                    inside = Vector3.Dot(Vector3.Cross(b - a, p - a), m) > -1e-6f;
                }
                if (inside) (near, at, n) = (t, p, m);
            }
            return near < float.MaxValue;
        }

        /// <summary>Onde o raio passa no plano de uma forma, na peça que entra.</summary>
        bool OnPlane(Pattern m, Vector3 o, Vector3 d, out Vector3 at, out float far)
        {
            (o, d) = (markFrom.MultiplyPoint3x4(o), markFrom.MultiplyVector(d));
            float face = Vector3.Dot(m.n, d);
            far = face < -1e-4f ? Vector3.Dot(m.at - o, m.n) / face : -1;
            at = o + d * far;
            return far > 0;
        }

        int MarkUnder(Vector2 screen)
        {
            var (o, d) = MarkRay(screen);
            float wall = Hit(MarkInput, o, d, out var on, out _) ? (on - o).magnitude : float.MaxValue;
            int best = -1;
            for (int i = 0; i < marks.Count; i++)
            {
                var m = marks[i];
                if (!OnPlane(m, o, d, out var at, out float far) || far > wall + 0.01f) continue;
                Vector2 p = new Vector2(Vector3.Dot(at - m.at, m.Right), Vector3.Dot(at - m.at, m.Up));
                // Uma forma pequena também se apanha por perto.
                if (!m.Shown.Inside(p) && p.magnitude > 0.035f) continue;
                if (best < 0 || i == marked) best = i;
            }
            return best;
        }

        /// <summary>Verdade se o rato está ocupado com uma forma, e a vista não deve rodar.</summary>
        bool TickMarks(Mouse mouse, bool pointerFree)
        {
            if (mouse == null || !Together) { onMark = false; markPress = null; return false; }
            var at = mouse.position.ReadValue();
            // Ao aproximar ou afastar a vista, a linha fica com a mesma largura no ecrã.
            foreach (var m in marks) if (!m.go) SetMark(m); else if (Time.frameCount % 12 == 0) SetMark(m);
            if (mouse.leftButton.wasPressedThisFrame && pointerFree)
            {
                markPress = at;
                int i = MarkUnder(at);
                if (i >= 0)
                {
                    if (i != marked) { marked = i; markKey = null; foreach (var m in marks) SetMark(m); }
                    var (o, d) = MarkRay(at);
                    OnPlane(marks[i], o, d, out var p, out _);
                    (onMark, markGrab) = (true, marks[i].at - p);
                }
            }
            if (onMark && mouse.leftButton.isPressed && marked >= 0 && (at - (markPress ?? at)).magnitude >= 4) DragMark(at, Shift);
            if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (onMark && says.userData is Pattern) { says.style.display = DisplayStyle.None; says.userData = null; }
                // Um clique noutra face, sem arrastar, leva para lá a forma escolhida.
                if (!onMark && markPanel && pointerFree && marked >= 0 && markPress is Vector2 was && (at - was).magnitude < 4)
                {
                    var (o, d) = MarkRay(at);
                    if (Hit(MarkInput, o, d, out var p, out var n)) ToFace(marks[marked], p, n);
                }
                (onMark, markPress) = (false, null);
            }
            return onMark || markTurn.HasPointerCapture(PointerId.mousePointerId);
        }

        /// <summary>Pousa a forma noutra face, no sítio do clique, sem sair da borda se couber.</summary>
        internal void ToFace(Pattern m, Vector3 p, Vector3 n)
        {
            var side = markFrom.MultiplyVector(n).normalized;
            if (Vector3.Dot(side, m.n) < 0.999f) m.turn = 0;
            m.n = side;
            Slide(m, markFrom.MultiplyPoint3x4(p), 0.01f);
            // Deitada pode caber onde de pé não cabe.
            if (Judge(m) is Fit.Fora && m.turn == 0)
            {
                var stood = m.at;
                m.turn = 90;
                Slide(m, markFrom.MultiplyPoint3x4(p), 0.01f);
                if (Judge(m) is Fit.Fora) (m.turn, m.at) = (0, stood);
            }
            MarksChanged();
        }

        void DragMark(Vector2 screen, bool fine)
        {
            var m = marks[marked];
            var (o, d) = MarkRay(screen);
            if (!OnPlane(m, o, d, out var p, out _)) return;
            var was = m.at;
            Slide(m, p + markGrab, fine ? 0.001f : 0.01f);
            if (m.at != was)
            {
                foreach (var x in marks) { x.fit = Judge(x); SetMark(x); }
                markKey = null;
            }
            var on = RuntimePanelUtils.ScreenToPanel(ui.panel, new Vector2(screen.x, Screen.height - screen.y));
            Say(on, Where(m));
            says.userData = m;
        }

        /// <summary>Leva o meio da forma para aqui, na face dela. As bordas encostam às da peça e às das outras formas.</summary>
        void Slide(Pattern m, Vector3 to, float step)
        {
            Contour.Axes(m.n, out var r, out var u);
            var back = markFrom.inverse;
            var piece = MarkInput;
            Vector3 n = back.MultiplyVector(m.n).normalized;
            float high = Vector3.Dot(back.MultiplyPoint3x4(to), n);
            bool flat = piece.polys.Exists(q => Vector3.Dot(q.plane.n.ToVector3(), n) > 0.99f && Mathf.Abs(Vector3.Dot(q.v[0].ToVector3(), n) - high) < 0.002f);
            var (min, max, _) = Reach(piece, n, high, back.MultiplyVector(r), back.MultiplyVector(u), flat);
            // Os limites da face, na peça que entra.
            Vector3 zero = markFrom.MultiplyPoint3x4(Vector3.zero);
            var shift = new Vector2(Vector3.Dot(zero, r), Vector3.Dot(zero, u));
            (min, max) = (min + shift, max + shift);
            Vector2 half = HalfOf(m), at = new Vector2(Vector3.Dot(to, r), Vector3.Dot(to, u));
            for (int a = 0; a < 2; a++)
            {
                // Pode sair da peça, mas não se perde de vista.
                at[a] = Mathf.Clamp(at[a], min[a], max[a]);
                float want = at[a], best = 0.015f, place = min[a] + half[a] + Mathf.Round((want - half[a] - min[a]) / step) * step;
                void Near(float v) { if (Mathf.Abs(v - want) < best) (best, place) = (Mathf.Abs(v - want), v); }
                if (step > 0.005f)
                {
                    Near(min[a] + half[a]);
                    Near(max[a] - half[a]);
                    Near((min[a] + max[a]) * 0.5f);
                    foreach (var o in marks)
                    {
                        if (o == m || Vector3.Dot(o.n, m.n) < 0.999f) continue;
                        float mid = Vector3.Dot(o.at, a == 0 ? r : u), wide = HalfOf(o)[a];
                        Near(mid + wide + half[a]);
                        Near(mid - wide - half[a]);
                        Near(mid + wide - half[a]);
                        Near(mid - wide + half[a]);
                    }
                }
                at[a] = place;
            }
            m.at = r * at.x + u * at.y + m.n * Vector3.Dot(to, m.n);
        }

        /// <summary>De onde a onde a forma vai, contado como a posição do corte que está escolhido: assim passa-se o número para lá.</summary>
        internal string Where(Pattern m)
        {
            var input = MarkInput;
            bool middle = Selected >= 0 && Draft.steps[Selected].type != ToolType.Lamina;
            var (low, high) = Edges(m);
            var back = markFrom.inverse;
            Vector3 n = back.MultiplyVector(m.n);
            var say = new List<string>();
            var size = new List<string>();
            for (int a = 0; a < 3; a++)
            {
                if (Mathf.Abs(n[a]) > 0.9f) continue;
                float from = input.size[a] * 0.5f;
                size.Add($"{(high[a] - low[a]) * 100:0.#}");
                if (middle) say.Add($"{Places[a]} {(low[a] + high[a]) * 50:0.#}");
                else say.Add($"{Places[a]} {(low[a] + from) * 100:0.#} a {(high[a] + from) * 100:0.#}");
            }
            // A fresa, a broca e o jato põem-se pelo meio; a lâmina, pela distância à ponta.
            return middle ? $"Meio: {string.Join(" · ", say)} · Tem {string.Join(" × ", size)} cm" : string.Join(" · ", say) + " cm";
        }

        /// <summary>Os limites do contorno na peça que está à vista, a contar do meio dela.</summary>
        (Vector3 low, Vector3 high) Edges(Pattern m)
        {
            var to = markFrom.inverse;
            Vector3 low = Vector3.one * 1e6f, high = -low;
            foreach (var (a, _) in m.Shown.lines)
            {
                var p = to.MultiplyPoint3x4(m.at + m.Right * a.x + m.Up * a.y);
                (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
            }
            return (low, high);
        }

        /// <summary>Ao arrastar um corte, ele encosta às bordas das formas que estiverem perto. Devolve o sítio, a contar da ponta da peça.</summary>
        float ToMark(int axis, float at, float size, float otherwise)
        {
            if (!Together) return otherwise;
            float best = 0.02f;
            foreach (var m in marks)
            {
                if (Mathf.Abs(markFrom.inverse.MultiplyVector(m.n)[axis]) > 0.9f) continue;
                var (low, high) = Edges(m);
                foreach (float v in new[] { low[axis] + size * 0.5f, high[axis] + size * 0.5f })
                    if (v > 0 && v < size && Mathf.Abs(v - at) < best) (best, otherwise) = (Mathf.Abs(v - at), v);
            }
            return otherwise;
        }

        // ---------- O quadro ----------

        void BuildMarks()
        {
            markOpen = Btn("ws-marks", "list", "Formas dos pedidos", OpenPanel, D(84), 0, D(31), D(32));
            markOpen.back = H.Panel;
            markOpen.Paint();
            markOpen.tooltip = "Pousa a forma de um pedido em cima da peça, para guiar o corte";
            H.Place(markOpen, null, null, Side, null, D(336));
            ui.Add(markOpen);

            markBox = Pane("ws-marks-box", H.Panel, D(14));
            H.Place(markBox, null, Side, Side, null, D(760));
            H.Border(markBox, D(4), H.Gold);
            Pad(markBox, D(16));
            markBox.Add(Titled("Formas dos pedidos", "ws-marks-close", "Fechar o quadro. As formas pousadas ficam", () => { markPanel = false; PlaceMarkUi(); }));
            markBox.Add(markPlaced = Ui.Box());
            markPlaced.style.flexShrink = 0;
            markBox.Add(markList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            markList.AddToClassList("ws-want-list");
            ui.Add(markBox);

            markTurn = Ui.Box("handle", "aim");
            (markTurn.name, markTurn.tooltip) = ("handle-turn", "Rodar a forma. Com Shift, grau a grau");
            markTurn.Add(new Icon("rot", 15));
            (markTurn.style.width, markTurn.style.height, markTurn.style.marginLeft, markTurn.style.marginTop) = (30, 30, -15, -15);
            markTurn.style.borderTopWidth = markTurn.style.borderBottomWidth = markTurn.style.borderLeftWidth = markTurn.style.borderRightWidth = 2;
            markTurn.RegisterCallback<PointerDownEvent>(e => { markTurn.CapturePointer(e.pointerId); e.StopPropagation(); });
            markTurn.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!markTurn.HasPointerCapture(e.pointerId) || marked < 0) return;
                var m = marks[marked];
                var ray = PanelRay(e.position);
                if (!OnPlane(m, (ray.origin - Stage - ToolVisual.Center(MarkInput)) / S, ray.direction, out var p, out _)) return;
                Contour.Axes(m.n, out var r, out var u);
                float to = Mathf.Atan2(Vector3.Dot(p - m.at, u), Vector3.Dot(p - m.at, r)) * Mathf.Rad2Deg - 90;
                m.turn = Mathf.Repeat(Snap(to, e.shiftKey ? 1 : 15), 360);
                foreach (var x in marks) { x.fit = Judge(x); SetMark(x); }
                markKey = null;
                Say(e.position, $"{m.turn:0}°");
            });
            markTurn.RegisterCallback<PointerUpEvent>(e => { markTurn.ReleasePointer(e.pointerId); says.style.display = DisplayStyle.None; });
            handles.Add(markTurn);
        }

        /// <summary>
        /// Com o quadro aberto mexe-se nas formas e as pegas do corte saem da frente; fechado, faz-se o corte e as formas ficam a guiar.
        /// </summary>
        internal void OpenPanel()
        {
            markPanel = !markPanel;
            markKey = null;
            if (markPanel) { wantOpen = false; looking = -1; game.rig.WorkshopFrom(52); }
            PlaceMarkUi();
        }

        /// <summary>Chamado sempre. Só refaz o quadro quando muda alguma coisa.</summary>
        void PlaceMarkUi()
        {
            bool on = Marking;
            markOpen.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            bool box = on && markPanel;
            // O pedido e as formas abrem no mesmo sítio.
            if (box && (wantOpen || looking >= 0)) { markPanel = box = false; }
            markBox.style.display = box ? DisplayStyle.Flex : DisplayStyle.None;
            marked = Mathf.Min(marked, marks.Count - 1);
            bool turn = box && marked >= 0 && Together;
            markTurn.style.display = turn ? DisplayStyle.Flex : DisplayStyle.None;
            if (turn)
            {
                var m = marks[marked];
                handles.style.display = DisplayStyle.Flex;
                markTurn.style.backgroundColor = Color.Lerp(MarkTints[m.colour], Color.black, 0.35f);
                PutAt(markTurn, stage.TransformPoint(ToolVisual.Center(MarkInput) + markFrom.inverse.MultiplyPoint3x4(m.at + m.Up * (m.Shown.half.y + m.wide * 34)) * S));
            }
            if (!on) return;
            string says = "Formas dos pedidos" + (marks.Count > 0 ? $" ({marks.Count})" : "");
            if (markOpen.label.text != says) markOpen.label.text = says;
            // Por baixo do resultado ou, se o painel chega lá, ao lado dele.
            float under = Side + orderCard.layout.height + 8;
            bool taken = sheet.layout.yMin < under + 74 && sheet.layout.xMax > orderCard.layout.xMin;
            (markOpen.style.top, markOpen.style.right) = (taken ? Side : under, taken ? ByResult : Side);
            if (taken && (wantOpen || looking >= 0)) markOpen.style.display = DisplayStyle.None;
            if (!box) return;
            markBox.style.maxHeight = Mathf.Max(240, RightEnd - Side);
            string key = $"{game.orders.Current.title}|{marks.Count}|{marked}|{Selected}|{game.orders.done.Count}";
            if (key == markKey) return;
            bool fill = markList.childCount == 0 || markList.userData as string != game.orders.Current.title + game.orders.done.Count;
            markKey = key;
            BuildPlaced();
            if (fill) FillMarks();
        }

        void FillMarks()
        {
            markList.Clear();
            markList.userData = game.orders.Current.title + game.orders.done.Count;
            string last = null, title2 = null;
            VisualElement line = null;
            int row = 0;
            foreach (var (group, id, name, shape) in Markable())
            {
                if (group != last)
                {
                    var title = H.Say(group, D(26), H.Faint);
                    (title.style.marginLeft, title.style.marginTop, title.style.marginBottom) = (3, last == null ? 2 : 5, 5);
                    markList.Add(title);
                }
                last = group;
                if (line == null || line.childCount == 4 || title2 != group)
                {
                    title2 = group;
                    markList.Add(line = Row());
                    line.style.marginBottom = D(8);
                }
                var b = new Knob(() => AddMark(name, shape), D(9)) { name = "ws-mark-add-" + row++, userData = name };
                (b.style.width, b.style.height, b.style.overflow, b.style.marginRight) = (D(168), D(152), Overflow.Hidden, line.childCount == 3 ? 0 : D(9));
                b.tooltip = $"Pousar «{name}» na peça: {Measures.Cm(shape.size.x)} × {Measures.Cm(shape.size.y)} × {Measures.Cm(shape.size.z)}";
                b.Add(Pictured(game.hud.Thumbs.Part(id, shape), 2, 2, 2, D(46)));
                b.Add(b.label = H.Cut(H.Say(name, D(23))));
                H.Place(b.label, 2, null, 2, 4);
                b.label.style.unityTextAlign = TextAnchor.LowerCenter;
                line.Add(b);
            }
        }

        /// <summary>As que já estão na peça: a cor, se cabe e, na escolhida, o que se pode fazer com ela.</summary>
        void BuildPlaced()
        {
            markPlaced.Clear();
            for (int i = 0; i < marks.Count; i++)
            {
                int n = i;
                var m = marks[i];
                bool on = i == marked;
                var card = new Knob(() => { marked = n; MarksChanged(); }, D(9)) { name = "ws-mark-" + i, lit = Chosen, litInk = H.Words };
                card.On = on;
                H.Border(card, on ? 2 : 0, H.Gold);
                (card.style.marginBottom, card.style.paddingRight) = (5, 4);
                (card.style.height, card.style.flexDirection, card.style.alignItems, card.style.paddingLeft, card.style.paddingTop, card.style.paddingBottom) = (StyleKeyword.Auto, FlexDirection.Column, Align.Stretch, 6, 5, 5);
                var top = Row();
                var dot = Ui.Box();
                (dot.style.width, dot.style.height, dot.style.marginRight, dot.style.flexShrink) = (D(24), D(24), 8, 0);
                H.Round(dot, 4);
                dot.style.backgroundColor = MarkTints[m.colour];
                top.Add(dot);
                var title = H.Cut(H.Say(m.name, D(30)));
                (title.style.flexGrow, title.style.flexShrink) = (1, 1);
                top.Add(title);
                top.Add(Little("ws-mark-off-" + i, "trash", "Tirar esta forma", () => TakeMark(n)));
                card.Add(top);
                Label Line(string text, Color c)
                {
                    var l = H.Say(text, D(25), c);
                    (l.style.whiteSpace, l.style.unityTextAlign, l.style.marginTop) = (WhiteSpace.Normal, TextAnchor.MiddleLeft, 2);
                    card.Add(l);
                    return l;
                }
                Line(FitText(m), m.fit == Fit.Cabe ? Good : m.fit == Fit.Tirada ? H.Gold : Bad).name = "ws-mark-fit-" + i;
                if (on)
                {
                    Line(Where(m), H.Faint).name = "ws-mark-where";
                    var row = Row();
                    row.style.marginTop = 4;
                    void Do(string id, string icon, string name, string say, System.Action act, bool can = true)
                    {
                        var b = Btn(id, icon, name, act, D(50), 4, D(26), D(26));
                        (b.tooltip, b.style.flexGrow, b.style.flexBasis, b.style.marginLeft) = (say, 1, 0, row.childCount > 0 ? 6 : 0);
                        row.Add(b.Works(can));
                    }
                    Do("ws-mark-turn", "rot", "Rodar 90°", "Um quarto de volta em cima da face", () => { m.turn = Mathf.Repeat(m.turn + 90, 360); Slide(m, m.at, 0.01f); MarksChanged(); });
                    int sides = Contour.Of(m.shape).Count;
                    Do("ws-mark-side", "copy", $"Lado {m.side + 1} de {sides}", "Pousar a peça do pedido com outro lado para cima", () => { m.side = (m.side + 1) % sides; m.wide = 1e-6f; Slide(m, m.at, 0.01f); MarksChanged(); }, sides > 1);
                    card.Add(row);
                }
                markPlaced.Add(card);
            }
        }

        internal void TakeMark(int i)
        {
            if (marks[i].go) { Object.Destroy(marks[i].go.GetComponent<MeshFilter>().sharedMesh); Object.Destroy(marks[i].go); }
            marks.RemoveAt(i);
            if (marked >= i) marked = Mathf.Max(marks.Count > 0 ? 0 : -1, marked - 1);
            MarksChanged();
        }

        // ---------- No ecrã de desenho da fresa ----------

        /// <summary>As formas pousadas na face onde se desenha, para se passar a linha por cima.</summary>
        void SketchMarks(Painter2D g)
        {
            if (marks.Count == 0) return;
            var to = (TestPiece().bodies[0].trunk.inverse * faceOf.bodies[0].trunk).inverse;
            foreach (var m in marks)
            {
                if (Vector3.Dot(to.MultiplyVector(m.n).normalized, face.n) < 0.99f) continue;
                Vector2 On(Vector2 p) { Vector3 v = to.MultiplyPoint3x4(m.at + m.Right * p.x + m.Up * p.y); return OnView(new Vector2(Vector3.Dot(v, faceRight), Vector3.Dot(v, faceUp))); }
                foreach (var (color, width) in new[] { (InkUnder, 4f), (MarkTints[m.colour], 2f) })
                {
                    (g.strokeColor, g.lineWidth) = (color, width);
                    g.BeginPath();
                    foreach (var (a, b) in m.Shown.lines) { g.MoveTo(On(a)); g.LineTo(On(b)); }
                    g.Stroke();
                }
            }
        }

        /// <summary>Onde uma forma se vê no ecrã, em píxeis. Para os ensaios.</summary>
        internal Vector2 MarkAt(Pattern m, Vector2 part = default) =>
            game.rig.cam.WorldToScreenPoint(stage.TransformPoint(ToolVisual.Center(MarkInput) + markFrom.inverse.MultiplyPoint3x4(m.at + m.Right * (m.Shown.half.x * part.x) + m.Up * (m.Shown.half.y * part.y)) * S));
        /// <summary>Um ponto da peça à vista, em metros a contar do meio, no ecrã.</summary>
        internal Vector2 PieceAt(Vector3 p) => game.rig.cam.WorldToScreenPoint(stage.TransformPoint(ToolVisual.Center(MarkInput) + p * S));
    }
}
