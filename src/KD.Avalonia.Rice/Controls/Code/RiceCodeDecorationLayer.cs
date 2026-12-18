using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>
/// Draws the decorations of a <see cref="RiceCodeTextPresenter"/>, which cannot draw anything but its text: one layer
/// lies under the presenter for the backgrounds, another over it for the underlines, squiggles and strike throughs.
/// </summary>
internal sealed class RiceCodeDecorationLayer : Control
{
    public static readonly StyledProperty<bool> IsOverTextProperty =
        AvaloniaProperty.Register<RiceCodeDecorationLayer, bool>(nameof(IsOverText));

    private RiceCodeTextPresenter? _presenter;

    static RiceCodeDecorationLayer()
    {
        AffectsRender<RiceCodeDecorationLayer>(IsOverTextProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<RiceCodeDecorationLayer>(false);
    }

    /// <summary>The layer over the text (lines); false: the one under it (backgrounds).</summary>
    public bool IsOverText
    {
        get => GetValue(IsOverTextProperty);
        set => SetValue(IsOverTextProperty, value);
    }

    internal RiceCodeTextPresenter? Presenter
    {
        get => _presenter;
        set
        {
            _presenter?.LayoutUpdated -= OnPresenterChanged;
            _presenter?.DecorationsDrawn -= OnDecorationsDrawn;
            _presenter = value;
            _presenter?.LayoutUpdated += OnPresenterChanged;
            _presenter?.DecorationsDrawn += OnDecorationsDrawn;
            InvalidateVisual();
        }
    }

    private void OnPresenterChanged(object? sender, EventArgs e) => InvalidateVisual();

    // The layout can be made while a layer draws (it asks the presenter for it): drawn again afterwards.
    private void OnDecorationsDrawn(object? sender, EventArgs e) =>
        global::Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual, global::Avalonia.Threading.DispatcherPriority.Render);

    public override void Render(DrawingContext context)
    {
        if (_presenter is not { } presenter || presenter.DrawnDecorations is not { Count: > 0 } decorations)
            return;
        var origin = presenter.TranslatePoint(default, this) ?? default;
        var length = presenter.Text?.Length ?? 0;
        if (IsOverText)
            presenter.Renderer.DrawLines(context, presenter.TextLayout, origin, decorations, length);
        else
            presenter.Renderer.DrawBackgrounds(context, presenter.TextLayout, origin, decorations, length);
    }
}
