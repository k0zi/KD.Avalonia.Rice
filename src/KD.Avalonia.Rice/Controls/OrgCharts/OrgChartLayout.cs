using Avalonia;
using Avalonia.Layout;

namespace KD.Avalonia.Rice.Controls.OrgCharts;

/// <summary>How a <see cref="RiceOrgChart"/> places the children of a node that have no children themselves.</summary>
public enum OrgChartLeafLayout
{
    /// <summary>Beside each other, like all other children.</summary>
    Spread,

    /// <summary>
    /// Below each other, along a line at the left, so a team of twelve is not twelve cards wide. Only for children that
    /// are all leaves, in the vertical <see cref="RiceOrgChart.Orientation"/> (the horizontal one lists them below each other anyway).
    /// </summary>
    Stacked,
}

/// <summary>A card of the chart: an item, its place in the tree and on the surface.</summary>
internal sealed class OrgNode(object item, OrgNode? parent)
{
    public object Item { get; } = item;

    public OrgNode? Parent { get; } = parent;

    public int Depth { get; } = parent is null ? 0 : parent.Depth + 1;

    public List<OrgNode> Children { get; } = [];

    public bool IsExpanded { get; set; } = true;

    /// <summary>All nodes below, shown or not.</summary>
    public int DescendantCount { get; set; }

    public Size Size { get; set; }

    /// <summary>Where the layout put the node.</summary>
    public Rect Bounds { get; set; }

    /// <summary>Where the node is on screen: on its way to <see cref="Bounds"/> while the chart is animated.</summary>
    public Rect Shown { get; set; }

    /// <summary>Where it was when it set off.</summary>
    public Rect From { get; set; }

    public bool ShowsChildren => IsExpanded && Children.Count > 0;

    /// <summary>The children are below each other.</summary>
    public bool IsStack { get; set; }

    /// <summary>In the part of the tree that is shown.</summary>
    public bool IsVisible { get; set; }

    public bool IsBelow(OrgNode other)
    {
        for (var node = Parent; node is not null; node = node.Parent)
            if (node == other)
                return true;
        return false;
    }

    // Working values of the layout, along the breadth: the left edge in the node's frame, the distance of that frame from
    // the parent's, the size and the place of the level.
    internal double Offset;
    internal double Shift;
    internal double Breadth;
    internal double Length;
    internal double Level;
    internal Contour? Left;
    internal Contour? Right;

    internal double Center => Offset + Breadth / 2;
}

/// <summary>
/// The outline of a subtree on one side: pieces from the deepest to the shallowest, so a parent is added at the end and the
/// levels two neighbours share are at the end too. <see cref="Move"/> moves all pieces at once.
/// </summary>
internal sealed class Contour
{
    private readonly List<(double From, double To, double Edge)> _pieces = [];
    private double _offset;

    public int Count => _pieces.Count;

    public double Deepest => _pieces[0].To;

    public (double From, double To, double Edge) this[int index]
    {
        get
        {
            var (from, to, edge) = _pieces[index];
            return (from, to, edge + _offset);
        }
    }

    public void Move(double by) => _offset += by;

    public void Add(double from, double to, double edge) => _pieces.Add((from, to, edge - _offset));

    /// <summary>Replaces the shallow part of this outline by another one that is not deeper.</summary>
    public void Cover(Contour other)
    {
        var end = other.Deepest;
        while (_pieces.Count > 0 && _pieces[^1].To <= end)
            _pieces.RemoveAt(_pieces.Count - 1);
        if (_pieces.Count > 0 && _pieces[^1].From < end)
            _pieces[^1] = _pieces[^1] with { From = end };
        for (var i = 0; i < other.Count; i++)
        {
            var (from, to, edge) = other[i];
            Add(from, to, edge);
        }
    }
}

/// <summary>Distances of the layout; "beside" and "below" turn with the orientation.</summary>
internal readonly record struct OrgChartSpacing(double Siblings, double Levels)
{
    /// <summary>Between the cards of a stack.</summary>
    public double Stack => Math.Max(4, Siblings / 2);

    /// <summary>From the left edge of the parent to the line of its stack, and from there to the cards.</summary>
    public const double StackLine = 14, StackIndent = 16;
}

/// <summary>
/// Places the cards of an organization chart without any UI: a tidy tree after Reingold and Tilford. Subtrees are pushed
/// together until their outlines touch, a parent stands over the middle of its children, all nodes of a level start at the
/// same line. Takes time proportional to the number of nodes, and no recursion: a chain may be thousands of levels deep.
/// </summary>
internal static class OrgChartLayout
{
    /// <summary>
    /// The tree of the items, parents before their children. An item is taken once, where it is met first: in data that goes
    /// round in circles the way ends there.
    /// </summary>
    public static (List<OrgNode> Roots, List<OrgNode> All) Build(IEnumerable<object> roots, Func<object, IEnumerable<object>> children,
        Func<object, bool> isExpanded)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var all = new List<OrgNode>();
        var rootNodes = new List<OrgNode>();
        var stack = new Stack<OrgNode>();
        foreach (var item in roots)
        {
            if (!seen.Add(item))
                continue;
            var root = new OrgNode(item, null);
            rootNodes.Add(root);
            stack.Push(root);
            // The whole tree of a root before the next root, so an item listed twice is a child rather than a root of its own.
            while (stack.TryPop(out var node))
            {
                all.Add(node);
                node.IsExpanded = isExpanded(node.Item);
                foreach (var child in children(node.Item))
                    if (seen.Add(child))
                        node.Children.Add(new OrgNode(child, node));
                for (var i = node.Children.Count - 1; i >= 0; i--)
                    stack.Push(node.Children[i]);
            }
        }
        for (var i = all.Count - 1; i >= 0; i--)
            if (all[i].Parent is { } parent)
                parent.DescendantCount += all[i].DescendantCount + 1;
        return (rootNodes, all);
    }

    /// <summary>Sets <see cref="OrgNode.Bounds"/> of the visible nodes; returns them (parents first) and the size of the chart.</summary>
    public static (List<OrgNode> Visible, Size Size) Arrange(IReadOnlyList<OrgNode> roots, IReadOnlyList<OrgNode> all,
        Orientation orientation, OrgChartLeafLayout leafLayout, OrgChartSpacing spacing)
    {
        var vertical = orientation == Orientation.Vertical;
        var visible = new List<OrgNode>();
        var levels = new List<double>();
        foreach (var node in all)
        {
            node.IsVisible = node.Parent is null or { IsVisible: true, ShowsChildren: true };
            if (!node.IsVisible)
                continue;
            visible.Add(node);
            (node.Breadth, node.Length) = vertical ? (node.Size.Width, node.Size.Height) : (node.Size.Height, node.Size.Width);
            (node.Offset, node.Shift, node.Left, node.Right) = (0, 0, null, null);
            node.IsStack = vertical && leafLayout == OrgChartLeafLayout.Stacked && node.ShowsChildren
                           && node.Children.Count > 1 && node.Children.TrueForAll(c => c.Children.Count == 0);
            while (levels.Count <= node.Depth)
                levels.Add(0);
            // A stack reaches over the levels below it, so it does not make its own level higher.
            if (node.Parent is not { IsStack: true })
                levels[node.Depth] = Math.Max(levels[node.Depth], node.Length);
        }
        if (visible.Count == 0)
            return (visible, default);

        var starts = new double[levels.Count + 1];
        for (var i = 0; i < levels.Count; i++)
            starts[i + 1] = starts[i] + levels[i] + spacing.Levels;

        // From the leaves up: children before their parents.
        for (var i = visible.Count - 1; i >= 0; i--)
        {
            var node = visible[i];
            node.Level = starts[node.Depth];
            if (node.Parent is { IsStack: true })
                continue;
            if (node.IsStack)
                PlaceStack(node, starts[node.Depth + 1], spacing);
            else if (node.ShowsChildren)
            {
                Join(node.Children, spacing.Siblings, out node.Left, out node.Right);
                var (first, last) = (node.Children[0], node.Children[^1]);
                node.Offset = (first.Center + last.Shift + last.Center) / 2 - node.Breadth / 2;
            }
            node.Left ??= new Contour();
            node.Right ??= new Contour();
            // Down to the next level, so the lines between the levels stay free as well.
            node.Left.Add(node.Level, starts[node.Depth + 1], node.Offset);
            node.Right.Add(node.Level, starts[node.Depth + 1], node.Offset + node.Breadth);
        }
        Join(roots, spacing.Siblings * 2, out _, out _);

        // From the roots down: frames become places.
        double min = double.MaxValue, max = 0, depth = 0;
        foreach (var node in visible)
        {
            node.Shift += node.Parent?.Shift ?? 0;
            node.Offset += node.Shift;
            min = Math.Min(min, node.Offset);
        }
        foreach (var node in visible)
        {
            node.Offset -= min;
            node.Bounds = vertical
                ? new Rect(node.Offset, node.Level, node.Breadth, node.Length)
                : new Rect(node.Level, node.Offset, node.Length, node.Breadth);
            max = Math.Max(max, node.Offset + node.Breadth);
            depth = Math.Max(depth, node.Level + node.Length);
            (node.Left, node.Right) = (null, null);
        }
        return (visible, vertical ? new Size(max, depth) : new Size(depth, max));
    }

    /// <summary>The line from a parent to its children, as separate straight pieces.</summary>
    public static IEnumerable<(Point From, Point To)> LinesOf(OrgNode parent, Orientation orientation, double levelSpacing, Func<OrgNode, Rect> place)
    {
        if (!parent.ShowsChildren)
            yield break;
        var from = place(parent);
        if (parent.IsStack)
        {
            var x = from.X + OrgChartSpacing.StackLine;
            yield return (new Point(x, from.Bottom), new Point(x, place(parent.Children[^1]).Center.Y));
            foreach (var child in parent.Children)
            {
                var to = place(child);
                yield return (new Point(x, to.Center.Y), new Point(to.X, to.Center.Y));
            }
            yield break;
        }
        var (first, last) = (place(parent.Children[0]), place(parent.Children[^1]));
        if (orientation == Orientation.Vertical)
        {
            // Measured from the children: they are on one line, the parent may be lower than its neighbours.
            var y = Math.Max(from.Bottom, first.Y - levelSpacing / 2);
            yield return (new Point(from.Center.X, from.Bottom), new Point(from.Center.X, y));
            yield return (new Point(Math.Min(first.Center.X, from.Center.X), y), new Point(Math.Max(last.Center.X, from.Center.X), y));
            foreach (var child in parent.Children)
            {
                var to = place(child);
                yield return (new Point(to.Center.X, y), new Point(to.Center.X, to.Y));
            }
        }
        else
        {
            var x = Math.Max(from.Right, first.X - levelSpacing / 2);
            yield return (new Point(from.Right, from.Center.Y), new Point(x, from.Center.Y));
            yield return (new Point(x, Math.Min(first.Center.Y, from.Center.Y)), new Point(x, Math.Max(last.Center.Y, from.Center.Y)));
            foreach (var child in parent.Children)
            {
                var to = place(child);
                yield return (new Point(x, to.Center.Y), new Point(to.X, to.Center.Y));
            }
        }
    }

    // The children in a column under the left edge of the parent.
    private static void PlaceStack(OrgNode parent, double top, OrgChartSpacing spacing)
    {
        const double left = OrgChartSpacing.StackLine + OrgChartSpacing.StackIndent;
        double y = top, right = 0;
        foreach (var child in parent.Children)
        {
            child.Offset = left;
            child.Level = y;
            y += child.Length + spacing.Stack;
            right = Math.Max(right, left + child.Breadth);
        }
        parent.Left = new Contour();
        parent.Right = new Contour();
        parent.Left.Add(top, y - spacing.Stack + spacing.Levels, OrgChartSpacing.StackLine);
        parent.Right.Add(top, y - spacing.Stack + spacing.Levels, right);
    }

    // Pushes each subtree to the ones left of it until they are a gap apart, and joins their outlines.
    private static void Join(IReadOnlyList<OrgNode> nodes, double gap, out Contour left, out Contour right)
    {
        left = nodes[0].Left!;
        right = nodes[0].Right!;
        for (var n = 1; n < nodes.Count; n++)
        {
            var node = nodes[n];
            var (nextLeft, nextRight) = (node.Left!, node.Right!);
            var shift = double.MinValue;
            for (int a = right.Count - 1, b = nextLeft.Count - 1; a >= 0 && b >= 0;)
            {
                var (pa, pb) = (right[a], nextLeft[b]);
                if (pa.To > pb.From && pb.To > pa.From)
                    shift = Math.Max(shift, pa.Edge + gap - pb.Edge);
                if (pa.To <= pb.To)
                    a--;
                if (pb.To <= pa.To)
                    b--;
            }
            node.Shift = shift;
            nextLeft.Move(shift);
            nextRight.Move(shift);
            // From the left the earlier ones are in front, from the right the new one.
            if (nextLeft.Deepest > left.Deepest)
            {
                nextLeft.Cover(left);
                left = nextLeft;
            }
            if (nextRight.Deepest >= right.Deepest)
                right = nextRight;
            else
                right.Cover(nextRight);
        }
    }
}
