using System.Buffers.Binary;

namespace Derby.Disk;

internal static class LegacyMfmTrack
{
    internal const int StoredBytes = 6144;
    private const int RevolutionBytes = 6250; // Double density at 250 kbit/s and 300 RPM.
    private const int RequestedBytes = 8192;
    private const byte GapByte = 0x4E;

    internal static byte[] ReconstructRead(DskImage.Sector sector)
    {
        // Legacy EDSK retains the sector payload and flags, not the physical gap or CRC bytes.
        // Lay out one canonical MFM revolution starting at the payload, then read through wrap.
        var data = new byte[RequestedBytes];
        sector.Data.CopyTo(data, 0);
        byte mark = (sector.St2 & 0x40) != 0 ? (byte)0xF8 : (byte)0xFB;
        ushort crc = UpdateCrc(Crc([0xA1, 0xA1, 0xA1, mark]), sector.Data);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(StoredBytes), (ushort)(crc ^ 1)); // Recorded data CRC error.

        const int addressSyncLength = 12;
        const int gap2Length = 22;
        const int idLength = 10; // Sync marks, address mark, CHRN and CRC.
        const int damLength = 4;
        int idStart = RevolutionBytes - addressSyncLength - damLength - gap2Length - idLength;
        data.AsSpan(StoredBytes + 2, idStart - addressSyncLength - StoredBytes - 2).Fill(GapByte);
        byte[] id = [0xA1, 0xA1, 0xA1, 0xFE, sector.C, sector.H, sector.R, sector.N];
        id.CopyTo(data, idStart);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(idStart + id.Length), Crc(id));
        data.AsSpan(idStart + idLength, gap2Length).Fill(GapByte);
        new byte[] { 0xA1, 0xA1, 0xA1, mark }.CopyTo(data, RevolutionBytes - damLength);
        data.AsSpan(0, RequestedBytes - RevolutionBytes).CopyTo(data.AsSpan(RevolutionBytes));
        return data;
    }

    private static ushort Crc(ReadOnlySpan<byte> bytes) => UpdateCrc(0xFFFF, bytes);

    private static ushort UpdateCrc(ushort crc, ReadOnlySpan<byte> bytes)
    {
        foreach (byte value in bytes)
        {
            crc ^= (ushort)(value << 8);
            for (int bit = 0; bit < 8; bit++)
                crc = (ushort)((crc << 1) ^ ((crc & 0x8000) != 0 ? 0x1021 : 0));
        }
        return crc;
    }
}
