namespace Derby.Linux;

internal sealed class DesktopQuickStates(DesktopSession session, IDesktopDialogs dialogs, QuickStateArchive archive)
{
    private const string Title = "Quick State Manager";
    private const string Save = "Save";
    private const string Load = "Load";
    private const string Delete = "Delete";
    private SavedQuickState?[]? saved;
    private readonly LiveQuickState?[] live = new LiveQuickState?[QuickStateArchive.SlotCount];

    internal sealed record LiveQuickState(SpectrumMachine.QuickState MachineState, string? TapePath);

    internal void Show()
    {
        if (session.QuickStateUnavailableReason is string reason)
        {
            dialogs.ShowMessage(reason);
            return;
        }

        saved ??= archive.Load();
        string status = "Paused. Choose one of eight slots.";
        while (true)
        {
            string[] rows = saved.Select(DescribeSlot).ToArray();
            int index = Array.IndexOf(rows, dialogs.ChooseQuickStateSlot(status, rows));
            if (index < 0)
                return;

            SavedQuickState? slot = saved[index];
            string[] actions = slot == null ? [Save] : [Load, Save, Delete];
            switch (dialogs.ChooseAction(Title, rows[index], actions))
            {
                case Save when slot == null || dialogs.Confirm(Title, $"Replace the Quick State in slot {index + 1}?"):
                    (saved[index], live[index]) = session.CaptureQuickState();
                    Persist();
                    status = $"Paused. Saved slot {index + 1}.";
                    break;
                case Load when slot != null:
                    session.RestoreQuickState(slot, live[index]);
                    return;
                case Delete when slot != null && dialogs.Confirm(Title, $"Delete the Quick State in slot {index + 1}?"):
                    saved[index] = null;
                    live[index] = null;
                    Persist();
                    status = $"Paused. Deleted slot {index + 1}.";
                    break;
            }
        }
    }

    private static string DescribeSlot(SavedQuickState? slot, int index)
    {
        if (slot == null)
            return $"Slot {index + 1} | Empty";
        string name = slot.MediaName?.Replace('\r', ' ').Replace('\n', ' ') ?? "No media";
        return $"Slot {index + 1} | {slot.Profile.Label()} | {name} | {slot.CapturedAtUtc.ToLocalTime():g}";
    }

    private void Persist()
    {
        try { archive.Save(saved!); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            dialogs.ShowMessage($"The changes apply to this session, but the Quick State archive could not be updated.\n{exception.Message}");
        }
    }
}
