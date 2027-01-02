using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Link = Factory.RealSaw.Link;
using Kind = Factory.RealReach.Kind;

namespace Factory
{
    /// <summary>
    /// Alcance do braço na zona de testes: quatro braços lado a lado, o normal, o extensível, o da coluna e o maior, cada um
    /// com a mesma peça à frente e os mesmos três furos para fazer. A peça alta tem um furo em cima, um de lado junto ao topo
    /// e outro de lado em baixo; a larga tem furos cada vez mais longe; a comprida, nas duas pontas. No chão, as células que
    /// cada robô ocupa (branco) e até onde chega a ponta (amarelo); na régua ao lado da peça alta, a risca amarela é a peça mais
    /// alta que esse braço fura por cima. Quem não chega fica estendido na direção do furo e não fura.
    /// </summary>
    public sealed class ReachBench
    {
        static readonly Vector3 Spot = new Vector3(5.25f, 0, -15.8f);
        const float Yaw = 0;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        public static readonly Kind[] Kinds = { Kind.Normal, Kind.Extensível, Kind.Coluna, Kind.Maior };
        const float Gap = 3.9f, Top = BeltPath.Top;
        /// <summary>Peça alta: frente, fundo, largura e altura.</summary>
        public const float HighZ = 1.0f, HighDeep = 0.3f, HighWide = 0.36f, High = 2.4f;
        /// <summary>Peça comprida: centro, comprimento, altura e fundo. Peça larga: de onde a onde, largura e grossura.</summary>
        const float LongZ = 1.05f, LongLen = 3f, LongHigh = 0.12f, LongDeep = 0.26f, WideZ0 = 0.85f, WideZ1 = 3.05f, WideX = 1.4f, WideHigh = 0.04f;
        /// <summary>Folga da peça ao andar, quanto a broca entra, e o tempo de cada furo.</summary>
        const float Clear = 0.12f, Deep = 0.03f, Cycle = 3.4f;

        public enum Piece { Alta, Larga, Comprida }
        public enum View { Geral, Normal, Extensível, Coluna, Maior }

        /// <summary>Um furo: onde, e para onde a broca aponta (0 para baixo, 1 para a frente).</summary>
        public struct Hole { public Vector3 at; public float side; public Vector3 Dir => side > 0.5f ? Z : -Y; }

        public readonly Transform t;
        public readonly List<Transform> solid = new List<Transform>();
        public readonly RealReach[] arms = new RealReach[4];
        readonly Transform[][] pieces = new Transform[3][];
        readonly List<Transform>[] holes = { new List<Transform>(), new List<Transform>(), new List<Transform>(), new List<Transform>() };
        /// <summary>Furos que cada braço já fez nesta volta, e os que conseguiu.</summary>
        readonly bool[,] made = new bool[4, 3], reached = new bool[4, 3];
        /// <summary>A peça mais alta que cada braço fura por cima e de lado, à distância da peça alta.</summary>
        public readonly float[] overTop = new float[4], onSide = new float[4];

        readonly CameraRig rig;
        readonly Action changed;
        readonly Light lamp;
        VisualElement panel;
        Label info;
        readonly List<Button> views = new List<Button>(), works = new List<Button>();

        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        float near, clock;
        bool turning;

        public bool On { get; private set; }
        public View Now { get; private set; }
        public Piece Work { get; private set; } = Piece.Alta;
        public int Triangles { get; private set; }

        public ReachBench(Transform stage, CameraRig rig, Action changed)
        {
            (this.rig, this.changed) = (rig, changed);
            t = new GameObject("Alcance").transform;
            t.SetParent(stage, false);
            t.localPosition = Spot;
            t.localRotation = Quaternion.Euler(0, Yaw, 0);
            for (int p = 0; p < 3; p++) pieces[p] = new Transform[4];

            for (int i = 0; i < 4; i++)
            {
                var at = Station(i);
                var arm = arms[i] = new RealReach("Braço " + Kinds[i], t, Kinds[i]);
                arm.t.localPosition = at;
                Triangles += arm.Triangles;
                solid.Add(arm.t);
                (overTop[i], onSide[i]) = (Highest(arm, 0), Highest(arm, 1));

                var made3 = new[] { new Link("Peça alta", t), new Link("Peça larga", t), new Link("Peça comprida", t) };
                HighPost(made3[0], overTop[i]);
                WideTable(made3[1]);
                LongTable(made3[2]);
                for (int p = 0; p < 3; p++)
                {
                    Triangles += made3[p].Show();
                    made3[p].t.localPosition = at;
                    pieces[p][i] = made3[p].t;
                    solid.Add(made3[p].t);
                }

                var floor = new Link("Chão " + Kinds[i], t);
                Floor(floor, arm);
                Triangles += floor.Show();
                floor.t.localPosition = at;

                for (int h = 0; h < 3; h++)
                {
                    var k = new Link("Furo", t);
                    k.On("RealFrame", default, X, Z, Y).Turn(20, (0, 0.013f), (0.0008f, 0.013f), (0.0008f, 0));
                    k.Show();
                    holes[i].Add(k.t);
                }
            }
            Use(Piece.Alta);

            lamp = new GameObject("Luz do alcance").AddComponent<Light>();
            lamp.transform.SetParent(rig.cam.transform, false);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.range, lamp.shadows) = (LightType.Spot, 62, 20, 18, LightShadows.None);
            lamp.color = new Color(1, 0.97f, 0.92f);
            lamp.enabled = false;
        }

        public static Vector3 Station(int i) => new Vector3((i - 1.5f) * Gap, 0, 0);

        /// <summary>
        /// A peça mais alta que o braço fura, com a frente à distância da peça alta: por cima (side 0, no meio do topo) ou de
        /// lado (side 1, na frente). A coluna sobe o que precisar.
        /// </summary>
        public static float Highest(RealReach arm, float side)
        {
            float best = 0;
            for (float y = 0.3f; y <= 6f; y += 0.01f)
            {
                var h = new Hole { at = new Vector3(0, y, side > 0.5f ? HighZ : HighZ + HighDeep / 2), side = side };
                arm.Move(arm.LiftFor(h.at, side));
                if (arm.Aim(h.at + h.Dir * Deep, side)) best = y;
            }
            arm.Move(0);
            return best;
        }

        // ---------- Modelos ----------

        static void Legs(Link k, float x0, float x1, float z0, float z1, float top, int across)
        {
            foreach (float x in new[] { x0 + 0.05f, (x0 + x1) / 2, x1 - 0.05f })
                for (int j = 0; j < across; j++)
                {
                    float z = Mathf.Lerp(z0 + 0.05f, z1 - 0.05f, across == 1 ? 0.5f : j / (float)(across - 1));
                    var leg = new Vector3(x, 0, z);
                    k.On("RealFrame", leg, X, Z, Y).Plate(Mold.Rect(0.05f, 0.05f, 0.008f, 4), 0.017f, top - 0.03f, 0.001f, 1);
                    k.On("RealRubber", leg, X, Z, Y).Turn(24, (0, 0), (0, 0.033f), (0.003f, 0.035f), (0.01f, 0.035f), (0.016f, 0.024f), (0.017f, 0));
                }
        }

        /// <summary>
        /// Poste de pinho de 2,4 m numa base de aço aparafusada ao chão, e ao lado uma régua com riscas a cada 10 cm (pretas a cada
        /// 50 cm) e uma risca amarela à altura da peça mais alta que este braço fura por cima.
        /// </summary>
        static void HighPost(Link k, float best)
        {
            var c = new Vector3(0, 0, HighZ + HighDeep / 2);
            k.On("RealFrame", c, X, Z, Y).Plate(Mold.Rect(HighWide + 0.24f, HighDeep + 0.24f, 0.01f), 0, 0.02f, 0.003f, 1);
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
                    k.On("RealBolt", c + new Vector3(x * (HighWide / 2 + 0.07f), 0.02f, z * (HighDeep / 2 + 0.07f)), X, Z, Y).Bolt(0.012f, x + z);
            k.On("RealPine", c, X, Z, Y).Plate(Mold.Rect(HighWide, HighDeep, 0.006f), 0.02f, High, 0.004f, 1);
            var r = new Vector3(HighWide / 2 + 0.22f, 0, HighZ);
            k.On("RealSteel", r, X, Z, Y).Plate(Mold.Rect(0.04f, 0.04f, 0.004f), 0, 4.5f, 0.002f, 1);
            k.On("RealFrame", r, X, Z, Y).Plate(Mold.Rect(0.16f, 0.16f, 0.008f), 0, 0.015f, 0.002f, 1);
            for (int i = 1; i <= 45; i++)
            {
                bool big = i % 5 == 0;
                k.On(big ? "RealFrame" : "RealBolt", r + new Vector3(0, i * 0.1f, -0.021f), X, Y, -Z).Plate(Mold.Rect(big ? 0.08f : 0.05f, 0.008f, 0), 0, 0.002f);
            }
            if (best > 0) k.On("RealYellow", r + Y * best, X, Z, Y).Plate(Mold.Rect(0.16f, 0.16f, 0.004f), -0.012f, 0.012f, 0.002f, 1);
        }

        /// <summary>Mesa estreita ao comprido da linha, com uma viga de pinho de 3 m.</summary>
        static void LongTable(Link k)
        {
            float w = LongLen + 0.2f, d = 0.5f;
            k.On("RealBed", new Vector3(0, 0, LongZ), X, Z, Y).Plate(Mold.Rect(w, d, 0.01f, 4), Top - 0.03f, Top, 0.003f, 1);
            Legs(k, -w / 2, w / 2, LongZ - d / 2, LongZ + d / 2, Top, 2);
            k.On("RealPine", new Vector3(0, 0, LongZ), X, Z, Y).Plate(Mold.Rect(LongLen, LongDeep, 0.004f), Top, Top + LongHigh, 0.003f, 1);
        }

        /// <summary>Mesa funda, para a frente do braço, com uma placa larga de contraplacado.</summary>
        static void WideTable(Link k)
        {
            float w = WideX + 0.1f, mid = (WideZ0 + WideZ1) / 2, d = WideZ1 - WideZ0 + 0.1f;
            k.On("RealBed", new Vector3(0, 0, mid), X, Z, Y).Plate(Mold.Rect(w, d, 0.01f, 4), Top - 0.03f, Top, 0.003f, 1);
            Legs(k, -w / 2, w / 2, mid - d / 2, mid + d / 2, Top, 3);
            k.On("RealPine", new Vector3(0, 0, mid), X, Z, Y).Plate(Mold.Rect(WideX, WideZ1 - WideZ0, 0.004f), Top, Top + WideHigh, 0.002f, 1);
        }

        public static Rect CellsOf(Kind k) => k switch { Kind.Coluna => new Rect(-0.5f, -1.5f, 1, 2), Kind.Carril => new Rect(-1.5f, -0.5f, 3, 1), Kind.Maior => new Rect(-1, -1, 2, 2), _ => new Rect(-0.5f, -0.5f, 1, 1) };

        /// <summary>Células ocupadas (riscas brancas) e o alcance à altura do tapete (riscas amarelas), pintados no chão.</summary>
        static void Floor(Link k, RealReach arm)
        {
            var cells = CellsOf(arm.kind);
            for (float x = cells.xMin; x <= cells.xMax + 0.01f; x += 1) Line(k, "RealPaintWhite", new Vector3(x, 0, cells.yMin), new Vector3(x, 0, cells.yMax), 0.04f);
            for (float z = cells.yMin; z <= cells.yMax + 0.01f; z += 1) Line(k, "RealPaintWhite", new Vector3(cells.xMin, 0, z), new Vector3(cells.xMax, 0, z), 0.04f);
            float r = arm.Reach(Top + WideHigh);
            const int n = 40;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.Lerp(-90, 90, i / (float)n) * Mathf.Deg2Rad, a1 = Mathf.Lerp(-90, 90, (i + 1) / (float)n) * Mathf.Deg2Rad;
                Line(k, "RealYellow", new Vector3(r * Mathf.Sin(a0), 0, r * Mathf.Cos(a0)), new Vector3(r * Mathf.Sin(a1), 0, r * Mathf.Cos(a1)), 0.05f);
            }
        }

        static void Line(Link k, string mat, Vector3 a, Vector3 b, float wide)
        {
            Vector3 along = b - a;
            float len = along.magnitude;
            if (len < 1e-4f) return;
            along /= len;
            var side = Vector3.Cross(Y, along);
            k.On(mat, (a + b) / 2, along, -side, -Y).Plate(Mold.Rect(len + wide, wide, 0), -0.003f, -0.001f);
        }

        // ---------- Trabalho ----------

        /// <summary>Os três furos da peça, no espaço da estação.</summary>
        public static Hole[] Holes(Piece p) => p switch
        {
            Piece.Alta => new[] { new Hole { at = new Vector3(0, High, HighZ + HighDeep / 2) }, new Hole { at = new Vector3(0, High - 0.15f, HighZ), side = 1 },
                new Hole { at = new Vector3(0, Top + 0.15f, HighZ), side = 1 } },
            Piece.Larga => new[] { new Hole { at = new Vector3(0, Top + WideHigh, 1.0f) }, new Hole { at = new Vector3(0, Top + WideHigh, 1.7f) }, new Hole { at = new Vector3(0, Top + WideHigh, 2.9f) } },
            _ => new[] { new Hole { at = new Vector3(-1.35f, Top + LongHigh, LongZ) }, new Hole { at = new Vector3(0, Top + LongHigh, LongZ) }, new Hole { at = new Vector3(1.35f, Top + LongHigh, LongZ) } },
        };

        public void Use(Piece p)
        {
            Work = p;
            for (int q = 0; q < 3; q++) for (int i = 0; i < 4; i++) pieces[q][i].gameObject.SetActive(q == (int)p);
            clock = 0;
            Array.Clear(made, 0, made.Length);
            Pose();
        }

        /// <summary>Aponta e, se o punho fosse bater na base, sobe a broca até deixar de bater. Diz se chegou ao alvo.</summary>
        static bool Try(RealReach arm, Vector3 goal, float side)
        {
            if (arm.Aim(goal, side)) return true;
            for (int i = 1; i <= 8 && arm.Blocked; i++) arm.Aim(goal + Y * (0.2f * i), side);
            return false;
        }

        /// <summary>
        /// Cada furo leva Cycle segundos: anda até à frente do furo por uma curva afastada da peça (a coluna sobe ou desce aqui),
        /// entra, fura, sai e espera. Os quatro fazem o mesmo ao mesmo tempo.
        /// </summary>
        void Pose(float dt = 0)
        {
            var hs = Holes(Work);
            int n = hs.Length, at = Mathf.FloorToInt(clock / Cycle) % n, before = (at + n - 1) % n;
            float u = clock % Cycle;
            if (at == 0 && u < dt + 1e-4f) Array.Clear(made, 0, made.Length);
            Hole a = hs[before], b = hs[at];
            Vector3 from = a.at - a.Dir * Clear, to = b.at - b.Dir * Clear;
            // A curva passa por cima e para o lado do braço, para não raspar na peça.
            var bend = new Vector3((from.x + to.x) / 2, Mathf.Max(from.y, to.y) + 0.25f, Mathf.Min(from.z, to.z) - 0.2f);
            float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, 1.2f, u));
            Vector3 deep = b.at + b.Dir * Deep;
            Vector3 goal = u < 1.2f ? (1 - k) * (1 - k) * from + 2 * k * (1 - k) * bend + k * k * to
                : u < 1.7f ? Vector3.Lerp(to, deep, Mathf.SmoothStep(0, 1, (u - 1.2f) / 0.5f))
                : u < 2.2f ? deep
                : u < 2.7f ? Vector3.Lerp(deep, to, Mathf.SmoothStep(0, 1, (u - 2.2f) / 0.5f))
                : to;
            float side = u < 1.2f ? Mathf.Lerp(a.side, b.side, k) : b.side;
            bool drilling = u >= 1.2f && u < 2.7f;
            for (int i = 0; i < 4; i++)
            {
                var arm = arms[i];
                if (arm.kind == Kind.Coluna) arm.Move(u < 1.2f ? Mathf.Lerp(arm.LiftFor(a.at, a.side), arm.LiftFor(b.at, b.side), k) : arm.LiftFor(b.at, b.side));
                bool ok = Try(arm, goal, side);
                if (drilling && ok) arm.Spin(dt);
                if (u >= 1.7f && u < 2.2f) { made[i, at] = true; reached[i, at] = ok; }
                for (int h = 0; h < n; h++)
                {
                    var tr = holes[i][h];
                    tr.gameObject.SetActive(made[i, h] && reached[i, h]);
                    tr.localPosition = Station(i) + hs[h].at - hs[h].Dir * 0.0006f;
                    tr.localRotation = hs[h].side > 0.5f ? Quaternion.Euler(-90, 0, 0) : Quaternion.identity;
                }
            }
            Write();
        }

        /// <summary>Para os ensaios: o trabalho parado num instante certo.</summary>
        public void Hold(float time)
        {
            clock = 0;
            Array.Clear(made, 0, made.Length);
            for (float x = 0; x < time; x += 0.05f) { clock = x; Pose(0.05f); }
            clock = time;
            Pose(0.05f);
        }

        public static float CycleTime => Cycle;

        /// <summary>Para os ensaios: anda o trabalho sem abrir a vista.</summary>
        public void Run(float dt) { clock += dt; Pose(dt); }

        /// <summary>Quantos furos cada braço consegue nesta peça, ao todo.</summary>
        public int Can(int i, Piece p)
        {
            int c = 0;
            var arm = arms[i];
            foreach (var h in Holes(p))
            {
                arm.Move(arm.LiftFor(h.at, h.side));
                if (arm.Aim(h.at + h.Dir * Deep, h.side)) c++;
            }
            return c;
        }

        // ---------- Entrar, sair e ver ----------

        public void Enter()
        {
            if (!On)
            {
                near = rig.cam.nearClipPlane;
                rig.cam.nearClipPlane = 0.02f;
            }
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
            bool high = Work == Piece.Alta;
            if (v == View.Geral) return new Eye { pivot = t.TransformPoint(new Vector3(0, high ? 1.2f : 0.5f, 1.0f)), dist = 13f, yaw = Yaw + 200, pitch = high ? 20 : 30 };
            int i = (int)v - 1;
            bool big = Kinds[i] == Kind.Maior;
            return new Eye
            {
                pivot = t.TransformPoint(Station(i) + new Vector3(0, high ? 1.4f : big ? 1.1f : 0.8f, Work == Piece.Larga ? 1.4f : 0.7f)),
                dist = high ? 6.2f : big ? 6.5f : 4.6f, yaw = Yaw + 235, pitch = high ? 12 : 22,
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
            Vector3 aside = Quaternion.Euler(0, now.yaw, 0) * Vector3.right * (now.dist * 0.1f);
            lamp.intensity = 0.6f * now.dist * now.dist;
            lamp.transform.localPosition = new Vector3(-0.35f, 0.3f, 0) * now.dist;
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0.35f, -0.3f, 1));
            rig.ShowFrom(now.pivot + aside, now.dist, now.yaw, now.pitch);
        }

        // ---------- A cada instante ----------

        public void Tick(float dt, bool blocked, bool deaf)
        {
            if (!On) return;
            clock += dt;
            Pose(dt);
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
                if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.3f, 20);
            }
            float a = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, a);
            now.dist = Mathf.Lerp(now.dist, want.dist, a);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, a);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, a);
            Aim();
        }

        // ---------- Interface ----------

        static string Cm(float m) => $"{m * 100:0} cm";

        public static string Cells(Kind k) { var c = CellsOf(k); return c.width * c.height == 1 ? "1 célula" : $"{c.width:0} × {c.height:0} células"; }

        void Write()
        {
            if (info == null) return;
            var lines = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                var arm = arms[i];
                int ok = 0;
                for (int h = 0; h < 3; h++) if (made[i, h] && reached[i, h]) ok++;
                string state = arm.Blocked ? "bate na base" : arm.Short > 0.0005f ? $"faltam {Mathf.Max(1, Mathf.Round(arm.Short * 100)):0} cm" : "chega";
                lines.Add($"{arm.kind}: {state}; {ok} furos. Por cima até {Cm(overTop[i])}, de lado {Cm(onSide[i])}; à frente {Cm(arm.Reach(Top))}; {Cells(arm.kind)}.");
            }
            info.text = string.Join("\n", lines);
            for (int i = 0; i < works.Count; i++) works[i].EnableInClassList("on", i == (int)Work);
        }

        public void BuildUi(VisualElement ui, Action leave)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Alcance do braço", "title"));
            panel.Add(Ui.Text("Quatro braços com a mesma peça e os mesmos três furos. Nenhum estica: quem não chega fica estendido. No chão: células em branco, alcance em amarelo. Na régua: a peça mais alta que cada um fura por cima.", "muted", "wrap"));
            panel.Add(Ui.Text("Ver", "section"));
            var row = Ui.Box("row", "segment", "tight");
            panel.Add(row);
            foreach (View v in Enum.GetValues(typeof(View)))
            {
                if (v == View.Extensível) panel.Add(row = Ui.Box("row", "segment", "tight"));
                var b = Ui.Button(v.ToString(), () => Look(v), "small");
                views.Add(b);
                row.Add(b);
            }
            panel.Add(Ui.Text("Peça", "section"));
            panel.Add(row = Ui.Box("row", "segment", "tight"));
            foreach (Piece p in Enum.GetValues(typeof(Piece)))
            {
                var b = Ui.Button(p.ToString(), () => { Use(p); Look(Now); }, "small");
                works.Add(b);
                row.Add(b);
            }
            info = Ui.Text("", "muted", "wrap");
            info.style.marginTop = 6;
            panel.Add(info);
            var help = Ui.Text("Arrastar roda a vista. A roda aproxima.", "muted", "wrap");
            help.style.marginTop = 8;
            panel.Add(help);
            var back = Ui.Button("Voltar ao mapa", leave, "small");
            back.style.marginTop = 8;
            panel.Add(back);
            ui.Add(panel);
            Write();
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
