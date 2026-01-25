using Avalonia;
using Avalonia.Controls;
using NoVidiaApp.ViewModels;

namespace NoVidiaApp.Views;

/// <summary>
/// Code-behind for the main application window.
/// </summary>
/// <remarks>
/// Handles window chrome actions and tray-related window state behavior.
/// </remarks>
public partial class MainWindow : Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Handles the minimize button click by minimizing the window.
    /// </summary>
    /// <param name="sender">The event source.</param>
    /// <param name="e">The routed event data.</param>
    public void MinimizeApp(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    /// <summary>
    /// Handles the maximize button click by toggling the window state.
    /// </summary>
    /// <param name="sender">The event source.</param>
    /// <param name="e">The routed event data.</param>
    public void MaximizeApp(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    /// <summary>
    /// Handles the close button click by closing the window.
    /// </summary>
    /// <param name="sender">The event source.</param>
    /// <param name="e">The routed event data.</param>
    public void CloseApp(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Close();
    }

    /// <summary>
    /// Handles pointer press on the title bar to enable window dragging.
    /// </summary>
    /// <param name="sender">The event source.</param>
    /// <param name="e">The pointer pressed event data.</param>
    public void TitleBar_PointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    /// <summary>
    /// Intercepts window close requests to honor the close-to-tray setting.
    /// </summary>
    /// <param name="e">The event data for the close request.</param>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            if (vm.IsExiting)
            {
                // App is shutting down via ExitApp command, allow close
                base.OnClosing(e);
                return;
            }

            if (vm.Settings.CloseToTray)
            {
                e.Cancel = true;
                Hide();
                return;
            }
        }

        base.OnClosing(e);
    }

    /// <summary>
    /// Responds to window state changes to support minimize-to-tray behavior.
    /// </summary>
    /// <param name="change">The property change event data.</param>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty)
        {
            if (WindowState == WindowState.Minimized &&
                DataContext is MainWindowViewModel vm &&
                vm.Settings.MinimizeToTray)
            {
                Hide();
            }
        }
    }
}
