using System.Diagnostics.CodeAnalysis;
using Adversaria.App.ViewModels;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Adversaria.App;

/// <summary>Maps a view model to its view by naming convention (<c>FooViewModel</c> to <c>FooView</c>).</summary>
[RequiresUnreferencedCode(
    "Default implementation of ViewLocator involves reflection which may be trimmed away.",
    Url = "https://docs.avaloniaui.net/docs/concepts/view-locator"
)]
public sealed class ViewLocator : IDataTemplate
{
    /// <summary>Creates the view for a view model, or a visible placeholder when none exists.</summary>
    public Control? Build(object? param)
    {
        if (param is null)
            return null;

        var name = param.GetType().FullName!.Replace("ViewModel", "View", StringComparison.Ordinal);
        var type = Type.GetType(name);

        return type is not null
            ? (Control)Activator.CreateInstance(type)!
            : new TextBlock { Text = "Not Found: " + name };
    }

    /// <summary>Matches every view model.</summary>
    public bool Match(object? data) => data is ViewModelBase;
}
