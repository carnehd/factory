using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A fila das máquinas, com as favoritas, e a página com todas (-parte maquinas).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator MachinesClicks()
        {
            var g = Game.I;
            keys ??= InputSystem.AddDevice<Keyboard>("Teclado de teste");
            IEnumerator Hit(Key k)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(k));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Wait(0.3f);
            }
            IEnumerator Pic(string name, float wait = 0.5f) { yield return Wait(wait); Shot("maquinas_" + name); yield return Wait(0.2f); }
            IEnumerator Tap(string name) { var e = Root.Q(name); if (!Seen(e)) { Check(false, "não encontrei " + name); yield break; } yield return Click(ScreenOf(e)); yield return Wait(0.2f); }
            bool Says(string text) => Root.Query<Label>().ToList().Any(l => l.text == text && Seen(l));
            string[] File_() => Root.Q("file-cards")?.Query<Label>(className: "file-name").ToList().Select(l => l.text).ToArray() ?? new string[0];
            int InPage() => Root.Q("page-grid")?.Query<VisualElement>().ToList().Count(e => e.name != null && e.name.StartsWith("page-star-")) ?? 0;
            bool PageOn() => g.hud.Opened == Hud.Window.Add;

            // Uma lista com vários materiais e mais de uma página.
            var plain = g.library.items[0];
            foreach (var (name, of) in new[] { ("Anilha de ferro", Substance.Ferro), ("Chapa de alumínio", Substance.Alumínio), ("Rampa simples", Substance.Madeira), ("Tábua estreita", Substance.Madeira), ("Pino de ferro", Substance.Ferro), ("Base", Substance.Madeira), ("Disco", Substance.Madeira), ("Calha", Substance.Alumínio) })
            {
                var c = plain.Clone(true);
                (c.name, c.rawOf) = (name, of);
                g.library.Save(c);
            }
            for (int i = 1; i <= 15; i++) { var c = plain.Clone(true); (c.name, c.rawOf) = ("Corte " + i, Substance.Madeira); g.library.Save(c); }
            string stars = Path.Combine(Game.saveFolder, "favoritas.json");

            yield return Tap("bar-machines");
            yield return Pic("fila", 1.2f);
            Check(File.Exists(stars) && File_().Length == Mathf.Min(6, g.library.items.Count) && Seen(Root.Q("open-workshop")) && Seen(Root.Q("add-machine")), $"a fila começa com {File_().Length} favoritas entre Criar máquina e Ver todas");
            var cards = Root.Q("file-cards").Children().Select(c => c.worldBound).ToList();
            Check(cards.All(r => r.xMin >= 0 && r.xMax <= Root.worldBound.width && r.yMax <= Root.Q("bar-machines").worldBound.yMin), "os cartões cabem no ecrã, por cima da barra");
            foreach (var (i, n) in new[] { (1, 8), (2, 2), (3, 6), (4, 7) })
            {
                yield return Tap("file-group-" + i);
                if (i == 1) yield return Pic("fila_pintura", 1f);
                Check(File_().Length == n, $"categoria {i}: {string.Join(", ", File_())}");
            }
            yield return Pic("fila_apoio", 0.3f);
            Check(File_().Contains("Pulmão"), "o Pulmão está no Apoio");
            yield return Tap("machine-turner");
            Check(g.build.Mode == BuildMode.Turner && !Seen(Root.Q("strip")), "um clique deixa a máquina na mão e fecha a fila");
            yield return MoveTo(ScreenOf(new Vector2Int(9, 7)));
            yield return Pic("na_mao", 0.4f);
            yield return Hit(Key.Escape);
            Check(g.build.Mode == BuildMode.Select && Seen(Root.Q("machine-turner")), "Esc larga-a e volta à fila, na mesma categoria");
            yield return Tap("file-group-0");
            yield return Tap("file-stuff-Vidro");
            string glass = string.Join(", ", File_());
            yield return Tap("file-stuff-Ferro");
            yield return Pic("fila_ferro", 0.3f);
            Check(!File_().Contains(plain.name), $"o material filtra as favoritas: vidro ({glass}), ferro ({string.Join(", ", File_())})");
            yield return Tap("file-stuff-all");

            // ---------- Todas ----------
            yield return Tap("add-machine");
            yield return Pic("pagina", 1.5f);
            int total = g.library.items.Count + 23;
            Check(PageOn() && InPage() == 32 && Says(total.ToString()) && Says("1 de 2"), $"a página mostra 32 de {total}");
            var window = Root.Q("page-grid").parent.worldBound;
            Check(window.yMin > Root.Q("order-card").worldBound.yMax && window.yMax < Root.Q("bar-machines").worldBound.yMin && Root.Q("page-detail").Query<Label>().ToList().All(l => l.worldBound.xMax <= Root.Q("page-detail").worldBound.xMax + 1), "cabe entre o pedido e a barra");
            yield return Tap("page-next");
            Check(InPage() == total - 32, "a seta passa à página seguinte");
            yield return Tap("page-before");

            var box = Root.Q<TextField>("page-find");
            box.Focus();
            yield return Wait(0.1f);
            box.value = "TABUA";
            yield return Pic("procurar", 0.4f);
            Check(InPage() == 1 && Says("Tábua estreita"), "procurar sem acentos nem maiúsculas encontra a Tábua");
            yield return Hit(Key.Escape);
            Check(PageOn() && InPage() == 32 && box.value == "", "Esc limpa a pesquisa e a página fica");
            box.value = "zzz";
            yield return Wait(0.2f);
            Check(InPage() == 0 && Says("Nenhuma máquina assim"), "sem resultados, diz que não há");
            yield return Tap("page-every");
            Check(InPage() == 32, "e Mostrar todas traz tudo");
            yield return Tap("page-stuff-Alumínio");
            Check(InPage() == 2, "por material: 2 de alumínio");
            yield return Tap("page-stuff-all");

            // Estrela, copiar, apagar e anular.
            yield return Tap("page-group-1");
            int at = g.library.items.FindIndex(b => b.name == "Calha");
            string id = g.library.items[at].id;
            Check(!g.favourites.Has(id), "a Calha ainda não é favorita");
            yield return Tap("page-star-machine-" + at);
            Check(g.favourites.Has(id) && File.ReadAllText(stars).Contains(id), "a estrela liga-a e fica guardada");
            yield return Tap("page-machine-" + at);
            yield return Tap("page-copy");
            yield return Pic("copia", 0.5f);
            Check(g.library.items[at + 1].name == "Calha 2" && Says("Calha 2") && !g.favourites.Has(g.library.items[at + 1].id), "Copiar faz a Calha 2, a seguir à outra e sem estrela");
            int count = g.library.items.Count;
            yield return Tap("page-remove");
            yield return Pic("apagar", 0.3f);
            Check(g.library.items.Count == count && Seen(Root.Q("design-sure")), "Apagar pergunta uma vez");
            yield return Hit(Key.Escape);
            Check(PageOn() && !Seen(Root.Q("design-sure")), "Esc desiste de apagar");
            yield return Tap("page-remove");
            yield return Tap("design-sure");
            Check(g.library.items.Count == count - 1 && Seen(Root.Q("design-undo")), "e só então a tira da lista");
            yield return Tap("design-undo");
            Check(g.library.items.Count == count && g.library.items[at + 1].name == "Calha 2", "Anular trá-la de volta ao mesmo lugar");

            // Nenhuma letra é mais pequena do que as da barra de baixo.
            string Small(string where) => string.Join(", ", Root.Q(where).Query<Label>().ToList().Where(l => Seen(l) && l.text != "" && l.resolvedStyle.fontSize < 15.9f).Select(l => l.text + " " + l.resolvedStyle.fontSize));
            Check(Small("page-detail") == "" && Small("page-grid") == "", "as letras da página têm o tamanho das da barra: " + Small("page-detail") + Small("page-grid"));

            // Apagar várias e apagar todas, sempre com pergunta e com volta atrás.
            var before = g.library.items.Select(b => b.id).ToList();
            yield return Tap("page-wipe");
            Check(Seen(Root.Q("wipe-some")) && Seen(Root.Q("wipe-all")), "Apagar máquinas deixa escolher várias ou todas");
            yield return Tap("page-machine-2");
            yield return Tap("page-machine-5");
            yield return Tap("page-machine-7");
            yield return Tap("page-machine-5");
            yield return Pic("apagar_varias", 0.4f);
            Check(Root.Q<Label>("wipe-count").text == "2 escolhidas", "cada clique escolhe ou deixa de escolher: " + Root.Q<Label>("wipe-count").text);
            yield return Tap("wipe-some");
            yield return Pic("apagar_certeza", 0.3f);
            Check(g.library.items.Count == before.Count && Seen(Root.Q("wipe-sure")), "apagar várias pergunta primeiro");
            yield return Tap("wipe-sure");
            Check(g.library.items.Select(b => b.id).SequenceEqual(before.Where((_, i) => i != 2 && i != 7)), "e tira só as escolhidas");
            yield return Tap("design-undo");
            Check(g.library.items.Select(b => b.id).SequenceEqual(before), "Anular põe-nas nos mesmos lugares");
            yield return Tap("page-wipe");
            yield return Tap("wipe-all");
            Check(g.library.items.Count == before.Count, "apagar todas também pergunta");
            yield return Hit(Key.Escape);
            Check(PageOn() && !Seen(Root.Q("wipe-sure")) && Seen(Root.Q("wipe-all")), "Esc desiste");
            int floor = g.grid.entities.Count(e => e is Machine);
            yield return Tap("wipe-all");
            yield return Tap("wipe-sure");
            yield return Pic("apagadas", 0.4f);
            Check(g.library.items.Count == 0 && g.grid.entities.Count(e => e is Machine) == floor, "Apagar todas esvazia a lista e não mexe nas do chão");
            yield return Tap("design-undo");
            Check(g.library.items.Select(b => b.id).SequenceEqual(before), "Anular traz todas de volta");

            // Pôr no chão a partir da página, e voltar a ela.
            yield return Tap("page-group-2");
            yield return Tap("page-tube-0");
            yield return Pic("tubo", 1f);
            Check(Seen(Root.Q("tube-move")) && Seen(Root.Q("tube-cut")) && !Seen(Root.Q("page-edit")), "um tubo puxa-se, muda-se e apaga-se aqui, e não se edita");
            yield return Tap("page-put");
            Check(g.build.Mode == BuildMode.Tube && !PageOn(), "Puxar tubo deixa-o na mão");
            yield return Hit(Key.Escape);
            Check(PageOn() && Seen(Root.Q("tube-move")), "Esc volta à página, no mesmo sítio");
            yield return Hit(Key.Escape);
            Check(!PageOn() && Seen(Root.Q("strip")), "outra vez Esc volta à fila");
            Check(File_().Length == 7 && File_().Contains("Calha") && !Seen(Root.Q("file-next")), "a sétima favorita vê-se logo na fila: " + string.Join(", ", File_()));
            foreach (var b in g.library.items) g.favourites.Set(b.id, true);
            yield return Hit(Key.Escape);
            yield return Tap("bar-machines");
            Check(File_().Length == 12 && Seen(Root.Q("file-next")), $"com {g.library.items.Count} favoritas há setas");
            yield return Tap("file-next");
            yield return Pic("fila_fim", 0.4f);
            Check(File_().Length == 12, "a última página vem cheia: " + string.Join(", ", File_()));
            yield return Tap("bar-orders");
            yield return Tap("bar-machines");
            Check(File_().Length >= 1, "a fila abre depois de ver os pedidos");
            yield return Hit(Key.Escape);
            Check(!Seen(Root.Q("strip")), "Esc fecha a fila");
            // Tirar todas as estrelas.
            foreach (var b in g.library.items) g.favourites.Set(b.id, false);
            yield return Tap("bar-machines");
            yield return Pic("fila_vazia", 0.4f);
            Check(Says("Ainda não tens favoritas") && new Favourites(stars).Unset == false, "sem estrelas, diz como as ligar, e não volta a escolher sozinha");
        }
    }
}
