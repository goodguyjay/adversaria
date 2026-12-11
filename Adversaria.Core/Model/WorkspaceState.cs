namespace Adversaria.Core.Model;

/// <summary>The contents of <c>state.json</c>: UI/session state kept apart from library data.</summary>
public sealed class WorkspaceState
{
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Name of a built-in theme; never a full theme definition.</summary>
    public string Theme { get; set; } = "modern-dark";

    public string AccentColor { get; set; } = "#cf8a5f";
    public WindowStateKind WindowState { get; set; } = WindowStateKind.Normal;
    public string UserName { get; set; } = "";
    public bool SidebarCollapsed { get; set; }

    /// <summary>Width in pixels of the expanded sidebar; the user can drag it between 200 and 480.</summary>
    public double SidebarWidth { get; set; } = 240;

    public string LastView { get; set; } = "library";
}
