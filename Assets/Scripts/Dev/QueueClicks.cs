using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A linha de exemplo com a ponta presa, em tela, rolos e roldanas, e a frase no cartão de cada uma (-parte fila).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator QueueClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.ResizeWarehouse(24, 14);
            g.warehouse.Endless = true;
            QueueTrial.Build(g);
            g.build.SetMode(BuildMode.Select);
            g.simSpeed = 4;
            g.rig.LookAt(new Vector3(9, 0.4f, 7), 11, 0, 50);
            Belt On(int x, int z) => (Belt)g.grid[new Vector2Int(x, z)];
            yield return Until(() => On(13, 7).Halted && !On(2, 3).HasRoom(null, new Vector2Int(2, 3), 1) && !On(2, 11).HasRoom(null, new Vector2Int(2, 11), 1), 60);
            yield return Wait(3);
            // Mais de 20 segundos com a ponta presa.
            yield return Wait(10);
            g.simSpeed = 1;
            int Pieces(int z, int from) => Enumerable.Range(from, 15 - from).Sum(x => On(x, z).on.Count);
            Check(Pieces(5, 5) >= 14 && Pieces(9, 5) >= 14 && Pieces(7, 5) <= 10, $"com a ponta presa, nos mesmos 10 metros ficam {Pieces(7, 5)} peças na tela, {Pieces(5, 5)} nos rolos e {Pieces(9, 5)} nas roldanas");
            Shot("fila_linhas");
            yield return Wait(0.3f);
            foreach (var (z, say) in new[] { (7, "Para por inteiro"), (5, "Junta peças em fila"), (9, "Junta peças em fila") })
            {
                g.build.Drop();
                g.rig.LookAt(new Vector3(12, 0.4f, z), 5, 0, 50);
                yield return Wait(1.2f);
                Shot("fila_perto_" + z);
                yield return Wait(0.3f);
                yield return Click(ScreenOf(new Vector2Int(13, z)));
                yield return Wait(0.8f);
                if (Root.Q(className: "belt-use") == null) { yield return ClickUi("belt-details"); yield return Wait(0.6f); }
                Check(Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(say)), $"{Conveyor.Names[(int)On(11, z).kind]}: o cartão diz \"{say}\"");
                bool jam = Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains("linha entupida"));
                Check(jam == (z == 7), jam ? "e avisa da linha entupida" : "e não fala em linha entupida");
                Shot("fila_cartao_" + z);
                yield return Wait(0.3f);
            }
        }
    }
}
