using Autodesk.Revit.UI;
using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Application.Interfaces;
using RiserAddIn.Core.Domain.Geometry;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Infrastructure.Adapters;

/// <summary>
///     Renders a 2D schematic riser diagram into an Autodesk Revit <see cref="ViewDrafting" /> using detail lines and text notes.
/// </summary>
public sealed class RevitRiserDrawer(UIDocument uiDocument) : IRiserDrawer
{
    private readonly UIDocument _uiDocument = uiDocument ?? throw new ArgumentNullException(nameof(uiDocument));
    private Document Document => _uiDocument.Document;

    /// <inheritdoc />
    public void DrawSchematic(SchematicDiagram2D diagram, RiserGenerationOptionsDto options)
    {
        if (diagram is null)
        {
            throw new ArgumentNullException(nameof(diagram));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        ViewDrafting createdView;

        using (var transaction = new Transaction(Document, "Generate Riser Schematic"))
        {
            transaction.Start();

            createdView = CreateUniqueDraftingView(options.DraftingViewName, options.ViewScale);

            foreach (var levelLine in diagram.LevelReferenceLines)
            {
                DrawDetailLineIfValid(createdView, levelLine);
            }

            foreach (var pipeLine in diagram.PipeLines)
            {
                DrawDetailLineIfValid(createdView, pipeLine);
            }

            var defaultTextNoteTypeId = Document.GetDefaultElementTypeId(ElementTypeGroup.TextNoteType);
            if (defaultTextNoteTypeId != ElementId.InvalidElementId)
            {
                foreach (var annotation in diagram.Annotations)
                {
                    if (string.IsNullOrWhiteSpace(annotation.Text))
                    {
                        continue;
                    }

                    var positionXyz = new XYZ(annotation.Position.X, annotation.Position.Y, 0.0);
                    TextNote.Create(
                        Document,
                        createdView.Id,
                        positionXyz,
                        annotation.Text,
                        defaultTextNoteTypeId);
                }
            }

            transaction.Commit();
        }

        _uiDocument.ActiveView = createdView;
    }

    private ViewDrafting CreateUniqueDraftingView(string baseViewName, int viewScale)
    {
        var draftingViewFamilyType = Document.CollectElements()
            .OfClass<ViewFamilyType>()
            .ToElements()
            .OfType<ViewFamilyType>()
            .FirstOrDefault(viewType => viewType.ViewFamily == ViewFamily.Drafting);

        if (draftingViewFamilyType is null)
        {
            throw new InvalidOperationException("No Drafting ViewFamilyType was found in the active Revit document.");
        }

        var existingViewNames = new HashSet<string>(
            Document.CollectElements()
                .OfClass<View>()
                .ToElements()
                .Select(view => view.Name),
            StringComparer.OrdinalIgnoreCase);

        var candidateName = baseViewName.Trim();
        var suffix = 1;
        while (existingViewNames.Contains(candidateName))
        {
            candidateName = $"{baseViewName.Trim()} ({suffix})";
            suffix++;
        }

        var draftingView = ViewDrafting.Create(Document, draftingViewFamilyType.Id);
        draftingView.Name = candidateName;
        draftingView.Scale = viewScale > 0 ? viewScale : 50;

        return draftingView;
    }

    private void DrawDetailLineIfValid(ViewDrafting draftingView, Line2D line2D)
    {
        var shortCurveTolerance = Document.Application.ShortCurveTolerance;
        if (line2D.Length <= shortCurveTolerance)
        {
            return;
        }

        var startPoint = new XYZ(line2D.Start.X, line2D.Start.Y, 0.0);
        var endPoint = new XYZ(line2D.End.X, line2D.End.Y, 0.0);
        var geometryLine = Line.CreateBound(startPoint, endPoint);

        Document.Create.NewDetailCurve(draftingView, geometryLine);
    }
}
