using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Máquina colocada na fábrica: ocupa 2 células. Na do tapete passa a peça; na outra, à esquerda, está o braço.</summary>
    public sealed class Machine : Entity, IMachineHost, IEmitter
    {
        public MachineBlueprint bp;
        public readonly Vector2Int center;
        public readonly int rot;
        readonly int paid;
        PartItem reservedBy, reservedSecond;
        MachineCore core;
        string told;

        public override int Refund => paid;
        public MachineCore Core => core;
        /// <summary>Peças feitas antes de a máquina ser refeita ou mudada de sítio.</summary>
        int before;
        public int Made => before + core.Processed;
        int counted;
        /// <summary>Peças feitas desde a última vez que se perguntou.</summary>
        internal int TakeMade()
        {
            int n = Made - counted;
            counted += n;
            return n;
        }
        public override bool Leaving => core.ReservedAt(0) != null || core.ReservedAt(1) != null;

        /// <param name="cost">O que custou, quando muda de sítio ou vem de uma fábrica guardada.</param>
        /// <param name="made">Peças que já tinha feito.</param>
        public Machine(MachineBlueprint bp, Vector2Int center, int rot, Transform parent, int? cost = null, int made = 0)
        {
            this.bp = bp;
            this.center = center;
            this.rot = rot & 3;
            paid = cost ?? bp.Cost;
            before = counted = made;
            cells.AddRange(Footprint(center, rot));
            go = new GameObject("Máquina");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(center);
            go.transform.localRotation = Dir.Yaw(rot);
            core = new MachineCore(bp, go.transform, this);
        }

        public static Vector2Int[] Footprint(Vector2Int c, int rot) => new[] { c, c + Dir.Cell(rot + 3) };

        /// <summary>O desenho foi alterado na Oficina: a máquina é refeita no mesmo sítio.</summary>
        public void Refit(MachineBlueprint updated)
        {
            ReleaseOutputs();
            before = Made;
            core.Destroy();
            bp = updated;
            core = new MachineCore(bp, go.transform, this);
        }

        /// <summary>Célula do braço. Numa montagem é também a mesa da peça 2.</summary>
        public Vector2Int Second => center + Dir.Cell(rot + 3);
        /// <summary>A peça 2 entra por trás, ao lado da peça 1, ou pelo lado de fora.</summary>
        bool IsSecondInput(Vector2Int cell, int dir) => bp.IsAssembler && cell == Second && (dir == rot || dir == ((rot + 1) & 3));

        /// <summary>Célula antes da entrada, onde o tapete deve acabar.</summary>
        public Vector2Int FeedCell => center - Dir.Cell(rot);
        int OutDir(int slot) => (rot + slot) & 3;
        public Vector2Int OutCell(int slot) => center + Dir.Cell(OutDir(slot));
        public bool EmitsTo(Vector2Int cell, int dir) =>
            (dir == OutDir(0) && cell == OutCell(0)) || (bp.UsesSecondOutlet && dir == OutDir(1) && cell == OutCell(1));

        public override bool IsInput(Vector2Int cell, int dir) => (dir == rot && cell == center) || IsSecondInput(cell, dir);
        public override bool CanEnter(Vector2Int cell, int dir) => IsInput(cell, dir)
            && (cell == center ? reservedBy == null && core.HasRoom : reservedSecond == null && core.HasRoomSecond);
        public override void Reserve(PartItem item, Vector2Int cell) { if (cell == center) reservedBy = item; else reservedSecond = item; }
        public override void Unreserve(PartItem item)
        {
            if (reservedBy == item) reservedBy = null;
            if (reservedSecond == item) reservedSecond = null;
        }
        public override void Enter(PartItem item, Vector2Int cell, int dir, float overshoot)
        {
            if (cell != center)
            {
                reservedSecond = null;
                // O desenho pode ter mudado para outra máquina enquanto a peça vinha a caminho.
                if (IsSecondInput(cell, dir)) core.ReceiveSecond(item, dir == rot ? 0 : 1); else item.Destroy();
                return;
            }
            reservedBy = null;
            core.Receive(item);
        }

        public override void Tick(float dt)
        {
            core.Tick(dt);
            // Diz a razão uma vez. Depois fica no texto de quem aponta para a máquina.
            if (core.Problem == told) return;
            told = core.Problem;
            if (told != null) Game.I.hud.Toast("Não juntou: " + told, true);
        }

        public bool TryReserveOut(int slot, PartItem item)
        {
            var c = OutCell(slot);
            var e = Game.I.grid[c];
            if (off || e == null || e.off || !e.CanEnter(c, OutDir(slot))) return false;
            e.Reserve(item, c);
            return true;
        }

        public void PushOut(int slot, PartItem item)
        {
            var c = OutCell(slot);
            var e = Game.I.grid[c];
            // O tapete pode ter sido apagado ou virado enquanto a peça saía.
            if (e == null || !e.IsInput(c, OutDir(slot))) { e?.Unreserve(item); item.Destroy(); return; }
            item.t.SetParent(Game.I.world, true);
            e.Enter(item, c, OutDir(slot), 0);
        }

        void ReleaseOutputs()
        {
            for (int s = 0; s < 2; s++)
            {
                var item = core.ReservedAt(s);
                if (item != null) Game.I.grid[OutCell(s)]?.Unreserve(item);
            }
        }

        public override void OnRemoved()
        {
            ReleaseOutputs();
            core.Destroy();
        }
    }

    /// <summary>Início da linha: a empilhadora descarrega aqui e as peças raw seguem para o tapete.</summary>
    public sealed class Dock : Entity, IEmitter
    {
        public static readonly Vector2Int Out = new Vector2Int(2, 7);
        readonly List<PartItem> stock = new List<PartItem>();
        PartItem leaving;
        Entity target;
        Vector3 leaveFrom;
        float t;

        public override bool Removable => false;
        public int Count => stock.Count;

        public Dock(Transform parent)
        {
            for (int x = 0; x <= 1; x++) for (int z = 6; z <= 8; z++) cells.Add(new Vector2Int(x, z));
            var k = new Kit();
            k.Box(new Vector3(0.5f, 0.12f, 7), new Vector3(1.9f, 0.24f, 2.9f), Pal.Charcoal, 0.05f);
            k.Box(new Vector3(0.5f, 0.3f, 7), new Vector3(1.8f, 0.14f, 2.6f), Pal.Teal, 0.03f);
            for (int i = 0; i < 9; i++)
                k.Rod(new Vector3(-0.3f + i * 0.2f, BeltPath.Top - 0.045f, 6.0f), new Vector3(-0.3f + i * 0.2f, BeltPath.Top - 0.045f, 8.0f), 0.045f, 6, Pal.Steel);
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(new Vector3(0.5f, 0.52f, 7 + s * 1.25f), new Vector3(1.8f, 0.3f, 0.12f), Pal.Teal, 0.03f);
                k.Box(new Vector3(1.35f, 1.1f, 7 + s * 1.25f), new Vector3(0.14f, 1.5f, 0.14f), Pal.Teal, 0.03f);
            }
            k.Box(new Vector3(1.35f, 1.9f, 7), new Vector3(0.2f, 0.34f, 2.64f), Pal.Teal, 0.04f);
            k.Box(new Vector3(1.46f, 1.9f, 7), new Vector3(0.03f, 0.18f, 1.2f), Pal.GlowGreen);
            k.Arrow(new Vector3(1.2f, 0.375f, 6.1f), 90, 0.35f, Pal.Orange).Arrow(new Vector3(1.2f, 0.375f, 7.9f), 90, 0.35f, Pal.Orange);
            go = k.Build("Entrada", parent);
        }

        public bool EmitsTo(Vector2Int cell, int dir) => dir == 1 && cell == Out;
        public override bool IsInput(Vector2Int c, int d) => false;
        public override bool CanEnter(Vector2Int c, int d) => false;
        public override void Reserve(PartItem i, Vector2Int cell) { }
        public override void Unreserve(PartItem i) { }
        public override void Enter(PartItem item, Vector2Int c, int d, float o) => item.Destroy();

        static readonly float[] rows = { 7f, 6.3f, 7.7f };
        static Vector3 Spot(int i) => new Vector3(0.85f - i / 3 * 0.8f, 0, rows[i % 3]);

        public void Unload(RawKind kind, int count)
        {
            for (int i = 0; i < count; i++) stock.Add(new PartItem(PartShape.Raw(kind), go.transform));
            kinds[PartShape.Raw(kind)] = kind;
            Arrange();
        }

        readonly Dictionary<PartShape, RawKind> kinds = new Dictionary<PartShape, RawKind>();

        /// <summary>Tira as peças que ainda cá estão e diz quais eram, para voltarem às estantes.</summary>
        public Dictionary<RawKind, int> ClearStock()
        {
            var back = new Dictionary<RawKind, int>();
            foreach (var p in stock)
            {
                if (kinds.TryGetValue(p.Shape, out var k)) back[k] = (back.TryGetValue(k, out int n) ? n : 0) + 1;
                p.Destroy();
            }
            stock.Clear();
            return back;
        }

        /// <summary>O que cá está, contando com a peça que vai a sair.</summary>
        public Dictionary<RawKind, int> Stock()
        {
            var all = new Dictionary<RawKind, int>();
            void Count(PartItem p) { if (kinds.TryGetValue(p.Shape, out var k)) all[k] = (all.TryGetValue(k, out int n) ? n : 0) + 1; }
            foreach (var p in stock) Count(p);
            if (leaving != null) Count(leaving);
            return all;
        }

        void Arrange()
        {
            for (int i = 0; i < stock.Count; i++)
            {
                stock[i].t.localPosition = Spot(i % 6) + Vector3.up * (BeltPath.Top + stock[i].HalfHeight + i / 6 * 0.62f);
                stock[i].t.localRotation = Dir.Yaw(1);
            }
        }

        public override void Tick(float dt)
        {
            if (leaving == null)
            {
                if (stock.Count == 0) return;
                var e = Game.I.grid[Out];
                if (e == null || e.off || !e.CanEnter(Out, 1)) return;
                // Tira a última, para as outras ficarem arrumadas no sítio.
                leaving = stock[stock.Count - 1];
                stock.RemoveAt(stock.Count - 1);
                leaveFrom = leaving.t.localPosition;
                target = e;
                e.Reserve(leaving, Out);
                t = 0;
            }
            t += dt * 1.8f;
            if (target.removed) { leaving.Destroy(); leaving = null; return; }
            Vector3 to = new Vector3(1.5f, BeltPath.Top + leaving.HalfHeight, 7);
            // Primeiro alinha com a saída, depois avança.
            Vector3 p = Vector3.Lerp(leaveFrom, to, Mathf.SmoothStep(0, 1, t));
            p.y += Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * (stock.Count > 0 ? 0.65f : 0);
            leaving.t.localPosition = p;
            if (t < 1) return;
            var item = leaving;
            leaving = null;
            item.t.SetParent(Game.I.world, true);
            target.Enter(item, Out, 1, 0);
        }
    }

    /// <summary>Fim da linha: compara cada peça com a encomenda e paga.</summary>
    public sealed class Delivery : Entity
    {
        /// <summary>Célula onde as peças entram, e para onde vão a andar. Não muda quando a fábrica cresce: só o jogador a muda.</summary>
        public static Vector2Int In { get; private set; }
        public static int Way { get; private set; }
        public readonly Vector2Int cell;
        public readonly int rot;
        readonly List<(PartItem item, float t)> arriving = new List<(PartItem, float)>();
        readonly GameObject ok, bad;
        float flash;

        public override bool Removable => false;

        /// <summary>Onde fica numa fábrica acabada de começar: encostada à parede da direita.</summary>
        public static Vector2Int Home => new Vector2Int(FactoryGrid.Width - 2, 7);

        /// <summary>Células que ocupa, com a da entrada em primeiro.</summary>
        public static List<Vector2Int> Footprint(Vector2Int cell, int rot)
        {
            var l = new List<Vector2Int> { cell };
            for (int i = 0; i <= 1; i++)
                for (int j = -1; j <= 1; j++) if (i != 0 || j != 0) l.Add(cell + Dir.Cell(rot) * i + Dir.Cell(rot + 1) * j);
            return l;
        }

        public Delivery(Transform parent, Vector2Int cell, int rot)
        {
            In = this.cell = cell;
            Way = this.rot = rot & 3;
            cells.AddRange(Footprint(cell, rot));
            // Feita a apontar para +X, com a célula da entrada no meio.
            const float cx = 0.5f;
            var k = new Kit();
            k.Box(new Vector3(cx, 0.12f, 0), new Vector3(1.9f, 0.24f, 2.9f), Pal.Charcoal, 0.05f);
            k.Box(new Vector3(cx - 0.5f, 0.34f, 0), new Vector3(0.96f, 0.2f, 0.9f), Pal.SteelDark, 0.02f);
            for (int i = 0; i < 4; i++)
                k.Rod(new Vector3(cx - 0.85f + i * 0.2f, BeltPath.Top - 0.045f, -0.38f), new Vector3(cx - 0.85f + i * 0.2f, BeltPath.Top - 0.045f, 0.38f), 0.045f, 6, Pal.Steel);
            // Portal com abertura para o tapete.
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(new Vector3(cx + 0.2f, 0.95f, s * 0.95f), new Vector3(1.4f, 1.5f, 0.9f), Pal.Orange, 0.06f);
                k.Arrow(new Vector3(cx - 0.7f, 0.25f, s * 0.95f), 90, 0.4f, Pal.Green);
            }
            k.Box(new Vector3(cx + 0.2f, 1.75f, 0), new Vector3(1.5f, 0.5f, 2.9f), Pal.Orange, 0.06f);
            k.Box(new Vector3(cx + 0.85f, 0.95f, 0), new Vector3(0.1f, 1.5f, 1.1f), Pal.Charcoal);
            for (int i = 0; i < 5; i++) k.Box(new Vector3(cx - 0.48f, 1.36f, -0.42f + i * 0.21f), new Vector3(0.03f, 0.36f, 0.17f), Pal.Rubber);
            k.Box(new Vector3(cx - 0.56f, 1.76f, 0), new Vector3(0.04f, 0.3f, 1.8f), Pal.Charcoal);
            go = k.Build("Entrega", parent);
            ok = new Kit().Box(new Vector3(cx - 0.59f, 1.76f, 0), new Vector3(0.03f, 0.2f, 1.6f), Pal.GlowGreen).Build("Certo", go.transform);
            bad = new Kit().Box(new Vector3(cx - 0.59f, 1.76f, 0), new Vector3(0.03f, 0.2f, 1.6f), Pal.GlowRed).Build("Errado", go.transform);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot - 1);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            ok.SetActive(false);
            bad.SetActive(false);
        }

        public override void OnRemoved()
        {
            foreach (var a in arriving) a.item.Destroy();
            arriving.Clear();
        }

        public override bool IsInput(Vector2Int c, int d) => d == rot && c == cell;
        public override bool CanEnter(Vector2Int c, int d) => IsInput(c, d);
        public override void Reserve(PartItem i, Vector2Int cell) { }
        public override void Unreserve(PartItem i) { }

        public override void Enter(PartItem item, Vector2Int c, int d, float o)
        {
            bool good = Game.I.Deliver(item.Shape);
            ok.SetActive(good);
            bad.SetActive(!good);
            flash = 0.6f;
            arriving.Add((item, 0));
        }

        public override void Tick(float dt)
        {
            if (flash > 0 && (flash -= dt) <= 0) { ok.SetActive(false); bad.SetActive(false); }
            for (int i = arriving.Count - 1; i >= 0; i--)
            {
                var (item, t) = arriving[i];
                t += dt * 1.6f;
                item.t.position = FactoryGrid.World(cell) + Dir.World(rot) * (t - 0.5f) + Vector3.up * (BeltPath.Top + item.HalfHeight);
                if (t >= 1.1f) { item.Destroy(); arriving.RemoveAt(i); }
                else arriving[i] = (item, t);
            }
        }
    }
}
