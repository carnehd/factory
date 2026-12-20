using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O trajeto de uma empilhadora, desenhado no chão pelo jogador, célula a célula. Sem trajeto ela anda por onde quiser;
    /// com ele só sai da linha para chegar à frente de uma estante, de uma entrada ou do portão, ou para dar passagem.
    /// </summary>
    public sealed class TruckPath
    {
        /// <summary>Células que pode andar fora da linha, para chegar onde tem de mexer.</summary>
        public const int Reach = 3;

        readonly Warehouse store;
        readonly Transform parent;
        readonly int color;
        readonly float aside;
        readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        readonly Dictionary<Vector2Int, bool> serves = new Dictionary<Vector2Int, bool>();
        HashSet<Vector2Int> main = new HashSet<Vector2Int>();
        GameObject drawing;
        int seen = -1;

        /// <summary>Aumenta cada vez que o desenho muda.</summary>
        public int Version { get; private set; }
        public bool Any => cells.Count > 0;
        public IEnumerable<Vector2Int> Cells => cells;
        public bool Has(Vector2Int c) => cells.Contains(c);

        /// <param name="aside">Desvio da linha para o lado, para as das duas se verem quando passam no mesmo sítio.</param>
        public TruckPath(Warehouse store, Transform parent, int color, float aside) => (this.store, this.parent, this.color, this.aside) = (store, parent, color, aside);

        public void Paint(IEnumerable<Vector2Int> some, bool erase)
        {
            foreach (var c in some) if (erase) cells.Remove(c); else if (store.Floor(c)) cells.Add(c);
            Version++;
            seen = -1;
            Draw();
        }

        public void Clear() => Paint(new List<Vector2Int>(cells), true);

        /// <summary>A parte do trajeto que conta: o maior bocado seguido, sem o que entretanto ficou tapado.</summary>
        public HashSet<Vector2Int> Main { get { Look(); return main; } }

        void Look()
        {
            if (seen == store.Version) return;
            seen = store.Version;
            serves.Clear();
            main = new HashSet<Vector2Int>();
            var left = new HashSet<Vector2Int>(cells);
            left.RemoveWhere(c => !store.Free(c));
            while (left.Count > 0)
            {
                var one = new HashSet<Vector2Int>();
                var open = new Stack<Vector2Int>();
                foreach (var c in left) { open.Push(c); break; }
                while (open.Count > 0)
                {
                    var c = open.Pop();
                    if (!left.Remove(c)) continue;
                    one.Add(c);
                    for (int d = 0; d < 4; d++) open.Push(c + Dir.Cell(d));
                }
                if (one.Count > main.Count) main = one;
            }
        }

        /// <summary>Do trajeto chega-se a esta célula com poucos passos?</summary>
        public bool Serves(Vector2Int c)
        {
            Look();
            if (serves.TryGetValue(c, out bool ok)) return ok;
            var done = new HashSet<Vector2Int> { c };
            var ring = new List<Vector2Int> { c };
            for (int i = 0; !(ok = ring.Exists(main.Contains)) && i < Reach; i++)
            {
                var next = new List<Vector2Int>();
                foreach (var r in ring) for (int d = 0; d < 4; d++) if (r + Dir.Cell(d) is var n && store.Free(n) && done.Add(n)) next.Add(n);
                ring = next;
            }
            return serves[c] = ok;
        }

        /// <summary>Linha tracejada pelo meio das células, com um quadrado em cada ponta.</summary>
        void Draw()
        {
            if (drawing) Kit.DestroyTree(drawing);
            drawing = null;
            if (!Any) return;
            const float y = 0.0105f, w = 0.055f;
            var k = new Kit();
            void Patch(float x0, float z0, float x1, float z1) => k.Face(color, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0));
            foreach (var c in cells)
            {
                float x = c.x + aside, z = c.y + aside;
                int links = 0;
                for (int d = 0; d < 4; d++) if (cells.Contains(c + Dir.Cell(d))) links++;
                if (links < 2) Patch(x - 0.15f, z - 0.15f, x + 0.15f, z + 0.15f);
                foreach (float a in new[] { 0.06f, 0.56f })
                {
                    if (cells.Contains(c + Vector2Int.right)) Patch(x + a, z - w, x + a + 0.38f, z + w);
                    if (cells.Contains(c + Vector2Int.up)) Patch(x - w, z + a, x + w, z + a + 0.38f);
                }
            }
            drawing = k.Build("Trajeto", parent);
            foreach (var r in drawing.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
