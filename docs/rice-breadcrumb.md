# RiceBreadcrumb

Path of the current location – Settings › Appearance › Colors – with a chevron between the levels. The last item is the
current location (semi-bold, not clickable); the parent levels highlight under the pointer and raise `ItemClicked` when
clicked (or activated with Enter / Space).

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/navigation-dark.png" />
  <img src="images/navigation.png" alt="RiceBreadcrumb" width="800" />
</picture>

```xml
<rice:RiceBreadcrumb TrimOnClick="True" ItemClicked="OnBreadcrumbClicked">
  <rice:RiceBreadcrumbItem Icon="{x:Static icons:MaterialIconKind.HomeOutline}" Content="Home" />
  <rice:RiceBreadcrumbItem Content="Settings" />
  <rice:RiceBreadcrumbItem Content="Appearance" />
  <rice:RiceBreadcrumbItem Content="Colors" />
</rice:RiceBreadcrumb>
```

From data – a path of folders, each shown with its `ToString()` or an `ItemTemplate`:

```xml
<rice:RiceBreadcrumb ItemsSource="{Binding Path}" Command="{Binding OpenFolderCommand}" TrimOnClick="True" />
```

With `TrimOnClick` a click on a parent level removes the levels after it – from `Items`, or from an `ItemsSource` that is
a modifiable `IList` such as an `ObservableCollection` – which is "navigate back" in one line. Without it, handle
`ItemClicked` / `Command` and change the path yourself.

## One line, segments with menus

An editor's navigation bar or a status bar path – one line, the current location always in view, a segment opening the
items next to it:

```xml
<rice:RiceBreadcrumb IsSingleLine="True" ItemsSource="{Binding Scopes}" FlyoutProvider="{Binding SiblingsMenu}" />
```

```csharp
// The menu of a segment, from its data item; null keeps the click (ItemClicked / Command).
crumbs.FlyoutProvider = item => item is Scope scope ? MenuOf(scope.Siblings) : null;
```

With `IsSingleLine` the segments never wrap; when they do not fit, the start is cut (scrolled out) and the last
segment stays in view, also when the path grows or the room shrinks. A segment with a menu – its own
`RiceBreadcrumbItem.Flyout`, or one the `FlyoutProvider` gives for its item – opens it on click instead of navigating;
the last segment does too.

## Properties and events

| Member | Default | Description |
|--------|---------|-------------|
| `Items` / `ItemsSource` | | The levels, root first. `RiceBreadcrumbItem`s or data items. |
| `Command` | `null` | Run with the clicked item as parameter. |
| `TrimOnClick` | `false` | Removes the levels after the clicked one. Set `Handled` in `ItemClicked` to skip it once. |
| `ItemClicked` event | | `e.Item` (the data item or the `RiceBreadcrumbItem`), `e.Index`. |
| `TrimAfter(index)` | | Removes the levels after `index`. |
| `IsSingleLine` | `false` | One line: no wrapping, the start cut, the current location in view (`:single-line`). |
| `FlyoutProvider` | `null` | `Func<object?, FlyoutBase?>`: a segment's menu from its item, opened on click instead of navigating. |

`RiceBreadcrumbItem` has an optional `Icon` (`IImage`, `MaterialIconKind`, string or control) and `Flyout` (a menu it
opens on click), and is at most 240 px wide.

## Styling

`RiceBreadcrumbItem` pseudo classes: `:first` (no chevron), `:last` (current location), `:has-icon`, `:has-menu`. The items flow in a
`WrapPanel`, so a long path wraps instead of being cut; `IsSingleLine` keeps it on one line.
