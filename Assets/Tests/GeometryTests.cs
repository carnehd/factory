using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Factory.Tests
{
    public class GeometryTests
    {
        static PartShape Cube => PartShape.Raw(RawForm.Cubo);
        static ToolStep Blade(float tilt, float yaw, float x, float y, float z) =>
            new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = new Vector3(x, y, z) };
        static ToolStep Hole(float tilt, float yaw, float d, float depth = 1) =>
            new ToolStep { type = ToolType.Broca, tilt = tilt, yaw = yaw, diameter = d, amount = depth };

        /// <summary>Área do polígono de 12 lados que a broca deixa.</summary>
        static float HoleArea(float d) => 12 * 0.5f * d * d / 4 * Mathf.Sin(2 * Mathf.PI / 12);

        /// <summary>Num sólido fechado a soma das áreas orientadas é zero.</summary>
        static void AssertClosed(PartShape s)
        {
            V3d sum = default;
            foreach (var p in s.polys) sum += p.plane.n * p.Area();
            Assert.Less(sum.Length, 1e-4, "A peça tem faces em falta");
        }

        [Test]
        public void CutAt40PercentSplitsTheVolume()
        {
            var r = Processor.Apply(Cube, Blade(0, 0, 0.5f, 0.4f, 0.5f));
            Assert.AreEqual(0.4f, r.main.volume, 1e-4);
            Assert.AreEqual(0.6f, r.offcut.volume, 1e-4);
            Assert.AreEqual(0.4f, r.main.size.y, 1e-4);
            AssertClosed(r.main);
            AssertClosed(r.offcut);
        }

        [Test]
        public void DiagonalCutGivesTwoEqualWedges()
        {
            var r = Processor.Apply(Cube, Blade(45, 0, 0.5f, 0.5f, 0.5f));
            Assert.AreEqual(0.5f, r.main.volume, 1e-4);
            Assert.AreEqual(1f, r.main.Similarity(r.offcut), 0.03f);
            AssertClosed(r.main);
        }

        [Test]
        public void DrillRemovesTheHole()
        {
            var r = Processor.Apply(Cube, Hole(0, 0, 0.4f));
            Assert.AreEqual(1 - HoleArea(0.4f), r.main.volume, 1e-4);
            AssertClosed(r.main);
            var half = Processor.Apply(Cube, Hole(0, 0, 0.4f, 0.5f));
            Assert.AreEqual(1 - HoleArea(0.4f) / 2, half.main.volume, 1e-4);
            AssertClosed(half.main);
        }

        [Test]
        public void CutThroughAHoleKeepsItOpen()
        {
            var holed = Processor.Apply(Cube, Hole(90, 0, 0.4f)).main;
            var r = Processor.Apply(holed, Blade(90, 0, 0.5f, 0.5f, 0.5f));
            Assert.AreEqual(holed.volume / 2, r.main.volume, 1e-4);
            AssertClosed(r.main);
            AssertClosed(r.offcut);
        }

        [Test]
        public void ManyRandomStepsKeepPartsClosed()
        {
            var rng = new System.Random(3);
            float F() => (float)rng.NextDouble();
            for (int n = 0; n < 60; n++)
            {
                var s = PartShape.Raw((RawForm)(n % 3));
                for (int i = 0; i < 6; i++)
                {
                    float before = s.volume;
                    ToolStep t;
                    switch (rng.Next(5))
                    {
                        case 0: t = Blade(F() * 180, F() * 360, 0.3f + F() * 0.4f, 0.3f + F() * 0.4f, 0.3f + F() * 0.4f); break;
                        case 1: t = new ToolStep { type = ToolType.Broca, tilt = F() * 180, yaw = F() * 360, diameter = 0.1f + F() * 0.4f, amount = 0.2f + F() * 0.8f, pos = new Vector3(F(), F(), F()) }; break;
                        case 2: t = new ToolStep { type = ToolType.Rotador, axis = rng.Next(3), angle = rng.Next(-36, 36) * 5 }; break;
                        case 3: t = new ToolStep { type = ToolType.Torno, profile = (TurnProfile)rng.Next(4), straight = rng.Next(2) == 0, radii = System.Array.ConvertAll(new float[9], _ => F()), axis = rng.Next(3), amount = 0.7f + F() * 0.3f, tip = F() }; break;
                        default: t = new ToolStep { type = ToolType.Prensa, amount = 0.5f + F() * 0.5f }; break;
                    }
                    var r = Processor.Apply(s, t);
                    float total = r.main.volume + (r.offcut?.volume ?? 0);
                    if (t.type == ToolType.Broca || t.type == ToolType.Torno) Assert.LessOrEqual(total, before + 1e-3, $"peça {n}, passo {i}");
                    else Assert.AreEqual(before, total, 2e-3, $"peça {n}, passo {i}: {t.type}");
                    AssertClosed(r.main);
                    s = r.main;
                }
            }
        }

        [Test]
        public void SameShapeInAnotherOrientationIsAccepted()
        {
            var wedge = Processor.Apply(Cube, Blade(45, 0, 0.5f, 0.5f, 0.5f)).main;
            var turned = Processor.Apply(wedge, new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 }).main;
            turned = Processor.Apply(turned, new ToolStep { type = ToolType.Rotador, axis = 1, angle = 90 }).main;
            Assert.Greater(turned.Similarity(wedge), 0.97f);
        }

        [Test]
        public void WrongShapesAreRejected()
        {
            var half = Processor.Apply(Cube, Blade(0, 0, 0.5f, 0.5f, 0.5f)).main;
            var wedge = Processor.Apply(Cube, Blade(45, 0, 0.5f, 0.5f, 0.5f)).main;
            var holed = Processor.Apply(Cube, Hole(0, 0, 0.4f)).main;
            Assert.Less(half.Similarity(wedge), Order.MinSimilarity);
            Assert.Less(holed.Similarity(Cube), Order.MinSimilarity);
            Assert.Less(half.Similarity(Cube), Order.MinSimilarity);
        }

        [Test]
        public void RocketPartsAreNotMistakenForEachOther()
        {
            var parts = new OrderBook(1).projectParts;
            Assert.AreEqual(4, parts.Count);
            foreach (var a in parts)
            {
                AssertClosed(a.target);
                foreach (var b in parts) Assert.AreEqual(a == b, a.target.Similarity(b.target) >= Order.MinSimilarity, a.part + " / " + b.part);
            }
        }

        [Test]
        public void LatheMakesRoundClosedShapes()
        {
            ToolStep Turn(TurnProfile p, int axis = 1) => new ToolStep { type = ToolType.Torno, profile = p, axis = axis };
            foreach (RawForm raw in System.Enum.GetValues(typeof(RawForm)))
                for (int axis = 0; axis < 3; axis++)
                    foreach (TurnProfile p in System.Enum.GetValues(typeof(TurnProfile)))
                    {
                        var r = Processor.Apply(PartShape.Raw(raw), Turn(p, axis));
                        AssertClosed(r.main);
                        // Se a forma cabia toda na peça, voltar a torneá-la não tira mais nada.
                        if (raw == RawForm.Cubo || raw == RawForm.Barra || axis == 1) Assert.IsTrue(Processor.Apply(r.main, Turn(p, axis)).missed, $"{raw} {p} {axis}");
                        AssertClosed(Processor.Apply(r.main, Blade(30, 20, 0.5f, 0.5f, 0.5f)).main);
                    }
            var ball = Processor.Apply(Cube, Turn(TurnProfile.Esfera)).main;
            Assert.AreEqual(Mathf.PI / 6, ball.volume, 0.01f);
            Assert.AreEqual(1, ball.size.y, 1e-4);
            var cone = Processor.Apply(Cube, Turn(TurnProfile.Cone)).main;
            Assert.AreEqual(Mathf.PI / 12, cone.volume, 0.01f);
            // Superfície lisa: a luz nunca salta mais de 1° entre faces vizinhas.
            var m = ball.Mesh;
            for (int i = 0; i < m.vertexCount; i++) Assert.Less(Vector3.Angle(m.normals[i], m.vertices[i]), 1f);
        }

        static PartShape Sand => PartShape.Raw(RawKind.Sand);

        [Test]
        public void FurnaceCastsSandIntoAnyGlassShape()
        {
            foreach (TurnProfile p in System.Enum.GetValues(typeof(TurnProfile)))
            {
                var step = new ToolStep { type = ToolType.Molde, profile = p, size = new Vector3(0.8f, 0.9f, 0.6f), tip = 0.5f };
                var full = Processor.Apply(Sand, step).main;
                AssertClosed(full);
                Assert.AreEqual(Substance.Vidro, full.substance, p.ToString());
                Assert.AreEqual(0.8f, full.size.x, 1e-3, p.ToString());
                Assert.AreEqual(p == TurnProfile.Esfera ? 0.8f : 0.9f, full.size.y, 1e-3, p.ToString());
                step.hollow = true;
                var hollow = Processor.Apply(Sand, step).main;
                AssertClosed(hollow);
                Assert.AreEqual(full.size.y, hollow.size.y, 1e-3, p.ToString());
                if (p == TurnProfile.Esfera) { Assert.AreEqual(full.volume, hollow.volume, 1e-4); continue; }
                Assert.Less(hollow.volume, full.volume * 0.75f, p.ToString());
                Assert.Less(hollow.Similarity(full), Order.MinSimilarity, p.ToString());
                // O vidro oco ainda pode ser cortado e furado.
                AssertClosed(Processor.Apply(hollow, Blade(30, 20, 0.5f, 0.5f, 0.5f)).main);
                var drilled = Processor.Apply(hollow, Hole(90, 0, 0.2f));
                AssertClosed(drilled.main);
                Assert.IsFalse(drilled.missed, p.ToString());
                Assert.AreEqual(Substance.Vidro, drilled.main.substance);
            }
        }

        [Test]
        public void EachMaterialFollowsItsRules()
        {
            var blade = Blade(0, 0, 0.5f, 0.5f, 0.5f);
            var mold = new ToolStep { type = ToolType.Molde, profile = TurnProfile.Bloco };
            Assert.IsTrue(Processor.Apply(Sand, blade).missed, "a areia não se corta");
            Assert.IsTrue(Processor.Apply(Cube, mold).missed, "o forno só aceita areia");
            var glass = Processor.Apply(Sand, mold).main;
            Assert.IsTrue(Processor.Apply(glass, new ToolStep { type = ToolType.Prensa, amount = 0.5f }).missed, "o vidro não se prensa");

            var iron = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Ferro));
            var cut = Processor.Apply(iron, blade);
            Assert.AreEqual(Substance.Ferro, cut.main.substance);
            Assert.AreEqual(Substance.Ferro, cut.offcut.substance);
            Assert.Greater(Tools.Duration(ToolType.Lamina, Substance.Ferro), Tools.Duration(ToolType.Lamina, Substance.Madeira));

            // A mesma forma noutro material não serve para a encomenda.
            var order = new OrderBook(1).Current;
            Assert.IsTrue(order.Accepts(Processor.Apply(Cube, blade).main));
            Assert.IsFalse(order.Accepts(cut.main));
        }

        [Test]
        public void OldSavedMachinesStillOpenAndGainAFurnace()
        {
            string path = System.IO.Path.Combine(Application.temporaryCachePath, "maquinas-antigas.json");
            System.IO.File.WriteAllText(path, "{\"items\":[{\"id\":\"a\",\"name\":\"Minha\",\"color\":1,\"steps\":[{\"type\":0,\"tilt\":45.0}]}]}");
            var lib = new BlueprintLibrary(path);
            Assert.AreEqual(2, lib.items.Count);
            Assert.AreEqual("Minha", lib.items[0].name);
            Assert.IsTrue(lib.items[1].IsFurnace);
            // Depois de guardar, o forno apagado não volta a aparecer.
            lib.Remove(lib.items[1]);
            Assert.AreEqual(1, new BlueprintLibrary(path).items.Count);
            System.IO.File.Delete(path);
        }

        [Test]
        public void DrawnProfileIsTurnedAndSaved()
        {
            var step = new ToolStep { type = ToolType.Torno, profile = TurnProfile.Desenho, radii = new[] { 1, 0.5f, 0.5f, 0.5f, 0.1f, 0.5f, 0.5f, 1, 0 }, straight = true };
            var s = Processor.Apply(Cube, step).main;
            double v = 0;
            for (int i = 0; i < 8; i++)
            {
                double a = step.radii[i] / 2, b = step.radii[i + 1] / 2;
                v += System.Math.PI / 3 / 8 * (a * a + a * b + b * b);
            }
            Assert.AreEqual(v, s.volume, 0.01 * v);
            AssertClosed(s);
            // Um corte ao alto por uma forma com cinturas continua a fechar, e as metades somam o todo.
            var r = Processor.Apply(s, Blade(90, 0, 0.5f, 0.5f, 0.5f));
            AssertClosed(r.main);
            Assert.AreEqual(s.volume, r.main.volume + r.offcut.volume, 1e-3);
            Assert.AreEqual(1, r.main.volume / r.offcut.volume, 0.01f);

            var copy = step.Clone();
            copy.radii[0] = 0.3f;
            Assert.AreEqual(1, step.radii[0], "a cópia partilha o desenho");
            Assert.AreNotEqual(step.Key(), copy.Key());
            Assert.AreEqual(step.Key(), JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(step)).Key());
        }

        [Test]
        public void PressKeepsTheVolume()
        {
            var r = Processor.Apply(Cube, new ToolStep { type = ToolType.Prensa, amount = 0.5f });
            Assert.AreEqual(1f, r.main.volume, 1e-4);
            Assert.AreEqual(0.5f, r.main.size.y, 1e-4);
        }

        [Test]
        public void EveryOrderCanBeMadeAndDiffersFromRawMaterial()
        {
            var book = new OrderBook(1);
            var titles = new List<string>();
            for (int i = 0; i < 30; i++)
            {
                var o = book.Current;
                titles.Add(o.title);
                Assert.IsTrue(o.Accepts(o.target), o.title);
                Assert.IsFalse(o.Accepts(PartShape.Raw(o.raw)), o.title + " aceita a peça raw");
                while (book.Current == o) book.Deliver();
            }
            CollectionAssert.AllItemsAreUnique(titles);
        }
    }
}
