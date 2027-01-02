using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O fim da linha com o rato (-autotest fim): pôr o contentor e a estante pela lista, e os botões dos menus deles.</summary>
    public sealed partial class AutoTest
    {
        IEnumerator GearClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            Vector2Int P(int x, int z) => new Vector2Int(x, z);
            string Says(string id) => string.Join(" ", Root.Q(id)?.Query<Label>().ToList().Select(l => l.text) ?? new string[0]);
            g.PlaceFeeder(new RawKind(RawForm.Cubo, Substance.Ferro), 60, P(5, 9), 1);
            g.PlaceBelts(Enumerable.Range(6, 4).Select(x => P(x, 9)).ToList(), true);
            g.PlaceFeeder(new RawKind(RawForm.Barra, Substance.Madeira), 30, P(5, 13), 1);
            g.PlaceBelts(Enumerable.Range(6, 4).Select(x => P(x, 13)).ToList(), true);
            g.PlaceBelts(Enumerable.Range(11, 3).Select(x => P(x, 13)).ToList(), true);
            g.PlaceBin(P(14, 13), 1);
            g.RefreshBelts();
            g.rig.LookAt(new Vector3(10, 0.4f, 9.5f), 11, 20, 50);
            yield return Wait(1);
            IEnumerator Put(string id, int x, int z)
            {
                g.hud.Reach(id);
                yield return Wait(0.6f);
                Shot("lista_" + id);
                yield return Wait(0.2f);
                yield return ClickUi(id);
                yield return Wait(0.3f);
                for (int i = 0; i < 4 && g.build.Rotation != 1; i++) { yield return Tap(Key.R); yield return Wait(0.15f); }
                yield return MoveTo(ScreenOf(P(x, z), 0));
                yield return Wait(0.4f);
                Shot("na_mao_" + id);
                yield return Wait(0.2f);
                yield return Click(ScreenOf(P(x, z), 0));
                yield return Wait(0.3f);
                for (int i = 0; i < 3 && g.build.Mode != BuildMode.Select; i++) { yield return Tap(Key.Escape); yield return Wait(0.3f); }
                Check(g.build.Mode == BuildMode.Select, "Esc larga-a");
            }
            yield return Put("machine-skip", 10, 9);
            var s = g.grid[P(10, 9)] as Skip;
            Check(s != null && s.rot == 1, "o contentor fica no fim do tapete");
            yield return Put("machine-offcuts", 10, 13);
            var r = g.grid[P(10, 13)] as OffcutRack;
            Check(r != null && r.rot == 1, "a estante fica no fim do tapete");
            if (s == null || r == null) yield break;
            g.SetSpeed(2);
            yield return Until(() => s.Count >= 6 && r.Count >= 3, 30);
            yield return Click(ScreenOf(P(10, 9), 0));
            yield return Wait(0.8f);
            Check(Seen(Root.Q("gear")) && Says("gear").Contains(" de 30 peças"), "um clique abre o menu do contentor: " + Says("gear"));
            Shot("contentor");
            yield return Wait(0.2f);
            yield return ClickUi("skip-call");
            yield return Wait(0.4f);
            Check(s.Waiting || s.Away, "«Levar já» chama a empilhadora");
            yield return Until(() => s.Away, 40);
            yield return Wait(0.6f);
            Shot("leva");
            yield return Until(() => s.Earned > 0, 60);
            yield return Wait(0.3f);
            Check(s.Earned > 0, $"e rende {s.Earned} €");
            Shot("vendida");
            yield return Until(() => !s.Away, 90);
            Check(!s.Away, "e volta vazio");
            yield return Tap(Key.Escape);
            yield return Wait(0.3f);
            yield return Click(ScreenOf(P(10, 13), 0));
            yield return Wait(0.8f);
            Check(Says("gear").Contains(" de 12 sobras") && Says("gear").Contains("madeira"), "o menu da estante: " + Says("gear"));
            Shot("estante");
            yield return Wait(0.2f);
            int before = r.Count;
            yield return ClickUi("rack-give");
            yield return Wait(0.5f);
            Check(r.Gives && Root.Q("rack-give").ClassListContains("on"), "«Devolver» fica ligado");
            var bin = (Factory.Bin)g.grid[P(14, 13)];
            yield return Until(() => bin.Gone > 1, 20);
            Check(bin.Gone > 1, "e as sobras saem pela frente");
            Shot("devolve");
            yield return Wait(0.2f);
        }
    }
}
