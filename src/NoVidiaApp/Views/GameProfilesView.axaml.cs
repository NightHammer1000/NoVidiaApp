using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using NoVidiaApp.ViewModels;

namespace NoVidiaApp.Views;

/// <summary>
/// Code-behind for the game profiles list view.
/// </summary>
public partial class GameProfilesView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GameProfilesView"/> class.
    /// </summary>
    public GameProfilesView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>
    /// Loads game profiles when the view is displayed, avoiding redundant reloads.
    /// </summary>
    /// <param name="sender">The event source.</param>
    /// <param name="e">The routed event data.</param>
    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GameProfilesViewModel vm)
        {
            // Only load if not already loaded to avoid reloading on every tab switch if retained
            if (vm.Profiles.Count == 0)
            {
                _ = vm.LoadProfilesAsync();
            }
        }
    }

    /// <summary>
    /// Closes the add-game flyout when the user completes or cancels the action.
    /// </summary>
    /// <param name="sender">The event source.</param>
    /// <param name="e">The routed event data.</param>
    private void CloseFlyout_Click(object? sender, RoutedEventArgs e)
    {
        var button = this.FindControl<Button>("AddGameButton");
        if (button != null)
        {
            Avalonia.Controls.Primitives.FlyoutBase.GetAttachedFlyout(button)?.Hide();
        }
    }

    /// <summary>
    /// Opens the OS file picker so the user can choose a game's .exe instead of typing the path.
    /// </summary>
    private async void BrowseExe_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not GameProfilesViewModel vm) return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        try
        {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select game executable",
                AllowMultiple = false,
                FileTypeFilter = new List<FilePickerFileType>
                {
                    new("Executables") { Patterns = new[] { "*.exe" } },
                    FilePickerFileTypes.All,
                },
            });

            if (files.Count > 0)
            {
                var path = files[0].TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(path))
                {
                    vm.NewGameName = string.Empty;
                    vm.NewGameExePath = path;
                }
            }
        }
        catch (Exception)
        {
            // File picker failed - user can fall back to detected-games dropdown.
        }
    }
}
