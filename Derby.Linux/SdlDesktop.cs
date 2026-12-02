using System.Diagnostics;
using System.Runtime.InteropServices;
using Derby.Tape;

namespace Derby.Linux;

internal sealed class SdlDesktop : IDisposable
{
    private const int Width = SpectrumFrameBuffer.Width, Height = SpectrumFrameBuffer.Height;
    private readonly DesktopSession session;
    private nint window, renderer, texture;
    private uint audioDevice;
    private string? lastTitle;
    private bool initialized;
    private bool resetClock;

    internal bool HasAudio => audioDevice != 0;
    internal uint QueuedAudioBytes => HasAudio ? Sdl.SDL_GetQueuedAudioSize(audioDevice) : 0;

    internal SdlDesktop(DesktopSession session)
    {
        this.session = session;
        Sdl.Check(Sdl.SDL_Init(Sdl.InitVideo));
        initialized = true;
        try
        {
            window = Require(Sdl.SDL_CreateWindow("DERBY", Sdl.WindowCentered, Sdl.WindowCentered,
                Width * 2, Height * 2, Sdl.WindowResizable | Sdl.WindowHighDpi));
            renderer = Require(Sdl.SDL_CreateRenderer(window, -1, 0));
            Sdl.Check(Sdl.SDL_RenderSetLogicalSize(renderer, Width, Height));
            texture = Require(Sdl.SDL_CreateTexture(renderer, Sdl.Argb8888, Sdl.TextureStreaming, Width, Height));
            if (Sdl.SDL_Init(Sdl.InitAudio) >= 0)
            {
                var desired = new Sdl.AudioSpec
                {
                    Frequency = DesktopSession.AudioRate,
                    Format = BitConverter.IsLittleEndian ? Sdl.Signed16LittleEndian : Sdl.Signed16BigEndian,
                    Channels = 1,
                    Samples = 512
                };
                audioDevice = Sdl.SDL_OpenAudioDevice(0, 0, in desired, 0, 0);
                if (HasAudio)
                    Sdl.SDL_PauseAudioDevice(audioDevice, 0);
            }
            if (!HasAudio)
                Console.Error.WriteLine($"Audio unavailable: {Sdl.Error}");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal void Run()
    {
        var clock = Stopwatch.StartNew();
        double nextFrame = 0;
        Action<short[]> queueAudio = QueueAudio;
        while (PumpEvents())
        {
            double now = clock.Elapsed.TotalSeconds;
            if (resetClock || now - nextFrame > session.FrameSeconds * 3)
            {
                nextFrame = now;
                resetClock = false;
            }
            if (now < nextFrame)
            {
                Thread.Sleep(1);
                continue;
            }

            session.StepFrame(queueAudio);
            Present();
            nextFrame += session.FrameSeconds;
        }
    }

    internal bool PumpEvents()
    {
        while (Sdl.SDL_PollEvent(out Sdl.Event input) == 1)
        {
            switch (input.Type)
            {
                case Sdl.QuitEvent: return false;
                case Sdl.WindowEvent when input.WindowAction == Sdl.FocusLost:
                    session.ClearKeys();
                    break;
                case Sdl.DropFile:
                    try
                    {
                        if (Marshal.PtrToStringUTF8(input.DropPath) is string path)
                            Open(path, insert: false);
                    }
                    finally
                    {
                        Sdl.SDL_free(input.DropPath);
                    }
                    break;
                case Sdl.KeyDown when input.Repeat == 0:
                    switch (input.ScanCode)
                    {
                        case 58: ShowHelp(); break; // F1
                        case 60: session.SwitchModel(); ClearAudio(); break; // F3
                        case 62: session.ToggleTape(); break; // F5
                        case 63: ChooseFile("Load media", "*.sna *.SNA *.z80 *.Z80 *.szx *.SZX *.tap *.TAP *.tzx *.TZX", false); break; // F6
                        case 64: ChooseFile("Insert tape", "*.tap *.TAP *.tzx *.TZX", true); break; // F7
                        case 65: session.RewindTape(); break; // F8
                        default: session.KeyDown(input.ScanCode, input.KeyCode); break;
                    }
                    break;
                case Sdl.KeyUp:
                    session.KeyUp(input.ScanCode);
                    break;
            }
        }
        return true;
    }

    private void ChooseFile(string title, string filter, bool insert)
    {
        session.ClearKeys();
        ClearAudio();
        try
        {
            var start = new ProcessStartInfo("zenity") { RedirectStandardOutput = true, UseShellExecute = false };
            start.ArgumentList.Add("--file-selection");
            start.ArgumentList.Add("--title=DERBY - " + title);
            start.ArgumentList.Add("--file-filter=" + filter);
            using Process chooser = Process.Start(start) ?? throw new InvalidOperationException("File picker could not start.");
            string output = chooser.StandardOutput.ReadToEnd().TrimEnd('\r', '\n');
            chooser.WaitForExit();
            if (chooser.ExitCode == 0 && output.Length != 0)
                Open(output, insert);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Message("Install Zenity to use the file picker. You can also drag a file into the window or supply it on the command line.");
        }
    }

    private void Open(string path, bool insert)
    {
        try
        {
            session.Load(path, insert);
            ClearAudio();
        }
        catch (Exception exception) when (MediaError(exception))
        {
            Message(exception.Message);
        }
    }

    internal static bool MediaError(Exception exception) =>
        exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException;

    private void ShowHelp() => Message(
        "F3 switches between 48K and 128K (resets the machine).\n" +
        "F5 plays, stops or resumes the tape. F6 loads media. F7 inserts a tape stopped.\n" +
        "F8 rewinds a stopped or finished tape.\n" +
        "Shift is Caps Shift. Ctrl or Alt is Symbol Shift. Esc is Break.\n" +
        "Drop a TAP, TZX, SNA, Z80 or SZX file to load it.");

    private void Message(string message)
    {
        session.ClearKeys();
        ClearAudio();
        Sdl.SDL_ShowSimpleMessageBox(0x40, "DERBY", message, window);
    }

    private void ClearAudio()
    {
        resetClock = true;
        if (HasAudio)
            Sdl.SDL_ClearQueuedAudio(audioDevice);
    }

    internal unsafe void QueueAudio(short[] samples)
    {
        // Do not let a backend stall accumulate audible latency.
        if (!HasAudio || samples.Length == 0 || QueuedAudioBytes >= DesktopSession.AudioRate * sizeof(short) / 12)
            return;
        fixed (short* data = samples)
            Sdl.Check(Sdl.SDL_QueueAudio(audioDevice, (nint)data, (uint)(samples.Length * sizeof(short))));
    }

    internal unsafe void Present()
    {
        string model = session.Machine.MachineModel == SpectrumMachineModel.Spectrum48K ? "48K" : "128K";
        string title = $"DERBY | {model}";
        if (session.MediaName is string media)
            title += $" | {media}";
        if (session.TapeStatus != TapeTransportState.NoTape)
        {
            string? tape = session.Machine.MountedTapeName;
            if (tape != null && tape != session.MediaName)
                title += $" | {tape}";
            title += $" | Tape {session.TapeStatus.ToString().ToLowerInvariant()}";
        }
        if (!HasAudio)
            title += " | No audio";
        title += " | F1 Help";
        if (title != lastTitle)
        {
            Sdl.SDL_SetWindowTitle(window, title);
            lastTitle = title;
        }

        fixed (uint* pixels = session.Render())
            Sdl.Check(Sdl.SDL_UpdateTexture(texture, 0, (nint)pixels, Width * sizeof(uint)));
        Sdl.Check(Sdl.SDL_RenderClear(renderer));
        Sdl.Check(Sdl.SDL_RenderCopy(renderer, texture, 0, 0));
        Sdl.SDL_RenderPresent(renderer);
    }

    private static nint Require(nint handle) => handle != 0 ? handle : throw new InvalidOperationException(Sdl.Error);

    public void Dispose()
    {
        if (!initialized)
            return;
        if (HasAudio)
            Sdl.SDL_CloseAudioDevice(audioDevice);
        if (texture != 0)
            Sdl.SDL_DestroyTexture(texture);
        if (renderer != 0)
            Sdl.SDL_DestroyRenderer(renderer);
        if (window != 0)
            Sdl.SDL_DestroyWindow(window);
        Sdl.SDL_Quit();
        initialized = false;
    }
}
