using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Rampas com travessas: um tapete modular que começa deitado, sobe (ou desce) inclinado e acaba deitado no
    /// nível ao lado. As travessas empurram a peça e não a deixam escorregar. Há uma rampa por cada par de níveis,
    /// todas umas por cima das outras, por isso o conjunto ocupa 5 células em linha.
    /// </summary>
    public sealed class RampLift : Lift
    {
        const float Speed = BeltSpeed, MinPitch = 1.1f;
        /// <summary>Folga entre a travessa e a peça.</summary>
        const float Gap = RealRamps.Gap;

        sealed class Cleat
        {
            public Transform t;
            public float s;
            public PartItem item;
            /// <summary>Quanto a peça vai à frente da travessa, para lá da folga normal.</summary>
            public float lag;
        }

        sealed class Ramp
        {
            public int from, to;
            /// <summary>A altura do nível de baixo dela, ou do de cima quando desce: o do lado da entrada.</summary>
            public float y;
            public RealRun belt;
            public float moved;
            public bool stopped;
            public readonly List<Cleat> cleats = new List<Cleat>();
            public PartItem entering;
            public float left;
        }

        readonly List<Ramp> ramps = new List<Ramp>();
        /// <summary>A volta toda da tela, e a parte de cima, onde andam as peças. São iguais em todas as rampas.</summary>
        readonly RealTrack loop, top;
        readonly bool down;
        bool held;

        public RampLift(int levels, bool down, Transform parent, Vector3 at, int dir) : base("Rampas", levels, parent, at, dir)
        {
            this.down = down;
            (top, loop) = (RealRamps.Top(down), RealRamps.Loop(down));
            Edge = RealRamps.Edge;
            HoleHalf = 2;
            HoleFront = 0.55f;
            HoleBack = -0.55f;
            for (int j = 0; j < this.levels - 1; j++) ramps.Add(down ? Make(j + 1, j) : Make(j, j + 1));
            int tall = this.levels;
            Model($"Rampas, níveis {tall}{(down ? ", a descer" : "")}", k => { for (int l = 0; l < tall; l++) RealRamps.Floor(k.On, l, tall, down); });
            foreach (var r in ramps) Entrance(r.from, -Edge - 0.06f);
            Show(0);
            Ready();
        }

        public override string Status
        {
            get
            {
                int n = 0;
                foreach (var _ in Items) n++;
                return held ? "Uma rampa está parada: espera que a saída fique livre." : $"Sempre a {(down ? "descer" : "subir")}, com {n} peças em cima.";
            }
        }

        public override IEnumerable<PartItem> Items
        {
            get { foreach (var r in ramps) foreach (var c in r.cleats) if (c.item != null) yield return c.item; }
        }

        Ramp From(int level)
        {
            foreach (var r in ramps) if (r.from == level) return r;
            return null;
        }

        // ---------- Andamento ----------

        /// <summary>Da ponta do tapete que entrega até ao princípio da parte de cima da tela.</summary>
        const float Lead = RealRamps.Edge - (RealRamps.End - RealRamps.Drum);
        /// <summary>Do meio da peça à travessa que a empurra.</summary>
        static float Behind(PartItem p) => Half(p) + Gap;

        public override bool Request(int level, PartItem next)
        {
            var r = From(level);
            // Com a rampa parada, a peça ficava a meio caminho, por cima do batente.
            if (r == null || r.entering != null || r.stopped) return false;
            foreach (var c in r.cleats)
            {
                if (c.item != null || Short(c, next) > 0.12f) continue;
                r.entering = next;
                r.left = 2;
                return true;
            }
            return false;
        }

        /// <summary>
        /// O caminho que falta à travessa livre para a peça poder arrancar. Ela sai do batente um pouco antes do sítio certo, para a
        /// travessa nunca lhe aparecer por baixo.
        /// </summary>
        float Short(Cleat c, PartItem p) => Mathf.Repeat(-Lead - Behind(p) - Half(p) - StopGap - c.s, loop.Length);

        protected override float Tail(int level)
        {
            float back = 0;
            if (From(level) is Ramp r)
                foreach (var c in r.cleats) if (c.item != null) back = Mathf.Min(back, Along(c) - Half(c.item) - (RealRamps.End - RealRamps.Drum));
            return back;
        }

        public override void Enter(PartItem item, int level, int target, float overshoot)
        {
            var r = From(level);
            r.entering = null;
            float at = -Lead + Mathf.Min(overshoot, 0.2f) - Behind(item);
            Cleat best = null;
            float off = float.MaxValue;
            foreach (var c in r.cleats)
            {
                if (c.item != null) continue;
                float d = Mathf.Repeat(at - c.s + loop.Length / 2, loop.Length) - loop.Length / 2;
                if (Mathf.Abs(d) < Mathf.Abs(off)) { off = d; best = c; }
            }
            best.item = item;
            best.lag = off;
            Watch(item);
            Place(r, best);
        }

        public override void Tick(float dt)
        {
            if (dt <= 0) return;
            float step = Speed * dt;
            held = false;
            foreach (var r in ramps)
            {
                r.left -= dt;
                if (r.left <= 0) r.entering = null;
                float end = top.Length + Lead;
                bool stop = false;
                foreach (var c in r.cleats) stop |= c.item != null && Along(c) + step >= end && !ExitFree(r.to);
                r.stopped = stop;
                if (stop) { held = true; Stopped += dt; continue; }

                r.moved = Mathf.Repeat(r.moved + step, loop.Length);
                foreach (var c in r.cleats)
                {
                    c.s = Mathf.Repeat(c.s + step, loop.Length);
                    if (c.item == null) continue;
                    c.lag = Mathf.MoveTowards(c.lag, 0, step * 0.15f);
                    float at = Along(c);
                    if (at < end) continue;
                    var gone = c.item;
                    c.item = null;
                    Deliver(r.to, gone, at - end);
                }
            }
            Show(dt);
        }

        internal override void Pack(List<Moving> to)
        {
            for (int i = 0; i < ramps.Count; i++)
            {
                to.Add(new Moving { spot = 10, a = i, x = ramps[i].moved });
                for (int k = 0; k < ramps[i].cleats.Count; k++)
                    if (ramps[i].cleats[k] is Cleat c && c.item != null) to.Add(new Moving { item = c.item, spot = 11, a = i, b = k, x = c.lag });
            }
        }

        internal override void Unpack(Moving f)
        {
            var r = ramps[f.a];
            if (f.spot == 10)
            {
                r.moved = f.x;
                foreach (var c in r.cleats) c.s = Mathf.Repeat(c.s + r.moved, loop.Length);
            }
            else (r.cleats[f.b].item, r.cleats[f.b].lag) = (f.item, f.x);
            Show(0);
        }

        /// <summary>Caminho do meio da peça na parte de cima da tela. Negativo antes de lá chegar.</summary>
        float Along(Cleat c)
        {
            // Uma travessa que ainda vem a dar a volta ao tambor de trás conta como negativa.
            float s = c.s > top.Length + 0.6f ? c.s - loop.Length : c.s;
            return s + Behind(c.item) + c.lag;
        }

        void Place(Ramp r, Cleat c)
        {
            Vector3 seat = RealRamps.Seat(top, Along(c), Half(c.item), out var turn);
            Put(c.item, seat + Vector3.up * r.y + turn * Vector3.up * c.item.HalfHeight, turn);
        }

        protected override void Pose(bool near)
        {
            foreach (var r in ramps)
            {
                foreach (var c in r.cleats)
                {
                    Vector2 p = loop.At(c.s, out var d);
                    c.t.localPosition = new Vector3(0, r.y + p.y, p.x);
                    c.t.localRotation = Quaternion.LookRotation(new Vector3(0, d.y, d.x), new Vector3(0, d.x, -d.y));
                }
                if (near) r.belt.Set(r.moved, r.moved, s => { Vector2 p = loop.At(s, out _); return new Vector3(0, p.y, p.x); });
            }
        }

        void Show(float dt)
        {
            foreach (var r in ramps)
            {
                // O batente desce um nada antes de a travessa chegar, para a peça não lhe tocar ao arrancar.
                var first = First[r.from];
                bool pass = false;
                foreach (var c in r.cleats)
                {
                    if (c.item != null) Place(r, c);
                    pass |= c.item != null ? Along(c) < -Lead + Half(c.item) + 0.03f : first != null && Short(c, first) < 0.42f;
                }
                Open(r.from, r.entering != null || pass, r.entering != null, dt);
            }
            Stir();
        }

        Ramp Make(int from, int to)
        {
            var r = new Ramp { from = from, to = to, y = from * LevelHeight };
            var up = Vector3.up * r.y;
            Model(down ? "Rampas, a descer" : "Rampas, a subir", k => RealRamps.Body(k.On, down)).localPosition = up;
            int count = RealRamps.Modules(loop);
            float pitch = loop.Length / count;
            r.belt = new RealRun("Tela", root, "RealStrapBlue", pitch, count, Vector3.right, new System.Action<Mold>[] { m => RealRamps.Module(m, pitch, false), m => RealRamps.Module(m, pitch, true) }, up);
            OnlyNear(r.belt.go);
            int n = Mathf.FloorToInt(loop.Length / MinPitch);
            for (int i = 0; i < n; i++) r.cleats.Add(new Cleat { t = Model("Rampas, travessa", k => RealRamps.Flight(k.On)), s = i * loop.Length / n });
            return r;
        }
    }
}
