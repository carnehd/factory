using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O corpo de quem anda a pé, visto pelos próprios olhos: mangas, luvas, calças e botas de trabalho. As mangas e as
    /// calças são tecido que se dobra nos cotovelos e nos joelhos; as pernas dão passos do tamanho do que se anda. A cabeça
    /// só existe para fazer sombra.
    /// </summary>
    public sealed class WalkBody
    {
        const float Thigh = 0.43f, Shin = 0.42f, Upper = 0.3f, Fore = 0.27f, Ankle = 0.1f, Cycle = 1.5f;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };

        public readonly Transform t;
        public int Triangles { get; }

        readonly Transform torso;
        readonly WalkHand[] hands = new WalkHand[2];
        readonly Transform[] boots = new Transform[2];
        readonly Sleeve[] arms = new Sleeve[2], legs = new Sleeve[2];
        readonly Vector3[] feet = new Vector3[2], grips = new Vector3[2];
        float phase, run, walk, yaw, sense = 1;
        bool fresh = true;

        /// <summary>Onde estão as mãos e os pés, e o maior erro dos braços e das pernas, para os ensaios.</summary>
        public Vector3 Hand(int i) => hands[i].t.position;
        public Vector3 Boot(int i) => boots[i].position;
        public float Missed { get; private set; }

        public WalkBody(Transform parent)
        {
            t = new GameObject("Quem anda a pé").transform;
            t.SetParent(parent, false);
            for (int i = 0; i < 2; i++)
            {
                // Raio ao longo da manga, do ombro ao punho, e da perna das calças, da anca à bainha.
                arms[i] = new Sleeve("Manga", t, "RealJacket", Upper + 0.085f, Upper, Fore, 41 + i, 0.072f, 0.064f, 0.057f, 0.054f, 0.049f, 0.046f);
                legs[i] = new Sleeve("Calça", t, "RealCloth", 9, Thigh, Shin, 57 + i, 0.102f, 0.094f, 0.078f, 0.074f, 0.068f, 0.069f);
                hands[i] = new WalkHand(t, Sides[i]);
                Triangles += hands[i].Triangles + arms[i].Triangles + legs[i].Triangles;
                var boot = new Link("Bota", t);
                Boot(boot);
                Triangles += boot.Show();
                boots[i] = boot.t;
            }
            var body = new Link("Casaco", t);
            Jacket(body);
            Triangles += body.Show();
            torso = body.t;
            var head = new Link("Cabeça", torso);
            head.On("RealYellow", new Vector3(0, 0.72f, 0.06f), X, Z, Y).Turn(20, (-0.14f, 0), (-0.12f, 0.06f), (-0.04f, 0.085f), (0.02f, 0.14f), (0.03f, 0.13f), (0.1f, 0.1f), (0.15f, 0));
            head.Show();
            foreach (var r in head.t.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            Show(false);
        }

        public void Show(bool on)
        {
            if (on && !t.gameObject.activeSelf) fresh = true;
            t.gameObject.SetActive(on);
        }

        // ---------- A cada instante ----------

        /// <param name="at">Sítio no chão, por baixo dos olhos.</param>
        /// <param name="speed">Velocidade vista dali: x para a direita, y para a frente.</param>
        /// <param name="eye">Altura dos olhos.</param>
        /// <param name="pitch">Para baixo é positivo.</param>
        public void Tick(Vector3 at, float look, Vector2 speed, float eye, float pitch, float dt)
        {
            float v = speed.magnitude, off = Mathf.DeltaAngle(yaw, look);
            if (fresh) (fresh, yaw, off, walk, run) = (false, look, 0, 0, 0);
            walk = Mathf.MoveTowards(walk, Mathf.Clamp01(v / 1.1f), 5 * dt);
            run = Mathf.MoveTowards(run, Mathf.Clamp01((v - 2.4f) / 1.8f), 4 * dt);
            // Parado, só vira os pés quando a cabeça já virou muito.
            float most = Mathf.Lerp(50, 0, walk), step = Mathf.Abs(off) > most ? (Mathf.Abs(off) - most) * Mathf.Min(1, 12 * dt) : 0;
            yaw = Mathf.Repeat(yaw + Mathf.Sign(off) * step, 360);
            float small = Mathf.Clamp01(step / Mathf.Max(dt, 1e-4f) / 60) * (1 - walk);
            float stride = Mathf.Lerp(Cycle, 2.5f, run);
            phase = Mathf.Repeat(phase + (v / stride + small * 1.2f) * dt, 1);
            float going = Mathf.Max(walk, small * 0.35f);

            float crouch = Mathf.Clamp01((1.66f - eye) / 0.71f), down = Mathf.Clamp01(pitch / 75);
            var turn = Quaternion.Euler(0, yaw, 0);
            t.SetLocalPositionAndRotation(at, turn);
            Vector2 way = v > 0.05f ? speed / v : Vector2.up;
            // Ao olhar para baixo a cabeça vai para a frente, por isso o corpo fica para trás.
            sense = Mathf.MoveTowards(sense, way.y, 6 * dt);
            float back = -0.1f - 0.1f * down, beat = Mathf.Abs(Mathf.Sin(phase * Mathf.PI * 2));
            float hip = Mathf.Lerp(Mathf.Lerp(0.962f, 0.9f, going), 0.44f, crouch) + beat * 0.025f * going;
            float lean = 4 * walk + 9 * run + 22 * crouch;
            var tilt = Quaternion.Euler(lean, Mathf.Sin(phase * Mathf.PI * 2) * 5 * going, 0);
            var waist = new Vector3(0, hip, back - 0.16f * crouch);
            // Os ombros rodam ao contrário das ancas.
            var chest = Quaternion.Euler(lean, -Mathf.Cos(phase * Mathf.PI * 2) * 6 * going * sense, 0);
            torso.SetLocalPositionAndRotation(waist, chest);
            Missed = 0;

            for (int i = 0; i < 2; i++)
            {
                int s = Sides[i];
                float p = Mathf.Repeat(phase + (i == 0 ? 0 : 0.5f), 1), stance = Mathf.Lerp(0.6f, 0.42f, run), reach = Mathf.Lerp(0.3f, 0.42f, run) * going, along, high = 0, heel;
                if (p < stance)
                {
                    float k = p / stance;
                    along = Mathf.Lerp(reach, -reach, k);
                    heel = Mathf.Lerp(-14, 0, Mathf.Clamp01(k * 6)) + Mathf.Clamp01((k - 0.6f) / 0.4f) * 28;
                    high = Mathf.Clamp01((k - 0.6f) / 0.4f) * 0.07f;
                }
                else
                {
                    float k = (p - stance) / (1 - stance), soft = k * k * (3 - 2 * k);
                    along = Mathf.Lerp(-reach, reach, soft);
                    high = Mathf.Sin(k * Mathf.PI) * Mathf.Lerp(0.09f, 0.24f, run) + (1 - k) * 0.07f;
                    heel = Mathf.Lerp(28 + 30 * run, -14, k);
                }
                (high, heel) = (high * going, heel * going * Mathf.Max(0.3f, way.y));
                var hipAt = waist + tilt * new Vector3(s * 0.095f, -0.02f, 0);
                var foot = new Vector3(s * 0.105f + way.x * along, Ankle + high, back + 0.02f + way.y * along + 0.1f * crouch * (i == 0 ? 1 : -0.9f));
                if (crouch > 0 && i == 1) { foot.y += 0.08f * crouch; heel += 30 * crouch; }
                var knee = Bend(hipAt, ref foot, Thigh, Shin, Z + X * (s * 0.12f));
                legs[i].Set(hipAt, knee, foot, X);
                boots[i].SetLocalPositionAndRotation(foot, Quaternion.Euler(heel, s * 5, 0));
                feet[i] = foot;

                // O braço vai ao contrário da perna do mesmo lado.
                // Pendurado ao lado do corpo: a andar balança do ombro, com o cotovelo quase direito; a correr o cotovelo dobra.
                float ahead = (1 - Mathf.Cos(p * Mathf.PI * 2) * sense) / 2;
                float lift = Mathf.Lerp(2, Mathf.Lerp(Mathf.Lerp(-20, 15, ahead), Mathf.Lerp(-48, 12, ahead), run), going) * Mathf.Deg2Rad;
                float fold = lift + Mathf.Lerp(11, Mathf.Lerp(Mathf.Lerp(8, 18, ahead), Mathf.Lerp(82, 94, ahead), run), going) * Mathf.Deg2Rad;
                var shoulder = waist + chest * new Vector3(s * 0.205f, 0.47f, -0.02f);
                var grip = shoulder + new Vector3(s * 0.2f, -Mathf.Cos(lift), Mathf.Sin(lift)).normalized * Upper + new Vector3(s * Mathf.Lerp(0.05f, -0.12f, run * ahead), -Mathf.Cos(fold), Mathf.Sin(fold)).normalized * Fore;
                // Baixado, as mãos vão para os joelhos.
                grip = Vector3.Lerp(grip, new Vector3(s * 0.25f, 0.62f, back + 0.3f + 0.1f * (ahead - 0.5f) * going), crouch);
                var elbow = Bend(shoulder, ref grip, Upper, Fore, new Vector3(s * 0.4f, -0.2f, -1));
                arms[i].Set(shoulder, elbow, grip, X);
                Vector3 fore = (grip - elbow).normalized;
                // Caído, a palma fica para a perna e o polegar à frente. Baixado, vêem-se as costas da mão.
                float front = Mathf.Clamp01(fore.z * 1.3f);
                var thumb = Vector3.Lerp(Z, Vector3.up * 0.75f - X * (s * Mathf.Lerp(0.15f, 1, crouch)), front);
                hands[i].t.localPosition = grip;
                hands[i].t.localRotation = Quaternion.LookRotation(fore, thumb - fore * Vector3.Dot(thumb, fore)) * Quaternion.Euler(0, s * Mathf.Lerp(5, 16, crouch) * front, 0);
                hands[i].Close(Mathf.Lerp(Mathf.Lerp(0.34f, 0.3f + 0.1f * ahead, going), 0.82f, run * going));
                grips[i] = grip;
            }
        }

        /// <summary>Cotovelo ou joelho. Se o fim está longe demais, puxa-o para onde se chega.</summary>
        Vector3 Bend(Vector3 a, ref Vector3 b, float one, float two, Vector3 toward)
        {
            Vector3 d = b - a;
            float far = Mathf.Clamp(d.magnitude, Mathf.Abs(one - two) + 0.06f, one + two - 0.004f);
            Vector3 way = d.normalized;
            b = a + way * far;
            float k = (one * one - two * two + far * far) / (2 * far);
            Vector3 side = (toward - way * Vector3.Dot(toward, way)).normalized, knee = a + way * k + side * Mathf.Sqrt(Mathf.Max(0, one * one - k * k));
            Missed = Mathf.Max(Missed, Mathf.Max(Mathf.Abs((knee - a).magnitude - one), Mathf.Abs((b - knee).magnitude - two)));
            return knee;
        }

        // ---------- Tecido que dobra ----------

        /// <summary>Manga ou perna de calça: um tubo com rugas que segue dois ossos e faz pregas por dentro da dobra.</summary>
        sealed class Sleeve
        {
            const int Round = 32, Long = 60;
            readonly Vector3[] v = new Vector3[(Round + 1) * (Long + 1)], n = new Vector3[(Round + 1) * (Long + 1)];
            readonly float[] wide = new float[(Round + 1) * (Long + 1)], mid = new float[Long + 1];
            readonly Vector3[] axis = new Vector3[Long + 1];
            readonly float one, two;
            readonly Mesh mesh;
            public int Triangles => Round * Long * 2;

            public Sleeve(string name, Transform parent, string mat, float band, float one, float two, int seed, params float[] radii)
            {
                (this.one, this.two) = (one, two);
                var place = new Vector2[v.Length];
                var (tr, shine) = (new List<int>(), new List<int>());
                float all = one + two;
                for (int i = 0, x = 0; i <= Long; i++)
                {
                    float f = i / (float)Long, w = f * (radii.Length - 1);
                    int q = Mathf.Min((int)w, radii.Length - 2);
                    mid[i] = Mathf.Lerp(radii[q], radii[q + 1], w - q);
                    // Mais rugas perto da dobra e junto ao fim, onde o tecido sobra.
                    // A última volta aperta, para o punho e a bainha ficarem fechados.
                    if (i == Long) mid[i] *= 0.74f;
                    float near = Mathf.Exp(-Mathf.Pow((f * all - one) / 0.11f, 2)), end = Mathf.Exp(-Mathf.Pow((1 - f) * all / 0.1f, 2));
                    for (int j = 0; j <= Round; j++, x++)
                    {
                        float a = j * Mathf.PI * 2 / Round, c = Mathf.Cos(a), s = Mathf.Sin(a);
                        float soft = Mathf.PerlinNoise(seed + c * 1.3f + 5, seed * 0.7f + s * 1.3f + f * 5) - 0.5f;
                        float fold = Mathf.PerlinNoise(seed * 1.7f + c * 0.9f + 3, f * all * 24 + s * 1.6f + 7) - 0.5f;
                        wide[x] = mid[i] * (1 + soft * 0.12f + fold * (0.11f + 0.15f * near + 0.1f * end)) + Seam(f * all, all, band);
                        place[x] = new Vector2(a * mid[i], f * all);
                        if (i == 0 || j == 0) continue;
                        int p = x - Round - 2;
                        float y = (f - 0.5f / Long) * all - band;
                        (y > 0 && y < 0.05f ? shine : tr).AddRange(new[] { p, p + 1, x, p, x, x - 1 });
                    }
                }
                mesh = new Mesh { name = name };
                mesh.MarkDynamic();
                mesh.vertices = v;
                mesh.normals = n;
                mesh.SetUVs(0, place);
                mesh.SetUVs(1, place);
                mesh.colors = new Color[v.Length];
                mesh.subMeshCount = shine.Count > 0 ? 2 : 1;
                mesh.SetTriangles(tr, 0);
                if (shine.Count > 0) mesh.SetTriangles(shine, 1);
                Kit.Show(name, parent, mesh, shine.Count > 0 ? new[] { Mats.Sample(mat), Mats.Sample("RealReflect") } : new[] { Mats.Sample(mat) });
            }

            /// <summary>O que o tecido sobe: na faixa cosida, e na bainha, com a linha da costura mais funda.</summary>
            static float Seam(float y, float all, float band)
            {
                float d = y - band, end = all - y, up = d > -0.002f && d < 0.052f ? 0.0016f : 0;
                if (end < 0.034f) up += 0.0022f;
                return up - 0.0016f * Mathf.Exp(-Mathf.Pow((end - 0.036f) / 0.005f, 2));
            }

            public void Set(Vector3 a, Vector3 b, Vector3 c, Vector3 right)
            {
                Vector3 d1 = (b - a).normalized, d2 = (c - b).normalized, inner = d2 - d1;
                float bend = inner.magnitude;
                if (bend > 1e-3f) inner /= bend;
                const float soft = 0.085f;
                for (int i = 0; i <= Long; i++)
                {
                    float s = i / (float)Long * (one + two) - one;
                    // Curva suave em volta da dobra, em vez de um vinco.
                    if (s <= -soft) axis[i] = b + d1 * s;
                    else if (s >= soft) axis[i] = b + d2 * s;
                    else { float u = (s + soft) / (2 * soft); axis[i] = (1 - u) * (1 - u) * (b - d1 * soft) + 2 * u * (1 - u) * b + u * u * (b + d2 * soft); }
                }
                for (int i = 0, x = 0; i <= Long; i++)
                {
                    Vector3 f = (axis[Mathf.Min(i + 1, Long)] - axis[Mathf.Max(i - 1, 0)]).normalized, side = (right - f * Vector3.Dot(right, f)).normalized, up = Vector3.Cross(f, side);
                    float s = i / (float)Long * (one + two) - one, fold = Mathf.Exp(-s * s / 0.0036f) * bend;
                    for (int j = 0; j <= Round; j++, x++)
                    {
                        float g = j * Mathf.PI * 2 / Round;
                        Vector3 o = side * Mathf.Cos(g) + up * Mathf.Sin(g);
                        // Por dentro faz pregas e achata; por fora estica.
                        float into = Mathf.Max(0, Vector3.Dot(o, inner)), r = wide[x] * (1 - fold * into * 0.16f) + fold * into * 0.006f * Mathf.Sin(s * 210);
                        v[x] = axis[i] + o * r;
                    }
                }
                for (int i = 0, x = 0; i <= Long; i++)
                    for (int j = 0; j <= Round; j++, x++)
                    {
                        int w = Round + 1;
                        Vector3 round = v[j < Round ? x + 1 : x + 1 - Round] - v[j > 0 ? x - 1 : x - 1 + Round], along = v[i < Long ? x + w : x] - v[i > 0 ? x - w : x];
                        n[x] = Vector3.Cross(along * 50, round * 50).normalized;
                        if (Vector3.Dot(n[x], v[x] - axis[i]) < 0) n[x] = -n[x];
                    }
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.RecalculateBounds();
            }
        }

        // ---------- Peças ----------

        static float Soft(float u) => u * u * (3 - 2 * u);

        /// <summary>Anéis fechados, uns atrás dos outros, com o tecido ou a borracha por fora deles.</summary>
        static void Skin(Link k, string mat, List<Vector3[]> rows)
        {
            var centre = new List<Vector3>();
            foreach (var r in rows) { var c = Vector3.zero; for (int i = 0; i < r.Length - 1; i++) c += r[i]; centre.Add(c / (r.Length - 1)); }
            k.On(mat, default, X, Y, Z).Loft(rows.ToArray(), p =>
            {
                Vector3 best = Y;
                float least = float.MaxValue;
                foreach (var c in centre) if ((p - c).sqrMagnitude < least) (least, best) = ((p - c).sqrMagnitude, p - c);
                return best.sqrMagnitude < 1e-10f ? Y : best;
            });
        }

        /// <summary>Bota de trabalho de pele, com biqueira, atacadores e sola com rasto. O tornozelo em zero, biqueira para +Z.</summary>
        static void Boot(Link k)
        {
            const string Skinned = "RealBoot", Sole = "RealRubber", Lace = "RealStrap";
            const float floor = -Ankle;
            Vector3 Foot(float a, float more)
            {
                // Contorno visto de cima: calcanhar estreito, mais largo à frente.
                float c = Mathf.Sin(a), q = Mathf.Cos(a), z = q > 0 ? q * 0.2f : q * 0.085f, w = 0.043f + 0.009f * Mathf.Clamp01((z + 0.02f) / 0.12f);
                float e = Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 2.5f) + Mathf.Pow(Mathf.Abs(q), 2.5f), -0.4f);
                return new Vector3(c * e * (w + more), 0, z * e + Mathf.Sign(q) * more * Mathf.Abs(q));
            }
            const int round = 36, up = 16;
            var rows = new List<Vector3[]>();
            for (int i = 0; i <= up; i++)
            {
                float u = i / (float)up;
                var row = new Vector3[round + 1];
                for (int j = 0; j < round; j++)
                {
                    float a = j * Mathf.PI * 2 / round, front = Mathf.Clamp01(Mathf.Cos(a));
                    Vector3 low = Foot(a, 0), top = new Vector3(Mathf.Sin(a) * 0.05f, 0, Mathf.Cos(a) * 0.058f - 0.004f);
                    // A biqueira sobe redonda; depois o peito do pé vai a direito até ao cano.
                    float lift = Mathf.Min(1, u / 0.34f), dome = Mathf.Sqrt(1 - (1 - lift) * (1 - lift)), rest = Mathf.Clamp01((u - 0.34f) / 0.66f);
                    float high = Mathf.Lerp(Mathf.Lerp(0.045f, 0.062f, 1 - front), 0.215f, Mathf.Pow(rest, Mathf.Lerp(1, 0.9f, front)));
                    float y = rest > 0 ? high : dome * Mathf.Lerp(0.045f, 0.062f, 1 - front), into = 0.1f * lift * lift + 0.9f * Soft(Mathf.Pow(rest, Mathf.Lerp(0.9f, 0.62f, front)));
                    var p = Vector3.Lerp(low, top, into);
                    row[j] = new Vector3(p.x, floor + 0.03f + y, p.z);
                }
                row[round] = row[0];
                rows.Add(row);
            }
            Skin(k, Skinned, rows);
            Vector2[] Outline(float more) { var o = new Vector2[round]; for (int j = 0; j < round; j++) { var p = Foot(-j * Mathf.PI * 2 / round, more); o[j] = new Vector2(p.x, p.z); } return o; }
            k.On(Sole, Y * floor, X, Z, Y).Fan(Outline(0.005f), new Vector2(0, 0.05f), 0.012f, 0.034f, 0.004f);
            for (int i = 0; i < 9; i++)
            {
                float z = -0.07f + i * 0.031f;
                if (z > 0.02f && z < 0.045f) continue;
                k.On(Sole, new Vector3(0, floor, z), X, Z, Y).Plate(Mold.Rect(z < 0 ? 0.074f : z > 0.15f ? 0.07f : 0.094f, 0.019f, 0.004f), 0, 0.014f, 0.002f);
            }
            // Vira cosida à volta da sola, e os atacadores.
            k.On(Skinned, Y * (floor + 0.033f), X, Z, Y).Fan(Outline(0.0035f), new Vector2(0, 0.05f), 0, 0.004f, 0.0015f);
            for (int i = 0; i < 5; i++)
            {
                float f = i / 4f, z = Mathf.Lerp(0.118f, 0.06f, f), y = floor + Mathf.Lerp(0.098f, 0.19f, f), w = Mathf.Lerp(0.02f, 0.026f, f);
                k.On(Lace, default, X, Y, Z).Pipe(0.0026f, 0.006f, new Vector3(-w, y - 0.006f, z - 0.006f), new Vector3(-w * 0.5f, y + 0.005f, z + 0.005f), new Vector3(w * 0.5f, y + 0.005f, z + 0.005f), new Vector3(w, y - 0.006f, z - 0.006f));
            }
        }

        /// <summary>Casaco da cintura ao peito. A cintura em zero.</summary>
        static void Jacket(Link k)
        {
            List<Vector3[]> Rows(float from, float to, float more, int n)
            {
                var rows = new List<Vector3[]>();
                for (int i = 0; i <= n; i++)
                {
                    float y = Mathf.Lerp(from, to, i / (float)n), u = Mathf.Clamp01((y + 0.12f) / 0.64f);
                    float rx = Mathf.Lerp(0.172f, 0.2f, Soft(u)), rz = Mathf.Lerp(0.118f, 0.125f, Soft(u)), close = Mathf.Clamp01((y - 0.4f) / 0.12f);
                    float shut = Mathf.Sqrt(Mathf.Max(0.0004f, 1 - close * close));
                    var row = new Vector3[41];
                    for (int j = 0; j < 40; j++)
                    {
                        float a = j * Mathf.PI * 2 / 40, c = Mathf.Cos(a), q = Mathf.Sin(a), fold = (Mathf.PerlinNoise(c * 1.4f + 4, q * 1.4f + y * 13 + 9) - 0.5f) * 0.016f * (1 - close);
                        row[j] = new Vector3(c * (rx * Mathf.Lerp(0.55f, 1, shut) + fold + more) * (shut < 0.05f ? 0.1f : 1), y, q * (rz * shut + fold + more));
                    }
                    row[40] = row[0];
                    rows.Add(row);
                }
                return rows;
            }
            Skin(k, "RealJacket", Rows(-0.12f, 0.52f, 0, 26));
            Skin(k, "RealCloth", Rows(-0.19f, -0.1f, -0.008f, 5));
            // Faixas que refletem, e o fecho.
            foreach (float y in new[] { 0.06f, 0.24f }) Skin(k, "RealReflect", Rows(y, y + 0.05f, 0.0025f, 3));
            for (int i = 0; i < 30; i++) k.On("RealBolt", new Vector3(0, -0.1f + i * 0.016f, 0.1225f + 0.006f * Mathf.Clamp01(i / 25f)), X, Y, Z).Plate(Mold.Rect(0.009f, 0.006f, 0.0015f, 1), 0, 0.004f, 0.001f);
        }
    }
}
