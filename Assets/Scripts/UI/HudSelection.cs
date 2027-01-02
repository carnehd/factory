using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Como se escrevem as quantidades e as velocidades. O que se faz a várias coisas ao mesmo tempo está em HudBulk.</summary>
    public sealed partial class Hud
    {
        static string Count(int n, string one, string many) => n == 0 ? null : n == 1 ? "1 " + one : n + " " + many;

        static string Pace(float speed) => speed.ToString("0.0", Pt) + " células/s";
        static readonly System.Globalization.CultureInfo Pt = new System.Globalization.CultureInfo("pt-PT");
    }
}
