using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Percurso dentro de uma célula: reta, ou curva à volta do canto.</summary>
    public static class BeltPath
    {
        public const float Top = 0.45f;

        public static void Eval(int inDir, int outDir, float t, bool throughCenter, out Vector3 pos, out Quaternion rot)
        {
            Vector3 a = Dir.World(inDir), b = Dir.World(outDir);
            if (inDir == outDir)
            {
                pos = a * (t - 0.5f);
                rot = Dir.Yaw(inDir);
                return;
            }
            if (throughCenter)
            {
                pos = t < 0.5f ? a * (t - 0.5f) : b * (t - 0.5f);
                rot = Quaternion.Slerp(Dir.Yaw(inDir), Dir.Yaw(outDir), Mathf.InverseLerp(0.4f, 0.85f, t));
                return;
            }
            float ang = t * Mathf.PI * 0.5f;
            Vector3 corner = (b - a) * 0.5f;
            pos = corner - b * (0.5f * Mathf.Cos(ang)) + a * (0.5f * Mathf.Sin(ang));
            rot = Quaternion.Slerp(Dir.Yaw(inDir), Dir.Yaw(outDir), t);
        }
    }

    public sealed class Belt : Entity
    {
        /// <summary>O preço do tapete simples, que é o do começo.</summary>
        public static int Price => Balance.BeltPrice(ConveyorKind.Atual);
        public readonly Vector2Int cell;
        /// <summary>Um bit por cada direção de saída. Mais do que uma faz um divisor.</summary>
        public int outs;
        public PartItem occupant;
        public int nextOut;
        int builtKey = -1;
        /// <summary>O número do grupo, ou zero.</summary>
        public int group;
        /// <summary>De que lados chegam peças, um bit por direção.</summary>
        public int Ins { get; private set; }
        /// <summary>Por onde a peça entra e por onde sai, quando é uma célula só de passagem.</summary>
        public int From { get; private set; }
        public int To { get; private set; }
        /// <summary>Faz parte de um tapete realista, ou é um cruzamento deles: o modelo é de BeltRuns.</summary>
        public bool InRun { get; private set; }
        public bool Crossing { get; private set; }

        /// <summary>Tapete oferecido pelo jogo: apagá-lo não dá dinheiro.</summary>
        public bool free;
        public override int Refund => Worth(kind, resist, free);
        /// <summary>O que se recebe por uma célula. Da que foi oferecida só conta o que se lhe acrescentou.</summary>
        public static int Worth(ConveyorKind kind, int resist, bool free) => Mathf.Max(0, Balance.BeltPrice(kind) + Balance.BeltResistPrice(resist) - (free ? Price : 0));
        public bool IsSplitter => (outs & (outs - 1)) != 0;

        public Belt(Vector2Int c, Transform parent)
        {
            cell = c;
            cells.Add(c);
            go = new GameObject("Tapete " + c.x + "," + c.y);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(c);
            go.layer = FactoryGrid.Layer(FactoryGrid.Level(c));
        }

        /// <summary>Variante do tapete e, quando ele vira, a maneira de virar.</summary>
        public ConveyorKind kind;
        public CornerKind corner;
        /// <summary>Nível, de 0 a 2. Cada um anda mais depressa do que o anterior.</summary>
        public int level;
        /// <summary>O cursor da velocidade, em percentagem do máximo. Zero, como nas fábricas antigas, é o normal.</summary>
        public int pace;
        public int Pace => pace == 0 ? Balance.NewPace : pace;
        /// <summary>Nível de resistência, de 0 a 2.</summary>
        public int resist;
        /// <summary>Desgaste de 0 a 1, dias com um erro por corrigir, e segundos que faltam para ficar reparado.</summary>
        public float wear, fault, broken;
        /// <summary>Os erros que o estão a gastar, para BeltCare.</summary>
        public int cause;
        internal int stuck;
        /// <summary>Contas de desgaste em que ainda valem as últimas peças pesadas ou quentes: entre uma e a outra o tapete pode ficar vazio.</summary>
        internal int rough;
        internal PartItem seen;
        /// <summary>Células por segundo, com o cursor e o desgaste. O normal do cursor dá a velocidade do nível.</summary>
        public float Speed => broken > 0 ? 0 : FullSpeed * Balance.WearSpeed(Balance.WearState(wear));
        /// <summary>A que andaria se estivesse novo.</summary>
        public float FullSpeed => Balance.BeltSpeed(kind, level) * Pace / Balance.NewPace;

        /// <summary>Largura, faixa e direções, num número que BeltLanes lê. Zero é um tapete de uma célula.</summary>
        public int lanes;
        public int Wide => lanes == 0 ? 1 : lanes & 3;
        public int Lane => lanes >> 2 & 3;
        public int Side => (lanes & 16) != 0 ? 1 : -1;
        public int A => lanes >> 5 & 3;
        public int B => lanes >> 7 & 3;
        /// <summary>A fila do tapete largo em que está, e o sítio na curva. Null num tapete estreito.</summary>
        public BeltLanes.Row row;
        public BeltLanes.Bend bend;

        public override bool Takes(PartItem item) => BeltRules.Takes(kind, item.Shape);
        long refusedAt = -1000;
        string refused;
        bool told;
        /// <summary>Porque é que está a recusar a peça que tem à porta, ou null.</summary>
        public string Refusing => Game.I.Steps - refusedAt < 100 ? refused : null;
        /// <summary>Uma peça ficou à porta. O motivo diz-se uma vez, e depois fica no cartão.</summary>
        public override void Refuse(PartItem item)
        {
            if (Game.I.Steps - refusedAt >= 100 || refused == null) refused = BeltRules.Refuses(kind, item.Shape);
            refusedAt = Game.I.Steps;
            if (told || refused == null) return;
            told = true;
            Game.I.hud.Toast($"Uma peça parou antes do tapete \"{Conveyor.Names[(int)kind]}\": {refused}.", true);
        }
        internal void Forget() => (told, refused, refusedAt, rough, cause) = (false, null, -1000, 0, 0);
        /// <summary>Mecanismo do canto, ou null se a peça segue a tela.</summary>
        public CornerDevice Device { get; private set; }
        int deviceIn;
        /// <summary>Peça que está mesmo em cima desta célula.</summary>
        public PartItem inside;
        readonly List<Spinner> spin = new List<Spinner>();

        public CornerDevice DeviceFrom(int dir) => dir == deviceIn ? Device : null;

        /// <summary>Roda os rolos e mexe o mecanismo do canto. p = onde vai a peça que está dentro, ou -1.</summary>
        /// <summary>Roda os rolos. É só para se ver: basta uma vez por imagem.</summary>
        public void Spin(float move)
        {
            foreach (var s in spin)
            {
                s.angle = Mathf.Repeat(s.angle + move * s.degrees, 360);
                s.t.localRotation = s.rest * Quaternion.AngleAxis(s.angle, Vector3.right);
            }
        }

        /// <summary>Mexe o mecanismo do canto. O sítio onde ele vai decide quando entra outra peça.</summary>
        public void Animate(float dt, float p)
        {
            var item = inside ?? occupant;
            float along = 0.3f, across = 0.3f;
            if (item != null) item.Halves(out along, out across);
            Device.Animate(dt, item != null, inside != null ? p : -1, along, across);
        }

        bool still;
        /// <summary>Um tapete desligado usa uma cópia da tela que não anda.</summary>
        public void Still(bool on)
        {
            if (still == on) return;
            still = on;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = BeltSystem.Stopped(r.sharedMaterial, on);
                if (m) r.sharedMaterial = m;
            }
        }

        public bool HasOut(int d) => (outs & (1 << d)) != 0;
        public int SingleOut { get { for (int d = 0; d < 4; d++) if (outs == 1 << d) return d; return -1; } }

        // Não aceita peças que venham de frente contra uma das suas saídas.
        public override bool IsInput(Vector2Int c, int dir) => !HasOut(Dir.Opposite(dir));
        // Num canto com mecanismo só entra outra peça depois de ele voltar à posição de receber.
        public override bool CanEnter(Vector2Int c, int dir) => occupant == null && IsInput(c, dir) && (Device == null || inside == null && Device.Ready);
        public override void Reserve(PartItem item, Vector2Int c) => occupant = item;
        public override void Unreserve(PartItem item) { if (occupant == item) occupant = null; }
        public override void Enter(PartItem item, Vector2Int c, int dir, float overshoot) => Game.I.belts.Ride(item, this, dir, overshoot);
        public override void OnRemoved() => Game.I.belts.DropFrom(this);

        public void Rebuild(FactoryGrid grid)
        {
            int ins = 0;
            for (int d = 0; d < 4; d++)
            {
                var from = cell - Dir.Cell(d);
                var e = grid[from];
                if (e is Belt near && near.HasOut(d)) ins |= 1 << d;
                else if (e is IEmitter m && m.EmitsTo(cell, d)) ins |= 1 << d;
            }
            int key = ins | outs << 4 | (int)kind << 8 | (int)corner << 12 | level << 16 | (lanes != 0 ? 1 << 18 : 0);
            if (key == builtKey) return;
            builtKey = key;
            Ins = ins;
            InRun = Crossing = false;
            still = false;
            for (int i = go.transform.childCount - 1; i >= 0; i--) Kit.DestroyTree(go.transform.GetChild(i).gameObject);
            spin.Clear();
            Device = null;
            int a = Only(ins), b = Only(outs);
            // Divisores e junções têm todos a mesma placa com setas.
            if (a == -2 || b == -2 || (a >= 0 && b == Dir.Opposite(a)))
            {
                Crossing = RealBelt.Has(kind);
                if (!Crossing) BeltModel.Create(ins, outs, go.transform);
                return;
            }
            bool stop = b < 0 && a >= 0;
            if (a < 0) a = b >= 0 ? b : 1;
            if (b < 0) b = a;
            var surface = BeltSystem.Surface(kind, level);
            if (a != b && corner != CornerKind.Curva && lanes == 0)
            {
                deviceIn = a;
                Device = CornerDevice.Make(corner, a, b, go.transform, surface ? surface : BeltSystem.Surface(kind, level, true));
            }
            else if (RealBelt.Has(kind)) (InRun, From, To) = (true, a, b);
            else
            {
                Conveyor.Build(kind, a, b, go.transform, surface, spin);
                if (stop) new Kit().At(Dir.World(b) * 0.46f + Vector3.up * (BeltPath.Top + 0.06f), Dir.Yaw(b)).Box(Vector3.zero, new Vector3(0.8f, 0.16f, 0.06f), Pal.Red, 0.02f).Build("Batente", go.transform);
            }
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
        }

        /// <summary>De onde vem e para onde vai, se é só de passagem.</summary>
        public bool Way(out int from, out int to)
        {
            (from, to) = (Only(Ins), Only(outs));
            if (from == -2 || to == -2 || from < 0 && to < 0 || from >= 0 && to == Dir.Opposite(from)) return false;
            if (from < 0) from = to;
            if (to < 0) to = from;
            return true;
        }

        /// <summary>A única direção marcada, -1 se não há nenhuma, -2 se há várias.</summary>
        static int Only(int mask)
        {
            if (mask == 0) return -1;
            for (int d = 0; d < 4; d++) if (mask == 1 << d) return d;
            return -2;
        }
    }

    /// <summary>Entidades que largam peças em tapetes.</summary>
    public interface IEmitter { bool EmitsTo(Vector2Int cell, int dir); }

    /// <summary>Move as peças pelos tapetes, sem física. Cada célula leva uma peça de cada vez.</summary>
    public sealed class BeltSystem
    {
        sealed class Rider
        {
            public PartItem item;
            public Belt belt;
            public int inDir, outDir;
            public float t;
            public Entity next;
        }

        readonly FactoryGrid grid;
        readonly List<Rider> riders = new List<Rider>();
        static readonly Dictionary<(ConveyorKind kind, int level), Material> surfaces = new Dictionary<(ConveyorKind kind, int level), Material>();

        /// <summary>Tela de uma variante num nível, igual para todas as células, ou null se ela só tem rolos. Com always, dá-lhe uma de borracha.</summary>
        public static Material Surface(ConveyorKind k, int level = 0, bool always = false)
        {
            string name = Conveyor.SurfaceMaterial(k);
            if (name == null && !always) return null;
            if (!surfaces.TryGetValue((k, level), out var m) || !m) surfaces[(k, level)] = m = name == null || name == "Belt" ? new Material(Mats.Belt) : Mats.Copy(name);
            return m;
        }

        static readonly Dictionary<Material, Material> stopped = new Dictionary<Material, Material>();
        /// <summary>A cópia parada desta tela, ou a que anda a partir da cópia. Null se não é uma tela.</summary>
        public static Material Stopped(Material m, bool on)
        {
            if (!on) { foreach (var p in stopped) if (p.Value == m) return p.Key; return null; }
            if (!m || !surfaces.ContainsValue(m)) return null;
            if (!stopped.TryGetValue(m, out var s) || !s) stopped[m] = s = new Material(m);
            return s;
        }

        readonly BeltRuns runs;
        public BeltRuns Runs => runs;
        public BeltSystem(FactoryGrid g) { grid = g; runs = new BeltRuns(g); }
        public int Count => riders.Count;

        public void Ride(PartItem item, Belt belt, int dir, float t)
        {
            if (belt.removed) { item.Destroy(); return; }
            belt.occupant = belt.inside = item;
            FactoryGrid.Paint(item.t.gameObject, FactoryGrid.Level(belt.cell));
            var r = new Rider { item = item, belt = belt, inDir = dir, outDir = -1, t = Mathf.Min(t, 0.4f) };
            item.t.localScale = Vector3.one * PartItem.Scale;
            riders.Add(r);
            Place(r);
        }

        public void DropFrom(Belt b)
        {
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                if (r.belt != b) continue;
                r.next?.Unreserve(r.item);
                r.item.Destroy();
                riders.RemoveAt(i);
            }
        }

        public void Tick(float dt)
        {
            // Os tapetes inteiros contam para o desgaste e para as avarias.
            if (runs.Dirty) runs.Fit();
            // Quem muda de tapete passa para o fim da lista e já andou neste passo: só conta no próximo.
            int count = riders.Count;
            for (int i = 0; i < count; i++)
            {
                var r = riders[i];
                if (r.belt.off && r.outDir < 0) continue;
                var dev = r.belt.DeviceFrom(r.inDir);
                float wait = dev != null ? dev.Handoff : 0.5f;
                r.t += dev != null ? dt / dev.Duration * r.belt.Speed / CornerDevice.Speed : r.belt.Speed * dt;

                // O destino foi apagado a meio do caminho: volta a esperar no centro.
                if (r.outDir >= 0 && r.next.removed)
                {
                    if (r.belt.occupant != null) { Off(r); r.item.Destroy(); riders.RemoveAt(i--); count--; continue; }
                    r.belt.occupant = r.item;
                    r.outDir = -1;
                    r.t = wait;
                }

                if (r.outDir < 0 && r.t >= wait && !ChooseExit(r)) r.t = wait;

                if (r.outDir >= 0 && r.t >= 1)
                {
                    riders.RemoveAt(i--);
                    count--;
                    r.item.offset = Vector3.zero;
                    Off(r);
                    r.item.twist = dev != null && r.next is Belt ? Leaving(r, dev) : 0;
                    r.next.Enter(r.item, r.belt.cell + Dir.Cell(r.outDir), r.outDir, r.t - 1);
                    continue;
                }
                Place(r);
            }

            progress.Clear();
            foreach (var r in riders) progress[r.belt] = r.t;
            foreach (var e in grid.entities)
                if (e is Belt b && b.Device != null) b.Animate(dt * b.Speed / CornerDevice.Speed, progress.TryGetValue(b, out float p) ? p : -1);
        }

        /// <summary>O que se vê a andar nos tapetes, uma vez por imagem, com o tempo de jogo que passou.</summary>
        public void Show(float time)
        {
            runs.Show(time);
            if (time <= 0) return;
            foreach (var s in surfaces)
                if (s.Value) s.Value.SetTextureOffset("_BaseMap", new Vector2(0, Mathf.Repeat(s.Value.GetTextureOffset("_BaseMap").y - Balance.BeltSpeed(s.Key.kind, s.Key.level) * time, 1)));
            foreach (var e in grid.entities) if (e is Belt b && !b.off) b.Spin(b.Speed * time);
        }

        readonly Dictionary<Belt, float> progress = new Dictionary<Belt, float>();

        static void Off(Rider r) { if (r.belt.inside == r.item) r.belt.inside = null; }

        /// <summary>Quanto a peça fica virada em relação ao tapete por onde sai de um canto com mecanismo.</summary>
        static float Leaving(Rider r, CornerDevice dev)
        {
            r.item.Halves(out float along, out float across);
            dev.Pose(1, along, across, out _, out var turn);
            return Mathf.DeltaAngle(r.outDir * 90, turn.eulerAngles.y + r.item.twist);
        }

        bool ChooseExit(Rider r)
        {
            for (int k = 0; k < 4; k++)
            {
                int d = (r.belt.nextOut + k) & 3;
                if (!r.belt.HasOut(d) || d == Dir.Opposite(r.inDir)) continue;
                var c = r.belt.cell + Dir.Cell(d);
                var e = grid[c];
                if (e == null || e.off || !e.CanEnter(c, d)) continue;
                // Dentro do mesmo tapete já não se recusa: a peça segue, mas gasta-o mais.
                if (!(e is Belt n && n.kind == r.belt.kind && n.resist >= r.belt.resist) && !e.Takes(r.item, c)) { e.Refuse(r.item, c); continue; }
                e.Reserve(r.item, c);
                r.belt.occupant = null;
                r.outDir = d;
                r.next = e;
                r.belt.nextOut = (d + 1) & 3;
                return true;
            }
            return false;
        }

        static void Place(Rider r)
        {
            var dev = r.belt.DeviceFrom(r.inDir);
            if (dev != null)
            {
                r.item.Halves(out float along, out float across);
                dev.Pose(Mathf.Min(r.t, 1), along, across, out var at, out var turn);
                r.item.t.SetPositionAndRotation(FactoryGrid.World(r.belt.cell) + at + Vector3.up * (BeltPath.Top + r.item.HalfHeight), turn * Quaternion.Euler(0, r.item.twist, 0));
                return;
            }
            int single = r.belt.SingleOut;
            int o = r.outDir >= 0 ? r.outDir : single >= 0 && single != Dir.Opposite(r.inDir) ? single : r.inDir;
            BeltPath.Eval(r.inDir, o, r.t, single < 0, out var p, out var q);
            if (r.belt.bend != null && r.inDir == r.belt.A && o == r.belt.B)
            {
                r.belt.bend.Eval(r.t, out p, out q);
                p -= FactoryGrid.World(r.belt.cell);
            }
            p += r.item.offset * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 0.45f, r.t)));
            if (r.item.twist != 0) q *= Quaternion.Euler(0, r.item.twist * (1 - Mathf.SmoothStep(0, 1, r.t / 0.9f)), 0);
            r.item.t.SetPositionAndRotation(FactoryGrid.World(r.belt.cell) + p + Vector3.up * (BeltPath.Top + r.item.HalfHeight), q);
        }
    }

    /// <summary>Modelos dos tapetes. Cada combinação de entradas e saídas é feita uma só vez.</summary>
    static class BeltModel
    {
        const float HalfWidth = 0.37f;
        sealed class Entry { public Mesh frame, surface; public Material[] mats; }
        static readonly Dictionary<int, Entry> cache = new Dictionary<int, Entry>();

        public static void Create(int ins, int outs, Transform parent)
        {
            int key = ins | outs << 4;
            if (!cache.TryGetValue(key, out var e) || !e.frame) cache[key] = e = Make(ins, outs);
            Kit.Show("Estrutura", parent, e.frame, e.mats);
            if (e.surface) Kit.Show("Tela", parent, e.surface, Mats.Belt);
        }

        static List<int> Bits(int mask)
        {
            var l = new List<int>();
            for (int d = 0; d < 4; d++) if ((mask & (1 << d)) != 0) l.Add(d);
            return l;
        }

        static Entry Make(int ins, int outs)
        {
            List<int> i = Bits(ins), o = Bits(outs);
            bool open = o.Count == 0;
            if (i.Count == 0) i.Add(o.Count > 0 ? o[0] : 1);
            if (o.Count == 0) o.Add(i[0]);

            var paths = new List<(int a, int b)>();
            foreach (int a in i) foreach (int b in o) if (b != Dir.Opposite(a)) paths.Add((a, b));
            if (paths.Count == 0) paths.Add((i[0], i[0]));

            var kit = new Kit();
            bool simple = paths.Count == 1;
            if (simple) Rails(kit, paths[0].a, paths[0].b);
            else
            {
                kit.Box(new Vector3(0, BeltPath.Top - 0.1f, 0), new Vector3(0.96f, 0.14f, 0.96f), Pal.SteelDark, 0.03f);
                int used = 0;
                foreach (int a in i) used |= 1 << Dir.Opposite(a);
                foreach (int b in o) used |= 1 << b;
                for (int d = 0; d < 4; d++)
                {
                    foreach (int side in new[] { -1, 1 })
                        kit.Box(Dir.World(d) * 0.44f + Dir.World(d + 1) * (0.44f * side) + Vector3.up * (BeltPath.Top + 0.03f),
                            new Vector3(0.1f, 0.16f, 0.1f), Pal.Orange, 0.02f);
                    if ((used & (1 << d)) == 0)
                        kit.At(Dir.World(d) * 0.44f + Vector3.up * (BeltPath.Top + 0.01f), Dir.Yaw(d))
                           .Box(Vector3.zero, new Vector3(0.78f, 0.12f, 0.07f), Pal.Orange, 0.02f).Reset();
                }
            }
            // Nos cruzamentos, uma placa com setas diz para onde saem as peças.
            if (!simple)
            {
                kit.Box(new Vector3(0, BeltPath.Top - 0.02f, 0), new Vector3(0.8f, 0.03f, 0.8f), Pal.Rubber);
                foreach (int b in o) kit.Arrow(Dir.World(b) * 0.2f + Vector3.up * BeltPath.Top, b * 90, o.Count > 1 ? 0.3f : 0.42f, Pal.Yellow);
            }
            // Pé central com sapata.
            kit.Box(new Vector3(0, 0.17f, 0), new Vector3(0.12f, 0.34f, 0.12f), Pal.Charcoal);
            kit.Box(new Vector3(0, 0.02f, 0), new Vector3(0.5f, 0.04f, 0.3f), Pal.Charcoal, 0.01f);
            if (open && ins != 0)
                kit.At(Dir.World(o[0]) * 0.46f + Vector3.up * (BeltPath.Top + 0.06f), Dir.Yaw(o[0]))
                   .Box(Vector3.zero, new Vector3(0.8f, 0.16f, 0.06f), Pal.Red, 0.02f).Reset();

            var e = new Entry { surface = simple ? Surface(paths[0].a, paths[0].b) : null };
            e.frame = kit.ToMesh("Tapete", out e.mats);
            Kit.Share(e.frame);
            Kit.Share(e.surface);
            return e;
        }

        static void Rails(Kit kit, int a, int b)
        {
            int seg = a == b ? 1 : 7;
            for (int s = 0; s < seg; s++)
            {
                BeltPath.Eval(a, b, s / (float)seg, false, out var p0, out _);
                BeltPath.Eval(a, b, (s + 1) / (float)seg, false, out var p1, out _);
                Vector3 n0 = Side(a, b, s / (float)seg), n1 = Side(a, b, (s + 1) / (float)seg);
                foreach (int side in new[] { -1, 1 })
                    Beam(kit, p0 + n0 * (side * 0.415f), p1 + n1 * (side * 0.415f), n0, n1, 0.045f, BeltPath.Top - 0.2f, BeltPath.Top + 0.06f, Pal.Yellow);
                Beam(kit, p0, p1, n0, n1, 0.37f, BeltPath.Top - 0.14f, BeltPath.Top - 0.02f, Pal.SteelDark);
            }
            if (a == b)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 c = Dir.World(a) * (-0.33f + 0.33f * k) + Vector3.up * (BeltPath.Top - 0.16f), w = Dir.World(a + 1);
                    kit.Rod(c - w * 0.4f, c + w * 0.4f, 0.045f, 6, Pal.Steel);
                }
        }

        static Vector3 Side(int a, int b, float t)
        {
            if (a == b) return Dir.World(a + 1);
            Vector3 f = Vector3.Slerp(Dir.World(a), Dir.World(b), t).normalized;
            return new Vector3(f.z, 0, -f.x);
        }

        static void Beam(Kit kit, Vector3 p0, Vector3 p1, Vector3 n0, Vector3 n1, float half, float y0, float y1, int color)
        {
            Vector3 up0 = Vector3.up * y0, up1 = Vector3.up * y1;
            Vector3 l0 = p0 - n0 * half, r0 = p0 + n0 * half, l1 = p1 - n1 * half, r1 = p1 + n1 * half;
            kit.Face(color, l0 + up1, l1 + up1, r1 + up1, r0 + up1);
            kit.Face(color, l0 + up0, l1 + up0, l1 + up1, l0 + up1);
            kit.Face(color, r1 + up0, r0 + up0, r0 + up1, r1 + up1);
            kit.Face(color, r0 + up0, l0 + up0, l0 + up1, r0 + up1);
            kit.Face(color, l1 + up0, r1 + up0, r1 + up1, l1 + up1);
        }

        static Mesh Surface(int a, int b)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tr = new List<int>();
            int seg = a == b ? 1 : 7;
            for (int s = 0; s <= seg; s++)
            {
                float t = s / (float)seg;
                BeltPath.Eval(a, b, t, false, out var p, out _);
                Vector3 w = Side(a, b, t) * HalfWidth;
                p.y = BeltPath.Top - 0.012f;
                if (s > 0) { int q = v.Count; tr.AddRange(new[] { q - 2, q, q - 1, q, q + 1, q - 1 }); }
                v.Add(p - w); v.Add(p + w);
                n.Add(Vector3.up); n.Add(Vector3.up);
                uv.Add(new Vector2(0, t)); uv.Add(new Vector2(1, t));
            }
            var m = new Mesh { name = "Tela" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tr, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
