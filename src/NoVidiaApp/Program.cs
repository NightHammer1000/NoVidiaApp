using System;
using System.Runtime.Versioning;
using Avalonia;

namespace NoVidiaApp;

/// <summary>
/// Defines the entry point and Avalonia configuration for the application.
/// </summary>
[SupportedOSPlatform("windows")]
sealed class Program
{
    /// <summary>
    /// Application entry point. Do not use Avalonia APIs before this method is called.
    /// </summary>
    /// <param name="args">Command-line arguments passed to the application.</param>
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    /// <summary>
    /// Builds the Avalonia application configuration.
    /// </summary>
    /// <returns>The configured <see cref="AppBuilder"/> instance.</returns>
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
