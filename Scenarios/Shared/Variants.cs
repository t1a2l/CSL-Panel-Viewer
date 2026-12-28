using System;
using System.Collections.Generic;
using System.Linq;
using ColossalFramework;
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
    /// Add a line and save to get another one. The program reads these lines as text, so each one has to stay on a line of its own.
    /// The first line of a panel is what the panel opens on by itself. The methods they call are in VariantMakers.cs.</summary>
    public static partial class Variants
    {
        static readonly List<Variant> all = new List<Variant>();

        sealed class Variant
        {
            public string Panel;
            public string Title;
            public Func<InstanceID> Make;
        }

        /// <summary>Makes a variant and returns what the panel has to open on. Without a title it is the panel's first one.</summary>
        public static InstanceID Make(string panel, string title)
        {
            var variant = all.FirstOrDefault(v => v.Panel == panel && (string.IsNullOrEmpty(title) || v.Title == title));
            return variant == null ? Samples.For(panel) : variant.Make();
        }

        static void V(string panel, string title, Func<InstanceID> make)
        {
            all.Add(new Variant { Panel = panel, Title = title, Make = make });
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
    }
}
