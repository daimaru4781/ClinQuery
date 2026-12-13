using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClinQuery.Api;

/// <summary>API の JSON 設定。Program.cs とテストで同じものを使う。</summary>
public static class JsonConfig
{
    public static void Apply(JsonSerializerOptions options)
    {
        // enum を "and" / "gte" のような文字列でやり取りする
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));

        // "type" が JSON の先頭になくても、条件の種類を判別できるようにする
        options.AllowOutOfOrderMetadataProperties = true;
    }

    /// <summary>テスト用：ASP.NET Core の既定（camelCase など）に、この設定を足したもの。</summary>
    public static JsonSerializerOptions CreateWebOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Apply(options);
        return options;
    }
}
