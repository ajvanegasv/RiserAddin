using Nice3point.Revit.Toolkit.External;
using RiserAddIn.Commands;

namespace RiserAddIn;

/// <summary>
///     Provides the Revit application entry point and registers Ribbon commands.
/// </summary>
[UsedImplicitly]
public class Application : ExternalApplication
{
    /// <inheritdoc />
    public override void OnStartup()
    {
        CreateRibbon();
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