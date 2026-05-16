using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using NoVidiaApp.ViewModels;

namespace NoVidiaApp;

/// <summary>
/// A convention-based View Locator that maps ViewModels to their corresponding Views.
/// This class is a central part of the MVVM architecture in Avalonia, ensuring that
/// the correct UI component is instantiated for a given data context.
/// </summary>
[RequiresUnreferencedCode(
    "Default implementation of ViewLocator involves reflection which may be trimmed away.",
    Url = "https://docs.avaloniaui.net/docs/concepts/view-locator")]
public class ViewLocator : IDataTemplate
{
    /// <summary>
    /// Builds the view instance that corresponds to the supplied view model.
    /// </summary>
    /// <param name="param">The view model to locate a view for.</param>
    /// <returns>The resolved view control, or a placeholder when not found.</returns>
    public Control? Build(object? param)
    {
        if (param is null)
            return null;
        
        var name = param.GetType().FullName!.Replace("ViewModel", "View", StringComparison.Ordinal);
        var type = Type.GetType(name);

        if (type != null)
        {
            return (Control)Activator.CreateInstance(type)!;
        }
        
        return new TextBlock { Text = "Not Found: " + name };
    }

    /// <summary>
    /// Determines whether the supplied data is a supported view model type.
    /// </summary>
    /// <param name="data">The data object to evaluate.</param>
    /// <returns><c>true</c> when the object is a <see cref="ViewModelBase"/>.</returns>
    public bool Match(object? data)
    {
        return data is ViewModelBase;
    }
}
