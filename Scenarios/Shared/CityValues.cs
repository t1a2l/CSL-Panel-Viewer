using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ColossalFramework;
using ColossalFramework.Globalization;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Numbers about the whole city: statistics, money, resources, hotels, passengers and the other transport lines.</summary>
    static class CityValues
    {
        const long Money = 8450000000;
        const long WeeklyIncome = 27000000;
        const ushort FirstHotel = 60;
        const ushort FirstLine = 20;

        public static void Make()
        {
            // the first one lets a new panel finish its start before its bars are painted
            var painter = new GameObject("Painter");
            painter.AddComponent<PanelStart>();
            painter.AddComponent<ColorBars>();

            Samples.Try("statistics", () => Field(typeof(StatisticsManager), "m_statistics").SetValue(Singleton<StatisticsManager>.instance, new SampleStatistics()));
            Samples.Try("city values", MakeCityResources);
            Samples.Try("natural resources", MakeNaturalResources);
            Samples.Try("color corrections", MakeColorCorrections);
            Samples.Try("money", MakeMoney);
            Samples.Try("tutorials", MakeTutorials);
            Samples.Try("policies", MakePolicies);
            Samples.Try("soil", () => Field(typeof(TerrainManager), "m_dirtBuffer").SetValue(Singleton<TerrainManager>.instance, 320000));
            Samples.Try("service buildings", MakeHotels);
            Samples.Try("passengers", MakePassengers);
            Samples.Try("lines", MakeLines);
        }

        static void MakeCityResources()
        {
            SetResources("m_totalFinalResources", 62);
            SetResources("m_globalFinalResources", 900);
            Singleton<VehicleManager>.instance.m_lastTrafficFlow = 78;
        }

        static void SetResources(string field, int attractiveness)
        {
            var values = (int[])Field(typeof(ImmaterialResourceManager), field).GetValue(Singleton<ImmaterialResourceManager>.instance);
            values[(int)ImmaterialResourceManager.Resource.Attractiveness] = attractiveness;
            values[(int)ImmaterialResourceManager.Resource.FireHazard] = 24;
            values[(int)ImmaterialResourceManager.Resource.NoisePollution] = 18;
            values[(int)ImmaterialResourceManager.Resource.LandValue] = 64;
        }

        /// <summary>What is in the ground of each area, what is used of it, and the nine areas that the city has bought.</summary>
        static void MakeNaturalResources()
        {
            var manager = Singleton<NaturalResourceManager>.instance;
            var cells = (NaturalResourceManager.AreaCell[])Field(typeof(NaturalResourceManager), "m_areaResources").GetValue(manager);
            for (int i = 0; i < cells.Length; i++)
            {
                SetCell(ref cells[i], 9000000, 12500000, 6400000, 15800000);
                cells[i].m_finalWater = cells[i].m_tempWater = 4000000;
            }

            var usedField = Field(typeof(NaturalResourceManager), "m_usedResources");
            var used = (NaturalResourceManager.AreaCell)usedField.GetValue(manager);
            SetCell(ref used, 24000, 31000, 18500, 5200000);
            usedField.SetValue(manager, used);

            var areas = Singleton<GameAreaManager>.instance;
            areas.m_areaCount = 9;
            for (int z = 1; z < 4; z++)
                for (int x = 1; x < 4; x++)
                    areas.m_areaGrid[z * 5 + x] = (z - 1) * 3 + x;
        }

        static void SetCell(ref NaturalResourceManager.AreaCell cell, uint ore, uint oil, uint forest, uint fertility)
        {
            cell.m_finalOre = cell.m_tempOre = ore;
            cell.m_finalOil = cell.m_tempOil = oil;
            cell.m_finalForest = cell.m_tempForest = forest;
            cell.m_finalFertility = cell.m_tempFertility = fertility;
        }

        /// <summary>The options window asks for the list of color corrections. It is empty.</summary>
        static void MakeColorCorrections()
        {
            var corrections = Dormant<ColorCorrectionManager>();
            foreach (var field in typeof(ColorCorrectionManager).GetFields(All).Where(f => !f.IsStatic && f.GetValue(corrections) == null))
            {
                if (field.FieldType.IsArray) field.SetValue(corrections, Array.CreateInstance(field.FieldType.GetElementType(), 0));
                else if (field.FieldType.IsGenericType) field.SetValue(corrections, Activator.CreateInstance(field.FieldType));
            }
            Field(typeof(SingletonResource<ColorCorrectionManager>), "sInstance").SetValue(null, corrections);
        }

        static void MakeMoney()
        {
            var economy = Singleton<EconomyManager>.instance;
            foreach (var name in new[] { "m_cashAmount", "m_lastCashAmount" }) Field(typeof(EconomyManager), name).SetValue(economy, Money);
            foreach (var name in new[] { "m_cashDelta", "m_lastCashDelta" }) Field(typeof(EconomyManager), name).SetValue(economy, WeeklyIncome);
        }

        /// <summary>Every hint of the advisor has a text and has been shown once.</summary>
        static void MakeTutorials()
        {
            var guides = Singleton<GuideManager>.instance;
            if (guides.m_properties == null) guides.m_properties = Dormant<GuideController>();
            NameGuides(guides.m_properties);
            foreach (var type in GameTypes().Where(t => !t.IsAbstract && typeof(ISimulationManager).IsAssignableFrom(t) && typeof(MonoBehaviour).IsAssignableFrom(t)))
                foreach (var manager in Resources.FindObjectsOfTypeAll(type))
                    foreach (var field in type.GetFields(All).Where(f => !f.IsStatic))
                        MarkShown(field.GetValue(manager));
        }

        static void NameGuides(GuideController guides)
        {
            var titles = Samples.LocaleKeys("TUTORIAL_TITLE").Distinct().OrderBy(k => k).ToList();
            var left = new List<string>(titles);
            var unnamed = new List<GuideInfo>();
            foreach (var field in typeof(GuideController).GetFields(All).Where(f => f.FieldType == typeof(GuideInfo)))
            {
                var guide = field.GetValue(guides) as GuideInfo ?? new GuideInfo();
                field.SetValue(guides, guide);
                var title = titles.FirstOrDefault(t => string.Equals("m_" + t, field.Name, StringComparison.OrdinalIgnoreCase));
                if (title == null)
                {
                    unnamed.Add(guide);
                    continue;
                }
                guide.m_name = title;
                left.Remove(title);
            }
            for (int i = 0; i < unnamed.Count; i++) unnamed[i].m_name = left[i % left.Count];
        }

        /// <summary>For a hint, or a list of hints.</summary>
        static void MarkShown(object value)
        {
            var hints = value is GuideTriggerBase one ? new[] { one } : value as GuideTriggerBase[] ?? new GuideTriggerBase[0];
            foreach (var hint in hints.Where(h => h != null)) Field(typeof(GuideTriggerBase), "m_displayCount").SetValue(hint, (byte)1);
        }

        static void MakePolicies()
        {
            Samples.At(Samples.StockExchange).m_customBuffer2 = 215;
            Samples.At(Samples.Monument).m_customBuffer2 = 1850;
            Samples.At(Samples.Monument).m_finalExport = 160;
            var districts = Singleton<DistrictManager>.instance;
            districts.SetCityPolicy(DistrictPolicies.Policies.MatchSecurity);
            districts.SetCityPolicy(DistrictPolicies.Policies.SubsidizedYouth);
            districts.SetCityPolicy(DistrictPolicies.Policies.VIPArea);
        }

        /// <summary>The hotels of the hotel chain. The first one is the sample hotel.</summary>
        static void MakeHotels()
        {
            var lists = (FastList<ushort>[])Field(typeof(BuildingManager), "m_serviceBuildings").GetValue(Singleton<BuildingManager>.instance);
            int service = ItemClass.GetPublicServiceIndex(ItemClass.Service.Hotel);
            var hotels = lists[service] ?? (lists[service] = new FastList<ushort>());
            AddHotel(hotels, 0, "Grand Hotel", 120);
            AddHotel(hotels, 1, "Sunset Beach Resort", 260);
            AddHotel(hotels, 2, "Harbor Inn", 48);
            AddHotel(hotels, 3, "City Center Hotel", 180);
        }

        static void AddHotel(FastList<ushort> hotels, int number, string name, int rooms)
        {
            var id = number == 0 ? Samples.Hotel : (ushort)(FirstHotel + number);
            if (number > 0)
                Samples.Building<HotelAI>(id, name, ItemClass.Service.Hotel, ai =>
                {
                    ai.m_rooms = rooms;
                    ai.m_minRoomCost = 50;
                    ai.m_maxRoomCost = 400;
                });
            ref Building hotel = ref Samples.At(id);
            hotel.m_roomUsed = (ushort)(rooms * (9 - number) / 10);
            hotel.m_customBuffer1 = (ushort)(88 - number * 9);
            hotels.Add(id);
        }

        /// <summary>Passengers of each kind of transport, in the whole city.</summary>
        static void MakePassengers()
        {
            var passengers = Singleton<TransportManager>.instance.m_passengers;
            for (int i = 0; i < passengers.Length; i++)
            {
                uint residents = (uint)(4200 - i * 230 % 3900);
                passengers[i].m_residentPassengers.m_finalCount = passengers[i].m_residentPassengers.m_averageCount = residents;
                passengers[i].m_touristPassengers.m_finalCount = passengers[i].m_touristPassengers.m_averageCount = residents / 6;
            }
        }

        /// <summary>One or two lines of each kind, for the lists of lines. Mods tell the kinds apart by service and level, as they are in the
        /// game.</summary>
        static void MakeLines()
        {
            AddLine("Airport Express", TransportInfo.TransportType.Bus, VehicleInfo.VehicleType.Car, ItemClass.SubService.PublicTransportBus);
            AddLine("University Loop", TransportInfo.TransportType.Bus, VehicleInfo.VehicleType.Car, ItemClass.SubService.PublicTransportBus);
            AddLine("Old Town Trolley", TransportInfo.TransportType.Trolleybus, VehicleInfo.VehicleType.Trolleybus, ItemClass.SubService.PublicTransportTrolleybus);
            AddLine("Harbor Tram", TransportInfo.TransportType.Tram, VehicleInfo.VehicleType.Tram, ItemClass.SubService.PublicTransportTram);
            AddLine("Red Line", TransportInfo.TransportType.Metro, VehicleInfo.VehicleType.Metro, ItemClass.SubService.PublicTransportMetro);
            AddLine("Blue Line", TransportInfo.TransportType.Metro, VehicleInfo.VehicleType.Metro, ItemClass.SubService.PublicTransportMetro);
            AddLine("Coast Railway", TransportInfo.TransportType.Train, VehicleInfo.VehicleType.Train, ItemClass.SubService.PublicTransportTrain);
            AddLine("Harbor Ferry", TransportInfo.TransportType.Ship, VehicleInfo.VehicleType.Ferry, ItemClass.SubService.PublicTransportShip, ItemClass.Level.Level2);
            AddLine("Skyline Blimp", TransportInfo.TransportType.Airplane, VehicleInfo.VehicleType.Blimp, ItemClass.SubService.PublicTransportPlane, ItemClass.Level.Level2);
            AddLine("Center Monorail", TransportInfo.TransportType.Monorail, VehicleInfo.VehicleType.Monorail, ItemClass.SubService.PublicTransportMonorail);
            AddLine("Old Town Walk", TransportInfo.TransportType.Pedestrian, VehicleInfo.VehicleType.None, ItemClass.SubService.PublicTransportTours, ItemClass.Level.Level5);
            AddLine("City Sights", TransportInfo.TransportType.TouristBus, VehicleInfo.VehicleType.Car, ItemClass.SubService.PublicTransportTours, ItemClass.Level.Level3);
            Singleton<TransportManager>.instance.m_lineCount = lineCount + 1;      // these and the sample line
        }

        static int lineCount;

        static void AddLine(string name, TransportInfo.TransportType type, VehicleInfo.VehicleType vehicle, ItemClass.SubService kind, ItemClass.Level level = ItemClass.Level.Level1)
        {
            var id = (ushort)(FirstLine + lineCount++);
            var info = Samples.Info<TransportInfo>(type.ToString(), ItemClass.Service.PublicTransport);
            info.m_transportType = type;
            info.m_vehicleType = vehicle;
            info.m_class.m_subService = kind;
            info.m_class.m_level = level;

            var lines = Singleton<TransportManager>.instance.m_lines.m_buffer;
            ref TransportLine line = ref lines[id];
            line = lines[Samples.Line];
            line.m_infoIndex = Samples.AddPrefab(info);
            line.m_lineNumber = id;
            line.m_vehicles = type == TransportInfo.TransportType.Pedestrian ? (ushort)0 : Samples.Bus;
            line.m_color = Color.HSVToRGB(id * 0.37f % 1f, 0.75f, 0.85f);
            line.m_passengers.m_residentPassengers.m_averageCount = (uint)(400 + id * 67 % 900);
            line.m_passengers.m_touristPassengers.m_averageCount = (uint)(40 + id * 31 % 200);
            Samples.Name(new InstanceID { TransportLine = id }, name);
        }
    }
}
