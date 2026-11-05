using System.IO;
using System.Text.Json;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Microsoft.Win32;
using Nice3point.Revit.Toolkit.External;
using RiserAddIn.Infrastructure.Adapters;

namespace RiserAddIn.Commands;

/// <summary>
///     Revit external command that exports the selected or active MEP system topology to a JSON fixture file.
/// </summary>
[UsedImplicitly]
[Transaction(TransactionMode.Manual)]
public class ExportSystemDumpCommand : ExternalCommand
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    /// <inheritdoc />
    public override void Execute()
    {
        var mepExtractor = new RevitMepExtractor(Application.ActiveUIDocument);
        var dump = mepExtractor.TryExtractFromCurrentSelection();

        if (dump is null)
        {
            var availableSystems = mepExtractor.GetAvailableColdWaterSystems();
            if (availableSystems.Count == 0)
            {
                TaskDialog.Show(
                    "RiserAddIn - Exportar JSON",
                    "Seleccione una tubería de un sistema MEP o asegúrese de que exista un sistema de Agua Fría Sanitaria en el modelo.");
                return;
            }

            dump = mepExtractor.ExtractSystem(availableSystems[0].Id);
        }

        var saveDialog = new SaveFileDialog
        {
            Title = "Exportar Topología MEP a JSON",
            Filter = "JSON Files (*.json)|*.json",
            FileName = "mep_system_sample.json",
            DefaultExt = ".json"
        };

        if (saveDialog.ShowDialog() != true)
        {
            return;
        }

        var jsonContent = JsonSerializer.Serialize(dump, SerializerOptions);
        File.WriteAllText(saveDialog.FileName, jsonContent);

        TaskDialog.Show(
            "RiserAddIn - Exportación Exitosa",
            $"Sistema '{dump.SystemName}' exportado con {dump.Nodes.Count} nodos y {dump.Segments.Count} segmentos a:\n{saveDialog.FileName}");
    }
}
