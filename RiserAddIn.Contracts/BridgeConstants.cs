using JetBrains.Annotations;

namespace RiserAddIn.Contracts;

/// <summary>
///     Common IPC pipe names, commands, and defaults.
/// </summary>
[PublicAPI]
public static class BridgeConstants
{
    public const string DefaultPipeName = "RiserAddIn_Bridge_Pipe";
    public const int DefaultTimeoutMilliseconds = 15000;

    public static class Commands
    {
        public const string InspectProject = "InspectProject";
        public const string GetSystemTopology = "GetSystemTopology";
        public const string GenerateRiser = "GenerateRiser";
    }
}
