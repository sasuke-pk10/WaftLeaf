using System.Text.Json;
using System.Text.Json.Serialization;

namespace WaftLeaf.Core;

static class AtomicFile
{
    public static void Write(string path, byte[] content)
    {
        var temp = path + ".tmp";
        using (var s = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            s.Write(content);
            s.Flush(flushToDisk: true);
        }
        File.Move(temp, path, overwrite: true);
    }

    public static void Copy(string from, string to) => Write(to, File.ReadAllBytes(from));
}

static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };
}
