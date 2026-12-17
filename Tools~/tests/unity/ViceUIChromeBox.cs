using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

// Read Chrome independently of the production importer. JsonUtility can silently
// discard descendants of recursive types even when the JSON is well formed.
[DataContract]
sealed class ViceUIChromeBox
{
#pragma warning disable CS0649
    [DataMember] public string id;
    [DataMember] public float x, y, w, h, size;
    [DataMember] public ViceUIChromeBox[] children;
    [DataMember] public Font font;
    [DataMember] public Style typeStyle;

    [DataContract] public class Font { [DataMember] public Face[] faces; }
    [DataContract] public class Face { [DataMember] public string file; }
    [DataContract] public class Style
    {
        [DataMember] public int lines;
        [DataMember] public string overflow, transform;
    }
#pragma warning restore CS0649

    public static ViceUIChromeBox Load(string path)
    {
        using (var file = File.OpenRead(path)) return Read(file);
    }

    public static ViceUIChromeBox Read(Stream input) =>
        (ViceUIChromeBox)new DataContractJsonSerializer(typeof(ViceUIChromeBox)).ReadObject(input);
}
