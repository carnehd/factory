using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>As páginas escuras: Contas, Material, Entrada e Melhorias (-parte menus2).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator PagesTwo()
        {
            var g = Game.I;
            g.simSpeed = 0;
            Dev.GameCheck.SetMoney(60000);
            g.build.SetMode(BuildMode.Select);
            var data = g.accounts.Save();
            for (int i = 1; i <= 15; i++) data.past.Add(new DayData { day = i, sales = 200 + i * 55, right = 40 + i * 8, wrong = i % 4, light = 60 + i * 3, water = 24, upkeep = 40 + i * 2, rent = 93, material = i % 5 == 3 ? 480 : 90 + i * 12, built = i % 3 == 0 ? 300 : 0 });
            data.today.day = 16;
            data.today.material = 180;
            data.today.built = 210;
            foreach (string t in new[] { "Rampa", "Disco", "Bloco furado", "Meio bloco", "Rampa furada", "Anilha", "Chapa furada" }) if (!data.products.Exists(p => p.title == t)) data.products.Add(new ProductData { title = t, count = 20 + t.Length * 9, sales = 400 + t.Length * t.Length * 21 });

            yield return ClickUi("rail-accounts");
            yield return Wait(0.4f);
            Check(g.hud.Opened == Hud.Window.Accounts && Seen(Root.Q("power-zone")) && Root.Q<Label>("day-profit") != null, "Contas abre em Hoje");
            Shot("contas_hoje");
            yield return Wait(0.3f);
            yield return ClickUi("tab-1");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("day-14")) && Root.Q("day-14").ClassListContains("on") && !Seen(Root.Q("day-2")), "Dias mostra os últimos doze, com o último escolhido");
            Shot("contas_dias");
            yield return Wait(0.3f);
            yield return MoveTo(ScreenOf(Root.Q("day-7")));
            yield return Wait(0.3f);
            Check(Root.Q("day-7").ClassListContains("on"), "passar o rato escolhe o dia");
            Shot("contas_dia_8");
            yield return Wait(0.3f);
            yield return ClickUi("tab-2");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("list-next")), "Produtos tem páginas de seis");
            Shot("contas_produtos");
            yield return Wait(0.3f);
            yield return ClickUi("tab-0");
            Dev.GameCheck.SetMoney(-240);
            yield return Wait(0.5f);
            Check(Seen(Root.Q("debt-simple")), "em dívida aparece a encomenda simples");
            Shot("contas_divida");
            yield return Wait(0.3f);
            Dev.GameCheck.SetMoney(60000);

            yield return ClickUi("bar-material");
            yield return Wait(0.4f);
            Shot("material");
            yield return Wait(0.3f);
            yield return ClickUi("raw-order");
            yield return Wait(0.5f);
            Shot("material_depois");
            yield return Wait(0.3f);
            yield return ClickUi("raw-Alumínio");
            yield return ClickUi("raw-Chapa");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("raw-shelf")) && Root.Q("raw-order") == null && Seen(Root.Q("raw-again")), "sem estante, o botão passa a Pôr estante, e a última encomenda ainda se repete");
            Shot("material_sem_estante");
            yield return Wait(0.3f);
            yield return ClickUi("raw-Areia");
            yield return Wait(0.3f);
            Shot("material_areia");
            yield return Wait(0.3f);
            yield return ClickUi("window-close");

            var d = g.dock;
            g.hud.ShowCard(d);
            yield return Wait(0.4f);
            Check(Seen(Root.Q("entry-kind-0")) && Seen(Root.Q("entry-page")), "uma entrada escolhida mostra o painel");
            Shot("painel_entrada");
            yield return Wait(0.3f);
            yield return ClickUi("entry-page");
            yield return Wait(0.4f);
            Check(g.hud.Opened == Hud.Window.Entry, "Abrir mostra a página da entrada");
            Shot("entrada");
            yield return Wait(0.3f);
            yield return ClickUi("entry-halt");
            yield return Wait(0.3f);
            Check(d.Stopped && Seen(Root.Q("entry-empty")), "Parar para-a, e a mesa pode esvaziar-se");
            Shot("entrada_parada");
            yield return Wait(0.3f);
            yield return ClickUi("entry-halt");
            yield return ClickUi("entry-Ferro");
            yield return ClickUi("entry-form-Barra");
            yield return Wait(0.4f);
            Check(d.Wanted == new RawKind(RawForm.Barra, Substance.Ferro), "o material e a forma mudam com um clique");
            Shot("entrada_sem_material");
            yield return Wait(0.3f);
            yield return ClickUi("window-close");
            yield return ClickUi("rail-upgrades");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("upgrade-restock")) && Seen(Root.Q("upgrade-care")), "as duas melhorias da fábrica");
            yield return ClickUi("upgrade-restock");
            yield return Wait(0.4f);
            Check(g.Restock && Seen(Root.Q("upgrade-shelves")), "comprada, deixa escolher os mínimos");
            Shot("melhorias");
            yield return Wait(0.3f);
            yield return ClickUi("window-close");
        }
    }
}
