using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using NoVidiaApp.Core.Services;

namespace NoVidiaApp.Services;

/// <summary>
/// Provides file and folder picker functionality for the desktop application.
/// </summary>
public class FilePickerService : IFilePickerService
{
    /// <summary>
    /// Gets the storage provider associated with the main window, if available.
    /// </summary>
    /// <returns>The storage provider instance, or <c>null</c> when unavailable.</returns>
    private IStorageProvider? GetStorageProvider()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
        {
            return window.StorageProvider;
        }
        return null;
    }

    /// <summary>
    /// Opens a single-folder picker dialog.
    /// </summary>
    /// <param name="title">The dialog title to display.</param>
    /// <param name="startPath">An optional starting directory path.</param>
    /// <returns>The selected folder path, or <c>null</c> if cancelled or unavailable.</returns>
    public async Task<string?> PickSingleFolderAsync(string title, string? startPath = null)
    {
        var provider = GetStorageProvider();
        if (provider is null) return null;

        var options = new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        };

        if (startPath is not null)
        {
            options.SuggestedStartLocation = await provider.TryGetFolderFromPathAsync(startPath);
        }

        var result = await provider.OpenFolderPickerAsync(options);
        return result.FirstOrDefault()?.Path.LocalPath;
    }

    /// <summary>
    /// Opens a single-file picker dialog.
    /// </summary>
    /// <param name="title">The dialog title to display.</param>
    /// <param name="extensions">The allowed file name patterns.</param>
    /// <returns>The selected file path, or <c>null</c> if cancelled or unavailable.</returns>
    public async Task<string?> PickSingleFileAsync(string title, string[] extensions)
    {
        var provider = GetStorageProvider();
        if (provider is null) return null;

        var options = new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Files") { Patterns = extensions } }
        };

        var result = await provider.OpenFilePickerAsync(options);
        return result.FirstOrDefault()?.Path.LocalPath;
    }
}
