using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Estante para um só tipo de matéria-prima, posta pelo jogador na zona de armazém. Ocupa 3 x 2 células e leva
    /// quatro cargas. À frente precisa de um corredor de 3 células para a empilhadora manobrar.
    /// </summary>
    public sealed class Shelf : Entity
    {
        public const int Slots = 4, Capacity = Slots * Warehouse.LoadSize;
        const float SlotX = 0.7f;
        static readonly float[] Decks = { 0.16f, 1.8f };

        public readonly RawKind kind;
        public readonly Vector2Int origin;
        /// <summary>Para onde está virada a frente.</summary>
        public readonly int rot;
        /// <summary>Com a reposição automática, abaixo destas peças vem mais material. A zero está desligada.</summary>
        public int least;
        /// <summary>Nunca acaba, e dá qualquer forma do seu material.</summary>
        public readonly bool endless;
        /// <summary>O lugar que fica livre numa estante sem fim, para lá se poder arrumar material. O que lá pousa desaparece.</summary>
        const int Spare = 1;
        /// <summary>Segundos até voltar a haver carga no lugar de onde se tirou: antes disso ficava em cima da que vai a sair.</summary>
        const float Again = 5;
        readonly RawForm[] shows = { RawForm.Cubo, RawForm.Cubo, RawForm.Cilindro, RawForm.Barra };
        readonly float[] empty = new float[Slots];
        readonly RawLoad[] loads = new RawLoad[Slots];
        /// <summary>Uma empilhadora vem pôr ou tirar uma carga deste lugar.</summary>
        readonly bool[] busy = new bool[Slots];

        /// <param name="origin">Célula do meio da frente.</param>
        public Shelf(RawKind kind, Vector2Int origin, int rot, Transform parent, bool endless = false)
        {
            this.kind = endless ? Warehouse.Kind(RawForm.Cubo, kind.substance) : kind;
            kind = this.kind;
            this.endless = endless;
            this.origin = origin;
            this.rot = rot & 3;
            // O cobre não vem em cubos: mostra um molho de varões, chapas e fio.
            if (kind.substance == Substance.Cobre) (shows[0], shows[1], shows[2], shows[3]) = (RawForm.Varão, RawForm.Varão, RawForm.Chapa, RawForm.Rolo);
            cells.AddRange(Footprint(origin, rot));
            go = new GameObject("Estante de " + RawLoad.Name(kind));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(origin) - Dir.World(rot) * 0.5f;
            go.transform.localRotation = Dir.Yaw(rot);
            Frame(go.transform, kind);
            if (endless) for (int i = 0; i < Slots; i++) if (i != Spare) Renew(i, shows[i]);
        }

        /// <summary>Guarda e dá este material?</summary>
        public bool Gives(RawKind k) => endless ? k.substance == kind.substance : k == kind;

        void Renew(int slot, RawForm form)
        {
            loads[slot]?.Destroy();
            loads[slot] = null;
            shows[slot] = form;
            Put(slot, new RawLoad(Warehouse.Kind(form, kind.substance), Warehouse.LoadSize, go.transform));
        }

        /// <summary>Uma estante sem fim volta a encher-se.</summary>
        internal void Tick(float dt)
        {
            if (!endless) return;
            for (int i = 0; i < Slots; i++)
            {
                if (busy[i] || i == Spare == (loads[i] == null)) { empty[i] = 0; continue; }
                if ((empty[i] += dt) < Again) continue;
                empty[i] = 0;
                if (i != Spare) { Renew(i, shows[i]); continue; }
                loads[i].Destroy();
                loads[i] = null;
            }
        }

        /// <summary>O lugar de uma carga deste material pronta a levar, ou -1. Numa estante sem fim, a carga passa a ter a forma que se pede.</summary>
        internal int Ready(RawKind k)
        {
            if (!endless) return Full();
            int best = -1;
            for (int i = 0; i < Slots; i++)
                if (i != Spare && !busy[i] && loads[i] != null) { if (loads[i].kind == k) return i; if (best < 0) best = i; }
            if (best >= 0) Renew(best, k.form);
            return best;
        }

        public static List<Vector2Int> Footprint(Vector2Int origin, int rot) => Block(origin, rot, -1, 0);
        /// <summary>Corredor à frente, que tem de ficar livre.</summary>
        public static List<Vector2Int> Aisle(Vector2Int origin, int rot) => Block(origin, rot, 1, 3);

        static List<Vector2Int> Block(Vector2Int origin, int rot, int from, int to)
        {
            var l = new List<Vector2Int>();
            for (int z = from; z <= to; z++) for (int x = -1; x <= 1; x++) l.Add(origin + Dir.Cell(rot) * z + Dir.Cell(rot + 1) * x);
            return l;
        }

        /// <summary>Célula onde a empilhadora manobra, a meio da frente.</summary>
        public static Vector2Int Stand(Vector2Int origin, int rot) => origin + Dir.Cell(rot) * 2;

        // ---------- Cargas ----------

        public int Count { get { int n = 0; foreach (var l in loads) if (l != null) n += l.count; return n; } }
        public RawLoad LoadAt(int slot) => loads[slot];
        public void Hold(int slot, bool on) => busy[slot] = on;
        public bool Held(int slot) => busy[slot];

        /// <summary>Lugar vazio, ou -1.</summary>
        /// <param name="low">Só no andar de baixo.</param>
        public int Empty(bool low = false) { for (int i = 0; i < (low ? 2 : Slots); i++) if (!busy[i] && loads[i] == null) return i; return -1; }
        /// <summary>Carga pronta a levar, ou -1. As incompletas saem primeiro.</summary>
        public int Full()
        {
            int best = -1;
            for (int i = 0; i < Slots; i++) if (!busy[i] && loads[i] != null && (best < 0 || loads[i].count < loads[best].count)) best = i;
            return best;
        }

        internal static Vector3 SlotAt(int i) => new Vector3((i % 2 * 2 - 1) * SlotX, Decks[i / 2], 0);
        public Vector3 SlotWorld(int i) => go.transform.TransformPoint(SlotAt(i));
        /// <summary>Sítio no corredor, em frente a um lugar.</summary>
        public Vector3 StandWorld(int i) { var p = go.transform.TransformPoint(new Vector3(SlotAt(i).x, 0, 3)); p.y = 0; return p; }
        public float Facing => ((rot + 2) & 3) * 90;

        /// <summary>A empilhadora pousou uma carga.</summary>
        public void Put(int slot, RawLoad load)
        {
            busy[slot] = false;
            loads[slot] = load;
            // Arrumada, já é material da fábrica: deixa de se poder devolver por dinheiro.
            load.paid = 0;
            // Fica virada como vinha, para não dar um salto.
            load.t.SetParent(go.transform, true);
            load.t.localPosition = SlotAt(slot);
        }

        public RawLoad Take(int slot)
        {
            var l = loads[slot];
            loads[slot] = null;
            return l;
        }

        /// <summary>Tira só uma peça de uma carga, numa palete só dela. O resto fica na estante.</summary>
        internal RawLoad TakeOne(int slot)
        {
            var l = loads[slot];
            if (l == null || l.count < 2) return Take(slot);
            var one = new RawLoad(l.kind, 1, go.transform);
            one.t.localPosition = SlotAt(slot);
            bool held = busy[slot];
            Put(slot, new RawLoad(l.kind, l.count - 1, go.transform));
            busy[slot] = held;
            l.Destroy();
            return one;
        }

        /// <summary>Guarda peças soltas, primeiro nas cargas incompletas. Devolve as que não couberam.</summary>
        public int Add(int n)
        {
            if (endless) return 0;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < Slots && n > 0; i++)
                {
                    if (busy[i] || (pass == 0) != (loads[i] != null)) continue;
                    int had = loads[i]?.count ?? 0, add = Mathf.Min(n, Warehouse.LoadSize - had);
                    if (add <= 0) continue;
                    loads[i]?.Destroy();
                    Put(i, new RawLoad(kind, had + add, go.transform));
                    n -= add;
                }
            return n;
        }

        /// <summary>Repõe as cargas de uma fábrica guardada, cada uma no seu lugar.</summary>
        public void Fill(int[] counts)
        {
            for (int i = 0; i < Slots && i < counts.Length; i++)
                if (counts[i] > 0) Put(i, new RawLoad(kind, Mathf.Min(counts[i], Warehouse.LoadSize), go.transform));
        }

        public override void OnRemoved()
        {
            foreach (var l in loads) l?.Destroy();
            Kit.DestroyTree(go);
        }

        // Não liga a tapetes.
        public override bool IsInput(Vector2Int c, int d) => false;
        public override bool CanEnter(Vector2Int c, int d) => false;
        public override void Reserve(PartItem i, Vector2Int c) { }
        public override void Unreserve(PartItem i) { }
        public override void Enter(PartItem i, Vector2Int c, int d, float o) => i.Destroy();

        // ---------- Modelo ----------

        /// <summary>Estante de paletes e, no topo, uma amostra do que guarda. A frente é +z.</summary>
        public static void Frame(Transform root, RawKind kind)
        {
            const float top = 3.14f, back = -0.55f;
            RealShelf.Make(root);
            // Placa pousada nos montantes de trás, com a amostra em cima.
            var m = new Mold();
            m.Axes(new Vector3(0, top, back), Vector3.forward, Vector3.up, Vector3.right).Plate(Mold.Rect(0.06f, 0.06f, 0.006f, 1), -1.48f, 1.48f, 0.002f, 1);
            m.Show("Travessa", root, Mats.Sample("RealRackBlue"));
            m = new Mold();
            m.Axes(new Vector3(0, top + 0.03f, back), Vector3.right, Vector3.forward, Vector3.up).Plate(Mold.Rect(0.6f, 0.5f, 0.03f, 3), 0, 0.03f, 0.004f, 1);
            m.Show("Placa", root, Mats.Sample("RealYellow"));
            Sample(root, kind, top + 0.06f, back);
        }

        static void Sample(Transform root, RawKind kind, float y, float z)
        {
            var s = PartShape.Raw(kind);
            Kit.Share(s.Mesh);
            float big = 0.42f / Mathf.Max(s.size.x, Mathf.Max(s.size.y, s.size.z));
            var t = Kit.Show("Amostra", root, s.Mesh, Mats.ForShape(s)).transform;
            t.localScale = Vector3.one * big;
            t.localPosition = new Vector3(0, y + s.size.y * big / 2, z);
            t.localRotation = Quaternion.Euler(0, 35, 0);
        }

        /// <summary>A estante como era antes, para comparar na zona de testes.</summary>
        public static void OldFrame(Transform root, RawKind kind)
        {
            const float w = 1.46f, d = 0.6f, top = 3.1f;
            var k = new Kit();
            foreach (int x in new[] { -1, 0, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    float h = z < 0 ? top : Decks[1];
                    k.Box(new Vector3(x * w, h / 2, z * d), new Vector3(0.07f, h, 0.07f), Pal.Blue, 0.01f);
                    k.Box(new Vector3(x * w, 0.01f, z * d), new Vector3(0.14f, 0.02f, 0.14f), Pal.SteelDark);
                }
                for (int i = 0; i < 2; i++) k.Rod(new Vector3(x * w, 0.2f + i * 0.75f, (i * 2 - 1) * d), new Vector3(x * w, 0.95f + i * 0.75f, (1 - i * 2) * d), 0.018f, 6, Pal.Blue);
            }
            foreach (float y in Decks)
            {
                foreach (int z in new[] { -1, 1 }) k.Box(new Vector3(0, y - 0.08f, z * d), new Vector3(w * 2, 0.1f, 0.05f), Pal.Orange, 0.008f);
                k.Planks(new Vector3(0, y - 0.015f, 0), new Vector3(w * 2 - 0.08f, 0.03f, d * 2), 6, Pal.WoodMid);
            }
            // Placa no topo, atrás, com a amostra à frente.
            k.Box(new Vector3(0, top, -d), new Vector3(w * 2 + 0.07f, 0.07f, 0.07f), Pal.Blue, 0.01f);
            k.Box(new Vector3(0, top + 0.06f, -d), new Vector3(0.6f, 0.05f, 0.5f), Pal.Yellow, 0.01f);
            k.Build("Estrutura", root);
            Sample(root, kind, top + 0.085f, -d);
        }
    }
}
