using System.Globalization;
using System.Text.RegularExpressions;

namespace KD.Avalonia.Rice.Controls.AiChat;

/// <summary>A "/" or "@" being typed: the trigger character, where it is and the text typed after it.</summary>
internal readonly record struct ComposerTrigger(char Char, int Start, string Query)
{
    /// <summary>End of the replaced range (the caret).</summary>
    public int End => Start + 1 + Query.Length;
}

/// <summary>Text logic of the <see cref="RiceAiChat"/> prompt box: slash commands and "@" mentions.</summary>
internal static partial class AiComposerText
{
    /// <summary>
    /// The trigger before the caret: "/" as the first character of the prompt, or "@" at the start of a word, with
    /// no white space up to the caret. Null when the caret is not in such a word.
    /// </summary>
    public static ComposerTrigger? FindTrigger(string? text, int caret)
    {
        if (string.IsNullOrEmpty(text) || caret <= 0 || caret > text.Length)
            return null;

        var start = caret - 1;
        while (start >= 0 && !char.IsWhiteSpace(text[start]) && text[start] != '@')
            start--;
        if (start >= 0 && text[start] == '@' && (start == 0 || char.IsWhiteSpace(text[start - 1])))
            return new ComposerTrigger('@', start, text[(start + 1)..caret]);

        if (text[0] == '/' && !text.AsSpan(0, caret).ContainsAny(" \t\r\n"))
            return new ComposerTrigger('/', 0, text[1..caret]);
        return null;
    }

    /// <summary>Puts <paramref name="value"/> (with the trigger character and a space) in place of the trigger.</summary>
    public static (string Text, int Caret) Apply(string text, ComposerTrigger trigger, string value)
    {
        var replacement = $"{trigger.Char}{value} ";
        var end = Math.Min(trigger.End, text.Length);
        // A space already after the word is reused instead of doubled.
        if (end < text.Length && text[end] == ' ')
            end++;
        var result = string.Concat(text.AsSpan(0, trigger.Start), replacement, text.AsSpan(end));
        return (result, trigger.Start + replacement.Length);
    }

    /// <summary>
    /// The slash commands matching <paramref name="query"/>, best first (fuzzy, as the command palette); all of them, in
    /// their order, for an empty query.
    /// </summary>
    public static List<(RiceAiSlashCommand Command, int[] Positions)> FilterCommands(IEnumerable<RiceAiSlashCommand> commands,
        string query)
    {
        if (query.Length == 0)
            return commands.Select(c => (c, Array.Empty<int>())).ToList();
        return commands
            .Select((command, index) => (command, index, match: FuzzyMatcher.Match(query, command.Name)))
            .Where(x => x.match is not null)
            .OrderByDescending(x => x.match!.Value.Score)
            .ThenBy(x => x.index)
            .Select(x => (x.command, x.match!.Value.Positions))
            .ToList();
    }

    /// <summary>
    /// The command a prompt starts with ("/name" then the end or white space) and the text after it; null when the
    /// prompt does not start with a known command.
    /// </summary>
    public static (RiceAiSlashCommand Command, string Arguments)? ParseCommand(string text, IEnumerable<RiceAiSlashCommand>? commands)
    {
        if (commands is null || text.Length < 2 || text[0] != '/')
            return null;
        var end = 1;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
            end++;
        var name = text[1..end];
        var command = commands.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        return command is null ? null : (command, text[end..].Trim());
    }

    /// <summary>The picked mentions whose "@text" is still in the prompt, each once.</summary>
    public static List<RiceAiMention> MentionsIn(string text, IEnumerable<RiceAiMention> picked) =>
        picked.Where(m => ContainsMention(text, m.InsertText))
            .DistinctBy(m => m.InsertText)
            .ToList();

    private static bool ContainsMention(string text, string value)
    {
        var token = "@" + value;
        for (var index = text.IndexOf(token, StringComparison.Ordinal); index >= 0;
             index = text.IndexOf(token, index + 1, StringComparison.Ordinal))
        {
            var end = index + token.Length;
            var startsWord = index == 0 || char.IsWhiteSpace(text[index - 1]);
            var endsWord = end == text.Length || char.IsWhiteSpace(text[end]) || char.IsPunctuation(text[end]);
            if (startsWord && endsWord)
                return true;
        }
        return false;
    }

    [GeneratedRegex(@"^([ \t]*)(?:(\d{1,3})([.)])|([-*+•]))( +)")]
    private static partial Regex ListItem();

    /// <summary>
    /// Shift+Enter on a list item ("- ", "* ", "1. ", "2) "): the next item's marker after a new line, or, on an item
    /// with nothing after its marker, the marker removed (the list ends). The range to replace and its new text; null
    /// when the caret is not after the marker of a list item.
    /// </summary>
    public static (int Start, int End, string Text)? ContinueList(string text, int at)
    {
        at = Math.Clamp(at, 0, text.Length);
        var start = at == 0 ? 0 : text.LastIndexOf('\n', at - 1) + 1;
        var newline = text.IndexOf('\n', at);
        var end = newline < 0 ? text.Length : newline;
        var match = ListItem().Match(text[start..end]);
        if (!match.Success || at < start + match.Length)
            return null;
        if (text[(start + match.Length)..end].Trim().Length == 0)
            return (start, start + match.Length, "");

        var marker = match.Groups[2].Success
            ? (int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) + 1).ToString(CultureInfo.InvariantCulture) + match.Groups[3].Value
            : match.Groups[4].Value;
        return (at, at, "\n" + match.Groups[1].Value + marker + match.Groups[5].Value);
    }

    /// <summary>A path as a model reads it: in quotes when it has white space.</summary>
    public static string QuotePath(string path) =>
        path.Any(char.IsWhiteSpace) ? "\"" + path.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" : path;

    /// <summary>
    /// <paramref name="inserted"/> put in place of the selection, spaced from the words around it when
    /// <paramref name="spaced"/>; the new text and where the caret goes.
    /// </summary>
    public static (string Text, int Caret) Insert(string text, int selectionStart, int selectionEnd, string inserted, bool spaced)
    {
        var from = Math.Clamp(Math.Min(selectionStart, selectionEnd), 0, text.Length);
        var to = Math.Clamp(Math.Max(selectionStart, selectionEnd), 0, text.Length);
        var before = text[..from];
        var after = text[to..];
        if (!spaced)
            return (before + inserted + after, from + inserted.Length);
        var head = before + (before.Length > 0 && !char.IsWhiteSpace(before[^1]) ? " " : "") + inserted;
        return after.Length > 0 && char.IsWhiteSpace(after[0])
            ? (head + after, head.Length + 1)
            : (head + " " + after, head.Length + 1);
    }
}

/// <summary>
/// ↑ and ↓ in the prompt box, as in a terminal: through what was sent before, the newest first; past the newest, the
/// draft that was being typed. A draft is left only with the caret at its very start; a recalled prompt from its first
/// line (↑) or its last line (↓), so the arrows still move in a prompt of more lines.
/// </summary>
internal sealed class AiPromptHistory
{
    private List<string> _list = [];
    private string _draft = "";

    /// <summary>Where in the list the prompt box is: -1 is the user's own draft.</summary>
    public int At { get; private set; } = -1;

    /// <summary>The user typed: the next ↑ starts from the newest again.</summary>
    public void Reset() => At = -1;

    /// <summary>The text for the prompt box after ↑ (<paramref name="older"/>) or ↓; null: the key moves the caret as usual.</summary>
    public string? Step(bool older, string text, int selectionStart, int selectionEnd, Func<IEnumerable<string>> sent)
    {
        var before = text[..Math.Clamp(selectionStart, 0, text.Length)];
        var after = text[Math.Clamp(selectionEnd, 0, text.Length)..];
        if (older && At < 0 && before.Length > 0)
            return null;
        if (older ? before.Contains('\n') : At < 0 || after.Contains('\n'))
            return null;

        if (At < 0)
        {
            _list = sent().Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().ToList();
            _draft = text;
        }
        var next = At + (older ? 1 : -1);
        if (next >= _list.Count)
            return null;
        At = next;
        return next < 0 ? _draft : _list[next];
    }
}
