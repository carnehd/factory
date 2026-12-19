using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Mostruário com uma amostra de cada matéria-prima, na forma em que costuma chegar a uma fábrica e com textura própria.
    /// A madeira, o ferro, o alumínio, a areia e o vidro são as peças do jogo; as outras ainda só existem aqui.
    /// </summary>
    public sealed class MaterialSamples
    {
        /// <summary>Meio do mostruário em relação à zona de encomendas.</summary>
        public static readonly Vector3 Offset = new Vector3(-32, 0, 0);
        const float S = PartItem.Scale, StepX = 1.36f, Side = 1.16f;
        const int Back = 10;

        public readonly struct Info
        {
            public readonly string name, arrives;
            /// <summary>Material principal da amostra, em Resources/Mats. Vazio nas que usam materiais do jogo.</summary>
            public readonly string material;
            internal readonly Action<MaterialSamples, Material> make;
            internal Info(string name, string material, string arrives, Action<MaterialSamples, Material> make)
            {
                this.name = name;
                this.material = material;
                this.arrives = arrives;
                this.make = make;
            }
        }

        public static readonly Info[] All =
        {
            new Info("Madeira", "", "Troncos, tábuas, barrotes, blocos, placas, folha de madeira e estilha. Aqui: tronco com casca e tábuas serradas.", (s, m) => s.Wood()),
            new Info("Ferro", "", "Lingotes, barras, varões, chapas, bobinas, tubos, perfis e arame. Aqui: chapa, tarugo e varão.", (s, m) => s.Metal(Substance.Ferro)),
            new Info("Alumínio", "", "Lingotes, biletes, barras, chapas, bobinas, tubos e perfis. Aqui: chapa, bilete e varão.", (s, m) => s.Metal(Substance.Alumínio)),
            new Info("Cobre", "Copper", "Cátodos (placas), varões, tubos, chapa e fio. Aqui: cátodos empilhados e um rolo de fio.", (s, m) => s.Copper(m)),
            new Info("Latão", "Brass", "Varões, tubos e chapa. Aqui: um molho de varões.", (s, m) => s.Brass(m)),
            new Info("Vidro", "", "Chapas de pé em cavalete ou vidro partido a granel. Aqui: chapas em cavalete.", (s, m) => s.Glass()),
            new Info("Mármore", "Marble", "Blocos da pedreira ou lajes de pé em cavalete. Aqui: bloco e laje polida.", (s, m) => s.Stone(m)),
            new Info("Granito", "Granite", "Blocos da pedreira ou lajes de pé em cavalete. Aqui: bloco e laje polida.", (s, m) => s.Stone(m)),
            new Info("Argila", "Clay", "Blocos húmidos embrulhados em plástico ou a granel. Aqui: blocos cortados a fio.", (s, m) => s.Clay(m)),
            new Info("Líquidos", "", "Tinta, óleo, cola e resina em bidões de 200 L, latas ou cubas de 1000 L. Aqui: bidões e latas.", (s, m) => s.Drums()),
            new Info("Areia", "", "A granel, em big bags ou em caixas. Aqui: a caixa do jogo.", (s, m) => s.Crate(null)),
            new Info("Brita", "Gravel", "A granel, de camião, ou em big bags. Aqui: um monte.", (s, m) => s.Rocks(m, 0.07f, 190, 0.62f)),
            new Info("Cimento", "Cement", "Sacos de papel em palete, ou a granel em camião-cisterna. Aqui: sacos e o pó.", (s, m) => s.Sacks(m)),
            new Info("Plástico", "Plastic", "Grânulos em sacos ou big bags, placas, tubos e filme. Aqui: uma caixa de grânulos.", (s, m) => s.Pellets(m)),
            new Info("Borracha", "Rubber", "Folhas em rolo ou fardos. Aqui: folha em rolo.", (s, m) => s.Rolled(m, 0.12f, 0.52f, 7, 1.1f, 0.05f, 0.35f, Pal.SteelDark)),
            new Info("Tecido", "Fabric", "Rolos em tubo de cartão ou fardos. Aqui: um rolo de ganga.", (s, m) => s.Rolled(m, 0.09f, 0.46f, 14, 1.3f, 0.022f, 0.5f, Pal.Cardboard)),
            new Info("Couro", "Leather", "Peles enroladas ou estendidas em palete. Aqui: uma pele enrolada.", (s, m) => s.Rolled(m, 0.16f, 0.4f, 3, 1.2f, 0.035f, 0.75f, -1)),
            new Info("Papel", "Paper", "Bobinas, ou resmas em palete. Aqui: uma bobina de papel kraft.", (s, m) => s.Reel(m)),
            new Info("Carvão", "Coal", "A granel ou em sacos. Aqui: um monte.", (s, m) => s.Rocks(m, 0.105f, 100, 0.6f))
        };

        Transform holder;
        uint number;
        readonly List<string> missing = new List<string>();
        /// <summary>Materiais que não foram encontrados. Vazio quando está tudo bem.</summary>
        public IReadOnlyList<string> Missing => missing;

        // ---------- Sítio de cada amostra ----------

        static bool InBack(int i) => i < Back;
        static float Plinth(int i) => InBack(i) ? 0.95f : 0.35f;

        /// <summary>Tampo do pedestal.</summary>
        static Vector3 Top(int i)
        {
            int n = InBack(i) ? Back : All.Length - Back, c = InBack(i) ? i : i - Back;
            return Offset + new Vector3((c - (n - 1) / 2f) * StepX, Plinth(i), InBack(i) ? 0.85f : -0.75f);
        }

        public Vector3 Middle => Offset + new Vector3(0, 0.9f, 0);
        /// <summary>Meio da amostra, para a câmara.</summary>
        public Vector3 At(int i) => Top(i) + Vector3.up * 0.25f;
        /// <summary>Sítio da etiqueta, na frente do pedestal.</summary>
        public Vector3 TagAt(int i) => Top(i) + new Vector3(0, -0.17f, -Side / 2);

        public void Build(Transform stage)
        {
            var room = new GameObject("Mostruário de materiais").transform;
            room.SetParent(stage, false);
            room.localPosition = Offset;
            var k = new Kit();
            Showroom.Floor(room, 17, 8, k);
            float wide = Back * StepX + 0.3f;
            k.Box(new Vector3(0, 1.4f, 1.62f), new Vector3(wide, 2.8f, 0.1f), Pal.WallDark);
            k.Box(new Vector3(0, 2.83f, 1.62f), new Vector3(wide + 0.1f, 0.07f, 0.18f), Pal.Teal, 0.015f);
            k.Box(new Vector3(0, 0.06f, 1.55f), new Vector3(wide, 0.12f, 0.05f), Pal.Charcoal);
            for (int i = 0; i < All.Length; i++)
            {
                Vector3 p = Top(i) - Offset;
                float h = Plinth(i);
                k.Box(new Vector3(p.x, (h - 0.05f) / 2, p.z), new Vector3(Side - 0.06f, h - 0.05f, Side - 0.06f), Pal.ConcreteDark, 0.01f);
                k.Box(new Vector3(p.x, h - 0.025f, p.z), new Vector3(Side, 0.05f, Side), Pal.Concrete, 0.012f);
            }
            k.Build("Pedestais", room);
            for (int i = 0; i < All.Length; i++)
            {
                holder = new GameObject(All[i].name).transform;
                holder.SetParent(stage, false);
                holder.localPosition = Top(i);
                All[i].make(this, All[i].material == "" ? null : Find(All[i].material));
            }
        }

        Material Find(string name)
        {
            var m = Mats.Sample(name);
            if (m) return m;
            missing.Add(name);
            return Mats.Matte;
        }

        // ---------- Peças do jogo ----------

        /// <summary>Uma peça do jogo com os seus materiais ou, se vier algum, toda com esse.</summary>
        void Raw(RawKind kind, Vector3 at, Quaternion turn, Material other = null, float scale = S)
        {
            var s = PartShape.Raw(kind);
            var mats = Mats.ForShape(s);
            if (other)
                for (int i = 0; i < mats.Length; i++)
                    if (kind.substance != Substance.Areia || s.SubmeshTags[i] % 1000 == FaceTag.Sand) mats[i] = other;
            var go = Kit.Show("Peça", holder, s.Mesh, mats);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            go.transform.localScale = Vector3.one * scale;
            bool log = kind.form == RawForm.Rolo && kind.substance == Substance.Madeira;
            go.GetComponent<MeshRenderer>().SetShaderUserValue(++number + (log ? 1024u : 0u));
        }

        static RawKind Of(RawForm f, Substance m = Substance.Ferro) => new RawKind(f, m);
        static Quaternion Yaw(float a) => Quaternion.Euler(0, a, 0);
        /// <summary>Chapa quase de pé, encostada para trás.</summary>
        static Quaternion Lean(float yaw) => Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(-78, 0, 0);

        void Wood()
        {
            for (int i = 0; i < 6; i++) Raw(Of(RawForm.Tábua, Substance.Madeira), new Vector3(i % 3 * 0.015f, 0.036f + i / 2 * 0.0725f, (i % 2 - 0.5f) * 0.31f), Yaw(90 + i % 4 - 2));
            // O topo do tronco fica virado para quem vê, com os anéis e a casca à vista.
            Raw(Of(RawForm.Rolo, Substance.Madeira), new Vector3(0, 0.398f, 0.02f), Yaw(32));
        }

        void Metal(Substance m)
        {
            Raw(Of(RawForm.Chapa, m), new Vector3(0, 0.024f, 0), Yaw(94));
            Raw(Of(RawForm.Rolo, m), new Vector3(0.12f, 0.228f, 0.02f), Yaw(30));
            Raw(Of(RawForm.Varão, m), new Vector3(-0.2f, 0.048f + 0.084f, -0.04f), Yaw(-60) * Quaternion.Euler(0, 0, 90), null, S * 0.7f);
        }

        void Copper(Material m)
        {
            for (int i = 0; i < 4; i++) Raw(Of(RawForm.Chapa), new Vector3((i % 2) * 0.02f, 0.026f + i * 0.05f, i * 0.008f), Yaw(90 + (i * 5 % 7) - 3), m);
            // Rolo de fio pousado em cima: várias voltas, umas ao lado das outras.
            var b = new Skin();
            const float wire = 0.021f;
            for (int ring = 0; ring < 5; ring++)
                for (int l = 0; l < 4; l++)
                    b.Ring(new Vector3(0.004f * (l % 3), wire + l * wire * 1.8f, 0.003f * ring), 0.28f + ring * wire * 1.95f + (l % 2) * wire, wire, ring + l * 3);
            b.Show("Fio", holder, m, ++number).localPosition = new Vector3(0, 0.205f, 0);
        }

        void Brass(Material m)
        {
            const float scale = 0.4f, r = 0.2f * scale;
            int w = 5;
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < w - row; i++)
                    Raw(Of(RawForm.Varão), new Vector3((row + i) % 3 * 0.02f, r + row * r * 1.733f, (i - (w - row - 1) / 2f) * r * 2.005f), Yaw(-28) * Quaternion.Euler(0, 0, 90), m, scale);
            // Roda o molho todo: as posições foram contadas com os varões ao comprido de X.
            foreach (Transform t in holder) t.localPosition = Yaw(-28) * t.localPosition;
        }

        void Glass()
        {
            var k = new Kit();
            Rack(k, 0.42f);
            k.Build("Cavalete", holder);
            for (int i = 0; i < 3; i++) Raw(Of(RawForm.Chapa, Substance.Vidro), new Vector3(0, 0.46f, 0.06f - i * 0.075f), Lean(0));
        }

        /// <summary>Cavalete de madeira onde as chapas chegam encostadas.</summary>
        static void Rack(Kit k, float half)
        {
            k.Box(new Vector3(0, 0.03f, 0), new Vector3(half * 2, 0.06f, 0.8f), Pal.WoodMid, 0.008f);
            k.Box(new Vector3(0, 0.08f, -0.25f), new Vector3(half * 2, 0.04f, 0.03f), Pal.WoodDark, 0.006f);
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * (half - 0.08f);
                k.At(new Vector3(x, 0.46f, 0.15f), Quaternion.Euler(12, 0, 0)).Box(Vector3.zero, new Vector3(0.07f, 0.84f, 0.05f), Pal.WoodLight, 0.008f);
                k.At(new Vector3(x, 0.42f, 0.3f), Quaternion.Euler(-9, 0, 0)).Box(Vector3.zero, new Vector3(0.07f, 0.78f, 0.05f), Pal.WoodDark, 0.008f);
            }
            k.At(new Vector3(0, 0.74f, 0.21f), Quaternion.Euler(12, 0, 0)).Box(Vector3.zero, new Vector3(half * 2 - 0.02f, 0.07f, 0.05f), Pal.WoodLight, 0.008f);
            k.Reset();
        }

        void Stone(Material m)
        {
            Raw(Of(RawForm.Cubo), new Vector3(0.04f, 0.28f, 0.2f), Yaw(6), m, 0.56f);
            Raw(Of(RawForm.Chapa), new Vector3(-0.07f, 0.33f, -0.2f), Lean(6), m, 0.54f);
        }

        void Clay(Material m)
        {
            Raw(Of(RawForm.Barra), new Vector3(0, 0.15f, 0.17f), Yaw(88), m);
            Raw(Of(RawForm.Barra), new Vector3(0.02f, 0.15f, -0.17f), Yaw(93), m);
            Raw(Of(RawForm.Barra), new Vector3(-0.03f, 0.45f, 0.03f), Yaw(74), m);
        }

        void Crate(Material m) => Raw(RawKind.Sand, new Vector3(0, 0.18f, 0), Yaw(12), m);

        // ---------- Formas que ainda não são peças do jogo ----------

        void Drums()
        {
            var k = new Kit();
            var up = Quaternion.Euler(0, 0, 90);
            void Drum(Vector3 p, int c)
            {
                k.At(p, up).Lathe(36, true, (0, 0, c), (0, 0.185f, c), (0.012f, 0.198f, c), (0.026f, 0.187f, c), (0.19f, 0.187f, c), (0.2f, 0.197f, c), (0.215f, 0.197f, c), (0.225f, 0.187f, c),
                    (0.385f, 0.187f, c), (0.395f, 0.197f, c), (0.41f, 0.197f, c), (0.42f, 0.187f, c), (0.585f, 0.187f, c), (0.6f, 0.198f, c), (0.612f, 0.19f, c), (0.612f, 0.18f, c), (0.592f, 0.176f, c), (0.592f, 0, c));
                k.At(p + new Vector3(0.1f, 0.592f, 0.04f), up).Lathe(12, false, (0, 0.03f, Pal.SteelDark), (0.018f, 0.03f, Pal.SteelLight), (0.018f, 0, Pal.SteelLight));
                k.At(p + new Vector3(-0.11f, 0.592f, -0.05f), up).Lathe(12, false, (0, 0.018f, Pal.SteelDark), (0.016f, 0.018f, Pal.SteelLight), (0.016f, 0, Pal.SteelLight));
            }
            void Tin(Vector3 p, float r, float h, int c)
            {
                k.At(p, up).Lathe(28, false, (0, 0, Pal.Steel), (0, r, Pal.SteelLight), (h * 0.12f, r, c), (h * 0.82f, r, Pal.SteelLight), (h * 0.96f, r, Pal.SteelLight), (h, r * 1.03f, Pal.SteelLight), (h, r * 0.9f, Pal.Steel),
                    (h - 0.012f, r * 0.88f, Pal.Steel), (h - 0.012f, r * 0.7f, Pal.SteelLight), (h - 0.004f, r * 0.68f, Pal.Steel), (h - 0.004f, 0, Pal.Steel));
                // Asa de arame.
                k.Reset();
                Vector3 last = default;
                for (int i = 0; i <= 10; i++)
                {
                    float a = i * Mathf.PI / 10;
                    var q = p + new Vector3(Mathf.Cos(a) * (r + 0.006f), h * 0.8f - Mathf.Sin(a) * r * 0.55f, -Mathf.Sin(a) * (r + 0.012f));
                    if (i > 0) k.Rod(last, q, 0.004f, 6, Pal.Steel);
                    last = q;
                }
            }
            Drum(new Vector3(-0.23f, 0, 0.2f), Pal.Blue);
            Drum(new Vector3(0.24f, 0, 0.24f), Pal.Red);
            Tin(new Vector3(-0.1f, 0, -0.28f), 0.11f, 0.24f, Pal.Yellow);
            Tin(new Vector3(0.2f, 0, -0.25f), 0.09f, 0.18f, Pal.Green);
            k.Reset();
            k.Build("Bidões", holder);
        }

        void Pellets(Material m)
        {
            Crate(m);
            // Alguns grânulos caídos à volta da caixa.
            var b = new Skin();
            var any = new System.Random(5);
            for (int i = 0; i < 70; i++)
            {
                float a = (float)any.NextDouble() * Mathf.PI * 2, d = 0.66f + (float)any.NextDouble() * 0.26f;
                b.Rock(new Vector3(Mathf.Cos(a) * d, 0.018f, Mathf.Sin(a) * d), 0.024f, any, 0.12f);
            }
            b.Show("Grânulos", holder, m, ++number);
        }

        /// <summary>Monte a granel: um cone baixo coberto de pedras soltas.</summary>
        void Rocks(Material m, float size, int count, float height)
        {
            var b = new Skin();
            var any = new System.Random(count);
            const float radius = 0.78f;
            b.Heap(radius, height, 0.05f, count);
            for (int i = 0; i < count; i++)
            {
                // Mais ou menos a mesma quantidade de pedras por área, e algumas rolaram para fora.
                float d = Mathf.Sqrt((i + 0.5f) / count) * radius * 1.12f, a = i * 2.39996f, r = size * (0.65f + 0.7f * (float)any.NextDouble());
                float y = Skin.HeapHeight(d / radius, height);
                b.Rock(new Vector3(Mathf.Cos(a) * d, Mathf.Max(y, r * 0.6f), Mathf.Sin(a) * d), r, any, 0.3f);
            }
            b.Show("Monte", holder, m, ++number);
        }

        void Sacks(Material m)
        {
            var paper = Find("Paper");
            var at = new[] { new Vector3(0.02f, 0.085f, 0.22f), new Vector3(-0.02f, 0.235f, 0.23f), new Vector3(0.03f, 0.385f, 0.22f) };
            for (int i = 0; i < at.Length; i++)
            {
                var sack = new Skin();
                sack.Sack(new Vector3(0.72f, 0.155f, 0.46f), i + 1);
                var t = sack.Show("Saco", holder, paper, ++number);
                t.localPosition = at[i];
                t.localRotation = Yaw(i * 7 - 6);
            }
            var pile = new Skin();
            pile.Heap(0.42f, 0.2f, 0.016f, 3);
            pile.Show("Cimento", holder, m, ++number).localPosition = new Vector3(0.02f, 0, -0.28f);
        }

        /// <summary>Folha enrolada e deitada, com a ponta solta estendida no pedestal.</summary>
        void Rolled(Material m, float inner, float outer, int turns, float width, float thick, float tail, int core)
        {
            var b = new Skin();
            b.Roll(inner, outer, turns, width, thick, tail);
            var t = b.Show("Rolo", holder, m, ++number);
            t.localPosition = new Vector3(-0.12f, (outer + thick / 2) * S, 0);
            t.localRotation = Yaw(24);
            if (core < 0) return;
            Tube(t, core, inner - thick * 0.6f, width + 0.12f);
        }

        /// <summary>Tubo onde a folha está enrolada, ao longo de Z.</summary>
        static void Tube(Transform roll, int color, float r, float length)
        {
            var k = new Kit();
            k.At(Vector3.zero, Yaw(90)).Lathe(24, false, (-length / 2, r * 0.8f, color), (-length / 2, r, color), (length / 2, r, color), (length / 2, r * 0.8f, color), (-length / 2, r * 0.8f, color));
            k.Build("Tubo", roll);
        }

        void Reel(Material m)
        {
            var b = new Skin();
            b.Roll(0.12f, 0.72f, 22, 1.15f, 0.025f, 0);
            var t = b.Show("Bobina", holder, m, ++number);
            t.localPosition = new Vector3(0, 1.15f / 2 * S + 0.02f, 0);
            t.localRotation = Yaw(20) * Quaternion.Euler(-90, 0, 0);
            Tube(t, Pal.Cardboard, 0.105f, 1.2f);
        }

        // ---------- Malhas para a textura projetada ----------

        /// <summary>
        /// Malha com o que o shader das peças precisa: o sítio no material e para onde a face está virada.
        /// Medidas em unidades do jogo (1 = lado de um cubo).
        /// </summary>
        sealed class Skin
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(), place = new List<Vector3>();
            readonly List<Vector4> facing = new List<Vector4>();
            readonly List<int> tris = new List<int>();

            void Add(Vector3 p, Vector3 normal, Vector3 at, Vector3 side)
            {
                v.Add(p);
                n.Add(normal);
                place.Add(at);
                facing.Add(side);
            }

            /// <summary>Triângulo virado para o lado das suas normais.</summary>
            void Tri(int a, int b, int c)
            {
                bool flip = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a] + n[b] + n[c]) < 0;
                tris.Add(a);
                tris.Add(flip ? c : b);
                tris.Add(flip ? b : c);
            }

            void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

            public Transform Show(string name, Transform parent, Material m, uint id)
            {
                var mesh = new Mesh { name = name };
                if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetUVs(1, place);
                mesh.SetUVs(2, facing);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                var go = Kit.Show(name, parent, mesh, m);
                go.GetComponent<MeshRenderer>().SetShaderUserValue(id);
                go.transform.localScale = Vector3.one * S;
                return go.transform;
            }

            /// <summary>
            /// Folha enrolada à volta de Z. A textura segue a folha desenrolada, por isso os fios e riscos dão a volta sem costura.
            /// A ponta de fora acaba em baixo e, se houver tail, continua a direito no chão.
            /// </summary>
            public void Roll(float r0, float r1, int turns, float width, float thick, float tail)
            {
                int steps = turns * 40, flat = tail > 0 ? 8 : 0;
                float total = turns * Mathf.PI * 2, along = 0;
                Vector3 last = default;
                int before = -1;
                for (int i = 0; i <= steps + flat; i++)
                {
                    Vector3 c, up;
                    if (i <= steps)
                    {
                        float t = i / (float)steps, a = -Mathf.PI / 2 - total * (1 - t);
                        up = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                        c = up * Mathf.Lerp(r0, r1, t);
                    }
                    else
                    {
                        up = Vector3.down;
                        float u = (i - steps) / (float)flat;
                        // A ponta solta levanta um pouco, como faz uma folha que esteve enrolada.
                        c = new Vector3(u * tail, -r1 + u * u * 0.05f, 0);
                    }
                    if (i > 0) along += (c - last).magnitude;
                    last = c;
                    int first = v.Count;
                    foreach (int face in new[] { 1, -1 })
                        foreach (int z in new[] { -1, 1 })
                            Add(c + up * (face * thick / 2) + Vector3.forward * (z * width / 2), up * face, new Vector3(along, face, z * width / 2), Vector3.up * face);
                    foreach (int z in new[] { -1, 1 })
                        foreach (int face in new[] { 1, -1 })
                            Add(c + up * (face * thick / 2) + Vector3.forward * (z * width / 2), Vector3.forward * z, new Vector3(along, face * thick / 2, 0), Vector3.forward * z);
                    if (before >= 0)
                        for (int s = 0; s < 8; s += 2) Quad(before + s, first + s, first + s + 1, before + s + 1);
                    before = first;
                }
                // Fecha a ponta de fora.
                int e = v.Count;
                                foreach (int z in new[] { -1, 1 })
                    foreach (int face in new[] { 1, -1 })
                        Add(last + Vector3.up * (face * thick / 2) + Vector3.forward * (z * width / 2), Vector3.right, new Vector3(0, face * thick / 2, z * width / 2), Vector3.right);
                Quad(e, e + 1, e + 3, e + 2);
            }

            /// <summary>Uma volta de fio deitada.</summary>
            public void Ring(Vector3 c, float radius, float wire, int seed)
            {
                const int around = 48, sides = 7;
                int b = v.Count;
                for (int i = 0; i <= around; i++)
                {
                    float a = i * Mathf.PI * 2 / around;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    for (int j = 0; j <= sides; j++)
                    {
                        float q = j * Mathf.PI * 2 / sides;
                        Vector3 normal = dir * Mathf.Cos(q) + Vector3.up * Mathf.Sin(q);
                        Add(c + dir * radius + normal * wire, normal, new Vector3(a * radius + seed * 0.37f, 0, q * wire + seed * 0.21f), Vector3.up);
                    }
                }
                for (int i = 0; i < around; i++)
                    for (int j = 0; j < sides; j++)
                    {
                        int p = b + i * (sides + 1) + j;
                        Quad(p, p + 1, p + sides + 2, p + sides + 1);
                    }
            }

            public static float HeapHeight(float d, float h) => d >= 1 ? 0 : h * (1 - Mathf.Sqrt(d * d + 0.02f) / Mathf.Sqrt(1.02f)) * 1.15f;

            /// <summary>Monte a granel, com a borda irregular.</summary>
            public void Heap(float radius, float height, float rough, int seed)
            {
                const int rings = 30, sectors = 72;
                var p = new Vector3[rings + 1, sectors];
                for (int i = 0; i <= rings; i++)
                    for (int j = 0; j < sectors; j++)
                    {
                        float a = j * Mathf.PI * 2 / sectors, d = i / (float)rings;
                        var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        float edge = radius * (1 + 0.22f * (Mathf.PerlinNoise(dir.x * 1.6f + seed, dir.z * 1.6f + 7) - 0.5f));
                        Vector3 at = dir * (d * edge);
                        float bump = (Mathf.PerlinNoise(at.x * 7 + seed, at.z * 7 + 3) - 0.5f) * 2 * rough + (Mathf.PerlinNoise(at.x * 21 + 5, at.z * 21 + seed) - 0.5f) * rough;
                        at.y = HeapHeight(d, height) + bump * Mathf.Clamp01((1 - d) * 6);
                        p[i, j] = at;
                    }
                Grid(p, rings, sectors);
            }

            /// <summary>Saco cheio e pousado: almofada de cantos redondos, com pregas.</summary>
            public void Sack(Vector3 size, int seed)
            {
                const int rings = 28, sectors = 72;
                size /= S;
                var p = new Vector3[rings + 1, sectors];
                for (int i = 0; i <= rings; i++)
                    for (int j = 0; j < sectors; j++)
                    {
                        float a = j * Mathf.PI * 2 / sectors, b = (i / (float)rings - 0.5f) * Mathf.PI;
                        float round = Power(Mathf.Cos(b), 0.55f), x = Power(Mathf.Cos(a), 0.32f), z = Power(Mathf.Sin(a), 0.32f), y = Power(Mathf.Sin(b), 0.8f);
                        // As pontas do saco são mais achatadas do que o meio.
                        float thin = 1 - 0.45f * Mathf.Pow(Mathf.Abs(x) * round, 6);
                        var at = new Vector3(x * round * size.x, y * size.y * thin, z * round * size.z) * 0.5f;
                        float fold = (Mathf.PerlinNoise(at.x * 5 + seed * 3, at.z * 9 + 2) - 0.5f) * 0.045f + (Mathf.PerlinNoise(at.x * 16 + 1, at.z * 16 + seed) - 0.5f) * 0.012f;
                        at.y += fold * round;
                        p[i, j] = at;
                    }
                Grid(p, rings, sectors, false);
            }

            static float Power(float x, float e) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);

            /// <summary>Superfície fechada à volta de Y, com as normais tiradas das faces vizinhas.</summary>
            void Grid(Vector3[,] p, int rings, int sectors, bool up = true)
            {
                var normal = new Vector3[rings + 1, sectors];
                Vector3 middle = default;
                foreach (var q in p) middle += q / p.Length;
                for (int i = 0; i < rings; i++)
                    for (int j = 0; j < sectors; j++)
                    {
                        int k = (j + 1) % sectors;
                        Vector3 a = p[i, j], b = p[i + 1, j], c = p[i + 1, k], d = p[i, k], f = Vector3.Cross(c - a, d - b);
                        if (Vector3.Dot(f, up ? Vector3.up : a + b + c + d - middle * 4) < 0) f = -f;
                        normal[i, j] += f;
                        normal[i + 1, j] += f;
                        normal[i + 1, k] += f;
                        normal[i, k] += f;
                    }
                // Nos bicos, todos os pontos coincidem e têm de ter a mesma normal.
                foreach (int i in new[] { 0, rings })
                {
                    if ((p[i, 0] - p[i, sectors / 2]).sqrMagnitude > 1e-6f) continue;
                    Vector3 sum = default;
                    for (int j = 0; j < sectors; j++) sum += normal[i, j];
                    for (int j = 0; j < sectors; j++) normal[i, j] = sum;
                }
                int first = v.Count;
                for (int i = 0; i <= rings; i++)
                    for (int j = 0; j < sectors; j++)
                    {
                        Vector3 m = normal[i, j].normalized;
                        Add(p[i, j], m, p[i, j], m);
                    }
                for (int i = 0; i < rings; i++)
                    for (int j = 0; j < sectors; j++)
                    {
                        int k = (j + 1) % sectors, a = first + i * sectors, b = a + sectors;
                        Quad(a + j, b + j, b + k, a + k);
                    }
            }

            static readonly Vector3[] ball = MakeBall();

            /// <summary>Bola de 32 triângulos, três pontos por triângulo.</summary>
            static Vector3[] MakeBall()
            {
                var r = new List<Vector3>();
                for (int o = 0; o < 8; o++)
                {
                    Vector3 a = Vector3.right * ((o & 1) == 0 ? 1 : -1), b = Vector3.up * ((o & 2) == 0 ? 1 : -1), c = Vector3.forward * ((o & 4) == 0 ? 1 : -1);
                    Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                    r.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
                }
                return r.ToArray();
            }

            /// <summary>Pedra partida, com faces planas. uneven = quanto foge de uma bola.</summary>
            public void Rock(Vector3 c, float radius, System.Random any, float uneven)
            {
                float Next() => (float)any.NextDouble();
                var turn = Quaternion.Euler(Next() * 360, Next() * 360, Next() * 360);
                var stretch = new Vector3(1 + (Next() - 0.5f) * uneven * 2, 1 - Next() * uneven, 1 + (Next() - 0.5f) * uneven);
                float seed = Next() * 100;
                var shift = new Vector3(Next(), Next(), Next()) * 3;
                Vector3 Point(Vector3 d)
                {
                    float q = 1 + (Mathf.PerlinNoise(d.x * 1.7f + seed + d.z, d.y * 1.7f + seed) - 0.5f) * uneven * 2;
                    return c + turn * Vector3.Scale(d, stretch) * (radius * q);
                }
                for (int i = 0; i < ball.Length; i += 3)
                {
                    Vector3 a = Point(ball[i]), b = Point(ball[i + 1]), d = Point(ball[i + 2]), normal = Vector3.Cross(b - a, d - a).normalized;
                    if (Vector3.Dot(normal, a + b + d - c * 3) < 0) normal = -normal;
                    int first = v.Count;
                    foreach (var q in new[] { a, b, d }) Add(q, normal, q + shift, normal);
                    Tri(first, first + 1, first + 2);
                }
            }
        }
    }
}
