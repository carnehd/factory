using UnityEngine;
using Link = Factory.RealSaw.Link;
using static Factory.RealPrep;

namespace Factory
{
    /// <summary>
    /// A inspeção nova (Conceitos/inspecao-1-ecra.png), numa só célula e a andar para +Z: base de tubo amarelo com pés
    /// reguláveis, rolos grossos com motor por baixo, pórtico de tubo com esquadros aparafusados, câmara com anel de luz,
    /// coluna de luzes, caixa com paragem de emergência e, em cima, um ecrã de duas faces que mostra a última peça que passou.
    /// Tudo cabe entre -0,5 e 0,5 em X e em Z.
    /// </summary>
    public static class RealVision
    {
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Body = "RealFrame", Yel = "RealYellow", Steel = "RealSteel", Roll = "RealRoll", Black = "RealBlack", Bolt = "RealBolt",
            Cab = "RealCabinet", Red = "RealRed", Green = "RealPaintGreen", Orange = "RealPaintOrange", White = "RealPaintWhite",
            Pane = "RealPane", Hose = "RealHose", Rubber = "RealRubber", Lens = "RealLens", Galva = "RealGalva";

        const float T = BeltPath.Top, R = 0.026f, Axis = T - R - 0.001f;
        /// <summary>Meio dos postes do pórtico, lado do tubo, e o fundo e o topo da travessa.</summary>
        public const float Post = 0.465f, Tube = 0.07f, Beam = 1.56f, BeamTop = 1.64f;
        /// <summary>O ecrã: meio, metade da largura (em Z) e da altura, e onde fica cada face (em X).</summary>
        public const float ScreenY = 1.865f, ScreenHalfW = 0.205f, ScreenHalfH = 0.13f, ScreenFace = 0.0315f;
        /// <summary>Onde fica a luz verde da coluna, e de onde sai a luz da câmara.</summary>
        public static readonly Vector3 GreenAt = new Vector3(0.39f, BeamTop + 0.048f, 0), Eye = new Vector3(0, 1.39f, 0);
        const float Stem = BeamTop + 0.044f;

        /// <summary>Monta a máquina em root: as malhas, as duas faces do ecrã com o material dado e a luz verde.</summary>
        public static int Make(Transform root, Material screen)
        {
            var k = new Link("Inspeção nova", root);
            Build(k);
            int tris = k.Show();
            foreach (int s in Sides)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(q.GetComponent<Collider>());
                q.name = "Ecrã";
                q.transform.SetParent(root, false);
                q.transform.localPosition = new Vector3(s * ScreenFace, ScreenY, 0);
                // O quad olha para -Z do seu lado; vira-se para fora, com a imagem direita de cada lado.
                q.transform.localRotation = Quaternion.LookRotation(-X * s, Y);
                q.transform.localScale = new Vector3(ScreenHalfW * 2, ScreenHalfH * 2, 1);
                q.GetComponent<MeshRenderer>().sharedMaterial = screen;
                q.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tris += 2;
            }
            RealSaw.Lamp(root, Pal.GlowGreen, GreenAt);
            return tris;
        }

        static void BoltOut(Link k, Vector3 p, Vector3 n, float size = 0.014f)
        {
            var (x, y) = Across(n);
            k.On(Bolt, p, x, y, n).Bolt(size, p.x * 7 + p.y * 3);
        }

        /// <summary>Esquadro triangular de chapa no plano de a e b, com o canto em c.</summary>
        static void Gusset(Link k, Vector3 c, Vector3 a, Vector3 b, float t)
        {
            Vector3 n = Vector3.Cross(a, b).normalized;
            var (x, y) = (a.normalized, Vector3.Cross(n, a.normalized));
            var o = new[] { Vector2.zero, new Vector2(a.magnitude, 0), new Vector2(Vector3.Dot(b, x), Vector3.Dot(b, y)) };
            k.On(Yel, c, x, y, n).Plate(o, -t / 2, t / 2);
        }

        static void Build(Link k)
        {
            Base(k);
            Gantry(k);
            Head(k);
            Screen(k);
            Cabinet(k);
            Guards(k);
        }

        // ---------- Base ----------

        static void Base(Link k)
        {
            const float leg = 0.385f, beamY = 0.293f, plateY = Axis - 0.04f;
            foreach (int s in Sides)
            {
                // Chapa preta de lado, com os eixos dos rolos, e a viga amarela por baixo.
                Box(k, Body, new Vector3(s * 0.42f, plateY, 0), 0.012f, 0.12f, 0.98f, 0.003f);
                Tube(k, Yel, new Vector3(s * 0.39f, beamY, -0.49f), new Vector3(s * 0.39f, beamY, 0.49f), 0.06f, 0.005f);
                Box(k, Yel, new Vector3(s * 0.39f, beamY, -0.4875f), 0.056f, 0.056f, 0.004f, 0.001f);
                Box(k, Yel, new Vector3(s * 0.39f, beamY, 0.4875f), 0.056f, 0.056f, 0.004f, 0.001f);
                for (int i = 0; i < 6; i++) BoltOut(k, new Vector3(s * 0.426f, plateY - 0.04f, -0.42f + i * 0.168f), X * s, 0.012f);
                foreach (int b in Sides)
                {
                    // Perna de tubo, com chapa por cima e por baixo, e o pé regulável.
                    Vector3 f = new Vector3(s * leg, 0, b * 0.4f);
                    Box(k, Yel, f + Y * (0.07f + (beamY - 0.03f - 0.07f) / 2), 0.06f, beamY - 0.03f - 0.07f, 0.06f, 0.004f);
                    Box(k, Yel, f + Y * 0.064f, 0.1f, 0.012f, 0.09f, 0.003f);
                    foreach (int c in Sides) BoltOut(k, f + new Vector3(c * 0.038f, 0.07f, 0), Y, 0.011f);
                    Lathe(k, Steel, f + Y * 0.022f, Y, 10, (0, 0), (0, 0.009f), (0.036f, 0.009f), (0.036f, 0));
                    k.On(Bolt, f, X, -Z, Y).Nut(0.038f, 0.024f, 0.012f);
                    Lathe(k, Rubber, f, Y, 20, (0, 0), (0, 0.038f), (0.006f, 0.04f), (0.016f, 0.04f), (0.022f, 0.03f), (0.022f, 0));
                    // Esquadro entre a perna e a viga.
                    Gusset(k, f + new Vector3(0, beamY - 0.03f, -b * 0.03f), Y * -0.09f, Z * -b * 0.09f, 0.006f);
                }
                // Travessa de baixo ao comprido.
                Box(k, Yel, new Vector3(s * leg, 0.16f, 0), 0.04f, 0.04f, 0.74f, 0.003f);
            }
            foreach (int b in Sides) Box(k, Yel, new Vector3(0, 0.16f, b * 0.4f), 0.73f, 0.04f, 0.04f, 0.003f);
            foreach (int b in Sides) Box(k, Yel, new Vector3(0, beamY, b * 0.46f), 0.72f, 0.05f, 0.05f, 0.003f);

            // Rolos grossos com eixo e porcas de fora.
            const int rolls = 13;
            for (int i = 0; i < rolls; i++)
            {
                float z = (i - (rolls - 1) / 2f) * 0.072f;
                Lathe(k, Roll, new Vector3(-0.41f, Axis, z), X, 20, (0, 0.009f), (0, R - 0.004f), (0.005f, R), (0.815f, R), (0.82f, R - 0.004f), (0.82f, 0.009f));
                Lathe(k, Steel, new Vector3(-0.432f, Axis, z), X, 10, (0, 0), (0, 0.009f), (0.864f, 0.009f), (0.864f, 0));
                foreach (int s in Sides) k.On(Bolt, new Vector3(s * 0.426f, Axis, z), Z, Y, X * s).Nut(0, 0.02f, 0.007f);
            }

            // Motor com redutor por baixo dos rolos, e a tampa da corrente do lado de fora.
            Lathe(k, Body, new Vector3(-0.26f, 0.235f, -0.1f), X, 24, (0, 0), (0, 0.05f), (0.01f, 0.058f), (0.2f, 0.058f), (0.21f, 0.05f), (0.22f, 0.05f), (0.22f, 0));
            for (int i = 0; i < 8; i++) Lathe(k, Body, new Vector3(-0.235f + i * 0.022f, 0.235f, -0.1f), X, 20, (0, 0.058f), (0.002f, 0.066f), (0.008f, 0.066f), (0.01f, 0.058f));
            Box(k, Body, new Vector3(0.03f, 0.235f, -0.1f), 0.1f, 0.14f, 0.12f, 0.01f);
            Box(k, Cab, new Vector3(-0.15f, 0.302f, -0.1f), 0.07f, 0.03f, 0.06f, 0.004f);
            Box(k, White, new Vector3(-0.13f, 0.235f, -0.159f), 0.06f, 0.035f, 0.002f, 0.001f);
            Box(k, Body, new Vector3(0.03f, 0.3f, -0.1f), 0.12f, 0.012f, 0.16f, 0.003f);
            Box(k, Yel, new Vector3(-0.456f, Axis - 0.02f, 0.27f), 0.03f, 0.14f, 0.38f, 0.012f);
            for (int i = 0; i < 3; i++) BoltOut(k, new Vector3(-0.471f, Axis - 0.02f, 0.12f + i * 0.15f), -X, 0.011f);

            // Chapa de passagem na entrada e na saída, com a seta do sentido.
            foreach (int b in Sides)
            {
                Box(k, Steel, new Vector3(0, T - 0.007f, b * 0.475f), 0.82f, 0.006f, 0.046f, 0.0015f);
                var arrow = new[] { new Vector2(-0.05f, -0.016f), new Vector2(0.05f, -0.016f), new Vector2(0, 0.016f) };
                k.On(b < 0 ? Green : Orange, new Vector3(0, T - 0.0036f, b * 0.475f), X, Z, Y).Plate(arrow, -0.0004f, 0.0006f);
            }
        }

        // ---------- Pórtico ----------

        static void Gantry(Link k)
        {
            foreach (int s in Sides)
            {
                float x = s * Post;
                // Poste de tubo, da sapata no chão até à travessa.
                Box(k, Yel, new Vector3(x, (0.012f + Beam) / 2, 0), Tube, Beam - 0.012f, Tube, 0.006f);
                Box(k, Yel, new Vector3(x, 0.018f, 0), Tube - 0.002f, 0.004f, Tube - 0.002f, 0.001f);
                Box(k, Yel, new Vector3(x - s * 0.005f, 0.006f, 0), 0.06f, 0.012f, 0.18f, 0.003f);
                foreach (int b in Sides) BoltOut(k, new Vector3(x - s * 0.005f, 0.012f, b * 0.065f), Y, 0.013f);
                // Esquadros na sapata, de frente e de trás.
                foreach (int b in Sides) Gusset(k, new Vector3(x, 0.012f, b * (Tube / 2 + 0.003f)), Y * 0.12f, Z * b * 0.05f, 0.006f);
                // Esquadros dos cantos de cima, dos dois lados do pórtico, com parafusos.
                foreach (int b in Sides)
                {
                    float z = b * (Tube / 2 + 0.003f);
                    Gusset(k, new Vector3(x - s * Tube / 2, Beam, z), X * -s * 0.16f, Y * -0.16f, 0.006f);
                    BoltOut(k, new Vector3(x - s * (Tube / 2 + 0.03f), Beam - 0.03f, z + b * 0.003f), Z * b, 0.012f);
                    BoltOut(k, new Vector3(x - s * (Tube / 2 + 0.08f), Beam - 0.025f, z + b * 0.003f), Z * b, 0.012f);
                }
                // Abraçadeira que prende o poste à base.
                Box(k, Body, new Vector3(s * 0.441f, Axis - 0.04f, 0), 0.03f, 0.1f, 0.09f, 0.003f);
                foreach (int b in Sides) BoltOut(k, new Vector3(s * 0.441f, Axis - 0.04f + b * 0.03f, -Tube / 2 - 0.012f), -Z, 0.01f);
            }
            // Travessa: tubo maior, com tampas nas pontas e a chapa do nome.
            Tube(k, Yel, new Vector3(-0.5f, (Beam + BeamTop) / 2, 0), new Vector3(0.5f, (Beam + BeamTop) / 2, 0), BeamTop - Beam, 0.006f);
            foreach (int s in Sides) Box(k, Yel, new Vector3(s * 0.498f, (Beam + BeamTop) / 2, 0), 0.004f, BeamTop - Beam - 0.002f, BeamTop - Beam - 0.002f, 0.001f);
            foreach (int b in Sides)
            {
                Box(k, White, new Vector3(-0.22f, (Beam + BeamTop) / 2, b * 0.0412f), 0.16f, 0.035f, 0.002f, 0.001f);
                Box(k, Black, new Vector3(-0.22f, (Beam + BeamTop) / 2, b * 0.0422f), 0.12f, 0.006f, 0.001f, 0.0003f);
            }

            // Calha de cabos preta pelo poste da esquerda, de elos.
            for (float y = 0.56f; y < Beam - 0.02f; y += 0.042f)
            {
                Box(k, Black, new Vector3(-Post, y + 0.02f, Tube / 2 + 0.022f), 0.05f, 0.036f, 0.04f, 0.005f);
                foreach (int s in Sides) Lathe(k, Body, new Vector3(-Post + s * 0.025f, y, Tube / 2 + 0.022f), X * s, 10, (0, 0), (0, 0.006f), (0.003f, 0.006f), (0.003f, 0));
            }
            // Tubo cinzento dos cabos pelo poste da direita, da caixa até à travessa.
            Rod(k, Hose, new Vector3(Post, 1.12f, -Tube / 2 - 0.016f), new Vector3(Post, Beam - 0.01f, -Tube / 2 - 0.016f), 0.011f, 10);
            for (float y = 1.2f; y < Beam - 0.05f; y += 0.13f)
                Box(k, Galva, new Vector3(Post, y, -Tube / 2 - 0.012f), 0.036f, 0.012f, 0.03f, 0.002f);
        }

        // ---------- Câmara, luz e coluna de luzes ----------

        static void Head(Link k)
        {
            Box(k, Body, new Vector3(0, Beam - 0.006f, 0), 0.14f, 0.012f, 0.12f, 0.003f);
            foreach (int a in Sides) foreach (int b in Sides) BoltOut(k, new Vector3(a * 0.055f, Beam - 0.012f, b * 0.045f), -Y, 0.01f);
            Box(k, Black, new Vector3(0, Beam - 0.06f, 0), 0.075f, 0.096f, 0.075f, 0.008f);
            Box(k, Body, new Vector3(0.04f, Beam - 0.05f, 0), 0.008f, 0.03f, 0.03f, 0.003f);
            Lathe(k, Black, new Vector3(0, Beam - 0.108f, 0), -Y, 24, (0, 0), (0, 0.026f), (0.03f, 0.026f), (0.032f, 0.024f), (0.032f, 0));
            Lathe(k, Lens, new Vector3(0, Beam - 0.14f, 0), -Y, 24, (0, 0), (0, 0.016f), (0.002f, 0.016f), (0.002f, 0));
            // Anel de luz: caixa cinzenta e o difusor branco por baixo.
            Lathe(k, Cab, new Vector3(0, Beam - 0.125f, 0), -Y, 32, (0, 0.034f), (0, 0.068f), (0.004f, 0.072f), (0.024f, 0.072f), (0.024f, 0.034f));
            Lathe(k, White, new Vector3(0, Beam - 0.149f, 0), -Y, 32, (0, 0.038f), (0, 0.066f), (0.002f, 0.066f), (0.002f, 0.038f));
            foreach (int a in Sides) Rod(k, Body, new Vector3(a * 0.07f, Beam - 0.115f, 0), new Vector3(a * 0.07f, Beam - 0.012f, 0), 0.005f, 8);

            // Coluna de luzes em cima da travessa: verde (acesa, à parte), laranja e vermelha.
            Vector3 p = new Vector3(GreenAt.x, BeamTop, 0);
            Lathe(k, Black, p, Y, 20, (0, 0), (0, 0.036f), (0.012f, 0.036f), (0.016f, 0.03f), (0.016f, 0));
            Rod(k, Galva, p, p + Y * 0.044f, 0.012f, 10);
            for (int i = 0; i < 3; i++) Lathe(k, Black, new Vector3(p.x, Stem + 0.038f * i, 0), Y, 20, (0, 0), (0, 0.0235f), (0.004f, 0.0235f), (0.004f, 0));
            for (int i = 1; i < 3; i++) Lathe(k, i == 1 ? Orange : Red, new Vector3(p.x, Stem + 0.004f + 0.038f * i, 0), Y, 20, (0, 0), (0, 0.0229f), (0.034f, 0.0229f), (0.034f, 0));
            Lathe(k, Black, new Vector3(p.x, Stem + 0.114f, 0), Y, 20, (0, 0), (0, 0.0235f), (0.012f, 0.0235f), (0.02f, 0.012f), (0.022f, 0));
        }

        // ---------- Ecrã ----------

        static void Screen(Link k)
        {
            // Pé curto com a chapa de aperto, e a caixa do ecrã com aro e pala dos dois lados.
            Box(k, Body, new Vector3(0, BeamTop + 0.006f, 0), 0.1f, 0.012f, 0.16f, 0.003f);
            foreach (int b in Sides) BoltOut(k, new Vector3(0, BeamTop + 0.012f, b * 0.06f), Y, 0.012f);
            Rod(k, Body, new Vector3(0, BeamTop + 0.012f, 0), new Vector3(0, ScreenY - ScreenHalfH - 0.03f, 0), 0.022f, 16);
            Box(k, Body, new Vector3(0, ScreenY - ScreenHalfH - 0.025f, 0), 0.05f, 0.012f, 0.12f, 0.003f);
            Box(k, Black, new Vector3(0, ScreenY, 0), 0.06f, ScreenHalfH * 2 + 0.05f, ScreenHalfW * 2 + 0.05f, 0.012f);
            foreach (int s in Sides)
            {
                // Aro à volta do vidro, um pouco saído.
                float x = s * (ScreenFace - 0.0008f);
                Box(k, Body, new Vector3(x, ScreenY + ScreenHalfH + 0.012f, 0), 0.004f, 0.024f, ScreenHalfW * 2 + 0.05f, 0.001f);
                Box(k, Body, new Vector3(x, ScreenY - ScreenHalfH - 0.012f, 0), 0.004f, 0.024f, ScreenHalfW * 2 + 0.05f, 0.001f);
                foreach (int b in Sides) Box(k, Body, new Vector3(x, ScreenY, b * (ScreenHalfW + 0.012f)), 0.004f, ScreenHalfH * 2, 0.024f, 0.001f);
                Box(k, White, new Vector3(s * (ScreenFace + 0.0015f), ScreenY - ScreenHalfH - 0.012f, 0), 0.001f, 0.006f, 0.04f, 0.0003f);
            }
            // Pala por cima, que passa para os dois lados, e as abas.
            Box(k, Black, new Vector3(0, ScreenY + ScreenHalfH + 0.03f, 0), 0.24f, 0.008f, ScreenHalfW * 2 + 0.07f, 0.003f);
            foreach (int b in Sides) Box(k, Black, new Vector3(0, ScreenY + 0.02f, b * (ScreenHalfW + 0.031f)), 0.24f, ScreenHalfH * 2 + 0.02f, 0.008f, 0.003f);
            // Cabo do ecrã a descer pelo pé.
            Rod(k, Black, new Vector3(0.026f, ScreenY - ScreenHalfH - 0.025f, 0.03f), new Vector3(0.026f, BeamTop + 0.012f, 0.03f), 0.005f, 8);
        }

        // ---------- Caixa de comando ----------

        static void Cabinet(Link k)
        {
            // Encostada ao poste da direita, do lado da entrada, virada para fora: botões e paragem de emergência.
            Vector3 c = new Vector3(0.455f, 0.96f, -0.18f);
            Box(k, Cab, c, 0.04f, 0.3f, 0.22f, 0.008f);
            Box(k, Cab, c + new Vector3(0, 0.153f, 0), 0.046f, 0.008f, 0.228f, 0.003f);
            Box(k, Body, new Vector3(Post - 0.01f, c.y + 0.09f, -0.06f), 0.03f, 0.03f, 0.05f, 0.003f);
            Box(k, Body, new Vector3(Post - 0.01f, c.y - 0.09f, -0.06f), 0.03f, 0.03f, 0.05f, 0.003f);
            float f = c.x + 0.02f;
            Lathe(k, Yel, new Vector3(f, c.y + 0.06f, c.z), X, 24, (0, 0), (0, 0.04f), (0.006f, 0.04f), (0.006f, 0));
            Lathe(k, Red, new Vector3(f + 0.006f, c.y + 0.06f, c.z), X, 24, (0, 0), (0, 0.014f), (0.008f, 0.016f), (0.012f, 0.024f), (0.017f, 0.022f), (0.019f, 0));
            for (int i = 0; i < 3; i++)
                Lathe(k, i == 0 ? Green : i == 1 ? Black : White, new Vector3(f, c.y - 0.07f, c.z - 0.06f + i * 0.06f), X, 14, (0, 0), (0, 0.012f), (0.01f, 0.012f), (0.012f, 0.009f), (0.012f, 0));
            Box(k, White, new Vector3(f + 0.0005f, c.y - 0.115f, c.z), 0.001f, 0.012f, 0.16f, 0.0003f);
            Box(k, Body, new Vector3(c.x, c.y - 0.04f, c.z - 0.112f), 0.03f, 0.02f, 0.004f, 0.001f);
            // Bucins por baixo, com o tubo que sobe para a travessa.
            for (int i = 0; i < 2; i++) Lathe(k, Black, new Vector3(c.x, c.y - 0.15f, c.z - 0.05f + i * 0.1f), -Y, 12, (0, 0), (0, 0.01f), (0.016f, 0.008f), (0.016f, 0));
            Rod(k, Hose, new Vector3(c.x, c.y + 0.157f, -0.08f), new Vector3(c.x, 1.135f, -0.08f), 0.011f, 10);
            Rod(k, Hose, new Vector3(c.x - 0.001f, 1.13f, -0.08f), new Vector3(Post, 1.13f, -Tube / 2 - 0.016f), 0.011f, 10);
        }

        // ---------- Proteções transparentes ----------

        static void Guards(Link k)
        {
            const float y0 = T + 0.03f, y1 = 0.78f;
            foreach (int s in Sides)
                foreach (int b in Sides)
                {
                    float z0 = b * (Tube / 2 + 0.05f), z1 = b * 0.47f, zc = (z0 + z1) / 2, len = Mathf.Abs(z1 - z0), x = s * 0.448f;
                    // Na direita, do lado da entrada, a caixa de comando fica por cima: a proteção fica mais baixa.
                    float top = s > 0 && b < 0 ? 0.78f : y1;
                    Box(k, Pane, new Vector3(x, (y0 + top) / 2, zc), 0.006f, top - y0, len - 0.02f, 0.002f);
                    Box(k, Yel, new Vector3(x, top, zc), 0.014f, 0.02f, len, 0.003f);
                    Box(k, Yel, new Vector3(x, y0, zc), 0.014f, 0.02f, len, 0.003f);
                    Box(k, Yel, new Vector3(x, (y0 + top) / 2, z1 - b * 0.007f), 0.014f, top - y0, 0.014f, 0.003f);
                    Box(k, Yel, new Vector3(x, (y0 + top) / 2, z0 + b * 0.007f), 0.014f, top - y0, 0.014f, 0.003f);
                    // Prumo que segura a proteção, aparafusado à chapa preta.
                    Box(k, Body, new Vector3(s * 0.437f, (Axis - 0.05f + y0) / 2, z1 - b * 0.03f), 0.01f, y0 - Axis + 0.05f, 0.03f, 0.002f);
                }
        }
    }
}
