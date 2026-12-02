using Derby.Linux;

internal sealed class ScriptedDialogs : IDesktopDialogs
{
    internal Queue<string?> Files { get; } = new();
    internal Queue<string?> Actions { get; } = new();
    internal Queue<bool> Confirmations { get; } = new();
    internal List<string> Messages { get; } = new();
    internal string? LastFilter { get; private set; }
    internal string? LastTitle { get; private set; }

    public string? ChooseFile(string title, string filter)
    {
        LastFilter = filter;
        return Files.Dequeue();
    }

    public string? ChooseAction(string title, string message, params string[] actions)
    {
        LastTitle = title;
        string? action = Actions.Dequeue();
        if (action != null && !actions.Contains(action))
            throw new NotSupportedException($"The '{title}' dialog did not offer '{action}'.");
        return action;
    }

    public bool Confirm(string title, string message) => Confirmations.Dequeue();
    public void ShowMessage(string message) => Messages.Add(message);
}
