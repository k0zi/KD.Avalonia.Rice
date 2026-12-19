namespace KD.Avalonia.Rice.Controls.Pivot;

/// <summary>What the items of a <see cref="RicePivotGrid"/> are grouped by, in its rows or its columns.</summary>
public sealed class PivotField
{
    /// <summary>The header of the field's column (or row of column headers).</summary>
    public required string Header { get; init; }

    /// <summary>The value of an item that decides its group; items with null are in a group of their own, the last one.</summary>
    public required Func<object, object?> Selector { get; init; }

    /// <summary>Order of the groups; without one that of the values (texts by the current culture).</summary>
    public IComparer<object?>? Comparer { get; init; }

    /// <summary>Text of a group; without one the value in the current culture, or <see cref="RiceStrings.PivotEmpty"/> for null.</summary>
    public Func<object?, string>? Format { get; init; }
}

/// <summary>How the values of the items in a cell become one.</summary>
public enum PivotAggregate
{
    Sum,

    /// <summary>The number of items (with a <see cref="PivotValue.Selector"/> of those that have a value).</summary>
    Count,

    /// <summary>In totals that of all items, not of the averages.</summary>
    Average,
    Min,
    Max,
}

/// <summary>What the cells of a <see cref="RicePivotGrid"/> show.</summary>
public sealed class PivotValue
{
    /// <summary>The number of an item; null is left out. Only <see cref="PivotAggregate.Count"/> does without one.</summary>
    public Func<object, double?>? Selector { get; init; }

    public PivotAggregate Aggregate { get; init; }

    /// <summary>Text of a number; without one up to two decimals in the current culture.</summary>
    public Func<double, string>? Format { get; init; }

    /// <summary>Header of the only column when there are no column fields; without one the name of the total.</summary>
    public string? Header { get; init; }
}
