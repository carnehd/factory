using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Janela das Contas: o dia de hoje, a previsão para amanhã, os dias anteriores e o que rende cada produto.</summary>
    public sealed partial class Hud
    {
        static string Signed(int v) => (v > 0 ? "+" : "") + Ui.Euro(v);

        static readonly (string name, string icon, string colour, Func<DayData, int> of, Func<Accounts.Rates, double> rate)[] bills =
        {
            ("Luz", "bolt", "bill-light", d => d.Light, r => r.light),
            ("Água", "drop", "bill-water", d => d.Water, r => r.water),
            ("Manutenção", "wrench", "bill-upkeep", d => d.Care, r => r.upkeep),
            ("Renda", "home", "bill-rent", d => d.Rent, r => r.rent)
        };

    }
}
