using Adversaria.App.ViewModels;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Adversaria.App.Views;

public sealed partial class AnnotationsView : UserControl
{
    private AnnotationsViewModel? _subscribed;

    /// <summary>Creates the annotations section.</summary>
    public AnnotationsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    /// <summary>Follows the current view model so a saved annotation scrolls into sight.</summary>
    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribed is not null)
            _subscribed.ScrollToEndRequested -= OnScrollToEnd;

        _subscribed = DataContext as AnnotationsViewModel;
        if (_subscribed is not null)
            _subscribed.ScrollToEndRequested += OnScrollToEnd;
    }

    /// <summary>Scrolls the list to its end once the new card has been laid out.</summary>
    private void OnScrollToEnd(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() => ListScroll.ScrollToEnd(), DispatcherPriority.Loaded);
}
