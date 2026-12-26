using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Braços para comparar o alcance, só na zona de testes, todos com um berbequim no punho e nenhum estica:
    /// <list type="bullet">
    /// <item>Normal: o de hoje, que para no limite.</item>
    /// <item>Extensível: o antebraço amarelo é uma camisa onde desliza um tubo de aço retificado, com chaveta por cima e régua
    /// de lado. Um motor por baixo, com a caixa da correia à frente, roda a porca de um fuso de esferas que empurra o tubo até
    /// 30 cm. Raspador de borracha na boca. Recolhido, fica igual ao normal; a mangueira faz um laço de folga.</item>
    /// <item>Carril: o normal em cima de um carro com rodas em dois carris no chão, ao comprido da linha, com a corrente dos
    /// cabos numa calha ao lado.</item>
    /// <item>Coluna: o normal em cima de um carro que sobe e desce 1,5 m numa coluna de aço atrás dele, com duas guias, fuso de
    /// esferas com o motor em cima e a corrente dos cabos ao lado. Sobe para chegar a peças altas e desce para o tapete.</item>
    /// <item>Maior: o mesmo robô ao dobro do tamanho, com o dobro do alcance e a base com 2 × 2 células. A ponta é a de sempre.</item>
    /// </list>
    /// Contas no espaço do braço: pé em 0, para a frente em +Z.
    /// </summary>
    public sealed class RealReach
    {
        public enum Kind { Normal, Extensível, Coluna, Maior, Carril }

        /// <summary>O mais que o tubo sai.</summary>
        public const float Stroke = 0.3f;
        const float L1 = RealSaw.Link1, L2 = RealSaw.Link2, Flange = 0.128f;
        /// <summary>Boca do antebraço, onde o tubo sai, medida da junta do cotovelo; comprimento e raio do tubo.</summary>
        public const float Mouth = 0.574f, Inner = 0.42f, TubeR = 0.046f;
        /// <summary>Berbequim: da flange à bucha, raio e comprimento da broca.</summary>
        const float Hub = 0.24f, BitR = 0.012f;
        static readonly float BitLen = RealBits.Length(BitR * 2), Point = BitR * 0.6f;
        /// <summary>Carril: quanto o carro anda para cada lado, e a altura do carro.</summary>
        public const float RailHalf = 1.05f, CarH = 0.14f;
        /// <summary>Coluna: quanto o carro sobe, grossura da chapa onde o robô assenta, sítio e altura da coluna.</summary>
        public const float LiftMax = 1.5f, Plat = 0.06f, ColZ = -0.74f, ColHigh = LiftMax + 1.0f;
        /// <summary>Até aqui o braço chega sem o tubo sair: assim o cotovelo nunca fica todo esticado.</summary>
        const float Bent = 0.97f;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly Rect Plaque = new Rect(0.5f, 0, 0.5f, 0.5f);
        const string Yellow = "RealYellow", Dark = "RealFrame", Bolt = "RealBolt", Steel = "RealSteel", Rubber = "RealRubber", Chrome = "RealBitGround",
            Sign = "RealLabel", Red = "RealRed";

        public readonly Transform t;
        public readonly Kind kind;
        /// <summary>Tamanho do robô: 2 no maior.</summary>
        public readonly float s;
        public bool Extends => kind == Kind.Extensível;
        public int Triangles { get; private set; }
        /// <summary>Peças que se mexem: o corpo (no carril é o carro), torre, braço, antebraço, garfo com o tubo, punho, broca.</summary>
        public readonly Transform body, turret, upper, fore, slide, hand, bit;
        readonly Hose main, air, cable, chain;

        /// <summary>Quanto o tubo saiu, agora.</summary>
        public float Out { get; private set; }
        /// <summary>Quanto falta à ponta da broca para chegar ao alvo, em metros. 0 é que chega.</summary>
        public float Short { get; private set; }
        /// <summary>Onde está o carro, ao longo do carril.</summary>
        public float Car { get; private set; }
        /// <summary>Quanto o carro da coluna subiu.</summary>
        public float Lift { get; private set; }
        /// <summary>O punho ia bater na base do próprio robô: não fura.</summary>
        public bool Blocked { get; private set; }

        /// <summary>Do ombro ao punho, no máximo, em metros.</summary>
        public float Most => (L1 + L2 + (Extends ? Stroke : 0)) * 0.999f * s;
        /// <summary>Do punho à ponta da broca, em metros.</summary>
        public float Under => Flange * s + tipLen;
        /// <summary>Da flange à ponta da ferramenta: a do berbequim, ou a que se deu.</summary>
        readonly float tipLen = Hub + BitLen + Point;
        /// <summary>A ferramenta que se deu em vez do berbequim, presa à flange e pendurada para -Y.</summary>
        public readonly Transform tool;
        public Vector3 Shoulder => body.localPosition + RealSaw.Shoulder * s;

        /// <summary>Até onde chega a ponta, na horizontal a partir do pé, a esta altura.</summary>
        public float Reach(float y)
        {
            float dy = y + Under - Shoulder.y;
            return Shoulder.z + Mathf.Sqrt(Mathf.Max(0, Most * Most - dy * dy));
        }

        /// <summary>Como vão as mangueiras para outra ferramenta: material e grossura da grossa, material da fina e onde ela acaba (no espaço da flange).</summary>
        internal sealed class Lines { public string main = "RealHose", air = "RealAir"; public float mainR = 0.0215f; public bool ribs = true; public Vector3[] airEnd; }
        readonly Vector3[] airEnd;

        /// <param name="tool">Outra ferramenta em vez do berbequim, no espaço da flange; reach é da flange à ponta dela.</param>
        internal RealReach(string name, Transform parent, Kind kind, System.Action<Link> tool = null, float reach = 0, Lines lines = null)
        {
            airEnd = lines?.airEnd;
            this.kind = kind;
            s = kind == Kind.Maior ? 2 : 1;
            t = new GameObject(name).transform;
            t.SetParent(parent, false);
            body = new GameObject("Corpo").transform;
            body.SetParent(t, false);
            body.localScale = Vector3.one * s;
            var links = new List<Link>();
            if (kind == Kind.Carril)
            {
                body.localPosition = Y * CarH;
                var rail = new Link("Carril", t);
                Rail(rail);
                links.Add(rail);
                var car = new Link("Carro", body);
                Carriage(car);
                links.Add(car);
            }
            if (kind == Kind.Coluna)
            {
                body.localPosition = Y * Plat;
                var col = new Link("Coluna", t);
                Column(col);
                links.Add(col);
                var car = new Link("Carro", body);
                Sled(car);
                links.Add(car);
            }
            var foot = new Link("Pedestal", body) { at = -RealSaw.Foot };
            RealSaw.Pedestal(foot);
            var a = new Link("Torre", body);
            RealSaw.Turret(a);
            var b = new Link("Braço", a.t);
            RealSaw.Upper(b);
            var c = new Link("Antebraço", a.t);
            RealSaw.Forearm(c);
            var f = new Link("Garfo", a.t);
            RealSaw.Fork(f);
            links.AddRange(new[] { foot, a, b, c, f });
            if (Extends)
            {
                Sleeve(c);
                var tube = new Link("Tubo", f.t);
                Tube(tube);
                links.Add(tube);
            }
            var d = new Link("Punho", a.t);
            RealSaw.Knuckle(d);
            // O berbequim é sempre do mesmo tamanho, mesmo no robô maior.
            if (tool != null)
            {
                var own = new Link("Ferramenta", d.t);
                own.t.localScale = Vector3.one / s;
                own.t.localPosition = Y * -Flange;
                tool(own);
                links.AddRange(new[] { d, own });
                foreach (var l in links) Triangles += l.Show();
                (turret, upper, fore, slide, hand, bit, this.tool, tipLen) = (a.t, b.t, c.t, f.t, d.t, own.t, own.t, reach);
            }
            else
            {
                var drill = new Link("Berbequim", d.t);
                drill.t.localScale = Vector3.one / s;
                drill.t.localPosition = new Vector3(0, -Flange - Hub / s, 0);
                RealTips.Drill(drill, BitR);
                var neck = new Link("Encaixe", drill.t);
                neck.t.localPosition = Y * Hub;
                RealTips.Neck(neck);
                var tip = new Link("Broca", drill.t);
                RealBits.Twist(tip, BitR, BitLen, RealBits.Tip.Metal);
                links.AddRange(new[] { d, drill, neck, tip });
                foreach (var l in links) Triangles += l.Show();
                (turret, upper, fore, slide, hand, bit) = (a.t, b.t, c.t, f.t, d.t, tip.t);
            }

            main = new Hose("Mangueira", turret, Mats.Sample(lines?.main ?? "RealHose"), lines?.mainR ?? 0.0215f, 2.5f, lines?.ribs ?? true);
            air = new Hose("Tubo de ar", turret, Mats.Sample(lines?.air ?? "RealAir"), 0.0055f, 2.5f, false);
            cable = new Hose("Cabo", turret, Mats.Sample("RealHose"), 0.0075f, 1.3f, false);
            Triangles += main.Triangles + air.Triangles + cable.Triangles;
            if (kind == Kind.Carril || kind == Kind.Coluna)
            {
                chain = new Hose("Corrente dos cabos", t, Mats.Sample("RealHose"), 0.024f, 2.6f, true);
                Triangles += chain.Triangles;
            }
            Move(0);
            Aim(new Vector3(0, BeltPath.Top, 1.0f));
        }

        // ---------- Formas ----------

        /// <summary>O que a extensão junta ao antebraço: raspador na boca, motor por baixo e a caixa da correia com a chapa.</summary>
        internal static void Sleeve(Link k)
        {
            k.On(Rubber, default, X, Z, Y).Turn(40, (Mouth - 0.004f, 0.057f), (Mouth + 0.0006f, 0.057f), (Mouth + 0.0006f, 0.0476f));
            k.On(Steel, default, X, Z, Y).Turn(40, (Mouth - 0.004f, 0.063f), (Mouth + 0.0002f, 0.063f), (Mouth + 0.0002f, 0.057f));
            // Motor do fuso, deitado por baixo, com alhetas.
            Vector3 m = Z * 0.098f;
            var shape = new List<(float, float)> { (0.352f, 0), (0.352f, 0.026f), (0.358f, 0.031f), (0.364f, 0.031f) };
            for (int i = 0; i < 8; i++) shape.AddRange(new[] { (0.366f + i * 0.014f, 0.034f), (0.372f + i * 0.014f, 0.034f), (0.373f + i * 0.014f, 0.029f), (0.379f + i * 0.014f, 0.029f) });
            shape.AddRange(new[] { (0.48f, 0.031f), (0.492f, 0.031f), (0.492f, 0) });
            k.On(Dark, m, X, Z, Y).Turn(32, shape.ToArray());
            k.On(Bolt, m, X, Z, -Y).Bolts(4, 0.018f, -0.352f, 0.006f);
            k.On(Dark, m + new Vector3(0.03f, 0.372f, 0), Z, Y, X).Turn(16, (0, 0.011f), (0.016f, 0.011f), (0.018f, 0.009f), (0.026f, 0.009f), (0.026f, 0));
            // Caixa da correia, que liga o motor à porca do fuso, presa à camisa.
            k.On(Yellow, default, X, Z, Y).Plate(Mold.Round(6, (-0.042f, 0.03f, 0.008f), (0.042f, 0.03f, 0.008f), (0.042f, 0.142f, 0.036f), (-0.042f, 0.142f, 0.036f)), 0.49f, 0.55f, 0.004f, 1);
            foreach (int a in Sides) foreach (float z in new[] { 0.05f, 0.122f }) k.On(Bolt, new Vector3(a * 0.03f, 0.55f, z), X, Z, Y).Bolt(0.0075f, a + z * 30);
            foreach (int s in Sides) k.On(Sign, new Vector3(s * 0.0426f, 0.52f, 0.09f), Z * -s, Y, X * s).Label(default, 0.07f, 0.035f, 0, Plaque);
        }

        /// <summary>O tubo que sai, no espaço do antebraço: vai na ponta dele o garfo. Flange com parafusos, chaveta e régua.</summary>
        internal static void Tube(Link k)
        {
            float back = Mouth - Inner;
            k.On(Chrome, default, X, Z, Y).Turn(40, (back, 0), (back, TubeR), (Mouth - 0.018f, TubeR), (Mouth - 0.018f, 0));
            k.On(Steel, default, X, Z, Y).Turn(40, (Mouth - 0.019f, TubeR - 0.001f), (Mouth - 0.017f, 0.055f), (Mouth + 0.001f, 0.055f), (Mouth + 0.001f, 0));
            k.On(Bolt, default, X, Z, -Y).Bolts(6, 0.0505f, -(Mouth - 0.018f), 0.0065f, 0.5f);
            k.On(Dark, new Vector3(0, (back + Mouth - 0.02f) / 2, -TubeR + 0.003f), -X, Y, -Z).Plate(Mold.Rect(0.012f, Inner - 0.03f, 0.001f), 0, 0.0055f, 0.001f, 1);
            for (int i = 0; i <= 12; i++)
            {
                float y = Mouth - 0.022f - i * 0.025f;
                k.On(Dark, new Vector3(TubeR - 0.0003f, y, 0), -Z, Y, X).Plate(Mold.Rect(i % 4 == 0 ? 0.018f : 0.009f, 0.0016f, 0), 0, 0.0009f);
            }
        }

        /// <summary>Dois carris de aço em travessas, com batentes vermelhos nas pontas, e a calha da corrente dos cabos ao lado.</summary>
        static void Rail(Link k)
        {
            float half = RailHalf + 0.45f;
            foreach (int z in Sides)
            {
                k.On(Steel, new Vector3(0, 0.03f, z * 0.3f), -Z, Y, X).Plate(Mold.Rect(0.05f, 0.04f, 0.004f), -half, half, 0.002f, 1);
                k.On(Dark, new Vector3(0, 0.005f, z * 0.3f), -Z, Y, X).Plate(Mold.Rect(0.11f, 0.01f, 0.002f), -half, half, 0.001f, 1);
                foreach (int x in Sides) k.On(Red, new Vector3(x * (half - 0.04f), 0.085f, z * 0.3f), X, Y, Z).Plate(Mold.Rect(0.08f, 0.07f, 0.01f), -0.05f, 0.05f, 0.004f, 1);
            }
            for (float x = -half + 0.1f; x <= half; x += 0.5f)
            {
                k.On(Dark, new Vector3(x, 0, 0), X, Z, Y).Plate(Mold.Rect(0.12f, 0.78f, 0.005f), 0, 0.012f, 0.002f, 1);
                foreach (int z in Sides) k.On(Bolt, new Vector3(x + 0.035f, 0.012f, z * 0.37f), X, Z, Y).Bolt(0.014f, x * 7 + z);
            }
            // Calha da corrente, do lado de trás.
            k.On(Dark, new Vector3(0, 0, -0.455f), -Z, Y, X).Plate(new[] { new Vector2(-0.04f, 0), new Vector2(0.04f, 0), new Vector2(0.04f, 0.07f), new Vector2(0.034f, 0.07f), new Vector2(0.034f, 0.006f),
                new Vector2(-0.034f, 0.006f), new Vector2(-0.034f, 0.07f), new Vector2(-0.04f, 0.07f) }, -half, half, 0.001f);
        }

        /// <summary>O carro, no espaço do corpo (o chão está em y = -CarH): chapa, quatro rodas de flange e o braço da corrente.</summary>
        static void Carriage(Link k)
        {
            k.On(Yellow, default, X, Z, Y).Plate(Mold.Rect(0.9f, 0.86f, 0.02f, 4), -0.05f, 0, 0.004f, 1);
            foreach (int x in Sides)
                foreach (int z in Sides)
                {
                    var w = new Vector3(x * 0.32f, -0.08f, z * 0.3f);
                    k.On(Dark, w + Y * 0.02f, X, Y, Z).Plate(Mold.Rect(0.17f, 0.06f, 0.01f), -0.055f, 0.055f, 0.003f, 1);
                    k.On(Steel, w, Z * z, Y, -X * z).Turn(24, (-0.03f, 0.042f), (-0.03f, 0.05f), (-0.024f, 0.05f), (-0.022f, 0.042f), (0.03f, 0.042f), (0.03f, 0));
                    k.On(Bolt, w, Z * z, Y, -X * z).Bolts(5, 0.022f, 0.03f, 0.008f);
                }
            k.On(Dark, new Vector3(0, -0.03f, -0.44f), X, Y, Z).Plate(Mold.Rect(0.1f, 0.06f, 0.006f), -0.03f, 0.03f, 0.002f, 1);
        }

        /// <summary>Coluna de aço atrás do robô: base aparafusada, duas guias à frente, fuso, motor em cima e a caixa da corrente.</summary>
        static void Column(Link k)
        {
            var c = new Vector3(0, 0, ColZ);
            k.On(Dark, c, X, Z, Y).Plate(Mold.Rect(0.7f, 0.7f, 0.02f), 0, 0.03f, 0.004f, 1);
            foreach (int x in Sides) foreach (int z in Sides) k.On(Bolt, c + new Vector3(x * 0.29f, 0.03f, z * 0.29f), X, Z, Y).Bolt(0.024f, x + z);
            k.On(Yellow, c, X, Z, Y).Plate(Mold.Rect(0.3f, 0.3f, 0.012f, 4), 0.03f, ColHigh, 0.004f, 1);
            // Guias e fuso, na face da frente.
            foreach (int x in Sides) k.On(Steel, c + new Vector3(x * 0.1f, 0, 0.16f), X, Z, Y).Plate(Mold.Rect(0.025f, 0.025f, 0.003f), 0.06f, ColHigh - 0.05f, 0.002f, 1);
            k.On(Chrome, c + Z * 0.2f, X, Z, Y).Turn(16, (0.08f, 0.016f), (ColHigh - 0.02f, 0.016f));
            k.On(Dark, c + Z * 0.2f, X, Z, Y).Turn(20, (0.03f, 0.04f), (0.08f, 0.04f), (0.08f, 0));
            k.On(Dark, c + new Vector3(0, ColHigh - 0.05f, 0.18f), X, Y, Z).Plate(Mold.Rect(0.3f, 0.06f, 0.006f), -0.03f, 0.05f, 0.002f, 1);
            // Motor em cima, com alhetas, e a tampa da coluna.
            k.On(Dark, c, X, Z, Y).Plate(Mold.Rect(0.34f, 0.46f, 0.01f), ColHigh, ColHigh + 0.03f, 0.003f, 1);
            var m = new List<(float, float)> { (ColHigh + 0.03f, 0.06f) };
            for (int i = 0; i < 7; i++) m.AddRange(new[] { (ColHigh + 0.04f + i * 0.026f, 0.066f), (ColHigh + 0.05f + i * 0.026f, 0.066f), (ColHigh + 0.052f + i * 0.026f, 0.056f), (ColHigh + 0.064f + i * 0.026f, 0.056f) });
            m.AddRange(new[] { (ColHigh + 0.23f, 0.062f), (ColHigh + 0.25f, 0.05f), (ColHigh + 0.25f, 0) });
            k.On(Dark, c + Z * 0.1f, X, Z, Y).Turn(28, m.ToArray());
            // Caixa onde a corrente dos cabos está presa, a meio, de lado.
            k.On(Dark, c + new Vector3(0.2f, ColHigh * 0.5f, 0.1f), X, Y, Z).Plate(Mold.Rect(0.1f, 0.14f, 0.008f), -0.05f, 0.05f, 0.002f, 1);
            k.On(Sign, c + new Vector3(0, 1.4f, -0.1505f), -X, Y, -Z).Label(default, 0.12f, 0.06f, 0, Plaque);
        }

        /// <summary>Carro da coluna, no espaço do corpo (chapa em y = 0): chapa onde o robô assenta, costas com patins nas guias e a porca do fuso.</summary>
        static void Sled(Link k)
        {
            float back = ColZ + 0.28f;
            k.On(Yellow, default, X, Z, Y).Plate(Mold.Rect(0.9f, 0.92f, 0.02f, 4), -Plat, 0, 0.004f, 1);
            k.On(Yellow, new Vector3(0, 0.3f, back), X, Y, Z).Plate(Mold.Rect(0.5f, 0.64f, 0.01f), -0.03f, 0.03f, 0.003f, 1);
            foreach (int x in Sides)
            {
                // Esquadros de fora a fora, por fora da base do robô.
                k.On(Yellow, new Vector3(x * 0.43f, 0, 0), -Z, Y, X).Plate(new[] { new Vector2(-back - 0.03f, 0), new Vector2(-back - 0.03f, 0.3f), new Vector2(-back - 0.03f - 0.3f, 0) }, -0.012f, 0.012f, 0.002f, 1);
                k.On(Yellow, new Vector3(x * 0.34f, 0.29f, back), X, Y, Z).Plate(Mold.Rect(0.18f, 0.03f, 0.004f), -0.03f, 0.03f, 0.002f, 1);
                // Patins nas guias, em cima e em baixo.
                foreach (float y in new[] { 0.06f, 0.54f })
                    k.On(Dark, new Vector3(x * 0.1f, y, ColZ + 0.165f), X, Y, Z).Plate(Mold.Rect(0.07f, 0.09f, 0.006f), -0.012f, back - 0.03f - ColZ - 0.165f, 0.002f, 1);
            }
            // Porca do fuso, com o braço que a prende às costas.
            k.On(Dark, new Vector3(0, 0.1f, ColZ + 0.2f), X, Z, Y).Turn(20, (0, 0.035f), (0.08f, 0.035f), (0.08f, 0));
            k.On(Dark, new Vector3(0, 0.12f, (ColZ + 0.2f + back) / 2), X, Y, Z).Plate(Mold.Rect(0.05f, 0.04f, 0.004f), -(back - ColZ - 0.2f) / 2, (back - ColZ - 0.2f) / 2, 0.002f, 1);
        }

        // ---------- Pose ----------

        /// <summary>Põe o carro num sítio do carril. Nos outros não faz nada.</summary>
        public void Move(float x)
        {
            if (kind == Kind.Coluna)
            {
                Lift = Mathf.Clamp(x, 0, LiftMax);
                body.localPosition = Y * (Plat + Lift);
                // A corrente desce da caixa a meio da coluna, faz a curva em baixo e sobe para o carro.
                float fix = ColHigh * 0.5f, car = Plat + Lift + 0.4f, low = Mathf.Min(fix, car) - 0.22f;
                // Pontos a espaços iguais, para a curva não passar do sítio: desce, dá a volta com raio de 6 cm e sobe.
                var p = new List<Vector3>();
                for (float y = fix; y > low + 0.06f; y -= 0.06f) p.Add(new Vector3(0.2f, y, ColZ + 0.1f));
                for (int i = 0; i <= 6; i++) { float q = i / 6f * Mathf.PI; p.Add(new Vector3(0.2f, low + 0.06f - Mathf.Sin(q) * 0.06f, ColZ + 0.16f - Mathf.Cos(q) * 0.06f)); }
                for (float y = low + 0.12f; y < car - 0.03f; y += 0.06f) p.Add(new Vector3(0.2f, y, ColZ + 0.22f));
                p.Add(new Vector3(0.2f, car, ColZ + 0.22f));
                chain.Set(p.ToArray());
                return;
            }
            if (kind != Kind.Carril) return;
            Car = Mathf.Clamp(x, -RailHalf, RailHalf);
            body.localPosition = new Vector3(Car, CarH, 0);
            // A corrente fica deitada na calha até ao meio do caminho, faz a curva e sobe para o carro.
            float bend = Car / 2, dir = Car >= 0 ? 1 : -1;
            chain.Set(new Vector3(-0.05f * dir, 0.035f, -0.455f), new Vector3(bend, 0.035f, -0.455f), new Vector3(bend + dir * 0.08f, 0.075f, -0.455f), new Vector3(bend, 0.115f, -0.455f),
                new Vector3(Car - dir * 0.05f, 0.115f, -0.455f), new Vector3(Car, 0.12f, -0.44f));
        }

        /// <summary>
        /// Leva a ponta da broca ao alvo, no espaço do braço. Até perto do alcance o tubo fica recolhido; daí em diante sai só
        /// o que falta. Se nem assim chega, o braço fica todo estendido na direção do alvo e Short diz quanto faltou.
        /// </summary>
        public bool Aim(Vector3 goal, float side = 0)
        {
            // Tudo no espaço do corpo, onde o robô tem o tamanho do normal. A broca aponta para baixo (side 0) ou para a frente (1).
            Vector3 g = (goal - body.localPosition) / s;
            float under = Under / s, a = side * Mathf.PI / 2;
            float rho = Mathf.Max(0.05f, new Vector2(g.x, g.z).magnitude);
            turret.localRotation = Quaternion.Euler(0, Mathf.Atan2(g.x, g.z) * Mathf.Rad2Deg, 0);

            Vector3 sh = RealSaw.Shoulder;
            var d = new Vector2(rho - under * Mathf.Sin(a) - sh.z, g.y + under * Mathf.Cos(a) - sh.y);
            float len = d.magnitude, most = Most / s;
            Short = Mathf.Max(0, len - most) * s;
            if (len > most) { d *= most / len; len = most; }
            // O punho não pode ficar em cima do ombro: fica no mais perto que o cotovelo deixa, e não fura.
            float least = Mathf.Abs(L2 - L1) + 0.03f;
            bool tight = len < least;
            if (tight) { d = (len > 1e-4f ? d / len : Vector2.right) * least; len = least; }
            Out = Extends ? Mathf.Clamp(len - Bent * (L1 + L2), 0, Stroke) : 0;
            float l2 = L2 + Out;
            float rise = Mathf.Atan2(d.y, d.x) + Mathf.Acos(Mathf.Clamp((L1 * L1 + len * len - l2 * l2) / (2 * L1 * len), -1, 1));
            Vector2 elbow = new Vector2(Mathf.Cos(rise), Mathf.Sin(rise)) * L1, rest = d - elbow;
            upper.localPosition = sh;
            upper.localRotation = Quaternion.Euler(90 - rise * Mathf.Rad2Deg, 0, 0);
            var turn = Quaternion.Euler(90 - Mathf.Atan2(rest.y, rest.x) * Mathf.Rad2Deg, 0, 0);
            fore.localPosition = sh + new Vector3(0, elbow.y, elbow.x);
            fore.localRotation = slide.localRotation = turn;
            slide.localPosition = fore.localPosition + turn * Y * Out;
            hand.localPosition = sh + new Vector3(0, d.y, d.x);
            hand.localRotation = Quaternion.Euler(-90 * side, 0, 0);
            // O punho (com a sua grossura) não pode entrar na base nem no chão.
            Vector3 w = hand.localPosition;
            Blocked = tight || (new Vector2(w.x, w.z).magnitude < 0.33f && w.y < 0.72f) || hand.position.y - t.position.y < 0.12f * s;
            Flex();
            return Short <= 0.0005f && !Blocked;
        }

        /// <summary>Pontos no espaço da torre, para mangueiras de fora: num sítio do braço, do antebraço ou da ferramenta (espaço da flange).</summary>
        internal Vector3 OnUpper(Vector3 p) => upper.localPosition + upper.localRotation * p;
        internal Vector3 OnFore(Vector3 p) => fore.localPosition + fore.localRotation * p;
        internal Vector3 OnTool(Vector3 p) => hand.localPosition + hand.localRotation * new Vector3(p.x / s, p.y / s - Flange, p.z / s);

        /// <summary>Onde fica a ponta da broca, no mundo.</summary>
        public Vector3 Tip => hand.position + hand.rotation * Vector3.down * Under;

        /// <summary>Coluna: a que altura o carro deve estar para este alvo; o ombro fica um pouco abaixo do punho.</summary>
        public float LiftFor(Vector3 goal, float side) => Mathf.Clamp(goal.y + Under * Mathf.Cos(side * Mathf.PI / 2) - 0.25f - Plat - RealSaw.Shoulder.y, 0, LiftMax);

        /// <summary>A broca a rodar.</summary>
        public void Spin(float dt) => bit.Rotate(0, -1400 * dt, 0, Space.Self);

        /// <summary>As mangueiras pelas abraçadeiras; no extensível fazem um laço por cima que estica com o tubo.</summary>
        void Flex()
        {
            Vector3 U(float a, float b, float c) => upper.localPosition + upper.localRotation * new Vector3(a, b, c);
            Vector3 F(float a, float b, float c) => fore.localPosition + fore.localRotation * new Vector3(a, b, c);
            Vector3 G(float a, float b, float c) => slide.localPosition + slide.localRotation * new Vector3(a, b, c);
            Vector3 H(float a, float b, float c) => hand.localPosition + hand.localRotation * new Vector3(a, b, c);
            float slack = Extends ? 0.035f + (Stroke - Out) * 0.3f : 0;
            Vector3 Loop(float a, float c) => F(a, 0.62f + Out * 0.4f, c - slack);
            // A ficha do berbequim, no espaço do punho.
            Vector3 plug = new Vector3(0.077f / s, -Flange + 0.002f / s, 0);

            var p = new List<Vector3> { new Vector3(-0.055f, 0.74f, -0.145f), new Vector3(-0.055f, 0.82f, -0.15f), U(-0.055f, 0.19f, -0.125f), U(-0.055f, 0.35f, -0.122f),
                U(-0.055f, 0.5f, -0.125f), U(-0.055f, 0.69f, -0.155f), F(-0.05f, 0.1f, -0.15f), F(-0.045f, 0.31f, -0.12f), F(-0.045f, 0.44f, -0.11f), F(-0.045f, 0.56f, -0.108f) };
            if (Extends) p.Add(Loop(-0.04f, -0.11f));
            p.AddRange(new[] { G(0.02f, 0.72f, -0.13f), H(0.108f, -0.02f, 0.02f), H(0.1f, -0.08f, 0.01f), H(plug.x, plug.y + 0.05f / s, 0), H(plug.x, plug.y, 0) });
            main.Set(p.ToArray());

            p.Clear();
            p.AddRange(new[] { new Vector3(0.005f, 0.74f, -0.145f), new Vector3(0.005f, 0.82f, -0.145f), U(-0.018f, 0.19f, -0.115f), U(-0.02f, 0.35f, -0.104f), U(-0.02f, 0.5f, -0.112f),
                U(-0.018f, 0.7f, -0.13f), F(-0.012f, 0.1f, -0.125f), F(-0.01f, 0.31f, -0.105f), F(-0.014f, 0.44f, -0.088f), F(-0.01f, 0.56f, -0.095f) });
            if (Extends) p.Add(Loop(-0.005f, -0.09f));
            if (airEnd != null)
            {
                // Até à ferramenta que se deu: o fim fica no sítio dela.
                p.AddRange(new[] { G(0.05f, 0.7f, -0.1f), H(-0.06f, 0.03f, 0.075f) });
                foreach (var e in airEnd) p.Add(H(e.x / s, e.y / s - Flange, e.z / s));
            }
            else p.AddRange(new[] { G(0.05f, 0.7f, -0.1f), H(-0.06f, 0.03f, 0.075f), H(-0.05f, -0.06f, 0.07f), H(-0.035f, -0.1f, 0.05f) });
            air.Set(p.ToArray());

            cable.Set(new Vector3(0.045f, 0.74f, -0.145f), new Vector3(0.045f, 0.82f, -0.145f), U(0.012f, 0.19f, -0.105f), U(0.012f, 0.35f, -0.094f), U(0.012f, 0.5f, -0.1f), U(0.02f, 0.72f, -0.115f),
                F(0.03f, 0.03f, -0.19f), F(0.048f, 0.07f, -0.2f), F(0.048f, 0.07f, -0.18f));
        }
    }
}
