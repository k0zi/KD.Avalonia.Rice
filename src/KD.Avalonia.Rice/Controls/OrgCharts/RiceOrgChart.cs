using System.Collections;
using System.Collections.Specialized;
using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.GestureRecognizers;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Metadata;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace KD.Avalonia.Rice.Controls.OrgCharts;

/// <summary>
/// An organization chart: a card per item (<see cref="NodeTemplate"/>) with lines to the ones below it. The wheel and
/// dragging move it, Ctrl + wheel (or two fingers) zooms, the button of a card hides what is below. Only the cards in sight
/// exist, so it holds thousands of them.
/// <para>
/// With <see cref="CanMoveNodes"/> a card is dragged below another one. The chart does not change the data: it raises
/// <see cref="NodeMoving"/> and <see cref="NodeMoved"/> and follows the collections of the items.
/// </para>
/// </summary>
[TemplatePart(PartViewport, typeof(Panel))]
[TemplatePart(PartZoomInButton, typeof(Button))]
[TemplatePart(PartZoomOutButton, typeof(Button))]
[TemplatePart(PartZoomToFitButton, typeof(Button))]
[TemplatePart(PartResetZoomButton, typeof(Button))]
public class RiceOrgChart : TemplatedControl
{
    public const string PartViewport = "PART_Viewport";
    public const string PartZoomInButton = "PART_ZoomInButton";
    public const string PartZoomOutButton = "PART_ZoomOutButton";
    public const string PartZoomToFitButton = "PART_ZoomToFitButton";
    public const string PartResetZoomButton = "PART_ResetZoomButton";

    public const double MinZoom = 0.2;
    public const double MaxZoom = 2;

    /// <summary>Width of the widest card that takes its width from its content.</summary>
    internal const double MaxContentWidth = 320;

    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<RiceOrgChart, IEnumerable?>(nameof(ItemsSource));

    public static readonly StyledProperty<IDataTemplate?> NodeTemplateProperty =
        AvaloniaProperty.Register<RiceOrgChart, IDataTemplate?>(nameof(NodeTemplate));

    public static readonly StyledProperty<object?> SelectedItemProperty =
        AvaloniaProperty.Register<RiceOrgChart, object?>(nameof(SelectedItem), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<Orientation> OrientationProperty =
        AvaloniaProperty.Register<RiceOrgChart, Orientation>(nameof(Orientation), Orientation.Vertical);

    public static readonly StyledProperty<OrgChartLeafLayout> LeafLayoutProperty =
        AvaloniaProperty.Register<RiceOrgChart, OrgChartLeafLayout>(nameof(LeafLayout));

    public static readonly StyledProperty<double> HorizontalSpacingProperty =
        AvaloniaProperty.Register<RiceOrgChart, double>(nameof(HorizontalSpacing), 24);

    public static readonly StyledProperty<double> VerticalSpacingProperty =
        AvaloniaProperty.Register<RiceOrgChart, double>(nameof(VerticalSpacing), 48);

    public static readonly StyledProperty<double> NodeWidthProperty =
        AvaloniaProperty.Register<RiceOrgChart, double>(nameof(NodeWidth), double.NaN);

    public static readonly StyledProperty<double> NodeHeightProperty =
        AvaloniaProperty.Register<RiceOrgChart, double>(nameof(NodeHeight), double.NaN);

    public static readonly StyledProperty<double> ZoomProperty =
        AvaloniaProperty.Register<RiceOrgChart, double>(nameof(Zoom), 1, defaultBindingMode: BindingMode.TwoWay,
            coerce: (_, value) => double.IsFinite(value) ? Math.Clamp(value, MinZoom, MaxZoom) : 1);

    public static readonly StyledProperty<bool> CanMoveNodesProperty =
        AvaloniaProperty.Register<RiceOrgChart, bool>(nameof(CanMoveNodes));

    public static readonly StyledProperty<bool> ShowZoomControlsProperty =
        AvaloniaProperty.Register<RiceOrgChart, bool>(nameof(ShowZoomControls), true);

    public static readonly StyledProperty<bool> IsAnimatedProperty =
        AvaloniaProperty.Register<RiceOrgChart, bool>(nameof(IsAnimated), true);

    public static readonly RoutedEvent<OrgChartNodeMovingEventArgs> NodeMovingEvent =
        RoutedEvent.Register<RiceOrgChart, OrgChartNodeMovingEventArgs>(nameof(NodeMoving), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<OrgChartNodeMovedEventArgs> NodeMovedEvent =
        RoutedEvent.Register<RiceOrgChart, OrgChartNodeMovedEventArgs>(nameof(NodeMoved), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<OrgChartNodeEventArgs> NodeActivatedEvent =
        RoutedEvent.Register<RiceOrgChart, OrgChartNodeEventArgs>(nameof(NodeActivated), RoutingStrategies.Bubble);

    private const double DragThreshold = 5;
    private const double EdgeMargin = 24;
    private const double AutoScrollEdge = 36;
    private static readonly TimeSpan AnimationTime = TimeSpan.FromMilliseconds(200);

    private readonly Dictionary<object, OrgItem> _items = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, RiceOrgChartNode> _cards = new(ReferenceEqualityComparer.Instance);
    private readonly Stack<RiceOrgChartNode> _pool = new();
    private readonly HashSet<INotifyCollectionChanged> _watched = [];
    private readonly Surface _surface;
    private readonly Lines _lines;
    private readonly DispatcherTimer _autoScroll = new() { Interval = TimeSpan.FromMilliseconds(16) };

    private Panel? _viewport;
    private List<OrgNode> _roots = [];
    private List<OrgNode> _all = [];
    private List<OrgNode> _visible = [];
    private Size _chartSize;
    private Size _cardSize;
    private Vector _offset;
    private Point? _zoomAnchor;
    private bool _isPlaced;
    private bool _isFlushPosted;
    private bool _isTreeStale = true;
    private bool _isLayoutStale;
    private bool _isLayoutAnimated;
    private OrgNode? _layoutAnchor;
    private Stopwatch? _animation;
    private Press? _press;
    private OrgNode? _moving;
    private OrgNode? _dropTarget;
    private (double Zoom, Point Anchor)? _pinch;

    static RiceOrgChart()
    {
        FocusableProperty.OverrideDefaultValue<RiceOrgChart>(true);
        AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<RiceOrgChart>(AutomationControlType.Tree);
    }

    public RiceOrgChart()
    {
        _surface = new Surface(this);
        _lines = new Lines(this);
        _surface.Children.Add(_lines);
        _autoScroll.Tick += (_, _) => AutoScroll();
        AddHandler(DoubleTappedEvent, OnDoubleTapped);
        AddHandler(PinchEvent, OnPinch);
        AddHandler(PinchEndedEvent, (_, _) => _pinch = null);
        GestureRecognizers.Add(new PinchGestureRecognizer());
        ActualThemeVariantChanged += (_, _) => _lines.InvalidateVisual();
        ResourcesChanged += (_, _) => _lines.InvalidateVisual();
    }

    // What the pointer went down on.
    private sealed class Press(OrgNode? node, Point start, Vector offset)
    {
        public OrgNode? Node { get; } = node;
        public Point Start { get; } = start;
        public Vector Offset { get; } = offset;
        public bool IsDrag { get; set; }
        public bool MovesNode { get; init; }
        public Point Last { get; set; } = start;
    }

    /// <summary>The items at the top; more than one tree is fine.</summary>
    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    /// <summary>
    /// The items below an item. Not needed when <see cref="NodeTemplate"/> is a <c>TreeDataTemplate</c> with its
    /// <c>ItemsSource</c>.
    /// </summary>
    [AssignBinding]
    [InheritDataTypeFromItems(nameof(ItemsSource))]
    public BindingBase? ChildrenBinding
    {
        get;
        set
        {
            field = value;
            ResetItems();
        }
    }

    /// <summary>Whether the items below an item are shown, kept in the item. Without it the chart keeps it itself.</summary>
    [AssignBinding]
    [InheritDataTypeFromItems(nameof(ItemsSource))]
    public BindingBase? IsExpandedBinding
    {
        get;
        set
        {
            field = value;
            ResetItems();
        }
    }

    /// <summary>The content of the cards.</summary>
    [InheritDataTypeFromItems(nameof(ItemsSource))]
    public IDataTemplate? NodeTemplate
    {
        get => GetValue(NodeTemplateProperty);
        set => SetValue(NodeTemplateProperty, value);
    }

    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    /// <summary>Vertical (default): from the top down; horizontal: from left to right.</summary>
    public Orientation Orientation
    {
        get => GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    /// <summary>Whether children without children are beside or below each other.</summary>
    public OrgChartLeafLayout LeafLayout
    {
        get => GetValue(LeafLayoutProperty);
        set => SetValue(LeafLayoutProperty, value);
    }

    /// <summary>Between cards of the same parent (below each other in the horizontal orientation). Default 24.</summary>
    public double HorizontalSpacing
    {
        get => GetValue(HorizontalSpacingProperty);
        set => SetValue(HorizontalSpacingProperty, value);
    }

    /// <summary>Between a parent and its children (beside each other in the horizontal orientation). Default 48.</summary>
    public double VerticalSpacing
    {
        get => GetValue(VerticalSpacingProperty);
        set => SetValue(VerticalSpacingProperty, value);
    }

    /// <summary>Width of all cards; NaN (default): that of the widest one, at most 320.</summary>
    public double NodeWidth
    {
        get => GetValue(NodeWidthProperty);
        set => SetValue(NodeWidthProperty, value);
    }

    /// <summary>Height of all cards; NaN (default): that of the highest one.</summary>
    public double NodeHeight
    {
        get => GetValue(NodeHeightProperty);
        set => SetValue(NodeHeightProperty, value);
    }

    /// <summary>Scale of the chart, 1 = 100 %; kept between 0.2 and 2.</summary>
    public double Zoom
    {
        get => GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    /// <summary>Cards can be dragged below other ones (or cut with Ctrl + X and pasted with Ctrl + V). Default false.</summary>
    public bool CanMoveNodes
    {
        get => GetValue(CanMoveNodesProperty);
        set => SetValue(CanMoveNodesProperty, value);
    }

    /// <summary>The zoom buttons in the bottom right corner.</summary>
    public bool ShowZoomControls
    {
        get => GetValue(ShowZoomControlsProperty);
        set => SetValue(ShowZoomControlsProperty, value);
    }

    /// <summary>Cards slide to their new places when a branch is opened or closed. Default true.</summary>
    public bool IsAnimated
    {
        get => GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }

    /// <summary>A card is about to go below another one; set <see cref="OrgChartNodeMovingEventArgs.Cancel"/> to keep it.</summary>
    public event EventHandler<OrgChartNodeMovingEventArgs>? NodeMoving
    {
        add => AddHandler(NodeMovingEvent, value);
        remove => RemoveHandler(NodeMovingEvent, value);
    }

    /// <summary>A card was put below another one: change the data now, the chart follows it.</summary>
    public event EventHandler<OrgChartNodeMovedEventArgs>? NodeMoved
    {
        add => AddHandler(NodeMovedEvent, value);
        remove => RemoveHandler(NodeMovedEvent, value);
    }

    /// <summary>Double click on a card, or Enter on the selected one.</summary>
    public event EventHandler<OrgChartNodeEventArgs>? NodeActivated
    {
        add => AddHandler(NodeActivatedEvent, value);
        remove => RemoveHandler(NodeActivatedEvent, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceOrgChart);

    internal IEnumerable<RiceOrgChartNode> Cards => _cards.Values;

    internal IReadOnlyList<OrgNode> VisibleNodes => _visible;

    internal OrgNode? NodeOf(object? item) => item is null
        ? null
        : _all.Find(n => ReferenceEquals(n.Item, item)) ?? _all.Find(n => n.Item.Equals(item));

    /// <summary>Where a node is in the chart, in the coordinates of the viewport.</summary>
    internal Rect ToViewport(Rect bounds) => new(bounds.X * Zoom + _offset.X, bounds.Y * Zoom + _offset.Y, bounds.Width * Zoom, bounds.Height * Zoom);

    /// <summary>Shows all cards.</summary>
    public void ExpandAll() => ExpandWhere(_ => true);

    /// <summary>Shows only the first levels: 1 is the top one.</summary>
    public void CollapseAll(int keepLevels = 1) => ExpandWhere(n => n.Depth < keepLevels - 1);

    /// <summary>Opens the branches above an item and moves the chart so its card is in the middle.</summary>
    public void BringIntoView(object item)
    {
        Flush();
        if (NodeOf(item) is not { } node)
            return;
        var opened = false;
        for (var parent = node.Parent; parent is not null; parent = parent.Parent)
            opened |= SetExpanded(parent, true);
        if (opened)
            Arrange(null, animate: false);
        if (_viewport is null || _viewport.Bounds.Width <= 0)
            return;
        _isPlaced = true;
        MoveTo((Point)((Vector)ViewportCenter - (Vector)node.Bounds.Center * Zoom));
    }

    /// <summary>Makes the whole chart fit, at 100 % at most.</summary>
    public void ZoomToFit()
    {
        Flush();
        if (_viewport is not { Bounds: { Width: > 0, Height: > 0 } bounds } || _visible.Count == 0)
            return;
        var zoom = Math.Min((bounds.Width - 2 * EdgeMargin) / _chartSize.Width, (bounds.Height - 2 * EdgeMargin) / _chartSize.Height);
        SetCurrentValue(ZoomProperty, Math.Min(1, zoom));
        _isPlaced = true;
        MoveTo(new Point((bounds.Width - _chartSize.Width * Zoom) / 2, (bounds.Height - _chartSize.Height * Zoom) / 2));
    }

    public void ZoomIn() => ZoomAround(ViewportCenter, Zoom * 1.25);

    public void ZoomOut() => ZoomAround(ViewportCenter, Zoom / 1.25);

    public void ResetZoom() => ZoomAround(ViewportCenter, 1);

    internal void Toggle(OrgNode node)
    {
        if (node.Children.Count > 0 && SetExpanded(node, !node.IsExpanded))
            Arrange(node, IsAnimated);
    }

    internal void Activate(OrgNode node) => RaiseEvent(new OrgChartNodeEventArgs(NodeActivatedEvent, node.Item));

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _viewport?.Children.Remove(_surface);
        _viewport?.SizeChanged -= OnViewportSizeChanged;
        _viewport = e.NameScope.Find<Panel>(PartViewport);
        _viewport?.Children.Add(_surface);
        _viewport?.SizeChanged += OnViewportSizeChanged;
        Hook(PartZoomInButton, ZoomIn, RiceStrings.UmlZoomIn);
        Hook(PartZoomOutButton, ZoomOut, RiceStrings.UmlZoomOut);
        Hook(PartZoomToFitButton, ZoomToFit, RiceStrings.UmlZoomToFit);
        Hook(PartResetZoomButton, ResetZoom, RiceStrings.UmlResetZoom);
        Post();

        void Hook(string part, Action action, string tip)
        {
            if (e.NameScope.Find<Button>(part) is not { } button)
                return;
            button.Click += (_, _) => action();
            ToolTip.SetTip(button, tip);
            AutomationProperties.SetName(button, tip);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // The collections were not watched while the chart was away.
        _isTreeStale = true;
        Post();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Unwatch();
        EndPress();
        _autoScroll.Stop();
        FinishAnimation();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        var property = change.Property;
        if (property == ItemsSourceProperty)
            PostTree();
        else if (property == NodeTemplateProperty)
        {
            foreach (var card in _cards.Values.Concat(_pool))
                card.ContentTemplate = NodeTemplate;
            _cardSize = default;
            ResetItems();
        }
        else if (property == NodeWidthProperty || property == NodeHeightProperty)
        {
            _cardSize = default;
            PostLayout(null, false);
        }
        else if (property == OrientationProperty || property == LeafLayoutProperty
                 || property == HorizontalSpacingProperty || property == VerticalSpacingProperty)
            PostLayout(NodeOf(SelectedItem) ?? _roots.FirstOrDefault(), IsAnimated);
        else if (property == SelectedItemProperty)
            UpdateCards();
        else if (property == ZoomProperty)
        {
            var (old, zoom) = change.GetOldAndNewValue<double>();
            var anchor = (Vector)(_zoomAnchor ?? ViewportCenter);
            MoveTo((Point)(anchor - (anchor - _offset) * (zoom / old)));
        }
    }

    // ---- The tree -----------------------------------------------------------------------------------------------------

    private void ResetItems()
    {
        _items.Clear();
        PostTree();
    }

    private void PostTree()
    {
        _isTreeStale = true;
        Post();
    }

    private void PostLayout(OrgNode? anchor, bool animate)
    {
        _layoutAnchor = anchor ?? _layoutAnchor;
        _isLayoutAnimated |= animate;
        _isLayoutStale = true;
        Post();
    }

    private void Post()
    {
        if (_isFlushPosted)
            return;
        _isFlushPosted = true;
        Dispatcher.UIThread.Post(() =>
        {
            _isFlushPosted = false;
            Flush();
        }, DispatcherPriority.Loaded);
    }

    // Several changes at once (a collection that is filled, properties set one after the other) cost one layout.
    private void Flush()
    {
        if (_viewport is null || TopLevel.GetTopLevel(this) is null)
            return;
        if (_isTreeStale)
            BuildTree();
        else if (_isLayoutStale)
            Arrange(_layoutAnchor, _isLayoutAnimated);
    }

    private void BuildTree()
    {
        _isTreeStale = false;
        var old = _visible.ToDictionary(n => n.Item, n => n.Shown, ReferenceEqualityComparer.Instance);
        Unwatch();
        Watch(ItemsSource);
        (_roots, _all) = OrgChartLayout.Build(Enumerate(ItemsSource),
            item => Enumerate(ItemOf(item).Children), item => ItemOf(item).IsExpanded);
        // Items that are gone are let go.
        foreach (var gone in _items.Keys.Except(_all.Select(n => n.Item), ReferenceEqualityComparer.Instance).ToList())
            _items.Remove(gone!);
        _moving = null;
        _dropTarget = null;
        EndPress();
        foreach (var node in _all)
            if (old.TryGetValue(node.Item, out var shown))
                node.Shown = shown;
        Arrange(NodeOf(SelectedItem) is { } selected && old.ContainsKey(selected.Item) ? selected : _roots.FirstOrDefault(), IsAnimated && old.Count > 0);

        static IEnumerable<object> Enumerate(IEnumerable? source) => source?.OfType<object>() ?? [];
    }

    private OrgItem ItemOf(object item)
    {
        if (!_items.TryGetValue(item, out var entry))
        {
            _items[item] = entry = new OrgItem(item);
            if (ChildrenBinding is { } children)
                entry.Bind(OrgItem.ChildrenProperty, children);
            else if (NodeTemplate is ITreeDataTemplate tree)
                tree.BindChildren(entry, OrgItem.ChildrenProperty, item);
            if (IsExpandedBinding is { } isExpanded)
                entry.Bind(OrgItem.IsExpandedProperty, isExpanded);
            entry.PropertyChanged += OnItemChanged;
        }
        Watch(entry.Children);
        return entry;
    }

    private void OnItemChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is not OrgItem { DataContext: { } item } entry)
            return;
        if (e.Property == OrgItem.ChildrenProperty)
            PostTree();
        else if (e.Property == OrgItem.IsExpandedProperty && !_isTreeStale && NodeOf(item) is { } node && node.IsExpanded != entry.IsExpanded)
        {
            node.IsExpanded = entry.IsExpanded;
            PostLayout(node, IsAnimated);
        }
    }

    private void Watch(IEnumerable? source)
    {
        if (source is INotifyCollectionChanged collection && _watched.Add(collection))
            collection.CollectionChanged += OnCollectionChanged;
    }

    private void Unwatch()
    {
        foreach (var collection in _watched)
            collection.CollectionChanged -= OnCollectionChanged;
        _watched.Clear();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => PostTree();

    private bool SetExpanded(OrgNode node, bool expanded)
    {
        if (node.IsExpanded == expanded)
            return false;
        // The node first: the change of the item then has nothing left to do.
        node.IsExpanded = expanded;
        ItemOf(node.Item).SetCurrentValue(OrgItem.IsExpandedProperty, expanded);
        return true;
    }

    private void ExpandWhere(Func<OrgNode, bool> expanded)
    {
        Flush();
        var changed = false;
        foreach (var node in _all)
            if (node.Children.Count > 0)
                changed |= SetExpanded(node, expanded(node));
        if (changed)
            Arrange(_roots[0], IsAnimated);
    }

    // ---- The layout ---------------------------------------------------------------------------------------------------

    /// <param name="anchor">This card stays where it is on screen, the others move.</param>
    /// <param name="animate">They slide there.</param>
    private void Arrange(OrgNode? anchor, bool animate)
    {
        (_isLayoutStale, _isLayoutAnimated, _layoutAnchor) = (false, false, null);
        EnsureCardSize();
        var shown = _visible.Where(n => n.IsVisible).Select(n => n.Item).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var node in _all)
            node.Size = _cardSize;
        (_visible, _chartSize) = OrgChartLayout.Arrange(_roots, _all, Orientation, LeafLayout,
            new OrgChartSpacing(Math.Max(0, HorizontalSpacing), Math.Max(0, VerticalSpacing)));

        // The chart is laid out from its top left corner; moving the offset by what the anchor moved keeps it in place.
        if (anchor is { IsVisible: true } && shown.Contains(anchor.Item) && _isPlaced)
        {
            var moved = anchor.Bounds.Position - anchor.Shown.Position;
            _offset -= moved * Zoom;
            foreach (var node in _visible)
                node.Shown = node.Shown.Translate(moved);
        }
        else
            animate = false;
        foreach (var node in _visible)
        {
            // A card that was hidden comes out of its parent.
            if (!shown.Contains(node.Item))
                node.Shown = node.Parent?.Shown ?? node.Bounds;
            node.From = node.Shown;
            if (!animate)
                node.Shown = node.Bounds;
        }
        Place();
        _animation = null;
        if (animate)
        {
            _animation = Stopwatch.StartNew();
            RequestFrame();
        }
        UpdateCards();
        ApplyTransform();
    }

    // The first time: the top card in the middle of the upper edge (or of the left one).
    private void Place()
    {
        if (_isPlaced || _roots.Count == 0 || _viewport is not { Bounds: { Width: > 0, Height: > 0 } view })
            return;
        _isPlaced = true;
        var first = _roots.Count == 1 ? _roots[0].Bounds : new Rect(_chartSize);
        _offset = Orientation == Orientation.Vertical
            ? new Vector(view.Width / 2 - first.Center.X * Zoom, EdgeMargin)
            : new Vector(EdgeMargin, view.Height / 2 - first.Center.Y * Zoom);
    }

    // All cards have the same size: that of the largest of the first ones; a larger one met later makes all larger.
    private void EnsureCardSize()
    {
        if (_cardSize != default || _all.Count == 0)
            return;
        var size = new Size(double.IsNaN(NodeWidth) ? 40 : NodeWidth, double.IsNaN(NodeHeight) ? 24 : NodeHeight);
        if (double.IsNaN(NodeWidth) || double.IsNaN(NodeHeight))
        {
            var probe = new RiceOrgChartNode { ContentTemplate = NodeTemplate, Opacity = 0, IsHitTestVisible = false };
            _surface.Children.Add(probe);
            foreach (var node in _all.Take(50))
            {
                probe.Content = node.Item;
                probe.Measure(CardConstraint);
                size = Larger(size, probe.DesiredSize);
            }
            _surface.Children.Remove(probe);
        }
        _cardSize = size;
    }

    private Size CardConstraint => new(double.IsNaN(NodeWidth) ? MaxContentWidth : NodeWidth, double.IsNaN(NodeHeight) ? double.PositiveInfinity : NodeHeight);

    private Size Larger(Size size, Size wanted) => new(
        double.IsNaN(NodeWidth) ? Math.Max(size.Width, Math.Ceiling(wanted.Width)) : size.Width,
        double.IsNaN(NodeHeight) ? Math.Max(size.Height, Math.Ceiling(wanted.Height)) : size.Height);

    private void OnCardMeasured(Size wanted)
    {
        var size = Larger(_cardSize, wanted);
        if (size == _cardSize || _cardSize == default)
            return;
        _cardSize = size;
        PostLayout(NodeOf(SelectedItem) ?? _roots.FirstOrDefault(), false);
    }

    private void RequestFrame() => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ => OnFrame());

    private void OnFrame()
    {
        if (_animation is not { } clock)
            return;
        var t = Math.Min(1, clock.Elapsed / AnimationTime);
        var eased = 1 - Math.Pow(1 - t, 3);
        foreach (var node in _visible)
            node.Shown = new Rect(node.From.Position + (node.Bounds.Position - node.From.Position) * eased, node.Bounds.Size);
        if (t < 1)
            RequestFrame();
        else
            FinishAnimation();
        UpdateCards();
    }

    private void FinishAnimation()
    {
        _animation = null;
        foreach (var node in _visible)
            node.Shown = node.Bounds;
    }

    // ---- The cards in sight -------------------------------------------------------------------------------------------

    private Point ViewportCenter => _viewport is null ? default : new Rect(_viewport.Bounds.Size).Center;

    // The part of the chart that is shown.
    private Rect Sight => _viewport is null
        ? default
        : new Rect(-_offset.X / Zoom, -_offset.Y / Zoom, _viewport.Bounds.Width / Zoom, _viewport.Bounds.Height / Zoom);

    private void OnViewportSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        Place();
        ApplyTransform();
        UpdateCards();
    }

    private void MoveTo(Point offset)
    {
        _offset = offset;
        ApplyTransform();
        UpdateCards();
    }

    private void ApplyTransform()
    {
        // Whole pixels at 100 %, for sharp text.
        var offset = Zoom == 1 ? new Vector(Math.Round(_offset.X), Math.Round(_offset.Y)) : _offset;
        _surface.RenderTransform = new MatrixTransform(Matrix.CreateScale(Zoom, Zoom) * Matrix.CreateTranslation(offset));
    }

    /// <summary>Gives a card to every item in sight (and a card's size around it) and takes back the others.</summary>
    private void UpdateCards()
    {
        if (_viewport is null)
            return;
        var sight = Sight.Inflate(new Thickness(_cardSize.Width, _cardSize.Height));
        var selected = NodeOf(SelectedItem);
        var left = new HashSet<object>(_cards.Keys, ReferenceEqualityComparer.Instance);
        foreach (var node in _visible)
        {
            if (!sight.Intersects(node.Shown) && node != _press?.Node)
                continue;
            left.Remove(node.Item);
            if (!_cards.TryGetValue(node.Item, out var card))
            {
                if (!_pool.TryPop(out card))
                {
                    card = new RiceOrgChartNode { Chart = this, ContentTemplate = NodeTemplate };
                    _surface.Children.Add(card);
                }
                card.Content = node.Item;
                card.IsVisible = true;
                _cards[node.Item] = card;
            }
            card.Update(node, Orientation, node == selected, node == _moving, node == _dropTarget);
        }
        foreach (var item in left)
        {
            var card = _cards[item];
            _cards.Remove(item);
            card.IsVisible = false;
            card.RenderTransform = null;
            card.ZIndex = 0;
            card.Content = null;
            card.Update(null, Orientation, false, false, false);
            _pool.Push(card);
        }
        _surface.InvalidateArrange();
        _lines.InvalidateVisual();
    }

    // ---- Pointer ------------------------------------------------------------------------------------------------------

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_viewport is null)
            return;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta))
            ZoomAround(e.GetPosition(_viewport), Zoom * Math.Pow(1.15, e.Delta.Y));
        else
            MoveTo((Point)(_offset + (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? new Vector(e.Delta.Y, e.Delta.X) : e.Delta) * 48));
        e.Handled = true;
    }

    private void ZoomAround(Point anchor, double zoom)
    {
        _zoomAnchor = anchor;
        SetCurrentValue(ZoomProperty, zoom);
        _zoomAnchor = null;
    }

    private void OnPinch(object? sender, PinchEventArgs e)
    {
        // Two fingers took over from one.
        EndPress();
        _pinch ??= (Zoom, e.ScaleOrigin);
        var (zoom, anchor) = _pinch.Value;
        if (e.ScaleOrigin != anchor)
        {
            MoveTo((Point)(_offset + (e.ScaleOrigin - anchor)));
            _pinch = (zoom, e.ScaleOrigin);
        }
        ZoomAround(e.ScaleOrigin, zoom * e.Scale);
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(_viewport);
        if (_press is not null || _viewport is null || e.Source is not Visual source
            || !(point.Properties.IsLeftButtonPressed || point.Properties.IsMiddleButtonPressed))
            return;
        Focus(NavigationMethod.Pointer);
        var node = source.FindAncestorOfType<RiceOrgChartNode>(includeSelf: true)?.Node;
        _press = new Press(node, point.Position, _offset)
        {
            MovesNode = CanMoveNodes && node?.Parent is not null && point.Properties.IsLeftButtonPressed,
        };
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_press is not { } press || _viewport is null)
            return;
        press.Last = e.GetPosition(_viewport);
        var moved = press.Last - press.Start;
        if (!press.IsDrag)
        {
            if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
                return;
            // Captured only now: a captured pointer makes no double click.
            press.IsDrag = true;
            e.Pointer.Capture(this);
            if (press.MovesNode)
            {
                _moving = press.Node;
                _autoScroll.Start();
            }
        }
        if (press.MovesNode)
            DragNode(press);
        else
            MoveTo((Point)(press.Offset + moved));
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_press is not { } press)
            return;
        var target = _dropTarget;
        EndPress();
        if (press.IsDrag)
            e.Pointer.Capture(null);
        if (!press.IsDrag)
            SelectedItem = press.Node?.Item;
        else if (press is { MovesNode: true, Node: { } node } && target is not null)
            Move(node, target);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndPress();
    }

    // The card follows the pointer; the one below it is the target, unless the card is above it or already its child.
    private void DragNode(Press press)
    {
        var node = press.Node!;
        var at = (Point)(((Vector)press.Last - _offset) / Zoom);
        var from = (Point)(((Vector)press.Start - press.Offset) / Zoom);
        var over = _visible.Find(n => n != node && n.Shown.Contains(at));
        _dropTarget = over is not null && CanMove(node, over) ? over : null;
        UpdateCards();
        if (!_cards.TryGetValue(node.Item, out var card))
            return;
        var moved = at - from;
        card.ZIndex = 1;
        card.IsHitTestVisible = false;
        card.RenderTransform = new TranslateTransform(moved.X, moved.Y);
    }

    private void EndPress()
    {
        if (_press is not { } press)
            return;
        _press = null;
        _autoScroll.Stop();
        if (press.Node is { } node && _cards.TryGetValue(node.Item, out var card))
        {
            card.ZIndex = 0;
            card.IsHitTestVisible = true;
            card.RenderTransform = null;
        }
        if (!press.MovesNode || !press.IsDrag)
            return;
        _moving = null;
        _dropTarget = null;
        UpdateCards();
    }

    // Dragging a card to the edge moves the chart.
    private void AutoScroll()
    {
        if (_press is not { IsDrag: true, MovesNode: true } press || _viewport is null)
        {
            _autoScroll.Stop();
            return;
        }
        static double Speed(double at, double length) =>
            at < AutoScrollEdge ? AutoScrollEdge - at : at > length - AutoScrollEdge ? length - AutoScrollEdge - at : 0;
        var by = new Vector(Speed(press.Last.X, _viewport.Bounds.Width), Speed(press.Last.Y, _viewport.Bounds.Height));
        if (by == default)
            return;
        MoveTo((Point)(_offset + new Vector(Math.Clamp(by.X, -24, 24), Math.Clamp(by.Y, -24, 24)) / 2));
        DragNode(press);
    }

    private static bool CanMove(OrgNode node, OrgNode target) => target != node && target != node.Parent && !target.IsBelow(node);

    private void Move(OrgNode node, OrgNode target)
    {
        if (!CanMove(node, target) || node.Parent is not { } parent)
            return;
        var moving = new OrgChartNodeMovingEventArgs(NodeMovingEvent, node.Item, target.Item);
        RaiseEvent(moving);
        if (!moving.Cancel)
            RaiseEvent(new OrgChartNodeMovedEventArgs(NodeMovedEvent, node.Item, parent.Item, target.Item));
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Visual source || source.FindAncestorOfType<Button>(includeSelf: true) is not null
            || source.FindAncestorOfType<RiceOrgChartNode>(includeSelf: true)?.Node is not { } node)
            return;
        Activate(node);
        e.Handled = true;
    }

    // ---- Keyboard -----------------------------------------------------------------------------------------------------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
            return;
        Flush();
        var node = NodeOf(SelectedItem);
        if (node is { IsVisible: false })
            node = null;
        if (e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta)
        {
            switch (e.Key)
            {
                case Key.Add or Key.OemPlus:
                    ZoomIn();
                    break;
                case Key.Subtract or Key.OemMinus:
                    ZoomOut();
                    break;
                case Key.D0 or Key.NumPad0:
                    ResetZoom();
                    break;
                case Key.X when CanMoveNodes && node?.Parent is not null:
                    _moving = node;
                    UpdateCards();
                    break;
                case Key.V when CanMoveNodes && node is not null && _moving is { } moving:
                    _moving = null;
                    UpdateCards();
                    Move(moving, node);
                    break;
                default:
                    return;
            }
            e.Handled = true;
            return;
        }
        if ((e.KeyModifiers & ~KeyModifiers.Shift) != 0)
            return;
        switch (e.Key)
        {
            case Key.Escape when _press is { IsDrag: true }:
                EndPress();
                break;
            case Key.Escape when _moving is not null:
                _moving = null;
                UpdateCards();
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down or Key.Home when _roots.Count > 0:
                Select(node is null || e.Key == Key.Home ? _roots[0] : Neighbor(node, e.Key));
                break;
            case Key.Space when node is { Children.Count: > 0 }:
            case Key.Add or Key.OemPlus when node is { IsExpanded: false }:
            case Key.Subtract or Key.OemMinus when node is { IsExpanded: true }:
                Toggle(node);
                break;
            case Key.Enter when node is not null:
                Activate(node);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    // The card an arrow key leads to; in the horizontal orientation the keys turn with the chart.
    private OrgNode Neighbor(OrgNode node, Key key)
    {
        var siblings = node.Parent?.Children ?? _roots;
        var index = siblings.IndexOf(node);
        var isStacked = node.Parent?.IsStack == true;
        if (Orientation == Orientation.Horizontal)
            key = key switch { Key.Left => Key.Up, Key.Right => Key.Down, Key.Up => Key.Left, _ => Key.Right };
        else if (isStacked)
            key = key switch
            {
                Key.Up => index == 0 ? Key.Up : Key.Left,
                Key.Down => Key.Right,
                Key.Left => Key.Up,
                _ => Key.Right,
            };
        return key switch
        {
            Key.Up => node.Parent ?? node,
            Key.Down => node.ShowsChildren ? node.Children[0] : node,
            Key.Left => siblings[Math.Max(0, index - 1)],
            _ => siblings[Math.Min(siblings.Count - 1, index + 1)],
        };
    }

    private void Select(OrgNode node)
    {
        SelectedItem = node.Item;
        // As little as needed to see the whole card.
        if (_viewport is null)
            return;
        var card = ToViewport(node.Bounds);
        MoveTo((Point)(_offset + new Vector(Into(card.X, card.Right, _viewport.Bounds.Width), Into(card.Y, card.Bottom, _viewport.Bounds.Height))));

        static double Into(double from, double to, double length) =>
            from < EdgeMargin || to - from > length - 2 * EdgeMargin ? EdgeMargin - from : Math.Min(0, length - EdgeMargin - to);
    }

    // ---- Parts --------------------------------------------------------------------------------------------------------

    // Evaluates the bindings of one item.
    private sealed class OrgItem : StyledElement
    {
        public static readonly StyledProperty<IEnumerable?> ChildrenProperty =
            AvaloniaProperty.Register<OrgItem, IEnumerable?>(nameof(Children));

        public static readonly StyledProperty<bool> IsExpandedProperty =
            AvaloniaProperty.Register<OrgItem, bool>(nameof(IsExpanded), true, defaultBindingMode: BindingMode.TwoWay);

        public OrgItem(object item) => DataContext = item;

        public IEnumerable? Children => GetValue(ChildrenProperty);

        public bool IsExpanded => GetValue(IsExpandedProperty);
    }

    // Holds the cards at their places in the chart; moved and scaled as a whole.
    private sealed class Surface : Panel
    {
        private readonly RiceOrgChart _chart;

        public Surface(RiceOrgChart chart)
        {
            _chart = chart;
            RenderTransformOrigin = RelativePoint.TopLeft;
            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalAlignment = VerticalAlignment.Top;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var largest = default(Size);
            foreach (var child in Children)
            {
                if (!child.IsVisible)
                    continue;
                child.Measure(_chart.CardConstraint);
                if (child is RiceOrgChartNode { Node: not null })
                    largest = new Size(Math.Max(largest.Width, child.DesiredSize.Width), Math.Max(largest.Height, child.DesiredSize.Height));
            }
            _chart.OnCardMeasured(largest);
            return default;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            foreach (var child in Children)
                child.Arrange(child is RiceOrgChartNode { Node: { } node } ? node.Shown : default);
            return finalSize;
        }
    }

    // The lines between the cards in sight.
    private sealed class Lines : Control
    {
        private readonly RiceOrgChart _chart;

        public Lines(RiceOrgChart chart)
        {
            _chart = chart;
            IsHitTestVisible = false;
        }

        public override void Render(DrawingContext context)
        {
            if (!this.TryFindResource("RiceOrgChartLineBrush", ActualThemeVariant, out var found) || found is not IBrush brush)
                return;
            var pen = new Pen(brush, 1.5);
            var sight = _chart.Sight.Inflate(2);
            foreach (var parent in _chart._visible)
            {
                if (!parent.ShowsChildren)
                    continue;
                var all = parent.Shown.Union(parent.Children[0].Shown).Union(parent.Children[^1].Shown);
                if (!sight.Intersects(all))
                    continue;
                foreach (var (from, to) in OrgChartLayout.LinesOf(parent, _chart.Orientation, _chart.VerticalSpacing, n => n.Shown))
                    if (sight.Intersects(new Rect(from, to).Inflate(1)))
                        context.DrawLine(pen, from, to);
            }
        }
    }
}

public class OrgChartNodeEventArgs(RoutedEvent routedEvent, object item) : RoutedEventArgs(routedEvent)
{
    public object Item { get; } = item;
}

public class OrgChartNodeMovingEventArgs(RoutedEvent routedEvent, object item, object newParent) : OrgChartNodeEventArgs(routedEvent, item)
{
    public object NewParent { get; } = newParent;

    /// <summary>Keeps the card where it is; <see cref="RiceOrgChart.NodeMoved"/> is not raised.</summary>
    public bool Cancel { get; set; }
}

public class OrgChartNodeMovedEventArgs(RoutedEvent routedEvent, object item, object oldParent, object newParent) : OrgChartNodeEventArgs(routedEvent, item)
{
    public object OldParent { get; } = oldParent;

    public object NewParent { get; } = newParent;
}
