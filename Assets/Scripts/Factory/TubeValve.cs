using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>Uma válvula num tubo de tinta. Deixa passar entre dois dos lados dele, ou fecha-o.</summary>
    public sealed class TubeValve
    {
        /// <summary>Os dois lados que estão ligados, um bit por direção. 0 é fechada.</summary>
        public int open;
        /// <summary>A tinta de cada lado, que é outra do lado que está fechado.</summary>
        internal readonly MeshRenderer[][] arms = new MeshRenderer[4][];
        ValveBody body;
        string look;

        /// <summary>Para onde fica virado o modelo: +X é o ramal, e o troço direito vai de -Z a +Z.</summary>
        internal static int Turn(int links)
        {
            for (int d = 0; d < 4; d++) if ((links >> d & 1) == 0 && (links | 1 << d) == 15) return d + 1 & 3;
            if (links == 5) return 0;
            if (links == 10) return 1;
            for (int d = 0; d < 4; d++) if (links == (1 << d | 1 << (d + 1 & 3))) return d + 3 & 3;
            return 0;
        }

        /// <summary>Quanto roda a seta: 0 a direito, 90 para o ramal, 180 fechada.</summary>
        internal static float Angle(int links, int open)
        {
            if (open == 0) return 180;
            int rot = Turn(links);
            return (open >> (rot + 1 & 3) & 1) == 0 ? 0 : (open >> rot & 1) != 0 ? 90 : -90;
        }

        internal void Show(Tube t, bool slab, Transform world)
        {
            string now = $"{t.links} {(int)t.kind} {slab} {(slab ? 0 : Hangar.Roof)}";
            if (now == look) return;
            look = now;
            body?.Destroy();
            body = new ValveBody(world, t.kind, slab ? 0 : Hangar.Roof - FactoryGrid.Level(t.cell) * Lift.LevelHeight);
            body.root.SetPositionAndRotation(FactoryGrid.World(t.cell), Dir.Yaw(Turn(t.links)));
            FactoryGrid.Paint(body.root.gameObject, FactoryGrid.Level(t.cell));
            body.Point(Angle(t.links, open), 1000);
        }

        internal void Tick(Tube t, float dt) => body?.Point(Angle(t.links, open), dt * 180);
        internal void Destroy() { body?.Destroy(); (body, look) = (null, null); }
    }

    /// <summary>O modelo da válvula, pendurado da laje, com a seta e a alavanca a rodar.</summary>
    sealed class ValveBody
    {
        public readonly Transform root;
        readonly Transform pointer, lever;
        float at = float.NaN;

        /// <param name="roof">A altura do telhado, quando não há laje por cima: os varões vão até lá. 0 se há.</param>
        public ValveBody(Transform parent, TubeKind kind, float roof)
        {
            root = new GameObject("Válvula de tinta").transform;
            root.SetParent(parent, false);
            var g = new Part.Group();
            float r = kind == TubeKind.Aço ? RealDry.SteelPipe : RealDry.Plastic;
            Transform Show(string n, System.Action<Link> make) => Part.Get("Válvula, " + n, make).Show(root, g);
            Show("corpo " + kind, k => RealDry.Valve(k.On, r));
            (pointer = Show("seta", k => RealDry.Pointer(k.On))).localPosition = RealDry.PointerAt;
            (lever = Show("alavanca", k => RealDry.Lever(k.On))).localPosition = RealDry.LeverAt;
            g.Close(root.gameObject);
            if (roof > RealDry.Slab) for (int e = -1; e < 2; e += 2) RealTube.Hang(root, new Vector3(0, RealDry.Slab, e * 0.13f), roof);
            Point(0, 1000);
        }

        public void Point(float to, float step)
        {
            if (at == to) return;
            at = float.IsNaN(at) || step >= 360 ? to : Mathf.MoveTowards(at, to, step);
            pointer.localRotation = Quaternion.Euler(0, at, 0);
            lever.localRotation = Quaternion.Euler(0, 0, at);
        }

        public void Destroy() => Object.Destroy(root.gameObject);
    }

    public sealed partial class Tubes
    {
        /// <summary>O tubo ao lado, se a tinta passa daqui para lá: uma válvula pode estar fechada para esse lado.</summary>
        Tube Stream(Tube t, int d) => t.Open(d) && Next(t, d) is Tube n && n.Open(d + 2) ? n : null;
        bool Valved(Vector2Int c) => At(c)?.valve != null;

        /// <summary>O que está para um dos lados de uma válvula, sem contar com o que passa por ela.</summary>
        internal struct Arm
        {
            public int side, ink;
            /// <summary>De lá vem tinta. A cor pode ainda não se saber, se for de uma misturadora por acertar.</summary>
            public bool gives;
            /// <summary>O que lá está, quando de lá não vem tinta.</summary>
            public Entity thing;
        }

        internal List<Arm> Arms(Tube t)
        {
            var all = new List<Arm>();
            int was = t.valve.open;
            t.valve.open = 0;
            for (int d = 0; d < 4; d++)
            {
                if (!t.Has(d)) continue;
                var a = new Arm { side = d, ink = -1 };
                if (Next(t, d) is Tube n)
                    foreach (var o in Net(n))
                    {
                        if (Source(o, out int ink)) { a.gives = true; if (ink >= 0) a.ink = ink; }
                        a.thing ??= Inlet(o.cell) is Machine m && Drops(o) ? m : EndsAt(o.cell);
                    }
                all.Add(a);
            }
            t.valve.open = was;
            return all;
        }

        /// <summary>Daqui sai tinta para o tubo: uma bomba, a saída de uma misturadora, ou um depósito que não é este tubo que enche.</summary>
        bool Source(Tube o, out int ink)
        {
            ink = -1;
            switch (grid[o.cell])
            {
                case Pump p: ink = p.Ink; return true;
                case Vat { Mixes: true } v when v.Out == o.cell: ink = v.Ink; return true;
                case Vat { Mixes: false } v when v.cell == o.cell && v.from != o && (v.from != null || v.Closed || v.Litres > 0): ink = v.Gives; return true;
            }
            return false;
        }

        /// <summary>Porque é que esta válvula não se pode virar assim, ou null.</summary>
        public string RefuseTurn(Tube t, int open)
        {
            int was = t.valve.open;
            t.valve.open = open;
            var net = Net(t);
            t.valve.open = was;
            int ink = -1, mixers = 0, pumps = 0;
            bool two = false;
            var at = new List<int>();
            var graph = new Graph();
            foreach (var n in net) graph.Add(n.kind);
            t.valve.open = open;
            for (int i = 0; i < net.Count; i++)
            {
                for (int d = 0; d < 2; d++) if (Stream(net[i], d) is Tube n) graph.Link(i, net.IndexOf(n));
                if (!Foot(net[i].cell)) continue;
                at.Add(i);
                if (grid[net[i].cell] is Pump p) { two |= pumps++ > 0 && ink != p.Ink; ink = p.Ink; } else mixers++;
            }
            t.valve.open = was;
            if (two || mixers > 1 || mixers > 0 && pumps > 0) return "Assim juntavam-se duas cores no mesmo tubo.";
            return at.Count > 0 && graph.Strain(at) > 1.0001f ? "Assim a bomba não tem força para o tubo todo." : null;
        }

        /// <summary>As maneiras de virar esta válvula, sem contar com fechá-la: primeiro as que levam tinta a algum lado.</summary>
        internal List<(int open, Arm a, Arm b)> Turns(Tube t)
        {
            var arms = Arms(t);
            var all = new List<(int open, Arm a, Arm b)>();
            for (int i = 0; i < arms.Count; i++)
                for (int k = i + 1; k < arms.Count; k++)
                {
                    var (a, b) = arms[i].gives || !arms[k].gives ? (arms[i], arms[k]) : (arms[k], arms[i]);
                    if (a.gives && b.gives && (a.ink != b.ink || a.ink < 0)) continue;
                    all.Add((1 << a.side | 1 << b.side, a, b));
                }
            if (all.Exists(o => o.a.gives)) all.RemoveAll(o => !o.a.gives);
            int Worth((int open, Arm a, Arm b) o) => (o.a.gives ? 0 : 4) + (o.b.thing != null ? 0 : 2) + (o.b.gives ? 1 : 0);
            var order = all.ConvertAll(o => o);
            order.Sort((x, y) => Worth(x) != Worth(y) ? Worth(x).CompareTo(Worth(y)) : x.open.CompareTo(y.open));
            return order;
        }

        /// <summary>Porque é que uma válvula não pode ficar neste tubo, ou null.</summary>
        public string RefuseValve(Tube t)
        {
            if (t.valve != null) return "Este tubo já tem aqui uma válvula.";
            if (Inlet(t.cell) != null || EndsAt(t.cell) != null || Foot(t.cell)) return "Aqui não cabe. Põe-na a meio do tubo.";
            if (All(t.cell).Count > 1) return "Passam aqui vários tubos. Põe a válvula onde passe só um.";
            if (t.Ways < 2) return "A válvula fica a meio do tubo ou num ramal, e não na ponta.";
            if (t.Ways > 3) return "Aqui juntam-se quatro tubos, e a válvula só liga três.";
            return grid[t.cell] is Machine { HasArm: true } ? ArmBelow : null;
        }
        const string ArmBelow = "O braço da máquina batia na válvula, que fica no teto. Põe-na uma célula ao lado.";

        internal void PutValve(Tube t)
        {
            t.valve = new TubeValve();
            if (t.Ways == 2) t.valve.open = t.links;
            else if (Turns(t) is { Count: > 0 } all) t.valve.open = all[0].open;
            t.look = null;
            Refresh();
        }

        internal void TakeValve(Tube t)
        {
            t.valve.Destroy();
            t.valve = null;
            t.look = null;
            Refresh();
        }

        /// <summary>Porque é que esta válvula não se pode tirar, ou null: sem ela, tudo o que lá chega fica ligado.</summary>
        public string RefuseTake(Tube t) => RefuseTurn(t, t.links);

        /// <summary>Células que ficam com tinta de outra cor ao virar assim a válvula, e que por isso se têm de limpar.</summary>
        public int Lost(Tube t, int open, bool _)
        {
            int was = t.valve.open, ink = -1, n = 0;
            t.valve.open = open;
            var net = open == 0 ? new List<Tube>() : Net(t);
            t.valve.open = was;
            foreach (var o in net) if (Source(o, out int k) && k >= 0) ink = k;
            if (ink >= 0) foreach (var o in net) if (o.stain >= 0 && o.stain != ink) n++;
            return n;
        }

        internal void TurnValve(Tube t, int open)
        {
            t.valve.open = open;
            Refresh();
        }

        /// <summary>Tira as válvulas que ficaram na ponta de um tubo, e fecha as que perderam um dos lados. Devolve o que tinham custado.</summary>
        internal int Loose()
        {
            int paid = 0;
            foreach (var t in Every())
            {
                if (t.valve == null) continue;
                if (t.Ways < 2) { t.valve.Destroy(); t.valve = null; t.look = null; paid += Balance.ValvePrice; }
                else if ((t.valve.open & ~t.links) != 0) t.valve.open = 0;
            }
            return paid;
        }

        /// <summary>O que custou este bocado de tubo, com a válvula que tiver.</summary>
        public static int Paid(Tube t) => Price(t.kind) + (t.valve != null ? Balance.ValvePrice : 0);

        /// <summary>A válvula deste nível que está debaixo do rato, ou null.</summary>
        public Tube ValveUnder(Ray ray, int level)
        {
            Tube best = null;
            float near = float.MaxValue;
            foreach (var all in map.Values)
            {
                if (all[0].valve == null || FactoryGrid.Level(all[0].cell) != level) continue;
                Vector3 mid = FactoryGrid.World(all[0].cell) + RealDry.Hub - Vector3.up * 0.1f;
                if (new Bounds(mid, new Vector3(0.3f, 0.42f, 0.3f)).IntersectRay(ray, out float far) && far < near) (near, best) = (far, all[0]);
            }
            return best;
        }

        public bool Holds(Tube t) => t != null && All(t.cell) is List<Tube> all && all.Contains(t);
        public int Valves { get { int n = 0; foreach (var all in map.Values) if (all[0].valve != null) n++; return n; } }

        /// <summary>A tinta que se vê de cada lado da válvula: do que está fechado, a do tubo ao lado.</summary>
        void DyeArms(Tube t)
        {
            for (int d = 0; d < 4; d++)
            {
                if (t.valve.arms[d] == null) continue;
                int ink = t.Open(d) ? t.ink : Next(t, d)?.ink ?? -1;
                foreach (var r in t.valve.arms[d]) { r.enabled = ink >= 0; if (ink >= 0) r.sharedMaterial = RealInk.Ready(ink); }
            }
        }
    }

    public sealed partial class Game
    {
        public bool PlaceValve(Tube t)
        {
            if (tubes.RefuseValve(t) is string no) { hud.Toast(no, true); return false; }
            if (Money < Balance.ValvePrice) { hud.Toast(Short(Balance.ValvePrice), true); return false; }
            Spend(Balance.ValvePrice);
            tubes.PutValve(t);
            return true;
        }

        /// <summary>Tira a válvula e deixa o tubo.</summary>
        public bool TakeValve(Tube t)
        {
            if (t.valve == null) return false;
            if (tubes.RefuseTake(t) is string no) { hud.Toast(no + " Muda primeiro uma das bombas, ou apaga um dos tubos.", true); return false; }
            Spend(-Balance.ValvePrice * Balance.TubeBack / 100);
            tubes.TakeValve(t);
            return true;
        }

        public int TurnCost(Tube t, int open) => Tubes.FlushPrice(tubes.Lost(t, open, true));

        /// <summary>Vira a válvula. Se do outro lado vem outra cor, perde-se a que ficou no tubo.</summary>
        public bool TurnValve(Tube t, int open)
        {
            if (t.valve == null || t.valve.open == open) return true;
            if (open != 0 && tubes.RefuseTurn(t, open) is string no) { hud.Toast(no, true); return false; }
            int cost = TurnCost(t, open);
            if (cost > 0 && Money < cost) { hud.Toast(Short(cost), true); return false; }
            Money -= cost;
            accounts.Today.material += cost;
            tubes.TurnValve(t, open);
            return true;
        }
    }
}
