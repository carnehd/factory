using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O que se regula num elevador: o nível, a velocidade e a manutenção.</summary>
    public sealed partial class Hud
    {
        /// <summary>Valores da faixa que mudam sozinhos.</summary>
        readonly List<Action> stripLive = new List<Action>();

        static string PerMinute(float rate) => Mathf.RoundToInt(rate) + " por min";

        /// <summary>O que está mal num elevador, ou o que ele leva agora.</summary>
        static string TroubleOf(LiftStation l)
        {
            if (l.broken > 0) return $"Avariado. Repara-se sozinho em {Mathf.CeilToInt(l.broken / 60)} min, ou já, em \"Reparar\".";
            if (l.Slow && !l.Matched) return "Leva menos peças do que o tapete lhe entrega. \"Acertar\" põe os dois ao mesmo ritmo.";
            if (l.Slow) return "Já está acertado com o tapete, mas há fila. Para levar mais peças, sobe-lhe o nível.";
            if (l.cause != 0) return $"Está a gastar-se {Balance.PaceWear(l.Pace) * ((l.cause & BeltCare.Jammed) != 0 ? Balance.JamWear : 1):0} vezes mais depressa: {BeltCare.CauseOf(l.cause)}.";
            int worn = Balance.WearState(l.wear);
            return worn > 0 ? $"Por estar {Balance.WearNames[worn].ToLower()}, anda a {Mathf.RoundToInt(Balance.WearSpeed(worn) * 100)}% da velocidade." : $"Leva até {Mathf.RoundToInt(l.Rate)} peças por minuto.";
        }

        void TuneStrip(VisualElement row, LiftStation l)
        {
            var up = Boxed(row, "Nível do elevador");
            for (int i = 0; i < Balance.LiftLevels; i++)
            {
                int ii = i, cost = Balance.LiftUpgrade(l.kind, l.level, i);
                // Um elevador de antes já pode andar mais depressa do que este nível dá.
                bool gains = i > l.level && l.RateAt(i) > l.RateAt(l.level);
                var b = Ui.Button($"{i + 1}: {PerMinute(l.RateAt(i))}{(gains ? ", " + Ui.Euro(cost) : "")}", () => { if (game.RaiseLift(l, ii)) RefreshStrip(); }, "text", "tall");
                b.name = "lift-level-" + i;
                b.EnableInClassList("on", i == l.level);
                b.SetEnabled(gains || i == l.level);
                if (i > l.level && !gains) b.tooltip = "Este elevador já anda a esta velocidade.";
                up.Add(b);
            }

            var pace = Boxed(row, "Velocidade");
            var box = Ui.Box("slide", "pace");
            box.Add(PaceZones());
            var slider = new Slider(Balance.MinPace, 100) { name = "lift-pace" };
            slider.SetValueWithoutNotify(l.Pace);
            slider.RegisterValueChangedCallback(e => { game.PaceLift(l, Mathf.RoundToInt(e.newValue)); foreach (var a in stripLive) a(); });
            stripLive.Add(() => { if (Mathf.RoundToInt(slider.value) != l.Pace) slider.SetValueWithoutNotify(l.Pace); });
            box.Add(slider);
            pace.Add(box);
            pace.Add(LiveText(stripLive, () => $"{l.Pace}%, {(Balance.PaceWear(l.Pace) is int w && w == 1 ? "desgaste normal" : $"gasta-se {Balance.PaceWear(l.Pace)} vezes mais")}", "value", "pace-say"));

            var care = Boxed(row, "Desgaste");
            var worn = Ui.Box("belt-stat");
            worn.Add(LiveText(stripLive, () => $"{Mathf.RoundToInt(l.wear * 100)}%, {Balance.WearNames[Balance.WearState(l.wear)].ToLower()}", "value"));
            worn.Add(WearBar(stripLive, () => l.wear));
            care.Add(worn);
            var fix = Ui.Button("Manutenção", () => { game.CareLift(l); RefreshStrip(); RefreshRing(true); }, "text", "tall");
            fix.name = "lift-care";
            void Allow() => fix.SetEnabled(l.wear > 0.005f || l.broken > 0);
            Allow();
            stripLive.Add(Allow);
            care.Add(fix);
        }

        /// <summary>As cores por trás do cursor: verde, amarela e vermelha.</summary>
        static VisualElement PaceZones()
        {
            var zones = Ui.Box("pace-zones");
            foreach (var (span, color) in new[] { (Balance.GreenPace - Balance.MinPace, PaceGreen), (Balance.YellowPace - Balance.GreenPace, PaceYellow), (100 - Balance.YellowPace, PaceRed) })
            {
                var z = Ui.Box("pace-zone");
                z.style.flexGrow = span;
                z.style.backgroundColor = color;
                zones.Add(z);
            }
            return zones;
        }
    }
}
