using System.Text.Json;
using Derby;
using Derby.Linux;
using Derby.Tape;

internal static class QuickStateSmoke
{
    private const ushort MarkerAddress = 0x9000;
    private const int F10 = 67;

    internal static void RunPhase(string phase, string directory)
    {
        string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
        var session = new DesktopSession(roms, DesktopMachineProfile.Spectrum128K);
        var dialogs = new ScriptedDialogs();
        using var desktop = new SdlDesktop(session, dialogs);
        var archive = new QuickStateArchive();

        switch (phase)
        {
            case "save":
                session.SelectModel(DesktopMachineProfile.Spectrum48K);
                Step(110);
                Check(session.Machine.BorderColor == 7, "48K BASIC did not start.");
                session.Machine.PokeMemory(MarkerAddress, 0x5A);
                ulong savedTime = session.Machine.Cpu.TStates;
                Select("Slot 1 | Empty", "Save", close: true);
                Check(dialogs.LastActions.Count == 8 && dialogs.LastActions[7] == "Slot 8 | Empty" &&
                    session.Machine.Cpu.TStates == savedTime, "F10 did not show eight slots while emulation was paused.");

                session.Machine.PokeMemory(MarkerAddress, 0);
                string file = Path.Combine(directory, "native.tzx");
                session.LoadTape(file, insertOnly: true);
                StartRomLoad(session.Machine);
                Send(Sdl.KeyDown, 62); // F5.
                Send(Sdl.KeyUp, 62);
                Step(50);
                SpectrumMachine loading = session.Machine;
                Check(loading.MountedTape != null && session.TapeStatus == TapeTransportState.Playing &&
                    loading.Cpu.Regs.PC is >= 0x0556 and <= 0x0605 &&
                    loading.PeekMemory(MarkerAddress) == 0,
                    $"The ROM tape load did not reach an in-flight state: PC={loading.Cpu.Regs.PC:X4}, " +
                    $"transport={session.TapeStatus}, {loading.MountedTape?.DebugPlaybackState}.");
                string cue = TapeState(loading);
                ushort pc = loading.Cpu.Regs.PC;
                ulong time = loading.Cpu.TStates;
                Select("Slot 8 | Empty", "Save", close: true);
                string savedRow = dialogs.LastActions[7];
                Check(savedRow.Contains("48K | native.tzx |"), "The tape slot did not display model, media and time.");
                Step(12);
                Check(TapeState(loading) != cue, "Tape pulses did not advance after saving.");
                session.SelectModel(DesktopMachineProfile.Plus2A);
                Select(savedRow, "Load");
                Check(session.Profile == DesktopMachineProfile.Spectrum48K && session.TapeStatus == TapeTransportState.Playing &&
                    session.Machine.Cpu.Regs.PC == pc && session.Machine.Cpu.TStates == time && TapeState(session.Machine) == cue &&
                    session.TapePath == file, "Same-session restore did not reinstate the exact CPU, tape pulse state or model.");
                for (int i = 0; i < 450 && session.Machine.Cpu.Regs.PC != 0x8000; i++)
                    Step(1);
                Check(session.Machine.Cpu.Regs.PC == 0x8000 && (session.Machine.Cpu.Regs.F & 1) != 0 &&
                    session.Machine.PeekMemory(MarkerAddress) == 42,
                    $"Restored ROM tape load did not return successfully: PC={session.Machine.Cpu.Regs.PC:X4}, " +
                    $"marker={session.Machine.PeekMemory(MarkerAddress)}, transport={session.TapeStatus}, " +
                    $"{session.Machine.MountedTape?.DebugPlaybackState}.");
                Console.WriteLine("PASS: F10 restored the exact mid-load pulse state after a model change and the ROM load finished.");
                break;

            case "restore":
                SavedQuickState?[] stored = archive.Load();
                Check(stored.Count(slot => slot != null) == 2 && stored[0] != null && stored[7] != null,
                    "The two saved slots did not survive restart.");
                dialogs.Actions.Enqueue(null);
                Open();
                string first = dialogs.LastActions[0], eighth = dialogs.LastActions[7];
                Select(first, "Load");
                Check(session.Profile == DesktopMachineProfile.Spectrum48K &&
                    session.Machine.PeekMemory(MarkerAddress) == 0x5A &&
                    session.Machine.CapturePersistentState().SequenceEqual(stored[0]!.MachineState),
                    "The saved CPU, RAM or model did not restore after restart.");
                Select(eighth, "Load");
                Check(!session.Machine.HasTapeInDeck && session.TapePath == null &&
                    session.MediaName == "native.tzx" &&
                    session.Machine.CapturePersistentState().SequenceEqual(stored[7]!.MachineState),
                    "A restarted tape slot should restore the machine and media name, not remount the tape.");
                Select(first, "Save", close: true, confirm: false);
                Check(archive.Load()[0]!.MachineState.SequenceEqual(stored[0]!.MachineState),
                    "Canceling replacement changed the saved slot.");
                Select(first, "Delete", close: true, confirm: false);
                Check(archive.Load()[0] != null, "Canceling deletion changed the saved slot.");
                Select(first, "Delete", close: true, confirm: true);
                session.SelectModel(DesktopMachineProfile.Plus3);
                Open();
                Check(dialogs.Messages.LastOrDefault()?.Contains("+3", StringComparison.Ordinal) == true,
                    "F10 was not blocked on a +3 without a disk.");
                session.SelectModel(DesktopMachineProfile.Spectrum128K);
                session.Machine.AttachPlusD(File.ReadAllBytes(Path.Combine(roms, "plusd.rom")));
                Open();
                Check(dialogs.Messages.LastOrDefault()?.Contains("+D", StringComparison.Ordinal) == true,
                    "F10 was not blocked when +D remained attached without a disk.");
                Check(archive.Load()[0] == null && archive.Load()[7] != null, "Unsupported hardware modified the archive.");
                Console.WriteLine("PASS: slots and machine state persisted across restart; +3 and +D restrictions were enforced.");
                break;

            case "deleted":
                Check(archive.Load()[0] == null && archive.Load()[7] != null, "Deletion did not survive a further restart.");
                string path = Path.Combine(directory, "derby", "quick-states.dat");
                byte[] malformed = [0x12, 0x34];
                File.WriteAllBytes(path, malformed);
                var machine = session.Machine;
                Open();
                Check(dialogs.Messages.Count == 1 && File.ReadAllBytes(path).SequenceEqual(malformed) &&
                    ReferenceEquals(session.Machine, machine), "Opening a bad archive mutated the machine or the archive.");
                Console.WriteLine("PASS: deletion persisted; a damaged archive was left untouched.");
                break;

            default:
                throw new ArgumentException("Unknown Quick State test phase.", nameof(phase));
        }

        void Select(string row, string action, bool close = false, bool? confirm = null)
        {
            dialogs.Actions.Enqueue(row);
            dialogs.Actions.Enqueue(action);
            if (confirm.HasValue)
                dialogs.Confirmations.Enqueue(confirm.Value);
            if (close)
                dialogs.Actions.Enqueue(null);
            Open();
        }

        void Open()
        {
            Send(Sdl.KeyDown, F10);
            Send(Sdl.KeyUp, F10);
        }

        void Step(int count)
        {
            for (int i = 0; i < count; i++)
                session.StepFrame(_ => { });
        }

        void Send(uint type, int scan)
        {
            var input = new Sdl.Event { Type = type, ScanCode = scan };
            Check(Sdl.SDL_PushEvent(ref input) == 1 && desktop.PumpEvents(), "SDL rejected a Quick State smoke event.");
        }
    }

    private static string TapeState(SpectrumMachine machine) =>
        JsonSerializer.Serialize(machine.MountedTape!.CaptureQuickState());

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void StartRomLoad(SpectrumMachine machine)
    {
        // Call the stock ROM's LD_BYTES routine and wait in RAM after it returns.
        machine.PokeMemory(0x8000, 0xC3);
        machine.PokeMemory(0x8001, 0x00);
        machine.PokeMemory(0x8002, 0x80);
        machine.PokeMemory(0xFF00, 0x00);
        machine.PokeMemory(0xFF01, 0x80);
        machine.Cpu.Regs.SP = 0xFF00;
        machine.Cpu.Regs.AF = 0xFF01;
        machine.Cpu.Regs.IX = MarkerAddress;
        machine.Cpu.Regs.DE = 1;
        machine.Cpu.Regs.PC = 0x0556;
    }

    internal static void WriteNativeTape(string tzx)
    {
        using var writer = new BinaryWriter(File.Create(tzx));
        writer.Write("ZXTape!\x1a"u8);
        writer.Write((byte)1);
        writer.Write((byte)20);
        // A one-T-state pilot difference keeps this block out of the ROM byte trap.
        writer.Write((byte)0x11);
        writer.Write((ushort)2167);
        writer.Write((ushort)667);
        writer.Write((ushort)735);
        writer.Write((ushort)855);
        writer.Write((ushort)1710);
        writer.Write((ushort)3223);
        writer.Write((byte)8);
        writer.Write((ushort)1000);
        writer.Write((ushort)3);
        writer.Write((byte)0);
        writer.Write(new byte[] { 0xFF, 42, 0xFF ^ 42 });
    }
}
