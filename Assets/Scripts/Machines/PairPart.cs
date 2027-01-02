using System;
using UnityEngine;

namespace Factory
{
    /// <summary>De onde vem uma das peças que se escolhem na Oficina para desenhar uma montagem.</summary>
    public enum PairFrom { Genérica, Estante, Pedido, Máquina }

    /// <summary>
    /// Uma das duas peças escolhidas na máquina de juntar. Escolher não gasta nada do armazém.
    /// Serve para desenhar e testar, e os materiais das duas são os que a máquina aceita na fábrica.
    /// </summary>
    [Serializable]
    public sealed class PairPart
    {
        public PairFrom from;
        public RawForm form;
        /// <summary>O da peça como fica: numa que sai de um forno é vidro, e não areia.</summary>
        public Substance material;
        /// <summary>Genérica: medidas em unidades (1 = 100 cm). Num cilindro, x é a grossura; num varão, y.</summary>
        public Vector3 size;
        /// <summary>Como está virada: 0 como chega, 1 à volta de Z, 2 à volta de Y, 3 à volta de X.</summary>
        public int turn;
        /// <summary>Pedido: o nome dele e qual das duas peças. Máquina: 0 é a peça que ela faz, e n a sobra do passo n.</summary>
        public string order;
        public int index;
        /// <summary>Máquina: a identidade do desenho de onde a peça sai.</summary>
        public string machine;

        public static readonly RawForm[] Forms = { RawForm.Cubo, RawForm.Cilindro, RawForm.Barra, RawForm.Varão, RawForm.Tábua, RawForm.Chapa };
        public const float Min = 0.02f, Max = 1.2f;

        public static PairPart Generic(RawForm f, Substance m) => new PairPart
        {
            form = f, material = m, size = f switch
            {
                RawForm.Barra => new Vector3(1, 0.4f, 0.4f), RawForm.Varão => new Vector3(1, 0.16f, 0.16f), RawForm.Tábua => new Vector3(1, 0.16f, 0.5f),
                RawForm.Chapa => new Vector3(0.8f, 0.06f, 0.8f), _ => Vector3.one * 0.3f
            }
        };

        public static PairPart Shelf(RawKind k) => new PairPart { from = PairFrom.Estante, form = k.form, material = k.substance };
        /// <summary>Uma das peças que saem de uma máquina já desenhada.</summary>
        public static PairPart From(MachineBlueprint b, PartShape made, int which = 0) => new PairPart { from = PairFrom.Máquina, machine = b.id, material = made.substance, index = which };
        public static PairPart Of(Order o, int i) => new PairPart { from = PairFrom.Pedido, order = o.title, index = i, material = o.parts[i].substance };

        public PairPart Clone() => (PairPart)MemberwiseClone();

        /// <summary>A mesma escolha, seja qual for a posição e as medidas.</summary>
        public bool Same(PairPart p) => from == p.from && form == p.form && material == p.material && index == p.index && (order ?? "") == (p.order ?? "") && (machine ?? "") == (p.machine ?? "");

        public string Key() => FormattableString.Invariant($"{(int)from}|{(int)form}|{(int)material}|{size.x:F3},{size.y:F3},{size.z:F3}|{turn}|{order}|{index}|{machine}");

        /// <summary>A peça como chega, sem a virar. Null se o pedido ou a máquina de onde vinha já não existe.</summary>
        public PartShape Flat(OrderBook orders, BlueprintLibrary library, int deep = 0)
        {
            if (from == PairFrom.Máquina)
            {
                var made = Final(library?.Find(machine), orders, library, deep + 1, index);
                // Se a máquina passou a trabalhar outro material, já não é a peça que se escolheu.
                return made != null && made.substance == material ? made : null;
            }
            if (from == PairFrom.Estante) return PartShape.Raw(new RawKind(form, material));
            if (from == PairFrom.Pedido) return orders?.Find(order)?.parts is PartShape[] parts && index < parts.Length ? parts[index] : null;
            var s = size;
            return new PartShape(form switch
            {
                RawForm.Cilindro => Solid.Cylinder(new V3d(0, -s.y * 0.5, 0), new V3d(0, s.y * 0.5, 0), s.x * 0.5, 32, FaceTag.Raw),
                RawForm.Varão => Solid.Cylinder(new V3d(-s.x * 0.5, 0, 0), new V3d(s.x * 0.5, 0, 0), s.y * 0.5, 32, FaceTag.Raw),
                _ => Solid.Box(s.x, s.y, s.z, FaceTag.Raw)
            }, out _, material);
        }

        // ---------- A peça que sai de uma máquina desenhada ----------

        /// <summary>As duas peças de uma máquina de juntar em que ainda não se escolheu nenhuma: uma tábua e um cubo, de ferro se for para soldar.</summary>
        public static PairPart[] Plain(Fixing f)
        {
            if (f == Fixing.Rebites)
            {
                // Duas chapas finas: a rebitadora não leva mais.
                PairPart one = Generic(RawForm.Chapa, Substance.Alumínio), two = Generic(RawForm.Chapa, Substance.Alumínio);
                (one.size, two.size) = (new Vector3(0.6f, 0.04f, 0.6f), new Vector3(0.6f, 0.04f, 0.3f));
                return new[] { one, two };
            }
            var m = f == Fixing.Solda ? Substance.Ferro : Substance.Madeira;
            return new[] { Generic(RawForm.Tábua, m), Generic(RawForm.Cubo, m) };
        }

        /// <summary>Estes materiais vêm de um molde, e não de uma estante. Só o vidro também se compra em chapa.</summary>
        internal static bool Moulded(Substance m) => m is Substance.Vidro or Substance.Plástico;
        /// <summary>Esta máquina faz peças deste material a partir de areia ou de grão?</summary>
        internal static bool Makes(MachineBlueprint b, Substance m) => b != null && (m == Substance.Plástico ? b.IsPlastic : m == Substance.Vidro && b.IsFurnace);
        /// <summary>A peça que sai do molde desta máquina. Sem ela, ou se for doutro material, a de um molde simples.</summary>
        internal static PartShape Cast(Substance m, MachineBlueprint oven) =>
            Processor.ApplyCached(PartShape.Raw(m == Substance.Plástico ? RawKind.Grain : RawKind.Sand), MouldOf(m, oven)).main;
        internal static ToolStep MouldOf(Substance m, MachineBlueprint oven) => Makes(oven, m) ? oven.steps[0] : m == Substance.Plástico ? plainCup : plainMold;
        static readonly ToolStep plainCup = Plastic.Step();
        static readonly ToolStep plainMold = new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro };
        static readonly System.Collections.Generic.Dictionary<string, PartShape> finals = new System.Collections.Generic.Dictionary<string, PartShape>();

        /// <summary>Quantas máquinas seguidas se veem para trás.</summary>
        public const int Deepest = 12;

        /// <summary>O que muda numa peça quando se muda a máquina de onde ela sai.</summary>
        public static string FinalKey(MachineBlueprint b, BlueprintLibrary library, int deep = 0)
        {
            if (b == null || deep > Deepest) return "";
            if (RealPiece.Is(b)) return b.id;
            string k = $"{(int)b.rawForm}{(int)b.rawOf}" + (Moulded(b.rawOf) ? b.glass == MachineBlueprint.Bought ? b.glass : MouldOf(b.rawOf, library?.Find(b.glass)).Key() : "") + "/" + string.Join("/", b.steps.ConvertAll(s => s.Key()));
            if (library?.After(b) is MachineBlueprint before) k += "<" + FinalKey(before, library, deep + 1) + (b.afterOut > 0 ? "#" + b.afterOut : "") + ">";
            if (b.IsAssembler) foreach (var p in b.pair) k += "[" + p.Key() + (p.from == PairFrom.Máquina ? FinalKey(library?.Find(p.machine), library, deep + 1) : "") + "]";
            return k;
        }

        /// <summary>A peça que mais conta das que saem de uma máquina: no jato de água, a primeira que ele corta.</summary>
        public static int Main(MachineBlueprint b) { foreach (int n in Outs(b)) return n; return 0; }

        /// <summary>As peças que saem de uma máquina: 0 é a que ela faz, e n a sobra do passo n, se for para uma saída. No jato, n é a peça que o corte n tirou e 0 é o resto da chapa.</summary>
        public static System.Collections.Generic.IEnumerable<int> Outs(MachineBlueprint b)
        {
            if (!b.Nests) yield return 0;
            if (b.IsAssembler || b.IsFurnace || b.IsPlastic || b.IsBooth) yield break;
            for (int i = 0; i < b.steps.Count; i++) if (b.steps[i].HasOffcut && b.steps[i].offcut != Offcut.Lixo) yield return i + 1;
            if (b.Nests && b.sheet != Offcut.Lixo) yield return 0;
        }

        /// <summary>A peça com que a máquina foi desenhada: o que entra no primeiro passo dela.</summary>
        public static PartShape Input(MachineBlueprint b, OrderBook orders, BlueprintLibrary library, int deep = 0) =>
            b.IsFurnace ? PartShape.Raw(RawKind.Sand) : b.IsPlastic ? PartShape.Raw(RawKind.Grain)
            : library?.After(b) is MachineBlueprint before && Final(before, orders, library, deep + 1, b.afterOut) is PartShape came ? came
            : Moulded(b.rawOf) && b.glass != MachineBlueprint.Bought ? Cast(b.rawOf, library?.Find(b.glass))
            : PartShape.Raw(new RawKind(b.rawForm, b.rawOf));

        /// <summary>A peça que sai no fim da máquina, feita com o que se escolheu quando ela foi desenhada. Null se ela não faz nenhuma.</summary>
        /// <param name="which">Qual das que saem, como em Outs.</param>
        public static PartShape Final(MachineBlueprint b, OrderBook orders, BlueprintLibrary library, int deep = 0, int which = 0)
        {
            if (RealPiece.Is(b)) return RealPiece.Shape(b);
            if (b == null || b.IsBooth || b.steps.Count == 0 || deep > Deepest) return null;
            // Mudou-se o corte ou o destino da sobra: essa peça já não sai de lá.
            if (which > 0 && !System.Linq.Enumerable.Contains(Outs(b), which)) return null;
            string key = FinalKey(b, library) + (which > 0 ? "#" + which : "");
            if (finals.TryGetValue(key, out var made)) return made;
            if (b.IsAssembler)
            {
                var pair = b.pair.Count == 2 ? b.pair.ToArray() : Plain(b.steps[0].fixing);
                PartShape one = pair[0].Flat(orders, library, deep), two = pair[1].Flat(orders, library, deep);
                if (one == null || two == null) return null;
                var j = Joint.Make(Turned(one, pair[0].turn), Turned(two, pair[1].turn), b.steps[0]);
                made = j.Ok ? j.main : null;
            }
            else
            {
                made = Input(b, orders, library, deep);
                PartShape left = null;
                for (int i = 0; i < (which > 0 ? which : b.steps.Count); i++)
                {
                    var r = Processor.ApplyCached(made, b.steps[i]);
                    (made, left) = (r.main, r.offcut);
                }
                if (which > 0) made = left;
            }
            return finals[key] = made;
        }

        static readonly ToolStep[] turns =
        {
            null, new ToolStep { type = ToolType.Rotador, axis = 2, angle = 90 }, new ToolStep { type = ToolType.Rotador, axis = 1, angle = 90 }, new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 }
        };

        public static PartShape Turned(PartShape s, int turn) => turn <= 0 || turn > 3 ? s : Processor.Apply(s, turns[turn]).main;

        /// <summary>As posições que mudam mesmo a peça, por ordem: um cubo só tem uma.</summary>
        public static int[] Turns(PartShape flat)
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            return Array.FindAll(new[] { 0, 1, 3, 2 }, t => seen.Add(Print(Turned(flat, t))));
        }

        /// <summary>O que muda numa peça quando se vira: as medidas e para onde olha cada face.</summary>
        static string Print(PartShape s)
        {
            Vector3 flat = default, odd = default;
            foreach (var p in s.polys)
            {
                float a = 0;
                for (int i = 2; i < p.v.Length; i++) a += Vector3.Cross((p.v[i - 1] - p.v[0]).ToVector3(), (p.v[i] - p.v[0]).ToVector3()).magnitude * 0.5f;
                for (int k = 0; k < 3; k++)
                {
                    float n = (float)(k == 0 ? p.plane.n.x : k == 1 ? p.plane.n.y : p.plane.n.z);
                    flat[k] += a * Mathf.Abs(n);
                    odd[k] += a * n * n * n;
                }
            }
            string s2(Vector3 v) => $"{Mathf.Round(v.x * 100) + 0f:0},{Mathf.Round(v.y * 100) + 0f:0},{Mathf.Round(v.z * 100) + 0f:0};";
            return s2(s.size) + s2(flat) + s2(odd);
        }
    }
}
