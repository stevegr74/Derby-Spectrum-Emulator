using Derby.Tape;

namespace Derby.Linux;

internal sealed class DesktopTapeTransport(DesktopSession session, IDesktopDialogs dialogs)
{
    private const int ScaleSize = 100;
    private const string Rewind = "Rewind";
    private const string Play = "Play or resume tape";
    private const string Stop = "Stop tape";
    private const string Seek = "Seek on timeline...";

    internal void Show()
    {
        if (session.Machine.CaptureTapeDeck() is not { } deck)
        {
            dialogs.ShowMessage("No tape inserted. Use F6 to load a tape or F7 to insert one stopped.");
            return;
        }

        bool canSeek = deck.CanSeek && deck.State == TapeTransportState.Stopped;
        int position = Percent(deck, deck.Position);
        int filled = position / 5;
        string bar = "[" + new string('=', filled) + new string('-', 20 - filled) + "]";
        string status = deck.State == TapeTransportState.Ended ? "At end" : deck.State.ToString();
        string message = $"{deck.Timeline.FileName}\n{status}   {bar}   {position}%";
        message += canSeek
            ? "\nChoose the timeline or a named section. Seeking does not play the tape."
            : deck.State switch
            {
                TapeTransportState.Playing => "\nStop the tape to seek or jump to a section.",
                TapeTransportState.Ended => "\nRewind to return to the stopped tape.",
                _ => "\nThe loader is waiting to resume. Seeking is not available."
            };

        var actions = new List<string>();
        if (deck.State != TapeTransportState.Ended)
            actions.Add(deck.State == TapeTransportState.Playing ? Stop : Play);
        if (deck.CanSeek)
            actions.Add(Rewind);
        if (canSeek)
            actions.Add(Seek);

        var sections = new Dictionary<string, TapeSection>(StringComparer.Ordinal);
        if (canSeek)
        {
            foreach (TapeSection section in deck.Timeline.Sections)
            {
                // Numbered rows remain distinct when author-supplied section labels repeat.
                string label = $"{sections.Count + 1}. {section.Name.Replace('\r', ' ').Replace('\n', ' ')} ({Percent(deck, section.BlockIndex)}%)";
                sections.Add(label, section);
                actions.Add(label);
            }
        }

        if (actions.Count == 0)
        {
            dialogs.ShowMessage(message);
            return;
        }
        string? action = dialogs.ChooseAction("Tape Transport", message, actions.ToArray());
        switch (action)
        {
            case Play or Stop:
                session.Machine.TryToggleTapeDeck(deck.Timeline, deck.State);
                break;
            case Rewind:
                if (!session.TrySeekTape(deck, 0, rewind: true))
                    ReportUnavailable();
                break;
            case Seek when canSeek:
                if (dialogs.ChoosePosition("Seek on Timeline", "Tape position (% of the tape structure). Playback stays stopped.",
                        position, ScaleSize) is int selected && selected != position &&
                    !session.TryScrubTape(deck, selected * (double)deck.Timeline.BlockCount / ScaleSize))
                    ReportUnavailable();
                break;
            default:
                if (action != null && sections.TryGetValue(action, out TapeSection? section) &&
                    !session.TrySeekTape(deck, section.BlockIndex))
                    ReportUnavailable();
                break;
        }
    }

    private static int Percent(TapeDeckView deck, double position) => deck.Timeline.BlockCount == 0 ? 0
        : (int)Math.Round(Math.Clamp(position / deck.Timeline.BlockCount, 0, 1) * ScaleSize);

    private void ReportUnavailable() => dialogs.ShowMessage("The tape position could not be changed. Check that the same tape is stopped.");
}
