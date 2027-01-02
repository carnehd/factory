using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -cem: uma fábrica à parte com 20 colunas, e em cada uma 100 máquinas seguidas, todas diferentes, ligadas por tapetes: 2000
    /// ao todo. As colunas fazem o mesmo trabalho, umas em alumínio e outras em ferro. O material nunca acaba.
    /// </summary>
    static class HundredTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-cem") >= 0;

        /// <summary>A pasta só dela, para não mexer nas fábricas guardadas. Começa vazia.</summary>
        internal static string Folder() => Directory.CreateDirectory(Path.Combine(Application.persistentDataPath, "teste-cem-por-coluna")).FullName;

        public const int Columns = 20, Each = 100;
        /// <summary>Células de uma máquina à seguinte, com um tapete pelo meio, e de uma coluna à do lado.</summary>
        const int Apart = 2, Pitch = 4;
        /// <summary>Célula da entrada de cada coluna, e a da primeira máquina. Atrás da entrada há lugar para as empilhadoras.</summary>
        const int Entry = 6, First = Entry + 2, Last = First + Apart * (Each - 1);
        /// <summary>A fábrica: depois da última máquina ainda cabem a inspeção, o lixo e a entrega.</summary>
        internal const int Long = Last + 10, Wide = Pitch * Columns + 2;

        static readonly Substance[] metals = { Substance.Alumínio, Substance.Ferro };
        internal static RawKind Raw(int column) => new RawKind(RawForm.Cubo, metals[column % metals.Length]);
        /// <summary>A fila de células da coluna n. O braço fica na fila a seguir.</summary>
        internal static int Lane(int n) => 2 + n * Pitch;

        public static void Begin(Game g)
        {
            // Oito empilhadoras não chegavam para alimentar vinte colunas.
            g.warehouse.Endless = g.warehouse.SelfFed = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(Long, Wide, Long);
            Build(g);
            // Virada para o fundo das colunas, a partir das entradas.
            g.rig.LookAt(new Vector3(24, 0.4f, Wide / 2f), 60, 90, 40);
        }

        /// <summary>
        /// Monta tudo diretamente na grelha, como uma fábrica guardada, e só no fim acerta os tapetes: a acertá-los a cada máquina, duas mil
        /// demoravam muitos minutos. É oferecido, porque o dinheiro de experiência não chegava.
        /// </summary>
        internal static List<Machine> Build(Game g)
        {
            var all = new List<Machine>();
            var made = Designs();
            for (int i = 0; i < made.Length; i++)
            {
                // Cada máquina continua o trabalho da anterior: é nessa peça que se medem os passos dela.
                if (i > 0) made[i].after = made[i - 1].id;
                Measures.Fix(made[i], g.orders, g.library);
                g.library.Save(made[i]);
            }
            for (int k = 0; k < metals.Length; k++)
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(Raw(k), at, rot, g.world); g.warehouse.Store(Raw(k), Warehouse.LoadSize); }

            var waiting = new List<(Belt belt, PartShape shape)>();
            for (int n = 0; n < Columns; n++)
            {
                var raw = Raw(n);
                int z = Lane(n);
                Belt Way(int x)
                {
                    // Os cubos de ferro pesam demais para a tela simples.
                    var b = new Belt(new Vector2Int(x, z), g.world) { free = true, outs = 1 << 1, kind = raw.substance == Substance.Ferro ? ConveyorKind.Borracha : default };
                    g.grid.Add(b);
                    return b;
                }
                // A primeira entrada já existe: só muda de sítio.
                if (n == 0) { g.Move(g.dock, new Vector2Int(Entry, z), 1); g.SetRaw(raw); }
                else g.PutDock(raw, new Vector2Int(Entry, z), 1, Dock.Price);
                g.warehouse.docks[n].Unload(raw, Warehouse.LoadSize);

                // Uma peça à espera em cada máquina, já com o trabalho das anteriores: a coluna começa toda ao mesmo tempo.
                var shape = PartShape.Raw(raw);
                for (int i = 0; i < made.Length; i++)
                {
                    int x = First + Apart * i;
                    waiting.Add((Way(x - 1), shape));
                    var m = new Machine(made[i], new Vector2Int(x, z), 1, g.world);
                    FactoryGrid.Paint(m.go, 0);
                    g.grid.Add(m);
                    all.Add(m);
                    foreach (var s in made[i].steps) shape = Processor.ApplyCached(shape, s).main;
                }
                Way(Last + 1);
                g.grid.Add(new Inspector(new Vector2Int(Last + 2, z), 1, g.world));
                Way(Last + 3);
                g.grid.Add(new Bin(new Vector2Int(Last + 4, z), 0, g.world));
            }
            g.RefreshBelts();
            g.belts.Runs.Fit();
            foreach (var (belt, shape) in waiting) g.belts.Ride(new PartItem(shape, g.world), belt, 1, 0);
            return all;
        }

        // ---------- Os passos ----------

        static ToolStep Cut(float x, float y, float z, float tilt = 0, float yaw = 0) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(x, y, z), tilt = tilt, yaw = yaw };
        /// <summary>Corta por cima, a esta parte da altura.</summary>
        static ToolStep Top(float y) => Cut(0.5f, y, 0.5f);
        static ToolStep Drill(float x, float z, float cm, float deep = 1) => new ToolStep { type = ToolType.Broca, pos = new Vector3(x, 0.5f, z), diameter = cm / 100, amount = deep };
        /// <summary>Fura de lado: 180 é do lado do braço, 90 da frente e 270 de trás.</summary>
        static ToolStep Side(float a, float y, float cm, float yaw = 180, float deep = 1) => new ToolStep
        {
            type = ToolType.Broca, tilt = 90, yaw = yaw, pos = yaw % 180 == 0 ? new Vector3(0.5f, y, a) : new Vector3(a, y, 0.5f), diameter = cm / 100, amount = deep
        };
        static ToolStep Mill(MillMode mode, MillPath path, float cm, float deep, float x, float z, MillTip tip = MillTip.Direita, float turn = 0) => new ToolStep
        {
            type = ToolType.Fresa, mill = mode, path = path, diameter = cm / 100, depth = deep / 100, size = new Vector3(x, 1, z), form = tip, turn = turn
        };
        static ToolStep Slot(float cm, float deep, float turn = 0, MillTip tip = MillTip.Direita) => Mill(MillMode.Rasgo, MillPath.Reta, cm, deep, 1.2f, 1.2f, tip, turn);
        static ToolStep Ring(float cm, float deep, float size, MillTip tip = MillTip.Direita) => Mill(MillMode.Rasgo, MillPath.Circulo, cm, deep, size, size, tip);
        static ToolStep Pocket(float cm, float deep, float x, float z) => Mill(MillMode.Caixa, MillPath.Retangulo, cm, deep, x, z);
        static ToolStep Bowl(float cm, float deep, float size) => Mill(MillMode.Caixa, MillPath.Circulo, cm, deep, size, size);
        /// <summary>O mesmo passo noutro sítio da face.</summary>
        static ToolStep At(this ToolStep s, float x, float z) { s.pos = new Vector3(x, 0.5f, z); return s; }
        static ToolStep Lathe(TurnProfile profile, float wide, int axis = 1, float tip = 0) => new ToolStep { type = ToolType.Torno, profile = profile, amount = wide, axis = axis, tip = tip };
        static ToolStep Shaped(int axis, params float[] radii) => new ToolStep { type = ToolType.Torno, profile = TurnProfile.Desenho, axis = axis, radii = radii };
        static ToolStep Press(float to) => new ToolStep { type = ToolType.Prensa, amount = to };
        /// <summary>Eixo 0 deita para a frente, 1 roda na mesa, 2 deita de lado.</summary>
        static ToolStep Tip(int axis, float angle = 90) => new ToolStep { type = ToolType.Rotador, axis = axis, angle = angle };
        static ToolStep Shine(int faces = 0) => ShineTrial.Shine(faces);
        static ToolStep Paint(int color, int faces = 0) => new ToolStep { type = ToolType.Tinta, color = color, faces = faces };
        static ToolStep Fold(float yaw, float flap, float angle, float curve = Bending.Wide) => BendTrial.Fold(yaw, flap, angle, curve);
        static ToolStep Mark(MillPath path, float x, float z, float turn = 0)
        {
            var s = Engraving.Step();
            (s.path, s.size, s.turn) = (path, new Vector3(x, 0.8f, z), turn);
            return s;
        }

        // ---------- As máquinas ----------

        const int Red = 0, Blue = 1, Yellow = 2, Green = 3, White = 4, Black = 5;
        static readonly int orange = Paints.Id(1, 1, 0, 0, 0), purple = Paints.Id(1, 0, 1, 0, 0), pink = Paints.Id(1, 0, 0, 2, 0), sky = Paints.Id(0, 0, 1, 2, 0),
            grey = Paints.Id(0, 0, 0, 1, 1), brown = Paints.Id(2, 2, 0, 0, 1), lime = Paints.Id(0, 3, 1, 0, 0), teal = Paints.Id(0, 1, 3, 0, 0), cream = Paints.Id(0, 1, 0, 4, 0);

        /// <summary>
        /// As cem máquinas, pela ordem em que trabalham a mesma peça. Cada dez têm a sua cor. Só servem para o metal, porque a
        /// madeira não se grava nem se pole. Vêm sempre novas.
        /// </summary>
        internal static MachineBlueprint[] Designs()
        {
            static (string, ToolStep[]) M(string name, params ToolStep[] steps) => (name, steps);
            var all = new (string name, ToolStep[] steps)[]
            {
                // 1 a 10: a primeira face.
                M("Prensar o cubo", Press(0.9f)),
                M("Aparar o topo", Top(0.95f)),
                M("Furo ao centro", Drill(0.5f, 0.5f, 12, 0.4f)),
                M("Quatro furos nos cantos", Drill(0.2f, 0.2f, 5, 0.2f), Drill(0.8f, 0.2f, 5, 0.2f), Drill(0.8f, 0.8f, 5, 0.2f), Drill(0.2f, 0.8f, 5, 0.2f)),
                M("Rasgo a meio", Slot(6, 5)),
                M("Rasgo em cruz", Mill(MillMode.Rasgo, MillPath.Reta, 6, 5, 1.1f, 1.1f, MillTip.Direita, 90)),
                M("Chanfrar uma aresta", Cut(0.95f, 0.95f, 0.5f, 45, 0)),
                M("Gravar um quadrado", Mark(MillPath.Retangulo, 0.8f, 0.8f)),
                M("Topo vermelho", Paint(Red, 1)),
                M("Virar para a frente", Tip(0)),

                // 11 a 20: a segunda.
                M("Aparar o segundo lado", Top(0.92f)),
                M("Dois furos", Drill(0.3f, 0.5f, 8, 0.3f), Drill(0.7f, 0.5f, 8, 0.3f)),
                M("Anel fresado", Ring(4, 4, 0.8f)),
                M("Bacia redonda", Bowl(6, 6, 0.3f)),
                M("Furo de lado", Side(0.5f, 0.5f, 8, 180, 0.3f)),
                M("Gravar um círculo", Mark(MillPath.Circulo, 0.6f, 0.6f)),
                M("Topo azul", Paint(Blue, 1)),
                M("Lados brancos", Paint(White, 2)),
                M("Topo cor de laranja", Paint(orange, 1)),
                M("Deitar de lado", Tip(2)),

                // 21 a 30: a terceira.
                M("Aparar o terceiro lado", Top(0.9f)),
                M("Caixa quadrada", Pocket(6, 8, 0.4f, 0.4f)),
                M("Furo no fundo da caixa", Drill(0.5f, 0.5f, 6, 0.3f)),
                M("Três furos em fila", Drill(0.12f, 0.2f, 5, 0.1f), Drill(0.12f, 0.5f, 5, 0.1f), Drill(0.12f, 0.8f, 5, 0.1f)),
                M("Polir o topo", Shine(1)),
                M("Gravar um traço", Mark(MillPath.Reta, 0.7f, 0.7f)),
                M("Topo amarelo", Paint(Yellow, 1)),
                M("Lados verdes", Paint(Green, 2)),
                M("Pintar de roxo", Paint(purple)),
                M("Rodar um quarto de volta", Tip(1)),

                // 31 a 40: os rasgos.
                M("Desbastar o topo", Top(0.88f)),
                M("Rasgo na diagonal", Slot(5, 4, 45)),
                M("A outra diagonal", Slot(5, 4, 135)),
                M("Rasgo largo", Slot(8, 4)),
                M("Rasgo em V", Slot(6, 3, 90, MillTip.Bico)),
                M("Furo largo", Drill(0.5f, 0.5f, 20, 0.2f)),
                M("Furo dentro do furo", Drill(0.5f, 0.5f, 7, 0.5f)),
                M("Topo branco", Paint(White, 1)),
                M("Lados pretos", Paint(Black, 2)),
                M("Voltar para trás", Tip(0, 270)),

                // 41 a 50: os cantos.
                M("Rebaixar o topo", Top(0.87f)),
                M("Cortar o lado da frente", Cut(0.5f, 0.5f, 0.93f, 90, 270)),
                M("Cortar o lado de trás", Cut(0.5f, 0.5f, 0.07f, 90, 90)),
                M("Cortar um canto", Cut(0.14f, 0.5f, 0.14f, 90, 135)),
                M("Cortar o outro canto", Cut(0.14f, 0.5f, 0.86f, 90, 225)),
                M("Gravar uma flor", ShineTrial.Flower(0.5f)),
                M("Polir os lados", Shine(2)),
                M("Topo creme", Paint(cream, 1)),
                M("Rodar 45 graus", Tip(1, 45)),
                M("Rodar 45 graus para trás", Tip(1, 315)),

                // 51 a 60: o torno.
                M("Tornear um cilindro", Lathe(TurnProfile.Cilindro, 0.95f)),
                M("Facejar o cilindro", Top(0.93f)),
                M("Afinar o cilindro", Lathe(TurnProfile.Cilindro, 0.94f)),
                M("Cintura no torno", Shaped(1, 1, 1, 0.95f, 0.88f, 0.85f, 0.88f, 0.95f, 1, 1)),
                M("Polir a peça", Shine()),
                M("Topo rosa", Paint(pink, 1)),
                M("Gravar uma argola", Mark(MillPath.Circulo, 0.7f, 0.7f)),
                M("Lados azul-claros", Paint(sky, 2)),
                M("Rodar 30 graus", Tip(1, 30)),
                M("Topo verde-lima", Paint(lime, 1)),

                // 61 a 70: furos no redondo.
                M("Cortar a tampa", Top(0.9f)),
                M("Abrir a boca", Drill(0.5f, 0.5f, 16, 0.3f)),
                M("Furo de lado a lado", Side(0.5f, 0.25f, 5)),
                M("Furo da frente para trás", Side(0.5f, 0.25f, 5, 90)),
                M("Furo do meio ao fundo", Drill(0.5f, 0.5f, 5)),
                M("Quatro furos à volta", Drill(0.5f, 0.15f, 3, 0.2f), Drill(0.85f, 0.5f, 3, 0.2f), Drill(0.5f, 0.85f, 3, 0.2f), Drill(0.15f, 0.5f, 3, 0.2f)),
                M("Lados castanhos", Paint(brown, 2)),
                M("Topo preto", Paint(Black, 1)),
                M("Gravar uma cruz", Mark(MillPath.Reta, 0.9f, 0.9f), Mark(MillPath.Reta, 0.9f, 0.9f, 90)),
                M("Rodar 60 graus", Tip(1, 60)),

                // 71 a 80: um cone.
                M("Baixar o topo", Top(0.92f)),
                M("Tornear um cone", Lathe(TurnProfile.Cone, 1, 1, 0.8f)),
                M("Rasgo no topo do cone", Slot(4, 4)),
                M("Rasgo cruzado no cone", Slot(4, 4, 90)),
                M("Pintar de vermelho", Paint(Red)),
                M("Topo cinzento", Paint(grey, 1)),
                M("Lados amarelos", Paint(Yellow, 2)),
                M("Gravar um retângulo", Mark(MillPath.Retangulo, 0.4f, 0.4f)),
                M("Rodar meia volta", Tip(1, 180)),
                M("Pintar de branco", Paint(White)),

                // 81 a 90: tirar o topo e voltar a fazer.
                M("Serrar o topo", Top(0.85f)),
                M("Bacia no topo", Bowl(5, 4, 0.5f)),
                M("Dois furos de lado", Side(0.35f, 0.5f, 4, 180, 0.2f), Side(0.65f, 0.5f, 4, 180, 0.2f)),
                M("Furo de trás", Side(0.5f, 0.6f, 4, 270, 0.2f)),
                M("Lados cor de laranja", Paint(orange, 2)),
                M("Topo roxo", Paint(purple, 1)),
                M("Gravar um traço ao alto", Mark(MillPath.Reta, 0.6f, 0.6f, 90)),
                M("Topo verde", Paint(Green, 1)),
                M("Rodar três quartos de volta", Tip(1, 270)),
                M("Pintar de azul", Paint(Blue)),

                // 91 a 100: o acabamento.
                M("Acertar a altura", Top(0.96f)),
                M("Prensar a peça", Press(0.9f)),
                M("Cortar um lado direito", Cut(0.9f, 0.5f, 0.5f, 90, 0)),
                M("Furo final", Drill(0.5f, 0.5f, 10, 0.4f)),
                M("Lados creme", Paint(cream, 2)),
                M("Topo turquesa", Paint(teal, 1)),
                M("Gravar a marca", ShineTrial.Flower(0.3f).At(0.5f, 0.75f)),
                M("Gravar a moldura da marca", Mark(MillPath.Circulo, 0.85f, 0.85f)),
                M("Lados vermelhos e topo branco", Paint(Red, 2), Paint(White, 1)),
                M("Virar para a saída", Tip(1, 90), Paint(Yellow, 1)),
            };
            var made = new MachineBlueprint[all.Length];
            for (int i = 0; i < made.Length; i++) made[i] = ShineTrial.Make($"{i + 1:000} {all[i].name}", Raw(0).substance, RawForm.Cubo, i / 10 % Pal.MachineColors.Length, all[i].steps);
            return made;
        }
    }
}
