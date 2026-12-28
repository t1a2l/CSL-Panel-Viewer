using System.Linq;
using ColossalFramework;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Parks, industries, campuses, airports and pedestrian zones, with ordinary numbers for everything that their panels show.</summary>
    static class SampleAreas
    {
        public static void Make(byte id, string name, DistrictPark.ParkType type)
        {
            Samples.Try(name, () =>
            {
                ref DistrictPark p = ref Singleton<DistrictManager>.instance.m_parks.m_buffer[id];
                p.m_flags = DistrictPark.Flags.Created | DistrictPark.Flags.CustomName;
                p.m_parkType = type;
                p.m_parkLevel = DistrictPark.ParkLevel.Level3;
                p.m_mainGate = Samples.Gate;
                p.m_randomGate = Samples.Gate;
                Fill(id, ref p);
                Samples.Name(new InstanceID { Park = id }, name);
            });
        }

        static uint seed;

        /// <summary>A number that looks random, but is the same each time for the same area.</summary>
        internal static uint Number(uint low, uint high)
        {
            seed = seed * 1103515245 + 12345;
            return low + (seed >> 8) % (high - low);
        }

        static void Fill(byte id, ref DistrictPark p)
        {
            seed = id;
            Visitors(ref p);
            Airport(ref p);
            Industry(ref p);
            PedestrianZone(ref p);
            if (p.IsCampus) SampleCampus.Fill(ref p);
        }

        static void Visitors(ref DistrictPark p)
        {
            p.m_finalWorkerCount = 480;
            p.m_totalProductionAmount = 5000000;
            p.m_totalAlpha = 75000;
            p.m_totalVisitorCount = 6200;
            p.m_lastVisitorCount = 5800;
            p.m_finalResidentCount = 410;
            p.m_finalTouristCount = 235;
            p.m_finalVisitorCapacity = 900;
            p.m_finalMainCapacity = 400;
            p.m_finalGateCount = 2;
            p.m_finalEntertainmentAccumulation = 1450;
            p.m_finalAttractivenessAccumulation = p.m_tempAttractivenessAccumulation = 820;
            p.m_ticketPrice = 1000;
            p.m_finalTicketIncome = 645000;
            p.m_condition = 45000;
            p.m_dayNightCount = 100;
        }

        static void Airport(ref DistrictPark p)
        {
            p.m_hasTerminal = p.m_hasAircraftStand = p.m_hasRunway = true;
            p.m_totalIncomingPassengerCount = 2240;
            p.m_totalOutgoingPassengerCount = 1980;
            p.m_finalWeeklyPassengerCapacity = 900;
            p.m_finalIncomingPassengers = 340;
            DistrictPark.m_airlineName = "Sunset Air";
            if (p.m_parkType == DistrictPark.ParkType.Airport) p.m_finalTouristCount = 640;
        }

        /// <summary>Every material has stock, production, use and trade.</summary>
        static void Industry(ref DistrictPark p)
        {
            object boxed = p;
            foreach (var field in typeof(DistrictPark).GetFields(All).Where(f => f.FieldType == typeof(DistrictAreaResourceData)))
            {
                var data = new DistrictAreaResourceData();
                data.m_finalProduction = Number(200, 900) * 100;
                data.m_finalConsumption = Number(100, 700) * 100;
                data.m_finalBufferCapacity = 400000;
                data.m_finalBufferAmount = Number(60000, 390000);
                data.m_finalImport = Number(0, 90) * 100;
                data.m_finalExport = Number(50, 400) * 100;
                data.m_finalIncomingTransfer = 8000;
                field.SetValue(boxed, data);
            }
            p = (DistrictPark)boxed;
        }

        /// <summary>People, homes, money and traffic.</summary>
        static void PedestrianZone(ref DistrictPark p)
        {
            object boxed = p;
            foreach (var field in typeof(DistrictPark).GetFields(All).Where(f => f.FieldType == typeof(DistrictParkPrivateData)))
            {
                var data = new DistrictParkPrivateData();
                data.m_finalChildCount = Number(40, 120);
                data.m_finalTeenCount = Number(40, 120);
                data.m_finalYoungCount = Number(80, 200);
                data.m_finalAdultCount = Number(200, 500);
                data.m_finalSeniorCount = Number(50, 150);
                data.m_finalWorkCount = Number(200, 600);
                data.m_finalAliveWorkCount = data.m_finalWorkCount * 9 / 10;
                data.m_zonedSquares = Number(60, 300);
                field.SetValue(boxed, data);
            }
            p = (DistrictPark)boxed;
            p.m_finalHappinessAccumulation = 7800;
            p.m_finalMaxHappinessAccumulation = 10000;
            p.m_finalGoodsSold = 12500;
            p.m_cargoServicePointExist = p.m_garbageServicePointExist = true;
            for (int i = 0; p.m_finalIncome != null && i < p.m_finalIncome.Length; i++) p.m_finalIncome[i] = Number(20000, 90000);
            for (int i = 0; p.m_finalOutcome != null && i < p.m_finalOutcome.Length; i++) p.m_finalOutcome[i] = Number(10000, 60000);
        }
    }
}
