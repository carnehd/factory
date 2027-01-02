using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O que se sabe de um tapete, de um grupo ou de tudo o que está selecionado, e o que se pode regular nele.</summary>
    public sealed partial class Hud
    {
        static (string kind, string icon, string text) StateOf(List<Belt> l)
        {
            if (l.Exists(b => b.broken > 0)) return ("no", "warn", "Avariado");
            if (l.Exists(b => b.Refusing != null)) return ("no", "warn", "Peça que não serve");
            if (l.TrueForAll(b => b.shut)) return ("hm", "pause", "Desligado");
            if (l.Find(b => b.held && !b.shut) is Belt stop) return Waiting(stop);
            int worst = l.Max(b => Balance.WearState(b.wear));
            return (worst < 2 ? "ok" : worst == 2 ? "hm" : "no", worst < 2 ? "check" : "warn", Balance.WearNames[worst]);
        }

        /// <summary>O valor comum a todos, ou os dois extremos.</summary>
        static string Range(List<Belt> l, Func<Belt, float> of, Func<float, string> say)
        {
            float low = l.Min(of), high = l.Max(of);
            string a = say(low), b = say(high);
            return a == b ? a : $"{a} a {b}";
        }

        static string WeightOf(List<Belt> l) => "até " + Range(l, b => Balance.BeltMaxWeight(b.kind, b.resist), BeltRules.Kg);

        /// <summary>Quantas vezes mais se gasta do que no normal, pelo cursor, pelos erros e pela resistência.</summary>
        static float Wearing(Belt b) => Balance.PaceWear(b.Pace) * Balance.BeltResist(b.resist) * ((b.cause & BeltCare.WrongPart) != 0 ? Balance.RoughWear : 1) * ((b.cause & BeltCare.Jammed) != 0 ? Balance.JamWear : 1);

        static string LifeOf(List<Belt> l)
        {
            if (Game.I.care.Auto) return "não se gasta";
            float left = l.Min(b => Mathf.Max(0, 1 - b.wear) * Balance.BeltLife / Wearing(b));
            return left < 1 ? "menos de 1 dia" : $"{Mathf.FloorToInt(left)} dias";
        }

        static string OneKind(List<Belt> l, string[] of) => l.TrueForAll(b => b.kind == l[0].kind) ? of[(int)l[0].kind] : null;

        /// <summary>O que está mal, ou vazio: a avaria, a peça recusada, e o que o gasta depressa.</summary>
        static string TroubleOf(List<Belt> l)
        {
            if (l.Find(b => b.broken > 0) is Belt down) return $"Está avariado e parado. Repara-se sozinho em {Mathf.CeilToInt(down.broken / 60)} min, ou já, com um clique em \"Reparar\".";
            if (l.Find(b => b.Refusing != null) is Belt shut) return $"Está uma peça parada antes do tapete: {shut.Refusing}.";
            int cause = 0;
            foreach (var b in l) cause |= b.cause;
            if (cause != 0)
            {
                float times = l.Where(b => b.cause != 0).Max(b => Wearing(b) / Balance.BeltResist(b.resist));
                return $"Está a gastar-se {times:0} vezes mais depressa: {BeltCare.CauseOf(cause)}.";
            }
            int worst = l.Max(b => Balance.WearState(b.wear));
            return worst > 0 ? $"Por estar {Balance.WearNames[worst].ToLower()}, anda mais devagar. A manutenção põe-no como novo." : "";
        }

        /// <summary>Uma barra que se enche e muda de cor com o desgaste.</summary>
        static VisualElement WearBar(List<Action> live, Func<float> wear)
        {
            var track = Ui.Box("track", "wear-track");
            var fill = Ui.Box("fill");
            track.Add(fill);
            void Read()
            {
                float w = wear();
                int state = Balance.WearState(w);
                fill.style.width = Length.Percent(Mathf.Max(2, w * 100));
                fill.style.backgroundColor = state == 3 ? PaceRed : state == 2 ? PaceYellow : PaceGreen;
            }
            Read();
            live.Add(Read);
            return track;
        }

        static readonly Color PaceGreen = new Color(0.13f, 0.63f, 0.53f), PaceYellow = new Color(1, 0.76f, 0.13f), PaceRed = new Color(0.86f, 0.3f, 0.24f);

        static string Lower(string t) => char.ToLower(t[0]) + t.Substring(1);
    }
}
