using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Modelos dos tubos de tinta e da bomba, com as peças de canalização dos tanques aprovados (RealPlumbing). No tubo de
    /// plástico vê-se a tinta lá dentro; no de aço, um anel com a cor dela.
    /// </summary>
    internal static class RealTube
    {
        /// <summary>Altura do tubo por cima do chão do nível: rente à laje de cima, para o cotovelo de um braço a furar (2,23) passar por baixo. As vigas da beira atravessa-as pela alma.</summary>
        public const float High = 2.28f;
        /// <summary>Fundo da laje do andar de cima.</summary>
        const float Slab = Lift.LevelHeight - 0.14f;
        /// <summary>Raio de cada tubo, pela ordem de TubeKind, e das curvas.</summary>
        static readonly float[] radius = { 0.03f, 0.027f };
        const float Bend = 0.13f, Tight = 0.055f;
        /// <summary>Onde acaba o tubo que sobe da bomba.</summary>
        const float Riser = 1.9f;
        const string Ink = "RealInkOrange";
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward, Up = Vector3.up * High;
        static readonly int[] Sides = { -1, 1 };
        static Mesh rod;

        /// <summary>De eixo a eixo entre dois tubos lado a lado, e a que distância já se tocam.</summary>
        internal const float Gap = 0.12f, Least = 0.1f;

        /// <summary>Um caminho do tubo dentro da célula, a contar do chão dela.</summary>
        internal readonly struct Leg
        {
            public readonly Vector3[] p;
            public readonly float bend;
            /// <summary>Uma curva a sério, com uma união de cada lado.</summary>
            public readonly bool elbow;
            public Leg(float bend, params Vector3[] p) => (this.p, this.bend, elbow) = (p, bend, false);
            public Leg(bool elbow, float bend, params Vector3[] p) => (this.p, this.bend, this.elbow) = (p, bend, elbow);
        }

        /// <summary>O mais perto que estes dois tubos passam um do outro, vistos de cima.</summary>
        internal static float Apart(List<Leg> one, List<Leg> two)
        {
            float least = float.MaxValue;
            foreach (var a in one) foreach (var b in two)
                for (int i = 1; i < a.p.Length; i++) for (int k = 1; k < b.p.Length; k++)
                    least = Mathf.Min(least, Apart(Flat(a.p[i - 1]), Flat(a.p[i]), Flat(b.p[k - 1]), Flat(b.p[k])));
            return least;
        }

        static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
        static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        static float Off(Vector2 a, Vector2 b, Vector2 p) => (p - Vector2.Lerp(a, b, (b - a).sqrMagnitude < 1e-9f ? 0 : Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude)).magnitude;
        static float Apart(Vector2 a, Vector2 b, Vector2 c, Vector2 d) =>
            Side(a, b, c) * Side(a, b, d) < -1e-9f && Side(c, d, a) * Side(c, d, b) < -1e-9f ? 0 : Mathf.Min(Mathf.Min(Off(a, b, c), Off(a, b, d)), Mathf.Min(Off(c, d, a), Off(c, d, b)));

        /// <param name="crowd">Há outros tubos nesta célula.</param>
        internal static (GameObject go, MeshRenderer[] paint) Build(Tube t, Tubes.Shape s, bool pump, bool crowd, bool slab, Transform world)
        {
            var go = new GameObject("Tubo de tinta");
            go.transform.SetParent(world, false);
            go.transform.localPosition = FactoryGrid.World(t.cell);
            var legs = Legs(s, pump, crowd);
            // Uma união de tantas em tantas células, e um suporte ao lado dela.
            bool joint = Mathf.Abs(t.cell.x + FactoryGrid.Z(t.cell)) % 2 == 0, hung = s.way == null && t.Ways > 0 && (joint || t.Ways != 2);
            string key = $"Tubo {(int)t.kind} {t.links} {t.at} {s.jog} {(pump ? "bomba" : "")} {joint} {crowd}{Tubes.Way(s)}{(s.valve ? " válvula" : "")}";
            var g = new Part.Group();
            Part.Get(key, k => Body(k, t, legs, pump, s.way != null, joint, hung, crowd)).Show(go.transform, g);
            var paint = new List<MeshRenderer>();
            void Inks(Transform ink, List<MeshRenderer> to)
            {
                foreach (var r in ink.GetComponentsInChildren<MeshRenderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (r.name == "Sombra") Object.Destroy(r.gameObject); else to.Add(r);
                }
            }
            if (s.valve)
                // A tinta de cada lado à parte: do lado fechado pode estar outra cor.
                for (int d = 0, i = 0; d < 4; d++)
                {
                    t.valve.arms[d] = null;
                    if (!t.Has(d)) continue;
                    var leg = legs.GetRange(i++, 1);
                    var arm = new List<MeshRenderer>();
                    Inks(Part.Get($"{key}, tinta {d}", k => Paint(k, t, leg)).Show(go.transform, g), arm);
                    t.valve.arms[d] = arm.ToArray();
                }
            else Inks(Part.Get(key + ", tinta", k => Paint(k, t, legs)).Show(go.transform, g), paint);
            g.Close(go);
            if (hung)
            {
                if (!rod) Kit.Share(rod = Rod());
                float top = slab ? Slab : Mathf.Max(Hangar.Roof - FactoryGrid.Level(t.cell) * Lift.LevelHeight, High + 0.4f);
                var r = Kit.Show("Varão", go.transform, rod, Mats.Sample("RealBolt"));
                r.transform.localPosition = Hold(t) + Up;
                r.transform.localScale = new Vector3(1, top - High, 1);
                r.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return (go, paint.ToArray());
        }

        /// <summary>Um bocado de tubo com uma curva, para a miniatura.</summary>
        public static void Sample(TubeKind kind, Transform parent)
        {
            var g = new Part.Group();
            var t = new Tube(default, kind) { links = 6 };
            var legs = Legs(new Tubes.Shape { links = 6 }, false, false);
            Part.Get("Amostra de tubo " + kind, k => Body(k, t, legs, false, false, true, true, false)).Show(parent, g);
            foreach (var r in Part.Get("Amostra de tinta " + kind, k => Paint(k, t, legs)).Show(parent, g).GetComponentsInChildren<MeshRenderer>()) if (r.name != "Sombra") r.sharedMaterial = RealInk.Ready(1);
            g.Close(parent.gameObject);
        }

        /// <summary>Um varão roscado daqui para cima, até esta altura.</summary>
        internal static void Hang(Transform parent, Vector3 from, float to)
        {
            if (!rod) Kit.Share(rod = Rod());
            var r = Kit.Show("Varão", parent, rod, Mats.Sample("RealBolt"));
            r.transform.localPosition = from;
            r.transform.localScale = new Vector3(1, to - from.y, 1);
            r.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Mesh Rod()
        {
            var m = new Mold();
            m.Axes(default, X, Z, Y).Turn(8, (0, 0), (0, 0.0055f), (1, 0.0055f), (1, 0));
            return m.Mesh("Varão");
        }

        static int First(Tube t) { for (int d = 0; d < 4; d++) if (t.Has(d)) return d; return 0; }
        static bool Straight(Tube t) => t.links == 5 || t.links == 10;
        /// <summary>Quanto o tubo se desvia do meio neste lado.</summary>
        static Vector3 Aside(int at, int d) => ((d & 1) == 0 ? X : Z) * (Tubes.LaneOf(at, d) * Gap);
        static Vector3 Hold(Tube t) => t.jog > 0 ? Dir.World(First(t)) * -0.3f + Aside(t.at, First(t) + 2) : Dir.World(First(t)) * (Straight(t) ? 0.3f : 0.32f) + Aside(t.at, First(t));

        /// <summary>Onde o tubo passa a borda da célula deste lado.</summary>
        internal static Vector3 Edge(int at, int d) => Dir.World(d) * 0.5f + Aside(at, d) + Up;

        /// <summary>Os caminhos do tubo dentro da célula, a contar do chão dela: o primeiro é o principal, os outros saem dele.</summary>
        internal static List<Leg> Legs(Tubes.Shape s, bool pump, bool crowd)
        {
            var all = new List<Leg>();
            // Numa cabine, numa misturadora ou num depósito, o caminho já vem feito.
            if (s.way != null) { all.Add(new Leg(Tight, s.way)); return all; }
            var ways = new List<int>();
            for (int d = 0; d < 4; d++) if ((s.links >> d & 1) != 0) ways.Add(d);
            Vector3 foot = Y * Riser;
            Vector3 W(int d) => Dir.World(d);
            Vector3 L(int d) => Aside(s.at, d);
            Vector3 Edge(int d) => W(d) * 0.5f + L(d) + Up;
            bool Mid(int d) => Tubes.LaneOf(s.at, d) == 0;
            // A direito, de um lado ao outro, a chegar-se para o lado entre estas duas distâncias do meio se os lugares não forem os mesmos.
            Leg Along(int d, float from = 0.14f, float to = -0.14f)
            {
                if (pump && !(Mid(d) && Mid(d + 2))) return new Leg(0.08f, Edge(d), W(d) * 0.36f + L(d) + Up, W(d) * 0.2f + Up, W(d) * -0.2f + Up, W(d) * -0.36f + L(d + 2) + Up, Edge(d + 2));
                return Tubes.LaneOf(s.at, d) == Tubes.LaneOf(s.at, d + 2) ? new Leg(Bend, Edge(d), Edge(d + 2)) : new Leg(0.1f, Edge(d), W(d) * from + L(d) + Up, W(d) * to + L(d + 2) + Up, Edge(d + 2));
            }
            if (s.valve)
            {
                // Cada lado acaba na sua boca da válvula.
                foreach (int d in ways) all.Add(Mid(d) ? new Leg(Bend, Edge(d), W(d) * RealDry.Port + Up) : new Leg(Tight, Edge(d), W(d) * 0.38f + L(d) + Up, W(d) * 0.24f + Up, W(d) * RealDry.Port + Up));
                return all;
            }
            if (ways.Count == 0) { all.Add(pump ? new Leg(Bend, Up, foot) : new Leg(Bend, Up - X * 0.1f, Up + X * 0.1f)); return all; }
            int one = ways[0];
            if (ways.Count == 1)
            {
                if (!pump) all.Add(new Leg(Bend, Edge(one), W(one) * (crowd ? 0.22f : 0) + L(one) + Up));
                else if (Mid(one)) all.Add(new Leg(true, Bend, Edge(one), Up, foot));
                else all.Add(new Leg(Bend, Edge(one), W(one) * 0.36f + L(one) + Up, W(one) * 0.2f + Up, Up, foot));
            }
            else if (ways.Count == 2)
            {
                bool straight = ways[1] - one == 2;
                Vector3 corner = L(one) + L(ways[1]) + Up;
                all.Add(straight ? s.jog > 0 ? Along(one, 0.38f, 0.2f) : s.jog < 0 ? Along(one, -0.2f, -0.38f) : Along(one) : new Leg(true, Bend, Edge(one), corner, Edge(ways[1])));
                if (pump) all.Add(new Leg(Bend, straight ? Up : corner + W(one) * 0.2f, straight ? foot : foot + L(one) + W(one) * 0.2f));
            }
            else
            {
                // Um ramal: o troço direito, e cada um dos outros a sair dele em frente ao seu lugar.
                int main = ways.Contains(0) && ways.Contains(2) ? 0 : 1;
                all.Add(Along(main, -0.2f, -0.38f));
                foreach (int d in ways) if ((d & 1) != main) all.Add(new Leg(Bend, pump ? Up : L(d) + L(main) + Up, Edge(d)));
                if (pump) all.Add(new Leg(Bend, Up, foot));
            }
            return all;
        }

        static void Body(Link k, Tube t, List<Leg> legs, bool pump, bool ends, bool joint, bool hung, bool crowd)
        {
            bool steel = t.kind == TubeKind.Aço;
            float r = radius[(int)t.kind];
            foreach (var leg in legs) k.On(steel ? RealPlumbing.Steel : RealPlumbing.Pane, default, X, Y, Z).Pipe(r, leg.bend, leg.p);

            /// Um colar à volta do tubo.
            void Collar(Vector3 p, Vector3 d, float half) =>
                RealPlumbing.Along(k, steel ? RealPlumbing.Metal : RealPlumbing.Grey, p, d).Turn(28, (-half, r), (-half, r + 0.008f), (-half + 0.003f, r + 0.011f), (half - 0.003f, r + 0.011f), (half, r + 0.008f), (half, r));

            for (int i = 1; i < legs.Count && t.valve == null; i++)
            {
                // O tê: um colar no troço principal e outro no que sai dele.
                Vector3 a = legs[i].p[0], d = (legs[i].p[1] - a).normalized;
                var main = legs[0].p;
                if (i == 1) Collar(a, (main[main.Length > 2 ? 1 : main.Length - 1] - main[0]).normalized, 0.07f);
                Collar(a + d * 0.058f, d, 0.022f);
            }
            foreach (var bent in legs)
            {
                if (!bent.elbow || t.valve != null) continue;
                var leg = bent.p;
                // Uma união de cada lado da curva.
                foreach (var (from, to) in new[] { (leg[1], leg[0]), (leg[1], leg[2]) }) Collar(from + (to - from).normalized * (Bend + 0.03f), (to - from).normalized, 0.018f);
            }
            if (joint && t.Ways == 2 && Straight(t))
            {
                Vector3 d = Dir.World(First(t)), p = t.jog < 0 ? Up + d * 0.3f + Aside(t.at, First(t)) : Up - d * 0.3f + Aside(t.at, First(t) + 2);
                if (steel) RealPlumbing.Flange(k, p, d, r); else Collar(p, d, 0.03f);
            }
            if (t.Ways <= 1 && !pump && !ends)
            {
                // A ponta, tapada.
                Vector3 d = -(t.Ways == 1 ? Dir.World(First(t)) : -X), p = t.Ways == 1 ? legs[0].p[legs[0].p.Length - 1] : Up + X * 0.1f;
                Collar(p - d * 0.02f, d, 0.02f);
                RealPlumbing.Along(k, RealPlumbing.Yellow, p, d).Turn(28, (0, r + 0.004f), (0.022f, r + 0.004f), (0.027f, r - 0.002f), (0.027f, 0));
            }
            if (ends)
            {
                var leg = legs[0].p;
                Vector3 end = leg[leg.Length - 1];
                RealPlumbing.Flange(k, end + Y * 0.012f, Y, r);
                if (leg.Length > 2)
                {
                    // A válvula que abre e fecha a tinta. Fica no primeiro troço, ou no maior dos do teto quando esse é curto de mais.
                    int on = 1;
                    if ((leg[1] - leg[0]).magnitude < 0.2f) for (int i = 2; i < leg.Length - 1; i++) if ((leg[i] - leg[i - 1]).magnitude > (leg[on] - leg[on - 1]).magnitude) on = i;
                    Vector3 d = (leg[on] - leg[on - 1]).normalized, a = on == 1 ? leg[0] : (leg[on] + leg[on - 1]) / 2 - d * 0.13f;
                    // Com outros ao lado, o atuador fica virado para baixo.
                    RealPlumbing.Actuated(k, a + d * 0.13f, d, crowd ? -Y : Vector3.Cross(Y, d), r);
                }
            }
            if (pump) RealPlumbing.Flange(k, legs[legs.Count - 1].p[legs[legs.Count - 1].p.Length - 1] + Y * 0.014f, Y, r);
            if (hung)
            {
                Vector3 d = Dir.World(First(t)), p = Up + Hold(t);
                RealPlumbing.Along(k, RealPlumbing.Galva, p, d).Turn(24, (-0.014f, r), (-0.014f, r + 0.004f), (0.014f, r + 0.004f), (0.014f, r));
                k.On(RealPlumbing.Galva, p, X, Z, Y).Plate(Mold.Rect(0.03f, 0.03f, 0.004f), r + 0.002f, r + 0.008f, 0.001f, 1);
                k.On(RealPlumbing.Bolt, p, X, Z, Y).Nut(r + 0.008f, 0.018f, 0.012f);
            }
        }

        static void Paint(Link k, Tube t, List<Leg> legs)
        {
            float r = radius[(int)t.kind];
            for (int i = 0; i < legs.Count; i++)
            {
                var leg = legs[i].p;
                if (t.kind == TubeKind.Plástico) { k.On(Ink, default, X, Y, Z).Pipe(r * 0.86f, legs[i].bend, leg); continue; }
                Vector3 d = (leg[1] - leg[0]).normalized;
                RealPlumbing.Band(k, Ink, leg[0] + d * (leg[0] == Up ? 0.36f : i > 0 ? 0.28f : leg[leg.Length - 1].y < Riser + 0.2f && leg.Length > 3 ? 0.26f : 0.13f), d, r, 0.09f);
            }
        }

        // ---------- Bomba ----------

        /// <summary>Nome da coluna de tinta do visor. Encolhe para baixo, conforme o que há no tambor.</summary>
        internal const string Gauge = "Nível da tinta";

        /// <summary>Monta a bomba: tabuleiro, tambor de tinta, bomba com motor e o tubo que sobe. Devolve o que leva a cor da tinta.</summary>
        public static MeshRenderer[] Pump(Transform root)
        {
            var g = new Part.Group();
            Part.Get("Bomba de tinta", Station).Show(root, g);
            var ink = Part.Get("Bomba de tinta, tinta", k =>
            {
                k.On(Ink, Drum, X, Z, Y).Turn(56, (0.34f, Wide), (0.34f, Wide + 0.0016f), (0.52f, Wide + 0.0016f), (0.52f, Wide));
                RealPlumbing.Band(k, Ink, Y * 1.25f, Y, RealPlumbing.R, 0.12f);
                RealPlumbing.Band(k, Ink, new Vector3(0.36f, 0.62f, -0.13f), Y, 0.019f, 0.08f);
                RealPlumbing.Drips(k, Ink, new Vector3(0.12f, Tray, -0.12f), 0.5f, 0.5f, 26, 7);
            }).Show(root, g);
            var level = Part.Get("Bomba de tinta, nível", k => k.On(Ink, default, X, Z, Y).Turn(16, (0, 0), (0, 0.011f), (SightTall, 0.011f), (SightTall, 0))).Show(root, g);
            (level.name, level.localPosition) = (Gauge, Sight);
            g.Close(root.gameObject);
            var paint = new List<MeshRenderer>(ink.GetComponentsInChildren<MeshRenderer>());
            paint.AddRange(level.GetComponentsInChildren<MeshRenderer>());
            foreach (var r in paint) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return paint.ToArray();
        }

        const float Tray = 0.005f, Wide = 0.235f, Lid = 0.86f;
        static readonly Vector3 Drum = new Vector3(-0.2f, Tray, 0.19f);
        /// <summary>O fundo do visor, à frente do tambor e por baixo do rótulo, e a altura dele.</summary>
        const float SightTall = 0.54f;
        static readonly Vector3 Sight = Drum + new Vector3(0, 0.08f, -Wide - 0.03f);

        static void Station(Link k)
        {
            const float r = RealPlumbing.R, thin = 0.019f, axle = Tray + RealPlumbing.Axle;
            RealPlumbing.Tray(k, default, 0.94f, 0.94f, 0.07f);
            // Tambor de chapa com duas nervuras, rebordos e tampa.
            k.On(RealPlumbing.Grey, Drum, X, Z, Y).Turn(56, (0.004f, 0), (0.004f, Wide - 0.006f), (0.006f, Wide + 0.005f), (0.018f, Wide + 0.005f), (0.022f, Wide),
                (0.262f, Wide), (0.272f, Wide + 0.008f), (0.29f, Wide + 0.008f), (0.3f, Wide), (0.562f, Wide), (0.572f, Wide + 0.008f), (0.59f, Wide + 0.008f), (0.6f, Wide),
                (Lid - 0.02f, Wide), (Lid - 0.016f, Wide + 0.005f), (Lid - 0.002f, Wide + 0.005f), (Lid, Wide - 0.002f), (Lid - 0.012f, Wide - 0.012f), (Lid - 0.012f, 0));
            k.On(RealPlumbing.Metal, Drum, X, Z, Y).Turn(56, (Lid - 0.03f, Wide + 0.005f), (Lid - 0.028f, Wide + 0.011f), (Lid - 0.006f, Wide + 0.011f), (Lid - 0.004f, Wide + 0.005f));
            k.On(RealPlumbing.Sign, Drum + new Vector3(0, 0.7f, -Wide - 0.001f), X, Y, -Z).Label(default, 0.12f, 0.06f, 0, new Rect(0.5f, 0, 0.5f, 0.5f));

            // Visor do nível: uma régua escura e um tubo de vidro entre duas pontas de metal.
            k.On(RealPlumbing.Dark, Sight + new Vector3(0, SightTall / 2, 0.0145f), X, Y, -Z).Plate(Mold.Rect(0.05f, SightTall + 0.05f, 0.008f), -0.008f, 0, 0.001f, 0.5f);
            k.On(RealPlumbing.Pane, Sight, X, Z, Y).Turn(20, (0, 0.0135f), (SightTall, 0.0135f));
            foreach (float y in new[] { -0.018f, SightTall })
                k.On(RealPlumbing.Metal, Sight + Y * y, X, Z, Y).Turn(20, (0, 0), (0, 0.015f), (0.002f, 0.017f), (0.016f, 0.017f), (0.018f, 0.015f), (0.018f, 0));

            // A bomba, com a boca da esquerda virada para o tubo que sobe e a outra para o tambor.
            Vector3 p = new Vector3(0.19f, Tray, -0.13f);
            RealPlumbing.Pump(k, p, -Z);
            k.On(RealPlumbing.Steel, default, X, Y, Z).Pipe(r, 0.05f, new Vector3(p.x - RealPlumbing.Mouth, axle, p.z), new Vector3(0, axle, p.z), new Vector3(0, axle, 0), new Vector3(0, Riser, 0));
            RealPlumbing.Flange(k, Y * 0.42f, Y);
            RealPlumbing.BallValve(k, Y * 1.02f, Y, -Z, X, r);
            RealPlumbing.Flange(k, Y * 1.55f, Y);

            // O tubo que chupa: sobe ao lado, passa por cima e desce pela boca do tambor.
            Vector3 bung = Drum + new Vector3(0.06f, 0, 0.02f);
            float over = Tray + Lid + 0.13f, side = 0.36f;
            k.On(RealPlumbing.Steel, default, X, Y, Z).Pipe(thin, 0.05f, new Vector3(p.x + RealPlumbing.Mouth, axle, p.z), new Vector3(side, axle, p.z), new Vector3(side, over, p.z), new Vector3(side, over, bung.z), new Vector3(bung.x, over, bung.z), new Vector3(bung.x, Lid - 0.03f, bung.z));
            RealPlumbing.Flange(k, new Vector3(side, 0.45f, p.z), Y, thin);
            k.On(RealPlumbing.Metal, bung, X, Z, Y).Turn(24, (Lid - 0.012f, 0.042f), (Lid + 0.012f, 0.042f), (Lid + 0.014f, 0.034f), (Lid + 0.03f, 0.03f), (Lid + 0.032f, thin));
            // Um braço que segura o tubo que sobe ao tambor.
            RealPlumbing.Clamp(k, Y * 0.72f, Y, new Vector3(Drum.x * 0.16f, 0.72f, Drum.z * 0.16f));
        }
    }
}
