using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O vidro numa linha, na zona de testes: duas máquinas de 3 × 3 células lado a lado, cada uma com a linha a andar para +Z.
    /// <list type="bullet">
    /// <item>A chapa entra por um tapete de rolos e para na célula do meio. O braço da esquerda (x = -1) trabalha-a.</item>
    /// <item>O braço da direita (x = 1), com ventosas, leva as peças feitas para a saída A (o tapete em x = 1, z = 1).</item>
    /// <item>O que sobra segue em frente para a saída B (o tapete em x = 0, z = 1).</item>
    /// </list>
    /// No jato de água a chapa fica em cima da grelha do tanque e sai com os dois buracos das peças: uma com um lado inclinado
    /// e um disco. Na broca de diamante a chapa fica num tapete de borracha: a chapa furada é a peça, e os miolos dos furos
    /// seguem no tapete para a saída B. A bomba da água fica na célula ao lado do braço que trabalha (x = -1, z = 1).
    /// </summary>
    public sealed class GlassBench
    {
        public enum View { Geral, Jato, Cabeça, Ventosa, Broca, Coroa }
        public static Vector3 Spot = new Vector3(3.7f, 0, -26f);
        /// <summary>O meio de cada máquina: a célula da mesa.</summary>
        public static readonly Vector3 JetAt = new Vector3(-1.7f, 0, 0), CoreAt = new Vector3(1.7f, 0, 0);
        public static readonly float[] Bores = { 0.02f, 0.04f, 0.06f, 0.08f, 0.1f };
        const float T = BeltPath.Top;
        /// <summary>Cima do vidro em cada mesa, e grossura do da broca.</summary>
        public const float JetTop = T + RealGlass.Sheet, CoreSheet = 0.012f, CoreTop = T + CoreSheet;
        /// <summary>Velocidades: a cortar, a andar no ar, a descer a broca, a subi-la, a dos tapetes e a do braço das ventosas.</summary>
        public const float Cut = 0.07f, Travel = 0.3f, Feed = 0.004f, Lift = 0.05f, Above = 0.05f, Belt = 0.3f, Carry = 0.45f;
        /// <summary>Onde as ventosas largam a peça na saída A.</summary>
        static readonly Vector3 DropA = new Vector3(1, 0, 0.8f);
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        public readonly Transform t, jet, core;
        public readonly RealReach jetArm, coreArm, jetSuck, coreSuck;
        public readonly List<Transform> solid = new List<Transform>();
        public readonly Dictionary<string, Transform> things = new Dictionary<string, Transform>();
        readonly CameraRig rig;
        readonly Action changed;
        readonly Light lamp;
        readonly WaterSet jetWater, tank;
        WaterSet coreWater, wetSpot, film;
        readonly Material kerf, glass;
        readonly Hose feed;
        readonly RealBelt jetIn, jetB, jetA, coreLine, coreA;
        Transform crown, puddle, nozzle;
        VisualElement panel;
        Label info;
        readonly List<Button> views = new List<Button>(), bores = new List<Button>();

        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        float near;
        bool turning;

        public bool On { get; private set; }
        public View Now { get; private set; }
        public int Triangles { get; private set; }
        public float Bore { get; private set; } = 0.06f;
        /// <summary>O pior que os braços fizeram: o que faltou para chegar, e se algum ficou preso.</summary>
        public float WorstShort { get; private set; }
        public bool EverBlocked { get; private set; }
        /// <summary>A menor folga entre o bico do jato e o vidro, a cortar. Tem de ficar acima de zero.</summary>
        public float LeastGap { get; private set; } = 1;
        /// <summary>O mais fundo que a borda da broca chegou, abaixo do cima do vidro.</summary>
        public float Deepest { get; private set; }
        public int Cuts { get; private set; }
        public int Holes { get; private set; }
        /// <summary>Peças que chegaram ao fim da saída A, e restos ao fim da saída B.</summary>
        public int OutA { get; private set; }
        public int OutB { get; private set; }
        public bool Jetting => jetWater.On;
        public bool Watering => coreWater.On;
        public bool Drilling => cs == 1 && cp == 2;
        public bool Carrying => jetCarried != null || coreCarried != null;
        public string State { get; private set; } = "";

        // ---------- A chapa do jato e as duas peças ----------

        /// <summary>Metade da largura e do comprimento da chapa do jato, e da da broca.</summary>
        const float SheetX = 0.35f, SheetZ = 0.4f, PlateX = 0.28f, PlateZ = 0.3f, Slit = 0.0008f;
        static readonly Vector2[] Wedge = { new Vector2(-0.28f, -0.32f), new Vector2(0.02f, -0.32f), new Vector2(0.02f, -0.06f), new Vector2(-0.28f, -0.14f) };
        static readonly Vector2 DiscC = new Vector2(0.11f, 0.16f);
        const float DiscR = 0.13f, WedgeSlit = -0.22f;

        static Vector2[] Disc(int n = 64)
        {
            var o = new Vector2[n];
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; o[i] = DiscC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * DiscR; }
            return o;
        }

        /// <summary>O que fica da chapa depois de cortada: os dois buracos ligados à borda pelo rasgo de entrada do jato.</summary>
        static Vector2[] Skeleton()
        {
            var o = new List<Vector2> { new Vector2(-SheetX, -SheetZ), new Vector2(SheetX, -SheetZ), new Vector2(SheetX, DiscC.y - Slit) };
            float d = Slit / DiscR;
            for (int i = 0; i <= 64; i++)
            {
                float a = -d - i * (Mathf.PI * 2 - 2 * d) / 64;
                o.Add(DiscC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * DiscR);
            }
            o.AddRange(new[] { new Vector2(SheetX, DiscC.y + Slit), new Vector2(SheetX, SheetZ), new Vector2(-SheetX, SheetZ), new Vector2(-SheetX, WedgeSlit + Slit), new Vector2(-0.28f, WedgeSlit + Slit) });
            o.AddRange(new[] { Wedge[3], Wedge[2], Wedge[1], Wedge[0] });
            o.AddRange(new[] { new Vector2(-0.28f, WedgeSlit - Slit), new Vector2(-SheetX, WedgeSlit - Slit) });
            return o.ToArray();
        }

        /// <summary>Os dois cortes: o rasgo de entrada da borda e a volta à peça, até voltar ao rasgo.</summary>
        static readonly (string name, Vector2[] path)[] Paths = MakePaths();
        static (string, Vector2[])[] MakePaths()
        {
            var wedge = new List<Vector2> { new Vector2(-SheetX - 0.01f, WedgeSlit), new Vector2(-0.28f, WedgeSlit), Wedge[3], Wedge[2], Wedge[1], Wedge[0], new Vector2(-0.28f, WedgeSlit) };
            var disc = new List<Vector2> { new Vector2(SheetX + 0.01f, DiscC.y) };
            for (int i = 0; i <= 64; i++) { float a = -i * Mathf.PI * 2 / 64; disc.Add(DiscC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * DiscR); }
            return new (string, Vector2[])[] { ("a direito e inclinado", wedge.ToArray()), ("em curva", disc.ToArray()) };
        }

        Transform Make(string name, Action<Link> build, Transform parent, Vector3 at, bool hard = true)
        {
            var k = new Link(name, parent);
            build(k);
            Triangles += k.Show();
            k.t.localPosition = at;
            things[name] = k.t;
            if (hard) solid.Add(k.t);
            return k.t;
        }

        static RealReach Arm(string name, Transform cell, Vector3 at, float yaw, Action<Link> tool, float reach, RealReach.Lines lines)
        {
            var a = new RealReach(name, cell, RealReach.Kind.Normal, tool, reach, lines);
            a.t.localPosition = at;
            a.t.localRotation = Quaternion.Euler(0, yaw, 0);
            return a;
        }

        static RealBelt Line(Transform cell, ConveyorKind kind, int x, int z0, int z1, bool openStart, bool openEnd)
        {
            // Cada célula a andar para +Z (direção 0); assim também serve um tapete de uma só célula.
            var steps = new List<(Vector3, int, int)>();
            for (int z = z0; z <= z1; z++) steps.Add((new Vector3(x, 0, z), 0, 0));
            return new RealBelt(steps, cell, openStart, openEnd, false, kind);
        }

        public GlassBench(Transform stage, CameraRig rig, Action changed)
        {
            (this.rig, this.changed) = (rig, changed);
            t = new GameObject("Vidro com o braço").transform;
            t.SetParent(stage, false);
            t.localPosition = Spot;
            jet = new GameObject("Jato de água").transform;
            jet.SetParent(t, false);
            jet.localPosition = JetAt;
            core = new GameObject("Broca de diamante").transform;
            core.SetParent(t, false);
            core.localPosition = CoreAt;
            kerf = Mats.Copy("RealPaintWhite");
            glass = Mats.Sample("Glass");
            var vac = new RealReach.Lines { main = "RealHose", air = "RealBlack", airEnd = new[] { new Vector3(-0.07f, 0.02f, 0.05f), new Vector3(-0.07f, -0.035f, 0.04f), new Vector3(-0.058f, -0.055f, 0.03f), RealGlass.VacIn } };

            // ---------- Jato ----------
            Make("Tanque do jato", RealGlass.Tank, jet, Vector3.zero);
            Make("Bomba do jato", k => { RealGlass.Pump(k); RealGlass.Riser(k, "RealInox"); }, jet, Vector3.zero);
            jetIn = Line(jet, ConveyorKind.Rolos, 0, -1, -1, false, true);
            jetB = Line(jet, ConveyorKind.Rolos, 0, 1, 1, true, false);
            jetA = Line(jet, ConveyorKind.Rolos, 1, 1, 1, false, false);
            foreach (var b in new[] { jetIn, jetB, jetA }) Triangles += b.Triangles;
            // Linha de alta pressão de inox até ao bloco da flange; tubo de ar preto até ao cilindro da válvula.
            jetArm = Arm("Braço do jato", jet, new Vector3(-1, 0, 0), 90, RealGlass.JetHead, RealGlass.JetLen + RealGlass.Standoff, new RealReach.Lines
            {
                main = "RealInox", mainR = 0.009f, ribs = false, air = "RealBlack",
                airEnd = new[] { new Vector3(-0.065f, 0.03f, 0.04f), new Vector3(-0.062f, -0.015f, 0.012f), new Vector3(-0.052f, -0.034f, 0), RealGlass.AirIn },
            });
            Triangles += jetArm.Triangles;
            solid.Add(jetArm.t);
            // O funil da areia na torre, e a mangueira cinzenta que desce pelo braço até à entrada de lado da cabeça.
            var hop = new Link("Funil da areia", jetArm.turret);
            RealGlass.SandHopper(hop);
            Triangles += hop.Show();
            feed = new Hose("Mangueira da areia", jetArm.turret, Mats.Sample("RealCabinet"), 0.0065f, 2.6f, false);
            Triangles += feed.Triangles;
            jetSuck = Arm("Ventosas do jato", jet, new Vector3(1, 0, 0), -90, RealGlass.Suction, RealGlass.SuckLen, vac);
            Triangles += jetSuck.Triangles;
            solid.Add(jetSuck.t);
            jetWater = new WaterSet("Água do jato", jetArm.tool);
            FillJet(jetWater);
            jetWater.Finish();
            tank = new WaterSet("Água do tanque", jet);
            tank.Add(RealWater.Pool(0.93f, 0.93f, 0, 0.6f), new Vector3(0, 0.342f, 0), Quaternion.identity);
            tank.Add(RealWater.Wet(0.9f, 0.06f, Vector3.right, 0.15f), new Vector3(-0.4675f, 0.342f, 0), Quaternion.identity);
            tank.Add(RealWater.Wet(0.9f, 0.06f, Vector3.left, 0.65f), new Vector3(0.4675f, 0.342f, 0), Quaternion.identity);
            tank.Finish(0.015f, true);
            NewSheet();

            // ---------- Broca ----------
            Make("Depósito da broca", k => { RealGlass.Reservoir(k); RealGlass.Riser(k, "RealAir"); }, core, Vector3.zero);
            coreLine = Line(core, ConveyorKind.Borracha, 0, -1, 1, false, false);
            coreA = Line(core, ConveyorKind.Rolos, 1, 1, 1, false, false);
            foreach (var b in new[] { coreLine, coreA }) Triangles += b.Triangles;
            // Cabo preto até à caixa de ligações da flange; tubo azul da água até à torneira da junta rotativa.
            coreArm = Arm("Braço da broca", core, new Vector3(-1, 0, 0), 90, RealGlass.CoreHead, RealGlass.CoreLen, new RealReach.Lines
            {
                airEnd = new[] { new Vector3(0.075f, 0.02f, 0.06f), new Vector3(0.08f, -0.07f, 0.04f), new Vector3(0.07f, -0.125f, 0.015f), new Vector3(0.052f, -0.138f, 0), RealGlass.WaterIn },
            });
            Triangles += coreArm.Triangles;
            solid.Add(coreArm.t);
            coreSuck = Arm("Ventosas da broca", core, new Vector3(1, 0, 0), -90, RealGlass.Suction, RealGlass.SuckLen, vac);
            Triangles += coreSuck.Triangles;
            solid.Add(coreSuck.t);
            Fit(Bore);

            lamp = new GameObject("Luz do vidro").AddComponent<Light>();
            lamp.transform.SetParent(rig.cam.transform, false);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.shadows) = (LightType.Spot, 62, 20, LightShadows.None);
            lamp.color = new Color(1, 0.97f, 0.92f);
            lamp.enabled = false;
            Park();
        }

        static Mesh[] jetMeshes;
        /// <summary>Os bocados de água do jato, no espaço da flange: a ponta do bico fica em y = -JetLen.</summary>
        internal static void FillJet(WaterSet water)
        {
            float gl = -(RealGlass.JetLen + RealGlass.Standoff);
            // As mesmas malhas para todas as máquinas.
            jetMeshes ??= new[]
            {
                RealWater.Stream(RealGlass.Standoff + RealGlass.Sheet + 0.11f, 0.0013f, 0.009f, 0.1f), RealWater.Splash(0.05f, 0.022f, 0.003f, 0.3f), RealWater.Splash(0.035f, 0.035f, 0.002f, 0.7f),
                RealWater.Haze(0.12f, 0.08f, 0.5f), RealWater.Splash(0.12f, 0, 0.004f, 0.2f, true), RealWater.Haze(0.2f, 0.16f, 0.9f, true), RealWater.Puddle(0.075f, 0.35f, 0.2f),
            };
            water.Add(jetMeshes[0], Y * -RealGlass.JetLen, Quaternion.identity);
            water.Add(jetMeshes[1], Y * (gl + 0.0005f), Quaternion.identity);
            water.Add(jetMeshes[2], Y * (gl + 0.0008f), Quaternion.Euler(0, 40, 0));
            water.Add(jetMeshes[3], Y * gl, Quaternion.identity);
            water.Add(jetMeshes[4], Y * (gl - RealGlass.Sheet), Quaternion.identity);
            water.Add(jetMeshes[5], Y * (gl - RealGlass.Sheet - 0.01f), Quaternion.identity);
            // À volta do bico, água com areia a correr no cima do vidro.
            water.Add(jetMeshes[6], Y * (gl + 0.0004f), Quaternion.identity);
        }

        // ---------- As chapas ----------

        Transform sheet;
        readonly Transform[] pieces = new Transform[2];
        readonly List<LineRenderer> cuts = new List<LineRenderer>();
        Transform plate;
        readonly List<Transform> cores = new List<Transform>();
        /// <summary>Peças a andar na saída A, de cada máquina.</summary>
        readonly List<Transform> onA = new List<Transform>();

        /// <summary>Chapa nova do jato, à entrada: o que vai sobrar e as duas peças, ainda juntas.</summary>
        void NewSheet()
        {
            if (sheet) UnityEngine.Object.Destroy(sheet.gameObject);
            cuts.Clear();
            sheet = new GameObject("Chapa de vidro").transform;
            sheet.SetParent(jet, false);
            sheet.localPosition = new Vector3(0, T, -1);
            Slab.Show("Resto da chapa", sheet, Skeleton(), RealGlass.Sheet, glass);
            pieces[0] = Slab.Show("Peça inclinada", sheet, Wedge, RealGlass.Sheet, glass);
            pieces[1] = Slab.Show("Disco", sheet, Disc(), RealGlass.Sheet, glass);
            film = new WaterSet("Vidro molhado", sheet);
            film.Add(RealWater.Pool(0.68f, 0.78f, 0, 0.4f, 0.8f), Y * (RealGlass.Sheet + 0.0005f), Quaternion.identity);
            film.Finish();
        }

        /// <summary>Chapa nova da broca, à entrada, e os miolos da anterior desaparecem.</summary>
        void NewPlate()
        {
            if (plate && plate.parent == core && !onA.Contains(plate)) UnityEngine.Object.Destroy(plate.gameObject);
            foreach (var c in cores) if (c) UnityEngine.Object.Destroy(c.gameObject);
            cores.Clear();
            plate = new GameObject("Chapa da broca").transform;
            plate.SetParent(core, false);
            plate.localPosition = new Vector3(0, T, -1);
            Slab.Show("Vidro", plate, new[] { new Vector2(-PlateX, -PlateZ), new Vector2(PlateX, -PlateZ), new Vector2(PlateX, PlateZ), new Vector2(-PlateX, PlateZ) }, CoreSheet, glass);
        }

        /// <summary>Troca a coroa, o bico e a água para outro diâmetro, e recomeça a broca com uma chapa nova.</summary>
        public void Fit(float d)
        {
            Bore = d;
            if (crown) UnityEngine.Object.Destroy(crown.gameObject);
            if (nozzle) UnityEngine.Object.Destroy(nozzle.gameObject);
            if (coreWater != null) UnityEngine.Object.Destroy(coreWater.t.gameObject);
            if (wetSpot != null) UnityEngine.Object.Destroy(wetSpot.t.gameObject);
            crown = Make("Coroa", k => RealGlass.Crown(k, d), coreArm.tool, Vector3.zero, false);
            Vector3 tip = default;
            nozzle = Make("Bico articulado", k => tip = RealGlass.Nozzle(k, d).tip, coreArm.tool, Vector3.zero, false);
            // O fio de água do bico à borda da coroa, o que escorre à volta dela, e o charco esbranquiçado no vidro.
            coreWater = new WaterSet("Água da broca", coreArm.tool);
            Vector3 to = new Vector3(d / 2 + 0.003f, -RealGlass.CoreLen + 0.004f, 0), dir = to - tip;
            coreWater.Add(RealWater.Stream(dir.magnitude, 0.0016f, 0.0026f, 0.35f, 0.9f, 6, 16), tip, Quaternion.FromToRotation(Vector3.down, dir));
            coreWater.Add(RealWater.Splash(0.022f, 0.004f, d / 2 + 0.002f, 0.8f), Y * (-RealGlass.CoreLen + 0.001f), Quaternion.identity);
            coreWater.Finish();
            wetSpot = new WaterSet("Água esbranquiçada", core);
            puddle = wetSpot.Add(RealWater.Puddle(d / 2 + 0.045f, 1, 0.5f), Vector3.zero, Quaternion.identity);
            wetSpot.Finish();
            for (int i = 0; i < bores.Count; i++) bores[i].EnableInClassList("on", Mathf.Approximately(Bores[i], d));
            if (coreCarried != null && coreCarried == plate) Release(core, ref coreCarried);
            if (cs != 0 || plate == null) NewPlate();
            (cs, cp, step, csp) = (0, 0, 0, 0);
        }

        /// <summary>Os quatro furos na chapa, no espaço dela.</summary>
        public Vector2[] Spots()
        {
            float sp = Mathf.Max(Bore + 0.1f, 0.2f) / 2;
            return new[] { new Vector2(-sp, -sp), new Vector2(sp, -sp), new Vector2(sp, sp), new Vector2(-sp, sp) };
        }

        public void Show(bool on) => t.gameObject.SetActive(on);

        // ---------- Os braços ----------

        Vector3 jetTip, coreTip, jetHand, coreHand;
        static readonly Vector3 JetHome = new Vector3(-0.3f, JetTop + 0.15f, -0.2f), CoreHome = new Vector3(-0.25f, CoreTop + 0.15f, -0.2f), SuckHome = new Vector3(0.45f, T + 0.35f, 0);

        void Park()
        {
            (jetTip, coreTip, jetHand, coreHand) = (JetHome, CoreHome, SuckHome, SuckHome);
            Aim(jetArm, jet, jetTip);
            Aim(coreArm, core, coreTip);
            Aim(jetSuck, jet, jetHand);
            Aim(coreSuck, core, coreHand);
        }

        void Aim(RealReach arm, Transform cell, Vector3 p)
        {
            arm.Aim(arm.t.InverseTransformPoint(cell.TransformPoint(p)));
            WorstShort = Mathf.Max(WorstShort, arm.Short);
            EverBlocked |= arm.Blocked;
            if (arm == jetArm) Sand();
        }

        /// <summary>A mangueira da areia: do funil da torre, pelo braço e pelo antebraço, à entrada de lado da cabeça.</summary>
        void Sand()
        {
            var a = jetArm;
            Vector3 o = RealGlass.SandOut, s = RealGlass.SandIn;
            feed.Set(o, o + new Vector3(0.03f, 0.12f, -0.06f), new Vector3(-0.13f, 0.78f, -0.17f), a.OnUpper(new Vector3(-0.085f, 0.19f, -0.13f)), a.OnUpper(new Vector3(-0.085f, 0.5f, -0.135f)),
                a.OnUpper(new Vector3(-0.08f, 0.69f, -0.16f)), a.OnFore(new Vector3(-0.075f, 0.1f, -0.155f)), a.OnFore(new Vector3(-0.07f, 0.31f, -0.13f)), a.OnFore(new Vector3(-0.07f, 0.56f, -0.12f)),
                a.OnTool(s + new Vector3(0, 0.16f, 0.06f)), a.OnTool(s + new Vector3(0, 0.05f, 0.035f)), a.OnTool(s + new Vector3(0, 0.015f, 0.009f)), a.OnTool(s));
        }

        /// <summary>Anda de a até b à velocidade dada; devolve true quando chegou.</summary>
        static bool Go(ref Vector3 at, Vector3 to, float speed, float dt)
        {
            at = Vector3.MoveTowards(at, to, speed * dt);
            return (at - to).sqrMagnitude < 1e-8f;
        }

        // ---------- As ventosas ----------

        Transform jetCarried, coreCarried;
        int jsp, csp;
        float jhold, chold;

        /// <summary>
        /// Leva uma peça da mesa para a saída A: por cima dela, desce, agarra, sobe, vai por cima da saída, desce, larga e sobe.
        /// Devolve true quando acabou.
        /// </summary>
        bool Pick(RealReach arm, Transform cell, ref Vector3 hand, ref int sp, ref float hold, ref Transform carried, Transform part, Vector3 at, float top, float dt)
        {
            Vector3 up = Y * 0.15f, drop = DropA + Y * top;
            switch (sp)
            {
                case 0: if (Go(ref hand, at + Y * top + up, Carry, dt)) sp = 1; break;
                case 1: if (Go(ref hand, at + Y * top, Carry * 0.3f, dt)) { sp = 2; hold = 0; } break;
                case 2:
                    hold += dt;
                    if (hold > 0.35f) { carried = part; part.SetParent(arm.tool, true); sp = 3; }
                    break;
                case 3: if (Go(ref hand, at + Y * top + up, Carry * 0.4f, dt)) sp = 4; break;
                case 4: if (Go(ref hand, drop + up, Carry, dt)) sp = 5; break;
                case 5: if (Go(ref hand, drop, Carry * 0.3f, dt)) { sp = 6; hold = 0; } break;
                case 6:
                    hold += dt;
                    if (hold > 0.25f) { Release(cell, ref carried); sp = 7; }
                    break;
                case 7: if (Go(ref hand, drop + up, Carry * 0.4f, dt)) { sp = 0; return true; } break;
            }
            return false;
        }

        /// <summary>Larga a peça na saída A, deitada em cima dos rolos, e ela começa a andar.</summary>
        void Release(Transform cell, ref Transform carried)
        {
            if (carried == null) return;
            carried.SetParent(cell, true);
            carried.localRotation = Quaternion.Euler(0, carried.localEulerAngles.y, 0);
            // A peça fica com o meio onde as ventosas a largaram; a chapa da broca tem a origem no meio, as do jato no da chapa.
            var p = carried.localPosition;
            carried.localPosition = new Vector3(p.x, T, p.z);
            onA.Add(carried);
            carried = null;
        }

        /// <summary>As peças na saída A andam até ao fim e desaparecem.</summary>
        void RunA(float dt)
        {
            bool jetMoved = false, coreMoved = false;
            for (int i = onA.Count - 1; i >= 0; i--)
            {
                var p = onA[i];
                if (!p) { onA.RemoveAt(i); continue; }
                p.localPosition += Z * Belt * dt;
                if (p.parent == jet) jetMoved = true; else coreMoved = true;
                if (Mathf.Max(Around(p).min.z - p.parent.position.z, p.localPosition.z) > 1.5f || p.localPosition.z > 2.2f)
                {
                    p.gameObject.SetActive(false);
                    onA.RemoveAt(i);
                    OutA++;
                    if (p.parent == core) UnityEngine.Object.Destroy(p.gameObject);
                }
            }
            if (jetMoved) jetA.Move(Belt * dt);
            if (coreMoved) coreA.Move(Belt * dt);
        }

        static Bounds Around(Transform t)
        {
            var b = new Bounds(t.position, Vector3.zero);
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) b.Encapsulate(r.bounds);
            return b;
        }

        // ---------- O trabalho ----------

        public void Run(float dt)
        {
            RunJet(dt);
            RunCore(dt);
            RunA(dt);
            State = $"Jato: {jetState}  ·  Broca: {coreState}";
            if (info != null) info.text = State;
        }

        int js, cut, phase, point;
        string jetState = "", coreState = "";

        void RunJet(float dt)
        {
            bool cutting = false;
            switch (js)
            {
                case 0: // A chapa entra pelo tapete até ao meio.
                    jetState = "a chapa entra";
                    {
                        var p = sheet.localPosition;
                        float z = Mathf.MoveTowards(p.z, 0, Belt * dt);
                        jetIn.Move(z - p.z);
                        sheet.localPosition = new Vector3(0, T, z);
                        if (z >= 0) { js = 1; cut = 0; phase = 0; }
                    }
                    Go(ref jetTip, JetHome, Travel, dt);
                    break;
                case 1: // Corta as duas peças.
                    cutting = CutStep(dt);
                    break;
                case 2: // As ventosas levam as duas peças para a saída A, uma de cada vez.
                    jetState = "as ventosas levam as peças para a saída A";
                    Go(ref jetTip, JetHome, Travel, dt);
                    {
                        var part = pieces[cut];
                        Vector3 at = cut == 0 ? Centre(Wedge) : new Vector3(DiscC.x, 0, DiscC.y);
                        if (Pick(jetSuck, jet, ref jetHand, ref jsp, ref jhold, ref jetCarried, part, at, JetTop, dt)) { cut++; if (cut >= pieces.Length) js = 3; }
                    }
                    break;
                case 3: // O resto da chapa segue para a saída B.
                    jetState = "o resto segue para a saída B";
                    Go(ref jetHand, SuckHome, Carry, dt);
                    {
                        var p = sheet.localPosition;
                        sheet.localPosition = p + Z * Belt * dt;
                        jetB.Move(Belt * dt);
                        if (p.z > 1.45f) { OutB++; NewSheet(); js = 0; }
                    }
                    break;
            }
            jetWater.Set(cutting);
            film.Set(js == 1 && (cut > 0 || phase >= 2) || js == 2);
            jetWater.Settle();
            film.Settle();
            Aim(jetArm, jet, jetTip);
            Aim(jetSuck, jet, jetHand);
            if (cutting)
            {
                float gap = jetArm.Tip.y + RealGlass.Standoff - jet.TransformPoint(Vector3.up * JetTop).y;
                LeastGap = Mathf.Min(LeastGap, gap);
            }
        }

        static Vector3 Centre(Vector2[] o)
        {
            Vector2 c = default;
            foreach (var p in o) c += p / o.Length;
            return new Vector3(c.x, 0, c.y);
        }

        /// <summary>Um bocado do corte: pelo ar ao início, desce, corta ponto a ponto, sobe. Devolve se o jato está ligado.</summary>
        bool CutStep(float dt)
        {
            var path = Paths[cut].path;
            Vector3 P(Vector2 q, float up) => new Vector3(q.x, JetTop + up, q.y);
            jetState = $"a cortar {Paths[cut].name}";
            switch (phase)
            {
                case 0:
                    if (Go(ref jetTip, P(path[0], 0.03f), Travel, dt)) phase = 1;
                    return false;
                case 1:
                    if (Go(ref jetTip, P(path[0], 0), Travel * 0.3f, dt)) { phase = 2; point = 1; Begin(); }
                    return false;
                case 2:
                    if (Go(ref jetTip, P(path[point], 0), Cut, dt)) point++;
                    Mark();
                    if (point >= path.Length) { phase = 3; Cuts++; }
                    return true;
                default:
                    if (Go(ref jetTip, P(path[path.Length - 1], 0.03f), Travel * 0.3f, dt))
                    {
                        if (cut + 1 < Paths.Length) { cut++; phase = 0; }
                        else { js = 2; cut = 0; jsp = 0; }
                    }
                    return false;
            }
        }

        /// <summary>Uma linha nova no vidro, onde o jato passa. Vai com a chapa.</summary>
        void Begin()
        {
            var go = new GameObject("Corte");
            go.transform.SetParent(sheet, false);
            var l = go.AddComponent<LineRenderer>();
            (l.useWorldSpace, l.startWidth, l.endWidth, l.sharedMaterial, l.numCapVertices, l.alignment) = (false, 0.0026f, 0.0026f, kerf, 2, LineAlignment.View);
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.positionCount = 0;
            cuts.Add(l);
            Mark();
        }

        void Mark()
        {
            var l = cuts[cuts.Count - 1];
            Vector3 p = new Vector3(jetTip.x, RealGlass.Sheet + 0.0006f, jetTip.z - sheet.localPosition.z);
            if (l.positionCount > 0 && (l.GetPosition(l.positionCount - 1) - p).sqrMagnitude < 0.003f * 0.003f) return;
            l.positionCount++;
            l.SetPosition(l.positionCount - 1, p);
        }

        int cs, cp, step;

        void RunCore(float dt)
        {
            bool spin = false, water = false;
            switch (cs)
            {
                case 0: // A chapa entra no tapete de borracha até ao meio.
                    coreState = "a chapa entra";
                    {
                        var p = plate.localPosition;
                        float z = Mathf.MoveTowards(p.z, 0, Belt * dt);
                        coreLine.Move(z - p.z);
                        plate.localPosition = new Vector3(0, T, z);
                        if (z >= 0) { cs = 1; cp = 0; step = 0; }
                    }
                    Go(ref coreTip, CoreHome, Travel, dt);
                    break;
                case 1: // Fura.
                    (spin, water) = DrillStep(dt);
                    break;
                case 2: // As ventosas levam a chapa furada para a saída A.
                    coreState = "as ventosas levam a chapa furada para a saída A";
                    Go(ref coreTip, CoreHome, Travel, dt);
                    if (Pick(coreSuck, core, ref coreHand, ref csp, ref chold, ref coreCarried, plate, Vector3.zero, CoreTop, dt)) { plate = null; cs = 3; }
                    break;
                case 3: // Os miolos seguem no tapete para a saída B.
                    coreState = "os miolos seguem para a saída B";
                    Go(ref coreHand, SuckHome, Carry, dt);
                    coreLine.Move(Belt * dt);
                    bool left = false;
                    foreach (var c in cores)
                        if (c && c.gameObject.activeSelf)
                        {
                            c.localPosition += Z * Belt * dt;
                            if (c.localPosition.z > 1.45f) c.gameObject.SetActive(false); else left = true;
                        }
                    if (!left) { OutB++; wetSpot.Set(false); NewPlate(); cs = 0; }
                    break;
            }
            if (spin) crown.Rotate(0, -1800 * dt, 0, Space.Self);
            coreWater.Set(water);
            coreWater.Settle();
            wetSpot.Settle();
            Aim(coreArm, core, coreTip);
            Aim(coreSuck, core, coreHand);
        }

        (bool spin, bool water) DrillStep(float dt)
        {
            var spots = Spots();
            var s = spots[Mathf.Min(step, spots.Length - 1)];
            Vector3 P(float y) => new Vector3(s.x, y, s.y);
            float bottom = CoreTop - CoreSheet - 0.003f;
            coreState = $"furo {step + 1} de {spots.Length}, {Bore * 100:0} cm";
            switch (cp)
            {
                case 0:
                    if (Go(ref coreTip, P(CoreTop + Above), Travel, dt)) cp = 1;
                    return (false, false);
                case 1:
                    if (Go(ref coreTip, P(CoreTop + 0.003f), Travel * 0.25f, dt)) { cp = 2; Puddle(s); }
                    return (true, true);
                case 2:
                    puddle.localScale = Vector3.one * Mathf.Clamp01(0.4f + (CoreTop - coreTip.y) / CoreSheet * 0.6f);
                    Deepest = Mathf.Max(Deepest, CoreTop - coreTip.y);
                    if (Go(ref coreTip, P(bottom), Feed, dt)) { cp = 3; Hole(s); }
                    return (true, true);
                default:
                    if (Go(ref coreTip, P(CoreTop + Above), Lift, dt))
                    {
                        if (step + 1 < spots.Length) { step++; cp = 0; }
                        else { cs = 2; csp = 0; }
                    }
                    return (true, true);
            }
        }

        void Puddle(Vector2 s)
        {
            puddle.localPosition = new Vector3(s.x, CoreTop + 0.0004f, s.y);
            puddle.localScale = Vector3.one * 0.4f;
            wetSpot.Set(true);
        }

        /// <summary>Furo feito: o risco fosco da borda fica na chapa; o miolo fica solto no tapete.</summary>
        void Hole(Vector2 s)
        {
            float r = Bore / 2;
            Make("Furo", k => RealPrep.Lathe(k, "RealMist", new Vector3(s.x, CoreSheet + 0.0003f, s.y), Y, 40, (0, r - 0.003f), (0, r + 0.0015f), (0.0006f, r + 0.0015f), (0.0006f, r - 0.003f)), plate, Vector3.zero, false);
            var c = Make("Miolo", k => RealPrep.Lathe(k, "Glass", Vector3.zero, Y, 40, (0, 0), (0, r - 0.0025f), (CoreSheet, r - 0.0025f), (CoreSheet, 0)), core, new Vector3(s.x, T + 0.0005f, s.y), false);
            cores.Add(c);
            Holes++;
        }

        // ---------- Entrar, sair e ver ----------

        public void Enter()
        {
            if (!On) near = rig.cam.nearClipPlane;
            rig.cam.nearClipPlane = 0.02f;
            On = lamp.enabled = true;
            Look(View.Geral, true);
            changed();
        }

        public void Leave()
        {
            if (!On) return;
            On = lamp.enabled = false;
            rig.cam.nearClipPlane = near;
            changed();
        }

        Eye Wanted(View v)
        {
            Eye E(Vector3 p, float dist, float yaw, float pitch) => new Eye { pivot = p, dist = dist, yaw = yaw, pitch = pitch };
            return v switch
            {
                View.Geral => E(t.TransformPoint(new Vector3(0, 0.5f, 0)), 7.5f, 15, 38),
                View.Jato => E(jet.TransformPoint(new Vector3(-0.2f, 0.6f, 0)), 3.2f, 20, 32),
                View.Cabeça => E(jetArm.Tip + Vector3.up * 0.1f, 0.6f, 20, 14),
                View.Ventosa => E(jet.TransformPoint(new Vector3(0.6f, 0.7f, 0.3f)), 2.4f, 320, 28),
                View.Broca => E(core.TransformPoint(new Vector3(-0.2f, 0.6f, 0)), 3.2f, 20, 32),
                _ => E(coreArm.Tip + Vector3.up * 0.1f, 0.6f, 20, 12),
            };
        }

        public void Look(View v, bool cut = false)
        {
            Now = v;
            want = Wanted(v);
            if (cut) now = want;
            for (int i = 0; i < views.Count; i++) views[i].EnableInClassList("on", i == (int)v);
            Aim();
        }

        public void Peek(Vector3 pivot, float dist, float yaw, float pitch)
        {
            want = now = new Eye { pivot = pivot, dist = dist, yaw = yaw, pitch = pitch };
            Aim();
        }

        void Aim()
        {
            lamp.intensity = 0.5f * now.dist * now.dist + 0.3f;
            lamp.range = now.dist * 2.5f + 4;
            lamp.transform.localPosition = new Vector3(-0.35f, 0.3f, 0) * now.dist;
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0.35f, -0.3f, 1));
            rig.ShowFrom(now.pivot, now.dist, now.yaw, now.pitch);
        }

        // ---------- A cada instante ----------

        public void Tick(float dt, bool blocked, bool deaf)
        {
            if (t.gameObject.activeInHierarchy) Run(dt);
            if (!On) return;
            // De perto, a vista segue a ponta.
            if (Now == View.Cabeça) want.pivot = jetArm.Tip + Vector3.up * 0.1f;
            if (Now == View.Coroa) want.pivot = coreArm.Tip + Vector3.up * 0.1f;
            var mouse = deaf ? null : Mouse.current;
            if (mouse != null)
            {
                if ((mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && !blocked) turning = true;
                if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) turning = false;
                else if (turning)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    want.yaw += d.x * 0.25f;
                    want.pitch = Mathf.Clamp(want.pitch - d.y * 0.2f, -12, 85);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 20) wheel /= 120;
                if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.25f, 30);
            }
            float a = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, a);
            now.dist = Mathf.Lerp(now.dist, want.dist, a);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, a);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, a);
            Aim();
        }

        // ---------- Interface ----------

        public void BuildUi(VisualElement ui, Action leave)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Vidro numa linha", "title"));
            panel.Add(Ui.Text("O vidro entra por um lado e sai pelo outro. O braço da esquerda corta com jato de água ou fura com broca de diamante; o das ventosas leva as peças para a saída A, e o que sobra segue para a saída B. Cada máquina ocupa 3 × 3 células.", "muted", "wrap"));
            panel.Add(Ui.Text("Ver", "section"));
            string[] names = { "Geral", "Jato", "Cabeça", "Ventosas", "Broca", "Coroa" };
            for (int r = 0; r < 2; r++)
            {
                var row = Ui.Box("row", "segment", "tight");
                if (r > 0) row.style.marginTop = 4;
                panel.Add(row);
                for (int i = r * 3; i < r * 3 + 3; i++)
                {
                    var v = (View)i;
                    var b = Ui.Button(names[i], () => Look(v), "small");
                    views.Add(b);
                    row.Add(b);
                }
            }
            panel.Add(Ui.Text("Furo", "section"));
            var row3 = Ui.Box("row", "segment", "tight");
            panel.Add(row3);
            foreach (float d in Bores)
            {
                float dd = d;
                var b = Ui.Button($"{d * 100:0} cm", () => Fit(dd), "small");
                bores.Add(b);
                row3.Add(b);
            }
            info = Ui.Text("", "muted", "wrap");
            info.style.marginTop = 8;
            panel.Add(info);
            var help = Ui.Text("Arrastar roda a vista. A roda aproxima.", "muted", "wrap");
            help.style.marginTop = 6;
            panel.Add(help);
            var row2 = Ui.Box("row", "segment");
            row2.style.marginTop = 8;
            row2.Add(Ui.Button("Voltar ao mapa", leave, "small"));
            panel.Add(row2);
            ui.Add(panel);
            for (int i = 0; i < views.Count; i++) views[i].EnableInClassList("on", i == (int)Now);
            for (int i = 0; i < bores.Count; i++) bores[i].EnableInClassList("on", Mathf.Approximately(Bores[i], Bore));
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
