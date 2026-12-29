using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O ecrã de jogo com os sete cartões (-parte ecra): cada botão e tecla de antes abre o mesmo, e tudo cabe.</summary>
    public sealed partial class AutoTest
    {
        /// <summary>As letras que se veem mais pequenas do que as dos cartões de baixo, ou cortadas em altura.</summary>
        List<string> Letters()
        {
            var bad = new List<string>();
            foreach (var l in Root.Query<TextElement>().ToList().Where(l => Seen(l) && !string.IsNullOrWhiteSpace(l.text)))
            {
                if (l.resolvedStyle.fontSize < 15.9f) bad.Add($"pequeno \"{l.text}\" {l.resolvedStyle.fontSize:0.#}");
                float tall = l.MeasureTextSize(l.text, l.contentRect.width + 0.5f, VisualElement.MeasureMode.AtMost, 0, VisualElement.MeasureMode.Undefined).y;
                if (l is Label && tall > l.layout.height + 1.5f) bad.Add($"baixo \"{l.text}\" {tall:0} em {l.layout.height:0}");
            }
            return bad;
        }

        IEnumerator LayoutClicks()
        {
            var g = Game.I;
            var hud = g.hud;
            keys ??= InputSystem.AddDevice<Keyboard>("Teclado de teste");
            IEnumerator Hit(Key k)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(k));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Wait(0.3f);
            }
            IEnumerator Away() { yield return MoveTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.7f)); yield return Wait(0.35f); }
            IEnumerator Clean()
            {
                g.build.SetMode(BuildMode.Select);
                hud.Open(Hud.Window.None); hud.CloseOrders(); hud.ShowCard(null); hud.ShowMenu(false);
                if (hud.DrawerOpen) hud.ToggleFactory();
                yield return Away();
                if (Seen(Root.Q("strip"))) yield return Hit(Key.Escape);
            }
            bool On(string id) => Root.Q(id).ClassListContains("on");
            string Said(string id) => Root.Q(id).Q<Label>(className: "card-name").text;
            Rect Of(string id) => Root.Q(id).worldBound;
            Rect all = Root.worldBound;
            // Quanto do ecrã está tapado por painéis, numa grelha de pontos.
            float Covered()
            {
                int hit = 0, n = 0;
                for (int x = 0; x < 160; x++)
                    for (int y = 0; y < 90; y++, n++)
                    {
                        var p = Root.panel.Pick(new Vector2((x + 0.5f) / 160 * all.width, (y + 0.5f) / 90 * all.height));
                        if (p != null && p != Root && p != Root.panel.visualTree && !p.ClassListContains("cards")) hit++;
                    }
                return 100f * hit / n;
            }
            // Um texto cortado, ou alguma coisa por cima dos cartões ou fora do ecrã.
            void Fits(string when)
            {
                float cards = Of("bar-machines").yMin;
                var bad = new List<string>();
                foreach (var l in Root.Query<Label>().ToList().Where(l => Seen(l) && l.text != "" && l.resolvedStyle.whiteSpace == WhiteSpace.NoWrap && l.GetFirstAncestorOfType<ScrollView>() == null))
                {
                    var size = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    if (size.x > l.contentRect.width + 1.5f) bad.Add($"cortado \"{l.text}\"");
                    // Uma letra que não carregou mede zero e não se vê.
                    if (size.x < l.text.Trim().Length * 2) bad.Add($"invisível \"{l.text}\"");
                }
                // Nenhuma letra é mais pequena do que as dos cartões de baixo, nem fica cortada em altura.
                bad.AddRange(Letters());
                var boxes = new[] { "rail-accounts", "order-card", "side", "menu-open", "orders", "strip" }.Select(n => Root.Q(n)).Concat(Root.Query(className: "drawer").ToList()).Concat(Root.Query(className: "about").ToList())
                    .Concat(Root.Query(className: "options").ToList()).Concat(Root.Query(className: "window").ToList()).Concat(Root.Query(className: "warn-card").ToList()).Concat(Root.Query(className: "menu").Where(m => m.ClassListContains("panel")).ToList()).Where(Seen).ToList();
                foreach (var b in boxes)
                {
                    var r = b.worldBound;
                    if (r.xMin < 0 || r.yMin < 0 || r.xMax > all.width + 0.5f || r.yMax > cards + 0.5f) bad.Add($"{b.name}.{string.Join(".", b.GetClasses().Skip(1).Take(3))} até {r.xMax:0}, {r.yMax:0}");
                    foreach (var c in boxes)
                        if (c != b && boxes.IndexOf(c) > boxes.IndexOf(b) && !b.Contains(c) && !c.Contains(b))
                        {
                            float w = Mathf.Min(r.xMax, c.worldBound.xMax) - Mathf.Max(r.xMin, c.worldBound.xMin), h = Mathf.Min(r.yMax, c.worldBound.yMax) - Mathf.Max(r.yMin, c.worldBound.yMin);
                            if (w > 1 && h > 1) bad.Add($"{b.name}.{b.GetClasses().Last()} por cima de {c.name}.{c.GetClasses().Last()}");
                        }
                    // Um painel que esconde o fim do que tem dentro.
                    if (!(b is Button) && b.resolvedStyle.display != DisplayStyle.None)
                        foreach (var k in b.Children()) if (Seen(k) && k.resolvedStyle.position == Position.Relative && k.worldBound.yMax > r.yMax + 1) bad.Add($"{b.GetClasses().Last()} corta {k.GetClasses().FirstOrDefault()}");
                }
                Check(bad.Count == 0, $"{when}: cabe tudo, sem cortes nem painéis por cima uns dos outros {string.Join("; ", bad.Take(12))}");
            }

            Dev.GameCheck.SetMoney(100000000);
            yield return Clean();
            string[] ids = { "bar-machines", "bar-belts", "bar-store", "bar-space", "bar-orders", "bar-material", "bar-more" };
            Check(string.Join(" ", ids.Select(Said)) == "Máquinas Tapetes Armazém Espaço Pedidos Material Mais" && ids.All(i => !On(i)), "os sete cartões, nenhum aberto: " + string.Join(" ", ids.Select(Said)));
            Check(Mathf.Abs(Of(ids[0]).xMin - (all.width - Of(ids[6]).xMax)) < 2 && Mathf.Abs(Of("order-card").center.x - all.width / 2) < 2, "os cartões e o pedido estão ao meio");
            Check(Root.Q("order-card").Q<Label>(className: "order-count").text == $"{g.orders.Current.delivered} de {g.orders.Current.quantity}", "pedido: " + Root.Q("order-card").Q<Label>(className: "order-count").text);
            Fits("fechado");
            log.Add($"      tapado sem nada aberto: {Covered():0.0} %");
            Shot("ecra_fechado");
            yield return Wait(0.3f);

            // Cada cartão, com o rato e com a tecla.
            string[] first = { "open-workshop", "belt-0", "rail-material", "mode-space" };
            for (int i = 0; i < 4; i++)
            {
                yield return Clean();
                yield return Click(ScreenOf(Root.Q(ids[i])));
                yield return Wait(0.3f);
                bool mouse = Seen(Root.Q(first[i])) && On(ids[i]);
                Fits(Said(ids[i]) + " aberto");
                if (i < 2) log.Add($"      tapado com {Said(ids[i])} aberto: {Covered():0.0} %");
                Shot("ecra_" + ids[i]);
                yield return Wait(0.3f);
                yield return Clean();
                yield return Hit(Key.Digit1 + i);
                bool key = Seen(Root.Q(first[i])) && On(ids[i]);
                if (i == 1) key &= g.build.Mode == BuildMode.Belt;
                yield return Clean();
                yield return MoveTo(ScreenOf(Root.Q(ids[i])));
                yield return Wait(0.35f);
                bool over = Seen(Root.Q(first[i]));
                yield return Away();
                Check(mouse && key && over && !Seen(Root.Q("strip")), $"{i + 1} {Said(ids[i])}: abre com o clique ({mouse}), a tecla ({key}) e o rato por cima ({over}), e fecha ao sair");
            }

            yield return Clean();
            yield return Click(ScreenOf(Root.Q("bar-orders")));
            yield return Wait(0.4f);
            Check(hud.OrdersOpen && On("bar-orders"), "5 Pedidos abre a coluna");
            Fits("Pedidos aberto");
            log.Add($"      tapado com Pedidos aberto: {Covered():0.0} %");
            Shot("ecra_pedidos");
            yield return Wait(0.3f);
            yield return Hit(Key.Digit5);
            bool shut = !hud.OrdersOpen && !On("bar-orders");
            yield return Hit(Key.P);
            bool p = hud.OrdersOpen;
            yield return Hit(Key.P);
            yield return ClickUi("order-card");
            hud.Toast("Mensagem de ensaio, com os pedidos abertos.", false);
            yield return Wait(0.3f);
            Check(!Root.Query(className: "warn-card").ToList().Where(Seen).Any(c => c.worldBound.Overlaps(Root.Q(className: "toast").worldBound)), "com os pedidos abertos, a mensagem não tapa os avisos");
            Shot("ecra_mensagem");
            yield return Wait(0.3f);
            yield return Wait(0.3f);
            Check(shut && p && hud.OrdersOpen, "a tecla 5 fecha-a; P e o pedido em cima também a abrem");

            yield return Clean();
            yield return Click(ScreenOf(Root.Q("bar-material")));
            yield return Wait(0.4f);
            Check(hud.Opened == Hud.Window.Material && On("bar-material"), "6 Material abre a página de encomendar");
            Fits("Material aberto");
            log.Add($"      tapado com Material aberto: {Covered():0.0} %");
            Shot("ecra_material");
            yield return Wait(0.3f);
            yield return Hit(Key.Digit6);
            shut = hud.Opened == Hud.Window.None;
            yield return Hit(Key.Digit6);
            Check(shut && hud.Opened == Hud.Window.Material, "a tecla 6 fecha e abre");

            // Mais: tudo o que não tem cartão.
            yield return Clean();
            yield return Click(ScreenOf(Root.Q("bar-more")));
            yield return Wait(0.3f);
            Check(new[] { "mode-move", "mode-delete", "bar-factory", "rail-upgrades" }.All(n => Seen(Root.Q(n))) && On("bar-more"), "7 Mais: Mover, Apagar, Fábrica e Melhorias");
            Fits("Mais aberto");
            log.Add($"      tapado com Mais aberto: {Covered():0.0} %");
            Shot("ecra_mais");
            yield return Wait(0.3f);
            yield return ClickUi("mode-move");
            yield return Wait(0.2f);
            Check(g.build.Mode == BuildMode.Move && Said("bar-more") == "Mover" && On("bar-more"), "Mover: fica na mão, e o cartão diz " + Said("bar-more"));
            yield return Hit(Key.M);
            bool let = g.build.Mode == BuildMode.Select && Said("bar-more") == "Mais";
            yield return Hit(Key.M);
            Check(let && g.build.Mode == BuildMode.Move, "a tecla M larga e pega");
            yield return Clean();
            yield return ClickUi("mode-delete");
            yield return Wait(0.2f);
            bool del = g.build.Mode == BuildMode.Delete && Said("bar-more") == "Apagar";
            yield return Away();
            Shot("ecra_apagar");
            yield return Wait(0.3f);
            yield return Hit(Key.X);
            let = g.build.Mode == BuildMode.Select;
            yield return Hit(Key.X);
            Check(del && let && g.build.Mode == BuildMode.Delete, "Apagar, no cartão e com a tecla X");
            yield return Clean();
            yield return ClickUi("bar-factory");
            yield return Wait(0.4f);
            Check(hud.DrawerOpen && On("bar-more"), "Fábrica abre do Mais");
            Fits("Fábrica aberta");
            log.Add($"      tapado com Fábrica aberta: {Covered():0.0} %");
            Shot("ecra_fabrica");
            yield return Wait(0.3f);
            yield return Hit(Key.F);
            Check(!hud.DrawerOpen, "a tecla F fecha-a");
            yield return ClickUi("rail-upgrades");
            yield return Wait(0.4f);
            Check(hud.Opened == Hud.Window.Upgrades, "Melhorias abre do Mais");
            Fits("Melhorias aberta");
            Shot("ecra_melhorias");
            yield return Wait(0.3f);
            yield return Clean();
            yield return Hit(Key.Digit7);
            Check(Seen(Root.Q("mode-move")), "a tecla 7 abre o Mais");

            // Em cima.
            yield return Clean();
            yield return ClickUi("rail-accounts");
            yield return Wait(0.4f);
            Check(hud.Opened == Hud.Window.Accounts, "o dinheiro abre as Contas");
            Fits("Contas aberta");
            Shot("ecra_contas");
            yield return Wait(0.3f);
            yield return Clean();
            foreach (int v in new[] { 0, 2, 4, 1 })
            {
                yield return ClickUi("speed-" + v);
                yield return Wait(0.1f);
                Check(g.simSpeed == v, $"velocidade {v}x");
            }
            yield return ClickUi("menu-open");
            yield return Wait(0.3f);
            Check(hud.MenuOpen, "a roda dentada abre o menu");
            Fits("menu aberto");
            Shot("ecra_menu");
            yield return Wait(0.3f);
            yield return Clean();
            yield return ClickUi("level-more");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Space, "o + dos níveis começa a compra de outro nível");
            yield return Away();
            Fits("a comprar um nível");
            Shot("ecra_nivel");
            yield return Wait(0.3f);

            // Um clique num cartão, ou entre dois, não chega à fábrica.
            yield return Clean();
            int count = g.grid.entities.Count;
            g.build.SetMode(BuildMode.Belt);
            foreach (var at in new[] { Of("bar-orders").center, new Vector2(Of("bar-store").xMax + 8, Of("bar-store").center.y), Of("side").center, Of("order-card").center })
            {
                g.build.SetMode(BuildMode.Belt);
                yield return Click(new Vector2(at.x / all.width * Screen.width, (1 - at.y / all.height) * Screen.height));
                yield return Wait(0.15f);
            }
            Check(g.grid.entities.Count == count, "os cliques nos cartões, entre eles e em cima não põem nada na fábrica");

            // Avisos: muitos de uma vez, sozinhos e com tudo o resto aberto.
            yield return Clean();
            foreach (var s in g.warehouse.shelves.ToArray()) g.RemoveEntity(s);
            Dev.GameCheck.SetMoney(100000000);
            var kinds = new[] { Substance.Madeira, Substance.Ferro, Substance.Alumínio }.SelectMany(m => new[] { RawForm.Cubo, RawForm.Chapa }.Select(f => new RawKind(f, m))).ToArray();
            int n0 = 0;
            // Entradas sem estante do material delas: um aviso cada uma.
            g.ResizeWarehouse(24, 14);
            int made = 0;
            for (int z = 1; z < FactoryGrid.Height && made < 10; z += 2)
                for (int x = 1; x < FactoryGrid.Width && made < 10; x += 4)
                    if (g.PlaceDock(new RawKind(Warehouse.Forms[made % 7], Warehouse.Materials[made % 3]), new Vector2Int(x, z), 1) != null) made++;
            foreach (var k in kinds) if (g.warehouse.FindSpot(out var spot, out int rot) && g.PlaceShelf(k, spot, rot) != null) n0++;
            yield return Wait(0.8f);
            int cards0 = Root.Query(className: "warn-card").ToList().Count(Seen);
            var column = Root.Query(className: "warn-card").ToList().Where(Seen).Select(c => c.worldBound).ToList();
            int warned = column.Count - (Seen(Root.Q("alert-more")) ? 1 : 0);
            Check(warned == 4 && Seen(Root.Q("alert-more")) && column.All(c => c.xMin > all.width * 0.75f && c.xMax <= all.width && c.yMin >= Of("side").yMax - 1) && column.Zip(column.Skip(1), (a, b) => b.yMin >= a.yMax).All(o => o), $"{warned} avisos em coluna à direita, por baixo do relógio, e o botão com os outros ({n0} estantes vazias)");
            Fits("com avisos");
            log.Add($"      tapado com {cards0} avisos: {Covered():0.0} %");
            Shot("ecra_avisos");
            yield return Wait(0.3f);
            hud.Toast("Mensagem de ensaio, para ver onde cai.", false);
            yield return Wait(0.3f);
            var note = Root.Q(className: "toast").worldBound;
            Check(note.yMin >= Of("order-card").yMax - 0.5f && !Root.Query(className: "warn-card").ToList().Where(Seen).Any(c => c.worldBound.Overlaps(note)), "a mensagem cai por baixo do pedido, sem tapar os avisos");
            yield return Hit(Key.F);
            Fits("avisos e Fábrica");
            var arm = g.grid.entities.OfType<Machine>().FirstOrDefault();
            if (arm != null)
            {
                hud.ShowCard(arm);
                yield return Wait(0.5f);
                Fits("avisos, Fábrica e detalhes de uma máquina");
                Shot("ecra_tudo");
                yield return Wait(0.3f);
                yield return Hit(Key.F);
                foreach (var h in Root.Query<Button>(className: "about-head").ToList().Where(Seen).ToArray()) { yield return Click(ScreenOf(h)); yield return Wait(0.2f); }
                Fits("detalhes com as contas abertas");
                Shot("ecra_detalhes");
                yield return Wait(0.3f);
                hud.OpenOrders(0);
                hud.ShowCard(arm);
                yield return Wait(0.5f);
                Fits("Pedidos e detalhes");
                Shot("ecra_pedidos_detalhes");
                yield return Wait(0.3f);
            }
            var dock = g.grid.entities.OfType<Dock>().FirstOrDefault();
            if (dock != null)
            {
                yield return Clean();
                hud.ShowCard(dock);
                yield return Wait(0.5f);
                Fits("uma entrada escolhida");
                Shot("ecra_entrada");
                yield return Wait(0.3f);
            }
            var belt = g.grid.entities.OfType<Belt>().FirstOrDefault();
            if (belt != null)
            {
                yield return Clean();
                yield return Click(ScreenOf(belt.cell, BeltPath.Top));
                yield return Wait(0.5f);
                Fits("um tapete escolhido");
                Shot("ecra_tapete");
                yield return Wait(0.3f);
            }
        }
    }
}
