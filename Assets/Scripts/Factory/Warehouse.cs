using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// As matérias-primas, do camião à linha: pátio de descarga do lado de fora, estantes postas pelo jogador e duas
    /// empilhadoras. A primeira traz as cargas do pátio para as estantes; a segunda leva-as das estantes para a entrada.
    /// </summary>
    public sealed class Warehouse
    {
        /// <summary>Peças em cada carga, que é o que uma empilhadora leva de uma vez.</summary>
        public const int LoadSize = 6;
        public static readonly int[] Amounts = { 6, 12, 18, 24 };
        public static readonly Substance[] Materials = { Substance.Madeira, Substance.Ferro, Substance.Alumínio, Substance.Areia };
        public static readonly RawForm[] Forms = { RawForm.Cubo, RawForm.Cilindro, RawForm.Barra, RawForm.Varão, RawForm.Rolo, RawForm.Tábua, RawForm.Chapa };

        /// <summary>Portão na parede da frente e corredor lá fora, ao longo das cargas.</summary>
        public const int GateWest = -9, GateEast = -7, LaneSouth = -5;
        const float YardZ = -9.4f;

        readonly FactoryGrid grid;
        public readonly Yard yard;
        public readonly Forklift receiver, feeder;
        public readonly List<Shelf> shelves = new List<Shelf>();

        /// <summary>O que o jogador quer na linha.</summary>
        public RawKind Wanted;
        /// <summary>Carga lá fora que não tem estante onde caiba.</summary>
        public RawKind? Homeless => receiver.Homeless;

        /// <summary>Só para os ensaios: as estantes nunca se esvaziam.</summary>
        public bool Endless;

        public Warehouse(Transform world, FactoryGrid grid, Dock dock)
        {
            this.grid = grid;
            yard = new Yard(world, new Vector3(Yard.X, 0, YardZ), 180);
            receiver = new Forklift(world, this, dock, true);
            feeder = new Forklift(world, this, dock, false);
            receiver.other = feeder;
            feeder.other = receiver;
        }

        /// <summary>A fábrica mudou de forma. Se o pátio estiver no caminho, muda-se, e a empilhadora de fora recomeça.</summary>
        public void PlaceYard()
        {
            var at = new Vector3(Yard.X, 0, YardZ);
            if (yard.stage.localPosition == at) return;
            yard.MoveTo(at);
            receiver.Restart();
            feeder.Restart();
        }

        public void Tick(float dt)
        {
            if (Endless) foreach (var s in shelves) if (s.Count <= LoadSize) s.Add(LoadSize);
            yard.Tick(dt);
            feeder.Tick(dt);
            receiver.Tick(dt);
        }

        // ---------- Encomendas e contas ----------

        /// <summary>Encomenda peças, em cargas de seis. Cada camião traz duas cargas no máximo.</summary>
        public void Order(RawKind kind, int count)
        {
            var truck = new List<(RawKind, int)>();
            for (int left = count; left > 0; left -= LoadSize)
            {
                truck.Add((kind, Mathf.Min(left, LoadSize)));
                if (truck.Count < 2 && left > LoadSize) continue;
                yard.Send(truck);
                truck = new List<(RawKind, int)>();
            }
        }

        public int Stored(RawKind kind) { int n = 0; foreach (var s in shelves) if (s.kind == kind) n += s.Count; return n; }
        public int Outside(RawKind kind) => yard.Count(kind);
        public bool HasShelf(RawKind kind) => shelves.Exists(s => s.kind == kind);

        /// <summary>Põe peças diretamente nas estantes deste material. Devolve as que não couberam.</summary>
        public int Store(RawKind kind, int n)
        {
            foreach (var s in shelves) if (s.kind == kind && n > 0) n = s.Add(n);
            return n;
        }

        /// <summary>Estante com lugar para uma carga deste material, a mais perto de onde ela está.</summary>
        public Shelf RoomFor(RawKind kind, Vector3 from) => Nearest(s => s.kind == kind && s.Empty() >= 0, from);
        public Shelf StockOf(RawKind kind, Vector3 from) => Nearest(s => s.kind == kind && s.Full() >= 0, from);

        Shelf Nearest(System.Predicate<Shelf> ok, Vector3 from)
        {
            Shelf best = null;
            float d = float.MaxValue;
            foreach (var s in shelves)
            {
                if (!ok(s)) continue;
                float e = (s.go.transform.position - from).sqrMagnitude;
                if (e < d) { d = e; best = s; }
            }
            return best;
        }

        /// <summary>A carga que chegou há mais tempo, a que se consiga chegar e que tenha estante, ou -1.</summary>
        public int NextBay(out RawKind? homeless)
        {
            int best = -1;
            homeless = null;
            for (int i = 0; i < Yard.Bays; i++)
            {
                if (!yard.CanPick(i)) continue;
                var kind = yard.LoadAt(i).kind;
                if (RoomFor(kind, Vector3.zero) == null) { homeless = kind; continue; }
                if (best < 0 || yard.Order(i) < yard.Order(best)) best = i;
            }
            return best;
        }

        // ---------- Pôr estantes ----------

        static readonly Vector2Int DockStand = new Vector2Int(-3, 7), GateInside = new Vector2Int(-8, FactoryGrid.StoreSouth);

        /// <summary>Células que têm de ficar sempre livres: a entrada da linha e o portão.</summary>
        static bool KeepClear(Vector2Int c) => (c.x >= -4 && c.y >= 6 && c.y <= 8) || (c.x >= GateWest && c.x <= GateEast && c.y <= FactoryGrid.StoreSouth + 1);

        /// <summary>Estante que se está a mudar de sítio: o lugar dela conta como livre.</summary>
        Shelf moving;
        bool Taken(Vector2Int c) => grid[c] != null && grid[c] != moving;

        /// <summary>O mesmo que Refuse, para mudar de sítio uma estante que já existe.</summary>
        public string RefuseMove(Shelf s, Vector2Int origin, int rot)
        {
            moving = s;
            string no = Refuse(origin, rot);
            moving = null;
            return no;
        }

        /// <summary>Porque é que a estante não pode ficar aqui, ou null se pode.</summary>
        public string Refuse(Vector2Int origin, int rot)
        {
            var cells = Shelf.Footprint(origin, rot);
            if (cells.Exists(c => !FactoryGrid.InStore(c))) return "As estantes ficam na zona de armazém, à esquerda, dentro da linha azul.";
            if (cells.Exists(Taken)) return "Já lá está uma estante.";
            if (cells.Exists(KeepClear)) return "Aqui tapava o caminho das empilhadoras.";
            var aisle = Shelf.Aisle(origin, rot);
            if (aisle.Exists(c => !FactoryGrid.InStore(c) || Taken(c))) return "Falta espaço à frente: a empilhadora precisa de 3 células livres.";
            foreach (var s in shelves) if (s != moving && Shelf.Aisle(s.origin, s.rot).Exists(cells.Contains)) return "Aqui tapava a frente de outra estante.";
            if (cells.Exists(c => receiver.Uses(c) || feeder.Uses(c))) return "Vem aí uma empilhadora. Espera que ela passe.";
            // Todas as estantes têm de continuar ao alcance das duas empilhadoras.
            foreach (var c in cells) extra.Add(c);
            bool open = Route(GateInside, DockStand) != null && Route(GateInside, Shelf.Stand(origin, rot)) != null
                && shelves.TrueForAll(s => s == moving || Route(GateInside, Shelf.Stand(s.origin, s.rot)) != null);
            extra.Clear();
            return open ? null : "Aqui fechava o caminho até outra estante.";
        }

        public Shelf Add(RawKind kind, Vector2Int origin, int rot, Transform world, int id = 0)
        {
            var s = new Shelf(kind, origin, rot, world) { id = id };
            shelves.Add(s);
            grid.Add(s);
            return s;
        }

        /// <summary>O primeiro sítio onde cabe uma estante, a começar perto da entrada da linha.</summary>
        public bool FindSpot(out Vector2Int origin, out int rot)
        {
            foreach (int r in new[] { 1, 3, 0, 2 })
                for (int x = FactoryGrid.StoreEast; x >= FactoryGrid.StoreWest; x--)
                    for (int z = 9; z >= FactoryGrid.StoreSouth; z--)
                    {
                        origin = new Vector2Int(x, z);
                        rot = r;
                        if (Refuse(origin, r) == null) return true;
                    }
            origin = default;
            rot = 0;
            return false;
        }

        // ---------- Caminhos ----------

        readonly HashSet<Vector2Int> extra = new HashSet<Vector2Int>();

        static bool Outdoors(Vector2Int c) => c.x >= Mathf.Min(FactoryGrid.StoreWest, Mathf.RoundToInt(Yard.X) - 6) && c.x <= (Yard.X < -10 ? GateEast : FactoryGrid.StoreEast) && c.y >= LaneSouth && c.y < FactoryGrid.StoreSouth;

        bool Walk(Vector2Int c) => ((FactoryGrid.InStore(c) && !Taken(c)) || Outdoors(c)) && !extra.Contains(c);

        bool Step(Vector2Int a, Vector2Int b)
        {
            if (!Walk(b)) return false;
            // Entre dentro e fora só se passa pelo portão.
            return Outdoors(a) == Outdoors(b) || (a.x >= GateWest && a.x <= GateEast);
        }

        /// <summary>
        /// Caminho até ao sítio mais perto onde uma empilhadora não estorva a outra, sem passar por ela. Null se não há.
        /// </summary>
        public List<Vector2Int> Aside(Vector2Int from, List<Vector2Int> busy, Vector3 other)
        {
            var back = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var open = new Queue<Vector2Int>();
            open.Enqueue(from);
            float Gap(Vector2Int c) => new Vector2(c.x - other.x, c.y - other.z).magnitude;
            while (open.Count > 0)
            {
                var c = open.Dequeue();
                if (Gap(c) >= 3 && !busy.Exists(b => (b - c).sqrMagnitude < 5))
                {
                    var path = new List<Vector2Int> { c };
                    while (c != from) path.Add(c = back[c]);
                    path.Reverse();
                    return path;
                }
                for (int d = 0; d < 4; d++)
                {
                    var n = c + Dir.Cell(d);
                    // Pode afastar-se da outra, nunca chegar-se mais a ela.
                    if (back.ContainsKey(n) || !Step(c, n) || (Gap(n) < 2.4f && Gap(n) < Gap(c))) continue;
                    back[n] = c;
                    open.Enqueue(n);
                }
            }
            return null;
        }

        /// <summary>
        /// Caminho mais curto de célula em célula, com poucas curvas e de preferência longe das estantes.
        /// Null se não há caminho.
        /// </summary>
        public List<Vector2Int> Route(Vector2Int from, Vector2Int to)
        {
            if (from == to) return new List<Vector2Int> { from };
            var cost = new Dictionary<(Vector2Int, int), float>();
            var back = new Dictionary<(Vector2Int, int), (Vector2Int, int)>();
            var done = new HashSet<(Vector2Int, int)>();
            var open = new SortedSet<(float cost, int x, int y, int d)>();
            for (int d = 0; d < 4; d++) { cost[(from, d)] = 0; open.Add((0, from.x, from.y, d)); }
            while (open.Count > 0)
            {
                var top = open.Min;
                open.Remove(top);
                var c = new Vector2Int(top.x, top.y);
                var at = (c, top.d);
                if (!done.Add(at)) continue;
                if (c == to)
                {
                    var path = new List<Vector2Int>();
                    for (var n = at; ; n = back[n])
                    {
                        if (path.Count == 0 || path[path.Count - 1] != n.Item1) path.Add(n.Item1);
                        if (!back.ContainsKey(n)) break;
                    }
                    path.Reverse();
                    return path;
                }
                for (int d = 0; d < 4; d++)
                {
                    var n = c + Dir.Cell(d);
                    if (!Step(c, n)) continue;
                    float price = top.cost + 1 + (d != top.d && c != from ? 1.5f : 0);
                    for (int s = 0; s < 4; s++) if (!Walk(n + Dir.Cell(s))) price += 0.4f;
                    var key = (n, d);
                    if (done.Contains(key) || (cost.TryGetValue(key, out float old) && old <= price)) continue;
                    cost[key] = price;
                    back[key] = at;
                    open.Add((price, n.x, n.y, d));
                }
            }
            return null;
        }
    }
}
