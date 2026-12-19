using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using KD.Avalonia.Rice.Controls.Markdowns;
using KD.Avalonia.Rice.Theming;

namespace KD.Avalonia.Rice.Headless.Tests;

public class MermaidColorViewTests
{
    private const string Source = """
        flowchart LR
            A[Alarm] --> B[Fine]
            style A fill:#ff0000
        """;

    /// <summary>Pixels of the window that are (about) pure red.</summary>
    private static int RedPixels(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()!;
        var size = frame.PixelSize;
        var stride = size.Width * 4;
        var bytes = new byte[stride * size.Height];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new PixelRect(size), handle.AddrOfPinnedObject(), bytes.Length, stride);
        }
        finally
        {
            handle.Free();
        }
        var (r, b) = frame.Format == global::Avalonia.Platform.PixelFormat.Bgra8888 ? (2, 0) : (0, 2);
        var count = 0;
        for (var i = 0; i < bytes.Length; i += 4)
            if (bytes[i + r] > 230 && bytes[i + 1] < 30 && bytes[i + b] < 30)
                count++;
        return count;
    }

    [AvaloniaFact]
    public void A_styled_node_shows_its_fill_unless_turned_off_or_in_high_contrast()
    {
        var view = new MermaidView { Source = Source, ShowZoomControls = false };
        var window = new Window { Width = 500, Height = 300, Content = view };
        window.Show();

        Assert.True(RedPixels(window) > 200);

        view.ShowDiagramColors = false;
        Assert.Equal(0, RedPixels(window));
        view.ShowDiagramColors = true;
        Assert.True(RedPixels(window) > 200);

        try
        {
            ThemeManager.Instance.SetSystemHighContrast(true);
            Assert.Equal(0, RedPixels(window));
        }
        finally
        {
            ThemeManager.Instance.SetSystemHighContrast(false);
        }
        Assert.True(RedPixels(window) > 200);
        window.Close();
    }
}
