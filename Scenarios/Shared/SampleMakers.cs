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
    /// <summary>How each kind of thing in the sample city is made. What is in the city stands in Samples.cs.</summary>
    public static partial class Samples
    {
        static Mesh vehicleShape;

        /// <summary>Runs one part of the city. A part that fails is logged, the rest still gets made.</summary>
        internal static void Try(string what, Action make)
        {
            try
            {
                make();
            }
            catch (Exception e)
            {
                Log("no sample " + what + ": " + (e.InnerException ?? e));
            }
        }

        internal static ref Building At(ushort building)
        {
            return ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[building];
        }

        public static void Name(InstanceID id, string name)
        {
            var names = Field(typeof(InstanceManager), "m_names");
            var manager = Singleton<InstanceManager>.instance;
            if (names.GetValue(manager) == null) names.SetValue(manager, Activator.CreateInstance(names.FieldType));
            ((IDictionary)names.GetValue(manager))[id] = name;
        }

        /// <summary>The names that the game's texts have for one kind of text.</summary>
        internal static IEnumerable<string> LocaleKeys(string text)
        {
            var locale = Field(typeof(LocaleManager), "m_Locale").GetValue(LocaleManager.instance);
            var texts = (IDictionary)Field(typeof(Locale), "m_LocalizedStrings").GetValue(locale);
            return texts.Keys.Cast<Locale.Key>().Where(k => k.m_Identifier == text && !string.IsNullOrEmpty(k.m_Key)).Select(k => k.m_Key);
        }

        /// <summary>The first of those names with this part in it, or the other one. Teams and opponents are looked up by it.</summary>
        internal static string LocaleKey(string text, string other, string part = "")
        {
            return LocaleKeys(text).FirstOrDefault(k => k.Contains(part)) ?? other;
        }

        // ---------------------------------------------------------------- assets

        public static T Info<T>(string name, ItemClass.Service service) where T : PrefabInfo
        {
            var info = Dormant<T>();
            info.gameObject.name = name;
            var itemClass = ScriptableObject.CreateInstance<ItemClass>();
            itemClass.m_service = service;
            itemClass.name = name;
            var field = typeof(T).GetField("m_class", All);
            if (field != null) field.SetValue(info, itemClass);
            return info;
        }

        /// <summary>Adds a fake asset to the game's list of assets and returns its number there.</summary>
        public static ushort AddPrefab<T>(T info) where T : PrefabInfo
        {
            EmptyAssets<T>();
            FillEmptyFields(info);
            if (info is VehicleInfo vehicle) GiveShape(vehicle);

            var assets = Assets<T>();
            var asset = Asset(info, info.name);
            assets.Add(asset);
            info.m_prefabDataIndex = assets.m_size - 1;
            info.m_prefabInitialized = true;
            if (info is EventInfo) ((FastList<PrefabCollection<T>.PrefabData>)Field(typeof(PrefabCollection<T>), "m_scenePrefabs").GetValue(null)).Add(asset);

            // the game finds an asset by its name in here
            var byNameField = Field(typeof(PrefabCollection<T>), "m_prefabDict");
            var byName = (Dictionary<string, PrefabCollection<T>.PrefabData>)byNameField.GetValue(null);
            if (byName == null)
            {
                byName = new Dictionary<string, PrefabCollection<T>.PrefabData>();
                byNameField.SetValue(null, byName);
            }
            byName[info.name] = asset;
            return (ushort)info.m_prefabDataIndex;
        }

        /// <summary>What an asset always has in the game: lists, also when they are empty, and its measurements.</summary>
        static void FillEmptyFields(PrefabInfo info)
        {
            foreach (var field in info.GetType().GetFields(All).Where(f => !f.IsStatic && IsEmpty(f.GetValue(info))))
            {
                if (field.FieldType.IsArray) field.SetValue(info, Array.CreateInstance(field.FieldType.GetElementType(), 0));
                else if (field.Name == "m_generatedInfo") field.SetValue(info, ScriptableObject.CreateInstance(field.FieldType));
            }
        }

        /// <summary>A plain box as the vehicle's model. Mods that draw a preview of a vehicle need a model, and an error while the mouse enters a
        /// row stops its clicks too.</summary>
        static void GiveShape(VehicleInfo info)
        {
            if (vehicleShape == null) vehicleShape = MakeVehicleShape();
            if (info.m_mesh == null) info.m_mesh = vehicleShape;
            if (info.m_material == null)
            {
                var shader = Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Sprites/Default");
                info.m_material = new Material(shader) { color = new Color(0.45f, 0.55f, 0.65f) };
            }
            var tyres = info.m_generatedInfo.m_tyres;
            if (tyres != null && tyres.Length > 0) return;
            info.m_generatedInfo.m_tyres = new[]
            {
                new Vector4(-1f, 0.5f, 3f, 0.5f),
                new Vector4(1f, 0.5f, 3f, 0.5f),
                new Vector4(-1f, 0.5f, -3f, 0.5f),
                new Vector4(1f, 0.5f, -3f, 0.5f),
            };
        }

        static Mesh MakeVehicleShape()
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.SetActive(false);
            var shape = UnityEngine.Object.Instantiate(box.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.Destroy(box);
            shape.name = "Sample vehicle";
            shape.vertices = shape.vertices.Select(v => new Vector3(v.x * 2.5f, (v.y + 0.5f) * 3f, v.z * 10f)).ToArray();
            shape.RecalculateBounds();
            return shape;
        }

        // ---------------------------------------------------------------- things in the city

        /// <summary>A building of this kind. The asset is the name of a building of the game, for its texts.</summary>
        public static void Building<T>(ushort id, string name, ItemClass.Service service, Action<T> setup = null, string asset = null) where T : BuildingAI
        {
            Try(name, () =>
            {
                ref Building building = ref AddBuilding<T>(id, asset ?? name, service, out var ai);
                Name(new InstanceID { Building = id }, name);
                var info = ai.m_info;
                info.m_prefabDataIndex = building.m_infoIndex;
                FillEmptyFields(info);
                if (info.m_UnlockMilestone == null)
                {
                    info.m_UnlockMilestone = ScriptableObject.CreateInstance<ManualMilestone>();
                    info.m_UnlockMilestone.name = name;
                }
                var upgrade = ai.GetType().GetField("m_upgradeTarget", All);
                if (upgrade != null && upgrade.GetValue(ai) == null) upgrade.SetValue(ai, info);
                if (ai is PlayerBuildingAI) RaiseUpkeep(ai);

                building.m_position = new Vector3(id * 100f, 0f, 0f);
                building.m_education3 = 100;
                building.m_finalImport = 190;
                building.m_finalExport = 60;
                setup?.Invoke(ai);
            });
        }

        /// <summary>The game's default upkeep of 100 is shown as almost nothing.</summary>
        static void RaiseUpkeep(BuildingAI ai)
        {
            foreach (var field in ai.GetType().GetFields(All).Where(f => f.Name == "m_maintenanceCost" && (int)f.GetValue(ai) == 100)) field.SetValue(ai, 1200);
        }

        /// <summary>A kind of person or animal. Returns its number in the list of assets.</summary>
        public static ushort Human<T>(string name, ItemClass.Service service) where T : CitizenAI
        {
            var info = Info<CitizenInfo>(name, service);
            var ai = info.gameObject.AddComponent<T>();
            ai.m_info = info;
            info.m_citizenAI = ai;
            return AddPrefab(info);
        }

        /// <summary>Someone who walks from the clinic to the museum.</summary>
        public static void Walker(ushort id, ushort info, uint citizen)
        {
            ref CitizenInstance walker = ref Singleton<CitizenManager>.instance.m_instances.m_buffer[id];
            walker.m_flags = CitizenInstance.Flags.Created | CitizenInstance.Flags.Character;
            walker.m_infoIndex = info;
            walker.m_citizen = citizen;
            walker.m_targetBuilding = Monument;
            walker.m_sourceBuilding = Service;
        }

        /// <summary>One step of the simulation for a person, with the changes that mods make to it.
        /// What the person does in the sample city stays the same.</summary>
        internal static void Step(uint citizen)
        {
            var manager = Singleton<CitizenManager>.instance;
            ref Citizen person = ref manager.m_citizens.m_buffer[citizen];
            var before = person;
            var walker = manager.m_instances.m_buffer[before.m_instance];
            try
            {
                person.GetCitizenInfo(citizen).m_citizenAI.SimulationStep(citizen, ref person);
            }
            catch (Exception e)
            {
                Log("the person did not move: " + e);
            }
            person = before;
            manager.m_instances.m_buffer[before.m_instance] = walker;
        }

        /// <summary>A vehicle. One with an owner drives from home to work.</summary>
        public static void Vehicle<T>(ushort id, string name, ItemClass.Service service, uint owner = 0) where T : VehicleAI
        {
            Try(name, () =>
            {
                var info = Info<VehicleInfo>(name, service);
                var ai = info.gameObject.AddComponent<T>();
                ai.m_info = info;
                info.m_vehicleAI = ai;
                ref Vehicle vehicle = ref Singleton<VehicleManager>.instance.m_vehicles.m_buffer[id];
                vehicle.m_infoIndex = AddPrefab(info);
                vehicle.m_flags = global::Vehicle.Flags.Created | global::Vehicle.Flags.Spawned;
                vehicle.m_sourceBuilding = Service;
                vehicle.m_targetBuilding = Monument;
                if (owner != 0) PutDriver(id, ref vehicle, owner);
            });
        }

        /// <summary>The driver is found through the list of people in the car.</summary>
        static void PutDriver(ushort id, ref Vehicle vehicle, uint owner)
        {
            var citizens = Singleton<CitizenManager>.instance;
            ref CitizenUnit unit = ref citizens.m_units.m_buffer[id];
            unit.m_flags = CitizenUnit.Flags.Created | CitizenUnit.Flags.Vehicle;
            unit.m_citizen0 = owner;
            unit.m_vehicle = id;
            citizens.m_citizens.m_buffer[owner].m_vehicle = id;
            vehicle.m_citizenUnits = id;
            vehicle.m_transferSize = (ushort)owner;
            vehicle.m_targetBuilding = Office;
            vehicle.m_sourceBuilding = House;
        }

        static void Investment<T>(byte id, string name) where T : InvestmentAI
        {
            Try(name, () =>
            {
                var info = Info<InvestmentInfo>(name, ItemClass.Service.Monument);
                var ai = info.gameObject.AddComponent<T>();
                info.m_investmentAI = ai;
                info.m_name = name;
                var field = ai.GetType().GetField("m_info", All);
                if (field != null) field.SetValue(ai, info);

                ref Investment investment = ref Singleton<EconomyManager>.instance.m_investments.m_buffer[id];
                investment.m_infoIndex = AddPrefab(info);
                investment.m_baseValue = 100f;
                investment.m_playerOwnedShareCount = 5;
                investment.m_playerSpentMoney = 40000;
                investment.m_flags = (global::Investment.Flags)1;
                investment.m_values = new global::Investment.Queue<float>(20);
                for (int week = 0; week < 20; week++) investment.m_values.Add(100f + 10f * Mathf.Sin(week));
            });
        }

        // ---------------------------------------------------------------- events

        /// <summary>A kind of event. It is not in the list of assets yet.</summary>
        internal static EventInfo EventKind<T>(string name, EventManager.EventType type, out T ai) where T : EventAI
        {
            var info = Info<EventInfo>(name, ItemClass.Service.Monument);
            var made = info.gameObject.AddComponent<T>();
            made.m_info = info;
            info.m_eventAI = made;
            info.m_type = type;
            foreach (var field in made.GetType().GetFields(All).Where(f => f.FieldType.IsArray && f.GetValue(made) == null))
                field.SetValue(made, Array.CreateInstance(field.FieldType.GetElementType(), 0));
            ai = made;
            return info;
        }

        /// <summary>An event that is being prepared in this building.</summary>
        internal static void Event<T>(string name, ushort building, EventManager.EventType type) where T : EventAI
        {
            Try(name, () =>
            {
                var info = EventKind<T>(name, type, out var ai);
                ai.m_eventDuration = 48f;
                ai.m_securityBudget = 50000;
                var events = Singleton<EventManager>.instance.m_events;
                At(building).m_eventIndex = (ushort)events.m_size;
                events.Add(new EventData
                {
                    m_flags = EventData.Flags.Created | EventData.Flags.Preparing,
                    m_infoIndex = AddPrefab(info),
                    m_building = building,
                    m_ticketPrice = 1000,
                    m_securityBudget = 20000,
                    m_createdFrame = 200000,
                    m_startFrame = 400000,
                    m_expireFrame = 500000,
                    m_color = new Color32(60, 120, 220, 255),
                });
            });
        }

        /// <summary>A band that can be booked for the festival.</summary>
        static void Band(string name)
        {
            Try(name, () =>
            {
                var info = EventKind<ConcertAI>(name, EventManager.EventType.Concert, out var ai);
                info.m_group = (EventManager.EventGroup)(-1);
                ai.m_eventDuration = 48f;
                ai.m_securityBudget = 50000;
                AddPrefab(info);
            });
        }

        /// <summary>Earlier matches, concerts and launches of a building, some won and some lost.</summary>
        static void PastEvents(ushort building)
        {
            var events = Singleton<EventManager>.instance.m_events;
            if (At(building).Info.m_buildingAI is PlayerBuildingAI ai)
            {
                var kind = events.m_buffer[At(building).m_eventIndex].Info;
                ai.m_supportEvents = kind.m_type;
                ai.m_supportGroups = (EventManager.EventGroup)(-1);
                kind.m_group = (EventManager.EventGroup)(-1);
            }
            ushort last = At(building).m_eventIndex;
            for (int i = 0; i < 6; i++)
            {
                bool lost = i == 1 || i == 4;
                var past = events.m_buffer[last];
                past.m_flags = EventData.Flags.Created | EventData.Flags.Completed | EventData.Flags.Expired;
                past.m_flags |= lost ? EventData.Flags.Failure : EventData.Flags.Success;
                past.m_startFrame -= 30000;
                past.m_createdFrame -= 30000;
                past.m_expireFrame -= 30000;
                past.m_ticketMoney = past.m_totalTicket = (ulong)(1850000 + i * 130000);
                past.m_rewardMoney = past.m_totalReward = lost ? 0ul : 1000000ul;
                past.m_customSeed = (ulong)(i * 7919 + 3);
                past.m_successCount = 4;
                past.m_failureCount = 2;
                var id = (ushort)events.m_size;
                events.m_buffer[last].m_nextBuildingEvent = id;
                events.Add(past);
                last = id;
            }
        }
    }
}
