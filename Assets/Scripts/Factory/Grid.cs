using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Direções na grelha: 0 = +Z, 1 = +X, 2 = -Z, 3 = -X.</summary>
    public static class Dir
    {
        static readonly Vector2Int[] v = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };
        public static Vector2Int Cell(int d) => v[d & 3];
        public static Vector3 World(int d) => new Vector3(v[d & 3].x, 0, v[d & 3].y);
        public static Quaternion Yaw(int d) => Quaternion.Euler(0, (d & 3) * 90, 0);
        public static int Opposite(int d) => (d + 2) & 3;
        public static int From(Vector2Int step) => step.y > 0 ? 0 : step.x > 0 ? 1 : step.y < 0 ? 2 : 3;
    }

    /// <summary>Qualquer coisa que ocupa células e pode receber peças.</summary>
    public abstract class Entity
    {
        public GameObject go;
        public readonly List<Vector2Int> cells = new List<Vector2Int>();
        public bool removed;
        public virtual bool Removable => true;
        public virtual int Refund => 0;

        /// <summary>Pode entrar agora uma peça nesta célula, a andar nesta direção?</summary>
        public abstract bool CanEnter(Vector2Int cell, int dir);
        /// <summary>É uma entrada, mesmo que agora esteja ocupada?</summary>
        public abstract bool IsInput(Vector2Int cell, int dir);
        public abstract void Reserve(PartItem item, Vector2Int cell);
        public abstract void Unreserve(PartItem item);
        public abstract void Enter(PartItem item, Vector2Int cell, int dir, float overshoot);
        public virtual void Tick(float dt) { }
        public virtual void OnRemoved() { }
    }

    /// <summary>
    /// As células de todos os níveis cabem no mesmo mapa: o nível l fica deslocado l * Stride em y. Como cada nível
    /// tem no máximo 100 células de comprimento, duas células vizinhas no mapa são sempre vizinhas no mesmo piso.
    /// </summary>
    public sealed class FactoryGrid
    {
        public const int Stride = 1000;
        /// <summary>Pisos da fábrica, de 1 a Lift.MaxLevels.</summary>
        public static int Levels { get; private set; } = 1;
        public static void SetLevels(int n) => Levels = Mathf.Clamp(n, 1, Lift.MaxLevels);
        public static int Level(Vector2Int c) => Mathf.FloorToInt((c.y + Stride / 2) / (float)Stride);
        /// <summary>Posição da célula ao longo do comprimento, dentro do seu nível.</summary>
        public static int Z(Vector2Int c) => c.y - Level(c) * Stride;
        /// <summary>A mesma célula do rés do chão, mas neste nível.</summary>
        public static Vector2Int On(int level, Vector2Int c) => new Vector2Int(c.x, c.y + level * Stride);

        /// <summary>Cada piso de cima tem a sua camada, para a câmara o poder esconder.</summary>
        public static int Layer(int level) => level == 0 ? 0 : 7 + level;
        public static void Paint(GameObject go, int level)
        {
            int layer = Layer(level);
            if (go.layer == layer && go.transform.childCount == 0) return;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>Zona das estantes, à esquerda da zona de construção e só no rés do chão.</summary>
        public const int StoreWest = -14, StoreEast = -2, StoreSouth = -3;
        public static int StoreNorth => Height + 2;
        public static bool InStore(Vector2Int c) => c.x >= StoreWest && c.x <= StoreEast && c.y >= StoreSouth && c.y <= StoreNorth;

        public const int MinWidth = 24, MinHeight = 14, MaxSize = 100;
        /// <summary>Tamanho da zona de construção, em células. Largura é X, comprimento é Z.</summary>
        public static int Width { get; private set; } = MinWidth;
        public static int Height { get; private set; } = MinHeight;

        public static void SetSize(int width, int height)
        {
            Width = Mathf.Clamp(width, MinWidth, MaxSize);
            Height = Mathf.Clamp(height, MinHeight, MaxSize);
        }

        public readonly Dictionary<Vector2Int, Entity> map = new Dictionary<Vector2Int, Entity>();
        public readonly List<Entity> entities = new List<Entity>();

        public static bool Inside(Vector2Int c) => c.x >= 0 && c.x < Width && Level(c) >= 0 && Level(c) < Levels && Z(c) >= 0 && Z(c) < Height;
        public static Vector3 World(Vector2Int c) => new Vector3(c.x, Level(c) * Lift.LevelHeight, Z(c));
        public Entity this[Vector2Int c] => map.TryGetValue(c, out var e) ? e : null;
        public bool Free(Vector2Int c) => Inside(c) && !map.ContainsKey(c);

        public void Add(Entity e)
        {
            entities.Add(e);
            foreach (var c in e.cells) map[c] = e;
        }

        public void Remove(Entity e)
        {
            e.removed = true;
            entities.Remove(e);
            foreach (var c in e.cells) map.Remove(c);
            e.OnRemoved();
            if (e.go) Object.Destroy(e.go);
        }
    }

    /// <summary>Uma peça visível na fábrica.</summary>
    public sealed class PartItem
    {
        /// <summary>Tamanho no mundo de uma peça com 1 de lado.</summary>
        public const float Scale = 0.6f;

        public PartShape Shape { get; private set; }
        public readonly Transform t;
        /// <summary>Desvio em relação ao meio do tapete, ao sair de uma máquina. Desaparece no tapete seguinte.</summary>
        public Vector3 offset;
        /// <summary>Graus a que ficou virada ao sair de um canto que não a roda. O tapete seguinte endireita-a.</summary>
        public float twist;
        readonly MeshFilter filter;
        readonly MeshRenderer renderer;
        static uint made;

        public PartItem(PartShape shape, Transform parent)
        {
            var go = new GameObject("Peça");
            t = go.transform;
            t.SetParent(parent, false);
            if (parent) go.layer = parent.gameObject.layer;
            t.localScale = Vector3.one * Scale;
            filter = go.AddComponent<MeshFilter>();
            renderer = go.AddComponent<MeshRenderer>();
            // Cada peça sai de outro sítio do tronco, para não haver duas iguais.
            renderer.SetShaderUserValue(++made % 1000 + 1);
            SetShape(shape);
        }

        /// <summary>Meia peça no sentido em que anda e de lado.</summary>
        public void Halves(out float along, out float across)
        {
            bool side = Mathf.Abs(Mathf.Abs(twist) - 90) < 45;
            along = (side ? Shape.size.x : Shape.size.z) * 0.5f * Scale;
            across = (side ? Shape.size.z : Shape.size.x) * 0.5f * Scale;
        }

        public float HalfHeight => Shape.size.y * 0.5f * Scale;

        GameObject marks;

        /// <summary>Solda, pregos ou cola à vista. Saem quando a peça volta a ser trabalhada.</summary>
        public void Mark(Mesh mesh, Material[] mats) => marks = Kit.Show("Marcas", t, mesh, mats);

        public void SetShape(PartShape s)
        {
            if (marks) Object.Destroy(marks);
            Shape = s;
            filter.sharedMesh = s.Mesh;
            renderer.sharedMaterials = Mats.ForShape(s);
        }

        static MaterialPropertyBlock block;

        /// <summary>Muda a cor só desta peça, por exemplo enquanto está em brasa. Sem cor volta ao normal.</summary>
        public void Tint(Color? c)
        {
            if (c == null) { renderer.SetPropertyBlock(null); return; }
            block ??= new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c.Value);
            renderer.SetPropertyBlock(block);
        }

        public void Destroy()
        {
            if (!t) return;
            // As malhas das peças são partilhadas; sai de dentro da máquina antes de ela ser apagada.
            t.SetParent(null, false);
            Object.Destroy(t.gameObject);
        }
    }
}
