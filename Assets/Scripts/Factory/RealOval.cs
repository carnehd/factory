using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using On = Factory.RealGrab.On;
using Link = Factory.RealSaw.Link;
using static Factory.RealFit;

namespace Factory
{
    /// <summary>
    /// O tapete oval de placas de metal, tal como foi aprovado nas imagens: as placas em meia-lua, o quadro amarelo e preto, a ilha do meio, um
    /// empurrador e uma placa por saída, e as áreas de carga, que são só rolos. O zero é o meio do oval, e a frente é -Z. As peças andam para +X
    /// à frente e para -X atrás.
    /// </summary>
    public static class RealOval
    {
        const float T = BeltPath.Top, W = 0.40f, Pitch = 0.17f;
        /// <summary>O meio do tapete está a uma célula do meio do oval.</summary>
        public const float R = 1, Arc = Mathf.PI * R;
        /// <summary>Metade dos lados direitos, num oval com este comprimento em células.</summary>
        public static float Half(int length) => (length - 3) / 2f;
        public static float Round(int length) => 4 * Half(length) + 2 * Arc;

        /// <summary>O sítio a esta distância do princípio, e para onde se anda aí. r é a distância à linha do meio da ilha.</summary>
        public static (Vector3 p, Vector3 f) Way(float half, float s, float r = R)
        {
            s = Mathf.Repeat(s, 4 * half + 2 * Arc);
            if (s < 2 * half) return (new Vector3(-half + s, 0, -r), Vector3.right);
            s -= 2 * half;
            if (s < Arc) { float a = s / R; return (new Vector3(half + Mathf.Sin(a) * r, 0, -Mathf.Cos(a) * r), new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))); }
            s -= Arc;
            if (s < 2 * half) return (new Vector3(half - s, 0, r), Vector3.left);
            s -= 2 * half;
            { float a = s / R; return (new Vector3(-half - Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r), new Vector3(-Mathf.Cos(a), 0, -Mathf.Sin(a))); }
        }

        static Vector2[] Rc(float x0, float x1, float y0, float y1) => Oblong(x1 - x0, y1 - y0, 0.004f, 1).Select(q => q + new Vector2((x0 + x1) / 2, (y0 + y1) / 2)).ToArray();

        /// <summary>Uma régua ao longo do percurso.</summary>
        static void Along(On k, string mat, float half, float r, Vector2[] o, float from, float to, float worn = 1)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt((to - from) / (Mold.Rough ? 0.2f : 0.06f)));
            var l = new List<(Vector3, Vector3, float)>();
            for (int i = 0; i <= n; i++) { float s = Mathf.Lerp(from, to, (float)i / n); var (p, f) = Way(half, s, r); l.Add((p, Vector3.Cross(Vector3.up, f), s)); }
            k(mat, Vector3.zero, Vector3.right, Vector3.up, Vector3.forward).Sweep(o, l, 99, worn);
        }

        // ---------- As placas ----------

        /// <summary>Quantas placas tem cada lado direito e cada ponta. O passo acerta-se para a volta ficar certa.</summary>
        public static int Straights(float half) => Mathf.RoundToInt(2 * half / Pitch);
        public static readonly int Bends = Mathf.RoundToInt(Arc / Pitch);

        /// <summary>Uma placa em meia-lua, pousada por cima da seguinte.</summary>
        static void Plate(On k, Vector3 p, Vector3 f)
        {
            const float sag = 0.11f, len = 0.27f;
            int n = Mold.Rough ? 3 : 8;
            var o = new List<Vector2>();
            for (int i = 0; i <= n; i++) { float u = 1 - 2f * i / n; o.Add(new Vector2(u * W, sag * (1 - u * u) - sag / 2 + len / 2)); }
            for (int i = 0; i <= n; i++) { float u = 2f * i / n - 1; o.Add(new Vector2(u * W, sag * (1 - u * u) - sag / 2 - len / 2)); }
            Vector3 up = (Vector3.up - f * 0.06f).normalized, dir = Vector3.ProjectOnPlane(f, up).normalized, side = Vector3.Cross(dir, up);
            k("RealSteel", p + Vector3.up * (T - 0.004f), side, dir, up).Plate(o.ToArray(), -0.004f, 0, 0.0012f, 0.5f);
            // A borda de borracha é outra meia-lua por baixo, que espreita à frente: um cordão a toda a volta pesava dez vezes mais.
            k("RealRubber", p + Vector3.up * (T - 0.004f) + dir * 0.014f, side, dir, up).Plate(o.ToArray(), -0.006f, -0.001f);
            if (!Mold.Rough) foreach (int q in new[] { -1, 1 }) k("RealSteel", p + Vector3.up * (T - 0.0036f) + side * (q * W * 0.55f), side, dir, up).Nut(0, 0.018f, 0.004f);
        }

        /// <summary>As placas de um lado direito, com o zero no meio do lado.</summary>
        public static void Straight(On k, float half)
        {
            int n = Straights(half);
            for (int i = 0; i < n; i++) Plate(k, new Vector3(-half + i * 2 * half / n, 0, 0), Vector3.right);
        }

        /// <summary>As placas da ponta de +X, com o zero no centro da curva.</summary>
        public static void Bend(On k)
        {
            for (int i = 0; i < Bends; i++)
            {
                float a = i * Mathf.PI / Bends;
                Plate(k, new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)), new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
            }
        }

        // ---------- O corpo ----------

        public static void Body(On k, int length)
        {
            float half = Half(length), all = Round(length);
            foreach (int s in new[] { -1, 1 })
            {
                Along(k, "RealBlack", half, R + s * 0.445f, Rc(-0.008f, 0.008f, T - 0.16f, T - 0.012f), 0, all);
                Along(k, "RealAlu", half, R + s * 0.427f, Rc(-0.028f, 0.028f, T - 0.012f, T - 0.002f), 0, all);
                Along(k, "RealYellow", half, R + s * 0.445f, Rc(-0.03f, 0.03f, T - 0.225f, T - 0.16f), 0, all);
            }
            Along(k, "RealBlack", half, R, Rc(-0.42f, 0.42f, T - 0.06f, T - 0.05f), 0, all);
            // Pernas: aos pares, com uma travessa. Mais perto umas das outras do que nos tapetes, porque isto pesa.
            var legs = new List<float> { 2 * half + Arc / 2, 4 * half + Arc * 1.5f };
            int n = Mathf.Max(2, Mathf.RoundToInt(2 * half / 1.7f) + 1);
            for (int i = 0; i < n; i++) { float at = Mathf.Lerp(0.05f, 2 * half - 0.05f, i / (n - 1f)); legs.Add(at); legs.Add(2 * half + Arc + at); }
            foreach (float s in legs)
            {
                foreach (int q in new[] { -1, 1 })
                {
                    var (p, _) = Way(half, s, R + q * 0.445f);
                    Box(k, "RealYellow", p + Vector3.up * ((0.075f + T - 0.225f) / 2), 0.06f, T - 0.3f, 0.06f, 0.005f, 1);
                    Box(k, "RealBlack", p + Vector3.up * 0.075f, 0.064f, 0.008f, 0.064f, 0.002f, 0.5f);
                    Foot(k, p.x, p.z, 0.075f, 0.036f);
                }
                Bar(k, "RealYellow", Way(half, s, R - 0.445f).p + Vector3.up * 0.13f, Way(half, s, R + 0.445f).p + Vector3.up * 0.13f, 0.04f, 0.04f, 0.004f);
            }
            // A ilha, com o motor e o quadro.
            Box(k, "RealFrame", new Vector3(0, T - 0.14f, 0), 2 * half + 0.5f, 0.05f, 0.94f, 0.004f, 1);
            Motor(k, "RealMotorBlue", "RealGrilleBlue", new Vector3(MotorAt(half), T + 0.02f, 0), Vector3.right, 0.1f, 0.44f, 0.12f);
            Box(k, "RealCabinet", new Vector3(CabinetAt(half), T + 0.12f, 0), 0.4f, 0.48f, 0.22f, 0.006f, 1);
            Box(k, "RealBlack", new Vector3(CabinetAt(half), T + 0.12f, -0.112f), 0.34f, 0.42f, 0.006f, 0.003f, 0.4f);
            RealLine.Signal(k, Lamp(half));
        }

        // Entre duas colunas, para não ficarem no sítio de um empurrador.
        static float Between(float half, float want) => -half + Mathf.Floor(want + half) + 0.5f;
        static float MotorAt(float half) => Between(half, -0.4f * half);
        static float CabinetAt(float half) => Between(half, 0.4f * half);
        public static Vector3 Lamp(float half) => new Vector3(CabinetAt(half) + 0.12f, T + 0.36f, 0);

        // ---------- A guarda de fora ----------

        /// <summary>Um troço da guarda, em metros do percurso. Tira-se onde há uma saída ou uma área de carga.</summary>
        public static void Guard(On k, float half, float a, float b)
        {
            Along(k, "RealAlu", half, R + 0.475f, Rc(-0.009f, 0.009f, T + 0.075f, T + 0.125f), a, b);
            Along(k, "RealRubber", half, R + 0.462f, Rc(-0.006f, 0.006f, T + 0.085f, T + 0.115f), a, b);
            int n = Mathf.Max(2, Mathf.RoundToInt((b - a) / 0.6f) + 1);
            for (int i = 0; i < n; i++)
            {
                var (p, f) = Way(half, Mathf.Lerp(a + 0.05f, b - 0.05f, i / (n - 1f)), R + 0.49f);
                k("RealBlack", p + Vector3.up * (T + 0.01f), Vector3.Cross(Vector3.up, f), Vector3.up, f).Plate(Oblong(0.014f, 0.25f, 0.003f, 1), -0.022f, 0.022f, 0.002f, 0.7f);
            }
        }

        // ---------- Uma saída ----------
        // O zero é o meio da ilha à frente da saída, e -Z é para fora.

        /// <summary>Quanto o empurrador estica, e onde está a cara dele quando recolhido.</summary>
        public const float Reach = 0.75f, Face = 0.53f;
        static readonly float RodY = T + 0.09f;

        public static void Pusher(On k)
        {
            Box(k, "RealYellow", new Vector3(0, T + 0.055f, -0.23f), 0.2f, 0.34f, 0.4f, 0.006f, 1);
            Box(k, "RealBlack", new Vector3(0, RodY, -0.435f), 0.13f, 0.13f, 0.02f, 0.003f, 0.6f);
            // O rolo que passa a peça para o tapete da saída.
            Rod(k, "RealPolished", new Vector3(-0.36f, T - 0.012f, -1.482f), new Vector3(0.36f, T - 0.012f, -1.482f), 0.014f, 18);
            // O pé da placa, preso à longarina de fora.
            Box(k, "RealBlack", new Vector3(0.5f, T - 0.19f, -1.485f), 0.09f, 0.11f, 0.02f, 0.003f, 0.6f);
            Bar(k, "RealYellow", new Vector3(0.5f, T - 0.23f, -1.51f), new Vector3(0.5f, 1.0f, -1.51f), 0.04f, 0.04f, 0.004f);
            Box(k, "RealBlack", Board, 0.74f, 0.27f, 0.05f, 0.012f, 0.5f);
        }
        public static readonly Vector3 Board = new Vector3(0.5f, 1.1f, -1.51f);
        public const float BoardWide = 0.74f, BoardHigh = 0.27f;

        /// <summary>O troço do meio do êmbolo, que anda metade.</summary>
        public static void Sleeve(On k) => Rod(k, "RealSatin", new Vector3(0, RodY, -0.03f), new Vector3(0, RodY, -0.45f), 0.031f, 20);

        /// <summary>A cara do empurrador, com o êmbolo e as duas guias.</summary>
        public static void Ram(On k)
        {
            Rod(k, "RealPolished", new Vector3(0, RodY, -0.04f), new Vector3(0, RodY, -0.505f), 0.022f, 20);
            foreach (int q in new[] { -1, 1 }) Rod(k, "RealPolished", new Vector3(q * 0.075f, RodY, -0.04f), new Vector3(q * 0.075f, RodY, -0.505f), 0.009f, 12);
            Box(k, "RealAlu", new Vector3(0, T + 0.1f, -0.51f), 0.56f, 0.17f, 0.016f, 0.004f, 1);
            Box(k, "RealRubber", new Vector3(0, T + 0.1f, -0.524f), 0.54f, 0.15f, 0.012f, 0.004f, 0.5f);
        }

        /// <summary>A tira de cor por baixo do nome, dos dois lados da placa.</summary>
        public static void Strip(On k, string paint)
        {
            foreach (int q in new[] { -1, 1 }) Box(k, paint, Board + new Vector3(0, -0.11f, q * 0.027f), 0.68f, 0.022f, 0.006f, 0.002f, 0.2f);
        }

        // ---------- A área de carga ----------

        /// <summary>A mesa de rolos. O zero é o meio dela, como nas entradas, e +Z é para o oval.</summary>
        public static void Table(On k, System.Action<Vector3> shift)
        {
            const float z0 = -1f, z1 = 0.97f, w = 1.4f, y = T - 0.07f, mid = (z0 + z1) / 2;
            foreach (int q in new[] { -1, 1 })
            {
                Box(k, "RealTeal", new Vector3(q * w, y, mid), 0.06f, 0.11f, z1 - z0, 0.004f, 1);
                Box(k, "RealTeal", new Vector3(0, y - 0.03f, q < 0 ? z0 + 0.02f : z1 - 0.02f), 2 * w, 0.07f, 0.04f, 0.004f, 1);
                Box(k, "RealYellow", new Vector3(q * w, y, z0 + 0.03f), 0.09f, 0.14f, 0.09f, 0.006f, 1);
                foreach (float z in new[] { z0 + 0.12f, z1 - 0.12f })
                {
                    Box(k, "RealTeal", new Vector3(q * w, (y - 0.05f + 0.075f) / 2, z), 0.06f, y - 0.125f, 0.06f, 0.005f, 1);
                    Foot(k, q * w, z, 0.075f, 0.036f);
                }
                Box(k, "RealTeal", new Vector3(q * w, 0.13f, mid), 0.04f, 0.04f, z1 - z0 - 0.3f, 0.004f, 1);
            }
            Box(k, "RealTeal", new Vector3(0, y - 0.02f, mid), 0.03f, 0.07f, z1 - z0, 0.003f, 1);
            Motor(k, "RealMotorBlue", "RealGrilleBlue", new Vector3(0.5f, 0.2f, 0), Vector3.right, 0.06f, 0.26f, 0.07f);
            for (float z = z0 + 0.05f; z < z1 - 0.03f; z += 0.092f)
                foreach (int q in new[] { -1, 1 }) { shift(new Vector3(q * 0.69f, T - 0.026f, z)); RealSorter.Roller(k, 0.655f); }
            shift(Vector3.zero);
        }

        public static void Load(Transform root)
        {
            var g = new Part.Group();
            Part.Get("Área de carga", (Link k) => Table(k.On, at => k.at = at)).Show(root, g);
            g.Close(root.gameObject);
        }
    }

    /// <summary>O modelo de um tapete oval na fábrica, com o que mexe: as placas, os empurradores e a luz.</summary>
    sealed class OvalBody
    {
        readonly Transform t;
        readonly int length;
        readonly float half;
        readonly Transform[] straights = new Transform[2], bends = new Transform[2], lamps = new Transform[3];
        /// <summary>A guarda de fora: um troço por coluna de cada lado, e os três de cada ponta.</summary>
        readonly Dictionary<(int side, int col), GameObject> guards = new Dictionary<(int, int), GameObject>();
        internal readonly List<ExitBody> exits = new List<ExitBody>();
        float turn;
        bool stale = true;
        internal int Lamp { get; private set; } = -1;

        internal OvalBody(Transform root, int length)
        {
            this.length = length;
            half = RealOval.Half(length);
            t = new GameObject("Modelo").transform;
            t.SetParent(root, false);
            t.gameObject.layer = root.gameObject.layer;
            var g = new Part.Group();
            Transform Show(string n, System.Action<Link> make) => Part.Get("Oval, " + n, make).Show(t, g);
            Show("corpo " + length, k => RealOval.Body(k.On, length));
            for (int i = 0; i < 2; i++) (straights[i], bends[i]) = (Show("lado " + length, k => RealOval.Straight(k.On, half)), Show("ponta", k => RealOval.Bend(k.On)));
            for (int i = 0; i < 3; i++)
            {
                int w = i;
                lamps[i] = Show("luz " + i, k => RealLine.Glow(k.On, w));
                lamps[i].localPosition = RealOval.Lamp(half);
            }
            Move();
            g.Close(t.gameObject);
            foreach (var l in lamps) l.gameObject.SetActive(false);
            // Os troços moldam-se no oval mais pequeno, que é igual nas pontas, e põem-se no sítio.
            const float small = 1.5f;
            for (int side = 0; side < 2; side++)
            {
                var spin = Quaternion.Euler(0, side * 180, 0);
                void Put(int s, int col, string n, float a, float b, float x)
                {
                    var o = new GameObject("Guarda").transform;
                    o.SetParent(t, false);
                    o.gameObject.layer = t.gameObject.layer;
                    (o.localRotation, o.localPosition) = (spin, spin * new Vector3(x, 0, 0));
                    var own = new Part.Group();
                    Part.Get("Oval, guarda " + n, k => RealOval.Guard(k.On, small, a, b)).Show(o, own);
                    own.Close(o.gameObject);
                    guards[(s, col)] = o.gameObject;
                }
                // A frente é o lado 0 e o fundo o 2; as pontas são o 1 e o 3. As colunas do fundo contam-se ao contrário, porque o troço roda.
                int Col(int c) => side == 0 ? c : length - 1 - c;
                Put(side * 2, Col(1), "princípio", -0.5f, 0.5f, small - half);
                Put(side * 2, Col(length - 2), "fim", 2 * small - 0.5f, 2 * small + 0.5f, half - small);
                for (int c = 2; c <= length - 3; c++) Put(side * 2, Col(c), "direita", 0.5f, 1.5f, -half + (c - 1) - (-small + 1));
                float a0 = 2 * small, tip = 0.36f, m = a0 + RealOval.Arc / 2;
                Put(side * 2 + 1, -1, "curva a", a0 + 0.5f, m - tip, half - small);
                Put(side * 2 + 1, 0, "curva b", m - tip, m + tip, half - small);
                Put(side * 2 + 1, 1, "curva c", m + tip, a0 + RealOval.Arc - 0.5f, half - small);
            }
            t.gameObject.AddComponent<OvalLook>().body = this;
        }

        internal void Open(HashSet<(int, int)> gaps) { foreach (var p in guards) { bool on = !gaps.Contains(p.Key); if (p.Value.activeSelf != on) p.Value.SetActive(on); } }

        /// <summary>O que o tapete andou, e a luz: 0 verde, 1 amarela, 2 vermelha, -1 apagada.</summary>
        internal void Set(float turn, int lamp)
        {
            if (this.turn != turn) (this.turn, stale) = (turn, true);
            if (Lamp == lamp) return;
            Lamp = lamp;
            for (int i = 0; i < 3; i++) lamps[i].gameObject.SetActive(i == lamp);
        }

        internal void Look()
        {
            foreach (var e in exits) stale |= e.stale;
            if (!stale || Crowd.Sight(t.TransformPoint(new Vector3(0, 0.6f, 0)), length / 2f + 0.6f) == float.PositiveInfinity) return;
            stale = false;
            Move();
            foreach (var e in exits) e.Move();
        }

        void Move()
        {
            // As placas repetem-se: chega andar um passo e voltar atrás.
            int n = RealOval.Straights(half);
            float step = 2 * half / n, on = Mathf.Repeat(turn / step, 1), a = -on * 180f / RealOval.Bends;
            for (int i = 0; i < 2; i++)
            {
                var spin = Quaternion.Euler(0, i * 180, 0);
                straights[i].localRotation = spin;
                straights[i].localPosition = spin * new Vector3(on * step, 0, -RealOval.R);
                bends[i].localPosition = spin * new Vector3(half, 0, 0);
                bends[i].localRotation = spin * Quaternion.Euler(0, a, 0);
            }
        }

        internal ExitBody Exit(Vector3 at, Quaternion turn)
        {
            var e = new ExitBody(t, at, turn);
            exits.Add(e);
            return e;
        }
    }

    /// <summary>O empurrador e a placa de uma saída.</summary>
    sealed class ExitBody
    {
        internal readonly Transform t;
        readonly Transform ram, sleeve;
        Transform sign;
        string text;
        float reach;
        internal bool stale = true;

        internal ExitBody(Transform parent, Vector3 at, Quaternion turn)
        {
            t = new GameObject("Saída").transform;
            t.SetParent(parent, false);
            t.gameObject.layer = parent.gameObject.layer;
            (t.localPosition, t.localRotation) = (at, turn);
            var g = new Part.Group();
            Part.Get("Oval, empurrador", k => RealOval.Pusher(k.On)).Show(t, g);
            sleeve = Part.Get("Oval, manga", k => RealOval.Sleeve(k.On)).Show(t, g);
            ram = Part.Get("Oval, êmbolo", k => RealOval.Ram(k.On)).Show(t, g);
            g.Close(t.gameObject);
        }

        internal void Push(float to) { if (reach != to) (reach, stale) = (to, true); }
        internal void Move()
        {
            stale = false;
            (ram.localPosition, sleeve.localPosition) = (new Vector3(0, 0, -reach), new Vector3(0, 0, -reach / 2));
        }

        /// <summary>O nome do material na placa, dos dois lados, e a tira com a cor dele.</summary>
        internal void Say(string text, string paint)
        {
            if (this.text == text + paint) return;
            this.text = text + paint;
            if (sign) Kit.DestroyTree(sign.gameObject);
            sign = new GameObject("Nome").transform;
            sign.SetParent(t, false);
            sign.gameObject.layer = t.gameObject.layer;
            var g = new Part.Group();
            Part.Get("Oval, tira " + paint, k => RealOval.Strip(k.On, paint)).Show(sign, g);
            g.Close(sign.gameObject);
            var art = Stencil.Text(text);
            float high = Mathf.Min(0.19f, 0.68f / Mathf.Max(0.1f, art.aspect));
            foreach (int q in new[] { -1, 1 })
            {
                var o = Stencil.Show(art, sign, RealOval.Board + new Vector3(0, 0.02f, q * 0.0275f), Quaternion.Euler(0, q < 0 ? 0 : 180, 0) * Quaternion.Euler(-90, 0, 0), high, Color.white, false);
                o.layer = t.gameObject.layer;
            }
        }

        internal void Drop() => Kit.DestroyTree(t.gameObject);
    }

    /// <summary>Acerta o desenho do tapete oval uma vez por imagem.</summary>
    public sealed class OvalLook : MonoBehaviour
    {
        internal OvalBody body;
        void LateUpdate() => body?.Look();
    }
}
