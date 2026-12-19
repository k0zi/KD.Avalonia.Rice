using System.Globalization;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Media;

namespace KD.Avalonia.Rice.Controls.Scheduling;

/// <summary>
/// A bar of a <see cref="RiceResourceTimeline"/> on screen (<c>Content</c> is the title), made by the timeline for the bars
/// in sight and used again for others. Pseudo classes: <c>:selected</c>, <c>:hatched</c>, <c>:dragging</c>,
/// <c>:continues-before</c> / <c>:continues-after</c> (it goes on outside the time shown).
/// </summary>
[PseudoClasses(":selected", ":hatched", ":dragging", ":continues-before", ":continues-after")]
public class RiceTimelineBarView : ContentControl
{
    public static readonly StyledProperty<IBrush?> BarBrushProperty =
        AvaloniaProperty.Register<RiceTimelineBarView, IBrush?>(nameof(BarBrush));

    /// <summary>The <see cref="RiceTimelineBar.Color"/> of the bar, else the accent (set by the theme).</summary>
    public IBrush? BarBrush
    {
        get => GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceTimelineBarView);

    internal RiceResourceTimeline? Timeline { get; init; }

    internal TimelinePlacement? Placement { get; private set; }

    internal RiceTimelineBar? Bar => Placement?.Bar;

    internal bool IsSelected { get; private set; }

    internal void Update(TimelinePlacement placement, bool selected, bool dragging)
    {
        var bar = placement.Bar;
        Placement = placement;
        IsSelected = selected;
        if (!Equals(Content, bar.Title))
            Content = bar.Title;
        if (bar.Color is { } color)
            BarBrush = color;
        else
            ClearValue(BarBrushProperty);
        PseudoClasses.Set(":selected", selected);
        PseudoClasses.Set(":dragging", dragging);
        PseudoClasses.Set(":hatched", bar.Style == TimelineBarStyle.Hatched);
        PseudoClasses.Set(":continues-before", placement.ContinuesBefore);
        PseudoClasses.Set(":continues-after", placement.ContinuesAfter);
        ToolTip.SetTip(this, $"{bar.Title}\n{Describe(bar)}{(bar.Description is { Length: > 0 } more ? "\n" + more : "")}");
    }

    /// <summary>"10/12/2026 – 10/16/2026", with the times when the bar is not made of whole days.</summary>
    internal static string Describe(RiceTimelineBar bar) => Describe(bar.Start, bar.ShownEnd);

    internal static string Describe(DateTime start, DateTime end)
    {
        var culture = CultureInfo.CurrentCulture;
        if (start.TimeOfDay != default || end.TimeOfDay != default)
            return $"{start.ToString("g", culture)} – {(end.Date == start.Date ? end.ToString("t", culture) : end.ToString("g", culture))}";
        var last = SchedulerLayout.LastDay(start, end);
        return last == start ? start.ToString("d", culture) : $"{start.ToString("d", culture)} – {last.ToString("d", culture)}";
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new BarPeer(this);

    private sealed class BarPeer(RiceTimelineBarView owner) : ContentControlAutomationPeer(owner), ISelectionItemProvider, IInvokeProvider
    {
        private RiceTimelineBarView View => (RiceTimelineBarView)Owner;

        public bool IsSelected => View.IsSelected;

        public ISelectionProvider? SelectionContainer => null;

        public void Select() => View.Timeline?.SelectedItem = View.Bar;

        public void AddToSelection() => Select();

        public void RemoveFromSelection()
        {
            if (IsSelected)
                View.Timeline?.SelectedItem = null;
        }

        public void Invoke()
        {
            if (View.Bar is { } bar)
                View.Timeline?.Activate(bar);
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

        protected override string? GetNameCore() => View.Bar is { } bar ? $"{bar.Resource}, {bar.Title}, {Describe(bar)}" : null;

        protected override bool IsContentElementCore() => true;

        protected override bool IsControlElementCore() => true;
    }
}

/// <summary>The diagonal stripes of a hatched bar.</summary>
internal sealed class TimelineHatch : Control
{
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<TimelineHatch, IBrush?>(nameof(Stroke));

    static TimelineHatch() => AffectsRender<TimelineHatch>(StrokeProperty);

    public TimelineHatch() => ClipToBounds = true;

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        const double step = 9;
        var pen = new Pen(Stroke, 2.5);
        var height = Bounds.Height;
        for (var x = -height; x < Bounds.Width; x += step)
            context.DrawLine(pen, new Point(x, height), new Point(x + height, 0));
    }
}
