using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Pátio das empilhadoras na zona de testes: as seis, as cargas delas, as estantes pequenas e tudo aquilo em que se pode
    /// bater. Cada uma trabalha sozinha, a levar a sua carga de um sítio para outro, até alguém a conduzir. As posições são
    /// as da zona de testes, com o chão em y = 0.
    /// </summary>
    public sealed class ForkliftYard
    {
        /// <summary>Caixa virada para qualquer lado, para ver se uma coisa bate noutra.</summary>
        public readonly struct Slab
        {
            public readonly Vector2 c, h, u;
            public readonly float y0, y1;

            public Slab(Vector2 c, Vector2 h, float yaw, float y0, float y1)
            {
                (this.c, this.h, this.y0, this.y1) = (c, h, y0, y1);
                float a = yaw * Mathf.Deg2Rad;
                u = new Vector2(Mathf.Cos(a), -Mathf.Sin(a));
            }

            public bool Hits(in Slab b)
            {
                if (y0 >= b.y1 || b.y0 >= y1) return false;
                Vector2 d = b.c - c;
                float reach = h.x + h.y + b.h.x + b.h.y;
                if (d.sqrMagnitude > reach * reach) return false;
                Vector2 v = new Vector2(-u.y, u.x), w = new Vector2(-b.u.y, b.u.x);
                float cs = Mathf.Abs(Vector2.Dot(u, b.u)), sn = Mathf.Abs(Vector2.Dot(u, w));
                return Mathf.Abs(Vector2.Dot(d, u)) < h.x + b.h.x * cs + b.h.y * sn && Mathf.Abs(Vector2.Dot(d, v)) < h.y + b.h.x * sn + b.h.y * cs
                    && Mathf.Abs(Vector2.Dot(d, b.u)) < b.h.x + h.x * cs + h.y * sn && Mathf.Abs(Vector2.Dot(d, w)) < b.h.y + h.x * sn + h.y * cs;
            }

            public bool Has(Vector2 p, float more = 0)
            {
                Vector2 d = p - c;
                return Mathf.Abs(Vector2.Dot(d, u)) < h.x + more && Mathf.Abs(Vector2.Dot(d, new Vector2(-u.y, u.x))) < h.y + more;
            }
        }

        /// <summary>Palete com carga, ou um bidão.</summary>
        public sealed class Load
        {
            public Transform t;
            public string name;
            public bool drum;
            public Vector2 half;
            public float high;
            public Vector3 at;
            public float yaw;
            public ForkliftDriver by;
            public Slab Slab(float shrink = 0, float? turned = null) => new Slab(new Vector2(at.x, at.z), half - Vector2.one * shrink, turned ?? yaw, at.y + 0.004f, at.y + high);
            public void Put() => t.SetLocalPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
        }

        public readonly Transform t;
        public readonly List<ForkliftDriver> trucks = new List<ForkliftDriver>();
        public readonly List<Load> loads = new List<Load>();
        /// <summary>O que não sai do sítio, e as prateleiras onde se pode pousar uma carga.</summary>
        public readonly List<Slab> walls = new List<Slab>(), decks = new List<Slab>();
        public readonly Rect room;
        /// <summary>No jogo: as outras empilhadoras, que andam sozinhas por outras regras.</summary>
        public readonly List<Slab> moving = new List<Slab>();
        /// <summary>Aumenta quando as paredes mudam.</summary>
        public int version;
        /// <summary>No jogo: quando uma carga é apanhada e quando fica pousada, e porque é que não pode ficar ali (null se pode).</summary>
        public System.Action<Load> Taken, Dropped;
        public System.Func<Load, string> Refuse;
        /// <summary>Quem anda a pé no pátio: as empilhadoras param por ele.</summary>
        public Vector3? person;
        public Slab Body => new Slab(new Vector2(person.Value.x, person.Value.z), Vector2.one * 0.24f, 0, 0, 1.75f);
        public int Triangles { get; private set; }

        /// <summary>Filas lado a lado, uma por empilhadora: largura, meio da primeira, e os dois topos.</summary>
        const float LaneWide = 4.75f, South = -28, North = -18.3f, Middle = -23.2f;
        /// <summary>Meio corredor da que roda os garfos: daí ao meio da palete na estante.</summary>
        const float AisleHalf = 1.59f;
        readonly float left;

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };

        public float LaneX(int i) => left + LaneWide * (i + 0.5f);

        /// <summary>Para conduzir no jogo: começa vazio, e quem o faz põe lá as paredes e as cargas (ver ForkliftFloor).</summary>
        public ForkliftYard(Transform stage, Rect room)
        {
            t = new GameObject("Condução das empilhadoras").transform;
            t.SetParent(stage, false);
            this.room = room;
        }

        /// <param name="room">Chão do pavilhão.</param>
        /// <param name="still">Máquinas em que se pode bater.</param>
        public ForkliftYard(Transform stage, Rect room, RealStore store, IEnumerable<Transform> still, UnityEngine.UIElements.PanelSettings panel)
        {
            t = new GameObject("Pátio das empilhadoras").transform;
            t.SetParent(stage, false);
            this.room = room;
            left = room.xMin;
            foreach (var s in still)
            {
                var b = new Bounds();
                bool any = false;
                foreach (var r in s.GetComponentsInChildren<MeshRenderer>(true)) { if (any) b.Encapsulate(r.bounds); else b = r.bounds; any = true; }
                if (!any) continue;
                Vector3 c = b.center - stage.position;
                walls.Add(new Slab(new Vector2(c.x, c.z), new Vector2(b.extents.x, b.extents.z), 0, c.y - b.extents.y, c.y + b.extents.y));
            }
            foreach (var r in store.racks) Shelf(r);
            foreach (var l in store.loads) Add(l, l.name, false);

            var lines = new Mold();
            void Frame(Vector3 at)
            {
                const float w = 0.08f, hx = 0.76f, hz = 0.74f;
                foreach (int s in Sides)
                {
                    lines.Axes(at + X * (s * hx), X, Z, Y).Plate(Mold.Rect(w, hz * 2 + w, 0), 0, 0.0016f);
                    lines.Axes(at + Z * (s * hz), X, Z, Y).Plate(Mold.Rect(hx * 2 - w, w, 0), 0, 0.0016f);
                }
            }
            // Faixas entre as filas, para cada uma se ver separada das outras.
            for (int i = 1; i < 6; i++) lines.Axes(new Vector3(left + LaneWide * i, 0, (South + North) / 2 - 0.2f), X, Z, Y).Plate(Mold.Rect(0.08f, 7.6f, 0), 0, 0.0016f);

            void Lane(ForkliftKind kind, Load load, ForkliftDriver.Spot a, ForkliftDriver.Spot b)
            {
                load.at = a.at;
                load.yaw = a.yaw;
                load.Put();
                var d = new ForkliftDriver(this, new RealForklift(t, kind, panel), load, a, b, new Vector3(LaneX((int)kind), 0, Middle), a.side != 0 ? 0 : 180);
                trucks.Add(d);
                Triangles += d.model.Triangles;
            }
            ForkliftDriver.Spot Floor(int i, float z, float yaw) { var p = new Vector3(LaneX(i), 0, z); Frame(p); return new ForkliftDriver.Spot { at = p, yaw = yaw }; }
            ForkliftDriver.Spot On(int i, float high, params float[] levels) { var p = new Vector3(LaneX(i), 0, North); Bay(p, 0, levels); return new ForkliftDriver.Spot { at = p + Y * high, yaw = 0 }; }

            Lane(ForkliftKind.Contrapeso, Pallet("Madeira", RealLoad.Barras), Floor(0, South, 180), On(0, 1.1f, 1.1f));
            Lane(ForkliftKind.Automática, Pallet("Ferro", RealLoad.Tubos), Floor(1, South, 180), On(1, 1.5f, 1.5f));
            Lane(ForkliftKind.Retrátil, Pallet("Alumínio", RealLoad.Chapas), Floor(2, South, 180), On(2, 2.5f, 1.2f, 2.5f));
            var sides = new ForkliftDriver.Spot[2];
            for (int i = 0; i < 2; i++)
            {
                var p = new Vector3(LaneX(3) + Sides[i] * AisleHalf, 0, North - 0.2f);
                Bay(p, Sides[i] * 90, 1.2f, 2.4f);
                sides[i] = new ForkliftDriver.Spot { at = p + Y * (i == 0 ? 1.2f : 2.4f), yaw = Sides[i] * 90, side = Sides[i] };
            }
            Lane(ForkliftKind.Corredor, Pallet("Cobre", RealLoad.Tubos), sides[0], sides[1]);
            Lane(ForkliftKind.Rasteira, Pallet("Plástico", RealLoad.Sacos), Floor(4, South, 180), Floor(4, North, 0));
            var drum = Add(Drum(t), "Bidão azul", true);
            Lane(ForkliftKind.Bidões, drum, Floor(5, South, 180), On(5, 0.9f, 0.9f));
            lines.Show("Riscas", t, Mats.Sample("RealYellow")).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var d in trucks) d.Place();
        }

        Load Pallet(string substance, string form) => Add(RealLoad.Make(substance, form, t), substance + ", " + form.ToLowerInvariant(), false);

        /// <summary>Junta uma carga às que se podem levar. O tamanho é o do que se vê.</summary>
        Load Add(Transform at, string name, bool drum)
        {
            Vector3 size = default;
            foreach (var f in at.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = f.sharedMesh.bounds;
                size = Vector3.Max(size, new Vector3(Mathf.Max(-b.min.x, b.max.x), b.max.y, Mathf.Max(-b.min.z, b.max.z)));
            }
            var l = new Load { t = at, name = name, drum = drum, half = new Vector2(size.x, size.z), high = size.y, at = at.localPosition, yaw = at.localEulerAngles.y };
            loads.Add(l);
            return l;
        }

        /// <summary>Uma estante do armazém: quatro pés, os dois andares e as proteções da frente.</summary>
        internal void Shelf(Transform r)
        {
            float yaw = r.localEulerAngles.y;
            Slab At(float x, float z, float hx, float hz, float y0, float y1) { var p = r.localPosition + r.localRotation * new Vector3(x, 0, z); return new Slab(new Vector2(p.x, p.z), new Vector2(hx, hz), yaw, y0, y1); }
            foreach (int s in Sides) foreach (int f in Sides) walls.Add(At(s * 1.43f, f * 0.55f, 0.05f, 0.05f, 0, 3.14f));
            foreach (int s in Sides) walls.Add(At(s * 1.43f, 0.66f, 0.07f, 0.07f, 0, 0.46f));
            foreach (float y in RealShelf.Decks)
            {
                walls.Add(At(0, 0, 1.4f, 0.575f, y - 0.11f, y - 0.004f));
                decks.Add(At(0, 0, 1.36f, 0.5f, y - 0.1f, y));
            }
        }

        /// <summary>Estante de um só lugar por andar, aberta em baixo para as pernas das empilhadoras entrarem.</summary>
        void Bay(Vector3 at, float yaw, params float[] levels)
        {
            const float wide = 0.98f, deep = 0.5f;
            var k = new Link("Estante pequena", t);
            var near = new Link("Pormenores", t);
            k.t.localPosition = near.t.localPosition = at;
            k.t.localRotation = near.t.localRotation = Quaternion.Euler(0, yaw, 0);
            float top = levels[levels.Length - 1] + 0.55f;
            Slab At(float x, float z, float hx, float hz, float y0, float y1) { var p = at + k.t.localRotation * new Vector3(x, 0, z); return new Slab(new Vector2(p.x, p.z), new Vector2(hx, hz), yaw, y0, y1); }
            foreach (int s in Sides)
            {
                foreach (int f in Sides)
                {
                    Vector3 p = new Vector3(s * wide, 0, f * deep);
                    var line = Mold.Bend(0.006f, 3, new Vector2(-0.024f, -0.04f), new Vector2(-0.04f, -0.04f), new Vector2(-0.04f, 0.04f), new Vector2(0.04f, 0.04f), new Vector2(0.04f, -0.04f), new Vector2(0.024f, -0.04f));
                    k.On("RealRackBlue", p, X, Z * f, Y).Sweep(Mold.Thick(line, 0.003f), new List<(Vector3, Vector3, float)> { (Y * 0 + Z * 0.008f, X, 0), (Z * top, X, top) });
                    k.On("RealRackBlue", p - Z * (f * 0.015f), X, Z, Y).Plate(Mold.Rect(0.12f, 0.16f, 0.008f, 2), 0, 0.008f, 0.002f, 1);
                    for (float y = 0.14f; y < top - 0.05f; y += 0.1f) near.On("RealBlack", p + new Vector3(0, y, f * 0.0418f), X, Y, Z * f).Plate(Mold.Rect(0.014f, 0.028f, 0.005f, 1), 0, 0.0006f);
                    foreach (int a in Sides) near.On("RealBolt", p + new Vector3(a * 0.045f, 0.008f, -f * 0.06f), X, Z, Y).Nut(0, 0.02f, 0.011f, a).Thread(0.01f, 0.026f, 0.0065f, 0.0045f);
                    walls.Add(At(p.x, p.z, 0.045f, 0.045f, 0, top));
                }
                void Bar(Vector3 a, Vector3 b) { Vector3 d = (b - a).normalized; k.On("RealRackBlue", a, X, Vector3.Cross(d, X), d).Plate(Mold.Rect(0.024f, 0.036f, 0.004f, 1), 0, (b - a).magnitude, 0.001f, 1); }
                const float z = deep - 0.03f;
                Bar(new Vector3(s * wide, 0.22f, -z), new Vector3(s * wide, 0.22f, z));
                Bar(new Vector3(s * wide, top - 0.1f, -z), new Vector3(s * wide, top - 0.1f, z));
                int n = Mathf.Max(1, Mathf.RoundToInt((top - 0.4f) / 0.8f));
                for (int i = 0; i < n; i++)
                {
                    float y0 = 0.26f + i * (top - 0.4f) / n, y1 = 0.26f + (i + 1) * (top - 0.4f) / n - 0.03f;
                    Bar(new Vector3(s * wide, y0, i % 2 == 0 ? -z : z), new Vector3(s * wide, y1, i % 2 == 0 ? z : -z));
                }
                // Proteção amarela do lado por onde se entra.
                var guard = Mold.Bend(0.014f, 4, new Vector2(-0.055f, -0.02f), new Vector2(-0.055f, 0.03f), new Vector2(0.055f, 0.03f), new Vector2(0.055f, -0.02f));
                k.On("RealYellow", new Vector3(s * wide, 0, -deep - 0.045f), X, -Z, Y).Sweep(Mold.Thick(guard, 0.006f), new List<(Vector3, Vector3, float)> { (Z * 0.004f, X, 0), (Z * 0.36f, X, 0.36f) });
            }
            foreach (float y in levels)
            {
                foreach (int f in Sides)
                {
                    var shape = Mold.Round(2, (-0.022f, -0.05f, 0.005f), (0.022f, -0.05f, 0.005f), (0.022f, 0.01f, 0), (0.019f, 0.012f, 0), (0.019f, 0.016f, 0), (0.022f, 0.018f, 0), (0.022f, 0.05f, 0.005f), (-0.022f, 0.05f, 0.005f));
                    k.On("RealRackOrange", new Vector3(0, y - 0.055f, f * deep), Z * f, Y, X).Plate(shape, -wide + 0.044f, wide - 0.044f, 0, 0.6f);
                    foreach (int s in Sides)
                    {
                        k.On("RealRackOrange", new Vector3(s * (wide + 0.002f), y - 0.06f, f * (deep + 0.0425f)), X, Y, Z * f).Plate(Mold.Rect(0.076f, 0.17f, 0.004f, 2), -0.002f, 0.002f, 0.0008f, 1);
                        foreach (float a in new[] { -0.05f, 0.05f }) near.On("RealBolt", new Vector3(s * wide, y - 0.06f + a, f * (deep + 0.0445f)), X, Y, Z * f).Turn(12, (0, 0.0075f), (0.002f, 0.007f), (0.0034f, 0));
                    }
                }
                // Tabuleiro de chapa zincada, dobrado em quatro tiras.
                for (int i = 0; i < 4; i++) k.On("RealGalva", new Vector3((i - 1.5f) * 0.47f, y - 0.004f, 0), X, Z, Y).Plate(Mold.Rect(0.467f, deep * 2 - 0.02f, 0.002f, 1), -0.002f, 0.004f);
                walls.Add(At(0, 0, wide - 0.05f, deep + 0.03f, y - 0.11f, y - 0.004f));
                decks.Add(At(0, 0, wide - 0.1f, deep, y - 0.1f, y));
            }
            Triangles += k.Show() + near.Show();
            foreach (var r in near.t.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            RealShelf.Detail(new GameObject("Distância").transform, new[] { near.t, k.t }, new[] { k.t }, 0.14f);
        }

        /// <summary>Um bidão de aço azul sozinho, de 200 litros.</summary>
        static Transform Drum(Transform parent)
        {
            var k = new Link("Bidão", parent);
            const float r = 0.272f, h = 0.86f, q = r - 0.009f, b1 = h * 0.335f, b2 = h * 0.665f;
            k.On("RealPaintBlue", default, X, Z, Y).Turn(56, (0.014f, 0), (0.014f, q - 0.004f))
                .Turn(56, (0, q - 0.004f), (0, q + 0.004f), (0.012f, q + 0.005f), (0.016f, q), (0.04f, q), (0.048f, q + 0.003f), (0.056f, q), (b1 - 0.016f, q), (b1 - 0.006f, r), (b1 + 0.006f, r), (b1 + 0.016f, q), (b2 - 0.016f, q), (b2 - 0.006f, r), (b2 + 0.006f, r), (b2 + 0.016f, q), (h - 0.056f, q), (h - 0.048f, q + 0.003f), (h - 0.04f, q), (h - 0.03f, q))
                .Turn(56, (h - 0.004f, q + 0.002f), (h, q - 0.002f), (h, q - 0.008f), (h - 0.012f, q - 0.012f), (h - 0.012f, 0));
            k.On("RealGalva", default, X, Z, Y).Turn(56, (h - 0.03f, q), (h - 0.028f, q + 0.005f), (h - 0.02f, q + 0.007f), (h - 0.012f, q + 0.007f), (h - 0.004f, q + 0.005f), (h - 0.002f, q + 0.001f));
            foreach (var (s, size) in new[] { (1, 0.031f), (-1, 0.018f) }) k.On("RealGalva", new Vector3(s * 0.17f, h - 0.012f, 0), X, Z, Y).Turn(20, (0, size), (0.006f, size), (0.008f, size - 0.003f), (0.005f, size - 0.006f), (0.005f, 0));
            k.Show();
            return k.t;
        }

        public void Tick(float dt, bool running)
        {
            foreach (var d in trucks) d.Tick(dt, running);
        }

        /// <summary>A prateleira mais alta que fica por baixo de uma carga, ou o chão.</summary>
        public float Support(Vector3 p)
        {
            float best = 0;
            foreach (var d in decks) if (d.y1 <= p.y + 0.03f && d.y1 > best && d.Has(new Vector2(p.x, p.z))) best = d.y1;
            return best;
        }

        // ---------- Caminhos ----------

        const float Cell = 0.5f, Tight = 0.95f, Roomy = 1.75f;
        byte[] near;
        float[] cost;
        int[] from;
        int nx, nz;

        /// <summary>
        /// Caminho por onde uma empilhadora cabe, em troços direitos. Passa longe das coisas quando pode. Com others conta
        /// também com as outras empilhadoras paradas no caminho.
        /// </summary>
        public List<Vector3> Path(Vector3 a, Vector3 b, ForkliftDriver me, bool others)
        {
            nx = Mathf.CeilToInt(room.width / Cell);
            nz = Mathf.CeilToInt(room.height / Cell);
            near ??= new byte[nx * nz];
            cost ??= new float[nx * nz];
            from ??= new int[nx * nz];
            System.Array.Clear(near, 0, near.Length);
            Vector3 At(int i) => new Vector3(room.xMin + (i % nx + 0.5f) * Cell, 0, room.yMin + (i / nx + 0.5f) * Cell);
            int Of(Vector3 p) => Mathf.Clamp((int)((p.z - room.yMin) / Cell), 0, nz - 1) * nx + Mathf.Clamp((int)((p.x - room.xMin) / Cell), 0, nx - 1);
            void Mark(in Slab s)
            {
                if (s.y0 > 2.2f) return;
                float ex = Mathf.Abs(s.u.x) * s.h.x + Mathf.Abs(s.u.y) * s.h.y, ez = Mathf.Abs(s.u.y) * s.h.x + Mathf.Abs(s.u.x) * s.h.y;
                int x0 = Mathf.Max(0, (int)((s.c.x - ex - Roomy - room.xMin) / Cell)), x1 = Mathf.Min(nx - 1, (int)((s.c.x + ex + Roomy - room.xMin) / Cell));
                int z0 = Mathf.Max(0, (int)((s.c.y - ez - Roomy - room.yMin) / Cell)), z1 = Mathf.Min(nz - 1, (int)((s.c.y + ez + Roomy - room.yMin) / Cell));
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector3 p = At(z * nx + x);
                        Vector2 d = new Vector2(p.x, p.z) - s.c;
                        float dx = Mathf.Max(0, Mathf.Abs(Vector2.Dot(d, s.u)) - s.h.x), dy = Mathf.Max(0, Mathf.Abs(Vector2.Dot(d, new Vector2(-s.u.y, s.u.x))) - s.h.y), far = Mathf.Sqrt(dx * dx + dy * dy);
                        byte how = (byte)(far < Tight ? 2 : far < Roomy ? 1 : 0);
                        if (how > near[z * nx + x]) near[z * nx + x] = how;
                    }
            }
            foreach (var w in walls) Mark(w);
            foreach (var l in loads) if (l.by == null) Mark(l.Slab());
            if (others) foreach (var d in trucks) if (d != me) foreach (var s in d.Now) Mark(s);
            if (others && person != null) Mark(Body);
            for (int i = 0; i < near.Length; i++)
            {
                Vector3 p = At(i);
                float edge = Mathf.Min(Mathf.Min(p.x - room.xMin, room.xMax - p.x), Mathf.Min(p.z - room.yMin, room.yMax - p.z)) - 0.3f;
                if (edge < Tight) near[i] = 2; else if (edge < Roomy && near[i] == 0) near[i] = 1;
                cost[i] = float.MaxValue;
                from[i] = -1;
            }
            int start = Of(a), goal = Of(b);
            // Junto ao princípio e ao fim pode passar apertado: já lá está, ou tem mesmo de lá ir.
            float Price(int i)
            {
                if (near[i] < 2) return near[i] * 2;
                Vector3 p = At(i);
                return (p - a).sqrMagnitude < 2.4f || (p - b).sqrMagnitude < 2.4f ? 14 : -1;
            }
            var open = new SortedSet<(float, int)>();
            cost[start] = 0;
            open.Add((0, start));
            while (open.Count > 0)
            {
                var (_, i) = open.Min;
                open.Remove(open.Min);
                if (i == goal) break;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = i % nx + dx, z = i / nx + dz;
                        if (dx == 0 && dz == 0 || x < 0 || z < 0 || x >= nx || z >= nz) continue;
                        int j = z * nx + x;
                        float p = Price(j);
                        if (p < 0) continue;
                        float c = cost[i] + (dx != 0 && dz != 0 ? 1.414f : 1) * (1 + p);
                        if (c >= cost[j] - 1e-4f) continue;
                        cost[j] = c;
                        from[j] = i;
                        open.Add((c + (At(j) - At(goal)).magnitude / Cell, j));
                    }
            }
            if (from[goal] < 0 && goal != start) return null;
            var all = new List<Vector3> { b };
            for (int i = from[goal]; i >= 0 && i != start; i = from[i]) all.Add(At(i));
            all.Add(a);
            all.Reverse();
            // Estica o caminho: salta os pontos que não fazem falta.
            bool Clear(Vector3 p, Vector3 q)
            {
                int n = Mathf.CeilToInt((q - p).magnitude / 0.2f);
                float worst = Mathf.Max(Price(Of(p)), Price(Of(q)));
                for (int i = 1; i < n; i++) { float c = Price(Of(Vector3.Lerp(p, q, i / (float)n))); if (c < 0 || c > worst) return false; }
                return true;
            }
            var path = new List<Vector3> { a };
            for (int i = 0; i < all.Count - 1;)
            {
                int j = all.Count - 1;
                while (j > i + 1 && !Clear(all[i], all[j])) j--;
                path.Add(all[j]);
                i = j;
            }
            return path;
        }
    }
}
