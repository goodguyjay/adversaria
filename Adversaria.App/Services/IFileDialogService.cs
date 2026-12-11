namespace Adversaria.App.Services;

/// <summary>Asks the user to pick files; abstracted so view models can be tested without a window.</summary>
public interface IFileDialogService
{
    /// <summary>Lets the user pick an existing workspace file; returns null when canceled.</summary>
    Task<string?> PickWorkspaceToOpenAsync();

    /// <summary>Lets the user choose where a new workspace file goes; returns null when canceled.</summary>
    Task<string?> PickWorkspaceToCreateAsync();

    /// <summary>Lets the user pick an image file for a cover; returns null when canceled.</summary>
    Task<string?> PickImageAsync();
}
