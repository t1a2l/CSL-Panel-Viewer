using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>What Transport Lines Manager's line panel needs from the sample city: options, bus models, depots and figures for the reports.</summary>
    static class TlmSamples
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
        const ushort Line = Samples.Line;
        const ushort FirstDepot = 300;
        const int CyclesPerLine = 17;      // rows that the mod keeps for each line
        const int LinesWithFigures = 40;

        static readonly string[] busModels = { "Regular Bus", "Articulated Bus", "Double Decker Bus", "Electric Bus", "Hybrid Bus" };
        static readonly string[] pickedModels = { "Regular Bus", "Articulated Bus" };
        static readonly string[] depots = { "Harbor Bus Depot", "Sunset Park Bus Depot", "Old Town Bus Garage" };

        static Assembly tlm;

        public static void Make()
        {
            tlm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "TransportLinesManager");
            // The game date is shown unless day and night are on, which is what the "show daytime" checkbox needs.
            Singleton<SimulationManager>.instance.m_enableDayNight = true;
            Try("options", SwitchOptionsOn);
            Try("bus models", AddBusModels);
            Try("depots", AddDepots);
            Try("models of the line", PickModels);
            Try("report figures", FillReports);
        }

        static void Try(string what, Action make)
        {
            try
            {
                make();
                Log("TLM sample made: " + what);
            }
            catch (Exception e)
            {
                Log("no TLM sample " + what + ": " + (e.InnerException ?? e));
            }
        }

        /// The line number in an automatic name, and the separate weekend profile when Real Time is loaded too. They are off in a new setup.
        static void SwitchOptionsOn()
        {
            var type = tlm.GetType("TransportLinesManager.Data.DataContainers.TLMBaseConfigXML", true);
            foreach (var name in new[] { "Instance", "CurrentContextConfig" })
            {
                var property = type.GetProperty(name, Any);
                var config = property == null ? null : property.GetValue(null, null);
                if (config == null) continue;
                type.GetProperty("AddLineCodeInAutoname").SetValue(config, true, null);
                type.GetProperty("AllowRealTimeWeekendProfile").SetValue(config, true, null);
            }
        }

        static TransportInfo BusLine { get { return Singleton<TransportManager>.instance.m_lines.m_buffer[Line].Info; } }

        static void AddBusModels()
        {
            for (int i = 0; i < busModels.Length; i++)
            {
                var vehicle = Samples.Info<VehicleInfo>(busModels[i], ItemClass.Service.PublicTransport);
                vehicle.m_class.m_subService = ItemClass.SubService.PublicTransportBus;
                vehicle.m_class.m_level = ItemClass.Level.Level1;
                vehicle.m_vehicleType = VehicleInfo.VehicleType.Car;
                var ai = vehicle.gameObject.AddComponent<BusAI>();
                ai.m_info = vehicle;
                ai.m_transportInfo = BusLine;
                ai.m_passengerCapacity = 30 + i * 15;
                vehicle.m_vehicleAI = ai;
                Samples.AddPrefab(vehicle);
            }
        }

        static void AddDepots()
        {
            var buildings = Singleton<BuildingManager>.instance;
            for (int i = 0; i < depots.Length; i++)
            {
                ushort id = (ushort)(FirstDepot + i);
                ref Building building = ref AddBuilding<DepotAI>(id, depots[i], ItemClass.Service.PublicTransport, out var ai);
                ai.m_info.m_class.m_subService = ItemClass.SubService.PublicTransportBus;
                ai.m_transportInfo = BusLine;
                ai.m_maxVehicleCount = 20;
                building.m_position = new Vector3(100 + i * 220, 0, 160 - i * 90);
                buildings.GetServiceBuildings(ItemClass.Service.PublicTransport).Add(id);
            }
        }

        /// The list on the model tab shows the models that were picked for the line.
        static void PickModels()
        {
            var lines = tlm.GetType("TransportLinesManager.Utils.TLMLineUtils", true);
            lines.GetMethod("GetBudgetMultiplierLineWithIndexes", Any).Invoke(null, new object[] { Line });      // makes the budget of the line, which has to be there first
            var extension = lines.GetMethod("GetEffectiveExtensionForLine", Any).Invoke(null, new object[] { Line, null });
            var add = tlm.GetType("TransportLinesManager.Data.Extensions.ExtensionStaticExtensionMethods", true)
                .GetMethods(Any).First(m => m.Name == "AddAssetToLine").MakeGenericMethod(extension.GetType());
            var weekday = Enum.ToObject(add.GetParameters()[5].ParameterType, 0);
            for (int i = 0; i < pickedModels.Length; i++)
                add.Invoke(null, new object[] { extension, Line, pickedModels[i], (30 + i * 15).ToString(), "10", weekday });
        }

        /// Some weeks of income, expenses and passengers, so that the tables of the report tabs are not all zero.
        static void FillReports()
        {
            var type = tlm.GetType("TransportLinesManager.Data.Managers.TLMTransportLineStatusesManager", true);
            var manager = type.GetProperty("instance", Any).GetValue(null, null);
            foreach (var field in type.GetFields(Any).Where(f => f.Name.StartsWith("m_linesData")))
            {
                var rows = (Array)field.GetValue(manager);
                for (int line = 1; line < LinesWithFigures; line++)
                    for (int cycle = 0; cycle < CyclesPerLine; cycle++)
                        FillRow((Array)rows.GetValue(line * CyclesPerLine + cycle), line, cycle);
            }
        }

        static void FillRow(Array row, int line, int cycle)
        {
            var type = row.GetType().GetElementType();
            for (int column = 0; column < row.Length; column++)
                row.SetValue(Convert.ChangeType(Figure(type, column, (cycle * 37 + column * 53 + line * 11) % 97), type), column);
        }

        /// The mod keeps money as long, passengers by age as int, and the smaller counts in shorter types.
        static long Figure(Type type, int column, long some)
        {
            if (type == typeof(long)) return (column == 1 ? 3000 + some * 40 : 1800 + some * 25) * 100;
            if (type == typeof(int)) return column == 0 ? 120 + some : column == 1 ? 20 + some / 4 : 15 + some / 5;
            return 3 + some / 3;
        }
    }

    public static partial class Scenario
    {
        static partial void BeforePanelOpens(Dictionary<string, string> args) { TlmSamples.Make(); }

        /// "test=Tlm", "test=Look" or "test=Name" runs one of the checks in InputTest. Without it the panel only gets its three time slots.
        static partial void AfterPanelOpened(Dictionary<string, string> args, UIComponent panel)
        {
            if (args.TryGetValue("test", out var test)) typeof(InputTest).GetMethod(test).Invoke(null, null);
            else TlmHours.Show();
        }
    }
}
