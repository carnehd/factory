using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Os materiais que uma máquina de juntar aceita, e o que acontece às peças quando se mudam (-parte materiais).</summary>
    public sealed partial class GameCheck
    {
        static MachineBlueprint Joiner(params Substance[] pair)
        {
            var b = new MachineBlueprint { id = "ensaio-juntar", name = "Juntar", steps = { new ToolStep { type = ToolType.Junta } } };
            foreach (var m in pair) b.pair.Add(PairPart.Generic(RawForm.Cubo, m));
            return b;
        }

        static PartItem PutPart(Substance m, int y)
        {
            var item = new PartItem(PartShape.Raw(new RawKind(RawForm.Cubo, m)), G.world);
            var belt = (Belt)G.grid[C(4, y)];
            belt.Reserve(item, belt.cell);
            belt.Enter(item, belt.cell, 1, 0);
            return item;
        }

        IEnumerator PairMaterials()
        {
            const Substance wood = Substance.Madeira, iron = Substance.Ferro, glass = Substance.Vidro;
            Clean();
            // Virada para +X: a peça 1 entra por (7, 8) e a 2 por (7, 9).
            Machine Fresh(params Substance[] pair)
            {
                Clean();
                var made = G.PlaceMachine(Joiner(pair), C(8, 8), 1);
                G.PlaceBelts(Way(C(4, 8), C(7, 8)));
                G.PlaceBelts(Way(C(4, 9), C(7, 9)));
                G.PlaceBelts(Way(C(9, 8), C(16, 8)));
                return made;
            }
            bool Waits(int y, PartItem p) => p.t && (G.grid[C(7, y)] as Belt)?.inside == p;

            var m = Fresh();
            PutPart(iron, 8); PutPart(glass, 9);
            yield return Run(12, () => m.Made > 0);
            Check(m.Made == 1 && m.bp.Accepts == null, "uma máquina de antes, sem par escolhido, continua a aceitar tudo");

            m = Fresh(wood, wood);
            PutPart(wood, 8); PutPart(wood, 9);
            yield return Run(12, () => m.Made > 0);
            Check(m.Made == 1 && m.Core.Problem == null, "com duas de madeira, junta madeira com madeira");
            var stray = PutPart(iron, 8);
            yield return Run(5);
            Check(Waits(8, stray) && m.Refusing == "só aceita madeira" && m.Core.Empty, "uma peça de ferro para à entrada, sem se perder: " + m.Refusing);

            m = Fresh(wood, iron);
            PutPart(iron, 8); PutPart(wood, 9);
            yield return Run(12, () => m.Made > 0);
            Check(m.Made == 1, "madeira com ferro: a ordem não conta");
            yield return Run(4);
            PutPart(wood, 8);
            yield return Run(4);
            var same = PutPart(wood, 9);
            yield return Run(5);
            Check(Waits(9, same) && m.Refusing != null && m.Refusing.Contains("precisa agora de uma peça de ferro"), "com madeira lá dentro, outra de madeira espera: " + m.Refusing);
            var third = PutPart(glass, 8);
            yield return Run(5);
            Check(third.t && m.Core.AloneFirst != null, "e o vidro também não entra");

            // Mudar o par com uma peça na mão do braço.
            m = Fresh(wood, wood);
            PutPart(wood, 8); PutPart(wood, 9);
            yield return Run(10, () => m.Core.AloneFirst != null || !m.Core.Idle);
            yield return Run(10, () => !m.Core.Idle);
            var late = PutPart(wood, 8);
            m.Refit(Joiner(iron, iron));
            Check(m.bp.Accepts == "ferro" && !m.Core.Idle, "muda o par a meio do trabalho");
            yield return Run(12, () => m.Made > 0 && m.Core.Idle);
            yield return Run(5);
            Check(m.Made == 1 && m.LastOut(C(9, 8)) == null && G.grid.entities.OfType<Belt>().Count(b => b.inside != null && b.inside != late) == 1, "acaba a peça que tinha na mão, e ela sai para o tapete");
            Check(Waits(8, late) && m.Refusing == "só aceita ferro", "a de madeira que vinha a caminho espera à entrada: " + m.Refusing);
            m.Refit(Joiner(wood, iron));
            yield return Run(3);
            Check(m.Core.AloneFirst == late, "e entra logo que volte a servir");

            // Uma peça sozinha lá dentro, à espera da outra, não prende a máquina.
            m.Refit(Joiner(iron, iron));
            Check(m.Core.AloneFirst == late && late.t, "a que já lá está dentro não desaparece com a mudança");
            int before = m.Made;
            PutPart(iron, 9);
            yield return Run(12, () => m.Made > before);
            Check(m.Made == before + 1, "junta-se à próxima, e a máquina segue com o par novo");

            // As que ficam com o desenho antigo não mudam.
            m = Fresh(wood, wood);
            PutPart(wood, 8); PutPart(wood, 9);
            m.Refit(Joiner(wood, wood));
            yield return Run(12, () => m.Made > 0);
            Check(m.Made == 1, "guardar sem mudar o par funciona como nas outras máquinas");

            // Guardar e abrir a fábrica mantém o par.
            G.library.Save(Joiner(wood, iron));
            G.Save();
            yield return Crash();
            Check(G.library.Find("ensaio-juntar")?.Accepts == "madeira com ferro", "o par fica guardado com o desenho");

            // A peça que sai de uma máquina.
            PartShape Out(MachineBlueprint b) => PairPart.Final(b, G.orders, G.library);
            var half = new MachineBlueprint { id = "ensaio-meio", name = "Meio", rawForm = RawForm.Barra, rawOf = iron, steps = { new ToolStep { type = ToolType.Lamina } } };
            G.library.Save(half);
            Check(Out(half) is PartShape h && h.substance == iron && h.volume < PartShape.Raw(new RawKind(RawForm.Barra, iron)).volume * 0.6f, "a peça de uma máquina é a que sai no fim dela");
            Check(Out(new MachineBlueprint { steps = { new ToolStep { type = ToolType.Molde } } })?.substance == glass, "a de um forno é de vidro");
            var loop = Joiner(wood, wood);
            loop.pair[0] = PairPart.From(loop, PartShape.Raw(RawForm.Cubo));
            G.library.Save(loop);
            Check(Out(loop) == null, "uma máquina que se usasse a ela própria não faz peça nenhuma, nem encrava");
        }
    }
}
