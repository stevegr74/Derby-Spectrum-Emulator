using Derby.Disk;

namespace Derby;

internal sealed record QuickStateDiskReference(string? Path, string Name, string Sha256)
{
    internal DskImage? Resolve(Func<string?> locate)
    {
        if (Path is { Length: > 0 } path)
        {
            try { return LoadMatching(path); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // A moved or replaced file needs an explicit choice, never a filename-only match.
            }
        }

        return locate() is { } selected ? LoadMatching(selected) : null;
    }

    private DskImage LoadMatching(string path)
    {
        DskImage image = DskImage.Load(path);
        if (image.Sha256 != Sha256)
            throw new InvalidDataException($"This image does not match the disk saved in the slot ({Name}).");
        return image;
    }
}
