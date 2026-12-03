using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using D3B.App.ViewModels.Characters;

namespace D3B.App.Views;

/// <summary>The smithmagic workspace, in place of the character's map: the item's setup, the run as it goes, its costs and summary, and the setups saved (D603, D604, D606).</summary>
/// <remarks>Its code picks the files a setup is exported to and imported from, and lays the run's column under the setup once the area is too narrow for both side by side.</remarks>
internal sealed partial class SmithmagicWorkspaceView : UserControl
{
    // Below this width the setup's lines would be cut: the run's column goes under them.
    private const double SideBySide = 860;

    /// <summary>Initializes a new instance of the <see cref="SmithmagicWorkspaceView"/> class.</summary>
    public SmithmagicWorkspaceView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnSizeChanged(e);

        var narrow = e.NewSize.Width < SideBySide;

        Columns.ColumnDefinitions = narrow ? new ColumnDefinitions("*") : new ColumnDefinitions("*,300");
        Grid.SetColumn(Side, narrow ? 0 : 1);
        Grid.SetRow(Side, narrow ? 1 : 0);
    }

    private async void OnExportClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SmithmagicWorkspaceViewModel workspace || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = workspace.ExportName(),
            DefaultExtension = ".json",
            FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }],
        });

        if (file?.TryGetLocalPath() is { } path)
            workspace.ExportSetup(path);
    }

    private async void OnImportClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SmithmagicWorkspaceViewModel workspace || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }],
        });

        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            workspace.ImportSetup(path);
    }
}
