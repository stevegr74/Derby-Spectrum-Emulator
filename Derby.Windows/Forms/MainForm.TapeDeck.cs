using Derby.Tape;

namespace Derby;

public partial class MainForm
{
    private TapeDeckForm? tapeDeck;
    private bool instantTapeLoading;
    private readonly TapeBookmarkStore tapeBookmarks = new();
    private readonly TapeSidePairStore tapeSidePairs = new();
    private readonly Dictionary<string, string> tapePaths = new(StringComparer.Ordinal);

    private void OpenTapeDeck()
    {
        if (tapeDeck is { IsDisposed: false })
        {
            tapeDeck.Activate();
            return;
        }

        var form = new TapeDeckForm(ReadTapeDeck, CaptureTapeBookmark, ControlTapeDeck,
            tapeBookmarks, ChooseTapeFromDialog, GetTapeOptions, ScrubTapeDeck, RenderTapePreview);
        tapeDeck = form;
        form.FormClosed += (_, _) => tapeDeck = null;
        form.Show(this);
    }

    private TapeSideAction[] GetTapeOptions(Form owner, TapeDeckView? deck) =>
    [
        .. GetTapeSideActions(owner, deck),
        new($"Instant tape loading: {(instantTapeLoading ? "On" : "Off")}",
            () => instantTapeLoading = !instantTapeLoading,
            "Applies to the next new tape load. Custom signals and tape stops keep their normal playback.")
    ];

    private TapeDeckView? ReadTapeDeck()
    {
        lock (machineLock)
            return machine.CaptureTapeDeck();
    }

    private TapeCue? CaptureTapeBookmark(TapeTimeline timeline)
    {
        lock (machineLock)
            return machine.CaptureTapeCue(timeline);
    }

    private bool ControlTapeDeck(TapeDeckView view, int? blockIndex, TapeCue? cue)
    {
        bool changed;
        TapeTransportState state;
        bool marker;
        lock (machineLock)
        {
            changed = blockIndex.HasValue
                ? machine.TrySeekTape(view.Timeline, blockIndex.Value, cue)
                : machine.TryToggleTapeDeck(view.Timeline, view.State);
            state = machine.TapeTransportState;
            marker = machine.IsTapeStoppedAtMarker;
        }

        if (!changed)
            return false;
        tapeTransportOverlay.SetObservedState(state, marker);
        if (state is TapeTransportState.Playing or TapeTransportState.Stopped)
            tapeTransportOverlay.Show(state, marker, frameClock.ElapsedTicks);
        UpdateTapeTransportMenuItem();
        return true;
    }

    private bool ScrubTapeDeck(TapeTimeline timeline, double position)
    {
        bool changed;
        lock (machineLock)
            changed = machine.TryScrubTape(timeline, position);
        if (changed)
        {
            tapeTransportOverlay.SetObservedState(TapeTransportState.Stopped, false);
            UpdateTapeTransportMenuItem();
        }
        return changed;
    }

    private short[]? RenderTapePreview(TapeTimeline timeline)
    {
        lock (machineLock)
            return machine.RenderTapePreview(timeline);
    }
}
