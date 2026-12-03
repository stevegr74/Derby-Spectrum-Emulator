using Derby.Tape;

namespace Derby.Linux;

internal sealed class DesktopTapeTransport(DesktopSession session, IDesktopDialogs dialogs, TapeBookmarkStore bookmarks)
{
    private const int ScaleSize = 100;
    private const string Rewind = "Rewind";
    private const string Play = "Play or resume tape";
    private const string Stop = "Stop tape";
    private const string Seek = "Seek on timeline...";
    private const string Bookmarks = "Bookmarks...";
    private const string TapeSides = "Tape sides...";
    private const string AddBookmark = "Add bookmark...";
    private const string DeleteBookmark = "Delete bookmark...";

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
            ? "\nChoose the timeline, a named section, or a bookmark. Seeking does not play the tape."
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
        {
            actions.Add(Seek);
            actions.Add(Bookmarks);
        }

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

        if (TapeSideImage.CanSwitch(deck) && session.TapePath != null)
            actions.Add(TapeSides);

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
            case Bookmarks when canSeek:
                ShowBookmarks(deck);
                break;
            case TapeSides:
                new DesktopTapeSides(session, dialogs, new TapeSidePairStore()).Show(deck);
                break;
            default:
                if (action != null && sections.TryGetValue(action, out TapeSection? section) &&
                    !session.TrySeekTape(deck, section.BlockIndex))
                    ReportUnavailable();
                break;
        }
    }

    private void ShowBookmarks(TapeDeckView deck)
    {
        TapeCue? cue = session.Machine.CaptureTapeCue(deck.Timeline);
        var entries = bookmarks.For(deck.Timeline);
        var rows = new Dictionary<string, TapeBookmarkStore.Bookmark>(StringComparer.Ordinal);
        for (int i = 0; i < entries.Count; i++)
            rows.Add($"{i + 1}. {entries[i].Name.Replace('\r', ' ').Replace('\n', ' ')}", entries[i]);

        var actions = new List<string>();
        if (cue != null)
            actions.Add(AddBookmark);
        actions.AddRange(rows.Keys);
        if (rows.Count > 0)
            actions.Add(DeleteBookmark);
        if (actions.Count == 0)
        {
            dialogs.ShowMessage("There is no playable tape position to bookmark here.");
            return;
        }

        string? selection = dialogs.ChooseAction("Tape Bookmarks", "Choose a bookmark to jump to it without playing.",
            actions.ToArray());
        if (selection == AddBookmark && cue != null)
        {
            string? name = dialogs.PromptText("Add Tape Bookmark", "Name this tape position (up to 60 characters):")?.Trim();
            if (string.IsNullOrEmpty(name))
                return;
            if (name.Length > 60 || name.Any(char.IsControl))
                dialogs.ShowMessage("Use a bookmark name up to 60 characters, on one line.");
            else
                SaveBookmark(deck, null, new(Guid.NewGuid(), name, cue));
        }
        else if (selection == DeleteBookmark)
        {
            string? selected = dialogs.ChooseAction("Delete Tape Bookmark", "Choose the bookmark to delete.",
                rows.Keys.ToArray());
            if (selected != null && rows.TryGetValue(selected, out var bookmark) &&
                dialogs.Confirm("Delete Tape Bookmark", $"Delete \"{bookmark.Name}\"?"))
                SaveBookmark(deck, bookmark, null);
        }
        else if (selection != null && rows.TryGetValue(selection, out var bookmark) &&
                 !session.TrySeekTape(deck, bookmark.Cue.BlockIndex, cue: bookmark.Cue))
        {
            ReportUnavailable();
        }
    }

    private void SaveBookmark(TapeDeckView deck, TapeBookmarkStore.Bookmark? previous, TapeBookmarkStore.Bookmark? replacement)
    {
        if (!bookmarks.TryChange(deck.Timeline, previous, replacement))
            dialogs.ShowMessage("The bookmark could not be saved. Check that the bookmark storage is writable.");
    }

    private static int Percent(TapeDeckView deck, double position) => deck.Timeline.BlockCount == 0 ? 0
        : (int)Math.Round(Math.Clamp(position / deck.Timeline.BlockCount, 0, 1) * ScaleSize);

    private void ReportUnavailable() => dialogs.ShowMessage("The tape position could not be changed. Check that the same tape is stopped.");
}
