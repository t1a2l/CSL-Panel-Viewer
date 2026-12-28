using System;
using ColossalFramework;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>A small city with one of everything that the game's info panels can show.
    /// Change the names and numbers in here to see other things in the panels.</summary>
    public static partial class Samples
    {
        // Buildings
        public const ushort House = 1, Service = 2, Warehouse = 3, Factory = 4, Shelter = 5, Monument = 6, Stadium = 7;
        public const ushort Hotel = 8, StockExchange = 9, Office = 10, Festival = 11;
        public const ushort MediaTower = 12, SportsArena = 13, Gate = 14, Airline = 15, CargoPoint = 2000, GarbagePoint = 2001, RaceStart = 2002;
        // Citizens, and the people and animals that walk around
        public const uint Resident = 100, Tourist = 101;
        public const ushort ResidentWalker = 1, TouristWalker = 2, Animal = 3, ServicePerson = 4, Racer = 5;
        // Vehicles
        public const ushort Car = 1, TouristCar = 2, ServiceCar = 3, Bus = 4, RaceCar = 5, Meteor = 6;
        // Areas
        public const byte District = 1;
        public const byte Park = 1, Industry = 2, Campus = 3, Airport = 4, PedestrianZone = 5;
        // Roads and lines
        public const ushort Line = 1, Road = 1, Stop = 10;
        /// <summary>A junction of four roads with traffic lights: node Junction, and road ends and segments Junction + 1 to + 4.</summary>
        public const ushort Junction = 200;

        /// <summary>On the ground of the sample city, as tools ask for the height of the ground.</summary>
        public static Vector3 JunctionPosition
        {
            get
            {
                try
                {
                    return new Vector3(0f, Singleton<TerrainManager>.instance.SampleDetailHeightSmooth(Vector3.zero), 0f);
                }
                catch (Exception)
                {
                    return Vector3.zero;      // there is no ground yet
                }
            }
        }

        /// <summary>Makes everything in the list above. Later parts use the earlier ones, so the order matters.</summary>
        public static void Everything()
        {
            MakeBuildings();
            MakeInvestments();
            MakeEvents();
            Try("people", MakePeople);
            MakeVehicles();
            Try("district", MakeDistricts);
            MakeAreas();
            SampleRaces.Make();
            SampleRoads.Make();
        }

        static void MakeBuildings()
        {
            Building<ResidentialBuildingAI>(House, "Sunset Apartments", ItemClass.Service.Residential);
            Building<HospitalAI>(Service, "Harbor Clinic", ItemClass.Service.HealthCare, ai =>
            {
                ai.m_workPlaceCount0 = 10;
                ai.m_workPlaceCount1 = 20;
                ai.m_workPlaceCount2 = 10;
                ai.m_workPlaceCount3 = 5;
                ai.m_ambulanceCount = 8;
                ai.m_patientCapacity = 100;
                ai.m_maintenanceCost = 1200;
            }, "Medical Clinic");
            Building<WarehouseAI>(Warehouse, "Harbor Warehouse", ItemClass.Service.PlayerIndustry, ai =>
            {
                ai.m_storageType = TransferManager.TransferReason.None;
                ai.m_storageCapacity = 400000;
                ai.m_truckCount = 12;
                ai.m_maintenanceCost = 1200;
                ai.m_workPlaceCount0 = 10;
            }, "Medium Warehouse 01");
            Building<UniqueFactoryAI>(Factory, "Toy Factory", ItemClass.Service.PlayerIndustry, ai =>
            {
                ai.m_maintenanceCost = 1200;
                ai.m_workPlaceCount0 = 40;
                ai.m_outputVehicleCount = 10;
                ai.m_outputRate = 1000;
                ai.m_outputResource = TransferManager.TransferReason.LuxuryProducts;
                ai.m_inputResource1 = TransferManager.TransferReason.Plastics;
                ai.m_inputResource2 = TransferManager.TransferReason.Paper;
                ai.m_inputRate1 = 500;
                ai.m_inputRate2 = 500;
            }, "Toy Factory 01");
            Building<ShelterAI>(Shelter, "City Shelter", ItemClass.Service.Disaster, ai =>
            {
                ai.m_capacity = 1000;
                ai.m_evacuationBusCount = 10;
                ai.m_goodsStockpileAmount = ai.m_waterStockpileAmount = ai.m_electricityStockpileAmount = 10000;
                ref Building b = ref At(Shelter);
                b.m_customBuffer1 = 8200;
                b.m_waterBuffer = 7400;
                b.m_electricityBuffer = 9100;
                b.m_finalExport = 100;
                b.m_flags |= global::Building.Flags.Downgrading;      // nobody was called in yet
            }, "Large Emergency Shelter");
            Building<MonumentAI>(Monument, "City Museum", ItemClass.Service.Monument, null, "Modern Art Museum");
            Building<MonumentAI>(Stadium, "Stadium", ItemClass.Service.Monument, null, "Football Stadium");
            Building<HotelAI>(Hotel, "Grand Hotel", ItemClass.Service.Hotel, ai =>
            {
                ai.m_rooms = 120;
                ai.m_minRoomCost = 50;
                ai.m_maxRoomCost = 400;
                ai.m_sightseeingAttractiveness = 18;
                ai.m_shoppingAttractiveness = 21;
                ai.m_businessAttractiveness = 12;
                ai.m_natureAttractiveness = 7;
                ref Building b = ref At(Hotel);
                b.m_roomMax = 120;
                b.m_roomUsed = 86;
                b.m_roomCost = b.m_roomCostTarget = 180;
                b.m_customBuffer1 = 78;
            }, "Luxury Hotel");
            Building<StockExchangeAI>(StockExchange, "Stock Exchange", ItemClass.Service.Monument, ai =>
            {
                ai.m_level = StockExchangeAI.Level.Level2;
                ai.m_taxBonus = 10;
                ai.m_earnForUpgrade = 25000000;
                ai.m_upgradePrice = 6000000;
                Field(typeof(StockExchangeAI), "m_buildingID").SetValue(null, StockExchange);
            }, "Stock Exchange Level 1");
            Building<OfficeBuildingAI>(Office, "Harbor Offices", ItemClass.Service.Office);
            Building<FestivalAreaAI>(Festival, "Festival Area", ItemClass.Service.Monument, null, "Festival Area 1");
            Building<MonumentAI>(MediaTower, "Media Tower", ItemClass.Service.Monument, null, "ChirpX Launch Control Center");
            Building<VarsitySportsArenaAI>(SportsArena, "Varsity Arena", ItemClass.Service.VarsitySports, null, "Basketball Arena 01");
            Building<ParkGateAI>(Gate, "Main Gate", ItemClass.Service.Beautification, null, "Park Main Gate");
        }

        static void MakeInvestments()
        {
            var name = LocaleKey("INVESTMENT_NAME", "Health care sector");
            Investment<HealthCareSectorAI>(0, name);
            Investment<HealthCareSectorAI>(1, name);
        }

        static void MakeEvents()
        {
            Band("Harbor Lights");
            Band("Sunset Drive");
            Event<SportMatchAI>(LocaleKey("SPORT_TEAM_NAME", "Football match"), Stadium, EventManager.EventType.Football);
            Event<ConcertAI>("Lily Carver", Festival, EventManager.EventType.Concert);
            Event<RocketLaunchAI>("Rocket launch", MediaTower, EventManager.EventType.RocketLaunch);
            Event<VarsitySportsMatchAI>("Varsity match", SportsArena, EventManager.EventType.VarsitySportsMatch);
            foreach (var building in new[] { Stadium, Festival, MediaTower, SportsArena }) Try("past events", () => PastEvents(building));
            Try("money of the investments", () =>
            {
                SetMoney("m_moneyEarnedFromInvestments", 14600000);
                SetMoney("m_finalMonthlyEarned", 1250000);
            });
        }

        static void SetMoney(string field, int amount)
        {
            var money = Field(typeof(EconomyManager), field);
            money.SetValue(Singleton<EconomyManager>.instance, Convert.ChangeType(amount, money.FieldType));
        }

        static void MakePeople()
        {
            MakeCitizen(Resident, ResidentWalker);
            MakeCitizen(Tourist, TouristWalker);
            var citizens = Singleton<CitizenManager>.instance.m_citizens.m_buffer;
            ref Citizen resident = ref citizens[Resident];
            resident.Education1 = true;
            resident.Education2 = true;
            resident.m_homeBuilding = House;
            resident.m_workBuilding = Office;
            citizens[Tourist].m_flags |= Citizen.Flags.Tourist;
            citizens[Tourist].m_hotelBuilding = Hotel;

            Walker(ResidentWalker, Human<ResidentAI>("Sample resident", ItemClass.Service.Residential), Resident);
            Walker(TouristWalker, Human<TouristAI>("Sample tourist", ItemClass.Service.Tourism), Tourist);
            Walker(Animal, Human<PetAI>("Dog", ItemClass.Service.Residential), 0);
            Walker(ServicePerson, Human<ServicePersonAI>("Park Worker", ItemClass.Service.Beautification), 0);
        }

        static void MakeCitizen(uint id, ushort walker)
        {
            ref Citizen citizen = ref Singleton<CitizenManager>.instance.m_citizens.m_buffer[id];
            citizen.m_flags = Citizen.Flags.Created;
            citizen.Age = 120;
            citizen.m_health = 90;
            citizen.m_wellbeing = 90;
            citizen.m_family = 7;
            citizen.WealthLevel = Citizen.Wealth.Medium;
            citizen.CurrentLocation = Citizen.Location.Moving;
            citizen.m_visitBuilding = Monument;
            citizen.m_instance = walker;
        }

        static void MakeVehicles()
        {
            Vehicle<PassengerCarAI>(Car, "Sedan", ItemClass.Service.Residential, Resident);
            Vehicle<PassengerCarAI>(TouristCar, "SUV", ItemClass.Service.Residential, Tourist);
            Vehicle<AmbulanceAI>(ServiceCar, "Ambulance", ItemClass.Service.HealthCare);
            Vehicle<BusAI>(Bus, "Bus", ItemClass.Service.PublicTransport);
            Vehicle<MeteorAI>(Meteor, "Meteor", ItemClass.Service.Disaster);
            ref Vehicle meteor = ref Singleton<VehicleManager>.instance.m_vehicles.m_buffer[Meteor];
            var speed = new Vector3(120f, -240f, 90f);
            meteor.m_frame0.m_velocity = meteor.m_frame1.m_velocity = meteor.m_frame2.m_velocity = meteor.m_frame3.m_velocity = speed;
        }

        static void MakeDistricts()
        {
            var districts = Singleton<DistrictManager>.instance.m_districts.m_buffer;
            districts[0].m_flags = global::District.Flags.Created;      // the whole city
            SampleDistricts.Fill(ref districts[0], 45000);
            districts[District].m_flags = global::District.Flags.Created | global::District.Flags.CustomName;
            SampleDistricts.Fill(ref districts[District], 12500);
            Name(new InstanceID { District = District }, "Sunset District");
        }

        static void MakeAreas()
        {
            SampleAreas.Make(Park, "Sunset Park", DistrictPark.ParkType.AmusementPark);
            SampleAreas.Make(Industry, "Harbor Farms", DistrictPark.ParkType.Farming);
            SampleAreas.Make(Campus, "City University", DistrictPark.ParkType.University);
            SampleAreas.Make(Airport, "City Airport", DistrictPark.ParkType.Airport);
            Building<AirlineHeadquartersAI>(Airline, "Sunset Air", ItemClass.Service.Monument, null, "Airline HQ");
            Try("airline", () => Field(typeof(AirlineHeadquartersAI), "m_buildingID").SetValue(null, Airline));
            Building<ServicePointAI>(CargoPoint, "Old Town Cargo", ItemClass.Service.ServicePoint, ai =>
            {
                ai.m_deliveryCategories = DistrictPark.DeliveryCategories.Cargo;
                ai.m_cargoTrafficLimit = 120;
                At(CargoPoint).m_cargoTrafficRate = 76 * 256;
            }, "Large Cargo Service Point");
            Building<ServicePointAI>(GarbagePoint, "Old Town Garbage", ItemClass.Service.ServicePoint, ai =>
            {
                ai.m_deliveryCategories = DistrictPark.DeliveryCategories.Garbage;
                ai.m_garbageTrafficLimit = 60;
                At(GarbagePoint).m_garbageTrafficRate = 22 * 256;
            }, "Large Garbage Service Point");
            SampleAreas.Make(PedestrianZone, "Old Town", DistrictPark.ParkType.PedestrianZone);
            Try("service points", () =>
            {
                ref DistrictPark zone = ref Singleton<DistrictManager>.instance.m_parks.m_buffer[PedestrianZone];
                zone.m_finalServicePointList = new ushort[] { CargoPoint, GarbagePoint, 0, 0, 0, 0, 0, 0 };
            });
        }

        /// <summary>The city counts as loaded from here on, many panels wait for that.</summary>
        public static void Loaded()
        {
            Singleton<LoadingManager>.instance.m_loadingComplete = true;
            foreach (var animation in Resources.FindObjectsOfTypeAll<LoadingAnimation>()) animation.enabled = false;
        }

        /// <summary>What each of the game's info panels is opened on.</summary>
        public static InstanceID For(string panel)
        {
            switch (panel)
            {
                case "ZonedBuildingWorldInfoPanel": return new InstanceID { Building = House };
                case "WarehouseWorldInfoPanel": return new InstanceID { Building = Warehouse };
                case "UniqueFactoryWorldInfoPanel": return new InstanceID { Building = Factory };
                case "ShelterWorldInfoPanel": return new InstanceID { Building = Shelter };
                case "FootballPanel": return new InstanceID { Building = Stadium };
                case "FestivalPanel": return new InstanceID { Building = Festival };
                case "ChirpXPanel": return new InstanceID { Building = MediaTower };
                case "VarsitySportsArenaPanel": return new InstanceID { Building = SportsArena };
                case "HotelWorldInfoPanel": return new InstanceID { Building = Hotel };
                case "StockExchangeWorldInfoPanel": return new InstanceID { Building = StockExchange };
                case "CitizenWorldInfoPanel": return new InstanceID { Citizen = Resident };
                case "TouristWorldInfoPanel": return new InstanceID { Citizen = Tourist };
                case "AnimalWorldInfoPanel": return new InstanceID { CitizenInstance = Animal };
                case "ServicePersonWorldInfoPanel": return new InstanceID { CitizenInstance = ServicePerson };
                case "RacePersonWorldInfoPanel": return new InstanceID { CitizenInstance = Racer };
                case "CitizenVehicleWorldInfoPanel": return new InstanceID { Vehicle = Car };
                case "TouristVehicleWorldInfoPanel": return new InstanceID { Vehicle = TouristCar };
                case "CityServiceVehicleWorldInfoPanel": return new InstanceID { Vehicle = ServiceCar };
                case "PublicTransportVehicleWorldInfoPanel": return new InstanceID { Vehicle = Bus };
                case "RaceVehicleWorldInfoPanel": return new InstanceID { Vehicle = RaceCar };
                case "PublicTransportWorldInfoPanel": return new InstanceID { TransportLine = Line };
                case "RoadWorldInfoPanel": return new InstanceID { NetSegment = Road };
                case "DistrictWorldInfoPanel": return new InstanceID { District = District };
                case "ParkWorldInfoPanel": return new InstanceID { Park = Park };
                case "IndustryWorldInfoPanel": return new InstanceID { Park = Industry };
                case "CampusWorldInfoPanel": return new InstanceID { Park = Campus };
                case "AirportWorldInfoPanel": return new InstanceID { Park = Airport };
                case "PedestrianZoneWorldInfoPanel": return new InstanceID { Park = PedestrianZone };
                case "MeteorWorldInfoPanel": return new InstanceID { Vehicle = Meteor };
                case "RaceEventWorldInfoPanel": return new InstanceID { Building = RaceStart };
                default: return new InstanceID { Building = Service };
            }
        }
    }
}
