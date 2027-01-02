using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>As linhas e os números das medidas, desenhados por cima de uma vista.</summary>
    public sealed class DimSet
    {
        public readonly VisualElement box = Ui.Box("handles");
        static readonly System.Globalization.CultureInfo Pt = new System.Globalization.CultureInfo("pt-PT");
        readonly Label[] text;
        readonly List<(Vector2 a, Vector2 b, Color c, bool main)> lines = new List<(Vector2, Vector2, Color, bool)>();
        Vector2 was;
        int used;

        public DimSet(int most)
        {
            text = new Label[most];
            for (int i = 0; i < most; i++) { box.Add(text[i] = Ui.Text("", "ws-dim")); text[i].style.fontSize = Hud.Least; }
            box.generateVisualContent += c =>
            {
                var g = c.painter2D;
                foreach (var (a, b, color, main) in lines)
                {
                    g.strokeColor = color;
                    g.lineWidth = main ? 2 : 1.2f;
                    g.BeginPath();
                    g.MoveTo(a);
                    g.LineTo(b);
                    g.Stroke();
                }
            };
        }

        public void Begin() { lines.Clear(); used = 0; }

        /// <param name="same">Só mostra o que for diferente desta.</param>
        /// <param name="on">Onde fica na vista um ponto do mundo.</param>
        /// <param name="gap">Quanto a linha se afasta da peça, nas medidas dela.</param>
        /// <param name="free">A peça pode estar virada de qualquer maneira: as linhas vão para o contorno dela.</param>
        public void Add(Transform t, Vector3 size, Color c, PartShape same, Func<Vector3, Vector2> on, float gap, bool free)
        {
            Vector3 h = size * 0.5f;
            Vector2 On(Vector3 local) => on(t.TransformPoint(local));
            Vector3 up = t.InverseTransformDirection(Vector3.up);
            int tall = Mathf.Abs(up.x) > 0.7f ? 0 : Mathf.Abs(up.z) > 0.7f ? 2 : 1;
            float floor = up[tall] > 0 ? -1 : 1;
            var middle = On(Vector3.zero);
            for (int a = 0; a < 3; a++)
            {
                if (same != null && Mathf.Abs(same.size[a] - size[a]) < 0.005f) continue;
                int u = (a + 1) % 3, v = (a + 2) % 3;
                // Das quatro arestas nesta direção, a de baixo mais perto de quem vê. A altura fica à direita da peça.
                Vector3 best = default;
                float score = float.MinValue;
                for (int e = 0; e < 4; e++)
                {
                    var m = Vector3.zero;
                    m[u] = (e & 1) == 0 ? -1 : 1;
                    m[v] = (e & 2) == 0 ? -1 : 1;
                    if (!free && a != tall && m[tall] != floor) continue;
                    var at = On(Vector3.Scale(m, h));
                    float s = free ? (at - middle).magnitude + (at.y - middle.y) * 0.4f + (at.x - middle.x) * 0.25f : a == tall ? at.x : at.y;
                    if (s > score) (score, best) = (s, m);
                }
                var outward = best;
                if (!free && a != tall) outward[tall] = 0;
                outward = outward.normalized;
                Vector3 mid = Vector3.Scale(best, h), half = Vector3.zero;
                half[a] = h[a];
                Vector2 A = On(mid - half + outward * gap), B = On(mid + half + outward * gap);
                lines.Add((A, B, c, true));
                foreach (int s in new[] { -1, 1 }) lines.Add((On(mid + half * s + outward * gap * 0.15f), On(mid + half * s + outward * gap * 1.3f), c, false));
                if (used == text.Length) return;
                var l = text[used];
                l.text = (size[a] * 100).ToString(size[a] < 0.1f ? "0.#" : "0", Pt) + " cm";
                l.style.color = c;
                // Vista de topo, uma medida fica sem comprimento: não diz nada, e o número só tapava.
                l.style.display = (A - B).magnitude < 5 ? DisplayStyle.None : DisplayStyle.Flex;
                Vector2 to = On(mid + outward * gap * 2);
                // Dois números no mesmo sítio não se liam: o segundo desce.
                for (int again = 0; again < used; again++)
                    for (int i = 0; i < used; i++)
                        if (Mathf.Abs(places[i].x - to.x) < 62 && Mathf.Abs(places[i].y - to.y) < 23) to.y = places[i].y + 23.5f;
                places[used++] = to;
                l.style.left = to.x;
                l.style.top = to.y;
            }
        }
        readonly Vector2[] places = new Vector2[8];

        public void End()
        {
            for (int i = used; i < text.Length; i++) text[i].style.display = DisplayStyle.None;
            var sum = Vector2.zero;
            for (int i = 0; i < lines.Count; i++) sum += (lines[i].a + lines[i].b * 3) * (i + 1);
            if ((sum - was).sqrMagnitude < 0.01f) return;
            was = sum;
            box.MarkDirtyRepaint();
        }
    }

    /// <summary>Uma peça em grande, com as medidas: arrasta-se para a rodar para qualquer lado, e a roda do rato aproxima-a.</summary>
    public sealed partial class PieceView
    {
        public readonly VisualElement view;
        readonly DimSet dims = new DimSet(3);
        readonly string room;
        readonly int width, height;
        Camera cam;
        Transform part;
        RenderTexture image;
        Quaternion turn;
        float zoom;
        Vector2? grab;
        Vector2 down;
        PartShape shown;
        static int rooms;
        const float Far = 2.7f;
        /// <summary>A aproximação da vista do princípio.</summary>
        public readonly float first;

        /// <param name="room">O nome do estúdio, longe da fábrica, onde a peça está.</param>
        /// <param name="wheel">A roda do rato aproxima a peça. Dentro de uma lista não: aí a roda faz andar a lista.</param>
        public PieceView(string name, string room, int width, int height, float first = 1, bool wheel = true)
        {
            this.first = first;
            (this.room, this.width, this.height) = (room, width, height);
            view = Ui.Box("ws-look-view");
            view.name = name;
            view.style.height = height;
            view.pickingMode = PickingMode.Position;
            view.RegisterCallback<PointerDownEvent>(e =>
            {
                grab = down = e.position;
                Dragged = false;
                view.CapturePointer(e.pointerId);
            });
            view.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!(grab is Vector2 was)) return;
                Vector2 by = (Vector2)e.position - was;
                grab = e.position;
                if (((Vector2)e.position - down).magnitude > 5) Dragged = true;
                // Roda sempre para onde o rato vai, seja qual for a posição: dá a volta inteira em todas as direções.
                turn = Quaternion.AngleAxis(-by.x * 0.6f, Vector3.up) * Quaternion.AngleAxis(-by.y * 0.6f, Vector3.right) * turn;
            });
            view.RegisterCallback<PointerUpEvent>(e =>
            {
                // Só conta como duplo clique se não se arrastou: rodar duas vezes seguidas não volta ao princípio.
                bool still = grab != null && ((Vector2)e.position - down).magnitude < 4;
                grab = null;
                if (still && Examine) Clicked(e.localPosition);
                else if (still && e.clickCount == 2) Face();
                view.ReleasePointer(e.pointerId);
            });
            view.RegisterCallback<PointerCaptureOutEvent>(_ => grab = null);
            if (wheel) view.RegisterCallback<WheelEvent>(e => { Closer(-Mathf.Sign(e.delta.y)); e.StopPropagation(); });
            view.Add(dims.box);
            Face();
        }

        /// <summary>Da última vez que se pegou nela, foi para a rodar e não só um clique.</summary>
        public bool Dragged { get; set; }
        public float Zoom => zoom;
        public Quaternion Turn => turn;

        /// <summary>Aproxima, ou afasta com um número negativo. Um passo é um dente da roda do rato.</summary>
        public void Closer(float steps) => zoom = Mathf.Clamp(zoom * Mathf.Pow(1 / 0.88f, steps), 0.7f, 4);

        /// <summary>A vista do princípio.</summary>
        public void Face()
        {
            turn = Quaternion.Euler(-24, 0, 0) * Quaternion.Euler(0, 32, 0);
            zoom = first;
        }

        public void Hide() { if (cam) cam.enabled = false; }

        /// <summary>Chamado em cada imagem enquanto a peça está à vista.</summary>
        public void Show(PartShape s)
        {
            Studio();
            cam.enabled = true;
            if (shown != s)
            {
                shown = s;
                part.GetComponent<MeshFilter>().sharedMesh = s.Mesh;
                part.GetComponent<MeshRenderer>().sharedMaterials = Mats.ForShape(s);
                // Pequena ou grande, a peça enche a janela.
                part.localScale = Vector3.one / s.size.magnitude;
            }
            part.localRotation = turn;
            cam.transform.localPosition = Vector3.back * (Far / zoom);
            if (Examine) { Look(s); return; }
            if (view.panel == null || !(view.layout.width > 1)) return;
            dims.Begin();
            dims.Add(part, s.size, Color.white, null, w => { var p = cam.WorldToViewportPoint(w); return new Vector2(p.x * view.layout.width, (1 - p.y) * view.layout.height); }, s.size.magnitude * 0.055f, true);
            dims.End();
        }

        void Studio()
        {
            if (cam) return;
            var at = new GameObject(room).transform;
            // O das miniaturas (Thumbs) está em 60: com os dois no mesmo sítio, a peça em grande aparecia nas fotografias das outras.
            at.position = new Vector3(90 + 30 * rooms++, -300, 0);
            part = new GameObject("Peça", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            part.SetParent(at, false);
            image = new RenderTexture(width * 2, height * 2, 24) { antiAliasing = 4 };
            cam = new GameObject("Câmara").AddComponent<Camera>();
            cam.transform.SetParent(at, false);
            cam.fieldOfView = 30;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 10;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.targetTexture = image;
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            view.style.backgroundImage = Background.FromRenderTexture(image);
        }

        // ---------- De que é feita ----------

        public static void Chip(VisualElement to, VisualElement pic, string text)
        {
            var c = Ui.Box("row", "ws-look-chip");
            c.Add(pic);
            var l = Ui.Text(text);
            l.style.fontSize = Hud.Least;
            c.Add(l);
            to.Add(c);
        }

        /// <summary>Os materiais e as tintas. Numa montagem, quanto há de cada material.</summary>
        public static void Stuff(VisualElement to, PartShape s)
        {
            var of = Of(s);
            foreach (var m in of) Chip(to, Workshop.Ball(Workshop.ColourOf(m), 16), m + (of.Count > 1 ? $" {Mathf.Max(1, Mathf.RoundToInt(s.Share(m) * 100))}%" : ""));
            foreach (var (icon, text) in Sanding.Finish(s)) Chip(to, new Icon(icon, 13), text);
            foreach (int i in Paint(s)) Chip(to, Workshop.Ball(Paints.Of(i), 16), "Tinta: " + Paints.Name(i).ToLower());
        }

        public static List<Substance> Of(PartShape s)
        {
            var all = new List<Substance>();
            foreach (Substance m in Enum.GetValues(typeof(Substance))) if (s.Share(m) > 0.004f) all.Add(m);
            return all;
        }

        public static List<int> Paint(PartShape s)
        {
            var all = new List<int>();
            foreach (int i in Paints.On(s)) if (s.TagShare(FaceTag.FirstPaint + i) > 0.02f) all.Add(i);
            return all;
        }
    }
}
