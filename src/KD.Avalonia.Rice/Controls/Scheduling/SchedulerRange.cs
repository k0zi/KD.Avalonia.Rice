using Avalonia.Interactivity;

namespace KD.Avalonia.Rice.Controls.Scheduling;

/// <summary>The views the switch of a <see cref="RiceScheduler"/> offers.</summary>
[Flags]
public enum SchedulerViews
{
    None = 0,
    Month = 1,
    Week = 2,
    Day = 4,
    Year = 8,
    All = Month | Week | Day | Year,
}

/// <summary>What kind of day a calendar shades a day as.</summary>
public enum SchedulerDayKind
{
    /// <summary>A working day: no shade.</summary>
    Normal,

    /// <summary>A day off, like a weekend: shaded as the hours outside the working day.</summary>
    DayOff,

    /// <summary>A public holiday: in its own color.</summary>
    Holiday,
}

/// <summary>Days or a time span selected in a <see cref="RiceScheduler"/>; <see cref="End"/> is exclusive.</summary>
/// <param name="Start">The first day (midnight), or the start time.</param>
/// <param name="End">The midnight after the last day, or the end time.</param>
/// <param name="IsAllDay">Whole days; false: a time span within one day.</param>
public sealed record SchedulerRange(DateTime Start, DateTime End, bool IsAllDay)
{
    /// <summary>The last selected day.</summary>
    public DateTime LastDay => SchedulerLayout.LastDay(Start, End);

    internal bool ContainsDay(DateTime day) => IsAllDay && day >= Start.Date && day <= LastDay;
}

public class SchedulerRangeEventArgs(RoutedEvent routedEvent, SchedulerRange range) : RoutedEventArgs(routedEvent)
{
    public SchedulerRange Range { get; } = range;
}

public class SchedulerDayEventArgs(RoutedEvent routedEvent, DateTime date) : RoutedEventArgs(routedEvent)
{
    public DateTime Date { get; } = date;
}
