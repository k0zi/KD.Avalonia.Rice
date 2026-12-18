using KD.Avalonia.Rice.Controls.AiChat;
using Material.Icons;

namespace KD.Avalonia.Rice.Demo;

/// <summary>
/// Stands in for a real AI service in the demo: streams canned answers into a <see cref="RiceAiMessage"/> the way a
/// real client would stream the events of an API (thinking, text, tool calls, permission questions).
/// </summary>
internal sealed class FakeAiBackend
{
    public static readonly RiceAiChoice AskMode = new("ask", "Ask before edits", "Asks before it changes a file")
    {
        Icon = MaterialIconKind.HandBackLeftOutline,
    };

    public static readonly RiceAiChoice AcceptEditsMode = new("accept-edits", "Accept edits", "Edits files without asking")
    {
        Icon = MaterialIconKind.FileEditOutline,
    };

    public static readonly RiceAiChoice PlanMode = new("plan", "Plan mode", "Only reads and plans, changes nothing")
    {
        Icon = MaterialIconKind.ClipboardTextOutline,
    };

    public static readonly RiceAiChoice BypassMode = new("bypass", "Bypass permissions", "Runs everything without asking")
    {
        Icon = MaterialIconKind.ShieldOffOutline,
    };

    private const string OldCode = """
        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.MainWindow = new MainWindow();
            base.OnFrameworkInitializationCompleted();
        }
        """;

    private const string NewCode = """
        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                RiceSplashScreen.Run(desktop, () => new MainWindow(), LoadAsync);
            base.OnFrameworkInitializationCompleted();
        }
        """;

    private readonly Random _random = new(7);

    /// <summary>Writes the answer to <paramref name="prompt"/> into <paramref name="answer"/>; stops on cancel.</summary>
    public async Task<RiceAiUsage> AnswerAsync(RiceAiPrompt prompt, RiceAiMessage answer, CancellationToken cancellationToken)
    {
        var effort = prompt.Effort?.Id ?? "medium";
        var text = prompt.Text.ToLowerInvariant();
        await Task.Delay(500, cancellationToken);

        if (text.Contains("error"))
        {
            await ThinkAsync(answer, "The user wants to see a failure. I will pretend the service is busy.", cancellationToken);
            throw new InvalidOperationException("The model is overloaded right now (simulated error). Try again in a moment.");
        }

        if (effort != "low")
            await ThinkAsync(answer, ThoughtFor(text, effort), cancellationToken);

        if (prompt.Mentions.Count > 0 || text.Contains("fix") || text.Contains("splash") || text.Contains("file"))
            await EditFileAsync(prompt, answer, cancellationToken);
        else
            await WriteAsync(answer, ExplainAnswer, cancellationToken);

        var output = answer.Text.Length / 4;
        return new RiceAiUsage(1200 + prompt.Text.Length / 4 + _random.Next(800), output, Math.Round(output * 0.000015m, 4));
    }

    private async Task EditFileAsync(RiceAiPrompt prompt, RiceAiMessage answer, CancellationToken cancellationToken)
    {
        var path = prompt.Mentions.FirstOrDefault()?.InsertText ?? "src/App.axaml.cs";
        await WriteAsync(answer, $"I'll look at `{path}` first.", cancellationToken);

        var read = answer.AddToolCall("read_file", $"Read {path}", $$"""{ "path": "{{path}}" }""", MaterialIconKind.FileEyeOutline);
        await Task.Delay(900, cancellationToken);
        read.Complete(OldCode);

        if (prompt.PermissionMode?.Id == PlanMode.Id)
        {
            await WriteAsync(answer, """

                **Plan** (plan mode, nothing is changed):

                1. Replace `desktop.MainWindow = new MainWindow()` with `RiceSplashScreen.Run(...)`.
                2. Move the slow start-up work into `LoadAsync` and report the steps with `splash.Report(...)`.
                3. Run the app and check that the main window opens after the splash screen.
                """, cancellationToken);
            return;
        }

        await WriteAsync(answer, "The window is opened directly. I'll show a splash screen while the app loads.", cancellationToken);
        var edit = answer.AddToolCall("edit_file", $"Edit {path}", $$"""{ "path": "{{path}}", "lines": "12-17" }""",
            MaterialIconKind.FileEditOutline);
        edit.SetDiff(path, OldCode, NewCode);
        edit.IsExpanded = true;

        if (prompt.PermissionMode is null || prompt.PermissionMode.Id == AskMode.Id)
        {
            var choice = await answer.RequestPermissionAsync($"Edit {path}?", "Replace lines 12-17 (1 line changed)",
                toolCall: edit, cancellationToken: cancellationToken);
            if (!choice.IsAllow)
            {
                await WriteAsync(answer, "\nOK, I left the file unchanged. Tell me if you want another approach.", cancellationToken);
                return;
            }
        }

        await Task.Delay(600, cancellationToken);
        edit.Complete("Edited 1 line.");

        var build = answer.AddToolCall("bash", "Run dotnet build", "dotnet build", MaterialIconKind.Console);
        await Task.Delay(1400, cancellationToken);
        build.Complete("Build succeeded.\n    0 Warning(s)\n    0 Error(s)");

        await WriteAsync(answer, """

            Done. `App.OnFrameworkInitializationCompleted` now shows the **splash screen** with the app's name and
            version, runs `LoadAsync` and then opens the main window. The build succeeds.
            """, cancellationToken);
    }

    private static string ThoughtFor(string text, string effort) => effort switch
    {
        "max" or "high" =>
            "The user asks: \"" + text + "\". I should check what they already know, pick an example that runs as is, " +
            "and mention the edge cases. A short overview first, then the details, then code they can copy.",
        _ => "Short answer with an example should do.",
    };

    private const string ExplainAnswer = """
        Here is a short overview of the **Myers diff algorithm**, the one `git diff` uses:

        1. It looks for the *shortest edit script*: the fewest insertions and deletions that turn text A into text B.
        2. It walks diagonals of the edit graph; a diagonal step is a matching line and costs nothing.
        3. For every number of edits `d` it keeps the furthest point it reached on each diagonal `k`.

        ```csharp
        for (var d = 0; d <= max; d++)
        {
            for (var k = -d; k <= d; k += 2)
            {
                var x = k == -d || (k != d && v[k - 1] < v[k + 1]) ? v[k + 1] : v[k - 1] + 1;
                var y = x - k;
                while (x < a.Length && y < b.Length && a[x] == b[y]) { x++; y++; }
                v[k] = x;
                if (x >= a.Length && y >= b.Length) return d;
            }
        }
        ```

        | Text size | Typical edits | Speed |
        |-----------|---------------|-------|
        | small     | few           | instant |
        | large     | few           | fast, O((N+M)·D) |
        | large     | many          | slower |

        > Tip: `RiceDiffView` uses the same algorithm and also marks the changed words.
        """;

    private async Task ThinkAsync(RiceAiMessage answer, string thought, CancellationToken cancellationToken)
    {
        foreach (var chunk in Chunks(thought))
        {
            answer.AppendThinking(chunk);
            await Task.Delay(_random.Next(25, 60), cancellationToken);
        }
        answer.EndThinking();
    }

    private async Task WriteAsync(RiceAiMessage answer, string text, CancellationToken cancellationToken)
    {
        foreach (var chunk in Chunks(text))
        {
            answer.AppendText(chunk);
            await Task.Delay(_random.Next(12, 35), cancellationToken);
        }
    }

    // A few characters at a time, like the tokens of a real stream.
    private IEnumerable<string> Chunks(string text)
    {
        for (var i = 0; i < text.Length;)
        {
            var length = Math.Min(text.Length - i, _random.Next(2, 9));
            yield return text.Substring(i, length);
            i += length;
        }
    }
}
