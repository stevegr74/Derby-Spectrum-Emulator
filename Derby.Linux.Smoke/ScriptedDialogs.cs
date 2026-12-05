using Derby.Linux;

internal sealed class ScriptedDialogs : IDesktopDialogs
{
    internal Queue<string?> Files { get; } = new();
    internal Queue<string?> Folders { get; } = new();
    internal Queue<string?> Actions { get; } = new();
    internal Queue<Func<string[], string?>> ActionSelectors { get; } = new();
    internal Queue<int?> Positions { get; } = new();
    internal Queue<string?> Text { get; } = new();
    internal Queue<bool> Confirmations { get; } = new();
    internal List<string> Messages { get; } = new();
    internal string? LastFilter { get; private set; }
    internal string? LastTitle { get; private set; }
    internal string? LastMessage { get; private set; }
    internal IReadOnlyList<string> LastActions { get; private set; } = [];
    internal int? LastPosition { get; private set; }

    public string? ChooseFile(string title, string filter)
    {
        LastFilter = filter;
        return Files.Dequeue();
    }

    public string? ChooseFolder(string title) => Folders.Dequeue();

    public string? ChooseAction(string title, string message, params string[] actions)
    {
        LastTitle = title;
        LastMessage = message;
        LastActions = actions;
        string? action = ActionSelectors.TryDequeue(out var select) ? select(actions) : Actions.Dequeue();
        if (action != null && !actions.Contains(action))
            throw new NotSupportedException($"The '{title}' dialog did not offer '{action}'.");
        return action;
    }

    public int? ChoosePosition(string title, string message, int value, int maximum)
    {
        LastPosition = value;
        return Positions.Dequeue();
    }

    public string? ChooseQuickStateSlot(string message, params string[] slots) =>
        ChooseAction("Quick State Manager", message, slots);

    public bool Confirm(string title, string message) => Confirmations.Dequeue();
    public string? PromptText(string title, string message) => Text.Dequeue();
    public void ShowMessage(string message) => Messages.Add(message);
}
