using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// The tab of a <see cref="RiceDockPane"/> in a <see cref="RiceDockGroupView"/>: on top for documents (with a close
/// button), at the bottom for tool windows. A screen reader meets it as a tab item, named by its header and selected
/// while its pane shows. Only the selected tab of a row is a Tab stop; on it Left / Right (Up / Down), Home and End
/// choose another tab, Enter and Space choose this one, Delete and Ctrl+F4 close it when it can be closed.
/// Pseudo classes: <c>:selected</c>, <c>:document</c>, <c>:closable</c>, <c>:busy</c>, <c>:column</c> (one of a column of
/// document tabs, <see cref="RiceDockLayout.DocumentTabPlacement"/>).
/// </summary>
public class RiceDockTab : TemplatedControl
{
    public static readonly StyledProperty<object?> HeaderProperty =
        AvaloniaProperty.Register<RiceDockTab, object?>(nameof(Header));

    public static readonly StyledProperty<object?> IconProperty =
        AvaloniaProperty.Register<RiceDockTab, object?>(nameof(Icon));

    internal RiceDockTab(RiceDockGroupView? owner, RiceDockPane pane, bool document, bool selected)
    {
        Owner = owner;
        Pane = pane;
        Header = pane.Header;
        Icon = pane.Icon;
        IsSelected = selected;
        Focusable = true;
        // One Tab stop per row of tabs, the arrows go along it.
        IsTabStop = selected;
        PseudoClasses.Set(":document", document);
        PseudoClasses.Set(":selected", selected);
        PseudoClasses.Set(":closable", pane.CanClose && document);
        PseudoClasses.Set(":busy", pane.IsBusy);
        if (ToolTip.GetTip(pane) is { } tip)
            ToolTip.SetTip(this, tip);
    }

    public RiceDockPane Pane { get; }

    /// <summary>The tab stands in a column of document tabs (on the left or the right), not in a row.</summary>
    internal bool InColumn
    {
        get => PseudoClasses.Contains(":column");
        init => PseudoClasses.Set(":column", value);
    }

    /// <summary>The tab of the pane its group shows.</summary>
    public bool IsSelected { get; }

    internal RiceDockGroupView? Owner { get; }

    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public object? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceDockTab);

    /// <summary>The words a header says: its text, a text block's text, else what it writes itself as.</summary>
    internal static string HeaderText(object? header) => header switch
    {
        null => string.Empty,
        string text => text,
        TextBlock block => block.Text ?? string.Empty,
        ContentControl { Content: var content } => HeaderText(content),
        _ => header.ToString() ?? string.Empty,
    };

    protected override AutomationPeer OnCreateAutomationPeer() => new RiceDockTabAutomationPeer(this);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<Button>("PART_CloseButton") is { } close)
        {
            ToolTip.SetTip(close, RiceStrings.DockClose);
            AutomationProperties.SetName(close, RiceStrings.DockClose);
            close.Click += (_, args) =>
            {
                args.Handled = true;
                Pane.Close();
            };
        }
        if (e.NameScope.Find<Control>("PART_Busy") is { } busy)
            AutomationProperties.SetName(busy, RiceStrings.DockBusy);
    }

    /// <summary>Shows the tab's pane.</summary>
    internal void Activate()
    {
        if (Owner is { } owner)
        {
            owner.Layout.ActivatePane(Pane);
            owner.FocusTab(Pane);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Owner is not { } owner)
            return;
        var plain = e.KeyModifiers == KeyModifiers.None;
        switch (e.Key)
        {
            case Key.Enter or Key.Space when plain:
                Activate();
                break;
            case Key.Left or Key.Up when plain:
                owner.FocusNextTab(Pane, -1);
                break;
            case Key.Right or Key.Down when plain:
                owner.FocusNextTab(Pane, 1);
                break;
            case Key.Home when plain:
                owner.FocusNextTab(Pane, int.MinValue);
                break;
            case Key.End when plain:
                owner.FocusNextTab(Pane, int.MaxValue);
                break;
            case Key.Delete when plain && Pane.CanClose:
            case Key.F4 when e.KeyModifiers == KeyModifiers.Control && Pane.CanClose:
                owner.CloseTab(Pane);
                break;
            default:
                return;
        }
        e.Handled = true;
    }
}

/// <summary>A dock tab for a screen reader: a tab item named by its header, selected while its pane shows.</summary>
internal sealed class RiceDockTabAutomationPeer(RiceDockTab owner) : ControlAutomationPeer(owner), ISelectionItemProvider
{
    private RiceDockTab Tab => (RiceDockTab)Owner;

    public bool IsSelected => Tab.IsSelected;

    public ISelectionProvider? SelectionContainer => null;

    public void AddToSelection() => Tab.Activate();

    public void RemoveFromSelection()
    {
    }

    public void Select() => Tab.Activate();

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.TabItem;

    protected override string? GetNameCore() =>
        base.GetNameCore() is { Length: > 0 } name ? name : RiceDockTab.HeaderText(Tab.Header);

    protected override bool IsContentElementCore() => true;

    protected override bool IsControlElementCore() => true;
}
