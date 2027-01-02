using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Link = Factory.RealSaw.Link;
using Object = UnityEngine.Object;

namespace Factory
{
    /// <summary>As máquinas de vidro que se compram prontas. Vão em número para o ficheiro: as novas entram no fim.</summary>
    public enum PlantKind { Arrefecer, Reciclar, Secar }

    /// <summary>
    /// O túnel de arrefecer e a máquina de reciclar vidro. Ocupam 2 células a direito: a peça entra pela primeira. No túnel o vidro
    /// arrefece cinco vezes mais depressa e sai pela outra ponta. A de reciclar mói-o e devolve metade da areia, em caixas que uma
    /// empilhadora vem buscar à célula a seguir.
    /// </summary>
    public sealed class GlassPlant : Entity, IEmitter
    {
        /// <summary>Células por segundo no túnel: 4 segundos de ponta a ponta. E a distância entre os meios de duas peças.</summary>
        const float Speed = 0.5f, Apart = 0.8f;
        /// <summary>Metros por segundo do tapete dos cacos.</summary>
        const float Climb = 0.5f;
        /// <summary>A que distância da borda da entrada a peça se parte.</summary>
        const float Teeth = 0.1f;
        /// <summary>Quilos de vidro numa peça de 1 × 1 × 1.</summary>
        const float Kilos = 540;
        public const int Box = Warehouse.LoadSize;
        public static readonly string[] Names = { "Arrefecer vidro", "Reciclar vidro", "Túnel de secagem" };

        sealed class Ride { public PartItem item; public float x; }

        public readonly PlantKind kind;
        public readonly Vector2Int cell;
        public readonly int rot;
        readonly int paid;
        readonly CoolerBody cooler;
        readonly CrusherBody crusher;
        readonly DryerBody dryer;
        PartItem reserved;
        /// <summary>O que vai dentro, com a da frente primeiro. x é o meio da peça, em células a contar da borda da entrada.</summary>
        readonly List<Ride> line = new List<Ride>();
        Entity next;
        float stuck, moved;

        public Vector2Int Second => cell + Dir.Cell(rot);
        public Vector2Int OutCell => cell + Dir.Cell(rot) * 2;
        public Vector2Int FeedCell => cell - Dir.Cell(rot);
        /// <summary>Peças que já arrefeceu ou moeu.</summary>
        public int Made { get; private set; }
        public override int Refund => paid;
        public override bool Leaving => next != null;
        public bool Cools => kind == PlantKind.Arrefecer;
        public bool Dries => kind == PlantKind.Secar;
        /// <summary>As peças entram por uma ponta e saem inteiras pela outra.</summary>
        public bool Tunnel => kind != PlantKind.Reciclar;

        /// <summary>Tem uma peça arrefecida que não tem por onde sair.</summary>
        public bool Blocked => stuck > 0.5f;
        /// <summary>Só está à espera de lugar no que vem a seguir, e ainda há pouco: não é avaria.</summary>
        public bool Patient => Blocked && Refused == null && stuck < 30 && Game.I.grid[OutCell] is Entity e && e.IsInput(OutCell, rot);
        /// <summary>O motivo por que o tapete da saída não aceita a peça, ou null.</summary>
        public string Refused => Blocked && Game.I.grid[OutCell] is Belt b ? b.Refusing : null;
        public bool Busy => Tunnel ? line.Count > 0 && !Blocked : Grinding && !Full;

        public static Vector2Int[] Footprint(Vector2Int cell, int rot) => new[] { cell, cell + Dir.Cell(rot) };
        public static int Price(PlantKind k) => k == PlantKind.Secar ? Balance.DryerPrice : k == PlantKind.Arrefecer ? Balance.CoolerPrice : Balance.CrusherPrice;

        public GlassPlant(PlantKind kind, Vector2Int cell, int rot, Transform parent, int? cost = null, int made = 0)
        {
            (this.kind, this.cell, this.rot, paid, Made) = (kind, cell, rot & 3, cost ?? Price(kind), made);
            cells.AddRange(Footprint(cell, this.rot));
            go = new GameObject(Names[(int)kind]);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            if (Dries) dryer = new DryerBody(go.transform); else if (Cools) cooler = new CoolerBody(go.transform); else crusher = new CrusherBody(go.transform);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            if (!Tunnel) Game.I.warehouse.crushers.Add(this);
        }

        /// <summary>Só o aspeto, para as fotografias e para a que se tem na mão.</summary>
        public static void Look(PlantKind kind, Transform root)
        {
            if (kind == PlantKind.Secar) new DryerBody(root); else if (kind == PlantKind.Arrefecer) new CoolerBody(root).Dispose(true); else new CrusherBody(root).Dispose(true);
        }

        // ---------- Gravar ----------

        internal GlassPlant(FactoryData.PlantData d, Vector2Int cell, int rot, Transform parent) : this((PlantKind)d.kind, cell, rot, parent, Mathf.Max(0, d.paid), Mathf.Max(0, d.made))
        {
            id = d.id;
            (ground, kilos) = (Mathf.Max(0, d.sand), Mathf.Max(0, d.kilos));
            if (!Tunnel) return;
            foreach (var p in d.parts ?? new List<FactoryData.HotData>())
            {
                var r = new Ride { item = new PartItem(ShapeText.Read(p.shape), parent), x = Mathf.Clamp(p.x, 0, 1.9f) };
                (r.item.Heat, r.item.share) = (p.heat, p.share);
                line.Add(r);
                Put(r);
            }
        }

        /// <summary>O que se guarda dela. A que já ia a sair volta um pouco atrás, porque o tapete da frente ainda não a tem.</summary>
        internal FactoryData.PlantData Data(Vector2Int at)
        {
            var d = new FactoryData.PlantData { cell = at, rot = rot, kind = (int)kind, paid = paid, made = Made, id = id, sand = ground + (box != null ? Box : 0), kilos = kilos };
            foreach (var b in bays) d.sand += b / 2;
            d.sand += left / 2;
            foreach (var r in line) d.parts.Add(new FactoryData.HotData { shape = ShapeText.Of(r.item.Shape), heat = r.item.Heat, share = r.item.share, x = Mathf.Min(r.x, Wait(r.item)) });
            return d;
        }

        // ---------- Peças ----------

        public bool EmitsTo(Vector2Int c, int dir) => Tunnel && dir == rot && c == OutCell;
        public override bool IsInput(Vector2Int c, int dir) => c == cell && dir == rot;
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && reserved == null && (Tunnel ? line.Count == 0 || line[line.Count - 1].x > Apart : eating == null && !Full);
        public override void Reserve(PartItem i, Vector2Int c) => reserved = i;
        internal override IEnumerable<PartItem> Pieces { get { foreach (var r in line) yield return r.item; if (eating != null) yield return eating; } }
        public override void Unreserve(PartItem i) { if (reserved == i) reserved = null; }

        /// <summary>Porque é que esta peça não entra, ou null.</summary>
        public static string Refuses(PlantKind kind, PartItem i)
        {
            if (kind == PlantKind.Secar)
            {
                i.Halves(out _, out float half);
                if (half > DryerBody.Half) return $"a peça tem {Measures.Cm(half * 2 / PartItem.Scale)} de largura e a boca do túnel {Measures.Cm(DryerBody.Half * 2 / PartItem.Scale)}";
                return i.HalfHeight * 2 > DryerBody.High ? $"a peça tem {Measures.Cm(i.HalfHeight * 2 / PartItem.Scale)} de altura e a boca do túnel {Measures.Cm(DryerBody.High / PartItem.Scale)}" : null;
            }
            if (i.Shape.bodies.Exists(b => b.substance != Substance.Vidro && (kind != PlantKind.Arrefecer || b.substance != Substance.Plástico))) return kind == PlantKind.Arrefecer ? "só arrefece vidro e plástico" : "só recicla vidro";
            if (kind == PlantKind.Reciclar) return null;
            i.Halves(out _, out float across);
            if (across > RealCooler.HalfOpen) return $"a peça tem {Measures.Cm(across * 2 / PartItem.Scale)} de largura e a boca do túnel {Measures.Cm(RealCooler.HalfOpen * 2 / PartItem.Scale)}";
            return i.HalfHeight * 2 > RealCooler.Clear - 0.02f ? $"a peça tem {Measures.Cm(i.HalfHeight * 2 / PartItem.Scale)} de altura, de mais para o túnel" : null;
        }
        public override bool Takes(PartItem i) => Refuses(kind, i) == null;
        long refusedAt = -1000;
        string refused;
        bool said;
        /// <summary>Porque é que não aceita a peça que tem à porta, ou null.</summary>
        public string Refusing => Game.I.Steps - refusedAt < 100 ? refused : null;
        public override void Refuse(PartItem i)
        {
            (refused, refusedAt) = (Refuses(kind, i), Game.I.Steps);
            if (said) return;
            said = true;
            Game.I.hud.Toast(Dries ? $"Uma peça parou antes do túnel de secagem: {refused}." : $"Uma peça de {i.Shape.substance.ToString().ToLower()} parou antes da máquina de {Names[(int)kind].ToLower()}: {refused}.", true);
        }

        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            reserved = null;
            i.offset = Vector3.zero;
            if (Tunnel)
            {
                var r = new Ride { item = i, x = overshoot };
                line.Add(r);
                Put(r);
                return;
            }
            (eating, left, bite) = (i, i.share, overshoot);
            tone = Mats.Sample("RealChipGlass");
            Eat();
            Fx.Chips(Mouth, tone);
        }

        public override void OnRemoved()
        {
            foreach (var r in line) { if (r == line[0]) next?.Unreserve(r.item); r.item.Destroy(); }
            line.Clear();
            next = null;
            eating?.Destroy();
            eating = null;
            box?.Destroy();
            box = null;
            Game.I.warehouse.crushers.Remove(this);
            cooler?.Dispose();
            crusher?.Dispose();
        }

        public override void Tick(float dt)
        {
            if (Tunnel) Cool(dt); else Grind(dt);
        }

        // ---------- Arrefecer ----------

        /// <summary>Até onde a peça vai sem ter lugar à frente: encostada à saída.</summary>
        static float Wait(PartItem i) { i.Halves(out float along, out _); return Mathf.Min(1.7f, 1.98f - along); }

        void Put(Ride r) => r.item.t.SetPositionAndRotation(FactoryGrid.World(cell) + Dir.World(rot) * (r.x - 0.5f) + Vector3.up * (BeltPath.Top + r.item.HalfHeight), Dir.Yaw(rot) * Quaternion.Euler(0, r.item.twist, 0));

        void Cool(float dt)
        {
            float go = 0;
            if (line.Count > 0 && (!off || next != null))
            {
                var first = line[0];
                go = Speed * dt;
                float wait = Wait(first.item);
                if (next == null && first.x + go > wait && !Free(first.item)) go = Mathf.Max(0, wait - first.x);
                stuck = go > 0 ? 0 : stuck + dt;
                foreach (var r in line)
                {
                    r.x += go;
                    if (off) continue;
                    if (Dries) r.item.Dry(dt * (Balance.DryerRate - 1)); else r.item.Chill(dt * (Balance.CoolerRate - 1));
                }
                if (first.x >= 2)
                {
                    line.RemoveAt(0);
                    Made++;
                    // O tapete pode ter sido apagado ou virado enquanto a peça saía.
                    if (next.removed || !next.IsInput(OutCell, rot)) { if (!next.removed) next.Unreserve(first.item); first.item.Destroy(); }
                    else next.Enter(first.item, OutCell, rot, first.x - 2);
                    next = null;
                }
                foreach (var r in line) Put(r);
            }
            else stuck = 0;
            if (Dries)
            {
                dryer.Tick(dt, go, off ? 1 : Blocked && !Patient ? 2 : 0, line.Count, i => (line[i].x - 1, line[i].item));
                return;
            }
            moved = Mathf.Repeat(moved + go, RealCooler.Loop);
            cooler.Tick(dt, go > 0 ? RealLight.Trabalha : RealLight.Parada, moved, line.Count, i => (line[i].x - 1, line[i].item));
        }

        /// <summary>Guarda lugar para a peça no que está à saída. Falso se não há.</summary>
        bool Free(PartItem item)
        {
            var e = Game.I.grid[OutCell];
            if (e == null || e.off || !e.HasRoom(item, OutCell, rot)) return false;
            if (!e.Takes(item, OutCell)) { e.Refuse(item, OutCell); return false; }
            e.Reserve(item, OutCell);
            next = e;
            return true;
        }

        // ---------- Reciclar ----------

        /// <summary>A peça que o tapete está a puxar, a parte dela que falta partir, e o que ela já andou.</summary>
        PartItem eating;
        float left, bite;
        Material tone;
        /// <summary>O que vai entre cada par de travessas, em peças inteiras.</summary>
        readonly float[] bays = new float[RealCrusher.Bays];
        /// <summary>Areia já moída à espera de fazer uma caixa, em peças de areia, e vidro moído ao todo.</summary>
        float ground, kilos;
        RawLoad box;
        /// <summary>A empilhadora que vem buscar a caixa.</summary>
        public Forklift fetcher;

        public float Ground => ground;
        public float Ground01 => Mathf.Clamp01(ground / Box);
        public float KilosDone => kilos;
        /// <summary>Tem uma caixa pronta, pousada na célula a seguir.</summary>
        public bool Ready => box != null;
        /// <summary>Já não tem onde pôr mais vidro moído: pára até levarem a caixa.</summary>
        public bool Full => ground >= Box;
        bool Grinding { get { if (eating != null) return true; foreach (float b in bays) if (b > 0) return true; return false; } }

        Vector3 Mouth => FactoryGrid.World(cell) - Dir.World(rot) * 0.4f + Vector3.up * (BeltPath.Top + 0.12f);
        public Vector2Int BoxCell => OutCell;
        /// <summary>Pousada logo a seguir ao caixote da máquina, sem lhe tocar.</summary>
        public Vector3 BoxWorld => FactoryGrid.World(Second) + Dir.World(rot) * (0.54f + (box?.Width ?? 1) / 2);
        /// <summary>Onde a empilhadora pára, e para onde se vira.</summary>
        public Vector2Int Stand => cell + Dir.Cell(rot) * 4;
        public Vector3 StandWorld => FactoryGrid.World(Stand);
        public float Facing => (rot + 2 & 3) * 90;

        public RawLoad TakeBox()
        {
            var b = box;
            box = null;
            return b;
        }

        /// <summary>Ao apagar a máquina, a caixa pronta vai para a estante, se lá couber.</summary>
        internal void Return()
        {
            if (box == null) return;
            Game.I.warehouse.Store(RawKind.Sand, Box);
            TakeBox().Destroy();
        }

        /// <summary>Porque é que a areia não sai daqui, ou null se está tudo bem.</summary>
        public string Held()
        {
            var w = Game.I.warehouse;
            if (Tunnel || !Ready && !Full) return null;
            return !Ready ? "Falta a célula livre à frente"
                : !w.Reaches(this) ? "A empilhadora não chega cá"
                : !w.HasShelf(RawKind.Sand) ? "Falta uma estante de areia"
                : fetcher == null && w.RoomFor(RawKind.Sand, StandWorld) == null ? "A estante de areia está cheia" : null;
        }

        void Eat()
        {
            // A parte de trás anda com o tapete e a da frente fica nos dentes: a peça encurta.
            eating.Halves(out float along, out float across);
            float back = -along + bite, len = Teeth - back, k = Mathf.Clamp(len / (along * 2), 0.02f, 1), thin = Mathf.Min(1, RealCrusher.Belt / (across * 2));
            bool side = Mathf.Abs(Mathf.Abs(eating.twist) - 90) < 45;
            Vector3 s = Vector3.one * PartItem.Scale;
            float wide = Mathf.Lerp(thin, 1, k);
            eating.t.localScale = side ? new Vector3(s.x * k, s.y, s.z * wide) : new Vector3(s.x * wide, s.y, s.z * k);
            eating.t.SetPositionAndRotation(FactoryGrid.World(cell) + Dir.World(rot) * (-0.5f + back + Mathf.Max(0.01f, len) / 2) + Vector3.up * (BeltPath.Top + eating.HalfHeight), Dir.Yaw(rot) * Quaternion.Euler(0, eating.twist, 0));
        }

        void Grind(float dt)
        {
            Packing();
            bool run = Grinding && !Full && !off;
            if (run)
            {
                float go = Climb * dt;
                moved = Mathf.Repeat(moved + go, RealCrusher.Loop);
                float pitch = RealCrusher.Loop / bays.Length;
                if (eating != null)
                {
                    eating.Halves(out float along, out _);
                    float len = along + Teeth - bite;
                    bite += go;
                    // O que se parte agora vai para a travessa que está a passar à entrada.
                    bool done = len - go <= 0.001f;
                    float part = done ? left : left * go / len;
                    left -= part;
                    bays[Mathf.CeilToInt(Mathf.Repeat(-moved, RealCrusher.Loop) / pitch) % bays.Length] += part;
                    if (done)
                    {
                        kilos += eating.Shape.volume * Kilos;
                        Made++;
                        eating.Destroy();
                        (eating, left) = (null, 0);
                    }
                    else Eat();
                }
                for (int i = 0; i < bays.Length; i++)
                {
                    if (bays[i] <= 0 || Mathf.Repeat(moved + i * pitch, RealCrusher.Loop) < RealCrusher.Run + 0.1f) continue;
                    ground += bays[i] / 2;
                    bays[i] = 0;
                }
            }
            crusher.Tick(dt, Full ? RealLight.Avaria : run ? RealLight.Trabalha : RealLight.Parada, moved, bays, kilos, Ground01);
        }

        /// <summary>Com areia que chegue, faz uma caixa na célula a seguir. Se lá montarem alguma coisa, a caixa volta para dentro.</summary>
        void Packing()
        {
            bool open = Game.I.grid[BoxCell] == null && Game.I.warehouse.Floor(BoxCell) && FactoryGrid.Level(BoxCell) == 0;
            if (box != null)
            {
                if (open) return;
                ground += Box;
                TakeBox().Destroy();
            }
            else if (open && Full)
            {
                ground -= Box;
                box = new RawLoad(RawKind.Sand, Box, Game.I.world);
                FactoryGrid.Paint(box.t.gameObject, 0);
                box.t.localPosition = BoxWorld;
                box.t.localRotation = Dir.Yaw(rot);
            }
        }
    }

    /// <summary>O modelo do túnel de secagem: o tapete, as tiras das bocas, que se afastam com as peças, e as duas ventoinhas.</summary>
    sealed class DryerBody
    {
        /// <summary>Metade da largura e a altura livres na boca.</summary>
        public const float Half = RealDry.Wall - 0.055f, High = RealDry.MouthTop - BeltPath.Top - 0.02f;
        readonly Transform joint;
        readonly Transform[] curtains = new Transform[2], fans = new Transform[2], lamps = new Transform[3];
        readonly Renderer near;
        int lamp = -1;
        float moved, time, spin = 1;

        public DryerBody(Transform root)
        {
            var t = new GameObject("Modelo").transform;
            t.SetParent(root, false);
            t.localPosition = Vector3.forward * 0.5f;
            var g = new Part.Group();
            Transform Show(string n, Action<Link> make) => Part.Get("Secar, " + n, make).Show(t, g);
            Show("túnel", k => RealDry.Tunnel(k.On));
            joint = Show("emenda", k => RealLine.Joint(k.On));
            for (int s = 0; s < 2; s++)
            {
                (curtains[s] = Show("tiras", k => RealDry.Curtain(k.On))).localPosition = new Vector3(0, RealDry.CurtainY, s == 0 ? RealDry.CurtainIn : RealDry.CurtainOut);
                (fans[s] = Show("pás", k => RealDry.Blades(k.On))).localPosition = new Vector3(0, RealDry.FanY, (s == 0 ? -1 : 1) * RealDry.FanZ);
            }
            for (int i = 0; i < 3; i++) { int n = i; (lamps[i] = Show("luz " + n, k => RealLine.Glow(k.On, n))).localPosition = RealDry.DryLamp; }
            g.Close(t.gameObject);
            near = curtains[0].GetComponentInChildren<Renderer>();
            Light(0);
            Pose(0, null);
        }

        void Light(int to)
        {
            if (to == lamp) return;
            lamp = to;
            for (int i = 0; i < 3; i++) lamps[i].gameObject.SetActive(i == to);
        }

        void Pose(int count, Func<int, (float x, PartItem item)> at)
        {
            for (int s = 0; s < 2; s++)
            {
                float push = 0;
                for (int i = 0; i < count; i++)
                {
                    var (x, item) = at(i);
                    item.Halves(out float along, out _);
                    float d = x - curtains[s].localPosition.z;
                    push = Mathf.Max(push, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-along - 0.05f, -along + 0.1f, d)) - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(along, along + 0.28f, d)));
                }
                curtains[s].localRotation = Quaternion.Euler(-push * 74 + Mathf.Sin(time * 5 + s) * 1.5f * (1 - push) * spin, 0, 0);
                fans[s].localRotation = Quaternion.Euler(0, time * 900 * (s == 0 ? 1 : -1), 0);
            }
            joint.localPosition = RealLine.JointAt(moved, -1, 1, out var q);
            joint.localRotation = q;
        }

        /// <param name="light">0 a trabalhar, 1 desligado, 2 parado com a saída tapada.</param>
        public void Tick(float dt, float go, int light, int count, Func<int, (float x, PartItem item)> at)
        {
            Light(light);
            spin = Mathf.MoveTowards(spin, light == 1 ? 0 : 1, dt / 2);
            time = Mathf.Repeat(time + dt * spin, 1000 * Mathf.PI);
            moved += go;
            if (near.isVisible) Pose(count, at);
        }
    }

    /// <summary>O que as duas têm em comum: as partes, o painel e o que só se mexe com alguém a ver de perto.</summary>
    abstract class PlantBody
    {
        protected readonly Transform t;
        protected readonly Part.Group g = new Part.Group();
        protected RealPanel panel;
        protected float time, effort;

        protected PlantBody(Transform root)
        {
            t = new GameObject("Modelo").transform;
            t.SetParent(root, false);
            // Moldada a andar para +X, com a origem a meio das duas células.
            t.localPosition = Vector3.forward * 0.5f;
            t.localRotation = Quaternion.Euler(0, -90, 0);
        }

        protected Transform Show(string n, Action<Link> make) => Part.Get(n, make).Show(t, g);
        /// <summary>Uma variação lenta, de -1 a 1, diferente para cada which. É só para os ecrãs.</summary>
        protected float Sway(int which) => 0.62f * Mathf.Sin(time * (0.21f + which * 0.023f) + which * 2.1f) + 0.38f * Mathf.Sin(time * (0.53f - which * 0.031f) + which * 4.7f);
        protected bool Seen => panel.Screen.isVisible;
        /// <summary>A trabalhar, os números variam; parada, assentam.</summary>
        protected void Live(float dt, bool on)
        {
            if (on) time += dt;
            effort = Mathf.MoveTowards(effort, on ? 1 : 0, dt / 6);
        }
        /// <param name="look">É só para se ver: o ecrã fica.</param>
        public virtual void Dispose(bool look = false) { if (!look) panel.Dispose(); }
    }

    sealed class CoolerBody : PlantBody
    {
        readonly Transform rods;
        readonly Transform[] strips = new Transform[RealCooler.Strips];
        readonly Material mesh;
        readonly CoolerPanel screens;
        /// <summary>Quanto cada zona sobe com o vidro quente que lá passa.</summary>
        readonly float[] glow = new float[5];

        public CoolerBody(Transform root) : base(root)
        {
            Show("Arrefecer, corpo", k => RealCooler.Body(k.On));
            var belt = Show("Arrefecer, malha", k => RealCooler.Mesh(k.On));
            mesh = Mats.Copy("BeltMesh");
            foreach (var r in belt.GetComponentsInChildren<Renderer>(true)) if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) r.sharedMaterial = mesh; else r.enabled = false;
            rods = Show("Arrefecer, varões", k => RealCooler.Rods(k.On));
            panel = screens = new CoolerPanel(t, Show("Arrefecer, luz", k => RealFit.Lens(k.On)));
            g.Near(screens.Screen);
            for (int i = 0; i < strips.Length; i++)
            {
                strips[i] = Show("Arrefecer, tira", k => RealCooler.Strip(k.On));
                strips[i].localPosition = new Vector3(RealCooler.ExitX + (i & 1) * 0.004f, RealCooler.Top + RealCooler.Clear - 0.002f, (i - (strips.Length - 1) / 2f) * 0.054f);
            }
            g.Close(t.gameObject);
            screens.Tick(0, true);
        }

        public override void Dispose(bool look = false)
        {
            base.Dispose(look);
            // Nas fotografias e na que se tem na mão, a rede fica com o material do projeto.
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterial == mesh) r.sharedMaterial = Mats.Sample("BeltMesh");
            Object.Destroy(mesh);
        }

        /// <param name="at">Onde está cada peça, a contar do meio da máquina, e a peça.</param>
        public void Tick(float dt, RealLight light, float moved, int count, Func<int, (float x, PartItem item)> at)
        {
            Live(dt, light == RealLight.Trabalha);
            if (!Seen) { screens.Tick(dt); return; }
            for (int i = 0; i < glow.Length; i++)
            {
                float near = 0;
                for (int j = 0; j < count; j++) { var (x, item) = at(j); near = Mathf.Max(near, (1 - Mathf.Abs(x + 0.375f - i * 0.21f) / 0.3f) * Mathf.InverseLerp(Balance.Hot, Balance.OvenHeat, item.Heat)); }
                glow[i] = Mathf.MoveTowards(glow[i], Mathf.Clamp01(near), dt * 0.6f);
            }
            float Z(int i) => screens.normal[i] + Sway(i) * effort * Mathf.Lerp(7, 3, i / 4f) + glow[i] * Mathf.Lerp(6, 2, i / 4f);
            screens.Set(light, Z(0), Z(1), Z(2), Z(3), Z(4));
            screens.Tick(dt);
            mesh.SetTextureOffset("_BaseMap", new Vector2(0, Mathf.Repeat(moved / RealCooler.Loop * RealCooler.Tiles, 1)));
            rods.localPosition = Vector3.right * Mathf.Repeat(moved, RealCooler.Pitch);
            for (int j = 0; j < strips.Length; j++)
            {
                float lift = 0;
                for (int i = 0; i < count; i++)
                {
                    var (x, item) = at(i);
                    item.Halves(out float along, out float across);
                    if (Mathf.Abs(strips[j].localPosition.z) - 0.034f < across) lift = Mathf.Max(lift, Lift(x - strips[j].localPosition.x, along, item.HalfHeight * 2));
                }
                strips[j].localRotation = Quaternion.Euler(0, 0, lift + Mathf.Sin(time * 1.7f + j) * 0.3f * (lift > 0 ? 0 : effort));
            }
        }

        /// <summary>Graus a que uma tira da cortina abre para ficar pousada numa peça alta. x é o meio da peça, a contar da tira.</summary>
        static float Lift(float x, float half, float high)
        {
            const float L = RealCooler.StripLong;
            float drop = RealCooler.Clear - 0.002f - high - 0.014f, front = x + half, back = x - half;
            if (drop >= L || front <= 0) return 0;
            float reach = Mathf.Sqrt(L * L - drop * drop), a = front < reach ? Mathf.Atan2(front, Mathf.Max(0.02f, drop)) : Mathf.Acos(Mathf.Clamp(drop / L, -1, 1));
            // Depois de a peça passar, a tira cai.
            if (back > reach) a *= 1 - Mathf.SmoothStep(0, 1, (back - reach) / 0.05f);
            return a * Mathf.Rad2Deg;
        }
    }

    sealed class CrusherBody : PlantBody
    {
        readonly Transform drum, sieve;
        readonly Transform[] cleats = new Transform[RealCrusher.Bays], scraps = new Transform[RealCrusher.Bays];
        readonly RealPour glass, metal;
        readonly CrusherPanel screens;
        float motor = 24, pour, turns;

        public CrusherBody(Transform root) : base(root)
        {
            Show("Reciclar, corpo", k => RealCrusher.Body(k.On));
            Show("Reciclar, borracha", k => RealCrusher.BeltLoop(k.On));
            Show("Reciclar, molas", k => RealCrusher.Springs(k.On));
            panel = screens = new CrusherPanel(t, Show("Reciclar, luz", k => RealFit.Lens(k.On)));
            g.Near(screens.Screen);
            (drum = Show("Reciclar, íman", k => RealCrusher.Drum(k.On))).localPosition = RealCrusher.DrumAt;
            sieve = Show("Reciclar, crivo", k => RealCrusher.Sieve(k.On));
            for (int i = 0; i < cleats.Length; i++)
            {
                int kind = i % 4;
                cleats[i] = Show("Reciclar, travessa", k => RealCrusher.Cleat(k.On));
                scraps[i] = Show("Reciclar, cacos " + kind, k => RealCrusher.Scrap(k.On, kind));
            }
            // Os fios saem das bicas, com a inclinação que elas têm.
            Vector3 Lip(float z) => RealCrusher.SieveAt + Quaternion.Euler(0, 0, -RealCrusher.SieveTilt) * new Vector3(0.43f, -0.028f, z);
            glass = new RealPour(t, Mats.Sample("RealChipGlass"), 0.0062f,
                new RealPour.Fall { from = Lip(-0.105f), speed = new Vector3(0.42f, -0.15f, 0), drop = 0.1f, wide = 0.1f, count = 46 },
                new RealPour.Fall { from = Lip(0.105f), speed = new Vector3(0.42f, -0.15f, 0), drop = 0.085f, wide = 0.1f, count = 42 });
            metal = new RealPour(t, Mats.Sample("RealSteel"), 0.0055f,
                new RealPour.Fall { from = RealCrusher.DrumAt + new Vector3(-0.05f, -0.085f, -0.252f), speed = new Vector3(0.05f, 0, -0.18f), drop = 0.12f, wide = 0.03f, count = 16 });
            g.Close(t.gameObject);
            Pose(0, new float[cleats.Length]);
            glass.go.SetActive(false);
            metal.go.SetActive(false);
            screens.Set(RealLight.Parada, 0, motor, 0, 0, 0);
            screens.Tick(0, true);
        }

        public override void Dispose(bool look = false)
        {
            base.Dispose(look);
            foreach (var p in new[] { glass, metal }) Object.Destroy(p.go.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(glass.go);
            Object.Destroy(metal.go);
        }

        public void Tick(float dt, RealLight light, float moved, float[] bays, float kilos, float full)
        {
            bool on = light == RealLight.Trabalha;
            Live(dt, on);
            float load = 0;
            foreach (float b in bays) if (b > 0) load = 1;
            load *= effort;
            load *= 0.68f + 0.12f * Sway(1);
            motor = Mathf.Lerp(motor, 24 + 46 * load, 1 - Mathf.Exp(-dt / 25));
            // Primeiro enche a caixa de aço e depois o saco.
            screens.Set(light, load, motor, kilos, full * 2, full * 2 - 1);
            screens.Tick(dt);
            bool seen = Seen, falls = seen && effort > 0.35f;
            if (glass.go.activeSelf != falls) { glass.go.SetActive(falls); metal.go.SetActive(falls); }
            if (!seen) return;
            if (on) { pour += dt; turns += dt; }
            Pose(moved, bays);
        }

        void Pose(float moved, float[] bays)
        {
            float pitch = RealCrusher.Loop / cleats.Length;
            for (int i = 0; i < cleats.Length; i++)
            {
                float at = Mathf.Repeat(moved + i * pitch, RealCrusher.Loop);
                var (p, q) = RealCrusher.Place(at);
                cleats[i].localPosition = p;
                cleats[i].localRotation = q;
                // Os cacos sobem com a travessa e, no cimo, tombam para dentro da tremonha.
                float over = at + pitch * 0.5f - RealCrusher.Run;
                bool seen = bays[i] > 0 && at > 0.03f && over < 0.2f;
                if (scraps[i].gameObject.activeSelf != seen) scraps[i].gameObject.SetActive(seen);
                if (!seen) continue;
                float u = Mathf.Max(0, over) / 0.2f;
                var (a, r) = RealCrusher.Place(Mathf.Min(at, RealCrusher.Run - pitch * 0.5f));
                scraps[i].localPosition = a + new Vector3(0.24f * u, 0.05f * u - 0.36f * u * u, 0);
                scraps[i].localRotation = Quaternion.Euler(0, 0, -100 * u) * r;
            }
            drum.localRotation = Quaternion.Euler(0, 0, turns * 70);
            float shake = turns * 47;
            sieve.localPosition = RealCrusher.SieveAt + new Vector3(Mathf.Sin(shake), Mathf.Cos(shake), 0) * (0.0018f * effort);
            sieve.localRotation = Quaternion.Euler(0, 0, -RealCrusher.SieveTilt);
            if (!glass.go.activeSelf) return;
            glass.Set(pour);
            metal.Set(pour * 0.8f);
        }
    }
}
