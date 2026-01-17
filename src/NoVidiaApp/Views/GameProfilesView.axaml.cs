using Avalonia.Controls;
using Avalonia.Interactivity;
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
}
