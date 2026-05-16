using CommunityToolkit.Mvvm.ComponentModel;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// Provides a base implementation for ViewModels in the NoVidiaApp.
/// </summary>
/// <remarks>
/// This class inherits from <see cref="ObservableObject"/> to provide support for
/// INotifyPropertyChanged and INotifyPropertyChanging, which are essential for
/// Avalonia UI data binding. All UI-bound ViewModels should derive from this class.
/// </remarks>
public abstract class ViewModelBase : ObservableObject
{
}

