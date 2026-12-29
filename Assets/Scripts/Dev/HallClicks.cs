using System.Collections;
using System.Linq;
using UnityEngine;
using Factory.Dev;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A luz do mapa de testes no jogo (-parte luz): muda ao entrar e sair da Oficina, e imagens de cada sítio.</summary>
        IEnumerator HallClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 900000);
            g.ResizeWarehouse(27, 27);
            yield return Wait(0.3f);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            void Row(int x, int z, System.Func<Entity> put)
            {
                g.PlaceBelts(Enumerable.Range(x - 3, 3).Select(i => C(i, z)).ToList(), true);
                Check(put() != null, "máquina posta");
                g.PlaceBelts(Enumerable.Range(x + 1, 3).Select(i => C(i, z)).ToList(), true);
            }
            var cut = new MachineBlueprint { name = "Corte", steps = { new ToolStep { type = ToolType.Lamina, pos = Vector3.one * 0.25f } } };
            Row(6, 5, () => g.PlaceMachine(cut, C(6, 5), 1));
            Row(6, 10, () => g.PlaceMachine(new MachineBlueprint { name = "Junta", color = 2, steps = { new ToolStep { type = ToolType.Junta } } }, C(6, 10), 1));
            Row(15, 5, () => g.PlaceInspector(C(15, 5), 1));
            Row(15, 10, () => g.PlaceChecker(C(15, 10), 1));
            Row(13, 17, () => g.PlaceRack(new RackSize(200, 200, 230), C(13, 17), 1));
            g.RefreshBelts();
            g.LayFloor(0, new RectInt(11, 2, 9, 11), 1);
            var sun = RenderSettings.sun;
            float Steep() => Vector3.Angle(sun.transform.forward, Vector3.down);
            yield return Wait(1);
            Shot("abre");
            yield return Wait(0.3f);
            Check(Steep() < 5, $"na fábrica as sombras caem a pique ({Steep():0} graus)");
            int lights = g.world.GetComponentsInChildren<Light>().Count(l => l.name == "Foco do teto" && l.enabled);
            Check(lights >= 1, $"há focos no teto ({lights})");
            foreach (var (name, x, z, dist, yaw, pitch) in new[] { ("corte", 6, 5, 6f, 25f, 32f), ("polido", 15, 8, 9f, 25f, 32f), ("rente", 15, 5, 7f, 60f, 9f), ("pulmao", 13, 17, 8f, 200f, 25f) })
            {
                g.rig.LookAt(FactoryGrid.World(C(x, z)) + Vector3.up * 0.4f, dist, yaw, pitch);
                yield return Wait(0.6f);
                Shot(name);
                yield return Wait(0.3f);
            }
            g.hud.Open(Hud.Window.Add);
            yield return Wait(1);
            Shot("maquinas");
            yield return Wait(0.3f);
            g.hud.Open(Hud.Window.None);
            g.OpenWorkshop(cut);
            yield return Wait(1);
            Check(Steep() > 20, $"na Oficina a luz é a de antes ({Steep():0} graus)");
            Shot("oficina");
            yield return Wait(0.3f);
            g.CloseWorkshop(null);
            yield return Wait(0.5f);
            Check(Steep() < 5, "ao sair volta a da fábrica");
            g.StartWalking();
            yield return Wait(1);
            Shot("a_pe");
            yield return Wait(0.3f);
            g.StopWalking();
            yield return Wait(0.3f);
        }
    }
}
