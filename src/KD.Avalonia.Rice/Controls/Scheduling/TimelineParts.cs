using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace KD.Avalonia.Rice.Controls.Scheduling;

/// <summary>
/// The header of a timeline, drawn by itself: months over days, or quarters over weeks, and below them the number of bars
/// on each day. It scrolls sideways with the rows and stays when they scroll down.
/// </summary>
internal sealed class TimelineHeader : Control
{
    public const double RowHeight = 24;
    public const double StripHeight = 18;

    private readonly RiceResourceTimeline _owner;

    public TimelineHeader(RiceResourceTimeline owner)
    {
        _owner = owner;
        ClipToBounds = true;
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(0, 2 * RowHeight + (_owner.OverlapThreshold > 0 ? StripHeight : 0));

    public override void Render(DrawingContext context)
    {
        var (start, days) = _owner.VisibleRange;
        var width = _owner.DayWidth;
        if (width <= 0)
            return;
        var culture = CultureInfo.CurrentCulture;
        var offset = -_owner.ScrollOffset.X;
        var text = _owner.Foreground;
        var muted = _owner.Brush("RiceForegroundMutedBrush");
        var line = new Pen(_owner.Brush("RiceBorderBrush"));
        var first = Math.Max(0, (int)(-offset / width));
        var last = Math.Min(days - 1, (int)((Bounds.Width - offset) / width));
        FormattedText Format(string value, double size, IBrush? brush, FontWeight weight = FontWeight.Normal) =>
            new(value, culture, FlowDirection.LeftToRight, new Typeface(_owner.FontFamily, weight: weight), size, brush);

        // Months, or the quarters of a year. The name stays in sight while a part of its time is.
        var isYear = _owner.Scale == TimelineScale.Year;
        for (var day = start; day < start.AddDays(days);)
        {
            var next = isYear ? day.AddMonths(3) : new DateTime(day.Year, day.Month, 1).AddMonths(1);
            var from = offset + (day - start).Days * width;
            var to = offset + Math.Min(days, (next - start).Days) * width;
            if (to > 0 && from < Bounds.Width)
            {
                var name = Format(isYear ? RiceResourceTimeline.QuarterName(day) : day.ToString("Y", culture), 12, text, FontWeight.SemiBold);
                var x = Math.Max(from, 0) + 8;
                using (context.PushClip(new Rect(from, 0, to - from, RowHeight)))
                    context.DrawText(name, new Point(Math.Max(from + 8, Math.Min(x, to - name.Width - 8)), (RowHeight - name.Height) / 2));
                if (from > 0)
                    context.DrawLine(line, new Point(from + 0.5, 0), new Point(from + 0.5, RowHeight));
            }
            day = next;
        }
        context.DrawLine(line, new Point(0, RowHeight - 0.5), new Point(Bounds.Width, RowHeight - 0.5));

        // Days, or weeks where the days are too narrow for a number.
        if (width >= 18)
        {
            for (var d = first; d <= last; d++)
            {
                var date = start.AddDays(d);
                var cell = new Rect(offset + d * width, RowHeight, width, RowHeight);
                var isToday = date == DateTime.Today;
                var label = _owner.Scale == TimelineScale.Week
                    ? $"{culture.DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek)} {date.Day}"
                    : date.Day.ToString(culture);
                var kind = _owner.KindOf(date);
                var number = Format(label, 11.5, isToday ? _owner.Brush("RiceAccentForegroundBrush") : kind == SchedulerDayKind.Normal ? text : muted,
                    isToday ? FontWeight.SemiBold : FontWeight.Normal);
                if (isToday)
                {
                    var w = Math.Max(20, number.Width + 10);
                    context.DrawRectangle(_owner.Brush("RiceAccentBrush"), null,
                        new RoundedRect(new Rect(cell.Center.X - w / 2, cell.Y + 2, w, RowHeight - 4).Intersect(cell.Inflate(1)), 9));
                }
                context.DrawText(number, new Point(cell.Center.X - number.Width / 2, cell.Center.Y - number.Height / 2));
            }
        }
        else
        {
            for (var week = SchedulerLayout.StartOfWeek(start, _owner.FirstDayOfWeek); week < start.AddDays(days); week = week.AddDays(7))
            {
                var x = offset + (week - start).Days * width;
                if (x + 7 * width < 0 || x > Bounds.Width)
                    continue;
                // The week of a year that has its Thursday.
                var number = Format(TimelineLayout.WeekNumber(week, _owner.FirstDayOfWeek, culture).ToString(culture), 11, muted);
                if (x > 0)
                    context.DrawLine(line, new Point(x + 0.5, RowHeight), new Point(x + 0.5, 2 * RowHeight));
                if (number.Width < 7 * width)
                    context.DrawText(number, new Point(x + (7 * width - number.Width) / 2, RowHeight + (RowHeight - number.Height) / 2));
            }
        }

        if (_owner.OverlapThreshold > 0)
            DrawCounts(context, offset, width, first, last, Format);
        context.DrawLine(line, new Point(0, Bounds.Height - 0.5), new Point(Bounds.Width, Bounds.Height - 0.5));
    }

    private void DrawCounts(DrawingContext context, double offset, double width, int first, int last,
        Func<string, double, IBrush?, FontWeight, FormattedText> format)
    {
        const double top = 2 * RowHeight;
        var counts = _owner.Counts;
        var many = _owner.Brush("RiceTimelineOverlapBrush");
        var muted = _owner.Brush("RiceForegroundMutedBrush");
        for (var d = first; d <= last && d < counts.Length; d++)
        {
            if (counts[d] == 0)
                continue;
            var cell = new Rect(offset + d * width, top, width, StripHeight);
            var isMany = counts[d] >= _owner.OverlapThreshold;
            if (isMany)
                context.FillRectangle(many ?? Brushes.Transparent, cell);
            if (width < 14)
                continue;
            var number = format(counts[d].ToString(CultureInfo.CurrentCulture), 10.5, isMany ? _owner.Foreground : muted,
                isMany ? FontWeight.Bold : FontWeight.Normal);
            context.DrawText(number, new Point(cell.Center.X - number.Width / 2, cell.Center.Y - number.Height / 2));
        }
    }
}

/// <summary>What is behind the bars: rows, days off, the days with too many bars and the lines. Only the part in sight.</summary>
internal sealed class TimelineBackdrop : Control
{
    private readonly RiceResourceTimeline _owner;

    public TimelineBackdrop(RiceResourceTimeline owner)
    {
        _owner = owner;
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    public override void Render(DrawingContext context)
    {
        var (start, days) = _owner.VisibleRange;
        var width = _owner.DayWidth;
        var rows = _owner.Rows;
        if (width <= 0)
            return;
        // Arranged over the part in sight, so everything moves by its place.
        var (left, top) = (Bounds.X, Bounds.Y);
        var line = new Pen(_owner.Brush("RiceSchedulerGridBrush"));
        var alternate = _owner.Brush("RiceTimelineRowAltBrush");
        var (firstRow, lastRow) = TimelineLayout.RowsBetween(rows, top, top + Bounds.Height);
        for (var i = firstRow; i <= lastRow; i++)
            if (i % 2 == 1 && alternate is not null)
                context.FillRectangle(alternate, new Rect(0, rows[i].Top - top, Bounds.Width, rows[i].Height));

        var offHours = _owner.Brush("RiceSchedulerOffHoursBrush");
        var first = Math.Max(0, (int)(left / width));
        var last = Math.Min(days - 1, (int)((left + Bounds.Width) / width));
        for (var d = first; d <= last; d++)
        {
            var date = start.AddDays(d);
            var column = new Rect(d * width - left, 0, width, Bounds.Height);
            var shade = _owner.KindOf(date) switch
            {
                SchedulerDayKind.Holiday => _owner.Brush("RiceSchedulerHolidayBrush"),
                SchedulerDayKind.DayOff => offHours,
                _ => null,
            };
            if (shade is not null)
                context.FillRectangle(shade, column);
            if (_owner.OverlapThreshold > 0 && d < _owner.Counts.Length && _owner.Counts[d] >= _owner.OverlapThreshold
                && _owner.Brush("RiceTimelineOverlapBrush") is { } overlap)
                using (context.PushOpacity(0.55))
                    context.FillRectangle(overlap, column);
            // In a year only the weeks have lines.
            if (d > 0 && (width >= 12 || date.DayOfWeek == _owner.FirstDayOfWeek))
                context.DrawLine(line, new Point(Math.Round(column.X) + 0.5, 0), new Point(Math.Round(column.X) + 0.5, Bounds.Height));
        }
        for (var i = firstRow; i <= lastRow; i++)
            context.DrawLine(line, new Point(0, rows[i].Bottom - top - 0.5), new Point(Bounds.Width, rows[i].Bottom - top - 0.5));
    }
}

/// <summary>What is over the bars: the current time, the selected days and where a dragged bar would go.</summary>
internal sealed class TimelineOverlay : Control
{
    private readonly RiceResourceTimeline _owner;

    public TimelineOverlay(RiceResourceTimeline owner)
    {
        _owner = owner;
        IsHitTestVisible = false;
        ClipToBounds = true;
        ZIndex = 2;
    }

    public override void Render(DrawingContext context)
    {
        var (start, days) = _owner.VisibleRange;
        var width = _owner.DayWidth;
        if (width <= 0)
            return;
        var (left, top) = (Bounds.X, Bounds.Y);
        var now = (DateTime.Now - start).TotalDays;
        if (now >= 0 && now < days)
        {
            var x = Math.Round(now * width - left) + 0.5;
            context.DrawLine(new Pen(_owner.Brush("RiceSchedulerNowBrush"), 1.5), new Point(x, 0), new Point(x, Bounds.Height));
        }
        if (_owner.Marked is not var (row, from, to, label))
            return;
        var rect = new Rect((from - start).TotalDays * width - left + 1, row.Top - top + 2,
            Math.Max(2, (to - from).TotalDays * width - 2), row.Height - 4);
        context.DrawRectangle(_owner.Brush("RiceSchedulerSelectionBrush"), new Pen(_owner.Brush("RiceAccentBrush"), 1.5), new RoundedRect(rect, 5));
        if (label is null)
            return;
        var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(_owner.FontFamily), 11.5, _owner.Foreground);
        // Beside the pointer's row rather than under the dragged bar.
        var box = new Rect(Math.Clamp(rect.X, 0, Math.Max(0, Bounds.Width - text.Width - 12)),
            rect.Bottom + text.Height + 10 < Bounds.Height ? rect.Bottom + 4 : rect.Y - text.Height - 10, text.Width + 12, text.Height + 6);
        context.DrawRectangle(_owner.Brush("RiceSurfaceBrush"), new Pen(_owner.Brush("RiceBorderBrush")), new RoundedRect(box, 5));
        context.DrawText(text, box.Position + new Vector(6, 3));
    }
}

/// <summary>The rows with the bars in sight, inside the scroll viewer.</summary>
internal sealed class TimelineCanvas : Panel
{
    private readonly RiceResourceTimeline _owner;

    public TimelineCanvas(RiceResourceTimeline owner)
    {
        _owner = owner;
        Background = Brushes.Transparent;
        Backdrop = new TimelineBackdrop(owner);
        Overlay = new TimelineOverlay(owner);
        Children.Add(Backdrop);
        Children.Add(Overlay);
    }

    public TimelineBackdrop Backdrop { get; }

    public TimelineOverlay Overlay { get; }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
            child.Measure(child is RiceTimelineBarView { IsVisible: true, Placement: { } placement } ? _owner.PlaceOf(placement).Size : availableSize);
        return _owner.ContentSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var sight = new Rect((Point)_owner.ScrollOffset, _owner.SightSize);
        foreach (var child in Children)
        {
            if (child is RiceTimelineBarView { Placement: { } placement } bar)
            {
                if (bar.IsVisible)
                    bar.Arrange(_owner.PlaceOf(placement));
            }
            else
                child.Arrange(sight);
        }
        return finalSize;
    }
}

/// <summary>The names of the rows in sight, left of the bars; scrolls down with them and stays when they scroll sideways.</summary>
internal sealed class TimelineResourcePanel : Panel
{
    private readonly RiceResourceTimeline _owner;

    public TimelineResourcePanel(RiceResourceTimeline owner)
    {
        _owner = owner;
        ClipToBounds = true;
        Background = Brushes.Transparent;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
            if (child is TimelineResourceCell { Row: { } row })
                child.Measure(new Size(availableSize.Width, row.Height));
        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children)
            if (child is TimelineResourceCell { Row: { } row })
                child.Arrange(new Rect(0, row.Top - _owner.ScrollOffset.Y, finalSize.Width, row.Height));
        return finalSize;
    }
}

/// <summary>The name of a row. Pseudo class: <c>:alternate</c>.</summary>
internal sealed class TimelineResourceCell : ContentControl
{
    protected override Type StyleKeyOverride => typeof(TimelineResourceCell);

    public TimelineRow? Row { get; private set; }

    public void Update(TimelineRow row, bool alternate)
    {
        Row = row;
        if (!ReferenceEquals(Content, row.Resource))
            Content = row.Resource;
        PseudoClasses.Set(":alternate", alternate);
    }
}
