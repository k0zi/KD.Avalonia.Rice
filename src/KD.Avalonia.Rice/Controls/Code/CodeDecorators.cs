using KD.Avalonia.Rice.Controls.Markdowns;

namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>
/// The decorators of the languages: <see cref="For"/> gives the one registered for a language, else the built in
/// <see cref="RegexCodeDecorator"/> when <see cref="CodeHighlighter"/> knows the language, else none (plain text).
/// Register one at startup to color a language your own way in every Rice code control that does not get a
/// <c>Decorator</c> of its own; the controls showing code decorate it again when the registrations change.
/// </summary>
public static class CodeDecorators
{
    private static readonly Dictionary<string, Func<CodeDecorator>> s_factories = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, RegexCodeDecorator> s_builtIn = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Lock s_lock = new();

    /// <summary>Raised after <see cref="Register"/> or <see cref="Unregister"/>.</summary>
    public static event EventHandler? Changed;

    /// <summary>
    /// Colors <paramref name="language"/> (and, for a language <see cref="CodeHighlighter"/> knows, its other names:
    /// registering <c>csharp</c> covers <c>cs</c> and <c>c#</c> too) with decorators made by <paramref name="factory"/>.
    /// The factory is called for every text decorated, so a decorator may keep state of its own.
    /// </summary>
    public static void Register(string language, Func<CodeDecorator> factory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        ArgumentNullException.ThrowIfNull(factory);
        lock (s_lock)
            s_factories[language] = factory;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Takes back what <see cref="Register"/> did for <paramref name="language"/>; false when nothing was registered.</summary>
    public static bool Unregister(string language)
    {
        bool removed;
        lock (s_lock)
            removed = s_factories.Remove(language);
        if (removed)
            Changed?.Invoke(null, EventArgs.Empty);
        return removed;
    }

    /// <summary>Whether <paramref name="language"/> is colored: registered or built in.</summary>
    public static bool IsSupported(string? language) => Factory(language) is not null || CodeHighlighter.IsSupported(language);

    /// <summary>A decorator for <paramref name="language"/>; null when the language is unknown (plain text).</summary>
    public static CodeDecorator? For(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return null;
        if (Factory(language) is { } factory)
            return factory();
        if (!CodeHighlighter.IsSupported(language))
            return null;
        lock (s_lock)
        {
            if (!s_builtIn.TryGetValue(language, out var decorator))
                s_builtIn[language] = decorator = new RegexCodeDecorator(language);
            return decorator;
        }
    }

    private static Func<CodeDecorator>? Factory(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return null;
        lock (s_lock)
        {
            if (s_factories.Count == 0)
                return null;
            if (s_factories.TryGetValue(language, out var factory))
                return factory;
            // Another name of the same language: cs for a registered csharp, csharp for a registered cs.
            if (CodeHighlighter.LanguageName(language) is not { } name)
                return null;
            foreach (var (key, value) in s_factories)
            {
                if (string.Equals(CodeHighlighter.LanguageName(key), name, StringComparison.Ordinal))
                    return value;
            }
            return null;
        }
    }
}
