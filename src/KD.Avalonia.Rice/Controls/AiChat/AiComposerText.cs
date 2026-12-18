namespace KD.Avalonia.Rice.Controls.AiChat;

/// <summary>A "/" or "@" being typed: the trigger character, where it is and the text typed after it.</summary>
internal readonly record struct ComposerTrigger(char Char, int Start, string Query)
{
    /// <summary>End of the replaced range (the caret).</summary>
    public int End => Start + 1 + Query.Length;
}

/// <summary>Text logic of the <see cref="RiceAiChat"/> prompt box: slash commands and "@" mentions.</summary>
internal static class AiComposerText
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
}
