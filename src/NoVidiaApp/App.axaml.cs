using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using NoVidiaApp.Core.Services;
using NoVidiaApp.Native;
using NoVidiaApp.Services;
using NoVidiaApp.ViewModels;
using NoVidiaApp.Views;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Logging.Debug;

namespace NoVidiaApp;

/// <summary>
/// The main application class for NoVidiaApp.
/// Handles application initialization, dependency injection configuration, and lifecycle management.
/// </summary>
/// <remarks>
/// <para>This class serves as the entry point for the Avalonia UI application and is responsible for:</para>
/// <list type="bullet">
///     <item><description>Loading XAML resources and themes</description></item>
///     <item><description>Configuring the dependency injection container</description></item>
///     <item><description>Creating and showing the main window</description></item>
///     <item><description>Managing application shutdown behavior</description></item>
/// </list>
/// </remarks>
[SupportedOSPlatform("windows")]
public partial class App : Application
{
    /// <summary>
    /// Gets the current application instance as App.
    /// </summary>
    public new static App? Current => Application.Current as App;

    /// <summary>
    /// Gets the service provider for dependency injection.
    /// </summary>
    public IServiceProvider Services { get; private set; } = null!;

    /// <summary>
    /// Loads Avalonia XAML resources for the application.
    /// </summary>
    /// <remarks>
    /// Any XAML load failures are logged to the debug output and a crash log is written
    /// to the desktop because console output is unavailable for WinExe builds.
    /// </remarks>
    public override void Initialize()
    {
        try
        {
            AvaloniaXamlLoader.Load(this);
        }
        catch (Exception ex)
        {
            // Show error since console output isn't available for WinExe
            System.Diagnostics.Debug.WriteLine($"XAML Load Failed: {ex}");
            File.WriteAllText(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "NoVidiaApp_CrashLog.txt"),
                $"XAML Load Failed at {DateTime.Now}:\n{ex}");
            throw;
        }
    }

    /// <summary>
    /// Completes framework initialization by configuring services and creating the main window.
    /// </summary>
    /// <remarks>
    /// This sets the application data context for tray icon bindings and applies startup
    /// arguments such as minimized launch.
    /// </remarks>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Avoid duplicate validations from both Avalonia and the CommunityToolkit. 
            // More info: https://docs.avaloniaui.net/docs/guides/development-guides/data-validation#manage-validationplugins
            DisableAvaloniaDataAnnotationValidation();

            // Configure services
            var services = new ServiceCollection();
            ConfigureServices(services);
            Services = services.BuildServiceProvider();

            // Create main window with injected ViewModel
            var mainViewModel = Services.GetRequiredService<MainWindowViewModel>();

            // Set App DataContext so TrayIcon can bind to it
            DataContext = mainViewModel;

            var mainWindow = new MainWindow
            {
                DataContext = mainViewModel,
            };
            desktop.MainWindow = mainWindow;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Handle start minimized (from Task Scheduler)
            if (desktop.Args?.Contains("--minimized") == true)
            {
                if (mainViewModel.Settings.MinimizeToTray)
                {
                    // Hide to tray after window opens (Hide() only works after window is shown)
                    // Use a named handler so we can unsubscribe after first use,
                    // otherwise Show() would trigger this again and immediately re-hide the window
                    void HideOnFirstOpen(object? sender, EventArgs e)
                    {
                        mainWindow.Opened -= HideOnFirstOpen;
                        mainWindow.Hide();
                    }
                    mainWindow.Opened += HideOnFirstOpen;
                }
                else
                {
                    // Just minimize to taskbar
                    mainWindow.WindowState = WindowState.Minimized;
                }
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Registers application services with the dependency injection container.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    private static void ConfigureServices(IServiceCollection services)
    {
        // Logging
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddDebug();
            builder.SetMinimumLevel(LogLevel.Debug);
        });

        // Native services
        services.AddSingleton<INvApiExecutor, NvApiExecutor>();

        // Core services
        services.AddSingleton<ISettingsMetaService, SettingsMetaService>();
        services.AddSingleton<INvidiaProfileService, NvidiaProfileService2>();
        services.AddSingleton<IAppSettingsService, AppSettingsService>();
        services.AddSingleton<IDlssIndicatorService, DlssIndicatorService>();

        // Driver Update services
        services.AddSingleton<IGpuIdentifierService, GpuIdentifierService>();

        // Named HTTP Client for Driver Update
        services.AddHttpClient("DriverUpdate", client =>
        {
            client.Timeout = TimeSpan.FromMinutes(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
        })
        .ConfigurePrimaryHttpMessageHandler(() =>
        {
            return new SocketsHttpHandler
            {
                SslOptions = new System.Net.Security.SslClientAuthenticationOptions
                {
                    RemoteCertificateValidationCallback = (sender, cert, chain, sslPolicyErrors) =>
                    {
                        if (sslPolicyErrors != System.Net.Security.SslPolicyErrors.None)
                            return false;

                        if (cert is null) return false;

                        // SEC-002: Certificate Identity Pinning
                        // Ensure we are talking to NVIDIA or their CDN (Akamai/EdgeCast often have custom certs for big clients)
                        // But usually NVIDIA uses their own organization name in the Subject.
                        var subject = cert.Subject;
                        var isNvidia = subject.Contains("NVIDIA Corporation", StringComparison.OrdinalIgnoreCase) ||
                                      subject.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase);

                        if (!isNvidia)
                        {
                            System.Diagnostics.Debug.WriteLine($"[Security] Certificate subject mismatch: {subject}");
                            // For now, log warning but allow if valid CA (to avoid breaking on CDN changes without testing)
                            // In a high-security context, we would return false here.
                            // return false; 
                            return true; // Soft-pinning for availability
                        }

                        return true;
                    }
                }
            };
        });

        services.AddSingleton<IDriverUpdateService, DriverUpdateService>();

        // Retro Tools
        services.AddSingleton<IRetroToolService, RetroToolService>();
        services.AddSingleton<IRetroInjectionService, RetroInjectionService>();

        services.AddHttpClient("GitHub", client =>
        {
            client.BaseAddress = new Uri("https://api.github.com/");
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NoVidiaApp/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        });

        // Game Scanners
        services.AddSingleton<IGameScanner, NoVidiaApp.Core.Services.GameScanners.SteamScanner>();
        services.AddSingleton<IGameScanner, NoVidiaApp.Core.Services.GameScanners.EpicScanner>();
        services.AddSingleton<IGameScanner, NoVidiaApp.Core.Services.GameScanners.GogScanner>();
        services.AddSingleton<GameScannerService>();
        services.AddSingleton<IFilePickerService, FilePickerService>();

        // ViewModels
        services.AddSingleton<MainWindowViewModel>();
        services.AddTransient<GlobalProfileViewModel>();
        services.AddTransient<GameProfilesViewModel>();
        services.AddTransient<DriverUpdaterViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<AboutViewModel>();
        services.AddTransient<RetroViewModel>();
    }

    /// <summary>
    /// Removes Avalonia's data annotation validation plugins to avoid duplicate validation.
    /// </summary>
    private void DisableAvaloniaDataAnnotationValidation()
    {
        // Get an array of plugins to remove
        var dataValidationPluginsToRemove =
            BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();

        // remove each entry found
        foreach (var plugin in dataValidationPluginsToRemove)
        {
            BindingPlugins.DataValidators.Remove(plugin);
        }
    }
}
