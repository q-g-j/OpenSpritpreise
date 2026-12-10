using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using OpenSpritpreise.CustomControls;
using OpenSpritpreise.ViewModels;

namespace OpenSpritpreise.Views;

public partial class AddressSelectionView : UserControl
{
    public AddressSelectionView()
    {
        InitializeComponent();
        SpinnerRing.Attach(SearchRingBox);
    }

    // Replaces the Avalonia.Xaml.Behaviors EventToCommand wiring (no Avalonia 12
    // release of that package exists); handlers forward to the same VM commands.

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (DataContext is AddressSelectionViewModel vm)
        {
            vm.KeyDownCommand.Execute(e);
        }
    }

    private void Radius_LostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AddressSelectionViewModel vm)
        {
            vm.RadiusValidatedCommand.Execute(null);
        }
    }

    private void Street_GotFocus(object? sender, RoutedEventArgs e) => SetFocus(vm => vm.StreetFocusChangedCommand, "True");

    private void Street_LostFocus(object? sender, RoutedEventArgs e) => SetFocus(vm => vm.StreetFocusChangedCommand, "False");

    private void PostalCode_GotFocus(object? sender, RoutedEventArgs e) => SetFocus(vm => vm.PostalCodeFocusChangedCommand, "True");

    private void PostalCode_LostFocus(object? sender, RoutedEventArgs e) => SetFocus(vm => vm.PostalCodeFocusChangedCommand, "False");

    private void City_GotFocus(object? sender, RoutedEventArgs e) => SetFocus(vm => vm.CityFocusChangedCommand, "True");

    private void City_LostFocus(object? sender, RoutedEventArgs e) => SetFocus(vm => vm.CityFocusChangedCommand, "False");

    private void SetFocus(Func<AddressSelectionViewModel, System.Windows.Input.ICommand> commandSelector, string value)
    {
        if (DataContext is AddressSelectionViewModel vm)
        {
            commandSelector(vm).Execute(value);
        }
    }
}