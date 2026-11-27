using RiserAddIn.McpServer.Client;
using RiserAddIn.McpServer.Protocol;
using RiserAddIn.McpServer.Services;

namespace RiserAddIn.McpServer;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        string? fixturePath = null;

        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--fixture", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                fixturePath = args[i + 1];
                i++;
            }
            else if (string.Equals(args[i], "-h", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(args[i], "--help", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine("RiserAddIn MCP Server - Model Context Protocol Bridge for Autodesk Revit");
                Console.Error.WriteLine("Usage: RiserAddIn.McpServer [options]");
                Console.Error.WriteLine();
                Console.Error.WriteLine("Options:");
                Console.Error.WriteLine("  --fixture <path>   Run in offline fixture mode using the specified JSON MEP dump.");
                Console.Error.WriteLine("  -h, --help         Display this help message.");
                return 0;
            }
        }

        FixtureBackendService? fixtureBackend = null;
        RevitIpcClient? ipcClient = null;

        if (!string.IsNullOrWhiteSpace(fixturePath))
        {
            if (!File.Exists(fixturePath))
            {
                Console.Error.WriteLine($"[FATAL] Specified fixture file does not exist: '{fixturePath}'");
                return 1;
            }

            fixtureBackend = new FixtureBackendService(fixturePath);
        }
        else
        {
            ipcClient = new RevitIpcClient();
        }

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cts.Cancel();
        };

        var server = new McpJsonRpcServer(ipcClient, fixtureBackend);
        await server.RunAsync(cts.Token).ConfigureAwait(false);

        return 0;
    }
}
