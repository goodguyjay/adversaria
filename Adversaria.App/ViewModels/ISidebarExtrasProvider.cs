namespace Adversaria.App.ViewModels;

/// <summary>Implemented by pages that add their own controls (filters, storage) to the sidebar.</summary>
public interface ISidebarExtrasProvider
{
    /// <summary>The view model shown below the navigation, or null for none.</summary>
    object? SidebarExtras { get; }
}
