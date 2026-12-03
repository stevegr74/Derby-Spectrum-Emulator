using Derby;
using Derby.Linux;
using Derby.Tape;

internal static class TapeSidePairSmoke
{
    internal static void RunPhase(string phase, string directory)
    {
        string first = Path.Combine(directory, "side-a.tzx");
        string second = Path.Combine(directory, "side-b.tap");
        string moved = Path.Combine(directory, "side-b-moved.tap");
        string pairFile = Path.Combine(directory, "derby", "tape-side-pairs.json");
        var session = new DesktopSession(Path.Combine(AppContext.BaseDirectory, "ROMs"), DesktopMachineProfile.Spectrum128K);
        var dialogs = new ScriptedDialogs();
        var transport = new DesktopTapeTransport(session, dialogs, new TapeBookmarkStore());
        session.LoadTape(first, insertOnly: true);
        SpectrumMachine machine = session.Machine;
        ushort pc = machine.Cpu.Regs.PC;
        ulong time = machine.Cpu.TStates;
        TapeDeckView original = machine.CaptureTapeDeck()!;

        switch (phase)
        {
            case "save":
                dialogs.Files.Enqueue(null);
                Select("Pair another side...");
                Check(!File.Exists(pairFile), "Canceling the picker saved a pair.");
                dialogs.Files.Enqueue(first);
                Select("Pair another side...");
                Check(dialogs.Messages.Count == 1 && !File.Exists(pairFile), "Pairing the same image succeeded.");
                dialogs.Messages.Clear();
                dialogs.Files.Enqueue(second);
                Select("Pair another side...");
                Check(File.Exists(pairFile), "The pair was not written under XDG_DATA_HOME.");
                CheckUnchanged();
                break;
            case "restore":
                session.ToggleTape();
                dialogs.Actions.Enqueue(null);
                transport.Show();
                Check(!dialogs.LastActions.Contains("Tape sides..."), "Side pairing was available during playback.");
                session.ToggleTape();
                session.LoadTape(first, insertOnly: true);
                original = machine.CaptureTapeDeck()!;
                File.Move(second, moved);
                dialogs.Files.Enqueue(null);
                Select("Switch to side-b.tap");
                CheckUnchanged();
                dialogs.Files.Enqueue(first);
                Select("Switch to side-b.tap");
                Check(dialogs.Messages.Count == 1, "Wrong media was not reported.");
                dialogs.Messages.Clear();
                CheckUnchanged();
                dialogs.Files.Enqueue(moved);
                Select("Switch to side-b.tap");
                Check(session.TapePath == moved && session.TapeStatus == TapeTransportState.Stopped,
                    "Relocation did not mount the replacement stopped.");
                Select("Switch to side-a.tzx");
                Check(session.TapePath == first && session.TapeStatus == TapeTransportState.Stopped,
                    "The pair did not switch back while stopped.");
                Select("Switch to side-b-moved.tap");
                Check(session.TapePath == moved && session.TapeStatus == TapeTransportState.Stopped,
                    "The saved location was not updated.");
                dialogs.Confirmations.Enqueue(true);
                Select("Remove pairing");
                break;
            case "removed":
                Select(null);
                Check(dialogs.LastActions.SequenceEqual(new[] { "Pair another side..." }), "Removal did not persist.");
                CheckUnchanged();
                break;
            default:
                throw new ArgumentException("Unknown side-pair test phase.", nameof(phase));
        }
        Check(ReferenceEquals(machine, session.Machine) && machine.Cpu.Regs.PC == pc && machine.Cpu.TStates == time,
            "A tape-pair action reset or executed the emulated machine.");
        Check(dialogs.Messages.Count == 0, string.Join(", ", dialogs.Messages));

        void Select(string? action)
        {
            dialogs.Actions.Enqueue("Tape sides...");
            dialogs.Actions.Enqueue(action);
            transport.Show();
        }

        void CheckUnchanged() =>
            Check(ReferenceEquals(original.Timeline, machine.CaptureTapeDeck()?.Timeline) &&
                session.TapeStatus == TapeTransportState.Stopped, "An unsuccessful pairing action changed the tape.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
