using System.Collections.Generic;
using System.Web.Script.Serialization;
using Xunit;

namespace Ayn.Tests;

// The app's JavaScriptSerializer is a shim over System.Text.Json. Untyped values must come back as plain CLR
// values; before the fix, (string)dictionary["kind"] threw on a JsonElement and every Drop phone message failed.
public sealed class JavaScriptSerializerCompatTests
{
    private const string ReadyMessage = "{\"kind\":\"ready\",\"url\":\"http://192.168.0.5:5000/t/\",\"pin\":\"0042\",\"qr\":null,\"percent\":37,\"nested\":{\"items\":[1,\"x\",true]}}";

    [Fact]
    public void DictionaryStringsAreCastableStrings()
    {
        var serializer = new JavaScriptSerializer { MaxJsonLength = 4194304 };
        Dictionary<string, object> dictionary = serializer.Deserialize<Dictionary<string, object>>(ReadyMessage);

        Assert.Equal("ready", (string)dictionary["kind"]);
        Assert.Equal("0042", (string)dictionary["pin"]);
        Assert.Null((string)dictionary["qr"]);
    }

    [Fact]
    public void DictionaryNumbersAreConvertible()
    {
        var serializer = new JavaScriptSerializer();
        Dictionary<string, object> dictionary = serializer.Deserialize<Dictionary<string, object>>(ReadyMessage);

        Assert.Equal(37, System.Convert.ToInt32(dictionary["percent"]));
    }

    [Fact]
    public void NestedUntypedValuesAreNotJsonElements()
    {
        var serializer = new JavaScriptSerializer();
        Dictionary<string, object> dictionary = serializer.Deserialize<Dictionary<string, object>>(ReadyMessage);

        var nested = Assert.IsType<Dictionary<string, object>>(dictionary["nested"]);
        var items = Assert.IsAssignableFrom<IList<object>>(nested["items"]);
        Assert.Equal(1L, items[0] is long l ? l : -1L);
        Assert.Equal("x", items[1]);
        Assert.Equal(true, items[2]);
    }

    [Fact]
    public void DeserializeToObjectMatchesDeserializeObject()
    {
        var serializer = new JavaScriptSerializer();
        object direct = serializer.Deserialize<object>(ReadyMessage);
        var untyped = Assert.IsType<Dictionary<string, object>>(serializer.DeserializeObject(ReadyMessage));
        var viaDeserialize = Assert.IsType<Dictionary<string, object>>(direct);

        Assert.Equal((string)untyped["kind"], (string)viaDeserialize["kind"]);
    }
}
