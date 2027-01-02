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
            return worn > 0 ? $"Por estar {Balance.WearNames[worn].ToLower()}, anda mais devagar. A manutenção põe-no como novo." : $"Leva até {Mathf.RoundToInt(l.Rate)} peças por minuto.";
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
