#if CSL_PRESENT
using System;
using System.Reflection;
using System.Runtime.Serialization;
using ColossalFramework;
using ICities;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>The objects that the game hands to a mod's extensions.</summary>
    public static class GameForMods
    {
        /// <summary>The loading object, which knows the load mode through the tool manager. Null when it cannot be made.</summary>
        public static ILoading Loading()
        {
            try
            {
                MakeToolController();
                object manager = Manager("LoadingManager");
                FieldInfo wrapper = Members.Field(manager.GetType(), "m_LoadingWrapper");
                if (wrapper == null)
                {
                    HarnessLog.Add("The game's LoadingManager has no m_LoadingWrapper: mods get no loading object.");
                    return null;
                }
                if (wrapper.GetValue(manager) == null) wrapper.SetValue(manager, MakeLoadingWrapper(wrapper.FieldType, manager));
                return wrapper.GetValue(manager) as ILoading;
            }
            catch (Exception e)
            {
                HarnessLog.Add("No loading object for the mod: " + e);
                return null;
            }
        }

        /// <summary>What a mod reads its part of the save from. There is nothing saved here.</summary>
        public static ISerializableData SavedData()
        {
            try
            {
                object manager = Manager("SimulationManager");
                FieldInfo wrapper = Members.Field(manager.GetType(), "m_SerializableDataWrapper");
                return wrapper == null ? null : wrapper.GetValue(manager) as ISerializableData;
            }
            catch (Exception e)
            {
                HarnessLog.Add("No saved data for the mod: " + e);
                return null;
            }
        }

        private static Type GameType(string name)
        {
            return GameAssemblies.Resolve("Assembly-CSharp").GetType(name);
        }

        private static object Manager(string name)
        {
            Type singleton = typeof(Singleton<>).MakeGenericType(GameType(name));
            return singleton.GetProperty("instance").GetValue(null, null);
        }

        private static void MakeToolController()
        {
            object tools = Manager("ToolManager");
            FieldInfo controller = tools.GetType().GetField("m_properties");
            if (controller.GetValue(tools) != null) return;
            GameObject standIn = new GameObject("Tool Controller (stand-in)");
            standIn.SetActive(false);
            controller.SetValue(tools, standIn.AddComponent(GameType("ToolController")));
        }

        /// <summary>
        /// The loading manager sleeps here, so it did not make its wrapper. Without it many mods take it that no city is loaded, and switch
        /// their patches off again. Its constructor would create the mods' extensions a second time, so that is not run.
        /// </summary>
        private static object MakeLoadingWrapper(Type type, object manager)
        {
            object wrapper = FormatterServices.GetUninitializedObject(type);
            foreach (FieldInfo field in type.GetFields(Members.OfObject))
            {
                object value = null;
                if (field.FieldType.IsInstanceOfType(manager)) value = manager;
                else if (field.FieldType.IsGenericType) value = Activator.CreateInstance(field.FieldType);
                field.SetValue(wrapper, value);
            }
            return wrapper;
        }
    }
}
#endif
