using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColossalFramework;
using UnityEngine;
using VF = Vehicle.Flags;
using Srv = ItemClass.Service;
using Sub = ItemClass.SubService;
using VT = VehicleInfo.VehicleType;
using TT = TransportInfo.TransportType;
using TR = TransferManager.TransferReason;

namespace CSLScenario
{
    /// <summary>The kinds that the game's panels can show, such as a fire truck or a post van in the panel for service vehicles.
    /// Each V(...) line is one entry under the panel in the program's list: panel, title, and the code that makes it and says what to open.
    /// Add a line and save to get another one. The first line of a panel is what the panel opens on by itself.</summary>
    public static class Variants
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        sealed class Variant { public string Panel, Title; public Func<InstanceID> Make; }
        static readonly List<Variant> all = new List<Variant>();
        static void V(string panel, string title, Func<InstanceID> make) { all.Add(new Variant { Panel = panel, Title = title, Make = make }); }

        /// Makes a variant and returns what the panel has to open on. Without a title it is the panel's first one.
        public static InstanceID Make(string panel, string title)
        {
            var v = all.FirstOrDefault(x => x.Panel == panel && (string.IsNullOrEmpty(title) || x.Title == title));
            return v == null ? Samples.For(panel) : v.Make();
        }

        static Variants()
        {
            // ---------------------------------------------------------------- people

            V("CitizenWorldInfoPanel", "Resident", () => Person(Samples.Resident));
            V("CitizenWorldInfoPanel", "Child at school", () => Resident(201, 10, 0, School(), true));
            V("CitizenWorldInfoPanel", "University student", () => Resident(202, 60, 2, Uni(), true));
            V("CitizenWorldInfoPanel", "Unemployed adult", () => Resident(203, 120, 1, 0, false, happy: 45));
            V("CitizenWorldInfoPanel", "Senior", () => Resident(204, 200, 3, 0, false));

            V("TouristWorldInfoPanel", "Regular tourist", () => Tourist(Citizen.TouristType.Generic, Citizen.Wealth.Medium));
            V("TouristWorldInfoPanel", "Sightseeing tourist", () => Tourist(Citizen.TouristType.Sightseeing, Citizen.Wealth.Medium));
            V("TouristWorldInfoPanel", "Shopping tourist", () => Tourist(Citizen.TouristType.Shopping, Citizen.Wealth.High));
            V("TouristWorldInfoPanel", "Business tourist", () => Tourist(Citizen.TouristType.Business, Citizen.Wealth.High));
            V("TouristWorldInfoPanel", "Nature tourist", () => Tourist(Citizen.TouristType.Nature, Citizen.Wealth.Low));

            V("AnimalWorldInfoPanel", "Pet", () => new InstanceID { CitizenInstance = Samples.Animal });
            V("AnimalWorldInfoPanel", "Farm animal", () => Walker<LivestockAI>("Cow"));
            V("AnimalWorldInfoPanel", "Wild animal", () => Walker<WildlifeAI>("Bear"));

            // ---------------------------------------------------------------- cars of people

            V("CitizenVehicleWorldInfoPanel", "Private car", () => new InstanceID { Vehicle = Samples.Car });
            V("CitizenVehicleWorldInfoPanel", "Bicycle", () => Ride<BicycleAI>("Bicycle01", VT.Bicycle, Samples.Resident));
            V("CitizenVehicleWorldInfoPanel", "Parked car", () => Parked("Hatchback", Samples.Resident));
            V("TouristVehicleWorldInfoPanel", "Car", () => new InstanceID { Vehicle = Samples.TouristCar });
            V("TouristVehicleWorldInfoPanel", "Camper van", () => Ride<PassengerCarAI>("Camper Van 01", VT.Car, Samples.Tourist));
            V("TouristVehicleWorldInfoPanel", "Parked car", () => Parked("SUV", Samples.Tourist));

            // ---------------------------------------------------------------- service vehicles

            V("CityServiceVehicleWorldInfoPanel", "Ambulance", () => Service<AmbulanceAI>("Ambulance", Srv.HealthCare, Clinic, Samples.House, VF.Emergency2, 1, 2));
            V("CityServiceVehicleWorldInfoPanel", "Medical helicopter", () => Service<AmbulanceCopterAI>("Medical Helicopter", Srv.HealthCare, Site<HelicopterDepotAI>("Medical Helicopter Depot", "Medical Helicopter Base", Srv.HealthCare), Samples.House, VF.Emergency2 | VF.Flying, 1, 2, type: VT.Helicopter));
            V("CityServiceVehicleWorldInfoPanel", "Hearse", () => Service<HearseAI>("Hearse", Srv.HealthCare, Site<CemeteryAI>("Hillside Cemetery", "Cemetery", Srv.HealthCare), Samples.House, VF.TransferToSource, 4, 10));
            V("CityServiceVehicleWorldInfoPanel", "Fire truck", () => Service<FireTruckAI>("Fire Truck", Srv.FireDepartment, FireHouse, Samples.Office, VF.Emergency2, 0, 100));
            V("CityServiceVehicleWorldInfoPanel", "Fire helicopter", () => Service<FireCopterAI>("Fire Helicopter", Srv.FireDepartment, Site<HelicopterDepotAI>("Fire Helicopter Depot", "Fire Helicopter Base", Srv.FireDepartment), Samples.Office, VF.Emergency2 | VF.Flying, 70, 100, type: VT.Helicopter));
            V("CityServiceVehicleWorldInfoPanel", "Police car", () => Service<PoliceCarAI>("Police Car", Srv.PoliceDepartment, Police, Samples.Monument, VF.Emergency2, 35, 100));
            V("CityServiceVehicleWorldInfoPanel", "Police helicopter", () => Service<PoliceCopterAI>("Police Helicopter", Srv.PoliceDepartment, Site<HelicopterDepotAI>("Police Helicopter Depot", "Police Helicopter Base", Srv.PoliceDepartment), Samples.Monument, VF.Emergency2 | VF.Flying, 35, 100, type: VT.Helicopter));
            V("CityServiceVehicleWorldInfoPanel", "Prison van", () => Service<PoliceCarAI>("PoliceVan", Srv.PoliceDepartment, Site<PoliceStationAI>("Harbor Prison", "Prison", Srv.PoliceDepartment), Police(), VF.TransferToSource, 6, 10, level: ItemClass.Level.Level4));
            V("CityServiceVehicleWorldInfoPanel", "Garbage truck", () => Service<GarbageTruckAI>("Garbage Truck", Srv.Garbage, Site<LandfillSiteAI>("North Landfill", "Landfill Site", Srv.Garbage), Samples.House, VF.TransferToSource, 13400, 20000, TR.Garbage));
            V("CityServiceVehicleWorldInfoPanel", "Post van", () => Service<PostVanAI>("Post Vehicle 01", Srv.PublicTransport, Post, Samples.House, VF.TransferToTarget, 1800, 3000, TR.Mail, Sub.PublicTransportPost));
            V("CityServiceVehicleWorldInfoPanel", "Bank van", () => Service<BankVanAI>("Money Transport Van 01", Srv.PoliceDepartment, Site<BankOfficeAI>("Harbor Bank", "Bank 01", Srv.PoliceDepartment), Samples.Office, VF.TransferToTarget, 60, 100, TR.Cash));
            V("CityServiceVehicleWorldInfoPanel", "Road maintenance truck", () => Service<MaintenanceTruckAI>("Engineering_Truck", Srv.Road, Site<MaintenanceDepotAI>("Road Maintenance Depot", "Road Maintenance Depot", Srv.Road), 0, VF.TransferToTarget, 7000, 10000));
            V("CityServiceVehicleWorldInfoPanel", "Snowplow", () => Service<SnowTruckAI>("Snowplow", Srv.Road, Site<SnowDumpAI>("Snow Dump", "Snow Dump", Srv.Road), 0, VF.TransferToSource, 9000, 20000));
            V("CityServiceVehicleWorldInfoPanel", "Park maintenance vehicle", () => Service<ParkMaintenanceVehicleAI>("Park Staff Vehicle 01", Srv.Beautification, Site<MaintenanceDepotAI>("Park Maintenance", "Park Maintenance Building", Srv.Beautification), Samples.Gate, VF.TransferToTarget, 600, 1000));
            V("CityServiceVehicleWorldInfoPanel", "Disaster response vehicle", () => Service<DisasterResponseVehicleAI>("Disaster Response Vehicle", Srv.Disaster, Disaster, Samples.Office, VF.Emergency2, 0, 100));
            V("CityServiceVehicleWorldInfoPanel", "Disaster response helicopter", () => Service<DisasterResponseCopterAI>("Disaster Response Helicopter", Srv.Disaster, Disaster, Samples.Office, VF.Emergency2 | VF.Flying, 0, 100, type: VT.Helicopter));
            V("CityServiceVehicleWorldInfoPanel", "Water pumping truck", () => Service<WaterTruckAI>("Water Pumping Truck", Srv.Water, Site<WaterFacilityAI>("Pumping Service", "Water Pumping Service Building", Srv.Water), 0, VF.TransferToSource, 42000, 100000));
            V("CityServiceVehicleWorldInfoPanel", "Fishing boat", () => Service<FishingBoatAI>("Fishing Boat 01", Srv.Fishing, Site<FishingHarborAI>("Fishing Harbor", "Fishing Boat Harbor 01", Srv.Fishing), 0, VF.TransferToSource, 4200, 10000, TR.Fish, type: VT.Ferry));
            V("CityServiceVehicleWorldInfoPanel", "Cargo truck", () => Service<CargoTruckAI>("Lorry", Srv.Industrial, Samples.Warehouse, Samples.Factory, VF.TransferToTarget, 6400, 8000, TR.Goods));
            V("CityServiceVehicleWorldInfoPanel", "Farm truck", () => Service<CargoTruckAI>("Farm Truck 01", Srv.PlayerIndustry, Samples.Warehouse, Samples.Factory, VF.TransferToTarget, 5000, 8000, TR.Grain, Sub.PlayerIndustryFarming));
            V("CityServiceVehicleWorldInfoPanel", "Cargo train", () => Cargo<CargoTrainAI>("Train Cargo Engine", Sub.PublicTransportTrain, VT.Train, Site<CargoStationAI>("Freight Terminal", "Cargo Center", Srv.PublicTransport), Samples.Warehouse, 6, 8));
            V("CityServiceVehicleWorldInfoPanel", "Cargo ship", () => Cargo<CargoShipAI>("Ship Cargo", Sub.PublicTransportShip, VT.Ship, Site<CargoHarborAI>("Cargo Harbor", "Cargo Harbor", Srv.PublicTransport), Samples.Warehouse, 30, 50));
            V("CityServiceVehicleWorldInfoPanel", "Cargo plane", () => Cargo<CargoPlaneAI>("Cargo Airplane 01", Sub.PublicTransportPlane, VT.Plane, Site<CargoStationAI>("Cargo Airport", "Cargo Airport 01", Srv.PublicTransport), Samples.Warehouse, 12, 20));

            // ---------------------------------------------------------------- public transport, the vehicles

            V("PublicTransportVehicleWorldInfoPanel", "Bus", () => Transport<BusAI>("Bus", TT.Bus, VT.Car, Sub.PublicTransportBus, 19, 30));
            V("PublicTransportVehicleWorldInfoPanel", "Trolleybus", () => Transport<TrolleybusAI>("Trolleybus 01", TT.Trolleybus, VT.Trolleybus, Sub.PublicTransportTrolleybus, 22, 30));
            V("PublicTransportVehicleWorldInfoPanel", "Tram", () => Transport<TramAI>("Tram", TT.Tram, VT.Tram, Sub.PublicTransportTram, 61, 90));
            V("PublicTransportVehicleWorldInfoPanel", "Metro", () => Transport<MetroTrainAI>("Metro", TT.Metro, VT.Metro, Sub.PublicTransportMetro, 112, 180));
            V("PublicTransportVehicleWorldInfoPanel", "Train", () => Transport<PassengerTrainAI>("Train Engine", TT.Train, VT.Train, Sub.PublicTransportTrain, 164, 240));
            V("PublicTransportVehicleWorldInfoPanel", "Monorail", () => Transport<PassengerTrainAI>("Monorail Front", TT.Monorail, VT.Monorail, Sub.PublicTransportMonorail, 88, 180));
            V("PublicTransportVehicleWorldInfoPanel", "Ferry", () => Transport<PassengerFerryAI>("Ferry", TT.Ship, VT.Ferry, Sub.PublicTransportShip, 31, 50));
            V("PublicTransportVehicleWorldInfoPanel", "Passenger ship", () => Transport<PassengerShipAI>("Ship Passenger", TT.Ship, VT.Ship, Sub.PublicTransportShip, 74, 100, line: false));
            V("PublicTransportVehicleWorldInfoPanel", "Passenger plane", () => Transport<PassengerPlaneAI>("Aircraft Passenger", TT.Airplane, VT.Plane, Sub.PublicTransportPlane, 160, 200, line: false, flags: VF.Flying));
            V("PublicTransportVehicleWorldInfoPanel", "Blimp", () => Transport<PassengerBlimpAI>("Blimp", TT.Airplane, VT.Blimp, Sub.PublicTransportPlane, 21, 35));
            V("PublicTransportVehicleWorldInfoPanel", "Helicopter", () => Transport<PassengerHelicopterAI>("Passenger Helicopter", TT.Helicopter, VT.Helicopter, Sub.PublicTransportPlane, 7, 10));
            V("PublicTransportVehicleWorldInfoPanel", "Cable car", () => Transport<CableCarAI>("Cable Car", TT.CableCar, VT.CableCar, Sub.PublicTransportCableCar, 14, 30, line: false));
            V("PublicTransportVehicleWorldInfoPanel", "Taxi", () => Transport<TaxiAI>("Taxi", TT.Taxi, VT.Car, Sub.PublicTransportTaxi, 1, 4, line: false));
            V("PublicTransportVehicleWorldInfoPanel", "Intercity bus", () => Transport<BusAI>("Intercity Bus", TT.Bus, VT.Car, Sub.PublicTransportBus, 24, 40, line: false));
            V("PublicTransportVehicleWorldInfoPanel", "Sightseeing bus", () => Transport<BusAI>("Sightseeing Bus 01", TT.TouristBus, VT.Car, Sub.PublicTransportTours, 24, 40));

            // ---------------------------------------------------------------- public transport, the lines

            V("PublicTransportWorldInfoPanel", "Bus line", () => Line<BusAI>("Bus", TT.Bus, VT.Car, Sub.PublicTransportBus, 30));
            V("PublicTransportWorldInfoPanel", "Trolleybus line", () => Line<TrolleybusAI>("Trolleybus 01", TT.Trolleybus, VT.Trolleybus, Sub.PublicTransportTrolleybus, 30));
            V("PublicTransportWorldInfoPanel", "Tram line", () => Line<TramAI>("Tram", TT.Tram, VT.Tram, Sub.PublicTransportTram, 90));
            V("PublicTransportWorldInfoPanel", "Metro line", () => Line<MetroTrainAI>("Metro", TT.Metro, VT.Metro, Sub.PublicTransportMetro, 180));
            V("PublicTransportWorldInfoPanel", "Train line", () => Line<PassengerTrainAI>("Train Engine", TT.Train, VT.Train, Sub.PublicTransportTrain, 240));
            V("PublicTransportWorldInfoPanel", "Monorail line", () => Line<PassengerTrainAI>("Monorail Front", TT.Monorail, VT.Monorail, Sub.PublicTransportMonorail, 180));
            V("PublicTransportWorldInfoPanel", "Ferry line", () => Line<PassengerFerryAI>("Ferry", TT.Ship, VT.Ferry, Sub.PublicTransportShip, 50));
            V("PublicTransportWorldInfoPanel", "Blimp line", () => Line<PassengerBlimpAI>("Blimp", TT.Airplane, VT.Blimp, Sub.PublicTransportPlane, 35));
            V("PublicTransportWorldInfoPanel", "Sightseeing bus line", () => Line<BusAI>("Sightseeing Bus 01", TT.TouristBus, VT.Car, Sub.PublicTransportTours, 40));

            // ---------------------------------------------------------------- areas

            V("ParkWorldInfoPanel", "Amusement park", () => Area("Sunset Park", DistrictPark.ParkType.AmusementPark));
            V("ParkWorldInfoPanel", "City park", () => Area("Riverside Park", DistrictPark.ParkType.Generic));
            V("ParkWorldInfoPanel", "Zoo", () => Area("City Zoo", DistrictPark.ParkType.Zoo));
            V("ParkWorldInfoPanel", "Nature reserve", () => Area("Pine Valley", DistrictPark.ParkType.NatureReserve));
            V("IndustryWorldInfoPanel", "Farming", () => Area("Harbor Farms", DistrictPark.ParkType.Farming));
            V("IndustryWorldInfoPanel", "Forestry", () => Area("Pine Lumber", DistrictPark.ParkType.Forestry));
            V("IndustryWorldInfoPanel", "Ore", () => Area("Iron Hill Mine", DistrictPark.ParkType.Ore));
            V("IndustryWorldInfoPanel", "Oil", () => Area("South Oil Field", DistrictPark.ParkType.Oil));
            V("CampusWorldInfoPanel", "University", () => Area("City University", DistrictPark.ParkType.University));
            V("CampusWorldInfoPanel", "Liberal arts college", () => Area("Riverside College", DistrictPark.ParkType.LiberalArts));
            V("CampusWorldInfoPanel", "Trade school", () => Area("Harbor Trade School", DistrictPark.ParkType.TradeSchool));
            V("AirportWorldInfoPanel", "Finished airport", () => Area("City Airport", DistrictPark.ParkType.Airport));
            V("AirportWorldInfoPanel", "Under construction", () => { var id = Area("City Airport", DistrictPark.ParkType.Airport); Singleton<DistrictManager>.instance.m_parks.m_buffer[id.Park].m_hasRunway = false; return id; });

            // ---------------------------------------------------------------- buildings

            V("CityServiceWorldInfoPanel", "Clinic", () => B(Clinic()));
            V("CityServiceWorldInfoPanel", "Elementary school", () => B(School()));
            V("CityServiceWorldInfoPanel", "Police station", () => B(Police()));
            V("CityServiceWorldInfoPanel", "Fire house", () => B(FireHouse()));
            V("CityServiceWorldInfoPanel", "Landfill site", () => B(Fleet<GarbageTruckAI>(Site<LandfillSiteAI>("North Landfill", "Landfill Site", Srv.Garbage, (ref Building b) => { b.m_customBuffer1 = 4200; }), 2, TR.Garbage)));
            V("CityServiceWorldInfoPanel", "Cemetery", () => B(Fleet<HearseAI>(Site<CemeteryAI>("Hillside Cemetery", "Cemetery", Srv.HealthCare, (ref Building b) => { b.m_customBuffer1 = 900; }), 3, TR.Dead)));
            V("CityServiceWorldInfoPanel", "Power plant", () => B(Site<PowerPlantAI>("Coal Power Plant", "Coal Power Plant", Srv.Electricity, (ref Building b) => { b.m_customBuffer1 = 30000; })));
            V("CityServiceWorldInfoPanel", "Water tower", () => B(Site<WaterFacilityAI>("Water Tower", "Water Tower", Srv.Water, (ref Building b) => { b.m_waterBuffer = 800; })));
            V("CityServiceWorldInfoPanel", "Bus depot", () => B(Site<DepotAI>("Bus Depot", "Bus Depot", Srv.PublicTransport)));
            V("CityServiceWorldInfoPanel", "Post office", () => B(Fleet<PostVanAI>(Post(), 5, TR.Mail)));
            V("CityServiceWorldInfoPanel", "Park", () => B(Site<ParkAI>("Fountain Plaza", "Small Fountain Plaza", Srv.Beautification, (ref Building b) => { b.m_customBuffer2 = 420; b.m_finalExport = 35; })));
            V("CityServiceWorldInfoPanel", "Unique building", () => B(Samples.Monument));
            V("ZonedBuildingWorldInfoPanel", "Low density homes", () => Zoned<ResidentialBuildingAI>("Maple Street 12", Srv.Residential, Sub.ResidentialLow, 1));
            V("ZonedBuildingWorldInfoPanel", "High density homes", () => Zoned<ResidentialBuildingAI>("Sunset Apartments", Srv.Residential, Sub.ResidentialHigh, 2));
            V("ZonedBuildingWorldInfoPanel", "Shop", () => Zoned<CommercialBuildingAI>("Corner Store", Srv.Commercial, Sub.CommercialLow, 1));
            V("ZonedBuildingWorldInfoPanel", "Tourism shop", () => Zoned<CommercialBuildingAI>("Harbor Souvenirs", Srv.Commercial, Sub.CommercialTourist, 0));
            V("ZonedBuildingWorldInfoPanel", "Factory", () => Zoned<IndustrialBuildingAI>("Harbor Metal Works", Srv.Industrial, Sub.IndustrialGeneric, 1));
            V("ZonedBuildingWorldInfoPanel", "Office", () => Zoned<OfficeBuildingAI>("Harbor Offices", Srv.Office, Sub.OfficeGeneric, 2));
            V("WarehouseWorldInfoPanel", "Warehouse", () => Stock(TR.Goods, 264000));
            // raw materials have their own storage buildings, where nothing can be chosen
            V("WarehouseWorldInfoPanel", "Grain silo", () => Store("Harbor Silo", "Grain Silo 01", TR.Grain, 290000));
            V("WarehouseWorldInfoPanel", "Log yard", () => Store("Pine Log Yard", "Log Yard 01", TR.Logs, 180000));
            V("WarehouseWorldInfoPanel", "Ore storage", () => Store("Iron Hill Storage", "Ore Storage 01", TR.Ore, 240000));
            V("WarehouseWorldInfoPanel", "Oil tank farm", () => Store("South Tank Farm", "Crude Oil Tank Farm 01", TR.Oil, 320000));
        }

        // ------------------------------------------------------------------ makers

        delegate void Fill(ref Building building);
        static ushort nextBuilding = 40, nextVehicle = 100;
        static uint nextUnit = 1000;

        static InstanceID B(ushort id) { return new InstanceID { Building = id }; }

        /// Gives every number of an AI that has none yet an ordinary value, so that nothing shows as zero.
        static void Defaults(PrefabAI ai)
        {
            for (var t = ai.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (var f in t.GetFields(All | BindingFlags.DeclaredOnly).Where(f => !f.IsStatic && f.FieldType == typeof(int) && ((int)f.GetValue(ai) == 0 || f.Name == "m_maintenanceCost")))
                {
                    var n = f.Name.ToLowerInvariant();
                    int v = n.Contains("workplacecount") ? (n.EndsWith("3") ? 4 : 12) : n.Contains("maintenancecost") ? 1200 : n == "m_constructioncost" ? 40000
                        : n.Contains("electricityconsumption") || n.Contains("waterconsumption") || n.Contains("sewageaccumulation") || n.Contains("garbageaccumulation") ? 20
                        : n.Contains("truckcount") || n.Contains("carcount") || n.Contains("hearsecount") || n.Contains("ambulancecount") || n.Contains("vehiclecount") || n.Contains("vancount") || n.Contains("helicoptercount") ? 10
                        : n.Contains("electricityproduction") ? 2500 : n.Contains("garbagecapacity") ? 800000 : n.Contains("gravecount") ? 3000 : n.Contains("studentcount") ? 300 : n.Contains("patientcapacity") ? 100
                        : n.Contains("jailcapacity") ? 20 : n.Contains("waterintake") ? 1000 : n.Contains("waterstorage") ? 8000 : n.Contains("mailcapacity") ? 100000 : n.Contains("visitplacecount") ? 60 : 0;
                    if (v != 0) f.SetValue(ai, v);
                }
        }

        static ushort Site<T>(string name, string asset, Srv service, Fill fill = null, int workers = 30) where T : BuildingAI
        {
            var id = nextBuilding++;
            Samples.Building<T>(id, name, service, ai => Defaults(ai), asset);
            ref Building b = ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[id];
            Workers(id, ref b, workers);
            b.m_finalImport = 190; b.m_finalExport = 60;      // visitors of last week, for buildings that have them
            fill?.Invoke(ref b);
            return id;
        }

        /// People who work, study or live in a building.
        static void Workers(ushort id, ref Building b, int count, CitizenUnit.Flags kind = CitizenUnit.Flags.Work, int children = 0)
        {
            var cm = Singleton<CitizenManager>.instance;
            b.m_citizenCount = (byte)Math.Min(255, b.m_citizenCount + count);      // mods take a building with a count of nought for an empty one
            for (int i = 0; i < count; i += 5)
            {
                uint unit = nextUnit++;
                ref CitizenUnit u = ref cm.m_units.m_buffer[unit];
                u.m_flags = CitizenUnit.Flags.Created | kind; u.m_building = id; u.m_nextUnit = b.m_citizenUnits; b.m_citizenUnits = unit;
                for (int n = 0; n < 5 && i + n < count; n++)
                {
                    uint person = unit * 5 + (uint)n;
                    ref Citizen c = ref cm.m_citizens.m_buffer[person];
                    c.m_flags = Citizen.Flags.Created; c.Age = (kind & CitizenUnit.Flags.Home) != 0 ? new[] { 120, 110, 10, 30, 200 }[n] : 100; c.m_health = 85; c.m_wellbeing = 85;
                    c.Education1 = n > 0; c.Education2 = n > 1; c.Education3 = n > 3;
                    if ((kind & CitizenUnit.Flags.Student) != 0) c.m_flags |= Citizen.Flags.Student;
                    if ((kind & CitizenUnit.Flags.Home) != 0) c.m_homeBuilding = id; else c.m_workBuilding = id; if ((kind & CitizenUnit.Flags.Home) == 0 && person % 4 != 0) c.CurrentLocation = Citizen.Location.Work;
                    switch (n) { case 0: u.m_citizen0 = person; break; case 1: u.m_citizen1 = person; break; case 2: u.m_citizen2 = person; break; case 3: u.m_citizen3 = person; break; default: u.m_citizen4 = person; break; }
                }
            }
        }

        /// Vehicles of a building that are on the road.
        static ushort Fleet<T>(ushort building, int count, TR reason) where T : VehicleAI
        {
            ref Building b = ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[building];
            for (int i = 0; i < count; i++)
            {
                var id = Make<T>("Van", b.Info.m_class.m_service, Sub.None, VT.Car, building, Samples.House, VF.TransferToTarget, 1, 10, reason);
                Singleton<VehicleManager>.instance.m_vehicles.m_buffer[id].m_nextOwnVehicle = b.m_ownVehicles; b.m_ownVehicles = id;
            }
            return building;
        }

        /// People who are in a building now: patients of a clinic, or people under arrest.
        static void Visitors(ushort building, int count, bool sick)
        {
            ref Building b = ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[building];
            uint first = nextUnit;
            Workers(building, ref b, count, CitizenUnit.Flags.Visit);
            for (uint n = first * 5; n < first * 5 + count; n++)
            {
                ref Citizen c = ref Singleton<CitizenManager>.instance.m_citizens.m_buffer[n];
                c.m_workBuilding = 0; c.m_visitBuilding = building; c.CurrentLocation = Citizen.Location.Visit; c.Sick = sick; c.Arrested = !sick;
            }
            b.m_finalExport = (byte)(count / 2);
        }

        static ushort Clinic() { var id = Site<HospitalAI>("Harbor Clinic", "Medical Clinic", Srv.HealthCare); Visitors(id, 35, true); return Fleet<AmbulanceAI>(id, 3, TR.Sick); }
        static ushort School() { var id = Site<SchoolAI>("Maple Elementary", "Elementary School", Srv.Education); Workers(id, ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[id], 86, CitizenUnit.Flags.Student); Singleton<BuildingManager>.instance.m_buildings.m_buffer[id].m_customBuffer1 = 86; return id; }
        static ushort Uni() { var id = Site<SchoolAI>("City University", "University", Srv.Education); Workers(id, ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[id], 60, CitizenUnit.Flags.Student); Singleton<BuildingManager>.instance.m_buildings.m_buffer[id].Info.m_class.m_level = ItemClass.Level.Level3; return id; }
        static ushort Police() { var id = Site<PoliceStationAI>("Harbor Police", "Police Station", Srv.PoliceDepartment); Visitors(id, 7, false); return Fleet<PoliceCarAI>(id, 4, TR.Crime); }
        static ushort FireHouse() { return Fleet<FireTruckAI>(Site<FireStationAI>("Fire House 7", "Fire House", Srv.FireDepartment), 2, TR.Fire); }
        static ushort Post() { return Site<PostOfficeAI>("Central Post Office", "Post Office 01", Srv.PublicTransport, (ref Building b) => { b.m_customBuffer1 = 40; b.m_customBuffer2 = 30; }); }
        static ushort Disaster() { return Site<DisasterResponseBuildingAI>("Disaster Response Unit", "Disaster Response Unit", Srv.Disaster); }

        static InstanceID Zoned<T>(string name, Srv service, Sub sub, byte level) where T : BuildingAI
        {
            var id = Site<T>(name, name, service, null, sub == Sub.CommercialTourist ? 14 : service == Srv.Commercial ? 10 : service == Srv.Industrial ? 21 : 25);
            ref Building b = ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[id];
            b.Info.m_class.m_subService = sub; b.Info.m_class.m_level = (ItemClass.Level)level; b.m_level = level; b.m_width = 4; b.m_length = 4; b.m_levelUpProgress = 120; b.m_happiness = 85; b.m_health = 85; b.m_education1 = 60; b.m_education2 = 45; b.m_education3 = 20;
            if (service == Srv.Residential) { b.m_citizenUnits = 0; Workers(id, ref b, 40, CitizenUnit.Flags.Home); }
            return B(id);
        }

        static InstanceID Stock(TR resource, int amount)
        {
            ref Building b = ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[Samples.Warehouse];
            b.m_adults = (byte)resource; b.m_seniors = (byte)resource; b.m_customBuffer1 = (ushort)(amount / 100);
            Workers(Samples.Warehouse, ref b, 10);
            if (amount > 0) Fleet<CargoTruckAI>(Samples.Warehouse, 4, resource);
            return B(Samples.Warehouse);
        }

        static InstanceID Store(string name, string asset, TR resource, int amount)
        {
            var id = Site<WarehouseAI>(name, asset, Srv.PlayerIndustry, (ref Building b) =>
            {
                var ai = (WarehouseAI)b.Info.m_buildingAI; ai.m_storageType = resource; ai.m_storageCapacity = 400000; ai.m_truckCount = 12;
                b.m_adults = (byte)resource; b.m_seniors = (byte)resource; b.m_customBuffer1 = (ushort)(amount / 100);
            }, 8);
            return B(Fleet<CargoTruckAI>(id, 4, resource));
        }

        static InstanceID Tourist(Citizen.TouristType type, Citizen.Wealth wealth)
        {
            ref Citizen c = ref Singleton<CitizenManager>.instance.m_citizens.m_buffer[Samples.Tourist];
            c.m_touristType = type; c.WealthLevel = wealth;
            return Person(Samples.Tourist);
        }

        static InstanceID Person(uint id) { return new InstanceID { Citizen = id }; }

        static InstanceID Resident(uint id, int age, int education, ushort work, bool student, byte happy = 90)
        {
            var cm = Singleton<CitizenManager>.instance;
            ref Citizen c = ref cm.m_citizens.m_buffer[id];
            c.m_flags = Citizen.Flags.Created; c.Age = age; c.m_health = happy; c.m_wellbeing = happy; c.m_family = (byte)id; c.WealthLevel = Citizen.Wealth.Medium;
            c.Education1 = education > 0; c.Education2 = education > 1; c.Education3 = education > 2;
            c.m_homeBuilding = Samples.House; c.m_workBuilding = work; c.CurrentLocation = Citizen.Location.Moving;
            if (student) c.m_flags |= Citizen.Flags.Student;
            ushort walker = (ushort)id; c.m_instance = walker;
            Samples.Walker(walker, cm.m_instances.m_buffer[Samples.ResidentWalker].m_infoIndex, id);
            cm.m_instances.m_buffer[walker].m_targetBuilding = work != 0 ? work : Samples.Monument;
            return Person(id);
        }

        static InstanceID Walker<T>(string asset) where T : CitizenAI
        {
            Samples.Walker(300, Samples.Human<T>(asset, Srv.Beautification), 0);
            return new InstanceID { CitizenInstance = 300 };
        }

        static ushort Make<T>(string asset, Srv service, Sub sub, VT type, ushort from, ushort to, VF flags, int load, int capacity, TR reason, ItemClass.Level level = ItemClass.Level.Level1, uint owner = 0) where T : VehicleAI
        {
            var id = nextVehicle++;
            Samples.Vehicle<T>(id, asset, service, owner);
            ref Vehicle v = ref Singleton<VehicleManager>.instance.m_vehicles.m_buffer[id];
            var info = v.Info; info.m_class.m_subService = sub; info.m_class.m_level = level; info.m_vehicleType = type;
            for (Type t = typeof(T); t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (var f in t.GetFields(All | BindingFlags.DeclaredOnly).Where(f => f.FieldType == typeof(int) && f.Name.EndsWith("Capacity"))) f.SetValue(info.m_vehicleAI, capacity);
            v.m_flags |= flags; v.m_sourceBuilding = from; v.m_targetBuilding = to; v.m_transferSize = (ushort)Mathf.Min(load, 65535); v.m_transferType = (byte)reason;
            return id;
        }

        static InstanceID Service<T>(string asset, Srv service, Func<ushort> from, ushort to, VF flags, int load, int capacity, TR reason = TR.None, Sub sub = Sub.None, VT type = VT.Car, ItemClass.Level level = ItemClass.Level.Level1) where T : VehicleAI
        {
            return Service<T>(asset, service, from(), to, flags, load, capacity, reason, sub, type, level);
        }

        static InstanceID Service<T>(string asset, Srv service, ushort from, ushort to, VF flags, int load, int capacity, TR reason = TR.None, Sub sub = Sub.None, VT type = VT.Car, ItemClass.Level level = ItemClass.Level.Level1) where T : VehicleAI
        {
            return new InstanceID { Vehicle = Make<T>(asset, service, sub, type, from, to, flags, load, capacity, reason, level) };
        }

        /// Trains, ships and planes carry trucks, their load is the number of them.
        static InstanceID Cargo<T>(string asset, Sub sub, VT type, ushort from, ushort to, int trucks, int capacity) where T : VehicleAI
        {
            var id = Make<T>(asset, Srv.PublicTransport, sub, type, from, to, VF.TransferToTarget, 0, capacity, TR.Goods);
            var vehicles = Singleton<VehicleManager>.instance.m_vehicles.m_buffer;
            for (int i = 0; i < trucks; i++)
            {
                var truck = nextVehicle++;
                vehicles[truck].m_flags = VF.Created; vehicles[truck].m_infoIndex = vehicles[id].m_infoIndex; vehicles[truck].m_cargoParent = id;
                vehicles[truck].m_nextCargo = vehicles[id].m_firstCargo; vehicles[id].m_firstCargo = truck;
            }
            return new InstanceID { Vehicle = id };
        }

        static InstanceID Ride<T>(string asset, VT type, uint owner) where T : VehicleAI
        {
            return new InstanceID { Vehicle = Make<T>(asset, Srv.Residential, Sub.ResidentialLow, type, Samples.House, owner == Samples.Tourist ? Samples.Hotel : Samples.Office, 0, (int)owner, 5, TR.None, owner: owner) };
        }

        static InstanceID Parked(string asset, uint owner)
        {
            var vm = Singleton<VehicleManager>.instance;
            var car = Make<PassengerCarAI>(asset, Srv.Residential, Sub.ResidentialLow, VT.Car, 0, 0, 0, 0, 5, TR.None);
            ref VehicleParked p = ref vm.m_parkedVehicles.m_buffer[1];
            p.m_flags = (ushort)VehicleParked.Flags.Created; p.m_infoIndex = vm.m_vehicles.m_buffer[car].m_infoIndex; p.m_ownerCitizen = owner;
            vm.m_vehicles.m_buffer[car].m_flags = 0;
            // the owner has arrived
            ref Citizen c = ref Singleton<CitizenManager>.instance.m_citizens.m_buffer[owner];
            c.m_parkedVehicle = 1; c.m_vehicle = 0; c.m_instance = 0; c.CurrentLocation = owner == Samples.Tourist ? Citizen.Location.Visit : Citizen.Location.Work;
            Samples.Name(new InstanceID { ParkedVehicle = 1 }, asset);
            return new InstanceID { ParkedVehicle = 1 };
        }

        static TransportInfo lineInfo;

        static InstanceID Line<T>(string asset, TT transport, VT type, Sub sub, int capacity) where T : VehicleAI
        {
            Transport<T>(asset, transport, type, sub, capacity / 2, capacity);
            return new InstanceID { TransportLine = Samples.Line };
        }

        /// A vehicle of public transport. With a line it drives between that line's stops, without one from a depot or station to a building.
        static InstanceID Transport<T>(string asset, TT transport, VT type, Sub sub, int load, int capacity, bool line = true, VF flags = 0) where T : VehicleAI
        {
            var depot = Site<DepotAI>(transport == TT.Airplane ? "City Airport" : transport == TT.Taxi ? "Taxi Depot" : "Central Station", "Bus Depot", Srv.PublicTransport);
            lineInfo = Samples.Info<TransportInfo>(transport == TT.TouristBus ? "Sightseeing Bus" : transport.ToString(), Srv.PublicTransport);
            lineInfo.m_transportType = transport; lineInfo.m_vehicleType = type; lineInfo.m_class.m_subService = sub; lineInfo.m_maintenanceCostPerVehicle = 100; lineInfo.m_ticketPrice = 200; lineInfo.m_defaultVehicleDistance = 1000f;
            var index = Samples.AddPrefab(lineInfo);
            var vehicles = Singleton<VehicleManager>.instance.m_vehicles.m_buffer;
            ushort first = 0;
            for (int i = line ? 2 : 0; i >= 0; i--)
            {
                var id = Make<T>(asset, Srv.PublicTransport, sub, type, depot, line ? (ushort)(Samples.Stop + (4 + i * 2) % 6) : transport != TT.Taxi && transport != TT.CableCar ? Samples.Stop : Samples.Monument, flags | VF.TransferToTarget, i == 0 ? load : capacity / 3, capacity, TR.None);
                foreach (var f in vehicles[id].Info.m_vehicleAI.GetType().GetFields(All).Where(f => f.FieldType == typeof(TransportInfo))) f.SetValue(vehicles[id].Info.m_vehicleAI, lineInfo);
                if (line) { vehicles[id].m_transportLine = Samples.Line; vehicles[id].m_nextLineVehicle = first; }
                first = id;
            }
            if (line) Samples.TransportLine(index, first);
            return new InstanceID { Vehicle = first };
        }

        static ushort Plant<T>(string name, DistrictPark.ParkType type, Srv service = Srv.PlayerIndustry, int product = 0, string asset = null) where T : BuildingAI
        {
            var id = Site<T>(name, asset ?? name, service);
            var ai = Singleton<BuildingManager>.instance.m_buildings.m_buffer[id].Info.m_buildingAI;
            var f = ai.GetType().GetField("m_industryType", All); if (f != null) f.SetValue(ai, type);
            if (ai is ProcessingFacilityAI plant)
                plant.m_outputResource = type == DistrictPark.ParkType.Farming ? (product == 0 ? TR.Flours : TR.AnimalProducts) : type == DistrictPark.ParkType.Forestry ? (product == 0 ? TR.Paper : TR.PlanedTimber)
                    : type == DistrictPark.ParkType.Ore ? (product == 0 ? TR.Metals : TR.Glass) : (product == 0 ? TR.Petroleum : TR.Plastics);
            if (ai is MainIndustryBuildingAI main) { main.m_workPlaceCount0 = 260; main.m_workPlaceCount1 = 180; main.m_workPlaceCount2 = 80; main.m_workPlaceCount3 = 30; main.m_maintenanceCost = 30000; }
            Singleton<BuildingManager>.instance.AddServiceBuilding(id, service);
            return id;
        }

        static InstanceID Area(string name, DistrictPark.ParkType type)
        {
            Samples.Area(20, name, type);
            Fake.ParkHere = 20;
            if (type == DistrictPark.ParkType.Farming || type == DistrictPark.ParkType.Forestry || type == DistrictPark.ParkType.Ore || type == DistrictPark.ParkType.Oil)
            {
                Singleton<DistrictManager>.instance.m_parks.m_buffer[20].m_mainGate = Plant<MainIndustryBuildingAI>("Main building", type); Plant<WarehouseAI>("Storage", type);
                for (int i = 0; i < 4; i++) { Plant<ExtractingFacilityAI>("Extractor", type); Plant<ProcessingFacilityAI>("Processing plant", type, product: i % 2, asset: "Processing plant " + i % 2); }
            }
            else if (type != DistrictPark.ParkType.Airport) for (int i = 0; i < 4; i++) Plant<ParkBuildingAI>("Kiosk", type, Srv.Beautification);
            return new InstanceID { Park = 20 };
        }
    }
}
