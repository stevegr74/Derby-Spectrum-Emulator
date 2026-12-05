using System.Diagnostics;
using System.Globalization;

namespace Derby.Linux;

internal interface IDesktopDialogs
{
    string? ChooseFile(string title, string filter);
    string? ChooseFolder(string title);
    string? ChooseAction(string title, string message, params string[] actions);
    string? ChooseQuickStateSlot(string message, params string[] slots);
    int? ChoosePosition(string title, string message, int value, int maximum);
    string? PromptText(string title, string message);
    bool Confirm(string title, string message);
    void ShowMessage(string message);
}

internal sealed class DesktopDialogs(nint window) : IDesktopDialogs
{
    public string? ChooseFile(string title, string filter) =>
        Run("--file-selection", "--title=DERBY - " + title, "--file-filter=" + filter).Selection;

    public string? ChooseFolder(string title) =>
        Run("--file-selection", "--directory", "--title=DERBY - " + title).Selection;

    public string? ChooseAction(string title, string message, params string[] actions) =>
        ChooseList(title, message, "--width=520", "--height=250", actions);

    public string? ChooseQuickStateSlot(string message, params string[] slots) =>
        ChooseList("Quick State Manager", message, "--width=650", "--height=365", slots);

    private static string? ChooseList(string title, string message, string width, string height, string[] rows) =>
        Run(["--list", "--title=DERBY - " + title, "--text=" + EscapeMarkup(message),
            "--column=Action", "--hide-header", width, height, "--", .. rows]).Selection;

    public bool Confirm(string title, string message) =>
        Run("--question", "--default-cancel", "--title=DERBY - " + title,
            "--no-markup", "--text=" + message).Accepted;

    public string? PromptText(string title, string message) =>
        Run("--entry", "--title=DERBY - " + title, "--text=" + EscapeMarkup(message)).Selection;

    public int? ChoosePosition(string title, string message, int value, int maximum)
    {
        string? selection = Run("--scale", "--title=DERBY - " + title, "--text=" + EscapeMarkup(message),
            "--width=520", "--ok-label=Seek", "--min-value=0", "--step=1",
            "--max-value=" + maximum.ToString(CultureInfo.InvariantCulture),
            "--value=" + value.ToString(CultureInfo.InvariantCulture)).Selection;
        return int.TryParse(selection, NumberStyles.None, CultureInfo.InvariantCulture, out int position)
            && position <= maximum ? position : null;
    }

    public void ShowMessage(string message) => Sdl.SDL_ShowSimpleMessageBox(0x40, "DERBY", message, window);

    private static string EscapeMarkup(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static (bool Accepted, string? Selection) Run(params string[] args)
    {
        var start = new ProcessStartInfo("zenity") { RedirectStandardOutput = true, UseShellExecute = false };
        foreach (string argument in args)
            start.ArgumentList.Add(argument);
        using Process dialog = Process.Start(start) ?? throw new InvalidOperationException("The Zenity dialog could not start.");
        string selection = dialog.StandardOutput.ReadToEnd().TrimEnd('\r', '\n');
        dialog.WaitForExit();
        return (dialog.ExitCode == 0, dialog.ExitCode == 0 && selection.Length != 0 ? selection : null);
    }
}
