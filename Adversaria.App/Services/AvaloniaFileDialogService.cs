using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Adversaria.App.Services;

/// <summary>Shows the operating system's file pickers through Avalonia's storage provider.</summary>
public sealed class AvaloniaFileDialogService : IFileDialogService
{
    private static readonly FilePickerFileType WorkspaceType = new("adversaria workspace")
    {
        Patterns = ["*.adversaria"],
    };

    private static readonly FilePickerFileType ImageType = new("images")
    {
        Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.gif", "*.bmp"],
    };

    private readonly Func<TopLevel?> _topLevel;

    /// <summary>Creates the service; the top level is resolved lazily when a picker opens.</summary>
    public AvaloniaFileDialogService(Func<TopLevel?> topLevel) => _topLevel = topLevel;

    /// <summary>Shows the open-file picker filtered to workspace files.</summary>
    public async Task<string?> PickWorkspaceToOpenAsync()
    {
        var files = await PickAsync("open workspace", WorkspaceType);
        return files;
    }

    /// <summary>Shows the save-file picker for a new workspace.</summary>
    public async Task<string?> PickWorkspaceToCreateAsync()
    {
        if (_topLevel() is not { } top)
            return null;

        var file = await top.StorageProvider.SaveFilePickerAsync(
            new FilePickerSaveOptions
            {
                Title = "new workspace",
                SuggestedFileName = "library",
                DefaultExtension = "adversaria",
                FileTypeChoices = [WorkspaceType],
                ShowOverwritePrompt = true,
            }
        );
        return file?.TryGetLocalPath();
    }

    /// <summary>Shows the open-file picker filtered to common image formats.</summary>
    public Task<string?> PickImageAsync() => PickAsync("choose a cover image", ImageType);

    /// <summary>Shows a single-file open picker with one filter and returns the local path.</summary>
    private async Task<string?> PickAsync(string title, FilePickerFileType type)
    {
        if (_topLevel() is not { } top)
            return null;

        var files = await top.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
                FileTypeFilter = [type],
            }
        );
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }
}
