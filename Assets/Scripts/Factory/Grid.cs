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
        /// <summary>A diferença entre duas células vizinhas pode trazer também a altura, que não conta.</summary>
        public static int From(Vector2Int step) => FactoryGrid.Ground(step) is var s && s.y > 0 ? 0 : s.x > 0 ? 1 : s.y < 0 ? 2 : 3;
    }

    /// <summary>Qualquer coisa que ocupa células e pode receber peças.</summary>
    public abstract class Entity
    {
        /// <summary>Número próprio. Vai para o ficheiro e não muda quando a coisa muda de sítio.</summary>
        public int id;
        public GameObject go;
        public readonly List<Vector2Int> cells = new List<Vector2Int>();
        public bool removed;
        /// <summary>Está numa zona desligada: não anda nem recebe peças.</summary>
        public bool off { get => shut || held; set => shut = value; }
        /// <summary>A zona está desligada; e está à espera de um sinal (ver Gate).</summary>
        internal bool shut, held;
        /// <summary>De que sinais precisa para trabalhar, ou null.</summary>
        internal Gate gate;
        /// <summary>Tem uma peça a meio de passar para outro lado. Acaba de a passar antes de parar, para não tapar quem está ligado.</summary>
        public virtual bool Leaving => false;
        public virtual bool Removable => true;
        public virtual int Refund => 0;
        /// <summary>As peças que tem agora em cima ou lá dentro.</summary>
        internal virtual IEnumerable<PartItem> Pieces { get { yield break; } }

        /// <summary>Pode entrar agora uma peça nesta célula, a andar nesta direção?</summary>
        public abstract bool CanEnter(Vector2Int cell, int dir);
        /// <summary>O mesmo, para uma peça em concreto: onde elas se encostam conta o comprimento.</summary>
        public virtual bool HasRoom(PartItem item, Vector2Int cell, int dir) => CanEnter(cell, dir);
        /// <summary>É uma entrada, mesmo que agora esteja ocupada?</summary>
        public abstract bool IsInput(Vector2Int cell, int dir);
        /// <summary>Esta peça serve aqui? Um tapete recusa as que não são para ele.</summary>
        public virtual bool Takes(PartItem item) => true;
        /// <summary>Uma peça que não serve ficou à porta: guarda-se o motivo, para o dizer.</summary>
        public virtual void Refuse(PartItem item) { }
        /// <summary>O mesmo, para quem tem mais do que uma entrada.</summary>
        public virtual bool Takes(PartItem item, Vector2Int cell) => Takes(item);
        public virtual void Refuse(PartItem item, Vector2Int cell) => Refuse(item);
        public abstract void Reserve(PartItem item, Vector2Int cell);
        public abstract void Unreserve(PartItem item);
        public abstract void Enter(PartItem item, Vector2Int cell, int dir, float overshoot);
        public virtual void Tick(float dt) { }
        public virtual void OnRemoved() { }

        /// <summary>As peças que tem a meio, para gravar.</summary>
        internal virtual void Pack(List<Moving> to) { }
        /// <summary>Volta a ter uma peça que se gravou, no sítio onde ia.</summary>
        internal virtual void Unpack(Moving f) => throw new System.InvalidOperationException("aqui não ficam peças");
        /// <summary>Já com as peças todas no sítio, volta a marcar lugar para as que iam a passar para outro lado.</summary>
        internal virtual void Rejoin() { }
        /// <summary>Marca o lugar que esta peça já tinha. Null se já não há onde entrar.</summary>
        internal static Entity Hold(PartItem i, Vector2Int c, int dir)
        {
            var e = Game.I.grid[c];
            if (e == null || !e.IsInput(c, dir)) return null;
            e.Reserve(i, c);
            return e;
        }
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
        public static int Level(Vector2Int c) => Mathf.FloorToInt((c.y + Stride / 2) / (float)Stride);
        /// <summary>Posição da célula ao longo do comprimento, dentro do seu nível.</summary>
        public static int Z(Vector2Int c) => c.y - Level(c) * Stride;
        /// <summary>A mesma célula do rés do chão, mas neste nível.</summary>
        public static Vector2Int On(int level, Vector2Int c) => new Vector2Int(c.x, c.y + level * Stride);

        // ---------- Alturas dos tapetes ----------

        /// <summary>
        /// Dentro de um piso, os tapetes podem ir a várias alturas. A altura k fica deslocada k * Stride em x, por isso dois
        /// tapetes à mesma altura são vizinhos no mapa, e o que passa por cima de outro tem uma célula só dele.
        /// </summary>
        public const int Decks = 3;
        /// <summary>De uma altura à seguinte: o mesmo que a ponte sobe.</summary>
        public const float DeckHeight = RealCross.Rise;
        /// <summary>A altura da peça mais alta que passa por baixo de um tapete.</summary>
        public const float DeckClear = DeckHeight - 0.3f;
        public static int Deck(Vector2Int c) => Mathf.FloorToInt((c.x + Stride / 2) / (float)Stride);
        /// <summary>A célula do chão por baixo desta, no mesmo piso.</summary>
        public static Vector2Int Ground(Vector2Int c) => new Vector2Int(c.x - Deck(c) * Stride, c.y);
        /// <summary>A mesma célula, tantas alturas acima.</summary>
        public static Vector2Int Up(Vector2Int c, int decks) => new Vector2Int(c.x + decks * Stride, c.y);
        /// <summary>Com um andar por cima, as alturas em que ainda passa uma peça por cima do tapete.</summary>
        const int UnderFloor = (int)((Lift.LevelHeight - 0.14f - BeltPath.Top - DeckClear) / DeckHeight);
        /// <summary>Até que altura cabem tapetes aqui.</summary>
        public static int Highest(Vector2Int c) => land.Contains(Ground(c) + new Vector2Int(0, Stride)) ? UnderFloor : Decks;

        /// <summary>Cada piso de cima tem a sua camada, para a câmara o poder esconder.</summary>
        public static int Layer(int level) => level == 0 ? 0 : 7 + level;
        public static void Paint(GameObject go, int level)
        {
            int layer = Layer(level);
            if (go.layer == layer && go.transform.childCount == 0) return;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>A zona das estantes com que se começa, à esquerda da zona de construção e só no rés do chão.</summary>
        public const int StoreWest = -14, StoreEast = -2, StoreSouth = -3;
        /// <summary>Até onde vai o armazém das estantes. Fica com a fábrica: não muda quando ela cresce.</summary>
        public static int StoreNorth { get; private set; }
        static bool FirstStore(Vector2Int c) => c.x >= StoreWest && c.x <= StoreEast && c.y >= StoreSouth && c.y <= StoreNorth;
        /// <summary>O que o jogador comprou a mais para as estantes. Pode ter qualquer forma.</summary>
        static readonly HashSet<Vector2Int> annex = new HashSet<Vector2Int>();
        public static IReadOnlyCollection<Vector2Int> Annex => annex;
        public static bool InAnnex(Vector2Int c) => annex.Contains(c);
        /// <summary>Células onde podem ficar estantes.</summary>
        public static bool InStore(Vector2Int c) => FirstStore(c) || annex.Contains(c);
        /// <summary>O retângulo à volta da zona das estantes toda.</summary>
        public static RectInt StoreBounds { get; private set; }
        /// <summary>Células que contam para o preço da próxima: no rés do chão, a fábrica e o que se juntou às estantes.</summary>
        public static int Paid(int level) => Count(level) + (level == 0 ? annex.Count : 0);
        /// <summary>Esta célula encosta às estantes, mesmo pelo canto?</summary>
        public static bool ByStore(Vector2Int c) => Around(c, InStore);
        public static bool ByLand(Vector2Int c) => Around(c, Inside);
        static bool Around(Vector2Int c, System.Predicate<Vector2Int> has)
        {
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) if (has(new Vector2Int(c.x + x, c.y + z))) return true;
            return false;
        }

        // ---------- O espaço da fábrica ----------

        /// <summary>Tamanho com que começa uma fábrica nova.</summary>
        public const int FirstWidth = 16, FirstHeight = 10;
        /// <summary>Limites dos retângulos que os ensaios e as zonas de testes usam.</summary>
        public const int MinWidth = 24, MinHeight = 14, MaxSize = 100;

        /// <summary>As células onde se constrói, em todos os níveis. A fábrica pode ter qualquer forma.</summary>
        static readonly HashSet<Vector2Int> land = new HashSet<Vector2Int>();
        /// <summary>O que fica dentro de paredes no rés do chão: a fábrica, o corredor à volta e o armazém.</summary>
        static readonly HashSet<Vector2Int> indoor = new HashSet<Vector2Int>();
        static readonly RectInt[] bounds = new RectInt[Lift.MaxLevels];
        static readonly int[] count = new int[Lift.MaxLevels];

        /// <summary>Muda sempre que a fábrica muda de forma.</summary>
        public static int Shape { get; private set; }

        static FactoryGrid() => SetSize(MinWidth, MinHeight);

        /// <summary>O retângulo à volta das células de um nível, sem contar o nível em y.</summary>
        public static RectInt Bounds(int level) => bounds[level];
        public static RectInt IndoorBounds { get; private set; }
        public static int Count(int level) => level < Lift.MaxLevels ? count[level] : 0;
        /// <summary>A fábrica avançou para cima do sítio do pátio dos camiões.</summary>
        public static bool YardInTheWay { get; private set; }
        public static bool Indoor(Vector2Int c) => indoor.Contains(c);
        public static IEnumerable<Vector2Int> AllLand => land;
        public static List<Vector2Int> Cells(int level)
        {
            var l = new List<Vector2Int>();
            foreach (var c in land) if (Level(c) == level) l.Add(c);
            return l;
        }

        /// <summary>Onde a fábrica acaba para a direita e para o fundo, no rés do chão.</summary>
        public static int Width => bounds[0].xMax;
        public static int Height => bounds[0].yMax;

        /// <summary>Uma fábrica retangular, com o mesmo em todos os níveis que já tem.</summary>
        public static void SetSize(int width, int height)
        {
            land.Clear();
            for (int l = 0; l < Levels; l++)
                foreach (var c in new RectInt(0, 0, width, height).allPositionsWithin) land.Add(On(l, c));
            StoreNorth = height + 2;
            annex.Clear();
            Measure();
        }

        /// <summary>Tira os níveis a mais, ou acrescenta os que faltam com a forma do rés do chão.</summary>
        public static void SetLevels(int n)
        {
            n = Mathf.Clamp(n, 1, Lift.MaxLevels);
            land.RemoveWhere(c => Level(c) >= n);
            var ground = Cells(0);
            for (int l = Levels; l < n; l++) foreach (var c in ground) land.Add(On(l, c));
            Measure();
        }

        /// <summary>A forma de uma fábrica guardada. Um nível só conta onde tiver outro por baixo.</summary>
        /// <param name="more">O que se juntou à zona das estantes. Nada, nas fábricas de antes de se poder aumentar.</param>
        public static void SetLand(IEnumerable<Vector2Int> cells, int storeNorth, IEnumerable<Vector2Int> more = null)
        {
            land.Clear();
            annex.Clear();
            var all = new HashSet<Vector2Int>(cells);
            for (int l = 0; l < Lift.MaxLevels; l++)
                foreach (var c in all) if (Level(c) == l && (l == 0 || land.Contains(c - new Vector2Int(0, Stride)))) land.Add(c);
            StoreNorth = storeNorth;
            if (more != null) foreach (var c in more) if (c.x <= StoreEast && c.y >= StoreSouth && c.x > -Stride / 2 && c.y < Stride / 2 && !FirstStore(c) && !ByLand(c)) annex.Add(c);
            Measure();
        }

        public static void Extend(IEnumerable<Vector2Int> cells) { land.UnionWith(cells); Measure(); }
        public static void Shrink(IEnumerable<Vector2Int> cells) { land.ExceptWith(cells); Measure(); }

        public static void ExtendStore(IEnumerable<Vector2Int> cells) { annex.UnionWith(cells); Measure(); }
        public static void ShrinkStore(IEnumerable<Vector2Int> cells) { annex.ExceptWith(cells); Measure(); }

        static void Measure()
        {
            Shape++;
            Levels = 1;
            for (int l = 0; l < Lift.MaxLevels; l++)
            {
                count[l] = 0;
                Vector2Int min = new Vector2Int(int.MaxValue, int.MaxValue), max = new Vector2Int(int.MinValue, int.MinValue);
                foreach (var c in land)
                {
                    if (Level(c) != l) continue;
                    var flat = new Vector2Int(c.x, Z(c));
                    min = Vector2Int.Min(min, flat);
                    max = Vector2Int.Max(max, flat);
                    count[l]++;
                }
                bounds[l] = count[l] == 0 ? default : new RectInt(min, max - min + Vector2Int.one);
                if (count[l] > 0) Levels = l + 1;
            }
            MeasureIndoor();
        }

        /// <summary>
        /// À volta da fábrica há um corredor de 3 células, 4 ao fundo. Por isso as paredes entre a parte velha e a nova
        /// desaparecem sozinhas, e um recanto onde não se passava fica para dentro.
        /// </summary>
        static void MeasureIndoor()
        {
            YardInTheWay = false;
            indoor.Clear();
            for (int x = StoreWest - 1; x <= -1; x++) for (int z = StoreSouth; z <= StoreNorth + 1; z++) indoor.Add(new Vector2Int(x, z));
            // Nas estantes, uma célula para cada lado, menos para a frente, onde está a parede do pátio.
            Vector2Int s0 = new Vector2Int(StoreWest, StoreSouth), s1 = new Vector2Int(StoreEast + 1, StoreNorth + 1);
            foreach (var c in annex)
            {
                for (int x = -1; x <= 1; x++) for (int z = c.y > StoreSouth ? -1 : 0; z <= 1; z++) indoor.Add(new Vector2Int(c.x + x, c.y + z));
                s0 = Vector2Int.Min(s0, c);
                s1 = Vector2Int.Max(s1, c + Vector2Int.one);
            }
            StoreBounds = new RectInt(s0, s1 - s0);
            foreach (var c in land)
                if (Level(c) == 0) for (int x = -3; x <= 3; x++) for (int z = -3; z <= 4; z++) indoor.Add(new Vector2Int(c.x + x, c.y + z));
            var b = bounds[0];
            b.SetMinMax(Vector2Int.Min(b.min - new Vector2Int(3, 3), new Vector2Int(s0.x - 1, StoreSouth)), Vector2Int.Max(b.max + new Vector2Int(3, 4), new Vector2Int(0, s1.y + 1)));
            IndoorBounds = b;
            // Fendas de 1 ou 2 células entre duas paredes.
            foreach (var step in new[] { Vector2Int.right, Vector2Int.up })
                foreach (var c in b.allPositionsWithin)
                {
                    if (indoor.Contains(c) || !indoor.Contains(c - step)) continue;
                    if (indoor.Contains(c + step)) indoor.Add(c);
                    else if (indoor.Contains(c + step * 2)) { indoor.Add(c); indoor.Add(c + step); }
                }
            foreach (var c in indoor) if (c.y < StoreSouth && c.x <= 7) YardInTheWay = true;
        }

        public readonly Dictionary<Vector2Int, Entity> map = new Dictionary<Vector2Int, Entity>();
        public readonly List<Entity> entities = new List<Entity>();
        /// <summary>Os tubos de tinta, que andam no teto: não ocupam o chão. Quem os muda é Tubes.</summary>
        internal readonly Dictionary<Vector2Int, List<Tube>> tubes = new Dictionary<Vector2Int, List<Tube>>();

        public static bool Inside(Vector2Int c) => land.Contains(c.x > Stride / 2 ? Ground(c) : c);
        public static Vector3 World(Vector2Int c) => new Vector3(c.x - Deck(c) * Stride, Level(c) * Lift.LevelHeight + Deck(c) * DeckHeight, Z(c));
        public Entity this[Vector2Int c] => map.TryGetValue(c, out var e) ? e : null;
        public bool Free(Vector2Int c) => Inside(c) && !map.ContainsKey(c) && (Deck(c) == 0 || HighNo(c) == null);
        /// <summary>Porque é que um tapete não pode passar a esta altura, ou null. Só conta o que está por baixo e por cima, e não a própria célula.</summary>
        public string HighNo(Vector2Int c)
        {
            var g = Ground(c);
            int deck = Deck(c);
            return deck > Highest(c) ? Highest(c) < Decks ? $"Com um andar por cima, o tapete sobe no máximo {UnderFloor} alturas." : $"O tapete sobe no máximo {Decks} alturas."
                : Over(g) is Crossover { Hops: true } hop ? deck < hop.decks ? null : $"Aqui o mini elevador passa à altura {hop.decks}. O tapete tem de ir mais abaixo."
                : this[g] != null && !(this[g] is Belt) || Over(g) != null ? "Um tapete alto só passa por cima de outros tapetes."
                : deck > 1 && tubes.ContainsKey(g) ? "Aqui passam tubos de tinta no teto. O tapete só pode subir uma altura." : null;
        }
        /// <summary>Passa um tapete por cima desta célula do chão?</summary>
        public bool Covered(Vector2Int c, int from = 1)
        {
            // O mini elevador que sobe mais do que uma altura chega tão alto como um tapete desses.
            if (from > 1 && (this[c] as Crossover ?? Over(c)) is Crossover { Hops: true, decks: > 1 }) return true;
            if (Raised == 0) return false;
            for (int k = from; k <= Decks; k++) if (map.ContainsKey(Up(c, k))) return true;
            return false;
        }
        /// <summary>Quantos tapetes há em subidas, e quantos fora do chão, contando as subidas.</summary>
        public int Ramps { get; private set; }
        public int Raised { get; private set; }
        void Count(Entity e, int by)
        {
            if (!(e is Belt b)) return;
            if (b.climb != 0) Ramps += by;
            if (b.climb != 0 || Deck(b.cell) > 0) Raised += by;
        }
        /// <summary>As pontes e os mini elevadores, pela célula que lhes fica por baixo. Só lá cabem tapetes.</summary>
        readonly Dictionary<Vector2Int, Crossover> bridges = new Dictionary<Vector2Int, Crossover>();
        public Crossover Over(Vector2Int c) => bridges.TryGetValue(c, out var b) ? b : null;
        /// <summary>Não cabe aqui nada que não seja um tapete: a célula está ocupada, ou fica por baixo de uma ponte.</summary>
        public bool Taken(Vector2Int c, Entity but = null) => !Inside(c) || this[c] != null && this[c] != but || Over(c) is Crossover b && b != but || Covered(c);

        /// <summary>Como Taken, para as máquinas: um tapete no chão não estorva, porque elas ficam no lugar dele.</summary>
        public bool Barred(Vector2Int c, Entity but = null) => Taken(c, but) && !(this[c] is Belt { climb: 0 } && Over(c) == null && !Covered(c));

        /// <summary>O último número dado a uma coisa, uma zona ou uma marcação. Nunca se repetem.</summary>
        public int LastId { get; private set; }
        public int NewId() => ++LastId;
        /// <summary>Este número já tem dono, por isso os novos vêm depois.</summary>
        public void Seen(int id) => LastId = Mathf.Max(LastId, id);

        /// <summary>Muda sempre que se põe, tira ou muda alguma coisa de sítio.</summary>
        public int Version { get; private set; }

        /// <summary>Mudou o que se prende às coisas, e não elas.</summary>
        internal void Touch() => Version++;

        /// <summary>Muda de sítio uma coisa que continua a mesma.</summary>
        public void Shift(Entity e, System.Action move)
        {
            Version++;
            foreach (var c in e.cells) map.Remove(c);
            move();
            foreach (var c in e.cells) map[c] = e;
        }

        public void Add(Entity e)
        {
            Version++;
            if (e.id <= 0) e.id = NewId(); else Seen(e.id);
            entities.Add(e);
            Count(e, 1);
            if (e is Crossover { Spans: true } b) bridges[b.cell] = b;
            foreach (var c in e.cells) map[c] = e;
        }

        public void Remove(Entity e)
        {
            e.removed = true;
            Version++;
            if (entities.Remove(e)) Count(e, -1);
            if (e is Crossover { Spans: true } b) bridges.Remove(b.cell);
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
        /// <summary>Graus a que está virada em relação ao sentido em que anda. O tapete seguinte endireita-a.</summary>
        public float twist;
        readonly MeshFilter filter;
        readonly MeshRenderer renderer;
        static uint made;

        const double Never = double.MinValue;
        /// <summary>O segundo de jogo em que saiu do forno, ou Never. No túnel de arrefecer anda para trás, como se já tivesse saído há mais tempo.</summary>
        double fired = Never;
        static double Now => Game.I.Steps * (double)Game.SimStep;
        /// <summary>Acabou de sair do forno. Daí em diante arrefece.</summary>
        public void Fire() { if (fired == Never) Heat = Balance.OvenHeat; }
        /// <summary>Graus a que está.</summary>
        public float Heat
        {
            get => fired == Never ? 20 : 20 + (Balance.OvenHeat - 20) * Mathf.Exp(-(float)(Now - fired) / Balance.Cooling);
            set
            {
                fired = value <= 21 ? Never : Now + Balance.Cooling * System.Math.Log((Mathf.Min(value, Balance.OvenHeat) - 20) / (Balance.OvenHeat - 20));
                if (fired == Never || warm.Contains(this)) return;
                warm.Add(this);
                Glow(this);
            }
        }
        /// <summary>Arrefece como se tivessem passado mais estes segundos.</summary>
        public void Chill(float seconds) { if (fired != Never) fired -= seconds; }
        /// <summary>Vidro que ainda não se pode trabalhar, e os segundos que lhe faltam ao ar.</summary>
        public bool Hot => Heat > Balance.Hot;
        public float ColdIn => Hot ? Balance.Cooling * Mathf.Log((Heat - 20) / (Balance.Hot - 20)) : 0;

        // ---------- Tinta ----------

        double dryAt = Never;
        int shine;
        /// <summary>Acabada de pintar. Seca sozinha, e mais depressa no túnel de secagem.</summary>
        public void Wetten()
        {
            if (!Mats.Painted(Shape)) return;
            dryAt = Now + Balance.DrySeconds;
            if (!damp.Contains(this)) damp.Add(this);
            Damp();
        }
        public bool Wet => dryAt > Now;
        /// <summary>Segundos que a tinta ainda leva a secar ao ar.</summary>
        public float DryIn => Wet ? (float)(dryAt - Now) : 0;
        /// <summary>Seca como se tivessem passado mais estes segundos.</summary>
        public void Dry(float seconds) { if (Wet) dryAt -= seconds; }
        void Damp()
        {
            int now = Mathf.CeilToInt(DryIn / Balance.DrySeconds * 4);
            if (now == shine) return;
            shine = now;
            renderer.sharedMaterials = now > 0 ? Mats.Wet(Shape, Mathf.Min(4, now)) : Mats.ForShape(Shape);
        }
        /// <summary>As que ainda estão molhadas: vão ficando baças.</summary>
        static readonly List<PartItem> damp = new List<PartItem>();

        /// <summary>As que ainda estão em brasa: só essas mudam de cor.</summary>
        static readonly List<PartItem> warm = new List<PartItem>();
        static void Glow(PartItem p) { if (p.Shape.Has(Substance.Plástico)) Plastic.Warm(p); else Ember(p); }
        static void Ember(PartItem p) => RealFurnace.Warm(p, Mathf.InverseLerp(Balance.Hot, Balance.OvenHeat, p.Heat));
        /// <summary>Acerta a cor das peças quentes. Uma já fria volta à cor dela e sai da lista.</summary>
        public static void Glow()
        {
            for (int i = damp.Count - 1; i >= 0; i--)
            {
                var p = damp[i];
                if (p.t) p.Damp();
                if (!p.t || !p.Wet) damp.RemoveAt(i);
            }
            for (int i = warm.Count - 1; i >= 0; i--)
            {
                var p = warm[i];
                if (p.t) Glow(p);
                if (!p.t || !p.Hot) warm.RemoveAt(i);
            }
        }

        /// <summary>De que controlo saiu, e como é que ele a contou. Acaba quando a peça chega ao fim da linha.</summary>
        internal CheckerLog.Ticket ticket;

        /// <summary>Quanto é da peça de areia, ou da chapa, de que saiu: 1 é a peça inteira. É o que conta para a reciclar.</summary>
        public float share = 1;
        /// <summary>As partes de um pedido para que foi largada, um bit por parte, e que pedido era (ver OrderFlow).</summary>
        internal int asks;
        internal Order asksOf;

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
            PieceShade.Add(this);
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
        /// <summary>As marcas que tem, para voltar a pôr noutra igual a esta.</summary>
        internal (Mesh mesh, Material[] mats, Quaternion turn)? Marks => marks ? (marks.GetComponent<MeshFilter>().sharedMesh, marks.GetComponent<MeshRenderer>().sharedMaterials, marks.transform.localRotation) : null;
        internal void TurnMarks(Quaternion to) => marks.transform.localRotation = to;

        public void SetShape(PartShape s)
        {
            if (marks) Object.Destroy(marks);
            // O que um corte tira deixa de ser desta peça. A areia que vira vidro continua a ser uma peça inteira.
            if (Shape != null && Shape.substance != Substance.Areia && Shape.volume > 0) share *= s.volume / Shape.volume;
            Shape = s;
            seen = null;
            filter.sharedMesh = s.Mesh;
            renderer.sharedMaterials = shine > 0 ? Mats.Wet(s, Mathf.Min(4, shine)) : Mats.ForShape(s);
        }

        /// <summary>A mesma peça, virada estes graus à volta do eixo de pé. As marcas da solda e dos pregos rodam com ela.</summary>
        public void Turn(PartShape s, float degrees)
        {
            var kept = marks;
            marks = null;
            SetShape(s);
            marks = kept;
            if (kept) kept.transform.localRotation = Quaternion.Euler(0, degrees, 0) * kept.transform.localRotation;
        }

        /// <summary>A forma passa a ter estes quartos de volta já feitos, e o desvio fica sem eles: no mundo a peça não se mexe.</summary>
        public void Settle(int quarters)
        {
            if ((quarters & 3) == 0) return;
            Turn(Processor.QuarterTurn(Shape, quarters), quarters * 90);
            twist = Mathf.DeltaAngle(0, twist - quarters * 90);
        }

        PartShape seen;
        /// <summary>Mostra a peça a meio de um corte. Para tudo o resto continua a ser a que era.</summary>
        public void Show(PartShape halfway)
        {
            if (seen == halfway) return;
            seen = halfway;
            filter.sharedMesh = halfway.Mesh;
            renderer.sharedMaterials = Mats.ForShape(halfway);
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
            if (asks != 0) Game.I.flow.Drop(this);
            // As malhas das peças são partilhadas; sai de dentro da máquina antes de ela ser apagada.
            t.SetParent(null, false);
            Object.Destroy(t.gameObject);
        }
    }
}
