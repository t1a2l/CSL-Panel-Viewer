using System.Reflection;
using System.Text;

namespace PanelReader;

/// <summary>
/// Reads the values of an object one after the other. The files do not say which fields an object has, so for a script
/// they are taken from its class, by the rules that Unity has for what it stores.
/// </summary>
class ObjectReader
{
    const int LongestList = 1 << 20;        // more than this means that something was read wrongly
    const int DeepestObject = 7;            // Unity stores nested classes only so deep

    static readonly HashSet<string> storedUnityTypes = new()
    {
        "Vector2", "Vector3", "Vector4", "Quaternion", "Color", "Color32", "Rect", "RectOffset", "LayerMask", "AnimationCurve",
        "Gradient", "Bounds", "Matrix4x4", "GUIStyle"
    };

    readonly byte[] bytes;
    readonly uint origin;
    readonly UnityFile file;

    /// <summary>The next byte, counted from where the objects of the file start.</summary>
    public uint Position { get; private set; }

    public ObjectReader(byte[] bytes, uint origin, uint position, UnityFile file = null)
    {
        this.bytes = bytes;
        this.origin = origin;
        this.file = file;
        Position = position;
    }

    public byte[] Bytes(int count)
    {
        var part = new byte[count];
        Array.Copy(bytes, origin + Position, part, 0, count);
        Position += (uint)count;
        return part;
    }

    public byte Byte() => Bytes(1)[0];
    public ushort UShort() => BitConverter.ToUInt16(Bytes(2));
    public int Int() => BitConverter.ToInt32(Bytes(4));
    public uint UInt() => BitConverter.ToUInt32(Bytes(4));
    public long Long() => BitConverter.ToInt64(Bytes(8));

    public float[] Floats(int count)
    {
        var values = new float[count];
        for (int i = 0; i < count; i++) values[i] = BitConverter.ToSingle(Bytes(4));
        return values;
    }

    public void Align() => Position = (Position + 3) & ~3u;

    public bool Bool()
    {
        bool value = Byte() != 0;
        Align();
        return value;
    }

    public string Text()
    {
        int length = Int();
        if (length < 0 || length > LongestList) throw new Exception("string length " + length);
        var text = Encoding.UTF8.GetString(Bytes(length));
        Align();
        return text;
    }

    public string ZeroEndedText()
    {
        var text = new StringBuilder();
        for (byte next = Byte(); next != 0; next = Byte()) text.Append((char)next);
        return text.ToString();
    }

    public Pointer Pointer() => new(file, Int(), Long());

    /// <summary>
    /// Adds the stored fields of a class to the dictionary, those of its base classes first. Values are numbers, strings, float[],
    /// byte[] and int[] for Unity's own types, <see cref="PanelReader.Pointer"/>, List&lt;object&gt;, and another dictionary for a class.
    /// </summary>
    public void Fields(Type type, Dictionary<string, object> values, int depth = 0)
    {
        bool isEnd = type == null
            || type.FullName is "System.Object" or "UnityEngine.MonoBehaviour" or "UnityEngine.ScriptableObject" or "UnityEngine.Object";
        if (isEnd) return;

        Fields(type.BaseType, values, depth);
        const BindingFlags own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (var field in type.GetFields(own).OrderBy(f => f.MetadataToken))
        {
            if (IsStored(field) && IsStored(field.FieldType, depth)) values[field.Name] = Value(field.FieldType, depth);
        }
    }

    static bool IsStored(FieldInfo field)
    {
        if (field.IsInitOnly || field.IsNotSerialized) return false;
        return field.IsPublic || field.CustomAttributes.Any(a => a.AttributeType.Name == "SerializeField");
    }

    static bool IsStored(Type type, int depth)
    {
        if (type.IsEnum) return Enum.GetUnderlyingType(type) != typeof(long) && Enum.GetUnderlyingType(type) != typeof(ulong);
        if (type.IsPrimitive || type == typeof(string)) return type != typeof(IntPtr);
        if (IsUnityObject(type)) return true;
        if (type.Namespace == "UnityEngine" && storedUnityTypes.Contains(type.Name)) return true;

        var item = ItemType(type);
        if (item != null) return ItemType(item) == null && IsStored(item, depth);       // no lists of lists

        if (type.IsGenericType || type.IsAbstract || type.IsInterface) return false;
        if (type.Namespace?.StartsWith("System") == true || typeof(Delegate).IsAssignableFrom(type)) return false;
        return (type.Attributes & TypeAttributes.Serializable) != 0 && depth < DeepestObject;
    }

    static bool IsUnityObject(Type type)
    {
        for (; type != null; type = type.BaseType)
        {
            if (type.FullName == "UnityEngine.Object") return true;
        }
        return false;
    }

    /// <summary>What an array or list holds, or null for any other type.</summary>
    static Type ItemType(Type type)
    {
        if (type.IsArray && type.GetArrayRank() == 1) return type.GetElementType();
        bool isList = type.IsGenericType && type.GetGenericTypeDefinition().FullName == "System.Collections.Generic.List`1";
        return isList ? type.GetGenericArguments()[0] : null;
    }

    object Value(Type type, int depth, bool inList = false)
    {
        if (type.IsEnum) return Enum.ToObject(type, Value(Enum.GetUnderlyingType(type), depth, inList));

        // A small value fills four bytes, except in a list, where they are packed.
        object Small(object value)
        {
            if (!inList) Align();
            return value;
        }

        switch (type.FullName)
        {
            case "System.Boolean": return Small(Byte() != 0);
            case "System.Byte": return Small(Byte());
            case "System.SByte": return Small((sbyte)Byte());
            case "System.Int16": return Small((short)UShort());
            case "System.UInt16": return Small(UShort());
            case "System.Char": return Small((char)UShort());
            case "System.Int32": return Int();
            case "System.UInt32": return UInt();
            case "System.Int64": return Long();
            case "System.UInt64": return (ulong)Long();
            case "System.Single": return Floats(1)[0];
            case "System.Double": return BitConverter.ToDouble(Bytes(8));
            case "System.String": return Text();
            case "UnityEngine.Vector2": return Floats(2);
            case "UnityEngine.Vector3": return Floats(3);
            case "UnityEngine.Vector4": return Floats(4);
            case "UnityEngine.Quaternion": return Floats(4);
            case "UnityEngine.Color": return Floats(4);
            case "UnityEngine.Rect": return Floats(4);
            case "UnityEngine.Bounds": return Floats(6);
            case "UnityEngine.Matrix4x4": return Floats(16);
            case "UnityEngine.Color32": return Bytes(4);
            case "UnityEngine.LayerMask": return Int();
            case "UnityEngine.RectOffset": return new[] { Int(), Int(), Int(), Int() };
            case "UnityEngine.AnimationCurve": return SkipCurve();
            case "UnityEngine.Gradient":
            case "UnityEngine.GUIStyle":
                throw new Exception("not supported: " + type.Name);
        }

        if (IsUnityObject(type)) return Pointer();
        var item = ItemType(type);
        if (item != null) return List(item, depth);

        var fields = new Dictionary<string, object>();
        Fields(type, fields, depth + 1);
        return fields;
    }

    object SkipCurve()
    {
        for (int keys = Int(); keys > 0; keys--) Floats(4);
        Int();      // before the first key
        Int();      // after the last key
        Int();      // rotation order
        return null;
    }

    List<object> List(Type item, int depth)
    {
        int count = Int();
        if (count < 0 || count > LongestList) throw new Exception("array length " + count);
        var values = new List<object>();
        for (int i = 0; i < count; i++) values.Add(Value(item, depth, inList: true));
        Align();
        return values;
    }
}
