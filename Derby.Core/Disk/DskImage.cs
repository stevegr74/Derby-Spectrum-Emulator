using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Derby.Disk;

public sealed class DskImage
{
    private readonly Dictionary<(int Cylinder, int Head), Sector[]> tracks = new();
    private readonly List<Sector> allSectors = new();
    internal const int MaximumSectors = 204 * 29;
    internal sealed record Sector(int Index, byte C, byte H, byte R, byte N, byte St1, byte St2, byte[] Data)
    {
        internal byte[]? WrappedMfmData { get; init; }
        internal byte[]? WeakSamples { get; init; }
        internal byte[] TransferData => WrappedMfmData ?? WeakSamples ?? Data;
    }

    private DskImage(ReadOnlySpan<byte> data) => Sha256 = Convert.ToHexString(SHA256.HashData(data));

    public string Sha256 { get; }
    public string? SourcePath { get; private set; }

    public static DskImage Load(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > 16 * 1024 * 1024)
            throw new InvalidDataException("The disk image exceeds the supported size.");
        byte[] data = new byte[(int)stream.Length];
        stream.ReadExactly(data);
        DskImage image = Parse(data);
        image.SourcePath = Path.GetFullPath(path);
        return image;
    }

    public static DskImage Parse(ReadOnlySpan<byte> data)
    {
        bool extended = data.StartsWith("EXTENDED CPC DSK File\r\nDisk-Info\r\n"u8);
        if (data.Length < 256 || (!extended && !data.StartsWith("MV - CPCEMU Disk-File\r\nDisk-Info\r\n"u8)))
            throw new InvalidDataException("Not a standard or Extended CPC DSK image.");

        int cylinders = data[48], heads = data[49];
        if (cylinders == 0 || heads is not (1 or 2) || cylinders * heads > 204)
            throw new InvalidDataException("Unsupported DSK track geometry.");

        var image = new DskImage(data);
        int offset = 256;
        for (int slot = 0; slot < cylinders * heads; slot++)
        {
            int size = extended ? data[52 + slot] * 256 : BinaryPrimitives.ReadUInt16LittleEndian(data[50..]);
            if (size == 0 && extended)
                continue;
            if (size < 256 || size > data.Length - offset)
                throw new InvalidDataException("Truncated or invalid DSK track.");

            ReadOnlySpan<byte> track = data.Slice(offset, size);
            offset += size;
            int count = track[21];
            if (!track.StartsWith("Track-Info\r\n"u8) || count > 29 || (!extended && track[20] > 7))
                throw new InvalidDataException("Invalid DSK track header.");

            var sectors = new Sector[count];
            int position = 256;
            for (int i = 0; i < count; i++)
            {
                ReadOnlySpan<byte> id = track.Slice(24 + 8 * i, 8);
                int length = extended ? BinaryPrimitives.ReadUInt16LittleEndian(id[6..]) : 128 << track[20];
                if (length > size - position)
                    throw new InvalidDataException("Truncated DSK sector data.");
                var sector = new Sector(image.allSectors.Count + i, id[0], id[1], id[2], id[3], id[4], id[5],
                    track.Slice(position, length).ToArray());
                if (extended && count == 1 && track[19] is 0 or 2 && sector.N == 6 &&
                    length == LegacyMfmTrack.StoredBytes && sector.St1 == 0x20 && (sector.St2 & ~0x40) == 0x20)
                    sector = sector with { WrappedMfmData = LegacyMfmTrack.ReconstructRead(sector) };
                sectors[i] = sector;
                position += length;
            }
            if (extended && slot == 0)
                RestoreLegacyWeakSector(sectors);
            image.allSectors.AddRange(sectors);
            image.tracks.Add((slot / heads, slot % heads), sectors);
        }
        return image;
    }

    // Early Speedlock +3 dumps only captured one revolution of the weak sector.
    // A CRC error alone is not evidence of weak data. Require the boot signature
    // and layout, and always prefer actual samples when the image supplies them.
    private static void RestoreLegacyWeakSector(Sector[] sectors)
    {
        if (sectors.Length != 9 ||
            sectors[0] is not { C: 0, H: 0, R: 1, N: 2, St1: 0, St2: 0, Data.Length: 512 } boot ||
            boot.Data.AsSpan().IndexOf("SPEEDLOCK +3 DISC"u8) < 0 ||
            sectors[1] is not { C: 0, H: 0, R: 2, N: 2, St1: 0x20, St2: 0x20, Data.Length: 512 } sector)
            return;

        // The dump cannot identify the exact unstable bits. Vary one trailing
        // bit on alternate reads so the sample cursor remains deterministic.
        byte[] samples = [.. sector.Data, .. sector.Data];
        samples[^1] ^= 1;
        sectors[1] = sector with { WeakSamples = samples };
    }

    internal Sector[] GetTrack(int cylinder, int head) =>
        tracks.TryGetValue((cylinder, head), out Sector[]? sectors) ? sectors : [];

    internal Sector GetSector(int index) => (uint)index < (uint)allSectors.Count
        ? allSectors[index]
        : throw new InvalidDataException("The Quick State refers to a sector not in the disk image.");
}
