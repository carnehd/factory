using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>
        /// Dois andares de quatro metros (-parte andares): o teto liso do de baixo, com uma cabine, um tubo no teto, a máquina de embalar,
        /// tapetes a duas alturas e um elevador de cada tipo, a levar peças ao andar de cima.
        /// </summary>
        IEnumerator HighFloors()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 500000);
            g.ResizeWarehouse(30, 24);
            g.SetLevels(2);
            yield return Wait(0.3f);
            var kinds = new[] { LiftKind.Mesa, LiftKind.Garfos, LiftKind.Espiral, LiftKind.Rampas };
            var lifts = new LiftStation[4];
            for (int i = 0; i < 4; i++)
            {
                lifts[i] = g.PlaceLift(kinds[i], false, C(4 + i * 6, 16), 0);
                Check(lifts[i] != null, $"{kinds[i]}: fica num piso de quatro metros");
            }
            var booth = g.PlaceMachine(MachineBlueprint.Booth(0), C(5, 7), 1);
            g.PlaceTube(Enumerable.Range(10, 8).Select(x => C(x, 4)).ToArray(), TubeKind.Aço);
            var packer = g.PlaceGear(GearKind.EmbalarGrande, C(14, 8), 1);
            Check(booth != null && packer != null, $"a cabine e a máquina de embalar cabem por baixo de um andar ({g.RefuseGear(GearKind.EmbalarGrande, C(14, 8), 1)})");
            Check(FactoryGrid.Highest(C(20, 6)) == 2 && FactoryGrid.Highest(FactoryGrid.On(1, C(20, 6))) == FactoryGrid.Decks, "com um andar por cima os tapetes sobem duas alturas, e sem ele três");
            yield return Wait(0.3f);
            foreach (var l in lifts) if (l != null) foreach (var r in l.go.GetComponentsInChildren<Renderer>()) if (r.bounds.min.y < -0.3f) log.Add($"      {l.kind}: {r.name} abaixo do chão");
            g.rig.LookAt(new Vector3(13, 0, 15), 20, 25, 30);
            yield return Wait(0.8f);
            Check(!Overhead.On, "de cima, o teto do andar de baixo não o tapa");
            Shot("elevadores");
            yield return Wait(0.3f);
            g.ShowLevel(1);
            yield return Wait(0.8f);
            Shot("andar_de_cima");
            yield return Wait(0.3f);
            g.ShowLevel(0);
            g.StartWalking();
            yield return Wait(0.6f);
            foreach (var (name, at, yaw, pitch) in new[]
                     {
                         ("fundo", new Vector3(26, 0, 3), 305f, -10f), ("fundo_a_pique", new Vector3(14, 0, 12), 20, -50), ("cabine_por_baixo", new Vector3(10, 0, 11), 225, -22), ("embalar", new Vector3(19, 0, 4), 315, -10),
                         ("rampa", new Vector3(17, 0, 11), 40, -6), ("espiral", new Vector3(11, 0, 11), 40, -8), ("mesa", new Vector3(8, 0, 11), 330, -8)
                     })
            {
                g.Stroll.Put(at, yaw, pitch);
                yield return Wait(0.5f);
                Shot(name);
                yield return Wait(0.15f);
            }
            g.StopWalking();
            yield return Wait(0.3f);
        }
    }
}
