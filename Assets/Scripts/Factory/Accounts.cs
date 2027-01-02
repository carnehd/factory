using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>O que entrou e saiu num dia. As contas são somadas aos poucos, por isso não são números certos.</summary>
    [Serializable]
    public sealed class DayData
    {
        public int day = 1;
        public int sales, scrap, right, wrong;
        public double light, water, upkeep, rent;
        /// <summary>Máquinas, tapetes, chão e espaço, já sem o que se recebeu de volta. Paga-se na altura.</summary>
        public int built;
        /// <summary>Matérias-primas. Pagam-se ao encomendar, por isso não entram nas contas do fim do dia.</summary>
        public int material;
        /// <summary>Peças novas para os braços. Pagam-se quando se trocam.</summary>
        public int parts;

        public int Income => sales + scrap;
        public int Light => Round(light);
        public int Water => Round(water);
        public int Upkeep => Round(upkeep);
        public int Rent => Round(rent);
        /// <summary>A manutenção toda do dia: a das contas e as peças dos braços.</summary>
        public int Care => Upkeep + parts;
        public int Bills => Light + Water + Upkeep + Rent;
        /// <summary>Lucro do dia. As obras não entram: são dinheiro posto na fábrica.</summary>
        public int Profit => Income - Bills - material - parts;
        static int Round(double v) => (int)Math.Round(v);
    }

    [Serializable] public sealed class ProductData { public string title; public int count, sales; }

    [Serializable]
    public sealed class AccountsData
    {
        /// <summary>Passos que o dia de hoje já tem.</summary>
        public int time;
        public DayData today = new DayData();
        public List<DayData> past = new List<DayData>();
        public List<ProductData> products = new List<ProductData>();
    }

    /// <summary>
    /// Os dias da fábrica e as contas de cada um: luz, água, manutenção e renda. Vão somando durante o dia, conforme o que
    /// está montado e a trabalhar, e pagam-se todas no fim. Se o dinheiro não chegar, a fábrica fica em dívida.
    /// </summary>
    public sealed class Accounts
    {
        /// <summary>Um dia são 10 minutos de jogo.</summary>
        public const int DaySteps = 60000;
        /// <summary>De quantos em quantos passos se vê o que está a trabalhar.</summary>
        const int Every = 50;
        /// <summary>Dias que ficam no histórico.</summary>
        const int Keep = 60;
        const string Specials = "Peças especiais";

        /// <summary>Euros por dia, se tudo continuar como está.</summary>
        public struct Rates
        {
            public double light, water, upkeep, rent;
            /// <summary>As mesmas, com o que a dificuldade desta fábrica cobra.</summary>
            internal Rates Due { get { double k = Levels.Bills(Levels.Now); return k == 1 ? this : new Rates { light = light * k, water = water * k, upkeep = upkeep * k, rent = rent * k }; } }
            public int Total => (int)Math.Round(light) + (int)Math.Round(water) + (int)Math.Round(upkeep) + (int)Math.Round(rent);
        }

        readonly Game game;
        AccountsData data = new AccountsData();
        /// <summary>Média do último minuto, para a previsão não saltar a cada peça.</summary>
        Rates usual;
        bool sampled;

        public DayData Today => data.today;
        /// <summary>Dias fechados, do mais antigo para o mais recente.</summary>
        public IReadOnlyList<DayData> Past => data.past;
        public IReadOnlyList<ProductData> Products => data.products;
        /// <summary>Parte do dia que já passou, de 0 a 1.</summary>
        public float Share => data.time / (float)DaySteps;
        public int SecondsLeft => Mathf.CeilToInt((DaySteps - data.time) * Game.SimStep);

        public Accounts(Game game) => this.game = game;

        // ---------- O dia a passar ----------

        /// <summary>Um passo da simulação. Devolve o dia que acabou agora, ou null.</summary>
        public DayData Step()
        {
            data.time++;
            if (data.time % Every == 0)
            {
                var r = Now();
                const double part = Every / (double)DaySteps;
                var t = data.today;
                t.light += r.light * part;
                t.water += r.water * part;
                t.upkeep += r.upkeep * part;
                t.rent += r.rent * part;
                foreach (var e in game.grid.entities) if (e is Machine m) m.Watch(game.Steps);
                game.zones.Step(part, Every * Game.SimStep);
                Blend(r);
            }
            if (data.time < DaySteps) return null;
            var done = data.today;
            data.past.Add(done);
            if (data.past.Count > Keep) data.past.RemoveAt(0);
            data.today = new DayData { day = done.day + 1 };
            data.time = 0;
            return done;
        }

        void Blend(Rates r)
        {
            double k = sampled ? Every * Game.SimStep / 60 : 1;
            sampled = true;
            usual.light += (r.light - usual.light) * k;
            usual.water += (r.water - usual.water) * k;
        }

        public void Sold(Order o, int price)
        {
            data.today.sales += price;
            data.today.right++;
            string title = o.special > 0 ? Specials : o.title;
            var p = data.products.Find(x => x.title == title);
            if (p == null) data.products.Add(p = new ProductData { title = title });
            p.count++;
            p.sales += price;
        }

        public void Scrapped(int price) { data.today.scrap += price; data.today.wrong++; }
        /// <summary>A sucata de um contentor. As peças já contaram quando saíram da linha.</summary>
        public void SoldScrap(int price) => data.today.scrap += price;

        // ---------- Quanto custa ----------

        internal static bool Working(Entity e) => e switch
        {
            Machine m => !m.Serving && !m.Core.Empty && !m.Core.Blocked && !m.Core.Dry && !m.Core.Waiting && !m.Core.WaitingFirst,
            Belt b => b.occupant != null || b.inside != null,
            LiftStation l => l.Carrying > 0,
            Pump p => p.Feeds > 0,
            Crossover x => x.Busy,
            Vat v => v.Feeds > 0 && v.Gives >= 0,
            Bin b => b.Busy,
            Feeder f => f.Busy,
            Turner t => t.Busy,
            Inspector v => v.Busy,
            Checker c => c.Busy,
            Sorter o => o.Busy,
            Oval o => o.Busy,
            GlassPlant g => g.Busy,
            Skip s => s.Busy,
            OffcutRack s => s.Busy,
            Packing s => s.Busy,
            BufferRack r => r.Busy,
            _ => false
        };

        /// <summary>Luz, água e manutenção de uma coisa num dia inteiro, sem contar com o chão.</summary>
        internal static Rates Of(Entity e, bool working) => Whole(e, working).Due;

        static Rates Whole(Entity e, bool working)
        {
            switch (e)
            {
                case Machine m:
                    bool oven = m.bp.IsFurnace;
                    return new Rates { light = (working ? oven ? Balance.OvenLight : m.bp.IsPlastic ? Balance.PlasticLight : m.bp.IsGlass ? Balance.GlassLight : Balance.MachineLight : Balance.MachineIdle) * Balance.ImproveLight[m.levels[1]], water = !working ? 0 : oven ? Balance.OvenWater : m.bp.IsPlastic ? Balance.PlasticWater : m.bp.IsGlass ? Balance.GlassWater : 0, upkeep = m.HasArm ? 0 : Balance.MachineUpkeep };
                case Belt _: return new Rates { light = working ? Balance.BeltLight : Balance.BeltIdle, upkeep = Balance.BeltUpkeep };
                case LiftStation _: return new Rates { light = working ? Balance.LiftLight : Balance.LiftIdle, upkeep = Balance.LiftUpkeep };
                case Pump _: return new Rates { light = working ? Balance.PumpLight : Balance.PumpIdle };
                case Vat v: return new Rates { light = v.Mixes ? working ? Balance.MixerLight : Balance.MixerIdle : working ? Balance.TankLight : Balance.TankIdle };
                case Crossover x: return new Rates { light = working ? Balance.CrossLight[(int)x.kind] : Balance.CrossIdle };
                case Turner _: return new Rates { light = working ? Balance.TurnerLight : Balance.TurnerIdle };
                case Sorter _: return new Rates { light = working ? Balance.SorterLight : Balance.SorterIdle };
                case Oval _: return new Rates { light = working ? Balance.OvalLight : Balance.OvalIdle, upkeep = Balance.OvalUpkeep };
                case Checker _: return new Rates { light = working ? Balance.CheckerLight : Balance.CheckerIdle };
                case Inspector _: return new Rates { light = working ? Balance.InspectorLight : Balance.InspectorIdle };
                case GlassPlant g: return new Rates { light = working ? g.Tunnel ? Balance.CoolerLight : Balance.CrusherLight : Balance.PlantIdle, upkeep = Balance.PlantUpkeep };
                case BufferRack _: return new Rates { light = working ? Balance.RackLight : Balance.RackIdle, upkeep = Balance.RackUpkeep };
                case Packing box: return new Rates { light = (working ? Balance.PackLight : Balance.PackIdle) * 2 };
                case Bin _: return new Rates { light = working ? Balance.BinLight : Balance.BinIdle };
                default: return default;
            }
        }

        /// <summary>O que a fábrica gasta por dia, com o que está a trabalhar neste momento.</summary>
        public Rates Now()
        {
            var r = new Rates { water = Balance.BaseWater, upkeep = Balance.ForkliftUpkeep * 2 };
            int cells = 0;
            for (int l = 0; l < FactoryGrid.Levels; l++) cells += FactoryGrid.Count(l);
            r.rent = (cells + FactoryGrid.Annex.Count) * Balance.CellRent;
            r.light = cells * Balance.CellLight;
            foreach (var c in game.power.Cells) r.light -= Balance.CellLight * Balance.Floors[game.floors[c]].light;
            // O chão que poupa luz conta também para a iluminação das células dele.
            foreach (var c in game.floors.Laid) if (FactoryGrid.Inside(c.Key) && !game.power.IsOff(c.Key)) r.light -= Balance.CellLight * (1 - Balance.Floors[c.Value].light);
            foreach (var e in game.grid.entities)
            {
                var x = Whole(e, Working(e));
                if (e.off) x.light = x.water = 0;
                var floor = Balance.Floors[game.floors[e.cells[0]]];
                r.light += x.light * floor.light;
                r.water += x.water;
                r.upkeep += x.upkeep * (e is Machine ? floor.upkeep : 1);
            }
            return r.Due;
        }

        /// <summary>O mesmo, com a luz e a água do último minuto.</summary>
        public Rates Usual()
        {
            var r = Now();
            if (sampled) (r.light, r.water) = (usual.light, usual.water);
            return r;
        }

        /// <summary>Vendas de um dia, pelo ritmo de hoje. Com o dia ainda no princípio, contam as de ontem.</summary>
        public int ExpectedIncome => data.time < DaySteps / 5 && data.past.Count > 0 ? data.past[data.past.Count - 1].Income
            : data.time == 0 ? 0 : (int)Math.Round(data.today.Income / (double)data.time * DaySteps);

        /// <summary>Gasto em matérias-primas num dia: a média dos últimos três, porque se compra de uma vez para vários. No primeiro, o de hoje.</summary>
        public int ExpectedMaterial => data.past.Count == 0 ? data.today.material : (int)Math.Round(data.past.Skip(Math.Max(0, data.past.Count - 3)).Average(d => d.material));

        /// <summary>Peças dos braços num dia: a média dos últimos três.</summary>
        public int ExpectedParts => data.past.Count == 0 ? data.today.parts : (int)Math.Round(data.past.Skip(Math.Max(0, data.past.Count - 3)).Average(d => d.parts));

        /// <summary>Quanto se poupa por dia ao pôr este chão neste retângulo, com as máquinas sempre a trabalhar.</summary>
        public int Saving(int level, RectInt r, int finish)
        {
            double save = 0;
            var to = Balance.Floors[finish];
            foreach (var c in r.allPositionsWithin)
            {
                var at = FactoryGrid.On(level, c);
                if (!FactoryGrid.Inside(at)) continue;
                var from = Balance.Floors[game.floors[at]];
                if (!game.power.IsOff(at)) save += Balance.CellLight * (from.light - to.light);
                var e = game.grid[at];
                if (e == null || e.cells[0] != at) continue;
                var x = Of(e, true);
                if (e.off) x.light = 0;
                if (e is Machine { HasArm: true } arm) x.upkeep = Balance.ArmDay * arm.Strain;
                save += x.light * (from.light - to.light) + (e is Machine ? x.upkeep * (from.upkeep - to.upkeep) : 0);
            }
            return (int)Math.Round(save);
        }

        /// <summary>Luz e água que esta zona gasta por dia, com tudo o que lá está a trabalhar sem parar.</summary>
        public int PowerOf(int level, RectInt r)
        {
            double sum = 0;
            foreach (var p in r.allPositionsWithin)
            {
                var c = FactoryGrid.On(level, p);
                if (FactoryGrid.Inside(c)) sum += Balance.CellLight * Balance.Floors[game.floors[c]].light;
            }
            foreach (var e in game.power.Touched(level, r))
            {
                var x = Of(e, true);
                sum += x.light * Balance.Floors[game.floors[e.cells[0]]].light + x.water;
            }
            return (int)Math.Round(sum);
        }

        /// <summary>O que se vai pagar no fim do dia de hoje: o que já somou e o que ainda falta, ao ritmo de agora.</summary>
        public int Due => data.today.Bills + (int)Math.Round(Usual().Total * (1 - (double)Share));

        // ---------- Guardar ----------

        public AccountsData Save() => data;

        public void Load(AccountsData d)
        {
            // Uma fábrica guardada antes de haver contas começa no primeiro dia.
            if (d?.today == null || d.today.day < 1) return;
            d.time = Mathf.Clamp(d.time, 0, DaySteps - 1);
            d.past = (d.past ?? new List<DayData>()).Where(x => x != null).ToList();
            d.products = (d.products ?? new List<ProductData>()).Where(x => !string.IsNullOrEmpty(x?.title)).ToList();
            data = d;
        }
    }
}
