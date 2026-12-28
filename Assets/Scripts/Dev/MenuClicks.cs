using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A barra da Oficina em cada material, as teclas e as máquinas antigas que usam ferramentas que saíram dela (-parte menumaterial).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator MenuByMaterial()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            string Bar() => string.Join(" ", Root.Query<Button>(className: "ws-tool").ToList().Select(b => b.name.Replace("tool-", "").Replace("kind-", "").Replace("closed-", "*").Replace(' ', '_')));
            string Steps() => string.Join(" ", w.Draft.steps.Select(s => s.type.ToString()));
            IEnumerator Hit(Key k)
            {
                InputSystem.QueueStateEvent(keys ??= InputSystem.AddDevice<Keyboard>("Teclado de teste"), new KeyboardState(k));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return null; yield return null;
            }

            g.orders.Bring("Meio bloco");
            yield return NewDesign();
            yield return Wait(0.6f);
            const string metal = "Lamina Broca Fresa Torno Prensa Rotador Dobrar *Rebarbar Polir Gravar Tinta join *Calandra *Carris *Reciclar";
            foreach (var (stuff, want) in new[]
                     {
                         ("Madeira", "Lamina Broca Fresa Torno Lixa Rotador *Gravar Tinta join *Carris"), ("Ferro", metal), ("Alumínio", metal),
                         ("Vidro", "Rotador Polir Gravar furnace through jet core Tinta join buy-Arrefecer buy-Reciclar")
                     })
            {
                yield return ClickUi("ws-material-" + stuff);
                yield return Wait(0.2f);
                yield return Unfold("tool-Rotador");
                yield return Wait(0.3f);
                Check(Bar().Split(' ').OrderBy(x => x).SequenceEqual(want.Split(' ').OrderBy(x => x)), $"{stuff}: {Bar()}");
                var all = Root.Query<Button>(className: "ws-tool").ToList();
                var keys = all.Select(b => b.Q<Label>("ws-key")?.text ?? "").Where(k => k != "");
                Check(keys.Count() > 7 && keys.Select(k => k == "0" ? 10 : int.Parse(k)).SequenceEqual(keys.Select(k => k == "0" ? 10 : int.Parse(k)).Distinct().OrderBy(k => k)), "as teclas seguem a ordem: " + string.Join("", keys));
                Rect screen = Root.worldBound, bar = Root.Q("ws-bar").worldBound;
                var tight = all.Where(b => b.Query<Label>().ToList().Last() is Label l && (l.worldBound.width > b.worldBound.width + 0.5f || l.text.Split('\n').Max(t => l.MeasureTextSize(t, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x) > b.worldBound.width + 0.5f)).Select(b => b.name).ToArray();
                Check(bar.xMin >= 0 && bar.xMax <= screen.width + 0.5f && Root.Q("ws-save").worldBound.xMax <= bar.xMax + 0.5f && tight.Length == 0, $"cabe no ecrã, de {bar.xMin:0} a {bar.xMax:0} em {screen.width:0}, apertados: {string.Join(" ", tight)}");
                foreach (var b in all.Where(b => b.name.StartsWith("closed-")).Select(b => b.name).ToArray()) yield return ClickUi(b);
                Check(w.Draft.steps.Count == 0 && all.Where(b => b.name.StartsWith("closed-")).All(b => b.tooltip.EndsWith("Ainda não abriu")), "as que têm cadeado não juntam nada e dizem o que farão");
                Shot("menu_" + stuff);
                yield return Wait(0.3f);
            }

            // As teclas, pela ordem que se vê.
            yield return ClickUi("ws-material-Madeira");
            yield return Wait(0.3f);
            foreach (var k in new[] { Key.Digit1, Key.Digit5, Key.Digit7, Key.Digit6 }) yield return Hit(k);
            Check(Steps() == "Lamina Lixa Rotador", "madeira, teclas 1, 5, 7 e 6: " + Steps());

            // Mudar de material nunca tira passos: os que não servem ficam, com o aviso.
            yield return ClickUi("ws-material");
            yield return Wait(0.2f);
            yield return ClickUi("ws-material-Ferro");
            yield return Wait(0.4f);
            Check(Steps() == "Lamina Lixa Rotador", "de madeira para ferro os passos ficam: " + Steps());
            yield return Hit(Key.Digit5);
            Check(Steps().Contains("Prensa") && w.Draft.steps.Count == 4, "ferro, tecla 5: " + Steps());
            yield return ClickUi("ws-material");
            yield return Wait(0.2f);
            yield return ClickUi("ws-material-Vidro");
            yield return Wait(0.4f);
            Check(w.Draft.steps.Count == 4 && !w.Draft.IsGlass, "para o vidro também ficam: " + Steps());
            yield return Hit(Key.Digit6);
            Check(!w.Draft.IsGlass, "a tecla 6 no vidro avisa antes de trocar de máquina");
            yield return Hit(Key.Digit6);
            yield return Wait(0.6f);
            Check(w.Draft.cell == MachineKind.Jato, "e à segunda vez troca para o jato de água");
            yield return ClickUi("ws-material");
            yield return Wait(0.2f);
            yield return ClickUi("ws-material-Madeira");
            Check(w.Draft.IsGlass, "do jato para a madeira, o primeiro clique só avisa");
            yield return ClickUi("ws-material-Madeira");
            yield return Wait(0.5f);
            Check(!w.Draft.IsGlass && w.Draft.steps.Count == 4, "o segundo volta ao braço, com os passos que tinha: " + Steps());
            g.CloseWorkshop(null);
            yield return Wait(0.4f);

            // Desenhos de antes, com ferramentas que já não estão na barra do material deles.
            g.ResizeWarehouse(24, 14);
            g.warehouse.Endless = true;
            int z = 4;
            foreach (var (type, of) in new[] { (ToolType.Prensa, Substance.Madeira), (ToolType.Lamina, Substance.Vidro), (ToolType.Broca, Substance.Vidro), (ToolType.Torno, Substance.Vidro) })
            {
                var b = new MachineBlueprint { name = type + " antiga", rawOf = of, glass = of == Substance.Vidro ? MachineBlueprint.Bought : null };
                b.steps.Add(new ToolStep { type = type, amount = 0.6f });
                g.library.items.Add(b);
                var m = g.PlaceMachine(b, new Vector2Int(8, z), 1);
                z += 2;
                g.OpenWorkshop(m.bp);
                yield return Wait(0.6f);
                // Um desenho abre com o material da encomenda, que aqui é madeira.
                if (of != Substance.Madeira)
                {
                    yield return ClickUi("ws-material");
                    yield return Wait(0.2f);
                    yield return ClickUi("ws-material-" + of);
                    yield return Wait(0.2f);
                    yield return ClickUi("ws-glass-chapa");
                    yield return Wait(0.3f);
                }
                bool opened = Steps() == type.ToString() && Root.Q("tool-" + type) == null;
                w.Select(0);
                yield return Wait(0.3f);
                yield return ClickUi("ws-test");
                yield return Wait(1);
                bool tests = w.Testing;
                Shot($"antiga_{type}_{of}");
                yield return Wait(0.3f);
                yield return ClickUi("ws-test");
                yield return Wait(0.2f);
                yield return ClickUi("tool-Rotador");
                yield return Wait(0.2f);
                Check(opened && tests && Steps() == type + " Rotador", $"{type} em {of}: abre, testa e edita-se, sem o botão na barra: {Steps()}");
                yield return ClickUi("ws-save");
                yield return Wait(0.3f);
                if (w.IsOpen) { yield return ClickUi("ws-save"); yield return Wait(0.3f); }
                Check(!w.IsOpen && m.bp.steps.Count == 2 && m.bp.steps[0].type == type && m.bp.rawOf == of, $"{type} em {of}: guarda-se com o passo antigo");
                if (w.IsOpen) g.CloseWorkshop(null);
                yield return Wait(0.3f);
            }
        }
    }
}
