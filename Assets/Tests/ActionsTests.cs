using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Factory.Tests
{
    /// <summary>Todas as ações do jogador passam pelo Game: os menus e o rato não mudam a fábrica diretamente.</summary>
    public class ActionsTests
    {
        const string Parts = "warehouse|orders|zones|lines|groups|library|grid|accounts|power|floors|dock|delivery";
        /// <summary>O que os menus podem chamar nestas partes: só perguntas e desenho.</summary>
        static readonly HashSet<string> Asks = new HashSet<string>
        {
            "Refuse", "RefuseMove", "RefuseDock", "Reaches", "NameOf", "IndexOf", "Refusal", "Fits", "Price", "Find", "FindAll", "Exists", "Contains", "Changes", "Touched", "Near", "Draw", "Show", "NewName",
            "HasShelf", "Least", "Room", "Jam", "Landings", "Held", "Outside", "Stored", "PowerOf", "Saving", "OrderByDescending", "Any", "After", "ToString", "About", "Floor", "Free", "Of", "Members", "Past"
        };

        static IEnumerable<string> Screens()
        {
            string root = Path.Combine(Application.dataPath, "Scripts");
            return Directory.GetFiles(Path.Combine(root, "UI"), "*.cs").Append(Path.Combine(root, "Factory", "BuildController.cs"));
        }

        static List<string> Wrong(string code)
        {
            var bad = new List<string>();
            foreach (Match m in Regex.Matches(code, $@"\bgame\.(?:{Parts})(?:\.\w+)*\.(\w+)\(")) if (!Asks.Contains(m.Groups[1].Value)) bad.Add(m.Value);
            foreach (Match m in Regex.Matches(code, $@"\bgame\.(?:(?:{Parts})\.[\w.]+|simSpeed|Money)\s*(?:[-+*/]?=(?![=>])|\+\+|--)")) if (!m.Value.Contains(".Changed ")) bad.Add(m.Value);
            // As mesmas mudanças, feitas através de outro nome.
            foreach (Match m in Regex.Matches(code, @"(?<!\bgame|\bKeyCode|\bKey)\.(?:SetRoute|TakeSimple|ClearStock|Unload|Sit|Halt|Return|SwitchPower)\b|\bbook\.Skip\b|\b(?:w|warehouse)\.(?:Order|Store|Add|Remove|Wanted\s*=(?!=))\b|\b[zl]\.(?:name|color|level)\s*=(?![=>])")) bad.Add(m.Value);
            return bad;
        }

        [Test]
        public void MenusOnlyAskTheGame()
        {
            var files = Screens().ToList();
            Assert.Greater(files.Count, 5);
            var bad = files.SelectMany(f => Wrong(File.ReadAllText(f)).Select(b => Path.GetFileName(f) + ": " + b)).ToList();
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>O vigia apanha mesmo o que deve: eram estas as mudanças que os menus faziam.</summary>
        [TestCase("game.warehouse.Order(Picked, amount);")]
        [TestCase("game.warehouse.yard.Clear(at);")]
        [TestCase("() => book.Skip()")]
        [TestCase("Ui.Button(\"a\", game.orders.TakeSimple, \"small\")")]
        [TestCase("l.SetRoute(ff, target);")]
        [TestCase("game.zones.Remove(z);")]
        [TestCase("z.color = (z.color + 1) % 8;")]
        [TestCase("e => l.name = e.newValue")]
        [TestCase("game.simSpeed = v;")]
        [TestCase("game.warehouse.Wanted = k;")]
        [TestCase("game.warehouse.docks[0].Unload(k, 6);")]
        [TestCase("d.Sit(c, 1);")]
        [TestCase("d.Halt(true);")]
        [TestCase("game.library.Remove(Draft);")]
        [TestCase("game.lines.all.Remove(l);")]
        public void CatchesDirectChanges(string code) => Assert.IsNotEmpty(Wrong(code));
    }
}
