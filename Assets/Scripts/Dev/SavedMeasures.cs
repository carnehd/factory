using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>
        /// Numa fábrica guardada (-autotest pasta com fabrica.json e maquinas.json -parte medidasguardadas): guardar e abrir não muda um número
        /// dos desenhos. No fim diz que máquinas recebem uma peça diferente da que se usou para as desenhar, e quanto muda o que fazem.
        /// </summary>
        IEnumerator Measured()
        {
            string All() => string.Join("\n", Game.I.grid.entities.OfType<Machine>().OrderBy(m => m.cells[0].x * 1000 + m.cells[0].y).Select(m => m.cells[0] + " " + JsonUtility.ToJson(m.bp)))
                + "\n" + string.Join("\n", Game.I.library.items.Select(b => JsonUtility.ToJson(b)));
            string first = All();
            var data = JsonUtility.FromJson<FactoryData>(System.IO.File.ReadAllText(System.IO.Path.Combine(folder, "fabrica.json")));
            int Here<T>() => Game.I.grid.entities.OfType<T>().Count();
            Check(Here<Machine>() == data.machines.Count && Here<LiftStation>() == data.lifts.Count && Here<BufferRack>() == data.racks.Count && Here<Crossover>() == data.crosses.Count,
                $"abre com tudo: {FactoryGrid.Levels} andares, {data.machines.Count} máquinas, {data.lifts.Count} elevadores, {data.racks.Count} pulmões, {data.crosses.Count} cruzamentos ({Here<Machine>()}, {Here<LiftStation>()}, {Here<BufferRack>()}, {Here<Crossover>()})");
            int machines = Game.I.grid.entities.OfType<Machine>().Count();
            for (int i = 1; i <= 3; i++)
            {
                var old = Game.I;
                old.Save(true);
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                while (!Game.I || Game.I == old) yield return null;
                yield return Wait(1);
                Game.I.hud.ShowHelp(false);
                Check(All() == first, $"guardar e abrir, volta {i}: as {machines} máquinas e os {Game.I.library.items.Count} desenhos ficam iguais");
            }
            var g = Game.I;
            g.SetSpeed(4);
            yield return Wait(25);
            Check(All() == first, "trabalhar também não muda os desenhos");
            string Cm(PartShape s) => s == null ? "nada" : string.Join(" × ", new[] { s.size.x, s.size.y, s.size.z }.Select(v => (v * 100).ToString("0.#"))) + " cm";
            foreach (var m in g.grid.entities.OfType<Machine>())
            {
                if (m.bp.IsBooth || m.bp.IsAssembler) continue;
                var drawn = PairPart.Input(m.bp, g.orders, g.library);
                var came = m.Core.came[0];
                PartShape Made(PartShape s) { foreach (var t in m.bp.steps) s = Processor.ApplyCached(s, t).main; return s; }
                string wish = Cm(Made(drawn));
                log.Add($"      {m.bp.name} {m.cells[0]}: desenhada com {Cm(drawn)} faz {wish}; " + (came == null ? "ainda não chegou nada" : $"chega {Cm(came)} e faz {Cm(Made(came))}" + (Cm(Made(came)) != wish ? "  <<< DIFERENTE" : "")));
            }
        }
    }
}
