using System.Text.Json.Serialization;

namespace HolmiumOS.Terminal.Commands.PackageManager
{
    [JsonSerializable(typeof(Hpm.Repository))]
    [JsonSerializable(typeof(Hpm.InstalledPackage))]
    internal sealed partial class HpmJsonContext : JsonSerializerContext
    {
    }
}