using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using KD.Avalonia.Rice.Theming;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// Drop-down of the installed font families, each shown in its own font, headed by the app's default font.
/// Selecting one replaces the font of the whole user interface immediately and persists the choice.
/// Hidden when the app does not allow choosing the font (<c>RiceOptions.AllowFontChoice</c>).
/// </summary>
public partial class FontSelector : UserControl
{
    private readonly ThemeManager _manager = ThemeManager.Instance;
    private bool _isUpdating;

    public FontSelector()
    {
        InitializeComponent();
        FontList.SelectionChanged += (_, _) =>
        {
            if (!_isUpdating && FontList.SelectedItem is FontChoice choice && _manager.HasFontChoice)
                _manager.SetFont(choice.Name);
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _manager.PropertyChanged += OnManagerPropertyChanged;
        Refresh(rebuild: true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _manager.PropertyChanged -= OnManagerPropertyChanged;
    }

    private void OnManagerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // A null name comes from Configure: options (default font, AllowFontChoice) may have changed too.
        if (e.PropertyName is null or nameof(ThemeManager.SelectedFontName))
            Refresh(rebuild: e.PropertyName is null);
    }

    private void Refresh(bool rebuild)
    {
        IsVisible = _manager.HasFontChoice;
        if (!IsVisible)
            return;

        _isUpdating = true;
        try
        {
            if (rebuild || FontList.ItemsSource is null)
                FontList.ItemsSource = CreateChoices(_manager);
            var choices = (IReadOnlyList<FontChoice>)FontList.ItemsSource!;
            FontList.SelectedItem = choices.FirstOrDefault(c => c.Name is not null
                                        && string.Equals(c.Name, _manager.SelectedFontName, StringComparison.OrdinalIgnoreCase))
                                    ?? choices[0];
        }
        finally
        {
            _isUpdating = false;
        }
    }

    internal static IReadOnlyList<FontChoice> CreateChoices(ThemeManager manager)
    {
        var defaultFont = manager.DefaultFontFamily;
        var choices = new List<FontChoice>
        {
            new(null, string.Format(RiceStrings.DefaultFont, DisplayName(defaultFont)), defaultFont),
        };
        choices.AddRange(manager.SystemFontNames.Select(name => new FontChoice(name, name, new FontFamily(name))));
        return choices;
    }

    // Show the family that is actually used: FontFamily.Default is named "$Default", Fluent's default font is a
    // list ("fonts:Inter#Inter, $Default") of which the first available one wins.
    private static string DisplayName(FontFamily family)
    {
        try
        {
            return FontManager.Current.TryGetGlyphTypeface(new Typeface(family), out var typeface) ? typeface.FamilyName : family.Name;
        }
        catch (InvalidOperationException)
        {
            return family.Name;
        }
    }
}

/// <summary>An item of <see cref="FontSelector"/>: a font family name (null for the app's default font).</summary>
internal sealed record FontChoice(string? Name, string Label, FontFamily Preview)
{
    // ComboBox text search matches what ToString returns.
    public override string ToString() => Label;
}
