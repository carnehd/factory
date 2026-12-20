using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// As matérias-primas, do camião à linha: pátio de descarga do lado de fora, estantes postas pelo jogador e duas
    /// empilhadoras iguais, que trazem as cargas do pátio para as estantes e as levam das estantes para as entradas.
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
        /// <summary>A laranja, que espera perto do portão, e a amarela, que espera junto da entrada.</summary>
        public readonly Forklift receiver, feeder;
        public readonly List<Shelf> shelves = new List<Shelf>();

        /// <summary>As entradas das linhas. A primeira existe sempre.</summary>
        public readonly List<Dock> docks = new List<Dock>();
        /// <summary>O que o jogador quer na primeira entrada.</summary>
        public RawKind Wanted { get => docks[0].Wanted; set => docks[0].Wanted = value; }
        /// <summary>Carga lá fora que não tem estante onde caiba.</summary>
        public RawKind? Homeless => receiver.Homeless ?? feeder.Homeless;
        /// <summary>Cargas arrumadas nas estantes e levadas às entradas, pelas duas.</summary>
        public int Stowed => receiver.Stowed + feeder.Stowed;
        public int Fed => receiver.Fed + feeder.Fed;

        /// <summary>Só para os ensaios: as estantes nunca se esvaziam.</summary>
        public bool Endless;

        public Warehouse(Transform world, FactoryGrid grid, Dock dock)
        {
            this.grid = grid;
            docks.Add(dock);
            yard = new Yard(world, new Vector3(Yard.X, 0, YardZ), 180);
            receiver = new Forklift(world, this, false);
            feeder = new Forklift(world, this, true);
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
        public Shelf RoomFor(RawKind kind, Vector3 from, Forklift who = null) => Nearest(s => s.kind == kind && s.Empty() >= 0, from, who);
        public Shelf StockOf(RawKind kind, Vector3 from, Forklift who = null) => Nearest(s => s.kind == kind && s.Full() >= 0, from, who);

        /// <param name="who">Só estantes a que esta empilhadora chega. A que a outra está a usar, só se não houver mais nenhuma.</param>
        Shelf Nearest(System.Predicate<Shelf> ok, Vector3 from, Forklift who)
        {
            var busy = who?.other.Using;
            Shelf best = null;
            float d = float.MaxValue;
            foreach (var s in shelves)
            {
                if (!ok(s) || (who != null && !who.Serves(s))) continue;
                float e = (s.go.transform.position - from).sqrMagnitude + (s == busy ? 1e6f : 0);
                if (e < d) { d = e; best = s; }
            }
            return best;
        }

        /// <summary>A carga que chegou há mais tempo, a que se consiga chegar e que tenha estante, ou -1.</summary>
        public int NextBay(out RawKind? homeless, Forklift who)
        {
            int best = -1;
            homeless = null;
            for (int i = 0; i < Yard.Bays; i++)
            {
                if (!yard.CanPick(i)) continue;
                var kind = yard.LoadAt(i).kind;
                if (RoomFor(kind, Vector3.zero) == null) { homeless = kind; continue; }
                if (!Links(who, kind)) continue;
                if (best < 0 || yard.Order(i) < yard.Order(best)) best = i;
            }
            return best;
        }

        // ---------- Trajetos ----------

        public int Version => grid.Version;
        /// <summary>Chão onde uma empilhadora pode andar, esteja livre ou não.</summary>
        public bool Floor(Vector2Int c) => FactoryGrid.InStore(c) || Ground.Contains(c);
        public bool Free(Vector2Int c) => Walk(c);

        /// <summary>Esta empilhadora consegue ir do pátio a uma estante deste material com lugar?</summary>
        public bool Links(Forklift who, RawKind kind) => who.Serves(GateInside) && RoomFor(kind, Vector3.zero, who) != null;

        /// <summary>O que os trajetos deixam por fazer, ou null.</summary>
        public string Unlinked()
        {
            if (!receiver.track.Any || !feeder.track.Any) return null;
            foreach (var d in docks)
                if (!d.off && Reaches(d) && Stored(d.Wanted) > 0 && !System.Array.Exists(Both, f => f.Serves(d.Stand) && shelves.Exists(s => s.kind == d.Wanted && s.Count > 0 && f.Serves(s))))
                    return $"Nenhum trajeto leva {RawLoad.Name(d.Wanted)} à {NameOf(d).ToLower()}. Desenha-o até lá.";
            for (int i = 0; i < Yard.Bays; i++)
                if (yard.CanPick(i) && yard.LoadAt(i).kind is var k && RoomFor(k, Vector3.zero) != null && !System.Array.Exists(Both, f => Links(f, k)))
                    return $"Nenhum trajeto vai do portão à estante de {RawLoad.Name(k)}. Desenha-o até lá.";
            return null;
        }

        Forklift[] both;
        /// <summary>A amarela e a laranja, por esta ordem.</summary>
        public Forklift[] Both => both ??= new[] { feeder, receiver };

        /// <summary>A que é que o trajeto desta empilhadora chega.</summary>
        public string About(Forklift f)
        {
            if (!f.track.Any) return "Sem trajeto: anda por onde quiser.";
            var to = new List<string>();
            if (f.Serves(GateInside)) to.Add("pátio");
            foreach (var d in docks) if (f.Serves(d.Stand)) to.Add(NameOf(d).ToLower());
            int n = shelves.FindAll(f.Serves).Count;
            if (n > 0) to.Add(n == 1 ? "1 estante" : n + " estantes");
            return to.Count == 0 ? "Ainda não chega a lado nenhum." : "Chega a: " + string.Join(", ", to) + "." + (n == 0 ? " Falta passar à frente de uma estante." : to.Count == 1 ? " Falta ir ao portão ou a uma entrada." : "");
        }

        // ---------- Pôr estantes ----------

        static readonly Vector2Int GateInside = new Vector2Int(-8, FactoryGrid.StoreSouth);

        /// <summary>Células que têm de ficar sempre livres: o corredor das entradas e o portão.</summary>
        bool KeepClear(Vector2Int c) => docks.Exists(d => Dock.Approach(d.cell, d.rot).Contains(c)) || (c.x >= GateWest && c.x <= GateEast && c.y <= FactoryGrid.StoreSouth + 1);

        /// <summary>O que se está a mudar de sítio: o lugar conta como livre.</summary>
        Entity moving;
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
            var now = Flood();
            bool open = now.Contains(Shelf.Stand(origin, rot)) && StillOpen(now);
            extra.Clear();
            return open ? null : "Aqui fechava o caminho até outra estante.";
        }

        /// <summary>Todas as estantes e entradas a que hoje se chega continuam ao alcance?</summary>
        bool StillOpen(HashSet<Vector2Int> now) =>
            shelves.TrueForAll(s => s == moving || now.Contains(Shelf.Stand(s.origin, s.rot))) && docks.TrueForAll(d => d == moving || now.Contains(d.Stand) || !Reached.Contains(d.Stand));

        // ---------- Entradas ----------

        public string NameOf(Dock d) => docks.Count == 1 ? "Entrada" : "Entrada " + (docks.IndexOf(d) + 1);

        /// <summary>Porque é que uma entrada não pode ficar aqui, ou null se pode. old = a que se está a mudar.</summary>
        public string RefuseDock(Vector2Int cell, int rot, Dock old = null)
        {
            moving = old;
            string no = NoDock(cell, rot);
            moving = null;
            extra.Clear();
            return no;
        }

        string NoDock(Vector2Int cell, int rot)
        {
            if (FactoryGrid.Level(cell) != 0) return "As entradas ficam só no rés do chão.";
            var cells = Dock.Footprint(cell, rot);
            if (cells.Exists(c => !FactoryGrid.Inside(c) || Taken(c))) return "Aqui não cabe. A entrada ocupa 3 por 2 células livres.";
            if (!FactoryGrid.Inside(cell + Dir.Cell(rot))) return "À frente tem de haver lugar para um tapete.";
            if (Dock.Aisle(cell, rot).Exists(c => !Walk(c))) return "Falta espaço atrás: a empilhadora precisa de 3 por 3 células livres.";
            if (cells.Exists(KeepClearOfOthers)) return "Aqui tapava o caminho até outra entrada.";
            if (cells.Exists(c => receiver.Uses(c) || feeder.Uses(c))) return "Vem aí uma empilhadora. Espera que ela passe.";
            extra.UnionWith(cells);
            var now = Flood();
            if (!now.Contains(Dock.StandAt(cell, rot))) return "Daqui ao armazém não há caminho livre para a empilhadora.";
            return StillOpen(now) ? null : "Aqui fechava o caminho até outra entrada.";
        }

        bool KeepClearOfOthers(Vector2Int c) => docks.Exists(d => d != moving && Dock.Aisle(d.cell, d.rot).Contains(c));

        /// <summary>A empilhadora consegue chegar a esta entrada?</summary>
        public bool Reaches(Dock d) => Reached.Contains(d.Stand) && Reached.Contains(d.cell - Dir.Cell(d.rot) * 2) && Reached.Contains(d.cell - Dir.Cell(d.rot) * 3);

        readonly HashSet<Dock> cutOff = new HashSet<Dock>();

        /// <summary>A entrada que ficou sem caminho desde a última vez que se perguntou, ou null.</summary>
        public Dock JustCut()
        {
            Dock cut = null;
            foreach (var d in docks)
                if (Reaches(d)) cutOff.Remove(d);
                else if (cutOff.Add(d)) cut = d;
            return cut;
        }

        /// <summary>A entrada que mais precisa de material e que se pode abastecer agora, ou null.</summary>
        /// <param name="who">Para esta empilhadora. A entrada de que a outra já está a tratar conta como se a carga já lá estivesse.</param>
        /// <param name="low">Só conta com este número de peças ou menos.</param>
        public Dock NextDock(Vector3 from, Forklift who, int low = LoadSize / 2)
        {
            Dock best = null, but = who.other.Serving;
            int Has(Dock d) => d.Count + (d == but ? LoadSize : 0);
            foreach (var d in docks)
            {
                // Com a estante ao lado, uma só chega: as duas no mesmo corredor atrapalhavam-se.
                if (d == but && (StockOf(d.Wanted, from, who)?.go.transform.position - d.StandWorld)?.magnitude < 9) continue;
                if (d.off || d.Stopped || Has(d) > low || !Reaches(d) || !who.Serves(d.Stand) || StockOf(d.Wanted, from, who) == null) continue;
                if (best == null || Has(d) < Has(best) || (Has(d) == Has(best) && (d.StandWorld - from).sqrMagnitude < (best.StandWorld - from).sqrMagnitude)) best = d;
            }
            return best;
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

        readonly HashSet<Vector2Int> extra = new HashSet<Vector2Int>(), floor = new HashSet<Vector2Int>();
        HashSet<Vector2Int> reached;
        int shape = -1, version = -1;
        Vector3 partsAt;

        /// <summary>Chão da fábrica onde as empilhadoras podem andar: as células dela no rés do chão e uma fila à volta.</summary>
        HashSet<Vector2Int> Ground
        {
            get
            {
                var parts = Game.I.shelf;
                var at = parts != null ? parts.At : default;
                if (shape == FactoryGrid.Shape && at == partsAt) return floor;
                (shape, partsAt, version) = (FactoryGrid.Shape, at, -1);
                floor.Clear();
                foreach (var c in FactoryGrid.Cells(0))
                    for (int x = -1; x <= 1; x++)
                        for (int z = -1; z <= 1; z++)
                        {
                            var n = c + new Vector2Int(x, z);
                            if (FactoryGrid.Inside(n) || (FactoryGrid.Indoor(n) && (parts == null || !parts.Covers(n)))) floor.Add(n);
                        }
                return floor;
            }
        }

        /// <summary>Onde as empilhadoras conseguem chegar hoje.</summary>
        HashSet<Vector2Int> Reached
        {
            get
            {
                var _ = Ground;
                if (version == grid.Version) return reached;
                version = grid.Version;
                var (m, e) = (moving, new List<Vector2Int>(extra));
                moving = null;
                extra.Clear();
                reached = Flood();
                moving = m;
                extra.UnionWith(e);
                return reached;
            }
        }

        /// <summary>Todas as células a que se chega a partir do portão.</summary>
        HashSet<Vector2Int> Flood()
        {
            var all = new HashSet<Vector2Int> { GateInside };
            var open = new Queue<Vector2Int>(all);
            while (open.Count > 0)
            {
                var c = open.Dequeue();
                for (int d = 0; d < 4; d++) if (c + Dir.Cell(d) is var n && !all.Contains(n) && Step(c, n)) { all.Add(n); open.Enqueue(n); }
            }
            return all;
        }

        readonly Vector3[] places = new Vector3[2];
        (int, int, int) placed = (-1, 0, 0);

        /// <summary>
        /// Onde uma empilhadora parada espera: perto do sítio dela (a 0 junto da primeira entrada, a 1 junto do portão), mas
        /// fora das passagens, das frentes das estantes e das entradas.
        /// </summary>
        public Vector3 PlaceOf(int who)
        {
            var now = (grid.Version, feeder.track.Version, receiver.track.Version);
            if (placed == now) return places[who];
            placed = now;
            var busy = new HashSet<Vector2Int>();
            foreach (var d in docks) busy.UnionWith(Dock.Approach(d.cell, d.rot));
            foreach (var s in shelves) busy.UnionWith(Shelf.Aisle(s.origin, s.rot));
            for (int i = 0; i < 2; i++)
            {
                var want = i == 0 && Reaches(docks[0]) ? docks[0].Stand : GateInside;
                // A outra a meio caminho entre o portão e a entrada, que é onde costumam estar as estantes.
                if (i == 1 && Reaches(docks[0])) want = Cell((World(GateInside) + docks[0].StandWorld) / 2);
                float best = float.MaxValue;
                places[i] = new Vector3(want.x, 0, want.y);
                var track = Both[i].track;
                foreach (var c in track.Any ? track.Main : Reached)
                {
                    if (!track.Any && !FactoryGrid.InStore(c)) continue;
                    // Num canto do armazém, encostada a qualquer coisa, estorva menos do que no meio.
                    int open = 0;
                    for (int s = 0; s < 4; s++) if (Walk(c + Dir.Cell(s))) open++;
                    float cost = (c - want).magnitude + open * 0.5f + (busy.Contains(c) ? 12 : 0) + (c.x >= GateWest - 1 && c.x <= GateEast + 1 ? 6 : 0) + (i == 1 && (c - Cell(places[0])).sqrMagnitude < 14 ? 20 : 0);
                    if (cost < best) (best, places[i]) = (cost, new Vector3(c.x, 0, c.y));
                }
            }
            return places[who];
        }

        static Vector3 World(Vector2Int c) => new Vector3(c.x, 0, c.y);
        static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));

        /// <summary>O que está montado mudou, e agora há uma coisa em cima deste caminho?</summary>
        public bool Broken(List<Vector2Int> route, ref int seen)
        {
            if (seen == grid.Version) return false;
            seen = grid.Version;
            return route.Exists(c => !Walk(c));
        }

        /// <summary>Daqui já não se volta ao armazém: montaram coisas a toda a volta.</summary>
        public bool Trapped(Vector2Int c) => Route(c, GateInside) == null;

        static bool Outdoors(Vector2Int c) => c.x >= Mathf.Min(FactoryGrid.StoreWest, Mathf.RoundToInt(Yard.X) - 6) && c.x <= (Yard.X < -10 ? GateEast : FactoryGrid.StoreEast) && c.y >= LaneSouth && c.y < FactoryGrid.StoreSouth;

        bool Walk(Vector2Int c) => (((FactoryGrid.InStore(c) || Ground.Contains(c)) && !Taken(c)) || Outdoors(c)) && !extra.Contains(c);

        bool Step(Vector2Int a, Vector2Int b)
        {
            if (!Walk(b)) return false;
            // Entre dentro e fora só se passa pelo portão.
            bool outside = Outdoors(a);
            return outside == Outdoors(b) || (a.x >= GateWest && a.x <= GateEast && FactoryGrid.InStore(outside ? b : a));
        }

        /// <summary>
        /// Caminho até ao sítio mais perto onde uma empilhadora não estorva a outra, sem passar por ela. Null se não há.
        /// </summary>
        public List<Vector2Int> Aside(Vector2Int from, List<Vector2Int> busy, Vector3 other, TruckPath track) =>
            // De preferência tão longe que a outra nem chegue a parar por causa dela, e sem sair do trajeto.
            (track.Any ? Aside(from, busy, other, 11, track) ?? Aside(from, busy, other, 5, track) : null) ?? Aside(from, busy, other, 11, null) ?? Aside(from, busy, other, 5, null);

        List<Vector2Int> Aside(Vector2Int from, List<Vector2Int> busy, Vector3 other, int room, TruckPath track)
        {
            var back = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var open = new Queue<Vector2Int>();
            open.Enqueue(from);
            float Gap(Vector2Int c) => new Vector2(c.x - other.x, c.y - other.z).magnitude;
            while (open.Count > 0)
            {
                var c = open.Dequeue();
                if (Gap(c) >= 3 && !busy.Exists(b => (b - c).sqrMagnitude < room))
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
                    if (back.ContainsKey(n) || !Step(c, n) || (track != null && !track.Has(n)) || (FactoryGrid.Inside(n) && !FactoryGrid.Inside(from)) || (Gap(n) < 2.4f && Gap(n) < Gap(c))) continue;
                    back[n] = c;
                    open.Enqueue(n);
                }
            }
            return null;
        }

        /// <summary>
        /// Por onde a outra vai passar, e para que lados: cada célula do caminho dela e as duas ao lado.
        /// </summary>
        static Dictionary<Vector2Int, int> Traffic(Forklift other)
        {
            var ways = new Dictionary<Vector2Int, int>();
            if (other == null) return ways;
            var path = other.Ahead();
            for (int i = 0; i + 1 < path.Count; i++)
                for (int d = 0; d < 4; d++)
                {
                    if (path[i] + Dir.Cell(d) != path[i + 1]) continue;
                    foreach (var c in new[] { path[i], path[i] + Dir.Cell((d + 1) & 3), path[i] + Dir.Cell((d + 3) & 3) })
                        ways[c] = (ways.TryGetValue(c, out int had) ? had : 0) | 1 << d;
                }
            return ways;
        }

        /// <summary>
        /// Caminho mais curto de célula em célula, com poucas curvas e de preferência longe das estantes.
        /// Com outra empilhadora a andar, foge de se encontrar com ela de frente. Null se não há caminho.
        /// </summary>
        public List<Vector2Int> Route(Vector2Int from, Vector2Int to, Forklift who = null) =>
            who == null || !who.track.Any ? Route(from, to, who, null, false) : Route(from, to, who, who.track, true) ?? Route(from, to, who, who.track, false);

        /// <param name="only">Só pela linha desenhada. Senão, sai dela onde não há outro remédio.</param>
        List<Vector2Int> Route(Vector2Int from, Vector2Int to, Forklift who, TruckPath track, bool only)
        {
            var traffic = Traffic(who?.other);
            bool By(Vector2Int c, Vector2Int end) => Mathf.Abs(c.x - end.x) + Mathf.Abs(c.y - end.y) <= TruckPath.Reach;
            bool Gate(Vector2Int c) => Outdoors(c) || (c.x >= GateWest && c.x <= GateEast && c.y <= FactoryGrid.StoreSouth + 2);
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
                    if (track != null && !track.Has(n))
                    {
                        if (only && !By(n, from) && !By(n, to) && !Gate(n)) continue;
                        // Só corta por fora se não houver volta: mais vale andar mais e seguir o desenho.
                        price += 30;
                    }
                    // Pela fábrica só quando é preciso.
                    if (track == null && FactoryGrid.Inside(n)) price += 1;
                    for (int s = 0; s < 4; s++) if (!Walk(n + Dir.Cell(s))) price += 0.4f;
                    if (traffic.TryGetValue(n, out int ways)) price += (ways & 1 << ((d + 2) & 3)) != 0 ? 3 : (ways & ~(1 << d)) != 0 ? 0.4f : 0;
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
