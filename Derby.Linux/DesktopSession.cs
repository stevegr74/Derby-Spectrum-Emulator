using Derby.Audio;
using Derby.Disk;
using Derby.Tape;

namespace Derby.Linux;

internal sealed class DesktopSession
{
    private readonly string romDirectory;
    private readonly LinuxKeyboard keyboard = new();
    private readonly SpectrumFrameBuffer video = new();
    private readonly Lazy<GameLibrary> library;
    private MixedSampleGenerator audio = new(AudioRate);

    internal const int AudioRate = 44100;
    internal SpectrumMachine Machine { get; private set; }
    internal DesktopMachineProfile Profile { get; private set; }
    internal string? MediaName { get; private set; }
    internal string? TapePath { get; private set; }
    internal GameLibrary Library => library.Value;
    internal string? DiskName => Machine.HasPlusD ? Machine.MountedPlusDDiskName : Machine.MountedDiskName;
    internal string DriveLabel => Machine.HasPlusD ? "+D Drive 1" : Machine.HasPlus3DiskDrive ? "+3 Drive A:" : "Disk Drive";
    internal double FrameSeconds => Machine.FrameTStates / (double)Machine.CurrentCpuClockHz;
    internal string? QuickStateUnavailableReason => Machine.HasPlusD
        ? "Quick State is not supported while +D is attached. Change the machine model to detach +D."
        : Profile == DesktopMachineProfile.Plus3 ? "Quick State is not supported on the +3. Switch to another model to use saved slots." : null;
    internal TapeTransportState TapeStatus => Machine.HasTapeInDeck && Machine.TapeTransportState == TapeTransportState.NoTape
        ? TapeTransportState.Ended : Machine.TapeTransportState;

    internal DesktopSession(string romDirectory, DesktopMachineProfile profile)
    {
        this.romDirectory = romDirectory;
        library = new(() => new GameLibrary());
        Machine = CreateMachine(profile);
        Profile = profile;
        Machine.SetAudioFrameCaptureEnabled(true);
    }

    private SpectrumMachine CreateMachine(DesktopMachineProfile profile) => new(profile.RomSet(romDirectory));

    internal (SavedQuickState Saved, DesktopQuickStates.LiveQuickState Live) CaptureQuickState()
    {
        RequireQuickStateSupport();
        SpectrumMachine.QuickState state = Machine.CaptureQuickState();
        return (new(Profile, MediaName ?? Machine.MountedTapeName, state.CapturedAtUtc, Machine.CapturePersistentState()),
            new(state, TapePath));
    }

    internal void RestoreQuickState(SavedQuickState saved, DesktopQuickStates.LiveQuickState? live)
    {
        RequireQuickStateSupport();
        if (saved.Profile == DesktopMachineProfile.Plus3)
            throw new InvalidDataException("Quick State does not restore the +3 disk controller.");
        SpectrumMachine replacement = CreateMachine(saved.Profile);
        if (live == null)
            replacement.RestorePersistentState(saved.MachineState);
        else
            replacement.RestoreQuickState(live.MachineState);
        replacement.ClearKeyboard();
        ReplaceMachine(replacement, saved.Profile, saved.MediaName);
        TapePath = live?.TapePath;
    }

    private void RequireQuickStateSupport()
    {
        if (QuickStateUnavailableReason is string reason)
            throw new NotSupportedException(reason);
    }

    internal void SwitchModel() => SelectModel(Profile.Next());

    internal void SelectModel(DesktopMachineProfile profile) => ReplaceMachine(CreateMachine(profile), profile, null);

    internal void Load(string path, Func<string, bool> confirmReset, Func<string?>? browseFirmware = null)
    {
        switch (Extension(path))
        {
            case ".tap" or ".tzx": LoadTape(path, insertOnly: false); break;
            case ".sna" or ".z80" or ".szx" or ".rzx": LoadSnapshotOrRecording(path); break;
            case ".dsk" or ".mgt": InsertDisk(path, confirmReset, browseFirmware); break;
            default: throw new InvalidDataException("Supported files: TAP, TZX, SNA, Z80, SZX, RZX, DSK and MGT.");
        }
    }

    internal void LoadTape(string path, bool insertOnly)
    {
        path = Path.GetFullPath(path);
        string extension = Extension(path);
        if (extension is not (".tap" or ".tzx"))
            throw new InvalidDataException("Choose a TAP or TZX tape.");

        if (insertOnly)
        {
            if (extension == ".tap")
                TapLoader.Mount(Machine, path, startStopped: true);
            else
                TzxLoader.Mount(Machine, path, startStopped: true);
            TapePath = path;
            ClearKeys();
            return;
        }

        var replacement = CreateMachine(Profile);
        if (extension == ".tap")
            TapLoader.LoadWithPolicy(replacement, path);
        else
            TzxLoader.LoadWithPolicy(replacement, path);
        ReplaceMachine(replacement, Profile, Path.GetFileName(path));
        TapePath = path;
        Library.Remember(path);
    }

    internal bool TrySwitchTapeSide(TapeTimeline expected, TapeSideImage image, string pairedIdentity)
    {
        if (!image.TryMount(Machine, expected, pairedIdentity))
            return false;
        TapePath = image.Side.Path;
        ClearKeys();
        return true;
    }

    internal void LoadSnapshotOrRecording(string path)
    {
        string extension = Extension(path);
        if (extension == ".szx")
        {
            var snapshotProfile = DesktopMachineProfile.Spectrum128K;
            var snapshotMachine = SzxSnapshotLoader.LoadDesktop(File.ReadAllBytes(path), profile =>
            {
                snapshotProfile = profile switch
                {
                    SzxMachineProfile.Spectrum48K => DesktopMachineProfile.Spectrum48K,
                    SzxMachineProfile.Spectrum128K => DesktopMachineProfile.Spectrum128K,
                    SzxMachineProfile.Plus2 => DesktopMachineProfile.Plus2,
                    SzxMachineProfile.Plus2A => DesktopMachineProfile.Plus2A,
                    SzxMachineProfile.Plus3 => DesktopMachineProfile.Plus3,
                    _ => throw new NotSupportedException("The SZX machine profile is not available.")
                };
                return CreateMachine(snapshotProfile);
            });
            ReplaceMachine(snapshotMachine, snapshotProfile, Path.GetFileName(path));
            Library.Remember(path);
            return;
        }

        Action<SpectrumMachine> load;
        var profile = DesktopMachineProfile.Spectrum128K;
        if (extension == ".rzx")
            load = machine => RzxLoader.Load(machine, path);
        else
        {
            Action<SpectrumMachine, byte[]> loadSnapshot = extension switch
            {
                ".sna" => SnapshotLoader.Load,
                ".z80" => Z80SnapshotLoader.Load,
                _ => throw new InvalidDataException("Choose an SNA, Z80 or SZX snapshot or an RZX recording.")
            };
            byte[] data = File.ReadAllBytes(path);
            if (extension == ".z80" && Z80SnapshotLoader.TryGetPlus2APlus3Profile(data, out bool hasDiskDrive))
            {
                profile = Profile is DesktopMachineProfile.Plus2A or DesktopMachineProfile.Plus3
                    ? Profile
                    : hasDiskDrive ? DesktopMachineProfile.Plus3 : DesktopMachineProfile.Plus2A;
            }
            load = machine => loadSnapshot(machine, data);
        }
        var replacement = CreateMachine(profile);
        load(replacement);
        if (replacement.MachineModel == SpectrumMachineModel.Spectrum48K)
        {
            // Load with the stock 48K ROM, not the 128K compatibility ROM.
            profile = DesktopMachineProfile.Spectrum48K;
            replacement = CreateMachine(profile);
            load(replacement);
        }
        ReplaceMachine(replacement, profile, Path.GetFileName(path));
        Library.Remember(path);
    }

    internal void InsertDisk(string path, Func<string, bool> confirmReset, Func<string?>? browseFirmware = null)
    {
        string name = Path.GetFileName(path);
        switch (Extension(path))
        {
            case ".dsk":
                DskImage dsk = DskImage.Load(path);
                if (Machine.HasPlus3DiskDrive)
                    Machine.InsertDisk(dsk, name);
                else
                {
                    if (!confirmReset("Switch to ZX Spectrum +3 and reset the current machine?"))
                        return;
                    var replacement = CreateMachine(DesktopMachineProfile.Plus3);
                    replacement.InsertDisk(dsk, name);
                    ReplaceMachine(replacement, DesktopMachineProfile.Plus3, null);
                }
                break;
            case ".mgt":
                if (!InsertPlusDDisk(path, name, confirmReset, browseFirmware))
                    return;
                break;
            default:
                throw new InvalidDataException("Choose a +3 DSK or +D MGT disk image.");
        }
        Library.Remember(path);
    }

    private bool InsertPlusDDisk(string path, string name, Func<string, bool> confirmReset, Func<string?>? browseFirmware)
    {
        MgtImage mgt = MgtImage.Load(path);
        if (Machine.HasPlusD)
        {
            Machine.InsertPlusDDisk(mgt, name);
            return true;
        }

        string? firmware = Path.Combine(romDirectory, "plusd.rom");
        if (!File.Exists(firmware) || new FileInfo(firmware).Length != 8192)
        {
            if (browseFirmware == null)
                throw new InvalidDataException("An MGT disk needs an 8 KB +D G+DOS ROM in ROMs/plusd.rom.");
            firmware = browseFirmware();
            if (firmware == null)
                return false;
        }
        if (new FileInfo(firmware).Length != 8192)
            throw new InvalidDataException("The +D G+DOS ROM must be exactly 8 KB.");

        bool incompatible = Machine.MemoryPagingModel == SpectrumMemoryPagingModel.Plus2APlus3;
        if (!confirmReset(incompatible ? "Switch to ZX Spectrum 128K, attach +D, and reset the current machine?"
                                     : "Attach the +D interface and reset the current machine?"))
            return false;

        var profile = incompatible ? DesktopMachineProfile.Spectrum128K : Profile;
        var replacement = CreateMachine(profile);
        replacement.AttachPlusD(File.ReadAllBytes(firmware));
        replacement.InsertPlusDDisk(mgt, name);
        ReplaceMachine(replacement, profile, null);
        return true;
    }

    internal void EjectDisk()
    {
        if (Machine.HasPlusD)
            Machine.EjectPlusDDisk();
        else if (Machine.HasPlus3DiskDrive)
            Machine.EjectDisk();
    }

    private static string Extension(string path) => Path.GetExtension(path).ToLowerInvariant();

    private void ReplaceMachine(SpectrumMachine replacement, DesktopMachineProfile profile, string? mediaName)
    {
        ClearKeys();
        Machine = replacement;
        Profile = profile;
        Machine.SetAudioFrameCaptureEnabled(false);
        Machine.SetAudioFrameCaptureEnabled(true);
        MediaName = mediaName;
        TapePath = null;
        audio = new MixedSampleGenerator(AudioRate);
    }

    internal void ToggleTape() => Machine.ToggleTapeTransport();
    internal bool TrySeekTape(TapeDeckView deck, int blockIndex, bool rewind = false, TapeCue? cue = null) =>
        deck.CanSeek && (deck.State == TapeTransportState.Stopped || (rewind && blockIndex == 0 &&
            deck.State == TapeTransportState.Ended)) && Machine.CaptureTapeDeck()?.State == deck.State &&
        Machine.TrySeekTape(deck.Timeline, blockIndex, cue);

    internal bool TryScrubTape(TapeDeckView deck, double position) =>
        deck.CanSeek && deck.State == TapeTransportState.Stopped && Machine.TryScrubTape(deck.Timeline, position);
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
