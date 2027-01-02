using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>O teto visto por quem anda a pé (-parte teto): de vários sítios, a olhar para cima, e com dois andares.</summary>
        IEnumerator RoofLook()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.ResizeWarehouse(30, 24);
            OvalTrial.Build(g);
            g.simSpeed = 1;
            g.rig.LookAt(new Vector3(12, 0, 12), 16, 0, 45);
            yield return Wait(1);
            Shot("de_cima");
            yield return Wait(0.2f);
            g.StartWalking();
            yield return Wait(0.6f);
            Check(g.Walking, "anda-se a pé");
            var w = g.Stroll;
            foreach (var (name, at, yaw, pitch) in new[]
                     {
                         ("comprido", new Vector3(2, 0, 6), 60f, -14f), ("canto", new Vector3(26, 0, 20), 225, -18), ("a_pique", new Vector3(14, 0, 8), 20, -60), ("parede", new Vector3(20, 0, 16), 0, -20),
                         ("normal", new Vector3(5, 0, 18), 110, 2), ("perto", new Vector3(12, 0, 17), 200, -38)
                     })
            {
                w.Put(at, yaw, pitch);
                yield return Wait(0.5f);
                Shot(name);
                yield return Wait(0.15f);
            }
            g.SetLevels(2);
            yield return Wait(0.8f);
            foreach (var (name, at, yaw, pitch) in new[] { ("dois_andares", new Vector3(2, 0, 6), 60f, -14f), ("dois_pique", new Vector3(14, 0, 8), 20, -40), ("dois_longe", new Vector3(3, 0, 20), 120, -4) })
            {
                w.Put(at, yaw, pitch);
                yield return Wait(0.5f);
                Shot(name);
                yield return Wait(0.15f);
            }
            g.StopWalking();
            yield return Wait(0.5f);
            Check(!g.Walking, "e sai-se");
            Shot("de_cima_dois");
            yield return Wait(0.3f);
        }

        /// <summary>O mesmo teto com cabines, com a fábrica em L, com o tamanho máximo e com a câmara baixa (-parte teto2).</summary>
        IEnumerator RoofShapes()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            var over = g.room.Above;
            Check(over == null || !Overhead.On, "de cima, o teto não se desenha");
            // Câmara baixa, cá dentro.
            g.rig.LookAt(new Vector3(12, 0, 10), 5, 40, 12);
            yield return Wait(0.8f);
            over = g.room.Above;
            Check(Overhead.On, "com a câmara baixa vê-se o teto");
            Shot("camara_baixa");
            yield return Wait(0.2f);
            var booth = g.PlaceMachine(MachineBlueprint.Booth(0), C(8, 6), 1);
            yield return Wait(0.5f);
            Check(booth != null && over.Flues == 1 && GameObject.Find("Saídas das cabines") == null, "com a câmara baixa, o tubo da cabine não tapa a vista");
            // Uma fábrica em L.
            var more = new System.Collections.Generic.List<Vector2Int>();
            for (int x = 0; x < 12; x++) for (int z = 0; z < 16; z++) more.Add(C(FactoryGrid.Width + x, z));
            int before = over.Modules;
            FactoryGrid.Extend(more);
            typeof(Game).GetMethod("Reland", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(g, null);
            yield return Wait(0.4f);
            g.StartWalking();
            yield return Wait(0.6f);
            Check(over.Flues == 1 && GameObject.Find("Saídas das cabines") != null, $"a pé, a conduta da cabine continua até ao teto ({over.Flues})");
            Check(over.Modules > before, $"o teto cresce com a fábrica ({before} para {over.Modules} módulos)");
            var w = g.Stroll;
            foreach (var (name, at, yaw, pitch) in new[]
                     {
                         ("cabine", new Vector3(4, 0, 9), 110f, -28f), ("ele", new Vector3(20, 0, 8), 60, -16), ("saida", new Vector3(28, 0, 8), 75, -42), ("boca", new Vector3(13, 0, 6), 200, -62), ("fora", new Vector3(-8, 0, -13), 25, -14)
                     })
            {
                w.Put(at, yaw, pitch);
                yield return Wait(0.5f);
                Shot(name);
                yield return Wait(0.15f);
            }
            foreach (var (name, model) in RealRoof.Made()) Debug.Log($"[Teto] " + $"{name}: {model.Near} triângulos de perto, {model.Far} ao longe");
            g.StopWalking();
            yield return Wait(0.3f);
            // Do segundo andar, com um buraco de elevador no chão dele.
            g.SetLevels(2);
            yield return Wait(0.5f);
            g.StartWalking();
            yield return Wait(0.4f);
            Check(g.Stroll.Climb(1), "sobe-se ao segundo andar");
            g.Stroll.Put(new Vector3(6, 0, 6), 45, -16);
            yield return Wait(0.6f);
            Shot("segundo_andar");
            yield return Wait(0.2f);
            g.Stroll.Climb(-1);
            g.StopWalking();
            yield return Wait(0.3f);
            // O tamanho máximo: quanto custa cada imagem com o teto e sem ele.
            g.SetLevels(1);
            g.ResizeWarehouse(100, 100);
            yield return Wait(0.5f);
            FrameLimit.Set(false);
            g.StartWalking();
            yield return Wait(0.6f);
            g.Stroll.Put(new Vector3(3, 0, 3), 45, -8);
            yield return Wait(1);
            Shot("maximo");
            yield return Wait(0.2f);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            over.Rebuild();
            Debug.Log($"[Teto] montar o teto maior levou {clock.ElapsedMilliseconds} ms");
            float[] ms = new float[2];
            for (int round = 0; round < 2; round++)
                for (int i = 0; i < 2; i++)
                {
                    over.Hide(i == 1);
                    yield return Wait(0.3f);
                    int n = 0;
                    float from = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - from < 2) { yield return null; n++; }
                    ms[i] += (Time.realtimeSinceStartup - from) * 500 / n;
                }
            over.Hide(false);
            Debug.Log($"[Teto] " + $"100 x 100, {over.Modules} módulos, {over.Fans} extratores, {over.Kinds} malhas de longe: {1000 / ms[0]:0} FPS com o teto, {1000 / ms[1]:0} sem ele ({ms[0] - ms[1]:0.0} ms)");
            Check(ms[0] - ms[1] < 4, "o teto custa menos de 4 ms na fábrica maior");
            g.StopWalking();
            yield return Wait(0.4f);
            Check(!Overhead.On && (g.rig.cam.cullingMask & 1 << FloorMirror.Ceiling) == 0, "de volta à vista de cima, o teto desaparece");
        }
    }
}
