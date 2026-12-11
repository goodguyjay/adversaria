using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace Adversaria.App.Tests;

public sealed class HarnessTests
{
    /// <summary>Proves the Avalonia headless test harness can create a control.</summary>
    [AvaloniaFact]
    public void Headless_CanCreateControl()
    {
        var text = new TextBlock { Text = "hello" };

        Assert.Equal("hello", text.Text);
    }
}
