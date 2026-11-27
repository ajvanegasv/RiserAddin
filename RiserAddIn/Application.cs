using Nice3point.Revit.Toolkit.External;
using RiserAddIn.Commands;
using RiserAddIn.Infrastructure.Ipc;

namespace RiserAddIn;

/// <summary>
///     Provides the Revit application entry point, registers Ribbon commands,
///     and manages the lifecycle of the local IPC Bridge server.
/// </summary>
[UsedImplicitly]
public class Application : ExternalApplication
{
    private RevitBridgeServer? _bridgeServer;

    /// <inheritdoc />
    public override void OnStartup()
    {
        CreateRibbon();
        StartBridgeServer();
    }

    /// <inheritdoc />
    public override void OnShutdown()
    {
        _bridgeServer?.Stop();
        _bridgeServer?.Dispose();
        _bridgeServer = null;
    }

    private void StartBridgeServer()
    {
        try
        {
            _bridgeServer = new RevitBridgeServer();
            _bridgeServer.Start();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"[RiserAddIn] Failed to start IPC Bridge Server: {exception.Message}");
        }
    }

    private void CreateRibbon()
    {
        var panel = Application.CreatePanel("Risers 2D", "RiserAddIn");

        panel.AddPushButton<StartupCommand>("Generar\nRiser 2D")
            .SetImage("/RiserAddIn;component/Resources/Icons/RibbonIcon16.png")
            .SetLargeImage("/RiserAddIn;component/Resources/Icons/RibbonIcon32.png");

        panel.AddPushButton<ExportSystemDumpCommand>("Exportar\nDump JSON")
            .SetImage("/RiserAddIn;component/Resources/Icons/RibbonIcon16.png")
            .SetLargeImage("/RiserAddIn;component/Resources/Icons/RibbonIcon32.png");
    }
}