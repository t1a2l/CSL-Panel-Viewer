using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColossalFramework;
using UnityEngine;
using static CSLScenario.Fake;
using VF = Vehicle.Flags;
using Srv = ItemClass.Service;
using Sub = ItemClass.SubService;
using VT = VehicleInfo.VehicleType;
using TT = TransportInfo.TransportType;
using TR = TransferManager.TransferReason;

namespace CSLScenario
{
    /// <summary>The methods that the lines in Variants.cs call. Each one adds something to the sample city and returns what the panel has to open
    /// on.</summary>
    public static partial class Variants
    {
        const byte AreaId = 20;
        const ushort WalkerId = 300;
        const ushort ParkedId = 1;

        // the next free numbers, above those of the samples
        static ushort nextBuilding = 40;
        static ushort nextVehicle = 100;
        static uint nextUnit = 1000;

        static TransportInfo lineInfo;

        delegate void Fill(ref Building building);

        // ---------------------------------------------------------------- buildings

        static InstanceID B(ushort id)
        {
            return new InstanceID { Building = id };
        }

        static ushort Site<T>(string name, string asset, Srv service, Fill fill = null, int workers = 30) where T : BuildingAI
        {
            var id = nextBuilding++;
            Samples.Building<T>(id, name, service, ai => Defaults(ai), asset);
            ref Building building = ref Samples.At(id);
            Workers(id, ref building, workers);
            building.m_finalImport = 190;      // visitors of last week, for buildings that have them
            building.m_finalExport = 60;
            fill?.Invoke(ref building);
            return id;
        }

        /// <summary>Gives every number of an AI that has none yet an ordinary value, so that nothing shows as zero.</summary>
        static void Defaults(PrefabAI ai)
        {
            for (var type = ai.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                foreach (var field in type.GetFields(All | BindingFlags.DeclaredOnly).Where(f => !f.IsStatic && f.FieldType == typeof(int)))
                {
                    if ((int)field.GetValue(ai) != 0 && field.Name != "m_maintenanceCost") continue;
                    int value = DefaultFor(field.Name.ToLowerInvariant());
                    if (value != 0) field.SetValue(ai, value);
                }
        }

        static readonly KeyValuePair<string, int>[] defaults =
        {
            // the first one whose text is in the name of the field counts
            Default("workplacecount3", 4),
            Default("workplacecount", 12),
            Default("maintenancecost", 1200),
            Default("electricityconsumption", 20),
            Default("waterconsumption", 20),
            Default("sewageaccumulation", 20),
            Default("garbageaccumulation", 20),
            Default("truckcount", 10),
            Default("carcount", 10),
            Default("hearsecount", 10),
            Default("ambulancecount", 10),
            Default("vehiclecount", 10),
            Default("vancount", 10),
            Default("helicoptercount", 10),
            Default("electricityproduction", 2500),
            Default("garbagecapacity", 800000),
            Default("gravecount", 3000),
            Default("studentcount", 300),
            Default("patientcapacity", 100),
            Default("jailcapacity", 20),
            Default("waterintake", 1000),
            Default("waterstorage", 8000),
            Default("mailcapacity", 100000),
            Default("visitplacecount", 60),
        };

        static KeyValuePair<string, int> Default(string part, int value)
        {
            return new KeyValuePair<string, int>(part, value);
        }

        static int DefaultFor(string field)
        {
            return field == "m_constructioncost" ? 40000 : defaults.FirstOrDefault(d => field.Contains(d.Key)).Value;
        }

        /// <summary>People who work, study or live in a building.</summary>
        static void Workers(ushort id, ref Building building, int count, CitizenUnit.Flags kind = CitizenUnit.Flags.Work)
        {
            building.m_citizenCount = (byte)Math.Min(255, building.m_citizenCount + count);      // mods take a building with a count of nought for an empty one
            for (int i = 0; i < count; i += 5)
            {
                // the game keeps them in groups of up to five
                uint number = nextUnit++;
                ref CitizenUnit unit = ref Singleton<CitizenManager>.instance.m_units.m_buffer[number];
                unit.m_flags = CitizenUnit.Flags.Created | kind;
                unit.m_building = id;
                unit.m_nextUnit = building.m_citizenUnits;
                building.m_citizenUnits = number;
                for (int place = 0; place < 5 && i + place < count; place++)
                {
                    uint person = number * 5 + (uint)place;
                    MakeOccupant(person, place, id, kind);
                    PutInUnit(ref unit, place, person);
                }
            }
        }

        static void MakeOccupant(uint id, int place, ushort building, CitizenUnit.Flags kind)
        {
            bool livesHere = (kind & CitizenUnit.Flags.Home) != 0;
            var ages = new[] { 120, 110, 10, 30, 200 };
            ref Citizen citizen = ref Singleton<CitizenManager>.instance.m_citizens.m_buffer[id];
            citizen.m_flags = Citizen.Flags.Created;
            citizen.Age = livesHere ? ages[place] : 100;
            citizen.m_health = 85;
            citizen.m_wellbeing = 85;
            citizen.Education1 = place > 0;
            citizen.Education2 = place > 1;
            citizen.Education3 = place > 3;
            if ((kind & CitizenUnit.Flags.Student) != 0) citizen.m_flags |= Citizen.Flags.Student;
            if (livesHere)
            {
                citizen.m_homeBuilding = building;
                return;
            }
            citizen.m_workBuilding = building;
            if (id % 4 != 0) citizen.CurrentLocation = Citizen.Location.Work;
        }

        static void PutInUnit(ref CitizenUnit unit, int place, uint citizen)
        {
            switch (place)
            {
                case 0:
                    unit.m_citizen0 = citizen;
                    break;
                case 1:
                    unit.m_citizen1 = citizen;
                    break;
                case 2:
                    unit.m_citizen2 = citizen;
                    break;
                case 3:
                    unit.m_citizen3 = citizen;
                    break;
                default:
                    unit.m_citizen4 = citizen;
                    break;
            }
        }

        /// <summary>People who are in a building now: patients of a clinic, or people under arrest.</summary>
        static void Visitors(ushort id, int count, bool sick)
        {
            ref Building building = ref Samples.At(id);
            uint first = nextUnit * 5;
            Workers(id, ref building, count, CitizenUnit.Flags.Visit);
            for (uint person = first; person < first + count; person++)
            {
                ref Citizen citizen = ref Singleton<CitizenManager>.instance.m_citizens.m_buffer[person];
                citizen.m_workBuilding = 0;
                citizen.m_visitBuilding = id;
                citizen.CurrentLocation = Citizen.Location.Visit;
                citizen.Sick = sick;
                citizen.Arrested = !sick;
            }
            building.m_finalExport = (byte)(count / 2);
        }

        /// <summary>Vehicles of a building that are on the road. Returns the building.</summary>
        static ushort Fleet<T>(ushort id, int count, TR reason) where T : VehicleAI
        {
            ref Building building = ref Samples.At(id);
            for (int i = 0; i < count; i++)
            {
                var vehicle = Make<T>("Van", building.Info.m_class.m_service, Sub.None, VT.Car, id, Samples.House, VF.TransferToTarget, 1, 10, reason);
                Singleton<VehicleManager>.instance.m_vehicles.m_buffer[vehicle].m_nextOwnVehicle = building.m_ownVehicles;
                building.m_ownVehicles = vehicle;
            }
            return id;
        }

        static ushort Clinic()
        {
            var id = Site<HospitalAI>("Harbor Clinic", "Medical Clinic", Srv.HealthCare);
            Visitors(id, 35, true);
            return Fleet<AmbulanceAI>(id, 3, TR.Sick);
        }

        static ushort School()
        {
            var id = Site<SchoolAI>("Maple Elementary", "Elementary School", Srv.Education);
            Workers(id, ref Samples.At(id), 86, CitizenUnit.Flags.Student);
            Samples.At(id).m_customBuffer1 = 86;
            return id;
        }

        static ushort Uni()
        {
            var id = Site<SchoolAI>("City University", "University", Srv.Education);
            Workers(id, ref Samples.At(id), 60, CitizenUnit.Flags.Student);
            Samples.At(id).Info.m_class.m_level = ItemClass.Level.Level3;
            return id;
        }

        static ushort Police()
        {
            var id = Site<PoliceStationAI>("Harbor Police", "Police Station", Srv.PoliceDepartment);
            Visitors(id, 7, false);
            return Fleet<PoliceCarAI>(id, 4, TR.Crime);
        }

        static ushort FireHouse()
        {
            return Fleet<FireTruckAI>(Site<FireStationAI>("Fire House 7", "Fire House", Srv.FireDepartment), 2, TR.Fire);
        }

        static ushort Post()
        {
            return Site<PostOfficeAI>("Central Post Office", "Post Office 01", Srv.PublicTransport, (ref Building building) =>
            {
                building.m_customBuffer1 = 40;
                building.m_customBuffer2 = 30;
            });
        }

        static ushort Disaster()
        {
            return Site<DisasterResponseBuildingAI>("Disaster Response Unit", "Disaster Response Unit", Srv.Disaster);
        }

        static InstanceID Zoned<T>(string name, Srv service, Sub sub, byte level) where T : BuildingAI
        {
            int workers = sub == Sub.CommercialTourist ? 14 : service == Srv.Commercial ? 10 : service == Srv.Industrial ? 21 : 25;
            var id = Site<T>(name, name, service, null, workers);
            ref Building building = ref Samples.At(id);
            building.Info.m_class.m_subService = sub;
            building.Info.m_class.m_level = (ItemClass.Level)level;
            building.m_level = level;
            building.m_width = 4;
            building.m_length = 4;
            building.m_levelUpProgress = 120;
            building.m_happiness = 85;
            building.m_health = 85;
            building.m_education1 = 60;
            building.m_education2 = 45;
            building.m_education3 = 20;
            if (service == Srv.Residential)
            {
                building.m_citizenUnits = 0;
                Workers(id, ref building, 40, CitizenUnit.Flags.Home);
            }
            return B(id);
        }

        /// <summary>The sample warehouse with this in it.</summary>
        static InstanceID Stock(TR resource, int amount)
        {
            ref Building warehouse = ref Samples.At(Samples.Warehouse);
            SetStock(ref warehouse, resource, amount);
            Workers(Samples.Warehouse, ref warehouse, 10);
            if (amount > 0) Fleet<CargoTruckAI>(Samples.Warehouse, 4, resource);
            return B(Samples.Warehouse);
        }

        /// <summary>A storage building for one material.</summary>
        static InstanceID Store(string name, string asset, TR resource, int amount)
        {
            var id = Site<WarehouseAI>(name, asset, Srv.PlayerIndustry, (ref Building building) =>
            {
                var ai = (WarehouseAI)building.Info.m_buildingAI;
                ai.m_storageType = resource;
                ai.m_storageCapacity = 400000;
                ai.m_truckCount = 12;
                SetStock(ref building, resource, amount);
            }, 8);
            return B(Fleet<CargoTruckAI>(id, 4, resource));
        }

        /// <summary>The game keeps the kind of goods in these two fields.</summary>
        static void SetStock(ref Building warehouse, TR resource, int amount)
        {
            warehouse.m_adults = (byte)resource;
            warehouse.m_seniors = (byte)resource;
            warehouse.m_customBuffer1 = (ushort)(amount / 100);
        }

        // ---------------------------------------------------------------- people

        static InstanceID Person(uint id)
        {
            return new InstanceID { Citizen = id };
        }

        static InstanceID Tourist(Citizen.TouristType type, Citizen.Wealth wealth)
        {
            ref Citizen tourist = ref Singleton<CitizenManager>.instance.m_citizens.m_buffer[Samples.Tourist];
            tourist.m_touristType = type;
            tourist.WealthLevel = wealth;
            return Person(Samples.Tourist);
        }

        static InstanceID Resident(uint id, int age, int education, ushort work, bool student, byte happy = 90)
        {
            var manager = Singleton<CitizenManager>.instance;
            var walker = (ushort)id;
            ref Citizen resident = ref manager.m_citizens.m_buffer[id];
            resident.m_flags = Citizen.Flags.Created;
            resident.Age = age;
            resident.m_health = happy;
            resident.m_wellbeing = happy;
            resident.m_family = (byte)id;
            resident.WealthLevel = Citizen.Wealth.Medium;
            resident.Education1 = education > 0;
            resident.Education2 = education > 1;
            resident.Education3 = education > 2;
            resident.m_homeBuilding = Samples.House;
            resident.m_workBuilding = work;
            resident.CurrentLocation = Citizen.Location.Moving;
            if (student) resident.m_flags |= Citizen.Flags.Student;
            resident.m_instance = walker;
            Samples.Walker(walker, manager.m_instances.m_buffer[Samples.ResidentWalker].m_infoIndex, id);
            manager.m_instances.m_buffer[walker].m_targetBuilding = work != 0 ? work : Samples.Monument;
            return Person(id);
        }

        static InstanceID Walker<T>(string asset) where T : CitizenAI
        {
            Samples.Walker(WalkerId, Samples.Human<T>(asset, Srv.Beautification), 0);
            return new InstanceID { CitizenInstance = WalkerId };
        }

        // ---------------------------------------------------------------- vehicles

        static ushort Make<T>(string asset, Srv service, Sub sub, VT type, ushort from, ushort to, VF flags, int load, int capacity, TR reason,
            ItemClass.Level level = ItemClass.Level.Level1, uint owner = 0) where T : VehicleAI
        {
            var id = nextVehicle++;
            Samples.Vehicle<T>(id, asset, service, owner);
            ref Vehicle vehicle = ref Singleton<VehicleManager>.instance.m_vehicles.m_buffer[id];
            var info = vehicle.Info;
            info.m_class.m_subService = sub;
            info.m_class.m_level = level;
            info.m_vehicleType = type;
            for (var ai = typeof(T); ai != typeof(MonoBehaviour); ai = ai.BaseType)
                foreach (var field in ai.GetFields(All | BindingFlags.DeclaredOnly).Where(f => f.FieldType == typeof(int) && f.Name.EndsWith("Capacity")))
                    field.SetValue(info.m_vehicleAI, capacity);
            vehicle.m_flags |= flags;
            vehicle.m_sourceBuilding = from;
            vehicle.m_targetBuilding = to;
            vehicle.m_transferSize = (ushort)Mathf.Min(load, 65535);
            vehicle.m_transferType = (byte)reason;
            return id;
        }

        static InstanceID Service<T>(string asset, Srv service, Func<ushort> from, ushort to, VF flags, int load, int capacity, TR reason = TR.None,
            Sub sub = Sub.None, VT type = VT.Car, ItemClass.Level level = ItemClass.Level.Level1) where T : VehicleAI
        {
            return Service<T>(asset, service, from(), to, flags, load, capacity, reason, sub, type, level);
        }

        static InstanceID Service<T>(string asset, Srv service, ushort from, ushort to, VF flags, int load, int capacity, TR reason = TR.None,
            Sub sub = Sub.None, VT type = VT.Car, ItemClass.Level level = ItemClass.Level.Level1) where T : VehicleAI
        {
            return new InstanceID { Vehicle = Make<T>(asset, service, sub, type, from, to, flags, load, capacity, reason, level) };
        }

        /// <summary>Trains, ships and planes carry trucks, their load is the number of them.</summary>
        static InstanceID Cargo<T>(string asset, Sub sub, VT type, ushort from, ushort to, int trucks, int capacity) where T : VehicleAI
        {
            var id = Make<T>(asset, Srv.PublicTransport, sub, type, from, to, VF.TransferToTarget, 0, capacity, TR.Goods);
            var vehicles = Singleton<VehicleManager>.instance.m_vehicles.m_buffer;
            for (int i = 0; i < trucks; i++)
            {
                var truck = nextVehicle++;
                vehicles[truck].m_flags = VF.Created;
                vehicles[truck].m_infoIndex = vehicles[id].m_infoIndex;
                vehicles[truck].m_cargoParent = id;
                vehicles[truck].m_nextCargo = vehicles[id].m_firstCargo;
                vehicles[id].m_firstCargo = truck;
            }
            return new InstanceID { Vehicle = id };
        }

        /// <summary>The own vehicle of a resident or tourist, on its way.</summary>
        static InstanceID Ride<T>(string asset, VT type, uint owner) where T : VehicleAI
        {
            var to = owner == Samples.Tourist ? Samples.Hotel : Samples.Office;
            var vehicle = Make<T>(asset, Srv.Residential, Sub.ResidentialLow, type, Samples.House, to, 0, (int)owner, 5, TR.None, owner: owner);
            return new InstanceID { Vehicle = vehicle };
        }

        /// <summary>A parked car whose owner has arrived.</summary>
        static InstanceID Parked(string asset, uint owner)
        {
            var manager = Singleton<VehicleManager>.instance;
            var car = Make<PassengerCarAI>(asset, Srv.Residential, Sub.ResidentialLow, VT.Car, 0, 0, 0, 0, 5, TR.None);
            manager.m_vehicles.m_buffer[car].m_flags = 0;
            ref VehicleParked parked = ref manager.m_parkedVehicles.m_buffer[ParkedId];
            parked.m_flags = (ushort)VehicleParked.Flags.Created;
            parked.m_infoIndex = manager.m_vehicles.m_buffer[car].m_infoIndex;
            parked.m_ownerCitizen = owner;

            ref Citizen citizen = ref Singleton<CitizenManager>.instance.m_citizens.m_buffer[owner];
            citizen.m_parkedVehicle = ParkedId;
            citizen.m_vehicle = 0;
            citizen.m_instance = 0;
            citizen.CurrentLocation = owner == Samples.Tourist ? Citizen.Location.Visit : Citizen.Location.Work;
            var id = new InstanceID { ParkedVehicle = ParkedId };
            Samples.Name(id, asset);
            return id;
        }

        // ---------------------------------------------------------------- public transport

        /// <summary>The sample line, with vehicles of this kind.</summary>
        static InstanceID Line<T>(string asset, TT transport, VT type, Sub sub, int capacity) where T : VehicleAI
        {
            Transport<T>(asset, transport, type, sub, capacity / 2, capacity);
            return new InstanceID { TransportLine = Samples.Line };
        }

        /// <summary>A vehicle of public transport. With a line it drives between that line's stops, without one from a depot or station to a
        /// building.</summary>
        static InstanceID Transport<T>(string asset, TT transport, VT type, Sub sub, int load, int capacity, bool line = true, VF flags = 0) where T : VehicleAI
        {
            var depotName = transport == TT.Airplane ? "City Airport" : transport == TT.Taxi ? "Taxi Depot" : "Central Station";
            var depot = Site<DepotAI>(depotName, "Bus Depot", Srv.PublicTransport);
            lineInfo = MakeLineInfo(transport, type, sub);
            var index = Samples.AddPrefab(lineInfo);
            flags |= VF.TransferToTarget;
            if (!line)
            {
                var to = transport == TT.Taxi || transport == TT.CableCar ? Samples.Monument : Samples.Stop;
                return new InstanceID { Vehicle = MakeTransport<T>(asset, sub, type, depot, to, flags, load, capacity) };
            }

            var vehicles = Singleton<VehicleManager>.instance.m_vehicles.m_buffer;
            ushort first = 0;
            for (int i = 2; i >= 0; i--)
            {
                var stop = (ushort)(Samples.Stop + (4 + i * 2) % 6);
                var id = MakeTransport<T>(asset, sub, type, depot, stop, flags, i == 0 ? load : capacity / 3, capacity);
                vehicles[id].m_transportLine = Samples.Line;
                vehicles[id].m_nextLineVehicle = first;
                first = id;
            }
            SampleRoads.MakeLine(index, first);
            return new InstanceID { Vehicle = first };
        }

        static TransportInfo MakeLineInfo(TT transport, VT type, Sub sub)
        {
            var info = Samples.Info<TransportInfo>(transport == TT.TouristBus ? "Sightseeing Bus" : transport.ToString(), Srv.PublicTransport);
            info.m_transportType = transport;
            info.m_vehicleType = type;
            info.m_class.m_subService = sub;
            info.m_maintenanceCostPerVehicle = 100;
            info.m_ticketPrice = 200;
            info.m_defaultVehicleDistance = 1000f;
            return info;
        }

        static ushort MakeTransport<T>(string asset, Sub sub, VT type, ushort from, ushort to, VF flags, int load, int capacity) where T : VehicleAI
        {
            var id = Make<T>(asset, Srv.PublicTransport, sub, type, from, to, flags, load, capacity, TR.None);
            var ai = Singleton<VehicleManager>.instance.m_vehicles.m_buffer[id].Info.m_vehicleAI;
            foreach (var field in ai.GetType().GetFields(All).Where(f => f.FieldType == typeof(TransportInfo))) field.SetValue(ai, lineInfo);
            return id;
        }

        // ---------------------------------------------------------------- areas

        static ushort Plant<T>(string name, DistrictPark.ParkType type, Srv service = Srv.PlayerIndustry, int product = 0, string asset = null)
            where T : BuildingAI
        {
            var id = Site<T>(name, asset ?? name, service);
            var ai = Samples.At(id).Info.m_buildingAI;
            var field = ai.GetType().GetField("m_industryType", All);
            if (field != null) field.SetValue(ai, type);
            if (ai is ProcessingFacilityAI plant) plant.m_outputResource = product == 0 ? FirstProduct(type) : SecondProduct(type);
            if (ai is MainIndustryBuildingAI main)
            {
                main.m_workPlaceCount0 = 260;
                main.m_workPlaceCount1 = 180;
                main.m_workPlaceCount2 = 80;
                main.m_workPlaceCount3 = 30;
                main.m_maintenanceCost = 30000;
            }
            Singleton<BuildingManager>.instance.AddServiceBuilding(id, service);
            return id;
        }

        static TR FirstProduct(DistrictPark.ParkType type)
        {
            switch (type)
            {
                case DistrictPark.ParkType.Farming: return TR.Flours;
                case DistrictPark.ParkType.Forestry: return TR.Paper;
                case DistrictPark.ParkType.Ore: return TR.Metals;
                default: return TR.Petroleum;
            }
        }

        static TR SecondProduct(DistrictPark.ParkType type)
        {
            switch (type)
            {
                case DistrictPark.ParkType.Farming: return TR.AnimalProducts;
                case DistrictPark.ParkType.Forestry: return TR.PlanedTimber;
                case DistrictPark.ParkType.Ore: return TR.Glass;
                default: return TR.Plastics;
            }
        }

        /// <summary>A park, industry or campus with a few buildings in it.</summary>
        static InstanceID Area(string name, DistrictPark.ParkType type)
        {
            SampleAreas.Make(AreaId, name, type);
            GamePatches.ParkHere = AreaId;
            switch (type)
            {
                case DistrictPark.ParkType.Farming:
                case DistrictPark.ParkType.Forestry:
                case DistrictPark.ParkType.Ore:
                case DistrictPark.ParkType.Oil:
                    var main = Plant<MainIndustryBuildingAI>("Main building", type);
                    Singleton<DistrictManager>.instance.m_parks.m_buffer[AreaId].m_mainGate = main;
                    Plant<WarehouseAI>("Storage", type);
                    for (int i = 0; i < 4; i++)
                    {
                        Plant<ExtractingFacilityAI>("Extractor", type);
                        Plant<ProcessingFacilityAI>("Processing plant", type, product: i % 2, asset: "Processing plant " + i % 2);
                    }
                    break;
                case DistrictPark.ParkType.Airport:
                    break;
                default:
                    for (int i = 0; i < 4; i++) Plant<ParkBuildingAI>("Kiosk", type, Srv.Beautification);
                    break;
            }
            return new InstanceID { Park = AreaId };
        }
    }
}
