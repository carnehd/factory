using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Factory.Dev;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>As placas de pé com o rato (-parte placas): clicar numa, mudar o texto e a cor, e apagar.</summary>
        IEnumerator SignClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            foreach (var m in g.zones.marks.ToArray()) g.RemoveMark(m);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 50000);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.PlaceBelts(Enumerable.Range(4, 8).Select(x => C(x, 7)).ToList());
            var checks = new[] { (at: C(8, 8), rot: 0), (at: C(11, 5), rot: 1) };
            foreach (var (at, rot) in checks) g.AddMark(new MarkData { kind = (int)MarkKind.Placa, at = at, to = at, rot = rot, text = "Aviso" });
            Vector2 Plate(MarkData m) => g.rig.cam.WorldToScreenPoint(new Vector3(m.at.x - 0.5f, 1.12f, m.at.y - 0.5f));
            g.rig.LookAt(FactoryGrid.World(C(8, 7)), 9, 20, 40);
            yield return Wait(1);
            foreach (var m in g.zones.marks.ToArray())
            {
                yield return MoveTo(Plate(m));
                yield return Wait(0.3f);
                Check(g.build.HoveredSign == m, $"o rato por cima da placa virada para {m.rot} marca-a");
                Shot("por_cima_" + m.rot);
                yield return Wait(0.2f);
                yield return Click(Plate(m));
                yield return Wait(0.4f);
                Check(Seen(Root.Q("card-edit")) && Seen(Root.Q("card-delete")) && !Seen(Root.Q("strip")), "um clique mostra Editar e Apagar");
                g.hud.ShowCard(null);
            }
            var sign = g.zones.marks[0];
            int money = g.Money;
            yield return Click(Plate(sign));
            yield return Wait(0.4f);
            Shot("escolhida");
            yield return Wait(0.2f);
            yield return ClickUi("card-edit");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("sign-text")) && g.hud.Typing, "Editar abre o texto, pronto a escrever");
            // Escreve como no teclado: o texto de antes sai com a primeira letra.
            var field = Root.Q<TextField>("sign-text");
            var into = field.Q<TextElement>();
            foreach (char c in "Zona de corte") { using (var k = KeyDownEvent.GetPooled(c, KeyCode.None, EventModifiers.None)) { k.target = into; into.SendEvent(k); } yield return null; }
            yield return Wait(0.5f);
            if (field.value != "Zona de corte") { log.Add("      (as teclas a fingir deram «" + field.value + "»)"); field.value = "Zona de corte"; yield return Wait(0.4f); }
            Check(sign.text == "Zona de corte", "a placa muda enquanto se escreve: " + sign.text);
            Shot("texto_novo");
            yield return Wait(0.2f);
            yield return ClickUi("sign-color-3");
            yield return Wait(0.4f);
            Check(sign.color == 3 && sign.text == "Zona de corte" && g.Money == money, "a cor também muda, e não se paga outra vez");
            Shot("azul");
            yield return Wait(0.2f);
            string saved = JsonUtility.ToJson(FactoryData.From(g));
            Check(saved.Contains("Zona de corte"), "o texto novo vai para o ficheiro do jogo");
            Root.Q<TextField>("sign-text").value = "  ";
            yield return Wait(0.4f);
            Check(sign.text == "Aviso", "sem texto, fica «Aviso»");
            // O que está à frente ou ao lado continua a escolher-se.
            g.hud.ShowCard(null);
            yield return Click(ScreenOf(C(5, 7), 0.45f));
            yield return Wait(0.3f);
            Check(g.build.Selected.Count > 0, "um clique no tapete continua a escolher o tapete");
            g.build.Drop();
            g.hud.ShowCard(null);
            yield return Click(Plate(sign));
            yield return Wait(0.3f);
            yield return ClickUi("card-delete");
            yield return Wait(0.3f);
            Check(g.zones.marks.Count == 1 && !Seen(Root.Q("card-edit")), "Apagar tira-a");
        }
    }
}
