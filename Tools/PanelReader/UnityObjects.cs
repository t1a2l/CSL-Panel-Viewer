namespace PanelReader;

/// <summary>The stored data of a GameObject.</summary>
class GameObjectData
{
    public string name;
    public bool active;
    readonly List<Pointer> components = new();

    public static GameObjectData Read(UnityObject source)
    {
        var reader = source.Reader();
        var data = new GameObjectData();
        for (int left = reader.Int(); left > 0; left--) data.components.Add(reader.Pointer());
        reader.UInt();      // layer
        data.name = reader.Text();
        reader.UShort();    // tag
        data.active = reader.Byte() != 0;
        return data;
    }

    public IEnumerable<UnityObject> Components() => components.Select(c => c.Target()).Where(c => c != null);
    public IEnumerable<UnityObject> Behaviours() => Components().Where(c => c.unityClass == UnityClass.MonoBehaviour);
}

/// <summary>The stored data of a Transform or RectTransform.</summary>
class TransformData
{
    public float[] position, rotation, scale;
    public Pointer parent;
    readonly List<Pointer> children = new();

    public static TransformData Of(GameObjectData owner)
    {
        var source = owner.Components().First(c => c.unityClass is UnityClass.Transform or UnityClass.RectTransform);
        var reader = source.Reader();
        reader.Pointer();       // its GameObject
        var data = new TransformData { rotation = reader.Floats(4), position = reader.Floats(3), scale = reader.Floats(3) };
        for (int left = reader.Int(); left > 0; left--) data.children.Add(reader.Pointer());
        data.parent = reader.Pointer();
        return data;
    }

    /// <summary>The GameObjects of the children.</summary>
    public IEnumerable<UnityObject> Children() => children.Select(c => GameObjectOf(c.Target()));

    /// <summary>The GameObject that a component is on.</summary>
    public static UnityObject GameObjectOf(UnityObject component) => component.Reader().Pointer().Target();
}

/// <summary>A component with a script, or an asset with one. The fields of the script follow after what all of them have.</summary>
class BehaviourData
{
    public readonly UnityObject source;
    public readonly bool enabled;
    public readonly string name;
    readonly Pointer gameObject, script;
    readonly ObjectReader reader;
    (Type type, string className)? found;

    public BehaviourData(UnityObject source)
    {
        this.source = source;
        reader = source.Reader();
        gameObject = reader.Pointer();
        enabled = reader.Bool();
        script = reader.Pointer();
        name = reader.Text();
    }

    public UnityObject GameObject => gameObject.Target();

    /// <summary>The class in the game's DLLs, or null when they do not have it.</summary>
    public Type Type => Script().type;

    public string ClassName => Script().className;

    /// <summary>True when the fields that were read are exactly as long as the stored data.</summary>
    public bool IsReadCompletely => reader.Position == source.start + source.size;

    public string ReadSize => reader.Position - source.start + "/" + source.size;

    /// <summary>The fields by name. Can be called once.</summary>
    public Dictionary<string, object> Fields()
    {
        var fields = new Dictionary<string, object>();
        ReadFields(fields);
        return fields;
    }

    /// <summary>Like <see cref="Fields"/>, for callers that want what was read before an error too.</summary>
    public void ReadFields(Dictionary<string, object> fields) => reader.Fields(Type, fields);

    public static IEnumerable<BehaviourData> AllIn(string file) =>
        GameFiles.Open(file).Objects(UnityClass.MonoBehaviour).Select(o => new BehaviourData(o));

    (Type type, string className) Script() => found ??= ReadScript(script.Target());

    static (Type, string) ReadScript(UnityObject source)
    {
        if (source == null) return (null, null);
        var reader = source.Reader();
        reader.Text();          // name
        reader.Int();           // execution order
        reader.Bytes(16);       // hash of its properties
        string className = reader.Text();
        string nameSpace = reader.Text();
        var fullName = nameSpace == "" ? className : nameSpace + "." + className;
        return (GameFiles.FindType(fullName), fullName);
    }
}
