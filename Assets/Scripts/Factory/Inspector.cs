using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Factory
{
    /// <summary>As peças que saíram de uma inspeção, por ordem. Cada tipo de peça guarda-se uma vez, por isso cabem todas.</summary>
    public sealed class InspectionLog
    {
        /// <summary>Um tipo de peça: a forma, e o nome da peça de um pedido a que corresponde, ou null.</summary>
        public sealed class Kind { public PartShape shape; public string name; internal int asked = -1; }
        /// <summary>Uma peça que passou: que tipo, em que segundo de jogo saiu, e se esteve parada.</summary>
        public struct Entry { public int kind, at; public bool held; }

        public readonly List<Kind> kinds = new List<Kind>();
        public readonly List<Entry> entries = new List<Entry>();
        readonly ConditionalWeakTable<PartShape, object> seen = new ConditionalWeakTable<PartShape, object>();

        /// <summary>O número do tipo desta peça. A primeira vez de cada uma é que se compara.</summary>
        internal int KindOf(PartShape s)
        {
            int n;
            if (seen.TryGetValue(s, out var had)) n = (int)had;
            else
            {
                string text = ShapeText.Of(s);
                n = kinds.FindIndex(k => ReferenceEquals(k.shape, s) || ShapeText.Of(k.shape) == text);
                if (n < 0) { n = kinds.Count; kinds.Add(new Kind { shape = s }); }
                seen.Add(s, n);
            }
            var kind = kinds[n];
            // Entretanto pode ter aparecido um pedido igual a ela.
            var book = Game.I.orders;
            if (kind.asked != book.done.Count) (kind.asked, kind.name) = (book.done.Count, book.NameFor(kind.shape));
            return n;
        }

        internal void Add(int kind, bool held) => entries.Add(new Entry { kind = kind, at = Now, held = held });

        /// <summary>Segundos de jogo desde o primeiro dia.</summary>
        public static int Now => Mathf.FloorToInt((Game.I.accounts.Today.day - 1 + Game.I.accounts.Share) * DaySeconds);
        const float DaySeconds = Accounts.DaySteps * Game.SimStep;
        /// <summary>O dia, e a que minuto e segundo dele.</summary>
        public static (int day, string time) When(int at)
        {
            int day = Mathf.RoundToInt(DaySeconds), s = at % day;
            return (at / day + 1, $"{s / 60}:{s % 60:00}");
        }

        // ---------- Gravar ----------

        /// <summary>Dois ou três bytes por peça: o tipo, e há quantos segundos tinha saído a anterior.</summary>
        internal string Pack()
        {
            var m = new MemoryStream();
            using (var w = new BinaryWriter(m))
            {
                int last = 0;
                foreach (var e in entries)
                {
                    int at = Mathf.Max(last, e.at);
                    ShapeText.Int(w, e.kind);
                    ShapeText.Int(w, at - last << 1 | (e.held ? 1 : 0));
                    last = at;
                }
            }
            return Convert.ToBase64String(m.ToArray());
        }

        internal void Unpack(List<FactoryData.PieceData> pieces, string log)
        {
            foreach (var p in pieces ?? new List<FactoryData.PieceData>()) kinds.Add(new Kind { shape = ShapeText.Read(p.shape), name = string.IsNullOrEmpty(p.name) ? null : p.name });
            var m = new MemoryStream(Convert.FromBase64String(log ?? ""));
            using (var r = new BinaryReader(m))
                for (int at = 0; m.Position < m.Length;)
                {
                    int kind = ShapeText.Int(r), n = ShapeText.Int(r);
                    if (kind < 0 || kind >= kinds.Count) throw new ArgumentException("histórico estragado");
                    at += n >> 1;
                    entries.Add(new Entry { kind = kind, at = at, held = (n & 1) != 0 });
                }
        }
    }

    /// <summary>
    /// A inspeção: mostra cada peça que passa e pode pará-la. Não diz se está certa nem a desvia. A parar, cada peça fica até a
    /// soltarem, e a seguinte para também. As que saem ficam todas no histórico.
    /// </summary>
    public sealed class Inspector : Entity, IEmitter
    {
        /// <summary>Células por segundo nos rolos, e segundos até a peça estar a meio.</summary>
        const float Speed = 1.6f, Half = 0.5f / Speed;

        public readonly Vector2Int cell;
        public readonly int rot;
        public readonly InspectionLog log = new InspectionLog();
        readonly int paid;
        readonly GameObject go1, stop;
        PartItem reserved, item, going;
        Entity next;
        /// <summary>Segundos desde que a peça entrou, o que já andou a que sai, e o que esta está à espera de sair.</summary>
        float t, gone, stuck;
        /// <summary>O tipo da peça que está a meio, ou -1. Se já esteve parada, e se já a soltaram.</summary>
        int kind = -1;
        bool held, let;

        /// <summary>Para todas as peças. Se não, só as regista e deixa-as seguir.</summary>
        public bool Stopping { get; private set; }
        /// <summary>Está uma peça parada, à espera que a soltem.</summary>
        public bool Holding => kind >= 0 && Stopping && !let;
        /// <summary>A peça que está a meio, ou null.</summary>
        public InspectionLog.Kind Current => kind >= 0 ? log.kinds[kind] : null;
        /// <summary>A peça que está na máquina, desde que entra até acabar de sair. Sem nenhuma, a última que passou, ou null.</summary>
        public InspectionLog.Kind Look => (item ?? going) is PartItem p ? log.kinds[log.KindOf(p.Shape)] : log.entries.Count > 0 ? log.kinds[log.entries[log.entries.Count - 1].kind] : null;
        /// <summary>Está uma peça na máquina.</summary>
        public bool Here => item != null || going != null;
        public bool Busy => item != null && !Holding && !Blocked || going != null;
        /// <summary>A peça já pode seguir e não tem por onde sair.</summary>
        public bool Blocked => stuck > 0.5f;
        public Vector2Int OutCell => cell + Dir.Cell(rot);
        public Vector2Int FeedCell => cell - Dir.Cell(rot);
        /// <summary>O motivo por que o tapete da saída não aceita a peça, ou null.</summary>
        public string Refused => Blocked && Game.I.grid[OutCell] is Belt b ? b.Refusing : null;
        public override int Refund => paid;
        public override bool Leaving => going != null;

        public Inspector(Vector2Int cell, int rot, Transform parent, int? cost = null)
        {
            (this.cell, this.rot, paid) = (cell, rot & 3, cost ?? Balance.InspectorPrice);
            cells.Add(cell);
            go = new GameObject("Inspeção");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            (go1, stop) = RealInspector.Make(go.transform);
            tread = RealTread.Of(go.transform)[0];
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            Set(false);
        }

        /// <summary>Volta a montar uma que foi gravada, guardada ou mudada de sítio, com o histórico e a peça que lá estava.</summary>
        internal Inspector(FactoryData.InspectorData d, Vector2Int cell, int rot, Transform parent) : this(cell, rot, parent, Mathf.Max(0, d.paid))
        {
            id = d.id;
            log.Unpack(d.pieces, d.log);
            Set(d.stopping);
            if (d.at <= 0 || d.at > log.kinds.Count) return;
            (kind, t, held, let) = (d.at - 1, Half, d.held, d.let);
            item = new PartItem(log.kinds[kind].shape, parent) { Heat = d.heat };
            if (d.share > 0) item.share = d.share;
            Put(item, 0.5f);
        }

        internal FactoryData.InspectorData Data(Vector2Int at)
        {
            var d = new FactoryData.InspectorData { cell = at, rot = rot, paid = paid, id = id, stopping = Stopping, at = kind + 1, held = held, let = let, log = log.Pack() };
            if (kind >= 0) (d.heat, d.share) = (item.Heat, item.share);
            foreach (var k in log.kinds) d.pieces.Add(new FactoryData.PieceData { shape = ShapeText.Of(k.shape), name = k.name });
            return d;
        }

        /// <summary>Parar ou deixar seguir. A peça que estiver parada segue logo que se escolha deixar seguir.</summary>
        internal void Set(bool stopping)
        {
            Stopping = stopping;
            go1.SetActive(!stopping);
            stop.SetActive(stopping);
        }

        /// <summary>Solta a peça parada. A seguinte volta a parar.</summary>
        internal void Release() { if (Holding) let = true; }

        public bool EmitsTo(Vector2Int c, int dir) => dir == rot && c == OutCell;
        public override bool IsInput(Vector2Int c, int dir) => c == cell && dir == rot;
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && reserved == null && item == null;
        public override void Reserve(PartItem i, Vector2Int c) => reserved = i;
        internal override IEnumerable<PartItem> Pieces { get { if (item != null) yield return item; } }
        public override void Unreserve(PartItem i) { if (reserved == i) reserved = null; }

        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            (reserved, item, t, stuck, kind, held, let) = (null, i, overshoot / Speed, 0, -1, false, false);
            Put(i, Mathf.Min(0.5f, t * Speed));
        }

        public override void OnRemoved()
        {
            item?.Destroy();
            if (going != null) { next?.Unreserve(going); going.Destroy(); }
            (item, going, next, kind) = (null, null, null, -1);
        }

        /// <summary>A que está parada a meio já vai com o histórico (Data). Aqui vão a que ainda vem a entrar e a que já vai a sair.</summary>
        internal override void Pack(List<Moving> to)
        {
            if (item != null && kind < 0) to.Add(new Moving { item = item, x = t });
            if (going != null) to.Add(new Moving { item = going, spot = 1, x = gone });
        }

        internal override void Unpack(Moving f)
        {
            if (f.spot == 1) { (going, gone) = (f.item, f.x); Put(going, gone); return; }
            (item, t, kind) = (f.item, f.x, -1);
            Put(item, Mathf.Min(0.5f, t * Speed));
        }

        internal override void Rejoin()
        {
            if (going == null || (next = Hold(going, OutCell, rot)) != null) return;
            going.Destroy();
            going = null;
        }

        RealTread tread;
        float last;
        /// <summary>A tela anda com a peça que se está a mexer: a que sai, ou a que entra.</summary>
        void Slide(float along)
        {
            if (along > last && along - last < 0.3f) tread.Advance(along - last);
            last = along;
        }

        void Put(PartItem i, float along) => i.t.SetPositionAndRotation(FactoryGrid.World(cell) + Dir.World(rot) * (along - 0.5f) + Vector3.up * (BeltPath.Top + i.HalfHeight), Dir.Yaw(rot));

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
                if (gone < 1) Put(going, gone);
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
            if (t < Half) { Put(item, t * Speed); return; }
            if (kind < 0)
            {
                kind = log.KindOf(item.Shape);
                Put(item, 0.5f);
            }
            if (Holding) { (held, stuck) = (true, 0); return; }
            if (going == null && Free())
            {
                log.Add(kind, held);
                (going, item, gone, stuck, kind) = (item, null, 0.5f, 0, -1);
                return;
            }
            stuck += dt;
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
