using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O armazém das estantes visto de fora: uma sala fechada, com portas de tiras por onde entram e saem as empilhadoras.
    /// Enquanto está fechada, as estantes, as cargas, o pátio e as empilhadoras lá dentro não se desenham nem fazem sombra.
    /// O trabalho delas continua igual: isto só mexe no que se vê.
    /// </summary>
    public sealed class StoreRoom
    {
        public const float High = 3.6f;
        const float DoorHigh = 2.85f, Thick = 0.1f;
        /// <summary>A esta distância de uma porta, uma empilhadora já pode espreitar por ela.</summary>
        const float Peek = 2.8f;

        readonly Game game;
        readonly Transform world;
        GameObject shell;
        bool? shown;
        int version = -1, shape = -1, roads = -1;
        bool rebuild = true;
        /// <summary>Células de dentro da sala com porta, e para que lado ela dá.</summary>
        readonly HashSet<(Vector2Int cell, int way)> doors = new HashSet<(Vector2Int, int)>();

        public StoreRoom(Game game, Transform world) => (this.game, this.world) = (game, world);

        /// <summary>Vê-se por dentro: porque o jogador quis, ou porque o que está a fazer precisa.</summary>
        public bool Open => game.StoreOpen || Needed || game.hud is { StoreShows: true };
        /// <summary>As paredes e o teto da sala, para os ensaios.</summary>
        internal GameObject Shell => shell;
        internal int Doors => doors.Count;

        bool Needed
        {
            get
            {
                if (game.Driving || game.Walking || game.Serving) return true;
                var b = game.build;
                if (b == null) return false;
                return b.Mode == BuildMode.Shelf || b.Mode == BuildMode.Route || b.Mode == BuildMode.Dock || b.Mode == BuildMode.Load || (b.Mode == BuildMode.Space && b.SpaceStore)
                    || b.Mode == BuildMode.Put && b.Line.shelves.Count + b.Line.entries.Count > 0 || b.Moving is Shelf || b.Moving is Dock || game.hud?.Shown is Shelf;
            }
        }

        // ---------- Forma ----------

        static readonly Vector2Int West = Vector2Int.left, North = Vector2Int.up;

        /// <summary>Células debaixo do teto: a zona das estantes e a fila que sobra entre ela e as paredes do edifício.</summary>
        public static bool Covers(Vector2Int c)
        {
            if (FactoryGrid.InStore(c)) return true;
            if (!FactoryGrid.Indoor(c)) return false;
            bool west = !FactoryGrid.Indoor(c + West), north = !FactoryGrid.Indoor(c + North);
            return (west && FactoryGrid.InStore(c - West)) || (north && FactoryGrid.InStore(c - North)) || (west && north && FactoryGrid.InStore(c - West - North));
        }

        static RectInt Area { get { var r = FactoryGrid.StoreBounds; r.SetMinMax(r.min - Vector2Int.one * 2, r.max + Vector2Int.one * 2); return r; } }

        /// <summary>O teto fechado está à frente do que este raio ia tocar.</summary>
        public bool Hides(Ray ray)
        {
            if (Open || ray.direction.y > -1e-4f || ray.origin.y < High) return false;
            var p = ray.GetPoint((High - ray.origin.y) / ray.direction.y);
            return Covers(new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z)));
        }

        // ---------- Mostrar e esconder ----------

        /// <summary>Uma vez por imagem. O que aparece de novo, como uma estante ou uma carga, fica logo como o resto.</summary>
        public void Tick()
        {
            bool open = Open;
            if (shown != open)
            {
                // Os metais refletem a sala: com ela fechada, refletem-na fechada.
                if (shown != null || !open) game.room?.Retake();
                shown = open;
            }
            var w = game.warehouse;
            foreach (var s in w.shelves) On(s.go, open);
            On(w.yard.stage.gameObject, open);
            On(Hangar.Outside, open);
            if (!open)
            {
                FindDoors();
                if (rebuild || !shell) Build();
            }
            On(shell, !open);
            foreach (var f in w.trucks) f.Hide(!open && !Seen(f.Position));
        }

        static void On(GameObject go, bool on) { if (go && go.activeSelf != on) go.SetActive(on); }

        /// <summary>Com a sala fechada, uma empilhadora vê-se quando anda pela fábrica ou está a passar uma porta.</summary>
        bool Seen(Vector3 p)
        {
            var c = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            if (!Covers(c) && !Warehouse.Outdoors(c)) return true;
            foreach (var d in doors) if (new Vector2(d.cell.x - p.x, d.cell.y - p.z).sqrMagnitude < Peek * Peek) return true;
            return false;
        }

        // ---------- Portas ----------

        /// <summary>Há porta onde o caminho para uma entrada sai da sala, onde um trajeto desenhado a atravessa e onde uma empilhadora vai mesmo passar.</summary>
        void FindDoors()
        {
            var w = game.warehouse;
            int now = 0;
            foreach (var f in w.trucks) now = now * 31 + f.track.Version;
            foreach (var d in w.docks) now = now * 31 + d.Moves;
            if (version != w.Version || roads != now || shape != FactoryGrid.Shape)
            {
                var old = new HashSet<(Vector2Int, int)>(doors);
                bool moved = shape != FactoryGrid.Shape || roads != now;
                (version, roads, shape) = (w.Version, now, FactoryGrid.Shape);
                // Pôr um tapete não fecha as portas que já havia.
                if (moved) doors.Clear();
                foreach (var d in w.docks)
                {
                    Cross(w.WayIn(d));
                    var last = new List<Vector2Int>();
                    for (int i = 4; i >= 1; i--) last.Add(d.cell - Dir.Cell(d.rot) * i);
                    Cross(last);
                }
                foreach (var f in w.trucks)
                    foreach (var c in f.track.Cells)
                        for (int d = 0; d < 4; d++) if (f.track.Has(c + Dir.Cell(d))) Cross(new List<Vector2Int> { c, c + Dir.Cell(d) });
                if (!old.SetEquals(doors)) rebuild = true;
            }
            int had = doors.Count;
            foreach (var f in w.trucks) Cross(f.Ahead());
            if (doors.Count != had) rebuild = true;
        }

        void Cross(List<Vector2Int> path)
        {
            for (int i = 0; path != null && i + 1 < path.Count; i++)
            {
                Vector2Int a = path[i], b = path[i + 1];
                if (Covers(a) == Covers(b) || Warehouse.Outdoors(a) || Warehouse.Outdoors(b)) continue;
                var (i0, o0) = Covers(a) ? (a, b) : (b, a);
                for (int d = 0; d < 4; d++) if (i0 + Dir.Cell(d) == o0) doors.Add((i0, d));
            }
        }

        internal bool DoorAt(Vector2Int inner, Vector2Int outer)
        {
            for (int d = 0; d < 4; d++) if (inner + Dir.Cell(d) == outer) return Door(inner, d);
            return true;
        }

        /// <summary>Uma porta tem três células de largura.</summary>
        bool Door(Vector2Int inner, int way)
        {
            var side = Dir.Cell(way + 1);
            return doors.Contains((inner, way)) || doors.Contains((inner + side, way)) || doors.Contains((inner - side, way));
        }

        // ---------- Modelo ----------

        enum Bit { None, Wall, Door, Gate }

        void Build()
        {
            rebuild = false;
            if (shell) Kit.DestroyTree(shell);
            shell = new GameObject("Armazém fechado");
            shell.transform.SetParent(world, false);
            var k = new Link("Sala", shell.transform);
            foreach (var e in Outline.Of(Covers, Area))
            {
                int way = e.along ? (e.side > 0 ? 0 : 2) : (e.side > 0 ? 1 : 3);
                Bit Of(int u)
                {
                    var inner = e.along ? new Vector2Int(u, e.line) : new Vector2Int(e.line, u);
                    // Ao fundo e à esquerda já lá está a parede do edifício, que é mais alta.
                    if ((way == 0 || way == 3) && !FactoryGrid.Indoor(e.Beyond(u))) return Bit.None;
                    if (way == 2 && e.line == FactoryGrid.StoreSouth && u >= Warehouse.GateWest && u <= Warehouse.GateEast) return Bit.Gate;
                    return Door(inner, way) ? Bit.Door : Bit.Wall;
                }
                for (int u = e.from; u <= e.to;)
                {
                    var bit = Of(u);
                    int end = u;
                    while (end < e.to && Of(end + 1) == bit) end++;
                    if (bit != Bit.None) Side(k, e, bit, u - 0.5f, end + 0.5f);
                    u = end + 1;
                }
                // Um pilar em cada canto que vira para fora.
                if (Of(e.from) != Bit.None && e.openA) Post(k, e, e.from - 0.5f, 1);
                if (Of(e.to) != Bit.None && e.openB) Post(k, e, e.to + 0.5f, -1);
            }
            RectInt big = default;
            foreach (var r in Outline.Rects(Covers, Area))
            {
                Top(k, r);
                if (r.width * r.height > big.width * big.height) big = r;
            }
            k.Show();
            foreach (var r in k.t.GetComponentsInChildren<MeshRenderer>()) if (r.name == "Strip") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float tall = Mathf.Min(2.2f, big.width / 5.2f);
            Stencil.Show(Stencil.Text("ARMAZÉM"), shell.transform, new Vector3(big.center.x - 0.5f, High + 0.034f, big.center.y - 0.5f), Quaternion.identity, tall, new Color(0.16f, 0.2f, 0.26f), true);
        }

        static Vector2[] Rect(float x0, float x1, float y0, float y1) => new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        /// <summary>Um bocado de parede visto de fora: x ao comprido, y para cima e z para o lado de fora.</summary>
        static void Side(Link k, Edge e, Bit bit, float a, float b)
        {
            void Slab(string mat, float x0, float x1, float y0, float y1, float z0, float z1, float bevel = 0.004f) =>
                k.On(mat, e.Point(0, 0, 0), e.Way, Vector3.up, e.Out).Other(0, 0).Plate(Rect(x0, x1, y0, y1), z0, z1, bevel, 0.4f);
            // Remate de cima, seguido por cima de paredes e portas.
            Slab("RealFrame", a, b, High - 0.16f, High + 0.07f, -Thick, 0.035f, 0.006f);
            float from = 0;
            if (bit != Bit.Wall)
            {
                from = bit == Bit.Gate ? 3 : DoorHigh;
                foreach (float s in new[] { a + 0.06f, b - 0.06f }) Slab("RealFrame", s - 0.06f, s + 0.06f, 0, from + 0.12f, -Thick, 0.03f, 0.006f);
                Slab("RealFrame", a, b, from, from + 0.12f, -Thick, 0.03f, 0.006f);
                from += 0.12f;
            }
            if (bit == Bit.Gate)
            {
                // Portão de enrolar, em réguas de chapa.
                for (float y = 0; y < 3; y += 0.15f) Slab("RealGalva", a + 0.12f, b - 0.12f, y + 0.004f, Mathf.Min(3, y + 0.146f), -0.08f, -0.05f, 0.006f);
            }
            else if (bit == Bit.Door)
            {
                // Tiras de plástico com o escuro do armazém por trás.
                Slab("RealRubber", a + 0.1f, b - 0.1f, 0, DoorHigh, -0.4f, -0.39f, 0);
                int n = Mathf.Max(1, Mathf.RoundToInt((b - a - 0.24f) / 0.19f));
                float w = (b - a - 0.24f) / n;
                for (int i = 0; i < n; i++)
                {
                    float m = a + 0.12f + (i + 0.5f) * w, z = -0.05f + (i % 2) * 0.008f;
                    Slab("RealStrip", m - w * 0.56f, m + w * 0.56f, 0.03f, DoorHigh, z, z + 0.004f, 0);
                }
                Slab("RealYellow", a + 0.12f, b - 0.12f, DoorHigh - 0.05f, DoorHigh, -0.04f, 0.02f);
            }
            else
            {
                Slab("RealWallConcrete", a, b, 0, 0.3f, -Thick, 0.03f, 0.006f);
                from = 0.3f;
            }
            // Painéis isolados ao alto, de um metro, com junta.
            int panels = Mathf.Max(1, Mathf.RoundToInt(b - a));
            float wide = (b - a) / panels;
            for (int i = 0; i < panels; i++) Slab("RealWallRib", a + i * wide + 0.004f, a + (i + 1) * wide - 0.004f, from, High - 0.16f, -Thick, 0, 0.005f);
            Slab("RealFrame", a, b, from, High - 0.16f, -Thick, -0.012f, 0);
        }

        static void Post(Link k, Edge e, float u, int inward) =>
            k.On("RealFrame", e.Point(0, 0, 0), e.Way, Vector3.up, e.Out).Other(0, 0).Plate(Rect(Mathf.Min(u - inward * 0.03f, u + inward * 0.12f), Mathf.Max(u - inward * 0.03f, u + inward * 0.12f), 0, High + 0.07f), -Thick, 0.03f, 0.006f, 0.6f);

        /// <summary>Teto de chapa com as juntas levantadas.</summary>
        static void Top(Link k, RectInt r)
        {
            float x0 = r.xMin - 0.5f, x1 = r.xMax - 0.5f, z0 = r.yMin - 0.5f, z1 = r.yMax - 0.5f;
            Mold At(string mat) => k.On(mat, new Vector3(0, High, 0), Vector3.right, Vector3.forward, Vector3.up).Other(0, 0);
            At("RealCabinet").Plate(Rect(x0, x1, z0, z1), -0.06f, 0, 0, 0.3f);
            for (float x = x0 + 1; x < x1 - 0.5f; x++) At("RealCabinet").Plate(Rect(x - 0.012f, x + 0.012f, z0, z1), 0, 0.03f, 0.004f, 1);
        }
    }
}
