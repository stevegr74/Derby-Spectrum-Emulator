using System.Diagnostics;
using System.Runtime.InteropServices;
using Derby.Tape;

namespace Derby.Linux;

internal sealed class SdlDesktop : IDisposable
{
    private const int Width = SpectrumFrameBuffer.Width, Height = SpectrumFrameBuffer.Height;
    internal const string TapeFilter = "Tape images | *.tap *.TAP *.tzx *.TZX";
    private const string DiskFilter = "Disk images | *.dsk *.DSK *.mgt *.MGT";
    private const string SnapshotFilter = "Snapshots and recordings | *.sna *.SNA *.z80 *.Z80 *.szx *.SZX *.rzx *.RZX";
    private readonly DesktopSession session;
    private readonly IDesktopDialogs dialogs;
    private readonly TapeBookmarkStore tapeBookmarks = new();
    private readonly DesktopQuickStates quickStates;
    private nint window, renderer, texture;
    private uint audioDevice;
    private string? lastTitle;
    private bool initialized;
    private bool resetClock;

    internal bool HasAudio => audioDevice != 0;
    internal uint QueuedAudioBytes => HasAudio ? Sdl.SDL_GetQueuedAudioSize(audioDevice) : 0;

    internal SdlDesktop(DesktopSession session, IDesktopDialogs? dialogs = null)
    {
        this.session = session;
        Sdl.Check(Sdl.SDL_Init(Sdl.InitVideo));
        initialized = true;
        try
        {
            window = Require(Sdl.SDL_CreateWindow("DERBY", Sdl.WindowCentered, Sdl.WindowCentered,
                Width * 2, Height * 2, Sdl.WindowResizable | Sdl.WindowHighDpi));
            this.dialogs = dialogs ?? new DesktopDialogs(window);
            quickStates = new DesktopQuickStates(session, this.dialogs, new QuickStateArchive());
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
                case Sdl.MouseButtonUp when input.MouseButton == Sdl.RightMouseButton:
                    WithDialogs(ShowGameLibrary);
                    break;
                case Sdl.DropFile:
                    try
                    {
                        if (Marshal.PtrToStringUTF8(input.DropPath) is string path)
                            WithDialogs(() => session.Load(path, ConfirmDriveReset, BrowsePlusDFirmware));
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
                        case 60: WithDialogs(session.SwitchModel); break; // F3
                        case 62 when (input.Modifiers & Sdl.ShiftModifiers) != 0:
                            WithDialogs(ShowTapeControls); break; // Shift+F5
                        case 62: session.ToggleTape(); break; // F5
                        case 63: ChooseFile("Load Tape", TapeFilter, path => session.LoadTape(path, insertOnly: false)); break; // F6
                        case 64: ChooseFile("Insert or Change Tape", TapeFilter, path => session.LoadTape(path, insertOnly: true)); break; // F7
                        case 65: WithDialogs(() => ShowDiskDrive()); break; // F8
                        case 66: ChooseFile("Load Snapshot or Play Recording", SnapshotFilter, session.LoadSnapshotOrRecording); break; // F9
                        case 67: WithDialogs(quickStates.Show); break; // F10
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

    private void ChooseFile(string title, string filter, Action<string> open) => WithDialogs(() =>
    {
        if (dialogs.ChooseFile(title, filter) is string path)
            open(path);
    });

    private void ShowGameLibrary() => new DesktopGameLibrary(session.Library, dialogs, entry =>
    {
        if (entry.Kind == GameMediaKind.Disk)
            ShowDiskDrive(entry.Path);
        else
            session.Load(entry.Path, ConfirmDriveReset, BrowsePlusDFirmware);
    }).Show();

    private void ShowDiskDrive(string? selectedPath = null)
    {
        const string insert = "Insert disk...", replace = "Replace disk...", eject = "Eject disk";
        string title = session.DriveLabel;
        string? disk = session.DiskName;
        string message = $"Read-only disk images.\n{(disk == null ? "No disk inserted." : disk)}";
        if (selectedPath != null)
        {
            string actionLabel = disk == null ? "Insert selected disk" : "Replace with selected disk";
            if (dialogs.ChooseAction(title, $"{message}\nSelected: {Path.GetFileName(selectedPath)}", actionLabel) == actionLabel)
                session.InsertDisk(selectedPath, ConfirmDriveReset, BrowsePlusDFirmware);
            return;
        }
        string? action = disk == null ? dialogs.ChooseAction(title, message, insert)
            : dialogs.ChooseAction(title, message, replace, eject);
        if (action == eject)
            session.EjectDisk();
        else if ((action is insert or replace) && dialogs.ChooseFile("Choose Disk Image", DiskFilter) is string path)
            session.InsertDisk(path, ConfirmDriveReset, BrowsePlusDFirmware);
    }

    private void ShowTapeControls() => new DesktopTapeTransport(session, dialogs, tapeBookmarks).Show();

    private bool ConfirmDriveReset(string prompt) => dialogs.Confirm("Switch Disk Interface", prompt);

    private string? BrowsePlusDFirmware() => dialogs.Confirm("+D Firmware Required",
        "An MGT disk needs an 8 KB +D G+DOS ROM. No usable ROMs/plusd.rom was found. Browse for a ROM file?")
        ? dialogs.ChooseFile("Select +D G+DOS ROM", "ROM files | *.rom *.ROM *.bin *.BIN")
        : null;

    private void WithDialogs(Action action)
    {
        session.ClearKeys();
        ClearAudio();
        try
        {
            action();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Message("Install Zenity to use the Game Library and desktop dialogs.");
        }
        catch (Exception exception) when (MediaError(exception))
        {
            Message(exception.Message);
        }
    }

    internal static bool MediaError(Exception exception) =>
        exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException
            or InvalidOperationException or NotSupportedException or OverflowException;

    private void ShowHelp() => Message(
        "Right-click the Spectrum display to open Game Library.\n" +
        "F3 cycles 128K, 48K, +2 (Grey), +2A and +3 (resets the machine).\n" +
        "F5 plays, stops or resumes tape. Shift+F5 opens Tape Transport: timeline, named sections, bookmarks and tape sides.\n" +
        "F6 loads tape. F7 inserts or changes tape without starting it.\n" +
        "F8 opens Disk Drive (read-only +3 DSK and +D MGT).\n" +
        "F9 loads SNA, Z80 or SZX snapshots or plays an RZX recording.\n" +
        "SZX selects the saved machine profile; +3 snapshots need an empty drive.\n" +
        "F10 opens eight Quick State slots (unavailable on +3 or while +D is attached).\n" +
        "Shift is Caps Shift. Ctrl or Alt is Symbol Shift. Esc is Break.\n" +
        "Drop a supported file to open it.");

    private void Message(string message)
    {
        session.ClearKeys();
        ClearAudio();
        dialogs.ShowMessage(message);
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
        string title = $"DERBY | {session.Profile.Label()}";
        if (session.MediaName is string media)
            title += $" | {media}";
        if (session.DiskName is string disk)
            title += $" | {session.DriveLabel} {disk}";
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
