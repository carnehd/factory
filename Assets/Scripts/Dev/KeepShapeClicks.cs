using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Guarda a forma que sai de uma máquina, como o botão da Oficina: é o que a põe na lista. Sem nome, fica com a identidade da máquina.</summary>
        static void KeepShape(MachineBlueprint b, int which = 0, string name = null)
        {
            var g = Game.I;
            if (PairPart.Final(b, g.orders, g.library, 0, which) is PartShape s && s.substance != Substance.Areia) g.shapes.Add(s, name ?? b.id + (which > 0 ? "-" + which : ""));
        }

        /// <summary>O botão Guardar forma, e a lista só com as guardadas (-parte guardarforma).</summary>
        IEnumerator KeepShapeClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            var w = g.workshop;
            string file = Path.Combine(Game.saveFolder, "formas.json");
            void Type(KeyCode k)
            {
                var box = Root.Q<TextField>("ws-shape-name");
                using var e = KeyDownEvent.GetPooled('\0', k, EventModifiers.None);
                e.target = box.Q(className: "unity-text-element") ?? box;
                typing = true;
                box.panel.visualTree.SendEvent(e);
                typing = false;
            }
            var bp = ReachTrial.Make("Tampo", 2, new ToolStep { type = ToolType.Lamina, tilt = 0, pos = new Vector3(0.5f, 0.3f, 0.5f), offcut = Offcut.Saida2 }, new ToolStep { type = ToolType.Broca, tilt = 0, pos = Vector3.one * 0.5f });
            g.library.Save(bp);
            g.OpenWorkshop(bp);
            yield return Wait(0.6f);
            yield return ClickUi("ws-material");
            yield return ClickUi("ws-other");
            yield return ClickUi("ws-seek-kept");
            yield return Wait(0.3f);
            VisualElement[] Cards() => Root.Q("ws-seek-grid").Query<Button>().ToList().Where(b => b.name.StartsWith("ws-after-")).ToArray();
            Check(Cards().Length == 0 && g.library.items.Count > 1, $"com {g.library.items.Count} máquinas desenhadas e nenhuma forma guardada, a lista está vazia");
            Shot("lista_vazia");
            yield return Wait(0.3f);

            yield return ClickUi("ws-frame-1");
            yield return Wait(0.4f);
            Check(Mathf.Abs(Root.Q("ws-own").worldBound.center.x - Root.Q("ws-frame-1").worldBound.center.x) < 1.6f && Root.Q("ws-own").Query<Label>().ToList().Count == 0, "os botões são só ícones, a meio do passo");
            Shot("botao");
            yield return Wait(0.3f);
            yield return ClickUi("ws-shape");
            yield return Wait(0.3f);
            var name = Root.Q<TextField>("ws-shape-name");
            Check(Seen(name) && name.value == "Tampo 2" && g.hud.Typing && !Seen(Root.Q("ws-shape-rest")), $"o botão pede o nome e já traz um: {name?.value}");
            Shot("nome");
            yield return Wait(0.3f);
            name.value = "Tampo furado";
            var made = w.Leaving;
            yield return ClickUi("ws-shape-ok");
            yield return Wait(0.3f);
            Check(g.shapes.List().Count == 1 && g.shapes.List()[0].name == "Tampo furado" && RealPiece.Alike(g.shapes.List()[0].shape, made) && Seen(Root.Q("ws-shape")) && File.Exists(file), "guarda a forma com esse nome, e os botões voltam");

            // O passo do corte faz duas peças: escolhe-se qual.
            yield return ClickUi("ws-frame-0");
            yield return ClickUi("ws-shape");
            yield return Wait(0.3f);
            yield return ClickUi("ws-shape-rest");
            yield return Wait(0.3f);
            Shot("sobra");
            yield return Wait(0.3f);
            Root.Q<TextField>("ws-shape-name").value = "Tampo furado";
            yield return ClickUi("ws-shape-ok");
            yield return Wait(0.3f);
            var two = g.shapes.List();
            Check(two.Count == 2 && two[0].name == "Tampo furado 2" && two[0].shape.volume > two[1].shape.volume, $"a sobra também se guarda, e um nome repetido leva um número: {two[0].name}, {two[0].shape.size.y * 100:0} cm de alto");
            yield return ClickUi("ws-shape");
            yield return Wait(0.3f);
            Type(KeyCode.Escape);
            yield return Wait(0.3f);
            Check(g.shapes.List().Count == 2 && Seen(Root.Q("ws-shape")) && w.IsOpen, "Esc não guarda");

            // Mudar a máquina não muda o que se guardou.
            w.Draft.steps[0].pos.y = 0.6f;
            w.Changed(true);
            g.CloseWorkshop(null);
            var read = new SavedShapes(file).List();
            Check(read.Count == 2 && RealPiece.Alike(read[1].shape, made), "o ficheiro lê-se de volta igual");

            // Noutra máquina, entra a forma guardada.
            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("ws-other");
            yield return ClickUi("ws-seek-kept");
            yield return Wait(0.4f);
            Check(Cards().Length == 2, $"em Guardadas por mim estão só essas ({Cards().Length})");
            yield return ClickUi("ws-after-Tampo furado");
            yield return Wait(0.5f);
            Check(RealPiece.Alike(w.Entering(0), made) && Root.Q("ws-after-Tampo furado").ClassListContains("on"), "clicar numa põe essa forma a entrar na máquina");
            Shot("lista");
            yield return Wait(0.3f);
            yield return ClickUi("ws-drop-Tampo furado");
            yield return Wait(0.3f);
            Check(Cards().Length == 2, "apagar pede um segundo clique");
            yield return ClickUi("ws-drop-Tampo furado");
            yield return Wait(0.3f);
            Check(Cards().Length == 1 && g.shapes.List().Count == 1 && RealPiece.Alike(w.Entering(0), made), "e apaga só da lista: a máquina que a usa fica como está");
            g.CloseWorkshop(null);

            // A máquina de juntar escolhe da mesma lista, e a forma dela também se guarda.
            g.OpenWorkshop(null);
            yield return Wait(0.4f);
            yield return ClickUi("kind-join");
            yield return Wait(0.4f);
            yield return ClickUi("ws-pair-2");
            yield return ClickUi("ws-pick-machines");
            yield return Wait(0.3f);
            yield return ClickUi("ws-from-Tampo furado 2");
            yield return Wait(0.4f);
            Check(RealPiece.Alike(w.Entering(1), two[0].shape), "na de juntar, a forma guardada é a peça 2");
            yield return ClickUi("ws-frame-0");
            yield return Wait(0.3f);
            yield return ClickUi("ws-shape");
            yield return Wait(0.3f);
            Type(KeyCode.Return);
            yield return Wait(0.3f);
            Check(w.IsOpen && g.shapes.List().Count == 2, $"Enter guarda a peça montada: {g.shapes.List()[0].name}");
            Shot("juntar");
            yield return Wait(0.3f);
            g.CloseWorkshop(null);
        }
    }
}
