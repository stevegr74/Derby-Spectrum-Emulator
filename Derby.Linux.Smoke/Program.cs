using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Derby;
using Derby.Disk;
using Derby.Linux;
using Derby.Tape;
using Derby.TestFixtures;

if (!OperatingSystem.IsLinux())
    throw new PlatformNotSupportedException("Run the desktop smoke test on Linux.");
if (args is ["--bookmark-restart", string phase, string bookmarkDirectory])
{
    RunBookmarkPhase(phase, bookmarkDirectory);
    return;
}
if (args is ["--side-pair-restart", string pairPhase, string pairDirectory])
{
    TapeSidePairSmoke.RunPhase(pairPhase, pairDirectory);
    return;
}
if (args is ["--quick-state-restart", string quickPhase, string quickDirectory])
{
    QuickStateSmoke.RunPhase(quickPhase, quickDirectory);
    return;
}
if (args is ["--library-restart", string libraryPhase, string restartLibraryDirectory])
{
    RunLibraryPhase(libraryPhase, restartLibraryDirectory);
    return;
}
if (args is ["--szx-headless", .. var snapshots])
{
    string testDirectory = Directory.CreateTempSubdirectory("derby-szx-").FullName;
    try
    {
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", testDirectory);
        var testSession = new DesktopSession(Path.Combine(AppContext.BaseDirectory, "ROMs"), DesktopMachineProfile.Spectrum48K);
        TestSzx(testSession, testDirectory, testSession.LoadSnapshotOrRecording, () => testSession.StepFrame(_ => { }));
        foreach (string snapshot in snapshots)
        {
            testSession.LoadSnapshotOrRecording(snapshot);
            testSession.StepFrame(_ => { });
            Console.WriteLine($"PASS: {Path.GetFileName(snapshot)} resumed on {testSession.Profile}.");
        }
    }
    finally
    {
        Directory.Delete(testDirectory, recursive: true);
    }
    return;
}
if (args.Length is not (0 or 2 or 5))
    throw new ArgumentException("Supply no arguments, SNAPSHOT TAPE, or SNAPSHOT TAPE BOOTABLE.DSK BOOTABLE.MGT REPLACEMENT.MGT.");

string directory = Directory.CreateTempSubdirectory("derby-smoke-").FullName;
try
{
    Environment.SetEnvironmentVariable("XDG_DATA_HOME", directory);
    string romDirectory = Path.Combine(AppContext.BaseDirectory, "ROMs");
    var session = new DesktopSession(romDirectory, DesktopMachineProfile.Spectrum48K);
    var dialogs = new ScriptedDialogs();
    using var desktop = new SdlDesktop(session, dialogs);
    Require(desktop.HasAudio, "SDL could not open its audio device.");
    Step(110);
    Require(session.Machine.BorderColor == 7, "48K ROM did not reach the BASIC prompt.");
    Require(session.Render().Contains(0xFF000000u), "BASIC was not visible in the frame buffer.");
    desktop.Present();

    // On stock 48K, B at the BASIC prompt enters the BORDER token.
    Tap(5, 'b');
    Tap(31, '2');
    Tap(40, '\r');
    Step(18);
    Require(session.Machine.BorderColor == 2, "BORDER 2 entered through SDL did not take effect.");
    desktop.Present();
    Console.WriteLine("PASS: 48K BASIC rendered and SDL key events executed BORDER 2.");

    Send(Sdl.KeyDown, 225);
    Send(Sdl.KeyDown, 229);
    Send(Sdl.KeyUp, 225);
    Step(2);
    Require((session.Machine.GetKeyboardMatrixCopy()[0] & 1) == 0, "Releasing one Shift released both.");
    var focus = new Sdl.Event { Type = Sdl.WindowEvent, WindowAction = Sdl.FocusLost };
    Push(focus);
    Step(1);
    Require((session.Machine.GetKeyboardMatrixCopy()[0] & 1) != 0, "Focus loss left a key held.");
    Console.WriteLine("PASS: shared modifier ownership and focus-loss release.");

    string sna = Path.Combine(directory, "beeper.sna");
    WriteSnapshot(sna);
    session.SwitchModel();
    Drop(sna);
    Require(session.Machine.MachineModel == SpectrumMachineModel.Spectrum48K &&
            session.Machine.Cpu.Regs.PC == 0x8000, "Snapshot did not restore model and PC.");
    uint queuedAudio = 0;
    int nonzero = 0;
    for (int i = 0; i < 10; i++)
    {
        session.StepFrame(samples =>
        {
            nonzero += samples.Count(sample => sample != 0);
            desktop.QueueAudio(samples);
            queuedAudio = Math.Max(queuedAudio, desktop.QueuedAudioBytes);
        });
        desktop.Present();
    }
    Require(nonzero > 0 && queuedAudio > 0, "Snapshot beeper PCM did not reach SDL audio.");
    Console.WriteLine($"PASS: SNA restored via SDL drop; {nonzero} nonzero beeper samples and audio queued.");

    TestSzx(session, directory, path =>
    {
        if (!Path.GetFileName(path).Equals("profile-5.szx", StringComparison.Ordinal))
        {
            Drop(path);
            return;
        }

        dialogs.Files.Enqueue(path);
        Send(Sdl.KeyDown, 66);
        Send(Sdl.KeyUp, 66);
        Require(dialogs.LastFilter?.Contains("*.szx") == true, "F9 did not use the snapshot picker for +3 SZX.");
    }, () =>
    {
        Step(1);
        desktop.Present();
    });
    Drop(sna);

    string tap = Path.Combine(directory, "basic.tap");
    WriteTape(tap);
    SpectrumMachine beforeF7 = session.Machine;
    dialogs.Files.Enqueue(tap);
    Tap(64, 0);
    Require(dialogs.LastFilter?.Contains("*.tap") == true && ReferenceEquals(session.Machine, beforeF7),
        "F7 did not select tape media without resetting.");
    Require(session.Machine.TapeTransportState == TapeTransportState.Stopped, "Insert should leave tape stopped.");
    Tap(62, 0);
    Require(session.Machine.TapeTransportState == TapeTransportState.Playing, "F5 did not play the tape.");
    Tap(62, 0);
    Require(session.Machine.TapeTransportState != TapeTransportState.Playing, "F5 did not stop or pause the tape.");
    dialogs.Files.Enqueue(tap);
    Tap(63, 0);
    Step(35);
    Require(dialogs.LastFilter?.Contains("*.sna") == false && !ReferenceEquals(session.Machine, beforeF7)
        && session.Machine.PeekMemory(0x9000) == 42 && session.TapeStatus == TapeTransportState.Ended,
        $"TAP autorun: marker was {session.Machine.PeekMemory(0x9000)}, transport was {session.TapeStatus}.");
    dialogs.Actions.Enqueue("Rewind");
    Tap(62, 0, Sdl.ShiftModifiers);
    Require(session.TapeStatus == TapeTransportState.Stopped &&
            session.Machine.CaptureTapeDeck()?.BlockIndex == 0, "Tape Transport did not rewind the loaded tape.");
    TestTapeTimeline();
    TestBookmarkRestart(directory);
    string sidePairDirectory = Path.Combine(directory, "side-pairs");
    Directory.CreateDirectory(sidePairDirectory);
    WriteNamedTape(Path.Combine(sidePairDirectory, "side-a.tzx"));
    WriteTape(Path.Combine(sidePairDirectory, "side-b.tap"));
    foreach (string pairStep in new[] { "save", "restore", "removed" })
        RunRestartPhase("--side-pair-restart", pairStep, sidePairDirectory);
    Console.WriteLine("PASS: side pairing survives restarts, rejects the wrong image, relocates, and swaps both ways without starting the tape.");
    string quickStateDirectory = Path.Combine(directory, "quick-states");
    Directory.CreateDirectory(quickStateDirectory);
    QuickStateSmoke.WriteNativeTape(Path.Combine(quickStateDirectory, "native.tzx"));
    foreach (string quickStep in new[] { "save", "restore", "deleted" })
        RunRestartPhase("--quick-state-restart", quickStep, quickStateDirectory, timeoutMilliseconds: 120000);
    string libraryDirectory = Path.Combine(directory, "library");
    string libraryMedia = Path.Combine(libraryDirectory, "media");
    Directory.CreateDirectory(Path.Combine(libraryMedia, "nested"));
    WriteTape(Path.Combine(libraryMedia, "Space Ranger (48K).tap"));
    WriteSnapshot(Path.Combine(libraryMedia, "Space_Ranger.sna"));
    WriteSnapshot(Path.Combine(libraryMedia, "nested", "Space Ranger Bonus.sna"));
    File.WriteAllText(Path.Combine(libraryMedia, "Space Ranger.txt"), "Not a game.");
    WriteDisk(Path.Combine(libraryMedia, "Space Disk.dsk"), 0xa5);
    foreach (string step in new[] { "save", "restore" })
        RunRestartPhase("--library-restart", step, libraryDirectory);
    Console.WriteLine("PASS: Game Library right-click, folder and recent persistence, search, loading, and disk cancellation.");
    SpectrumMachine beforeF9Cancel = session.Machine;
    dialogs.Files.Enqueue(null);
    Tap(66, 0);
    Require(ReferenceEquals(session.Machine, beforeF9Cancel) && dialogs.LastFilter?.Contains("*.rzx") == true
        && !dialogs.LastFilter.Contains("*.tap"), "F9 cancellation or snapshot/recording filter is wrong.");
    dialogs.Files.Enqueue(sna);
    Tap(66, 0);
    Require(session.MediaName == "beeper.sna" && !session.Machine.HasTapeInDeck, "F9 did not load and clear the tape.");

    string recording = Path.Combine(directory, "beeper.rzx");
    WriteRecording(recording, sna);
    dialogs.Files.Enqueue(recording);
    Tap(66, 0);
    Require(session.Machine.HasRzxPlayback && session.MediaName == "beeper.rzx", "F9 did not start RZX playback.");
    Step(80);
    Require(!session.Machine.HasRzxPlayback, "RZX playback did not reach its end.");
    Console.WriteLine("PASS: F6/F7 tape routing, F5 play/stop, Shift+F5 rewind, and F9 snapshot/RZX.");

    string firstDsk = Path.Combine(directory, "first.dsk");
    string secondDsk = Path.Combine(directory, "second.DSK");
    string firstMgt = Path.Combine(directory, "first.mgt");
    string secondMgt = Path.Combine(directory, "second.MGT");
    WriteDisk(firstDsk, 0xa5);
    WriteDisk(secondDsk, 0x5a);
    File.WriteAllBytes(firstMgt, new byte[MgtImage.ImageSize]);
    File.Copy(firstMgt, secondMgt);
    TestModelsAndDisks();

    SpectrumMachine previous = session.Machine;
    try { session.Load(Path.Combine(directory, "bad.txt"), _ => false); }
    catch (InvalidDataException) { }
    Require(ReferenceEquals(previous, session.Machine), "Rejected media replaced the active session.");

    if (args.Length >= 2)
    {
        session.SelectModel(DesktopMachineProfile.Spectrum48K);
        Drop(args[0]);
        Step(125);
        desktop.Present();
        Require(session.MediaName == Path.GetFileName(args[0]), "The supplied snapshot did not load.");
        Drop(args[1]);
        for (int i = 0; i < 18000 && session.TapeStatus != TapeTransportState.Ended; i++)
            session.StepFrame(desktop.QueueAudio);
        desktop.Present();
        Require(session.MediaName == Path.GetFileName(args[1]) &&
                session.TapeStatus == TapeTransportState.Ended, "The supplied tape did not reach end.");
        Console.WriteLine($"PASS: {Path.GetFileName(args[0])} and {Path.GetFileName(args[1])} loaded; tape reached end.");
    }
    if (args.Length == 5)
        TestBootableDisks(args[2], args[3], args[4]);

    void Step(int frames)
    {
        for (int i = 0; i < frames; i++)
            session.StepFrame(desktop.QueueAudio);
    }

    void Tap(int scanCode, int keyCode, ushort modifiers = 0)
    {
        Push(new Sdl.Event { Type = Sdl.KeyDown, ScanCode = scanCode, KeyCode = keyCode, Modifiers = modifiers });
        Send(Sdl.KeyUp, scanCode, keyCode);
        Step(5);
    }

    void TestTapeTimeline()
    {
        string tzx = Path.Combine(directory, "named.tzx");
        WriteNamedTape(tzx);
        dialogs.Files.Enqueue(tzx);
        Tap(64, 0);
        SpectrumMachine live = session.Machine;
        TapeDeckView original = live.CaptureTapeDeck() ?? throw new InvalidOperationException("TZX was not mounted.");
        TapeSection target = original.Timeline.Sections.Last();

        dialogs.Actions.Enqueue(null);
        ShowTapeDialog();
        int initialPercent = (int)Math.Round(original.Position * 100.0 / original.Timeline.BlockCount);
        Require(dialogs.LastMessage?.Contains("named.tzx") == true && dialogs.LastMessage.EndsWith(
            "Choose the timeline, a named section, or a bookmark. Seeking does not play the tape.") &&
            dialogs.LastMessage.Contains($"   {initialPercent}%\n") &&
            dialogs.LastActions.Count(action => action.Contains("Stage")) == 2,
            $"Unexpected timeline: {dialogs.LastMessage}; actions: {string.Join(", ", dialogs.LastActions)}.");
        string namedAction = dialogs.LastActions.Last(action => action.Contains("Stage"));
        dialogs.Actions.Enqueue(namedAction);
        ShowTapeDialog();
        Require(live.CaptureTapeDeck()?.BlockIndex == target.BlockIndex && session.TapeStatus == TapeTransportState.Stopped
            && ReferenceEquals(live, session.Machine), "Named section did not seek while keeping the session and tape stopped.");

        dialogs.Actions.Enqueue("Seek on timeline...");
        dialogs.Positions.Enqueue(null);
        ShowTapeDialog();
        int targetPercent = (int)Math.Round(target.BlockIndex * 100.0 / original.Timeline.BlockCount);
        Require(dialogs.LastPosition == targetPercent && live.CaptureTapeDeck()?.BlockIndex == target.BlockIndex,
            "Slider did not open at the current position, or cancel changed it.");
        dialogs.Actions.Enqueue("Seek on timeline...");
        dialogs.Positions.Enqueue(35);
        ShowTapeDialog();
        Require(live.CaptureTapeDeck() is { State: TapeTransportState.Stopped } scrubbed &&
            Math.Abs(scrubbed.Position / scrubbed.Timeline.BlockCount - 0.35) < 0.001, "Slider position was not applied while stopped.");

        TapeDeckView stale = live.CaptureTapeDeck()!;
        Tap(62, 0);
        Require(!session.TrySeekTape(stale, target.BlockIndex) && !session.TryScrubTape(stale, 0),
            "A previously stopped view permitted a seek during playback.");
        dialogs.Actions.Enqueue(null);
        ShowTapeDialog();
        Require(dialogs.LastMessage?.Contains("Playing") == true && dialogs.LastActions.SequenceEqual(new[] { "Stop tape" }),
            "Opening Tape Transport while playing exposed seeking.");
        Tap(62, 0);
        Require(session.TapeStatus == TapeTransportState.Stopped, "F5 did not stop the tape again.");

        dialogs.Files.Enqueue(tap);
        Tap(64, 0);
        Require(!session.TrySeekTape(stale, target.BlockIndex) && !session.TryScrubTape(stale, 0),
            "A stale timeline could seek a replacement tape.");
        Console.WriteLine("PASS: named sections, canceled and committed timeline seeks, and playback and stale-view guards.");
    }

    void ShowTapeDialog() => Push(new Sdl.Event { Type = Sdl.KeyDown, ScanCode = 62, Modifiers = Sdl.ShiftModifiers });

    void DiskAction(string action, string? path = null, bool? confirmed = null)
    {
        dialogs.Actions.Enqueue(action);
        if (path != null)
            dialogs.Files.Enqueue(path);
        if (confirmed.HasValue)
            dialogs.Confirmations.Enqueue(confirmed.Value);
        Push(new Sdl.Event { Type = Sdl.KeyDown, ScanCode = 65 });
    }

    void TestModelsAndDisks()
    {
        session.SelectModel(DesktopMachineProfile.Spectrum128K);
        foreach (var expected in new[] { DesktopMachineProfile.Spectrum48K, DesktopMachineProfile.Plus2,
            DesktopMachineProfile.Plus2A, DesktopMachineProfile.Plus3, DesktopMachineProfile.Spectrum128K })
        {
            SpectrumMachine previousModel = session.Machine;
            Tap(60, 0);
            Require(session.Profile == expected && !ReferenceEquals(previousModel, session.Machine), "F3 model cycle failed.");
            Require(session.Machine.RomSet.Name == expected.RomSet(romDirectory).Name, "Incorrect ROM set for model.");
            Step(130);
            Require(session.Render().Contains(0xFFD7D7D7u) && session.Render().Contains(0xFF000000u),
                $"{expected.Label()} did not render its ROM screen.");
            desktop.Present();
        }
        session.SelectModel(DesktopMachineProfile.Plus2A);
        Require(!session.Machine.HasPlus3DiskDrive, "+2A should not have a +3 drive.");
        SpectrumMachine before = session.Machine;
        before.PokeMemory(0x9000, 0x63);
        DiskAction("Insert disk...", firstDsk, confirmed: false);
        Require(session.Profile == DesktopMachineProfile.Plus2A && ReferenceEquals(before, session.Machine)
            && before.PeekMemory(0x9000) == 0x63 && session.DiskName == null, "Cancelled DSK reset changed the machine.");
        Require(dialogs.LastTitle == "Disk Drive" && dialogs.LastFilter?.Contains("*.mgt") == true,
            "F8 did not open Disk Drive with both image types.");
        DiskAction("Insert disk...", firstDsk, confirmed: true);
        Require(session.Profile == DesktopMachineProfile.Plus3 && session.DiskName == "first.dsk", "DSK did not mount in +3.");
        SpectrumMachine live = session.Machine;
        live.PokeMemory(0x9000, 0x7b);
        live.Cpu.Regs.PC = 0x8100;
        CheckDskSector(live, 0xa5);
        DiskAction("Replace disk...", secondDsk);
        Require(ReferenceEquals(live, session.Machine) && live.Cpu.Regs.PC == 0x8100
            && live.PeekMemory(0x9000) == 0x7b && session.DiskName == "second.DSK", "DSK replacement reset the machine.");
        CheckDskSector(live, 0x5a);
        string invalid = Path.Combine(directory, "invalid.dsk");
        File.WriteAllBytes(invalid, [1, 2, 3]);
        DiskAction("Replace disk...", invalid);
        Require(session.DiskName == "second.DSK" && dialogs.Messages.Count == 1, "Invalid DSK changed the disk or was not reported.");
        dialogs.Messages.Clear();
        DiskAction("Eject disk");
        Require(session.DiskName == null && ReferenceEquals(live, session.Machine), "DSK eject reset the machine.");

        DiskAction("Insert disk...", firstMgt, confirmed: false);
        Require(session.Profile == DesktopMachineProfile.Plus3 && !live.HasPlusD, "Cancelled +D reset changed the machine.");
        DiskAction("Insert disk...", firstMgt, confirmed: true);
        Require(session.Profile == DesktopMachineProfile.Spectrum128K && session.Machine.HasPlusD
            && session.DiskName == "first.mgt", "A +3 did not switch to 128K for +D.");
        live = session.Machine;
        live.PokeMemory(0x9000, 0x75);
        DiskAction("Replace disk...", secondMgt);
        Require(ReferenceEquals(live, session.Machine) && live.PeekMemory(0x9000) == 0x75
            && session.DiskName == "second.MGT", "MGT replacement reset the machine.");
        DiskAction("Eject disk");
        Require(session.DiskName == null && live.HasPlusD, "MGT eject detached the interface.");
        session.SelectModel(DesktopMachineProfile.Plus2);
        DiskAction("Insert disk...", firstMgt, confirmed: true);
        Require(session.Profile == DesktopMachineProfile.Plus2 && session.Machine.HasPlusD, "Grey +2 did not keep its own ROM with +D.");

        string withoutFirmware = Path.Combine(directory, "ROMs-without-plusD");
        Directory.CreateDirectory(withoutFirmware);
        File.Copy(Path.Combine(romDirectory, "48.rom"), Path.Combine(withoutFirmware, "48.rom"));
        var fallback = new DesktopSession(withoutFirmware, DesktopMachineProfile.Spectrum48K);
        SpectrumMachine beforeBrowse = fallback.Machine;
        fallback.InsertDisk(firstMgt, _ => throw new InvalidOperationException("Asked to reset without firmware."), () => null);
        Require(ReferenceEquals(beforeBrowse, fallback.Machine), "Cancelled firmware browse reset the machine.");
        fallback.InsertDisk(firstMgt, _ => true, () => Path.Combine(romDirectory, "plusd.rom"));
        Require(fallback.Machine.HasPlusD && fallback.Profile == DesktopMachineProfile.Spectrum48K,
            "Browsing for firmware did not attach +D to the selected 48K.");

        session.SelectModel(DesktopMachineProfile.Plus2A);
        dialogs.Files.Enqueue(tap);
        Tap(63, 0);
        Require(session.Profile == DesktopMachineProfile.Plus2A && session.MediaName == "basic.tap",
            "F6 did not retain the selected later ROM profile.");
        Require(File.ReadAllBytes(firstDsk)[512] == 0xa5 && File.ReadAllBytes(secondDsk)[512] == 0x5a
            && File.ReadAllBytes(firstMgt).All(value => value == 0), "Source disk images changed.");
        Console.WriteLine("PASS: all five ROM profiles; F8 +3/+D mount, cancellation, firmware browse, live swap, eject, and DSK write protection.");
    }

    void TestBootableDisks(string dsk, string mgt, string nextMgt)
    {
        session.SelectModel(DesktopMachineProfile.Plus3);
        DiskAction("Insert disk...", dsk);
        Step(150);
        Tap(40, '\r'); // Enter on the +3 Loader.
        bool diskRead = false;
        bool executedRam = false;
        for (int frame = 0; frame < 900 && !(diskRead && executedRam); frame++)
        {
            Step(1);
            diskRead |= session.Machine.IsDiskAccessActive;
            executedRam |= session.Machine.Cpu.Regs.PC >= 0x4000;
        }
        Require(diskRead && executedRam, "The +3 Loader did not read the disk and start code in RAM.");
        desktop.Present();
        Console.WriteLine($"PASS: {Path.GetFileName(dsk)} booted through the +3 Loader.");

        session.SelectModel(DesktopMachineProfile.Spectrum128K);
        DiskAction("Insert disk...", mgt, confirmed: true);
        Step(150);
        Tap(81, 0); // 128 BASIC below Tape Loader.
        Tap(40, '\r');
        Step(100);
        Tap(21, 'r');
        Tap(24, 'u');
        Tap(17, 'n');
        Tap(40, '\r');
        for (int frame = 0; frame < 1200 && session.Machine.Cpu.Regs.PC < 0x8000; frame++)
            Step(1);
        Require(session.Machine.Cpu.Regs.PC >= 0x8000, "The +D boot did not reach code in RAM.");
        Step(100);
        desktop.Present();
        SpectrumMachine live = session.Machine;
        ushort pc = live.Cpu.Regs.PC;
        DiskAction("Replace disk...", nextMgt);
        Require(ReferenceEquals(live, session.Machine) && live.Cpu.Regs.PC == pc
            && session.DiskName == Path.GetFileName(nextMgt), "Real MGT replacement did not preserve the machine.");
        Console.WriteLine($"PASS: {Path.GetFileName(mgt)} booted via G+DOS RUN and accepted a live disk replacement.");
    }

    void Send(uint type, int scanCode, int keyCode = 0) =>
        Push(new Sdl.Event { Type = type, ScanCode = scanCode, KeyCode = keyCode });

    void Drop(string path)
    {
        // SDL owns the pointer after accepting the event; the frontend frees it on dispatch.
        byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(path + '\0');
        nint memory = Sdl.SDL_malloc((nuint)utf8.Length);
        Require(memory != 0, "SDL could not allocate a drop-event path.");
        Marshal.Copy(utf8, 0, memory, utf8.Length);
        var input = new Sdl.Event { Type = Sdl.DropFile, DropPath = memory };
        if (Sdl.SDL_PushEvent(ref input) != 1)
        {
            Sdl.SDL_free(memory);
            throw new InvalidOperationException("SDL rejected the file drop.");
        }
        Require(desktop.PumpEvents(), "Desktop quit while handling a file drop.");
    }

    void Push(Sdl.Event input)
    {
        Require(Sdl.SDL_PushEvent(ref input) == 1, "SDL rejected a test event.");
        Require(desktop.PumpEvents(), "Desktop quit while handling a test event.");
    }
}
finally
{
    Directory.Delete(directory, recursive: true);
}

static void TestSzx(DesktopSession session, string directory, Action<string> load, Action step)
{
    foreach (var (id, port, expected, bank) in new[]
    {
        (3, 0, DesktopMachineProfile.Plus2, 2),
        (4, 5, DesktopMachineProfile.Plus2A, 6),
        (5, 7, DesktopMachineProfile.Plus3, 6)
    })
    {
        string szx = Path.Combine(directory, $"profile-{id}.szx");
        File.WriteAllBytes(szx, SzxDesktopFixture.Create((byte)id, (byte)port));
        load(szx);
        Require(session.Profile == expected && session.Machine.Cpu.Regs.PC == 0x8000 &&
            session.Machine.GetMappedRamBankForSlot(2) == bank && session.Machine.ScreenBank == 7 &&
            session.Machine.HasPlus3DiskDrive == (id == 5) && !session.Machine.HasMountedPlus3Disk,
            $"{expected} SZX did not restore its model and paging.");
        step();
        Require(session.Machine.PeekMemory(0x9000) == 0x5A, $"{expected} SZX did not resume Z80 execution.");
        Console.WriteLine($"PASS: {expected} SZX selected its profile and resumed execution.");
    }
    string mountedSzx = Path.Combine(directory, "mounted.szx");
    File.WriteAllBytes(mountedSzx, SzxDesktopFixture.Create(5, 0, "DSK\0"));
    SpectrumMachine original = session.Machine;
    string liveDisk = Path.Combine(directory, "Live.dsk");
    WriteDisk(liveDisk, 0xA5);
    var disk = DskImage.Load(liveDisk);
    original.InsertDisk(disk, Path.GetFileName(liveDisk));
    ulong ticks = original.Cpu.TStates;
    string? media = session.MediaName;
    try
    {
        session.LoadSnapshotOrRecording(mountedSzx);
        throw new InvalidOperationException("SZX with a mounted disk was accepted.");
    }
    catch (NotSupportedException)
    {
        Require(ReferenceEquals(original, session.Machine) && ReferenceEquals(disk, original.MountedPlus3Disk) &&
            original.Cpu.TStates == ticks && session.MediaName == media &&
            !session.Library.Recent.Any(entry => entry.Path == mountedSzx),
            "Rejected SZX changed the session, its disk or its recent files.");
        Console.WriteLine("PASS: Rejected SZX preserved the running +3 session and its mounted disk.");
    }
    load(Path.Combine(directory, "profile-5.szx"));
    Require(!ReferenceEquals(original, session.Machine) && session.Machine.HasPlus3DiskDrive &&
        !session.Machine.HasMountedPlus3Disk, "Supported +3 SZX carried an old disk into the replacement machine.");
    Console.WriteLine("PASS: Supported +3 SZX replaced the running session with an empty drive.");
}

static void TestBookmarkRestart(string directory)
{
    string bookmarkDirectory = Path.Combine(directory, "restart");
    Directory.CreateDirectory(bookmarkDirectory);
    WriteNamedTape(Path.Combine(bookmarkDirectory, "original.tzx"));
    File.Copy(Path.Combine(bookmarkDirectory, "original.tzx"), Path.Combine(bookmarkDirectory, "renamed.tzx"));
    WriteTape(Path.Combine(bookmarkDirectory, "different.tap"));
    foreach (string phase in new[] { "save", "restore", "deleted" })
        RunRestartPhase("--bookmark-restart", phase, bookmarkDirectory);
    Console.WriteLine("PASS: Linux tape bookmarks survive a process restart, restore the exact stopped position on a renamed image, and stay deleted.");
}

static void RunLibraryPhase(string phase, string directory)
{
    const string tape = "Space Ranger (48K).tap", snapshot = "Space_Ranger.sna", disk = "Space Disk.dsk";
    string media = Path.Combine(directory, "media");
    var session = new DesktopSession(Path.Combine(AppContext.BaseDirectory, "ROMs"), DesktopMachineProfile.Spectrum48K);
    var dialogs = new ScriptedDialogs();
    using var desktop = new SdlDesktop(session, dialogs);

    void Choose(string action) => dialogs.ActionSelectors.Enqueue(_ => action);
    void SelectFile(string file) => dialogs.ActionSelectors.Enqueue(rows => rows.Single(row => row.Contains(file, StringComparison.Ordinal)));
    void Open()
    {
        var mouse = new Sdl.Event { Type = Sdl.MouseButtonUp, MouseButton = Sdl.RightMouseButton };
        Require(Sdl.SDL_PushEvent(ref mouse) == 1 && desktop.PumpEvents(), "Right-click event failed.");
        Require(dialogs.ActionSelectors.Count == 0 && dialogs.Messages.Count == 0,
            $"Game Library did not complete the requested action: {string.Join("; ", dialogs.Messages)}");
    }

    if (phase == "save")
    {
        Choose("Change folder...");
        dialogs.Folders.Enqueue(media);
        Choose("Search...");
        dialogs.Text.Enqueue("RANGER space");
        dialogs.ActionSelectors.Enqueue(rows =>
        {
            Require(rows.Length == 2 && rows.Any(r => r.EndsWith(tape)) && rows.Any(r => r.EndsWith(snapshot)),
                "Search must match words in any order and exclude unsupported and nested files.");
            return rows.Single(row => row.EndsWith(snapshot));
        });
        Open();
        Require(session.MediaName == snapshot && session.Machine.Cpu.Regs.PC == 0x8000, "Library snapshot did not restore.");

        Choose("All games");
        SelectFile(tape);
        Open();
        for (int i = 0; i < 35; i++)
            session.StepFrame(_ => { });
        Require(session.Machine.PeekMemory(0x9000) == 42 && session.TapeStatus == TapeTransportState.Ended,
            "Library tape did not load its BASIC program.");

        Choose("All games");
        SelectFile(disk);
        Choose("Insert selected disk");
        dialogs.Confirmations.Enqueue(false);
        Open();
        Require(session.DiskName == null && session.Library.Recent.Count == 2,
            "Cancelled disk reset changed the session or recents.");
        Require(File.Exists(Path.Combine(directory, "derby", "game-library.json")), "Library was not saved under XDG_DATA_HOME.");
    }
    else
    {
        Require(session.Library.Folder == media, "The chosen folder did not survive restart.");
        Choose("Recent games");
        dialogs.ActionSelectors.Enqueue(rows =>
        {
            Require(rows.Length == 2 && rows[0].Contains(tape) && rows[1].Contains(snapshot),
                "Recent games did not survive in most-recent-first order.");
            return rows[1];
        });
        Open();
        Require(session.MediaName == snapshot && session.Library.Recent[0].FileName == snapshot,
            "Opening a recent snapshot did not promote it.");

        Choose("All games");
        SelectFile(disk);
        Choose("Insert selected disk");
        dialogs.Confirmations.Enqueue(true);
        Open();
        Require(session.Profile == DesktopMachineProfile.Plus3 && session.DiskName == disk &&
            session.Library.Recent[0].FileName == disk, "Selecting a disk did not use the read-only drive flow.");
    }
}

static void RunRestartPhase(string command, string phase, string directory, int timeoutMilliseconds = 30000)
{
    string executable = Environment.ProcessPath!;
    var start = new ProcessStartInfo(executable) { UseShellExecute = false };
    if (Path.GetFileName(executable) == "dotnet")
        start.ArgumentList.Add(typeof(ScriptedDialogs).Assembly.Location);
    start.ArgumentList.Add(command);
    start.ArgumentList.Add(phase);
    start.ArgumentList.Add(directory);
    start.Environment["XDG_DATA_HOME"] = directory;
    using Process process = Process.Start(start)!;
    if (!process.WaitForExit(timeoutMilliseconds))
    {
        process.Kill();
        throw new InvalidOperationException($"{command} phase '{phase}' timed out.");
    }
    Require(process.ExitCode == 0, $"{command} phase '{phase}' failed.");
}

static void RunBookmarkPhase(string phase, string directory)
{
    var session = new DesktopSession(Path.Combine(AppContext.BaseDirectory, "ROMs"), DesktopMachineProfile.Spectrum48K);
    var dialogs = new ScriptedDialogs();
    var transport = new DesktopTapeTransport(session, dialogs, new TapeBookmarkStore());
    const string bookmark = "1. Stage two";
    session.LoadTape(Path.Combine(directory, phase == "save" ? "original.tzx" : "renamed.tzx"), insertOnly: true);
    TapeDeckView initial = session.Machine.CaptureTapeDeck()!;
    string storage = Path.Combine(directory, "derby", "tape-bookmarks");
    if (phase == "save")
    {
        Require(session.TryScrubTape(initial, 0.35 * initial.Timeline.BlockCount), "Could not seek to a fractional position.");
        BookmarkAction("Add bookmark...", text: null);
        Require(!Directory.Exists(storage), "Canceling the name entry created a bookmark file.");
        BookmarkAction("Add bookmark...", text: " Stage two ");
        Require(Directory.GetFiles(storage, "*.json").Length == 1, "Bookmark was not written under XDG_DATA_HOME.");
    }
    else if (phase == "restore")
    {
        TapeCue saved = new TapeBookmarkStore().For(initial.Timeline).Single().Cue;
        BookmarkAction(bookmark);
        TapeDeckView restored = session.Machine.CaptureTapeDeck()!;
        Require(restored.State == TapeTransportState.Stopped &&
            Math.Abs(restored.Position / restored.Timeline.BlockCount - 0.35) < 0.001 &&
            session.Machine.CaptureTapeCue(restored.Timeline)?.SaveBookmarkPosition().GetRawText() ==
                saved.SaveBookmarkPosition().GetRawText(),
            "The saved pulse position was not restored exactly or playback started.");
        session.ToggleTape();
        dialogs.Actions.Enqueue(null);
        transport.Show();
        Require(!dialogs.LastActions.Contains("Bookmarks..."), "Bookmarks were offered during playback.");
        session.ToggleTape();
        BookmarkAction("Delete bookmark...", delete: bookmark, confirm: false);
        BookmarkAction(bookmark);
        BookmarkAction("Delete bookmark...", delete: bookmark, confirm: true);
    }
    else
    {
        BookmarkAction(null);
        Require(dialogs.LastActions.SequenceEqual(new[] { "Add bookmark..." }), "Deleted bookmark reappeared after a restart.");
        Require(session.Machine.CaptureTapeDeck()?.Position == initial.Position, "Opening bookmarks moved the tape.");
    }
    session.LoadTape(Path.Combine(directory, "different.tap"), insertOnly: true);
    BookmarkAction(null);
    Require(!dialogs.LastActions.Contains(bookmark), "A different tape inherited a bookmark.");
    Require(dialogs.Messages.Count == 0, string.Join(", ", dialogs.Messages));

    void BookmarkAction(string? action, string? text = null, string? delete = null, bool confirm = false)
    {
        dialogs.Actions.Enqueue("Bookmarks...");
        dialogs.Actions.Enqueue(action);
        if (action == "Add bookmark...")
            dialogs.Text.Enqueue(text);
        if (delete != null)
        {
            dialogs.Actions.Enqueue(delete);
            dialogs.Confirmations.Enqueue(confirm);
        }
        transport.Show();
    }
}

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void WriteSnapshot(string file)
{
    const int header = 27;
    byte[] bytes = new byte[header + 49152];
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(23), 0xFFFC);
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(header + 0xFFFC - 0x4000), 0x8000);
    byte[] beeper = [0x3E, 0x10, 0xD3, 0xFE, 0x06, 0x4F, 0x10, 0xFE,
                    0xAF, 0xD3, 0xFE, 0x06, 0x4F, 0x10, 0xFE, 0xC3, 0x00, 0x80];
    beeper.CopyTo(bytes, header + 0x4000);
    File.WriteAllBytes(file, bytes);
}

static void WriteTape(string file)
{
    // BASIC 10 POKE 36864,42 (with the Spectrum's embedded numeric constants).
    byte[] program = [0, 10, 22, 0, 244, 51, 54, 56, 54, 52, 14, 0, 0, 0, 144, 0,
                     44, 52, 50, 14, 0, 0, 42, 0, 0, 13];
    byte[] header = [0, 0, 68, 69, 82, 66, 89, 32, 32, 32, 32, 32, (byte)program.Length, 0, 10, 0, (byte)program.Length, 0, 0];
    byte[] data = [255, ..program, 0];
    using var writer = new BinaryWriter(File.Create(file));
    foreach (byte[] block in new[] { header, data })
    {
        block[^1] = block.Aggregate((byte)0, (checksum, value) => (byte)(checksum ^ value));
        writer.Write((ushort)block.Length);
        writer.Write(block);
    }
}

static void WriteNamedTape(string file)
{
    using var writer = new BinaryWriter(File.Create(file));
    writer.Write("ZXTape!\x1a"u8);
    writer.Write((byte)1);
    writer.Write((byte)20);
    foreach (string name in new[] { "Stage One", "Stage Two" })
    {
        writer.Write((byte)0x30); // Text description for the following signal.
        writer.Write((byte)name.Length);
        writer.Write(System.Text.Encoding.ASCII.GetBytes(name));
        writer.Write((byte)0x12); // Pure tone.
        writer.Write((ushort)2000);
        writer.Write((ushort)8000);
    }
}

static void WriteDisk(string file, byte marker)
{
    byte[] disk = new byte[768];
    "EXTENDED CPC DSK File\r\nDisk-Info\r\n"u8.CopyTo(disk);
    disk[48] = disk[49] = 1;
    disk[52] = 2;
    "Track-Info\r\n"u8.CopyTo(disk.AsSpan(256));
    disk[277] = 1;
    disk[282] = 1;
    disk[286] = 128;
    disk.AsSpan(512, 128).Fill(marker);
    File.WriteAllBytes(file, disk);
}

static void CheckDskSector(SpectrumMachine machine, byte expected)
{
    machine.DebugWritePort(0x1FFD, 8);
    byte[] command = [0x46, 0, 0, 0, 1, 0, 1, 0x2a, 128];
    foreach (byte value in command)
        machine.DebugWritePort(0x3FFD, value);
    for (int i = 0; i < 128; i++)
        Require(machine.DebugReadPort(0x3FFD) == expected, "Mounted disk returned the wrong sector byte.");
    for (int i = 0; i < 7; i++)
        machine.DebugReadPort(0x3FFD);
    command[0] = 0x45;
    foreach (byte value in command)
        machine.DebugWritePort(0x3FFD, value);
    machine.DebugReadPort(0x3FFD);
    Require(machine.DebugReadPort(0x3FFD) == 2, "The FDC did not report write-protected media.");
    for (int i = 0; i < 5; i++)
        machine.DebugReadPort(0x3FFD);
}

static void WriteRecording(string file, string snapshot)
{
    byte[] bytes = File.ReadAllBytes(snapshot);
    const int frames = 80;
    using var writer = new BinaryWriter(File.Create(file));
    writer.Write("RZX!"u8);
    writer.Write(new byte[6]);
    writer.Write((byte)0x30);
    writer.Write(17 + bytes.Length);
    writer.Write(0);
    writer.Write("SNA\0"u8);
    writer.Write(bytes.Length);
    writer.Write(bytes);
    writer.Write((byte)0x80);
    writer.Write(18 + 4 * frames);
    writer.Write(frames);
    writer.Write((byte)0);
    writer.Write(0);
    writer.Write(0);
    for (int i = 0; i < frames; i++)
    {
        writer.Write((ushort)500);
        writer.Write((ushort)0);
    }
}
