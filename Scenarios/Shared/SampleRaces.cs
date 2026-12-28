using System;
using System.Linq;
using ColossalFramework;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>The races of the sample city: two kinds of race, a track with two planned races, and one on which a race is going on.</summary>
    static class SampleRaces
    {
        const ushort SecondStart = 64;
        const int RacerOnFoot = 4;      // all others drive

        static readonly string[] drivers =
        {
            "Alex Morgan", "Robin Hart", "Sam Rivers", "Jamie Stone", "Charlie Reed", "Casey Lane", "Taylor Brooks", "Jordan Field",
        };

        public static void Make()
        {
            Samples.Try("race kinds", () =>
            {
                AddKind("Hypercar Race");
                AddKind("Formula Race");
            });
            Samples.Try("race", MakePlannedRaces);
            Samples.Try("race going on", MakeCurrentRace);
        }

        static void AddKind(string name)
        {
            var info = Samples.EventKind<MotorRaceAI>(name, EventManager.EventType.MotorRace, out var ai);
            Field(typeof(PrefabInfo), "m_cachedName").SetValue(info, name);
            ai.m_icon = new Texture2D(1, 1) { name = "" };
            ai.m_tiers = Enumerable.Range(0, 3)
                .Select(i => new RaceEventAI.TierInfo { m_maxParticipants = 8 + i * 4, m_prizePool = 1500000 * (i + 1) })
                .ToArray();
            Samples.AddPrefab(info);
        }

        static void AddStart(ushort id, string name)
        {
            Action<RaceStartBuildingAI> setup = ai => ai.m_supportEvents = EventManager.EventType.MotorRace;
            Samples.Building(id, name, ItemClass.Service.Monument, setup, "Race Start 01");
        }

        static void MakePlannedRaces()
        {
            AddStart(Samples.RaceStart, "Harbor Race Start");
            var route = new EventRouteData
            {
                m_flags = EventRouteData.Flags.Created | EventRouteData.Flags.Valid,
                m_startBuilding = Samples.RaceStart,
                m_endBuilding = Samples.RaceStart,
                m_length = 4200,
                m_pitGarageCount = 12,
                m_payingSpectators = 1850,
                m_nonpayingSpectators = 640,
                m_standCapacity = 3000,
                m_eventRoadCount = 14,
                m_eventRoadLength = 4200,
                m_eventRoadAttractiveness = 55,
                m_eventRoadCapacity = 5200,
                m_averageAttractiveness = 72,
                m_standExpenses = 320000,
                m_startSegment = Samples.Road,
                m_endSegment = Samples.Road,
                m_startNode = 1,
                m_endNode = 2,
            };
            FillLists(ref route);
            Plan(ref route);
            var routes = Singleton<EventManager>.instance.m_eventRoutes;
            while (routes.m_size < 2) routes.Add(default(EventRouteData));
            routes.m_buffer[1] = route;
            Samples.At(Samples.RaceStart).m_eventRouteIndex = 1;
        }

        static void FillLists(ref EventRouteData route)
        {
            object boxed = route;
            foreach (var field in typeof(EventRouteData).GetFields(All).Where(f => !f.IsStatic && f.GetValue(boxed) == null))
            {
                var type = field.FieldType;
                field.SetValue(boxed, type.IsArray ? Array.CreateInstance(type.GetElementType(), 8) : Activator.CreateInstance(type));
            }
            route = (EventRouteData)boxed;
        }

        /// <summary>Two races in the coming months, which take turns for the rest of the schedule.</summary>
        static void Plan(ref EventRouteData route)
        {
            var today = Singleton<SimulationManager>.instance.m_currentGameTime;
            int kinds = PrefabCollection<EventInfo>.LoadedCount();
            if (route.m_scheduleData.Length > 1 && route.m_scheduledEvents.Length > 1 && kinds > 0)
            {
                route.m_scheduleCount = 2;
                route.m_hasScheduledEvents = true;
                for (int i = 0; i < 2; i++)
                {
                    var day = today.AddDays(12 + i * 40);
                    ref var plan = ref route.m_scheduleData[i];
                    plan.m_scheduleID = i + 1;
                    plan.Info = PrefabCollection<EventInfo>.GetLoaded((uint)kinds - 1);
                    plan.m_tier = (ushort)i;
                    plan.m_laps = (ushort)(3 + i * 2);
                    plan.m_ticketPrice = (ushort)(200 + i * 100);
                    plan.m_name = i == 0 ? "Harbor Grand Prix" : "Sunset Cup";
                    plan.m_startDay = (byte)(day.Day - 1);
                    plan.m_startMonth = (byte)(day.Month - 1);
                    route.m_scheduledEvents[i].m_scheduleIndex = i;
                    route.m_scheduledEvents[i].m_startDate = day;
                }
            }
            for (int i = 2; i < route.m_scheduledEvents.Length; i++)
            {
                route.m_scheduledEvents[i].m_scheduleIndex = i % 2;
                route.m_scheduledEvents[i].m_startDate = today.AddDays(12 + i * 40);
            }
        }

        static void MakeCurrentRace()
        {
            AddStart(SecondStart, "Old Town Race Start");
            var manager = Singleton<EventManager>.instance;
            while (manager.m_events.m_size < 2) manager.m_events.Add(default(EventData));
            var race = new EventData
            {
                m_flags = EventData.Flags.Created | EventData.Flags.Active,
                m_infoIndex = (ushort)LastRaceKind().m_prefabDataIndex,
                m_building = SecondStart,
            };
            race.m_raceEventData = MakeRacers();
            var id = (ushort)manager.m_events.m_size;
            manager.m_events.Add(race);

            var route = manager.m_eventRoutes.m_buffer[1];
            route.m_startBuilding = route.m_endBuilding = SecondStart;
            route.m_event = id;
            var routeId = (ushort)manager.m_eventRoutes.m_size;
            manager.m_eventRoutes.Add(route);
            Samples.At(SecondStart).m_eventRouteIndex = routeId;

            ref Vehicle car = ref Singleton<VehicleManager>.instance.m_vehicles.m_buffer[Samples.RaceCar];
            car.m_custom = routeId;
            car.m_racerIndex = 2;
            car.m_sourceBuilding = SecondStart;
            Samples.Name(new InstanceID { Vehicle = Samples.RaceCar }, drivers[2]);

            Samples.Walker(Samples.Racer, Samples.Human<RaceCitizenAI>("Racer", ItemClass.Service.Monument), 0);
            ref CitizenInstance racer = ref Singleton<CitizenManager>.instance.m_instances.m_buffer[Samples.Racer];
            racer.m_sourceBuilding = SecondStart;
            racer.m_racerIndex = RacerOnFoot;
            Samples.Name(new InstanceID { CitizenInstance = Samples.Racer }, drivers[RacerOnFoot]);
        }

        static EventInfo LastRaceKind()
        {
            var kinds = Enumerable.Range(0, PrefabCollection<EventInfo>.LoadedCount()).Select(i => PrefabCollection<EventInfo>.GetLoaded((uint)i));
            return kinds.Last(k => k != null && k.m_type == EventManager.EventType.MotorRace);
        }

        static RaceEventData MakeRacers()
        {
            var team = Samples.Info<RaceTeamInfo>("RaceTeam3", ItemClass.Service.Monument);
            Field(typeof(PrefabInfo), "m_cachedName").SetValue(team, "RaceTeam3");
            var teamIndex = Samples.AddPrefab(team);
            Samples.Vehicle<RaceCarAI>(Samples.RaceCar, Samples.LocaleKey("VEHICLE_TITLE", "Hatchback", "ace"), ItemClass.Service.Monument);
            var race = new RaceEventData { m_racerCount = 8, m_lapCount = 3, m_trackPathLength = 200, m_racerData = new RacerData[32] };
            for (int i = 0; i < race.m_racerData.Length; i++)
            {
                bool onFoot = i == RacerOnFoot;
                race.m_racerData[i] = new RacerData
                {
                    m_racerID = onFoot ? Samples.Racer : Samples.RaceCar,
                    m_racerType = onFoot ? RacerType.Citizen : RacerType.Vehicle,
                    m_localisedName = drivers[i % drivers.Length],
                    m_raceTeamInfoIndex = teamIndex,
                    m_pathIndex = 410 - i * 14,
                };
            }
            return race;
        }
    }
}
