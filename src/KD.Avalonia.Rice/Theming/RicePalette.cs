using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace KD.Avalonia.Rice.Theming;

/// <summary>
/// Colors of one theme variant (light or dark). Only the four core colors are required,
/// the rest is derived from them but can be overridden with object initializers.
/// </summary>
public sealed record RicePalette(Color Accent, Color Background, Color Surface, Color Foreground)
{
    public Color AccentForeground { get; init; } = ColorMath.ContrastingForeground(Accent);
    public Color SurfaceAlt { get; init; } = ColorMath.Blend(Surface, Foreground, 0.08);
    public Color ForegroundMuted { get; init; } = ColorMath.Blend(Foreground, Background, 0.35);
    public Color Border { get; init; } = ColorMath.Blend(Background, Foreground, 0.16);
    /// <summary>
    /// Chrome color, for side bars and tool bars of your own that should stand out from the window background. The
    /// title bar, the side menu and the activity bar of the library do not use it, they blend into the background.
    /// </summary>
    public Color TitleBarBackground { get; init; } = Surface;

    /// <summary>Text and icons on <see cref="TitleBarBackground"/>.</summary>
    public Color TitleBarForeground { get; init; } = Foreground;
    public Color Danger { get; init; } = Color.Parse("#E81123");

    /// <summary>Text on <see cref="Danger"/>; derived from it unless set.</summary>
    public Color DangerForeground
    {
        get => _dangerForeground ?? ColorMath.ContrastingForeground(Danger);
        init => _dangerForeground = value;
    }

    private readonly Color? _dangerForeground;

    /// <summary>Success color, e.g. of success toasts.</summary>
    public Color Success { get; init; } = Color.Parse("#2E9E5B");

    /// <summary>Text on <see cref="Success"/>; derived from it unless set.</summary>
    public Color SuccessForeground
    {
        get => _successForeground ?? ColorMath.ContrastingForeground(Success);
        init => _successForeground = value;
    }

    private readonly Color? _successForeground;

    /// <summary>Warning color, e.g. of warning toasts.</summary>
    public Color Warning { get; init; } = Color.Parse("#E0A100");

    /// <summary>Text on <see cref="Warning"/>; derived from it unless set.</summary>
    public Color WarningForeground
    {
        get => _warningForeground ?? ColorMath.ContrastingForeground(Warning);
        init => _warningForeground = value;
    }

    private readonly Color? _warningForeground;

    /// <summary>
    /// Large top left blob of gradient windows (<c>RiceWindowMaterial.Gradient</c>); a pastel of the accent unless set.
    /// </summary>
    public Color Gradient1 { get; init; } = ColorMath.Pastel(Accent, Background);

    /// <summary>Blob on the right of gradient windows; a pastel of a lighter shade of the accent unless set.</summary>
    public Color Gradient2 { get; init; } = ColorMath.Pastel(ColorMath.Shade(Accent, 0.12), Background);

    /// <summary>Blob at the bottom of gradient windows; a pastel of a darker shade of the accent unless set.</summary>
    public Color Gradient3 { get; init; } = ColorMath.Pastel(ColorMath.Shade(Accent, -0.12), Background);

    /// <summary>
    /// A high contrast palette: the in-between tones of the standard controls (secondary and placeholder text, disabled
    /// controls, scroll bars) are drawn in <see cref="ForegroundMuted"/> rather than blended towards the background.
    /// </summary>
    public bool IsHighContrast { get; init; }

    public bool IsDark => ColorMath.Luminance(Background) < 0.5;

    /// <summary>Background, surface, accent and foreground brushes for previews.</summary>
    public IReadOnlyList<IBrush> Swatches =>
    [
        new ImmutableSolidColorBrush(Background),
        new ImmutableSolidColorBrush(Surface),
        new ImmutableSolidColorBrush(Accent),
        new ImmutableSolidColorBrush(Foreground),
    ];
}

internal static class ColorMath
{
    public static Color Blend(Color from, Color to, double amount) => Color.FromRgb(
        Lerp(from.R, to.R, amount),
        Lerp(from.G, to.G, amount),
        Lerp(from.B, to.B, amount));

    public static double Luminance(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    public static Color ContrastingForeground(Color background) =>
        Luminance(background) > 0.6 ? Color.Parse("#1A1A1A") : Colors.White;

    public static Color WithAlpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    /// <summary>The relative luminance of WCAG 2.2: 0 for black, 1 for white.</summary>
    public static double RelativeLuminance(Color c)
    {
        static double Channel(byte value)
        {
            var v = value / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
    }

    /// <summary>The contrast ratio of WCAG 2.2 between two opaque colors, from 1 to 21 (AA text: 4.5, AAA text: 7).</summary>
    public static double ContrastRatio(Color a, Color b)
    {
        var (la, lb) = (RelativeLuminance(a), RelativeLuminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>
    /// The color drawn towards the text color until it can be read (AA: 4.5) on all of the backgrounds; unchanged when it
    /// already can. Where the text color itself falls short (Solarized), on towards black or white.
    /// </summary>
    public static Color Readable(Color c, Color foreground, params ReadOnlySpan<Color> backgrounds)
    {
        var end = Luminance(foreground) < 0.5 ? Colors.Black : Colors.White;
        for (var step = 0; step <= 40; step++)
        {
            var candidate = step <= 20 ? Blend(c, foreground, step * 0.05) : Blend(foreground, end, (step - 20) * 0.05);
            var readable = true;
            foreach (var background in backgrounds)
                readable &= ContrastRatio(candidate, background) >= 4.5;
            if (readable)
                return candidate;
        }
        return end;
    }

    /// <summary>
    /// Soft version of a color for large areas: saturation capped and the color drawn towards the background,
    /// so it turns pastel on light backgrounds and muted on dark ones.
    /// </summary>
    public static Color Pastel(Color c, Color background)
    {
        var hsl = c.ToHsl();
        return Blend(HslColor.ToRgb(hsl.H, Math.Min(hsl.S * 0.6, 0.5), hsl.L, 1), background, 0.3);
    }

    /// <summary>The same hue and saturation, <paramref name="lightness"/> lighter (negative: darker), kept within 0.1–0.9.</summary>
    public static Color Shade(Color c, double lightness)
    {
        var hsl = c.ToHsl();
        return HslColor.ToRgb(hsl.H, hsl.S, Math.Clamp(hsl.L + lightness, 0.1, 0.9), hsl.A);
    }

    private static byte Lerp(byte a, byte b, double t) => (byte)Math.Round(a + (b - a) * t);
}
