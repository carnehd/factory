using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>Escolher e apagar com o retângulo, e tapetes que se ligam ao que se põe à frente (-parte selecionar).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator SelectClicks()
        {
            var g = Game.I;
            void Clean()
            {
                foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
                typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 50000);
                (g.build.BeltWide, g.build.BeltLevel) = (1, 0);
            }
            Belt At(int x, int z) => g.grid[C(x, z)] as Belt;
            Clean();
            g.simSpeed = 0;
            g.rig.LookAt(new Vector3(10, 0.8f, 6f), 17, 0, 58);
            yield return Wait(1);

            // Três tapetes paralelos, e um à frente deles, na perpendicular.
            g.build.SetMode(BuildMode.Belt);
            foreach (int x in new[] { 8, 10, 12 }) yield return DragCells(C(x, 2), C(x, 5));
            Check(new[] { 8, 10, 12 }.All(x => At(x, 5).outs == 0), "três tapetes paralelos, sem nada à frente");
            // E um que passa ao lado, outro que se afasta.
            yield return DragCells(C(14, 5), C(14, 2));
            int money = g.Money;
            yield return MoveTo(ScreenOf(C(6, 6)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(16, 6)), 12);
            yield return Wait(0.2f);
            Shot("sel_ligar");
            yield return Wait(0.2f);
            yield return Press(false);
            yield return null;
            Check(new[] { 8, 10, 12 }.All(x => At(x, 5).outs == 1 && At(x, 6).Ins == 3), "o tapete posto à frente fica ligado aos três: " + string.Join(" ", new[] { 8, 10, 12 }.Select(x => At(x, 5).outs)));
            Check(At(14, 5).outs == 4 && At(14, 2).outs == 0 && At(14, 6).outs == 2, "e não liga o que anda para o outro lado");
            Check(money - g.Money == 11 * Balance.BeltPrice(g.build.Kind), $"só se paga o tapete novo ({money - g.Money} €)");
            yield return Wait(0.3f);
            Shot("sel_ligados");
            yield return Wait(0.2f);
            // As peças passam mesmo.
            g.RemoveThings(new Entity[] { At(10, 6) });
            Check(At(10, 5).outs == 0 && At(8, 5).outs == 1, "sem ele, voltam a acabar ali");
            Clean();
            // Para todos os lados, com um a direito e largos.
            int fine = 0;
            for (int d = 0; d < 4; d++)
            for (int wide = 1; wide <= 3; wide++)
            {
                Clean();
                Vector2Int f = Dir.Cell(d), s = Dir.Cell(d + 1), mid = C(11, 7);
                g.build.BeltWide = wide;
                foreach (int k in wide == 1 ? new[] { -1, 0, 1 } : new[] { 0 }) g.PlaceBelts(Enumerable.Range(0, 4).Select(i => mid + s * k - f * (4 - i)).ToList());
                var ends = g.grid.entities.OfType<Belt>().Where(b => g.grid[b.cell + f] == null).ToList();
                g.build.BeltWide = 1;
                g.PlaceBelts(Enumerable.Range(-4, 9).Select(i => mid + s * i).ToList());
                if (ends.Count == 3 - (wide == 2 ? 1 : 0) && ends.All(b => b.HasOut(d)) && ends.All(b => ((g.grid[b.cell + f] as Belt).Ins >> d & 1) != 0)) fine++;
                else Debug.Log($"[Jogo] direção {d}, largura {wide}: {ends.Count} pontas, saídas {string.Join(" ", ends.Select(b => b.outs))}");
            }
            Check(fine == 12, $"ligam para os quatro lados, simples e largos ({fine} de 12)");

            // Escolher com o retângulo.
            Clean();
            g.build.SetMode(BuildMode.Belt);
            foreach (int x in new[] { 8, 10, 12 }) yield return DragCells(C(x, 3), C(x, 7));
            g.build.SetMode(BuildMode.Select);
            GameObject Marks() => g.build.BoxMark;
            foreach (var (from, to) in new[] { (C(7, 4), C(11, 6)), (C(11, 6), C(7, 4)), (C(7, 6), C(11, 4)) })
            {
                yield return MoveTo(ScreenOf(from));
                yield return Press(true);
                // A mão dá voltas pelo caminho: conta só onde se começou e onde se está.
                yield return MoveTo(ScreenOf(C(13, 9)), 10);
                yield return MoveTo(ScreenOf(to), 10);
                yield return null;
                int cells = Marks().activeSelf ? Marks().GetComponent<MeshFilter>().sharedMesh.vertexCount / 4 : 0;
                Check(cells == 15 - 6, $"as células do retângulo ficam marcadas no chão ({cells} livres de 15)");
                if (from == C(7, 4)) { yield return Wait(0.2f); Shot("sel_escolher"); yield return Wait(0.2f); }
                yield return Press(false);
                yield return null;
                Check(g.build.Selected.Count == 6 && !Marks().activeSelf, $"fica escolhido o que lá está dentro ({g.build.Selected.Count})");
                g.build.Drop();
            }

            // Apagar: nada desaparece antes de se largar.
            g.build.SetMode(BuildMode.Delete);
            int all = g.grid.entities.Count;
            yield return MoveTo(ScreenOf(C(7, 4)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(11, 6)), 14);
            yield return Wait(0.2f);
            Shot("sel_apagar");
            yield return Wait(0.2f);
            Check(g.grid.entities.Count == all && Marks().activeSelf, "a arrastar para apagar, ainda não desaparece nada");
            g.build.SetMode(BuildMode.Select);
            yield return Press(false);
            yield return null;
            Check(g.grid.entities.Count == all && !Marks().activeSelf, "desistir a meio não apaga nada");
            g.build.SetMode(BuildMode.Delete);
            money = g.Money;
            yield return DragCells(C(7, 4), C(11, 6));
            Check(g.grid.entities.Count == all - 6 && g.Money > money && At(8, 5) == null && At(12, 5) != null, $"ao largar apaga os seis de uma vez ({all - g.grid.entities.Count})");
            yield return MoveTo(ScreenOf(C(12, 5), BeltPath.Top));
            yield return Press(true);
            yield return Wait(0.2f);
            Check(At(12, 5) != null, "um clique também só apaga ao largar");
            yield return Press(false);
            yield return null;
            Check(At(12, 5) == null && At(12, 4) != null, "e apaga só essa");
            // Um tubo a passar por cima: um clique é dele, arrastar é do chão.
            g.PlacePump(1, C(5, 9), 0);
            g.PlaceTube(new[] { C(5, 9), C(6, 9), C(7, 9), C(8, 9), C(9, 9) }, TubeKind.Aço);
            yield return Press(false);
            yield return MoveTo(ScreenOf(C(7, 9), RealTube.High));
            yield return Press(true);
            yield return Wait(0.1f);
            Check(g.tubes.At(C(7, 9)) != null, "um tubo também só se apaga ao largar");
            yield return Press(false);
            yield return null;
            Check(g.tubes.At(C(7, 9)) == null, "e aí sai o troço");
            g.build.SetMode(BuildMode.Select);
            Clean();
        }
    }
}
