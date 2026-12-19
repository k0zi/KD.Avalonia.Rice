using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Layout;
using KD.Avalonia.Rice.Controls.OrgCharts;
using KD.Avalonia.Rice.Notifications;

namespace KD.Avalonia.Rice.Demo;

public partial class OrgChartPage : UserControl
{
    public OrgChartPage()
    {
        InitializeComponent();
        var root = new OrgPerson("Helen Novak", "Managing director",
            new OrgPerson("Peter Lang", "Head of development",
                new OrgPerson("Anna Berg", "Team lead, desktop",
                    new OrgPerson("Tom Reed", "Developer"),
                    new OrgPerson("Mia Costa", "Developer"),
                    new OrgPerson("Jonas Weiss", "Tester")),
                new OrgPerson("Ruth Cohen", "Team lead, server",
                    new OrgPerson("Leo Marin", "Developer"),
                    new OrgPerson("Ines Duarte", "Developer"))),
            new OrgPerson("Sofia Rossi", "Head of design",
                new OrgPerson("Karl Holm", "Product designer"),
                new OrgPerson("Nora Quinn", "Illustrator")),
            new OrgPerson("Omar Haddad", "Head of finance",
                new OrgPerson("Eva Lind", "Controller"),
                new OrgPerson("Paul Meyer", "Accountant")));

        Chart.ItemsSource = new ObservableCollection<OrgPerson> { root };
        Chart.LeafLayout = OrgChartLeafLayout.Stacked;
        Chart.NodeMoved += (_, e) =>
        {
            // The chart only asks: moving the record is up to the application.
            var (person, from, to) = ((OrgPerson)e.Item, (OrgPerson)e.OldParent, (OrgPerson)e.NewParent);
            from.Reports.Remove(person);
            to.Reports.Add(person);
            ChangeInfo.Text = $"{person.Name} now reports to {to.Name}";
        };
        Chart.NodeActivated += (_, e) => RiceToast.ShowInfo(((OrgPerson)e.Item).Title, ((OrgPerson)e.Item).Name);
        OrientationSwitch.SelectionChanged += (_, _) =>
        {
            Chart.Orientation = OrientationSwitch.SelectedIndex == 1 ? Orientation.Horizontal : Orientation.Vertical;
            StackedBox.IsEnabled = Chart.Orientation == Orientation.Vertical;
        };
        StackedBox.IsCheckedChanged += (_, _) =>
            Chart.LeafLayout = StackedBox.IsChecked == true ? OrgChartLeafLayout.Stacked : OrgChartLeafLayout.Spread;
        ExpandButton.Click += (_, _) => Chart.ExpandAll();
        CollapseButton.Click += (_, _) => Chart.CollapseAll(2);
    }
}

public sealed class OrgPerson(string name, string title, params OrgPerson[] reports) : INotifyPropertyChanged
{
    private bool _isExpanded = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; } = name;

    public string Title { get; } = title;

    public string Initials { get; } = string.Concat(name.Split(' ').Select(part => part[0]));

    public ObservableCollection<OrgPerson> Reports { get; } = [.. reports];

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            _isExpanded = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
        }
    }

    public override string ToString() => $"{Name}, {Title}";
}
