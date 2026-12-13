using Derby.Tape;

namespace Derby.ManualHarness;

internal static class TapeWaveformCommand
{
    internal static int Run(string[] args, string romFolder)
    {
        if (args.Length != 4 || args[2] is not ("48" or "128")
            || !uint.TryParse(args[3], out uint limit)
            || Path.GetExtension(args[1]).ToLowerInvariant() is not (".tap" or ".tzx"))
        {
            Console.Error.WriteLine("Usage: waveform <image.tap|image.tzx> <48|128> <tstates>");
            return 2;
        }

        SpectrumRomSet roms = args[2] == "48"
            ? SpectrumRomSet.Bundled48K(romFolder)
            : SpectrumRomSet.Bundled128K(romFolder);
        var machine = new SpectrumMachine(roms);
        machine.Reset(roms.Model);
        if (Path.GetExtension(args[1]).Equals(".tzx", StringComparison.OrdinalIgnoreCase))
            TzxLoader.Mount(machine, args[1]);
        else
            TapLoader.Mount(machine, args[1]);

        var tape = machine.MountedTape ?? throw new InvalidOperationException("Tape could not be mounted.");
        Console.WriteLine($"clock,{machine.CurrentCpuClockHz}");
        bool level = tape.ReadEarBit(0);
        Console.WriteLine($"0,{(level ? 1 : 0)}");
        for (ulong tick = 1; tick <= limit; tick++)
        {
            bool next = tape.ReadEarBit(tick);
            if (next == level)
                continue;

            level = next;
            Console.WriteLine($"{tick},{(level ? 1 : 0)}");
        }

        return 0;
    }
}
