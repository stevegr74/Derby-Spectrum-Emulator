using Derby.Disk;
using Xunit;

namespace Derby.Tests;

public sealed class Plus3DiskTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DskParserReadsSectorAndRejectsTruncatedTrack(bool extended)
    {
        byte[] bytes = BuildImage(extended);
        DskImage image = DskImage.Parse(bytes);
        DskImage.Sector sector = Assert.Single(image.GetTrack(0, 0));
        Assert.Equal(1, sector.R);
        Assert.All(sector.Data, value => Assert.Equal((byte)0xA5, value));
        Assert.Throws<InvalidDataException>(() => DskImage.Parse(bytes.AsSpan(0, bytes.Length - 1)));
    }

    [Fact]
    public void ExtendedImagePreservesSparseTracksAndIdOnlySectors()
    {
        byte[] bytes = BuildImage(true);
        bytes[48] = 2;
        bytes[52] = 0;
        bytes[53] = 2;
        bytes[256 + 24 + 3] = 0x0F;
        bytes[256 + 24 + 6] = 0;

        DskImage image = DskImage.Parse(bytes);
        Assert.Empty(image.GetTrack(0, 0));
        DskImage.Sector sector = Assert.Single(image.GetTrack(1, 0));
        Assert.Equal(0x0F, sector.N);
        Assert.Empty(sector.Data);
    }

    [Fact]
    public void Plus3ReadsSectorsRejectsWritesAndSwapsWithoutReset()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "ROMs");
        var machine = new SpectrumMachine(SpectrumRomSet.BundledPlus3(folder));
        var plus2A = new SpectrumMachine(SpectrumRomSet.BundledPlus2A(folder));
        DskImage disk = DskImage.Parse(BuildImage(true));
        Assert.Throws<InvalidOperationException>(() => plus2A.InsertDisk(disk, "same-roms.dsk"));
        Assert.False(plus2A.HasPlus3DiskDrive);

        machine.PokeMemory(0x8000, 0x42);
        machine.Cpu.Regs.PC = 0x8100;
        machine.InsertDisk(disk, "test.dsk");
        machine.DebugWritePort(0x7FFD, 0x20);
        machine.DebugWritePort(0x1FFD, 8);
        Assert.True(machine.PagingLocked);
        Assert.Equal(0x80, machine.DebugReadPort(0x2FFD));
        WriteCommand(machine, [0x46, 0, 0, 0, 1, 0, 1, 0x2A, 128]);
        Assert.Equal(0xF0, machine.DebugReadPort(0x2FFD));
        for (int i = 0; i < 128; i++)
            Assert.Equal(0xA5, machine.DebugReadPort(0x3FFD));
        Assert.Equal(0xD0, machine.DebugReadPort(0x2FFD));
        Assert.Equal(new byte[] { 0x40, 0x80, 0, 0, 0, 1, 0 }, ReadResult(machine));
        Assert.True(machine.IsDiskAccessActive);

        WriteCommand(machine, [0x45, 0, 0, 0, 1, 0, 1, 0x2A, 128]);
        Assert.Equal(0x02, ReadResult(machine)[1]);
        machine.InsertDisk(disk, "replacement.dsk");
        Assert.Equal("replacement.dsk", machine.MountedDiskName);
        machine.EjectDisk();
        Assert.Null(machine.MountedDiskName);
        Assert.False(machine.IsDiskAccessActive);
        Assert.Equal(0x8100, machine.Cpu.Regs.PC);
        Assert.Equal(0x42, machine.PeekMemory(0x8000));
    }

    private static void WriteCommand(SpectrumMachine machine, byte[] command)
    {
        foreach (byte value in command)
            machine.DebugWritePort(0x3FFD, value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyDriveQuickStateRestoresPagingAndPendingControllerState(bool persistent)
    {
        var romSet = SpectrumRomSet.BundledPlus3(Path.Combine(AppContext.BaseDirectory, "ROMs"));
        var source = new SpectrumMachine(romSet);
        source.Cpu.Regs.PC = 0x8123;
        source.DebugWritePort(0x1FFD, 0x0F); // Motor on, all-RAM layout 4/7/6/3.
        source.PokeMemory(0x8123, 0xA5);
        WriteCommand(source, [0x0F, 0, 12]); // Complete a seek, leaving its interrupt queued.
        WriteCommand(source, [0x04]); // Save halfway through Sense Drive Status.

        SpectrumMachine target;
        if (persistent)
        {
            target = new SpectrumMachine(romSet);
            target.RestorePersistentState(source.CapturePersistentState());
        }
        else
        {
            var state = source.CaptureQuickState();
            target = source;
            target.Reset();
            target.RestoreQuickState(state);
        }

        Assert.True(target.HasPlus3DiskDrive);
        Assert.False(target.HasMountedPlus3Disk);
        Assert.Equal(0x8123, target.Cpu.Regs.PC);
        Assert.Equal(0xA5, target.PeekMemory(0x8123));
        Assert.Equal(0xA5, target.PeekRamBank(6, 0x0123));
        Assert.Equal(0x90, target.DebugReadPort(0x2FFD));
        WriteCommand(target, [0]);
        Assert.Equal(0xD0, target.DebugReadPort(0x2FFD));
        Assert.Equal(0, target.DebugReadPort(0x3FFD));
        WriteCommand(target, [0x08]);
        Assert.Equal(0x20, target.DebugReadPort(0x3FFD));

        // A second save halfway through the result must not repeat the first byte.
        if (persistent)
            target.RestorePersistentState(target.CapturePersistentState());
        else
            target.RestoreQuickState(target.CaptureQuickState());
        Assert.Equal(12, target.DebugReadPort(0x3FFD));
        Assert.Equal(0x80, target.DebugReadPort(0x2FFD));
        target.InsertDisk(DskImage.Parse(BuildImage(true)), "controller-test.dsk");
        WriteCommand(target, [0x04, 0]);
        Assert.Equal(0x60, target.DebugReadPort(0x3FFD)); // Restored motor is still on.
    }

    [Theory]
    [InlineData(false, false, 17)]
    [InlineData(false, false, 145)]
    [InlineData(false, true, 17)]
    [InlineData(true, false, 17)]
    [InlineData(true, false, 145)]
    [InlineData(true, true, 17)]
    public void MountedPlus3QuickStateRestoresTheTransferAndNextWeakSample(bool persistent, bool weakSector, int firstRead)
    {
        var romSet = SpectrumRomSet.BundledPlus3(Path.Combine(AppContext.BaseDirectory, "ROMs"));
        byte[] bytes = BuildImage(true);
        if (weakSector)
        {
            bytes[256 + 24 + 5] = 0x20;
            bytes[256 + 24 + 6] = 0;
            bytes[256 + 24 + 7] = 1;
        }
        else
        {
            bytes[256 + 21] = 2;
            new byte[] { 0, 0, 2, 0, 0, 0, 128, 0 }.CopyTo(bytes, 256 + 32);
        }
        for (int i = 0; i < 256; i++)
            bytes[512 + i] = (byte)i;

        var source = new SpectrumMachine(romSet);
        source.InsertDisk(DskImage.Parse(bytes), "mounted.dsk");
        source.DebugWritePort(0x1FFD, 8);
        byte[] command = [0x46, 0, 0, 0, 1, 0, (byte)(weakSector ? 1 : 2), 0x2A, 128];
        WriteCommand(source, command);
        for (int i = 0; i < firstRead; i++)
            Assert.Equal(i, source.DebugReadPort(0x3FFD));
        var live = source.CaptureQuickState();
        byte[] saved = source.CapturePersistentState();
        int total = weakSector ? 128 : 256;
        byte[] expected = Drain(source);

        SpectrumMachine target;
        if (persistent)
        {
            target = new SpectrumMachine(romSet);
            target.RestorePersistentState(saved, DskImage.Parse(bytes));
        }
        else
        {
            target = source;
            target.EjectDisk();
            target.RestoreQuickState(live);
            Assert.Equal("mounted.dsk", target.MountedDiskName);
        }
        Assert.Equal(DskImage.Parse(bytes).Sha256, target.MountedPlus3Disk?.Sha256);
        Assert.Equal(0xF0, target.DebugReadPort(0x2FFD));
        Assert.Equal(expected, Drain(target));

        byte[] Drain(SpectrumMachine machine)
        {
            byte[] rest = Enumerable.Range(firstRead, total - firstRead).Select(i =>
            {
                byte actual = machine.DebugReadPort(0x3FFD);
                Assert.Equal(i, actual);
                return actual;
            }).ToArray();
            Assert.Equal(0xD0, machine.DebugReadPort(0x2FFD));
            byte[] result = ReadResult(machine);
            Assert.Equal(0x80, machine.DebugReadPort(0x2FFD));
            if (weakSector)
            {
                WriteCommand(machine, command);
                Assert.Equal(128, machine.DebugReadPort(0x3FFD));
            }
            return [.. rest, .. result];
        }
    }

    [Fact]
    public void MountedPlus3QuickStateRejectsMissingOrWrongImagesBeforeReset()
    {
        var machine = new SpectrumMachine(SpectrumRomSet.BundledPlus3(Path.Combine(AppContext.BaseDirectory, "ROMs")));
        byte[] empty = machine.CapturePersistentState();
        machine.InsertDisk(DskImage.Parse(BuildImage(true)), "saved.dsk");
        byte[] saved = machine.CapturePersistentState();
        byte[] otherBytes = BuildImage(true);
        otherBytes[^1] ^= 1;
        DskImage other = DskImage.Parse(otherBytes);
        machine.InsertDisk(other, "other.dsk");
        machine.Cpu.Regs.PC = 0x8123;
        WriteCommand(machine, [0x04]);

        Assert.Throws<InvalidDataException>(() => machine.RestorePersistentState(saved));
        Assert.Throws<InvalidDataException>(() => machine.RestorePersistentState(saved, other));
        Assert.Same(other, machine.MountedPlus3Disk);
        Assert.Equal("other.dsk", machine.MountedDiskName);
        Assert.Equal(0x8123, machine.Cpu.Regs.PC);
        Assert.Equal(0x90, machine.DebugReadPort(0x2FFD));

        machine.RestorePersistentState(empty);
        Assert.False(machine.HasMountedPlus3Disk);
    }

    [Fact]
    public void TruncatedPlus3DriveStateIsRejectedBeforeReset()
    {
        var machine = new SpectrumMachine(SpectrumRomSet.BundledPlus3(Path.Combine(AppContext.BaseDirectory, "ROMs")));
        byte[] saved = machine.CapturePersistentState();
        machine.Cpu.Regs.PC = 0x8123;
        WriteCommand(machine, [0x04]);

        Assert.Throws<InvalidDataException>(() => machine.RestorePersistentState(saved[..^1]));
        Assert.Equal(0x8123, machine.Cpu.Regs.PC);
        Assert.Equal(0x90, machine.DebugReadPort(0x2FFD));
    }

    [Theory]
    [InlineData(0x20, 0x5A)]
    [InlineData(0, 0xA5)]
    public void ExtendedDiskCyclesStoredCrcErrorSamplesButNotOrdinaryLongData(byte st2, byte secondSample)
    {
        byte[] bytes = BuildImage(true);
        bytes[256 + 24 + 4] = st2;
        bytes[256 + 24 + 5] = st2;
        bytes[256 + 24 + 6] = 0;
        bytes[256 + 24 + 7] = 1;
        bytes.AsSpan(640, 128).Fill(0x5A);
        DskImage disk = DskImage.Parse(bytes);
        var controller = new Plus3DiskController();
        controller.SetDisk(disk);
        controller.MotorOn = true;

        void Read(byte expected)
        {
            foreach (byte value in new byte[] { 0x46, 0, 0, 0, 1, 0, 1, 0x2A, 128 })
                controller.WriteData(value, 0);
            Assert.Equal(0xF0, controller.Status);
            for (int i = 0; i < 128; i++)
                Assert.Equal(expected, controller.ReadData(0));
            Assert.Equal(0xD0, controller.Status);
            byte[] result = Enumerable.Range(0, 7).Select(_ => controller.ReadData(0)).ToArray();
            Assert.Equal(st2, result[2]);
        }

        Read(0xA5);
        Read(secondSample);
        Read(0xA5);
        controller.SetDisk(disk);
        Read(0xA5);
    }

    private static byte[] ReadResult(SpectrumMachine machine) =>
        Enumerable.Range(0, 7).Select(_ => machine.DebugReadPort(0x3FFD)).ToArray();

    [Theory]
    [InlineData(true, 0x20, 512, 0xA4)]
    [InlineData(false, 0x20, 512, 0xA5)]
    [InlineData(true, 0, 512, 0xA5)]
    [InlineData(true, 0x20, 1024, 0x5A)]
    public void LegacyWeakSectorPreservesStatusAndPrefersRecordedSamples(
        bool hasSignature, byte error, int size, byte secondReadLastByte)
    {
        int trackSize = 256 + 8 * 512 + size;
        byte[] data = BuildImage(true);
        Array.Resize(ref data, 256 + trackSize);
        data[52] = (byte)(trackSize / 256);
        data[276] = 2;
        data[277] = 9;
        for (int i = 0; i < 9; i++)
        {
            int id = 280 + 8 * i;
            data[id + 2] = (byte)(i + 1);
            data[id + 3] = 2;
            data[id + 6] = 0;
            data[id + 7] = (byte)(i == 1 ? size / 256 : 2);
        }
        if (hasSignature)
            "SPEEDLOCK +3 DISC"u8.CopyTo(data.AsSpan(816));
        data[292] = data[293] = error;
        data.AsSpan(1024, 512).Fill(0xA5);
        if (size == 1024)
            data.AsSpan(1536, 512).Fill(0x5A);

        var disk = DskImage.Parse(data);
        var controller = new Plus3DiskController();
        controller.SetDisk(disk);
        controller.MotorOn = true;

        void Read(byte last)
        {
            foreach (byte value in new byte[] { 0x46, 0, 0, 0, 2, 2, 2, 0x2A, 0xFF })
                controller.WriteData(value, 0);
            Assert.Equal(0xF0, controller.Status);
            for (int i = 0; i < 511; i++)
                Assert.Equal(last == 0x5A ? 0x5A : 0xA5, controller.ReadData(0));
            Assert.Equal(last, controller.ReadData(0));
            Assert.Equal(0xD0, controller.Status);
            byte[] result = Enumerable.Range(0, 7).Select(_ => controller.ReadData(0)).ToArray();
            Assert.Equal(error == 0 ? 0x80 : error, result[1]);
            Assert.Equal(error, result[2]);
        }

        Read(0xA5);
        var saved = controller.CaptureCommands();
        var drive = controller.CaptureMountedDrive()!;
        Read(secondReadLastByte);
        Read(0xA5);
        controller.RestoreCommands(saved);
        controller.RestoreMountedDrive(drive);
        Read(secondReadLastByte);
        Assert.Equal(size, disk.GetTrack(0, 0)[1].Data.Length);
        Assert.Equal(0xA5, disk.GetTrack(0, 0)[1].Data[511]);
    }

    private static byte[] BuildImage(bool extended)
    {
        byte[] data = new byte[768];
        if (extended)
            "EXTENDED CPC DSK File\r\nDisk-Info\r\n"u8.CopyTo(data);
        else
            "MV - CPCEMU Disk-File\r\nDisk-Info\r\n"u8.CopyTo(data);
        data[48] = 1;
        data[49] = 1;
        data[51] = 2;
        data[52] = 2;
        "Track-Info\r\n"u8.CopyTo(data.AsSpan(256));
        data[256 + 21] = 1;
        data[256 + 24 + 2] = 1;
        data[256 + 24 + 6] = 128;
        data.AsSpan(512, 128).Fill(0xA5);
        return data;
    }
}
