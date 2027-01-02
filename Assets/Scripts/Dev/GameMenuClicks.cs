using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O menu de jogo com o rato (-parte menujogo).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator GameMenuClicks()
        {
            string Text(string id) => string.Join(" ", Root.Q(id).Query<Label>().ToList().Where(l => l.text != "").Select(l => l.text));
            void Fits(string when)
            {
                var bad = Letters();
                var all = Root.worldBound;
                foreach (var l in Root.Q("menu").Query<Label>().ToList().Where(l => Seen(l) && l.text != "" && l.resolvedStyle.whiteSpace == WhiteSpace.NoWrap))
                    if (l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x > l.contentRect.width + 1.5f) bad.Add("cortado " + l.text);
                foreach (var e in Root.Q("menu").Query<Button>().ToList().Where(Seen))
                {
                    var r = e.worldBound;
                    if (r.xMin < 0 || r.yMin < 0 || r.xMax > all.width || r.yMax > all.height) bad.Add("fora " + e.name);
                    if (e.GetFirstAncestorOfType<ScrollView>() == null && e.parent.worldBound is var p && (r.yMax > p.yMax + 1 || r.xMax > p.xMax + 1)) bad.Add("sai da caixa " + e.name);
                }
                var panel = Root.Q(className: "start-list");
                if (panel != null && panel.worldBound.xMin < Root.Q("menu-continue").worldBound.xMax) bad.Add("painel por cima dos botões");
                Check(bad.Count == 0, $"{when}: tudo cabe {string.Join("; ", bad.Take(8))}");
            }
            IEnumerator Opens(string id) { var old = Game.I; yield return ClickUi(id); yield return Until(() => Game.I && Game.I != old, 20); yield return Wait(1.2f); }
            IEnumerator Esc() { yield return Tap(Key.Escape); yield return Wait(0.25f); }
            IEnumerator Go(string id) { yield return ClickUi(id); yield return Wait(0.3f); }

            yield return Go("start-new"); yield return Opens("start-begin");
            yield return Go("help-example");
            Game.I.Money = 123456;
            Game.I.simSpeed = 1;
            yield return Wait(1);
            yield return Esc();
            var hud = Game.I.hud;
            Check(hud.MenuOpen && Text("menu-title") == "Fábrica 1" && Text("menu-status").StartsWith("Dia 1, guarda"), "Esc abre o menu: " + Text("menu-title") + " | " + Text("menu-status"));
            Fits("menu");
            long steps = Game.I.Steps;
            var eye = Game.I.rig.cam.transform.position;
            yield return Tap(Key.W);
            yield return Wait(0.5f);
            Check(Game.I.Steps == steps && (Game.I.rig.cam.transform.position - eye).magnitude < 0.01f, "com o menu aberto a fábrica e a câmara estão paradas");
            Shot("menu");
            yield return Wait(0.3f);
            yield return Go("menu-save");
            Check(Text("menu-save") == "Guardar Guardado" && Text("menu-status").Contains("agora mesmo"), "Guardar diz que guardou: " + Text("menu-save") + " | " + Text("menu-status"));
            yield return Go("menu-continue");
            Check(!hud.MenuOpen, "Continuar volta ao jogo");
            yield return Wait(0.4f);
            Check(Game.I.Steps > steps, "e a fábrica anda outra vez");

            yield return Go("menu-open");
            yield return Go("menu-settings");
            Fits("definições");
            Shot("definicoes");
            yield return Wait(0.3f);
            bool mirror = Game.I.Reflections;
            yield return Go("menu-reflections");
            Check(Game.I.Reflections != mirror, "os reflexos trocam");
            yield return Go("menu-reflections");
            yield return Go("options-tab-2");
            Fits("os controlos");
            Shot("definicoes_controlos");
            yield return Wait(0.3f);
            yield return Go("options-tab-0");
            Fits("o som");
            Shot("definicoes_som");
            yield return Wait(0.3f);
            yield return Go("options-tab-3");
            Fits("o jogo");
            Shot("definicoes_jogo");
            yield return Wait(0.3f);
            Check(Root.Q("options-warns") == null, "sem avisos à direita, a opção de os desligar também sai");
            Setup.SaveEvery = Setup.Saves[1];
            yield return Go("options-reset");
            Check(Setup.SaveEvery == Setup.Saves[0], "e Repor volta ao de origem");
            yield return Go("menu-wall-2");
            Check(Hangar.Kind == 2 && Root.Q("menu-wall-2").ClassListContains("first"), "as paredes trocam");
            yield return Esc();
            Check(hud.MenuOpen && Root.Q("menu-options") == null, "Esc fecha primeiro as Definições");
            yield return Esc();
            Check(!hud.MenuOpen, "e depois o menu");

            yield return Go("menu-open");
            yield return Go("menu-help");
            Check(!hud.MenuOpen && Seen(Root.Q("help-start")), "Ajuda abre a ajuda");
            yield return Go("help-start");
            yield return Go("menu-open");
            yield return Go("menu-walk");
            Check(Game.I.Walking, "Andar a pé");
            Game.I.StopWalking();
            yield return Wait(0.5f);

            // Menu inicial, e uma segunda fábrica.
            yield return Go("menu-open");
            yield return Go("menu-start");
            Fits("menu inicial?");
            yield return Go("menu-no");
            Check(hud.MenuOpen && Root.Q("menu-ask") == null, "Ficar fecha a pergunta");
            yield return Go("menu-start");
            yield return Opens("menu-yes");
            Check(Game.AtMenu, "Ir para o menu abre o menu inicial");
            yield return Go("start-new"); yield return Opens("start-begin");
            yield return Go("help-example");
            Game.I.Money = 777;
            yield return Go("menu-open");
            yield return Go("menu-load");
            Fits("carregar");
            Check(!Root.Q("menu-game-2").enabledSelf && Text("menu-game-2").Contains("Aberta agora") && !Root.Q("menu-open-game").enabledSelf, "a que está aberta fica assinalada: " + Text("menu-game-2"));
            yield return Go("menu-game-1");
            Check(Text("menu-open-game") == "Abrir Fábrica 1", "escolher ainda não abre: " + Text("menu-open-game"));
            Shot("carregar");
            yield return Wait(0.3f);
            yield return Opens("menu-open-game");
            Check(Game.I.GameName == "Fábrica 1" && Game.I.Money >= 123456 && Hangar.Kind == 2, "abre a escolhida, como ficou");
            Check(SavedGames.All(Game.I.Root).Find(e => e.number == 2).money == 777, "e a outra ficou guardada");

            // Sem conseguir guardar.
            string block = Path.Combine(Game.I.Playing, "fabrica.nova.tmp");
            Directory.CreateDirectory(block);
            Game.I.Money = 5;
            yield return Go("menu-open");
            yield return Go("menu-quit");
            Check(Text("menu-status") == "Não consegui guardar" && Text("menu-yes") == "Sair sem guardar" && Text("menu-save") == "Tentar outra vez", "sem conseguir guardar, avisa: " + Text("menu-ask"));
            Fits("sair sem guardar");
            Shot("sair_sem_guardar");
            yield return Wait(0.3f);
            Directory.Delete(block);
            yield return Go("menu-save");
            Check(Text("menu-save") == "Guardar Guardado" && Game.I.SaveTrouble == null, "tentar outra vez guarda");
            bool left = false;
            Game.quit = () => left = true;
            // A pergunta continua aberta, já sem o aviso.
            Check(Text("menu-yes") == "Sair" && !left, "Sair pergunta antes");
            Shot("sair");
            yield return Wait(0.3f);
            yield return Go("menu-yes");
            Check(left, "e só depois fecha");
            yield return Esc();

            // A cópia que a versão com correções faz de todos os jogos.
            string to = Path.Combine(Game.I.Root, "copia");
            var before = Directory.GetFiles(Path.Combine(Game.I.Root, "jogos"), "*.json", SearchOption.AllDirectories).ToDictionary(f => f, File.ReadAllText);
            string last = SavedGames.CopyAll(Game.I.Root, to);
            // O que se jogou na cópia depois do original fica lá; o que é mais antigo dá lugar ao original.
            string mine = Path.Combine(last, "fabrica.json"), was = File.ReadAllText(mine);
            File.WriteAllText(mine, was + " ");
            File.SetLastWriteTimeUtc(mine, System.DateTime.UtcNow.AddHours(1));
            SavedGames.CopyAll(Game.I.Root, to);
            bool stays = File.ReadAllText(mine) == was + " ";
            File.SetLastWriteTimeUtc(mine, System.DateTime.UtcNow.AddYears(-1));
            SavedGames.CopyAll(Game.I.Root, to);
            Check(stays && File.ReadAllText(mine) == was, "abrir outra vez o jogo com correções não apaga o que lá se jogou depois");
            Check(SavedGames.All(to).Count == 2 && last == Path.Combine(to, "jogos", Path.GetFileName(SavedGames.All(Game.I.Root)[0].folder)) && before.All(f => File.ReadAllText(f.Key) == f.Value), "copia todos os jogos sem mexer nos originais: " + last);
        }
    }
}
