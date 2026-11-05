using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Application.Interfaces;
using RiserAddIn.Core.Application.UseCases;

namespace RiserAddIn.Presentation.ViewModels;

/// <summary>
///     ViewModel for configuring and triggering 2D schematic riser generation.
/// </summary>
public sealed partial class RiserGeneratorViewModel : ObservableObject
{
    private readonly GenerateRiserUseCase _generateRiserUseCase;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateRiserCommand))]
    private MepSystemSummaryDto? _selectedSystem;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateRiserCommand))]
    private string _draftingViewName = "Esquema Riser - Agua Fría";

    [ObservableProperty]
    private int _viewScale = 50;

    [ObservableProperty]
    private bool _drawLevelLines = true;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public RiserGeneratorViewModel(
        IMepExtractor mepExtractor,
        GenerateRiserUseCase generateRiserUseCase,
        string? preselectedSystemName = null)
    {
        if (mepExtractor is null)
        {
            throw new ArgumentNullException(nameof(mepExtractor));
        }

        if (generateRiserUseCase is null)
        {
            throw new ArgumentNullException(nameof(generateRiserUseCase));
        }

        _generateRiserUseCase = generateRiserUseCase;

        var availableSystems = mepExtractor.GetAvailableColdWaterSystems();
        Systems = new ObservableCollection<MepSystemSummaryDto>(availableSystems);

        if (!string.IsNullOrWhiteSpace(preselectedSystemName))
        {
            SelectedSystem = Systems.FirstOrDefault(system =>
                string.Equals(system.Name, preselectedSystemName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(system.Id, preselectedSystemName, StringComparison.OrdinalIgnoreCase));
        }

        SelectedSystem ??= Systems.FirstOrDefault();

        if (SelectedSystem is not null)
        {
            DraftingViewName = $"Esquema Riser - {SelectedSystem.Name}";
        }
    }

    /// <summary>
    ///     Gets the collection of Domestic Cold Water systems discovered in the active model.
    /// </summary>
    public ObservableCollection<MepSystemSummaryDto> Systems { get; }

    /// <summary>
    ///     Gets the result of the generation workflow when completed.
    /// </summary>
    public RiserGenerationResultDto? GenerationResult { get; private set; }

    /// <summary>
    ///     Callback invoked when the dialog should close.
    /// </summary>
    public Action<bool>? CloseAction { get; set; }

    partial void OnSelectedSystemChanged(MepSystemSummaryDto? value)
    {
        if (value is not null)
        {
            DraftingViewName = $"Esquema Riser - {value.Name}";
        }
    }

    private bool CanGenerateRiser() =>
        SelectedSystem is not null && !string.IsNullOrWhiteSpace(DraftingViewName);

    [RelayCommand(CanExecute = nameof(CanGenerateRiser))]
    private void GenerateRiser()
    {
        if (SelectedSystem is null)
        {
            return;
        }

        try
        {
            var options = new RiserGenerationOptionsDto(
                SelectedSystem.Id,
                DraftingViewName,
                ViewScale,
                DrawLevelLines);

            GenerationResult = _generateRiserUseCase.Execute(options);
            CloseAction?.Invoke(true);
        }
        catch (Exception exception)
        {
            StatusMessage = exception.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseAction?.Invoke(false);
    }
}
