using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Cabine de pintura (ver Conceitos/tinta-3-robo.jpg): caixa fechada de vidro com cortinas de tiras nas duas bocas,
    /// robô com pistola, filtro, conduta para o teto e um transportador de pinos. Ocupa 2 por 2 células: a peça anda para
    /// +Z em x = 0, o robô está em x = -1 e a porta em x = +0,5.
    /// Inteira só existe na zona de testes (Factory.exe -tapete-real). A do jogo (Booth) usa as mesmas partes, com o braço das
    /// outras máquinas, a boca mais alta e o telhado de vidro.
    /// </summary>
    public sealed class RealBooth
    {
        const float T = BeltPath.Top, Link1 = RealSaw.Link1, Link2 = RealSaw.Link2;
        /// <summary>Caixa de vidro, pelo meio dos perfis.</summary>
        internal const float X0 = -1.475f, X1 = 0.475f, Z0 = -0.7f, Z1 = 0.975f, Floor = 0.26f, Top = 1.95f;
        /// <summary>Onde a peça para, e onde as cortinas estão penduradas.</summary>
        public const float Spot = 0.12f;
        const float Hinge = 0.845f, Wide = 0.045f;
        /// <summary>Sítio do telhado onde o tubo da tinta encaixa.</summary>
        public static readonly Vector3 Inlet = new Vector3(-0.2f, Top + 0.07f, 0.72f);
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward, Foot = RealSaw.Foot, Shoulder = RealSaw.Shoulder;
        static readonly int[] Sides = { -1, 1 };
        const string Dark = RealPlumbing.Dark, Steel = RealPlumbing.Metal, Bolt = RealPlumbing.Bolt, Galva = RealPlumbing.Galva, Black = "RealBlack", Alu = "RealAlu",
            Yellow = RealPlumbing.Yellow, Rubber = RealPlumbing.Rubber, Brass = RealPlumbing.Brass, Pane = RealPlumbing.Pane, Speck = "RealSpeck", Orange = "RealInkOrange";

        public readonly Transform t;
        public int Triangles { get; private set; }
        /// <summary>Maior erro entre o punho e o sítio pedido. Tem de ser zero: o braço não estica.</summary>
        public float Missed { get; private set; }
        /// <summary>A pistola está a deitar tinta, e o sítio dela ao longo da linha.</summary>
        public bool Spraying { get; private set; }
        public float Gun { get; private set; }

        readonly Link turret, upper, fore, hand;
        readonly Hose main, air, cable;
        readonly Transform chain;
        readonly List<Transform> wheels = new List<Transform>();
        readonly GameObject green, amber;
        readonly Mist mist;
        readonly Material filter;
        Texture2D stained;
        float rolled;

        /// <summary>Cor da tinta que anda no ar.</summary>
        public Color Ink { set => mist.ink = value; }

        public RealBooth(Transform parent)
        {
            t = new GameObject("Cabine de pintura realista").transform;
            t.SetParent(parent, false);
            var body = new Link("Caixa", t);
            RealSaw.Pedestal(body);
            Base(body);
            Frame(body);
            Glass(body);
            Roof(body);
            Filter(body);
            Conveyor(body);
            Supply(body);
            Triangles += RealPlumbing.Finish(body);
            filter = Mats.Copy("RealFilter");
            foreach (var r in body.t.GetComponentsInChildren<MeshRenderer>()) if (r.name == "Filter") r.sharedMaterial = filter;

            // O quadro é o da máquina de corte, num pilar dele, virado para a porta.
            var box = new Link("Quadro", t);
            box.t.localPosition = new Vector3(-0.62f, 1.06f, -0.858f);
            box.t.localRotation = Quaternion.Euler(0, 90, 0);
            RealSaw.Cabinet(box, default);
            Post(box);
            Triangles += box.Show();
            green = RealSaw.Lamp(box.t, Pal.GlowGreen, new Vector3(-0.08f, 0.31f, 0.075f));
            amber = RealSaw.Lamp(box.t, Pal.GlowWarm, new Vector3(-0.08f, 0.35f, 0.075f));

            Pins(out chain);
            foreach (float z in new[] { Z0, Z1 }) Curtain(z);

            var robot = new GameObject("Robô").transform;
            robot.SetParent(t, false);
            robot.localPosition = Foot;
            robot.localRotation = Quaternion.Euler(0, 90, 0);
            turret = new Link("Torre", robot);
            upper = new Link("Braço", turret.t);
            fore = new Link("Antebraço", turret.t);
            hand = new Link("Punho", turret.t);
            RealSaw.Turret(turret);
            RealSaw.Upper(upper);
            RealSaw.Fore(fore);
            Pistol(hand);
            foreach (var l in new[] { turret, upper, fore, hand }) Triangles += l.Show();
            main = new Hose("Mangueira", turret.t, Mats.Sample("RealHose"), 0.0215f, 2.15f, true);
            air = new Hose("Tubo de ar", turret.t, Mats.Sample("RealAir"), 0.0055f, 2.2f, false);
            cable = new Hose("Cabo", turret.t, Mats.Sample("RealHose"), 0.0075f, 1.2f, false);
            Triangles += main.Triangles + air.Triangles + cable.Triangles;

            Lamps();
            mist = new Mist(t);
            Stain(Paints.Of(Paints.Id(1, 1, 0, 0, 0)));
            Work(0);
        }

        /// <summary>O pilar e os cabos do quadro elétrico, no espaço dele.</summary>
        internal static void Post(Link box)
        {
            box.On(Dark, new Vector3(0, -1.06f, -0.052f), X, Z, Y).Plate(Mold.Rect(0.16f, 0.15f, 0.008f), 0, 0.01f, 0.0015f, 1).Plate(Mold.Rect(0.07f, 0.07f, 0.006f), 0.01f, 1.26f, 0.001f).Plate(Mold.Rect(0.074f, 0.074f, 0.006f), 1.26f, 1.265f, 0.0015f);
            foreach (int a in Sides) foreach (int b in Sides) box.On(Bolt, new Vector3(a * 0.06f, -1.05f, -0.052f + b * 0.055f), X, Z, Y).Bolt(0.017f, a + b);
            foreach (var (x, reach) in new[] { (0.01f, 0.3f), (0.07f, 0.24f), (-0.05f, 0.36f) })
                box.On("RealHose", default, X, Y, Z).Pipe(0.009f, 0.04f, new Vector3(x, -0.19f, 0.07f), new Vector3(x, -0.19f - reach, 0.07f), new Vector3(x, -0.19f - reach, -0.052f));
        }

        /// <summary>Mancha o filtro com uma cor.</summary>
        public void Stain(Color c)
        {
            stained = Stained(stained, c);
            filter.SetTexture(map, stained);
        }

        /// <summary>A textura do filtro manchado de uma cor.</summary>
        internal static Texture2D Stained(Texture2D into, Color c)
        {
            var cloth = new Color(0.86f, 0.85f, 0.82f);
            return RealInk.Compose(into, "RealFilter", m =>
            {
                var o = Color.Lerp(cloth, c, m.r * 0.8f) * (0.875f + m.g * 0.25f);
                o.a = 1;
                return o;
            });
        }

        /// <summary>O vidro do telhado.</summary>
        internal static void Skylight(Link k) =>
            k.On(Pane, new Vector3((X0 + X1) / 2, Top + 0.002f, (Z0 + Z1) / 2), X, Z, Y).Label(default, X1 - X0 - 0.06f, Z1 - Z0 - 0.06f, 0, new Rect(0, 0, 1, 1));

        /// <summary>Uma tira da cortina, pendurada em y = 0. Um pouco curva de lado a lado, como o plástico fica por vir em rolo.</summary>
        internal static Mesh Slat(float len, float w = 0.074f)
        {
            var rows = new Vector3[5][];
            for (int r = 0; r < 5; r++)
            {
                rows[r] = new Vector3[7];
                for (int c = 0; c < 7; c++) rows[r][c] = new Vector3((c / 6f - 0.5f) * w, -len * r / 4f, 0.0035f * (1 - Mathf.Pow(c / 3f - 1, 2)) * (0.3f + 0.7f * r / 4));
            }
            var m = new Mold().Loft(rows, _ => Z);
            foreach (int s in Sides) m.Axes(new Vector3(s * w / 2, -len / 2, 0), X, Y, Z).Plate(Mold.Rect(0.0012f, len, 0), -0.0012f, 0.0012f);
            return m.Mesh("Tira");
        }

        /// <summary>As duas lâmpadas compridas do teto.</summary>
        internal static Mesh Tubes()
        {
            var m = new Mold();
            foreach (float x in new[] { 0.16f, -0.52f }) m.Axes(new Vector3(x, Top - 0.047f, (Z0 + Z1) / 2), X, Z, -Y).Plate(Mold.Rect(0.056f, 1.2f, 0.008f), 0, 0.009f, 0.004f);
            return m.Mesh("Luzes");
        }

        // ---------- Caixa ----------

        internal static void Base(Link k)
        {
            const float h = 0.14f, mid = Floor - h / 2;
            var beam = Mold.Rect(0.05f, h, 0.006f);
            var size = new Vector2(0.05f, h);
            foreach (float x in new[] { X0, X1 }) RealControl.Bar(k, Dark, new Vector3(x, mid, Z0 - 0.025f), new Vector3(x, mid, Z1 + 0.025f), Y, beam, size, false);
            foreach (float z in new[] { Z0, Z1 }) RealControl.Bar(k, Dark, new Vector3(X0 + 0.025f, mid, z), new Vector3(X1 - 0.025f, mid, z), Y, beam, size, false);
            foreach (float x in new[] { X0 + 0.02f, X1 - 0.02f })
                foreach (float z in new[] { Z0 + 0.03f, (Z0 + Z1) / 2, Z1 - 0.03f }) RealControl.Foot(k, new Vector3(x, 0, z), Floor - h);
            foreach (float z in new[] { Z0 + 0.03f, Z1 - 0.03f })
                foreach (int a in Sides) k.On(Bolt, new Vector3(X1 + 0.025f, mid + a * 0.04f, z), Z, Y, X).Bolt(0.015f, a);
            // Chão da caixa, já todo borrifado, com a gola por onde passa o pedestal.
            k.On("RealBed", new Vector3((X0 + X1) / 2, Floor, (Z0 + Z1) / 2), X, Z, Y).Plate(Mold.Rect(X1 - X0, Z1 - Z0, 0), -0.004f, 0.002f);
            k.On(Galva, new Vector3(Foot.x, Floor, 0), X, Z, Y).Plate(Mold.Rect(0.47f, 0.47f, 0.012f), 0.002f, 0.016f, 0.002f, 1);
            for (int i = 0; i < 2; i++)
                k.On(Speck, new Vector3(i == 0 ? -0.02f : -1, Floor + 0.0026f, (Z0 + Z1) / 2), X, Z, Y).Label(default, 0.94f, Z1 - Z0 - 0.05f, 0, new Rect(i * 0.3f, 0.02f, 0.94f, i == 0 ? 0.12f : 0.3f));
            RealPlumbing.Drips(k, Orange, new Vector3(0, Floor + 0.002f, Spot), 0.66f, 0.9f, 60, 5);
        }

        internal static void Frame(Link k, float Hinge = Hinge)
        {
            var post = RealControl.Extrusion(Wide, Wide, 1, 1);
            var size = Vector2.one * Wide;
            void Bar(Vector3 a, Vector3 b, Vector3 up) => RealControl.Bar(k, Black, a, b, up, post, size, false);
            const float h = Wide / 2, low = Floor + h, high = Top - h;
            foreach (float x in new[] { X0, X1 })
            {
                foreach (float z in new[] { Z0, Z1 }) Bar(new Vector3(x, Floor, z), new Vector3(x, Top, z), Z);
                foreach (float y in new[] { low, high }) Bar(new Vector3(x, y, Z0 + h), new Vector3(x, y, Z1 - h), Y);
            }
            foreach (float z in new[] { Z0, Z1 })
            {
                foreach (float y in new[] { low, high }) Bar(new Vector3(X0 + h, y, z), new Vector3(X1 - h, y, z), Y);
                // Boca por onde passa a peça: pilar, verga e a chapa por baixo do transportador.
                Bar(new Vector3(Mouth, Floor + Wide, z), new Vector3(Mouth, Top - Wide, z), Z);
                Bar(new Vector3(Mouth + h, Hinge + 0.035f, z), new Vector3(X1 - h, Hinge + 0.035f, z), Y);
                k.On(Galva, new Vector3((Mouth + X1) / 2, (Floor + Wide + Sill) / 2, z), X, Y, Z).Plate(Mold.Rect(X1 - Mouth - Wide, Sill - Floor - Wide, 0), -0.002f, 0.002f, 0.0005f, 1);
                // Calha que aperta as tiras, com parafusos.
                float o = Mathf.Sign(z);
                k.On(Galva, new Vector3((Mouth + X1) / 2, Hinge + 0.004f, z + o * 0.011f), X, Y, Z * o).Plate(Mold.Rect(X1 - Mouth - Wide - 0.004f, 0.03f, 0.003f), 0, 0.004f, 0.001f, 1);
                for (int i = 0; i < 6; i++) k.On(Bolt, new Vector3(Mathf.Lerp(Mouth + 0.06f, X1 - 0.06f, i / 5f), Hinge + 0.004f, z + o * 0.015f), X, Y, Z * o).Bolt(0.0095f, i);
            }
            Bar(new Vector3(X1, Floor + Wide, Door), new Vector3(X1, Top - Wide, Door), Z);

            // Cantos amarelos, nas faces da frente, dos topos e de trás.
            foreach (int a in Sides)
                foreach (int b in Sides)
                    foreach (int c in Sides)
                    {
                        Vector3 p = new Vector3(a < 0 ? X0 : X1, b < 0 ? Floor + 0.034f : Top - 0.034f, c < 0 ? Z0 : Z1);
                        foreach (bool end in new[] { false, true })
                        {
                            Vector3 o = end ? Z * c : X * a, w = end ? X * -a : Z * -c;
                            // As da frente ficam dentro da célula: só sobram 2 mm.
                            Vector3 at = p + o * h + w * 0.022f;
                            k.On(Yellow, at, w, Y, o).Plate(Mold.Rect(0.092f, 0.092f, 0.006f), -0.001f, 0.0025f, 0.001f, 1);
                            foreach (var q in new[] { new Vector2(-0.022f, 0.026f * b), new Vector2(0.026f, 0.026f * b), new Vector2(-0.022f, -0.026f * b) })
                                k.On(Bolt, at + w * q.x + Y * q.y + o * 0.0015f, w, Y, o).Turn(14, (0, 0.0068f), (0.0018f, 0.006f), (0.0018f, 0.003f), (0.0008f, 0.003f), (0.0008f, 0));
                        }
                    }

            // Porta: caixilho de alumínio, dobradiças e puxador.
            float z0 = Door + 0.027f, z1 = Z1 - 0.027f, y0 = Floor + Wide + 0.006f, y1 = Top - Wide - 0.006f;
            var thin = Mold.Rect(0.022f, 0.026f, 0.002f);
            foreach (float z in new[] { z0 + 0.011f, z1 - 0.011f }) RealControl.Bar(k, Alu, new Vector3(X1, y0, z), new Vector3(X1, y1, z), X, thin, size, false);
            foreach (float y in new[] { y0 + 0.011f, y1 - 0.011f }) RealControl.Bar(k, Alu, new Vector3(X1, y, z0 + 0.022f), new Vector3(X1, y, z1 - 0.022f), X, thin, size, false);
            foreach (float y in new[] { 0.5f, 1.1f, 1.7f })
            {
                k.On(Dark, new Vector3(X1 + 0.0135f, y, Z1 - 0.028f), Z, Y, X).Plate(Mold.Rect(0.05f, 0.075f, 0.004f), 0, 0.005f, 0.001f, 1);
                k.On(Dark, new Vector3(X1 + 0.018f, y - 0.036f, Z1 - 0.026f), X, Z, Y).Turn(14, (0, 0), (0, 0.006f), (0.072f, 0.006f), (0.072f, 0));
                foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(X1 + 0.0185f, y + b * 0.024f, Z1 - 0.028f + a * 0.016f), Z, Y, X).Turn(12, (0, 0.0055f), (0.0015f, 0.005f), (0.0015f, 0));
            }
            float grip = Door + 0.06f;
            k.On("RealInkBlack", default, X, Y, Z).Pipe(0.0095f, 0.02f, new Vector3(X1 + 0.004f, 1, grip), new Vector3(X1 + 0.0145f + 0.03f, 1, grip), new Vector3(X1 + 0.0445f, 1.2f, grip), new Vector3(X1 + 0.004f, 1.2f, grip));
            foreach (float y in new[] { 1, 1.2f }) k.On("RealInkBlack", new Vector3(X1 + 0.013f, y, grip), Z, Y, X).Turn(18, (0, 0.018f), (0.004f, 0.018f), (0.006f, 0.015f), (0.006f, 0));
            k.On(RealPlumbing.Sign, new Vector3(X1 + 0.0237f, 1.55f, Door), Z, Y, X).Label(default, 0.034f, 0.034f, 0, new Rect(0, 0, 0.5f, 1));
        }

        /// <summary>Pilar ao lado da boca, montante da porta, e altura da chapa por baixo do transportador.</summary>
        internal const float Mouth = -0.34f, Door = 0.42f, Sill = T - 0.075f;

        internal static void Glass(Link k, float Hinge = Hinge)
        {
            const float g = 0.02f, low = Floor + Wide - 0.004f, high = Top - Wide + 0.004f;
            int n = 0;
            // Vidro de a até b e de y0 até y1, num plano. in = para dentro da caixa.
            void Sheet(Vector3 a, Vector3 b, float y0, float y1, Vector3 inward)
            {
                Vector3 w = b - a, c = (a + b) / 2 + Y * ((y0 + y1) / 2);
                float len = w.magnitude;
                w /= len;
                k.On(Pane, c, w, Y, -inward).Label(default, len, y1 - y0, 0, new Rect(0, 0, 1, 1));
                // Borracha à volta do vidro.
                foreach (int s in Sides)
                {
                    k.On(Rubber, c + w * (s * (len / 2 - 0.003f)), w, Y, inward).Plate(Mold.Rect(0.008f, y1 - y0, 0), -0.005f, 0.005f);
                    k.On(Rubber, c + Y * (s * ((y1 - y0) / 2 - 0.003f)), w, Y, inward).Plate(Mold.Rect(len, 0.008f, 0), -0.005f, 0.005f);
                }
                // Salpicos do lado de dentro: mais em baixo. Veem-se dos dois lados do vidro.
                float tall = Mathf.Min(y1, 1.5f) - y0;
                if (tall < 0.3f) return;
                var part = new Rect(n++ * 0.37f, 0.2f + Mathf.Max(0, (y0 - low) / 1.5f), len / 1.1f, tall / 1.5f);
                foreach (int s in Sides) k.On(Speck, c + inward * 0.003f + Y * (y0 + tall / 2 - c.y), w, Y, inward * s).Label(default, len - 0.02f, tall, 0, part);
            }
            Sheet(new Vector3(X1, 0, Z0 + g), new Vector3(X1, 0, Door - g), low, high, -X);
            Sheet(new Vector3(X1, 0, Door + 0.045f), new Vector3(X1, 0, Z1 - 0.045f), Floor + Wide + 0.026f, Top - Wide - 0.026f, -X);
            Sheet(new Vector3(X0, 0, Z0 + g), new Vector3(X0, 0, Z1 - g), low, high, X);
            foreach (float z in new[] { Z0, Z1 })
            {
                Vector3 inward = z < 0 ? Z : -Z;
                Sheet(new Vector3(X0 + g, 0, z), new Vector3(Mouth - g, 0, z), low, high, inward);
                Sheet(new Vector3(Mouth + g, 0, z), new Vector3(X1 - g, 0, z), Hinge + 0.055f, high, inward);
            }
        }

        /// <param name="open">Telhado de vidro, para se ver pintar de cima.</param>
        /// <summary>Por onde sobe a conduta: o Overhead continua-a até à cobertura.</summary>
        internal static readonly Vector2 Flue = new Vector2(-0.78f, 0.1f);
        internal static void Roof(Link k, float until = RealPlumbing.Roof, bool open = false)
        {
            Vector3 c = new Vector3((X0 + X1) / 2, Top, (Z0 + Z1) / 2);
            float w = X1 - X0 + Wide, d = Z1 - Z0 + Wide;
            if (!open) k.On(Galva, c, X, Z, Y).Plate(Mold.Rect(w, d, 0.004f), 0, 0.004f, 0.001f, 1);
            else
            {
                // Aros à volta do vidro, e uma travessa de cada lado da conduta e do tubo da tinta.
                foreach (int s in Sides)
                {
                    k.On(Galva, c + X * (s * (w / 2 - 0.03f)), X, Z, Y).Plate(Mold.Rect(0.06f, d, 0.004f), 0, 0.004f, 0.001f, 1);
                    k.On(Galva, c + Z * (s * (d / 2 - 0.03f)), X, Z, Y).Plate(Mold.Rect(w - 0.12f, 0.06f, 0.004f), 0, 0.004f, 0.001f, 1);
                    k.On(Galva, new Vector3(-0.78f + s * 0.2f, Top, c.z), X, Z, Y).Plate(Mold.Rect(0.05f, d - 0.1f, 0.003f), 0, 0.005f, 0.001f, 1);
                }
                k.On(Galva, new Vector3(Inlet.x, Top, (Inlet.z + Z1 - 0.05f) / 2), X, Z, Y).Plate(Mold.Rect(0.14f, Z1 - Inlet.z + 0.08f, 0.006f), 0, 0.004f, 0.001f, 1);
            }
            // Rebordo e nervuras da chapa, com rebites.
            foreach (int s in Sides)
            {
                k.On(Galva, c + X * (s * (w / 2 - 0.02f)), X, Y, Z).Plate(Mold.Rect(0.03f, 0.026f, 0.002f), -d / 2 + 0.005f, d / 2 - 0.005f, 0.001f, 1);
                k.On(Galva, c + Z * (s * (d / 2 - 0.02f)), Z, Y, X).Plate(Mold.Rect(0.03f, 0.026f, 0.002f), -w / 2 + 0.036f, w / 2 - 0.036f, 0.001f, 1);
                for (int i = 0; i < 14; i++) k.On(Bolt, c + new Vector3(s * (w / 2 - 0.02f), 0.013f, (i / 13f - 0.5f) * (d - 0.08f)), X, Z, Y).Turn(10, (0, 0.006f), (0.002f, 0.005f), (0.003f, 0));
                for (int i = 0; i < 16; i++) k.On(Bolt, c + new Vector3((i / 15f - 0.5f) * (w - 0.1f), 0.013f, s * (d / 2 - 0.02f)), X, Z, Y).Turn(10, (0, 0.006f), (0.002f, 0.005f), (0.003f, 0));
            }
            // Conduta de extração até ao teto, com cintas.
            Vector3 p = new Vector3(Flue.x, Top, Flue.y);
            k.On(Galva, p, X, Z, Y).Plate(Mold.Rect(0.46f, 0.46f, 0.012f), 0.004f, 0.012f, 0.002f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, p + new Vector3(a * 0.205f, 0.012f, b * 0.205f), X, Z, Y).Bolt(0.017f, a + b);
            const float r = 0.18f;
            float end = until - Top;
            var duct = new List<(float, float)> { (0.012f, r + 0.02f), (0.02f, r + 0.02f), (0.022f, r) };
            for (float y = 0.1f; y < end - 0.1f; y += 0.1f)
            {
                bool joint = Mathf.RoundToInt(y * 10) % 8 == 2;
                float h = joint ? 0.014f : 0.0035f, o = joint ? 0.007f : 0.0022f;
                duct.AddRange(new[] { (y - h, r), (y - h * 0.7f, r + o), (y + h * 0.7f, r + o), (y + h, r) });
            }
            duct.AddRange(new[] { (end - 0.03f, r), (end - 0.028f, r + 0.05f), (end, r + 0.05f) });
            k.On(Galva, p, X, Z, Y).Turn(56, duct.ToArray());
        }

        /// <summary>Filtro de pregas na parede de trás, num caixilho, manchado de laranja.</summary>
        internal static void Filter(Link k)
        {
            const float x = X0 + 0.04f, z0 = 0.3f, z1 = 0.92f, y0 = 0.56f, y1 = 1.66f, deep = 0.045f;
            const int pleats = 15, per = 6;
            var rows = new List<Vector3[]>();
            for (int i = 0; i <= 8; i++)
            {
                var row = new Vector3[pleats * per + 1];
                for (int j = 0; j < row.Length; j++)
                {
                    float u = j / (float)per, f = Mathf.Abs(Mathf.Repeat(u, 1) - 0.5f) * 2, y = Mathf.Lerp(y0, y1, i / 8f);
                    // As pregas não são todas iguais nem bem direitas.
                    float lean = 0.0035f * Mathf.Sin(y * 5 + Mathf.Floor(u + 0.5f) * 2.1f);
                    row[j] = new Vector3(x + 0.012f + deep * Mathf.SmoothStep(0, 1, 1 - f), y, Mathf.Lerp(z0, z1, j / (float)(row.Length - 1)) + lean);
                }
                rows.Add(row);
            }
            k.On("RealFilter", default, X, Y, Z).Loft(rows.ToArray(), _ => X, false, (i, j) => new Vector2(j / (float)(pleats * per), i / 8f));
            k.On(Galva, new Vector3(x, (y0 + y1) / 2, (z0 + z1) / 2), Z, Y, X).Plate(Mold.Rect(z1 - z0 + 0.05f, y1 - y0 + 0.05f, 0.004f), 0, 0.006f);
            foreach (int s in Sides)
            {
                k.On(Galva, new Vector3(x, (y0 + y1) / 2 + s * ((y1 - y0) / 2 + 0.012f), (z0 + z1) / 2), Z, Y, X).Plate(Mold.Rect(z1 - z0 + 0.09f, 0.06f, 0.004f), 0.004f, deep + 0.022f, 0.002f, 1);
                k.On(Galva, new Vector3(x, (y0 + y1) / 2, (z0 + z1) / 2 + s * ((z1 - z0) / 2 + 0.012f)), Z, Y, X).Plate(Mold.Rect(0.03f, y1 - y0, 0.004f), 0.004f, deep + 0.02f, 0.002f, 1);
                for (int i = 0; i < 4; i++) k.On(Bolt, new Vector3(x + deep + 0.022f, (y0 + y1) / 2 + s * ((y1 - y0) / 2 + 0.018f), Mathf.Lerp(z0 + 0.03f, z1 - 0.03f, i / 3f)), Z, Y, X).Bolt(0.012f, i);
            }
            // Barras que o prendem aos perfis de cima e de baixo.
            foreach (float z in new[] { z0 + 0.06f, z1 - 0.06f }) k.On(Galva, new Vector3(x - 0.004f, (Floor + Top) / 2, z), Z, Y, X).Plate(Mold.Rect(0.034f, Top - Floor - Wide * 2 + 0.01f, 0.002f), -0.008f, 0.001f, 0.0006f);
        }

        // ---------- Transportador de pinos ----------

        const float Rail = 0.045f;
        internal const float Pitch = 0.04f, Wheel = Pitch * 5 / (Mathf.PI * 2), Reach = Pitch * 23.5f, Deck = T - 0.0075f;

        /// <param name="mid">Meio do transportador, ao longo da linha.</param>
        internal static void Conveyor(Link k, float mid = 0)
        {
            foreach (int s in Sides)
            {
                foreach (int e in Sides)
                    k.On(Galva, new Vector3(s * Rail + e * 0.0135f, Deck - Wheel - 0.002f, mid), Z, Y, X).Plate(Mold.Round(8, (-Reach - 0.03f, -0.028f, 0.027f), (Reach + 0.03f, -0.028f, 0.027f), (Reach + 0.03f, 0.028f, 0.027f), (-Reach - 0.03f, 0.028f, 0.027f)), -0.002f, 0.002f, 0.0006f, 1);
                foreach (int e in Sides)
                    k.On(Bolt, new Vector3(s * (Rail + 0.0155f), Deck - Wheel, mid + e * Reach), Z, Y, X * s).Bolt(0.014f, e);
            }
            // Veios das rodas, travessas e pés. Só há pés dentro da caixa.
            foreach (int e in Sides) k.On(Steel, new Vector3(0, Deck - Wheel, mid + e * Reach), Y, Z, X).Turn(16, (-Rail - 0.02f, 0), (-Rail - 0.02f, 0.006f), (Rail + 0.02f, 0.006f), (Rail + 0.02f, 0));
            foreach (float z in new[] { -0.42f, 0.16f, 0.74f })
            {
                k.On(Galva, new Vector3(0, Deck - Wheel - 0.042f, z), Z, Y, X).Plate(Mold.Rect(0.034f, 0.026f, 0.004f), -0.16f, 0.16f, 0.001f, 1);
                foreach (int s in Sides)
                {
                    k.On(Steel, new Vector3(s * 0.135f, 0, z), X, Z, Y).Turn(18, (Floor + 0.002f, 0), (Floor + 0.002f, 0.034f), (Floor + 0.008f, 0.034f), (Floor + 0.01f, 0.011f), (Deck - Wheel - 0.052f, 0.011f));
                    k.On(Bolt, new Vector3(s * 0.135f, Deck - Wheel - 0.029f, z), X, Z, Y).Bolt(0.014f, z);
                    k.On(Bolt, new Vector3(s * 0.135f, Floor + 0.008f, z), X, Z, Y).Bolts(3, 0.0245f, 0, 0.009f, z);
                }
            }
            // Motor da corrente, do lado do robô.
            Vector3 m = new Vector3(-0.1f, Deck - Wheel, 0.82f);
            k.On(Dark, m, Z, Y, -X).Plate(Mold.Rect(0.07f, 0.07f, 0.008f), -0.035f, 0.02f, 0.003f, 1).Turn(28, (0.02f, 0.03f), (0.12f, 0.03f), (0.126f, 0.025f), (0.126f, 0));
            k.On(Bolt, m - X * 0.02f, Z, Y, -X).Bolts(4, 0.041f, 0, 0.008f, 0.785f);
        }

        static void Link1Of(Mold m, Vector3 c, Vector3 fwd, Vector3 up, bool pin)
        {
            m.Axes(c, X, fwd, up).Plate(Mold.Rect(0.013f, Pitch - 0.006f, 0.003f), -0.005f, 0, 0.0008f, 1);
            if (pin) m.Turn(8, (0, 0.0035f), (0.0035f, 0.0025f), (0.0065f, 0.0006f), (0.0065f, 0));
        }

        /// <summary>Os elos direitos das duas correntes, por cima e por baixo.</summary>
        internal static void Links(Mold m)
        {
            int count = Mathf.RoundToInt(Reach * 2 / Pitch);
            foreach (int s in Sides)
                for (int i = 0; i < count; i++)
                {
                    Link1Of(m, new Vector3(s * Rail, Deck, -Reach + i * Pitch), Z, Y, true);
                    Link1Of(m, new Vector3(s * Rail, Deck - Wheel * 2, -Reach + i * Pitch), Z, -Y, false);
                }
        }

        /// <summary>As rodas de uma ponta, com os elos que dão a volta.</summary>
        internal static void Ring(Mold m)
        {
            foreach (int s in Sides)
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.PI * 2 / 5;
                    Vector3 o = Y * Mathf.Cos(a) + Z * Mathf.Sin(a);
                    Link1Of(m, X * (s * Rail) + o * Wheel, Vector3.Cross(X, o), o, true);
                    m.Axes(X * (s * Rail), Z, Y, X).Turn(20, (-0.004f, 0), (-0.004f, Wheel - 0.006f), (0.004f, Wheel - 0.006f), (0.004f, 0));
                }
        }

        /// <summary>Elos com pinos. A corrente anda um passo e volta atrás: como são todos iguais, não se nota.</summary>
        void Pins(out Transform run)
        {
            var top = new Mold();
            Links(top);
            run = top.Show("Corrente", t, Mats.Sample(Bolt)).transform;
            Triangles += top.Triangles;
            foreach (int e in Sides)
            {
                var ring = new Mold();
                Ring(ring);
                var w = ring.Show("Roda", t, Mats.Sample(Bolt)).transform;
                w.localPosition = new Vector3(0, Deck - Wheel, e * Reach);
                wheels.Add(w);
                Triangles += ring.Triangles;
            }
        }

        // ---------- Cortinas ----------

        sealed class Strip
        {
            public Transform t;
            public float x, z, a, v;
        }

        readonly List<Strip> strips = new List<Strip>();
        const float Long = Hinge - T - 0.012f;

        void Curtain(float z)
        {
            const float w = 0.074f;
            int n = 13;
            Mesh lone = null, full = null;
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(Mouth + 0.062f, X1 - 0.062f, i / (n - 1f));
                // As que ficam de lado vão até à chapa; as do meio param por cima da corrente.
                bool mid = Mathf.Abs(x) < 0.105f;
                float len = mid ? Long : Hinge - Sill - 0.004f;
                var go = new GameObject("Tira").transform;
                go.SetParent(t, false);
                go.localPosition = new Vector3(x, Hinge, z + (i % 2 - 0.5f) * 0.007f);
                var mesh = mid ? lone : full;
                if (!mesh)
                {
                    // Um pouco curva de lado a lado, como o plástico fica por vir em rolo.
                    var rows = new Vector3[5][];
                    for (int r = 0; r < 5; r++)
                    {
                        rows[r] = new Vector3[7];
                        for (int c = 0; c < 7; c++) rows[r][c] = new Vector3((c / 6f - 0.5f) * w, -len * r / 4f, 0.0035f * (1 - Mathf.Pow(c / 3f - 1, 2)) * (0.3f + 0.7f * r / 4));
                    }
                    var m = new Mold().Loft(rows, _ => Z);
                    foreach (int s in Sides) m.Axes(new Vector3(s * w / 2, -len / 2, 0), X, Y, Z).Plate(Mold.Rect(0.0012f, len, 0), -0.0012f, 0.0012f);
                    var shown = m.Show("Strip", go, Mats.Sample("RealStrip"));
                    mesh = shown.GetComponent<MeshFilter>().sharedMesh;
                    if (mid) lone = mesh; else full = mesh;
                    Triangles += m.Triangles * n;
                }
                else Kit.Show("Strip", go, mesh, Mats.Sample("RealStrip"));
                go.GetComponentInChildren<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                strips.Add(new Strip { t = go, x = x, z = z });
            }
        }

        readonly List<(float back, float front, float wide, float tall)> passing = new List<(float, float, float, float)>();

        /// <summary>Uma peça que está na cabine ou perto dela, para as tiras se desviarem. Diz-se antes de cada Tick.</summary>
        public void Pass(float mid, float half, float wide, float tall) => passing.Add((mid - half, mid + half, wide, tall));

        void Swing(float dt)
        {
            foreach (var s in strips)
            {
                float push = 0;
                foreach (var (back, front, wide, tall) in passing)
                {
                    if (Mathf.Abs(s.x) > wide + 0.036f || front < s.z) continue;
                    float drop = Hinge - T - tall, most = Mathf.Acos(Mathf.Min(1, drop / Long));
                    // A tira encosta à frente da peça, escorrega por cima dela e cai quando ela acaba.
                    if (back < s.z + Long * Mathf.Sin(most)) push = Mathf.Max(push, Mathf.Min(most, Mathf.Atan((front - s.z) / drop)));
                }
                s.v += (-s.a * 70 - s.v * 3.2f) * dt;
                s.a += s.v * dt;
                if (s.a < push) { s.a = push; s.v = 0; }
                s.t.localRotation = Quaternion.Euler(-s.a * Mathf.Rad2Deg, 0, 0);
            }
            passing.Clear();
        }

        // ---------- Tinta que entra, luzes ----------

        /// <summary>Entradas de tinta no telhado: a primeira é Inlet, já ligada, e há lugar para mais duas, ainda tapadas.</summary>
        public const int Inlets = 3;
        /// <summary>Uma em cada célula da cabine, menos na da conduta: assim cada tubo tem a sua.</summary>
        public static Vector3 InletAt(int i) => Inlet - (i == 1 ? X : i == 2 ? Z : Vector3.zero);

        /// <summary>A segunda e a terceira entradas: a mesma flange, e um tubo por dentro até ao da primeira.</summary>
        internal static void Spares(Link k)
        {
            const float thin = 0.014f, y = Top - 0.085f;
            for (int i = 1; i < Inlets; i++)
            {
                Vector3 a = InletAt(i);
                float edge = i == 1 ? Z1 - 0.05f : Z0 + 0.05f;
                k.On(Galva, new Vector3(a.x, Top, (a.z + edge) / 2), X, Z, Y).Plate(Mold.Rect(0.14f, Mathf.Abs(edge - a.z) + 0.13f, 0.006f), 0, 0.004f, 0.001f, 1);
                k.On(Galva, new Vector3(a.x, Top, a.z), X, Z, Y).Turn(32, (0.003f, 0.06f), (0.01f, 0.06f), (0.012f, 0.028f), (0.03f, 0.025f), (0.06f, RealPlumbing.R));
                RealPlumbing.Flange(k, a + Y * 0.004f, Y);
            }
            Vector3 b = InletAt(1), c = InletAt(2);
            const float side = X0 + 0.11f;
            k.On(RealPlumbing.Steel, default, X, Y, Z).Pipe(thin, 0.05f, new Vector3(b.x, Top + 0.02f, b.z), new Vector3(b.x, y, b.z), new Vector3(side, y, b.z), new Vector3(side, y, -0.56f), new Vector3(-1, y, -0.56f));
            foreach (float z in new[] { 0.45f, -0.3f }) RealPlumbing.Clamp(k, new Vector3(side, y, z), Z, new Vector3(side, Top, z), thin);
            k.On(RealPlumbing.Steel, default, X, Y, Z).Pipe(thin, 0.05f, new Vector3(c.x, Top + 0.02f, c.z), new Vector3(c.x, y, c.z));
            RealPlumbing.Along(k, RealPlumbing.Metal, new Vector3(c.x, y, c.z), Z).Turn(24, (-0.03f, thin), (-0.03f, thin + 0.006f), (0.03f, thin + 0.006f), (0.03f, thin));
        }

        /// <summary>A tampa de uma entrada sem tubo, a contar da flange.</summary>
        internal static void Cap(Link k) =>
            k.On(Yellow, Y * 0.012f, X, Z, Y).Turn(28, (0, RealPlumbing.R + 0.004f), (0.022f, RealPlumbing.R + 0.004f), (0.027f, RealPlumbing.R - 0.002f), (0.027f, 0));

        /// <param name="valve">A válvula por cima do telhado. No jogo vem com o tubo, que passa mais baixo do que ela.</param>
        internal static void Supply(Link k, bool valve = true)
        {
            // Do telhado, por dentro da caixa, até ao pedestal do robô.
            Vector3 a = Inlet;
            RealPlumbing.Flange(k, a + Y * 0.004f, Y);
            k.On(Galva, new Vector3(a.x, Top, a.z), X, Z, Y).Turn(32, (0.003f, 0.06f), (0.01f, 0.06f), (0.012f, 0.028f), (0.03f, 0.025f), (0.06f, RealPlumbing.R));
            if (valve) RealPlumbing.Actuated(k, a + Y * 0.14f, Y, X);
            k.On(RealPlumbing.Steel, default, X, Y, Z).Pipe(0.014f, 0.05f, new Vector3(a.x, Top + 0.02f, a.z), new Vector3(a.x, Top - 0.085f, a.z), new Vector3(a.x, Top - 0.085f, -0.56f), new Vector3(-1.12f, Top - 0.085f, -0.56f), new Vector3(-1.12f, 0.36f, -0.56f), new Vector3(-1.12f, 0.36f, -0.2f));
            RealPlumbing.Band(k, Orange, new Vector3(-1.12f, 1.2f, -0.56f), Y, 0.014f, 0.06f);
            RealPlumbing.Band(k, Orange, new Vector3(a.x, Top - 0.085f, 0.1f), Z, 0.014f, 0.06f);
            RealPlumbing.Flange(k, new Vector3(-1.12f, 0.36f, -0.235f), Z, 0.014f);
            foreach (float y in new[] { 0.7f, 1.5f })
            {
                RealPlumbing.Clamp(k, new Vector3(-1.12f, y, -0.56f), Y, new Vector3(-1.12f, y, Z0 + 0.02f), 0.014f);
                k.On(Galva, new Vector3((X0 + Mouth) / 2, y, Z0 + 0.026f), Z, Y, X).Plate(Mold.Rect(0.006f, 0.036f, 0.001f), (X0 - Mouth) / 2 + 0.01f, (Mouth - X0) / 2 - 0.01f, 0.0008f, 1);
            }
            foreach (var p in new[] { new Vector3(a.x, Top - 0.085f, 0.45f), new Vector3(a.x, Top - 0.085f, -0.3f) }) RealPlumbing.Clamp(k, p, Z, p + Y * 0.085f, 0.014f);
        }

        void Lamps()
        {
            var glow = new Mold();
            var house = new Link("Candeeiros", t);
            foreach (float x in new[] { 0.16f, -0.52f })
            {
                Vector3 c = new Vector3(x, Top - 0.035f, (Z0 + Z1) / 2);
                house.On(Alu, c, X, Y, Z).Plate(Mold.Round(3, (-0.035f, -0.012f, 0.004f), (0.035f, -0.012f, 0.004f), (0.026f, 0.022f, 0.006f), (-0.026f, 0.022f, 0.006f)), -0.62f, 0.62f, 0.002f, 1);
                foreach (int s in Sides)
                {
                    house.On(Dark, c + Z * (s * 0.62f), X, Y, Z * s).Plate(Mold.Rect(0.074f, 0.046f, 0.006f), -0.004f, 0.012f, 0.002f);
                    house.On(Galva, c + new Vector3(0, 0.024f, s * 0.4f), X, Z, Y).Plate(Mold.Rect(0.05f, 0.03f, 0.003f), -0.004f, 0.012f, 0.001f);
                }
                glow.Axes(c - Y * 0.012f, X, Z, -Y).Plate(Mold.Rect(0.056f, 1.2f, 0.008f), 0, 0.009f, 0.004f);
            }
            Triangles += house.Show() + glow.Triangles;
            glow.Show("Luz", t, RealControl.Glowing(new Color(0.95f, 0.98f, 1) * 3, null)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lamp = new GameObject("Claridade").AddComponent<Light>();
            lamp.transform.SetParent(t, false);
            lamp.transform.localPosition = new Vector3(-0.15f, Top - 0.22f, 0.14f);
            lamp.type = LightType.Point;
            lamp.range = 2.4f;
            lamp.intensity = 1.5f;
            lamp.color = new Color(0.95f, 0.98f, 1);
            lamp.shadows = LightShadows.None;
        }

        // ---------- Robô ----------

        /// <summary>Do punho à ponta da pistola, e da ponta ao cimo da peça.</summary>
        internal const float Nose = 0.27f;
        const float Away = 0.2f;

        /// <summary>Punho com a pistola: suporte, corpo, agulha, capa de latão e as ligações da tinta e do ar.</summary>
        static void Pistol(Link k)
        {
            Wrist(k);
            Spray(k);
        }

        static void Wrist(Link k)
        {
            k.On(Yellow, default, Z, Y, X).Turn(36, (-0.044f, 0), (-0.044f, 0.044f), (-0.041f, 0.047f), (0.041f, 0.047f), (0.044f, 0.044f), (0.044f, 0));
            k.On(Yellow, default, X, Z, -Y).Cast((0, 0, RealSaw.S(0.082f, 0.088f, 0.02f)), (0.05f, 0, RealSaw.S(0.084f, 0.09f, 0.028f)), (0.08f, 0, RealSaw.S(0.088f, 0.088f, 0.04f)), (0.094f, 0, RealSaw.S(0.09f, 0.09f, 0.0445f)));
            k.On(Dark, default, X, Z, -Y).Turn(36, (0.094f, 0.047f), (0.096f, 0.049f), (0.108f, 0.049f), (0.11f, 0.044f), (0.114f, 0.044f), (0.114f, 0));
            k.On(Steel, default, X, Z, -Y).Turn(36, (0.113f, 0.04f), (0.114f, 0.046f), (0.126f, 0.046f), (0.128f, 0.044f), (0.128f, 0));
            k.On(Bolt, default, X, Z, -Y).Bolts(6, 0.037f, 0.128f, 0.0085f);
        }

        /// <summary>A pistola sem o punho, no espaço dele: a ponta fica em y = -Nose.</summary>
        internal static void Spray(Link k)
        {
            // Corpo da pistola, em duas partes apertadas.
            k.On(Alu, default, X, Z, -Y).Plate(Mold.Rect(0.05f, 0.056f, 0.01f, 4), 0.126f, 0.16f, 0.002f, 1).Plate(Mold.Rect(0.062f, 0.05f, 0.012f, 4), 0.162f, 0.198f, 0.003f, 1);
            k.On(Rubber, default, X, Z, -Y).Plate(Mold.Rect(0.052f, 0.048f, 0.01f), 0.158f, 0.164f);
            foreach (int a in Sides) k.On(Bolt, new Vector3(a * 0.018f, -0.18f, 0.025f), X, Y, Z).Bolt(0.01f, a);
            k.On(Steel, default, X, Z, -Y).Turn(30, (0.198f, 0.024f), (0.208f, 0.024f), (0.21f, 0.019f), (0.222f, 0.019f), (0.222f, 0));
            k.On(Brass, default, X, Z, -Y).Turn(32, (0.216f, 0.019f), (0.218f, 0.0225f), (0.234f, 0.0225f), (0.237f, 0.02f), (0.245f, 0.014f), (0.25f, 0.0085f), (0.258f, 0.0065f), (Nose, 0.004f), (Nose, 0))
                .Plate(Mold.Hex(0.041f, 0.2f), 0.206f, 0.216f, 0.001f, 1);
            // Orelhas da capa de ar.
            foreach (int a in Sides) k.On(Brass, new Vector3(a * 0.0165f, -0.246f, 0), X, Z, -Y).Plate(Mold.Rect(0.01f, 0.015f, 0.003f), -0.012f, 0.014f, 0.002f);
            // Botão que regula a agulha, do lado de fora.
            k.On(Steel, new Vector3(-0.03f, -0.18f, 0), Z, Y, -X).Turn(22, (0, 0.012f), (0.018f, 0.012f), (0.02f, 0.016f), (0.024f, 0.0165f), (0.04f, 0.0165f), (0.043f, 0.014f), (0.043f, 0)).Thread(0.042f, 0.06f, 0.005f);
            // Tinta: braço, joelho e a ligação de latão onde entra a mangueira.
            Vector3 inlet = new Vector3(0.075f, -0.18f, 0);
            k.On(Steel, new Vector3(0.03f, -0.18f, 0), Z, Y, X).Turn(22, (0, 0.013f), (0.03f, 0.013f));
            k.On(Steel, inlet, X, Z, Y).Plate(Mold.Rect(0.032f, 0.032f, 0.006f), -0.017f, 0.016f, 0.003f, 1);
            k.On(Brass, inlet, X, Z, Y).Plate(Mold.Hex(0.036f, 0.1f), 0.016f, 0.03f, 0.0015f, 1).Turn(24, (0.03f, 0.016f), (0.034f, 0.016f), (0.036f, 0.023f), (0.052f, 0.0235f), (0.056f, 0.0225f), (0.056f, 0));
            k.On(Steel, new Vector3(0.012f, -0.143f, 0.026f), X, Y, Z).Plate(Mold.Hex(0.015f, 0), 0, 0.014f, 0.001f, 1);
        }

        void Pose(float x, float y, float z, float pitch)
        {
            // A torre roda para o punho ir ao longo da linha; o resto do braço só vê a distância.
            float out2 = new Vector2(x - Foot.x, z).magnitude;
            turret.t.localRotation = Quaternion.Euler(0, -Mathf.Atan2(z, x - Foot.x) * Mathf.Rad2Deg, 0);
            var d = new Vector2(out2 - Shoulder.z, y - Shoulder.y);
            float far = Mathf.Clamp(d.magnitude, 0.3f, (Link1 + Link2) * 0.999f);
            float bend = Mathf.Acos((Link1 * Link1 + far * far - Link2 * Link2) / (2 * Link1 * far)), rise = Mathf.Atan2(d.y, d.x) + bend;
            var elbow = new Vector2(Mathf.Cos(rise), Mathf.Sin(rise)) * Link1;
            Vector2 rest = d - elbow;
            Missed = Mathf.Max(Missed, Mathf.Abs(rest.magnitude - Link2));
            upper.t.localPosition = Shoulder;
            upper.t.localRotation = Quaternion.Euler(90 - rise * Mathf.Rad2Deg, 0, 0);
            fore.t.localPosition = Shoulder + new Vector3(0, elbow.y, elbow.x);
            fore.t.localRotation = Quaternion.Euler(90 - Mathf.Atan2(rest.y, rest.x) * Mathf.Rad2Deg, 0, 0);
            hand.t.localPosition = Shoulder + new Vector3(0, d.y, d.x);
            hand.t.localRotation = Quaternion.Euler(pitch, 0, 0);

            Vector3 U(float a, float b, float c) => upper.t.localPosition + upper.t.localRotation * new Vector3(a, b, c);
            Vector3 F(float a, float b, float c) => fore.t.localPosition + fore.t.localRotation * new Vector3(a, b, c);
            Vector3 H(float a, float b, float c) => hand.t.localPosition + hand.t.localRotation * new Vector3(a, b, c);
            main.Set(new Vector3(-0.055f, 0.74f, -0.145f), new Vector3(-0.055f, 0.82f, -0.15f), U(-0.055f, 0.19f, -0.125f), U(-0.055f, 0.35f, -0.122f), U(-0.055f, 0.5f, -0.125f), U(-0.055f, 0.69f, -0.155f),
                F(-0.05f, 0.1f, -0.15f), F(-0.045f, 0.31f, -0.12f), F(-0.045f, 0.44f, -0.11f), F(-0.045f, 0.56f, -0.108f), F(0.03f, 0.69f, -0.14f), H(0.105f, 0.02f, 0.01f), H(0.08f, -0.08f, 0), H(0.075f, -0.128f, 0));
            air.Set(new Vector3(0.005f, 0.74f, -0.145f), new Vector3(0.005f, 0.82f, -0.145f), U(-0.018f, 0.19f, -0.115f), U(-0.02f, 0.35f, -0.104f), U(-0.02f, 0.5f, -0.112f), U(-0.018f, 0.7f, -0.13f),
                F(-0.012f, 0.1f, -0.125f), F(-0.01f, 0.31f, -0.105f), F(-0.014f, 0.44f, -0.088f), F(-0.01f, 0.56f, -0.095f), F(-0.03f, 0.74f, -0.1f), H(-0.05f, 0.03f, 0.085f), H(-0.02f, -0.06f, 0.1f), H(0.008f, -0.12f, 0.075f), H(0.012f, -0.143f, 0.04f));
            cable.Set(new Vector3(0.045f, 0.74f, -0.145f), new Vector3(0.045f, 0.82f, -0.145f), U(0.012f, 0.19f, -0.105f), U(0.012f, 0.35f, -0.094f), U(0.012f, 0.5f, -0.1f), U(0.02f, 0.72f, -0.115f),
                F(0.03f, 0.03f, -0.19f), F(0.048f, 0.07f, -0.2f), F(0.048f, 0.07f, -0.18f));
        }

        /// <summary>Segundos de uma pintura, e a parte dela em que a peça já está pronta.</summary>
        public const float Seconds = 3, Free = 0.8f;
        const float From = 0.16f, To = 0.78f, Over = 0.235f;

        /// <summary>Põe o robô num instante da pintura, de 0 a 1: começa na ponta da frente e acaba na de trás.</summary>
        public void Work(float u)
        {
            const float low = T + 0.085f + Away + Nose;
            Vector4 rest = new Vector4(-0.16f, low + 0.16f, Spot + 0.05f, 8), a = new Vector4(0, low, Spot + Over, 0), b = new Vector4(0, low, Spot - Over, 0);
            Vector4 p;
            if (u < From) p = Vector4.Lerp(rest, a, Mathf.SmoothStep(0, 1, u / From));
            else if (u < To)
            {
                p = Vector4.Lerp(a, b, (u - From) / (To - From));
                // Vaivém de lado a lado, para apanhar os cantos.
                p.x = 0.035f * Mathf.Sin((u - From) / (To - From) * Mathf.PI * 8);
            }
            else p = Vector4.Lerp(b, rest, Mathf.SmoothStep(0, 1, (u - To) / (1 - To)));
            Pose(p.x, p.y, p.z, p.w);
            Spraying = u > From && u < To;
            Gun = p.z;
        }

        /// <summary>Anda com a corrente, as cortinas e a névoa.</summary>
        public void Tick(float dt, bool busy, bool running, float moved)
        {
            rolled = Mathf.Repeat(rolled + moved, Pitch);
            chain.localPosition = Z * rolled;
            foreach (var w in wheels) w.localRotation = Quaternion.Euler(rolled / Wheel * Mathf.Rad2Deg, 0, 0);
            green.SetActive(!busy);
            amber.SetActive(busy);
            Swing(dt);
            mist.Tick(dt, Spraying && running, t.InverseTransformPoint(hand.t.TransformPoint(new Vector3(0, -Nose, 0))), t.InverseTransformDirection(-hand.t.up));
        }

        // ---------- Tinta na peça ----------

        static readonly int map = Shader.PropertyToID("_BaseMap");

        /// <summary>Camada de tinta por cima de uma peça de madeira. Começa sem nada: ver Edge.</summary>
        public static MeshRenderer Coat(Transform wood, Color ink)
        {
            var from = wood.GetComponent<MeshFilter>().sharedMesh;
            var mesh = Object.Instantiate(from);
            mesh.name = "Tinta";
            var v = mesh.vertices;
            var b = from.bounds;
            var (uv, place) = (new Vector2[v.Length], new Vector2[v.Length]);
            for (int i = 0; i < v.Length; i++)
            {
                for (int a = 0; a < 3; a++) v[i][a] = b.center[a] + (v[i][a] - b.center[a]) * (1 + 0.0011f / b.extents[a]);
                uv[i] = new Vector2(v[i].z, (v[i].x + v[i].y) / (Soft * 2));
                place[i] = new Vector2(v[i].z, v[i].x + v[i].y);
            }
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.SetUVs(1, place);
            mesh.colors = new Color[v.Length];
            mesh.SetTriangles(mesh.triangles, 0);
            mesh.RecalculateBounds();
            var r = Kit.Show("Tinta", wood, mesh, new Material(Mats.Sample("RealCoat"))).GetComponent<MeshRenderer>();
            r.sharedMaterial.SetColor("_BaseColor", ink);
            Edge(r, 99);
            return r;
        }

        const float Soft = 0.08f;

        /// <summary>Sítio, ao comprido da peça, até onde já há tinta, a contar da ponta da frente.</summary>
        public static void Edge(MeshRenderer coat, float z)
        {
            coat.sharedMaterial.SetTextureScale(map, new Vector2(1 / Soft, 1));
            coat.sharedMaterial.SetTextureOffset(map, new Vector2(0.5f - z / Soft, 0));
        }

        /// <summary>Pintura acabada: passa a usar a tinta lisa, igual em todas as peças da mesma cor.</summary>
        public static void Done(MeshRenderer coat, int color)
        {
            Object.Destroy(coat.sharedMaterial);
            coat.sharedMaterial = RealInk.Ready(color);
        }

        // ---------- Névoa ----------

        /// <summary>Tinta no ar: um leque apertado da pistola à peça, e uma nuvem leve que sobra e se desfaz.</summary>
        internal sealed class Mist
        {
            /// <summary>Altura a que a tinta bate na peça.</summary>
            public float top = T + 0.09f;
            const int Count = 420;
            readonly Vector3[] at = new Vector3[Count], speed = new Vector3[Count], v = new Vector3[Count * 4];
            readonly float[] life = new float[Count], full = new float[Count];
            readonly bool[] loose = new bool[Count];
            readonly Color[] look = new Color[Count * 4];
            readonly Mesh mesh;
            readonly Transform t;
            public Color ink = new Color(0.96f, 0.34f, 0.07f);
            bool flying;
            float due;
            int next;

            public Mist(Transform parent)
            {
                var tr = new int[Count * 6];
                var uv = new Vector2[v.Length];
                for (int i = 0; i < Count; i++)
                {
                    int q = i * 4, k = i * 6;
                    (tr[k], tr[k + 1], tr[k + 2], tr[k + 3], tr[k + 4], tr[k + 5]) = (q, q + 1, q + 2, q, q + 2, q + 3);
                    (uv[q], uv[q + 1], uv[q + 2], uv[q + 3]) = (Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                }
                mesh = new Mesh { name = "Névoa" };
                mesh.MarkDynamic();
                mesh.vertices = v;
                mesh.uv = uv;
                mesh.colors = look;
                mesh.triangles = tr;
                mesh.bounds = new Bounds(new Vector3(-0.4f, 0.8f, 0.1f), Vector3.one * 2.4f);
                var r = Kit.Show("Névoa", parent, mesh, Mats.Sample("RealMist")).GetComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                t = r.transform;
            }

            void Add(Vector3 p, Vector3 s, float seconds, bool cloud)
            {
                next = (next + 1) % Count;
                (at[next], speed[next], life[next], full[next], loose[next]) = (p, s, seconds, seconds, cloud);
            }

            public void Tick(float dt, bool on, Vector3 from, Vector3 way)
            {
                // Sem tinta no ar não há nada a fazer.
                if (!on && !flying) return;
                flying = on;
                var cam = Camera.main.transform;
                Vector3 right = t.InverseTransformDirection(cam.right), up = t.InverseTransformDirection(cam.up);
                due = on ? Mathf.Min(due + dt * 1050, 60) : 0;
                for (; due >= 1; due--)
                {
                    // O leque abre mais ao comprido da linha do que para os lados.
                    Vector2 c = Random.insideUnitCircle;
                    Vector3 s = (way + new Vector3(c.x * 0.3f, 0, c.y * 0.36f)) * Random.Range(1.5f, 1.9f);
                    Add(from + s * (Random.value * dt), s, 0.4f, false);
                }
                for (int i = 0; i < Count; i++)
                {
                    float size = 0, alpha = 0;
                    if (life[i] > 0)
                    {
                        flying = true;
                        life[i] -= dt;
                        at[i] += speed[i] * dt;
                        float age = 1 - life[i] / full[i];
                        if (!loose[i])
                        {
                            float fall = from.y - at[i].y;
                            size = 0.006f + fall * 0.13f;
                            alpha = 0.46f * Mathf.Clamp01(1.15f - fall * 3.2f);
                            if (at[i].y < top)
                            {
                                life[i] = 0;
                                // Uma parte salta da peça e fica no ar.
                                if (i % 5 == 0)
                                {
                                    Vector2 c = Random.insideUnitCircle;
                                    (speed[i], life[i], full[i], loose[i]) = (new Vector3(c.x * 0.5f - 0.12f, Random.Range(0.02f, 0.3f), c.y * 0.5f), 1.1f, 1.1f, true);
                                }
                            }
                        }
                        else
                        {
                            speed[i] *= Mathf.Exp(-2.4f * dt);
                            size = 0.05f + age * 0.13f;
                            alpha = 0.12f * Mathf.Clamp01(age * 8) * (1 - age);
                        }
                    }
                    int q = i * 4;
                    Vector3 a = right * size, b = up * size, p = at[i];
                    (v[q], v[q + 1], v[q + 2], v[q + 3]) = (p - a - b, p - a + b, p + a + b, p + a - b);
                    look[q] = look[q + 1] = look[q + 2] = look[q + 3] = new Color(ink.r, ink.g, ink.b, alpha);
                }
                mesh.vertices = v;
                mesh.colors = look;
            }
        }
    }
}
