using Derby.Disk;
using Xunit;

namespace Derby.Tests;

public sealed class PlusDControllerReferenceTests
{
    private const ushort Control = 0xEF, Status = 0xE3, Track = 0xEB, Sector = 0xF3, Data = 0xFB;
    private const int Busy = 1, DataRequest = 2, RecordNotFound = 0x10, WriteProtect = 0x40;

    [Theory]
    [InlineData(false, 112)]
    [InlineData(true, 113)]
    public void TimelyMfmReadsMatchTheReferenceCadenceAndMgtSectorOrder(bool is128K, ulong expectedTicks)
    {
        var machine = CreateMachine(is128K);
        // 250000 bits/second at 8 bits per data byte is 32 us per byte.
        Assert.Equal(expectedTicks, (ulong)machine.CurrentCpuClockHz * 32 / 1_000_000);
        machine.InsertPlusDDisk(BuildImage(0xA7), "reference.mgt");
        machine.DebugWritePort(Control, 0x81); // Drive 1, side 1.
        machine.DebugWritePort(Data, 2);
        machine.DebugWritePort(Status, 0x10); // Seek.
        Assert.Equal(2, machine.DebugReadPort(Track));
        machine.DebugWritePort(Sector, 7);
        machine.DebugWritePort(Status, 0x80);
        ulong start = machine.Cpu.TStates;
        for (int i = 0; i < MgtImage.SectorSize; i++)
        {
            machine.Cpu.AddTStates(expectedTicks - 1);
            Assert.Equal(Busy, machine.DebugReadPort(Status) & (Busy | DataRequest));
            machine.Cpu.AddTStates(1);
            Assert.Equal(Busy | DataRequest, machine.DebugReadPort(Status) & (Busy | DataRequest));
            Assert.Equal((byte)(0xA7 ^ i), machine.DebugReadPort(Data));
            Assert.Equal(0, machine.DebugReadPort(Status) & DataRequest);
        }
        Assert.Equal(0, machine.DebugReadPort(Status) & (Busy | RecordNotFound));
        Assert.Equal(expectedTicks * 512, machine.Cpu.TStates - start);
    }

    [Fact]
    public void SyntheticIndexRepeatsAt300RpmIn48kAndReadErrorsDoNotRequestData()
    {
        var machine = CreateMachine(is128K: false);
        machine.InsertPlusDDisk(BuildImage(0xA7), "reference.mgt");
        machine.DebugWritePort(Control, 1);
        machine.DebugWritePort(Status, 0x00); // Restore, Type I status: bit 1 is INDEX.
        Assert.Equal(2, machine.DebugReadPort(Status) & 2);
        machine.Cpu.AddTStates(14_000 - 1); // Derby uses a 4 ms synthetic pulse.
        Assert.Equal(2, machine.DebugReadPort(Status) & 2);
        machine.Cpu.AddTStates(1);
        Assert.Equal(0, machine.DebugReadPort(Status) & 2);
        machine.Cpu.AddTStates(700_000 - 14_000 - 1); // 200 ms at 3.5 MHz.
        Assert.Equal(0, machine.DebugReadPort(Status) & 2);
        machine.Cpu.AddTStates(1);
        Assert.Equal(2, machine.DebugReadPort(Status) & 2);

        machine.DebugWritePort(Sector, 11);
        machine.DebugWritePort(Status, 0x80);
        Assert.Equal(RecordNotFound, machine.DebugReadPort(Status) & (RecordNotFound | Busy | DataRequest));
        machine.DebugWritePort(Status, 0xA0);
        Assert.Equal(WriteProtect, machine.DebugReadPort(Status) & (WriteProtect | Busy | DataRequest));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwapAbortsOldTransferAndRestoreResumesTheOriginalByte(bool persistent)
    {
        var machine = CreateMachine(is128K: true);
        var first = BuildImage(0xA7);
        var second = BuildImage(0x52);
        machine.InsertPlusDDisk(first, "first.mgt");
        machine.DebugWritePort(Control, 0x81);
        machine.DebugWritePort(Data, 2);
        machine.DebugWritePort(Status, 0x10);
        StartRead();
        Assert.Equal(0xA7, NextByte());
        machine.Cpu.AddTStates(112);
        var live = machine.CaptureQuickState();
        byte[] saved = machine.CapturePersistentState();

        ulong ticks = machine.Cpu.TStates;
        ushort pc = machine.Cpu.Regs.PC;
        machine.InsertPlusDDisk(second, "second.mgt");
        Assert.Equal(ticks, machine.Cpu.TStates);
        Assert.Equal(pc, machine.Cpu.Regs.PC);
        Assert.Equal(0, machine.DebugReadPort(Status) & (Busy | DataRequest));
        StartRead();
        Assert.Equal(0x52, NextByte());

        if (persistent)
        {
            machine = CreateMachine(is128K: true);
            byte[] firmware = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "ROMs", "plusd.rom"));
            Assert.Throws<InvalidDataException>(() => machine.RestorePersistentState(saved, plusDFirmware: firmware, plusDDisk: second));
            machine.RestorePersistentState(saved, plusDFirmware: firmware, plusDDisk: first);
        }
        else
            machine.RestoreQuickState(live);

        Assert.Equal(ticks, machine.Cpu.TStates);
        Assert.Equal(Busy, machine.DebugReadPort(Status) & (Busy | DataRequest));
        machine.Cpu.AddTStates(1);
        Assert.Equal(Busy | DataRequest, machine.DebugReadPort(Status) & (Busy | DataRequest));
        Assert.Equal(0xA6, machine.DebugReadPort(Data));

        void StartRead()
        {
            machine.DebugWritePort(Sector, 7);
            machine.DebugWritePort(Status, 0x80);
        }

        byte NextByte()
        {
            machine.Cpu.AddTStates(113);
            return machine.DebugReadPort(Data);
        }
    }

    private static SpectrumMachine CreateMachine(bool is128K)
    {
        string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
        var machine = new SpectrumMachine(is128K ? SpectrumRomSet.Bundled128K(roms) : SpectrumRomSet.Bundled48K(roms));
        machine.AttachPlusD(File.ReadAllBytes(Path.Combine(roms, "plusd.rom")));
        return machine;
    }

    private static MgtImage BuildImage(byte marker)
    {
        byte[] bytes = new byte[MgtImage.ImageSize];
        const int offset = (2 * 2 + 1) * (10 * 512) + (7 - 1) * 512;
        for (int i = 0; i < 512; i++)
            bytes[offset + i] = (byte)(marker ^ i);
        return MgtImage.Parse(bytes);
    }
}
