using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// As seis setas à volta da peça, no passo Rodar da Oficina: quatro tombam-na e duas giram-na como um prato. Estão paradas,
    /// nos eixos da máquina, e não rodam com a peça. São as que se experimentaram em RotateBench.
    /// </summary>
    public sealed class TurnArrows
    {
        const float S = PartItem.Scale;
        /// <summary>Graus de cada clique.</summary>
        public const float Quarter = 90;
        /// <summary>A que distância do rato uma seta ainda conta, em píxeis de um ecrã com 900 de altura.</summary>
        const float Near = 26;
        /// <summary>Fita das setas: meia largura, meia grossura, meia largura da ponta e graus que a ponta ocupa. Vistas de longe alargam.</summary>
        const float Thin = 0.007f, HeadDeg = 17, From = 21, To = 68, Room = 0.09f, Close = 2.6f;
        float wide = 1;
        float Half => 0.028f * wide;
        float Head => 0.064f * wide;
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
            public string Says => $"{Ways[axis]} {(sign < 0 ? "−" : "")}{Quarter:0}°: {name}";
        }

        public readonly GameObject root;
        public readonly List<Arrow> arrows = new List<Arrow>();
        readonly Transform round;
        readonly Material[] dull = new Material[3], bright = new Material[3];
        PartShape fitted;
        public Arrow Over { get; private set; }

        public TurnArrows(Transform stage)
        {
            root = new GameObject("Setas de rodar");
            root.transform.SetParent(stage, false);
            round = new GameObject("Girar").transform;
            round.SetParent(root.transform, false);
            // As de girar ficam do lado de fora da máquina, o contrário do braço.
            round.localRotation = Quaternion.Euler(0, 90, 0);
            for (int i = 0; i < 3; i++)
            {
                dull[i] = RealControl.Glowing(Tints[i] * 0.9f, null);
                bright[i] = RealControl.Glowing(Color.Lerp(Tints[i], Color.white, 0.3f) * 2.2f, null);
            }
            foreach (var (name, axis, sign) in new[] { ("para a saída", 0, 1), ("para a entrada", 0, -1), ("para o braço", 2, 1), ("para fora", 2, -1), ("para a esquerda", 1, 1), ("para a direita", 1, -1) })
            {
                var o = new GameObject("Seta " + name) { layer = stage.gameObject.layer };
                o.transform.SetParent(axis == 1 ? round : root.transform, false);
                var a = new Arrow { name = name, axis = axis, sign = sign, t = o.transform, filter = o.AddComponent<MeshFilter>(), skin = o.AddComponent<MeshRenderer>() };
                a.skin.sharedMaterial = dull[axis];
                a.skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                a.skin.receiveShadows = false;
                arrows.Add(a);
            }
        }

        public bool Shown => root.activeSelf;

        /// <summary>Mostra as setas à medida desta peça, ou esconde-as.</summary>
        public void Show(PartShape shape)
        {
            root.SetActive(shape != null);
            Light(null);
            if (shape == null || shape == fitted) return;
            fitted = shape;
            Fit();
        }

        /// <summary>Alarga as setas quando a vista se afasta, para se verem sempre bem.</summary>
        public void Suit(Camera cam)
        {
            if (!Shown || fitted == null) return;
            float k = Mathf.Clamp(Mathf.Round((cam.transform.position - root.transform.position).magnitude / Close * 5) / 5, 1, 2.2f);
            if (k == wide) return;
            wide = k;
            Fit();
        }

        void Fit()
        {
            var shape = fitted;
            Vector3 e = shape.size * 0.5f * S, c = ToolVisual.Center(shape);
            root.transform.localPosition = c;
            // As de girar ficam a meio da peça, mas nunca metidas nos rolos.
            round.localPosition = Vector3.up * Mathf.Max(0, BeltPath.Top + Head + 0.02f - c.y);
            foreach (var a in arrows)
            {
                Vector3 axis = a.axis == 0 ? Vector3.right : a.axis == 1 ? Vector3.up : Vector3.forward;
                // De onde se contam os graus: de cima nas que tombam, do lado de fora da máquina nas que giram.
                Vector3 zero = a.axis == 1 ? Vector3.forward : Vector3.up;
                float r = Room * Mathf.Sqrt(wide) + (a.axis == 0 ? Mathf.Sqrt(e.y * e.y + e.z * e.z) : a.axis == 1 ? Mathf.Sqrt(e.x * e.x + e.z * e.z) : Mathf.Sqrt(e.x * e.x + e.y * e.y));
                r = Mathf.Max(r, 0.2f);
                if (a.filter.sharedMesh) Object.Destroy(a.filter.sharedMesh);
                a.filter.sharedMesh = Band(axis, zero, r, a.sign * From, a.sign * (a.axis == 1 ? To - 6 : To), a.line);
            }
        }

        /// <summary>Uma fita em arco à volta de um eixo, com ponta de seta no fim. Os graus crescem no sentido em que a peça roda.</summary>
        Mesh Band(Vector3 axis, Vector3 zero, float r, float from, float to, List<Vector3> line)
        {
            Vector3 side = Vector3.Cross(axis, zero);
            float way = Mathf.Sign(to - from), neck = to - way * HeadDeg * Mathf.Min(1.5f, wide);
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

        /// <summary>A seta que está debaixo deste ponto do ecrã, ou nenhuma. Onde duas se cruzam conta a da frente, e o que a peça tapa não conta.</summary>
        public Arrow Pick(Camera cam, Vector2 screen)
        {
            if (!Shown) return null;
            float best = float.MaxValue, far = Near * Screen.height / 900f;
            Vector3 eye = cam.transform.position;
            float px = Screen.height / (2 * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            var box = new Bounds(Vector3.zero, fitted.size * S);
            Vector3 from = root.transform.InverseTransformPoint(eye);
            Arrow hit = null;
            foreach (var a in arrows)
            {
                float near = float.MaxValue, deep = 0;
                foreach (var p in a.line)
                {
                    var w = a.t.parent.TransformPoint(p);
                    Vector3 s = cam.WorldToScreenPoint(w);
                    if (s.z <= 0) continue;
                    float d = Vector2.Distance(s, screen);
                    if (d > far || d > near) continue;
                    Vector3 to = root.transform.InverseTransformPoint(w) - from;
                    if (box.IntersectRay(new Ray(from, to), out float wall) && wall < to.magnitude) continue;
                    (near, deep) = (d, s.z);
                }
                if (near == float.MaxValue) continue;
                // Em cima da fita vale a profundidade; ao lado dela, a distância a que ficou.
                float rib = Half * px / deep, score = near <= rib ? deep : 1000 + near - rib;
                if (score < best) (best, hit) = (score, a);
            }
            return hit;
        }

        /// <summary>Onde uma seta se vê no ecrã, o mais perto do meio dela que se puder. Para os ensaios.</summary>
        public Vector2 At(Camera cam, Arrow a)
        {
            int mid = a.line.Count / 2;
            for (int i = 0; i < a.line.Count; i++)
            {
                int k = mid + (i % 2 == 0 ? i / 2 : -(i + 1) / 2);
                if (k < 0 || k >= a.line.Count) continue;
                Vector2 p = cam.WorldToScreenPoint(a.t.parent.TransformPoint(a.line[k]));
                if (Pick(cam, p) == a) return p;
            }
            return cam.WorldToScreenPoint(a.t.parent.TransformPoint(a.line[mid]));
        }

        /// <summary>Acende a seta que tem o rato em cima.</summary>
        public void Light(Arrow a)
        {
            if (a == Over) return;
            Over = a;
            foreach (var x in arrows)
            {
                x.skin.sharedMaterial = (x == a ? bright : dull)[x.axis];
                x.t.localScale = Vector3.one * (x == a ? 1.06f : 1);
            }
        }
    }
}
