namespace KD.Avalonia.Rice.Dialogs;

/// <summary>Where a dialog is shown.</summary>
public enum DialogPresentation
{
    /// <summary>A window of its own where there are windows; over the content in a browser or on mobile.</summary>
    Auto,

    /// <summary>Always a window of its own (<see cref="RiceDialogWindow"/>).</summary>
    Window,

    /// <summary>Over the content of the owner, also on a desktop.</summary>
    Overlay,
}
