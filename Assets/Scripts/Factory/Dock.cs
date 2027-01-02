using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Entrada da linha. A empilhadora pousa 6 peças na mesa, as correntes levam-nas ao meio e saem uma a uma pelo
    /// pórtico. Cada entrada recebe um só material. A primeira é grátis e não se apaga; as outras compram-se.
    /// </summary>
    public sealed partial class Dock : Entity, IEmitter
    {
        /// <summary>Onde está numa fábrica nova, e a célula onde começa o tapete dela.</summary>
        public static readonly Vector2Int Home = new Vector2Int(1, 7), Out = new Vector2Int(2, 7);

        const float T = BeltPath.Top, Gap = 0.025f;
        /// <summary>Metros por segundo em cima dos rolos, e segundos que as correntes levam a trazer uma fila para o meio.</summary>
        const float Roll = 2, CarrySeconds = 0.6f;
        /// <summary>Até onde há rolos para os lados, onde as peças encostam atrás, onde esperam para sair e onde começa o tapete.</summary>
        const float Side = 1.29f, Back = -0.95f, Ready = 0.25f, Exit = 1;

        /// <summary>Uma peça na mesa. z é o meio dela.</summary>
        sealed class Held
        {
            public PartItem p;
            public RawKind kind;
            /// <summary>Fila da frente = 0, e altura na pilha.</summary>
            public int row, layer;
            public float z, rest, along, across, high;
        }

        sealed class Lane { public readonly List<Held> parts = new List<Held>(); public float x, across; }

        /// <summary>Célula do meio da frente, por onde as peças saem, e para onde saem.</summary>
        public Vector2Int cell { get; private set; }
        public int rot { get; private set; }
        /// <summary>O que o jogador quer nesta entrada.</summary>
        public RawKind Wanted;
        /// <summary>Parada no botão de stop: nada anda na mesa e a empilhadora não traz mais.</summary>
        public bool Stopped { get; private set; }
        /// <summary>0 manda sempre. 1 manda só as peças deste material que o pedido de agora ainda precisa. 2 muda também de material.</summary>
        public int Follow;
        /// <summary>Segue o pedido, e ele agora não precisa de mais nada.</summary>
        public bool Enough { get; private set; }
        /// <summary>Peças seguidas do mesmo material, para dar a vez aos outros.</summary>
        internal int run;
        /// <summary>Peças que já mandou para o tapete.</summary>
        public int Sent { get; internal set; }
        /// <summary>Quantas vezes mudou de sítio. Quem vinha a caminho sabe assim que tem de voltar a ver.</summary>
        public int Moves { get; private set; }
        readonly int paid;
        readonly RealEntry model;
        /// <summary>Filas de cada lado do meio, a começar pela mais perto.</summary>
        readonly List<Lane>[] lanes = { new List<Lane>(), new List<Lane>() };
        /// <summary>O que já está ao meio, pela ordem em que sai.</summary>
        readonly List<Held> middle = new List<Held>();
        Held leaving;
        Entity target;
        float carry = -1, carried, rolled, pulled, raised, grip;
        int side, drawn = -1;
        bool changed = true;

        public const int Price = 300;
        public override bool Leaving => leaving != null;
        public override bool Removable => paid > 0;
        public override int Refund => paid;
        public Vector2Int OutCell => cell + Dir.Cell(rot);
        /// <summary>Célula onde a empilhadora pára antes de encostar.</summary>
        public Vector2Int Stand => StandAt(cell, rot);
        public Vector3 StandWorld => FactoryGrid.World(Stand);
        /// <summary>Sítio onde a carga encosta à mesa.</summary>
        public Vector3 Edge => FactoryGrid.World(cell) - Dir.World(rot) * 1.55f;
        public float Facing => rot * 90;
        public int Triangles => model?.Triangles ?? 0;

        /// <summary>Peças que ainda estão na mesa, sem a que vai a sair.</summary>
        public int Count { get { int n = middle.Count; foreach (var s in lanes) foreach (var l in s) n += l.parts.Count; return n; } }

        /// <summary>A primeira, no sítio do costume.</summary>
        public Dock(Transform parent) : this(parent, Home, 1) { }

        public Dock(Transform parent, Vector2Int cell, int rot, int paid = 0, bool open = false)
        {
            (this.paid, this.open) = (paid, open);
            go = new GameObject(open ? "Área de carga" : "Entrada");
            go.transform.SetParent(parent, false);
            if (open) RealOval.Load(go.transform);
            else
            {
                model = new RealEntry(go.transform);
                Crowd.Thin(go.transform);
            }
            Sit(cell, rot);
        }

        // ---------- Sítio ----------

        public static List<Vector2Int> Footprint(Vector2Int cell, int rot) => Block(cell, rot, 0, 1);
        /// <summary>Corredor por onde a empilhadora chega, que tem de ficar livre.</summary>
        public static List<Vector2Int> Aisle(Vector2Int cell, int rot) => Block(cell, rot, 2, 4);
        /// <summary>O corredor e mais uma célula, para a empilhadora poder curvar.</summary>
        public static List<Vector2Int> Approach(Vector2Int cell, int rot) => Block(cell, rot, 2, 5);
        public static Vector2Int StandAt(Vector2Int cell, int rot) => cell - Dir.Cell(rot) * 4;

        static List<Vector2Int> Block(Vector2Int cell, int rot, int from, int to)
        {
            var l = new List<Vector2Int>();
            for (int i = from; i <= to; i++) for (int j = -1; j <= 1; j++) l.Add(cell - Dir.Cell(rot) * i + Dir.Cell(rot + 1) * j);
            return l;
        }

        /// <summary>Muda de sítio com tudo o que tem em cima. Quem chama acerta a grelha.</summary>
        public void Sit(Vector2Int cell, int rot)
        {
            // A peça que ia a sair fica: o tapete já não está à frente.
            GiveUp();
            (this.cell, this.rot) = (cell, rot & 3);
            Moves++;
            cells.Clear();
            cells.AddRange(Footprint(cell, rot));
            Place(go.transform, cell, rot);
        }

        public static void Place(Transform t, Vector2Int cell, int rot)
        {
            t.localPosition = FactoryGrid.World(cell) - Dir.World(rot) * 0.5f;
            t.localRotation = Dir.Yaw(rot);
        }

        /// <summary>Carrega no botão de stop, ou solta-o. Vê-se logo, mesmo com o jogo em pausa.</summary>
        public void Halt(bool on)
        {
            Stopped = on;
            changed = true;
            Lights();
        }

        void Lights() => model?.Show(Stopped ? 2 : Count > 0 || leaving != null ? 0 : 1);

        /// <summary>O que este raio toca no quadro da entrada.</summary>
        public RealEntry.Touch Hit(Ray ray, float slack, out float far)
        {
            far = float.MaxValue;
            return model == null ? RealEntry.Touch.None : model.Hit(ray, slack, out far);
        }

        internal Vector3 StopWorld => model.StopWorld;
        internal Vector3 ScreenWorld => model.ScreenWorld;

        // ---------- Para os tapetes ----------

        public bool EmitsTo(Vector2Int c, int dir) => !open && dir == rot && c == OutCell;
        public override bool IsInput(Vector2Int c, int d) => false;
        public override bool CanEnter(Vector2Int c, int d) => false;
        public override void Reserve(PartItem i, Vector2Int c) { }
        public override void Unreserve(PartItem i) { }
        public override void Enter(PartItem item, Vector2Int c, int d, float o) => item.Destroy();

        // ---------- Cargas ----------

        bool Settled => !lanes[0].Exists(Coming) && !lanes[1].Exists(Coming);
        static bool Coming(Lane l) => l.parts.Exists(p => p.z < p.rest);

        /// <summary>Cabe já esta carga na mesa?</summary>
        public bool Room(RawKind kind, int count) => carry < 0 && Settled && Lay(kind, count, false) >= count;

        /// <summary>Pousa peças na mesa. Devolve as que não couberam.</summary>
        public int Unload(RawKind kind, int count)
        {
            changed = true;
            return count - Lay(kind, count, true);
        }

        /// <summary>Distribui peças pelos dois lados, a começar ao meio. Devolve quantas cabem.</summary>
        int Lay(RawKind kind, int count, bool put)
        {
            var shape = PartShape.Raw(kind);
            float across = shape.size.x * PartItem.Scale, along = shape.size.z * PartItem.Scale, high = shape.size.y * PartItem.Scale;
            // As que são curtas vão em duas filas, uma atrás da outra.
            int rows = along <= 0.62f ? 2 : 1;
            // As compridas têm de caber três de cada lado: se for preciso, ficam quase encostadas.
            float third = (Side - across / 2) / 3 - across - 1e-4f, gap = rows == 1 && third > 0 ? Mathf.Min(Gap, third) : Gap, pitch = across + gap;
            // Sem nada ao meio, a primeira fila fica logo lá.
            bool busy = middle.Count > 0 || (leaving != null && leaving.z - leaving.along / 2 < 0.6f);
            float mid = across;
            foreach (var h in middle) mid = Mathf.Max(mid, h.across);
            if (leaving != null) mid = Mathf.Max(mid, leaving.across);
            foreach (var l in lanes) if (l.Count > 0) mid = Mathf.Max(mid, l[0].across);
            var at = new float[2];
            var room = new int[2];
            int Free(int s)
            {
                var l = lanes[s];
                at[s] = l.Count > 0 ? l[l.Count - 1].x + (l[l.Count - 1].across + across) / 2 + gap : (mid + across) / 2 + gap;
                return Mathf.Max(0, Mathf.FloorToInt((Side - across / 2 - at[s]) / pitch + 1.001f));
            }
            for (int s = 0; s < 2; s++) room[s] = Free(s);
            bool centre = !busy && lanes[0].Count + lanes[1].Count == 0;
            int columns = room[0] + room[1] + (centre ? 1 : 0);
            // As chapas são largas e finas: vão duas a duas.
            int layers = high < 0.1f && columns * rows < count ? 2 : 1, each = rows * layers, fits = Mathf.Min(count, columns * each);
            if (!put) return fits;
            for (int left = fits; left > 0;)
            {
                int s = centre ? -1 : room[0] > 0 && (room[1] == 0 || at[0] <= at[1]) ? 0 : 1;
                var lane = new Lane { x = centre ? 0 : at[s], across = across };
                if (!centre) { at[s] += pitch; room[s]--; }
                for (int row = 0; row < rows; row++)
                    for (int layer = layers - 1; layer >= 0; layer--)
                    {
                        if (left-- <= 0) continue;
                        float rest = rows == 1 ? Back + 0.33f + along / 2 : Back + along / 2 + (1 - row) * (along + 0.03f);
                        var h = new Held { p = new PartItem(shape, go.transform), kind = kind, row = row, layer = layer, along = along, across = across, high = high, rest = rest, z = rest - 1.3f };
                        lane.parts.Add(h);
                    }
                if (centre) { middle.AddRange(lane.parts); centre = false; }
                else lanes[s].Add(lane);
            }
            return fits;
        }

        IEnumerable<Held> All()
        {
            foreach (var s in lanes) foreach (var l in s) foreach (var h in l.parts) yield return h;
            foreach (var h in middle) yield return h;
        }

        /// <summary>
        /// Devolve as peças que ainda cá estão. store recebe quantas são de cada material e diz quantas não couberam:
        /// essas ficam na mesa e seguem para a linha.
        /// </summary>
        public int Return(System.Func<RawKind, int, int> store)
        {
            var kinds = new Dictionary<RawKind, int>();
            foreach (var h in All()) kinds[h.kind] = (kinds.TryGetValue(h.kind, out int n) ? n : 0) + 1;
            int kept = 0;
            foreach (var k in kinds)
            {
                int stay = store(k.Key, k.Value);
                kept += stay;
                // Ficam as que iam sair primeiro.
                void Drop(List<Held> from) => from.RemoveAll(h =>
                {
                    if (!h.kind.Equals(k.Key) || stay-- > 0) return false;
                    h.p.Destroy();
                    return true;
                });
                Drop(middle);
                foreach (var s in lanes) foreach (var l in s) Drop(l.parts);
            }
            // As filas que ficaram vazias saem. Uma que ia a caminho do meio acaba a viagem.
            for (int s = 0; s < 2; s++)
            {
                if (carry >= 0 && s == side && lanes[s][0].parts.Count == 0) { carry = -1; pulled = 0; }
                lanes[s].RemoveAll(l => l.parts.Count == 0);
            }
            changed = true;
            return kept;
        }

        public void ClearStock() => Return((k, n) => 0);

        /// <summary>O que cá está, contando com a peça que vai a sair.</summary>
        public Dictionary<RawKind, int> Stock()
        {
            var all = new Dictionary<RawKind, int>();
            void Count(Held h) => all[h.kind] = (all.TryGetValue(h.kind, out int n) ? n : 0) + 1;
            foreach (var h in All()) Count(h);
            if (leaving != null) Count(leaving);
            return all;
        }

        /// <summary>O tapete desapareceu: a peça que ia a sair volta para trás.</summary>
        void GiveUp()
        {
            if (leaving == null) return;
            target.Unreserve(leaving.p);
            middle.Insert(0, leaving);
            leaving = null;
        }

        public override void OnRemoved()
        {
            GiveUp();
            ClearStock();
        }

        /// <summary>Só para os ensaios: a caixa de cada peça em cima da mesa.</summary>
        internal List<Bounds> Boxes()
        {
            var all = new List<Bounds>();
            void Box(Held h, float x) { var (p, _) = Pose(h, x, 0); all.Add(new Bounds(p, new Vector3(h.across, h.high, h.along))); }
            for (int s = 0; s < 2; s++) foreach (var l in lanes[s]) foreach (var h in l.parts) Box(h, (s == 0 ? -1 : 1) * l.x);
            foreach (var h in middle) Box(h, 0);
            if (leaving != null) Box(leaving, 0);
            return all;
        }

        // ---------- Movimento ----------

        public override void Tick(float dt)
        {
            if (open) { TickOpen(dt); return; }
            if (Stopped) { Draw(); return; }
            if (leaving == null && middle.Count == 0 && lanes[0].Count + lanes[1].Count == 0) { Draw(); return; }
            float step = Roll * dt;
            bool moving = false;

            foreach (var s in lanes) foreach (var l in s) foreach (var h in l.parts)
                    if (h.z < h.rest) { h.z = Mathf.Min(h.rest, h.z + step); moving = true; }

            if (leaving != null)
            {
                if (target.removed) GiveUp();
                else
                {
                    leaving.z += step;
                    moving = true;
                    if (leaving.z >= Exit)
                    {
                        var item = leaving.p;
                        leaving.z = Exit;
                        Set(leaving, 0);
                        leaving = null;
                        item.t.SetParent(Game.I.world, true);
                        target.Enter(item, OutCell, rot, 0);
                        Sent++;
                    }
                }
            }

            // As do meio avançam até à saída, com a de trás logo a seguir.
            for (int i = 0; i < middle.Count; i++)
            {
                var h = middle[i];
                float to = Ready - (h.row - middle[0].row) * (h.along + 0.03f);
                if (h.z == to) continue;
                h.z = Mathf.MoveTowards(h.z, to, step);
                moving = true;
            }
            // Uma peça de outro material, que não coube na estante, sai à mesma.
            Enough = Follow > 0 && Game.I.flow.Next(middle.Count > 0 ? middle[0].kind : Wanted) < 0 && (middle.Count == 0 || middle[0].kind == Wanted);
            if (!off && !Enough && leaving == null && middle.Count > 0 && middle[0].z == Ready)
            {
                var e = Game.I.grid[OutCell];
                if (e != null && !e.off && e.HasRoom(middle[0].p, OutCell, rot) && !e.Takes(middle[0].p, OutCell)) e.Refuse(middle[0].p, OutCell);
                else if (e != null && !e.off && e.HasRoom(middle[0].p, OutCell, rot))
                {
                    leaving = middle[0];
                    middle.RemoveAt(0);
                    if (Follow > 0) { Game.I.flow.Tag(leaving.p, leaving.kind); run++; }
                    target = e;
                    e.Reserve(leaving.p, OutCell);
                }
            }
            if (moving) rolled += step;

            // A seguir vai a fila mais perto do meio, de um lado ou do outro.
            if (carry < 0 && middle.Count == 0 && lanes[0].Count + lanes[1].Count > 0 && (leaving == null || leaving.z - leaving.along / 2 > 0.33f) && Settled)
            {
                float a = lanes[0].Count > 0 ? lanes[0][0].x : 99, b = lanes[1].Count > 0 ? lanes[1][0].x : 99;
                (side, carry, carried) = (a < b - 1e-4f ? 0 : 1, 0, 0);
            }
            if (carry >= 0)
            {
                var l = lanes[side];
                carry = Mathf.Min(1, carry + dt / CarrySeconds);
                float all = l[0].x + carried, now = all * Mathf.SmoothStep(0, 1, (carry - 0.16f) / 0.68f), d = now - carried;
                foreach (var lane in l) lane.x -= d;
                carried = now;
                pulled += d;
                raised = Mathf.SmoothStep(0, 1, carry / 0.14f) - Mathf.SmoothStep(0, 1, (carry - 0.86f) / 0.14f);
                if (carry >= 1)
                {
                    middle.AddRange(l[0].parts);
                    l.RemoveAt(0);
                    carry = -1;
                    raised = 0;
                }
                moving = true;
            }
            float close = middle.Count > 0 && middle[0].z == Ready ? middle[0].across / 2 : 9;
            if (grip != close) { grip = close; moving = true; }
            changed |= moving;
            Draw();
        }

        /// <summary>Só se desenha uma vez por imagem, mesmo com o jogo acelerado.</summary>
        void Draw()
        {
            if (!changed || drawn == Time.frameCount) return;
            drawn = Time.frameCount;
            changed = false;
            if (open) { DrawOpen(); return; }
            for (int s = 0; s < 2; s++)
            {
                foreach (var l in lanes[s]) foreach (var h in l.parts) Set(h, (s == 0 ? -1 : 1) * l.x, carry >= 0 && s == side ? raised * RealEntry.Rise : 0);
                bool on = s == side && carry >= 0;
                model.Carry(s == 0 ? -1 : 1, s == side ? pulled : 0, on ? raised : 0);
            }
            foreach (var h in middle) Set(h, 0);
            if (leaving != null) Set(leaving, 0);
            model.Roll(rolled);
            rolled = pulled = 0;
            model.Grip(grip);
            Lights();
            var seen = leaving != null && leaving.high > 0.05f && Mathf.Abs(leaving.z - RealEntry.SensorAt) < leaving.along / 2 ? leaving : null;
            model.Seen(seen != null ? seen.across / 2 : -9);
        }

        static void Set(Held h, float x, float up = 0)
        {
            (h.p.t.localPosition, h.p.t.localRotation) = Pose(h, x, up);
        }

        static (Vector3, Quaternion) Pose(Held h, float x, float up)
        {
            float y = T + h.high / 2 + up;
            // A de cima de uma pilha só cai para o tapete depois de passar a de baixo.
            if (h.layer > 0) y += h.layer * h.high * Mathf.InverseLerp(Exit, 0.97f, h.z);
            return (new Vector3(x, y, h.z), Quaternion.identity);
        }
    }
}
