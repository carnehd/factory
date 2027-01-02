using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O menu inicial com o rato (-parte inicio).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator StartClicks()
        {
            void Fits(string when)
            {
                var bad = new List<string>();
                var all = Root.worldBound;
                foreach (var l in Root.Q("start").Query<Label>().ToList().Where(l => Seen(l) && l.text != ""))
                {
                    var size = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    if (size.x > l.contentRect.width + 1.5f || size.x < l.text.Trim().Length * 2) bad.Add(l.text);
                }
                foreach (var e in Root.Q("start").Query(className: "start-button").ToList().Append(Root.Q("start-list")).Where(Seen))
                    if (e.worldBound.xMin < 0 || e.worldBound.yMin < 0 || e.worldBound.xMax > all.width || e.worldBound.yMax > all.height) bad.Add(e.name);
                if (Seen(Root.Q("start-list")) && Root.Q("start-list").worldBound.xMin < Root.Q("start-load").worldBound.xMax) bad.Add("lista por cima dos botões");
                Check(bad.Count == 0, $"{when}: tudo cabe {string.Join("; ", bad)}");
            }
            IEnumerator Home() { yield return ClickUi("menu-start"); yield return Wait(0.3f); yield return Opens("menu-yes"); }
            IEnumerator Opens(string id) { var old = Game.I; yield return ClickUi(id); yield return Until(() => Game.I && Game.I != old, 20); yield return Wait(1.2f); }

            Check(Game.AtMenu && Seen(Root.Q("start-continue")) && !Root.Q("start-continue").enabledSelf && !Root.Q("start-load").enabledSelf, "sem jogos, Continuar e Carregar estão apagados");
            Check(!Seen(Root.Q("bar-machines")) && !Seen(Root.Q("order-card")), "o ecrã de jogo não aparece por trás do menu");
            Fits("sem jogos");
            foreach (string id in new[] { "start-many" })
            {
                yield return ClickUi(id);
                yield return Wait(0.2f);
                Check(Game.AtMenu && Root.Q(id).Q<Label>(className: "start-say").text == "Em breve", id + " diz que é para breve");
            }
            yield return ClickUi("start-settings");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("options-tab-0")) && Seen(Root.Q("options-size")), "as Definições abrem no menu inicial");
            Shot("definicoes_imagem");
            yield return Wait(0.3f);
            yield return ClickUi("options-tab-2");
            yield return Wait(0.2f);
            var rail = Root.Q("options-camera").worldBound;
            yield return Click(new Vector2(rail.xMax / Root.worldBound.width * Screen.width - 2, Screen.height - rail.center.y / Root.worldBound.height * Screen.height));
            yield return Wait(0.2f);
            Check(Setup.Camera == Setup.FastCamera, "a barra muda a velocidade da câmara: " + Setup.Camera);
            yield return ClickUi("options-reset");
            yield return Wait(0.2f);
            Check(Setup.Camera == Setup.UsualCamera, "e Repor volta à normal");
            yield return ClickUi("menu-panel-x");
            yield return Wait(0.2f);
            Shot("sem_jogos");
            yield return Wait(0.3f);
            yield return ClickUi("start-new");
            yield return Wait(0.3f);
            Check(Game.AtMenu && Seen(Root.Q("start-begin")), "Novo jogo pergunta primeiro a dificuldade");
            Shot("dificuldade");
            yield return Wait(0.3f);
            yield return Opens("start-begin");
            Check(Levels.Now == Hardness.Normal, "sem escolher outra, começa no Normal");
            Check(!Game.AtMenu && Root.Q("start") == null && Seen(Root.Q("bar-machines")), "Novo jogo abre a fábrica vazia");
            yield return ClickUi("help-example");
            yield return Wait(0.5f);
            Game.I.Money = 123456;
            int things = Game.I.grid.entities.Count;
            yield return ClickUi("menu-open");
            yield return Wait(0.3f);
            Shot("roda_dentada");
            yield return Wait(0.2f);
            yield return Home();
            Check(Game.AtMenu && Root.Q("start-continue").enabledSelf && Game.I.grid.entities.Count == things, "a roda dentada volta ao menu, com a fábrica por trás");
            Fits("com um jogo");
            yield return MoveTo(new Vector2(Screen.width * 0.8f, Screen.height * 0.9f));
            yield return Wait(1.5f);
            Shot("menu");
            yield return Wait(0.3f);
            yield return ClickUi("start-new");
            yield return Wait(0.3f);
            yield return ClickUi("level-" + (int)Hardness.Livre);
            yield return Wait(0.3f);
            Shot("dificuldade_livre");
            yield return Wait(0.3f);
            yield return ClickUi("start-begin");
            yield return Wait(2.5f);
            Check(Levels.Now == Hardness.Livre && Game.I.Money == Levels.Endless && Game.I.accounts.Now().Total == 0, "no Livre não há contas nem falta de dinheiro");
            Check(!Game.AtMenu && Game.I.grid.entities.Count == 2, "o segundo jogo começa do zero");
            yield return ClickUi("help-example");
            Game.I.Money = 700;
            yield return ClickUi("menu-open");
            yield return Wait(0.3f);
            yield return Home();
            yield return ClickUi("start-load");
            yield return Wait(0.3f);
            Fits("lista");
            Check(Seen(Root.Q("start-game-1")) && Seen(Root.Q("start-game-2")) && Root.Q("start-game-1").Q<Label>(className: "start-money").text == Ui.Euro(123456), "Carregar mostra os dois jogos, com o dinheiro de cada um");
            Shot("lista");
            yield return Wait(0.3f);
            yield return Opens("start-game-1");
            Check(!Game.AtMenu && Game.I.Money == 123456, "um clique abre o jogo escolhido");
            yield return ClickUi("menu-open");
            yield return Wait(0.3f);
            yield return Home();
            yield return ClickUi("start-continue");
            yield return Wait(1);
            Check(!Game.AtMenu && Game.I.Money == 123456 && Seen(Root.Q("bar-machines")) && Root.Q("start") == null, "Continuar abre o último em que se jogou");
            yield return ClickUi("bar-machines");
            yield return Wait(0.3f);
            Check(Seen(Root.Q("strip")), "e os cartões respondem");
            Shot("a_jogar");
            yield return Wait(0.3f);

            // Muitos jogos: a lista rola e continua a caber.
            string home = Path.Combine(Game.I.Root, "jogos");
            for (int i = 3; i <= 14; i++) { Directory.CreateDirectory(Path.Combine(home, i.ToString())); File.Copy(Path.Combine(home, "2", "fabrica.json"), Path.Combine(home, i.ToString(), "fabrica.json")); }
            yield return ClickUi("bar-machines");
            yield return ClickUi("menu-open");
            yield return Wait(0.3f);
            yield return Home();
            yield return ClickUi("start-load");
            yield return Wait(0.3f);
            Fits("catorze jogos");
            Shot("muitos");
            yield return Wait(0.3f);
        }
    }
}
