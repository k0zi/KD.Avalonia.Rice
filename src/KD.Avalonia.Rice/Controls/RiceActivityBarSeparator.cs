using Avalonia.Controls.Primitives;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// A short line between groups of <see cref="RiceActivityBarItem"/>s – in the bar's items, its <c>Header</c> or its
/// <c>Footer</c>. It is not an item: it cannot be selected or focused.
/// </summary>
public class RiceActivityBarSeparator : TemplatedControl
{
    public RiceActivityBarSeparator()
    {
        Focusable = false;
    }

    protected override Type StyleKeyOverride => typeof(RiceActivityBarSeparator);
}
