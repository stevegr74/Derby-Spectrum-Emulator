using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Derby.Audio;
using Derby.Input;
using Derby.Tape;

[assembly: SupportedOSPlatform("browser")]

namespace Derby.Web;

public static partial class Player
{
    private const int AudioRate = 44100;
    private const int MaxMediaBytes = 16 * 1024 * 1024;
    private static readonly string RomDirectory = Path.Combine(Path.GetTempPath(), "derby-roms");
    private static readonly SpectrumFrameBuffer Video = new();
    private static readonly byte[] Rgba = new byte[Width * Height * 4];
    private static MixedSampleGenerator audio = new(AudioRate);
    private static SpectrumMachine machine = null!;

    private const int Width = SpectrumFrameBuffer.Width;
    private const int Height = SpectrumFrameBuffer.Height;

    public static void Main()
    {
        Directory.CreateDirectory(RomDirectory);
        foreach (string name in new[] { "48.rom", "128-0.rom", "128-1.rom" })
        {
            using Stream source = typeof(Player).Assembly.GetManifestResourceStream("ROMs/" + name)
                ?? throw new InvalidOperationException("Missing Spectrum ROM: " + name);
            using FileStream destination = File.Create(Path.Combine(RomDirectory, name));
            source.CopyTo(destination);
        }
        Reset(128);
    }

    [JSExport] public static int FrameWidth() => Width;
    [JSExport] public static int FrameHeight() => Height;
    [JSExport] public static int Model() => machine.MachineModel == SpectrumMachineModel.Spectrum48K ? 48 : 128;
    [JSExport] public static double FrameMilliseconds() => machine.FrameTStates * 1000.0 / machine.CurrentCpuClockHz;

    [JSExport]
    public static void Reset(int model) => Replace(CreateMachine(model));

    [JSExport]
    public static void Load(string name, byte[] data, bool insert)
    {
        name = Path.GetFileName(name.Replace('\\', '/'));
        if (data.Length is 0 or > MaxMediaBytes)
            throw new InvalidDataException("Choose a non-empty file of at most 16 MiB.");

        string extension = Path.GetExtension(name).ToLowerInvariant();
        if (insert)
        {
            switch (extension)
            {
                case ".tap": TapLoader.MountImage(machine, name, data, startStopped: true); break;
                case ".tzx": TzxLoader.MountImage(machine, name, data, startStopped: true); break;
                default: throw new InvalidDataException("Insert tape accepts TAP and TZX files.");
            }
            return;
        }

        SpectrumMachine replacement = extension switch
        {
            ".sna" => LoadSnapshot(SnapshotLoader.Load, data),
            ".z80" => LoadSnapshot(Z80SnapshotLoader.Load, data),
            ".szx" => LoadSnapshot(SzxSnapshotLoader.Load, data),
            ".tap" or ".tzx" => LoadTape(name, data, extension == ".tap"),
            _ => throw new InvalidDataException("Choose a TAP, TZX, SNA, Z80 or SZX file.")
        };
        Replace(replacement);
    }

    private static SpectrumMachine LoadTape(string name, byte[] data, bool tap)
    {
        SpectrumMachine replacement = CreateMachine(Model());
        // The path-based loader reads from the browser's in-memory filesystem, not the host disk.
        string directory = Directory.CreateTempSubdirectory("derby-tape-").FullName;
        string path = Path.Combine(directory, name);
        try
        {
            File.WriteAllBytes(path, data);
            if (tap)
                TapLoader.LoadWithPolicy(replacement, path);
            else
                TzxLoader.LoadWithPolicy(replacement, path);
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(directory);
        }
        return replacement;
    }

    private static SpectrumMachine LoadSnapshot(Action<SpectrumMachine, byte[]> load, byte[] data)
    {
        SpectrumMachine replacement = CreateMachine(128);
        load(replacement, data);
        if (replacement.MachineModel == SpectrumMachineModel.Spectrum48K)
        {
            replacement = CreateMachine(48);
            load(replacement, data);
        }
        return replacement;
    }

    private static SpectrumMachine CreateMachine(int model) => new(model == 48
        ? SpectrumRomSet.Bundled48K(RomDirectory)
        : SpectrumRomSet.Bundled128K(RomDirectory));

    private static void Replace(SpectrumMachine replacement)
    {
        machine = replacement;
        machine.SetAudioFrameCaptureEnabled(true);
        audio = new MixedSampleGenerator(AudioRate);
    }

    [JSExport]
    public static string TapeStatus() => !machine.HasTapeInDeck ? "No tape" : machine.TapeTransportState switch
    {
        TapeTransportState.Playing => "Playing",
        TapeTransportState.Stopped when machine.LastTapeTransportTransition is
            TapeTransportTransition.Mounted or TapeTransportTransition.ManualSeek => "Stopped",
        TapeTransportState.Stopped => "Paused",
        _ => "At end"
    };

    [JSExport] public static void ToggleTape() => machine.ToggleTapeTransport();

    [JSExport]
    public static bool CanRewind() => machine.CaptureTapeDeck() is { CanSeek: true };

    [JSExport]
    public static void Rewind()
    {
        if (machine.CaptureTapeDeck() is { CanSeek: true } deck)
            machine.TrySeekTape(deck.Timeline, 0);
    }

    [JSExport]
    public static void SetTouchJoystick(string mapping, int buttons)
    {
        machine.ClearJoystick();
        SpectrumJoystickInterface joystick = mapping switch
        {
            "kempston" => SpectrumJoystickInterface.Kempston,
            "cursor" => SpectrumJoystickInterface.Cursor,
            "sinclair1" => SpectrumJoystickInterface.SinclairKeys1To5,
            "sinclair2" => SpectrumJoystickInterface.SinclairKeys6To0,
            _ => SpectrumJoystickInterface.None
        };
        if (buttons != 0 && joystick != SpectrumJoystickInterface.None)
            machine.SetJoystickState(joystick, (SpectrumJoystickState)buttons);
    }

    [JSExport]
    public static void SetKey(int bit, bool down)
    {
        if (bit is >= 0 and < 40)
            machine.SetKey(bit / 5, bit % 5, down);
    }

    [JSExport]
    public static byte[] StepFrame(bool sound)
    {
        machine.ExecuteFrame();
        byte[] pcm = [];
        while (machine.TryDequeueCompletedAudioFrame(out AudioFrame frame))
        {
            short[] samples = audio.GenerateFrameSamples(frame);
            if (sound)
                pcm = System.Runtime.InteropServices.MemoryMarshal.AsBytes(samples.AsSpan()).ToArray();
        }
        return pcm;
    }

    [JSExport]
    public static byte[] Render()
    {
        if (machine.LastCompletedUlaFrame is UlaFrame raster)
            Video.Render(raster, machine.FlashPhase);
        else
            Video.Render(machine.GetScreenBankData(), machine.LastCompletedBorderFrame, machine.FlashPhase);

        ReadOnlySpan<uint> pixels = Video.Pixels.Span;
        for (int i = 0, j = 0; i < pixels.Length; i++)
        {
            uint argb = pixels[i];
            Rgba[j++] = (byte)(argb >> 16);
            Rgba[j++] = (byte)(argb >> 8);
            Rgba[j++] = (byte)argb;
            Rgba[j++] = 255;
        }
        return Rgba;
    }
}
