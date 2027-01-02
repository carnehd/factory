using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Com o rato, numa cópia de uma fábrica com máquinas em cadeia (-parte formas): guardar sem sair da Oficina e escolher uma peça da lista das formas.</summary>
    public sealed partial class AutoTest
    {
        IEnumerator ShapeClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            yield return Wait(1.5f);
            var all = g.grid.entities.OfType<Machine>().ToList();
            Check(all.Count(m => m.Core.came[0] != null) == 0, "a fábrica abriu e ainda não passou nada");
            g.simSpeed = 8;
            yield return Until(() => all.TrueForAll(m => m.Core.came[0] != null && (m.bp.IsAssembler || m.Core.made.Count > 0)), 60);
            g.simSpeed = 0;
            var join = all.Find(m => m.bp.IsAssembler);
            var cut = all.Find(m => m.bp.Shapes);
            Check(join != null && join.Core.came[0] != null, "chegou uma peça à máquina de juntar");

            g.OpenWorkshop(cut.bp, cut);
            yield return Wait(0.8f);
            string name = cut.bp.name;
            w.Draft.name = name + " A";
            yield return ClickUi("ws-keep");
            yield return Wait(0.4f);
            Check(w.IsOpen && cut.bp.name == name + " A", "o botão de guardar guarda e fica na Oficina");
            int had = w.Draft.steps.Count;
            string first = w.Draft.steps[0].Key();
            yield return ClickUi("ws-frame-0");
            yield return Wait(0.4f);
            Shot("copiar");
            yield return Wait(0.3f);
            yield return ClickUi("ws-twin-0");
            yield return Wait(0.5f);
            Shot("copiado");
            yield return Wait(0.3f);
            Check(w.Draft.steps.Count == had + 1 && w.Selected == 1 && w.Draft.steps[1] != w.Draft.steps[0] && Mathf.Abs(w.Leaving.size.x - 0.25f) < 0.002f, $"o ícone copia o passo e escolhe a cópia: {w.Leaving.size.x * 100:0.0} cm");
            w.Draft.steps[1].pos.x = 0.75f;
            w.Changed(true);
            yield return Wait(0.4f);
            Check(w.Draft.steps[0].Key() == first, "mudar a cópia não muda o passo de onde veio");
            yield return ClickUi("ws-undo");
            yield return Wait(0.4f);
            Check(w.Draft.steps.Count == had, "voltar atrás tira a cópia");
            // Dividir em quatro: o primeiro corte tira 25 cm, e as duas cópias tiram outros 25 cada uma.
            w.Draft.steps[0].pos.x = 0.75f;
            w.Changed(true);
            yield return Wait(0.3f);
            yield return ClickUi("ws-frame-0");
            float one = w.Leaving.size.x;
            yield return ClickUi("ws-twin-0");
            yield return Wait(0.2f);
            float two = w.Leaving.size.x;
            yield return ClickUi("ws-twin-1");
            yield return Wait(0.3f);
            Check(Mathf.Abs(one - 0.75f) < 0.002f && Mathf.Abs(two - 0.5f) < 0.002f && Mathf.Abs(w.Leaving.size.x - 0.25f) < 0.002f, $"um corte e duas cópias dão 4 partes iguais: {one * 100:0}, {two * 100:0}, {w.Leaving.size.x * 100:0} cm");
            Shot("quatro");
            yield return Wait(0.3f);
            for (int k = 0; k < 12; k++) { yield return ClickUi("ws-twin-" + Mathf.Max(0, w.Selected)); yield return Wait(0.15f); }
            yield return Wait(0.4f);
            Shot("catorze_passos");
            yield return Wait(0.3f);
            Check(w.Draft.steps.Count == MachineBlueprint.MaxSteps, $"para nos {w.Draft.steps.Count} passos");
            yield return ClickUi("ws-exit");
            yield return Wait(0.4f);
            Check(!w.IsOpen, "a cruz sai");

            foreach (var b in g.library.items) KeepShape(b, 0, b.name);
            g.OpenWorkshop(join.bp, join);
            yield return Wait(0.8f);
            w.Pick(1);
            yield return Wait(0.8f);
            Shot("formas");
            yield return Wait(0.3f);
            yield return ClickUi("ws-pick-machines");
            yield return ClickUi("ws-seek-kept");
            yield return Wait(0.3f);
            var tiles = Root.Query<VisualElement>().ToList().Where(e => e.name != null && e.name.StartsWith("ws-from-") && Seen(e)).ToList();
            Check(tiles.Count >= 3, $"a lista mostra {tiles.Count} formas");
            var other = w.Offered.First(x => !RealPiece.Alike(x.made, w.Entering(0)));
            yield return ClickUi("ws-from-" + other.name);
            yield return Wait(0.5f);
            Check(RealPiece.Alike(w.Entering(0), other.made), "clicar numa forma põe essa peça na máquina");
            yield return ClickUi("ws-exit");
            yield return Wait(0.3f);

            // Guardar o jogo e voltar a ler: as formas ficam.
            g.Save(true);
            var d = JsonUtility.FromJson<FactoryData>(System.IO.File.ReadAllText(System.IO.Directory.GetFiles(Game.saveFolder, "fabrica.json", System.IO.SearchOption.AllDirectories).OrderByDescending(System.IO.File.GetLastWriteTime).First()));
            Check(d.seen.Count > 0 && d.machines.Count(m => m.passed != null && m.passed.Length > 0) == all.Count, $"o jogo guardou {d.seen.Count} formas diferentes de {all.Count} máquinas");
        }
    }
}
