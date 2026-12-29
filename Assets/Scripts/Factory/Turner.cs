using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// A mesa giratória: a peça entra por trás, roda deitada um ou dois quartos de volta e sai pela frente. A forma da peça
    /// roda mesmo, por isso a máquina que vem a seguir trabalha-a já virada.
    /// </summary>
    public sealed class Turner : Entity, IEmitter
    {
        /// <summary>Células por segundo nos rolos, segundos para o prato subir ou descer, e para dar um quarto de volta.</summary>
        const float Speed = 1.6f, Raise = 0.12f, Quarter = 0.5f, Half = 0.5f / Speed;
        public static readonly string[] Names = { "", "90° à direita", "180°", "90° à esquerda" };

        public readonly Vector2Int cell;
        public readonly int rot;
        readonly int paid;
        Transform disc;
        PartItem reserved, item, going;
        Entity next;
        /// <summary>Segundos desde que a peça entrou, o que já andou a que sai, e o que esta está à espera de sair.</summary>
        float t, gone, stuck;
        bool turned;
        /// <summary>O que roda a peça que lá está. Mudar a mesa só vale para a seguinte.</summary>
        int by;
        float rest;

        /// <summary>Quartos de volta para a direita: 1, 2 ou 3, que é um para a esquerda.</summary>
        public int Turns { get; private set; }
        /// <summary>Peças que já rodou.</summary>
        public int Made { get; private set; }
        public bool Busy => item != null && !Blocked || going != null;
        /// <summary>A peça já rodou e não tem por onde sair.</summary>
        public bool Blocked => stuck > 0.5f;
        public Vector2Int OutCell => cell + Dir.Cell(rot);
        public Vector2Int FeedCell => cell - Dir.Cell(rot);
        /// <summary>O motivo por que o tapete da saída não aceita a peça, ou null.</summary>
        public string Refused => Blocked && Game.I.grid[OutCell] is Belt b ? b.Refusing : null;
        public override int Refund => paid;
        public override bool Leaving => going != null;

        public Turner(int turns, Vector2Int cell, int rot, Transform parent, int? cost = null, int made = 0)
        {
            (this.cell, this.rot, paid, Made) = (cell, rot & 3, cost ?? Balance.TurnerPrice, made);
            cells.Add(cell);
            go = new GameObject("Mesa giratória");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            Set(turns);
        }

        /// <summary>Muda quanto roda.</summary>
        internal void Set(int turns)
        {
            turns = Mathf.Clamp(turns, 1, 3);
            if (Turns == turns) return;
            Turns = turns;
            for (int i = go.transform.childCount - 1; i >= 0; i--) Kit.DestroyTree(go.transform.GetChild(i).gameObject);
            int old = go.transform.childCount;
            disc = RealTurner.Make(go.transform, turns);
            treads = RealTread.Of(go.transform, old);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            rest = 0;
        }

        public bool EmitsTo(Vector2Int c, int dir) => dir == rot && c == OutCell;
        public override bool IsInput(Vector2Int c, int dir) => c == cell && dir == rot;
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && reserved == null && item == null;
        public override void Reserve(PartItem i, Vector2Int c) => reserved = i;
        internal override IEnumerable<PartItem> Pieces { get { if (item != null) yield return item; } }
        public override void Unreserve(PartItem i) { if (reserved == i) reserved = null; }

        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            (reserved, item, t, stuck, turned, by) = (null, i, overshoot / Speed, 0, false, Turns);
            Put(i, Mathf.Min(0.5f, t * Speed), 0, 0);
        }

        public override void OnRemoved()
        {
            item?.Destroy();
            if (going != null) { next?.Unreserve(going); going.Destroy(); }
            (item, going, next) = (null, null, null);
        }

        internal override void Pack(List<Moving> to)
        {
            if (item != null) to.Add(new Moving { item = item, a = turned ? 1 : 0, b = by, x = t });
            if (going != null) to.Add(new Moving { item = going, spot = 1, x = gone });
        }

        /// <summary>A que ia a meio da volta começa-a outra vez.</summary>
        internal override void Unpack(Moving f)
        {
            if (f.spot == 1) { (going, gone) = (f.item, f.x); Put(going, gone, 0, 0); return; }
            (item, turned, by, t) = (f.item, f.a == 1, Mathf.Clamp(f.b, 1, 3), f.a == 1 ? f.x : Mathf.Min(f.x, Half));
            Put(item, Mathf.Min(0.5f, t * Speed), 0, 0);
        }

        internal override void Rejoin()
        {
            if (going == null || (next = Hold(going, OutCell, rot)) != null) return;
            going.Destroy();
            going = null;
        }

        RealTread[] treads;
        float last;
        /// <summary>A tela anda com a peça que se está a mexer: a que sai, ou a que entra.</summary>
        void Slide(float along)
        {
            if (along > last && along - last < 0.3f) foreach (var r in treads) r.Advance(along - last);
            last = along;
        }

        void Put(PartItem i, float along, float up, float angle) => i.t.SetPositionAndRotation(
            FactoryGrid.World(cell) + Dir.World(rot) * (along - 0.5f) + Vector3.up * (BeltPath.Top + up + i.HalfHeight), Dir.Yaw(rot) * Quaternion.Euler(0, angle, 0));

        public override void Tick(float dt)
        {
            Move(dt);
            Slide(going != null ? gone : item != null ? Mathf.Min(0.5f, t * Speed) : 0);
        }

        void Move(float dt)
        {
            if (going != null)
            {
                gone += dt * Speed;
                if (gone < 1) Put(going, gone, 0, 0);
                else
                {
                    // O tapete pode ter sido apagado ou virado enquanto a peça saía.
                    if (next.removed || !next.IsInput(OutCell, rot)) { if (!next.removed) next.Unreserve(going); going.Destroy(); }
                    else next.Enter(going, OutCell, rot, gone - 1);
                    (going, next) = (null, null);
                }
            }
            if (item == null || off) return;
            t += dt;
            if (t < Half) { Put(item, t * Speed, 0, 0); return; }
            int degrees = by == 3 ? -90 : by * 90;
            float at = t - Half, spin = Quarter * (by == 2 ? 2 : 1), u = Mathf.SmoothStep(0, 1, (at - Raise) / spin);
            if (at < Raise * 2 + spin)
            {
                float up = Mathf.SmoothStep(0, 1, Mathf.Min(at, Raise * 2 + spin - at) / Raise) * RealTurner.Lift;
                Put(item, 0.5f, up, degrees * u);
                Pose(up, rest + degrees * u);
                return;
            }
            if (!turned)
            {
                turned = true;
                Made++;
                rest = Mathf.Repeat(rest + degrees, 360);
                Pose(0, rest);
                item.Turn(Processor.QuarterTurn(item.Shape, by), degrees);
                Put(item, 0.5f, 0, 0);
            }
            if (going == null && Free())
            {
                (going, item, gone, stuck) = (item, null, 0.5f, 0);
                return;
            }
            stuck += dt;
        }

        void Pose(float up, float angle)
        {
            disc.localPosition = Vector3.up * up;
            disc.localRotation = Quaternion.Euler(0, angle, 0);
        }

        /// <summary>Guarda lugar para a peça no que está à saída. Falso se não há.</summary>
        bool Free()
        {
            var e = Game.I.grid[OutCell];
            if (e == null || e.off || !e.HasRoom(item, OutCell, rot)) return false;
            if (!e.Takes(item, OutCell)) { e.Refuse(item, OutCell); return false; }
            e.Reserve(item, OutCell);
            next = e;
            return true;
        }
    }
}
