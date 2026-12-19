using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace KD.Avalonia.Rice.Controls.OrgCharts;

/// <summary>
/// A card of a <see cref="RiceOrgChart"/>, made by the chart for the items in sight and used again for others when the
/// chart is moved. Pseudo classes: <c>:selected</c>, <c>:expanded</c>, <c>:haschildren</c>, <c>:droptarget</c> (a dragged
/// card would go below this one), <c>:moving</c> (the dragged or cut one), <c>:horizontal</c>, <c>:stack</c> (the children
/// are below each other).
/// </summary>
[TemplatePart(PartToggle, typeof(Button))]
[PseudoClasses(":selected", ":expanded", ":haschildren", ":droptarget", ":moving", ":horizontal", ":stack")]
public class RiceOrgChartNode : ContentControl
{
    public const string PartToggle = "PART_Toggle";

    private Button? _toggle;

    protected override Type StyleKeyOverride => typeof(RiceOrgChartNode);

    internal RiceOrgChart? Chart { get; set; }

    internal OrgNode? Node { get; private set; }

    internal bool IsSelected { get; private set; }

    internal void Update(OrgNode? node, Orientation orientation, bool selected, bool moving, bool dropTarget)
    {
        Node = node;
        IsSelected = selected;
        PseudoClasses.Set(":selected", selected);
        PseudoClasses.Set(":expanded", node?.ShowsChildren == true);
        PseudoClasses.Set(":haschildren", node?.Children.Count > 0);
        PseudoClasses.Set(":droptarget", dropTarget);
        PseudoClasses.Set(":moving", moving);
        PseudoClasses.Set(":horizontal", orientation == Orientation.Horizontal);
        PseudoClasses.Set(":stack", node?.IsStack == true);
        UpdateToggle();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _toggle?.Click -= OnToggle;
        _toggle = e.NameScope.Find<Button>(PartToggle);
        _toggle?.Click += OnToggle;
        UpdateToggle();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new NodePeer(this);

    private void OnToggle(object? sender, EventArgs e)
    {
        if (Node is { } node)
            Chart?.Toggle(node);
    }

    private void UpdateToggle()
    {
        if (_toggle is null || Node is not { Children.Count: > 0 } node)
            return;
        _toggle.Content = node.IsExpanded ? "−" : $"+{node.DescendantCount}";
        AutomationProperties.SetName(_toggle, node.IsExpanded
            ? RiceStrings.OrgChartCollapse
            : string.Format(RiceStrings.OrgChartExpand, node.DescendantCount));
    }

    private sealed class NodePeer(RiceOrgChartNode owner) : ContentControlAutomationPeer(owner),
        ISelectionItemProvider, IExpandCollapseProvider, IInvokeProvider
    {
        private RiceOrgChartNode Card => (RiceOrgChartNode)Owner;

        public bool IsSelected => Card.IsSelected;

        public ISelectionProvider? SelectionContainer => null;

        public ExpandCollapseState ExpandCollapseState => Card.Node switch
        {
            { Children.Count: > 0, IsExpanded: true } => ExpandCollapseState.Expanded,
            { Children.Count: > 0 } => ExpandCollapseState.Collapsed,
            _ => ExpandCollapseState.LeafNode,
        };

        public bool ShowsMenu => false;

        public void Select()
        {
            if (Card.Node is { } node)
                Card.Chart?.SelectedItem = node.Item;
        }

        public void AddToSelection() => Select();

        public void RemoveFromSelection()
        {
            if (IsSelected)
                Card.Chart?.SelectedItem = null;
        }

        public void Expand() => Set(true);

        public void Collapse() => Set(false);

        public void Invoke()
        {
            if (Card.Node is { } node)
                Card.Chart?.Activate(node);
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.TreeItem;

        // Without a name of its own the texts on the card: a name and a job title.
        protected override string? GetNameCore() => AutomationProperties.GetName(Card) is { Length: > 0 } name
            ? name
            : string.Join(", ", Card.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.FindAncestorOfType<Button>() is null && !string.IsNullOrWhiteSpace(t.Text))
                .Select(t => t.Text));

        protected override bool IsContentElementCore() => true;

        protected override bool IsControlElementCore() => true;

        private void Set(bool expanded)
        {
            if (Card.Node is { } node && node.IsExpanded != expanded)
                Card.Chart?.Toggle(node);
        }
    }
}
