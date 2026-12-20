using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Um troço reto da borda de um conjunto de células, o mais comprido possível.</summary>
    public readonly struct Edge
    {
        /// <summary>O troço anda ao longo de x; senão, ao longo de z.</summary>
        public readonly bool along;
        /// <summary>Para que lado fica o de fora: 1 ou -1.</summary>
        public readonly int side;
        /// <summary>Fila das células de dentro que encostam à borda, e a primeira e a última delas.</summary>
        public readonly int line, from, to;
        /// <summary>Em cada ponta, o canto vira para fora? Senão, há células do lado de lá.</summary>
        public readonly bool openA, openB;

        public Edge(bool along, int side, int line, int from, int to, bool openA, bool openB)
        {
            (this.along, this.side, this.line, this.from, this.to, this.openA, this.openB) = (along, side, line, from, to, openA, openB);
        }

        public int Count => to - from + 1;
        public float At => line + side * 0.5f;
        public Vector3 Out => along ? new Vector3(0, 0, side) : new Vector3(side, 0, 0);
        public Vector3 Way => along ? Vector3.right : Vector3.forward;
        /// <summary>Um ponto da borda: u ao longo dela e far para fora.</summary>
        public Vector3 Point(float u, float far, float y) => along ? new Vector3(u, y, At + side * far) : new Vector3(At + side * far, y, u);
        /// <summary>Onde começa e acaba uma linha paralela à borda, far para fora, para encontrar as vizinhas nos cantos.</summary>
        public float Start(float far) => from - 0.5f + (openA ? -far : far);
        public float End(float far) => to + 0.5f + (openB ? far : -far);
        /// <summary>A célula do lado de fora, em frente à que está em u.</summary>
        public Vector2Int Beyond(int u) => along ? new Vector2Int(u, line + side) : new Vector2Int(line + side, u);
    }

    /// <summary>Contornos e retângulos de um conjunto de células.</summary>
    public static class Outline
    {
        public static List<Edge> Of(Predicate<Vector2Int> has, RectInt area)
        {
            var all = new List<Edge>();
            foreach (bool along in new[] { true, false })
            {
                int v0 = along ? area.yMin : area.xMin, v1 = along ? area.yMax : area.xMax, u0 = along ? area.xMin : area.yMin, u1 = along ? area.xMax : area.yMax;
                bool At(int u, int v) => has(along ? new Vector2Int(u, v) : new Vector2Int(v, u));
                foreach (int side in new[] { -1, 1 })
                    for (int v = v0; v < v1; v++)
                        for (int u = u0; u < u1; u++)
                        {
                            if (!At(u, v) || At(u, v + side)) continue;
                            int end = u;
                            while (At(end + 1, v) && !At(end + 1, v + side)) end++;
                            all.Add(new Edge(along, side, v, u, end, !At(u - 1, v + side), !At(end + 1, v + side)));
                            u = end;
                        }
            }
            return all;
        }

        /// <summary>As mesmas células em poucos retângulos grandes, sem sobreposições.</summary>
        public static List<RectInt> Rects(Predicate<Vector2Int> has, RectInt area)
        {
            var done = new HashSet<Vector2Int>();
            var all = new List<RectInt>();
            foreach (var c in area.allPositionsWithin)
            {
                bool Free(int x, int z) => has(new Vector2Int(x, z)) && !done.Contains(new Vector2Int(x, z));
                if (!Free(c.x, c.y)) continue;
                int x1 = c.x + 1, z1 = c.y + 1;
                while (x1 < area.xMax && Free(x1, c.y)) x1++;
                bool Row(int z) { for (int x = c.x; x < x1; x++) if (!Free(x, z)) return false; return true; }
                while (z1 < area.yMax && Row(z1)) z1++;
                var r = new RectInt(c.x, c.y, x1 - c.x, z1 - c.y);
                foreach (var d in r.allPositionsWithin) done.Add(d);
                all.Add(r);
            }
            return all;
        }
    }
}
