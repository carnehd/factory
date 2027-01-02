using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    public sealed class Order
    {
        public string title;
        public string hint;
        public RawKind raw;
        public PartShape target;
        /// <summary>-1 se a cor não interessa.</summary>
        public int paint = -1;
        public int quantity;
        public int delivered;
        /// <summary>O que paga cada peça, já com a dificuldade desta fábrica.</summary>
        public int price { get => Levels.Price(worth); set => worth = value; }
        /// <summary>O preço no nível Normal: é este que se guarda.</summary>
        internal int worth;
        /// <summary>O que vale cada peça depois de o pedido estar cumprido.</summary>
        public int PastPrice => Mathf.Max(1, price * Balance.PastPrice / 100);
        /// <summary>Objeto final a que esta peça pertence, ou null.</summary>
        public string project;
        public string part;
        public int partIndex;
        /// <summary>Quantas destas peças leva cada objeto.</summary>
        public int perObject;
        /// <summary>Número de uma peça especial, inventada pelo jogo, e os passos que a fazem. 0 nos pedidos fixos.</summary>
        public int special;
        public List<ToolStep> steps;
        /// <summary>Os passos que a fazem, e os de cada uma das peças a juntar. Só para mostrar.</summary>
        public ToolStep[] tools;
        public ToolStep[][] partTools;

        /// <summary>Peças de uma encomenda para montar, e como se juntam. Null nas outras.</summary>
        public PartShape[] parts;
        public string[] partNames;
        public ToolStep join;
        /// <summary>Num pedido com mais de duas peças: como se faz cada uma, os conjuntos a meio da montagem, e o último passo.</summary>
        public string[] partHints, stageNames, stageHints;
        public PartShape[] stages;
        public string lastHint;
        /// <summary>De que matéria-prima sai cada uma das peças a juntar.</summary>
        public RawKind[] partRaws;

        /// <summary>Quantas peças desta matéria-prima leva cada peça do pedido.</summary>
        public int Uses(RawKind k) => partRaws == null ? raw == k ? 1 : 0 : Array.FindAll(partRaws, r => r == k).Length;

        public const float MinSimilarity = 0.95f;
        public const float MinPaint = 0.9f;

        public bool PaintOk(PartShape s) => join != null ? SameColours(s, target) : paint < 0 || s.TagShare(FaceTag.FirstPaint + paint) >= MinPaint;
        public bool MaterialOk(PartShape s) => SameMaterials(s, target);
        public bool Accepts(PartShape s) => !Bending.Cracked(s) && MaterialOk(s) && PaintOk(s) && s.Similarity(target) >= MinSimilarity;
        /// <summary>Serve como uma das peças a juntar?</summary>
        public bool PartOk(int i, PartShape s) => !Bending.Cracked(s) && SameMaterials(s, parts[i]) && SameColours(s, parts[i]) && s.Similarity(parts[i]) >= MinSimilarity;

        internal static bool SameMaterials(PartShape a, PartShape b)
        {
            foreach (Substance m in Enum.GetValues(typeof(Substance))) if (Mathf.Abs(a.Share(m) - b.Share(m)) > 0.1f) return false;
            return true;
        }

        internal static bool SameColours(PartShape a, PartShape b)
        {
            // Conta também as cores misturadas, que só interessam se uma das peças as tiver.
            foreach (int c in Paints.On(a, b))
                if (Mathf.Abs(a.TagShare(FaceTag.FirstPaint + c) - b.TagShare(FaceTag.FirstPaint + c)) > 1 - MinPaint) return false;
            return true;
        }
    }

    /// <summary>
    /// Encomendas. Cada alvo é feito com as mesmas ferramentas do jogador, por isso é sempre possível.
    /// </summary>
    public sealed class OrderBook
    {
        readonly System.Random rng;
        readonly Queue<Order> queue = new Queue<Order>();
        /// <summary>Peças do projeto em curso, pela ordem em que são pedidas.</summary>
        public readonly List<Order> projectParts = new List<Order>();
        int special;
        /// <summary>Pedidos que vêm a seguir, por ordem.</summary>
        public IEnumerable<Order> Upcoming => queue;
        /// <summary>Pedidos já cumpridos, do mais antigo para o mais recente.</summary>
        public readonly List<Order> done = new List<Order>();
        /// <summary>Pedidos feitos há tanto tempo que já não se guardam um a um.</summary>
        public int Older { get; private set; }
        /// <summary>Os pedidos fixos, pelo nome.</summary>
        readonly Dictionary<string, Order> known = new Dictionary<string, Order>();
        public Order Current { get; private set; }
        /// <summary>Encomenda simples: faz-se só com a lâmina, traz o material e repete-se enquanto se quiser. Serve para sair da dívida.</summary>
        public readonly Order simple;
        public const string SimpleTitle = "Encomenda simples";
        public event Action Changed;

        public OrderBook(int seed) 
        {
            rng = new System.Random(seed);
            Fill();
            // A mais difícil dos pedidos fixos: num jogo novo é a última.
            queue.Enqueue(ShapesTower.Make());
            foreach (var o in queue) known[o.title] = o;
            // Fora da fila: só existe a pedido, e nunca num jogo normal.
            if (Lantern.On) known[Lantern.Title] = Lantern.Make();
            simple = Make(SimpleTitle, "Corta o cubo a meio, na horizontal. Só precisa de uma lâmina e o material está incluído. Repete-se até voltares aos outros pedidos.", RawForm.Cubo, Balance.SimpleQuantity, Balance.SimplePrice, Blade(0, 0, 0.5f));
            Next();
        }

        /// <summary>Todos os pedidos fixos, pela ordem em que aparecem num jogo novo.</summary>
        public IEnumerable<Order> Known => known.Values;

        /// <summary>Um pedido fixo pelo nome, ou null.</summary>
        public Order Find(string title) => title == SimpleTitle ? simple : known.TryGetValue(title, out var o) ? o : null;

        /// <summary>Pedidos cumpridos que a saída continua a aceitar, do mais recente para o mais antigo. Das peças especiais, só as que se guardam.</summary>
        public List<Order> Past()
        {
            var all = new List<Order>();
            int specials = 0;
            for (int i = done.Count - 1; i >= 0; i--) if (done[i].special == 0 || ++specials <= KeepSpecial) all.Add(done[i]);
            return all;
        }

        PartShape asked;
        Order answer;
        int askedAt = -1;
        /// <summary>O pedido já cumprido a que esta peça serve, ou null. Servindo a vários, o que paga mais.</summary>
        public Order PastFor(PartShape s)
        {
            // Uma linha manda muitas peças iguais seguidas: só se compara a primeira.
            if (ReferenceEquals(s, asked) && askedAt == done.Count) return answer;
            (asked, askedAt, answer) = (s, done.Count, null);
            foreach (var o in Past())
            {
                if (answer != null && o.price <= answer.price) continue;
                // Com volumes muito diferentes nunca são parecidas. Poupa a comparação, que é demorada.
                if (Mathf.Min(s.volume, o.target.volume) < 0.85f * Mathf.Max(s.volume, o.target.volume)) continue;
                if (o.Accepts(s)) answer = o;
            }
            return answer;
        }

        /// <summary>O pedido a que esta peça é igual, ou a peça de um pedido, ou null. Vê o atual, os que vêm a seguir e os já feitos.</summary>
        public string NameFor(PartShape s)
        {
            // Com volumes muito diferentes nunca são parecidas. Poupa a comparação, que é demorada.
            bool Near(PartShape t) => t != null && Mathf.Min(s.volume, t.volume) >= 0.85f * Mathf.Max(s.volume, t.volume);
            var all = new List<Order> { Current };
            all.AddRange(projectParts);
            all.AddRange(queue);
            all.AddRange(Past());
            all.Add(simple);
            foreach (var o in all) if (o != null && Near(o.target) && o.Accepts(s)) return o.title;
            foreach (var o in all)
            {
                if (o?.parts != null) for (int i = 0; i < o.parts.Length; i++) if (Near(o.parts[i]) && o.PartOk(i, s)) return $"{o.partNames[i]}, de {o.title}";
                if (o?.stages != null) for (int i = 0; i < o.stages.Length; i++) if (Near(o.stages[i]) && Order.SameMaterials(s, o.stages[i]) && s.Similarity(o.stages[i]) >= Order.MinSimilarity) return $"{o.stageNames[i]}, de {o.title}";
            }
            return null;
        }

        /// <summary>Uma peça que se pode mandar aceitar no controlo: o objeto de um pedido, ou uma das peças e montagens dele.</summary>
        public sealed class Model
        {
            public string name;
            public Order order;
            /// <summary>A peça ou a montagem do pedido, ou -1.</summary>
            public int part = -1, stage = -1;
            public PartShape Shape => part >= 0 ? order.parts[part] : stage >= 0 ? order.stages[stage] : order.target;
            public bool Ok(PartShape s)
            {
                var t = Shape;
                // Com volumes muito diferentes nunca são parecidas. Poupa a comparação, que é demorada.
                if (Mathf.Min(s.volume, t.volume) < 0.85f * Mathf.Max(s.volume, t.volume)) return false;
                return part >= 0 ? order.PartOk(part, s) : stage >= 0 ? Order.SameMaterials(s, t) && Order.SameColours(s, t) && s.Similarity(t) >= Order.MinSimilarity : order.Accepts(s);
            }

            /// <summary>O que falta a esta peça para ser igual, dito numa frase.</summary>
            public string Wrong(PartShape s)
            {
                var t = Shape;
                if (Bending.Cracked(s)) return "A chapa rachou ao dobrar";
                if (s.substance == Substance.Areia) return "A areia tem de passar primeiro no forno";
                if (!Order.SameMaterials(s, t)) return s.bodies.Count < t.bodies.Count ? $"Falta juntar as peças de «{name}»" : $"Material errado: «{name}» é de {t.substance.ToString().ToLower()}";
                if (s.bodies.Count < t.bodies.Count) return $"Falta juntar as peças de «{name}»";
                float like = s.Similarity(t);
                if (like < Order.MinSimilarity) return $"Forma errada: {Mathf.FloorToInt(like * 100)}% igual a «{name}», e são precisos {Mathf.CeilToInt(Order.MinSimilarity * 100)}%";
                return order.paint >= 0 && part < 0 && stage < 0 ? $"Falta a cor {FaceTag.PaintNames[order.paint].ToLower()}" : $"As cores não são as de «{name}»";
            }
        }

        /// <summary>Todas as peças que se podem escolher no controlo: as do pedido de agora primeiro, e depois as dos já feitos.</summary>
        public List<Model> Models()
        {
            var all = new List<Model>();
            var names = new HashSet<string>();
            void Add(Model m) { if (m.Shape != null && names.Add(m.name)) all.Add(m); }
            var orders = new List<Order> { Current };
            orders.AddRange(projectParts);
            orders.AddRange(Past());
            orders.Add(simple);
            foreach (var o in orders)
            {
                if (o == null) continue;
                Add(new Model { name = o.title, order = o });
                if (o.parts != null) for (int i = 0; i < o.parts.Length; i++) Add(new Model { name = $"{o.partNames[i]}, de {o.title}", order = o, part = i });
                if (o.stages != null) for (int i = 0; i < o.stages.Length; i++) Add(new Model { name = $"{o.stageNames[i]}, de {o.title}", order = o, stage = i });
            }
            return all;
        }

        /// <summary>O lampião, ou a torre de formas, passa à frente dos outros pedidos, se ainda não foi feito.</summary>
        public void BringLantern()
        {
            if (known.TryGetValue(Lantern.Title, out var o) && !done.Contains(o)) Bring(Lantern.Title);
            if (ShapesTower.On && !done.Contains(known[ShapesTower.Title])) Bring(ShapesTower.Title);
        }

        /// <summary>Só para os ensaios: este pedido fixo passa a ser o atual, por cumprir.</summary>
        internal void Bring(string title)
        {
            var o = known[title];
            if (Current == o) return;
            var rest = queue.ToArray();
            queue.Clear();
            if (Current != simple) queue.Enqueue(Current);
            foreach (var r in rest) if (r != o) queue.Enqueue(r);
            done.Remove(o);
            o.delivered = 0;
            Current = o;
            Changed?.Invoke();
        }

        public bool ProjectReady => projectParts.TrueForAll(o => o.delivered >= o.quantity);

        public void Deliver()
        {
            Current.delivered++;
            if (Current.delivered < Current.quantity) { Changed?.Invoke(); return; }
            if (Current == simple) { simple.delivered = 0; Changed?.Invoke(); return; }
            done.Add(Current);
            Next();
        }

        /// <summary>Passa a fazer a encomenda simples. O pedido que estava a meio fica à espera, como estava.</summary>
        public void TakeSimple()
        {
            if (Current == simple) return;
            var rest = queue.ToArray();
            queue.Clear();
            queue.Enqueue(Current);
            foreach (var o in rest) queue.Enqueue(o);
            Current = simple;
            Changed?.Invoke();
        }

        /// <summary>Uma peça de projeto saltada volta mais tarde: o objeto final precisa dela. A torre de formas também.</summary>
        public void Skip()
        {
            if (Current.project != null || Current.title == ShapesTower.Title) queue.Enqueue(Current);
            Next();
        }

        void Next()
        {
            Current = queue.Count > 0 ? queue.Dequeue() : Random();
            Changed?.Invoke();
        }

        // ---------- Guardar e repor ----------

        /// <summary>Peças especiais já feitas que ficam na lista entre sessões.</summary>
        const int KeepSpecial = 20;

        static FactoryData.OrderData Pack(Order o) => new FactoryData.OrderData
        {
            title = o.title, delivered = o.delivered, special = o.special, quantity = o.quantity, price = o.worth,
            form = (int)o.raw.form, substance = (int)o.raw.substance, steps = o.special > 0 ? o.steps : null
        };

        public void Save(FactoryData d)
        {
            d.order = Pack(Current);
            foreach (var o in queue) d.orders.Add(Pack(o));
            int drop = Mathf.Max(0, done.FindAll(o => o.special > 0).Count - KeepSpecial);
            d.olderDone = Older + drop;
            foreach (var o in done)
                if (o.special > 0 && drop > 0) drop--; else d.done.Add(Pack(o));
            d.known.AddRange(known.Keys);
            d.special = special;
        }

        public void Load(FactoryData d)
        {
            Order Unpack(FactoryData.OrderData p)
            {
                if (p == null || string.IsNullOrEmpty(p.title)) return null;
                Order o;
                if (p.title == SimpleTitle) o = simple;
                else if (p.special > 0) o = Special(p.special, new RawKind((RawForm)p.form, (Substance)p.substance), p.steps, p.quantity, p.price);
                else if (!known.TryGetValue(p.title, out o)) return null;
                o.delivered = Mathf.Clamp(p.delivered, 0, o.quantity);
                return o;
            }
            // Primeiro lê tudo. Se alguma coisa falhar, a fila fica como numa fábrica nova.
            var now = Unpack(d.order);
            var next = d.orders.ConvertAll(Unpack);
            var old = d.done.ConvertAll(Unpack);
            foreach (var o in known) if (!d.known.Contains(o.Key)) next.Add(o.Value);
            queue.Clear();
            done.Clear();
            foreach (var o in next) if (o != null) queue.Enqueue(o);
            foreach (var o in old) if (o != null) done.Add(o);
            special = d.special;
            Older = d.olderDone;
            Current = now;
            if (now == null || now.delivered >= now.quantity) Next(); else Changed?.Invoke();
            // Num jogo de antes de haver a torre, ela aparece logo, uma só vez. O pedido que estava a meio fica a seguir.
            if (!d.known.Contains(ShapesTower.Title)) Bring(ShapesTower.Title);
        }

        void Fill()
        {
            // Os cinco primeiros são de madeira e fazem-se com uma só operação.
            queue.Enqueue(Make("Meio bloco", "Corta o cubo a meio, na horizontal.", RawForm.Cubo, 6, 30, Blade(0, 0, 0.5f)));
            queue.Enqueue(Make("Rampa", "Corta o cubo na diagonal, a 45°.", RawForm.Cubo, 6, 45, Blade(45, 0, 0.5f)));
            queue.Enqueue(Make("Disco", "Escolhe Cilindro de madeira e corta-o na horizontal, a 20 cm de altura.", RawForm.Cilindro, 6, 35, Blade(0, 0, 0.2f)));
            queue.Enqueue(Make("Bloco furado", "Um furo de cima a baixo, mesmo ao centro.", RawForm.Cubo, 6, 45, Hole(0, 0, 0.4f)));
            queue.Enqueue(Make("Bola", "Um cubo no Torno, em Esfera.", RawForm.Cubo, 6, 50, Turn(TurnProfile.Esfera)));
            queue.Enqueue(Make("Vidro de janela", "Escolhe Areia e põe o Forno de placas na linha: Bloco com 100 de largura, 10 de altura e 100 de fundo.", RawKind.Sand, 6, 60,
                Mold(TurnProfile.Bloco, 1, 0.1f, 1)));
            queue.Enqueue(Make("Cunha de ferro", "Corta um cubo de ferro na diagonal, a 45°. O ferro demora mais a cortar.", Iron(RawForm.Cubo), 6, 70, Blade(45, 0, 0.5f)));
            Rocket();
            queue.Enqueue(Join("Foguetão: corpo e nariz", "Faz os dois em ramos separados e junta-os numa máquina de juntar peças: o corpo é a peça 1, o nariz fica por cima.",
                RocketCount, 260, new ToolStep { type = ToolType.Junta }, projectParts[0], projectParts[3]));
            queue.Enqueue(Make("Copo", "No Forno: Cilindro oco, com 50 de diâmetro e 70 de altura.", RawKind.Sand, 6, 90, Mold(TurnProfile.Cilindro, 0.5f, 0.7f, 0.5f, true)));
            queue.Enqueue(Make("Rampa furada", "Primeiro a rampa, depois um furo na vertical.", RawForm.Cubo, 8, 80,
                Blade(45, 0, 0.5f), Hole(0, 0, 0.3f)));
            queue.Enqueue(Make("Anilha de ferro", "Corta um cilindro de ferro a 20 cm de altura. Depois um furo ao centro com 40 cm.", Iron(RawForm.Cilindro), 8, 110,
                Blade(0, 0, 0.2f), Hole(0, 0, 0.4f)));
            queue.Enqueue(Join("Cruz de ferro", "Duas Barras de ferro, sem cortar nada. A de cima roda 90° e prende-se com solda.", 4, 220,
                new ToolStep { type = ToolType.Junta, turn = 90, fixing = Fixing.Solda },
                Make("Barra de baixo", "", Iron(RawForm.Barra), 1, 0), Make("Barra de cima", "", Iron(RawForm.Barra), 1, 0)));
            queue.Enqueue(Make("Bola vermelha", "Um cubo no Torno, em Esfera.", RawForm.Cubo, 6, 70, Turn(TurnProfile.Esfera), Paint(0)));
            queue.Enqueue(Make("Peão de xadrez", "Um Varão no Torno, em Desenho. Segue a linha tracejada.", RawForm.Varão, 6, 100,
                new ToolStep { type = ToolType.Torno, profile = TurnProfile.Desenho, radii = new[] { 1, 0.9f, 0.5f, 0.4f, 0.35f, 0.35f, 0.75f, 0.7f, 0 } }));
            queue.Enqueue(Join("Roda com eixo", "Roda: Cilindro a 20 cm de altura, com um furo de 40 cm. Eixo: Cilindro no Torno, em Cilindro, com 38 cm de diâmetro. Junta com Encaixe: o braço desce o eixo até parar.", 4, 240,
                new ToolStep { type = ToolType.Junta, fixing = Fixing.Encaixe },
                Make("Roda", "", RawForm.Cilindro, 1, 0, Blade(0, 0, 0.2f), Hole(0, 0, 0.4f)),
                Make("Eixo", "", RawForm.Cilindro, 1, 0, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = 0.38f })));
            queue.Enqueue(Make("Telhado azul", "Uma lâmina inclinada, Rodar 180° e a mesma lâmina fazem o bico. Pinta no fim.", RawForm.Cubo, 8, 120,
                Blade(45, 0, 0.75f, 0.75f), Blade(45, 180, 0.75f, 0.25f), Paint(1)));
            queue.Enqueue(Make("Jarra", "No Forno: Desenho oco, com 70 de diâmetro e 100 de altura. Segue a linha tracejada.", RawKind.Sand, 6, 140, new ToolStep {
                type = ToolType.Molde, profile = TurnProfile.Desenho, hollow = true, size = new Vector3(0.7f, 1, 0.7f), radii = new[] { 0.6f, 0.85f, 1, 0.95f, 0.75f, 0.5f, 0.4f, 0.45f, 0.6f } }));
            queue.Enqueue(Make("Cruz de furos", "Três furos, um por cada eixo.", RawForm.Cubo, 8, 130,
                Hole(0, 0, 0.4f), Hole(90, 0, 0.4f), Hole(90, 90, 0.4f)));
        }

        // ---------- Projetos ----------

        public const int RocketCount = 2;

        /// <summary>
        /// Peças do foguetão, da mais fácil para a mais difícil. Os passos estão em partes da peça de onde se parte,
        /// e dão centímetros certos para se acertarem à mão na Oficina.
        /// </summary>
        void Rocket()
        {
            Part("Corpo", 1, 60, "Varão a 96 cm de altura.", RawForm.Varão, Blade(0, 0, 0.8f), Paint(4));
            Part("Aleta", 4, 70, "Cubo: fundo a 90 cm, altura a 50, lado a 40. Depois diagonal, com a altura a 32,5.", RawForm.Cubo,
                Cut(90, 90, 0.5f, 0.5f, 0.9f), Blade(0, 0, 0.5f), Cut(90, 0, 0.4f, 0.5f, 0.5f), Blade(45, 0, 0.65f), Paint(0));
            Part("Escotilha", 1, 70, "Barra: lado a 20 cm, altura a 20, fundo a 108. Furo de frente com 10 cm.", RawForm.Barra,
                Cut(90, 0, 0.4f, 0.5f, 0.5f), Blade(0, 0, 0.4f), Cut(90, 90, 0.5f, 0.5f, 0.9f), Hole(90, 90, 0.1f), Paint(1));
            Part("Nariz", 1, 90, "Varão a 42 cm de altura. Depois o Torno, em Cone.", RawForm.Varão,
                Blade(0, 0, 0.35f), Turn(TurnProfile.Cone), Paint(0));
        }

        void Part(string name, int perObject, int price, string hint, RawForm raw, params ToolStep[] steps)
        {
            var o = Make("Foguetão: " + name.ToLower(), hint, raw, perObject * RocketCount, price, steps);
            o.project = "Foguetão";
            o.part = name;
            o.perObject = perObject;
            o.partIndex = projectParts.Count;
            projectParts.Add(o);
            queue.Enqueue(o);
        }

        static RawKind Iron(RawForm f) => new RawKind(f, Substance.Ferro);
        static ToolStep Mold(TurnProfile p, float w, float h, float d, bool hollow = false) =>
            new ToolStep { type = ToolType.Molde, profile = p, size = new Vector3(w, h, d), hollow = hollow };
        static ToolStep Cut(float tilt, float yaw, float x, float y, float z) =>
            new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = new Vector3(x, y, z) };
        static ToolStep Blade(float tilt, float yaw, float y, float x = 0.5f) =>
            new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = new Vector3(x, y, 0.5f) };
        static ToolStep Hole(float tilt, float yaw, float d, float x = 0.5f, float z = 0.5f) =>
            new ToolStep { type = ToolType.Broca, tilt = tilt, yaw = yaw, diameter = d, pos = new Vector3(x, 0.5f, z) };
        static ToolStep Turn(TurnProfile p) => new ToolStep { type = ToolType.Torno, profile = p };
        static ToolStep Paint(int c) => new ToolStep { type = ToolType.Tinta, color = c };

        static Order Make(string title, string hint, RawKind raw, int quantity, int price, params ToolStep[] steps)
        {
            var s = PartShape.Raw(raw);
            int paint = -1;
            foreach (var st in steps)
            {
                s = Processor.Apply(s, st).main;
                if (st.type == ToolType.Tinta) paint = st.color;
            }
            return new Order { title = title, hint = hint, raw = raw, target = s, paint = paint, quantity = quantity, price = price, tools = steps };
        }

        /// <summary>Encomenda de duas peças já juntas.</summary>
        static Order Join(string title, string hint, int quantity, int price, ToolStep join, Order a, Order b) => new Order
        {
            title = title, hint = hint, raw = a.raw, quantity = quantity, price = price, join = join,
            parts = new[] { a.target, b.target }, partRaws = new[] { a.raw, b.raw }, partNames = new[] { a.part ?? a.title, b.part ?? b.title }, partHints = new[] { a.hint, b.hint }, partTools = new[] { a.tools, b.tools },
            target = Joint.Make(a.target, b.target, join).main
        };

        static Order Special(int number, RawKind raw, List<ToolStep> steps, int quantity, int price)
        {
            var o = Make("Peça especial n.º " + number, "Parte de: " + raw + ". " + steps.Count + " passos chegam.", raw, quantity, price, steps.ToArray());
            o.special = number;
            o.steps = steps;
            return o;
        }

        Order Random()
        {
            RawForm[] raws = { RawForm.Cubo, RawForm.Cilindro, RawForm.Barra };
            for (int attempt = 0; ; attempt++)
            {
                var raw = new RawKind(raws[rng.Next(raws.Length)], rng.Next(3) == 0 ? Substance.Ferro : Substance.Madeira);
                var steps = new List<ToolStep>();
                int n = 2 + rng.Next(Mathf.Min(3, 1 + special / 4));
                for (int i = 0; i < n; i++)
                {
                    if (rng.Next(2) == 0)
                        steps.Add(Blade(new[] { 0, 30, 45, 90 }[rng.Next(4)], rng.Next(4) * 90, 0.4f + 0.1f * rng.Next(4), 0.4f + 0.1f * rng.Next(3)));
                    else
                        steps.Add(Hole(rng.Next(2) * 90, rng.Next(2) * 90, 0.25f + 0.05f * rng.Next(4), 0.3f + 0.1f * rng.Next(5), 0.3f + 0.1f * rng.Next(5)));
                }
                if (rng.Next(2) == 0) steps.Add(Paint(rng.Next(FaceTag.PaintNames.Length)));
                var o = Special(++special, raw, steps, 8 + rng.Next(5), (40 + 40 * steps.Count) * (raw.substance == Substance.Ferro ? 3 : 2) / 2);
                if ((o.target.volume > 0.12f && o.target.Similarity(PartShape.Raw(raw)) < 0.9f) || attempt > 40) return o;
            }
        }
    }
}
