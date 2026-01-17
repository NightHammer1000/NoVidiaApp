using System;
using CommunityToolkit.Mvvm.Input;
using System.Diagnostics;
using System.Reflection;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// Provides static application metadata for the About page.
/// </summary>
/// <remarks>
/// Supplies versioning and external links for the UI while handling link activation.
/// </remarks>
public partial class AboutViewModel : ViewModelBase
{
    /// <summary>
    /// Gets the application version string.
    /// </summary>
    public string AppVersion { get; }

    /// <summary>
    /// Gets the product name displayed in the About view.
    /// </summary>
    public string AppName => "NoVidiaApp";

    /// <summary>
    /// Gets the product description shown in the About view.
    /// </summary>
    public string Description => "A modern NVIDIA GPU control center for Windows";

    /// <summary>
    /// Gets the copyright notice displayed in the About view.
    /// </summary>
    public string Copyright => $"© {DateTime.Now.Year} nightstorm1000";

    /// <summary>
    /// Gets the GitHub repository URL.
    /// </summary>
    public string GitHubUrl => "https://github.com/nightstorm1000/NoVidiaApp";

    /// <summary>
    /// Gets the Ko-fi support URL.
    /// </summary>
    public string KofiUrl => "https://ko-fi.com/nightstorm1000";

    /// <summary>
    /// Initializes a new instance of the <see cref="AboutViewModel"/> class.
    /// </summary>
    /// <remarks>
    /// Calculates the version string from the executing assembly, falling back to a default value.
    /// </remarks>
    public AboutViewModel()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        AppVersion = version is not null ? $"v{version.Major}.{version.Minor}.{version.Build}" : "v1.0.0";
    }

    /// <summary>
    /// Opens the GitHub repository in the default browser.
    /// </summary>
    [RelayCommand]
    private void OpenGitHub()
    {
        OpenUrl(GitHubUrl);
    }

    /// <summary>
    /// Opens the Ko-fi support page in the default browser.
    /// </summary>
    [RelayCommand]
    private void OpenKofi()
    {
        OpenUrl(KofiUrl);
    }

    /// <summary>
    /// Opens a validated URL using the default shell handler.
    /// </summary>
    /// <param name="url">The URL to open.</param>
    /// <remarks>
    /// Validates the URL to avoid executing arbitrary shell commands.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the default process cannot be started for the URL.
    /// </exception>
    private static void OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;

        // SEC-008: Validate URL to prevent arbitrary command execution
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore errors opening URL
        }
    }
}

