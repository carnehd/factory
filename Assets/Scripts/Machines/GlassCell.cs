using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O jato de água e a broca de diamante: as duas máquinas de vidro, de 3 × 3 células, com o modelo de RealGlass. A célula do
    /// meio é a mesa. No espaço da máquina, que anda para +Z:
    /// <list type="bullet">
    /// <item>A chapa entra em (0, -1), onde pode esperar, e é trabalhada em (0, 0) pelo braço de (-1, 0).</item>
    /// <item>O braço das ventosas, em (1, 0), leva as peças para a saída A, em (1, 1).</item>
    /// <item>Os restos seguem em frente para a saída B, em (0, 1).</item>
    /// </list>
    /// Os passos são os da fresa (só recortes) e os da broca (com o miolo a sair inteiro): a forma sai do Processor.
    /// </summary>
    public sealed class GlassCell : IWorkCell
    {
        const float S = PartItem.Scale, T = BeltPath.Top;
        /// <summary>Metros por segundo: os tapetes, o corte, a ponta no ar, a broca a entrar, e o braço das ventosas, de lado e a pique.</summary>
        const float Feed = 1.6f, Cut = 0.34f, Travel = 1, Sink = 0.045f, Lift = 0.45f, Carry = 1.4f, Dip = 0.55f;
        const float Grip = 0.2f, Leave = 0.12f, Hover = 0.13f, Above = 0.05f;
        /// <summary>A maior altura de uma chapa, em unidades. A coroa da broca não passa mais do que isto.</summary>
        public const float Tallest = 0.15f;
        /// <summary>Largura do rasto do jato e larguras da broca, em unidades.</summary>
        public const float Kerf = 0.01f;
        internal const ConveyorKind Out = ConveyorKind.Modular;
        public static readonly int[] Bores = { 2, 4, 6, 8, 10 };
        /// <summary>Onde a máquina acaba, e onde uma peça espera por lugar no tapete a seguir.</summary>
        const float End = 1.5f, Wait = End - 0.45f;
        static readonly Vector3 Up = Vector3.up, Drop = new Vector3(1, 0, 0.8f), SuckHome = new Vector3(0.45f, T + 0.35f, 0);
        readonly Vector3 home;

        readonly MachineBlueprint bp;
        readonly Transform root;
        readonly IMachineHost host;
        readonly bool jet;
        readonly RobotArm arm, suck;
        readonly Transform far;
        readonly RealBelt entry, table, exitA, exitB;

        // ---------- O que lá está ----------

        /// <summary>A chapa à espera na entrada, e a que está na mesa.</summary>
        PartItem next, main;
        float nextZ, mainZ;
        /// <summary>O que o tapete da mesa anda neste passo.</summary>
        float along;
        Vector3 nextShift, shift;
        /// <summary>O meio da peça que está na mesa.</summary>
        Vector3 at;
        /// <summary>O que as ventosas ainda têm de levar da mesa, e os restos que lá ficam.</summary>
        readonly List<PartItem> toA = new List<PartItem>(), rests = new List<PartItem>();
        readonly List<PartItem>[] rolling = { new List<PartItem>(), new List<PartItem>() };
        readonly PartItem[] reserved = new PartItem[2];
        PartItem held;
        /// <summary>O resto da chapa, quando é para deitar fora.</summary>
        PartItem waste;
        Vector3 heldAt;
        /// <summary>0 a entrar na mesa, 1 a ser trabalhada, 2 à espera das ventosas.</summary>
        int stage, step, phase, grab;
        float u, hold, stuck;
        Vector3 tip, hand;
        StepResult result;
        PartShape before;
        Mill.Frame frame;
        Mill.Route route;

        public bool Blocked { get; private set; }
        public int Processed { get; private set; }
        public string Skipped { get; private set; }
        public bool Empty => next == null && main == null && held == null && toA.Count == 0 && rests.Count == 0 && rolling[0].Count == 0 && rolling[1].Count == 0;
        /// <summary>Uma chapa atrás da outra: a que chega não pode bater na que ainda vai a caminho da mesa.</summary>
        public bool HasRoom => next == null && (main == null || stage > 0 || mainZ > -0.65f);
        public PartItem ReservedAt(int slot) => reserved[slot];

        /// <summary>Porque é que esta máquina não aceita a peça, ou null.</summary>
        public static string Refuses(PartShape s) =>
            s.bodies.Count != 1 || s.substance != Substance.Vidro ? "só trabalha vidro"
            : s.size.y > Tallest + 1e-3f ? $"tem {Measures.Cm(s.size.y)} de altura, e aqui só cabem chapas até {Measures.Cm(Tallest)}"
            : Mathf.Max(s.size.x, s.size.z) > 1.3f ? "é grande de mais para a mesa" : null;

        /// <summary>Porque é que a ponta não fez nada a esta peça.</summary>
        internal static string Why(ToolStep s) => s.type == ToolType.Broca ? "a broca não apanhou o vidro" : "o jato não tirou nenhuma peça: ali já não há vidro, ou o corte apanha a chapa toda";

        /// <summary>Este passo é do jato, e não da fresa: nenhuma ponta da fresa é tão fina.</summary>
        internal static bool Jets(ToolStep s) => s.type == ToolType.Fresa && !s.Marks && s.diameter < Kerf + 0.002f;

        // ---------- Quanto demora ----------

        static float Time(PartShape p, ToolStep s) => s.type == ToolType.Broca
            ? 0.5f + p.size.y * S / Sink + 0.25f
            : 0.55f + Mill.RouteOf(p, Mill.FrameOf(p, s), s).Length * S / Cut + 0.2f;

        /// <summary>Segundos entre uma peça e a seguinte. Sem se saber que peça entra, conta-se com a chapa que se compra.</summary>
        internal static float Cycle(MachineBlueprint b, PartShape input)
        {
            var p = input ?? PartShape.Raw(new RawKind(RawForm.Chapa, Substance.Vidro));
            var key = (p, string.Join("|", b.steps.ConvertAll(s => s.Key() + (int)s.offcut)) + (int)b.sheet);
            if (cycles.TryGetValue(key, out float known)) return known;
            if (cycles.Count > 400) cycles.Clear();
            return cycles[key] = Count(b, p);
        }
        static readonly Dictionary<(PartShape, string), float> cycles = new Dictionary<(PartShape, string), float>();

        static float Count(MachineBlueprint b, PartShape p)
        {
            // Entrar na mesa, e o que os braços e os tapetes esperam uns pelos outros.
            float t = 1.6f;
            int picks = b.sheet == Offcut.Saida1 ? 1 : 0;
            bool rest = b.Nests && b.sheet == Offcut.Saida2;
            foreach (var s in b.steps)
            {
                var r = Processor.ApplyCached(p, s);
                if (r.missed) continue;
                t += Time(p, s);
                if (r.offcut != null && s.offcut == Offcut.Saida1) picks++;
                rest |= r.offcut != null && s.offcut == Offcut.Saida2;
                p = r.main;
            }
            return t + picks * 1.45f + Mathf.Max(0, picks - 1) * 1.6f + (rest ? 0.45f : 0);
        }

        // ---------- O modelo ----------

        /// <summary>Tudo o que está parado: a mesa, os pés dos dois braços, a bomba e as setas no chão.</summary>
        public static GameObject Body(MachineBlueprint bp, Transform parent)
        {
            bool jet = bp.Kind == MachineKind.Jato;
            var root = new GameObject((jet ? "Jato de água " : "Broca de diamante ") + bp.name);
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;
            var g = new Part.Group();
            if (jet) Part.Get("Tanque do jato", RealGlass.Tank).Show(root.transform, g);
            Part.Get(jet ? "Bomba do jato" : "Depósito da broca", k =>
            {
                RealSaw.Pedestal(k);
                if (jet) RealGlass.Pump(k); else RealGlass.Reservoir(k);
                RealGlass.Riser(k, jet ? "RealInox" : "RealAir");
            }).Show(root.transform, g);
            Part.Get("Pé das ventosas", RealSaw.Pedestal).Show(root.transform, g).localRotation = Quaternion.Euler(0, 180, 0);
            g.Close(root);
            if (!arrows)
            {
                const float y = 0.012f;
                arrows = new Kit().Arrow(new Vector3(-0.68f, y, -1), 0, 0.3f, Outlet.In).Arrow(new Vector3(0.68f, y, -1), 0, 0.3f, Outlet.In)
                    .ToMesh("Setas do vidro", out arrowMats);
                Kit.Share(arrows);
            }
            Kit.Show("Setas", root.transform, arrows, arrowMats);
            return root;
        }
        static Mesh arrows;
        static Material[] arrowMats;

        static readonly RealReach.Lines jetLines = new RealReach.Lines
        {
            main = "RealInox", mainR = 0.009f, ribs = false, air = "RealBlack",
            airEnd = new[] { new Vector3(-0.065f, 0.03f, 0.04f), new Vector3(-0.062f, -0.015f, 0.012f), new Vector3(-0.052f, -0.034f, 0), RealGlass.AirIn },
        }, coreLines = new RealReach.Lines
        {
            airEnd = new[] { new Vector3(0.075f, 0.02f, 0.06f), new Vector3(0.08f, -0.07f, 0.04f), new Vector3(0.07f, -0.125f, 0.015f), new Vector3(0.052f, -0.138f, 0), RealGlass.WaterIn },
        }, suckLines = new RealReach.Lines
        {
            air = "RealBlack",
            airEnd = new[] { new Vector3(-0.07f, 0.02f, 0.05f), new Vector3(-0.07f, -0.035f, 0.04f), new Vector3(-0.058f, -0.055f, 0.03f), RealGlass.VacIn },
        };

        /// <summary>O que muda com a largura da broca: a coroa, o bico e a água dela.</summary>
        sealed class Bit { public int cm; public Transform crown, nozzle; public WaterSet water; }
        readonly List<Bit> bits = new List<Bit>();
        static readonly Dictionary<int, Vector3> tips = new Dictionary<int, Vector3>();

        public GlassCell(MachineBlueprint bp, Transform root, IMachineHost host)
        {
            (this.bp, this.root, this.host, jet) = (bp, root, host, bp.Kind == MachineKind.Jato);
            home = jet ? new Vector3(-0.3f, T + 0.2f, -0.2f) : new Vector3(-0.25f, T + 0.2f, -0.2f);
            var widths = new List<int>();
            foreach (var s in bp.steps) if (!jet && !widths.Contains(Width(s))) widths.Add(Width(s));
            arm = RobotArm.WithTool(bp.color, root, jet ? jetLines : coreLines, jet, (a, g) =>
            {
                Mounted(jet ? "Cabeça do jato" : "Cabeça da broca", jet ? RealGlass.JetHead : RealGlass.CoreHead, a.Hand, g);
                if (jet) Part.Get("Funil da areia", RealGlass.SandHopper).Show(a.Turret, g);
                foreach (int cm in widths)
                {
                    float d = cm / 100f * S;
                    bits.Add(new Bit
                    {
                        cm = cm,
                        crown = Mounted("Coroa de " + cm, k => RealGlass.Crown(k, d), a.Hand, g),
                        nozzle = Mounted("Bico da coroa de " + cm, k => tips[cm] = RealGlass.Nozzle(k, d).tip, a.Hand, g)
                    });
                }
            });
            far = new GameObject("Lado das ventosas").transform;
            far.SetParent(root, false);
            far.localRotation = Quaternion.Euler(0, 180, 0);
            suck = RobotArm.WithTool(bp.color, far, suckLines, false, (a, g) => a.Tool = Mounted("Ventosas", RealGlass.Suction, a.Hand, g));

            var kind = jet ? ConveyorKind.Laminas : Out;
            RealBelt Cell(int x, int z, bool openStart, bool openEnd, ConveyorKind of) => new RealBelt(new[] { (new Vector3(x, 0, z), 0, 0) }, root, openStart, openEnd, false, of);
            entry = Cell(0, -1, false, jet, kind);
            // À saída vem vidro molhado, às vezes em pedaços pequenos: tapete modular, liso e sem folgas onde caiam.
            // Na broca é o tapete da mesa que segue até à saída B, sem emendas.
            if (jet) exitB = Cell(0, 1, true, false, Out);
            else table = new RealBelt(new[] { (Vector3.zero, 0, 0), (Vector3.forward, 0, 0) }, root, false, false, false, Out);
            exitA = Cell(1, 1, false, false, Out);

            Wet();
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.gameObject.layer;
            (tip, hand) = (home, SuckHome);
            Aim();
            Fit(bp.steps.Count > 0 ? bp.steps[0] : null);
        }

        static int Width(ToolStep s) => Mathf.Clamp(Mathf.RoundToInt(s.diameter * 100), Bores[0], Bores[Bores.Length - 1]);

        /// <summary>Uma ponta presa à flange do braço.</summary>
        static Transform Mounted(string name, System.Action<RealSaw.Link> make, Transform hand, Part.Group g)
        {
            var t = Part.Get(name, make).Show(hand, g);
            t.localPosition = Up * -RobotArm.Flange;
            return t;
        }

        /// <summary>As mangueiras só se fazem quando alguém as vê: para uma fotografia têm de estar já prontas.</summary>
        public void Dress() { arm.Dress(); suck.Dress(); }

        /// <summary>Põe no braço a coroa deste passo.</summary>
        void Fit(ToolStep s)
        {
            if (jet || s == null) return;
            int cm = Width(s);
            foreach (var b in bits)
            {
                b.crown.gameObject.SetActive(b.cm == cm);
                b.nozzle.gameObject.SetActive(b.cm == cm);
                if (b.cm != cm) b.water.Set(false);
                else now = b;
            }
        }
        Bit now;

        // ---------- Água ----------

        static Mesh[] jetMeshes, tankMeshes;
        static readonly Dictionary<int, (Mesh stream, Mesh splash, Mesh puddle)> bitMeshes = new Dictionary<int, (Mesh, Mesh, Mesh)>();
        /// <summary>A espessura da chapa que se compra: é com ela que a água por baixo do vidro está feita.</summary>
        const float Usual = 0.08f * S;
        WaterSet water, spots;
        Transform stream, under, mist, puddle, film;
        WaterSet wet;

        void Wet()
        {
            if (jet)
            {
                if (jetMeshes == null || !jetMeshes[0])
                {
                    jetMeshes = new[]
                    {
                        RealWater.Stream(RealGlass.Standoff + Usual + 0.08f, 0.0013f, 0.009f, 0.1f), RealWater.Splash(0.05f, 0.022f, 0.003f, 0.3f), RealWater.Splash(0.035f, 0.035f, 0.002f, 0.7f),
                        RealWater.Haze(0.12f, 0.08f, 0.5f), RealWater.Splash(0.12f, 0, 0.004f, 0.2f, true), RealWater.Haze(0.2f, 0.12f, 0.9f, true), RealWater.Puddle(0.075f, 0.35f, 0.2f)
                    };
                    tankMeshes = new[] { RealWater.Pool(0.93f, 0.93f, 0, 0.6f), RealWater.Wet(0.9f, 0.06f, Vector3.right, 0.15f), RealWater.Wet(0.9f, 0.06f, Vector3.left, 0.65f), RealWater.Pool(1, 1, 0, 0.4f, 0.8f) };
                    foreach (var m in jetMeshes) Kit.Share(m);
                    foreach (var m in tankMeshes) Kit.Share(m);
                }
                var none = Quaternion.identity;
                float glass = -RealGlass.JetLen - RealGlass.Standoff - RobotArm.Flange;
                water = new WaterSet("Água do jato", arm.Hand);
                stream = water.Add(jetMeshes[0], Up * (glass + RealGlass.Standoff), none);
                water.Add(jetMeshes[1], Up * (glass + 0.0005f), none);
                water.Add(jetMeshes[2], Up * (glass + 0.0008f), Quaternion.Euler(0, 40, 0));
                water.Add(jetMeshes[3], Up * glass, none);
                water.Add(jetMeshes[6], Up * (glass + 0.0004f), none);
                under = water.Add(jetMeshes[4], Up * (glass - Usual), none);
                mist = water.Add(jetMeshes[5], Up * (glass - Usual - 0.01f), none);
                water.Finish();
                var tank = new WaterSet("Água do tanque", root);
                tank.Add(tankMeshes[0], new Vector3(0, 0.342f, 0), none);
                tank.Add(tankMeshes[1], new Vector3(-0.4675f, 0.342f, 0), none);
                tank.Add(tankMeshes[2], new Vector3(0.4675f, 0.342f, 0), none);
                tank.Finish(0.015f, true);
                wet = new WaterSet("Vidro molhado", root);
                film = wet.Add(tankMeshes[3], Vector3.zero, none);
                wet.Finish();
                return;
            }
            spots = new WaterSet("Água esbranquiçada", root);
            foreach (var b in bits)
            {
                float d = b.cm / 100f * S;
                Vector3 from = tips[b.cm], way = new Vector3(d / 2 + 0.003f, -RealGlass.CoreLen + 0.004f, 0) - from;
                if (!bitMeshes.TryGetValue(b.cm, out var m) || !m.stream)
                {
                    bitMeshes[b.cm] = m = (RealWater.Stream(way.magnitude, 0.0016f, 0.0026f, 0.35f, 0.9f, 6, 16), RealWater.Splash(0.022f, 0.004f, d / 2 + 0.002f, 0.8f), null);
                    Kit.Share(m.stream);
                    Kit.Share(m.splash);
                }
                b.water = new WaterSet("Água da broca", arm.Hand);
                b.water.Add(m.stream, from - Up * RobotArm.Flange, Quaternion.FromToRotation(Vector3.down, way));
                b.water.Add(m.splash, Up * (-RealGlass.CoreLen + 0.001f - RobotArm.Flange), Quaternion.identity);
                b.water.Finish();
            }
            if (!pool) Kit.Share(pool = RealWater.Puddle(0.07f, 1, 0.5f));
            puddle = spots.Add(pool, Vector3.zero, Quaternion.identity);
            spots.Finish();
        }
        static Mesh pool;

        void Pour(bool on)
        {
            if (jet) { water.Set(on); water.Settle(); wet.Settle(); return; }
            now?.water.Set(on);
            foreach (var b in bits) b.water.Settle();
            spots.Settle();
        }

        // ---------- Os braços ----------

        void Aim()
        {
            arm.Reach(tip + Up * (jet ? RealGlass.JetLen + RealGlass.Standoff : RealGlass.CoreLen), Up);
            // O punho roda ao contrário do braço: a peça que leva fica sempre direita com os tapetes.
            suck.Reach(new Vector3(-hand.x, hand.y + RealGlass.SuckLen, -hand.z), Up);
            suck.Square();
        }

        static bool Go(ref Vector3 at, Vector3 to, float speed, float dt)
        {
            at = Vector3.MoveTowards(at, to, speed * dt);
            return (at - to).sqrMagnitude < 1e-8f;
        }

        /// <summary>Só na Oficina: a peça antes de entrar, ou na mesa com a ponta no sítio deste passo.</summary>
        public void Pose(PartShape shape, ToolStep s)
        {
            Fit(s);
            tip = home;
            if (shape != null && s != null)
            {
                Vector3 c = ToolVisual.Center(shape), p = Processor.ToolPoint(shape, s) * S;
                float top = c.y + shape.size.y * 0.5f * S;
                if (jet)
                {
                    var f = Mill.FrameOf(shape, s);
                    var r = Mill.RouteOf(shape, f, s);
                    if (!r.Empty) p = f.At(r.At(0, out _), 0) * S;
                }
                tip = new Vector3(Mathf.Clamp(p.x, -0.4f, 0.4f), top + 0.03f, Mathf.Clamp(p.z, -0.42f, 0.42f));
            }
            hand = SuckHome;
            Aim();
        }

        // ---------- O trabalho ----------

        public void Receive(PartItem item)
        {
            next = item;
            nextZ = -End;
            Take(item, out nextShift);
            Place(next, nextZ, nextShift);
        }

        void Take(PartItem item, out Vector3 aside)
        {
            item.t.SetParent(root, true);
            item.t.localScale = Vector3.one * S;
            item.t.localRotation = Quaternion.identity;
            aside = root.InverseTransformVector(item.offset);
            item.offset = Vector3.zero;
        }

        /// <summary>Ao entrar, a peça vai para o meio do tapete.</summary>
        static void Place(PartItem item, float z, Vector3 aside) =>
            item.t.localPosition = ToolVisual.Center(item.Shape) + Vector3.forward * z + aside * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-1, -End, z));

        /// <summary>A mesa está livre, e o que lá esteve já vai longe.</summary>
        bool Clear
        {
            get
            {
                if (main != null || toA.Count > 0 || rests.Count > 0 || held != null && grab <= 3) return false;
                foreach (var r in rolling[1]) if (r.t.localPosition.z - r.Shape.size.z * 0.5f * S < 0.42f) return false;
                return true;
            }
        }

        public void Tick(float dt)
        {
            bool ran = false, pour = false;
            along = 0;
            Roll(0, dt);
            Roll(1, dt);
            if (next != null)
            {
                bool go = Clear;
                float was = nextZ;
                nextZ = Mathf.Min(nextZ + dt * Feed, go ? 0 : -1);
                Place(next, nextZ, nextShift);
                if (nextZ > was) { entry.Move(nextZ - was); ran = true; }
                if (go && nextZ > -1)
                {
                    (main, mainZ, shift, next) = (next, nextZ, nextShift, null);
                    stage = 0;
                }
            }
            if (main != null && stage == 0)
            {
                float was = mainZ;
                mainZ = Mathf.Min(0, mainZ + dt * Feed);
                Place(main, mainZ, shift);
                if (!ran && mainZ < -0.3f) entry.Move(mainZ - was);
                along = Mathf.Max(along, mainZ - was);
                if (mainZ >= 0)
                {
                    stage = 1;
                    at = ToolVisual.Center(main.Shape);
                    Skipped = null;
                    Begin(0);
                }
            }
            if (main != null && stage == 1) pour = Work(dt);
            else if (Go(ref tip, home, Travel, dt)) Fit(bp.steps.Count > 0 ? bp.steps[0] : null);
            Fetch(dt);
            // As ventosas já levaram tudo: os restos seguem, quando os de antes tiverem saído.
            if (main == null && toA.Count == 0 && held == null && rests.Count > 0 && rolling[1].Count == 0) 
            {
                if (waste != null && rests.Remove(waste)) { Fx.Scrap(waste, root.TransformVector(Up)); waste = null; }
                rolling[1].AddRange(rests);
                rests.Clear();
            }
            if (along > 0) table?.Move(along);
            Pour(pour);
            Aim();
            // Esperar um bocadinho pela vez de cada peça no tapete é normal. Parada mais tempo, a máquina está presa.
            bool full = false;
            foreach (var l in rolling) foreach (var r in l) full |= r.t.localPosition.z >= Wait - 1e-3f && r != reserved[0] && r != reserved[1];
            stuck = full ? stuck + dt : 0;
            Blocked = stuck > 1.2f;
        }

        void Begin(int i)
        {
            step = i;
            phase = 0;
            while (step < bp.steps.Count)
            {
                var s = bp.steps[step];
                before = main.Shape;
                result = Processor.ApplyCached(before, s);
                if (!result.missed) break;
                Skipped ??= (bp.steps.Count > 1 ? $"No passo {step + 1}, " : "") + Why(s);
                step++;
            }
            if (step >= bp.steps.Count)
            {
                stage = 2;
                // No jato, o que fica na mesa é o resto da chapa: sai depois das peças.
                if (bp.sheet == Offcut.Saida1) toA.Insert(bp.Nests ? toA.Count : 0, main);
                else { rests.Add(main); if (bp.sheet == Offcut.Lixo) waste = main; }
                main = null;
                Processed++;
                return;
            }
            Fit(bp.steps[step]);
            if (!jet) return;
            frame = Mill.FrameOf(before, bp.steps[step]);
            route = Mill.RouteOf(before, frame, bp.steps[step]);
            float thick = before.size.y * S;
            stream.localScale = new Vector3(1, (RealGlass.Standoff + thick + 0.08f) / (RealGlass.Standoff + Usual + 0.08f), 1);
            float under0 = -RealGlass.JetLen - RealGlass.Standoff - RobotArm.Flange - thick;
            (under.localPosition, mist.localPosition) = (Up * under0, Up * (under0 - 0.01f));
        }

        /// <summary>Um bocado do passo. Devolve se há água a correr.</summary>
        bool Work(float dt)
        {
            float top = at.y + before.size.y * 0.5f * S;
            if (jet)
            {
                Vector3 On(float k, out float fly)
                {
                    var p = at + frame.At(route.At(k, out fly), 0) * S;
                    p.y = top + fly * 0.03f;
                    return p;
                }
                switch (phase)
                {
                    case 0: if (Go(ref tip, On(0, out _) + Up * Above, Travel, dt)) phase = 1; return false;
                    case 1:
                        if (!Go(ref tip, On(0, out _), Lift, dt)) return false;
                        (phase, u) = (2, 0);
                        film.localPosition = new Vector3(at.x, top + 0.0005f, at.z);
                        film.localScale = new Vector3(before.size.x * S * 0.98f, 1, before.size.z * S * 0.98f);
                        if (step == 0) wet.Set(true);
                        Line();
                        return true;
                    case 2:
                        u += dt * Cut / Mathf.Max(0.02f, route.Length * S);
                        tip = On(u, out float up);
                        if (up > 0.02f) cut = null; else { if (!cut) Line(); Mark(top); }
                        if (u < 1) return up < 0.02f;
                        phase = 3;
                        Split();
                        return false;
                    default:
                        if (Go(ref tip, new Vector3(tip.x, top + Above, tip.z), Lift, dt)) Begin(step + 1);
                        return false;
                }
            }
            Vector3 hole = at + Processor.ToolPoint(before, bp.steps[step]) * S;
            hole.y = top;
            if (phase > 0) now.crown.Rotate(0, -1800 * dt, 0, Space.Self);
            switch (phase)
            {
                case 0: if (Go(ref tip, hole + Up * Above, Travel, dt)) phase = 1; return false;
                case 1:
                    if (!Go(ref tip, hole + Up * 0.002f, Lift * 0.6f, dt)) return true;
                    phase = 2;
                    puddle.localPosition = hole + Up * 0.0005f;
                    spots.Set(true);
                    return true;
                case 2:
                    float thick = before.size.y * S, deep = Mathf.Clamp01((top - tip.y) / thick), wide = (now.cm / 200f * S + 0.045f) / 0.07f;
                    puddle.localScale = new Vector3(wide, 1, wide) * (0.4f + deep * 0.6f);
                    if (!Go(ref tip, hole - Up * (thick + 0.002f), Sink, dt)) return true;
                    phase = 3;
                    Split();
                    return true;
                default:
                    if (Go(ref tip, hole + Up * Above, Lift, dt)) { spots.Set(false); Begin(step + 1); }
                    return true;
            }
        }

        /// <summary>O corte acabou: aparecem as duas peças, cada uma no seu sítio.</summary>
        void Split()
        {
            foreach (var l in lines) if (l) Object.Destroy(l.gameObject);
            lines.Clear();
            cut = null;
            if (jet) wet.Set(false);
            var c = at;
            main.SetShape(result.main);
            at = c + result.mainCenter * S;
            main.t.localPosition = at;
            if (result.offcut == null) return;
            var off = new PartItem(result.offcut, root) { share = main.share * result.offcut.volume / Mathf.Max(1e-6f, result.main.volume) };
            off.t.localPosition = c + result.offcutCenter * S;
            switch (bp.steps[step].offcut)
            {
                case Offcut.Lixo: Fx.Scrap(off, root.TransformVector(Up)); break;
                case Offcut.Saida1: toA.Add(off); break;
                default: rests.Add(off); break;
            }
        }

        readonly List<LineRenderer> lines = new List<LineRenderer>();
        LineRenderer cut;
        static Material kerf;

        /// <summary>O risco que o jato deixa no vidro.</summary>
        void Line()
        {
            if (!kerf) kerf = Mats.Copy("RealPaintWhite");
            var go = new GameObject("Corte") { layer = root.gameObject.layer };
            go.transform.SetParent(root, false);
            cut = go.AddComponent<LineRenderer>();
            (cut.useWorldSpace, cut.startWidth, cut.endWidth, cut.sharedMaterial, cut.numCapVertices, cut.alignment) = (false, 0.004f, 0.004f, kerf, 2, LineAlignment.View);
            cut.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cut.positionCount = 0;
            lines.Add(cut);
        }

        void Mark(float top)
        {
            var p = new Vector3(tip.x, top + 0.0008f, tip.z);
            if (cut.positionCount > 0 && (cut.GetPosition(cut.positionCount - 1) - p).sqrMagnitude < 0.004f * 0.004f) return;
            cut.positionCount++;
            cut.SetPosition(cut.positionCount - 1, p);
        }

        // ---------- As ventosas ----------

        /// <summary>Vai buscar uma peça de cada vez à mesa e pousa-a na saída A, quando a de antes já saiu.</summary>
        void Fetch(float dt)
        {
            // Enquanto o outro braço corta, as ventosas esperam ao lado.
            if (held == null && (toA.Count == 0 || main != null)) { grab = 0; Go(ref hand, SuckHome, Carry, dt); return; }
            var part = held ?? toA[0];
            Vector3 up = Up * (part.HalfHeight * 2 + Hover), from = held == null ? part.t.localPosition + Up * part.HalfHeight : heldAt, to = Drop + Up * (T + part.HalfHeight * 2);
            switch (grab)
            {
                case 0:
                    // Só desce quando a ponta do outro braço já saiu de cima da mesa.
                    if (Go(ref hand, from + up, Carry, dt) && (tip - home).sqrMagnitude < 0.05f) grab = 1;
                    break;
                case 1: if (Go(ref hand, from, Dip, dt)) (grab, hold) = (2, 0); break;
                case 2:
                    if ((hold += dt) < Grip) break;
                    (held, heldAt, grab) = (part, from, 3);
                    toA.RemoveAt(0);
                    break;
                case 3: if (Go(ref hand, from + up, Dip, dt)) grab = 4; break;
                case 4: if (Go(ref hand, to + up, Carry, dt) && rolling[0].Count == 0) grab = 5; break;
                case 5: if (Go(ref hand, to, Dip, dt)) (grab, hold) = (6, 0); break;
                case 6:
                    if ((hold += dt) < Leave) break;
                    held.t.localPosition = to - Up * held.HalfHeight;
                    rolling[0].Add(held);
                    held = null;
                    // Sobe a direito antes de ir buscar outra: o caminho começa sempre por cima.
                    grab = 0;
                    hand += Up * 0.001f;
                    return;
            }
            if (held != null) held.t.localPosition = hand - Up * held.HalfHeight;
        }

        // ---------- As saídas ----------

        /// <summary>Os que têm lugar no tapete a seguir andam. Um que espera segura os que vêm atrás.</summary>
        void Roll(int slot, float dt)
        {
            var l = rolling[slot];
            if (l.Count == 0) return;
            l.Sort((a, b) => b.t.localPosition.z.CompareTo(a.t.localPosition.z));
            bool held = false, any = false;
            for (int i = 0; i < l.Count; i++)
            {
                var item = l[i];
                var p = item.t.localPosition;
                float z = p.z + dt * Feed;
                if (item != reserved[slot])
                {
                    if (held) continue;
                    if (z >= Wait)
                    {
                        if (reserved[slot] == null && host.TryReserveOut(slot, item)) reserved[slot] = item;
                        else { held = true; z = Mathf.Max(p.z, Wait); }
                    }
                }
                any |= z > p.z;
                p.z = z;
                item.t.localPosition = p;
                if (z < End) continue;
                reserved[slot] = null;
                l.RemoveAt(i--);
                item.offset = root.TransformVector(p - new Vector3(slot == 0 ? 1 : 0, ToolVisual.Center(item.Shape).y, End));
                host.PushOut(slot, item);
            }
            if (!any) return;
            if (slot == 0) exitA.Move(dt * Feed);
            else { exitB?.Move(dt * Feed); along = Mathf.Max(along, dt * Feed); }
        }

        // ---------- Gravar ----------

        /// <summary>A que está na mesa vai no fim: se já acabou o último passo, junta-se logo às que esperam pelas ventosas.</summary>
        void IWorkCell.Pack(List<Moving> to)
        {
            Vector3 At(PartItem i) => i.t.localPosition;
            if (next != null) to.Add(new Moving { item = next, x = nextZ });
            foreach (var i in toA) to.Add(new Moving { item = i, spot = 2, at = At(i) });
            if (held != null) to.Add(new Moving { item = held, spot = 3, at = hand });
            foreach (var i in rests) to.Add(new Moving { item = i, spot = 4, b = i == waste ? 1 : 0, at = At(i) });
            for (int s = 0; s < 2; s++) foreach (var i in rolling[s]) to.Add(new Moving { item = i, spot = 5, a = s, b = i == reserved[s] ? 1 : 0, at = At(i) });
            if (main != null) to.Add(new Moving { item = main, spot = 1, a = stage == 0 ? -1 : phase >= 3 ? step + 1 : step, x = mainZ, at = at });
        }

        void IWorkCell.Unpack(Moving f)
        {
            var item = f.item;
            Take(item, out _);
            item.t.localPosition = f.at;
            switch (f.spot)
            {
                case 0: (next, nextZ, nextShift) = (item, f.x, Vector3.zero); Place(item, nextZ, nextShift); break;
                case 1:
                    (main, mainZ, shift) = (item, f.x, Vector3.zero);
                    if (f.a < 0) { stage = 0; Place(item, mainZ, shift); break; }
                    (stage, at) = (1, f.at);
                    Begin(f.a);
                    break;
                case 2: toA.Add(item); break;
                // As ventosas voltam a levá-la para a saída a partir de onde iam.
                case 3: (held, hand, heldAt, grab) = (item, f.at, f.at, 4); item.t.localPosition = hand - Up * item.HalfHeight; break;
                case 4: rests.Add(item); if (f.b == 1) waste = item; break;
                default: rolling[f.a & 1].Add(item); if (f.b == 1) reserved[f.a & 1] = item; break;
            }
            Aim();
        }

        void IWorkCell.Rejoin(System.Func<int, PartItem, bool> hold)
        {
            for (int s = 0; s < 2; s++) if (reserved[s] != null && !hold(s, reserved[s])) reserved[s] = null;
        }

        public void Destroy()
        {
            next?.Destroy();
            main?.Destroy();
            held?.Destroy();
            foreach (var l in new[] { toA, rests, rolling[0], rolling[1] }) { foreach (var i in l) i.Destroy(); l.Clear(); }
            foreach (var b in new[] { entry, table, exitA, exitB }) b?.Destroy();
        }
    }
}
