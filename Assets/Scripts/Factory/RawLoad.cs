using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Uma encomenda de matéria-prima embalada como chega de verdade: palete, molho com cintas ou pilha com ripas.
    /// A origem fica no chão, a meio da carga, com o comprimento ao longo de X. As peças são as do jogo, no tamanho do jogo.
    /// </summary>
    public sealed class RawLoad
    {
        const float S = PartItem.Scale;
        /// <summary>Altura das paletes e dos barrotes que deixam passar as cintas da grua.</summary>
        const float PalletTop = 0.114f, BearerTop = 0.09f;

        public readonly RawKind kind;
        public readonly int count;
        /// <summary>O que se pagou por ela, em euros. A zero veio sem pagar, ou já esteve numa estante.</summary>
        public int paid;
        public readonly Transform t;
        public float Length { get; private set; }
        public float Width { get; private set; }
        public float Height { get; private set; }
        /// <summary>Peças mesmo desenhadas. Tem de dar o que foi encomendado.</summary>
        public int Placed { get; private set; }

        readonly Mesh wrapping;
        readonly Kit k = new Kit();
        readonly List<Vector2> round = new List<Vector2>();
        static uint made;

        /// <param name="old">Com o aspeto antigo, para comparar na zona de testes.</param>
        public RawLoad(RawKind kind, int count, Transform parent, bool old = false)
        {
            this.kind = kind;
            this.count = count;
            t = new GameObject(Title(kind, count)).transform;
            t.SetParent(parent, false);
            if (parent) t.gameObject.layer = parent.gameObject.layer;
            // As encomendas do jogo são cargas de seis; as maiores só existem nas zonas de testes.
            if (!old && count <= Warehouse.LoadSize)
            {
                RealLoad.Make(kind.substance.ToString(), Pack(kind), count, t, out var mould);
                Placed = mould.Pieces;
                Size(mould.Size.x, mould.Size.z, mould.Size.y);
                return;
            }
            if (kind.substance == Substance.Areia) Pallets();
            else switch (kind.form)
            {
                case RawForm.Rolo: Pyramids(0.3f * S, 8); break;
                case RawForm.Varão: Pyramids(0.2f * S, 12); break;
                case RawForm.Barra: Stacks(12, false); break;
                case RawForm.Tábua: Stacks(16, kind.substance == Substance.Madeira); break;
                case RawForm.Chapa: Sheets(); break;
                default: Pallets(); break;
            }
            wrapping = k.Build("Embalagem", t).GetComponent<MeshFilter>().sharedMesh;
        }

        /// <summary>O que é, quando não é matéria-prima: o contentor de sucata, que tem dono e volta para ele.</summary>
        public readonly string thing;
        public RawLoad(Transform t, float length, float width, float height, string thing)
        {
            (this.t, this.thing) = (t, thing);
            Size(length, width, height);
        }

        static string Pack(RawKind kind) => kind.substance == Substance.Areia ? RealLoad.Caixas : kind == RawKind.Grain ? RealLoad.Sacos : kind == RawKind.Wire ? RealLoad.Fio : kind.form switch
        {
            RawForm.Rolo => RealLoad.Rolos,
            RawForm.Varão => RealLoad.Varões,
            RawForm.Barra => RealLoad.Barras,
            RawForm.Tábua => RealLoad.Tábuas,
            RawForm.Chapa => RealLoad.Chapas,
            RawForm.Cilindro => RealLoad.Cilindros,
            _ => RealLoad.Cubos
        };

        /// <summary>As malhas das peças são partilhadas com o jogo: só se apaga a da embalagem.</summary>
        public void Destroy()
        {
            t.SetParent(null, false);
            if (wrapping) Object.Destroy(wrapping);
            Object.Destroy(t.gameObject);
        }

        // ---------- Nomes ----------

        public static string FormName(RawForm f, Substance m) => f switch
        {
            RawForm.Rolo => m == Substance.Madeira ? "Troncos" : m == Substance.Alumínio ? "Biletes" : m == Substance.Cobre ? "Rolos de fio" : "Tarugos",
            RawForm.Tábua => "Tábuas",
            RawForm.Cubo => m == Substance.Plástico ? "Sacos de grão" : "Cubos",
            RawForm.Chapa => m == Substance.Madeira ? "Placas" : "Chapas",
            RawForm.Cilindro => "Cilindros",
            RawForm.Barra => "Barras",
            _ => "Varões"
        };

        /// <summary>Por exemplo "cubos de madeira".</summary>
        public static string Name(RawKind kind) => kind.substance == Substance.Areia ? "caixas de areia"
            : $"{FormName(kind.form, kind.substance).ToLower()} de {kind.substance.ToString().ToLower()}";

        public static string Title(RawKind kind, int count) => kind.substance == Substance.Areia
            ? $"{count} × Caixas de areia"
            : $"{count} × {FormName(kind.form, kind.substance)} de {kind.substance.ToString().ToLower()}";

        public static string Arrives(RawKind kind)
        {
            if (kind.substance == Substance.Areia) return "Chega em caixas de madeira cheias, empilhadas em palete e cintadas.";
            if (kind == RawKind.Grain) return "Chega em sacos, empilhados em palete. Vai da estante para o depósito do forno de plástico.";
            if (kind == RawKind.Wire) return "Chega em rolos, em palete. Vai da estante para a enroladora.";
            bool wood = kind.substance == Substance.Madeira;
            return kind.form switch
            {
                RawForm.Rolo => wood ? "Chega em troncos com casca, empilhados e presos com cintas."
                    : kind.substance == Substance.Alumínio ? "Chega em biletes (cilindros maciços), num molho com fita de aço."
                    : "Chega em tarugos (cilindros maciços), num molho com fita de aço.",
                RawForm.Tábua => wood ? "Chega em pilha, com ripas entre as camadas para a madeira respirar."
                    : "Chega em barra chata, num molho com fita de aço.",
                RawForm.Chapa => "Chega em palete, com cantos de cartão e fita por cima.",
                RawForm.Barra or RawForm.Varão => "Chega em molho, apertado com fita e pousado em barrotes.",
                _ => "Chega em palete, preso com fita."
            };
        }

        // ---------- Peças e embalagem ----------

        void Put(PartShape s, Vector3 at, Quaternion turn)
        {
            var go = Kit.Show("Peça", t, s.Mesh, Mats.ForShape(s));
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            go.transform.localScale = Vector3.one * S;
            // Cada peça mostra outro bocado do material. Nos troncos o número também diz que a medula fica ao centro.
            uint id = ++made % 1000 + 1;
            bool log = kind.form == RawForm.Rolo && kind.substance == Substance.Madeira;
            go.GetComponent<MeshRenderer>().SetShaderUserValue(log ? id + 1024 : id);
            Placed++;
        }

        bool Metal => kind.substance is Substance.Ferro or Substance.Alumínio or Substance.Cobre;

        void Size(float length, float width, float height)
        {
            Length = length;
            Width = width;
            Height = height;
        }

        /// <summary>Palete de madeira: três tábuas em baixo, nove tacos e o tampo.</summary>
        void Pallet(float x, float lx, float lz)
        {
            for (int z = -1; z <= 1; z++)
            {
                float at = z * (lz / 2 - 0.05f);
                k.Box(new Vector3(x, 0.011f, at), new Vector3(lx, 0.022f, 0.1f), Pal.WoodMid, 0.003f);
                for (int i = -1; i <= 1; i++) k.Box(new Vector3(x + i * (lx / 2 - 0.05f), 0.057f, at), new Vector3(0.1f, 0.07f, 0.1f), Pal.WoodDark, 0.005f);
            }
            k.Planks(new Vector3(x, 0.103f, 0), new Vector3(lx, 0.022f, lz), Mathf.Max(4, Mathf.RoundToInt(Mathf.Min(lx, lz) / 0.16f)), Pal.WoodMid, 0.003f);
        }

        void Bearers(float x, float length, float width)
        {
            foreach (int s in new[] { -1, 1 })
                k.Box(new Vector3(x + s * length * 0.3f, BearerTop / 2, 0), new Vector3(0.09f, BearerTop, width), Pal.WoodDark, 0.006f);
        }

        void AddRound(float z, float y, float r)
        {
            for (int i = 0; i < 20; i++) round.Add(new Vector2(z + Mathf.Cos(i * Mathf.PI / 10) * r, y + Mathf.Sin(i * Mathf.PI / 10) * r));
        }

        void AddBox(float z0, float z1, float y0, float y1)
        {
            round.Add(new Vector2(z0, y0));
            round.Add(new Vector2(z1, y0));
            round.Add(new Vector2(z1, y1));
            round.Add(new Vector2(z0, y1));
        }

        /// <summary>Cinta esticada à volta de tudo o que foi marcado, com a fivela em cima. Larga e de cor na madeira, fita de aço no metal.</summary>
        void Strap(float x)
        {
            var hull = Hull(round);
            float w = Metal ? 0.011f : 0.019f, top = float.MinValue;
            int color = Metal ? Pal.SteelLight : Pal.Orange;
            Vector2 middle = default;
            foreach (var p in hull) { middle += p / hull.Count; top = Mathf.Max(top, p.y); }
            for (int i = 0; i < hull.Count; i++) hull[i] += (hull[i] - middle).normalized * 0.007f;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], b = hull[(i + 1) % hull.Count];
                Vector3 a0 = new Vector3(x - w, a.y, a.x), a1 = new Vector3(x + w, a.y, a.x), b0 = new Vector3(x - w, b.y, b.x), b1 = new Vector3(x + w, b.y, b.x);
                k.Face(color, a0, a1, b1, b0);
                k.Face(color, b0, b1, a1, a0);
            }
            k.Box(new Vector3(x, top + 0.008f, Metal ? 0.04f : -0.04f), Metal ? new Vector3(0.03f, 0.012f, 0.05f) : new Vector3(0.055f, 0.028f, 0.11f), Pal.SteelDark, 0.004f);
        }

        /// <summary>Contorno de fora de um monte de pontos, no sentido contrário ao dos ponteiros do relógio.</summary>
        static List<Vector2> Hull(List<Vector2> points)
        {
            var p = new List<Vector2>(points);
            p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                foreach (var q in p)
                {
                    while (h.Count >= start + 2)
                    {
                        Vector2 a = h[h.Count - 2], b = h[h.Count - 1];
                        if ((b.x - a.x) * (q.y - a.y) - (b.y - a.y) * (q.x - a.x) > 1e-7f) break;
                        h.RemoveAt(h.Count - 1);
                    }
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
                p.Reverse();
            }
            return h;
        }

        // ---------- Formas de embalar ----------

        /// <summary>Blocos, cilindros de pé ou caixas de areia, em paletes de quatro por camada.</summary>
        void Pallets()
        {
            var s = PartShape.Raw(kind);
            float cell = s.size.x * S + 0.02f, h = s.size.y * S;
            int cols = count <= 8 ? 2 : count <= 12 ? 3 : 4, layers = Mathf.CeilToInt(count / (2f * cols));
            float length = cols * cell, width = 2 * cell - 0.01f;
            if (cols < 4) Pallet(0, length, width);
            else foreach (int side in new[] { -1, 1 }) Pallet(side * length / 4, length / 2 - 0.01f, width);
            for (int i = 0; i < count; i++)
            {
                int l = i / (2 * cols), c = i / 2 % cols, z = i % 2;
                Put(s, new Vector3((c - (cols - 1) / 2f) * cell, PalletTop + h * (l + 0.5f), (z - 0.5f) * cell), Quaternion.Euler(0, 90 * (i % 4), 0));
            }
            float top = PalletTop + layers * h;
            for (int c = 0; c < cols; c++)
            {
                // A fita passa por baixo do tampo da palete, entre os tacos.
                round.Clear();
                AddBox(-cell, cell, 0.08f, top);
                Strap((c - (cols - 1) / 2f) * cell);
            }
            Size(length, width, top);
        }

        /// <summary>Troncos, tarugos ou varões deitados, cada camada encaixada nos vales da de baixo.</summary>
        void Pyramids(float r, int max)
        {
            var s = PartShape.Raw(kind);
            float length = Mathf.Max(s.size.y, s.size.z) * S, step = length + 0.07f, d = r * 2.005f, rise = d * 0.8661f, width = 0, height = 0;
            var lie = kind.form == RawForm.Rolo ? Quaternion.Euler(0, 90, 0) : Quaternion.Euler(0, 0, 90);
            int bundles = Mathf.CeilToInt(count / (float)max), left = count;
            for (int b = 0; b < bundles; b++)
            {
                int n = Mathf.CeilToInt(left / (float)(bundles - b)), w = 1;
                left -= n;
                while (w * (w + 1) / 2 < n) w++;
                float x = (b - (bundles - 1) / 2f) * step;
                round.Clear();
                for (int row = 0; n > 0; row++)
                {
                    int room = w - row, c = Mathf.Min(room, n), skip = (room - c) / 2;
                    n -= c;
                    float y = BearerTop + r + row * rise;
                    for (int i = 0; i < c; i++)
                    {
                        float z = (i + skip - (room - 1) / 2f) * d;
                        // Pontas desencontradas, como num molho a sério.
                        float slip = (Mathf.Repeat((made + 1) * 0.618f, 1) - 0.5f) * 0.03f;
                        Put(s, new Vector3(x + slip, y, z), Quaternion.Euler(made * 47 % 360, 0, 0) * lie);
                        AddRound(z, y, r);
                    }
                    height = Mathf.Max(height, y + r);
                }
                width = Mathf.Max(width, w * d + 0.14f);
                Bearers(x, length, w * d + 0.14f);
                // Calços, para a camada de baixo não rolar.
                foreach (int sx in new[] { -1, 1 })
                    foreach (int sz in new[] { -1, 1 })
                        k.Box(new Vector3(x + sx * length * 0.3f, BearerTop + r * 0.3f, sz * (w * d / 2 + 0.02f)), new Vector3(0.08f, r * 0.6f, 0.05f), Pal.WoodMid, 0.006f);
                foreach (int sx in new[] { -1, 1 }) Strap(x + sx * length * 0.2f);
            }
            Size(bundles * step, width, height);
        }

        /// <summary>Barras ou tábuas em camadas direitas. Na madeira serrada há ripas entre as camadas.</summary>
        void Stacks(int max, bool sticks)
        {
            var s = PartShape.Raw(kind);
            const float stick = 0.024f;
            float length = s.size.z * S, step = length + 0.07f, w = s.size.x * S + 0.004f, h = s.size.y * S, gap = sticks ? stick : 0.001f;
            int bundles = Mathf.CeilToInt(count / (float)max), each = Mathf.CeilToInt(count / (float)bundles), left = count;
            int wide = each <= 4 || (kind.form == RawForm.Tábua && each <= 8) ? 2 : 4;
            float width = wide * w, height = 0;
            for (int b = 0; b < bundles; b++)
            {
                float x = (b - (bundles - 1) / 2f) * step;
                int n = Mathf.Min(each, left), rows = Mathf.CeilToInt(n / (float)wide);
                left -= n;
                for (int i = 0; i < n; i++)
                {
                    float slip = (Mathf.Repeat((made + 1) * 0.618f, 1) - 0.5f) * 0.018f;
                    Put(s, new Vector3(x + slip, BearerTop + h / 2 + i / wide * (h + gap), (i % wide - (wide - 1) / 2f) * w), Quaternion.Euler(0, i % 2 == 0 ? 90 : -90, 0));
                }
                if (sticks)
                    for (int l = 1; l < rows; l++)
                        foreach (int sx in new[] { -1, 1 })
                            k.Box(new Vector3(x + sx * length * 0.3f, BearerTop + l * (h + gap) - stick / 2, 0), new Vector3(0.035f, stick, width + 0.03f), Pal.WoodLight);
                float top = BearerTop + rows * (h + gap) - gap;
                height = Mathf.Max(height, top);
                Bearers(x, length, width + 0.08f);
                round.Clear();
                AddBox(-width / 2, width / 2, BearerTop, top);
                foreach (int sx in new[] { -1, 1 }) Strap(x + sx * length * 0.17f);
            }
            Size(bundles * step, width + 0.08f, height);
        }

        /// <summary>Chapas ou placas empilhadas em palete, com cantoneiras de cartão.</summary>
        void Sheets()
        {
            var s = PartShape.Raw(kind);
            float length = s.size.z * S, w = s.size.x * S, h = s.size.y * S;
            int piles = count > 12 ? 2 : 1, each = Mathf.CeilToInt(count / (float)piles), left = count;
            float step = w + 0.05f, lx = length + 0.06f, lz = piles * step - 0.03f, top = 0;
            Pallet(0, lx, lz);
            for (int p = 0; p < piles; p++)
            {
                float z = (p - (piles - 1) / 2f) * step;
                int n = Mathf.Min(each, left);
                left -= n;
                for (int i = 0; i < n; i++)
                {
                    float slip = (Mathf.Repeat((made + 1) * 0.618f, 1) - 0.5f) * 0.008f;
                    Put(s, new Vector3(slip, PalletTop + h / 2 + i * (h + 0.0008f), z - slip * 0.6f), Quaternion.Euler(0, i % 2 == 0 ? 90 : -90, 0));
                }
                float y = PalletTop + n * (h + 0.0008f);
                top = Mathf.Max(top, y);
                round.Clear();
                AddBox(z - w / 2 - 0.014f, z + w / 2 + 0.014f, 0.08f, y + 0.008f);
                foreach (int sx in new[] { -1, 1 })
                {
                    float x = sx * length * 0.24f;
                    foreach (int sz in new[] { -1, 1 })
                    {
                        k.Box(new Vector3(x, (PalletTop + y) / 2, z + sz * (w / 2 + 0.009f)), new Vector3(0.09f, y - PalletTop, 0.006f), Pal.Cardboard);
                        k.Box(new Vector3(x, y + 0.004f, z + sz * (w / 2 - 0.035f)), new Vector3(0.09f, 0.006f, 0.09f), Pal.Cardboard);
                    }
                    Strap(x);
                }
            }
            Size(lx, lz, top + 0.01f);
        }
    }
}
