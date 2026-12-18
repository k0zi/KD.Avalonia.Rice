using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.TextFormatting;

namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>The tool tip of the decoration under the pointer, on the control showing the code.</summary>
internal static class CodeToolTips
{
    private static readonly AttachedProperty<CodeDecoration?> ShownProperty =
        AvaloniaProperty.RegisterAttached<Control, CodeDecoration?>("ShownDecoration", typeof(CodeToolTips));

    public static void Update(Control control, TextLayout layout, Point position, Func<int, CodeDecoration?> decorationAt)
    {
        CodeDecoration? decoration = null;
        if (position.Y >= 0 && position.Y <= layout.Height && position.X >= 0 && position.X <= layout.WidthIncludingTrailingWhitespace)
        {
            var hit = layout.HitTestPoint(position);
            if (hit.IsInside)
                decoration = decorationAt(hit.TextPosition);
        }
        if (ReferenceEquals(decoration, control.GetValue(ShownProperty)))
            return;
        control.SetValue(ShownProperty, decoration);
        ToolTip.SetTip(control, decoration?.ToolTip);
        ToolTip.SetIsOpen(control, decoration?.ToolTip is not null);
    }

    public static void Clear(Control control)
    {
        if (control.GetValue(ShownProperty) is null)
            return;
        control.SetValue(ShownProperty, null);
        ToolTip.SetIsOpen(control, false);
        ToolTip.SetTip(control, null);
    }

    internal static CodeDecoration? Shown(Control control) => control.GetValue(ShownProperty);
}
