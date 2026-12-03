using System.Text.Json;
using Derby.Tape;

namespace Derby.Linux;

internal sealed class DesktopTapeSides(DesktopSession session, IDesktopDialogs dialogs, TapeSidePairStore pairs)
{
    private const string Pair = "Pair another side...";
    private const string Remove = "Remove pairing";

    internal void Show(TapeDeckView deck)
    {
        if (session.TapePath is not string sourcePath || !IsCurrent(deck))
            return;

        try
        {
            TapeSidePairStore.Side? other = pairs.FindOther(deck.Timeline.Identity);
            if (other == null)
            {
                if (dialogs.ChooseAction("Tape Sides", "Pair this tape with another image. Neither tape will play.", Pair) == Pair &&
                    dialogs.ChooseFile("Choose the Other Tape Side", SdlDesktop.TapeFilter) is string path && IsCurrent(deck))
                    pairs.Add(new(deck.Timeline.Identity, sourcePath), TapeSideImage.Read(path).Side);
                return;
            }

            string switchAction = $"Switch to {other.Name.Replace('\r', ' ').Replace('\n', ' ')}";
            string? action = dialogs.ChooseAction("Tape Sides", "A side change keeps your game running and the tape stopped.",
                switchAction, Remove);
            if (action == switchAction)
                Switch(deck, sourcePath, other);
            else if (action == Remove && dialogs.Confirm("Remove Tape Pairing", "Remove the pairing? Bookmarks are kept.") &&
                     IsCurrent(deck))
                pairs.Remove(deck.Timeline.Identity);
        }
        catch (Exception ex) when (IsPairError(ex))
        {
            dialogs.ShowMessage(ex.Message);
        }
    }

    private void Switch(TapeDeckView deck, string sourcePath, TapeSidePairStore.Side other)
    {
        TapeSideImage? image = null;
        try
        {
            TapeSideImage candidate = TapeSideImage.Read(other.Path);
            if (candidate.Side.Identity == other.Identity)
                image = candidate;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

        if (image == null)
        {
            string? path = dialogs.ChooseFile($"Locate Original Tape Side: {other.Name}", SdlDesktop.TapeFilter);
            if (path == null)
                return;
            image = TapeSideImage.Read(path);
            if (image.Side.Identity != other.Identity)
                throw new InvalidOperationException("That file is not the saved tape side. The current tape has not changed.");
        }

        if (!session.TrySwitchTapeSide(deck.Timeline, image, other.Identity))
            throw new InvalidOperationException("The inserted tape changed or is no longer stopped.");

        try
        {
            pairs.Relocate(new(deck.Timeline.Identity, sourcePath));
            pairs.Relocate(image.Side);
        }
        catch (Exception ex) when (IsPairError(ex))
        {
            dialogs.ShowMessage($"The tape was switched, but its saved location could not be updated.\n{ex.Message}");
        }
    }

    private bool IsCurrent(TapeDeckView expected)
    {
        TapeDeckView? current = session.Machine.CaptureTapeDeck();
        return TapeSideImage.CanSwitch(current) && ReferenceEquals(current?.Timeline, expected.Timeline);
    }

    private static bool IsPairError(Exception ex) => SdlDesktop.MediaError(ex) || ex is JsonException;
}
