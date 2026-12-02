using Derby.Linux;

const string usage = "Usage: Derby.Linux [--48 | --128 | --plus2 | --plus2a | --plus3] [media-file]";
if (args is ["--help"] or ["-h"])
{
    Console.WriteLine(usage);
    return 0;
}

if (!OperatingSystem.IsLinux())
{
    Console.Error.WriteLine("Derby.Linux requires Linux. On Windows, run Derby.Windows instead.");
    return 1;
}

try
{
    var profile = DesktopMachineProfile.Spectrum128K;
    string? path = null;
    foreach (string arg in args)
    {
        switch (arg)
        {
            case "--48": profile = DesktopMachineProfile.Spectrum48K; break;
            case "--128": profile = DesktopMachineProfile.Spectrum128K; break;
            case "--plus2": profile = DesktopMachineProfile.Plus2; break;
            case "--plus2a": profile = DesktopMachineProfile.Plus2A; break;
            case "--plus3": profile = DesktopMachineProfile.Plus3; break;
            default:
                if (arg.StartsWith("--", StringComparison.Ordinal) || path != null)
                    throw new ArgumentException(usage);
                path = arg;
                break;
        }
    }

    var session = new DesktopSession(Path.Combine(AppContext.BaseDirectory, "ROMs"), profile);
    if (path != null)
        session.Load(path, _ => true); // Launching with media never replaces a live session.
    using var desktop = new SdlDesktop(session);
    desktop.Run();
    return 0;
}
catch (DllNotFoundException)
{
    Console.Error.WriteLine("SDL2 is required (for example, libsdl2-2.0-0 on Debian).");
    return 1;
}
catch (Exception exception) when (SdlDesktop.MediaError(exception))
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
