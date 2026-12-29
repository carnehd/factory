using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Factory.Dev;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A tela de lâminas em todas as máquinas (-parte laminas): anda com a peça, e as imagens de cada uma.</summary>
        IEnumerator TreadClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 900000);
            g.ResizeWarehouse(27, 27);
            yield return Wait(0.3f);
            Time.timeScale = 1;
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            ToolStep Cut(Offcut to) => new ToolStep { type = ToolType.Lamina, pos = Vector3.one * 0.25f, offcut = to };
            var wood = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            var small = Processor.Apply(wood, Cut(Offcut.Lixo));
            var bit = small.main.volume < (small.offcut?.volume ?? 9) ? small.main : small.offcut;
            void Belts(int x0, int x1, int z) => g.PlaceBelts(Enumerable.Range(x0, x1 - x0 + 1).Select(x => C(x, z)).ToList(), true);
            void Load(PartShape s, int x, int z)
            {
                var item = new PartItem(s, g.world);
                while (!(g.grid[C(x, z)] is Belt)) x--;
                var b = (Belt)g.grid[C(x, z)];
                b.Reserve(item, b.cell);
                b.Enter(item, b.cell, 1, 0);
            }
            var at = new List<(string name, Entity e, int x, int z)>();
            void Row(string name, int x, int z, System.Func<Entity> put)
            {
                Belts(x - 3, x - 1, z);
                var e = put();
                Belts(x + 1, x + 3, z);
                if (e == null) Check(false, name + " não coube");
                at.Add((name, e, x, z));
            }
            var plain = new MachineBlueprint { name = "Corte", steps = { Cut(Offcut.Saida1) } };
            var two = new MachineBlueprint { name = "Corte de lado", color = 1, steps = { Cut(Offcut.Saida2) } };
            var join = new MachineBlueprint { name = "Junta", color = 2, steps = { new ToolStep { type = ToolType.Junta } } };
            Row("corte", 6, 4, () => g.PlaceMachine(plain, C(6, 4), 1));
            Row("duas_saidas", 6, 9, () => g.PlaceMachine(two, C(6, 9), 1));
            Row("junta", 6, 14, () => g.PlaceMachine(join, C(6, 14), 1));
            Row("mesa", 15, 4, () => g.PlaceTurner(1, C(15, 4), 1));
            Row("inspecao", 15, 9, () => g.PlaceInspector(C(15, 9), 1));
            Row("controlo", 15, 14, () => g.PlaceChecker(C(15, 14), 1));
            Row("pulmao", 13, 21, () => g.PlaceRack(new RackSize(200, 200, 230), C(13, 21), 1));
            g.RefreshBelts();
            foreach (var (name, e, x, z) in at)
            {
                if (e == null) continue;
                g.rig.LookAt(FactoryGrid.World(C(x, z)) + Vector3.up * 0.4f, 2.6f, 25, 38);
                yield return Wait(0.3f);
                var slats = e.go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Lâminas ")).ToArray();
                Load(name is "corte" or "duas_saidas" ? wood : bit, x - 1, z);
                float moved = 0, back = 0;
                float pitch = slats.Length > 0 ? RealTread.Of(slats[0].parent)[0].pitch : 1;
                var was = slats.Select(t => t.localPosition).ToArray();
                bool shot = false;
                for (float t = 0; t < 2.6f; t += Time.deltaTime)
                {
                    yield return null;
                    for (int i = 0; i < slats.Length; i++)
                    {
                        float d = slats[i].localPosition.z - was[i].z;
                        // Uma lâmina a voltar ao princípio é o tapete a seguir em frente.
                        moved += Mathf.Repeat(d + 1e-5f, pitch);
                        if (d < 0) back++;
                        was[i] = slats[i].localPosition;
                    }
                    if (!shot && t > 0.7f) { shot = true; Shot(name); }
                }
                if (name == "pulmao") Check(slats.Length == 0, "o pulmão fica com rolos e chapa entre eles");
                // Na junta, e sem tapete na segunda saída, a peça fica a meio: só anda meia mesa.
                else Check(slats.Length > 0 && moved > (name is "junta" or "duas_saidas" ? 0.25f : 0.4f), $"{name}: a tela anda com a peça ({slats.Length} telas, {moved:0.00} m, {back} voltas)");
            }
            g.rig.LookAt(FactoryGrid.World(C(6, 4)) + Vector3.up * 0.4f, 1.5f, 60, 24);
            yield return Wait(0.4f);
            Shot("corte_perto");
            yield return Wait(0.2f);
            g.rig.LookAt(FactoryGrid.World(C(6, 4)) + Vector3.up * 0.4f, 9, 25, 40);
            yield return Wait(0.4f);
            Shot("de_longe");
            yield return Wait(0.2f);
        }
    }
}
