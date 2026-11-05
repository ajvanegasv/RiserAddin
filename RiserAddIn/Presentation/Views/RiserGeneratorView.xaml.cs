using RiserAddIn.Presentation.ViewModels;

namespace RiserAddIn.Presentation.Views;

/// <summary>
///     Interaction logic for <see cref="RiserGeneratorView" />.
/// </summary>
public sealed partial class RiserGeneratorView
{
    public RiserGeneratorView(RiserGeneratorViewModel viewModel)
    {
        if (viewModel is null)
        {
            throw new ArgumentNullException(nameof(viewModel));
        }

        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseAction = result =>
        {
            DialogResult = result;
            Close();
        };
    }
}
