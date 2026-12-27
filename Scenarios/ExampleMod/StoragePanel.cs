using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace ExampleMod
{
    /// <summary>Shows how full a warehouse is. It reads a real building, so the tool needs a fake one: see Scenarios/Example/Scenario.cs.</summary>
    public class StoragePanel : UIPanel
    {
        private UILabel m_title;
        private UILabel m_text;
        private UIProgressBar m_bar;

        public ushort BuildingId { get; set; }

        public override void Start()
        {
            base.Start();
            size = new Vector2(360f, 150f);
            backgroundSprite = "MenuPanel2";

            m_title = AddUIComponent<UILabel>();
            m_title.relativePosition = new Vector3(20f, 12f);

            m_bar = AddUIComponent<UIProgressBar>();
            m_bar.backgroundSprite = "LevelBarBackground";
            m_bar.progressSprite = "LevelBarForeground";
            m_bar.progressColor = new Color32(90, 170, 60, 255);
            m_bar.size = new Vector2(320f, 22f);
            m_bar.relativePosition = new Vector3(20f, 65f);

            m_text = AddUIComponent<UILabel>();
            m_text.textScale = 0.9f;
            m_text.relativePosition = new Vector3(20f, 105f);
        }

        public override void Update()
        {
            base.Update();
            if (BuildingId == 0)
            {
                return;
            }
            ref Building building = ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[BuildingId];
            if (building.Info.m_buildingAI is not WarehouseAI warehouse)
            {
                return;
            }
            int stored = building.m_customBuffer1 * 100;
            m_title.text = Singleton<BuildingManager>.instance.GetBuildingName(BuildingId, InstanceID.Empty);
            m_bar.value = (float)stored / warehouse.m_storageCapacity;
            m_text.text = stored / 1000 + " of " + warehouse.m_storageCapacity / 1000 + " tons, " + warehouse.m_truckCount + " trucks";
        }
    }
}
