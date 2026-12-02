namespace Derby.Linux;

internal enum DesktopMachineProfile
{
    Spectrum128K,
    Spectrum48K,
    Plus2,
    Plus2A,
    Plus3
}

internal static class DesktopMachineProfiles
{
    private static readonly DesktopMachineProfile[] Cycle = Enum.GetValues<DesktopMachineProfile>();

    internal static DesktopMachineProfile Next(this DesktopMachineProfile profile) =>
        Cycle[(Array.IndexOf(Cycle, profile) + 1) % Cycle.Length];

    internal static string Label(this DesktopMachineProfile profile) => profile switch
    {
        DesktopMachineProfile.Spectrum48K => "48K",
        DesktopMachineProfile.Spectrum128K => "128K",
        DesktopMachineProfile.Plus2 => "+2 (Grey)",
        DesktopMachineProfile.Plus2A => "+2A",
        DesktopMachineProfile.Plus3 => "+3",
        _ => throw new ArgumentOutOfRangeException(nameof(profile))
    };

    internal static SpectrumRomSet RomSet(this DesktopMachineProfile profile, string romDirectory) => profile switch
    {
        DesktopMachineProfile.Spectrum48K => SpectrumRomSet.Bundled48K(romDirectory),
        DesktopMachineProfile.Spectrum128K => SpectrumRomSet.Bundled128K(romDirectory),
        DesktopMachineProfile.Plus2 => SpectrumRomSet.BundledPlus2(romDirectory),
        DesktopMachineProfile.Plus2A => SpectrumRomSet.BundledPlus2A(romDirectory),
        DesktopMachineProfile.Plus3 => SpectrumRomSet.BundledPlus3(romDirectory),
        _ => throw new ArgumentOutOfRangeException(nameof(profile))
    };
}
