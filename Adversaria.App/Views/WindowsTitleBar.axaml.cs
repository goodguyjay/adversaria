using Adversaria.App.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Adversaria.App.Views;

/// <summary>
/// The Windows titlebar: app glyph, window title and minimize / maximize / close buttons. The
/// buttons carry window-decoration roles so Windows treats them as real caption buttons (this is
/// what keeps the Windows 11 snap-layout flyout on the maximize button).
/// </summary>
public sealed partial class WindowsTitleBar : UserControl
{
    private Window? _window;

    /// <summary>Builds the titlebar and wires its buttons.</summary>
    public WindowsTitleBar()
    {
        InitializeComponent();
        MinimizeButton.Click += OnMinimize;
        MaximizeButton.Click += OnToggleMaximize;
        CloseButton.Click += OnClose;
        Bar.SizeChanged += (_, _) => SyncTitleBarHeight();
    }

    /// <summary>Starts following the host window's title and state.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        if (_window is null)
            return;

        _window.PropertyChanged += OnWindowPropertyChanged;
        SyncTitle();
        SyncState();
        SyncTitleBarHeight();
    }

    /// <summary>Stops following the host window.</summary>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_window is not null)
            _window.PropertyChanged -= OnWindowPropertyChanged;
        _window = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Refreshes the title or the maximize glyph when the window changes.</summary>
    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.TitleProperty)
            SyncTitle();
        else if (e.Property == Window.WindowStateProperty)
            SyncState();
    }

    /// <summary>Shows the window's title.</summary>
    private void SyncTitle() => TitleText.Text = _window?.Title;

    /// <summary>Shows the restore glyph while maximized and the maximize glyph otherwise.</summary>
    private void SyncState()
    {
        var maximized = _window?.WindowState == WindowState.Maximized;
        MaximizeGlyph.Kind = maximized ? CaptionGlyphKind.Restore : CaptionGlyphKind.Maximize;
        ToolTip.SetTip(MaximizeButton, maximized ? "restore" : "maximize");
    }

    /// <summary>
    /// Tells Windows how tall the titlebar really is. Its drag and double-click area is sized from
    /// this hint, and the system default would not match the bar's themed height.
    /// </summary>
    private void SyncTitleBarHeight()
    {
        if (_window is not null && Bar.Bounds.Height > 0)
            _window.ExtendClientAreaTitleBarHeightHint = Bar.Bounds.Height;
    }

    /// <summary>Minimizes the window.</summary>
    private void OnMinimize(object? sender, RoutedEventArgs e)
    {
        if (_window is not null)
            _window.WindowState = WindowState.Minimized;
    }

    /// <summary>Maximizes the window, or restores it when it already is.</summary>
    private void OnToggleMaximize(object? sender, RoutedEventArgs e)
    {
        if (_window is not null)
            _window.WindowState =
                _window.WindowState == WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized;
    }

    /// <summary>Closes the window.</summary>
    private void OnClose(object? sender, RoutedEventArgs e) => _window?.Close();
}
