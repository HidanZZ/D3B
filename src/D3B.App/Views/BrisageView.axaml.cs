using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using D3B.App.ViewModels.Crafting;

namespace D3B.App.Views;

/// <summary>The craft page's brisage tab: what breaking each item brings against what it costs, ranked (D686).</summary>
/// <remarks>Its code picks the HAR file the coefficients are imported from and the file the table is exported to.</remarks>
internal sealed partial class BrisageView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="BrisageView"/> class.</summary>
    public BrisageView()
    {
        InitializeComponent();
    }

    private async void OnImportHarClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not BrisageViewModel brisage || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            FileTypeFilter = [new FilePickerFileType("HAR") { Patterns = ["*.har", "*.json"] }],
        });

        if (files is [var file, ..] && file.TryGetLocalPath() is { } path)
            await brisage.ImportHarFileAsync(path);
    }

    private async void OnExportCsvClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not BrisageViewModel brisage || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = "brisage.csv",
            DefaultExtension = ".csv",
            FileTypeChoices = [new FilePickerFileType("CSV") { Patterns = ["*.csv"] }],
        });

        if (file?.TryGetLocalPath() is { } path)
            brisage.ExportCsv(path);
    }
}
