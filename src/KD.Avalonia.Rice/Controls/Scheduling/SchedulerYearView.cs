using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace KD.Avalonia.Rice.Controls.Scheduling;

/// <summary>The twelve small months of the year view: four, three, two or one beside each other, as many as fit.</summary>
internal sealed class SchedulerYearPanel : Panel
{
    public const double MinMonthWidth = 210;

    private const double Gap = 16;

    public static int Columns(double width) =>
        double.IsInfinity(width) ? 4 : (int)Math.Clamp(Math.Floor((width + Gap) / (MinMonthWidth + Gap)), 1, 4);

    protected override Size MeasureOverride(Size availableSize)
    {
        var columns = Columns(availableSize.Width);
        var width = double.IsInfinity(availableSize.Width) ? MinMonthWidth : (availableSize.Width - (columns - 1) * Gap) / columns;
        foreach (var child in Children)
            child.Measure(new Size(Math.Max(0, width), double.PositiveInfinity));
        var rows = (Children.Count + columns - 1) / columns;
        return new Size(0, rows * SchedulerMiniMonth.MinHeightOfMonth + Math.Max(0, rows - 1) * Gap);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = Columns(finalSize.Width);
        var rows = Math.Max(1, (Children.Count + columns - 1) / columns);
        var width = Math.Max(0, (finalSize.Width - (columns - 1) * Gap) / columns);
        var height = Math.Max(0, (finalSize.Height - (rows - 1) * Gap) / rows);
        for (var i = 0; i < Children.Count; i++)
            Children[i].Arrange(new Rect(i % columns * (width + Gap), i / columns * (height + Gap), width, height));
        return finalSize;
    }
}

/// <summary>
/// One month of the year view, drawn by itself (a year has too many days for a control each): the day numbers, a band
/// in the color of the all day events, up to three stripes for the events of a day and the selection.
/// </summary>
internal sealed class SchedulerMiniMonth : Control
{
    private const double TitleHeight = 24;
    private const double WeekdayHeight = 18;
    private const double MinCellHeight = 25;
    public const double MinHeightOfMonth = TitleHeight + WeekdayHeight + SchedulerLayout.MonthWeeks * MinCellHeight;

    private readonly RiceScheduler _owner;
    private readonly DateTime _first;
    private readonly DateTime _gridStart;
    private readonly int _days;
    private readonly IReadOnlyList<DayMarks> _marks;
    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);

    private DateTime? _hovered;
    private (DateTime First, DateTime Last)? _selection;

    /// <param name="owner">The calendar.</param>
    /// <param name="first">The first of the month.</param>
    /// <param name="marks">The events of the days of the month.</param>
    public SchedulerMiniMonth(RiceScheduler owner, DateTime first, IReadOnlyList<DayMarks> marks)
    {
        _owner = owner;
        _first = first;
        _days = DateTime.DaysInMonth(first.Year, first.Month);
        _gridStart = SchedulerLayout.StartOfWeek(first, owner.FirstDayOfWeek);
        _marks = marks;
        AutomationProperties.SetName(this, first.ToString("Y", CultureInfo.CurrentCulture));
    }

    public DateTime Month => _first;

    /// <summary>The day at a point; null outside the days of the month.</summary>
    public DateTime? DateAt(Point point)
    {
        var y = point.Y - TitleHeight - WeekdayHeight;
        if (point.X < 0 || point.X >= Bounds.Width || y < 0 || y >= Bounds.Height - TitleHeight - WeekdayHeight)
            return null;
        var column = Math.Min(6, (int)(point.X / (Bounds.Width / 7)));
        var row = Math.Min(SchedulerLayout.MonthWeeks - 1, (int)(y / CellHeight));
        var date = _gridStart.AddDays(row * 7 + column);
        return date.Month == _first.Month ? date : null;
    }

    public bool IsTitle(Point point) => point.X >= 0 && point.X < Bounds.Width && point.Y >= 0 && point.Y < TitleHeight;

    /// <summary>Redraws the month when the part of the selection in it changed.</summary>
    public void UpdateSelection()
    {
        (DateTime First, DateTime Last)? selection = null;
        if (_owner.ShownRange is { IsAllDay: true } range)
        {
            var monthEnd = _first.AddDays(_days - 1);
            var first = range.Start.Date > _first ? range.Start.Date : _first;
            var last = range.LastDay < monthEnd ? range.LastDay : monthEnd;
            if (first <= last)
                selection = (first, last);
        }
        if (selection == _selection)
            return;
        _selection = selection;
        InvalidateVisual();
    }

    private double CellHeight => Math.Max(1, (Bounds.Height - TitleHeight - WeekdayHeight) / SchedulerLayout.MonthWeeks);

    internal Rect CellOf(DateTime date)
    {
        var index = (date - _gridStart).Days;
        return new Rect(index % 7 * Bounds.Width / 7, TitleHeight + WeekdayHeight + index / 7 * CellHeight, Bounds.Width / 7, CellHeight);
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, MinHeightOfMonth);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        Cursor = IsTitle(point) ? HandCursor : null;
        Hover(DateAt(point));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hover(null);
    }

    private void Hover(DateTime? date)
    {
        if (date == _hovered)
            return;
        _hovered = date;
        var titles = date is { } day ? _marks[day.Day - 1].Titles : [];
        ToolTip.SetTip(this, titles.Count == 0 ? null : string.Join("\n", titles));
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        // The whole month takes the pointer, not only what is drawn.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var culture = CultureInfo.CurrentCulture;
        var text = _owner.Foreground;
        var muted = _owner.Brush("RiceForegroundMutedBrush");
        var title = _owner.Text(culture.DateTimeFormat.GetMonthName(_first.Month), 14, text, FontWeight.SemiBold);
        context.DrawText(title, new Point(6, (TitleHeight - title.Height) / 2));
        var cellWidth = Bounds.Width / 7;
        for (var c = 0; c < 7; c++)
        {
            var name = _owner.Text(culture.DateTimeFormat.ShortestDayNames[((int)_owner.FirstDayOfWeek + c) % 7], 10, muted);
            context.DrawText(name, new Point(c * cellWidth + (cellWidth - name.Width) / 2, TitleHeight + (WeekdayHeight - name.Height) / 2));
        }

        var accent = _owner.Brush("RiceAccentBrush");
        for (var d = 0; d < _days; d++)
        {
            var date = _first.AddDays(d);
            var cell = CellOf(date);
            var marks = _marks[d];
            var shade = _owner.KindOf(date) switch
            {
                SchedulerDayKind.Holiday => _owner.Brush("RiceSchedulerHolidayBrush"),
                SchedulerDayKind.DayOff => _owner.Brush("RiceSchedulerOffHoursBrush"),
                _ => null,
            };
            if (shade is not null)
                context.FillRectangle(shade, cell);
            if (marks.Fill is { } fill)
            {
                // Neighbouring days of the same event touch, so a longer absence is one band.
                var start = fill.FirstDay == date || cell.X < 1 ? 4 : 0;
                var end = fill.LastDay == date || cell.Right > Bounds.Width - 1 ? 4 : 0;
                var band = new Rect(cell.X + (start > 0 ? 1 : 0), cell.Y + 2, cell.Width - (start > 0 ? 1 : 0) - (end > 0 ? 1 : 0), cell.Height - 4);
                using (context.PushOpacity(0.28))
                    context.DrawRectangle(fill.Color ?? accent, null, new RoundedRect(band, start, end, end, start));
            }
            if (date == _hovered)
                context.DrawRectangle(_owner.Brush("RiceHoverBrush"), null, new RoundedRect(cell.Deflate(1), 4));

            var stripesHeight = marks.Events.Count > 0 ? 6 : 0;
            var isToday = date == DateTime.Today;
            var number = _owner.Text(date.Day.ToString(culture), 11.5, isToday ? _owner.Brush("RiceAccentForegroundBrush") : text,
                isToday ? FontWeight.SemiBold : FontWeight.Normal);
            var center = new Point(cell.Center.X, cell.Y + (cell.Height - stripesHeight) / 2);
            if (isToday)
                context.DrawEllipse(accent, null, center, 9.5, 9.5);
            context.DrawText(number, new Point(center.X - number.Width / 2, center.Y - number.Height / 2));
            DrawStripes(context, marks, cell, accent, muted);
        }
        DrawSelection(context, accent);
    }

    // Up to three short stripes side by side under the number; a "+" after them stands for the rest.
    private static void DrawStripes(DrawingContext context, DayMarks marks, Rect cell, IBrush? accent, IBrush? muted)
    {
        if (marks.Events.Count == 0)
            return;
        const double gap = 2, plus = 5;
        var room = cell.Width - 8 - (marks.HasMore ? plus + gap : 0);
        var width = Math.Min(7, (room - (marks.Events.Count - 1) * gap) / marks.Events.Count);
        var total = marks.Events.Count * width + (marks.Events.Count - 1) * gap + (marks.HasMore ? plus + gap : 0);
        var x = cell.Center.X - total / 2;
        var y = cell.Bottom - 6;
        foreach (var e in marks.Events)
        {
            context.DrawRectangle(e.Color ?? accent, null, new RoundedRect(new Rect(x, y, Math.Max(1, width), 3), 1.5));
            x += width + gap;
        }
        if (!marks.HasMore)
            return;
        var pen = new Pen(muted, 1.2);
        context.DrawLine(pen, new Point(x, y + 1.5), new Point(x + plus, y + 1.5));
        context.DrawLine(pen, new Point(x + plus / 2, y + 1.5 - plus / 2), new Point(x + plus / 2, y + 1.5 + plus / 2));
    }

    private void DrawSelection(DrawingContext context, IBrush? accent)
    {
        if (_selection is not var (first, last))
            return;
        var fill = _owner.Brush("RiceSchedulerSelectionBrush");
        while (first <= last)
        {
            // One frame per week.
            var weekEnd = SchedulerLayout.StartOfWeek(first, _owner.FirstDayOfWeek).AddDays(6);
            var to = last < weekEnd ? last : weekEnd;
            var rect = CellOf(first).Union(CellOf(to)).Deflate(new Thickness(0.5, 1.5));
            context.DrawRectangle(fill, new Pen(accent), new RoundedRect(rect, 4));
            first = to.AddDays(1);
        }
    }
}
