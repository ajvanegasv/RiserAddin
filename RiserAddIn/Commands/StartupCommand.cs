using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Nice3point.Revit.Toolkit.External;
using RiserAddIn.Core.Application.UseCases;
using RiserAddIn.Core.Domain.Algorithms;
using RiserAddIn.Infrastructure.Adapters;
using RiserAddIn.Presentation.ViewModels;
using RiserAddIn.Presentation.Views;

namespace RiserAddIn.Commands;

/// <summary>
///     Revit external command that launches the 2D Riser schematic generator UI and workflow.
/// </summary>
[UsedImplicitly]
[Transaction(TransactionMode.Manual)]
public class StartupCommand : ExternalCommand
{
    /// <inheritdoc />
    public override void Execute()
    {
        var uiDocument = Application.ActiveUIDocument;
        var mepExtractor = new RevitMepExtractor(uiDocument);
        var layoutEngine = new SchematicLayoutEngine(new RiserDetector());
        var riserDrawer = new RevitRiserDrawer(uiDocument);
        var useCase = new GenerateRiserUseCase(mepExtractor, layoutEngine, riserDrawer);

        var preselectedDump = mepExtractor.TryExtractFromCurrentSelection();
        var viewModel = new RiserGeneratorViewModel(
            mepExtractor,
            useCase,
            preselectedDump?.SystemName);

        if (viewModel.Systems.Count == 0)
        {
            TaskDialog.Show(
                "RiserAddIn",
                "No se encontraron sistemas de Agua Fría Sanitaria (Domestic Cold Water) con tuberías en el documento activo.");
            return;
        }

        var dialog = new RiserGeneratorView(viewModel);
        dialog.ShowDialog();
    }
}