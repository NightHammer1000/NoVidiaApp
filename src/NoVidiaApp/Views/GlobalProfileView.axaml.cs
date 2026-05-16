using Avalonia.Controls;
using Avalonia.Interactivity;
using NoVidiaApp.ViewModels;

namespace NoVidiaApp.Views;

/// <summary>
/// Code-behind for the global profile settings view.
/// </summary>
public partial class GlobalProfileView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GlobalProfileView"/> class.
    /// </summary>
    public GlobalProfileView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>
    /// Loads the global profile data when the view is first displayed.
    /// </summary>
    /// <param name="sender">The event source.</param>
    /// <param name="e">The routed event data.</param>
    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GlobalProfileViewModel vm)
        {
            _ = vm.LoadProfileAsync();
        }
    }
}
