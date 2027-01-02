using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Desgaste, avarias e manutenção dos tapetes e dos elevadores. Cada tapete inteiro, de uma ponta à outra, gasta-se por igual. O desgaste normal
    /// é muito lento e só os erros o aceleram. Uma avaria só aparece a um tapete já gasto com um erro por corrigir, e avisa antes.
    /// </summary>
    public sealed class BeltCare
    {
        public const int FastPace = 1, WrongPart = 2, Jammed = 4;
        /// <summary>Passos entre duas contas.</summary>
        public const int Every = 50;
        /// <summary>Contas seguidas com a mesma peça parada até se dizer que a linha está entupida: 20 segundos.</summary>
        const int JamAfter = 40;
        /// <summary>Contas que vale o aviso de peça pesada ou quente depois de ela passar: 15 segundos.</summary>
        const int KeepRough = 30;

        readonly Game game;
        /// <summary>Manutenção automática comprada.</summary>
        public bool Auto { get; internal set; }
        /// <summary>Dias desde a última avaria.</summary>
        public float Since { get; internal set; } = 99;
        public BeltCare(Game game) => this.game = game;

        readonly HashSet<ConveyorKind> told = new HashSet<ConveyorKind>();

        public static string CauseOf(int cause) => string.Join(", ", new[]
        {
            (cause & WrongPart) != 0 ? "peças pesadas ou quentes de mais" : null, (cause & Jammed) != 0 ? "linha entupida" : null, (cause & FastPace) != 0 ? "velocidade perto do máximo" : null
        }.Where(t => t != null));

        internal void Step()
        {
            const float days = Every / (float)Accounts.DaySteps;
            Since += days;
            var pieces = Pieces;
            var lifts = new List<LiftStation>();
            foreach (var e in game.grid.entities) if (e is LiftStation l) lifts.Add(l);
            bool down = pieces.Exists(p => p[0].broken > 0) || lifts.Exists(l => l.broken > 0);
            foreach (var piece in pieces)
            {
                var b0 = piece[0];
                if (b0.off) continue;
                if (b0.broken > 0)
                {
                    float left = b0.broken - Every * Game.SimStep;
                    if (left <= 0) { Fix(piece); game.hud.Toast("O tapete avariado já foi reparado.", false); }
                    else foreach (var b in piece) b.broken = left;
                    continue;
                }
                int cause = b0.Pace > Balance.GreenPace ? FastPace : 0;
                bool busy = false, soft = false, rough = false;
                int keep = 0;
                foreach (var b in piece) keep = Mathf.Max(keep, b.rough - 1);
                foreach (var b in piece)
                {
                    var item = b.inside ?? b.occupant;
                    b.stuck = item != null && item == b.seen ? b.stuck + 1 : 0;
                    b.seen = item;
                    if (item == null) continue;
                    busy = true;
                    // Nos rolos e nas roldanas uma fila parada é uso normal: não os gasta mais.
                    if (b.stuck >= JamAfter && !BeltRules.Queues(b.kind)) cause |= Jammed;
                    if (BeltRules.Rough(b, item))
                    {
                        rough = true;
                        keep = KeepRough;
                        // Uma vez por tipo de tapete. Depois vê-se ao clicar nele.
                        if (told.Add(b.kind)) game.hud.Toast($"Tapete \"{Conveyor.Names[(int)b.kind]}\": {BeltRules.Wears(b.kind, b.resist, item.Shape, item.Heat)}.", true);
                    }
                    if (BeltRules.Heavy(b, item) && game.floors[b.cell] == FloorPlan.Wood) soft = true;
                }
                if (keep > 0) cause |= WrongPart;
                float wear = b0.wear, had = b0.fault;
                if (busy)
                {
                    float gain = days / Balance.BeltLife * Balance.PaceWear(b0.Pace) * Balance.BeltResist(b0.resist);
                    if (rough) gain *= Balance.RoughWear;
                    if ((cause & Jammed) != 0) gain *= Balance.JamWear;
                    if (soft) gain *= 1 - Balance.WoodSaves;
                    wear = Mathf.Min(1, wear + gain);
                }
                if (Auto && Balance.WearState(wear) > 0) wear = 0;
                int state = Balance.WearState(wear);
                float due = state == 3 ? Balance.BreakVeryWorn : Balance.BreakWorn;
                // Só conta enquanto o erro lá está. Corrigido, esquece-se.
                float fault = state < 2 || cause == 0 ? 0 : had + (busy ? days : 0);
                if (fault >= due / 2 && had < due / 2) game.hud.Toast($"Tapete {Balance.WearNames[state].ToLower()}: {CauseOf(cause)}. Corrige isto ou faz a manutenção, senão avaria.", true);
                bool breaks = fault >= due && !down && Since >= Balance.BreakEvery;
                foreach (var b in piece) (b.wear, b.fault, b.cause, b.broken, b.rough) = (wear, fault, cause, breaks ? Balance.RepairTime : 0, keep);
                if (!breaks) continue;
                down = true;
                Since = 0;
                game.hud.Toast("Um tapete avariou. Clica nele para o reparar, ou espera que fique pronto sozinho.", true);
            }
            foreach (var l in lifts) down |= Lifted(l, days, down);
        }

        /// <summary>O mesmo para um elevador: gasta-se a trabalhar, e mais depressa com o cursor alto ou com uma saída entupida.</summary>
        bool Lifted(LiftStation l, float days, bool down)
        {
            if (l.off) return false;
            if (l.broken > 0)
            {
                l.broken = Mathf.Max(0, l.broken - Every * Game.SimStep);
                if (l.broken <= 0) { l.fault = 0; game.hud.Toast("O elevador avariado já foi reparado.", false); }
                return false;
            }
            l.Watch();
            if (l.Slow && !l.Matched && !l.told) { l.told = true; game.hud.Toast($"Um elevador leva menos peças do que o tapete lhe entrega. Clica nele e depois em \"Acertar\".", true); }
            int cause = (l.Pace > Balance.GreenPace ? FastPace : 0) | (l.jam >= JamAfter ? Jammed : 0);
            bool busy = l.Carrying > 0;
            if (busy) l.wear = Mathf.Min(1, l.wear + days / Balance.BeltLife * Levels.Wear(Levels.Now) * Balance.PaceWear(l.Pace) * ((cause & Jammed) != 0 ? Balance.JamWear : 1));
            if (Auto && Balance.WearState(l.wear) > 0) l.wear = 0;
            int state = Balance.WearState(l.wear);
            float due = state == 3 ? Balance.BreakVeryWorn : Balance.BreakWorn, had = l.fault;
            l.cause = cause;
            l.fault = state < 2 || cause == 0 ? 0 : had + (busy ? days : 0);
            if (l.fault >= due / 2 && had < due / 2) game.hud.Toast($"Elevador {Balance.WearNames[state].ToLower()}: {CauseOf(cause)}. Corrige isto ou faz a manutenção, senão avaria.", true);
            if (l.fault < due || down || Since < Balance.BreakEvery) return false;
            l.broken = Balance.RepairTime;
            Since = 0;
            game.hud.Toast("Um elevador avariou. Clica nele para o reparar, ou espera que fique pronto sozinho.", true);
            return true;
        }

        /// <summary>Todos os tapetes inteiros, cada um com as células dele.</summary>
        public List<List<Belt>> Pieces { get { if (game.belts.Runs.Dirty) game.belts.Runs.Fit(); return game.belts.Runs.Pieces; } }

        /// <summary>Repara a avaria. O desgaste fica.</summary>
        static void Fix(IEnumerable<Belt> piece) { foreach (var b in piece) b.broken = b.fault = 0; }

        /// <summary>Os tapetes inteiros a que estas células pertencem.</summary>
        public List<List<Belt>> PiecesOf(IEnumerable<Belt> some)
        {
            var want = new HashSet<Belt>(some);
            return Pieces.FindAll(p => p.Exists(want.Contains));
        }

        internal void Repair(IEnumerable<Belt> some) { foreach (var p in PiecesOf(some)) Fix(p); }

        /// <summary>Deixa como novos os tapetes inteiros a que estas células pertencem.</summary>
        internal void Renew(IEnumerable<Belt> some) { foreach (var p in PiecesOf(some)) foreach (var b in p) b.wear = b.fault = b.broken = 0; }
    }
}
