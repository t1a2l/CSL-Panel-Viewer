using System;
using System.Collections.Generic;
using System.Linq;
using ColossalFramework;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>What a campus has more than other areas: students, staff, sports with an arena each, and the reports of the last years.</summary>
    static class SampleCampus
    {
        const ushort Administration = 30;
        const ushort FirstArena = 31;
        const int SportCount = 6;      // the game keeps one place more than there are sports

        public static void Fill(ref DistrictPark p)
        {
            p.m_studentCount = 1240;
            p.m_studentCapacity = 1500;
            p.m_campusBuildingAttractiveness = 260;
            p.m_campusBuildingCount = 14;
            p.m_academicStaffCount = 12;
            p.m_coachCount = 4;
            p.m_cheerleadingBudget = 2000;
            p.m_winProbability = 62;
            p.m_varsityColor = new Color32(40, 110, 200, 255);
            p.m_varsityIdentityIndex = 2;
            p.m_lifetimeTrophies = 3;
            p.m_staticVarsityAttractivenessModifier = 40;
            p.m_dynamicVarsityAttractivenessModifier = 25;
            p.m_isMainCampus = true;
            p.m_academicWorksData = new AcademicWorksData { m_worksType1 = 5, m_worksType2 = 3, m_worksType3 = 2, m_worksCount = 10 };
            Samples.Building<MainCampusBuildingAI>(Administration, "Administration Building", ItemClass.Service.PlayerEducation,
                asset: "University Administration 01");
            p.m_mainGate = Administration;
            p.m_awayMatchesDone = new bool[5];
            Report(ref p.m_currentYearReportData, 3);
            Report(ref p.m_lastYearReportData, 2);
            Report(ref p.m_secondLastYearReportData, 1);
            p.m_ledger = new DistrictYearReportLedger();
            var reports = (DistrictYearReportData[])Field(typeof(DistrictYearReportLedger), "m_reports").GetValue(p.m_ledger);
            for (int i = 0; reports != null && i < reports.Length; i++) Report(ref reports[i], Math.Max(1, 4 - i));
            Samples.Event<AcademicYearAI>("Academic year", Administration, EventManager.EventType.AcademicYear);
            Singleton<EventManager>.instance.m_events.m_buffer[Samples.At(Administration).m_eventIndex].m_startFrame = 200000;
            Sports(ref p);
        }

        static void Sports(ref DistrictPark p)
        {
            p.m_arenas = new Dictionary<DistrictPark.SportIndex, FastList<ushort>>();
            p.m_activeArenas = new Dictionary<DistrictPark.SportIndex, FastList<ushort>>();
            AddSport(ref p, 0, DistrictPark.Sports.Baseball, DistrictPark.SportIndex.Baseball);
            AddSport(ref p, 1, DistrictPark.Sports.Basketball, DistrictPark.SportIndex.Basketball);
            AddSport(ref p, 2, DistrictPark.Sports.Football, DistrictPark.SportIndex.Football);
            AddSport(ref p, 3, DistrictPark.Sports.Swimming, DistrictPark.SportIndex.Swimming);
            AddSport(ref p, 4, DistrictPark.Sports.TrackAndField, DistrictPark.SportIndex.TrackAndField);
        }

        static void AddSport(ref DistrictPark p, int number, DistrictPark.Sports sport, DistrictPark.SportIndex index)
        {
            var arena = (ushort)(FirstArena + number);
            Samples.Building<VarsitySportsArenaAI>(arena, "Varsity " + sport + " Arena", ItemClass.Service.VarsitySports, ai => ai.m_sports = sport);
            Samples.Event<VarsitySportsMatchAI>("Varsity match " + sport, arena, EventManager.EventType.VarsitySportsMatch);
            foreach (var arenas in new[] { p.m_arenas, p.m_activeArenas })
            {
                var list = new FastList<ushort>();
                list.Add(arena);
                arenas[index] = list;
            }
            p.m_sports |= sport;
        }

        /// <summary>What the campus reached in one year. A higher number is a later and better year.</summary>
        static void Report(ref DistrictYearReportData r, int year)
        {
            r.m_reputationLevel = (byte)year;
            r.m_studentCount = 900 + year * 110;
            r.m_campusAttractiveness = 180 + year * 30;
            r.m_totalWorks = year * 3;
            r.m_totalPrizeMoney = (ulong)(year * 400000);
            r.m_togaPartyCount = 1;
            r.m_academicWorksData = new AcademicWorksData { m_worksType1 = year, m_worksType2 = 1, m_worksType3 = 1, m_worksCount = year + 2 };
            object boxed = r;
            // lists with one number per sport
            foreach (var field in typeof(DistrictYearReportData).GetFields(All).Where(f => f.FieldType.IsArray))
            {
                var list = Array.CreateInstance(field.FieldType.GetElementType(), SportCount);
                for (int i = 0; i < SportCount; i++)
                    if (list is ulong[] money) money[i] = SampleAreas.Number(1000, 9000) * 100;
                    else if (list is byte[] matches) matches[i] = (byte)(field.Name == "m_matchesCancelled" ? 0 : SampleAreas.Number(1, 8));
                    else if (list is bool[] trophies) trophies[i] = i == year;
                field.SetValue(boxed, list);
            }
            r = (DistrictYearReportData)boxed;
        }
    }
}
