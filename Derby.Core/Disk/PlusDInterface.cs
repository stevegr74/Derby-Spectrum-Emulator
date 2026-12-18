using System.Security.Cryptography;

namespace Derby.Disk;

internal sealed class PlusDInterface(ReadOnlySpan<byte> firmware)
{
    private readonly byte[] rom = firmware.ToArray();
    private readonly byte[] ram = new byte[0x2000];
    private readonly PlusDController controller = new();
    public bool PagedIn { get; private set; }
    public string? DiskName { get; private set; }
    public MgtImage? Disk { get; private set; }
    public string FirmwareSha256 { get; } = HashFirmware(firmware);
    internal ReadOnlyMemory<byte> Firmware => rom;

    internal sealed record State(string FirmwareSha256, string? DiskSha256, bool PagedIn, byte[] Ram,
        PlusDController.State Controller);

    internal static string HashFirmware(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    internal State Capture() => new(FirmwareSha256, Disk?.Sha256, PagedIn, (byte[])ram.Clone(), controller.Capture());

    internal static void Validate(State state, ReadOnlySpan<byte> firmwareBytes, MgtImage? image)
    {
        if (firmwareBytes.Length != 0x2000 || HashFirmware(firmwareBytes) != state.FirmwareSha256)
            throw new InvalidDataException("The Quick State requires the original matching 8 KB +D ROM.");
        if (image?.Sha256 != state.DiskSha256)
            throw new InvalidDataException("The Quick State requires its original matching +D disk image.");
        if (state.Ram.Length != 0x2000)
            throw new InvalidDataException("The Quick State +D RAM size is invalid.");
        PlusDController.Validate(state.Controller, image);
    }

    internal void Restore(State state)
    {
        PagedIn = state.PagedIn;
        state.Ram.CopyTo(ram, 0);
        controller.Restore(state.Controller);
    }

    public void Reset()
    {
        PagedIn = false;
        Array.Clear(ram);
        controller.Reset();
    }

    public void Insert(MgtImage? disk, string? name)
    {
        controller.SetDisk(disk);
        Disk = disk;
        DiskName = name;
    }

    public void ObserveOpcodeFetch(ushort address)
    {
        if (address is 0x0008 or 0x003A or 0x0066)
            PagedIn = true;
    }

    public byte ReadMemory(ushort address) => address < 0x2000
        ? rom[address]
        : ram[address - 0x2000];

    public void WriteMemory(ushort address, byte value)
    {
        if (address >= 0x2000)
            ram[address - 0x2000] = value;
    }

    public bool TryReadPort(ushort port, ulong now, int byteTime, out byte value)
    {
        value = 0xFF;
        switch (port & 0x7E)
        {
            case 0x62 or 0x6A or 0x72 or 0x7A:
                value = controller.ReadRegister((port >> 3) & 3, now, byteTime);
                return true;
            case 0x66:
                PagedIn = true;
                return true;
            default:
                return false;
        }
    }

    public bool TryWritePort(ushort port, byte value, ulong now, int byteTime)
    {
        switch (port & 0x7E)
        {
            case 0x62 or 0x6A or 0x72 or 0x7A:
                controller.WriteRegister((port >> 3) & 3, value, now, byteTime);
                return true;
            case 0x66:
                PagedIn = false;
                return true;
            case 0x6E:
                controller.SelectDrive(value);
                return true;
            default:
                return false;
        }
    }
}
