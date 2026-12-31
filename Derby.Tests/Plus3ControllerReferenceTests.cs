using Derby.Disk;
using Xunit;
using Xunit.Abstractions;

namespace Derby.Tests;

public sealed class Plus3ControllerReferenceTests(ITestOutputHelper trace)
{
    private const ushort MotorPort = 0x1FFD;
    private const ushort StatusPort = 0x2FFD;
    private const ushort DataPort = 0x3FFD;

    [Fact]
    public void ReadIdReturnsChrnInRecordedOrderAndDrainsSevenResultBytes()
    {
        var machine = CreateMachine();
        foreach (byte id in new byte[] { 0xC3, 0xC1, 0xC3 })
        {
            WriteCommand(machine, 0x4A, 0);
            // Any write during the result phase must leave the existing seven bytes intact.
            machine.DebugWritePort(DataPort, 0x08);
            Assert.Equal(new byte[] { 0, 0, 0, 0, 0, id, 2 }, ReadResult(machine));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void ReadDataStartsAboveEotAndReportsTheSelectedUnit(byte unit)
    {
        var machine = CreateMachine();
        WriteCommand(machine, 0x46, unit, 0, 0, 0xC3, 2, 0xC1, 0x2A, 0xFF);
        AssertPayload(machine, 0xA5);
        Assert.Equal(new byte[] { (byte)(0x40 | unit), 4, 0, 0, 0, 0xC4, 2 }, ReadResult(machine));
    }

    [Theory]
    [InlineData(0xC3, 1, 0, 0)]
    [InlineData(0xC3, 2, 0x40, 4)]
    [InlineData(0xC2, 2, 0x40, 4)]
    public void ReadTrackCountsPhysicalRecordsEvenWhenIdsDoNotMatch(byte start, byte count, byte st0, byte st1)
    {
        var machine = CreateMachine();
        WriteCommand(machine, 0x4A, 0);
        Assert.Equal(0xC3, ReadResult(machine)[5]);
        WriteCommand(machine, 0x42, 0, 0, 0, start, 2, count, 0x2A, 0xFF);
        AssertPayload(machine, 0xA5);
        if (count == 2)
            AssertPayload(machine, 0x5A);
        Assert.Equal(new byte[] { st0, st1, 0, 0, 0, (byte)(start + count), 2 }, ReadResult(machine));
    }

    private static void AssertPayload(SpectrumMachine machine, byte marker)
    {
        for (int i = 0; i < 512; i++)
        {
            Assert.Equal(0xF0, machine.DebugReadPort(StatusPort));
            Assert.Equal((byte)(marker ^ i), machine.DebugReadPort(DataPort));
        }
    }

    [Theory]
    [InlineData(0xC3, 0xC3, 0xA5, 0x80, 0xC3)]
    [InlineData(0xC1, 0xC1, 0x5A, 0x80, 0xC1)]
    [InlineData(0xC1, 0xC3, 0x5A, 0x04, 0xC2)]
    public void ReadDataTransfersExactPayloadThenReportsEndOrFirstMissingId(
        byte first, byte last, byte marker, byte st1, byte resultId)
    {
        var machine = CreateMachine();
        WriteCommand(machine, 0x46, 0, 0, 0, first, 2, last, 0x2A, 0xFF);
        AssertPayload(machine, marker);
        Assert.Equal(new byte[] { 0x40, st1, 0, 0, 0, resultId, 2 }, ReadResult(machine));
    }

    [Theory]
    [InlineData(0, 0, 0, 0xC2, 2)] // Missing sector.
    [InlineData(0, 0, 1, 0xC3, 2)] // Wrong logical head.
    [InlineData(0, 0, 0, 0xC3, 1)] // Wrong sector size code.
    public void ReadDataOnFormattedHeadWithoutMatchingIdReportsNoData(
        byte unit, byte cylinder, byte head, byte sector, byte size)
    {
        var machine = CreateMachine();
        WriteCommand(machine, 0x46, unit, cylinder, head, sector, size, sector, 0x2A, 0xFF);
        Assert.Equal(new byte[] { 0x40, 4, 0, cylinder, head, sector, size }, ReadResult(machine));
    }

    [Theory]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    [InlineData(true, true, 1)]
    [InlineData(true, true, 3)]
    public void ReadDataWithNoReadyDriveEntersResultWithoutTransferringData(bool mounted, bool motor, byte unit)
    {
        var machine = CreateMachine();
        if (!mounted)
            machine.EjectDisk();
        machine.DebugWritePort(MotorPort, motor ? (byte)8 : (byte)0);
        WriteCommand(machine, 0x46, unit, 0, 0, 0xC3, 2, 0xC3, 0x2A, 0xFF);
        byte[] result = ReadResult(machine);
        Assert.Equal((byte)(0x48 | unit), result[0]);
        Assert.Equal(new byte[] { 0, 0, 0xC3, 2 }, result[3..]);
    }

    [Fact]
    public void EmptyHeadAndWrongCylinderReturnNoPayload()
    {
        var machine = CreateMachine();
        WriteCommand(machine, 0x4A, 4);
        Assert.Equal(4, ReadResult(machine)[0] & 7);
        WriteCommand(machine, 0x46, 0, 1, 0, 0xC3, 2, 0xC3, 0x2A, 0xFF);
        Assert.Equal(4, ReadResult(machine)[1] & 4);
    }

    [Theory]
    [InlineData(false, 0x0242)]
    [InlineData(true, 0x5C7C)]
    public void LegacyOversizedMfmSectorTransfersOneRevolutionAndWraps(bool deleted, int storedCrc)
    {
        var machine = CreateMachine();
        byte[] payload = Enumerable.Range(0, 6144).Select(i => (byte)(i * 73 + 11 + (i >> 8))).ToArray();
        var disk = MakeOversizedDisk(payload, deleted);
        Assert.Equal(payload, Assert.Single(disk.GetTrack(0, 0)).Data);
        machine.InsertDisk(disk, "oversized.dsk");
        WriteCommand(machine, 0x4A, 0);
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0, 0x51, 6 }, ReadResult(machine));
        WriteCommand(machine, deleted ? (byte)0x4C : (byte)0x46, 0, 0, 0, 0x51, 6, 0x51, 0x2A, 0xFF);

        byte[] expected = [
            .. payload, (byte)(storedCrc >> 8), (byte)storedCrc,
            .. Enumerable.Repeat((byte)0x4E, 44), .. new byte[12],
            0xA1, 0xA1, 0xA1, 0xFE, 0, 0, 0x51, 6, 0x84, 0x54,
            .. Enumerable.Repeat((byte)0x4E, 22), .. new byte[12],
            0xA1, 0xA1, 0xA1, deleted ? (byte)0xF8 : (byte)0xFB,
            .. payload[..1942]
        ];
        Assert.Equal(8192, expected.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            if (i == 6150)
            {
                byte[] saved = machine.CapturePersistentState();
                machine = CreateMachine();
                machine.RestorePersistentState(saved, MakeOversizedDisk(payload, deleted));
            }
            Assert.Equal(0xF0, machine.DebugReadPort(StatusPort));
            Assert.Equal(expected[i], machine.DebugReadPort(DataPort));
        }
        Assert.Equal(new byte[] { 0x40, 0x20, 0x20, 0, 0, 0x51, 6 }, ReadResult(machine));
    }

    [Fact]
    public void ArbitrarilyShortSectorDoesNotGetAReconstructedTrack()
    {
        var machine = CreateMachine();
        machine.InsertDisk(MakeOversizedDisk(new byte[6143], false), "short.dsk");
        WriteCommand(machine, 0x46, 0, 0, 0, 0x51, 6, 0x51, 0x2A, 0xFF);
        Assert.Equal(new byte[] { 0x40, 0x04, 0, 0, 0, 0x51, 6 }, ReadResult(machine));
    }

    private static DskImage MakeOversizedDisk(byte[] payload, bool deleted)
    {
        byte[] image = new byte[512 + ((payload.Length + 255) & ~255)];
        "EXTENDED CPC DSK File\r\nDisk-Info\r\n"u8.CopyTo(image);
        image[48] = image[49] = 1;
        image[52] = (byte)(image.Length / 256 - 1);
        "Track-Info\r\n"u8.CopyTo(image.AsSpan(256));
        image[256 + 19] = 2;
        image[256 + 20] = 6;
        image[256 + 21] = 1;
        byte[] id = [0, 0, 0x51, 6, 0x20, deleted ? (byte)0x60 : (byte)0x20,
            (byte)payload.Length, (byte)(payload.Length >> 8)];
        id.CopyTo(image, 256 + 24);
        payload.CopyTo(image, 512);
        return DskImage.Parse(image);
    }

    [Fact]
    public void OriginalPlus3DosInterpretsTheDisputedResults()
    {
        var machine = CreateMachine();
        WriteCommand(machine, 0x46, 0, 0, 0, 0xC3, 2, 0xC3, 0x2A, 0xFF);
        for (int i = 0; i < 512; i++)
            machine.DebugReadPort(DataPort);
        byte[] endOfTrack = ReadResult(machine);

        WriteCommand(machine, 0x4A, 4);
        byte[] blankHead = ReadResult(machine);

        machine.EjectDisk();
        WriteCommand(machine, 0x46, 0, 0, 0, 0xC3, 2, 0xC3, 0x2A, 0xFF);
        byte[] notReady = ReadResult(machine);

        CheckRomResult(0, endOfTrack, true);
        CheckRomResult(0, [0, 0, 0, 0, 0, 0xC3, 2], true);
        CheckRomResult(4, blankHead, false, 5);
        CheckRomResult(4, [4, 4, 0, 0, 0, 0, 0], true);
        CheckRomResult(0, notReady, false, 0);
        CheckRomResult(0, [0x48, 0, 0, 0, 0, 0xC3, 2], false, 0);

        void CheckRomResult(byte unit, byte[] result, bool success, byte? error = null)
        {
            const ushort resultBuffer = 0x8100, stack = 0x8200, returnAddress = 0x9000;
            machine.DebugWritePort(MotorPort, 4);
            Assert.Equal(2, machine.CurrentRomBank);
            for (int i = 0; i < result.Length; i++)
                machine.PokeMemory((ushort)(resultBuffer + i), result[i]);
            machine.PokeMemory(stack, (byte)(returnAddress & 0xFF));
            machine.PokeMemory(stack + 1, returnAddress >> 8);
            machine.Cpu.Regs.HL = resultBuffer - 1;
            machine.Cpu.Regs.C = unit;
            machine.Cpu.Regs.SP = stack;
            // Stock +3DOS ROM 4.0 result decoder: HL points one byte before ST0.
            machine.Cpu.Regs.PC = 0x204A;
            for (int instruction = 0; instruction < 32 && machine.Cpu.Regs.PC != returnAddress; instruction++)
                machine.Cpu.Step();
            Assert.Equal(returnAddress, machine.Cpu.Regs.PC);
            Assert.Equal(success, (machine.Cpu.Regs.F & 1) != 0);
            if (error.HasValue)
                Assert.Equal(error.Value, machine.Cpu.Regs.A);
        }
    }

    private static void WriteCommand(SpectrumMachine machine, params byte[] command)
    {
        for (int i = 0; i < command.Length; i++)
        {
            Assert.Equal(i == 0 ? 0x80 : 0x90, machine.DebugReadPort(StatusPort));
            machine.DebugWritePort(DataPort, command[i]);
        }
    }

    private byte[] ReadResult(SpectrumMachine machine)
    {
        byte[] result = new byte[7];
        for (int i = 0; i < result.Length; i++)
        {
            Assert.Equal(0xD0, machine.DebugReadPort(StatusPort));
            result[i] = machine.DebugReadPort(DataPort);
        }
        Assert.Equal(0x80, machine.DebugReadPort(StatusPort));
        trace.WriteLine($"ST0 ST1 ST2 C H R N: {Convert.ToHexString(result)}");
        return result;
    }

    private static SpectrumMachine CreateMachine()
    {
        string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
        var machine = new SpectrumMachine(SpectrumRomSet.BundledPlus3(roms));
        byte[] image = new byte[1536];
        "EXTENDED CPC DSK File\r\nDisk-Info\r\n"u8.CopyTo(image);
        image[48] = 1;
        image[49] = 2;
        image[52] = 5;
        "Track-Info\r\n"u8.CopyTo(image.AsSpan(256));
        image[256 + 20] = 2;
        image[256 + 21] = 2;
        WriteSector(0, 0xC3, 0xA5);
        WriteSector(1, 0xC1, 0x5A);
        machine.InsertDisk(DskImage.Parse(image), "controller-reference.dsk");
        machine.DebugWritePort(MotorPort, 8);
        return machine;

        void WriteSector(int index, byte id, byte marker)
        {
            int descriptor = 256 + 24 + index * 8;
            image[descriptor + 2] = id;
            image[descriptor + 3] = 2;
            image[descriptor + 7] = 2;
            for (int i = 0; i < 512; i++)
                image[512 + index * 512 + i] = (byte)(marker ^ i);
        }
    }
}
