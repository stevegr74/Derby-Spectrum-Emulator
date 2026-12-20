using System.Globalization;

namespace Derby.Pokes
{
    public static class PokeFileImporter
    {
        public const int MaximumCharacters = 256 * 1024;

        public static IReadOnlyList<PokeDefinition> Parse(string contents)
        {
            ArgumentNullException.ThrowIfNull(contents);
            if (contents.Length > MaximumCharacters)
                throw new InvalidDataException("The POK file is too large.");

            using var reader = new StringReader(contents.TrimStart('\uFEFF'));
            var pokes = new List<PokeDefinition>();
            var writes = new List<PokeWrite>();
            var inputs = new List<PokeInputTarget>();
            var targets = new HashSet<PokeInputTarget>();
            string? name = null;
            int lineNumber = 0;
            while (reader.ReadLine() is { } raw)
            {
                lineNumber++;
                ReadOnlySpan<char> line = raw.AsSpan().Trim();
                if (line.IsEmpty)
                    continue;
                var body = line[1..].Trim();
                switch (line[0])
                {
                    case 'N' when name == null && !body.IsEmpty:
                        name = body.ToString();
                        break;
                    case 'M' or 'Z' when name != null:
                        string[] fields = body.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                        if (fields.Length != 4 || !TryNumber(fields[0], 8, out int bank) ||
                            !TryNumber(fields[1], 0xFFFF, out int address) ||
                            !TryNumber(fields[2], 256, out int value) ||
                            !TryNumber(fields[3], 255, out _))
                            throw Error("Expected bank, address, new value and original byte in decimal.");
                        if (bank == 8 && address < 0x4000)
                            throw Error("Mapped pokes must target RAM (4000H-FFFFH).");
                        // Bank 8 selects the current mapping; physical banks use the address inside a 16 KB page.
                        var target = bank == 8
                            ? new PokeInputTarget(PokeMemorySpace.Mapped, (ushort)address)
                            : new PokeInputTarget(PokeMemorySpace.RamBank, (ushort)(address & 0x3FFF), bank);
                        if (!targets.Add(target))
                            throw Error($"The cheat writes {target.Target} more than once.");
                        if (value == 256)
                            inputs.Add(target);
                        else
                            writes.Add(target.Resolve((byte)value));
                        if (line[0] == 'Z')
                        {
                            pokes.Add(new PokeDefinition("", name, "", writes.ToArray(), inputs.ToArray()));
                            name = null;
                            writes.Clear();
                            inputs.Clear();
                            targets.Clear();
                        }
                        break;
                    case 'Y' when name == null && body.IsEmpty && pokes.Count > 0:
                        return pokes;
                    default:
                        throw Error("Expected a named cheat (N), grouped writes (M/Z), or the end marker (Y).");
                }
            }
            throw Error("Missing the final Z write or Y end marker.");

            InvalidDataException Error(string message) => new($"POK line {lineNumber}: {message}");
        }

        private static bool TryNumber(string text, int max, out int value) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= max;
    }
}
