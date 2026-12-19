using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace KD.Avalonia.Rice.Controls.Pivot;

/// <summary>The numbers of a cell, enough for every <see cref="PivotAggregate"/>.</summary>
internal struct PivotCell
{
    public double Sum;
    public double Min;
    public double Max;
    public int Count;

    public void Add(double value)
    {
        Min = Count == 0 ? value : Math.Min(Min, value);
        Max = Count == 0 ? value : Math.Max(Max, value);
        Sum += value;
        Count++;
    }

    public void Add(in PivotCell other)
    {
        Min = Count == 0 ? other.Min : Math.Min(Min, other.Min);
        Max = Count == 0 ? other.Max : Math.Max(Max, other.Max);
        Sum += other.Sum;
        Count += other.Count;
    }

    public readonly double? Result(PivotAggregate aggregate) => Count == 0 ? null : aggregate switch
    {
        PivotAggregate.Sum => Sum,
        PivotAggregate.Count => Count,
        PivotAggregate.Average => Sum / Count,
        PivotAggregate.Min => Min,
        _ => Max,
    };
}

/// <summary>A group of rows or columns; the root (level -1) stands for all items.</summary>
internal sealed class PivotGroup(PivotGroup? parent, object? key)
{
    private Dictionary<object, PivotGroup>? _byKey;

    public PivotGroup? Parent { get; } = parent;

    public object? Key { get; } = key;

    public int Level { get; } = parent is null ? -1 : parent.Level + 1;

    public string Text { get; set; } = "";

    /// <summary>The groups of the next field, in order.</summary>
    public List<PivotGroup> Children { get; } = [];

    /// <summary>Rows only: the cells of the row by column group; the root is the total of the row.</summary>
    public Dictionary<PivotGroup, PivotCell> Cells { get; } = [];

    public bool IsExpanded { get; set; } = true;

    /// <summary>Columns only: place among the last groups; of a group with children that of the first one below it.</summary>
    public int Index { get; set; }

    /// <summary>Columns only: number of last groups below.</summary>
    public int Span { get; set; } = 1;

    public IReadOnlyList<object?> Path
    {
        get
        {
            var path = new object?[Level + 1];
            for (var group = this; group.Parent is not null; group = group.Parent)
                path[group.Level] = group.Key;
            return path;
        }
    }

    public PivotGroup Child(object? key)
    {
        ref var child = ref CollectionsMarshal.GetValueRefOrAddDefault(_byKey ??= new(PivotKeyComparer.Instance), key ?? PivotKeyComparer.Null, out var exists);
        if (!exists)
            Children.Add(child = new PivotGroup(this, key));
        return child!;
    }
}

/// <summary>Null as a key of its own.</summary>
internal sealed class PivotKeyComparer : IEqualityComparer<object>
{
    public static readonly PivotKeyComparer Instance = new();
    public static readonly object Null = new();

    public new bool Equals(object? x, object? y) => ReferenceEquals(x, y) || x?.Equals(y) == true;

    public int GetHashCode(object obj) => obj.GetHashCode();
}

/// <summary>The path of a group as a key, to find the closed groups again after the items changed.</summary>
internal readonly struct PivotPath(IReadOnlyList<object?> path) : IEquatable<PivotPath>
{
    private readonly IReadOnlyList<object?> _path = path;

    public bool Equals(PivotPath other) => _path.SequenceEqual(other._path);

    public override bool Equals(object? obj) => obj is PivotPath other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var key in _path)
            hash.Add(key);
        return hash.ToHashCode();
    }
}

/// <summary>
/// The groups and numbers of a <see cref="RicePivotGrid"/> without any UI. One pass over the items adds each to its cell; the
/// totals are added up from the sums and counts of the cells, so an average is that of the items and not of averages.
/// </summary>
internal sealed class PivotModel
{
    private readonly IReadOnlyList<PivotField> _rowFields;
    private readonly IReadOnlyList<PivotField> _columnFields;
    private readonly IReadOnlyList<object> _items;

    public PivotModel(IEnumerable<object> items, IReadOnlyList<PivotField> rowFields, IReadOnlyList<PivotField> columnFields, PivotValue? value)
    {
        (_rowFields, _columnFields, _items) = (rowFields, columnFields, items as IReadOnlyList<object> ?? items.ToList());
        Value = value ?? new PivotValue { Aggregate = PivotAggregate.Count };
        foreach (var item in _items)
        {
            var (row, column) = (Rows, Columns);
            foreach (var field in rowFields)
                row = row.Child(field.Selector(item));
            foreach (var field in columnFields)
                column = column.Child(field.Selector(item));
            if ((Value.Selector is null ? 1 : Value.Selector(item)) is { } number)
                CollectionsMarshal.GetValueRefOrAddDefault(row.Cells, column, out _).Add(number);
        }
        AddTotals();
        Finish(Rows, rowFields);
        Finish(Columns, columnFields);
        IndexColumns();
    }

    public PivotValue Value { get; }

    /// <summary>All rows; its cells are the totals of the columns.</summary>
    public PivotGroup Rows { get; } = new(null, null);

    /// <summary>All columns.</summary>
    public PivotGroup Columns { get; } = new(null, null);

    /// <summary>The columns with numbers: the groups of the last column field, or the root when there is none.</summary>
    public List<PivotGroup> LeafColumns { get; } = [];

    public bool IsEmpty => _items.Count == 0;

    /// <summary>The number of a cell; null when no item is in it.</summary>
    public double? Get(PivotGroup row, PivotGroup column) =>
        row.Cells.TryGetValue(column, out var cell) ? cell.Result(Value.Aggregate) : null;

    public string Format(double? value) => value is not { } number ? ""
        : Value.Format is { } format ? format(number)
        : number.ToString("#,0.##", CultureInfo.CurrentCulture);

    /// <summary>The items of a cell, in the order of the source.</summary>
    public IReadOnlyList<object> ItemsOf(PivotGroup row, PivotGroup column)
    {
        var (rowPath, columnPath) = (row.Path, column.Path);
        return _items.Where(item => IsIn(item, rowPath, _rowFields) && IsIn(item, columnPath, _columnFields)).ToList();

        static bool IsIn(object item, IReadOnlyList<object?> path, IReadOnlyList<PivotField> fields)
        {
            for (var i = 0; i < path.Count; i++)
                if (!Equals(fields[i].Selector(item), path[i]))
                    return false;
            return true;
        }
    }

    /// <summary>The rows that are shown: groups before what is below them, nothing below closed ones.</summary>
    public List<PivotGroup> VisibleRows()
    {
        var rows = new List<PivotGroup>();
        Visit(Rows);
        return rows;

        void Visit(PivotGroup group)
        {
            foreach (var child in group.Children)
            {
                rows.Add(child);
                if (child.IsExpanded)
                    Visit(child);
            }
        }
    }

    public static IEnumerable<PivotGroup> Descendants(PivotGroup group) => group.Children.SelectMany(c => Descendants(c).Prepend(c));

    /// <summary>Orders the rows by the numbers of a column, within their groups; empty cells are last. Null: by their keys.</summary>
    public void SortRows(PivotGroup? column, bool descending)
    {
        Sort(Rows);

        void Sort(PivotGroup group)
        {
            var byKey = new KeyOrder(group.Level + 1 < _rowFields.Count ? _rowFields[group.Level + 1].Comparer : null);
            if (column is null)
            {
                SortStable(group.Children, (a, b) =>
                    a.Key is null || b.Key is null ? byKey.Compare(a.Key, b.Key) : (descending ? -1 : 1) * byKey.Compare(a.Key, b.Key));
            }
            else
            {
                SortStable(group.Children, (a, b) => (Get(a, column), Get(b, column)) switch
                {
                    (null, null) => byKey.Compare(a.Key, b.Key),
                    (null, _) => 1,
                    (_, null) => -1,
                    var (x, y) when x == y => byKey.Compare(a.Key, b.Key),
                    var (x, y) => (descending ? -1 : 1) * x.Value.CompareTo(y!.Value),
                });
            }
            foreach (var child in group.Children)
                Sort(child);
        }
    }

    /// <summary>The least and greatest number of each level of rows, for the colors; the totals at the right are not in it.</summary>
    public (double Min, double Max)[] Ranges()
    {
        var ranges = Enumerable.Repeat((Min: double.PositiveInfinity, Max: double.NegativeInfinity), _rowFields.Count).ToArray();
        foreach (var row in Descendants(Rows))
            foreach (var column in LeafColumns)
                if (Get(row, column) is { } value)
                    ranges[row.Level] = (Math.Min(ranges[row.Level].Min, value), Math.Max(ranges[row.Level].Max, value));
        return ranges;
    }

    /// <summary>
    /// The rows of the last field with all fields filled in, so another program can group them again; subtotals are left out.
    /// Numbers are in the current culture.
    /// </summary>
    public string ToCsv(char separator, bool rowTotals, bool columnTotals)
    {
        var text = new StringBuilder();
        var hasTotals = rowTotals && _columnFields.Count > 0;
        Line([.. _rowFields.Select(f => f.Header), .. LeafColumns.Select(ColumnName), .. hasTotals ? [RiceStrings.PivotTotal] : Array.Empty<string>()]);
        foreach (var row in Descendants(Rows).Where(r => r.Level == _rowFields.Count - 1))
        {
            var names = new string[_rowFields.Count];
            for (var group = row; group.Parent is not null; group = group.Parent)
                names[group.Level] = group.Text;
            Line([.. names, .. Numbers(row)]);
        }
        if (columnTotals || _rowFields.Count == 0)
            Line([.. _rowFields.Select((_, i) => i == 0 ? RiceStrings.PivotTotal : ""), .. Numbers(Rows)]);
        return text.ToString();

        IEnumerable<string> Numbers(PivotGroup row)
        {
            foreach (var column in LeafColumns)
                yield return Plain(Get(row, column));
            if (hasTotals)
                yield return Plain(Get(row, Columns));
        }

        void Line(IEnumerable<string> fields) => text.AppendJoin(separator, fields.Select(f => Quote(f, separator))).Append("\r\n");
    }

    /// <summary>"2026 / October": the names of the groups a column is in.</summary>
    public string ColumnName(PivotGroup column)
    {
        if (column.Parent is null)
            return Value.Header ?? RiceStrings.PivotTotal;
        var names = new List<string>();
        for (var group = column; group.Parent is not null; group = group.Parent)
            names.Insert(0, group.Text);
        return string.Join(" / ", names);
    }

    /// <summary>A number another program can read: no grouping, the decimal separator of the culture.</summary>
    public static string Plain(double? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";

    public static string Quote(string field, char separator) =>
        field.Contains(separator) || field.AsSpan().ContainsAny('"', '\r', '\n') ? $"\"{field.Replace("\"", "\"\"")}\"" : field;

    private static void Finish(PivotGroup root, IReadOnlyList<PivotField> fields)
    {
        foreach (var group in Descendants(root).Prepend(root))
        {
            if (group.Parent is not null)
                group.Text = fields[group.Level] is { Format: { } format } ? format(group.Key)
                    : group.Key is null or "" ? RiceStrings.PivotEmpty
                    : Convert.ToString(group.Key, CultureInfo.CurrentCulture) ?? "";
            if (group.Children.Count < 2)
                continue;
            var order = new KeyOrder(fields[group.Level + 1].Comparer);
            SortStable(group.Children, (a, b) => order.Compare(a.Key, b.Key));
        }
    }

    // From the innermost cells out: first to the groups of columns above each, then from row to row up to the root.
    private void AddTotals()
    {
        var rows = Descendants(Rows).Prepend(Rows).ToList();
        if (_columnFields.Count > 0)
            foreach (var row in rows)
                foreach (var (column, cell) in row.Cells.ToArray())
                    for (var group = column.Parent; group is not null; group = group.Parent)
                        CollectionsMarshal.GetValueRefOrAddDefault(row.Cells, group, out _).Add(cell);
        // Children come after their parents in the list.
        for (var i = rows.Count - 1; i >= 0; i--)
            if (rows[i].Parent is { } parent)
                foreach (var (column, cell) in rows[i].Cells)
                    CollectionsMarshal.GetValueRefOrAddDefault(parent.Cells, column, out _).Add(cell);
    }

    private void IndexColumns()
    {
        Visit(Columns);

        void Visit(PivotGroup group)
        {
            group.Index = LeafColumns.Count;
            if (group.Children.Count == 0)
            {
                // Without items and with column fields there is no column at all.
                if (group.Level == _columnFields.Count - 1)
                    LeafColumns.Add(group);
            }
            foreach (var child in group.Children)
                Visit(child);
            group.Span = LeafColumns.Count - group.Index;
        }
    }

    // List.Sort may swap equal elements, so the order would change from one refresh to the next.
    private static void SortStable(List<PivotGroup> groups, Comparison<PivotGroup> comparison)
    {
        var sorted = groups.Order(Comparer<PivotGroup>.Create(comparison)).ToList();
        groups.Clear();
        groups.AddRange(sorted);
    }

    private sealed class KeyOrder(IComparer<object?>? comparer) : IComparer<object?>
    {
        public int Compare(object? x, object? y)
        {
            if (comparer is not null)
                return comparer.Compare(x, y);
            if (x is null || y is null)
                return (x is null ? 1 : 0) - (y is null ? 1 : 0);
            if (x is string a && y is string b)
                return string.Compare(a, b, StringComparison.CurrentCulture);
            return x is IComparable comparable && x.GetType() == y.GetType()
                ? comparable.CompareTo(y)
                : string.Compare(x.ToString(), y.ToString(), StringComparison.CurrentCulture);
        }
    }
}
