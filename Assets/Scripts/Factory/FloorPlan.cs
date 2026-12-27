using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O chão de cada célula, em todos os níveis. No rés do chão vai até às paredes, com a zona das estantes; nos de
    /// cima é a laje. O que não foi mudado é betão gasto. Também trata do reflexo do nível que se está a ver.
    /// </summary>
    public sealed class FloorPlan
    {
        /// <summary>Só guarda o que não é betão gasto.</summary>
        readonly Dictionary<Vector2Int, int> laid = new Dictionary<Vector2Int, int>();
        readonly GameObject[] shown = new GameObject[Lift.MaxLevels];
        readonly Transform parent;
        readonly FactoryGrid grid;
        FloorMirror mirror;

        public FloorPlan(Transform parent, FactoryGrid grid) { this.parent = parent; this.grid = grid; }

        /// <summary>Células que se podem mudar, sem contar o nível.</summary>
        public static RectInt Area(int level) => level > 0 ? FactoryGrid.Bounds(level) : FactoryGrid.IndoorBounds;
        /// <summary>Esta célula tem chão? A área é um retângulo, mas a fábrica pode ter outra forma.</summary>
        public static bool Covers(int level, Vector2Int c) => level > 0 ? FactoryGrid.Inside(FactoryGrid.On(level, c)) : FactoryGrid.Indoor(c);

        /// <summary>Número do chão reforçado. Nos níveis de cima, o forno só pode ficar nele.</summary>
        public const int Steel = 5;
        /// <summary>O chão que poupa os tapetes com peças pesadas.</summary>
        public const int Wood = 4;

        /// <summary>Estas células aguentam um forno? No rés do chão, qualquer chão serve.</summary>
        public bool HoldsOven(IEnumerable<Vector2Int> cells)
        {
            foreach (var c in cells) if (FactoryGrid.Level(c) > 0 && this[c] != Steel) return false;
            return true;
        }

        /// <summary>Número do chão desta célula em FloorFinish.All.</summary>
        public int this[Vector2Int c] => laid.TryGetValue(FactoryGrid.Ground(c), out int f) ? f : 0;
        public IReadOnlyDictionary<Vector2Int, int> Laid => laid;

        /// <summary>Células do retângulo que iam mudar. As que já têm este chão não se pagam outra vez.</summary>
        public int Changes(int level, RectInt r, int finish)
        {
            int n = 0;
            foreach (var c in r.allPositionsWithin) if (Covers(level, c) && this[FactoryGrid.On(level, c)] != finish) n++;
            return n;
        }

        public int Price(int level, RectInt r, int finish) => Changes(level, r, finish) * Balance.Floors[finish].price;

        public void Lay(int level, RectInt r, int finish)
        {
            foreach (var c in r.allPositionsWithin)
            {
                if (!Covers(level, c)) continue;
                var at = FactoryGrid.On(level, c);
                if (finish == 0) laid.Remove(at); else laid[at] = finish;
            }
            Show(level);
        }

        /// <summary>O chão de uma fábrica guardada, em filas de células.</summary>
        public void Restore(List<FactoryData.FloorData> runs)
        {
            foreach (var r in runs)
                for (int i = 0; i < r.length && i < 1000; i++)
                    if (r.finish > 0 && r.finish < FloorFinish.All.Length) laid[r.cell + new Vector2Int(i, 0)] = r.finish;
        }

        /// <summary>Velocidade das empilhadoras neste sítio do rés do chão. Lá fora é sempre a normal.</summary>
        public float Drive(Vector3 p)
        {
            if (p.z < FactoryGrid.StoreSouth - 0.5f) return 1;
            return Balance.Floors[this[new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z))]].drive;
        }

        // ---------- Desenho ----------

        /// <summary>Esquece o chão do que deixou de existir e mostra o resto à medida atual.</summary>
        public void Fit()
        {
            var gone = new List<Vector2Int>();
            foreach (var c in laid.Keys)
            {
                int l = FactoryGrid.Level(c);
                if (l >= FactoryGrid.Levels || !Covers(l, new Vector2Int(c.x, FactoryGrid.Z(c)))) gone.Add(c);
            }
            foreach (var c in gone) laid.Remove(c);
            for (int l = 0; l < shown.Length; l++) Show(l);
        }

        /// <summary>Chamado também quando um elevador abre ou fecha um buraco na laje.</summary>
        public void Show(int level)
        {
            if (shown[level])
            {
                // Só é apagado no fim da imagem: até lá não conta.
                shown[level].name = "Chão antigo";
                Kit.DestroyTree(shown[level]);
            }
            shown[level] = null;
            if (level >= FactoryGrid.Levels) return;
            var go = shown[level] = new GameObject("Chão do nível " + (level + 1));
            go.transform.SetParent(parent, false);
            // A origem é o canto de uma célula, para as juntas e os blocos da textura baterem certo com a grelha.
            go.transform.localPosition = new Vector3(-0.5f, level * Lift.LevelHeight, -0.5f);
            go.layer = FactoryGrid.Layer(level);
            var area = Area(level);
            var edge = Rect.MinMaxRect(area.xMin, area.yMin, area.xMax, area.yMax);
            var holes = new List<Rect>();
            if (level > 0) foreach (var h in Floors.Holes(grid, level)) holes.Add(new Rect(h.x + 0.5f, h.y + 0.5f, h.width, h.height));
            var map = new int[area.width, area.height];
            for (int x = 0; x < area.width; x++)
                for (int z = 0; z < area.height; z++) 
                {
                    var c = new Vector2Int(x + area.x, z + area.y);
                    map[x, z] = Covers(level, c) ? this[FactoryGrid.On(level, c)] : FloorFinish.None;
                }
            for (int f = 0; f < FloorFinish.All.Length; f++) FloorFinish.All[f].LayZones(map, f, area.position, edge, holes, go.transform, level > 0 ? Floors.Out : 0);
        }

        // ---------- Reflexo ----------

        bool Mirrors(int level)
        {
            foreach (var c in laid) if (FactoryGrid.Level(c.Key) == level && FloorFinish.All[c.Value].Mirrors) return true;
            return false;
        }

        public bool Reflecting => mirror != null && mirror.On;

        /// <summary>
        /// Uma só câmara espelhada, para o nível que se está a ver. Se ele não brilhar, serve o de baixo mais próximo.
        /// Chama-se em cada imagem, depois de a câmara se mexer.
        /// </summary>
        public void Reflect(Camera main, int viewed, bool wanted)
        {
            int level = wanted ? viewed : -1;
            while (level >= 0 && !Mirrors(level)) level--;
            if (level < 0) { if (Reflecting) mirror.Set(false); return; }
            mirror ??= new FloorMirror(main, 0);
            mirror.height = level * Lift.LevelHeight;
            if (!mirror.On) mirror.Set(true); else mirror.Follow();
        }
    }
}
