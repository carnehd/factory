using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O teto que se vê de dentro da fábrica, a pé ou com a câmara baixa: distribui os módulos do RealRoof à medida do edifício. Só se monta da
    /// primeira vez que alguém entra, e fora disso não se desenha. De cima e nos reflexos dos metais continuam as claraboias do FloorMirror.
    /// </summary>
    public sealed class Overhead
    {
        public const int Layer = 27;
        static bool stale = true;
        static Overhead now;
        /// <summary>O edifício ou os buracos dos elevadores mudaram.</summary>
        public static void Stale() => stale = true;
        /// <summary>Está à vista de quem joga.</summary>
        public static bool On => now != null && now.root && now.root.activeSelf;
        /// <summary>O que uma câmara vê por cima: o teto a sério quando está à vista, e senão o dos reflexos.</summary>
        public static int Seen(int mask) => On ? (mask | 1 << Layer) & ~(1 << FloorMirror.Ceiling) : mask | 1 << FloorMirror.Ceiling;

        readonly Transform parent;
        GameObject root;
        readonly List<Transform> blades = new List<Transform>();
        internal GameObject Root => root;
        public int Modules { get; private set; }
        /// <summary>Quantas malhas de longe diferentes foram precisas.</summary>
        internal int Kinds { get; private set; }
        public int Fans => blades.Count;

        public Overhead(Transform parent) => (this.parent, now, stale) = (parent, this, true);

        public void Show(bool on)
        {
            if (on && (stale || !root)) Build();
            if (!root) return;
            // As cabines que se puseram, tiraram ou mudaram desde a última vez. Com o teto à vista só se repara quando o número de coisas muda.
            int count = Game.I.grid.entities.Count;
            if (on && (!root.activeSelf || count != seen)) { seen = count; Stacks(); }
            if (root.activeSelf != on) root.SetActive(on);
            // Com a câmara baixa, o tubo de uma cabine punha-se à frente do que se está a montar.
            if (flues && flues.activeSelf != Game.I.Walking) flues.SetActive(Game.I.Walking);
        }

        /// <summary>Só para os ensaios: deixa de o desenhar, para medir quanto custa.</summary>
        internal void Hide(bool off) { foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = !off; }

        int seen = -1;
        GameObject flues;
        internal int Flues => flues ? flues.transform.childCount : 0;
        /// <summary>Filas de condutas de extração: a que z passam, e de que x a que x.</summary>
        readonly List<(float z, float from, float to)> pulls = new List<(float, float, float)>();

        /// <summary>Leva a conduta de cada cabine de pintura até à de extração, se passar por cima, ou até lá fora.</summary>
        void Stacks()
        {
            if (flues) Kit.DestroyTree(flues);
            flues = new GameObject("Saídas das cabines") { layer = Layer };
            flues.transform.SetParent(root.transform, false);
            foreach (var e in Game.I.grid.entities)
            {
                if (!(e is Machine m) || !m.bp.IsBooth || !m.go) continue;
                int level = FactoryGrid.Level(m.cells[0]);
                Vector3 p = m.go.transform.TransformPoint(new Vector3(RealBooth.Flue.x, Booth.FlueTop, RealBooth.Flue.y + Booth.Off));
                // Por baixo de outro piso, a conduta da cabine acaba na laje.
                if (FactoryGrid.Inside(FactoryGrid.On(level + 1, FactoryGrid.Ground(m.cells[0]))))
                {
                    RealRoof.Show(RealRoof.Stack((level + 1) * Lift.LevelHeight - 0.147f - p.y, false, 0), flues.transform, Layer, p);
                    continue;
                }
                float high = Hangar.Roof - p.y;
                bool joins = pulls.Exists(l => Mathf.Abs(l.z - p.z) < 0.2f && p.x > l.from && p.x < l.to);
                // Ao lado da conduta mas sem lhe acertar, passava-lhe por dentro: fica pela flange.
                if (!joins && pulls.Exists(l => Mathf.Abs(l.z - p.z) < RealRoof.DuctHalf + 0.2f)) continue;
                if (joins) high += RealRoof.DuctLow + 0.05f;
                if (high > 0.1f) RealRoof.Show(RealRoof.Stack(high, joins), flues.transform, Layer, p);
            }
        }

        public void Tick()
        {
            if (!On) return;
            float turn = Time.time * 260 % 360;
            foreach (var b in blades) b.localRotation = Quaternion.Euler(0, turn, 0);
        }

        /// <summary>Só para os ensaios: monta tudo outra vez.</summary>
        internal void Rebuild() { Build(); Show(true); }

        void Build()
        {
            stale = false;
            if (root) Kit.DestroyTree(root);
            root = new GameObject("Teto");
            root.transform.SetParent(parent, false);
            root.layer = Layer;
            blades.Clear();
            pulls.Clear();
            seen = -1;
            Modules = 0;
            // Os módulos ficam na camada do pai: sem isto, os reflexos do chão e dos metais viam este teto e as lâmpadas dele.
            var top = new GameObject("Cobertura") { layer = Layer }.transform;
            top.SetParent(root.transform, false);
            top.localPosition = Vector3.up * Hangar.Roof;

            var b = FactoryGrid.IndoorBounds;
            float x0 = b.x - 0.5f, z0 = b.y - 0.5f;
            int nx = Mathf.Max(1, Mathf.RoundToInt(b.width / RealRoof.Bay)), nz = Mathf.Max(1, Mathf.FloorToInt(b.height / RealRoof.Least));
            float w = (float)b.width / nx, d = (float)b.height / nz, wide = w / RealRoof.Bay, deep = d / RealRoof.Deep;
            // Num edifício em L há módulos inteiros do lado de fora.
            var has = new bool[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    for (int x = Mathf.FloorToInt(i * w); x < (i + 1) * w && !has[i, j]; x++)
                        for (int z = Mathf.FloorToInt(j * d); z < (j + 1) * d; z++)
                            if (FactoryGrid.Indoor(new Vector2Int(b.x + x, b.y + z))) { has[i, j] = true; break; }
            bool Has(int i, int j) => i >= 0 && j >= 0 && i < nx && j < nz && has[i, j];

            float low = Hangar.WallTop - Hangar.Roof;
            // Bocados de dois por dois módulos.
            const int side = 2;
            var blocks = new Dictionary<(int, int), RealRoof.Block>();
            RealRoof.Block In(int i, int j)
            {
                var c = (Mathf.Clamp(i, 0, nx - 1) / side, j / side);
                if (!blocks.TryGetValue(c, out var one)) blocks[c] = one = new RealRoof.Block(top, new Vector3(x0 + (c.Item1 + 0.5f) * side * w, 0, z0 + (c.Item2 + 0.5f) * side * d));
                return one;
            }
            for (int j = 0; j < nz; j++)
            {
                float z = z0 + (j + 0.5f) * d;
                for (int i = 0; i < nx; i++)
                {
                    if (!has[i, j]) continue;
                    Modules++;
                    if (j % 2 == 0) pulls.Add((z, x0 + i * w, x0 + (i + 1) * w));
                    var at = new Vector3(x0 + (i + 0.5f) * w, 0, z);
                    bool fan = (i + j * 2) % 4 == 1;
                    var here = In(i, j);
                    here.Lay(RealRoof.Deck(fan), at, 0, wide, deep);
                    here.Lay(RealRoof.Services(j % 2 == 0, !Has(i - 1, j), !Has(i + 1, j)), at, 0, wide);
                    if (i % 4 == 0 && !fan) here.Lay(RealRoof.Brace(), at, 0, wide, deep);
                    if (!fan) continue;
                    var hub = at + Vector3.forward * RealRoof.FanZ * deep;
                    here.Lay(RealRoof.Fan(), hub);
                    blades.Add(here.Lay(RealRoof.Blades(), hub + Vector3.up * RealRoof.BladeY));
                }
                // Uma treliça em cada junta. As das pontas ficam encostadas às paredes, do lado de dentro.
                for (int i = 0; i <= nx; i++)
                {
                    bool a = Has(i - 1, j), c = Has(i, j);
                    if (!a && !c) continue;
                    float x = x0 + i * w + (!a ? 0.16f : !c ? -0.16f : 0);
                    var here = In(i, j);
                    here.Lay(RealRoof.Truss(), new Vector3(x, 0, z), 0, 1, deep);
                    if (!Has(i - 1, j - 1) && !Has(i, j - 1)) here.Lay(RealRoof.Stub(low), new Vector3(x, 0, z - d / 2 + 0.14f), 90);
                    if (!Has(i - 1, j + 1) && !Has(i, j + 1)) here.Lay(RealRoof.Stub(low), new Vector3(x, 0, z + d / 2 - 0.14f), 90);
                }
            }
            var joined = new Dictionary<string, (Mesh, Material[])>();
            foreach (var one in blocks.Values) one.Close(joined);
            Kinds = joined.Count;
            RealRoof.Show("Empenas", top, Layer, Vector3.zero, k => { foreach (var e in Outline.Of(FactoryGrid.Indoor, b)) RealRoof.Gable(k, e, low); });

            // Por baixo de cada piso de cima.
            for (int l = 1; l < FactoryGrid.Levels; l++)
            {
                int level = l;
                var holes = Floors.Holes(Game.I.grid, l);
                RealRoof.Show("Por baixo do piso " + (l + 1), root.transform, Layer, Vector3.up * (l * Lift.LevelHeight - 0.147f), k =>
                {
                    foreach (var r in Outline.Rects(c => FactoryGrid.Inside(FactoryGrid.On(level, c)), FactoryGrid.Bounds(level)))
                        foreach (var p in Floors.Cut(new Rect(r.x - 0.5f, r.y - 0.5f, r.width, r.height), holes)) RealRoof.Under(k, p);
                });
            }
        }
    }
}
