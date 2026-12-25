using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -cem: uma fábrica à parte com 100 máquinas, todas diferentes, em 20 colunas de 5. Cada duas colunas são uma linha: a
    /// peça sobe por uma, dá a volta ao fundo e desce pela outra, por dez máquinas seguidas, até à inspeção. O material nunca acaba.
    /// </summary>
    static class HundredTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-cem") >= 0;

        public const int Lines = 10, Rows = 5;
        /// <summary>Tamanho da fábrica, e a primeira fila de máquinas. As filas ficam de 4 em 4 células, com 3 de tapete pelo meio.</summary>
        const int Wide = 76, Long = 32, First = 10, Apart = 4, Turn = First + Apart * Rows - 1;
        /// <summary>De uma linha à seguinte, e da coluna que sobe à que desce.</summary>
        const int Pitch = 7, Back = 3;
        /// <summary>Célula da entrada de cada linha. Atrás dela passam as empilhadoras.</summary>
        const int Entry = 6;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(Wide, Long);
            Build(g);
            g.rig.LookAt(new Vector3(36, 0.4f, 15), 72, 0, 58);
        }

        /// <summary>A coluna de tapete que sobe na linha n. A que desce fica 3 células à direita.</summary>
        internal static int Column(int n) => 3 + n * Pitch;

        internal static List<Machine> Build(Game g)
        {
            var all = new List<Machine>();
            var lines = Designs();
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            void Way(params Vector2Int[] corners) => InspectorTrial.Line(g, corners);

            foreach (var (raw, _) in lines)
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(raw, at, rot, g.world); g.warehouse.Store(raw, Warehouse.LoadSize); }
            // São dez entradas para encher, e a última fica longe do armazém.
            while (g.warehouse.trucks.Count < Warehouse.MaxTrucks) g.warehouse.AddTruck(g.warehouse.trucks.Count % 2);

            for (int n = 0; n < lines.Count; n++)
            {
                var (raw, made) = lines[n];
                int up = Column(n), down = up + Back;
                // A primeira entrada já existe e não se paga: só muda de sítio.
                if (n == 0) { g.Move(g.dock, C(up, Entry), 0); g.SetRaw(raw); }
                else g.PlaceDock(raw, C(up, Entry), 0);
                // A primeira carga já está na mesa, para as linhas arrancarem todas ao mesmo tempo.
                g.warehouse.docks[n].Unload(raw, Warehouse.LoadSize);

                for (int i = 0; i < made.Length; i++)
                {
                    // Cada máquina continua o trabalho da anterior: é nessa peça que se medem os passos dela.
                    if (i > 0) made[i].after = made[i - 1].id;
                    Measures.Fix(made[i], g.orders, g.library);
                    g.library.Save(made[i]);
                    bool rising = i < Rows;
                    int z = First + Apart * (rising ? i : 2 * Rows - 1 - i);
                    all.Add(g.PlaceMachine(made[i], C(rising ? up : down, z), rising ? 0 : 2));
                }
                // Os cubos de ferro pesam demais para a tela simples.
                g.build.Kind = raw.substance == Substance.Ferro ? ConveyorKind.Borracha : default;
                Way(C(up, Entry + 1), C(up, First - 1));
                for (int i = 0; i + 1 < Rows; i++)
                {
                    int z = First + Apart * i;
                    Way(C(up, z + 1), C(up, z + Apart - 1));
                    Way(C(down, z + Apart - 1), C(down, z + 1));
                }
                Way(C(up, Turn - 2), C(up, Turn), C(down, Turn), C(down, Turn - 2));
                Way(C(down, First - 1), C(down, First - 1));
                g.PlaceInspector(C(down, First - 2), 2);
                Way(C(down, First - 3), C(down, First - 3));
                g.PlaceBin(C(down, First - 4), 0);
            }
            g.build.Kind = default;
            g.RefreshBelts();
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
        static ToolStep Frame(float cm, float deep, float size, MillTip tip = MillTip.Direita) => Mill(MillMode.Rasgo, MillPath.Retangulo, cm, deep, size, size, tip);
        static ToolStep Pocket(float cm, float deep, float x, float z) => Mill(MillMode.Caixa, MillPath.Retangulo, cm, deep, x, z);
        static ToolStep Bowl(float cm, float deep, float size) => Mill(MillMode.Caixa, MillPath.Circulo, cm, deep, size, size);
        /// <summary>Quebra as arestas de cima, a toda a volta.</summary>
        static ToolStep Rim(float cm, MillTip tip) => Mill(MillMode.Rasgo, MillPath.Contorno, cm, cm / 2, 1, 1, tip);
        /// <summary>O mesmo passo noutro sítio da face.</summary>
        static ToolStep At(this ToolStep s, float x, float z) { s.pos = new Vector3(x, 0.5f, z); return s; }
        /// <summary>O mesmo passo na face do lado do braço.</summary>
        static ToolStep Beside(ToolStep s) { (s.tilt, s.yaw) = (90, 180); return s; }
        static ToolStep Lathe(TurnProfile profile, float wide, int axis = 1, float tip = 0) => new ToolStep { type = ToolType.Torno, profile = profile, amount = wide, axis = axis, tip = tip };
        static ToolStep Shaped(int axis, params float[] radii) => new ToolStep { type = ToolType.Torno, profile = TurnProfile.Desenho, axis = axis, radii = radii };
        static ToolStep Press(float to) => new ToolStep { type = ToolType.Prensa, amount = to };
        /// <summary>Eixo 0 deita para a frente, 1 roda na mesa, 2 deita de lado.</summary>
        static ToolStep Tip(int axis, float angle = 90) => new ToolStep { type = ToolType.Rotador, axis = axis, angle = angle };
        static ToolStep Sand(int faces = 0) => new ToolStep { type = ToolType.Lixa, faces = faces };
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

        /// <summary>Dez linhas, cada uma com o seu material e dez máquinas, pela ordem em que trabalham. Vêm sempre novas.</summary>
        internal static List<(RawKind raw, MachineBlueprint[] made)> Designs()
        {
            var all = new List<(RawKind, MachineBlueprint[])>();
            void Line(RawForm form, Substance of, params (string name, ToolStep[] steps)[] made)
            {
                var row = new MachineBlueprint[made.Length];
                for (int i = 0; i < made.Length; i++) row[i] = ShineTrial.Make(made[i].name, of, form, all.Count % 6, made[i].steps);
                all.Add((new RawKind(form, of), row));
            }
            static (string, ToolStep[]) M(string name, params ToolStep[] steps) => (name, steps);

            Line(RawForm.Cubo, Substance.Madeira,
                M("Aparar o cubo", Top(0.9f)),
                M("Furo ao centro", Drill(0.5f, 0.5f, 12)),
                M("Quatro furos nos cantos", Drill(0.3f, 0.3f, 6), Drill(0.7f, 0.3f, 6), Drill(0.7f, 0.7f, 6), Drill(0.3f, 0.7f, 6)),
                M("Rasgo a meio", Slot(8, 10)),
                M("Rasgo em cruz", Slot(8, 10, 90)),
                M("Arestas redondas", Rim(10, MillTip.Curva)),
                M("Furo de lado a lado", Side(0.5f, 0.4f, 10)),
                M("Lixar tudo", Sand()),
                M("Pintar de vermelho", Paint(Red)),
                M("Topo branco", Paint(White, 1)));

            Line(RawForm.Cubo, Substance.Ferro,
                M("Prensar a três quartos", Press(0.75f)),
                M("Desbastar o topo", Top(0.85f)),
                M("Caixa quadrada", Pocket(8, 15, 0.5f, 0.5f)),
                M("Furo no fundo da caixa", Drill(0.5f, 0.5f, 8)),
                M("Chanfrar as arestas", Rim(8, MillTip.Bico)),
                M("Dois furos de lado", Side(0.25f, 0.3f, 6), Side(0.75f, 0.3f, 6)),
                M("Polir o topo", Shine(1)),
                M("Gravar um quadrado", Mark(MillPath.Retangulo, 0.75f, 0.75f)),
                M("Polir os lados", Shine(2)),
                M("Lados azuis", Paint(Blue, 2)));

            Line(RawForm.Rolo, Substance.Alumínio,
                M("Tornear o tarugo", Lathe(TurnProfile.Cilindro, 0.9f, 2)),
                M("Pôr de pé", Tip(0)),
                M("Cortar à medida", Top(0.8f)),
                M("Tornear um cone", Lathe(TurnProfile.Cone, 1, 1, 0.6f)),
                M("Furo fundo", Drill(0.5f, 0.5f, 10, 0.6f)),
                M("Furo passado de lado", Side(0.5f, 0.2f, 6)),
                M("Rasgo no topo", Slot(4, 6)),
                M("Polir o alumínio", Shine()),
                M("Gravar um traço no topo", Mark(MillPath.Reta, 0.8f, 0.8f, 90)),
                M("Topo amarelo", Paint(Yellow, 1)));

            Line(RawForm.Tábua, Substance.Madeira,
                M("Cortar a ponta da tábua", Cut(0.5f, 0.5f, 0.9f, 90, 270)),
                M("Cortar em esquadria", Cut(0.5f, 0.5f, 0.12f, 90, 60)),
                M("Dois furos para parafusos", Drill(0.5f, 0.3f, 5), Drill(0.5f, 0.8f, 5)),
                M("Rebaixo comprido", Pocket(6, 4, 0.4f, 0.4f)),
                M("Chanfrar a tábua", Rim(5, MillTip.Bico)),
                M("Lixar o topo", Sand(1)),
                M("Lixar os lados", Sand(2)),
                M("Virar um quarto de volta", Tip(1)),
                M("Pintar de verde", Paint(Green)),
                M("Topo amarelo e lados pretos", Paint(Yellow, 1), Paint(Black, 2)));

            Line(RawForm.Barra, Substance.Ferro,
                M("Cortar a barra", Cut(0.5f, 0.5f, 0.85f, 90, 270)),
                M("Prensar a barra", Press(0.6f)),
                M("Três furos em fila", Drill(0.5f, 0.2f, 7), Drill(0.5f, 0.5f, 7), Drill(0.5f, 0.8f, 7)),
                M("Alargar o furo do meio", Drill(0.5f, 0.5f, 16, 0.4f)),
                M("Canto cortado a 45 graus", Cut(0.85f, 0.85f, 0.5f, 45, 0)),
                M("O outro canto a 45 graus", Cut(0.15f, 0.85f, 0.5f, 45, 180)),
                M("Rasgo em V", Slot(6, 3, 90, MillTip.Bico)),
                M("Polir e riscar a barra", Shine(), Mark(MillPath.Reta, 0.5f, 0.5f)),
                M("Pintar de preto", Paint(Black)),
                M("Topo vermelho", Paint(Red, 1)));

            Line(RawForm.Cilindro, Substance.Madeira,
                M("Desbastar no torno", Lathe(TurnProfile.Cilindro, 0.86f)),
                M("Tornear um vaso", Shaped(1, 0.7f, 0.9f, 1, 0.95f, 0.8f, 0.65f, 0.6f, 0.7f, 0.8f)),
                M("Abrir a boca", Drill(0.5f, 0.5f, 25, 0.7f)),
                M("Aparar a boca", Top(0.95f)),
                M("Furo de escoamento", Drill(0.5f, 0.5f, 5)),
                M("Dois furos para a asa", Side(0.5f, 0.75f, 5), Side(0.5f, 0.6f, 5)),
                M("Lixar e pintar de branco", Sand(), Paint(White)),
                M("Lados azuis e topo branco", Paint(Blue, 2), Paint(White, 1)),
                M("Rodar 45 graus", Tip(1, 45)),
                M("Boca preta", Paint(Black, 1)));

            Line(RawForm.Chapa, Substance.Ferro,
                M("Aparar a chapa", Cut(0.9f, 0.5f, 0.5f, 90, 0)),
                M("Quatro furos na chapa", Drill(0.35f, 0.15f, 5), Drill(0.65f, 0.15f, 5), Drill(0.65f, 0.85f, 5), Drill(0.35f, 0.85f, 5)),
                M("Janela redonda", Drill(0.5f, 0.5f, 30)),
                M("Polir e gravar à volta da janela", Shine(1), Mark(MillPath.Circulo, 0.42f, 0.42f)),
                M("Gravar um círculo", Mark(MillPath.Circulo, 0.55f, 0.55f)),
                M("Dobrar a aba direita", Fold(0, 0.25f, 85)),
                M("Dobrar a aba esquerda", Fold(180, 0.25f, 85)),
                M("Pintar de azul", Paint(Blue)),
                M("Rodar meia volta", Tip(1, 180)),
                M("Topo verde", Paint(Green, 1)));

            Line(RawForm.Chapa, Substance.Vidro,
                M("Aparar o vidro", Cut(0.5f, 0.5f, 0.88f, 90, 270)),
                M("Cortar um canto do vidro", Cut(0.12f, 0.5f, 0.88f, 90, 225)),
                M("Furo no vidro", Drill(0.5f, 0.5f, 15)),
                M("Dois furos pequenos", Drill(0.2f, 0.2f, 4), Drill(0.8f, 0.2f, 4)),
                M("Polir o vidro e gravar um traço", Shine(1), Mark(MillPath.Reta, 0.6f, 0.6f).At(0.5f, 0.85f)),
                M("Furo de pendurar e rodar", Drill(0.5f, 0.12f, 3), Tip(1)),
                M("Gravar uma flor", ShineTrial.Flower(0.4f)),
                M("Gravar uma moldura", Mark(MillPath.Retangulo, 0.9f, 0.9f)),
                M("Virar o vidro", Tip(1, 270)),
                M("Bordas brancas", Paint(White, 2)));

            Line(RawForm.Varão, Substance.Alumínio,
                M("Encurtar o varão", Top(0.7f)),
                M("Tornear o varão", Shaped(1, 1, 1, 0.7f, 0.7f, 0.9f, 0.7f, 0.7f, 1, 1)),
                M("Furo ao comprido", Drill(0.5f, 0.5f, 8)),
                M("Furo no pé", Side(0.5f, 0.12f, 5)),
                M("Furo de través na cabeça", Side(0.5f, 0.88f, 5, 90)),
                M("Cortar a cabeça de lado", Cut(0.85f, 0.5f, 0.5f, 90, 0)),
                M("Polir os lados e gravar", Shine(2), Beside(Mark(MillPath.Retangulo, 0.3f, 0.3f))),
                M("Deitar o varão", Tip(2)),
                M("Polir as pontas e rodar", Shine(), Tip(1)),
                M("Pintar de amarelo", Paint(Yellow)));

            Line(RawForm.Chapa, Substance.Alumínio,
                M("Prensar a chapa", Press(0.7f)),
                M("Encurtar a chapa", Cut(0.5f, 0.5f, 0.6f, 90, 270)),
                M("Fila de cinco furos", Drill(0.18f, 0.5f, 6), Drill(0.34f, 0.5f, 6), Drill(0.5f, 0.5f, 6), Drill(0.66f, 0.5f, 6), Drill(0.82f, 0.5f, 6)),
                M("Dois rasgos", Mill(MillMode.Rasgo, MillPath.Reta, 4, 2, 0.6f, 0.6f, MillTip.Direita, 90).At(0.5f, 0.25f), Mill(MillMode.Rasgo, MillPath.Reta, 4, 2, 0.6f, 0.6f, MillTip.Direita, 90).At(0.5f, 0.75f)),
                M("Polir a chapa e rodar", Shine(), Tip(1, 180)),
                M("Gravar uma linha", Mark(MillPath.Reta, 0.7f, 0.7f)),
                M("Dobrar a frente", Fold(90, 0.2f, 45)),
                M("Dobrar atrás", Fold(270, 0.2f, 45)),
                M("Lados vermelhos", Paint(Red, 2)),
                M("Topo azul e lados brancos", Paint(Blue, 1), Paint(White, 2)));
            return all;
        }
    }
}
