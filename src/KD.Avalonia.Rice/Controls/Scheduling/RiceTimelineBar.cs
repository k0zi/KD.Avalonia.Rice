using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;

namespace KD.Avalonia.Rice.Controls.Scheduling;

/// <summary>How a <see cref="RiceTimelineBar"/> is drawn.</summary>
public enum TimelineBarStyle
{
    Solid,

    /// <summary>With diagonal stripes, e.g. for what is not decided yet; told apart without its color too.</summary>
    Hatched,
}

/// <summary>
/// A bar of a <see cref="RiceResourceTimeline"/>: something a resource does, or is away for, from <see cref="Start"/> to
/// <see cref="End"/>. The end is exclusive: a bar of one day runs from midnight to the next midnight (an <see cref="End"/>
/// on the start works too). Changes show up at once; the timeline changes <see cref="Resource"/>, <see cref="Start"/> and
/// <see cref="End"/> when the bar is dragged. Keep your own data in <see cref="Tag"/>.
/// </summary>
public class RiceTimelineBar : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The item of <see cref="RiceResourceTimeline.ResourcesSource"/> whose row the bar is in; not shown when it is not there.</summary>
    public object? Resource { get => field; set => Set(ref field, value); }

    public string Title { get => field; set => Set(ref field, value); } = "";

    /// <summary>More text for the tooltip.</summary>
    public string? Description { get => field; set => Set(ref field, value); }

    public DateTime Start { get => field; set => Set(ref field, value); }

    public DateTime End { get => field; set => Set(ref field, value); }

    /// <summary>Color of the bar; null: the accent color.</summary>
    public IBrush? Color { get => field; set => Set(ref field, value); }

    public TimelineBarStyle Style { get => field; set => Set(ref field, value); }

    /// <summary>Cannot be dragged, even in a timeline that can be changed.</summary>
    public bool IsReadOnly { get => field; set => Set(ref field, value); }

    /// <summary>Your own data (e.g. the record the bar was made from).</summary>
    public object? Tag { get => field; set => Set(ref field, value); }

    /// <summary>The last day the bar is on (an end at midnight belongs to the day before).</summary>
    public DateTime LastDay => SchedulerLayout.LastDay(Start, End);

    /// <summary>The end, at least a day after the start when there is none.</summary>
    internal DateTime ShownEnd => End > Start ? End : Start.Date.AddDays(1);

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public override string ToString() => Title;
}
