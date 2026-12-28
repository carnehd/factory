using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A Oficina à volta da máquina: cores do corte, tapetes, medidas, pedido fixo e peças de outras máquinas (-parte vista).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator ViewClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            string Dims() => string.Join(", ", Root.Q("ws-dims").Query<Label>().ToList().Where(Seen).Select(l => l.text));
            g.orders.Bring("Roda com eixo");
            g.hud.OpenOrders(0);
            yield return Wait(0.5f);
            yield return ClickUi("order-draw");
            yield return Wait(0.8f);
            Check(w.IsOpen && !w.Draft.IsAssembler && Dims().Split(new[] { ", " }, System.StringSplitOptions.None).Length == 3, "a peça que entra tem as três medidas: " + Dims());
            var belts = GameObject.Find("Oficina").transform.Find("Tapetes");
            Check(belts != null && belts.Cast<Transform>().Count(t => t.name == "Tapete realista") == 2, "um tapete de entrada e um de saída");
            Shot("vista_entrada");
            yield return Wait(0.3f);

            yield return ClickUi("tool-Lamina");
            yield return Wait(0.5f);
            Check(Dims().Split(',').Length >= 3, "cortada, mostra as medidas da que fica: " + Dims());
            Shot("vista_corte");
            yield return Wait(0.3f);
            w.Draft.steps[0].offcut = Offcut.Saida2;
            w.Draft.steps[0].pos = new Vector3(0.5f, 0.3f, 0.5f);
            w.Changed(true);
            yield return Wait(0.5f);
            Check(Dims().Split(new[] { " cm" }, System.StringSplitOptions.RemoveEmptyEntries).Length == 4, "aproveitadas as duas, a outra mostra a medida que é diferente: " + Dims());
            belts = GameObject.Find("Oficina").transform.Find("Tapetes");
            Check(belts.Cast<Transform>().Count(t => t.name == "Tapete realista") == 3, "a segunda saída também tem tapete");
            Shot("vista_duas");
            yield return Wait(0.3f);

            // Os componentes ficam à vista com um clique, numa lista estreita, e só o X os esconde.
            yield return ClickUi("ws-order");
            yield return MoveTo(new Vector2(Screen.width * 0.3f, Screen.height * 0.6f));
            yield return Wait(0.4f);
            Check(Seen(Root.Q("ws-want")) && Seen(Root.Q("ws-want-2")) && !Seen(Root.Q("ws-look")) && Root.Q("ws-want").worldBound.width < 150, "um clique no pedido abre a lista: o objeto e as duas peças");
            yield return ClickUi("ws-want-2");
            yield return Wait(0.6f);
            string Big() => string.Join(", ", Root.Q("ws-look").Query<Label>().ToList().Where(Seen).Select(l => l.text));
            Check(Seen(Root.Q("ws-look")) && Big().StartsWith("Eixo") && Big().Contains("38 cm") && Big().Contains("100 cm") && Big().Contains("Vem de: cilindro de madeira") && !Big().Contains("Ao juntar"), "clicar num componente abre-o em grande, com medidas e material: " + Big());
            Shot("vista_pedido");
            yield return Wait(0.3f);
            var cam = GameObject.Find("Peça em grande").GetComponentInChildren<Camera>();
            var piece = GameObject.Find("Peça em grande").transform.Find("Peça");
            Quaternion before = piece.localRotation;
            float far = -cam.transform.localPosition.z;
            Quaternion factoryCam = g.rig.cam.transform.rotation;
            var middle = ScreenOf(Root.Q("ws-look-view"));
            yield return Drag(middle, new Vector2(120 * Screen.height / 900f, 60), 10);
            Check(Quaternion.Angle(before, piece.localRotation) > 40, $"arrastar roda a peça ({Quaternion.Angle(before, piece.localRotation):0}°)");
            for (int i = 0; i < 4; i++) yield return Drag(middle, new Vector2(0, -130 * Screen.height / 900f), 8);
            Check(Vector3.Dot(piece.up, Vector3.up) < 0.95f, "e dá a volta em todas as direções");
            yield return Wheel(middle);
            yield return MoveTo(middle);
            yield return Wait(0.4f);
            Check(-cam.transform.localPosition.z < far * 0.8f && Quaternion.Angle(factoryCam, g.rig.cam.transform.rotation) < 0.5f, $"a roda do rato aproxima-a ({wheelSaid}{far:0.0} para {-cam.transform.localPosition.z:0.0}), e a máquina atrás não mexe");
            Shot("vista_rodada");
            yield return Wait(0.3f);
            yield return ClickUi("ws-look-reset");
            yield return Wait(0.2f);
            Check(Quaternion.Angle(before, piece.localRotation) < 1 && Mathf.Abs(-cam.transform.localPosition.z - far) < 0.01f, "o botão volta à vista do princípio");
            var at0 = Root.Q("ws-look").worldBound.position;
            var title = Root.Q("ws-look").Q(className: "ws-look-head");
            yield return Drag(ScreenOf(title), new Vector2(-200 * Screen.height / 900f, 0), 10);
            Check(Root.Q("ws-look").worldBound.x < at0.x - 150, "pega-se pelo título para a tirar da frente");
            yield return ClickUi("ws-material");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("ws-want")) && Seen(Root.Q("ws-look")), "e as duas continuam à vista enquanto se trabalha");
            yield return ClickUi("ws-look-close");
            yield return ClickUi("ws-want-close");
            yield return Wait(0.3f);
            Check(!Seen(Root.Q("ws-want")) && !Seen(Root.Q("ws-look")) && !cam.enabled, "o X de cada uma esconde-a");

            // Uma máquina que continua o trabalho de outra.
            var half = g.library.items.First(b => b.Kind == MachineKind.Braço && b.steps.Count == 1 && b.steps[0].type == ToolType.Lamina);
            // As duas peças de um corte aparecem as duas; a que vai para o lixo não.
            var was = (half.steps[0].offcut, half.steps[0].pos);
            (half.steps[0].offcut, half.steps[0].pos) = (Offcut.Saida2, new Vector3(0.5f, 0.3f, 0.5f));
            w.Select(0);
            yield return ClickUi("ws-material");
            yield return Wait(0.4f);
            PartShape a = PairPart.Final(half, g.orders, g.library), rest = PairPart.Final(half, g.orders, g.library, 0, 1);
            KeepShape(half);
            KeepShape(half, 1);
            yield return Unfold("ws-after-" + half.id);
            Check(Seen(Root.Q("ws-after-" + half.id)) && Seen(Root.Q("ws-after-" + half.id + "-1")) && rest != null && Mathf.Abs(a.volume - rest.volume) > 0.05f, $"guardadas as duas peças de um corte, a lista mostra as duas ({a.volume:0.00} e {rest?.volume:0.00})");
            Shot("vista_duas_pecas");
            yield return Wait(0.3f);
            yield return ClickUi("ws-after-" + half.id + "-1");
            yield return Wait(0.5f);
            Check(Dims().Contains($"{rest.size.y * 100:0} cm") && Root.Q("ws-after-" + half.id + "-1").ClassListContains("on") && !Root.Q("ws-after-" + half.id).ClassListContains("on"), "escolhe-se a segunda, e é ela que entra: " + Dims());
            yield return ClickUi("ws-undo");
            yield return ClickUi("ws-redo");
            yield return Wait(0.3f);
            Check(Dims().Contains($"{rest.size.y * 100:0} cm"), "desfazer e refazer não a trocam");
            var next = new MachineBlueprint { name = "Da sobra", after = half.id, afterOut = 1, steps = { new ToolStep { type = ToolType.Rotador, axis = 1, angle = 90 } } };
            var kept = JsonUtility.FromJson<MachineBlueprint>(JsonUtility.ToJson(next.Clone(false)));
            Check(Mathf.Abs(PairPart.Final(kept, g.orders, g.library).volume - rest.volume) < 0.01f, "guardada, continua a segunda peça");
            half.steps[0].offcut = Offcut.Lixo;
            w.Select(0);
            yield return ClickUi("ws-material");
            yield return Wait(0.3f);
            yield return Unfold("ws-after-" + half.id);
            Check(Root.Q("ws-after-" + half.id + "-1") != null, "mudar a máquina não mexe nas formas guardadas");
            (half.steps[0].offcut, half.steps[0].pos) = was;
            var made = PairPart.Final(half, g.orders, g.library);
            g.shapes.Remove(half.id);
            KeepShape(half);
            w.Select(-1);
            yield return ClickUi("ws-after-" + half.id);
            yield return Wait(0.6f);
            float tall = made.size.y * 100;
            Check(Dims().Contains($"{tall:0} cm"), $"a peça de \"{half.name}\" entra já cortada: {Dims()}");
            Shot("vista_continua");
            yield return Wait(0.3f);
            yield return ClickUi("ws-undo");
            yield return Wait(0.3f);
            yield return ClickUi("ws-redo");
            yield return Wait(0.3f);
            w.Draft.steps.Clear();
            w.Select(-1);
            yield return ClickUi("tool-Broca");
            yield return Wait(0.4f);
            w.Draft.name = "Segunda da linha";
            yield return ClickUi("ws-test");
            yield return Wait(0.5f);
            Shot("vista_teste_entrada");
            yield return Wait(3.2f);
            Shot("vista_teste_saida");
            yield return Wait(4);
            Check(w.Testing && GameObject.Find("Oficina").transform.childCount < 14, "o teste corre com as peças a andar nos tapetes");
            yield return ClickUi("ws-test");
            yield return Wait(0.3f);
            yield return ClickUi("ws-save");
            yield return Wait(0.6f);
            var mine = g.library.items.Find(b => b.name == "Segunda da linha");
            var end = mine != null ? PairPart.Final(mine, g.orders, g.library) : null;
            Check(mine != null && RealPiece.Find(mine.after)?.name == half.id && end != null && end.volume < made.volume, $"guardada, sabe que continua a forma guardada ({made.volume:0.00} passa a {end?.volume:0.00})");
            if (g.build.Mode != BuildMode.Select) g.build.SetMode(BuildMode.Select);
            g.OpenWorkshop(mine);
            yield return Wait(0.5f);
            Check(Root.Q("ws-after-" + half.id) == null || w.IsOpen, "abre outra vez");
            yield return ClickUi("ws-material");
            yield return Wait(0.4f);
            yield return Unfold("ws-after-" + half.id);
            Check(Root.Q("ws-after-" + half.id).ClassListContains("on") && Dims().Contains($"{tall:0} cm"), "e abre com a peça dela: " + Dims());
            g.CloseWorkshop(null);
            // A primeira não pode passar a continuar a segunda.
            g.OpenWorkshop(half);
            yield return Wait(0.4f);
            yield return ClickUi("ws-material");
            yield return Wait(0.3f);
            yield return Unfold("ws-after-" + mine.id);
            Check(Root.Q("ws-after-" + mine.id) == null, "uma máquina que não se guardou como forma não aparece");
            g.CloseWorkshop(null);

            foreach (var (kind, name) in new[] { (MachineKind.Montagem, "montagem"), (MachineKind.Forno, "forno"), (MachineKind.Pintura, "pintura") })
            {
                g.orders.Bring(kind == MachineKind.Forno ? "Copo" : "Roda com eixo");
                g.OpenWorkshop(null, null, kind == MachineKind.Montagem ? -1 : 0);
                yield return Wait(0.3f);
                if (kind == MachineKind.Pintura) yield return ClickUi("tool-Tinta");
                yield return Wait(0.7f);
                Check(w.Draft.Kind == kind, name + ": " + Dims());
                Shot("vista_" + name);
                yield return Wait(0.3f);
                yield return ClickUi("ws-test");
                yield return Wait(2.5f);
                Shot("vista_" + name + "_teste");
                yield return Wait(0.3f);
                yield return ClickUi("ws-test");
                g.CloseWorkshop(null);
                yield return Wait(0.2f);
            }
        }
    }
}
