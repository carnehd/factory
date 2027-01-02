using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// A fábrica vista por quem conduz uma empilhadora: em que é que se bate, que cargas há nas estantes e no pátio, e onde
    /// se podem pousar. O que o jogador apanha e pousa passa logo para a estante, para a entrada ou para o pátio.
    /// </summary>
    public sealed class ForkliftFloor
    {
        /// <summary>Altura a que uma carga encosta à mesa da entrada.</summary>
        const float Table = 0.44f;

        readonly Game game;
        readonly Transform world;
        readonly Dictionary<RawLoad, ForkliftYard.Load> known = new Dictionary<RawLoad, ForkliftYard.Load>();
        readonly Dictionary<ForkliftYard.Load, RawLoad> real = new Dictionary<ForkliftYard.Load, RawLoad>();
        readonly Dictionary<ForkliftYard.Load, System.Func<RawLoad>> from = new Dictionary<ForkliftYard.Load, System.Func<RawLoad>>();
        readonly HashSet<RawLoad> here = new HashSet<RawLoad>();
        int built = -1;

        public readonly ForkliftYard yard;
        /// <summary>A que leva o jogador.</summary>
        public Forklift Truck { get; private set; }
        /// <summary>Cargas que o jogador apanhou e pousou, para os ensaios.</summary>
        public int Picked { get; private set; }
        public int Dropped { get; private set; }

        Warehouse Store => game.warehouse;

        public ForkliftFloor(Game game, Transform world, Forklift truck)
        {
            (this.game, this.world, Truck) = (game, world, truck);
            var b = FactoryGrid.Bounds(0);
            var s = FactoryGrid.StoreBounds;
            float west = Mathf.Min(s.xMin, Yard.X - 7) - 2;
            yard = new ForkliftYard(world, Rect.MinMaxRect(west, -12.4f, Mathf.Max(b.xMax, s.xMax) + 3, Mathf.Max(b.yMax, s.yMax) + 3))
            {
                Taken = Take, Dropped = Drop, Refuse = l => Where(l, out _)
            };
            yard.trucks.Add(truck.Board(this));
            Look();
        }

        public void Close()
        {
            Truck.Leave();
            Kit.DestroyTree(yard.t.gameObject);
        }

        // ---------- O que há à volta ----------

        /// <summary>Acerta as cargas, as paredes e as outras empilhadoras pelo que a fábrica tem agora.</summary>
        public void Look()
        {
            if (built != game.grid.Version) Build();
            yard.moving.Clear();
            foreach (var f in Store.trucks) if (f != Truck) yard.moving.Add(f.Body);

            here.Clear();
            foreach (var s in Store.shelves)
                for (int i = 0; i < Shelf.Slots; i++)
                {
                    var (ss, n) = (s, i);
                    if (!s.Held(i)) See(s.LoadAt(i), () => ss.Take(n));
                }
            for (int i = 0; i < Yard.Bays; i++)
            {
                int n = i;
                if (Store.yard.LoadAt(i) != null && Store.yard.CanPick(i)) See(Store.yard.LoadAt(i), () => Store.yard.Take(n));
            }
            if (Truck.Load != null) here.Add(Truck.Load);
            yard.loads.RemoveAll(l =>
            {
                if (here.Contains(real[l])) return false;
                known.Remove(real[l]);
                real.Remove(l);
                from.Remove(l);
                return true;
            });
        }

        void See(RawLoad r, System.Func<RawLoad> take)
        {
            if (r == null || !here.Add(r)) return;
            var l = Known(r);
            from[l] = take;
            if (l.by == null) Place(l, r);
        }

        ForkliftYard.Load Known(RawLoad r)
        {
            if (known.TryGetValue(r, out var l)) return l;
            l = known[r] = new ForkliftYard.Load { t = r.t, name = RawLoad.Title(r.kind, r.count), half = new Vector2(r.Length, r.Width) / 2, high = r.Height };
            real[l] = r;
            yard.loads.Add(l);
            Place(l, r);
            return l;
        }

        void Place(ForkliftYard.Load l, RawLoad r) => (l.at, l.yaw) = (world.InverseTransformPoint(r.t.position), r.t.eulerAngles.y);

        /// <summary>A carga que ela já levava nos garfos quando o jogador lhe pegou.</summary>
        internal ForkliftYard.Load Hold(RawLoad r)
        {
            Truck.Carry(r);
            return Known(r);
        }

        static bool Floor(Warehouse w, Vector2Int c) => w.Floor(c);

        void Build()
        {
            built = game.grid.Version;
            yard.version++;
            yard.walls.Clear();
            yard.decks.Clear();
            void Box(Vector2Int c, float high) => yard.walls.Add(new ForkliftYard.Slab(new Vector2(c.x, c.y), Vector2.one * 0.48f, 0, 0, high));
            foreach (var e in game.grid.entities)
            {
                if (e is Shelf s) { yard.Shelf(s.go.transform); continue; }
                if (e is Dock d)
                {
                    foreach (var c in d.cells) Box(c, d.open ? 0.6f : 1.6f);
                    // Onde a carga encosta à mesa: aí pode-se largar.
                    Vector3 p = d.Edge - Dir.World(d.rot) * 0.7f;
                    yard.decks.Add(new ForkliftYard.Slab(new Vector2(p.x, p.z), new Vector2(1.2f, 0.55f), d.rot * 90, Table - 0.1f, Table));
                    continue;
                }
                foreach (var c in e.cells) if (FactoryGrid.Level(c) == 0) Box(FactoryGrid.Ground(c), e is Oval || e is Belt && FactoryGrid.Deck(c) == 0 ? 0.6f : 2.2f);
            }
            Walls(Store, yard.room, yard.walls);
        }

        /// <summary>Paredes: em volta do chão onde se pode andar, menos no portão.</summary>
        internal static void Walls(Warehouse w, Rect room, List<ForkliftYard.Slab> into)
        {
            for (int x = FactoryGrid.StoreBounds.xMin - 1; x <= room.xMax; x++)
                for (int z = FactoryGrid.StoreSouth - 1; z <= room.yMax; z++)
                {
                    var c = new Vector2Int(x, z);
                    if (!w.Floor(c)) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        var n = c + Dir.Cell(k);
                        if (w.Floor(n) || (z == FactoryGrid.StoreSouth && n.y < z && x >= Warehouse.GateWest && x <= Warehouse.GateEast)) continue;
                        Vector2 o = new Vector2(c.x, c.y) + (Vector2)Dir.Cell(k) * 0.58f;
                        into.Add(new ForkliftYard.Slab(o, k % 2 == 1 ? new Vector2(0.06f, 0.5f) : new Vector2(0.5f, 0.06f), 0, 0, 4));
                    }
                }
        }

        // ---------- Apanhar e pousar ----------

        void Take(ForkliftYard.Load l)
        {
            Truck.Carry(from[l]());
            Picked++;
        }

        void Drop(ForkliftYard.Load l)
        {
            var r = real[l];
            Where(l, out var put);
            Truck.Carry(null);
            put(r);
            Dropped++;
            Look();
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>Porque é que esta carga não pode ficar aqui, ou null se pode. put é o que lhe acontece ao largá-la.</summary>
        string Where(ForkliftYard.Load l, out System.Action<RawLoad> put)
        {
            put = null;
            var r = real[l];
            foreach (var s in Store.shelves)
                for (int i = 0; i < Shelf.Slots; i++)
                {
                    Vector3 at = s.SlotWorld(i);
                    if (Flat(at, l.at) > 0.5f || Mathf.Abs(at.y - l.at.y) > 0.3f) continue;
                    if (!s.Gives(r.kind)) return $"Esta estante é de {RawLoad.Name(s.kind)}";
                    if (s.Held(i) || s.LoadAt(i) != null) return "Este lugar está guardado para outra empilhadora";
                    var (ss, n) = (s, i);
                    put = x => { ss.Put(n, x); x.t.localRotation = Straight(x.t.localRotation); };
                    return null;
                }
            foreach (var d in Store.docks)
            {
                Vector3 off = Quaternion.Euler(0, -d.Facing, 0) * (l.at - d.Edge);
                if (Mathf.Abs(off.x) > 0.6f || off.z < -1.25f || off.z > -0.2f) continue;
                if (l.at.y < Table - 0.06f) return "Sobe os garfos até à altura da mesa";
                if (d.open && d.Count == 0) d.Wanted = r.kind;
                if (d.open && d.Wanted != r.kind) return "Esta área de carga ainda tem outro material";
                if (d.Wanted != r.kind) return $"{Store.NameOf(d)} está a receber {RawLoad.Name(d.Wanted)}";
                if (!d.Room(r.kind, r.count)) return "A mesa está cheia. Espera um pouco";
                var dd = d;
                put = x =>
                {
                    int over = dd.Unload(x.kind, x.count);
                    if (over > 0) Store.Store(x.kind, over);
                    x.Destroy();
                };
                return null;
            }
            for (int i = 0; i < Yard.Bays; i++)
            {
                if (Flat(Store.yard.BayWorld(i), l.at) > 0.7f) continue;
                if (!Store.yard.Open(i)) return "Este lugar do pátio está ocupado";
                int n = i;
                put = x => { Store.yard.Put(n, x); x.t.localRotation = Straight(x.t.localRotation); };
                return null;
            }
            return "Pousa-a numa estante, na mesa de uma entrada ou no pátio";
        }

        /// <summary>Alinhada com o lugar, para o lado para que já estava.</summary>
        static Quaternion Straight(Quaternion q) => Quaternion.Euler(0, Mathf.Round(q.eulerAngles.y / 180) * 180, 0);
    }
}
