using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>Andar a pé (-parte andar): em que se bate, os níveis, o que se lê ao olhar, e que a fábrica continua a trabalhar.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator StrollRules()
        {
            Clean();
            SetMoney(500000);
            G.warehouse.Endless = true;
            var stopped = StrollTrial.Build(G);
            string saved = JsonUtility.ToJson(G.grid.entities.Count) + G.Money;
            int things = G.grid.entities.Count;
            yield return Run(240, () => stopped.Core.Blocked, null);
            G.rig.LookAt(new Vector3(8, 0, 9), 12, 0, 40);
            var cam = (G.rig.cam.fieldOfView, G.rig.cam.nearClipPlane, G.rig.cam.cullingMask);
            G.StartWalking();
            var w = G.Stroll;
            Check(G.Walking && !w.Blocked(w.At) && (w.At - new Vector3(8, 0, 9)).magnitude < 3, $"começa-se num sítio livre perto de onde se olhava ({w.At})");

            // Ao acaso durante uns minutos: nunca se fica dentro de nada.
            var any = new System.Random(3);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)any.NextDouble());
            int inside = 0, far = 0;
            Vector3 start = w.At, low = w.At, high = w.At;
            float missed = 0;
            for (int i = 0; i < 20000; i++)
            {
                if (i % 90 == 0) { w.forced = new Stroll.Controls { go = new Vector2(R(-0.4f, 0.4f), 1), run = i % 270 == 0, crouch = i % 630 == 0 }; w.Turn(new Vector2(R(-150, 150), 0)); }
                if (i % 5 == 0) { G.Simulate(0.05f); }
                w.Move(w.forced.Value, 0.02f);
                low = Vector3.Min(low, w.At);
                high = Vector3.Max(high, w.At);
                missed = Mathf.Max(missed, w.Missed);
                // Uma empilhadora pode encostar-se; o resto nunca.
                var c = new Vector2Int(Mathf.RoundToInt(w.At.x), Mathf.RoundToInt(w.At.z));
                if (G.grid[c] is Entity e && Mathf.Max(Mathf.Abs(w.At.x - c.x), Mathf.Abs(w.At.z - c.y)) < 0.45f) inside++;
                if (!G.warehouse.Floor(c) && !(c.y < FactoryGrid.StoreSouth)) far++;
            }
            Check(inside == 0 && far == 0, $"20 000 passos ao acaso: {inside} dentro de máquinas ou tapetes, {far} fora das paredes; andou de {low} a {high}");
            Check(high.x - low.x > 8, "e mesmo assim anda-se por toda a parte");

            // Contra uma máquina, um tapete e uma parede, dos quatro lados.
            string through = "";
            foreach (var (name, at) in new[] { ("máquina", new Vector2Int(6, 23)), ("tapete", new Vector2Int(4, 15)), ("forno", new Vector2Int(6, 11)) })
                for (int d = 0; d < 4; d++)
                {
                    Vector3 from = new Vector3(at.x, 0, at.y) - Dir.World(d) * 1.9f;
                    if (w.Blocked(from)) continue;
                    w.Put(from, d * 90);
                    for (int i = 0; i < 200; i++) w.Move(new Stroll.Controls { go = Vector2.up, run = true }, 0.02f);
                    if (Vector3.Dot(w.At - new Vector3(at.x, 0, at.y), Dir.World(d)) > -0.6f && Mathf.Abs(Vector3.Dot(w.At - new Vector3(at.x, 0, at.y), Dir.World(d + 1))) < 0.4f) through += $"{name} {d}; ";
                }
            Check(through == "", "a correr contra um tapete, uma máquina e um forno, para-se. " + through);

            // Olhar.
            w.Put(new Vector3(6, 0, 21.5f), 0, 10);
            w.forced = default(Stroll.Controls);
            w.Tick(0.02f);
            Check(w.Ahead == stopped && G.hud.WalkSays.Contains("Sem saída") && G.hud.WalkSays.Contains("Saída tapada") && G.hud.WalkSays.Contains("Falta um tapete à saída"), "olhar para a máquina parada: " + G.hud.WalkSays);
            w.Put(new Vector3(4, 0, 21.8f), 0, 45);
            w.Tick(0.02f);
            Check(w.Ahead is Belt && !w.Read(), "olhar para um tapete: " + G.hud.WalkSays);
            w.Put(new Vector3(6, 0, 21.5f), 90, -40);
            w.Tick(0.02f);
            Check(w.Ahead == null && G.hud.WalkSays == "", "olhar para o ar não diz nada");

            // Níveis.
            w.Put(new Vector3(7, 0, 9), 0);
            bool up = w.Climb(1);
            Check(up && w.Level == 1 && Mathf.Abs(w.At.y - Lift.LevelHeight) < 1e-4f && !w.Blocked(w.At) && !w.Climb(1), $"sobe-se ao nível 2 ({w.At}), e não há mais nenhum");
            w.Put(new Vector3(7, 0, 8.5f), 0);
            for (int i = 0; i < 200; i++) w.Move(new Stroll.Controls { go = Vector2.up }, 0.02f);
            Check(w.At.z < 9.4f && w.At.z > 9, $"em cima também se para no tapete ({w.At.z:0.00})");
            for (int i = 0; i < 4000; i++) { if (i % 100 == 0) w.Turn(new Vector2(R(-120, 120), 0)); w.Move(new Stroll.Controls { go = Vector2.up, run = true }, 0.02f); }
            Check(FactoryGrid.Inside(FactoryGrid.On(1, new Vector2Int(Mathf.RoundToInt(w.At.x), Mathf.RoundToInt(w.At.z)))), $"e não se cai de cima ({w.At})");
            Check(w.Climb(-1) && w.Level == 0 && !w.Blocked(w.At), "e volta-se a descer");

            long made = stopped.Core.Processed + G.grid.entities.OfType<Machine>().Sum(m => m.Core.Processed);
            yield return Run(20, null, null);
            Check(G.grid.entities.OfType<Machine>().Sum(m => m.Core.Processed) + stopped.Core.Processed > made, "a fábrica continua a trabalhar enquanto se anda");
            G.StopWalking();
            Check(!G.Walking && cam == (G.rig.cam.fieldOfView, G.rig.cam.nearClipPlane, G.rig.cam.cullingMask) && G.grid.entities.Count == things, "ao sair, a câmara e a fábrica ficam como estavam");
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>Andar a pé com o rato e o teclado (-parte andar).</summary>
        IEnumerator StrollLook()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.warehouse.Endless = true;
            var stopped = StrollTrial.Build(g);
            g.simSpeed = 1;
            yield return Until(() => stopped.Core.Blocked, 60);
            g.rig.LookAt(new Vector3(8, 0, 9), 14, 0, 45);
            yield return Wait(0.5f);
            g.hud.ShowMenu(true);
            yield return Wait(0.3f);
            Shot("andar_menu");
            yield return Wait(0.2f);
            yield return ClickUi("menu-walk");
            yield return Wait(0.6f);
            Check(g.Walking && !Seen(Root.Q("ring")) && Seen(Root.Q("walk-keys")), "o botão do Menu põe a andar a pé, e os botões de construir desaparecem");
            Shot("andar_1");
            var w = g.Stroll;
            foreach (var (name, at, yaw, pitch) in new[]
                     {
                         ("maquina", new Vector3(6.3f, 0, 21.2f), 0f, 6f), ("forno", new Vector3(8.6f, 0, 8.9f), -55, 4), ("corredor", new Vector3(3, 0, 13), 60, 4), ("estantes", new Vector3(-3, 0, 12), -90, 4), ("portao", new Vector3(-8, 0, 2), 180, 4),
                         ("fora", new Vector3(-8, 0, -9), 0, 0), ("teto", new Vector3(12, 0, 17), 200, -25), ("pes", new Vector3(12, 0, 17), 200, 70)
                     })
            {
                w.Put(at, yaw, pitch);
                w.forced = new Stroll.Controls { go = name is "corredor" or "pes" ? new Vector2(0, 0.4f) : default };
                yield return Wait(0.6f);
                Shot("andar_" + name);
                yield return Wait(0.15f);
            }
            w.forced = default(Stroll.Controls);
            w.Climb(1);
            w.Put(new Vector3(7, 0, 7), 20, 12);
            yield return Wait(0.6f);
            Shot("andar_nivel2");
            yield return Wait(0.2f);
            w.Climb(-1);
            w.Put(new Vector3(6.3f, 0, 21.2f), 0, 6);
            yield return Wait(0.4f);
            Check(w.Read(), "E abre os Detalhes");
            yield return Wait(0.6f);
            Shot("andar_detalhes");
            Check(Seen(Root.Q("about")) && Root.Q("bar-machines") is not VisualElement bar || Root.Q("about") != null && Root.Q("about").worldBound.width > 10, "os Detalhes aparecem");
            yield return ClickUi("about-close");
            yield return Wait(0.5f);
            Check(g.Walking && !w.Reading && !Seen(Root.Q("about")), "fechar os Detalhes volta a pôr a andar");
            g.StopWalking();
            yield return Wait(0.5f);
            Shot("andar_fim");
            yield return Wait(0.2f);
            Check(!g.Walking && !Seen(Root.Q("walk-keys")), "e sai-se para a vista de cima");
        }
    }
}
