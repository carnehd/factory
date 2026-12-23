using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A coluna dos Pedidos, com o rato e o teclado de quem joga (-parte coluna).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator OrderClicks()
        {
            var g = Game.I;
            var hud = g.hud;
            var book = g.orders;
            if (keys == null) keys = InputSystem.AddDevice<Keyboard>("Teclado de teste");
            IEnumerator Hit(Key k)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(k));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Wait(0.35f);
            }
            string Name() => Root.Q("orders-hero")?.Q<Label>(className: "orders-name")?.text ?? "";
            string Foot() => Root.Q("orders") is VisualElement v ? string.Join(" | ", v.Q(className: "orders-foot").Query<Label>().ToList().Concat(v.Q(className: "orders-foot").Query<Button>().ToList().Cast<TextElement>()).Select(l => l.text).Where(t => !string.IsNullOrEmpty(t))) : "";
            string Tile(int i) => Root.Q("order-tile-" + i)?.userData as string;
            // Nada pode sair da coluna nem ficar cortado por baixo dela.
            void Fits(string when)
            {
                var box = Root.Q("orders").worldBound;
                var foot = Root.Q("orders").Q(className: "orders-foot").worldBound;
                var over = Root.Q("orders").Query<VisualElement>().ToList().Where(e => Seen(e) && !e.ClassListContains("orders-view") && e.GetFirstAncestorOfType<Scroller>() == null && e.GetFirstAncestorOfType<ScrollView>()?.ClassListContains("orders-row") != true && (e.worldBound.xMax > box.xMax + 1 || e.worldBound.xMin < box.xMin - 1)).Select(e => e.name + "." + string.Join(".", e.GetClasses())).ToList();
                var cut = Root.Q("orders").Query<Label>().ToList().Where(l => Seen(l) && l.resolvedStyle.whiteSpace == WhiteSpace.NoWrap && l.resolvedStyle.textOverflow != TextOverflow.Ellipsis && l.text != "" && l.worldBound.width + 1.5f < l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x).Select(l => l.text).ToList();
                float bar = Root.Q("bar-factory").worldBound.yMin;
                Check(over.Count == 0 && cut.Count == 0 && box.yMax <= bar && box.xMax <= Root.worldBound.width && (ReferenceEquals(foot, null) || foot.yMax <= box.yMax + 1),
                    $"{when}: tudo cabe na coluna ({box.width:0} × {box.height:0}, até {box.yMax:0} de {Root.worldBound.height:0}) {string.Join(", ", over.Take(3))} {string.Join(", ", cut.Take(3))}");
            }

            g.simSpeed = 1;
            yield return Hit(Key.P);
            Check(hud.OrdersOpen && hud.Opened == Hud.Window.None && !Seen(Root.Q("order-card")), "P abre a coluna, e o cartão do pedido esconde-se");
            long steps = g.Steps;
            yield return Wait(0.6f);
            Check(g.Steps > steps, "o jogo não para");
            string now = book.Current.title;
            Check(Tile(0) == now && Name() == now && Root.Q("orders-tab-2") == null, $"a fila começa no pedido atual: {Name()}, e só há Pedido e Feitos");
            Fits("pedido simples");
            Shot("coluna_pedido");
            yield return Wait(0.3f);
            g.simSpeed = 0;

            // Passar o rato mostra, sem mudar; um clique deixa ficar.
            string next = Tile(1);
            yield return MoveTo(ScreenOf(Root.Q("order-tile-1")));
            yield return Wait(0.5f);
            Check(Name() == next && book.Current.title == now && Foot().Contains("Começa quando"), $"com o rato em cima mostra {Name()}, sem mudar o pedido");
            yield return MoveTo(ScreenOf(Root.Q("orders-hero")));
            yield return Wait(0.6f);
            Check(Name() == now, "ao sair volta o atual: " + Name());
            yield return ClickUi("order-tile-1");
            yield return MoveTo(ScreenOf(Root.Q("orders-hero")));
            yield return Wait(0.5f);
            Check(Name() == next && book.Current.title == now, "um clique deixa-o à vista, e o pedido continua a ser o mesmo");
            yield return ClickUi("order-tile-0");
            yield return Wait(0.3f);
            yield return ClickUi("orders-measure");
            yield return Wait(0.6f);
            Check(Seen(Root.Q("orders-sizes")) && Root.Q("orders-sizes").Query<Label>(className: "ws-view-size").ToList().Count == 3, "Medidas: de frente, de lado e de cima");
            yield return ClickUi("orders-ask");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("orders-how")) && Root.Q<Label>("orders-how").text.StartsWith(book.Current.hint), "o ? diz como se faz: " + Root.Q<Label>("orders-how")?.text);
            Fits("medidas e ajuda");
            Shot("coluna_medidas");
            yield return Wait(0.3f);
            yield return ClickUi("orders-measure");
            float end = Root.Q<ScrollView>(className: "orders-row").horizontalScroller.highValue;
            for (int i = 0; i < 12 && Root.Q<ScrollView>(className: "orders-row").scrollOffset.x < end - 4; i++) { yield return ClickUi("orders-more"); yield return Wait(0.05f); }
            yield return Wait(0.2f);
            Check(end > 500 && Root.Q<ScrollView>(className: "orders-row").scrollOffset.x >= end - 4, "a seta chega ao fim da fila");
            yield return ClickUi("orders-more");
            yield return Wait(0.2f);
            Check(Root.Q<ScrollView>(className: "orders-row").scrollOffset.x < 1, "e no fim volta ao princípio");

            // Material: encomendar, e pôr estante quando não há.
            Dev.GameCheck.SetMoney(5000);
            var raw = book.Current.raw;
            foreach (var s in g.warehouse.shelves.Where(s => s.kind == raw).ToArray()) g.RemoveEntity(s);
            yield return Wait(0.5f);
            Check(Seen(Root.Q("order-shelf-" + raw)) && Root.Q("order-raw") == null, "sem estante, o botão é Pôr estante");
            yield return ClickUi("order-shelf-" + raw);
            yield return Wait(0.4f);
            Check(!hud.OrdersOpen && g.build.Mode == BuildMode.Shelf && hud.Picked == raw, "e fica com a estante na mão");
            g.build.SetMode(BuildMode.Select);
            void Rack(RawKind k)
            {
                g.warehouse.FindSpot(out var spot, out int rot);
                Dev.GameCheck.SetMoney(9000);
                Check(g.PlaceShelf(k, spot, rot) != null, "estante de " + RawLoad.Name(k));
                Dev.GameCheck.SetMoney(5000);
            }
            Rack(raw);
            book.Bring("Disco");
            raw = book.Current.raw;
            Rack(raw);
            yield return ClickUi("order-card");
            yield return Wait(0.5f);
            Check(hud.OrdersOpen, "o cartão também abre a coluna");
            Fits("com material em falta");
            Shot("coluna_encomendar");
            yield return Wait(0.3f);
            int money = g.Money, coming = g.warehouse.Outside(raw);
            yield return ClickUi("order-raw");
            yield return Wait(0.5f);
            Check(g.warehouse.Outside(raw) == coming + 12 && money - g.Money == Balance.RawTotal(raw, 12) && Root.Q("order-raw") == null, $"encomenda um camião: 12 peças por {money - g.Money} €, e o botão desaparece");
            Shot("coluna_material");
            yield return Wait(0.3f);

            // Já há máquina: ir até ela. O exemplo faz meios blocos.
            book.Bring("Meio bloco");
            yield return Wait(1);
            Check(Seen(Root.Q("order-see")) && Foot().Contains("Outra máquina"), "com máquina feita, mostra Ver a máquina: " + Foot());
            yield return ClickUi("order-see");
            yield return Wait(0.6f);
            Check(!hud.OrdersOpen && hud.Shown is Machine, "a coluna fecha e a máquina fica escolhida");
            yield return Hit(Key.P);
            hud.ShowCard(g.grid.entities.OfType<Machine>().First());
            yield return Wait(0.5f);
            Check(hud.OrdersOpen && Root.Q("ring").worldBound.xMin <= Root.worldBound.width - 589, $"os botões à volta da máquina não passam para baixo da coluna ({Root.Q("ring").worldBound.xMin:0})");
            Shot("coluna_com_maquina");
            yield return Wait(0.3f);
            hud.ShowCard(null);
            yield return Drawer(1);
            Check(hud.OrdersOpen && hud.DrawerOpen, "pode estar aberta ao mesmo tempo que a Fábrica");
            yield return MoveTo(ScreenOf(Root.Q("bar-machines")));
            yield return Wait(0.7f);
            Fits("com uma faixa aberta");
            Shot("coluna_com_fabrica_e_faixa");
            yield return Wait(0.3f);
            // Com o rato na barra, a faixa voltava a abrir.
            yield return MoveTo(new Vector2(Screen.width * 0.45f, Screen.height * 0.5f));
            yield return Wait(0.4f);
            yield return Hit(Key.Escape);
            if (hud.OrdersOpen) yield return Hit(Key.Escape);
            if (hud.OrdersOpen) yield return Hit(Key.Escape);
            Check(!hud.OrdersOpen, "Esc fecha a coluna");
            if (hud.DrawerOpen) yield return Hit(Key.F);
            if (hud.MenuOpen) hud.ShowMenu(false);

            // Um projeto: as quatro peças num quadro só, cada uma com o seu preço.
            book.Bring("Foguetão: aleta");
            yield return Hit(Key.P);
            yield return Wait(0.6f);
            Check(Tile(0) == "Foguetão" && Name() == "Foguetão: aleta" && Root.Q("order-part-3") != null && Root.Q("order-part-4") == null, "o foguetão é um quadro só, com as quatro peças: " + Name());
            yield return ClickUi("order-part-3");
            yield return Wait(0.4f);
            Check(Name() == "Foguetão: nariz" && Root.Q("order-draw") == null, "ver outra peça do foguetão: " + Name() + ", " + Foot());
            Fits("foguetão");
            Shot("coluna_foguetao");
            yield return Wait(0.3f);

            // Duas peças para juntar: desenhar uma delas já com o material certo.
            book.Bring("Roda com eixo");
            yield return Wait(0.6f);
            Check(Name() == "Roda com eixo" && Foot().Contains("Desenhar roda"), "num pedido para montar, começa pela primeira peça que falta: " + Foot());
            Shot("coluna_montar");
            yield return Wait(0.3f);
            yield return ClickUi("order-part-1");
            yield return ClickUi("orders-ask");
            yield return Wait(0.4f);
            Check(Name() == "Eixo" && (Root.Q<Label>("orders-how")?.text.Contains("lado do braço") ?? false), "a peça 2 diz de que lado entra: " + Root.Q<Label>("orders-how")?.text);
            yield return ClickUi("order-draw");
            yield return Wait(0.6f);
            Check(g.workshop.IsOpen && !g.workshop.Draft.IsAssembler && !hud.OrdersOpen, "Desenhar eixo abre a Oficina no braço, e não na montagem");
            g.CloseWorkshop(null);
            book.Bring("Vidro de janela");
            yield return Hit(Key.P);
            yield return ClickUi("order-draw");
            yield return Wait(0.5f);
            Check(g.workshop.IsOpen && g.workshop.Draft.IsFurnace, "um pedido de vidro abre no forno");
            g.CloseWorkshop(null);

            // Encomenda simples: ver, aceitar e voltar.
            yield return Hit(Key.P);
            string waiting = book.Current.title;
            int last = Root.Query<Button>(className: "order-tile").ToList().Count - 1;
            yield return ClickUi("order-tile-" + last);
            yield return Wait(0.4f);
            Check(Name() == OrderBook.SimpleTitle && book.Current.title == waiting && Seen(Root.Q("order-simple")), "a encomenda simples é o último quadro: " + Foot());
            yield return ClickUi("order-simple");
            yield return Wait(0.5f);
            Check(book.Current == book.simple && Tile(0) == OrderBook.SimpleTitle && Root.Q("order-raw") == null, "aceita-se com um botão, e o material vem incluído");
            Fits("encomenda simples");
            Shot("coluna_simples");
            yield return Wait(0.3f);
            yield return ClickUi("order-skip");
            yield return Wait(0.4f);
            Check(book.Current.title == waiting, "Voltar aos outros traz o pedido que estava à espera");
            yield return ClickUi("order-skip");
            yield return Wait(0.4f);
            Check(book.Current.title != waiting && Name() == book.Current.title, "Passar à frente passa ao seguinte: " + Name());

            // Em dívida: só o que falta, e a razão à vista.
            Dev.GameCheck.SetMoney(-200);
            yield return Wait(0.6f);
            Fits("em dívida");
            Shot("coluna_divida");
            yield return Wait(0.3f);
            Dev.GameCheck.SetMoney(5000);

            // Trazer um pedido de volta tira-o dos feitos: põem-se aqui três.
            foreach (var o in book.Upcoming.Take(3).ToArray()) book.done.Add(o);
            yield return Wait(0.4f);
            yield return ClickUi("orders-tab-1");
            yield return Wait(1);
            Check(Root.Q("order-done-0") != null && Seen(Root.Q("order-done-" + (book.done.Count - 1))), $"Feitos mostra os {book.done.Count} pedidos acabados");
            Shot("coluna_feitos");
            yield return Wait(0.3f);
            yield return ClickUi("orders-close");
            yield return Wait(0.2f);
            Check(!hud.OrdersOpen && Seen(Root.Q("order-card")), "o X fecha, e o cartão do pedido volta");
        }
    }
}
