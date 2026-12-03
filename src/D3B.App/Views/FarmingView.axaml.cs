using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The farming page: the monsters ranked by what their drops are worth, the resources and the fights against the forecast (D611).</summary>
internal sealed partial class FarmingView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="FarmingView"/> class.</summary>
    public FarmingView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
