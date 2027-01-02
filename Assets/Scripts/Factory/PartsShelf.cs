using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Estante onde ficam as peças certas de um projeto, à espera da montagem.</summary>
    public sealed class PartsShelf
    {
        const int PerBay = 8;
        readonly Transform root;
        readonly Dictionary<string, List<PartShape>> stock = new Dictionary<string, List<PartShape>>();

        public PartsShelf(Transform parent)
        {
            root = new GameObject("Estante de peças").transform;
            root.SetParent(parent, false);
            Place();
            // Em degraus, para as peças de trás se verem por cima das da frente.
            var k = new Kit();
            for (int step = 0; step < 2; step++)
            {
                float x = StepX(step), y = StepY(step);
                foreach (int side in new[] { -1, 1 })
                    for (int z = -1; z <= 1; z++)
                        k.Box(new Vector3(x + side * 0.36f, y / 2, z * 1.7f), new Vector3(0.08f, y, 0.08f), Pal.Teal, 0.015f);
                k.Planks(new Vector3(x, y - 0.04f, 0), new Vector3(0.82f, 0.08f, 3.6f), 4, Pal.WoodMid, 0.01f);
                k.Box(new Vector3(x, y + 0.04f, 0), new Vector3(0.8f, 0.1f, 0.06f), Pal.Teal, 0.015f);
            }
            k.Build("Estrutura", root);
        }

        /// <summary>
        /// Fica sempre no corredor à direita da fábrica, o mais perto possível do sítio do costume. Tem 4 células de
        /// comprimento e 2 de largura.
        /// </summary>
        public Vector3 At => root.localPosition;
        /// <summary>Ocupa esta célula do corredor?</summary>
        public bool Covers(Vector2Int c) => Mathf.Abs(c.x - At.x) < 1.3f && Mathf.Abs(c.y - At.z) < 2.4f;

        public void Place()
        {
            Edge? best = null;
            float Z(Edge e) => Mathf.Clamp(3.4f, e.from + 1.5f, e.to - 1.5f);
            foreach (var e in Outline.Of(FactoryGrid.Inside, FactoryGrid.Bounds(0)))
            {
                if (e.along || e.side < 0 || e.Count < 4) continue;
                bool free = true;
                for (int z = e.from; z <= e.to; z++) free &= !FactoryGrid.Inside(new Vector2Int(e.line + 2, z));
                if (!free) continue;
                if (best is Edge b && (e.line < b.line || (e.line == b.line && Mathf.Abs(Z(e) - 3.4f) >= Mathf.Abs(Z(b) - 3.4f)))) continue;
                best = e;
            }
            if (best is Edge to) root.localPosition = new Vector3(to.line + 2, 0, Z(to));
        }

        static float StepX(int step) => step == 0 ? -0.42f : 0.42f;
        static float StepY(int step) => step == 0 ? 0.6f : 1.2f;

        /// <summary>Cada peça guardada, quantas há e a forma dela.</summary>
        public IEnumerable<(string part, int count, PartShape shape)> All()
        {
            foreach (var s in stock) if (s.Value.Count > 0) yield return (s.Key, s.Value.Count, s.Value[0]);
        }

        public int Count(string part) => stock.TryGetValue(part, out var l) ? l.Count : 0;

        public void Add(Order o, PartShape shape)
        {
            if (!stock.TryGetValue(o.part, out var l)) stock[o.part] = l = new List<PartShape>();
            l.Add(shape);
            int n = l.Count - 1, bay = o.partIndex;
            if (n >= PerBay) return;
            // Duas zonas por degrau, cada uma com 2 x 4 lugares.
            var item = new PartItem(shape, root);
            item.t.localPosition = new Vector3(
                StepX(bay / 2) + n / 4 * 0.38f - 0.19f,
                StepY(bay / 2) + item.HalfHeight,
                (bay % 2 == 0 ? -1.5f : 0.28f) + n % 4 * 0.4f);
        }
    }
}
