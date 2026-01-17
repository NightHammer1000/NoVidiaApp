using System.Threading.Tasks;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Provides an abstraction for operating system file and folder selection dialogs.
/// </summary>
/// <remarks>
/// This service allows ViewModels to request file or folder selection from the user 
/// without directly depending on UI-specific libraries or window handles.
/// </remarks>
public interface IFilePickerService
{
    /// <summary>
    /// Displays a dialog for the user to select a single folder.
    /// </summary>
    /// <param name="title">The title text to display on the dialog.</param>
    /// <param name="startPath">The initial directory to show in the picker. If <see langword="null"/>, a system default is used.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the absolute path of the selected folder, or <see langword="null"/> if the user canceled the dialog.</returns>
    Task<string?> PickSingleFolderAsync(string title, string? startPath = null);

    /// <summary>
    /// Displays a dialog for the user to select a single file with specific extension filters.
    /// </summary>
    /// <param name="title">The title text to display on the dialog.</param>
    /// <param name="extensions">An array of allowed file extensions (e.g., ["exe", "bin"]).</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the absolute path of the selected file, or <see langword="null"/> if the user canceled the dialog.</returns>
    Task<string?> PickSingleFileAsync(string title, string[] extensions);
}

