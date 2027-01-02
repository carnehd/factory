using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>A sombra das peças nos tapetes (-parte sombras): peças altas, caixas e cubos, de perto e de longe.</summary>
    public sealed partial class AutoTest
    {
        IEnumerator ShadeLook()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(900000);
            g.ResizeWarehouse(27, 27);
            yield return Wait(0.3f);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            void Belts(int z, ConveyorKind kind) { g.build.Kind = kind; g.PlaceBelts(Enumerable.Range(4, 9).Select(x => C(x, z)).ToList(), true); }
            Belts(8, ConveyorKind.Borracha);
            Belts(9, ConveyorKind.Borracha);
            Belts(6, default);
            Belts(11, ConveyorKind.Rolos);
            g.LayFloor(0, new RectInt(0, 0, 20, 20), FloorPlan.Steel);
            g.RefreshBelts();
            void Load(RawForm f, Substance m, int x, int z)
            {
                var item = new PartItem(PartShape.Raw(new RawKind(f, m)), g.world);
                var b = (Belt)g.grid[C(x, z)];
                b.Reserve(item, b.cell);
                b.Enter(item, b.cell, 1, 0);
            }
            foreach (int x in new[] { 5, 7, 9 }) { Load(RawForm.Cubo, Substance.Areia, x, 8); Load(RawForm.Cilindro, Substance.Alumínio, x, 6); Load(RawForm.Cubo, Substance.Ferro, x, 11); }
            foreach (int x in new[] { 6, 8 }) { Load(RawForm.Cubo, Substance.Madeira, x, 9); Load(RawForm.Barra, Substance.Alumínio, x, 6); Load(RawForm.Cilindro, Substance.Madeira, x, 11); }
            yield return Wait(0.35f);
            g.SetSpeed(0);
            yield return MoveTo(new Vector2(4, Screen.height / 2f));
            var views = new[] { ("perto", C(6, 6), 3.4f, 30f, 32f), ("caixas", C(7, 8), 3.2f, 330f, 34f), ("longe", C(8, 9), 9f, 215f, 42f) };
            // A câmara do jogo vai a caminho aos poucos: aqui fica logo no sítio.
            var (eye, look) = (Vector3.up * 5, Quaternion.identity);
            void Hold(UnityEngine.Rendering.ScriptableRenderContext _, List<Camera> all) => g.rig.cam.transform.SetPositionAndRotation(eye, look);
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += Hold;
            foreach (var (name, dark, wide, sun) in Tries)
            {
                (RoomLight.Dark, RoomLight.Wide) = (dark, wide);
                g.shade.On = name != "antes";
                g.room.Again();
                RenderSettings.sun.shadows = sun ? LightShadows.Soft : LightShadows.None;
                foreach (var (view, at, far, turn, tilt) in views)
                {
                    var q = Quaternion.Euler(tilt, turn, 0);
                    (eye, look) = (FactoryGrid.World(at) + Vector3.up * 0.7f - q * Vector3.forward * far, q);
                    g.rig.LookAt(FactoryGrid.World(at), far);
                    yield return Wait(name == "antes" ? 1 : 0.3f);
                    Shot(name + "_" + view);
                    log.Add($"      {name} {view}: {g.shade.Count} sombras");
                    yield return Wait(0.1f);
                }
            }

            // A câmara parada a olhar de lado: tapetes em altura e uma peça que um braço levanta.
            int flat = g.shade.Count;
            Check(flat == 15, $"as {flat} peças têm sombra");
            var up = Enumerable.Range(4, 9).SelectMany(x => ((Belt)g.grid[C(x, 6)]).Pieces).First();
            var was = up.t.position;
            up.t.position = was + Vector3.up * 0.05f;
            yield return Wait(0.1f);
            Check(g.shade.Count == 15, "levantada 5 cm ainda tem sombra");
            up.t.position = was + Vector3.up * 0.3f;
            yield return Wait(0.1f);
            Check(g.shade.Count == 14, "levantada mais alto já não");
            up.t.position = was;
            for (int k = 1; k < 3; k++)
            {
                g.build.Kind = ConveyorKind.Borracha;
                g.PlaceBelts(Enumerable.Range(4, 6).Select(x => FactoryGrid.Up(C(x, 12 + k * 2), k)).ToList(), false);
            }
            g.RefreshBelts();
            var high = new List<PartItem>();
            foreach (int k in new[] { 1, 2 })
                foreach (int x in new[] { 5, 8 })
                {
                    var b = g.grid[FactoryGrid.Up(C(x, 12 + k * 2), k)] as Belt;
                    if (b == null) { Check(false, "tapete em altura " + k); continue; }
                    var item = new PartItem(PartShape.Raw(new RawKind(x == 5 ? RawForm.Cubo : RawForm.Cilindro, Substance.Madeira)), g.world);
                    b.Reserve(item, b.cell);
                    b.Enter(item, b.cell, 1, 0);
                    high.Add(item);
                }
            g.SetSpeed(1);
            yield return Wait(0.3f);
            g.SetSpeed(0);
            {
                var q = Quaternion.Euler(36, 320, 0);
                (eye, look) = (new Vector3(7, 1.6f, 15) - q * Vector3.forward * 5, q);
                g.rig.LookAt(FactoryGrid.World(C(7, 15)), 5);
            }
            yield return Wait(0.6f);
            Shot("altura");
            int with = g.shade.Count;
            foreach (var p in high) p.t.gameObject.SetActive(false);
            yield return Wait(0.1f);
            Check(with - g.shade.Count == 4, $"as quatro dos tapetes em altura também têm ({with - g.shade.Count})");
            foreach (var p in high) p.t.gameObject.SetActive(true);

            // Quanto custa com muitas peças perto da câmara.
            var many = new List<PartItem>();
            for (int i = 0; i < 400; i++)
            {
                var item = new PartItem(PartShape.Raw(new RawKind(i % 2 == 0 ? RawForm.Cubo : RawForm.Cilindro, Substance.Madeira)), g.world);
                item.t.localScale = Vector3.one * PartItem.Scale;
                item.t.position = new Vector3(2 + i % 20, BeltPath.Top + item.HalfHeight, 2 + i / 20);
                many.Add(item);
            }
            yield return Wait(0.3f);
            g.shade.Tick();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) g.shade.Tick();
            float cost = (float)clock.Elapsed.TotalMilliseconds / 100;
            log.Add($"      {g.shade.Count} sombras: {cost:0.00} ms por imagem");
            Check(cost < 1.5f, "custa menos de 1,5 ms com centenas de peças");
            (eye, look) = (Vector3.up * 200, Quaternion.identity);
            g.rig.cam.transform.position = eye;
            clock.Restart();
            for (int i = 0; i < 100; i++) g.shade.Tick();
            log.Add($"      longe de todas: {clock.Elapsed.TotalMilliseconds / 100:0.000} ms por imagem");
            foreach (var p in many) p.Destroy();
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= Hold;

            g.OpenWorkshop(new MachineBlueprint { name = "Corte", steps = { new ToolStep { type = ToolType.Lamina, pos = Vector3.one * 0.25f } } });
            yield return Wait(0.5f);
            Check(g.shade.Count == 0, "na Oficina não aparecem");
            g.CloseWorkshop(null);
            yield return Wait(0.5f);
        }

        static readonly List<(string, float, float, bool)> Tries = new List<(string, float, float, bool)>
        {
            ("antes", 1.25f, 0.45f, true), ("depois", 0.4f, 0.25f, true)
        };
    }
}
