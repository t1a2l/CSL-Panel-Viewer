using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Globalization;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>The game's managers with their real (empty) lists, and with what loading a city would give them.
    /// Their updates stay off, nothing in the city moves.</summary>
    static class GameManagers
    {
        const uint Frame = 300000;
        const long TicksPerFrame = 1476562500;      // 4096 frames are a week, as in the game

        /// <summary>Managers that start threads or load a city, these stay asleep.</summary>
        static readonly HashSet<string> asleep = new HashSet<string>
        {
            "SimulationManager", "LoadingManager", "ErrorManager", "CODebug", "PopsManager", "AudioManager", "RenderManager", "ToolManager",
        };

        public static void Make(Func<string, UIComponent> load)
        {
            EmptyAssets<BuildingInfo>();
            EmptyAssets<VehicleInfo>();
            EmptyAssets<CitizenInfo>();
            EmptyAssets<NetInfo>();
            EmptyAssets<PropInfo>();
            EmptyAssets<TreeInfo>();
            EmptyAssets<TransportInfo>();
            EmptyAssets<EventInfo>();
            EmptyAssets<DisasterInfo>();

            MakeSimulation();
            Field(typeof(ToolsModifierControl), "m_CameraController").SetValue(null, Dormant<CameraController>());
            var types = GameTypes().Where(t => !t.IsAbstract && IsSingleton(t)).ToArray();
            foreach (var type in types.Where(t => t != typeof(SimulationManager))) MakeManager(type);
            foreach (var type in types) Complete((MonoBehaviour)InstanceOf(type).GetValue(null), load);
            MakeSunAndMoon();
            // The game sets this while it starts. Without it a number field fails on every digit.
            if (LocaleManager.cultureInfo == null) LocaleManager.cultureInfo = new CultureInfo(Locale.Get("MONEY_LOCALE"));
            UnlockMilestones();
            MakeTools();
            SetBudgets();
            MakeBigPanels();
            MakeCamera();
        }

        /// <summary>One of each of the game's tools, on this object.</summary>
        public static ToolBase[] AddTools(GameObject holder)
        {
            return GameTypes().Where(t => !t.IsAbstract && typeof(ToolBase).IsAssignableFrom(t)).Select(t => (ToolBase)holder.AddComponent(t)).ToArray();
        }

        static void MakeSimulation()
        {
            var simulation = Manager<SimulationManager>();
            simulation.m_metaData = new SimulationMetaData
            {
                m_environment = "Temperate",
                m_CityName = "Sample City",
                m_updateMode = SimulationManager.UpdateMode.NewGameFromMap,
            };
            simulation.m_currentFrameIndex = Frame;
            simulation.m_referenceFrameIndex = Frame;
            simulation.m_currentGameTime = new DateTime(2026, 6, 1, 12, 0, 0);
            simulation.m_timePerFrame = new TimeSpan(TicksPerFrame);
            simulation.m_timeOffsetTicks = simulation.m_currentGameTime.Ticks - Frame * TicksPerFrame;
        }

        static void MakeManager(Type type)
        {
            var instance = InstanceOf(type);
            if ((UnityEngine.Object)instance.GetValue(null) != null) return;
            if (asleep.Contains(type.Name))
            {
                typeof(Fake).GetMethod(nameof(Manager)).MakeGenericMethod(type).Invoke(null, null);
                return;
            }
            var manager = (MonoBehaviour)new GameObject(type.Name).AddComponent(type);
            manager.enabled = false;
            instance.SetValue(null, manager);
        }

        static FieldInfo InstanceOf(Type manager)
        {
            return typeof(Singleton<>).MakeGenericType(manager).GetField("sInstance", All);
        }

        static bool IsSingleton(Type type)
        {
            for (type = type.BaseType; type != null; type = type.BaseType)
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Singleton<>)) return true;
            return false;
        }

        /// <summary>Fills in the empty fields of a manager that loading a city would fill.</summary>
        static void Complete(MonoBehaviour manager, Func<string, UIComponent> load)
        {
            if (manager == null) return;
            for (var type = manager.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                foreach (var field in type.GetFields(All | BindingFlags.DeclaredOnly).Where(f => !f.IsStatic && IsEmpty(f.GetValue(manager))))
                    try
                    {
                        var value = ValueFor(field, manager, load);
                        if (value != null) field.SetValue(manager, value);
                    }
                    catch (Exception e)
                    {
                        Log("not completed: " + manager.GetType().Name + "." + field.Name + " " + (e.InnerException ?? e).Message);
                    }
        }

        static object ValueFor(FieldInfo field, MonoBehaviour manager, Func<string, UIComponent> load)
        {
            var type = field.FieldType;
            if (field.Name.EndsWith("Wrapper") && type.GetConstructor(new[] { manager.GetType() }) is ConstructorInfo wrapper)
                return wrapper.Invoke(new object[] { manager });
            if (typeof(GuideTriggerBase).IsAssignableFrom(type) && !type.IsAbstract)      // hints of the advisor
                return Activator.CreateInstance(type);
            if (field.Name != "m_properties" || !typeof(MonoBehaviour).IsAssignableFrom(type)) return null;
            if (type.Name.EndsWith("Controller")) return Asleep(type);
            return type.Name.EndsWith("Properties") ? ReadProperties(type, load) : null;
        }

        /// <summary>The settings as they are in the game, without pictures and assets.</summary>
        static Component ReadProperties(Type type, Func<string, UIComponent> load)
        {
            try
            {
                load("game:properties/" + type.Name);
            }
            catch (FileNotFoundException)
            {
                return Asleep(type);      // not among the exported settings
            }
            var settings = (Component)Resources.FindObjectsOfTypeAll(type).FirstOrDefault();
            if (settings is DistrictProperties)
                Field(typeof(DistrictProperties), "m_parkProperties").SetValue(settings, settings.GetComponent<DistrictParkProperties>());
            return settings;
        }

        static Component Asleep(Type type)
        {
            var holder = new GameObject("Stub " + type.Name);
            holder.SetActive(false);
            return holder.AddComponent(type);
        }

        /// <summary>The sun and the moon, which previews of models borrow as their light.</summary>
        static void MakeSunAndMoon()
        {
            if (DayNightProperties.instance != null) return;
            var sky = Dormant<DayNightProperties>();
            foreach (var name in new[] { "Sun", "Moon" })
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.eulerAngles = new Vector3(50f, 180f, 70f);
                light.enabled = name == "Sun";
                Field(typeof(DayNightProperties), "m_" + name + "Light").SetValue(sky, light.transform);
                Field(typeof(DayNightProperties), "m_" + name + "LightSource").SetValue(sky, light);
                if (name == "Sun") Singleton<RenderManager>.instance.MainLight = light;
            }
            Field(typeof(DayNightProperties), "sInstance").SetValue(null, sky);
        }

        /// <summary>Milestones are not read from the game. Every thing that can be unlocked gets an empty one, which counts as reached.</summary>
        static void UnlockMilestones()
        {
            var unlock = Dormant<UnlockController>();
            foreach (var field in typeof(UnlockController).GetFields(All).Where(f => f.FieldType == typeof(MilestoneInfo[])))
            {
                var milestones = new MilestoneInfo[field.Name == "m_progressionMilestones" ? 13 : 64];
                for (int i = 0; i < milestones.Length; i++)
                {
                    milestones[i] = ScriptableObject.CreateInstance<ManualMilestone>();
                    milestones[i].name = "Milestone" + (i + 1);
                }
                field.SetValue(unlock, milestones);
            }
            Singleton<UnlockManager>.instance.m_properties = unlock;
        }

        static void MakeTools()
        {
            var holder = new GameObject("Tool Controller");
            holder.SetActive(false);
            var controller = holder.AddComponent<ToolController>();
            Field(typeof(ToolController), "m_tools").SetValue(controller, AddTools(holder));
            Field(typeof(ToolsModifierControl), "m_ToolController").SetValue(null, controller);
            Singleton<ToolManager>.instance.m_properties = controller;
        }

        /// <summary>The big panels around the city view. Other panels ask where they are, so there are hidden ones without content.</summary>
        static void MakeBigPanels()
        {
            foreach (var field in typeof(ToolsModifierControl).GetFields(All).Where(f => f.IsStatic && typeof(MonoBehaviour).IsAssignableFrom(f.FieldType)))
            {
                if (field.Name == "m_CameraController" || field.Name == "m_ToolController" || (UnityEngine.Object)field.GetValue(null) != null) continue;
                var holder = new GameObject(field.FieldType.Name);
                holder.SetActive(false);
                var panel = typeof(UIComponent).IsAssignableFrom(field.FieldType) ? null : holder.AddComponent<UIPanel>();
                var type = field.FieldType.IsAbstract ? GameTypes().First(t => t.Name == "Game" + field.FieldType.Name) : field.FieldType;
                var control = holder.AddComponent(type);
                field.SetValue(null, control);
                if (control is UICustomControl) Field(typeof(UICustomControl), "m_Component").SetValue(control, panel);
            }
        }

        /// <summary>A camera that draws nothing, for panels that follow a place in the city.</summary>
        static void MakeCamera()
        {
            if (Camera.main != null) return;
            var eye = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            eye.cullingMask = 0;
            eye.clearFlags = CameraClearFlags.Nothing;
            eye.depth = -100f;
            eye.transform.position = new Vector3(0f, 500f, -500f);
            eye.transform.LookAt(Vector3.zero);
        }
    }
}
