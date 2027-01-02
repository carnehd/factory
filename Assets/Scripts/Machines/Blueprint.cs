using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory
{
    // Guardado como número nos desenhos do jogador: ferramentas novas entram sempre no fim.
    public enum ToolType { Lamina, Broca, Prensa, Rotador, Tinta, Torno, Molde, Junta, Fresa, Lixa, Polir, Dobrar, Rebarbar, Enrolar }
    /// <summary>Rasgo segue a linha, caixa escava tudo lá dentro, recorte corta à volta e solta o pedaço. Marca só risca a superfície. Saliência escava tudo lá fora e deixa a forma de pé.
    /// Guardado como número: os novos entram no fim.</summary>
    public enum MillMode { Rasgo, Caixa, Recorte, Marca, Saliencia }
    public enum MillPath { Reta, Retangulo, Circulo, Contorno, Desenho }
    /// <summary>Silhueta da ponta da fresa: fundo direito, meia bola, em V, ou a que deixa as arestas redondas.</summary>
    public enum MillTip { Direita, Bola, Bico, Curva }
    /// <summary>Um braço robô com ferramentas, um forno, uma montagem, que junta duas peças, a cabine de pintura, ou uma das duas máquinas de vidro. Guardado como número: as novas entram no fim.</summary>
    public enum MachineKind { Braço, Forno, Montagem, Pintura, Jato, Diamante, Plastico }
    public enum Fixing { Cola, Pregos, Solda, Encaixe, Rebites, Parafusos }
    /// <summary>Lado da peça 1 onde a peça 2 encosta. Aos lados estão o braço e a parede da máquina.</summary>
    public enum JointFace { Topo, Frente, Trás }
    public enum TurnProfile { Cone, Esfera, Cilindro, Desenho, Bloco }
    public enum Offcut { Lixo, Saida1, Saida2 }

    /// <summary>Um passo da máquina: uma ferramenta, com posição e ângulo livres.</summary>
    [Serializable]
    public sealed class ToolStep
    {
        public ToolType type;
        /// <summary>A peça em que este passo foi medido, em unidades (1 = 100 cm). Tudo o que está em partes da peça conta-se por esta, e não pela que chega: ver Measures.</summary>
        public Vector3 made;
        /// <summary>Fresa: metade da largura da face nessa peça, em cada volta.</summary>
        public List<Vector2> span = new List<Vector2>();
        /// <summary>Posição na peça em que foi medido, de 0 a 1 em cada eixo.</summary>
        public Vector3 pos = Vector3.one * 0.5f;
        /// <summary>0 = horizontal / de cima; 90 = vertical / de lado.</summary>
        public float tilt;
        public float yaw;
        public float diameter = 0.4f;
        /// <summary>Broca: a serra de copo em vez da espiral. Só decide na largura em que servem as duas; nas outras manda a largura: ver Cup.</summary>
        public bool cup;
        /// <summary>Broca de diamante: corta só a volta, de lado a lado, e o miolo sai inteiro.</summary>
        public bool ring;
        /// <summary>Profundidade do furo, altura final da prensa ou grossura do torno, de 0 a 1.</summary>
        public float amount = 1;
        public int axis = 1;
        public float angle = 90;
        public int color;
        /// <summary>0 = todas as faces, 1 = topo, 2 = lados.</summary>
        public int faces;
        public Offcut offcut;
        public TurnProfile profile;
        /// <summary>Largura do topo do cone em relação à base: 0 acaba em bico.</summary>
        public float tip;
        /// <summary>Perfil desenhado: raios de 0 a 1, da base para o topo, a distâncias iguais.</summary>
        public float[] radii;
        /// <summary>Liga os pontos do perfil com linhas retas em vez de uma curva.</summary>
        public bool straight;
        /// <summary>Molde do forno: largura, altura e fundo do vidro, de 0 a 1.</summary>
        public Vector3 size = Vector3.one * 0.8f;
        /// <summary>Vidro só com paredes, aberto em cima se o topo for largo.</summary>
        public bool hollow;
        /// <summary>Molde: o forno de passar. A areia entra por trás e a peça sai pela frente, por isso encostam-se uns aos outros. Ver RealKiln.</summary>
        public bool through;
        /// <summary>Forno de plástico: quantas peças faz de cada vez, a grossura da parede em unidades (0 é a do vidro) e, num bloco, os cantos redondos.</summary>
        public int count;
        public float wall;
        public bool soft;

        // Montagem: o movimento que leva a peça 2 até à peça 1, sejam quais forem. As medidas são em unidades (1 = 100 cm).
        public JointFace face;
        public Fixing fixing;
        /// <summary>Com que garra o braço pega na peça 2. As máquinas de antes de se poder escolher têm dedos.</summary>
        public Claw claw;
        /// <summary>Desvio da peça 2 ao longo da face. Por cima é para o lado e para o fundo; nos outros lados é para o lado e em altura.</summary>
        public float shiftA, shiftB;
        /// <summary>Montagem: quanto a peça 2 pode entrar pela peça 1 dentro (0 avança até parar). Fresa: profundidade, em unidades.</summary>
        public float depth;
        /// <summary>Rotação da peça 2 à volta da vertical, em graus.</summary>
        public float turn;

        // Fresa: a largura da ponta é diameter, o tamanho do caminho é size.x e size.z (parte da face) e turn roda-o na face.
        public MillMode mill;
        /// <summary>Só grava: um desenho à superfície, com a ponta de diamante ou com o laser.</summary>
        public bool Marks => type == ToolType.Fresa && mill == MillMode.Marca;
        /// <summary>Deixa a forma de pé e escava à volta: ver MillBoss.</summary>
        public bool Stands => type == ToolType.Fresa && mill == MillMode.Saliencia;
        /// <summary>Faz-se sempre com a ponta direita.</summary>
        public bool Square => mill is MillMode.Recorte or MillMode.Saliencia;
        /// <summary>A ponta segue as linhas, estejam fechadas ou não.</summary>
        public bool Loose => mill is MillMode.Rasgo or MillMode.Marca;
        /// <summary>Anda pelas faces a alisar: a lixa, ou o que pule.</summary>
        public bool Rubs => type is ToolType.Lixa or ToolType.Polir;
        public MillPath path;
        public MillTip form;
        /// <summary>Caminho desenhado: ver MillDrawing. curved liga os pontos com uma curva.</summary>
        public List<Vector3> pts = new List<Vector3>();
        public bool curved;
        /// <summary>Feito ou mexido no ecrã de desenho: uma caixa ou um recorte só cortam as linhas que o jogador fechou. Ver MillDrawing.Shut.</summary>
        public bool shut;
        /// <summary>O mesmo corte repetido à volta da peça, de 1 a 24 vezes.</summary>
        public int repeat = 1;
        /// <summary>No recorte, fica a peça de fora e o pedaço do meio sai.</summary>
        public bool keepOut;

        public const int ProfilePoints = 9;
        /// <summary>Abaixo disto o meio da peça partia-se. Só as pontas podem acabar em bico.</summary>
        public const float MinRadius = 0.1f;
        static readonly float[] vase = { 0.6f, 0.85f, 1, 0.9f, 0.65f, 0.45f, 0.4f, 0.5f, 0.65f };

        public float[] Radii
        {
            get
            {
                if (radii == null || radii.Length != ProfilePoints) radii = (float[])vase.Clone();
                return radii;
            }
        }

        /// <summary>Raio do perfil desenhado a uma altura de 0 a 1. A curva nunca passa para lá dos pontos.</summary>
        public float RadiusAt(float u)
        {
            float R(int i) => Mathf.Clamp(Radii[i], i == 0 || i == ProfilePoints - 1 ? 0 : MinRadius, 1);
            float Slope(int i)
            {
                // Uma ponta que chega a zero fecha redonda, como uma bola. Com linhas retas faz bico.
                if (i == 0) return (R(1) - R(0)) * (R(0) < 0.01f ? 3 : 1);
                if (i == ProfilePoints - 1) return (R(i) - R(i - 1)) * (R(i) < 0.01f ? 3 : 1);
                float p = R(i) - R(i - 1), q = R(i + 1) - R(i);
                return p * q <= 0 ? 0 : 2 * p * q / (p + q);
            }
            float x = Mathf.Clamp01(u) * (ProfilePoints - 1);
            int k = Mathf.Min((int)x, ProfilePoints - 2);
            float t = x - k, a = R(k), b = R(k + 1);
            if (straight) return Mathf.Lerp(a, b, t);
            float t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * a + (t3 - 2 * t2 + t) * Slope(k) + (3 * t2 - 2 * t3) * b + (t3 - t2) * Slope(k + 1);
        }

        public ToolStep Clone()
        {
            var c = (ToolStep)MemberwiseClone();
            c.radii = (float[])radii?.Clone();
            c.pts = new List<Vector3>(pts);
            c.span = new List<Vector2>(span);
            return c;
        }

        /// <summary>Larguras da broca, em centímetros: a espiral vai da menor à do meio, a serra de copo da do meio à maior.</summary>
        public const int DrillLeast = 2, DrillSplit = 10, DrillMost = 40;
        /// <summary>Broca: comprimento da espiral ou fundo do copo, em unidades. Não fura mais do que isto. A 0 é o que o furo precisar.</summary>
        public float length;
        /// <summary>Comprimentos que se podem escolher, em centímetros.</summary>
        public const int DrillShort = 10, DrillLong = 150;
        /// <summary>Fura com a serra de copo. Sai da largura, por isso as máquinas de antes de haver escolha ficam logo com a ferramenta certa.</summary>
        public bool Cup => type == ToolType.Broca && (Mathf.Abs(diameter * 100 - DrillSplit) < 0.05f ? cup : diameter * 100 > DrillSplit);
        /// <summary>Troca de ferramenta. A largura vai para a mais próxima que ela faz.</summary>
        public void UseCup(bool on)
        {
            cup = on;
            diameter = on ? Mathf.Max(diameter, DrillSplit / 100f) : Mathf.Min(diameter, DrillSplit / 100f);
        }

        /// <summary>O passo pode soltar um pedaço inteiro, que sai por uma das saídas ou vai para o lixo.</summary>
        public bool HasOffcut => type == ToolType.Lamina || type == ToolType.Fresa && mill == MillMode.Recorte || type == ToolType.Broca && ring;

        /// <summary>A fresa repete o corte à volta da peça, ou trabalha num lado onde o braço não chega: precisa da mesa rotativa.</summary>
        public bool Turns => type == ToolType.Fresa && mill != MillMode.Recorte && (repeat > 1 || Far);

        /// <summary>O lado de trás e o contrário ao do braço. A mesa dá meia volta à peça, e o braço trabalha do lado dele.</summary>
        public bool Far => type == ToolType.Fresa && mill != MillMode.Recorte && (Direction.x > 0.5f || Direction.z > 0.5f);

        /// <summary>Direção da ferramenta: normal do corte, ou de onde vem a broca.</summary>
        public Vector3 Direction => Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, -tilt) * Vector3.up;

        public string Key() => FormattableString.Invariant(
            $"{(int)type}|{pos.x:F5},{pos.y:F5},{pos.z:F5}|{tilt:F1}|{yaw:F1}|{diameter:F3}|{amount:F5}|{axis}|{angle:F1}|{color}|{faces}|{(int)profile}|{tip:F4}")
            + (made.x > 0 ? FormattableString.Invariant($"|m{made.x:F4},{made.y:F4},{made.z:F4}") + string.Join(";", span.ConvertAll(h => FormattableString.Invariant($"{h.x:F4},{h.y:F4}"))) : "")
            + (type == ToolType.Broca && length > 0 ? FormattableString.Invariant($"|{length:F3}") : "")
            + (type == ToolType.Enrolar ? FormattableString.Invariant($"|{length:F4},{count}") : "")
            + (type == ToolType.Broca && ring ? "|miolo" : "")
            + (type == ToolType.Fresa ? FormattableString.Invariant($"|{(int)mill}|{(int)path}|{(int)form}|{size.x:F5},{size.z:F5}|{turn:F1}|{repeat}|{depth:F3}|{keepOut}") : "")
            + (type == ToolType.Fresa && path == MillPath.Desenho ? (curved ? "|c" : "|r") + (shut ? "s" : "") + string.Join(";", pts.ConvertAll(p => FormattableString.Invariant($"{p.x:F4},{p.y:F4},{p.z:F0}"))) : "")
            + (type == ToolType.Dobrar ? FormattableString.Invariant($"|{depth:F4}") : "")
            + (type == ToolType.Junta ? FormattableString.Invariant($"|{(int)face}|{(int)fixing}|{shiftA:F3},{shiftB:F3},{depth:F3}|{turn:F1}") + (claw != Claw.Dedos ? "|g" + (int)claw : "") : "")
            + (type == ToolType.Molde ? FormattableString.Invariant($"|{size.x:F3},{size.y:F3},{size.z:F3}|{hollow}") + (through ? "|passar" : "") + (count > 0 ? FormattableString.Invariant($"|x{count},{wall:F3}{(soft ? "r" : "")}") : "") : "")
            + ((type is ToolType.Torno or ToolType.Molde) && profile == TurnProfile.Desenho ? (straight ? "|r" : "|c") + string.Join(",", Array.ConvertAll(Radii, r => Mathf.RoundToInt(r * 1000))) : "");
    }

    [Serializable]
    public sealed class MachineBlueprint
    {
        /// <summary>Em glass, quer dizer que o vidro não veio de um forno: é a chapa que se compra.</summary>
        public const string Bought = "chapa";
        public string id = Guid.NewGuid().ToString("N");
        public string name = "Máquina nova";
        public int color;
        public List<ToolStep> steps = new List<ToolStep>();
        /// <summary>Montagem: as duas peças com que se desenhou, e que dizem os materiais que ela aceita. Vazio nas máquinas de antes de se poderem escolher: essas juntam qualquer par que encaixe.</summary>
        public List<PairPart> pair = new List<PairPart>();
        /// <summary>A peça com que se desenhou o braço. No vidro, glass é o forno de onde ela vinha.</summary>
        public RawForm rawForm;
        public Substance rawOf;
        public string glass;
        /// <summary>Uma das duas máquinas de vidro. As outras não o dizem: vê-se pelos passos.</summary>
        public MachineKind cell;
        /// <summary>A máquina de onde vinha a peça, quando esta continua o trabalho de outra. Vazio: vem da estante.</summary>
        public string after;
        /// <summary>Qual das peças dela: 0 é a que ela faz, e n a sobra do passo n.</summary>
        public int afterOut;
        /// <summary>Só trabalha vidro já frio. Rodar não lhe toca, e o forno recebe areia.</summary>
        public bool NeedsCold => !IsFurnace && !IsPlastic && steps.Exists(s => s.type != ToolType.Rotador);
        /// <summary>Jato de água: por onde sai o que sobra da chapa, depois de todos os cortes. Nas outras, a peça sai sempre pela primeira saída.</summary>
        public Offcut sheet = Offcut.Saida1;
        /// <summary>Cada passo tira uma peça da chapa, que fica na mesa para o corte seguinte.</summary>
        public bool Nests => cell == MachineKind.Jato;

        /// <summary>Até quantos passos se podem juntar. Uma máquina guardada com mais abre e trabalha na mesma.</summary>
        public const int MaxSteps = 14;

        public MachineBlueprint Clone(bool newId)
        {
            var c = new MachineBlueprint { name = name, color = color, steps = steps.ConvertAll(s => s.Clone()), pair = pair.ConvertAll(p => p.Clone()), rawForm = rawForm, rawOf = rawOf, glass = glass, cell = cell, sheet = sheet, after = after, afterOut = afterOut };
            if (!newId) c.id = id;
            return c;
        }

        /// <summary>O forno e a montagem têm um só passo, que é o que fazem.</summary>
        public MachineKind Kind => IsBooth ? MachineKind.Pintura : IsGlass || IsPlastic ? cell : steps.Count == 0 ? MachineKind.Braço : steps[0].type switch
        {
            ToolType.Molde => MachineKind.Forno, ToolType.Junta => MachineKind.Montagem, _ => MachineKind.Braço
        };

        /// <summary>A cabine de pintura não se desenha na Oficina nem fica com as máquinas do jogador: há uma por cor, sempre a mesma.</summary>
        const string BoothId = "cabine-pintura-";
        public bool IsBooth => id != null && id.StartsWith(BoothId, StringComparison.Ordinal);
        static readonly Dictionary<(int color, int faces), MachineBlueprint> booths = new Dictionary<(int, int), MachineBlueprint>();
        /// <param name="faces">0 tudo, 1 só o topo, 2 só os lados.</param>
        public static MachineBlueprint Booth(int color, int faces = 0)
        {
            var key = (Paints.Exists(color) ? color : 0, Mathf.Clamp(faces, 0, 2));
            if (!booths.TryGetValue(key, out var b))
                booths[key] = b = new MachineBlueprint { id = BoothId + key.Item1 + (key.Item2 > 0 ? "-" + key.Item2 : ""), name = "Cabine de pintura", steps = { new ToolStep { type = ToolType.Tinta, color = key.Item1, faces = key.Item2 } } };
            return b;
        }
        /// <summary>A cabine com esta identidade, ou null se não é de uma cabine.</summary>
        internal static MachineBlueprint BoothOf(string id)
        {
            if (id == null || !id.StartsWith(BoothId, StringComparison.Ordinal)) return null;
            var p = id.Substring(BoothId.Length).Split('-');
            return Booth(int.TryParse(p[0], out int c) ? c : 0, p.Length > 1 && int.TryParse(p[1], out int f) ? f : 0);
        }

        /// <summary>O jato de água ou a broca de diamante: 3 × 3 células, com o seu próprio trabalho. Ver GlassCell.</summary>
        public bool IsGlass => cell is MachineKind.Jato or MachineKind.Diamante;
        /// <summary>Muda a forma de uma peça que vem da estante, de um forno ou de outra máquina, passo a passo.</summary>
        public bool Shapes => Kind is MachineKind.Braço or MachineKind.Jato or MachineKind.Diamante;
        /// <summary>O forno de plástico: 3 células em linha e o depósito de grão atrás. Não tem tapete à entrada. Ver PlasticCell.</summary>
        public bool IsPlastic => cell == MachineKind.Plastico;
        public bool IsFurnace => Kind == MachineKind.Forno;
        /// <summary>O forno de passar: as duas células dele ficam em fila, a da areia atrás da do molde.</summary>
        public bool IsThrough => IsFurnace && steps[0].through;
        /// <summary>Ocupa as mesmas células que a outra, e com as mesmas entradas.</summary>
        /// <summary>Enrola fio de cobre: o rolo ocupa mais uma célula, do lado contrário ao braço, e a empilhadora troca-o.</summary>
        public bool Winds => cell == MachineKind.Braço && steps.Exists(s => s.type == ToolType.Enrolar);
        public bool SameSpace(MachineBlueprint o) => Winds == o.Winds && IsGlass == o.IsGlass && IsPlastic == o.IsPlastic && IsThrough == o.IsThrough;
        public bool IsAssembler => Kind == MachineKind.Montagem;
        // ---------- Os materiais que uma máquina de juntar aceita ----------

        static string Said(Substance m) => m.ToString().ToLower();
        /// <summary>"madeira", ou "madeira com ferro".</summary>
        public static string Pair(Substance a, Substance b) => a == b ? Said(a) : Said(a) + " com " + Said(b);
        /// <summary>O par de materiais, ou null se aceita todos.</summary>
        public string Accepts => IsAssembler && pair.Count == 2 ? Pair(pair[0].material, pair[1].material) : null;
        /// <summary>O mesmo par de materiais. A ordem não conta.</summary>
        public bool SamePair(MachineBlueprint o)
        {
            if (Accepts == null || o.Accepts == null) return Accepts == o.Accepts;
            Substance a = pair[0].material, b = pair[1].material, x = o.pair[0].material, y = o.pair[1].material;
            return a == x && b == y || a == y && b == x;
        }

        /// <summary>Porque é que esta máquina de juntar não aceita uma peça deste material, ou null se aceita.</summary>
        /// <param name="with">O material da peça com que se vai juntar, se já lá está.</param>
        public string Refuses(Substance m, Substance? with)
        {
            if (Accepts == null) return null;
            Substance a = pair[0].material, b = pair[1].material;
            // Uma peça que já lá estava quando se mudou o par acaba-se com outra igual ou com uma das novas: nada fica preso.
            if (with is Substance w && (w == a || w == b))
            {
                var need = w == a ? b : a;
                return m == need ? null : m == a || m == b ? "a máquina precisa agora de uma peça de " + Said(need) : "só aceita " + Accepts;
            }
            return m == a || m == b || m == with ? null : "só aceita " + Accepts;
        }

        /// <summary>Com o rolo de fio ao lado não há segunda saída: as sobras saem com a peça.</summary>
        public bool UsesSecondOutlet => !Winds && Nests && sheet == Offcut.Saida2 || !Winds && steps.Exists(s => s.HasOffcut && s.offcut == Offcut.Saida2);

        public int Cost
        {
            get
            {
                if (IsBooth) return Balance.BoothPrice;
                // A ponta já vem na máquina: mais passos não a encarecem.
                if (IsGlass) return cell == MachineKind.Jato ? Balance.JetPrice : Balance.CorePrice;
                if (IsPlastic) return Balance.PlasticPrice;
                int c = 100;
                foreach (var s in steps) c += Tools.Cost(s);
                return c;
            }
        }

        /// <summary>Segundos por peça, com entrada e saída.</summary>
        /// <param name="input">Só nas máquinas de vidro: a peça que entra, para medir os cortes nela.</param>
        public float CycleTime(Substance m, PartShape input = null)
        {
            if (IsBooth) return Factory.Booth.Cycle;
            if (IsGlass) return GlassCell.Cycle(this, input);
            if (IsPlastic) return steps.Count > 0 ? Plastic.Cycle(steps[0]) : 1;
            float t = 0.7f;
            foreach (var s in steps) t += Tools.Duration(s, m) + (s.HasOffcut && s.offcut != Offcut.Lixo ? 0.3f : 0);
            return t;
        }
    }

    public static class Tools
    {
        /// <summary>Ordem em que aparecem na Oficina.</summary>
        public static readonly ToolType[] All = { ToolType.Lamina, ToolType.Broca, ToolType.Fresa, ToolType.Torno, ToolType.Prensa, ToolType.Rotador, ToolType.Lixa, ToolType.Polir, ToolType.Dobrar, ToolType.Rebarbar, ToolType.Enrolar, ToolType.Tinta };

        public static string Name(ToolType t) => t switch
        {
            ToolType.Torno => "Torno",
            ToolType.Lamina => "Lâmina",
            ToolType.Broca => "Broca",
            ToolType.Fresa => "Fresa",
            ToolType.Prensa => "Prensa",
            ToolType.Rotador => "Rotador",
            ToolType.Molde => "Forno",
            ToolType.Junta => "Montagem",
            ToolType.Lixa => "Lixa",
            ToolType.Polir => "Polir",
            ToolType.Dobrar => "Dobrar",
            ToolType.Rebarbar => "Rebarbar",
            ToolType.Enrolar => "Enrolar",
            _ => "Tinta"
        };

        public static string Summary(ToolType t) => t switch
        {
            ToolType.Torno => "Formas redondas",
            ToolType.Lamina => "Corta em qualquer ângulo",
            ToolType.Broca => "Fura em qualquer sítio",
            ToolType.Fresa => "Abre rasgos, caixas e recortes",
            ToolType.Prensa => "Esmaga a peça",
            ToolType.Rotador => "Roda a peça",
            ToolType.Lixa => "Alisa a madeira",
            ToolType.Dobrar => "Dobra chapas",
            ToolType.Rebarbar => "Tira a rebarba dos cortes em metal",
            ToolType.Enrolar => "Enrola fio de cobre à volta da peça",
            ToolType.Polir => "Dá brilho ao vidro e ao metal",
            _ => "Pinta as faces"
        };

        /// <summary>A ponta de diamante ou o laser, que não têm um tipo de passo só deles.</summary>
        public const int EngraveCost = 90;
        public static int Cost(ToolStep s) => s.Marks ? EngraveCost : Cost(s.type) + (s.type == ToolType.Junta ? Claws.Cost(s.claw) + Cost(s.fixing) : 0);
        /// <summary>O que a rebitadora e a aparafusadora, com o alimentador, somam ao preço da máquina de juntar.</summary>
        public static int Cost(Fixing f) => f == Fixing.Rebites ? 90 : f == Fixing.Parafusos ? 60 : 0;
        public static int Cost(ToolType t) => t switch
        {
            ToolType.Polir => 60, ToolType.Dobrar => 120, ToolType.Rebarbar => 70, ToolType.Enrolar => 100,
            ToolType.Lamina => 60, ToolType.Broca => 50, ToolType.Lixa => 50, ToolType.Prensa => 80, ToolType.Torno => 90, ToolType.Fresa => 110, ToolType.Rotador => 30, ToolType.Molde => 200, ToolType.Junta => 180, _ => 40
        };

        public static float Duration(ToolStep s, Substance m) => s.type == ToolType.Junta ? Assembly.Duration(s.fixing, s.claw)
            // Gravar depende só do comprimento do desenho.
            : s.Marks ? 1 + 0.9f * MillDrawing.Effort(s) * (1 + 0.5f * (s.Turns ? Mathf.Min(s.repeat, 24) - 1 : 0)) + (s.Far ? 0.8f : 0)
            // Cada passagem da fresa demora mais um bocado.
            : s.type == ToolType.Fresa ? (0.7f + 0.35f * Mill.Passes(s) * MillDrawing.Effort(s) * (1 + 0.5f * (s.Turns ? Mathf.Min(s.repeat, 24) - 1 : 0)) + (s.Far ? 0.8f : 0)) * (m == Substance.Ferro ? 1.8f : 1)
            // A lixa anda pelas faces escolhidas, uma a uma.
            : s.type == ToolType.Lixa ? s.faces switch { 1 => 1.6f, 2 => 3, _ => 4 }
            : s.type == ToolType.Dobrar ? 3.6f
            : s.type == ToolType.Rebarbar ? 3.6f
            : s.type == ToolType.Enrolar ? 2.4f + Winding.Turns(s) * 0.06f
            : s.type == ToolType.Polir ? s.faces switch { 1 => 2, 2 => 3.6f, _ => 5 }
            : Duration(s.type, m);

        /// <summary>O ferro é duro: cortar, furar e tornear demora quase o dobro.</summary>
        public static float Duration(ToolType t, Substance m) => t switch
        {
            ToolType.Lamina => 0.8f, ToolType.Broca => 0.9f, ToolType.Prensa => 0.8f, ToolType.Torno => 1.4f, ToolType.Rotador => 0.5f, ToolType.Molde => 2.4f, ToolType.Fresa => 1.05f, _ => 0.6f
        } * (m == Substance.Ferro && (t is ToolType.Lamina or ToolType.Broca or ToolType.Torno or ToolType.Fresa) ? 1.8f : 1);
    }

    /// <summary>Máquinas desenhadas pelo jogador. Ficam guardadas entre sessões.</summary>
    public sealed class BlueprintLibrary
    {
        [Serializable] sealed class Data { public int version; public List<MachineBlueprint> items = new List<MachineBlueprint>(); }

        public readonly List<MachineBlueprint> items = new List<MachineBlueprint>();
        public event Action Changed;
        readonly string path;

        public BlueprintLibrary(string path)
        {
            this.path = path;
            bool emptied = false;
            if (path != null && File.Exists(path))
            {
                try
                {
                    var d = JsonUtility.FromJson<Data>(File.ReadAllText(path));
                    items.AddRange(d.items);
                    // Quem removeu todos os desenhos não os quer de volta ao reabrir.
                    emptied = d.version >= 3 && items.Count == 0;
                    // Quem já jogava antes do vidro recebe também o forno de exemplo.
                    if (d.version < 2 && items.Count > 0) items.Add(GlassPlate());
                    if (d.version < 3 && items.Count > 0) items.Add(GlueOnTop());
                }
                catch (Exception e)
                {
                    // Guarda o ficheiro estragado em vez de o apagar por cima.
                    Debug.LogWarning("Não consegui ler as máquinas guardadas: " + e.Message);
                    File.Copy(path, path + ".estragado", true);
                }
            }
            if (items.Count == 0 && !emptied) items.AddRange(Models());
        }

        /// <summary>A máquina de que esta continua o trabalho, ou null.</summary>
        public MachineBlueprint After(MachineBlueprint b) => b == null || !b.Shapes || string.IsNullOrEmpty(b.after) || b.after == b.id ? null : RealPiece.Find(b.after) ?? items.Find(x => x.id == b.after);
        public MachineBlueprint Find(string id) => MachineBlueprint.BoothOf(id) ?? RealPiece.Find(id) ?? items.Find(b => b.id == id);

        public void Save(MachineBlueprint b)
        {
            int i = items.FindIndex(x => x.id == b.id);
            if (i >= 0) items[i] = b; else items.Add(b);
            Write();
        }

        public void Remove(MachineBlueprint b)
        {
            items.RemoveAll(x => x.id == b.id);
            Write();
        }

        /// <summary>Remove vários de uma vez.</summary>
        public void Remove(ICollection<string> ids)
        {
            if (items.RemoveAll(x => ids.Contains(x.id)) > 0) Write();
        }

        /// <summary>Volta a pôr vários, cada um no lugar onde estava.</summary>
        public void Restore(List<(MachineBlueprint bp, int at)> went)
        {
            foreach (var (b, at) in went) if (!items.Exists(x => x.id == b.id)) items.Insert(Mathf.Clamp(at, 0, items.Count), b);
            Write();
        }

        /// <summary>Volta a pôr na lista um desenho removido, no mesmo lugar.</summary>
        public void Restore(MachineBlueprint b, int at)
        {
            if (items.Exists(x => x.id == b.id)) return;
            items.Insert(Mathf.Clamp(at, 0, items.Count), b);
            Write();
        }

        /// <summary>Passa a centímetros os desenhos de quando as medidas eram percentagens. O ficheiro como estava fica ao lado, uma só vez.</summary>
        public void ToCentimetres(OrderBook orders)
        {
            bool any = false;
            foreach (var b in items) any |= Measures.Fix(b, orders, this);
            if (!any || path == null) return;
            if (File.Exists(path) && !File.Exists(path + ".antes-cm")) File.Copy(path, path + ".antes-cm");
            Write();
        }

        void Write()
        {
            if (path != null) File.WriteAllText(path, JsonUtility.ToJson(new Data { version = 4, items = items }, true));
            Changed?.Invoke();
        }

        /// <summary>Os modelos têm sempre a mesma identidade, para uma fábrica guardada os voltar a encontrar.</summary>
        static IEnumerable<MachineBlueprint> Models()
        {
            yield return new MachineBlueprint
            {
                id = "modelo-corte", name = "Corte ao meio", color = 0,
                steps = { new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida1 } }
            };
            yield return new MachineBlueprint
            {
                id = "modelo-furo", name = "Furo central", color = 1,
                steps = { new ToolStep { type = ToolType.Broca } }
            };
            yield return GlassPlate();
            yield return GlueOnTop();
        }

        static MachineBlueprint GlueOnTop() => new MachineBlueprint
        {
            id = "modelo-cola", name = "Colar por cima", color = 5,
            steps = { new ToolStep { type = ToolType.Junta } }
        };

        static MachineBlueprint GlassPlate() => new MachineBlueprint
        {
            id = "modelo-forno", name = "Forno de placas", color = 4,
            steps = { new ToolStep { type = ToolType.Molde, profile = TurnProfile.Bloco, size = new Vector3(1, 0.1f, 1) } }
        };
    }
}
