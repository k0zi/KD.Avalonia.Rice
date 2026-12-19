using System.Diagnostics;
using Avalonia;
using Avalonia.Layout;
using KD.Avalonia.Rice.Controls.OrgCharts;

namespace KD.Avalonia.Rice.Tests;

public class OrgChartLayoutTests
{
    private static readonly OrgChartSpacing Spacing = new(24, 48);

    private sealed class Person(string name)
    {
        public string Name { get; } = name;
        public List<Person> Below { get; } = [];
        public bool IsOpen { get; set; } = true;
        public override string ToString() => Name;
    }

    private static (List<OrgNode> Roots, List<OrgNode> All) Build(params Person[] roots) =>
        OrgChartLayout.Build(roots, p => ((Person)p).Below, p => ((Person)p).IsOpen);

    private static (List<OrgNode> Visible, Size Size) Arrange((List<OrgNode> Roots, List<OrgNode> All) tree,
        Orientation orientation = Orientation.Vertical, OrgChartLeafLayout leaves = OrgChartLeafLayout.Spread, Random? sizes = null)
    {
        foreach (var node in tree.All)
            node.Size = sizes is null ? new Size(120, 40) : new Size(sizes.Next(40, 300), sizes.Next(20, 120));
        return OrgChartLayout.Arrange(tree.Roots, tree.All, orientation, leaves, Spacing);
    }

    private static Person[] RandomForest(Random random, int count)
    {
        var people = Enumerable.Range(0, count).Select(i => new Person($"p{i}") { IsOpen = random.Next(12) > 0 }).ToList();
        var roots = new List<Person> { people[0] };
        for (var i = 1; i < count; i++)
        {
            if (random.Next(25) == 0)
                roots.Add(people[i]);
            else
                people[random.Next(Math.Max(0, i - 12), i)].Below.Add(people[i]);
        }
        return [.. roots];
    }

    private static void AssertTidy(List<OrgNode> visible, Size size, Orientation orientation, string hint)
    {
        for (var i = 0; i < visible.Count; i++)
        {
            var a = visible[i].Bounds;
            Assert.True(a is { X: >= -0.01, Y: >= -0.01 } && a.Right <= size.Width + 0.01 && a.Bottom <= size.Height + 0.01, hint);
            for (var j = i + 1; j < visible.Count; j++)
                if (a.Deflate(0.01).Intersects(visible[j].Bounds.Deflate(0.01)))
                    Assert.Fail($"{hint}: {visible[i].Item} {a} over {visible[j].Item} {visible[j].Bounds}");
        }
        foreach (var node in visible.Where(n => n.ShowsChildren && !n.IsStack))
        {
            var (first, last) = (node.Children[0].Bounds.Center, node.Children[^1].Bounds.Center);
            var middle = orientation == Orientation.Vertical ? (first.X + last.X) / 2 : (first.Y + last.Y) / 2;
            Assert.Equal(middle, orientation == Orientation.Vertical ? node.Bounds.Center.X : node.Bounds.Center.Y, 3);
        }
    }

    [Theory]
    [InlineData(Orientation.Vertical, OrgChartLeafLayout.Spread)]
    [InlineData(Orientation.Vertical, OrgChartLeafLayout.Stacked)]
    [InlineData(Orientation.Horizontal, OrgChartLeafLayout.Spread)]
    public void Cards_never_overlap_and_parents_are_centered(Orientation orientation, OrgChartLeafLayout leaves)
    {
        for (var seed = 0; seed < 1000; seed++)
        {
            var random = new Random(seed);
            var tree = Build(RandomForest(random, random.Next(1, 60)));
            var (visible, size) = Arrange(tree, orientation, leaves, random);
            AssertTidy(visible, size, orientation, $"seed {seed}");
        }
    }

    [Fact]
    public void Lines_do_not_cross_cards()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var random = new Random(seed);
            var tree = Build(RandomForest(random, 40));
            var (visible, _) = Arrange(tree, leaves: seed % 2 == 0 ? OrgChartLeafLayout.Stacked : OrgChartLeafLayout.Spread, sizes: random);
            foreach (var parent in visible)
                foreach (var (from, to) in OrgChartLayout.LinesOf(parent, Orientation.Vertical, Spacing.Levels, n => n.Bounds))
                {
                    var line = new Rect(new Point(Math.Min(from.X, to.X), Math.Min(from.Y, to.Y)), new Point(Math.Max(from.X, to.X), Math.Max(from.Y, to.Y)));
                    foreach (var card in visible)
                    {
                        var inside = card.Bounds.Deflate(1);
                        Assert.False(line.X < inside.Right && line.Right > inside.X && line.Y < inside.Bottom && line.Bottom > inside.Y,
                            $"seed {seed}: the line {from}-{to} of {parent.Item} crosses {card.Item} {card.Bounds}");
                    }
                }
        }
    }

    [Fact]
    public void The_same_tree_gets_the_same_layout()
    {
        var forest = RandomForest(new Random(5), 200);

        var first = Arrange(Build(forest)).Visible.Select(n => n.Bounds).ToList();

        Assert.Equal(first, Arrange(Build(forest)).Visible.Select(n => n.Bounds));
    }

    [Fact]
    public void Subtrees_are_pushed_together()
    {
        // The small team of B fits beside the top of the deep one of A.
        Person root = new("root"), a = new("a"), b = new("b");
        root.Below.AddRange([a, b]);
        var chain = new Person("a1");
        a.Below.Add(chain);
        chain.Below.AddRange([new Person("x"), new Person("y"), new Person("z")]);

        var (visible, _) = Arrange(Build(root));

        Assert.Equal(24, visible.Single(n => n.Item == b).Bounds.X - visible.Single(n => n.Item == a).Bounds.Right, 3);
    }

    [Fact]
    public void Nothing_one_card_and_several_trees()
    {
        Assert.Empty(Arrange(Build()).Visible);
        Assert.Equal(default, Arrange(Build()).Size);
        Assert.Equal(new Size(120, 40), Arrange(Build(new Person("only"))).Size);

        var (visible, size) = Arrange(Build(new Person("a"), new Person("b"), new Person("c")));
        Assert.Equal([0, 168, 336], visible.Select(n => n.Bounds.X));
        Assert.Equal(new Size(456, 40), size);
    }

    [Fact]
    public void A_team_of_twelve_is_one_card_wide_when_stacked()
    {
        var boss = new Person("boss");
        boss.Below.AddRange(Enumerable.Range(0, 12).Select(i => new Person($"p{i}")));

        Assert.Equal(12 * 120 + 11 * 24, Arrange(Build(boss)).Size.Width);
        var (visible, size) = Arrange(Build(boss), leaves: OrgChartLeafLayout.Stacked);
        Assert.Equal(120 + OrgChartSpacing.StackLine + OrgChartSpacing.StackIndent, size.Width);
        Assert.Single(visible.Skip(1).Select(n => n.Bounds.X).Distinct());
    }

    [Fact]
    public void A_closed_branch_is_not_placed_but_counted()
    {
        Person root = new("root"), a = new("a") { IsOpen = false }, b = new("b");
        root.Below.AddRange([a, b]);
        a.Below.AddRange([new Person("a1"), new Person("a2")]);
        a.Below[0].Below.Add(new Person("a11"));

        var tree = Build(root);
        var (visible, _) = Arrange(tree);

        Assert.Equal(["root", "a", "b"], visible.Select(n => n.Item.ToString()));
        Assert.Equal(3, tree.All.Single(n => n.Item == a).DescendantCount);
        Assert.Equal(5, tree.Roots[0].DescendantCount);
    }

    [Fact]
    public void Data_in_circles_is_shown_once()
    {
        Person a = new("a"), b = new("b");
        a.Below.AddRange([b, a]);
        b.Below.Add(a);

        Assert.Equal(["a", "b"], Build(a).All.Select(n => n.Item.ToString()));
        Assert.Single(Build(a, a, b).Roots);
    }

    [Fact]
    public void Five_thousand_cards_are_arranged_fast()
    {
        var tree = Build(RandomForest(new Random(1), 5000));
        foreach (var person in tree.All)
            person.IsExpanded = true;
        Arrange(tree);

        var best = Enumerable.Range(0, 5).Min(_ =>
        {
            var clock = Stopwatch.StartNew();
            Arrange(tree);
            return clock.ElapsedMilliseconds;
        });

        // About 5 ms alone in a Release build; the limit is for a busy machine with the other tests beside it.
        Assert.True(best < 1000, $"{best} ms");
    }

    [Fact]
    public void A_chain_of_thousands_of_levels_does_not_overflow_the_stack()
    {
        var root = new Person("0");
        var last = root;
        for (var i = 1; i < 20_000; i++)
        {
            last.Below.Add(new Person($"{i}"));
            last = last.Below[0];
        }

        Assert.Equal(20_000, Arrange(Build(root)).Visible.Count);
    }
}
