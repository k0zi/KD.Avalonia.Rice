using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Controls.OrgCharts;

namespace KD.Avalonia.Rice.Headless.Tests;

public class OrgChartViewTests
{
    public sealed class Unit(string name, params Unit[] below) : INotifyPropertyChanged
    {
        public string Name { get; } = name;

        public ObservableCollection<Unit> Below { get; } = [.. below];

        public bool IsOpen
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsOpen)));
            }
        } = true;

        public event PropertyChangedEventHandler? PropertyChanged;

        public override string ToString() => Name;
    }

    private static (Window Window, RiceOrgChart Chart) Open(Unit root, Action<RiceOrgChart>? setup = null)
    {
        var chart = new RiceOrgChart
        {
            ItemsSource = new ObservableCollection<Unit> { root },
            ChildrenBinding = new Binding(nameof(Unit.Below)),
            IsExpandedBinding = new Binding(nameof(Unit.IsOpen)),
            NodeTemplate = new FuncDataTemplate<Unit>((u, _) => new TextBlock { Text = u?.Name }),
            IsAnimated = false,
            NodeWidth = 120,
            NodeHeight = 44,
        };
        setup?.Invoke(chart);
        var window = new RiceWindow { Width = 900, Height = 600, Content = chart };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, chart);
    }

    //            ceo
    //   dev               sales
    //  anna bela          cili
    private static Unit Company() => new("ceo", new Unit("dev", new Unit("anna"), new Unit("bela")), new Unit("sales", new Unit("cili")));

    private static Unit Large(int depth, int width, string name = "u") =>
        new(name, depth == 0 ? [] : [.. Enumerable.Range(0, width).Select(i => Large(depth - 1, width, $"{name}{i}"))]);

    private static Unit Find(Unit root, string name) =>
        root.Name == name ? root : root.Below.Select(b => Find(b, name)).FirstOrDefault(u => u is not null)!;

    private static Point PointOf(Window window, RiceOrgChart chart, string name)
    {
        var card = chart.Cards.Single(c => c.Node!.Item.ToString() == name);
        return card.TranslatePoint(new Point(10, 10), window)!.Value;
    }

    private static void Drag(Window window, Point from, Point to)
    {
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + (to - from) / 2);
        window.MouseMove(to);
        window.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void Only_cards_in_sight_exist_and_are_used_again()
    {
        var (window, chart) = Open(Large(5, 5)); // 3906 cards
        Assert.Equal(3906, chart.VisibleNodes.Count);
        Assert.InRange(chart.Cards.Count(), 1, 60);

        for (var i = 0; i < 20; i++)
            window.MouseWheel(new Point(400, 300), new Vector(-10, -1));
        Dispatcher.UIThread.RunJobs();

        Assert.InRange(chart.GetVisualDescendants().OfType<RiceOrgChartNode>().Count(), 1, 150);
        Assert.All(chart.Cards, c => Assert.Equal(c.Node!.Item, c.Content));
        window.Close();
    }

    [AvaloniaFact]
    public void Bringing_an_item_into_view_opens_the_branches_above_it()
    {
        var root = Large(4, 4);
        var (window, chart) = Open(root);
        chart.CollapseAll();
        Dispatcher.UIThread.RunJobs();
        Assert.Single(chart.VisibleNodes);
        Assert.False(root.IsOpen);

        var target = Find(root, "u3210");
        chart.BringIntoView(target);
        Dispatcher.UIThread.RunJobs();

        Assert.True(root.IsOpen && Find(root, "u321").IsOpen);
        Assert.False(Find(root, "u0").IsOpen);
        var place = chart.ToViewport(chart.NodeOf(target)!.Bounds);
        Assert.True(new Rect(chart.Bounds.Size).Contains(place), place.ToString());
        Assert.Contains(chart.Cards, c => c.Content == target);
        window.Close();
    }

    [AvaloniaFact]
    public void The_chart_follows_the_data()
    {
        var root = Company();
        var (window, chart) = Open(root);
        Assert.Equal(6, chart.VisibleNodes.Count);

        Find(root, "sales").Below.Add(new Unit("denes"));
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(chart.VisibleNodes, n => n.Item.ToString() == "denes");

        Find(root, "dev").IsOpen = false;
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(chart.VisibleNodes, n => n.Item.ToString() == "anna");

        ((ObservableCollection<Unit>)chart.ItemsSource!).Clear();
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(chart.Cards);
        window.Close();
    }

    [AvaloniaFact]
    public void The_button_of_a_card_closes_the_branch_and_the_card_stays()
    {
        var root = Company();
        var (window, chart) = Open(root);
        var dev = chart.Cards.Single(c => c.Content == Find(root, "dev"));
        var before = dev.TranslatePoint(default, window)!.Value;
        var button = dev.GetVisualDescendants().OfType<Button>().Single();
        Assert.Equal("−", button.Content);
        var point = button.TranslatePoint(new Rect(button.Bounds.Size).Center, window)!.Value;

        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.False(Find(root, "dev").IsOpen);
        Assert.Equal("+2", button.Content);
        Assert.Equal(before, dev.TranslatePoint(default, window)!.Value);
        Assert.Null(chart.SelectedItem);
        window.Close();
    }

    [AvaloniaFact]
    public void Cards_slide_to_their_places()
    {
        var root = Company();
        var (window, chart) = Open(root, c => c.IsAnimated = true);
        var sales = chart.NodeOf(Find(root, "sales"))!;
        var place = sales.Shown;

        chart.Toggle(chart.NodeOf(Find(root, "dev"))!);
        Dispatcher.UIThread.RunJobs();
        Assert.NotEqual(sales.Bounds, sales.Shown);

        var limit = DateTime.UtcNow.AddSeconds(5);
        while (sales.Shown != sales.Bounds && DateTime.UtcNow < limit)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }
        Assert.Equal(sales.Bounds, sales.Shown);
        Assert.NotEqual(place, sales.Shown);
        window.Close();
    }

    [AvaloniaFact]
    public void Dragging_a_card_onto_another_one_moves_it_there()
    {
        var root = Company();
        var (window, chart) = Open(root, c => c.CanMoveNodes = true);
        var log = new List<string>();
        var cancel = true;
        chart.NodeMoving += (_, e) =>
        {
            log.Add($"moving {e.Item} to {e.NewParent}");
            e.Cancel = cancel;
        };
        chart.NodeMoved += (_, e) => log.Add($"moved {e.Item} from {e.OldParent} to {e.NewParent}");

        Drag(window, PointOf(window, chart, "anna"), PointOf(window, chart, "sales"));
        Assert.Equal(["moving anna to sales"], log);

        cancel = false;
        Drag(window, PointOf(window, chart, "anna"), PointOf(window, chart, "sales"));
        Assert.Equal("moved anna from dev to sales", log[^1]);
        Assert.Equal(2, Find(root, "dev").Below.Count); // the application changes the data

        log.Clear();
        Drag(window, PointOf(window, chart, "dev"), PointOf(window, chart, "anna")); // below itself
        Drag(window, PointOf(window, chart, "anna"), PointOf(window, chart, "dev")); // where it is
        Drag(window, PointOf(window, chart, "anna"), PointOf(window, chart, "bela") + new Point(0, 120)); // beside the cards
        Drag(window, PointOf(window, chart, "ceo"), PointOf(window, chart, "bela")); // the top card
        Assert.Empty(log);
        window.Close();
    }

    [AvaloniaFact]
    public void Dragging_moves_the_chart_when_cards_stay()
    {
        var (window, chart) = Open(Company());
        var raised = false;
        chart.NodeMoving += (_, _) => raised = true;
        var before = PointOf(window, chart, "anna");

        Drag(window, before, before + new Point(70, 40));

        Assert.Equal(before + new Point(70, 40), PointOf(window, chart, "anna"));
        Assert.False(raised);
        Assert.Null(chart.SelectedItem);
        window.Close();
    }

    [AvaloniaFact]
    public void The_keyboard_walks_through_the_tree()
    {
        var root = Company();
        var (window, chart) = Open(root, c => c.CanMoveNodes = true);
        var activated = new List<object>();
        chart.NodeActivated += (_, e) => activated.Add(e.Item);
        OrgChartNodeMovedEventArgs? moved = null;
        chart.NodeMoved += (_, e) => moved = e;
        chart.Focus();

        string? Selected() => chart.SelectedItem?.ToString();
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("ceo", Selected());
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("dev", Selected());
        Press(window, PhysicalKey.ArrowRight);
        Press(window, PhysicalKey.ArrowRight);
        Assert.Equal("sales", Selected());
        Press(window, PhysicalKey.NumPadSubtract);
        Assert.False(Find(root, "sales").IsOpen);
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("sales", Selected());
        Press(window, PhysicalKey.NumPadAdd);
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("cili", Selected());
        Press(window, PhysicalKey.Enter);
        Assert.Equal("cili", Assert.Single(activated).ToString());

        Press(window, PhysicalKey.X, RawInputModifiers.Control);
        Press(window, PhysicalKey.Home);
        Assert.Equal("ceo", Selected());
        Press(window, PhysicalKey.V, RawInputModifiers.Control);
        Assert.Equal(("cili", "sales", "ceo"), (moved!.Item.ToString(), moved.OldParent.ToString(), moved.NewParent.ToString()));
        window.Close();
    }

    [AvaloniaFact]
    public void Arrow_keys_follow_a_stack_and_the_orientation()
    {
        var root = Company();
        var (window, chart) = Open(root, c => c.LeafLayout = OrgChartLeafLayout.Stacked);
        chart.Focus();
        chart.SelectedItem = Find(root, "anna");
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("bela", chart.SelectedItem.ToString());
        Press(window, PhysicalKey.ArrowUp);
        Press(window, PhysicalKey.ArrowUp);
        Assert.Equal("dev", chart.SelectedItem.ToString());

        chart.Orientation = Orientation.Horizontal;
        Dispatcher.UIThread.RunJobs();
        Press(window, PhysicalKey.ArrowRight);
        Assert.Equal("anna", chart.SelectedItem.ToString());
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("bela", chart.SelectedItem.ToString());
        Press(window, PhysicalKey.ArrowLeft);
        Assert.Equal("dev", chart.SelectedItem.ToString());
        window.Close();
    }

    [AvaloniaFact]
    public void The_wheel_zooms_around_the_pointer()
    {
        var (window, chart) = Open(Company());
        var anna = PointOf(window, chart, "anna");
        var card = chart.Cards.Single(c => c.Content!.ToString() == "anna");

        window.MouseWheel(anna, new Vector(0, 2), RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1.15 * 1.15, chart.Zoom, 3);
        var after = card.TranslatePoint(new Point(10, 10), window)!.Value;
        Assert.True(Math.Abs(after.X - anna.X) < 1.5 && Math.Abs(after.Y - anna.Y) < 1.5, $"{anna} {after}");

        chart.Zoom = 50;
        Assert.Equal(RiceOrgChart.MaxZoom, chart.Zoom);
        chart.ZoomToFit();
        Dispatcher.UIThread.RunJobs();
        Assert.All(chart.VisibleNodes, n => Assert.True(new Rect(chart.Bounds.Size).Contains(chart.ToViewport(n.Bounds))));
        window.Close();
    }

    [AvaloniaFact]
    public void Clicks_select_and_open()
    {
        var root = Company();
        var (window, chart) = Open(root);
        object? activated = null;
        chart.NodeActivated += (_, e) => activated = e.Item;
        var point = PointOf(window, chart, "bela");
        for (var i = 0; i < 2; i++)
        {
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
        }
        Assert.Equal("bela", chart.SelectedItem?.ToString());
        Assert.Equal("bela", activated?.ToString());
        window.Close();
    }

    [AvaloniaFact]
    public void Cards_tell_a_screen_reader_their_name_and_state()
    {
        var root = Company();
        var (window, chart) = Open(root);
        var card = chart.Cards.Single(c => c.Content == Find(root, "dev"));
        var peer = ControlAutomationPeer.CreatePeerForElement(card);

        Assert.Equal("dev", peer.GetName());
        Assert.Equal(AutomationControlType.TreeItem, peer.GetAutomationControlType());
        Assert.Equal(ExpandCollapseState.Expanded, ((IExpandCollapseProvider)peer).ExpandCollapseState);
        ((IExpandCollapseProvider)peer).Collapse();
        ((ISelectionItemProvider)peer).Select();
        Assert.False(Find(root, "dev").IsOpen);
        Assert.Equal(Find(root, "dev"), chart.SelectedItem);
        window.Close();
    }

    [AvaloniaFact]
    public void A_tree_template_gives_the_children_and_a_large_card_makes_all_larger()
    {
        var root = Company();
        var (window, chart) = Open(root, c =>
        {
            c.ChildrenBinding = null;
            c.NodeTemplate = new FuncTreeDataTemplate<Unit>((u, _) => new Border { Width = u?.Name == "ceo" ? 200 : 60, Height = 30 }, u => u.Below);
            c.NodeWidth = c.NodeHeight = double.NaN;
        });

        Assert.Equal(6, chart.VisibleNodes.Count);
        Assert.Single(chart.VisibleNodes.Select(n => n.Bounds.Size).Distinct());
        Assert.InRange(chart.VisibleNodes[0].Bounds.Width, 200, 240);
        window.Close();
    }

    [AvaloniaFact]
    public void The_half_of_the_button_below_the_card_can_be_clicked()
    {
        var root = Company();
        var (window, chart) = Open(root);
        var card = chart.Cards.Single(c => c.Content == Find(root, "dev"));
        var below = card.TranslatePoint(new Point(card.Bounds.Width / 2, card.Bounds.Height + 6), window)!.Value;

        window.MouseDown(below, MouseButton.Left);
        window.MouseUp(below, MouseButton.Left);

        Assert.False(Find(root, "dev").IsOpen);
        window.Close();
    }

    [AvaloniaFact]
    public void Space_opens_and_closes_the_selected_card()
    {
        var root = Company();
        var (window, chart) = Open(root, c => c.SelectedItem = Find(root, "dev"));
        chart.Focus();

        Press(window, PhysicalKey.Space);
        Assert.False(Find(root, "dev").IsOpen);
        Press(window, PhysicalKey.Space);
        Assert.True(Find(root, "dev").IsOpen);
        window.Close();
    }
}
