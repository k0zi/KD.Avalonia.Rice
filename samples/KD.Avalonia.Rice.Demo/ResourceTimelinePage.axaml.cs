using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Media;
using KD.Avalonia.Rice.Controls.Scheduling;
using KD.Avalonia.Rice.Notifications;

namespace KD.Avalonia.Rice.Demo;

public partial class ResourceTimelinePage : UserControl
{
    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#30A46C"));
    private static readonly IBrush Purple = new SolidColorBrush(Color.Parse("#8E4EC6"));
    private static readonly IBrush Orange = new SolidColorBrush(Color.Parse("#F76B15"));

    private readonly ObservableCollection<RiceTimelineBar> _bars = [];

    public ResourceTimelinePage()
    {
        InitializeComponent();
        TeamMember[] team =
        [
            new("Anna Berg", "Team lead"), new("Tom Reed", "Developer"), new("Mia Costa", "Developer"), new("Jonas Weiss", "Tester"),
            new("Ruth Cohen", "Team lead"), new("Leo Marin", "Developer"), new("Ines Duarte", "Developer"), new("Karl Holm", "Designer"),
        ];
        Add(team[0], 2, 5, "Vacation", Green);
        Add(team[1], 4, 3, "Vacation", Green);
        Add(team[1], 18, 5, "Vacation", Green, TimelineBarStyle.Hatched, "Not approved yet");
        Add(team[2], 5, 1, "Sick", Orange);
        Add(team[2], 12, 9, "Conference", Purple);
        Add(team[3], 9, 4, "Sick", Orange);
        Add(team[4], 15, 10, "Vacation", Green);
        Add(team[5], 11, 3, "Training", Purple);
        Add(team[5], 13, 4, "Vacation", Green, TimelineBarStyle.Hatched, "Not approved yet");
        Add(team[7], 22, 14, "Parental leave", null);
        _bars[^1].IsReadOnly = true;

        Timeline.ResourcesSource = team;
        Timeline.ItemsSource = _bars;
        Timeline.DayKindSelector = DemoHolidays.KindOf;
        Timeline.ItemChanged += (_, e) => ChangeInfo.Text = $"“{e.Item.Title}” of {e.Item.Resource}: {Days(e.Item.Start, e.Item.LastDay)}";
        Timeline.ItemActivated += (_, e) => RiceToast.ShowInfo(Days(e.Item.Start, e.Item.LastDay), $"{e.Item.Title}, {e.Item.Resource}");
        Timeline.RangeSelected += (_, e) =>
        {
            _bars.Add(new RiceTimelineBar { Resource = e.Resource, Title = "Vacation", Start = e.Start, End = e.End, Color = Green, Style = TimelineBarStyle.Hatched });
            ChangeInfo.Text = $"New request of {e.Resource}: {Days(e.Start, e.End.AddDays(-1))}";
        };
    }

    private static string Days(DateTime first, DateTime last) =>
        $"{first.ToString("d", CultureInfo.CurrentCulture)} – {last.ToString("d", CultureInfo.CurrentCulture)}";

    private void Add(TeamMember member, int day, int days, string title, IBrush? color, TimelineBarStyle style = TimelineBarStyle.Solid, string? description = null)
    {
        var start = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddDays(day - 1);
        _bars.Add(new RiceTimelineBar { Resource = member, Title = title, Start = start, End = start.AddDays(days), Color = color, Style = style, Description = description });
    }
}

public sealed record TeamMember(string Name, string Role)
{
    public override string ToString() => Name;
}

/// <summary>Days off for the calendars: weekends and the fixed holidays most of Europe shares.</summary>
internal static class DemoHolidays
{
    public static SchedulerDayKind KindOf(DateTime day) => (day.Month, day.Day) switch
    {
        (1, 1) or (5, 1) or (12, 25) or (12, 26) => SchedulerDayKind.Holiday,
        _ => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? SchedulerDayKind.DayOff : SchedulerDayKind.Normal,
    };
}
