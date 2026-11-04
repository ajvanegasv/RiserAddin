using Nice3point.Revit.Toolkit.External;
using RiserAddIn.Commands;

namespace RiserAddIn;

/// <summary>
///     Provides the Revit application entry point.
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
        var panel = Application.CreatePanel("Commands", "RiserAddIn");

        panel.AddPushButton<StartupCommand>("Execute")
            .SetImage("/RiserAddIn;component/Resources/Icons/RibbonIcon16.png")
            .SetLargeImage("/RiserAddIn;component/Resources/Icons/RibbonIcon32.png");
    }
}