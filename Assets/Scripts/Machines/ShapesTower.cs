using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// A torre de formas: um objeto só de formas básicas, com 14 peças de quatro materiais, tirado de Conceitos/objeto-formas-1.png.
    /// Com -formas o jogo abre numa cópia da fábrica, com ela à frente. As medidas são as que se escolhem à mão na Oficina, e o comprido da torre é o fundo.
    /// </summary>
    public static class ShapesTower
    {
        public const string Title = "Torre de formas";
        public const int Red = 0, Blue = 1, Yellow = 2, Green = 3, White = 4;
        public static bool forced;
        public static bool On => forced || Array.IndexOf(Environment.GetCommandLineArgs(), "-formas") >= 0;

        // ---------- Passos ----------

        /// <summary>Tira o que está acima desta altura.</summary>
        static ToolStep Top(float at) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, at, 0.5f) };
        /// <summary>Tira o que está para lá deste sítio, ao fundo.</summary>
        static ToolStep Back(float at) => new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 270, pos = new Vector3(0.5f, 0.5f, at) };
        /// <summary>Tira o que está para o lado.</summary>
        static ToolStep Side(float at, bool other = false) => new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = other ? 180 : 0, pos = new Vector3(at, 0.5f, 0.5f) };
        /// <summary>De canto a canto: fica uma cunha, alta à frente e em bico ao fundo.</summary>
        static ToolStep Slope() => new ToolStep { type = ToolType.Lamina, tilt = 45, yaw = 270 };
        static ToolStep Round(float wide, TurnProfile shape = TurnProfile.Cilindro, float tip = 0) => new ToolStep { type = ToolType.Torno, profile = shape, amount = wide, tip = tip };
        static ToolStep Hole(float d, float deep = 1, float z = 0.5f) => new ToolStep { type = ToolType.Broca, diameter = d, amount = deep, pos = new Vector3(0.5f, 0.5f, z) };
        /// <summary>Um furo que entra pelo fundo.</summary>
        static ToolStep BackHole(float d, float deep, float y) => new ToolStep { type = ToolType.Broca, diameter = d, amount = deep, tilt = 90, yaw = 270, pos = new Vector3(0.5f, y, 0.5f) };
        static ToolStep Roll(int axis, float angle) => new ToolStep { type = ToolType.Rotador, axis = axis, angle = angle };
        static ToolStep Mold(TurnProfile shape, float wide, float high) => new ToolStep { type = ToolType.Molde, profile = shape, size = new Vector3(wide, high, wide) };

        static RawKind Wood(RawForm f) => new RawKind(f, Substance.Madeira);

        /// <summary>O entalhe do bloco: aberto por cima e de um dos lados.</summary>
        static ToolStep Notch() => new ToolStep
        {
            type = ToolType.Fresa, mill = MillMode.Caixa, path = MillPath.Retangulo, form = MillTip.Direita, diameter = 0.03f, depth = 0.1f,
            size = new Vector3(0.1613f, 0.5f, 0.7f), pos = new Vector3(0.8f, 0.5f, 0.5323f)
        };

        const float Long = 1.2f;

        public static List<Lantern.Piece> Pieces() => new List<Lantern.Piece>
        {
            new Lantern.Piece { name = "Base", raw = Wood(RawForm.Barra), how = "Barra. Lâmina a 20 cm de altura, outra de pé a 40 de lado e outra a 100 de fundo. Serra de copo de 26, 10 cm de fundo, a 33 cm do meio para a frente.",
                steps = new[] { Top(0.4f), Side(0.8f), Back(1 / Long), Hole(0.26f, 0.5f, 0.17f) } },
            new Lantern.Piece { name = "Bloco", raw = Wood(RawForm.Barra), how = "Barra. Lâmina a 20 cm de altura, a 40 de lado e a 62 de fundo. Fresa: caixa em retângulo, ponta direita 3, 10 cm de fundo, encostada a um dos lados.",
                steps = new[] { Top(0.4f), Side(0.8f), Back(0.62f / Long), Notch() } },
            new Lantern.Piece { name = "Coluna", raw = Wood(RawForm.Varão), how = "Varão. Lâmina a 60 cm de altura. Torno em cilindro, 22 cm de diâmetro.",
                steps = new[] { Top(0.5f), Round(0.55f) } },
            new Lantern.Piece { name = "Anel", raw = new RawKind(RawForm.Varão, Substance.Alumínio), how = "Varão de alumínio. Lâmina a 12 cm de altura. Torno em cilindro, 34 cm. Serra de copo de 24, ao centro.",
                steps = new[] { Top(0.1f), Round(0.85f), Hole(0.24f) } },
            new Lantern.Piece { name = "Cone", raw = Wood(RawForm.Varão), how = "Varão. Lâmina a 45 cm de altura. Torno em cone, 32 cm de base. Broca de 6 pelo lado do fundo, a 22 cm de altura e 22 de fundo.",
                steps = new[] { Top(0.375f), Round(0.8f, TurnProfile.Cone), BackHole(0.06f, 0.6875f, 22 / 45f) } },
            new Lantern.Piece { name = "Quarto de cilindro", raw = Wood(RawForm.Varão), how = "Varão. Lâmina a 40 cm de altura, e duas de pé pelo meio: uma de lado e outra ao fundo. Rodar para o lado, 90°.",
                steps = new[] { Top(1 / 3f), Side(0.5f, true), Back(0.5f), Roll(2, 90) } },
            new Lantern.Piece { name = "Cunha grande", raw = Wood(RawForm.Barra), how = "Barra. Lâmina a 24 cm de altura, a 40 de lado e a 24 de fundo. Outra na diagonal, a 45°.",
                steps = new[] { Top(0.48f), Side(0.8f), Back(0.2f), Slope() } },
            new Lantern.Piece { name = "Cunha pequena", raw = Wood(RawForm.Barra), how = "Barra. Lâmina a 20 cm de altura, a 40 de lado e a 20 de fundo. Outra na diagonal, a 45°.",
                steps = new[] { Top(0.4f), Side(0.8f), Back(0.2f / Long), Slope() } },
            new Lantern.Piece { name = "Cubo", raw = new RawKind(RawForm.Barra, Substance.Ferro),
                how = "Barra de ferro. Lâmina a 40 cm de altura, a 40 de lado e a 40 de fundo. Serra de copo de 26 de lado a lado. Broca de 6 da frente ao fundo. Lâmina a 45° no canto de baixo da frente. Rodar para o lado, 90°.",
                steps = new[] { Top(0.8f), Side(0.8f), Back(0.4f / Long), new ToolStep { type = ToolType.Broca, diameter = 0.26f, tilt = 90 }, BackHole(0.06f, 1, 0.5f),
                    new ToolStep { type = ToolType.Lamina, tilt = 135, yaw = 90, pos = new Vector3(0.5f, 0.15f, 0.15f) }, Roll(2, 90) } },
            new Lantern.Piece { name = "Varão comprido", raw = new RawKind(RawForm.Varão, Substance.Ferro), how = "Varão de ferro. Lâmina a 41 cm de altura. Torno em cilindro, 6 cm de diâmetro.",
                steps = new[] { Top(0.41f / Long), Round(0.15f) } },
            new Lantern.Piece { name = "Varão curto", raw = new RawKind(RawForm.Varão, Substance.Ferro), how = "Varão de ferro. Lâmina a 22 cm de altura. Torno em cilindro, 6 cm de diâmetro.",
                steps = new[] { Top(0.22f / Long), Round(0.15f) } },
            new Lantern.Piece { name = "Disco", raw = new RawKind(RawForm.Varão, Substance.Alumínio), how = "Varão de alumínio. Lâmina a 5 cm de altura. Torno em cilindro, 34 cm. Broca de 6, ao centro.",
                steps = new[] { Top(0.05f / Long), Round(0.85f), Hole(0.06f) } },
            new Lantern.Piece { name = "Esfera", raw = RawKind.Sand, how = "Forno: esfera, 24 de diâmetro.", steps = new[] { Mold(TurnProfile.Esfera, 0.24f, 0.24f) } },
            new Lantern.Piece { name = "Cilindro de vidro", raw = RawKind.Sand, how = "Forno: cilindro cheio, 12 de diâmetro e 15 de altura.", steps = new[] { Mold(TurnProfile.Cilindro, 0.12f, 0.15f) } }
        };

        // ---------- Montagem ----------

        /// <summary>Uma máquina de juntar, ou a rodar o que saiu dela: que peças entram e o que sai.</summary>
        public sealed class Stage
        {
            public string name, how;
            public ToolStep step, roll;
            public PartShape a, b, made;
            public JointResult joint;
        }

        static ToolStep Put(Fixing f, float ahead = 0, float deep = 0, float side = 0, float turn = 0) =>
            new ToolStep { type = ToolType.Junta, fixing = f, shiftB = ahead, depth = deep, shiftA = side, turn = turn };

        public static List<Stage> Build(IList<PartShape> p)
        {
            var l = new List<Stage>();
            PartShape Do(string name, string how, PartShape a, PartShape b, ToolStep s, ToolStep roll = null)
            {
                var j = Joint.Make(a, b, s);
                var made = roll == null ? j.main : Processor.Apply(j.main, roll).main;
                l.Add(new Stage { name = name, how = how, step = s, roll = roll, a = a, b = b, joint = j, made = made });
                return made;
            }
            PartShape C(int i, int colour) => Lantern.Paint(p[i], colour);
            var disc = Do("Disco com varão", "Peça 1: disco. Peça 2: varão curto. Encaixe.", p[11], p[10], Put(Fixing.Encaixe));
            var cube = Do("Cubo com esfera", "Peça 1: cubo, com o furo grande para cima. Peça 2: esfera. Encaixe, avançar 32 cm. Depois roda para a frente, 90°.", p[8], p[12], Put(Fixing.Encaixe, deep: 0.32f), Roll(0, 90));
            var head = Do("Cubo no varão", "Peça 1: disco com varão. Peça 2: cubo com esfera, rodado 90°. Encaixe, avançar 7 cm.", disc, cube, Put(Fixing.Encaixe, deep: 0.07f, turn: 90));
            head = Do("Cabeça", "Peça 1: cubo no varão. Peça 2: varão comprido. Encaixe, avançar 7 cm. Depois roda para trás, 90°.", head, p[9], Put(Fixing.Encaixe, deep: 0.07f), Roll(0, -90));
            var side = Put(Fixing.Encaixe, 0.02f, 0.21f);
            side.face = JointFace.Trás;
            head = Do("Cabeça com cone", "Pinta o cone de azul. Peça 1: cone. Peça 2: cabeça. Atrás, a 2 cm de altura. Encaixe, avançar 21 cm.", C(4, Blue), head, side);
            var foot = Do("Coluna com anel", "Pinta a coluna de vermelho. Peça 1: coluna. Peça 2: anel. Encaixe, avançar 32 cm.", C(2, Red), p[3], Put(Fixing.Encaixe, deep: 0.32f));
            foot = Do("Base com coluna", "Peça 1: base. Peça 2: coluna com anel, 33 cm para a frente. Encaixe.", p[0], foot, Put(Fixing.Encaixe, -0.33f));
            foot = Do("Base com bloco", "Peça 1: base com coluna. Peça 2: bloco, 19 cm para o fundo. Pregos.", foot, p[1], Put(Fixing.Pregos, 0.19f));
            foot = Do("Mais o quarto de cilindro", "Pinta-o de verde. Peça 1: base com bloco. Peça 2: quarto de cilindro, 2 cm para a frente. Cola.", foot, C(5, Green), Put(Fixing.Cola, -0.02f));
            foot = Do("Mais a cunha pequena", "Pinta-a de branco. Peça 1: a base até aqui. Peça 2: cunha pequena, 18 cm para o fundo. Cola.", foot, C(7, White), Put(Fixing.Cola, 0.18f));
            foot = Do("Mais a cunha grande", "Pinta-a de amarelo. Peça 1: a base até aqui. Peça 2: cunha grande, 8 cm para o fundo. Cola.", foot, C(6, Yellow), Put(Fixing.Cola, 0.08f));
            foot = Do("Mais o cilindro de vidro", "Peça 1: a base até aqui. Peça 2: cilindro de vidro, 43 cm para o fundo e 8 para o lado. Cola.", foot, p[13], Put(Fixing.Cola, 0.43f, side: 0.08f));
            Do(Title, "Peça 1: a base completa. Peça 2: cabeça com cone, 1 cm para o fundo. Cola.", foot, head, Put(Fixing.Cola, 0.01f));
            return l;
        }

        public static Order Make()
        {
            var all = Pieces();
            var parts = all.ConvertAll(p => p.Make());
            var steps = Build(parts);
            var last = steps[steps.Count - 1];
            steps.RemoveAt(steps.Count - 1);
            return new Order
            {
                title = Title, hint = "Catorze formas de madeira, ferro, alumínio e vidro. Faz cada uma, pinta cinco delas e junta-as pela ordem da lista.",
                raw = all[0].raw, quantity = 1, price = 4000, join = last.step, target = last.made, lastHint = last.how,
                parts = parts.ToArray(), partNames = all.ConvertAll(p => p.name).ToArray(), partRaws = all.ConvertAll(p => p.raw).ToArray(), partHints = all.ConvertAll(p => p.how).ToArray(), partTools = all.ConvertAll(p => p.steps).ToArray(),
                stages = steps.ConvertAll(s => s.made).ToArray(), stageNames = steps.ConvertAll(s => s.name).ToArray(), stageHints = steps.ConvertAll(s => s.how).ToArray()
            };
        }
    }
}
