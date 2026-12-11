using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The craft page: an item's recipe as a tree, the cheaper way to have each ingredient, the cost, the profit and what to buy (D625).</summary>
internal sealed partial class CraftView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="CraftView"/> class.</summary>
    public CraftView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
