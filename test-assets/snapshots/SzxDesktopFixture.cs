namespace Derby.TestFixtures;

internal static class SzxDesktopFixture
{
    internal static byte[] Create(byte machineId, byte port1ffd, string? extraBlock = null,
        byte[]? extraPayload = null, byte headerFlags = 0, byte ayFlags = 0)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("ZXST"u8);
        writer.Write(new byte[] { 1, 5, machineId, headerFlags });
        byte[] cpu = new byte[37];
        cpu[23] = 0x80; // PC = $8000 in every paging configuration.
        cpu[29] = 123;
        cpu[33] = 7;
        Block("Z80R", cpu);
        Block("SPCR", [3, 0x3F, port1ffd, 0x10, 0, 0, 0, 0]);
        byte[] ay = new byte[18];
        ay[0] = ayFlags;
        ay[1] = 7;
        ay[9] = 0x3F;
        Block("AY\0\0", ay);
        for (byte bank = 0; bank < 8; bank++)
        {
            byte[] page = new byte[16387];
            page[2] = bank;
            page.AsSpan(3).Fill((byte)(0x40 + bank));
            // DI : LD A,$5A : LD ($9000),A : JP $8006
            new byte[] { 0xF3, 0x3E, 0x5A, 0x32, 0x00, 0x90, 0xC3, 0x06, 0x80 }.CopyTo(page, 3);
            Block("RAMP", page);
        }
        if (extraBlock != null)
            Block(extraBlock, extraPayload ?? []);
        return stream.ToArray();

        void Block(string id, byte[] data)
        {
            writer.Write(System.Text.Encoding.ASCII.GetBytes(id));
            writer.Write(data.Length);
            writer.Write(data);
        }
    }
}
