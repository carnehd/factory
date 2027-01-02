using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>As máquinas do fim da linha e as que se compram prontas. Vão em número para o ficheiro: as novas entram no fim. A Embalar era a pequena, que só existiu num dia: ao abrir passa a EmbalarGrande.</summary>
    public enum GearKind { Sucata, Sobras, Embalar, EmbalarGrande }

    /// <summary>
    /// Uma máquina que se compra pronta e que não tem desenho: o contentor de sucata, a estante de sobras e a embalagem. O que é comum está
    /// aqui: o sítio, o preço, o ficheiro e a empilhadora que a vem servir.
    /// </summary>
    public abstract class Gear : Entity
    {
        public static readonly string[] Names = { "Contentor de sucata", "Estante de sobras", "Embalagem", "Embalagem" };

        public readonly GearKind kind;
        public readonly Vector2Int cell;
        public readonly int rot;
        readonly int paid;
        /// <summary>Peças que já recebeu, desde sempre.</summary>
        public int Made { get; protected set; }
        public override int Refund => paid;

        public static int Price(GearKind k) => Balance.GearPrice[(int)k];
        /// <summary>Só no rés do chão: é a empilhadora que leva o que lá fica.</summary>
        public static bool Grounded(GearKind k) => k != GearKind.Sobras;
        /// <summary>Passa dos 3 metros quando o mastro sobe: cabe debaixo de um andar, mas não pode ter tubos por cima.</summary>
        public static bool Tall(GearKind k) => k is GearKind.Embalar or GearKind.EmbalarGrande;

        /// <summary>As células, com a primeira em cell. O tapete entra a andar para rot.</summary>
        public static Vector2Int[] Footprint(GearKind k, Vector2Int cell, int rot)
        {
            Vector2Int on = Dir.Cell(rot), side = Dir.Cell(rot + 1);
            return k switch
            {
                GearKind.Sobras => new[] { cell, cell + side },
                // O tapete entra pela célula do meio.
                GearKind.Embalar or GearKind.EmbalarGrande => new[] { cell, cell + on, cell + side, cell + side + on, cell - side, cell - side + on },
                _ => new[] { cell }
            };
        }

        protected Gear(FactoryData.GearData d, Vector2Int cell, int rot, Transform parent)
        {
            (kind, this.cell, this.rot, paid, id, Made) = ((GearKind)d.kind, cell, rot & 3, Mathf.Max(0, d.paid), d.id, Mathf.Max(0, d.made));
            cells.AddRange(Footprint(kind, cell, this.rot));
            go = new GameObject(Names[d.kind]);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
        }

        internal static Gear Make(FactoryData.GearData d, Vector2Int cell, int rot, Transform parent) => (GearKind)d.kind switch
        {
            GearKind.Sucata => new Skip(d, cell, rot, parent),
            GearKind.Sobras => new OffcutRack(d, cell, rot, parent),
            GearKind.Embalar or GearKind.EmbalarGrande => new Packing(Packing.Modern(d), cell, rot, parent),
            _ => throw new InvalidOperationException("tipo desconhecido")
        };
        internal static Gear Make(GearKind k, Vector2Int cell, int rot, Transform parent) => Make(new FactoryData.GearData { kind = (int)k, paid = Price(k) }, cell, rot, parent);

        /// <summary>Só o aspeto, para as fotografias e para a que se tem na mão.</summary>
        public static void Look(GearKind kind, Transform root)
        {
            switch (kind)
            {
                case GearKind.Sucata: new SkipBody(root); break;
                case GearKind.Sobras: new OffcutBody(root); break;
                case GearKind.Embalar or GearKind.EmbalarGrande: new PackBody(root).Example(); break;
            }
        }

        internal virtual FactoryData.GearData Data(Vector2Int at) => new FactoryData.GearData { cell = at, rot = rot, kind = (int)kind, paid = paid, id = id, made = Made };
        /// <summary>O mesmo, por estrear: para as cópias.</summary>
        internal static FactoryData.GearData Fresh(FactoryData.GearData d) => new FactoryData.GearData { cell = d.cell, rot = d.rot, kind = d.kind, mode = d.mode, paid = Price((GearKind)d.kind) };

        /// <summary>Células de onde vem um tapete.</summary>
        internal virtual IEnumerable<Vector2Int> Feeds { get { yield return cell - Dir.Cell(rot); } }

        // ---------- A empilhadora ----------

        public Forklift fetcher;
        /// <summary>Tem uma coisa pronta para a empilhadora levar.</summary>
        internal virtual bool Waiting => false;
        internal virtual Vector2Int Stand => cell;
        internal Vector3 StandWorld => FactoryGrid.World(Stand);
        /// <summary>A célula entre a empilhadora e a carga, que tem de estar livre.</summary>
        internal virtual Vector2Int Before => cell;
        internal virtual float Facing => 0;
        internal virtual Vector3 LoadWorld => FactoryGrid.World(cell);
        /// <summary>A empilhadora traz de volta o que levou, vazio.</summary>
        internal virtual bool Returns => false;
        internal virtual RawLoad TakeAway() => null;
        /// <summary>Já lá fora: recebe-se.</summary>
        internal virtual void Sold() { }
        /// <summary>A coisa voltou ao sítio, vazia ou como estava.</summary>
        internal virtual void Back() { }
        /// <summary>O jogador apagou-a: o que tinha dentro vende-se.</summary>
        internal virtual void Settle() { }

        /// <summary>Porque é que a empilhadora não vem, ou null se está tudo bem.</summary>
        internal string Held()
        {
            var w = Game.I.warehouse;
            return !Waiting || fetcher != null ? null : !w.Reaches(this) ? "A empilhadora não chega cá" : null;
        }

        public override void OnRemoved()
        {
            Game.I.warehouse.gears.Remove(this);
            fetcher?.Abandon(this);
            fetcher = null;
        }
    }

    /// <summary>
    /// O contentor de sucata: as sobras caem do fim do tapete para dentro dele. Leva 30. Cheio, uma empilhadora leva-o para fora,
    /// recebe-se a sucata e ele volta vazio. Enquanto não volta, as peças esperam no tapete.
    /// </summary>
    public sealed class Skip : Gear
    {
        sealed class Piece { public PartItem item; public float t; }

        public const int Room = 30, Amber = 24;
        /// <summary>Segundos que uma peça leva desde que sai do tapete até cair lá dentro.</summary>
        const float Fall = 0.75f;
        readonly SkipBody body;
        readonly List<Piece> falling = new List<Piece>();
        PartItem reserved;

        public int Count { get; private set; }
        /// <summary>O que vale o que lá está, em euros. A parte que não chega a um euro fica para a vez seguinte.</summary>
        public float Value { get; private set; }
        /// <summary>Euros que já rendeu.</summary>
        public int Earned { get; private set; }
        /// <summary>O jogador mandou-o levar antes de encher.</summary>
        public bool Early { get; private set; }
        public bool Away { get; private set; }
        public bool Full => Count >= Room;
        public bool Busy => falling.Count > 0 || Away;
        public override bool Leaving => falling.Count > 0;
        internal override IEnumerable<PartItem> Pieces => falling.Select(p => p.item);

        internal Skip(FactoryData.GearData d, Vector2Int cell, int rot, Transform parent) : base(d, cell, rot, parent)
        {
            body = new SkipBody(go.transform);
            (Count, Value, Earned, Early) = (Mathf.Clamp(d.count, 0, Room), Mathf.Max(0, d.value), Mathf.Max(0, d.earned), d.mode == 1);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            Game.I.warehouse.gears.Add(this);
            body.Show(Count, Lamp);
        }

        internal override FactoryData.GearData Data(Vector2Int at)
        {
            var d = base.Data(at);
            // As que vão a cair já contam: não há outra maneira de as guardar.
            (d.count, d.value, d.earned, d.mode) = (Mathf.Min(Room, Count + falling.Count), Value + falling.Sum(p => Worth(p.item)), Earned, Early ? 1 : 0);
            return d;
        }

        /// <summary>O que se paga por uma peça: a parte que ela é de uma peça inteira.</summary>
        internal static float Worth(PartItem i) => Balance.SkipPay(i.Shape.substance) * Mathf.Clamp01(i.share);

        public override bool IsInput(Vector2Int c, int dir) => c == cell && dir == rot;
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && !Away && !Early && reserved == null && Count + falling.Count < Room;
        public override void Reserve(PartItem i, Vector2Int c) => reserved = i;
        public override void Unreserve(PartItem i) { if (reserved == i) reserved = null; }

        static string Refuses(PartItem i)
        {
            i.Halves(out _, out float across);
            float wide = RealPack.SkipWide - 0.04f;
            return across * 2 > wide ? $"a peça tem {Measures.Cm(across * 2 / PartItem.Scale)} de largura e o contentor {Measures.Cm(wide / PartItem.Scale)}" : null;
        }
        public override bool Takes(PartItem i) => Refuses(i) == null;
        long refusedAt = -1000;
        string refused;
        public string Refusing => Game.I.Steps - refusedAt < 100 ? refused : null;
        public override void Refuse(PartItem i) => (refused, refusedAt) = (Refuses(i), Game.I.Steps);

        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            reserved = null;
            Checker.End(i, Checker.Wrong, 0, "Foi para a sucata");
            var p = new Piece { item = i, t = overshoot };
            falling.Add(p);
            Put(p);
        }

        /// <summary>A peça sai do tapete a direito, tomba na beira e cai em cima das outras.</summary>
        void Put(Piece p)
        {
            float u = Mathf.Clamp01(p.t / Fall), drop = Mathf.InverseLerp(0.35f, 1, u);
            p.item.Halves(out float along, out _);
            float low = RealPack.SkipFloor + 0.06f + Count * 0.013f, top = BeltPath.Top + p.item.HalfHeight;
            var at = new Vector3(0, Mathf.Lerp(top, low + p.item.HalfHeight * 0.4f, drop * drop), Mathf.Lerp(-0.5f, 0.02f, Mathf.Min(1, u * 1.3f)));
            p.item.t.localScale = Vector3.one * PartItem.Scale * (1 - 0.95f * Mathf.InverseLerp(0.82f, 1, u));
            p.item.t.SetPositionAndRotation(go.transform.TransformPoint(at), go.transform.rotation * Quaternion.Euler(drop * 70, 0, 0) * Quaternion.Euler(0, p.item.twist, 0));
        }

        int Lamp => Away || Full || Early ? 2 : Count >= Amber ? 1 : 0;

        public override void Tick(float dt)
        {
            if (falling.Count == 0) return;
            bool more = false;
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                var p = falling[i];
                p.t += dt;
                if (p.t < Fall) { Put(p); continue; }
                Value += Worth(p.item);
                Count++;
                Made++;
                p.item.Destroy();
                falling.RemoveAt(i);
                more = true;
            }
            if (more) body.Show(Count, Lamp);
        }

        /// <summary>Manda-o levar já, com o que tem, ou desiste.</summary>
        public void Call(bool on)
        {
            Early = on && Count > 0 && !Away;
            body.Show(Count, Lamp);
        }

        internal override bool Waiting => !Away && (Full || Early) && falling.Count == 0;
        internal override Vector2Int Before => cell + Dir.Cell(rot);
        internal override Vector2Int Stand => cell + Dir.Cell(rot) * 2;
        internal override float Facing => (rot + 2 & 3) * 90;
        internal override bool Returns => true;

        internal override RawLoad TakeAway()
        {
            Away = true;
            body.Show(Count, Lamp);
            return new RawLoad(body.Box, RealPack.SkipWide, 0.78f, RealPack.SkipHigh, "Sucata");
        }

        internal override void Sold()
        {
            int euros = Mathf.FloorToInt(Value + 0.001f);
            Game.I.Scrap(euros, Count);
            Earned += euros;
            (Value, Count, Early) = (Mathf.Max(0, Value - euros), 0, false);
            body.Show(0, Lamp);
        }

        internal override void Back()
        {
            Away = false;
            body.Home();
            body.Show(Count, Lamp);
        }

        internal override void Settle()
        {
            foreach (var p in falling) { Value += Worth(p.item); Count++; }
            if (Count > 0) Sold();
        }

        public override void OnRemoved()
        {
            // Se andava nos garfos, sai de lá com o resto dela.
            if (Away) body.Home();
            foreach (var p in falling) p.item.Destroy();
            falling.Clear();
            base.OnRemoved();
        }
    }

    /// <summary>
    /// A estante de sobras: 12 caixas para sobras do mesmo material, com qualquer forma. As peças entram por trás, por qualquer das duas
    /// células, e saem pela frente quando se manda devolver, pela ordem em que entraram.
    /// </summary>
    public sealed class OffcutRack : Gear, IEmitter
    {
        sealed class Kept { public PartItem item; public int bin, lane; public float t; public bool out_; public Vector3 from; public Entity next; }

        public const int Room = 12;
        /// <summary>Segundos do tapete à caixa, e da caixa ao tapete.</summary>
        const float Move = 0.9f;
        readonly List<Kept> kept = new List<Kept>();
        readonly PartItem[] reserved = new PartItem[2];
        /// <summary>Devolve as peças ao tapete da frente. Sem isto, só guarda.</summary>
        public bool Gives;

        public int Count => kept.Count;
        public Substance? Of => kept.Count > 0 ? kept[0].item.Shape.substance : reserved[0]?.Shape.substance ?? reserved[1]?.Shape.substance;
        public bool Busy => kept.Exists(k => k.out_ || k.t < Move);
        public override bool Leaving => kept.Exists(k => k.next != null);
        internal override IEnumerable<PartItem> Pieces => kept.Select(k => k.item);
        /// <summary>Tem um tapete à frente por onde devolver.</summary>
        public bool Opens => Exit(0) != null || Exit(1) != null;

        internal OffcutRack(FactoryData.GearData d, Vector2Int cell, int rot, Transform parent) : base(d, cell, rot, parent)
        {
            new OffcutBody(go.transform);
            Gives = d.mode == 1;
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            foreach (var p in d.parts ?? new List<FactoryData.HotData>())
            {
                int bin = Mathf.RoundToInt(p.x);
                if (bin < 0 || bin >= Room || kept.Exists(k => k.bin == bin)) continue;
                var item = new PartItem(ShapeText.Read(p.shape), parent) { share = p.share };
                item.Heat = p.heat;
                kept.Add(new Kept { item = item, bin = bin, t = Move });
                Put(kept[kept.Count - 1]);
            }
            Game.I.warehouse.gears.Add(this);
        }

        internal override FactoryData.GearData Data(Vector2Int at)
        {
            var d = base.Data(at);
            d.mode = Gives ? 1 : 0;
            foreach (var k in kept) d.parts.Add(new FactoryData.HotData { shape = ShapeText.Of(k.item.Shape), heat = k.item.Heat, share = k.item.share, x = k.bin });
            return d;
        }

        Vector2Int Cell(int lane) => cells[lane];
        int LaneOf(Vector2Int c) => c == cells[1] ? 1 : 0;
        internal override IEnumerable<Vector2Int> Feeds { get { foreach (var c in cells) yield return c - Dir.Cell(rot); } }
        public bool EmitsTo(Vector2Int c, int dir) => dir == rot && (c == cells[0] + Dir.Cell(rot) || c == cells[1] + Dir.Cell(rot));

        public override bool IsInput(Vector2Int c, int dir) => dir == rot && cells.Contains(c);
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && reserved[LaneOf(c)] == null && kept.Count + (reserved[0] != null ? 1 : 0) + (reserved[1] != null ? 1 : 0) < Room;
        public override void Reserve(PartItem i, Vector2Int c) => reserved[LaneOf(c)] = i;
        public override void Unreserve(PartItem i) { for (int l = 0; l < 2; l++) if (reserved[l] == i) reserved[l] = null; }

        // O que cabe numa caixa: largura, fundo e altura, com folga.
        const float Wide = 0.4f, Deep = 0.8f, High = 0.46f;

        /// <summary>Tem de se virar um quarto de volta para caber?</summary>
        static bool Turned(PartItem i) { i.Halves(out float along, out float across); return (across * 2 > Wide || along * 2 > Deep) && along * 2 <= Wide && across * 2 <= Deep; }

        string Refuses(PartItem i)
        {
            if (Of is Substance s && i.Shape.substance != s) return $"só tem {s.ToString().ToLower()}, e esta é de {i.Shape.substance.ToString().ToLower()}";
            i.Halves(out float along, out float across);
            bool fits = i.HalfHeight * 2 <= High && Mathf.Min(along, across) * 2 <= Wide && Mathf.Max(along, across) * 2 <= Deep;
            return fits ? null : $"cada caixa leva peças até {Whole(Wide)} × {Whole(Deep)} × {Whole(High)} cm";
        }
        static int Whole(float drawn) => Mathf.RoundToInt(drawn / PartItem.Scale * 100);
        public override bool Takes(PartItem i) => Refuses(i) == null;
        long refusedAt = -1000;
        string refused;
        public string Refusing => Game.I.Steps - refusedAt < 100 ? refused : null;
        public override void Refuse(PartItem i) => (refused, refusedAt) = (Refuses(i), Game.I.Steps);

        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            int lane = LaneOf(c), bin = -1;
            reserved[lane] = null;
            // De baixo para cima, e primeiro do lado por onde a peça entrou.
            for (int row = 2; row >= 0 && bin < 0; row--)
                for (int k = 0; k < 4 && bin < 0; k++)
                {
                    int b = row * 4 + (lane == 0 ? k : 3 - k);
                    if (!kept.Exists(o => o.bin == b)) bin = b;
                }
            Checker.End(i, 1, 0, null);
            Made++;
            kept.Add(new Kept { item = i, bin = bin, lane = lane, t = overshoot, from = i.t.position });
            Put(kept[kept.Count - 1]);
        }

        /// <summary>O meio da peça, pousada na caixa.</summary>
        Vector3 Bin(Kept k) => go.transform.TransformPoint(OffcutBody.Bin(k.bin)) + Vector3.up * (k.item.HalfHeight + 0.004f);
        Vector3 Door(int lane, PartItem i) => FactoryGrid.World(Cell(lane)) + Dir.World(rot) * 0.5f + Vector3.up * (BeltPath.Top + i.HalfHeight);

        void Put(Kept k)
        {
            float u = Mathf.Clamp01(k.t / Move);
            Vector3 a = k.out_ ? Bin(k) : k.from, b = k.out_ ? Door(k.lane, k.item) : Bin(k);
            // Primeiro sobe ou desce e só depois entra; a sair é ao contrário.
            float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp01(k.out_ ? (u - 0.45f) / 0.55f : u / 0.55f)), go_ = Mathf.SmoothStep(0, 1, Mathf.Clamp01(k.out_ ? u / 0.6f : (u - 0.4f) / 0.6f));
            var at = u >= 1 ? b : new Vector3(Mathf.Lerp(a.x, b.x, go_), Mathf.Lerp(a.y, b.y, rise), Mathf.Lerp(a.z, b.z, go_));
            float side = Turned(k.item) ? 90 : 0, turn = k.out_ ? side * (1 - go_) : side * go_;
            k.item.t.SetPositionAndRotation(at, Dir.Yaw(rot) * Quaternion.Euler(0, k.item.twist + turn, 0));
        }

        Belt Exit(int lane) => Game.I.grid[Cell(lane) + Dir.Cell(rot)] is Belt b && b.IsInput(b.cell, rot) ? b : null;

        public override void Tick(float dt)
        {
            if (kept.Count == 0) return;
            bool moving = false;
            for (int i = kept.Count - 1; i >= 0; i--)
            {
                var k = kept[i];
                if (!k.out_ && k.t >= Move) continue;
                k.t += dt;
                if (k.out_) moving = true;
                if (k.out_ && k.t >= Move)
                {
                    kept.RemoveAt(i);
                    var c = Cell(k.lane) + Dir.Cell(rot);
                    if (k.next.removed || !k.next.IsInput(c, rot)) { if (!k.next.removed) k.next.Unreserve(k.item); k.item.Destroy(); }
                    else k.next.Enter(k.item, c, rot, 0);
                    continue;
                }
                Put(k);
            }
            if (!Gives || moving || off) return;
            var first = kept.Find(k => !k.out_);
            if (first == null || first.t < Move) return;
            for (int l = 0; l < 2; l++)
            {
                int lane = first.bin % 4 < 2 ? l : 1 - l;
                if (!(Exit(lane) is Belt b) || b.off || !b.HasRoom(first.item, b.cell, rot)) continue;
                if (!b.Takes(first.item, b.cell)) { b.Refuse(first.item, b.cell); continue; }
                b.Reserve(first.item, b.cell);
                (first.out_, first.t, first.lane, first.next) = (true, 0, lane, b);
                break;
            }
        }

        public override void OnRemoved()
        {
            foreach (var k in kept) { if (k.next is { removed: false }) k.next.Unreserve(k.item); k.item.Destroy(); }
            kept.Clear();
            base.OnRemoved();
        }

        /// <summary>Para os ensaios.</summary>
        internal IEnumerable<int> Bins => kept.Select(k => k.bin);
    }
}
