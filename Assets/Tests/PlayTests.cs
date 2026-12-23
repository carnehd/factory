using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Factory.Tests
{
    public class PlayTests
    {
        [SetUp]
        public void OwnMachines()
        {
            if (Application.isPlaying) return;
            string folder = System.IO.Path.GetFullPath("Temp/testes");
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            System.IO.Directory.CreateDirectory(folder);
            UnityEditor.SessionState.SetString("Factory.saveFolder", folder);
        }

        [TearDown]
        public void PlayerMachines()
        {
            UnityEditor.SessionState.EraseString("Factory.saveFolder");
            Game.saveFolder = null;
        }

        /// <summary>Entra em Play duas vezes seguidas, para apanhar restos guardados da primeira.</summary>
        [UnityTest]
        public IEnumerator ExampleLineEarnsMoneyInTheEditor([Values(1, 2)] int run)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
            yield return new EnterPlayMode();
            yield return null;
            Game.I.BuildExample();
            Game.I.simSpeed = 4;
            float end = Time.realtimeSinceStartup + 40;
            while (Game.I.Delivered < 3 && Time.realtimeSinceStartup < end) yield return null;
            Assert.GreaterOrEqual(Game.I.Delivered, 3);
            Assert.AreEqual(0, Game.I.Wrong);
            yield return new ExitPlayMode();
        }

        static Vector2Int C(int x, int y) => new Vector2Int(x, y);

        static Vector2Int[] Line(Vector2Int a, Vector2Int b)
        {
            var l = new System.Collections.Generic.List<Vector2Int> { a };
            while (a != b) { a += C(System.Math.Sign(b.x - a.x), a.x == b.x ? System.Math.Sign(b.y - a.y) : 0); l.Add(a); }
            return l.ToArray();
        }

        [UnityTest]
        public IEnumerator SecondOutletSendsTheOffcutAsideAndBlocksWhenFull()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
            yield return new EnterPlayMode();
            yield return null;
            var g = Game.I;
            var bp = new MachineBlueprint { steps = { new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida2 } } };
            g.Supply(RawForm.Cubo);
            var m = g.PlaceMachine(bp, C(9, 7), 1);
            g.PlaceBelts(Line(Dock.Out, C(8, 7)));
            g.PlaceBelts(Line(C(10, 7), Delivery.In));
            g.PlaceBelts(Line(C(9, 6), C(9, 3)));
            g.simSpeed = 4;
            float end = Time.realtimeSinceStartup + 40;
            while (!(m.Core.Blocked && ((Belt)g.grid[C(9, 3)]).occupant != null) && Time.realtimeSinceStartup < end) yield return null;
            var side = ((Belt)g.grid[C(9, 3)]).occupant;
            Assert.IsNotNull(side, "a sobra não chegou ao ramo lateral");
            Assert.AreEqual(0.5f, side.Shape.volume, 1e-3);
            Assert.IsTrue(m.Core.Blocked, "a máquina devia parar com o ramo lateral cheio");

            // Ligar o ramo à linha principal volta a pôr tudo a andar.
            int before = g.Delivered;
            g.PlaceBelts(Line(C(9, 3), C(14, 3)));
            g.PlaceBelts(Line(C(14, 3), C(14, 7)));
            end = Time.realtimeSinceStartup + 40;
            while (g.Delivered + g.Wrong < before + 6 && Time.realtimeSinceStartup < end) yield return null;
            Assert.GreaterOrEqual(g.Delivered + g.Wrong, before + 6);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator BuildingAndDeletingWhileRunningNeverBreaks()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
            yield return new EnterPlayMode();
            yield return null;
            var g = Game.I;
            var rng = new System.Random(5);
            g.BuildExample();
            g.simSpeed = 4;
            for (int i = 0; i < 1500; i++)
            {
                if (i % 5 == 0)
                {
                    var a = C(rng.Next(2, 22), rng.Next(0, 14));
                    switch (rng.Next(5))
                    {
                        case 0: g.PlaceBelts(Line(a, C(rng.Next(2, 22), rng.Next(0, 14)))); break;
                        case 1: g.PlaceMachine(g.library.items[rng.Next(g.library.items.Count)], a, rng.Next(4)); break;
                        case 2: case 3: if (g.grid[a] != null) g.RemoveEntity(g.grid[a]); break;
                        default: g.Supply(rng.Next(4) == 0 ? RawKind.Sand : new RawKind((RawForm)rng.Next(4), (Substance)rng.Next(2))); break;
                    }
                }
                if (i % 400 == 399) foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
                if (i % 400 == 0) g.BuildExample();
                yield return null;
            }
            foreach (var e in g.grid.entities.ToArray()) g.RemoveEntity(e);
            yield return null;
            Assert.AreEqual(0, g.belts.Count, "ficaram peças soltas sem tapete");
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator SandBecomesGlassOnTheLine()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
            yield return new EnterPlayMode();
            yield return null;
            var g = Game.I;
            while (g.orders.Current.title != "Vidro de janela") g.orders.Skip();
            g.PlaceMachine(g.library.items.Find(b => b.IsFurnace), C(9, 7), 1);
            g.PlaceBelts(Line(Dock.Out, C(8, 7)));
            g.PlaceBelts(Line(C(10, 7), Delivery.In));
            g.Supply(RawKind.Sand);
            g.simSpeed = 4;
            float end = Time.realtimeSinceStartup + 50;
            while (g.Delivered < 3 && Time.realtimeSinceStartup < end) yield return null;
            Assert.GreaterOrEqual(g.Delivered, 3);
            Assert.AreEqual(0, g.Wrong);
            yield return new ExitPlayMode();
        }

        /// <summary>Corpo num ramo, nariz noutro, e a montagem a juntar os dois.</summary>
        static Machine RocketLine(ToolStep join)
        {
            var g = Game.I;
            g.Supply(RawForm.Varão);
            var body = new MachineBlueprint { name = "Corpo", rawForm = RawForm.Varão, steps = { new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.8f, 0.5f) }, new ToolStep { type = ToolType.Tinta, color = 4 } } };
            var nose = new MachineBlueprint { name = "Nariz", rawForm = RawForm.Varão, steps = { new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.35f, 0.5f) },
                new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cone }, new ToolStep { type = ToolType.Tinta, color = 0 } } };
            g.PlaceMachine(body, C(8, 7), 1);
            g.PlaceMachine(nose, C(8, 10), 1);
            g.PlaceBelts(Line(Dock.Out, C(7, 7)));
            g.PlaceBelts(Line(C(9, 7), C(11, 7)));
            var m = g.PlaceMachine(new MachineBlueprint { name = "Juntar", steps = { join } }, C(12, 7), 1);
            g.PlaceBelts(Line(C(4, 7), C(4, 10)));
            g.PlaceBelts(Line(C(4, 10), C(7, 10)));
            g.PlaceBelts(Line(C(9, 10), C(12, 10)));
            g.PlaceBelts(Line(C(12, 10), C(12, 9)));
            g.PlaceBelts(Line(C(13, 7), Delivery.In));
            return m;
        }

        [UnityTest]
        public IEnumerator TwoBranchesMeetInTheJoiningMachine([Values(Fixing.Cola, Fixing.Pregos)] Fixing fixing)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
            yield return new EnterPlayMode();
            yield return null;
            var g = Game.I;
            while (g.orders.Current.title != "Foguetão: corpo e nariz") g.orders.Skip();
            Assert.IsNotNull(RocketLine(new ToolStep { type = ToolType.Junta, fixing = fixing }));
            g.simSpeed = 4;
            float end = Time.realtimeSinceStartup + 60;
            while (g.Delivered < 2 && Time.realtimeSinceStartup < end) yield return null;
            Assert.GreaterOrEqual(g.Delivered, 2);
            Assert.AreEqual(0, g.Wrong);
            yield return new ExitPlayMode();
        }

        /// <summary>O caso do jogador: um pino fino e um cilindro furado, com a máquina acabada de criar.</summary>
        [UnityTest]
        public IEnumerator AThinPegDropsIntoAWideHole()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
            yield return new EnterPlayMode();
            yield return null;
            var g = Game.I;
            var m = RocketLine(new ToolStep { type = ToolType.Junta, fixing = Fixing.Encaixe });
            g.Supply(RawForm.Cubo);
            ToolStep Round(float thick) => new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = thick };
            ((Machine)g.grid[C(8, 7)]).Refit(new MachineBlueprint { name = "Tubo", steps = { Round(1), new ToolStep { type = ToolType.Broca } } });
            ((Machine)g.grid[C(8, 10)]).Refit(new MachineBlueprint { name = "Pino", steps = { Round(0.22f) } });
            g.simSpeed = 4;
            float end = Time.realtimeSinceStartup + 60;
            while (m.Core.Processed < 2 && Time.realtimeSinceStartup < end) yield return null;
            Assert.GreaterOrEqual(m.Core.Processed, 2);
            Assert.IsNull(m.Core.Problem);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator PartsThatDoNotFitAreNeverJoined()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
            yield return new EnterPlayMode();
            yield return null;
            var g = Game.I;
            while (g.orders.Current.title != "Foguetão: corpo e nariz") g.orders.Skip();
            var m = RocketLine(new ToolStep { type = ToolType.Junta, shiftA = 0.6f });
            g.simSpeed = 4;
            float end = Time.realtimeSinceStartup + 60;
            while (g.Wrong < 2 && Time.realtimeSinceStartup < end) yield return null;
            Assert.AreEqual(0, g.Delivered);
            Assert.GreaterOrEqual(g.Wrong, 2, "o corpo devia seguir sozinho");
            StringAssert.Contains("não se tocam", m.Core.Problem);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator RocketBodiesReachTheShelf()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
            yield return new EnterPlayMode();
            yield return null;
            var g = Game.I;
            while (g.orders.Current.part != "Corpo") g.orders.Skip();
            var bp = new MachineBlueprint { rawForm = RawForm.Varão, steps = {
                new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.8f, 0.5f) }, new ToolStep { type = ToolType.Tinta, color = 4 } } };
            g.PlaceMachine(bp, C(9, 7), 1);
            g.PlaceBelts(Line(Dock.Out, C(8, 7)));
            g.PlaceBelts(Line(C(10, 7), Delivery.In));
            g.Supply(RawForm.Varão);
            g.simSpeed = 4;
            float end = Time.realtimeSinceStartup + 40;
            while (g.orders.Current.part == "Corpo" && Time.realtimeSinceStartup < end) yield return null;
            Assert.AreEqual(OrderBook.RocketCount, g.shelf.Count("Corpo"));
            Assert.AreEqual("Aleta", g.orders.Current.part);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator WarehouseGrowsAndShrinksWithTheLineRunning()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
            yield return new EnterPlayMode();
            yield return null;
            var g = Game.I;
            Assert.AreEqual(24, FactoryGrid.Width);
            g.BuildExample();
            g.simSpeed = 4;
            IEnumerator Deliver(int n)
            {
                int d = g.Delivered + g.Wrong;
                for (float end = Time.realtimeSinceStartup + 40; g.Delivered + g.Wrong < d + n && Time.realtimeSinceStartup < end;) yield return null;
                Assert.GreaterOrEqual(g.Delivered + g.Wrong, d + n, "a linha parou com largura " + FactoryGrid.Width);
            }
            yield return Deliver(2);
            int money = g.Money;
            Assert.IsTrue(g.ResizeWarehouse(40, 30));
            Assert.AreEqual(C(38, 7), Delivery.In);
            Assert.IsTrue(g.grid[C(38, 7)] is Delivery && g.grid[C(22, 7)] is Belt && g.grid.Free(C(22, 8)));
            Assert.AreEqual(money, g.Money, "esticar o tapete não custa dinheiro");
            yield return Deliver(4);
            money = g.Money;
            Assert.IsNotNull(g.PlaceMachine(g.library.items[0], C(30, 25), 0), "a zona nova aceita máquinas");
            Assert.IsFalse(g.ResizeWarehouse(24, 14), "não encolhe por cima de uma máquina");
            Assert.AreEqual(40, FactoryGrid.Width);
            g.RemoveEntity(g.grid[C(30, 25)]);
            Assert.IsTrue(g.ResizeWarehouse(24, 14));
            Assert.AreEqual(money, g.Money, "aumentar e encolher não dá dinheiro");
            yield return Deliver(4);
            Assert.IsFalse(g.ResizeWarehouse(5, 900));
            Assert.AreEqual(24, FactoryGrid.Width);
            Assert.AreEqual(100, FactoryGrid.Height);
            yield return new ExitPlayMode();
        }
    }
}
