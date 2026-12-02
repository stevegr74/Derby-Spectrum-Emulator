using Derby;
using Derby.Linux;

const string usage = "Usage: Derby.Linux [--48 | --128] [snapshot-or-tape]";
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
    SpectrumMachineModel model = SpectrumMachineModel.Spectrum128K;
    string? path = null;
    foreach (string arg in args)
    {
        switch (arg)
        {
            case "--48": model = SpectrumMachineModel.Spectrum48K; break;
            case "--128": model = SpectrumMachineModel.Spectrum128K; break;
            default:
                if (arg.StartsWith("--", StringComparison.Ordinal) || path != null)
                    throw new ArgumentException(usage);
                path = arg;
                break;
        }
    }

    var session = new DesktopSession(Path.Combine(AppContext.BaseDirectory, "ROMs"), model);
    if (path != null)
        session.Load(path);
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
