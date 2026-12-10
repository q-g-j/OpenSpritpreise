using ApiClients.Models;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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
            if (e.Key == Key.Escape)
            {
                // Escape closes the suggestion list; the search box keeps focus.
                vm.DismissSuggestions();
                return;
            }

            vm.EnterPressedCommand.Execute(e);
        }
    }

    private void OnSearchGotFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is LocationPickerViewModel vm) vm.SearchBoxGotFocus();
    }

    private void OnSearchLostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is LocationPickerViewModel vm) vm.SearchBoxLostFocus();
    }

    private void OnSearchPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        // The TextBox handles PointerPressed internally (caret placement) and
        // marks it handled, so only the released event reaches us reliably.
        if (DataContext is LocationPickerViewModel vm) vm.SearchBoxPointerPressed();
    }

    // Android never raises Button.Click for the suggestion rows inside the
    // floating overlay, so selection runs from Tapped (fires on every
    // platform; mouse clicks raise it on desktop too).
    private void OnSuggestionTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Button { DataContext: Suggestion suggestion } &&
            DataContext is LocationPickerViewModel vm)
        {
            vm.SuggestionSelectedCommand.Execute(suggestion);
            e.Handled = true;
        }
    }
}