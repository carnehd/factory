using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// As matérias-primas, do camião à linha: pátio de descarga do lado de fora, estantes postas pelo jogador e as
    /// empilhadoras que ele quiser, duas ao princípio, que trazem as cargas do pátio para as estantes e as levam das estantes para as entradas.
    /// </summary>
    public sealed class Warehouse
    {
        /// <summary>Peças em cada carga, que é o que uma empilhadora leva de uma vez.</summary>
        public const int LoadSize = 6;
        public static readonly int[] Amounts = { 6, 12, 18, 24, 36, 48 };
        public static readonly Substance[] Materials = { Substance.Madeira, Substance.Ferro, Substance.Alumínio, Substance.Cobre, Substance.Plástico, Substance.Vidro, Substance.Areia };
        /// <summary>Os que podem andar num tapete tal como chegam: o grão de plástico vai direto para a máquina.</summary>
        public static readonly Substance[] OnBelts = System.Array.FindAll(Materials, m => m != Substance.Plástico);
        public static readonly RawForm[] Forms = { RawForm.Cubo, RawForm.Cilindro, RawForm.Barra, RawForm.Varão, RawForm.Rolo, RawForm.Tábua, RawForm.Chapa };
        static readonly RawForm[] onlySheets = { RawForm.Chapa }, onlyGrain = { RawForm.Cubo }, copper = { RawForm.Varão, RawForm.Chapa, RawForm.Rolo }, copperParts = { RawForm.Varão, RawForm.Chapa };
        /// <summary>As formas em que se compra cada material. O vidro só vem em chapas: as outras fazem-se no forno. O cobre não vem em cubos.</summary>
        public static RawForm[] FormsOf(Substance m) => m switch { Substance.Vidro => onlySheets, Substance.Cobre => copper, Substance.Areia or Substance.Plástico => onlyGrain, _ => Forms };
        /// <summary>Destas, as que se trabalham numa máquina e andam num tapete: o fio e o grão ficam de fora.</summary>
        public static RawForm[] PartsOf(Substance m) => m == Substance.Cobre ? copperParts : FormsOf(m);
        /// <summary>Só se compra de uma maneira: não há forma a escolher.</summary>
        public static bool Single(Substance m) => FormsOf(m).Length == 1;
        /// <summary>Esta forma neste material ou, se não se vender assim, a que se vende.</summary>
        public static RawKind Kind(RawForm f, Substance m) => Fit(f, m, FormsOf(m));
        /// <summary>O mesmo, mas só com o que anda num tapete.</summary>
        public static RawKind Part(RawForm f, Substance m) => Fit(f, m, PartsOf(m));
        static RawKind Fit(RawForm f, Substance m, RawForm[] of) => new RawKind(System.Array.IndexOf(of, f) >= 0 ? f : of[0], m);

        /// <summary>Portão na parede da frente e corredor lá fora, ao longo das cargas.</summary>
        public const int GateWest = -9, GateEast = -7, LaneSouth = -5;
        const float YardZ = -9.4f;

        readonly FactoryGrid grid;
        public readonly Yard yard;
        /// <summary>As empilhadoras. Ao princípio são a amarela, que espera junto da entrada, e a laranja, perto do portão.</summary>
        public readonly List<Forklift> trucks = new List<Forklift>();
        public const int MaxTrucks = 8;
        /// <summary>As duas primeiras, para os ensaios.</summary>
        public Forklift feeder => trucks[0];
        public Forklift receiver => trucks[Mathf.Min(1, trucks.Count - 1)];
        readonly Transform world;
        public readonly List<Shelf> shelves = new List<Shelf>();

        /// <summary>As entradas das linhas. A primeira existe sempre.</summary>
        public readonly List<Dock> docks = new List<Dock>();
        /// <summary>As máquinas de reciclar vidro: deixam caixas de areia para arrumar.</summary>
        public readonly List<GlassPlant> crushers = new List<GlassPlant>();

        /// <summary>As máquinas do fim da linha.</summary>
        public readonly List<Gear> gears = new List<Gear>();
        /// <summary>A empilhadora consegue chegar ao que esta máquina tem para levar?</summary>
        public bool Reaches(Gear g) => Reached.Contains(g.Stand) && Reached.Contains(g.Before);
        /// <summary>O que está mais perto e que esta empilhadora pode ir buscar para levar para fora, ou null.</summary>
        public Gear NextHaul(Forklift who)
        {
            Gear best = null;
            foreach (var g in gears)
            {
                if (!g.Waiting || g.fetcher != null && g.fetcher != who || !Reaches(g) || !who.Serves(g.Stand) || !who.Serves(GateInside)) continue;
                if (best == null || (g.StandWorld - who.Position).sqrMagnitude < (best.StandWorld - who.Position).sqrMagnitude) best = g;
            }
            return best;
        }

        /// <summary>A empilhadora consegue chegar à caixa desta máquina?</summary>
        public bool Reaches(GlassPlant p) => Reached.Contains(p.Stand) && Reached.Contains(p.BoxCell) && Reached.Contains(p.cell + Dir.Cell(p.rot) * 3);

        /// <summary>A caixa de areia mais perto que esta empilhadora pode ir buscar agora, ou null.</summary>
        public GlassPlant NextBox(Forklift who)
        {
            GlassPlant best = null;
            foreach (var p in crushers)
            {
                if (!p.Ready || p.fetcher != null && p.fetcher != who || !Reaches(p) || !who.Serves(p.Stand) || RoomFor(RawKind.Sand, p.StandWorld, who) == null) continue;
                if (best == null || (p.StandWorld - who.Position).sqrMagnitude < (best.StandWorld - who.Position).sqrMagnitude) best = p;
            }
            return best;
        }
        /// <summary>Os depósitos das máquinas que a empilhadora enche.</summary>
        public readonly List<Supply> supplies = new List<Supply>();
        public bool Reaches(Supply s) => s.Near(Reached.Contains);
        /// <summary>O depósito mais vazio que esta empilhadora pode encher agora, com este número de sacos ou menos, ou null.</summary>
        public Supply NextSupply(Forklift who, float low)
        {
            Supply best = null;
            foreach (var s in supplies)
            {
                if (!s.Hungry(Mathf.Min(low, s.low)) || s.fetcher != null && s.fetcher != who || !Reaches(s) || !who.Serves(s.Stand) || StockOf(s.kind, who.Position, who) == null) continue;
                if (best == null || s.Stock < best.Stock) best = s;
            }
            return best;
        }

        /// <summary>O que o jogador quer na primeira entrada.</summary>
        public RawKind Wanted { get => docks[0].Wanted; set => docks[0].Wanted = value; }
        /// <summary>Carga lá fora que não tem estante onde caiba.</summary>
        public RawKind? Homeless => trucks.Find(f => f.Homeless != null)?.Homeless;
        /// <summary>Cargas arrumadas nas estantes e levadas às entradas, por todas.</summary>
        public int Stowed { get { int n = 0; foreach (var f in trucks) n += f.Stowed; return n; } }
        public int Fed { get { int n = 0; foreach (var f in trucks) n += f.Fed; return n; } }

        /// <summary>Só para os ensaios: as estantes nunca se esvaziam.</summary>
        public bool Endless;
        /// <summary>Só para os ensaios: as entradas enchem-se sozinhas, sem esperar pelas empilhadoras.</summary>
        public bool SelfFed;

        public Warehouse(Transform world, FactoryGrid grid, Dock dock)
        {
            (this.grid, this.world) = (grid, world);
            docks.Add(dock);
            yard = new Yard(world, new Vector3(Yard.X, 0, YardZ), 180);
            AddTruck(0, 0, dock.StandWorld, 270);
            AddTruck(1, 1, new Vector3(-8, 0, -2), 180);
        }

        // ---------- Empilhadoras ----------

        int fleet;

        Forklift AddTruck(int type, int color, Vector3 at, float yaw)
        {
            var f = new Forklift(world, this, type, color, at, yaw);
            // Enquanto não houver razão para outra coisa, passam primeiro as mais antigas.
            foreach (var o in trucks) o.Beat(f);
            trucks.Add(f);
            fleet++;
            return f;
        }

        /// <summary>Junta uma empilhadora, já no sítio onde vai esperar. A cor do trajeto é a primeira que estiver livre.</summary>
        public Forklift AddTruck(int type, int color = -1)
        {
            if (trucks.Count >= MaxTrucks) return null;
            if (color < 0 || color >= MaxTrucks || trucks.Exists(f => f.color == color)) for (color = 0; trucks.Exists(f => f.color == color);) color++;
            var made = AddTruck(type, color, World(GateInside), 180);
            made.Sit(PlaceOf(made));
            return made;
        }

        /// <summary>As empilhadoras de uma fábrica guardada, por esta ordem.</summary>
        public void SetTrucks(List<(int type, int color)> all)
        {
            // As que já cá estão e são iguais ficam.
            int same = 0;
            while (same < all.Count && same < trucks.Count && trucks[same].type == all[same].type && trucks[same].color == all[same].color) same++;
            while (trucks.Count > same) RemoveTruck(trucks[trucks.Count - 1]);
            for (int i = same; i < all.Count; i++) AddTruck(all[i].type, all[i].color);
        }

        /// <summary>Quantas empilhadoras podem trabalhar ao mesmo tempo: mais estantes, mais sítios por onde se espalharem.</summary>
        public int Useful => Mathf.Max(3, 2 + shelves.Count / 2);

        public void RemoveTruck(Forklift f)
        {
            trucks.Remove(f);
            foreach (var o in trucks) o.Forget(f);
            f.Remove();
            fleet++;
        }

        /// <summary>O nome de uma empilhadora. Com várias do mesmo tipo, levam número.</summary>
        public string NameOf(Forklift f)
        {
            var same = trucks.FindAll(o => o.type == f.type);
            return Forklift.NameOf(f.type) + (same.Count > 1 ? " " + (same.IndexOf(f) + 1) : "");
        }

        /// <summary>Acerta os modelos, uma vez por imagem.</summary>
        public void Show(float dt) { foreach (var f in trucks) f.Show(dt); }

        /// <summary>A fábrica mudou de forma. Se o pátio estiver no caminho, muda-se, e a empilhadora de fora recomeça.</summary>
        public void PlaceYard()
        {
            var at = new Vector3(Yard.X, 0, YardZ);
            if (yard.stage.localPosition == at) return;
            yard.MoveTo(at);
            foreach (var f in trucks) f.Restart();
        }

        public void Tick(float dt)
        {
            foreach (var s in shelves) if (s.endless) s.Tick(dt); else if (Endless && s.Count <= LoadSize) s.Add(LoadSize);
            if (SelfFed) foreach (var d in docks) if (d.Count == 0 && !d.off && !d.Stopped) d.Unload(d.Wanted, LoadSize);
            yard.Tick(dt);
            foreach (var f in trucks) f.Tick(dt);
        }

        // ---------- Encomendas e contas ----------

        /// <summary>Encomenda peças, em cargas de seis. Cada camião traz duas cargas no máximo.</summary>
        /// <param name="paid">O que se pagou por tudo. Reparte-se pelas cargas.</param>
        public void Order(RawKind kind, int count, int paid = 0)
        {
            var truck = new List<(RawKind, int, int)>();
            int Until(int n) => Mathf.RoundToInt(paid * (float)n / count);
            for (int left = count; left > 0; left -= LoadSize)
            {
                int n = Mathf.Min(left, LoadSize), done = count - left;
                truck.Add((kind, n, Until(done + n) - Until(done)));
                if (truck.Count < 2 && left > LoadSize) continue;
                yard.Send(truck);
                truck = new List<(RawKind, int, int)>();
            }
        }

        public int Stored(RawKind kind) { int n = 0; foreach (var s in shelves) if (s.Gives(kind)) n += s.endless ? Shelf.Capacity : s.Count; return n; }
        /// <summary>Há uma estante sem fim deste material.</summary>
        public bool Unlimited(RawKind kind) => shelves.Exists(s => s.endless && s.Gives(kind));
        public int Outside(RawKind kind) => yard.Count(kind);
        /// <summary>Tudo o que há deste material por usar: nas estantes, a chegar, nas empilhadoras e nas mesas das entradas.</summary>
        public int Have(RawKind kind)
        {
            int n = Stored(kind) + Outside(kind);
            foreach (var f in trucks) if (f.Load != null && f.Load.kind == kind) n += f.Load.count;
            foreach (var d in docks) if (d.Stock().TryGetValue(kind, out int on)) n += on;
            return n;
        }
        public bool HasShelf(RawKind kind) => shelves.Exists(s => s.Gives(kind));
        /// <summary>Peças que as estantes deste material ainda levam, depois de arrumado tudo o que já vem.</summary>
        public int Room(RawKind kind)
        {
            int n = -Outside(kind);
            foreach (var s in shelves) if (s.endless) n += s.Gives(kind) ? 99 * LoadSize : 0; else if (s.kind == kind) for (int i = 0; i < Shelf.Slots; i++) if (s.LoadAt(i) == null) n += LoadSize;
            foreach (var f in trucks) if (f.Load != null && f.Load.kind == kind) n -= f.Load.count;
            return Mathf.Max(0, n);
        }

        /// <summary>O mínimo deste material: o das estantes dele, somado.</summary>
        public int Least(RawKind kind) { int n = 0; foreach (var s in shelves) if (s.kind == kind) n += s.least; return n; }
        /// <summary>O que há deste material nas estantes e o que ainda vem para elas: camiões, pátio e empilhadoras que o vão arrumar.</summary>
        public int Stocked(RawKind kind)
        {
            int n = Stored(kind) + Outside(kind);
            foreach (var f in trucks) if (f.Load != null && f.Load.kind == kind && f.Serving == null) n += f.Load.count;
            return n;
        }

        /// <summary>Põe peças diretamente nas estantes deste material. Devolve as que não couberam.</summary>
        public int Store(RawKind kind, int n)
        {
            foreach (var s in shelves) if (!s.endless && s.kind == kind && n > 0) n = s.Add(n);
            return Unlimited(kind) ? 0 : n;
        }

        /// <summary>Estante com lugar para uma carga deste material, a mais perto de onde ela está.</summary>
        public Shelf RoomFor(RawKind kind, Vector3 from, Forklift who = null, bool anywhere = false) => Nearest(s => s.Gives(kind) && s.Empty(who != null && who.Short) >= 0, from, who, anywhere);
        public Shelf StockOf(RawKind kind, Vector3 from, Forklift who = null) => Nearest(s => s.Gives(kind) && s.Full() >= 0, from, who);

        /// <param name="who">Só estantes a que esta empilhadora chega. As que outra está a usar, só se não houver mais nenhuma.</param>
        /// <param name="anywhere">Mesmo fora do trajeto dela.</param>
        Shelf Nearest(System.Predicate<Shelf> ok, Vector3 from, Forklift who, bool anywhere = false)
        {
            Shelf best = null;
            float d = float.MaxValue;
            foreach (var s in shelves)
            {
                if (!ok(s) || (who != null && !anywhere && !who.Serves(s))) continue;
                float e = (s.go.transform.position - from).sqrMagnitude + (who != null && trucks.Exists(f => f != who && f.Using == s) ? 1e6f : 0);
                if (e < d) { d = e; best = s; }
            }
            return best;
        }

        /// <summary>Nenhuma empilhadora tem onde pôr este material.</summary>
        public bool Stuck(RawKind kind) => !trucks.Exists(f => f.Works && Links(f, kind));
        /// <summary>Nesta coluna do pátio, a carga da frente não tem para onde ir e tapa a de trás, que tem?</summary>
        bool Blocked(int back) => yard.LoadAt(back) != null && yard.LoadAt(back + 4) != null && !yard.Held(back) && !yard.Held(back + 4)
            && Stuck(yard.LoadAt(back + 4).kind) && !Stuck(yard.LoadAt(back).kind);
        /// <summary>Para onde se desvia a carga da frente, para chegar à deste lugar, ou -1.</summary>
        public int Aside(int back) => yard.Spot(Stuck, back);
        /// <summary>Um sítio para uma carga que volta ao pátio, ou -1.</summary>
        public int Spot() => yard.Spot(Stuck);

        /// <summary>Uma carga presa atrás de outra, sem lugar livre para desviar a da frente, ou null.</summary>
        public (RawKind front, RawKind back)? Jam()
        {
            for (int i = 0; i < 4; i++) if (Blocked(i) && Aside(i) < 0) return (yard.LoadAt(i + 4).kind, yard.LoadAt(i).kind);
            return null;
        }

        /// <summary>
        /// A carga que chegou há mais tempo, a que se consiga chegar e que tenha estante, ou -1. Se não houver, uma que esteja
        /// atrás de outra sem estante, quando há para onde desviar essa.
        /// </summary>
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
            if (best >= 0) return best;
            for (int i = 0; i < 4; i++)
                if (Blocked(i) && Links(who, yard.LoadAt(i).kind) && Aside(i) >= 0 && (best < 0 || yard.Order(i) < yard.Order(best))) best = i;
            return best;
        }

        // ---------- Trajetos ----------

        public int Version => grid.Version + FactoryGrid.Shape;
        /// <summary>Chão onde uma empilhadora pode andar, esteja livre ou não.</summary>
        public bool Floor(Vector2Int c) => FactoryGrid.InStore(c) || Ground.Contains(c);
        public bool Free(Vector2Int c) => Walk(c);

        /// <summary>Esta empilhadora consegue ir do pátio a uma estante deste material com lugar?</summary>
        public bool Links(Forklift who, RawKind kind) => who.Serves(GateInside) && RoomFor(kind, Vector3.zero, who) != null;

        /// <summary>O que os trajetos deixam por fazer, ou null.</summary>
        public string Unlinked()
        {
            if (trucks.Exists(f => !f.track.Any && f.Feeds)) return null;
            foreach (var d in docks)
                if (!d.open && !d.off && Reaches(d) && Stored(d.Wanted) > 0 && !trucks.Exists(f => f.Feeds && f.Serves(d.Stand) && shelves.Exists(s => s.Gives(d.Wanted) && s.Count > 0 && f.Serves(s))))
                    return $"Nenhum trajeto leva {RawLoad.Name(d.Wanted)} à {NameOf(d).ToLower()}. Desenha-o até lá.";
            for (int i = 0; i < Yard.Bays; i++)
                if (yard.CanPick(i) && yard.LoadAt(i).kind is var k && RoomFor(k, Vector3.zero) != null && !trucks.Exists(f => f.Works && Links(f, k)))
                    return $"Nenhum trajeto vai do portão à estante de {RawLoad.Name(k)}. Desenha-o até lá.";
            return null;
        }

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

        /// <summary>Do portão até à entrada, pelo caminho mais curto. Null se não há.</summary>
        internal List<Vector2Int> WayIn(Dock d) => Route(GateInside, d.Stand);

        static readonly Vector2Int GateInside = new Vector2Int(-8, FactoryGrid.StoreSouth);

        /// <summary>Células que têm de ficar sempre livres: o corredor das entradas e o portão.</summary>
        bool KeepClear(Vector2Int c) => docks.Exists(d => Dock.Approach(d.cell, d.rot).Contains(c)) || (c.x >= GateWest && c.x <= GateEast && c.y <= FactoryGrid.StoreSouth + 1);

        /// <summary>O que se está a mudar de sítio: o lugar conta como livre.</summary>
        Entity moving;
        bool Taken(Vector2Int c) => grid[c] != null && grid[c] != moving || grid.Over(c) != null || grid.Covered(c);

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
            if (NoShelf(origin, rot) is string no) return no;
            // Todas as estantes têm de continuar ao alcance das empilhadoras.
            extra.UnionWith(Shelf.Footprint(origin, rot));
            var now = Flood();
            bool open = now.Contains(Shelf.Stand(origin, rot)) && StillOpen(now);
            extra.Clear();
            return open ? null : "Aqui fechava o caminho até outra estante.";
        }

        /// <summary>
        /// Porque é que estas estantes e entradas não podem ficar aqui todas ao mesmo tempo, ou null. ovals são as células dos tapetes ovais
        /// que vêm com elas.
        /// </summary>
        public string RefuseAll(List<(Vector2Int at, int rot)> racks, List<(Vector2Int at, int rot, bool open)> tables, HashSet<Vector2Int> ovals)
        {
            foreach (var (at, rot) in racks) if (NoShelf(at, rot) is string no) return no;
            foreach (var (at, rot, open) in tables) if (NoTable(at, rot, open, ovals) is string no) return no;
            extra.UnionWith(ovals);
            foreach (var (at, rot) in racks) extra.UnionWith(Shelf.Footprint(at, rot));
            foreach (var (at, rot, _) in tables) extra.UnionWith(Dock.Footprint(at, rot));
            var now = Flood();
            bool clear = racks.TrueForAll(r => now.Contains(Shelf.Stand(r.at, r.rot))) && tables.TrueForAll(t => now.Contains(Dock.StandAt(t.at, t.rot))) && StillOpen(now);
            extra.Clear();
            return clear ? null : "Aqui as empilhadoras ficavam sem caminho.";
        }

        /// <summary>O mesmo que Refuse, sem ver o caminho.</summary>
        string NoShelf(Vector2Int origin, int rot)
        {
            var cells = Shelf.Footprint(origin, rot);
            if (cells.Exists(c => !FactoryGrid.InStore(c))) return "As estantes ficam na zona delas, dentro da linha azul. Aumenta-a em Espaço.";
            if (cells.Exists(Taken)) return "Já lá está uma estante.";
            if (cells.Exists(KeepClear)) return "Aqui tapava o caminho das empilhadoras.";
            var aisle = Shelf.Aisle(origin, rot);
            if (aisle.Exists(c => !FactoryGrid.InStore(c) || Taken(c))) return "Falta espaço à frente: a empilhadora precisa de 3 células livres.";
            foreach (var s in shelves) if (s != moving && Shelf.Aisle(s.origin, s.rot).Exists(cells.Contains)) return "Aqui tapava a frente de outra estante.";
            return cells.Exists(c => trucks.Exists(f => f.Uses(c))) ? "Vem aí uma empilhadora. Espera que ela passe." : null;
        }

        /// <summary>Porque é que a zona das estantes não pode ficar sem estas células, ou null se pode.</summary>
        public string RefuseLess(HashSet<Vector2Int> cells)
        {
            foreach (var s in shelves)
                if (s.cells.Exists(cells.Contains)) return "Há estantes em cima. Tira-as ou muda-as de sítio primeiro.";
                else if (Shelf.Aisle(s.origin, s.rot).Exists(cells.Contains)) return "Uma estante precisa deste espaço à frente dela.";
            foreach (var f in trucks) if (f.Busy) foreach (var c in cells) if (f.Uses(c)) return "Anda aí uma empilhadora. Espera que ela saia.";
            extra.UnionWith(cells);
            bool open = StillOpen(Flood());
            extra.Clear();
            return open ? null : "Assim deixava de se chegar a uma estante.";
        }

        /// <summary>As que ficaram fora do chão, porque ele encolheu, vão para o sítio de espera.</summary>
        public void Gather()
        {
            foreach (var f in trucks)
            {
                var c = Cell(f.Position);
                if (f.Manual || Floor(c) || Outdoors(c)) continue;
                f.Restart();
                f.Sit(PlaceOf(f));
            }
        }

        /// <summary>Todas as estantes e entradas a que hoje se chega continuam ao alcance?</summary>
        bool StillOpen(HashSet<Vector2Int> now) =>
            shelves.TrueForAll(s => s == moving || now.Contains(Shelf.Stand(s.origin, s.rot))) && docks.TrueForAll(d => d == moving || now.Contains(d.Stand) || !Reached.Contains(d.Stand));

        // ---------- Entradas ----------

        public string NameOf(Dock d)
        {
            var same = docks.FindAll(o => o.open == d.open);
            string name = d.open ? "Área de carga" : "Entrada";
            return same.Count == 1 ? name : name + " " + (same.IndexOf(d) + 1);
        }

        /// <summary>Porque é que uma entrada não pode ficar aqui, ou null se pode. old = a que se está a mudar.</summary>
        public string RefuseDock(Vector2Int cell, int rot, Dock old = null, bool open = false)
        {
            moving = old;
            string no = NoDock(cell, rot, old?.open ?? open);
            moving = null;
            extra.Clear();
            return no;
        }

        string NoDock(Vector2Int cell, int rot, bool open)
        {
            if (NoTable(cell, rot, open) is string no) return no;
            extra.UnionWith(Dock.Footprint(cell, rot));
            var now = Flood();
            if (!now.Contains(Dock.StandAt(cell, rot))) return "Daqui ao armazém não há caminho livre para a empilhadora.";
            return StillOpen(now) ? null : "Aqui fechava o caminho até outra entrada.";
        }

        /// <summary>O mesmo, sem ver o caminho. ovals são as células de tapetes ovais que ainda não estão postos.</summary>
        string NoTable(Vector2Int cell, int rot, bool open, HashSet<Vector2Int> ovals = null)
        {
            if (FactoryGrid.Level(cell) != 0) return "As entradas ficam só no rés do chão.";
            var cells = Dock.Footprint(cell, rot);
            if (cells.Exists(c => !FactoryGrid.Inside(c) || Taken(c))) return $"Aqui não cabe. A {(open ? "área de carga" : "entrada")} ocupa 3 por 2 células livres.";
            if (open && ovals?.Contains(cell + Dir.Cell(rot)) != true && !(grid[cell + Dir.Cell(rot)] is Oval o && o.Fits(cell + Dir.Cell(rot), rot))) return "Encosta a área de carga a um lado direito de um tapete oval.";
            if (!FactoryGrid.Inside(cell + Dir.Cell(rot))) return "À frente tem de haver lugar para um tapete.";
            if (Dock.Aisle(cell, rot).Exists(c => !Walk(c))) return "Falta espaço atrás: a empilhadora precisa de 3 por 3 células livres.";
            if (cells.Exists(KeepClearOfOthers)) return "Aqui tapava o caminho até outra entrada.";
            return cells.Exists(c => trucks.Exists(f => f.Uses(c))) ? "Vem aí uma empilhadora. Espera que ela passe." : null;
        }

        /// <summary>Porque é que uma coisa grande não pode ficar nestas células, por causa das empilhadoras, ou null.</summary>
        public string RefuseSpace(List<Vector2Int> cells)
        {
            if (cells.Exists(KeepClear)) return "Aqui tapava o caminho das empilhadoras.";
            if (cells.Exists(c => trucks.Exists(f => f.Uses(c)))) return "Vem aí uma empilhadora. Espera que ela passe.";
            extra.UnionWith(cells);
            bool open = StillOpen(Flood());
            extra.Clear();
            return open ? null : "Aqui fechava o caminho das empilhadoras.";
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
        /// <param name="who">Para esta empilhadora. As cargas que outras já levam para uma entrada contam como se já lá estivessem.</param>
        /// <param name="low">Só conta com este número de peças ou menos.</param>
        public Dock NextDock(Vector3 from, Forklift who, int low = LoadSize / 2)
        {
            if (SelfFed) return null;
            Dock best = null;
            int Coming(Dock d) { int n = 0; foreach (var f in trucks) if (f != who && f.Serving == d) n++; return n; }
            int Has(Dock d) => d.Count + Coming(d) * LoadSize;
            foreach (var d in docks)
            {
                if (d.open && !d.Ask(from, who)) continue;
                // Com a estante ao lado, uma só chega: as duas no mesmo corredor atrapalhavam-se.
                if (Coming(d) > 0 && (StockOf(d.Wanted, from, who)?.go.transform.position - d.StandWorld)?.magnitude < 9) continue;
                if (d.off || d.Stopped || Has(d) > low || !Reaches(d) || !who.Serves(d.Stand) || StockOf(d.Wanted, from, who) == null) continue;
                if (best == null || Has(d) < Has(best) || (Has(d) == Has(best) && (d.StandWorld - from).sqrMagnitude < (best.StandWorld - from).sqrMagnitude)) best = d;
            }
            return best;
        }

        public Shelf Add(RawKind kind, Vector2Int origin, int rot, Transform world, int id = 0, bool endless = false)
        {
            var s = new Shelf(kind, origin, rot, world, endless) { id = id };
            shelves.Add(s);
            grid.Add(s);
            return s;
        }

        /// <summary>O primeiro sítio onde cabe uma estante, a começar perto da entrada da linha.</summary>
        public bool FindSpot(out Vector2Int origin, out int rot)
        {
            foreach (int r in new[] { 1, 3, 0, 2 })
                for (int x = FactoryGrid.StoreEast; x >= FactoryGrid.StoreBounds.xMin; x--)
                    for (int i = 0; i < FactoryGrid.StoreBounds.height; i++)
                    {
                        // Primeiro ao pé da entrada; o fundo, só se não houver outro sítio.
                        int z = i <= 9 - FactoryGrid.StoreSouth ? 9 - i : FactoryGrid.StoreSouth + i;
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

        readonly List<Vector3> places = new List<Vector3>();
        (int, int, int) placed = (-1, 0, 0);

        /// <summary>
        /// Onde uma empilhadora parada espera: a primeira junto da entrada e as outras entre ela e o portão, longe umas das
        /// outras e fora das passagens, das frentes das estantes e das entradas.
        /// </summary>
        public Vector3 PlaceOf(Forklift who)
        {
            int drawn = 0;
            foreach (var f in trucks) drawn += f.track.Version;
            var now = (Version, fleet, drawn);
            if (placed == now) return Claim(who);
            placed = now;
            places.Clear();
            foreach (var f in trucks) f.claimed = null;
            var busy = Roads();
            // Encostada à berma de uma passagem ainda obriga as outras a parar.
            var edge = new HashSet<Vector2Int>();
            if (trucks.Count > 2) foreach (var c in busy) for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++) edge.Add(c + new Vector2Int(x, z));
            for (int i = 0; i < trucks.Count; i++)
            {
                var want = i == 0 && Reaches(docks[0]) ? docks[0].Stand : GateInside;
                // A outra a meio caminho entre o portão e a entrada, que é onde costumam estar as estantes.
                if (i > 0 && Reaches(docks[0])) want = Cell((World(GateInside) + docks[0].StandWorld) / 2);
                float best = float.MaxValue;
                var spot = new Vector3(want.x, 0, want.y);
                var track = trucks[i].track;
                foreach (var c in track.Any ? track.Main : Reached)
                {
                    if (!track.Any && !FactoryGrid.InStore(c)) continue;
                    // Num canto do armazém, encostada a qualquer coisa, estorva menos do que no meio.
                    int open = 0;
                    for (int s = 0; s < 4; s++) if (Walk(c + Dir.Cell(s))) open++;
                    float cost = (c - want).magnitude + open * 0.5f + (busy.Contains(c) ? 12 : 0) + (edge.Contains(c) ? 15 : 0) + (c.x >= GateWest - 1 && c.x <= GateEast + 1 ? 6 : 0);
                    foreach (var p in places) { int d = (c - Cell(p)).sqrMagnitude; cost += d < 5 ? 60 : d < 14 && trucks.Count < 3 ? 20 : 0; }
                    if (cost < best) (best, spot) = (cost, new Vector3(c.x, 0, c.y));
                }
                places.Add(spot);
            }
            return Claim(who);
        }

        /// <summary>
        /// Com muitas, cada uma fica com o lugar livre mais perto de onde está, em vez de atravessar o armazém até ao seu. As que
        /// têm trajeto esperam sempre no delas.
        /// </summary>
        Vector3 Claim(Forklift who)
        {
            if (trucks.Count < 3 || who.track.Any) return places[trucks.IndexOf(who)];
            if (who.claimed is Vector3 had) return had;
            float best = float.MaxValue;
            for (int i = 0; i < places.Count; i++)
            {
                if (trucks[i].track.Any || trucks.Exists(f => f != who && f.claimed == places[i])) continue;
                float d = (places[i] - who.Position).sqrMagnitude;
                // Onde está outra só em último caso: as que se juntam de seguida não aparecem umas em cima das outras.
                if (trucks.Exists(f => f != who && (f.Position - places[i]).sqrMagnitude < 4)) d += 1000;
                if (d < best) (best, who.claimed) = (d, places[i]);
            }
            return who.claimed.Value;
        }

        /// <summary>Onde se espera a vez para ir ao pátio: perto do portão, sem o tapar, e longe das outras.</summary>
        public Vector3 Queue(Forklift who)
        {
            float best = float.MaxValue;
            var spot = who.Position;
            foreach (var c in Reached)
            {
                if (!FactoryGrid.InStore(c)) continue;
                float cost = (c - GateInside).magnitude + 0.3f * (World(c) - who.Position).magnitude;
                if (c.x >= GateWest - 1 && c.x <= GateEast + 1 && c.y <= FactoryGrid.StoreSouth + 4) cost += 40;
                foreach (var f in trucks) if (f != who && (f.Position - World(c)).sqrMagnitude < 7) cost += 15;
                if (shelves.Exists(s => Shelf.Aisle(s.origin, s.rot).Contains(c))) cost += 5;
                if (cost < best) (best, spot) = (cost, World(c));
            }
            return spot;
        }

        /// <summary>Onde uma empilhadora parada estorva: à frente das estantes e das entradas e, com muitas, as passagens.</summary>
        internal HashSet<Vector2Int> Roads()
        {
            var busy = new HashSet<Vector2Int>();
            foreach (var d in docks) busy.UnionWith(Dock.Approach(d.cell, d.rot));
            foreach (var s in shelves) busy.UnionWith(Shelf.Aisle(s.origin, s.rot));
            if (trucks.Count > 2) Passages(busy);
            return busy;
        }

        /// <summary>Junta as passagens mais usadas: do portão e de cada entrada até às estantes, com uma célula para cada lado.</summary>
        void Passages(HashSet<Vector2Int> all)
        {
            var ends = new List<Vector2Int> { GateInside };
            foreach (var d in docks) if (Reaches(d)) ends.Add(d.Stand);
            foreach (var s in supplies) if (Reaches(s)) ends.Add(s.Stand);
            foreach (var end in ends)
            {
                var back = new Dictionary<Vector2Int, (Vector2Int from, int way)> { [end] = (end, -1) };
                var open = new Queue<Vector2Int>(back.Keys);
                while (open.Count > 0)
                {
                    var c = open.Dequeue();
                    // Primeiro a direito, para o caminho ter poucas curvas.
                    int way = back[c].way;
                    for (int i = 0; i < 4; i++)
                        if ((way < 0 ? i : (way + i) & 3) is var d && c + Dir.Cell(d) is var n && !back.ContainsKey(n) && !Outdoors(n) && Step(c, n)) { back[n] = (c, d); open.Enqueue(n); }
                }
                foreach (var s in shelves)
                    for (var c = Shelf.Stand(s.origin, s.rot); back.TryGetValue(c, out var b) && b.way >= 0; c = b.from)
                        for (int d = 0; d < 4; d++) { all.Add(c); all.Add(c + Dir.Cell(d)); }
            }
        }

        static Vector3 World(Vector2Int c) => new Vector3(c.x, 0, c.y);
        static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));

        /// <summary>O que está montado mudou, e agora há uma coisa em cima deste caminho?</summary>
        public bool Broken(List<Vector2Int> route, ref int seen)
        {
            if (seen == Version) return false;
            seen = Version;
            return route.Exists(c => !Walk(c));
        }

        /// <summary>Daqui já não se volta ao armazém: montaram coisas a toda a volta.</summary>
        public bool Trapped(Vector2Int c) => Route(c, GateInside) == null;

        /// <summary>Células do corredor do pátio, por onde as empilhadoras andam lá fora.</summary>
        internal static bool Outdoors(Vector2Int c) => c.x >= Mathf.Min(FactoryGrid.StoreWest, Mathf.RoundToInt(Yard.X) - 6) && c.x <= (Yard.X < -10 ? GateEast : FactoryGrid.StoreEast) && c.y >= LaneSouth && c.y < FactoryGrid.StoreSouth;

        bool Walk(Vector2Int c) => (((FactoryGrid.InStore(c) || Ground.Contains(c)) && !Taken(c)) || Outdoors(c)) && !extra.Contains(c);

        bool Step(Vector2Int a, Vector2Int b)
        {
            if (!Walk(b)) return false;
            // Entre dentro e fora só se passa pelo portão.
            bool outside = Outdoors(a);
            return outside == Outdoors(b) || (a.x >= GateWest && a.x <= GateEast && FactoryGrid.InStore(outside ? b : a));
        }

        /// <summary>
        /// Caminho até ao sítio mais perto onde uma empilhadora não estorva as outras, sem passar por elas. Null se não há.
        /// </summary>
        /// <param name="who">As que precisam de passar. Se não der para fugir de todas as que andam por ali, foge só destas.</param>
        public List<Vector2Int> Aside(Forklift f, List<Vector2Int> busy, List<Forklift> who)
        {
            var from = Cell(f.Position);
            List<Vector2Int> Try(List<Vector3> others)
            {
                // De preferência tão longe que a outra nem chegue a parar por causa dela, e sem sair do trajeto.
                var t = f.track;
                return (t.Any ? Aside(from, busy, others, 11, t) ?? Aside(from, busy, others, 5, t) : null) ?? Aside(from, busy, others, 11, null) ?? Aside(from, busy, others, 5, null)
                    ?? (trucks.Count > 2 ? Aside(from, busy, others, 3, null, 2) : null);
            }
            var all = trucks.FindAll(o => o != f).ConvertAll(o => o.Position);
            // Onde outra já se vai encostar também conta.
            foreach (var o in trucks) if (o != f && o.Beside is Vector2Int b) all.Add(World(b));
            return Try(all) ?? (who.Count < trucks.Count - 1 ? Try(who.ConvertAll(o => o.Position)) : null);
        }

        List<Vector2Int> Aside(Vector2Int from, List<Vector2Int> busy, List<Vector3> others, int room, TruckPath track, float apart = 3)
        {
            var back = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var open = new Queue<Vector2Int>();
            open.Enqueue(from);
            float Gap(Vector2Int c) { float d = 99; foreach (var o in others) d = Mathf.Min(d, new Vector2(c.x - o.x, c.y - o.z).magnitude); return d; }
            while (open.Count > 0)
            {
                var c = open.Dequeue();
                if (Gap(c) >= apart && !busy.Exists(b => (b - c).sqrMagnitude < room))
                {
                    var path = new List<Vector2Int> { c };
                    while (c != from) path.Add(c = back[c]);
                    path.Reverse();
                    return path;
                }
                for (int d = 0; d < 4; d++)
                {
                    var n = c + Dir.Cell(d);
                    // Pode afastar-se das outras, nunca chegar-se mais a elas.
                    if (back.ContainsKey(n) || !Step(c, n) || (track != null && !track.Has(n)) || (FactoryGrid.Inside(n) && !FactoryGrid.Inside(from)) || (Gap(n) < 2.4f && Gap(n) < Gap(c))) continue;
                    back[n] = c;
                    open.Enqueue(n);
                }
            }
            return null;
        }

        /// <summary>
        /// Por onde as outras vão passar, e para que lados: cada célula do caminho delas e as duas ao lado.
        /// </summary>
        Dictionary<Vector2Int, int> Traffic(Forklift who)
        {
            var ways = new Dictionary<Vector2Int, int>();
            if (who == null) return ways;
            foreach (var f in trucks)
            {
                if (f == who) continue;
                var path = f.Ahead();
                for (int i = 0; i + 1 < path.Count; i++)
                    for (int d = 0; d < 4; d++)
                    {
                        if (path[i] + Dir.Cell(d) != path[i + 1]) continue;
                        foreach (var c in new[] { path[i], path[i] + Dir.Cell((d + 1) & 3), path[i] + Dir.Cell((d + 3) & 3) })
                            ways[c] = (ways.TryGetValue(c, out int had) ? had : 0) | 1 << d;
                    }
            }
            return ways;
        }

        /// <summary>
        /// Caminho mais curto de célula em célula, com poucas curvas e de preferência longe das estantes.
        /// Com outras empilhadoras a andar, foge de se encontrar com elas de frente. Null se não há caminho.
        /// </summary>
        public List<Vector2Int> Route(Vector2Int from, Vector2Int to, Forklift who = null) =>
            who == null || !who.track.Any ? Route(from, to, who, null, false) : Route(from, to, who, who.track, true) ?? Route(from, to, who, who.track, false);

        /// <param name="only">Só pela linha desenhada. Senão, sai dela onde não há outro remédio.</param>
        List<Vector2Int> Route(Vector2Int from, Vector2Int to, Forklift who, TruckPath track, bool only)
        {
            var traffic = Traffic(who);
            // Uma que vai a ser conduzida pode ficar ali o tempo que o jogador quiser: dá-se a volta.
            var still = who == null ? new List<Vector3>() : trucks.FindAll(f => f != who && f.Still).ConvertAll(f => f.Position);
            bool By(Vector2Int c, Vector2Int end) => Mathf.Abs(c.x - end.x) + Mathf.Abs(c.y - end.y) <= TruckPath.Reach;
            bool Gate(Vector2Int c) => Outdoors(c) || (c.x >= GateWest && c.x <= GateEast && c.y <= FactoryGrid.StoreSouth + 2);
            if (from == to) return new List<Vector2Int> { from };
            var cost = new Dictionary<(Vector2Int, int), float>();
            var back = new Dictionary<(Vector2Int, int), (Vector2Int, int)>();
            var done = new HashSet<(Vector2Int, int)>();
            var open = new SortedSet<(float cost, int x, int y, int d)>();
            // Só no mapa das 1000: começa pelas células mais perto do destino. O caminho custa o mesmo, mas pode ser outro, e isso muda o que as empilhadoras fazem.
            float Left(Vector2Int c) => ThousandTrial.On ? Mathf.Abs(c.x - to.x) + Mathf.Abs(c.y - to.y) : 0;
            for (int d = 0; d < 4; d++) { cost[(from, d)] = 0; open.Add((Left(from), from.x, from.y, d)); }
            while (open.Count > 0)
            {
                var top = open.Min;
                open.Remove(top);
                var c = new Vector2Int(top.x, top.y);
                var at = (c, top.d);
                if (!done.Add(at)) continue;
                float spent = cost[at];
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
                    float price = spent + 1 + (d != top.d && c != from ? 1.5f : 0);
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
                    foreach (var p in still) if (Mathf.Abs(p.x - n.x) < 1.6f && Mathf.Abs(p.z - n.y) < 1.6f) price += 12;
                    var key = (n, d);
                    if (done.Contains(key) || (cost.TryGetValue(key, out float old) && old <= price)) continue;
                    cost[key] = price;
                    back[key] = at;
                    open.Add((price + Left(n), n.x, n.y, d));
                }
            }
            return null;
        }
    }
}
