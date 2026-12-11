using CommunityToolkit.Mvvm.ComponentModel;

namespace Adversaria.App.ViewModels;

/// <summary>Shared base for every view model, so the view locator can match them by type.</summary>
public abstract class ViewModelBase : ObservableObject { }
