using System.Text.Json.Serialization;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Infrastructure;

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(InstalledMapPack))]
[JsonSerializable(typeof(InstalledWarMaps))]
[JsonSerializable(typeof(InstalledLauncherMaps))]
internal partial class MapMarkerJsonContext : JsonSerializerContext
{
}
