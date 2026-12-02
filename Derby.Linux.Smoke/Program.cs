using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Derby;
using Derby.Linux;
using Derby.Tape;

if (!OperatingSystem.IsLinux())
    throw new PlatformNotSupportedException("Run the desktop smoke test on Linux.");
if (args.Length != 0 && args.Length != 2)
    throw new ArgumentException("Supply either no arguments or a snapshot and a tape path.");

string directory = Directory.CreateTempSubdirectory("derby-smoke-").FullName;
try
{
    var session = new DesktopSession(Path.Combine(AppContext.BaseDirectory, "ROMs"), SpectrumMachineModel.Spectrum48K);
    using var desktop = new SdlDesktop(session);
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

    string tap = Path.Combine(directory, "basic.tap");
    WriteTape(tap);
    session.Load(tap, insertOnly: true);
    Require(session.Machine.TapeTransportState == TapeTransportState.Stopped, "Insert should leave tape stopped.");
    Tap(62, 0);
    Require(session.Machine.TapeTransportState == TapeTransportState.Playing, "F5 did not play the tape.");
    Tap(62, 0);
    Require(session.Machine.TapeTransportState != TapeTransportState.Playing, "F5 did not stop or pause the tape.");
    Drop(tap);
    Step(35);
    Require(session.Machine.PeekMemory(0x9000) == 42 && session.TapeStatus == TapeTransportState.Ended,
        $"TAP autorun: marker was {session.Machine.PeekMemory(0x9000)}, transport was {session.TapeStatus}.");
    Tap(65, 0);
    Require(session.TapeStatus == TapeTransportState.Stopped &&
            session.Machine.CaptureTapeDeck()?.BlockIndex == 0, "F8 did not rewind the loaded tape.");
    Console.WriteLine("PASS: TAP insert, F5 play/stop, BASIC autorun through SDL drop, and F8 rewind.");

    SpectrumMachine previous = session.Machine;
    try { session.Load(Path.Combine(directory, "bad.txt")); }
    catch (InvalidDataException) { }
    Require(ReferenceEquals(previous, session.Machine), "Rejected media replaced the active session.");

    if (args.Length == 2)
    {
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

    void Step(int frames)
    {
        for (int i = 0; i < frames; i++)
            session.StepFrame(desktop.QueueAudio);
    }

    void Tap(int scanCode, int keyCode)
    {
        Send(Sdl.KeyDown, scanCode, keyCode);
        Send(Sdl.KeyUp, scanCode, keyCode);
        Step(5);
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
