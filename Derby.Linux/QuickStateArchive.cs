using System.IO.Compression;
using System.Text.Json;

namespace Derby.Linux;

internal sealed record SavedQuickState(DesktopMachineProfile Profile, string? MediaName,
    DateTime CapturedAtUtc, byte[] MachineState);

internal sealed class QuickStateArchive(string? path = null)
{
    internal const int SlotCount = 8;
    private const int Version = 1;
    private const int MaxArchiveBytes = 4 * 1024 * 1024;
    private const int MaxMachineStateBytes = 256 * 1024;
    private readonly string path = path ?? Path.Combine(DesktopStorage.DataDirectory, "quick-states.dat");

    private sealed record Document(int Version, SavedQuickState?[] Slots);

    internal SavedQuickState?[] Load()
    {
        try
        {
            using FileStream file = File.OpenRead(path);
            if (file.Length > MaxArchiveBytes)
                throw new InvalidDataException("The Quick State archive is too large.");
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var json = new MemoryStream();
            byte[] buffer = new byte[8192];
            int read;
            while ((read = gzip.Read(buffer)) != 0)
            {
                if (json.Length + read > MaxArchiveBytes)
                    throw new InvalidDataException("The Quick State archive is too large.");
                json.Write(buffer, 0, read);
            }
            json.Position = 0;
            if (JsonSerializer.Deserialize<Document>(json) is not { Version: Version, Slots.Length: SlotCount } document ||
                document.Slots.Any(slot => slot != null &&
                    (slot.MachineState is not { Length: > 0 and <= MaxMachineStateBytes } ||
                     !Enum.IsDefined(slot.Profile) || slot.Profile == DesktopMachineProfile.Plus3)))
                throw new InvalidDataException("The Quick State archive is invalid or unsupported.");
            return document.Slots;
        }
        catch (FileNotFoundException) { return new SavedQuickState?[SlotCount]; }
        catch (DirectoryNotFoundException) { return new SavedQuickState?[SlotCount]; }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The Quick State archive could not be read.", exception);
        }
    }

    internal void Save(SavedQuickState?[] slots)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (FileStream file = File.Create(temporary))
            using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
                JsonSerializer.Serialize(gzip, new Document(Version, slots));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}
