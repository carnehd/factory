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
        static float HoleArea(float d) => 12 * d * d / 4 * Mathf.Tan(Mathf.PI / 12);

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

        static ToolStep Join(Fixing f, float depth = 0, float turn = 0, float shift = 0) =>
            new ToolStep { type = ToolType.Junta, fixing = f, depth = depth, turn = turn, shiftA = shift };

        static Order OrderNamed(string title)
        {
            var book = new OrderBook(1);
            for (int i = 0; i < 40 && book.Current.title != title; i++) book.Skip();
            Assert.AreEqual(title, book.Current.title);
            return book.Current;
        }

        [Test]
        public void RocketBodyAndNoseOnlyJoinWhenTheyReallyFit()
        {
            var o = OrderNamed("Foguetão: corpo e nariz");
            PartShape body = o.parts[0], nose = o.parts[1];
            foreach (var f in new[] { Fixing.Cola, Fixing.Pregos })
            {
                var r = Joint.Make(body, nose, Join(f));
                Assert.IsNull(r.problem, f.ToString());
                Assert.AreEqual(1250, r.contact, 20);
                Assert.AreEqual(body.volume + nose.volume, r.main.volume, 1e-4);
                Assert.AreEqual(body.size.y + nose.size.y, r.main.size.y, 1e-4);
                AssertClosed(r.main);
                Assert.IsTrue(o.Accepts(r.main));
            }
            Assert.IsNotNull(Joint.Make(body, nose, Join(Fixing.Solda)).problem, "madeira não se solda");
            Assert.IsNotNull(Joint.Make(body, nose, Join(Fixing.Encaixe)).problem, "não há furo onde entrar");
            // O movimento pede para avançar, mas a peça pára ao bater.
            Assert.AreEqual(0, Joint.Make(body, nose, Join(Fixing.Cola, 0.1f)).depth, 1e-4);
            StringAssert.Contains("cm²", Joint.Make(body, nose, Join(Fixing.Cola, 0, 0, 0.38f)).problem);
            StringAssert.Contains("não se tocam", Joint.Make(body, nose, Join(Fixing.Cola, 0, 0, 0.6f)).problem);
            // Ao contrário, o corpo ficava apoiado no bico.
            Assert.IsNotNull(Joint.Make(nose, body, Join(Fixing.Cola)).problem);
            Assert.IsFalse(o.Accepts(body));
        }

        [Test]
        public void IronIsWeldedAndPegsNeedTheRightHole()
        {
            var bar = PartShape.Raw(new RawKind(RawForm.Barra, Substance.Ferro));
            var cross = Joint.Make(bar, bar, Join(Fixing.Solda, 0, 90));
            Assert.IsNull(cross.problem);
            Assert.AreEqual(2500, cross.contact, 5);
            Assert.IsNotNull(Joint.Make(bar, bar, Join(Fixing.Cola, 0, 90)).problem, "a cola não segura ferro");
            Assert.IsNotNull(Joint.Make(bar, PartShape.Raw(RawForm.Barra), Join(Fixing.Solda, 0, 90)).problem, "ferro com madeira não solda");

            var o = OrderNamed("Roda com eixo");
            PartShape wheel = o.parts[0], axle = o.parts[1];
            // Sem dizer quanto, desce até à mesa.
            var r = Joint.Make(wheel, axle, Join(Fixing.Encaixe));
            Assert.IsNull(r.problem);
            Assert.AreEqual(0.2f, r.depth, 1e-3);
            Assert.IsTrue(o.Accepts(r.main));
            Assert.AreEqual(0.1f, Joint.Make(wheel, axle, Join(Fixing.Encaixe, 0.1f)).depth, 1e-4, "ou só até onde se pede");
            PartShape Pin(float d) => Processor.Apply(PartShape.Raw(RawForm.Cilindro), new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = d }).main;
            foreach (float d in new[] { 0.1f, 0.22f, 0.32f, 0.39f, 0.4f }) Assert.IsNull(Joint.Make(wheel, Pin(d), Join(Fixing.Encaixe)).problem, d.ToString());
            StringAssert.Contains("mais estreito", Joint.Make(wheel, Pin(0.44f), Join(Fixing.Encaixe)).problem);
            StringAssert.Contains("sem tocar", Joint.Make(wheel, Pin(0.3f), Join(Fixing.Cola)).problem);
        }

        static PartShape Worked(PartShape s, params ToolStep[] steps)
        {
            foreach (var t in steps) s = Processor.Apply(s, t).main;
            return s;
        }

        static ToolStep Round(float thick) => new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = thick };

        [Test]
        public void TheSameMovementJoinsAnyPairThatFits()
        {
            var join = Join(Fixing.Encaixe);
            // O par que o jogador montou: dois cubos torneados, um com um furo de 40 e outro reduzido a 22.
            var tube = Worked(Cube, Round(1), Hole(0, 0, 0.4f));
            var r = Joint.Make(tube, Worked(Cube, Round(0.22f)), join);
            Assert.IsNull(r.problem);
            Assert.AreEqual(1, r.depth, 1e-3);
            Assert.AreEqual(1, r.main.size.y, 1e-3);
            // A mesma máquina, sem mudar nada, com outras formas.
            Assert.IsNull(Joint.Make(Worked(Cube, Hole(0, 0, 0.4f)), PartShape.Raw(RawForm.Varão), join).problem, "varão num bloco furado");
            Assert.IsNull(Joint.Make(Worked(Cube, Hole(0, 0, 0.6f)), Worked(Cube, Round(0.6f)), join).problem, "pino com a medida do furo");
            var blind = Joint.Make(Worked(Cube, Hole(0, 0, 0.5f, 0.3f)), PartShape.Raw(RawForm.Varão), join);
            Assert.IsNull(blind.problem, "furo que não atravessa");
            Assert.AreEqual(0.3f, blind.depth, 1e-3);
            var square = Worked(Cube, Blade(90, 0, 0.5f, 0.65f, 0.5f), Blade(90, 180, 0.5f, 0.35f, 0.5f), Blade(90, 90, 0.5f, 0.5f, 0.35f), Blade(90, 270, 0.5f, 0.5f, 0.65f));
            Assert.IsNull(Joint.Make(Worked(Cube, Hole(0, 0, 0.5f)), square, join).problem, "pino quadrado num furo redondo");
            var jar = Processor.Apply(Sand, new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro, size = new Vector3(0.6f, 0.7f, 0.6f), hollow = true }).main;
            Assert.IsNull(Joint.Make(jar, PartShape.Raw(RawForm.Varão), join).problem, "varão num copo");
            // E o que não encaixa continua a não juntar.
            StringAssert.Contains("não entrou", Joint.Make(Cube, PartShape.Raw(RawForm.Varão), join).problem);
            StringAssert.Contains("não entrou", Joint.Make(tube, Worked(Cube, Round(0.5f)), join).problem);
            StringAssert.Contains("garra", Joint.Make(Worked(Cube, Round(0.3f)), Worked(Cube, Blade(0, 0, 0.5f, 0.5f, 0.2f), Hole(0, 0, 0.4f)), join).problem);
        }

        [Test]
        public void PartsAlsoMeetFromTheFront()
        {
            var block = Worked(Cube, Hole(90, 90, 0.3f));
            var rod = Worked(Cube, Round(0.3f), new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 });
            // A meia altura: o centro do varão fica a 50 cm da mesa.
            foreach (var face in new[] { JointFace.Frente, JointFace.Trás })
            {
                var s = new ToolStep { type = ToolType.Junta, fixing = Fixing.Encaixe, face = face, shiftB = 0.35f, depth = 0.6f };
                var r = Joint.Make(block, rod, s);
                Assert.IsNull(r.problem, face.ToString());
                Assert.AreEqual(0.6f, r.depth, 1e-3);
                s.depth = 0;
                r = Joint.Make(block, rod, s);
                Assert.IsNull(r.problem, "avança até a garra deixar de caber");
                Assert.AreEqual(0.8f, r.depth, 1e-3);
                s.shiftB = 0;
                Assert.AreEqual(0, Joint.Make(block, rod, s).depth, 1e-3, "sem acertar no furo não entra");
            }
            var plate = Processor.Apply(Cube, Blade(90, 90, 0.5f, 0.5f, 0.7f)).main;
            var nail = new ToolStep { type = ToolType.Junta, fixing = Fixing.Pregos, face = JointFace.Frente };
            Assert.IsNull(Joint.Make(Cube, plate, nail).problem);
            StringAssert.Contains("comprido", Joint.Make(Cube, Cube, nail).problem);
        }

        [Test]
        public void NoPairEverEndsUpInsideEachOther()
        {
            var rng = new System.Random(11);
            float F() => (float)rng.NextDouble();
            PartShape Any()
            {
                var s = PartShape.Raw((RawForm)rng.Next(4));
                for (int i = rng.Next(4); i > 0; i--)
                {
                    var t = rng.Next(5) switch
                    {
                        0 => Blade(F() * 180, F() * 360, 0.3f + 0.4f * F(), 0.3f + 0.4f * F(), 0.3f + 0.4f * F()),
                        1 => Hole(rng.Next(2) * 90, rng.Next(4) * 90, 0.15f + 0.45f * F(), 0.3f + 0.7f * F()),
                        2 => new ToolStep { type = ToolType.Torno, profile = (TurnProfile)rng.Next(4), amount = 0.3f + 0.7f * F(), tip = F() },
                        3 => new ToolStep { type = ToolType.Rotador, axis = rng.Next(3), angle = F() * 180 },
                        _ => new ToolStep { type = ToolType.Prensa, amount = 0.5f + 0.4f * F() }
                    };
                    s = Processor.Apply(s, t).main;
                }
                return s;
            }
            int joined = 0;
            for (int n = 0; n < 250; n++)
            {
                PartShape a = Any(), b = Any();
                var s = new ToolStep { type = ToolType.Junta, fixing = (Fixing)rng.Next(4), face = (JointFace)rng.Next(3), turn = rng.Next(8) * 45, depth = rng.Next(2) * F() };
                if (rng.Next(2) == 0) { s.shiftA = F() * 0.6f - 0.3f; s.shiftB = F() * 0.3f; }
                var r = Joint.Make(a, b, s);
                string who = $"par {n}: {s.Key()}";
                Assert.LessOrEqual(Joint.Overlap(a, r.second, r.at), 0.004f, who);
                Assert.GreaterOrEqual(r.at.y - r.second.size.y * 0.5f, -a.size.y * 0.5f - 1e-3f, who);
                Assert.AreEqual(a.volume + b.volume, r.main.volume, 1e-3, who);
                if (r.Ok) joined++;
            }
            Assert.Greater(joined, 20);
            Debug.Log($"[Factory] Pares ao acaso juntos: {joined} de 250");
        }

        [Test]
        public void JoinedPartsCanStillBeWorkedOn()
        {
            var o = OrderNamed("Foguetão: corpo e nariz");
            foreach (var step in new[]
            {
                Blade(30, 20, 0.5f, 0.7f, 0.5f), Hole(90, 0, 0.2f), new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 },
                new ToolStep { type = ToolType.Prensa, amount = 0.7f }, new ToolStep { type = ToolType.Tinta, color = 1 },
                new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = 0.6f }
            })
            {
                var r = Processor.Apply(o.target, step);
                Assert.IsFalse(r.missed, step.type.ToString());
                Assert.AreEqual(2, r.main.bodies.Count, step.type.ToString());
                AssertClosed(r.main);
                if (r.offcut != null) Assert.AreEqual(o.target.volume, r.main.volume + r.offcut.volume, 1e-4);
            }
            // Cortar pela junta volta a separar as duas peças.
            var apart = Processor.Apply(o.target, Blade(0, 0, 0.5f, o.parts[0].size.y / o.target.size.y, 0.5f));
            Assert.AreEqual(1, apart.main.bodies.Count);
            Assert.AreEqual(1, apart.offcut.bodies.Count);
        }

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
            Assert.AreEqual(3, lib.items.Count);
            Assert.AreEqual("Minha", lib.items[0].name);
            Assert.IsTrue(lib.items[1].IsFurnace);
            Assert.IsTrue(lib.items[2].IsAssembler);
            // Depois de guardar, o forno apagado não volta a aparecer.
            lib.Remove(lib.items[1]);
            Assert.AreEqual(2, new BlueprintLibrary(path).items.Count);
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
