using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>O que se passou num dia numa zona.</summary>
    [Serializable]
    public sealed class ZoneDay
    {
        /// <summary>Peças acabadas pelas máquinas da zona.</summary>
        public int made;
        /// <summary>Luz gasta, em euros.</summary>
        public double light;
        /// <summary>Segundos de máquina: parados e ao todo.</summary>
        public double stopped, watched;
        /// <summary>Parte do tempo com as máquinas paradas, ou -1 se não há máquinas.</summary>
        public double Idle => watched > 0 ? stopped / watched : -1;
    }

    /// <summary>Um retângulo da fábrica com nome e cor.</summary>
    [Serializable]
    public sealed class ZoneData
    {
        public int id;
        public string name;
        /// <summary>Número em Zones.Colors.</summary>
        public int color;
        public int level;
        public Vector2Int at, size;
        public ZoneDay today = new ZoneDay(), last = new ZoneDay();

        public RectInt Rect { get => new RectInt(at, size); set => (at, size) = (value.position, value.size); }
        public bool Has(Vector2Int cell) => FactoryGrid.Level(cell) == level && Rect.Contains(new Vector2Int(FactoryGrid.Ground(cell).x, FactoryGrid.Z(cell)));
    }

    /// <summary>Os números ficam no ficheiro: os novos entram no fim.</summary>
    public enum MarkKind { Faixa, Seta, Simbolo, Placa }

    /// <summary>
    /// Uma marcação do chão ou uma placa de pé. A seta e o símbolo ficam numa célula. A faixa e a placa ficam nos cantos
    /// das células, e o canto (x, z) é o de baixo à esquerda da célula (x, z): assim não tocam no que está montado.
    /// </summary>
    [Serializable]
    public sealed class MarkData
    {
        public int id, kind, level;
        public Vector2Int at, to;
        public int rot, color;
        /// <summary>Estilo da faixa, ou número do símbolo.</summary>
        public int style;
        public string text;

        public MarkKind Kind => (MarkKind)kind;
        public bool OnCorner => Kind == MarkKind.Faixa || Kind == MarkKind.Placa;
        public int Length => Mathf.Abs(to.x - at.x) + Mathf.Abs(to.y - at.y);
        public int Price => Kind switch { MarkKind.Faixa => Length * Balance.StripePrice, MarkKind.Placa => Balance.PostPrice, _ => Balance.StencilPrice };
        public MarkData Copy() => (MarkData)MemberwiseClone();
    }

    /// <summary>Zonas com nome, marcações e placas. Não ocupam células.</summary>
    public sealed class Zones
    {
        /// <summary>Cores das marcações, pelo número na paleta. As novas entram no fim.</summary>
        public static readonly (string name, int pal)[] Colors =
        {
            ("Amarelo", Pal.Yellow), ("Branco", Pal.Cream), ("Vermelho", Pal.Red), ("Azul", Pal.Blue), ("Verde", Pal.Green), ("Laranja", Pal.Orange), ("Roxo", Pal.Purple), ("Preto", Pal.Charcoal)
        };
        public static readonly string[] Styles = { "Contínua", "Tracejada", "Às riscas" };
        /// <summary>Números e ícones que se podem pintar. Os novos entram no fim.</summary>
        public static readonly string[] Symbols = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "saw", "drill", "press", "lathe", "mould", "join", "paint", "box", "truck", "warn" };
        static readonly string[] symbolNames = { "Corte", "Furar", "Prensa", "Torno", "Molde", "Montagem", "Tinta", "Material", "Camião", "Perigo" };
        public static string SymbolName(int i) => i < 10 ? "Número " + i : symbolNames[i - 10];
        public const int NameLength = 24;

        readonly Game game;
        public readonly List<ZoneData> all = new List<ZoneData>();
        public readonly List<MarkData> marks = new List<MarkData>();
        readonly Dictionary<object, GameObject> shown = new Dictionary<object, GameObject>();
        string holes = "";

        public Zones(Game game) => this.game = game;

        public ZoneData Of(Entity e) => all.Find(z => z.Has(e.cells[0]));

        public string NewName()
        {
            for (int i = 1; ; i++) if (!all.Exists(z => z.name == "Zona " + i)) return "Zona " + i;
        }

        static bool Colour(int c) => c >= 0 && c < Colors.Length;

        /// <summary>Porque é que não pode haver uma zona aqui. Null se pode.</summary>
        public string Refuse(int level, RectInt r)
        {
            foreach (var c in r.allPositionsWithin) if (!FloorPlan.Covers(level, c)) return "A zona tem de ficar toda dentro da fábrica.";
            var other = all.Find(z => z.level == level && z.Rect.Overlaps(r));
            return other != null ? $"Aqui já está a zona \"{other.name}\"." : null;
        }

        /// <summary>Esta marcação pode ficar onde está?</summary>
        public static bool Fits(MarkData m)
        {
            if (m.level < 0 || m.level >= FactoryGrid.Levels) return false;
            if (!m.OnCorner) return FloorPlan.Covers(m.level, m.at);
            bool Touches(Vector2Int p) => FloorPlan.Covers(m.level, p) || FloorPlan.Covers(m.level, p - Vector2Int.one) || FloorPlan.Covers(m.level, p - Vector2Int.right) || FloorPlan.Covers(m.level, p - Vector2Int.up);
            if (m.Kind == MarkKind.Placa) return Touches(m.at);
            if (m.Length == 0 || (m.at.x != m.to.x && m.at.y != m.to.y)) return false;
            var start = Vector2Int.Min(m.at, m.to);
            var way = m.at.y == m.to.y ? Vector2Int.right : Vector2Int.up;
            // Cada troço tem de ter chão de um dos lados.
            for (int i = 0; i < m.Length; i++) if (!FloorPlan.Covers(m.level, start + way * i) && !FloorPlan.Covers(m.level, start + way * i - new Vector2Int(way.y, way.x))) return false;
            return true;
        }

        public static bool Sound(MarkData m) => Enum.IsDefined(typeof(MarkKind), m.kind) && Colour(m.color) && m.style >= 0 && m.style < (m.Kind == MarkKind.Simbolo ? Symbols.Length : Styles.Length) && m.Length < 1000;
        public static bool Sound(ZoneData z) => Colour(z.color) && z.size.x > 0 && z.size.y > 0 && z.size.x < 1000 && z.size.y < 1000;

        // ---------- Pôr e tirar ----------

        public void Add(ZoneData z)
        {
            if (z.id <= 0) z.id = game.grid.NewId(); else game.grid.Seen(z.id);
            all.Add(z);
            Show(z);
        }

        public void Remove(ZoneData z) { all.Remove(z); Hide(z); }

        public void Add(MarkData m)
        {
            if (m.id <= 0) m.id = game.grid.NewId(); else game.grid.Seen(m.id);
            // Uma no mesmo sítio dá lugar à nova.
            bool Same(MarkData o) => o.level == m.level && o.at == m.at && o.OnCorner == m.OnCorner && o.Kind == MarkKind.Faixa == (m.Kind == MarkKind.Faixa) && (m.Kind != MarkKind.Faixa || o.to == m.to);
            foreach (var old in marks.FindAll(Same)) Remove(old);
            marks.Add(m);
            Show(m);
        }

        public void Remove(MarkData m) { marks.Remove(m); Hide(m); }

        /// <summary>As marcações que ficam inteiras dentro deste retângulo.</summary>
        public List<MarkData> Within(int level, RectInt r)
        {
            bool In(MarkData m, Vector2Int p) => m.OnCorner ? p.x >= r.xMin && p.x <= r.xMax && p.y >= r.yMin && p.y <= r.yMax : r.Contains(p);
            return marks.FindAll(m => m.level == level && In(m, m.at) && (m.Kind != MarkKind.Faixa || In(m, m.to)));
        }

        /// <summary>A marcação mais perto deste ponto do chão, ou null.</summary>
        public MarkData Near(int level, Vector2 p)
        {
            MarkData best = null;
            float least = 0.5f;
            foreach (var m in marks)
            {
                if (m.level != level) continue;
                Vector2 a = m.at, b = m.Kind == MarkKind.Faixa ? m.to : m.at;
                if (m.OnCorner) (a, b) = (a - Vector2.one * 0.5f, b - Vector2.one * 0.5f);
                var ab = b - a;
                float d = (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude))).magnitude;
                if (d < least) (best, least) = (m, d);
            }
            return best;
        }

        public void Load(List<ZoneData> zones, List<MarkData> old, Func<int, int> id)
        {
            foreach (var z in zones) if (Sound(z) && z.level >= 0 && z.level < FactoryGrid.Levels && Refuse(z.level, z.Rect) == null) { z.id = id(z.id); Add(z); }
            foreach (var m in old) if (Sound(m) && Fits(m)) { m.id = id(m.id); Add(m); }
        }

        /// <summary>A fábrica mudou: o que ficou sem chão desaparece, e uma zona cortada encolhe.</summary>
        public void Fit()
        {
            foreach (var m in marks.FindAll(m => !Fits(m))) Remove(m);
            foreach (var z in all.ToList())
            {
                if (z.level >= FactoryGrid.Levels) { Remove(z); continue; }
                int Bad(RectInt s) { int n = 0; foreach (var c in s.allPositionsWithin) if (!FloorPlan.Covers(z.level, c)) n++; return n; }
                var r = z.Rect;
                if (Bad(r) == 0) continue;
                while (r.width > 0 && r.height > 0 && Bad(r) > 0)
                {
                    // Corta a borda que tem mais falta de chão.
                    var cuts = new[] { new RectInt(r.x + 1, r.y, r.width - 1, r.height), new RectInt(r.x, r.y, r.width - 1, r.height), new RectInt(r.x, r.y + 1, r.width, r.height - 1), new RectInt(r.x, r.y, r.width, r.height - 1) };
                    int had = Bad(r);
                    r = cuts.OrderByDescending(c => (had - Bad(c)) / (float)(r.width * r.height - c.width * c.height)).First();
                }
                if (r.width < 1 || r.height < 1) { Remove(z); continue; }
                z.Rect = r;
                Show(z);
            }
            // Por cima do buraco de um elevador não há tinta.
            string now = string.Join(" ", game.grid.entities.OfType<LiftStation>().Select(l => l.id + ":" + l.Levels + ":" + l.origin + ":" + l.rot).Concat(game.grid.entities.OfType<BufferRack>().Select(r => r.id + ":" + r.cell + ":" + r.rot + ":" + r.cells.Count)));
            if (now == holes) return;
            holes = now;
            foreach (var z in all) if (z.level > 0) Show(z);
            foreach (var m in marks) if (m.level > 0) Show(m);
        }

        // ---------- O que se passa em cada zona ----------

        /// <summary>Luz que a zona está a gastar, em euros por dia.</summary>
        public double LightOf(ZoneData z)
        {
            double sum = 0;
            foreach (var p in z.Rect.allPositionsWithin)
            {
                var c = FactoryGrid.On(z.level, p);
                if (FactoryGrid.Inside(c) && !game.power.IsOff(c)) sum += Balance.CellLight * Balance.Floors[game.floors[c]].light;
            }
            foreach (var e in game.grid.entities) if (!e.off && z.Has(e.cells[0])) sum += Accounts.Of(e, Accounts.Working(e)).light * Balance.Floors[game.floors[e.cells[0]]].light;
            return sum;
        }

        /// <summary>Soma um bocado do dia às zonas: part é a parte do dia, seconds o tempo de jogo.</summary>
        public void Step(double part, double seconds)
        {
            CountMade();
            foreach (var z in all)
            {
                z.today.light += LightOf(z) * part;
                foreach (var e in game.grid.entities)
                {
                    if (!(e is Machine) || !z.Has(e.cells[0])) continue;
                    z.today.watched += seconds;
                    if (e.off || !Accounts.Working(e)) z.today.stopped += seconds;
                }
            }
        }

        /// <summary>Passa para as zonas as peças que as máquinas acabaram desde a última vez.</summary>
        public void CountMade()
        {
            foreach (var e in game.grid.entities)
            {
                if (!(e is Machine m)) continue;
                int n = m.TakeMade();
                if (n > 0 && Of(m) is ZoneData z) z.today.made += n;
            }
        }

        public void CloseDay()
        {
            CountMade();
            foreach (var z in all) (z.last, z.today) = (z.today, new ZoneDay());
        }

        // ---------- Desenho ----------

        void Hide(object o)
        {
            if (shown.TryGetValue(o, out var go) && go) Kit.DestroyTree(go);
            shown.Remove(o);
        }

        public void Show(ZoneData z) { Hide(z); shown[z] = Draw(z, game.world); }
        internal void Show(MarkData m) { Hide(m); shown[m] = Draw(m, game.world); }

        bool Hole(int level, Vector2Int cell) => level > 0 && (game.grid[FactoryGrid.On(level, cell)] is LiftStation || game.grid[FactoryGrid.On(level, cell)] is BufferRack r && r.Pierces(level));

        static GameObject Root(string name, Transform parent, int level, int id)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            // Alturas um pouco diferentes, para duas faixas cruzadas não tremerem.
            go.transform.localPosition = new Vector3(0, level * Lift.LevelHeight + 0.0095f + id % 5 * 0.0006f, 0);
            return go;
        }

        static Color Ink(int color) => Colors[color].pal is Pal.Yellow or Pal.Cream or Pal.Orange ? Pal.Get(Pal.Charcoal) : new Color(0.96f, 0.96f, 0.94f);

        /// <summary>Uma faixa entre dois cantos, aos bocados de uma célula para não passar por cima dos buracos.</summary>
        void Stripe(Paint p, int level, Vector2Int a, Vector2Int b, int style, Color color, float shift, float cut)
        {
            var way = new Vector2Int(Math.Sign(b.x - a.x), Math.Sign(b.y - a.y));
            if (way.x < 0 || way.y < 0) { (a, b) = (b, a); way = -way; }
            int n = (b - a).x + (b - a).y;
            for (int i = 0; i < n; i++)
            {
                var c = a + way * i;
                // As duas células de cada lado do troço.
                if (Hole(level, c) && Hole(level, way.x > 0 ? c - Vector2Int.up : c - Vector2Int.right)) continue;
                float from = i == 0 ? cut : 0, to = i == n - 1 ? 1 - cut : 1;
                p.Band(new Vector2(c.x - 0.5f, c.y - 0.5f), way, from, to, shift, style, color);
            }
        }

        GameObject Draw(ZoneData z, Transform parent)
        {
            var go = Root("Zona: " + z.name, parent, z.level, z.id);
            var color = Pal.Get(Colors[z.color].pal);
            var r = z.Rect;
            var p = new Paint();
            const float inset = 0.1f;
            Vector2Int sw = r.min, se = new Vector2Int(r.xMax, r.yMin), nw = new Vector2Int(r.xMin, r.yMax), ne = r.max;
            Stripe(p, z.level, sw, se, 0, color, inset, inset - 0.05f);
            Stripe(p, z.level, nw, ne, 0, color, -inset, inset - 0.05f);
            Stripe(p, z.level, sw, nw, 0, color, -inset, inset + 0.05f);
            Stripe(p, z.level, se, ne, 0, color, inset, inset + 0.05f);
            p.Show(go.transform);
            var art = Stencil.Text(z.name);
            // O nome pintado, no canto da frente.
            float tall = Mathf.Min(0.9f, (r.width - 0.4f) / art.aspect);
            Stencil.Show(art, go.transform, new Vector3(r.xMin - 0.5f + 0.22f + tall * art.aspect / 2, 0.001f, r.yMin - 0.5f + 0.14f + tall / 2), Quaternion.identity, tall, color, true);
            Hang(z, art, go.transform);
            FactoryGrid.Paint(go, z.level);
            return go;
        }

        /// <summary>A placa pendurada numa trave, por cima do fundo da zona. Os postes ficam nos cantos das células.</summary>
        static void Hang(ZoneData z, Stencil.Art art, Transform parent)
        {
            const float top = 2.3f, high = 0.74f, y = 1.82f;
            var r = z.Rect;
            float text = 0.76f, wide = text * art.aspect + 0.16f;
            int span = Mathf.Clamp(Mathf.CeilToInt(wide + 0.2f), 1, r.width);
            if (wide > span - 0.16f) { wide = span - 0.16f; text = (wide - 0.12f) / art.aspect; }
            float x0 = r.xMin - 0.5f + (r.width - span) / 2, x1 = x0 + span, line = r.yMax - 0.5f, mid = (x0 + x1) / 2;
            var k = new Kit();
            foreach (float x in new[] { x0, x1 })
            {
                k.Cyl(new Vector3(x, 0, line), 0.085f, 0.085f, 0.025f, 12, Pal.SteelDark);
                k.Rod(new Vector3(x, 0.02f, line), new Vector3(x, top, line), 0.028f, 10, Pal.SteelDark);
            }
            k.Box(new Vector3(mid, top, line), new Vector3(span + 0.1f, 0.06f, 0.06f), Pal.SteelDark, 0.01f);
            foreach (int s in new[] { -1, 1 }) k.Rod(new Vector3(mid + s * wide * 0.36f, y + high / 2 - 0.01f, line), new Vector3(mid + s * wide * 0.36f, top, line), 0.009f, 6, Pal.Steel);
            k.Box(new Vector3(mid, y, line), new Vector3(wide + 0.05f, high + 0.05f, 0.026f), Pal.Steel, 0.008f);
            k.Box(new Vector3(mid, y, line), new Vector3(wide, high, 0.04f), Colors[z.color].pal, 0.008f);
            k.Build("Placa suspensa", parent);
            foreach (int s in new[] { -1, 1 })
                Stencil.Show(art, parent, new Vector3(mid, y, line + s * 0.0225f), Quaternion.Euler(0, s < 0 ? 0 : 180, 0) * Quaternion.Euler(-90, 0, 0), text, Ink(z.color), false);
        }

        /// <summary>Desenha uma marcação. Serve também para a mostrar na mão, antes de a pôr.</summary>
        public GameObject Draw(MarkData m, Transform parent)
        {
            var go = Root(m.Kind.ToString(), parent, m.level, m.id);
            var color = Pal.Get(Colors[m.color].pal);
            var p = new Paint();
            switch (m.Kind)
            {
                case MarkKind.Faixa:
                    Stripe(p, m.level, m.at, m.to, m.style, color, 0, -0.05f);
                    break;
                case MarkKind.Seta when !Hole(m.level, m.at):
                    var turn = Dir.Yaw(m.rot);
                    Vector2 T(float x, float z) { var q = turn * new Vector3(x, 0, z); return new Vector2(m.at.x + q.x, m.at.y + q.z); }
                    p.Poly(color, T(-0.3f, 0.04f), T(0, 0.42f), T(0.3f, 0.04f));
                    p.Poly(color, T(-0.1f, -0.42f), T(-0.1f, 0.04f), T(0.1f, 0.04f), T(0.1f, -0.42f));
                    break;
                case MarkKind.Simbolo when !Hole(m.level, m.at):
                    var art = m.style < 10 ? Stencil.Text(Symbols[m.style]) : Stencil.Symbol(Symbols[m.style]);
                    Stencil.Show(art, go.transform, new Vector3(m.at.x, 0, m.at.y), Dir.Yaw(m.rot), m.style < 10 ? 1.15f : 0.86f, color, true);
                    break;
                case MarkKind.Placa:
                    Post(m, go.transform);
                    break;
            }
            p.Show(go.transform);
            FactoryGrid.Paint(go, m.level);
            return go;
        }

        /// <summary>Parte um texto comprido em duas linhas, no espaço mais ao meio.</summary>
        static string Wrapped(string text)
        {
            if (text.Length < 11) return text;
            int best = -1;
            for (int i = 1; i < text.Length - 1; i++) if (text[i] == ' ' && (best < 0 || Mathf.Abs(i - text.Length / 2) < Mathf.Abs(best - text.Length / 2))) best = i;
            return best < 0 ? text : text.Substring(0, best) + "\n" + text.Substring(best + 1);
        }

        const float PostHigh = 0.46f, PostUp = 1.12f;
        static Stencil.Art PostArt(MarkData m, out float text, out float wide)
        {
            var art = Stencil.Text(Wrapped(string.IsNullOrWhiteSpace(m.text) ? "Aviso" : m.text.Trim()));
            text = Mathf.Min(PostHigh - 0.06f, 1.3f / art.aspect);
            wide = Mathf.Max(0.5f, text * art.aspect + 0.12f);
            return art;
        }

        /// <summary>Os cantos da chapa de uma placa de pé, com o meio no chão em baixo dela e virada como ela.</summary>
        internal static (Vector3 foot, Quaternion turn, Vector3 low, Vector3 high) PostBox(MarkData m)
        {
            PostArt(m, out _, out float wide);
            return (new Vector3(m.at.x - 0.5f, m.level * Lift.LevelHeight, m.at.y - 0.5f), Dir.Yaw(m.rot), new Vector3(-wide / 2 - 0.03f, PostUp - PostHigh / 2 - 0.03f, -0.05f), new Vector3(wide / 2 + 0.03f, PostUp + PostHigh / 2 + 0.03f, 0.05f));
        }

        /// <summary>A placa de pé em que este raio bate primeiro, na chapa ou no poste, ou null.</summary>
        public MarkData PostAt(Ray ray, int level, out float far)
        {
            MarkData best = null;
            far = float.MaxValue;
            foreach (var m in marks)
            {
                if (m.Kind != MarkKind.Placa || m.level != level) continue;
                var (foot, turn, low, high) = PostBox(m);
                var back = Quaternion.Inverse(turn);
                var r = new Ray(back * (ray.origin - foot), back * ray.direction);
                var plate = new Bounds((low + high) / 2, high - low);
                var pole = new Bounds(new Vector3(0, low.y / 2, 0), new Vector3(0.16f, low.y, 0.16f));
                if (plate.IntersectRay(r, out float d) | pole.IntersectRay(r, out float e)) { d = Mathf.Min(plate.IntersectRay(r) ? d : far, pole.IntersectRay(r) ? e : far); if (d < far) (best, far) = (m, d); }
            }
            return best;
        }

        static void Post(MarkData m, Transform parent)
        {
            const float high = PostHigh, y = PostUp;
            var root = new GameObject("Placa de pé").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(m.at.x - 0.5f, 0, m.at.y - 0.5f);
            root.localRotation = Dir.Yaw(m.rot);
            var art = PostArt(m, out float text, out float wide);
            var k = new Kit();
            k.Cyl(Vector3.zero, 0.15f, 0.13f, 0.03f, 16, Pal.Charcoal);
            k.Rod(new Vector3(0, 0.02f, 0), new Vector3(0, y + high / 2 - 0.04f, 0), 0.022f, 10, Pal.Steel);
            k.Box(new Vector3(0, y, 0), new Vector3(wide + 0.04f, high + 0.04f, 0.052f), Pal.Steel, 0.01f);
            k.Box(new Vector3(0, y, 0), new Vector3(wide, high, 0.064f), Colors[m.color].pal, 0.01f);
            k.Build("Suporte", root);
            foreach (int s in new[] { -1, 1 })
                Stencil.Show(art, root, new Vector3(0, y, s * 0.0345f), Quaternion.Euler(0, s < 0 ? 0 : 180, 0) * Quaternion.Euler(-90, 0, 0), text, Ink(m.color), false);
        }

        /// <summary>Tinta no chão: formas planas com o mesmo material das faixas, que se gasta onde os pneus passam.</summary>
        sealed class Paint
        {
            static Material mat;
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Color> tint = new List<Color>();
            readonly List<int> tr = new List<int>();

            static Material Mat
            {
                get
                {
                    if (mat) return mat;
                    mat = Mats.Copy("FloorResin");
                    // A cor não depende do chão que está por baixo, e a tinta é mais baça do que a resina.
                    mat.SetFloat("_Mirror", 0);
                    mat.SetFloat("_Smoothness", mat.GetFloat("_Smoothness") * 0.65f);
                    mat.SetShaderPassEnabled("DepthOnly", false);
                    mat.SetShaderPassEnabled("DepthNormals", false);
                    return mat;
                }
            }

            /// <summary>Uma forma sem reentrâncias.</summary>
            public void Poly(Color color, params Vector2[] p)
            {
                if (p.Length < 3) return;
                float area = 0;
                for (int i = 0; i < p.Length; i++) { var q = p[(i + 1) % p.Length]; area += p[i].x * q.y - q.x * p[i].y; }
                if (Mathf.Abs(area) < 1e-5f) return;
                if (area > 0) Array.Reverse(p);
                var c = color.linear;
                // Alfa 0 quer dizer tinta.
                c.a = 0;
                int b = v.Count;
                foreach (var q in p) { v.Add(new Vector3(q.x, 0, q.y)); tint.Add(c); }
                for (int i = 2; i < p.Length; i++) tr.AddRange(new[] { b, b + i - 1, b + i });
            }

            /// <summary>Um troço de faixa, de from a to ao longo de way. O shift anda para a esquerda de quem segue em frente.</summary>
            public void Band(Vector2 origin, Vector2 way, float from, float to, float shift, int style, Color color)
            {
                var side = new Vector2(-way.y, way.x);
                float half = style == 2 ? 0.1f : 0.05f;
                void Part(float a0, float a1, float b0, float b1, Color c)
                {
                    // a é a borda da direita e b a da esquerda. Corta o que passar das pontas.
                    var p = new List<Vector2> { new Vector2(a0, -half), new Vector2(b0, half), new Vector2(b1, half), new Vector2(a1, -half) };
                    foreach (var (limit, s) in new[] { (from, 1f), (to, -1f) })
                    {
                        var next = new List<Vector2>();
                        for (int i = 0; i < p.Count; i++)
                        {
                            Vector2 u = p[i], w = p[(i + 1) % p.Count];
                            float du = (u.x - limit) * s, dw = (w.x - limit) * s;
                            if (du >= 0) next.Add(u);
                            if (du >= 0 != dw >= 0) next.Add(Vector2.Lerp(u, w, du / (du - dw)));
                        }
                        p = next;
                        if (p.Count < 3) return;
                    }
                    Poly(c, p.Select(q => origin + way * q.x + side * (q.y + shift)).ToArray());
                }
                if (style == 0) Part(from, to, from, to, color);
                else if (style == 1) Part(0.22f, 0.78f, 0.22f, 0.78f, color);
                else
                {
                    var dark = color.grayscale < 0.3f ? Pal.Get(Pal.Yellow) : Pal.Get(Pal.Charcoal);
                    for (int i = -2; i < 5; i++) { float a = i * 0.25f; Part(a, a + 0.25f, a + 0.2f, a + 0.45f, (i & 1) == 0 ? color : dark); }
                }
            }

            public void Show(Transform parent)
            {
                if (tr.Count == 0) return;
                var m = new Mesh { name = "Tinta" };
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetNormals(v.ConvertAll(_ => Vector3.up));
                m.SetUVs(0, v.ConvertAll(q => new Vector2(q.x + 0.5f, q.z + 0.5f) / 4));
                m.SetColors(tint);
                m.SetTriangles(tr, 0);
                Kit.Show("Tinta", parent, m, Mat).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
