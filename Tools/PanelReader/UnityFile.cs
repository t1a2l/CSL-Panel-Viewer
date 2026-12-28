namespace PanelReader;

/// <summary>Unity's numbers for the kinds of objects that are read here.</summary>
static class UnityClass
{
    public const int GameObject = 1, Transform = 4, MonoBehaviour = 114, Font = 128, RectTransform = 224;
}

/// <summary>One of Unity's serialized files (.assets or level): a list of objects, without a description of their fields.</summary>
class UnityFile
{
    const int FormatVersion = 17;
    const int MetadataStart = 20;

    readonly Dictionary<long, UnityObject> objects = new();
    readonly List<string> otherFiles = new();

    public byte[] Bytes { get; }

    /// <summary>Where the objects start. Their positions count from here.</summary>
    public uint DataOffset { get; }

    public UnityFile(string path)
    {
        Bytes = File.ReadAllBytes(path);
        bool littleEndian = Bytes[16] == 0;
        if (BigEndian(8) != FormatVersion || !littleEndian) throw new Exception("unexpected file format in " + path);
        DataOffset = BigEndian(12);

        var reader = new ObjectReader(Bytes, 0, MetadataStart);
        reader.ZeroEndedText();     // Unity version
        reader.Int();               // platform
        bool hasTypeTrees = reader.Byte() != 0;
        if (hasTypeTrees) throw new Exception("has type trees");
        ReadObjects(reader, ReadTypes(reader));
        SkipScripts(reader);
        ReadOtherFiles(reader);
    }

    public IEnumerable<UnityObject> Objects(int unityClass) => objects.Values.Where(o => o.unityClass == unityClass);

    public UnityObject Object(long id) => objects.GetValueOrDefault(id);

    /// <summary>The file that a pointer means: 0 is this one, the others are listed at the end of the header.</summary>
    public UnityFile Other(int number) => number == 0 ? this : GameFiles.Open(otherFiles[number - 1]);

    uint BigEndian(int at) => (uint)(Bytes[at] << 24 | Bytes[at + 1] << 16 | Bytes[at + 2] << 8 | Bytes[at + 3]);

    static List<int> ReadTypes(ObjectReader reader)
    {
        var types = new List<int>();
        for (int left = reader.Int(); left > 0; left--)
        {
            int unityClass = reader.Int();
            reader.Byte();          // is stripped
            reader.UShort();        // script number
            if (unityClass == UnityClass.MonoBehaviour) reader.Bytes(16);     // script hash
            reader.Bytes(16);       // type hash
            types.Add(unityClass);
        }
        return types;
    }

    void ReadObjects(ObjectReader reader, List<int> types)
    {
        for (int left = reader.Int(); left > 0; left--)
        {
            reader.Align();
            long id = reader.Long();
            uint start = reader.UInt();
            uint size = reader.UInt();
            int type = reader.Int();
            objects[id] = new UnityObject { file = this, id = id, unityClass = types[type], start = start, size = size };
        }
    }

    static void SkipScripts(ObjectReader reader)
    {
        for (int left = reader.Int(); left > 0; left--)
        {
            reader.Int();
            reader.Align();
            reader.Long();
        }
    }

    void ReadOtherFiles(ObjectReader reader)
    {
        for (int left = reader.Int(); left > 0; left--)
        {
            reader.ZeroEndedText();
            reader.Bytes(16);       // guid
            reader.Int();           // kind
            otherFiles.Add(reader.ZeroEndedText());
        }
    }
}

/// <summary>Where an object is in its file.</summary>
class UnityObject
{
    public UnityFile file;
    public long id;
    public int unityClass;
    public uint start, size;

    public ObjectReader Reader() => new(file.Bytes, file.DataOffset, start, file);
    public byte[] AllBytes() => Reader().Bytes((int)size);
}

/// <summary>A link to an object, which can be in another file.</summary>
readonly record struct Pointer(UnityFile From, int File, long Id)
{
    public bool IsNull => Id == 0;
    public UnityObject Target() => IsNull ? null : From.Other(File).Object(Id);
}
