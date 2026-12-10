using Avalonia.Controls;
using Avalonia.Input;
using OpenSpritpreise.CustomControls;
using OpenSpritpreise.ViewModels;

namespace OpenSpritpreise.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        SpinnerRing.Attach(ValidateRingBox);
    }

    // Replaces the Avalonia.Xaml.Behaviors EventToCommand wiring (no Avalonia 12
    // release of that package exists); handlers forward to the same VM commands.

    protected override void OnInitialized()
    {
        base.OnInitialized();
        if (DataContext is SettingsViewModel vm)
        {
            vm.InitializedCommand.Execute(null);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (DataContext is SettingsViewModel vm)
        {
            vm.KeyDownCommand.Execute(e);
        }
    }
}