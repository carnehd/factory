using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>As páginas novas do Tiago, uma a uma, com o rato (-parte menus).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator PagesLook()
        {
            var g = Game.I;
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(60000);
            g.build.SetMode(BuildMode.Select);
            yield return Wait(0.3f);
            var away = new Vector2(Screen.width * 0.7f, Screen.height * 0.7f);

            // Armazém
            yield return ClickUi("store-tab-0");
            yield return Wait(0.4f);
            var cards = Root.Q("store-cards");
            Check(cards != null && cards.childCount > 0 && Seen(cards[0]), $"O que há mostra o que está guardado ({cards?.childCount})");
            Check(g.storeRoom.Open, "com o Armazém aberto, as estantes veem-se");
            Shot("armazem_ha");
            yield return Wait(0.3f);
            yield return ClickUi("store-tab-1");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Shelf && Seen(Root.Q("shelf-material-1")), "Estantes deixa logo uma na mão");
            yield return ClickUi("shelf-material-1");
            yield return ClickUi("shelf-form-2");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Shelf && Root.Q("shelf-material-1").ClassListContains("on") && Root.Q("shelf-form-2").ClassListContains("on"), "escolhe-se o material e a forma sem a fila fechar");
            Shot("armazem_estantes");
            yield return Wait(0.3f);
            yield return ClickUi("store-rack");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Rack && Seen(Root.Q("rack-length-0")), "o Pulmão também está nas estantes");
            Shot("armazem_pulmao");
            yield return Wait(0.3f);
            yield return ClickUi("store-tab-2");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Dock, "Entradas deixa uma entrada na mão");
            Shot("armazem_entradas");
            yield return Wait(0.3f);
            if (Seen(Root.Q("entry-card-0")))
            {
                yield return ClickUi("entry-card-0");
                yield return Wait(0.3f);
                Check(g.build.Mode == BuildMode.Select && Seen(Root.Q("entry-open")), "um clique numa entrada mostra-a e larga a da mão");
                Shot("armazem_entrada");
                yield return Wait(0.3f);
            }
            yield return ClickUi("store-tab-3");
            yield return Wait(0.3f);
            int had = g.warehouse.trucks.Count;
            yield return ClickUi("truck-type-0");
            yield return ClickUi("forklift-add-0");
            yield return Wait(0.3f);
            Check(g.warehouse.trucks.Count == had + 1, "Juntar à fábrica traz a empilhadora escolhida");
            Shot("armazem_empilhadoras");
            yield return Wait(0.3f);

            // Os painéis
            yield return ClickUi("bar-store");
            yield return MoveTo(away);
            yield return Wait(0.5f);
            var shelf = g.warehouse.shelves.First(s => !s.endless);
            g.hud.ShowCard(shelf);
            yield return Wait(0.4f);
            Check(Seen(Root.Q("least-12")) && Seen(Root.Q("shelf-order")), "a estante abre o painel");
            Shot("painel_estante");
            yield return Wait(0.3f);
            g.hud.ShowTruck(g.warehouse.trucks[0]);
            yield return Wait(0.4f);
            Check(Seen(Root.Q("truck-route")) && Seen(Root.Q("truck-delete")), "a empilhadora abre o painel");
            Shot("painel_empilhadora");
            yield return Wait(0.3f);
            yield return ClickUi("truck-route");
            yield return Wait(0.4f);
            Check(g.build.Mode == BuildMode.Route && Seen(Root.Q("route-done")), "Trajeto abre o desenho");
            Shot("trajeto");
            yield return Wait(0.3f);
            yield return ClickUi("route-done");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Select, "e Feito acaba");
            g.hud.ShowCard(null);

            // Espaço
            yield return ClickUi("space-tab-0");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("space-factory")) && Seen(Root.Q("space-level-1")) && Seen(Root.Q("space-more")), "Aumentar mostra a fábrica, as estantes e os níveis");
            Shot("espaco_aumentar");
            yield return Wait(0.3f);
            yield return ClickUi("space-level-1");
            yield return Wait(0.3f);
            Shot("espaco_nivel");
            yield return Wait(0.3f);
            yield return ClickUi("space-more");
            yield return Wait(0.5f);
            Check(g.build.Mode == BuildMode.Space && g.build.SpaceLevel == 1, "Aumentar pega na área");
            g.build.SetMode(BuildMode.Select);
            yield return ClickUi("space-factory");
            yield return ClickUi("space-more");
            g.rig.LookAt(new Vector3(24, 0, 2), 34);
            yield return Wait(0.6f);
            yield return DragCells(C(24, 2), C(27, 5));
            yield return Wait(0.4f);
            Shot("espaco_comprar");
            yield return Wait(0.3f);
            g.build.SetMode(BuildMode.Select);
            g.rig.FitFactory();
            yield return ClickUi("space-tab-1");
            yield return ClickUi("floor-3");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Floor && g.build.Laying == 3 && Seen(Root.Q("floor-3")), "Chão fica na mão com a fila aberta");
            Shot("espaco_chao");
            yield return Wait(0.3f);
            yield return ClickUi("space-tab-2");
            yield return ClickUi("mark-zona");
            yield return Wait(0.3f);
            Shot("espaco_zonas");
            yield return Wait(0.3f);
            yield return MoveTo(away);
            yield return Wait(0.6f);
            yield return MoveTo(ScreenOf(C(4, 3)));
            yield return Press(true);
            yield return MoveTo(ScreenOf(C(9, 6)), 12);
            yield return Press(false);
            yield return Wait(0.5f);
            Check(g.zones.all.Count == 1 && Seen(Root.Q("zone-color-3")), "a zona nova abre o painel");
            yield return ClickUi("zone-color-2");
            yield return Wait(0.2f);
            yield return ClickUi("zone-rename");
            yield return Wait(0.3f);
            var field = Root.Q<TextField>("zone-name-field");
            Check(field != null, "o lápis deixa mudar o nome");
            if (field != null) field.value = "Corte";
            yield return Wait(0.2f);
            field?.Blur();
            yield return Wait(0.4f);
            Check(g.zones.all[0].name == "Corte" && g.zones.all[0].color == 2, $"nome e cor mudam no painel ({g.zones.all[0].name})");
            Shot("painel_zona");
            yield return Wait(0.3f);
            g.hud.ShowCard(null);
            yield return ClickUi("space-tab-3");
            yield return Wait(0.3f);
            Shot("espaco_marcas");
            yield return Wait(0.3f);
            yield return ClickUi("mark-simbolo");
            yield return Wait(0.3f);
            Shot("espaco_simbolo");
            yield return Wait(0.3f);
            yield return ClickUi("mark-placa");
            yield return Wait(0.3f);
            Shot("espaco_placa");
            yield return Wait(0.3f);
            yield return MoveTo(away);
            yield return Wait(0.6f);
            Shot("placa_na_mao");
            yield return Wait(0.3f);
            g.build.SetMode(BuildMode.Select);
        }
    }
}
