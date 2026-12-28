using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.IO;

namespace CSLScenario
{
    /// <summary>The history of one number of the city, which grows with the city. Without a kind of its own it is the list of all of them.</summary>
    class SampleStatistics : StatisticBase
    {
        const int AllKinds = -1;
        const int Weeks = 40;      // how much a total is more than the last number
        const double Usual = 1200;

        static readonly Dictionary<StatisticType, double> today = new Dictionary<StatisticType, double>
        {
            { StatisticType.PlayerMoney, 8450000000 },
            { StatisticType.CityValue, 21500000000 },
            { StatisticType.ServiceIncome, 1250000 },
            { StatisticType.ServiceExpenses, 980000 },
            { StatisticType.PlayerDebt, 600000000 },
            { StatisticType.CityHappiness, 84 },
            { StatisticType.CitizenHappiness, 82 },
            { StatisticType.CitizenHealth, 85 },
            { StatisticType.BirthRate, 250 },
            { StatisticType.DeathRate, 173 },
            { StatisticType.MoveRate, 310 },
            { StatisticType.IncomingTourists, 2900 },
            { StatisticType.TouristVisits, 2900 },
            { StatisticType.PrisonerAmount, 75 },
            { StatisticType.CyclistAmount, 640 },
            { StatisticType.DisasterCount, 3 },
            { StatisticType.CasualtyCount, 12 },
            { StatisticType.CollapsedCount, 27 },
            { StatisticType.ImportedGoods, 890 },
            { StatisticType.ExportedGoods, 640 },
            { StatisticType.HotelProfit, 4200000 },
            { StatisticType.HotelVisits, 5200 },
            { StatisticType.WorkplaceCount, 5850 },
            { StatisticType.JobVacancyCount, 410 },
            { StatisticType.StudentCount, 2400 },
            { StatisticType.EducatedCount, 9300 },
        };
        static readonly int[] workersByEducation = { 5200, 7100, 6900, 4300 };
        static readonly int[] unemployedByEducation = { 420, 480, 350, 130 };

        readonly int type;
        readonly int part;

        public SampleStatistics() : this(AllKinds, 0) { }

        SampleStatistics(int type, int part)
        {
            this.type = type;
            this.part = part;
        }

        /// <summary>The number at a time between 0, the start of the city, and 1, today.</summary>
        double At(double time)
        {
            double number;
            if (type == (int)StatisticType.EligibleWorkers) number = workersByEducation[(part + 4) % 4];
            else if (type == (int)StatisticType.Unemployed) number = unemployedByEducation[(part + 4) % 4];
            else if (!today.TryGetValue((StatisticType)type, out number)) number = Usual;

            double growth = 0.25 + 0.75 * time;
            double wave = time < 1 ? 1 + 0.06 * Math.Sin(time * 25 + type + part) : 1;
            double share = part > 0 && type > 2 ? 1.0 / (1 + part % 5) : 1;
            return Math.Round(number * growth * wave * share);
        }

        public override void GetValues(double[] buffer, out int count, out DateTime start, out DateTime end)
        {
            count = Math.Min(buffer.Length, 200);
            end = Singleton<SimulationManager>.instance.m_currentGameTime;
            start = end.AddYears(-6);
            for (int i = 0; i < count; i++) buffer[i] = At(i / (count - 1.0));
        }

        public override void AddValues(double[] buffer, ref int count, ref DateTime start, ref DateTime end)
        {
            var more = new double[buffer.Length];
            GetValues(more, out count, out start, out end);
            for (int i = 0; i < count; i++) buffer[i] += more[i];
        }

        public override StatisticBase Get(int index) { return type == AllKinds ? new SampleStatistics(index, 0) : new SampleStatistics(type, index); }
        public override StatisticBase Acquire<T>(int index, int count) { return Get(index); }

        public override int GetLatestInt32() { return (int)Math.Min(int.MaxValue, At(1)); }
        public override int GetTotalInt32() { return (int)Math.Min(int.MaxValue, At(1) * Weeks); }
        public override long GetLatestInt64() { return (long)At(1); }
        public override long GetTotalInt64() { return (long)(At(1) * Weeks); }
        public override float GetLatestFloat() { return (float)At(1); }
        public override float GetTotalFloat() { return (float)(At(1) * Weeks); }

        // the numbers are made up, so nothing is added or saved
        public override void Reset() { }
        public override void Add(int delta) { }
        public override void Set(int value) { }
        public override void Add(long delta) { }
        public override void Set(long value) { }
        public override void Add(float delta) { }
        public override void Set(float value) { }
        public override void Tick() { }
        public override void Serialize(DataSerializer s) { }
        public override void Deserialize(DataSerializer s) { }
        public override void AfterDeserialize(DataSerializer s) { }
    }
}
