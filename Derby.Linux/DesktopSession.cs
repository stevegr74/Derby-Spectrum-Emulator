using Derby.Audio;
using Derby.Tape;

namespace Derby.Linux;

internal sealed class DesktopSession
{
    private readonly string romDirectory;
    private readonly LinuxKeyboard keyboard = new();
    private readonly SpectrumFrameBuffer video = new();
    private MixedSampleGenerator audio = new(AudioRate);

    internal const int AudioRate = 44100;
    internal SpectrumMachine Machine { get; private set; }
    internal string? MediaName { get; private set; }
    internal double FrameSeconds => Machine.FrameTStates / (double)Machine.CurrentCpuClockHz;
    internal TapeTransportState TapeStatus => Machine.HasTapeInDeck && Machine.TapeTransportState == TapeTransportState.NoTape
        ? TapeTransportState.Ended : Machine.TapeTransportState;

    internal DesktopSession(string romDirectory, SpectrumMachineModel model)
    {
        this.romDirectory = romDirectory;
        Machine = CreateMachine(model);
    }

    private SpectrumMachine CreateMachine(SpectrumMachineModel model)
    {
        var machine = new SpectrumMachine(model == SpectrumMachineModel.Spectrum48K
            ? SpectrumRomSet.Bundled48K(romDirectory)
            : SpectrumRomSet.Bundled128K(romDirectory));
        machine.SetAudioFrameCaptureEnabled(true);
        return machine;
    }

    internal void SwitchModel()
    {
        SpectrumMachineModel model = Machine.MachineModel == SpectrumMachineModel.Spectrum48K
            ? SpectrumMachineModel.Spectrum128K : SpectrumMachineModel.Spectrum48K;
        ReplaceMachine(CreateMachine(model), null);
    }

    internal void Load(string path, bool insertOnly = false)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (insertOnly)
        {
            switch (extension)
            {
                case ".tap": TapLoader.Mount(Machine, path, startStopped: true); break;
                case ".tzx": TzxLoader.Mount(Machine, path, startStopped: true); break;
                default: throw new InvalidDataException("Insert Tape accepts TAP and TZX files.");
            }
            ClearKeys();
            return;
        }

        // Do not replace the live session until the new media loads successfully.
        SpectrumMachine replacement;
        switch (extension)
        {
            case ".sna": replacement = LoadSnapshot(path, SnapshotLoader.Load); break;
            case ".z80": replacement = LoadSnapshot(path, Z80SnapshotLoader.Load); break;
            case ".szx": replacement = LoadSnapshot(path, SzxSnapshotLoader.Load); break;
            case ".tap":
            case ".tzx":
                replacement = CreateMachine(Machine.MachineModel);
                if (extension == ".tap")
                    TapLoader.LoadWithPolicy(replacement, path);
                else
                    TzxLoader.LoadWithPolicy(replacement, path);
                break;
            default: throw new InvalidDataException("Supported files: SNA, Z80, SZX, TAP and TZX.");
        }
        ReplaceMachine(replacement, Path.GetFileName(path));
    }

    private SpectrumMachine LoadSnapshot(string path, Action<SpectrumMachine, byte[]> load)
    {
        byte[] data = File.ReadAllBytes(path);
        var machine = CreateMachine(SpectrumMachineModel.Spectrum128K);
        load(machine, data);
        if (machine.MachineModel == SpectrumMachineModel.Spectrum48K)
        {
            // Install the stock 48K ROM rather than keeping the 128K compatibility ROM.
            machine = CreateMachine(SpectrumMachineModel.Spectrum48K);
            load(machine, data);
        }
        return machine;
    }

    private void ReplaceMachine(SpectrumMachine replacement, string? mediaName)
    {
        ClearKeys();
        Machine = replacement;
        Machine.SetAudioFrameCaptureEnabled(false);
        Machine.SetAudioFrameCaptureEnabled(true);
        MediaName = mediaName;
        audio = new MixedSampleGenerator(AudioRate);
    }

    internal void ToggleTape() => Machine.ToggleTapeTransport();
    internal void RewindTape()
    {
        if (Machine.CaptureTapeDeck() is { CanSeek: true } deck)
            Machine.TrySeekTape(deck.Timeline, 0);
    }
    internal void KeyDown(int scanCode, int keyCode) => keyboard.KeyDown(Machine, scanCode, keyCode);
    internal void KeyUp(int scanCode) => keyboard.KeyUp(Machine, scanCode);
    internal void ClearKeys() => keyboard.Clear(Machine);

    internal void StepFrame(Action<short[]> consume)
    {
        Machine.ExecuteFrame();
        keyboard.FrameExecuted(Machine);
        while (Machine.TryDequeueCompletedAudioFrame(out AudioFrame frame))
            consume(audio.GenerateFrameSamples(frame));
    }

    internal ReadOnlySpan<uint> Render()
    {
        if (Machine.LastCompletedUlaFrame is UlaFrame raster)
            video.Render(raster, Machine.FlashPhase);
        else
            video.Render(Machine.GetScreenBankData(), Machine.LastCompletedBorderFrame, Machine.FlashPhase);
        return video.Pixels.Span;
    }
}
