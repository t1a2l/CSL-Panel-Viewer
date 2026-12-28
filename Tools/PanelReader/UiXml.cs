using System.Globalization;
using System.Reflection;
using System.Xml;

namespace PanelReader;

/// <summary>Writes panels as ui.xml: the properties that a mod can set in code, by their public names.</summary>
class UiXml
{
    /// <summary>Stored field of the game's UI classes, and the property that shows it.</summary>
    static readonly Dictionary<string, string> propertyOfField = new()
    {
        ["m_Size"] = "size",
        ["m_Pivot"] = "pivot",
        ["m_ZIndex"] = "zOrder",
        ["m_IsVisible"] = "isVisible",
        ["m_IsEnabled"] = "isEnabled",
        ["m_IsInteractive"] = "isInteractive",
        ["m_Opacity"] = "opacity",
        ["m_Color"] = "color",
        ["m_DisabledColor"] = "disabledColor",
        ["m_ClipChildren"] = "clipChildren",
        ["m_MinSize"] = "minimumSize",
        ["m_MaxSize"] = "maximumSize",
        ["m_AutoLayout"] = "autoLayout",
        ["m_AutoLayoutDirection"] = "autoLayoutDirection",
        ["m_AutoLayoutPadding"] = "autoLayoutPadding",
        ["m_AutoLayoutStart"] = "autoLayoutStart",
        ["m_WrapLayout"] = "wrapLayout",
        ["m_Center"] = "useCenter",
        ["m_AutoFitChildrenHorizontally"] = "autoFitChildrenHorizontally",
        ["m_AutoFitChildrenVertically"] = "autoFitChildrenVertically",
        ["m_BackgroundSprite"] = "backgroundSprite",
        ["m_SpriteName"] = "spriteName",
        ["m_Flip"] = "flip",
        ["m_FillDirection"] = "fillDirection",
        ["m_FillAmount"] = "fillAmount",
        ["m_InvertFill"] = "invertFill",
        ["m_Text"] = "text",
        ["m_LocaleID"] = "localeID",
        ["m_TextScale"] = "textScale",
        ["m_TextColor"] = "textColor",
        ["m_DisabledTextColor"] = "disabledTextColor",
        ["m_Align"] = "textAlignment",
        ["m_VertAlign"] = "verticalAlignment",
        ["m_TextHorizontalAlign"] = "textHorizontalAlignment",
        ["m_TextVerticalAlign"] = "textVerticalAlignment",
        ["m_WordWrap"] = "wordWrap",
        ["m_AutoSize"] = "autoSize",
        ["m_AutoHeight"] = "autoHeight",
        ["m_Padding"] = "padding",
        ["m_TextPadding"] = "textPadding",
        ["m_TextFieldPadding"] = "textFieldPadding",
        ["m_ItemPadding"] = "itemPadding",
        ["m_PressedBgSprite"] = "pressedBgSprite",
        ["m_PressedFgSprite"] = "pressedFgSprite",
        ["m_ProgressColor"] = "progressColor",
        ["m_ProgressSprite"] = "progressSprite",
        ["m_FillMode"] = "fillMode",
        ["m_MinValue"] = "minValue",
        ["m_MaxValue"] = "maxValue",
        ["m_RawValue"] = "value",
        ["m_IsChecked"] = "isChecked",
        ["m_Items"] = "items",
        ["m_SelectedIndex"] = "selectedIndex",
        ["m_Tooltip"] = "tooltip",
        ["m_HoveredColor"] = "hoveredColor",
        ["m_PressedColor"] = "pressedColor",
        ["m_FocusedColor"] = "focusedColor",
        ["m_HoveredTextColor"] = "hoveredTextColor",
        ["m_PressedTextColor"] = "pressedTextColor",
        ["m_FocusedTextColor"] = "focusedTextColor",
        ["m_HorizontalAlign"] = "horizontalAlignment",
        ["m_VerticalAlign"] = "verticalAlignment",
        ["m_ForegroundSpriteMode"] = "foregroundSpriteMode",
        ["m_ScaleFactor"] = "scaleFactor",
        ["m_SpritePadding"] = "spritePadding",
        ["m_StepSize"] = "stepSize",
        ["m_Orientation"] = "orientation"
    };

    /// <summary>Stored links between controls, and the property that sets them.</summary>
    static readonly Dictionary<string, string> linkOfField = new()
    {
        ["m_CheckBoxComponent"] = "checkedBoxObject",
        ["m_Label"] = "label",
        ["m_ThumbObject"] = "thumbObject",
        ["m_TrackObject"] = "trackObject",
        ["m_TriggerButton"] = "triggerButton"
    };

    readonly string atlasId;

    /// <summary>What each control of the current panel is called in the xml, by its id in the file.</summary>
    readonly Dictionary<long, string> controlIds = new();

    public XmlDocument Document { get; } = new();
    public XmlElement Root { get; }

    // for the report at the end
    public int ReadCompletely { get; private set; }
    public int ReadWrongly { get; private set; }
    public HashSet<string> Problems { get; } = new();
    public Dictionary<string, int> AtlasUses { get; } = new();

    /// <param name="atlasId">What the game's main sprite sheet is called in the xml.</param>
    public UiXml(string atlasId)
    {
        this.atlasId = atlasId;
        Root = Document.CreateElement("FactoryUiExport");
        Document.AppendChild(Root);
        Root.SetAttribute("formatVersion", "1");
        Root.SetAttribute("unityVersion", "5.6.7f1");
        Root.SetAttribute("source", "game files");
    }

    public void AddHierarchy(string role, UnityObject panel)
    {
        var hierarchy = Add(Root, "Hierarchy", ("role", role));
        controlIds.Clear();
        NameControls(panel, role);
        WriteNode(panel, hierarchy, role, isRoot: true);
    }

    public static XmlElement Add(XmlElement parent, string name, params (string name, string value)[] attributes)
    {
        var element = parent.OwnerDocument.CreateElement(name);
        parent.AppendChild(element);
        foreach (var attribute in attributes) element.SetAttribute(attribute.name, attribute.value);
        return element;
    }

    void NameControls(UnityObject source, string id)
    {
        var data = GameObjectData.Read(source);
        int control = 0;
        foreach (var component in data.Behaviours())
        {
            if (IsControl(new BehaviourData(component).Type)) controlIds[component.id] = id + ":ui" + control++;
        }

        int child = 0;
        foreach (var childObject in TransformData.Of(data).Children()) NameControls(childObject, id + "/" + child++);
    }

    static bool IsControl(Type type)
    {
        for (; type != null; type = type.BaseType)
        {
            if (type.Name == "UIComponent") return true;
        }
        return false;
    }

    void WriteNode(UnityObject source, XmlElement parent, string id, bool isRoot)
    {
        var data = GameObjectData.Read(source);
        var transform = TransformData.Of(data);
        var node = Add(parent, "Node",
            ("id", id),
            ("name", data.name),
            ("active", data.active.ToString()),
            ("position", ValueText.Of(transform.position)),
            ("rotation", ValueText.Of(transform.rotation)),
            ("scale", ValueText.Of(transform.scale)));

        foreach (var component in data.Behaviours()) WriteComponent(new BehaviourData(component), node, isRoot);

        int child = 0;
        foreach (var childObject in transform.Children()) WriteNode(childObject, node, id + "/" + child++, isRoot: false);
    }

    void WriteComponent(BehaviourData component, XmlElement node, bool isRoot)
    {
        if (component.Type == null)
        {
            Console.WriteLine("  no type for " + component.ClassName);
            return;
        }

        var fields = Read(component);
        if (IsControl(component.Type))
        {
            WriteControl(component, fields, node);
            return;
        }

        Add(node, "OmittedComponent", ("type", component.ClassName));
        if (isRoot) WritePanelColors(fields, node);
    }

    Dictionary<string, object> Read(BehaviourData component)
    {
        var fields = new Dictionary<string, object>();
        string className = component.Type.Name;
        try
        {
            component.ReadFields(fields);
        }
        catch (Exception e)
        {
            Problems.Add(className + " " + e.Message);
        }

        if (component.IsReadCompletely)
        {
            ReadCompletely++;
        }
        else
        {
            ReadWrongly++;
            Problems.Add(className + " " + component.ReadSize);
        }
        return fields;
    }

    /// <summary>The colors in the panel's own script, which mods that copy the panel use too.</summary>
    static void WritePanelColors(Dictionary<string, object> fields, XmlElement node)
    {
        foreach (var (name, value) in fields)
        {
            string type = value switch
            {
                byte[] { Length: 4 } => "UnityEngine.Color32",
                float[] { Length: 4 } => "UnityEngine.Color",
                _ => null
            };
            if (type == null) continue;

            var color = node.OwnerDocument.CreateElement("PanelColor");
            color.SetAttribute("name", name);
            color.SetAttribute("type", type);
            color.InnerText = ValueText.Of(value);
            node.ParentNode.InsertBefore(color, node);
        }
    }

    void WriteControl(BehaviourData component, Dictionary<string, object> fields, XmlElement node)
    {
        var control = Add(node, "UIComponent", ("id", controlIds[component.source.id]), ("type", component.ClassName));
        var atlas = fields.GetValueOrDefault("m_Atlas") is Pointer pointer ? pointer.Target() : null;
        if (atlas != null)
        {
            string name = new BehaviourData(atlas).name;
            AtlasUses[name] = AtlasUses.GetValueOrDefault(name) + 1;
            control.SetAttribute("atlas", name == SpriteSheets.Main ? atlasId : name);
        }
        foreach (var (field, value) in fields) WriteField(component.Type, field, value, control);
    }

    void WriteField(Type type, string field, object value, XmlElement control)
    {
        switch (field)
        {
            case "m_Layout":
                var layout = (Dictionary<string, object>)value;
                AddProperty(control, "anchor", "ColossalFramework.UI.UIAnchorStyle", ValueText.Of(layout["m_AnchorStyle"]));
                return;
            case "m_BackgroundSprites":
                WriteSpriteSet((Dictionary<string, object>)value, "BgSprite", control);
                return;
            case "m_ForegroundSprites":
                WriteSpriteSet((Dictionary<string, object>)value, "FgSprite", control);
                return;
        }

        if (linkOfField.TryGetValue(field, out var link))
        {
            if (value is Pointer pointer && controlIds.TryGetValue(pointer.Id, out var target))
                Add(control, "Reference", ("name", link), ("target", target));
            return;
        }

        if (!propertyOfField.TryGetValue(field, out var name)) return;
        var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        if (property == null) return;

        if (value is List<object> items)
        {
            var list = Add(control, "Property", ("name", name), ("type", "System.String[]"));
            foreach (string item in items) Add(list, "Item").InnerText = item;
        }
        else
        {
            AddProperty(control, name, property.PropertyType.FullName, ValueText.Of(value));
        }
    }

    /// <summary>The sprites of a button for each state of the mouse. A button with several states of its own has a list of them: the first is
    /// written.</summary>
    static void WriteSpriteSet(Dictionary<string, object> sprites, string suffix, XmlElement control)
    {
        if (sprites.TryGetValue("m_SpriteSetStates", out var states))
            sprites = (Dictionary<string, object>)((List<object>)states).FirstOrDefault() ?? new();

        foreach (var (field, value) in sprites)
        {
            if (value is string sprite) AddProperty(control, field.Substring("m_".Length).ToLower() + suffix, "System.String", sprite);
        }
    }

    static void AddProperty(XmlElement control, string name, string type, string text) =>
        Add(control, "Property", ("name", name), ("type", type)).InnerText = text;
}

/// <summary>Values as text, the way the viewer reads them back.</summary>
static class ValueText
{
    public static string Of(object value) => value switch
    {
        float number => Of(number),
        float[] numbers => string.Join(",", numbers.Select(Of)),
        byte[] numbers => string.Join(",", numbers),
        int[] numbers => string.Join(",", numbers),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };

    static string Of(float number) => number.ToString("R", CultureInfo.InvariantCulture);
}
