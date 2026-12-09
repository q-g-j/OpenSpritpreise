using Avalonia.Controls;
using Avalonia.Input;
using OpenSpritpreise.ViewModels;

namespace OpenSpritpreise.Views;

public partial class LocationPickerView : UserControl
{
    public LocationPickerView()
    {
        InitializeComponent();
    }

    // Replaces the Avalonia.Xaml.Behaviors EventToCommand wiring (no Avalonia 12
    // release of that package exists); handlers forward to the same VM commands.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (DataContext is LocationPickerViewModel vm)
        {
            vm.EnterPressedCommand.Execute(e);
        }
    }
}