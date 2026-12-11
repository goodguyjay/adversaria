using Adversaria.App.Chrome;
using Adversaria.App.ViewModels;
using Adversaria.Core.Model;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Adversaria.App.Views;

public sealed partial class MainWindow : Window
{
    /// <summary>Creates the window with the frame of the operating system it runs on.</summary>
    public MainWindow()
        : this(WindowChromes.ForCurrentPlatform()) { }

    /// <summary>
    /// Creates the window with an explicit frame (so tests and future platforms can choose one) and
    /// wires the view-only behavior (hover reveal, window state, titlebar).
    /// </summary>
    public MainWindow(IWindowChrome chrome)
    {
        InitializeComponent();
        WindowChrome = chrome;
        chrome.Configure(this);
        TitleBarHost.Content = chrome.CreateTitleBar();
        Sidebar.PointerEntered += (_, _) => CollapseToggle.Classes.Set("revealed", true);
        Sidebar.PointerExited += (_, _) => CollapseToggle.Classes.Set("revealed", false);
        DataContextChanged += OnDataContextChanged;
        PropertyChanged += OnWindowPropertyChanged;
        SidebarResizer.DragDelta += OnSidebarDragged;
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
    }

    /// <summary>The frame strategy this window was built with.</summary>
    public IWindowChrome WindowChrome { get; }

    /// <summary>Resizes the sidebar while its edge handle is dragged.</summary>
    private void OnSidebarDragged(object? sender, VectorEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
            vm.SetSidebarWidth(vm.SidebarWidth + e.Vector.X);
    }

    /// <summary>Escape close the settings dialog, a note, or whatever the page has open.</summary>
    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is MainWindowViewModel vm && vm.HandleEscape())
            e.Handled = true;
    }

    /// <summary>Starts listening for the view model asking to restore a saved window state.</summary>
    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;

        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainWindowViewModel.SavedWindowState))
                WindowState = ToAvalonia(vm.SavedWindowState);
        };
    }

    /// <summary>Reports user-driven window state changes to the view model for persistence.</summary>
    private void OnWindowPropertyChanged(
        object? sender,
        Avalonia.AvaloniaPropertyChangedEventArgs e
    )
    {
        if (e.Property == WindowStateProperty)
            TitleBarHost.IsVisible = WindowState != WindowState.FullScreen;

        if (e.Property != WindowStateProperty || DataContext is not MainWindowViewModel vm)
            return;

        if (FromAvalonia(WindowState) is { } kind)
            vm.RememberWindowState(kind);
    }

    /// <summary>Maps the persisted window state to Avalonia's.</summary>
    private static WindowState ToAvalonia(WindowStateKind kind) =>
        kind switch
        {
            WindowStateKind.Maximized => WindowState.Maximized,
            WindowStateKind.FullScreen => WindowState.FullScreen,
            _ => WindowState.Normal,
        };

    /// <summary>Maps Avalonia's window state to the persisted one; minimized is never persisted.</summary>
    private static WindowStateKind? FromAvalonia(WindowState state) =>
        state switch
        {
            WindowState.Normal => WindowStateKind.Normal,
            WindowState.Maximized => WindowStateKind.Maximized,
            WindowState.FullScreen => WindowStateKind.FullScreen,
            _ => null,
        };
}
