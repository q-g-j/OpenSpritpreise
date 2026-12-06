using Avalonia.Controls;

namespace OpenSpritpreise.Views;

public partial class StationListView : UserControl
{
    // Below this width the right-aligned switch no longer fits beside the
    // filters and moves to its own left-aligned line.
    private const double SwitchFitsWidth = 480;

    public StationListView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => UpdateSwitchPlacement(e.NewSize.Width);
    }

    private void UpdateSwitchPlacement(double width)
    {
        WideSwitchPanel.IsVisible = width >= SwitchFitsWidth;
        NarrowSwitchPanel.IsVisible = width < SwitchFitsWidth;
    }
}