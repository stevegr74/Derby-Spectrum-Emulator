namespace Derby;

internal static class DesktopStorage
{
    public static string DataDirectory
    {
        get
        {
            if (!OperatingSystem.IsLinux())
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Derby");

            string? dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (!Path.IsPathFullyQualified(dataHome ?? string.Empty))
                dataHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
            return Path.Combine(dataHome!, "derby");
        }
    }
}
