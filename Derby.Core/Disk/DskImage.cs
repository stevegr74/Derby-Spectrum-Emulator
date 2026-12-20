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
        internal byte[] TransferData => WrappedMfmData ?? Data;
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
                var sector = new Sector(image.allSectors.Count, id[0], id[1], id[2], id[3], id[4], id[5],
                    track.Slice(position, length).ToArray());
                if (extended && count == 1 && track[19] is 0 or 2 && sector.N == 6 &&
                    length == LegacyMfmTrack.StoredBytes && sector.St1 == 0x20 && (sector.St2 & ~0x40) == 0x20)
                    sector = sector with { WrappedMfmData = LegacyMfmTrack.ReconstructRead(sector) };
                sectors[i] = sector;
                image.allSectors.Add(sectors[i]);
                position += length;
            }
            image.tracks.Add((slot / heads, slot % heads), sectors);
        }
        return image;
    }

    internal Sector[] GetTrack(int cylinder, int head) =>
        tracks.TryGetValue((cylinder, head), out Sector[]? sectors) ? sectors : [];

    internal Sector GetSector(int index) => (uint)index < (uint)allSectors.Count
        ? allSectors[index]
        : throw new InvalidDataException("The Quick State refers to a sector not in the disk image.");
}
