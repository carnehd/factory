using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// A fonte de material, para testes: larga peças novas para o tapete da frente, do material e da forma que se escolher nela. Nunca acaba
    /// e não custa nada. A peça faz-se dentro da cabine, com a porta fechada, e a porta só abre quando há lugar no tapete.
    /// </summary>
    public sealed class Feeder : Entity, IEmitter
    {
        /// <summary>Células por segundo a sair, e segundos da porta a subir.</summary>
        const float Speed = 2.2f, Open = 0.17f;
        /// <summary>Peças por minuto que se podem escolher.</summary>
        public static readonly int[] Rates = { 6, 12, 20, 30, 60 };
        public const int Usual = 20;
        const float Start = 0.5f + RealFeeder.Middle;

        public readonly Vector2Int cell;
        public readonly int rot;
        readonly RealFeeder.Moving model;
        PartItem ready, going, last;
        Entity next;
        float gone, door, wait, stuck;

        /// <summary>O que larga. A que já vai a sair não muda.</summary>
        public RawKind Kind { get; private set; }
        /// <summary>Quantas peças larga por minuto, se houver lugar no tapete.</summary>
        public int PerMinute { get => perMinute; set { perMinute = System.Array.IndexOf(Rates, value) >= 0 ? value : Usual; wait = Mathf.Min(wait, 60f / perMinute); } }
        int perMinute;
        /// <summary>Peças que já largou.</summary>
        public int Sent { get; private set; }
        public bool Busy => going != null || !off && stuck < 0.5f && Game.I.grid[OutCell] != null;
        /// <summary>0 larga sempre. 1 larga só as peças deste material que o pedido de agora ainda precisa. 2 muda também de material.</summary>
        public int Follow;
        /// <summary>Segue o pedido, e ele agora não precisa de mais nada.</summary>
        public bool Enough { get; private set; }
        /// <summary>Tem uma peça pronta e não há lugar para ela.</summary>
        public bool Blocked => stuck > 0.5f;
        public bool Loose => Game.I.grid[OutCell] is var e && (e == null || !e.IsInput(OutCell, rot));
        /// <summary>O motivo por que o tapete da saída não aceita a peça, ou null.</summary>
        public string Refused => Blocked && Game.I.grid[OutCell] is Belt b ? b.Refusing : null;
        public Vector2Int OutCell => cell + Dir.Cell(rot);
        public override bool Leaving => going != null || door > 0;

        public Feeder(RawKind kind, Vector2Int cell, int rot, Transform parent, int rate = Usual, int sent = 0)
        {
            (this.cell, this.rot, Kind, Sent) = (cell, rot & 3, Fit(kind), sent);
            PerMinute = rate;
            cells.Add(cell);
            go = new GameObject("Fonte de material");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            model = RealFeeder.Make(go.transform);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
        }

        internal Feeder(FactoryData.FeederData d, Vector2Int cell, int rot, Transform parent)
            : this(System.Enum.IsDefined(typeof(RawForm), d.form) && System.Enum.IsDefined(typeof(Substance), d.of) ? new RawKind((RawForm)d.form, (Substance)d.of) : new RawKind(RawForm.Cubo, Substance.Madeira), cell, rot, parent, d.rate, Mathf.Max(0, d.sent)) => id = d.id;

        internal FactoryData.FeederData Data(Vector2Int at) => new FactoryData.FeederData { cell = at, rot = rot, form = (int)Kind.form, of = (int)Kind.substance, rate = PerMinute, sent = Sent, id = id };

        /// <summary>As formas em que este material existe.</summary>
        public static RawForm[] FormsOf(Substance m) => Warehouse.PartsOf(m);
        /// <summary>O mesmo material, numa forma em que ele exista.</summary>
        public static RawKind Fit(RawKind k) => System.Array.IndexOf(FormsOf(k.substance), k.form) >= 0 ? k : new RawKind(FormsOf(k.substance)[0], k.substance);

        public void Choose(RawKind kind)
        {
            kind = Fit(kind);
            if (kind == Kind) return;
            Kind = kind;
            ready?.Destroy();
            (ready, stuck) = (null, 0);
        }

        /// <summary>Para os ensaios: a porta, de 0 a 1, a peça que vai a sair, e onde ela vai.</summary>
        internal float DoorNow => door;
        internal float Along => gone;
        internal IEnumerable<PartItem> Going { get { if (going != null) yield return going; } }

        public bool EmitsTo(Vector2Int c, int dir) => dir == rot && c == OutCell;
        public override bool IsInput(Vector2Int c, int dir) => false;
        public override bool CanEnter(Vector2Int c, int dir) => false;
        public override void Reserve(PartItem i, Vector2Int c) { }
        public override void Unreserve(PartItem i) { }
        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot) => i.Destroy();

        public override void OnRemoved()
        {
            ready?.Destroy();
            if (going != null) { next?.Unreserve(going); going.Destroy(); }
            (ready, going, last, next) = (null, null, null, null);
        }

        internal override void Pack(List<Moving> to) { if (going != null) to.Add(new Moving { item = going, x = gone }); }
        internal override void Unpack(Moving f)
        {
            (going, gone, door) = (f.item, Mathf.Clamp(f.x, Start, 0.999f), 1);
            Put(going, gone);
            model.Door(door);
        }
        internal override void Rejoin()
        {
            if (going == null || (next = Hold(going, OutCell, rot)) != null) return;
            going.Destroy();
            going = null;
        }

        void Put(PartItem i, float along) => i.t.SetPositionAndRotation(
            FactoryGrid.World(cell) + Dir.World(rot) * (along - 0.5f) + Vector3.up * (BeltPath.Top + i.HalfHeight), Dir.Yaw(rot));

        public override void Tick(float dt)
        {
            // Atrasada, não larga duas de seguida para recuperar.
            wait = Mathf.Max(wait - dt, -0.05f);
            if (going != null) { Send(dt); return; }
            if (last != null && !InDoor(last)) last = null;
            if (last == null && door > 0) Slide(-dt);
            if (off && ready != null) { ready.Destroy(); ready = null; }
            // A peça nova só se faz com a porta fechada.
            if (off || door > 0 || last != null) return;
            if (Follow == 0) Enough = false;
            else
            {
                var want = Follow == 2 ? Game.I.flow.Wants(Kind, true) : Game.I.flow.Next(Kind) >= 0 ? Kind : (RawKind?)null;
                Enough = want == null;
                if (Enough) { ready?.Destroy(); (ready, stuck) = (null, 0); return; }
                if (Fit(want.Value) == want.Value) Choose(want.Value);
            }
            if (ready == null)
            {
                ready = new PartItem(PartShape.Raw(Kind), go.transform.parent);
                Put(ready, Start);
            }
            if (wait > 0) return;
            if (!Free()) { stuck += dt; return; }
            if (Follow > 0) Game.I.flow.Tag(ready, Kind);
            (going, ready, gone, stuck, wait) = (ready, null, Start, 0, wait + 60f / PerMinute);
        }

        void Send(float dt)
        {
            if (door < 1) { Slide(dt); return; }
            gone += dt * Speed;
            model.Tread.Advance(dt * Speed);
            if (gone < 1) { Put(going, gone); return; }
            // O tapete pode ter sido apagado ou virado enquanto a peça saía.
            if (next.removed || !next.IsInput(OutCell, rot)) { if (!next.removed) next.Unreserve(going); going.Destroy(); }
            else { next.Enter(going, OutCell, rot, gone - 1); last = going; Sent++; }
            (going, next) = (null, null);
        }

        void Slide(float dt) => model.Door(door = Mathf.Clamp01(door + dt / Open));

        /// <summary>A peça que saiu ainda está debaixo da porta?</summary>
        bool InDoor(PartItem i)
        {
            if (i.t == null) return false;
            var d = i.t.position - FactoryGrid.World(cell);
            float along = Vector3.Dot(d, Dir.World(rot));
            return along > 0 && along - i.Shape.size.z * PartItem.Scale / 2 < RealFeeder.Front + 0.05f && d.magnitude < 2 && Mathf.Abs(d.y - BeltPath.Top - i.HalfHeight) < 0.1f;
        }

        /// <summary>Guarda lugar para a peça no que está à saída. Falso se não há.</summary>
        bool Free()
        {
            var e = Game.I.grid[OutCell];
            if (e == null || e.off || !e.HasRoom(ready, OutCell, rot)) return false;
            if (!e.Takes(ready, OutCell)) { e.Refuse(ready, OutCell); return false; }
            e.Reserve(ready, OutCell);
            next = e;
            return true;
        }
    }
}
