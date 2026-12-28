using System.Linq;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Ordinary numbers for everything that the panels show of a district, worked out from the number of people.</summary>
    static class SampleDistricts
    {
        /// <summary>People, homes, jobs, tourists and land value of a district (number 0 is the whole city).</summary>
        public static void Fill(ref District d, uint people)
        {
            People(ref d, people);
            Services(ref d.m_productionData, people);
            Health(ref d, people);
            Education(ref d, people);
            Use(ref d.m_residentialConsumption, people, 320);
            Use(ref d.m_commercialConsumption, people / 3, 90);
            Use(ref d.m_industrialConsumption, people / 2, 70);
            Use(ref d.m_officeConsumption, people / 4, 60);
            Use(ref d.m_playerConsumption, people / 5, 40);
            Trade(ref d, people);
            Zone(ref d.m_residentialData, people * 45 / 100, 3, 320);
            Zone(ref d.m_commercialData, people * 12 / 100, 2, 90);
            Zone(ref d.m_industrialData, people * 16 / 100, 1, 70);
            Zone(ref d.m_officeData, people * 18 / 100, 2, 60);
            Zone(ref d.m_playerData, people * 6 / 100, 1, 40);
        }

        static void People(ref District d, uint people)
        {
            d.m_populationData.m_finalCount = people;
            d.m_finalHappiness = 80;
            d.m_groundData.m_finalLandvalue = 64;
            d.m_childData.m_finalCount = people * 14 / 100;
            d.m_teenData.m_finalCount = people * 15 / 100;
            d.m_youngData.m_finalCount = people * 22 / 100;
            d.m_adultData.m_finalCount = people * 34 / 100;
            d.m_seniorData.m_finalCount = people * 15 / 100;
            d.m_tourist1Data.m_averageVisits = people / 30;
            d.m_tourist2Data.m_averageVisits = people / 50;
            d.m_tourist3Data.m_averageVisits = people / 90;
            d.m_finalCrimeRate = 12;
            d.m_groundData.m_finalPollution = 9;
            d.m_lastAverageLifespan = 78;
            d.m_tourist1Data.m_finalCount = people / 40;
            d.m_tourist2Data.m_finalCount = people / 60;
            d.m_tourist3Data.m_finalCount = people / 130;
        }

        /// <summary>What the services can do, all a bit more than the city uses. Electricity and heating are counted in kW, water, sewage and
        /// garbage in units a week.</summary>
        static void Services(ref DistrictProductionData p, uint people)
        {
            p.m_finalElectricityCapacity = people * 4;
            p.m_finalHeatingCapacity = people * 3;
            p.m_finalWaterCapacity = people * 20;
            p.m_finalSewageCapacity = people * 18;
            p.m_finalIncinerationCapacity = people * 5;
            p.m_finalRenewableElectricity = people;
            p.m_finalPollutingElectricity = people * 3;
            p.m_finalGarbageAmount = people * 40;
            p.m_finalGarbageCapacity = people * 110;
            p.m_finalHealCapacity = people / 20;
            p.m_finalHospitalCount = people / 9000;
            p.m_finalHealthCareProductivity = 80;
            p.m_finalCremateCapacity = people / 400;
            p.m_finalDeadAmount = people / 30;
            p.m_finalDeadCapacity = people / 9;
            p.m_finalDeathCareProductivity = 75;
            p.m_finalCemeteryCount = people / 12000;
            p.m_finalEducation1Capacity = people / 7;
            p.m_finalEducation2Capacity = people / 6;
            p.m_finalEducation3Capacity = people / 9;
            p.m_finalLibraryCapacity = people / 20;
            p.m_finalCriminalAmount = people / 600;
            p.m_finalCriminalCapacity = people / 200;
            p.m_finalTaxiCapacity = 40;
            p.m_finalSnowAmount = people / 5;
            p.m_finalSnowCapacity = people;
            p.m_finalSnowCover = 30;
            p.m_finalWaterStorageAmount = people * 12;
            p.m_finalWaterStorageCapacity = people * 30;
            p.m_finalShelterCitizenNumber = people / 50;
            p.m_finalShelterCitizenCapacity = people / 5;
        }

        static void Health(ref District d, uint people)
        {
            d.m_childHealthData.m_finalCount = d.m_childData.m_finalCount * 88;
            d.m_seniorHealthData.m_finalCount = d.m_seniorData.m_finalCount * 74;
            d.m_childSickData.m_finalCount = d.m_childData.m_finalCount / 60;
            d.m_seniorSickData.m_finalCount = d.m_seniorData.m_finalCount / 30;
            d.m_deadSeniorsData.m_finalCount = people / 900;
            d.m_ageAtDeathData.m_finalCount = people / 900 * 78;
            d.m_birthData.m_finalCount = people / 180;
            d.m_deathData.m_finalCount = people / 260;
        }

        static void Education(ref District d, uint people)
        {
            d.m_elementaryEligibleData.m_finalCount = people * 11 / 100;
            d.m_highschoolEligibleData.m_finalCount = people * 13 / 100;
            d.m_universityEligibleData.m_finalCount = people * 12 / 100;
            d.m_education1Data.m_finalCount = people * 70 / 100;
            d.m_education2Data.m_finalCount = people * 52 / 100;
            d.m_education3Data.m_finalCount = people * 24 / 100;
            d.m_student1Data.m_finalCount = people * 9 / 100;
            d.m_student2Data.m_finalCount = people * 10 / 100;
            d.m_student3Data.m_finalCount = people * 7 / 100;
            d.m_libraryVisitorData.m_finalCount = people / 35;
            Schooling(ref d.m_educated0Data, people * 18 / 100, 9);
            Schooling(ref d.m_educated1Data, people * 28 / 100, 7);
            Schooling(ref d.m_educated2Data, people * 32 / 100, 5);
            Schooling(ref d.m_educated3Data, people * 22 / 100, 4);
        }

        /// <summary>Imports and exports of each material, a different amount for each.</summary>
        static void Trade(ref District d, uint people)
        {
            object boxed = d;
            foreach (var field in typeof(District).GetFields(All).Where(f => f.FieldType == typeof(DistrictResourceData)))
            {
                var trade = field.GetValue(boxed);
                uint usual = people / (field.Name == "m_importData" ? 60u : 90u);
                int index = 0;
                foreach (var amount in trade.GetType().GetFields(All).Where(f => f.FieldType == typeof(uint) && !f.Name.Contains("temp")))
                    amount.SetValue(trade, usual * (uint)(5 + index++ * 3 % 11) / 5);
                field.SetValue(boxed, trade);
            }
            d = (District)boxed;
        }

        static void Schooling(ref DistrictEducationData e, uint people, uint unemployed)
        {
            e.m_finalCount = people;
            e.m_finalEligibleWorkers = people * 60 / 100;
            e.m_finalUnemployed = e.m_finalEligibleWorkers * unemployed / 100;
        }

        static void Use(ref DistrictConsumptionData c, uint n, ushort buildings)
        {
            c.m_finalElectricityConsumption = n * 3 / 2;
            c.m_finalHeatingConsumption = n;
            c.m_finalWaterConsumption = n * 7;
            c.m_finalSewageAccumulation = n * 7;
            c.m_finalGarbageAccumulation = n;
            c.m_finalIncomeAccumulation = n * 12;
            c.m_finalDeadCount = n / 2000;
            c.m_finalSickCount = n / 70;
            c.m_finalBuildingCount = buildings;
            c.m_finalGarbagePiles = 8;
            c.m_finalWaterPollution = 4;
            c.m_finalImportAmount = n / 4;
            c.m_finalExportAmount = n / 6;
        }

        static void Zone(ref DistrictPrivateData z, uint places, byte level, uint buildings)
        {
            z.m_finalHomeOrWorkCount = places;
            z.m_finalAliveCount = places * 93 / 100;
            z.m_finalEmptyCount = places - z.m_finalAliveCount;
            z.m_finalBuildingCount = (ushort)buildings;
            z.m_finalBuildingArea = buildings * 16;
            z.m_finalLevel = level;
            z.m_finalHappiness = 80;
            z.m_finalHealth = 85;
            z.m_finalLevel1 = 30;
            z.m_finalLevel2 = 40;
            z.m_finalLevel3 = 30;
        }
    }
}
