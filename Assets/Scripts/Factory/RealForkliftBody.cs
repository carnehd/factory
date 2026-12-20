using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>A carroçaria e o posto de condução de cada uma das seis empilhadoras.</summary>
    public sealed partial class RealForklift
    {
        // ---------- 1 e 6: contrapeso, com garfos ou com braços para bidões ----------

        void Counter(string paint, bool drums)
        {
            var (k, s1) = (body, Small(t));
            const float w = 0.545f, floor = 0.36f;
            // Chassis e barriga.
            Side(k, Dark, -0.36f, 0.36f, 0.01f, (-1.56f, 0.15f, 0.04f), (0.34f, 0.13f, 0.03f), (0.34f, floor - 0.012f, 0.01f), (-1.56f, 0.5f, 0.02f));
            // Contrapeso fundido, atrás, e as portas da bateria dos lados.
            Side(k, paint, -w, w, 0.045f, (-1.072f, 0.48f, 0.01f), (-1.072f, 0.88f, 0.02f), (-1.5f, 0.95f, 0.16f), (-1.72f, 0.84f, 0.12f), (-1.745f, 0.56f, 0.06f), (-1.68f, 0.48f, 0.03f));
            Side(k, paint, -w, w, 0.022f, (-1.064f, 0.15f, 0.05f), (-0.64f, 0.15f, 0.02f), (-0.58f, 0.36f, 0.05f), (-0.6f, 0.86f, 0.07f), (-1.064f, 0.88f, 0.01f));
            Side(k, Dark, -0.5f, 0.5f, 0.02f, (-1.73f, 0.2f, 0.06f), (-1.58f, 0.16f, 0.03f), (-1.55f, 0.46f, 0.05f), (-1.72f, 0.478f, 0.01f));
            foreach (int s in Sides)
            {
                Vector3 o = X * s;
                // Fecho e grelha da porta, chapa do peso e farolins atrás.
                s1.On(Plastic, new Vector3(s * (w - 0.001f), 0.5f, -0.83f), Z, Y, o).Plate(Mold.Rect(0.05f, 0.11f, 0.014f), 0, 0.006f, 0.002f).Plate(Mold.Rect(0.022f, 0.07f, 0.008f), 0.005f, 0.02f, 0.004f);
                for (int i = 0; i < 7; i++) s1.On(Plastic, new Vector3(s * (w - 0.001f), 0.64f + i * 0.02f, -1.36f), Z, Y, o).Plate(Mold.Rect(0.2f, 0.01f, 0.004f, 2), 0, 0.004f, 0.001f);
                s1.On(Sign, new Vector3(s * (w + 0.001f), 0.7f, -0.83f), Z * -s, Y, o).Label(default, 0.15f, 0.075f, 0, Plaque);
                s1.On(Red, new Vector3(s * 0.42f, 0.72f, -1.735f), X, Y, -Z).Plate(Mold.Rect(0.09f, 0.13f, 0.015f), -0.02f, 0.014f, 0.005f);
                // Estribo de borracha e guarda-lamas.
                Box(k, Dark, new Vector3(s * 0.45f, 0.24f, -0.46f), new Vector3(0.17f, 0.2f, 0.25f), 0.02f, 0.008f);
                Mat(k, s1, s * 0.45f - 0.075f, s * 0.45f + 0.075f, -0.57f, -0.35f, 0.34f);
                Shell(k, paint, s > 0 ? 0.365f : -0.57f, s > 0 ? 0.57f : -0.365f, 0.1f, 0.022f, new Vector2(-0.365f, 0.24f), new Vector2(-0.35f, 0.52f), new Vector2(-0.2f, 0.665f), new Vector2(0.31f, 0.665f));
                Box(k, Dark, new Vector3(s * 0.43f, 0.64f, 0.02f), new Vector3(0.13f, 0.03f, 0.5f), 0.02f, 0.006f);
                // Cilindro que inclina o mastro.
                Vector3 lean = new Vector3(0, 0.24f, 0.97f).normalized, over = new Vector3(0, 0.97f, -0.24f).normalized, root = new Vector3(s * 0.3f, 0.56f, 0.02f);
                k.On(Plastic, root, X, over, lean).Turn(24, (0, 0), (0, 0.036f), (0.2f, 0.036f), (0.205f, 0.04f), (0.23f, 0.04f), (0.23f, 0));
                k.On(Roll, root, X, over, lean).Turn(20, (0.2f, 0.019f), (0.36f, 0.019f), (0.36f, 0));
                Box(k, Dark, new Vector3(s * 0.31f, 0.2f, 0.32f), new Vector3(0.1f, 0.26f, 0.1f), 0.02f);
                Wheel(t, new Vector3(s * 0.465f, 0.3f, 0), 0.3f, 0.19f, true);
                turners.Add(Wheel(t, new Vector3(s * 0.43f, 0.225f, -spec.axle), 0.225f, 0.15f, true));
            }
            // Tampa preta por baixo do banco.
            Side(k, Plastic, -0.46f, 0.46f, 0.02f, (-1.48f, 0.88f, 0.01f), (-0.6f, 0.82f, 0.01f), (-0.6f, 0.93f, 0.04f), (-1.12f, 0.955f, 0.05f), (-1.44f, 0.975f, 0.04f));
            Seat(k, s1, new Vector3(0, 0.935f, -0.88f));
            // Piso, pedais, painel da frente e volante.
            Box(k, Dark, new Vector3(0, floor - 0.006f, -0.2f), new Vector3(0.74f, 0.012f, 0.82f), 0.01f);
            Mat(k, s1, -0.34f, 0.34f, -0.56f, 0.1f, floor);
            Pedals(k, s1, 0.03f, floor);
            Side(k, Plastic, -0.43f, 0.43f, 0.02f, (0.17f, floor, 0.01f), (0.29f, floor, 0.01f), (0.29f, 1.03f, 0.03f), (0.2f, 1.05f, 0.03f), (0.1f, 0.88f, 0.06f), (0.17f, 0.74f, 0.05f));
            for (int i = 0; i < 6; i++) s1.On(Dark, new Vector3(-0.28f, 0.5f + i * 0.026f, 0.169f), X, Y, -Z).Plate(Mold.Rect(0.18f, 0.012f, 0.004f, 2), 0, 0.005f, 0.001f);
            SteeringWheel(k, new Vector3(0, 1.09f, -0.16f), new Vector3(0, 0.8f, 0.12f), 0.165f);
            Levers(k, new Vector3(0.24f, 1.06f, 0.13f), 3);
            Strut(k, Dark, new Vector3(0.4f, 0.98f, 0.2f), spec.console + new Vector3(0.02f, -0.05f, 0.08f), 0.05f, 0.03f, X);
            Guard(k, s1, new Vector3(0.5f, 0.66f, 0.24f), new Vector3(0.45f, 2.1f, -0.1f), new Vector3(0.46f, 0.9f, -1.42f), new Vector3(0.45f, 2.1f, -1.36f), 9);
            foreach (int s in Sides) Headlight(k, new Vector3(s * 0.45f, 1.97f, 0.02f));
            // Extintor, preso à coluna de trás.
            Vector3 fire = new Vector3(-0.36f, 1.04f, -1.36f);
            k.On(Red, fire, X, Z, Y).Turn(28, (0, 0), (0, 0.045f), (0.01f, 0.052f), (0.28f, 0.052f), (0.315f, 0.03f), (0.33f, 0.014f), (0.35f, 0.014f), (0.35f, 0));
            k.On(Plastic, fire + Y * 0.35f, X, Z, Y).Plate(Mold.Rect(0.02f, 0.1f, 0.006f), 0, 0.02f, 0.004f);
            Box(k, Dark, fire + new Vector3(0, 0.12f, 0), new Vector3(0.11f, 0.02f, 0.112f), 0.05f, 0.003f);
            Head(k, drums ? new Vector3(-0.3f, 2.44f, -1.3f) : new Vector3(-0.28f, 2.3f, -1.28f), drums ? 0.32f : 0.18f);
            Beacon(k, new Vector3(0.28f, 2.13f, -1.28f));
            greens.Add(Glow(new Vector3(0, 0.955f, -1.5f), new Vector3(0.5f, 0.02f, 0.02f), Pal.GlowGreen));
            foreach (int s in Sides) Eye(k, new Vector3(s * 0.47f, 0.2f, -1.69f), drums ? Yellow : Orange);
            Mast(s1, 0.34f, 0.42f, 2.1f);
            Rolling(0.34f, 0.42f, spec.face - 0.08f);
            var s2 = Small(carriage.t);
            if (drums) Clamp(s2); else Forks(carriage, s2, spec.face, true);
        }

        // ---------- 2: automática, com plataforma atrás para ir de pé ----------

        void Stacker()
        {
            var (k, s1) = (body, Small(t));
            // Base preta, com a plataforma atrás.
            k.On(Dark, new Vector3(0, 0, -1.28f), X, Z, Y).Plate(Mold.Rect(1.18f, 0.52f, 0.06f, 6), 0.05f, 0.4f, 0.015f, 1);
            k.On(Dark, new Vector3(0, 0, -1.77f), X, Z, Y).Plate(Mold.Rect(0.98f, 0.48f, 0.08f, 6), 0.06f, 0.17f, 0.012f, 1);
            k.On(Yellow, new Vector3(0, 0, -2), X, Z, Y).Plate(Mold.Rect(0.84f, 0.03f, 0.01f), 0.08f, 0.15f, 0.004f, 1);
            Mat(k, s1, -0.43f, 0.43f, -1.97f, -1.56f, 0.17f);
            // Coluna alta da eletrónica à esquerda; à direita a consola, baixa, por cima da qual se vê.
            Side(k, Yellow, -0.57f, -0.24f, 0.018f, (-1.5f, 0.41f, 0.02f), (-1.06f, 0.41f, 0.02f), (-1.06f, 1.4f, 0.02f), (-1.5f, 1.4f, 0.06f));
            Side(k, Yellow, -0.57f, -0.24f, 0.018f, (-1.4f, 1.45f, 0.03f), (-1.06f, 1.45f, 0.02f), (-1.06f, 2.04f, 0.04f), (-1.36f, 2.04f, 0.1f));
            Side(k, Plastic, -0.55f, -0.26f, 0.004f, (-1.4f, 1.39f, 0), (-1.08f, 1.39f, 0), (-1.08f, 1.46f, 0), (-1.4f, 1.46f, 0));
            greens.Add(Glow(new Vector3(-0.405f, 1.425f, -1.405f), new Vector3(0.28f, 0.03f, 0.012f), Pal.GlowGreen));
            greens.Add(Glow(new Vector3(-0.556f, 1.425f, -1.23f), new Vector3(0.012f, 0.03f, 0.3f), Pal.GlowGreen));
            Side(k, Yellow, -0.23f, 0.57f, 0.02f, (-1.5f, 0.41f, 0.02f), (-1.06f, 0.41f, 0.02f), (-1.06f, 0.98f, 0.03f), (-1.2f, 1.02f, 0.05f), (-1.5f, 0.94f, 0.06f));
            Side(k, Plastic, -0.2f, 0.54f, 0.006f, (-1.46f, 0.9f, 0.01f), (-1.1f, 0.96f, 0.01f), (-1.1f, 1.02f, 0.01f), (-1.2f, 1.032f, 0.02f), (-1.46f, 0.965f, 0.01f));
            Cushion(k, Vinyl, new Vector3(0.17f, 0.72f, -1.498f), X, Y, -Z, 0.62f, 0.3f, 0.04f, 0.05f, 0.03f);
            foreach (int s in Sides)
            {
                Vector3 o = X * s;
                s1.On(Plastic, new Vector3(s * 0.57f, 0.62f, -1.28f), Z, Y, o).Plate(Mold.Rect(0.05f, 0.1f, 0.012f), 0, 0.006f, 0.002f).Plate(Mold.Rect(0.02f, 0.066f, 0.008f), 0.005f, 0.018f, 0.004f);
                for (int i = 0; i < 7; i++) s1.On(Plastic, new Vector3(s * 0.57f, 0.76f + i * 0.02f, -1.28f), Z, Y, o).Plate(Mold.Rect(0.24f, 0.01f, 0.004f, 2), 0, 0.004f, 0.001f);
                s1.On(Sign, new Vector3(s * 0.5712f, 0.5f, -1.18f), Z * -s, Y, o).Label(default, 0.13f, 0.065f, 0, Plaque);
                // Barras acolchoadas que seguram o condutor dos lados.
                k.On(Dark, default, X, Y, Z).Pipe(0.021f, 0.1f, new Vector3(s * 0.48f, 0.85f, -1.48f), new Vector3(s * 0.48f, 1.12f, -1.58f), new Vector3(s * 0.48f, 1.12f, -1.96f), new Vector3(s * 0.47f, 0.17f, -1.96f));
                k.On(Vinyl, new Vector3(s * 0.48f, 1.12f, -1.87f), X, Y, Z).Turn(26, (0, 0.022f), (0.004f, 0.034f), (0.2f, 0.034f), (0.204f, 0.022f));
                // Pernas por fora da palete, com uma roda na ponta.
                Box(k, Dark, new Vector3(s * 0.735f, 0.12f, -0.62f), new Vector3(0.085f, 0.1f, 1.12f), 0.012f, 0.008f);
                Box(k, Dark, new Vector3(s * 0.64f, 0.14f, -1.12f), new Vector3(0.24f, 0.13f, 0.17f), 0.02f, 0.008f);
                foreach (int a in Sides) k.On(Dark, new Vector3(s * 0.735f + a * 0.038f, 0, 0), Z, Y, X).Plate(Mold.Round(5, (-0.12f, 0.06f, 0.02f), (0.06f, 0.06f, 0.04f), (0.09f, 0.12f, 0.04f), (0.05f, 0.17f, 0.03f), (-0.12f, 0.17f, 0.01f)), -0.006f, 0.006f, 0.002f, 1);
                Wheel(t, new Vector3(s * 0.735f, 0.06f, 0), 0.06f, 0.06f, false, Tan);
                greens.Add(Glow(new Vector3(s * 0.735f, 0.12f, 0.086f), new Vector3(0.04f, 0.03f, 0.008f), Pal.GlowGreen));
                Eye(k, new Vector3(s * 0.52f, 0.4f, -1.49f));
                Eye(k, new Vector3(s * 0.69f, 0.2f, -1.1f));
                Wheel(t, new Vector3(s * 0.42f, 0.06f, -1.88f), 0.06f, 0.05f, false);
                Strut(k, Dark, new Vector3(s * 0.33f, 1.98f, -1.08f), new Vector3(s * 0.33f, 1.98f, -0.98f), 0.04f, 0.06f, X);
                Headlight(k, new Vector3(s * 0.5f, 0.86f, -1.03f));
            }
            turners.Add(Wheel(t, new Vector3(0, 0.12f, -spec.axle), 0.12f, 0.1f, false, Tan));
            SteeringWheel(k, new Vector3(0.04f, 1.14f, -1.46f), new Vector3(0.04f, 0.95f, -1.32f), 0.12f);
            Levers(k, new Vector3(0.22f, 1.04f, -1.16f), 2);
            Strut(k, Dark, new Vector3(0.4f, 0.98f, -1.24f), spec.console + new Vector3(0, -0.03f, 0.07f), 0.05f, 0.03f, X);
            Head(k, new Vector3(-0.42f, 2.42f, -1.24f), 0.38f);
            Beacon(k, new Vector3(-0.42f, 2.035f, -1.13f));
            Mast(s1, 0.34f, -0.92f, 2.2f);
            Rolling(0.34f, -0.92f, spec.face - 0.08f);
            Forks(carriage, Small(carriage.t), spec.face, true);
        }

        // ---------- 3: retrátil ----------

        void Reach()
        {
            var (k, s1) = (body, Small(t));
            // Base verde, com as duas pernas compridas.
            k.On(Green, new Vector3(0, 0, -1.43f), X, Z, Y).Plate(Mold.Rect(1.26f, 1.12f, 0.1f, 8), 0.1f, 0.42f, 0.02f, 0.6f);
            k.On(Rubber, new Vector3(0, 0, -1.43f), X, Z, Y).Plate(Mold.Rect(1.275f, 1.135f, 0.105f, 8), 0.13f, 0.17f, 0.01f);
            foreach (int s in Sides)
            {
                Vector3 o = X * s;
                Box(k, Green, new Vector3(s * 0.565f, 0.215f, -0.5f), new Vector3(0.13f, 0.15f, 0.92f), 0.012f, 0.012f);
                k.On(Green, new Vector3(s * 0.565f, 0, 0), Z, Y, X).Plate(Mold.Round(4, (-0.98f, 0.13f, 0.02f), (-0.8f, 0.14f, 0.01f), (-0.8f, 0.29f, 0.02f), (-0.98f, 0.42f, 0.05f)), -0.064f, 0.064f, 0.008f, 0.6f);
                foreach (int a in Sides) k.On(Green, new Vector3(s * 0.565f + a * 0.057f, 0, 0), Z, Y, X).Plate(Mold.Round(5, (-0.14f, 0.15f, 0.03f), (0.02f, 0.1f, 0.03f), (0.06f, 0.16f, 0.05f), (-0.02f, 0.288f, 0.05f), (-0.14f, 0.288f, 0.01f)), -0.008f, 0.008f, 0.002f, 1);
                k.On(Bolt, new Vector3(s * 0.63f, 0.14f, 0), Z, Y, o).Bolt(0.034f, s);
                Wheel(t, new Vector3(s * 0.565f, 0.14f, 0), 0.14f, 0.09f, false, Tan);
                // Calha onde o mastro corre.
                Box(k, Steel, new Vector3(s * 0.485f, 0.24f, -0.55f), new Vector3(0.03f, 0.05f, 0.94f), 0.006f);
                // Laterais brancas, com a entrada ao meio.
                Side(k, White, s > 0 ? 0.39f : -0.62f, s > 0 ? 0.62f : -0.39f, 0.035f, (-1.93f, 0.43f, 0.03f), (-0.9f, 0.43f, 0.03f), (-0.9f, 0.86f, 0.1f), (-1.02f, 1, 0.1f), (-1.86f, 1.02f, 0.12f), (-1.95f, 0.9f, 0.1f));
                s1.On(Dark, new Vector3(s * 0.62f, 0.73f, -1.3f), Z, Y, o).Plate(Mold.Rect(0.035f, 0.06f, 0.017f, 5), -0.002f, 0.004f, 0.001f);
                s1.On(Plastic, new Vector3(s * 0.6205f, 0.71f, -1.42f), Z, Y, o).Plate(Mold.Rect(0.004f, 0.5f, 0.001f, 1), 0, 0.001f);
                for (int i = 0; i < 6; i++) s1.On(Plastic, new Vector3(s * 0.63f, 0.2f + i * 0.02f, -1.2f), Z, Y, o).Plate(Mold.Rect(0.16f, 0.01f, 0.004f, 2), -0.002f, 0.003f, 0.001f);
                s1.On(Sign, new Vector3(s * 0.6205f, 0.56f, -1.15f), Z * -s, Y, o).Label(default, 0.13f, 0.065f, 0, Plaque);
                greens.Add(Glow(new Vector3(s * 0.622f, 0.62f, -1.78f), new Vector3(0.008f, 0.2f, 0.016f), Pal.GlowGreen));
                Eye(k, new Vector3(s * 0.5f, 0.2f, -1.94f), Green);
            }
            // Motor atrás do banco, com tampa verde.
            Side(k, White, -0.4f, 0.4f, 0.02f, (-1.94f, 0.43f, 0.03f), (-1.76f, 0.43f, 0.01f), (-1.74f, 0.98f, 0.03f), (-1.88f, 1, 0.1f), (-1.95f, 0.9f, 0.08f));
            Box(k, Green, new Vector3(0, 1.025f, -1.82f), new Vector3(1.16f, 0.03f, 0.2f), 0.05f, 0.012f);
            turners.Add(Wheel(t, new Vector3(0.25f, 0.16f, -spec.axle), 0.16f, 0.1f, false, Tan));
            Wheel(t, new Vector3(-0.3f, 0.09f, -1.7f), 0.09f, 0.06f, false, Tan);
            // Posto: piso baixo, banco, volante pequeno à esquerda e alavancas à direita.
            Box(k, Dark, new Vector3(0, 0.425f, -1.28f), new Vector3(0.78f, 0.012f, 0.78f), 0.02f);
            Mat(k, s1, -0.37f, 0.37f, -1.2f, -0.94f, 0.43f);
            Pedals(k, s1, -0.98f, 0.43f);
            Box(k, Plastic, new Vector3(0, 0.53f, -1.5f), new Vector3(0.5f, 0.2f, 0.44f), 0.04f, 0.015f);
            Seat(k, s1, new Vector3(0, 0.63f, -1.48f));
            Side(k, Plastic, -0.6f, 0.6f, 0.012f, (-0.92f, 0.44f, 0.01f), (-0.85f, 0.44f, 0.01f), (-0.85f, 0.94f, 0.02f), (-0.92f, 0.95f, 0.02f));
            SteeringWheel(k, new Vector3(-0.2f, 1.04f, -1.08f), new Vector3(-0.2f, 0.84f, -0.91f), 0.12f);
            Box(k, Plastic, new Vector3(-0.2f, 0.82f, -0.94f), new Vector3(0.2f, 0.12f, 0.12f), 0.03f, 0.015f);
            Levers(k, new Vector3(0.05f, 0.98f, -0.93f), 3, 0.05f);
            Strut(k, Dark, new Vector3(0.46f, 0.98f, -1.02f), spec.console + new Vector3(0.02f, -0.03f, 0.06f), 0.05f, 0.03f, X);
            Guard(k, s1, new Vector3(0.55f, 0.9f, -0.97f), new Vector3(0.52f, 2.12f, -0.97f), new Vector3(0.55f, 0.98f, -1.84f), new Vector3(0.52f, 2.12f, -1.8f), 6);
            foreach (int s in Sides) Headlight(k, new Vector3(s * 0.52f, 1.98f, -0.88f));
            Beacon(k, new Vector3(0.3f, 2.15f, -1.72f));
            // Projetor azul no teto, que avisa quem está atrás.
            Box(k, Plastic, new Vector3(-0.3f, 2.17f, -1.84f), new Vector3(0.09f, 0.07f, 0.08f), 0.015f, 0.006f);
            Glow(new Vector3(-0.3f, 2.165f, -1.884f), new Vector3(0.05f, 0.04f, 0.008f), Pal.GlowBlue);
            float z = spec.face - 0.2f;
            Mast(Small(mast.t), 0.36f, z, 2.35f, 0.2f);
            foreach (int s in Sides)
            {
                // O mastro corre nas calhas das pernas.
                Box(mast, Dark, new Vector3(s * 0.41f, 0.3f, z), new Vector3(0.12f, 0.2f, 0.2f), 0.02f, 0.006f);
                greens.Add(Glow(new Vector3(s * 0.3715f, 1.3f, z), new Vector3(0.005f, 0.5f, 0.03f), Pal.GlowGreen, mast.t));
            }
            Head(mast, new Vector3(-0.25f, 2.37f, z), 0);
            Rolling(0.36f, z, spec.face - 0.08f);
            Forks(carriage, Small(carriage.t), spec.face, true, 0.46f);
        }

        // ---------- 4: corredor estreito ----------

        void Aisle()
        {
            var (k, s1) = (body, Small(t));
            // Base comprida, com o para-choques redondo à frente.
            k.On(Dark, new Vector3(0, 0, -0.96f), X, Z, Y).Plate(Mold.Rect(1.08f, 2.7f, 0.14f, 8), 0.06f, 0.32f, 0.02f, 1);
            k.On(Rubber, new Vector3(0, 0, -0.96f), X, Z, Y).Plate(Mold.Rect(1.1f, 2.72f, 0.15f, 8), 0.1f, 0.15f, 0.012f);
            // Dois blocos atrás: bateria e motores.
            var blocks = new[] { (z: -1.27f, wide: 0.5f, top: 1.24f), (z: -1.93f, wide: 0.62f, top: 1.14f) };
            foreach (int s in Sides)
            {
                Vector3 o = X * s;
                Wheel(t, new Vector3(s * 0.525f, 0.13f, 0), 0.13f, 0.11f, false, Tan);
                Wheel(t, new Vector3(s * 0.5f, 0.13f, -2.05f), 0.13f, 0.1f, false, Tan);
                Shell(k, Dark, s > 0 ? 0.46f : -0.6f, s > 0 ? 0.6f : -0.46f, 0.08f, 0.02f, new Vector2(-0.2f, 0.16f), new Vector2(-0.14f, 0.3f), new Vector2(0.14f, 0.3f), new Vector2(0.2f, 0.16f));
                foreach (float a in new[] { -0.1f, 0.1f }) s1.On(Bolt, new Vector3(s * 0.54f, 0.4f, a), Z, Y, o).Bolt(0.026f, a * 20);
                foreach (var (z, wide, top) in blocks)
                {
                    k.On(Orange, new Vector3(s * 0.535f, (0.4f + top) / 2 - 0.02f, z), Z, Y, o).Plate(Mold.Rect(wide - 0.1f, top - 0.52f, 0.03f, 5), -0.004f, 0.016f, 0.005f, 0.6f);
                    s1.On(Plastic, new Vector3(s * 0.551f, top - 0.2f, z + wide / 2 - 0.12f), Z, Y, o).Plate(Mold.Rect(0.035f, 0.09f, 0.01f), -0.002f, 0.004f, 0.002f);
                }
                // Laterais da cabine, baixas à porta.
                Side(k, Dark, s > 0 ? 0.44f : -0.54f, s > 0 ? 0.54f : -0.44f, 0.02f, (-0.98f, 0.33f, 0.01f), (0.12f, 0.33f, 0.02f), (0.12f, 0.6f, 0.005f), (-0.98f, 0.6f, 0.005f));
                Side(k, Dark, s > 0 ? 0.44f : -0.54f, s > 0 ? 0.54f : -0.44f, 0.02f, (-0.36f, 0.59f, 0.005f), (0.12f, 0.59f, 0.005f), (0.12f, 0.92f, 0.08f), (-0.24f, 0.92f, 0.05f));
                s1.On(Sign, new Vector3(s * 0.541f, 0.46f, -0.4f), Z * -s, Y, o).Label(default, 0.14f, 0.07f, 0, Plaque);
                s1.On(Sign, new Vector3(s * 0.541f, 0.74f, -0.06f), Z * -s, Y, o).Label(default, 0.11f, 0.11f, 0, Danger);
                Eye(k, new Vector3(s * 0.46f, 0.32f, -2.28f), Orange);
                greens.Add(Glow(new Vector3(s * 0.22f, 0.24f, 0.392f), new Vector3(0.22f, 0.018f, 0.01f), Pal.GlowGreen));
            }
            foreach (var (z, wide, top) in blocks)
            {
                Box(k, Dark, new Vector3(0, (0.33f + top) / 2, z), new Vector3(1.08f, top - 0.33f, wide), 0.07f, 0.025f);
                Box(k, Plastic, new Vector3(0, top + 0.012f, z), new Vector3(0.86f, 0.03f, wide - 0.14f), 0.04f, 0.01f);
                for (int i = 0; i < 6; i++) s1.On(Plastic, new Vector3(0, top + 0.027f, z - 0.12f + i * 0.05f), X, Z, Y).Plate(Mold.Rect(0.5f, 0.018f, 0.006f, 2), 0, 0.008f, 0.002f);
            }
            k.On(Plastic, new Vector3(0, 0.7f, -2.245f), X, Y, -Z).Plate(Mold.Rect(0.6f, 0.5f, 0.04f, 5), -0.004f, 0.01f, 0.004f, 1);
            for (int i = 0; i < 12; i++) s1.On(Dark, new Vector3(0, 0.52f + i * 0.03f, -2.253f), X, Y, -Z).Plate(Mold.Rect(0.52f, 0.014f, 0.006f, 2), 0, 0.006f, 0.0015f, 1);
            turners.Add(Wheel(t, new Vector3(0, 0.14f, -spec.axle), 0.14f, 0.11f, false, Tan));
            // Cabine.
            Box(k, Dark, new Vector3(0, 0.335f, -0.42f), new Vector3(0.92f, 0.02f, 1.1f), 0.02f);
            Mat(k, s1, -0.4f, 0.4f, -0.5f, 0.02f, 0.345f);
            Pedals(k, s1, -0.1f, 0.345f);
            Box(k, Plastic, new Vector3(0, 0.49f, -0.74f), new Vector3(0.52f, 0.28f, 0.44f), 0.04f, 0.015f);
            Seat(k, s1, new Vector3(0, 0.63f, -0.74f));
            Side(k, Plastic, -0.44f, 0.44f, 0.015f, (-0.02f, 0.35f, 0.01f), (0.1f, 0.35f, 0.01f), (0.1f, 0.95f, 0.03f), (0, 0.96f, 0.03f), (-0.08f, 0.84f, 0.05f), (-0.02f, 0.7f, 0.04f));
            SteeringWheel(k, new Vector3(-0.1f, 1.03f, -0.28f), new Vector3(-0.1f, 0.76f, -0.02f), 0.14f);
            Levers(k, new Vector3(0.14f, 0.98f, 0.02f), 3, 0.05f);
            Strut(k, Dark, new Vector3(0.38f, 0.92f, 0.02f), spec.console + new Vector3(0, -0.03f, 0.07f), 0.05f, 0.03f, X);
            Guard(k, s1, new Vector3(0.5f, 0.88f, 0.07f), new Vector3(0.48f, 2.12f, 0.02f), new Vector3(0.5f, 0.6f, -0.95f), new Vector3(0.48f, 2.12f, -0.95f), 7);
            foreach (int s in Sides) Headlight(k, new Vector3(s * 0.49f, 1.97f, 0.12f));
            Beacon(k, new Vector3(0.3f, 2.15f, -0.86f));
            Head(k, new Vector3(-0.3f, 2.3f, -0.86f), 0.16f);
            const float z0 = 0.25f;
            Mast(s1, 0.3f, z0, 2.4f);
            greens.Add(Glow(new Vector3(0, 2.41f, z0 - 0.08f), new Vector3(0.12f, 0.03f, 0.03f), Pal.GlowGreen));
            // Quadro de calhas, carrinho que corre nele, e a torre dos garfos que roda.
            Rolling(0.3f, z0, 0.42f);
            var s2 = Small(carriage.t);
            foreach (float y in new[] { 0.04f, 0.52f })
            {
                carriage.On(Dark, new Vector3(0, y, 0.46f), Z, Y, X).Plate(Mold.Rect(0.07f, 0.09f, 0.01f), -0.73f, 0.73f, 0.004f, 1);
                carriage.On(Roll, new Vector3(0, y, 0.498f), Z, Y, X).Plate(Mold.Rect(0.01f, 0.04f, 0.003f), -0.7f, 0.7f, 0.001f, 1);
                for (int i = -13; i <= 13; i++) s2.On(Steel, new Vector3(i * 0.05f, y - 0.052f, 0.46f), Z, X, Y).Plate(Mold.Rect(0.05f, 0.02f, 0.003f, 1), -0.004f, 0.004f, 0.002f);
                foreach (int s in Sides) s2.On(Bolt, new Vector3(s * 0.69f, y, 0.496f), X, Y, Z).Bolt(0.026f, s + y);
            }
            foreach (int s in Sides) Box(carriage, Dark, new Vector3(s * 0.73f, 0.28f, 0.46f), new Vector3(0.03f, 0.58f, 0.08f), 0.01f);
            slide = new Link("Carrinho", carriage.t);
            Face(slide, Dark, new Vector3(0, 0.28f, 0.525f), new Vector3(0.26f, 0.6f, 0.04f), 0.03f, 0.008f);
            slide.On(Plastic, new Vector3(0, 0, PivotZ), X, Z, Y).Turn(32, (-0.03f, 0), (-0.03f, 0.075f), (-0.02f, 0.085f), (0.05f, 0.085f), (0.06f, 0.06f), (0.5f, 0.06f), (0.51f, 0.085f), (0.58f, 0.085f), (0.59f, 0.075f), (0.59f, 0));
            foreach (float y in new[] { 0.01f, 0.545f }) Box(slide, Dark, new Vector3(0, y, 0.58f), new Vector3(0.2f, 0.06f, 0.12f), 0.02f);
            tower = new Link("Torre", slide.t);
            tower.t.localPosition = Z * PivotZ;
            foreach (int s in Sides) foreach (float y in new[] { 0.1f, 0.46f }) Strut(tower, Dark, new Vector3(s * 0.08f, y, 0.02f), new Vector3(s * 0.3f, y, Neck - 0.06f), 0.07f, 0.05f, X);
            foreach (float y in new[] { 0.07f, 0.43f }) tower.On(Dark, new Vector3(0, y, 0), X, Z, Y).Turn(30, (0, 0.06f), (0, 0.1f), (0.06f, 0.1f), (0.06f, 0.06f));
            Forks(tower, Small(tower.t), Neck, false, 0.46f);
            Box(tower, Dark, new Vector3(0, 0.62f, Neck - 0.06f), new Vector3(0.9f, 0.05f, 0.03f), 0.01f);
            foreach (int s in Sides) Box(tower, Dark, new Vector3(s * 0.43f, 0.5f, Neck - 0.06f), new Vector3(0.04f, 0.24f, 0.03f), 0.01f);
        }

        // ---------- 5: rasteira ----------

        void Pallet()
        {
            var (k, s1) = (body, Small(t));
            bar = true;
            k.On(Dark, new Vector3(0, 0, -1.5f), X, Z, Y).Plate(Mold.Rect(0.9f, 0.78f, 0.09f, 8), 0.05f, 0.25f, 0.015f, 1);
            // Caixa cinzenta, com a faixa amarela do lado dos garfos.
            Side(k, White, -0.44f, 0.44f, 0.045f, (-1.87f, 0.28f, 0.03f), (-1.34f, 0.28f, 0.01f), (-1.34f, 1.02f, 0.01f), (-1.56f, 1.02f, 0.1f), (-1.82f, 0.94f, 0.12f));
            Side(k, Yellow, -0.44f, 0.44f, 0.02f, (-1.33f, 0.46f, 0.01f), (-1.14f, 0.46f, 0.02f), (-1.14f, 0.92f, 0.1f), (-1.24f, 1.02f, 0.06f), (-1.33f, 1.02f, 0.01f));
            Side(k, White, -0.44f, 0.44f, 0.02f, (-1.33f, 0.1f, 0.02f), (-1.14f, 0.1f, 0.02f), (-1.14f, 0.45f, 0.01f), (-1.33f, 0.45f, 0.01f));
            greens.Add(Glow(new Vector3(0, 0.265f, -1.872f), new Vector3(0.72f, 0.022f, 0.014f), Pal.GlowGreen));
            foreach (int s in Sides)
            {
                Vector3 o = X * s;
                greens.Add(Glow(new Vector3(s * 0.437f, 0.265f, -1.6f), new Vector3(0.014f, 0.022f, 0.44f), Pal.GlowGreen));
                Eye(k, new Vector3(s * 0.4f, 0.26f, -1.85f));
                s1.On(Bolt, new Vector3(s * 0.44f, 0.5f, -1.24f), Z, Y, o).Bolt(0.016f, s);
                s1.On(Bolt, new Vector3(s * 0.44f, 0.36f, -1.42f), Z, Y, o).Bolt(0.016f, s);
                for (int i = 0; i < 7; i++) s1.On(Plastic, new Vector3(s * 0.44f, 0.7f + i * 0.02f, -1.5f), Z, Y, o).Plate(Mold.Rect(0.16f, 0.01f, 0.004f, 2), -0.002f, 0.003f, 0.001f);
                s1.On(Sign, new Vector3(s * 0.4412f, 0.6f, -1.5f), Z * -s, Y, o).Label(default, 0.13f, 0.065f, 0, Plaque);
                // Garfos largos e baixos, com as rodas na ponta.
                carriage.On(White, new Vector3(s * 0.27f, 0, 0), Z, Y, X).Plate(Mold.Round(4, (-1.12f, -0.05f, 0.005f), (0.0f, -0.05f, 0.01f), (0.09f, -0.02f, 0.02f), (0.07f, 0, 0.01f), (-1.12f, 0, 0.005f)), -0.078f, 0.078f, 0.004f, 1);
                foreach (float z in new[] { -0.036f, 0.036f }) Wheel(t, new Vector3(s * 0.27f, 0.035f, z), 0.035f, 0.07f, false, Tan);
                Wheel(t, new Vector3(s * 0.33f, 0.06f, -1.62f), 0.06f, 0.05f, false);
                // Barras para o condutor se segurar.
                k.On(Dark, default, X, Y, Z).Pipe(0.018f, 0.08f, new Vector3(s * 0.41f, 0.8f, -1.8f), new Vector3(s * 0.41f, 1.06f, -1.94f), new Vector3(s * 0.41f, 1.06f, -2.29f), new Vector3(s * 0.4f, 0.16f, -2.29f));
                k.On(Vinyl, new Vector3(s * 0.41f, 1.06f, -2.21f), X, Y, Z).Turn(24, (0, 0.019f), (0.004f, 0.03f), (0.18f, 0.03f), (0.184f, 0.019f));
                Headlight(k, new Vector3(s * 0.34f, 0.6f, -1.17f));
            }
            Face(carriage, White, new Vector3(0, 0.12f, -1.1f), new Vector3(0.72f, 0.32f, 0.03f), 0.02f, 0.006f);
            k.On(Dark, new Vector3(0, 0, -2.1f), X, Z, Y).Plate(Mold.Rect(0.86f, 0.48f, 0.08f, 6), 0.07f, 0.155f, 0.012f, 1);
            k.On(Yellow, new Vector3(0, 0, -2.335f), X, Z, Y).Plate(Mold.Rect(0.72f, 0.03f, 0.01f), 0.08f, 0.14f, 0.004f, 1);
            Mat(k, s1, -0.39f, 0.39f, -2.31f, -1.89f, 0.155f);
            turners.Add(Wheel(t, new Vector3(0, 0.11f, -spec.axle), 0.11f, 0.1f, false));
            Cushion(k, Vinyl, new Vector3(0, 0.62f, -1.868f), X, Y, -Z, 0.5f, 0.3f, 0.04f, 0.05f, 0.03f);
            // Guiador com dois punhos, em vez de volante.
            Vector3 at = new Vector3(-0.17f, 1.23f, -1.64f), foot = new Vector3(-0.17f, 0.97f, -1.54f);
            wheelTilt = new Vector3(0, 0.87f, -0.5f).normalized;
            wheel = new Link("Guiador", t);
            wheel.t.localPosition = at;
            wheel.On(Plastic, default, X, Z, Y).Plate(Mold.Rect(0.16f, 0.12f, 0.04f, 6), -0.03f, 0.035f, 0.014f);
            foreach (int s in Sides)
            {
                wheel.On(Dark, default, X, Y, Z).Pipe(0.013f, 0.03f, new Vector3(s * 0.06f, 0, 0), new Vector3(s * 0.15f, 0.01f, 0), new Vector3(s * 0.17f, 0.02f, -0.12f));
                wheel.On(Rubber, new Vector3(s * 0.158f, 0.0145f, -0.04f), X, Y, new Vector3(s * 0.16f, 0.08f, -0.98f).normalized).Turn(20, (0, 0.014f), (0.004f, 0.019f), (0.025f, 0.017f), (0.05f, 0.0195f), (0.09f, 0.018f), (0.1f, 0.012f), (0.1f, 0));
                wheel.On(Yellow, new Vector3(s * 0.05f, 0.034f, -0.02f), X, Z, Y).Turn(20, (0, 0.016f), (0.006f, 0.015f), (0.008f, 0.011f), (0.008f, 0));
            }
            Vector3 stem = (at - foot).normalized;
            k.On(Dark, foot, X, Vector3.Cross(stem, X), stem).Turn(20, (0, 0.03f), (0.26f, 0.024f), (0.26f, 0));
            Strut(k, Dark, new Vector3(0.14f, 0.98f, -1.5f), spec.console + new Vector3(0, -0.03f, 0.06f), 0.06f, 0.03f, X);
            Head(k, new Vector3(-0.28f, 1.1f, -1.26f), 0.09f);
            Beacon(k, new Vector3(0.36f, 1.02f, -1.26f));
        }
    }
}
