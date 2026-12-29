using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Seleção e grupos de tapetes com nome: -ensaio-jogo -parte grupos.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator Grouped()
        {
            G.BuildExample();
            Belt[] Belts() => G.grid.entities.OfType<Belt>().ToArray();
            Belt At(int x, int y) => (Belt)G.grid[new Vector2Int(x, y)];
            Check(G.groups.all.Count == 0 && Belts().All(b => b.group == 0), "uma fábrica nova não tem grupos");
            int all = Belts().Length, money = G.Money;
            var four = new[] { At(4, 7), At(5, 7), At(6, 7), At(7, 7) };

            var one = G.GroupBelts(four, "  Entrada ");
            Check(one.name == "Entrada" && G.groups.Members(one).Count == 4 && G.groups.Of(four[2]) == one && G.Money == money, "agrupar quatro tapetes, sem custar nada");
            Check(G.GroupBelts(new[] { At(11, 7), At(12, 7) }, " ").name == "Tapetes 1" && G.groups.all.Count == 2, "sem nome, recebe um");
            G.RenameGroup(one, "Tapetes 1");
            Check(one.name == "Tapetes 1 2", "dois grupos não ficam com o mesmo nome");
            G.RenameGroup(one, "");
            Check(one.name == "Tapetes 1 2", "nem sem nome");
            G.RenameGroup(one, "Entrada");
            Check(G.GroupBelts(new[] { At(11, 7), At(12, 7) }, "Entrada") == one && G.groups.Members(one).Count == 6 && G.groups.all.Count == 1, "o mesmo nome junta ao grupo que já existe, e o que fica vazio desaparece");

            // As definições do grupo todo.
            var six = G.groups.Members(one);
            G.ChangeBelts(six, ConveyorKind.Malha, null);
            Check(six.All(b => b.kind == ConveyorKind.Malha && b.corner == CornerKind.Curva) && Belts().Count(b => b.kind == ConveyorKind.Malha) == 6, "muda o tipo dos seis, e só desses");
            G.ChangeBelts(six, null, CornerKind.Prato);
            Check(six.All(b => b.kind == ConveyorKind.Malha && b.corner == CornerKind.Prato), "mudar os cantos não mexe no tipo");
            G.SwitchThings(six, false);
            Check(six.All(b => b.off) && G.grid.entities.Count(e => e.off) == 6, "desliga só estes");
            G.SwitchThings(six, true);
            Check(!G.grid.entities.Any(e => e.off) && !G.power.Any, "e volta a ligá-los");
            yield return Run(120, () => G.Delivered >= 2);
            Check(G.Delivered >= 2, "a linha continua a entregar");

            // A seleção.
            G.build.SelectLine(four[0]);
            Check(G.build.Selected.Count == Belts().Count(b => b.cell.x < 9) && G.build.SelectedGroup == null, "a linha toda vai até à máquina");
            G.build.SelectGroup(one);
            Check(G.build.SelectedGroup == one, "o grupo escolhido é reconhecido");
            G.RemoveEntity(At(12, 7));
            yield return null;
            yield return null;
            Check(G.groups.Members(one).Count == 5, "apagar um tapete tira-o do grupo");

            // Guardar e abrir.
            G.Save(true);
            string sheet = Sheet();
            yield return Crash();
            one = G.groups.all.Single();
            Check(sheet == Sheet() && one.name == "Entrada" && G.groups.Members(one).Count == 5, "o grupo vai no ficheiro. " + Difference(sheet, Sheet()));

            // Uma linha guardada leva os grupos, mesmo com o jogo fechado pelo meio.
            var line = G.StoreThings(0, G.groups.Members(one).ConvertAll(b => (Entity)b), one.name);
            Check(line.name == "Entrada" && line.belts.Count == 5 && line.machines.Count == 0 && G.groups.all.Count == 1 && G.groups.Members(one).Count == 0, "guardar o grupo leva só os tapetes dele");
            G.Save(true);
            yield return Crash();
            line = G.lines.all.Single();
            Check(G.PutLine(line, 0, line.HomeSpot, 0) && G.groups.Members(G.groups.all.Single()).Count == 5 && Belts().Length == all - 1, "e volta com o mesmo grupo");
            line = G.StoreThings(0, G.groups.Members(G.groups.all[0]).ConvertAll(b => (Entity)b), null);
            G.SellLine(line);
            Check(G.groups.all.Count == 0, "vender a linha acaba com o grupo");

            // Uma máquina também entra num grupo, e a cópia é nova.
            var arm = G.grid.entities.OfType<Machine>().First();
            var both = new Entity[] { arm, At(11, 7), At(12, 7) }.Where(e => e != null).ToList();
            var mixed = G.GroupThings(both);
            Check(mixed.name == "Grupo 1" && G.groups.Things(mixed).Count == both.Count && G.groups.Of((Entity)arm) == mixed, "uma máquina e tapetes num grupo");
            var copy = G.lines.Copy(0, both);
            copy.group = mixed.name;
            int cost = both.Sum(e => e is Machine m ? m.bp.Cost + (m.Extended ? Balance.ExtendPrice : 0) : Balance.BeltPrice(((Belt)e).kind)), count = G.grid.entities.Count;
            Check(copy.Value == cost && G.grid.entities.Count == count && !G.lines.all.Contains(copy), $"a cópia custa o preço de compra: {copy.Value} € ({cost})");
            GameCheck.SetMoney(cost - 1);
            var free = line.HomeSpot + new Vector2Int(4, 4);
            Check(!G.PutLine(copy, 0, free, 0) && G.Money == cost - 1 && G.grid.entities.Count == count, "sem dinheiro não se põe");
            GameCheck.SetMoney(cost + 5000);
            Check(G.PutLine(copy, 0, free, 0) && G.Money == 5000 && G.grid.entities.Count == count + both.Count && G.groups.all.Count == 2, "com dinheiro, põe-se e paga-se");
            G.Save(true);
            sheet = Sheet();
            yield return Crash();
            Check(sheet == Sheet() && G.groups.all.Count == 2 && G.groups.all.All(g => G.groups.Things(g).Count == both.Count && G.groups.Things(g).OfType<Machine>().Count() == 1), "os dois grupos vão no ficheiro. " + Difference(sheet, Sheet()));
            line = G.StoreThings(0, G.groups.Things(G.groups.all[0]), "Guardada");
            G.Save(true);
            yield return Crash();
            line = G.lines.all.Single();
            Check(G.groups.all.Count == 2 && G.PutLine(line, 0, line.HomeSpot, 0) && G.groups.all.All(g => G.groups.Things(g).Count == both.Count), "guardar e voltar a pôr não desfaz o grupo");

            // Apagar várias coisas devolve o mesmo que uma a uma.
            var rest = G.grid.entities.Where(e => e.Removable).ToList();
            int worth = rest.Sum(e => e.Refund), had = G.Money;
            G.RemoveThings(rest);
            Check(G.Money == had + worth && !G.grid.entities.Any(e => e.Removable), $"apagar tudo de uma vez devolve {worth} €");

            // Cada nível anda à velocidade dele.
            G.Supply(RawForm.Cubo);
            for (var c = Dock.Out; c.x < Delivery.In.x - 1; c += Dir.Cell(1)) G.PlaceBelts(new[] { c, c + Dir.Cell(1) }, true);
            G.PlaceBelts(new[] { Delivery.In - Dir.Cell(1), Delivery.In }, true);
            string wrong = "";
            foreach (ConveyorKind kind in System.Enum.GetValues(typeof(ConveyorKind)))
                for (int level = 0; level < Balance.BeltLevels; level++)
                {
                    G.ChangeBelts(Belts(), kind, CornerKind.Curva, level);
                    if (Belts().Any(b => b.level != level || b.kind != kind)) wrong += $"{kind} {level} não mudou; ";
                    yield return Run(20);
                    PartItem seen = At(6, 7).inside;
                    yield return Run(30, () => At(6, 7).inside != null && At(6, 7).inside != seen);
                    seen = At(6, 7).inside;
                    float took = 0, due = 5 / Balance.BeltSpeed(kind, level);
                    yield return Run(30, () => At(11, 7).inside == seen, () => took += Step);
                    if (seen == null || Mathf.Abs(took - due) > 0.031f) wrong += $"{kind} nível {level + 1}: {took:0.00} s em vez de {due:0.00}; ";
                }
            Check(wrong == "", "cada tipo anda à velocidade do nível em que está. " + wrong);
            Check(Balance.BeltSpeed(ConveyorKind.Atual, 0) == CornerDevice.Speed, "o simples de nível 1 anda como dantes");
            G.ChangeBelts(new[] { At(6, 7), At(7, 7) }, null, null, 9);
            Check(At(6, 7).level == 2 && At(6, 7).kind == ConveyorKind.Modular, "o nível não passa do último, e o tipo fica");
            G.Save(true);
            sheet = Sheet();
            yield return Crash();
            Check(sheet == Sheet() && At(7, 7).level == 2 && At(8, 7).level == 2, "o nível vai no ficheiro");
            line = G.StoreThings(0, G.grid.entities.Where(e => e is Belt).ToList(), null);
            Check(G.PutLine(line, 0, line.HomeSpot, 0) && Belts().All(b => b.level == 2), "e nas linhas guardadas");
            G.RemoveThings(G.grid.entities.Where(e => e.Removable).ToList());

            // Uma fábrica de antes de haver grupos e níveis.
            G.PlaceBelts(new[] { new Vector2Int(6, 12), new Vector2Int(7, 12), new Vector2Int(8, 12) });
            G.GroupBelts(Belts(), "Velho");
            G.Save(true);
            string file = Path.Combine(Game.saveFolder, "fabrica.json"), text = File.ReadAllText(file);
            string old = Regex.Replace(Regex.Replace(text, @",?\s*""(group|level)"":\s*\d+(?=\s*[,}])", ""), @"""groups"":\s*\[(?:[^\[\]]|\[[^\]]*\])*\],?", "");
            Check(old != text && !old.Contains("group"), "tirar os grupos do ficheiro");
            File.WriteAllText(file, old);
            yield return Crash();
            Check(Belts().Length == 3 && G.groups.all.Count == 0 && Belts().All(b => b.group == 0 && b.level == 0), "uma fábrica antiga abre sem grupos e com tudo");
        }
    }
}
