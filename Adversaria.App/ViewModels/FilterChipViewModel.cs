using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>A toggleable filter chip (a genre or a reading status).</summary>
public sealed partial class FilterChipViewModel : ViewModelBase
{
    private readonly Action _changed;

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    /// <summary>Creates a chip that calls <paramref name="changed"/> whenever it is toggled.</summary>
    public FilterChipViewModel(string label, Action changed, bool isActive = false)
    {
        Label = label;
        _changed = changed;
        IsActive = isActive;
    }

    public string Label { get; }

    /// <summary>Toggles the chip.</summary>
    [RelayCommand]
    private void Toggle()
    {
        IsActive = !IsActive;
        _changed();
    }
}
