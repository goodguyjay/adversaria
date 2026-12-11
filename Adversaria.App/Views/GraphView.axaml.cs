using Adversaria.App.ViewModels;
using Avalonia.Controls;

namespace Adversaria.App.Views;

public sealed partial class GraphView : UserControl
{
    private GraphViewModel? _subscribed;

    /// <summary>Creates the graph page and wires the canvas to the view model.</summary>
    public GraphView()
    {
        InitializeComponent();
        Canvas.NodeClicked += (_, id) => (DataContext as GraphViewModel)?.Select(id);
        ZoomInButton.Click += (_, _) => Canvas.ZoomIn();
        ZoomOutButton.Click += (_, _) => Canvas.ZoomOut();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => (DataContext as GraphViewModel)?.RequestInitialCenter();
    }

    /// <summary>Follows the current view model so searches and preselection can center the canvas.</summary>
    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribed is not null)
            _subscribed.CenterRequested -= OnCenterRequested;

        _subscribed = DataContext as GraphViewModel;
        if (_subscribed is not null)
            _subscribed.CenterRequested += OnCenterRequested;
    }

    /// <summary>Centres the canvas on the requested node.</summary>
    private void OnCenterRequested(object? sender, string nodeId) => Canvas.CenterOn(nodeId);
}
