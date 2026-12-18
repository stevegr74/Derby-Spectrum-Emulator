namespace Derby;

internal sealed record QuickStateDiskReference(string? Path, string Name, string Sha256)
{
    internal T? Resolve<T>(Func<string?> locate, Func<string, T> load, Func<T, string> hash, string kind = "disk image")
        where T : class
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

        T LoadMatching(string file)
        {
            T value = load(file);
            if (hash(value) != Sha256)
                throw new InvalidDataException($"This {kind} does not match the one saved in the slot ({Name}).");
            return value;
        }
    }
}
