using Xunit;

namespace Derby.Tests;

public sealed class AsicContentionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpcodeFetch_MatchesTheAsicWaitPatternAndLineBoundaries(bool plus3)
    {
        SpectrumMachine machine = CreateMachine(plus3);
        machine.PokeMemory(0x4000, 0x00); // NOP

        int[] firstWaits = [0, 1, 0, 7, 6, 5, 4, 3, 2, 1, 0, 7];
        for (int index = 0; index < firstWaits.Length; index++)
            Assert.Equal(4UL + (ulong)firstWaits[index], ExecuteAt(machine, 0x4000, 14360 + index));

        Assert.Equal(11UL, ExecuteAt(machine, 0x4000, 14483));
        Assert.Equal(5UL, ExecuteAt(machine, 0x4000, 14489));
        Assert.Equal(4UL, ExecuteAt(machine, 0x4000, 14490));
        Assert.Equal(4UL, ExecuteAt(machine, 0x4000, 14588));
        Assert.Equal(5UL, ExecuteAt(machine, 0x4000, 14589));
        Assert.Equal(11UL, ExecuteAt(machine, 0x4000, 14363 + 191 * 228));
        Assert.Equal(4UL, ExecuteAt(machine, 0x4000, 14363 + 192 * 228));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MemoryWaits_FollowThePhysicalBankInNormalAndAllRamPaging(bool plus3)
    {
        SpectrumMachine machine = CreateMachine(plus3);
        for (byte bank = 0; bank < 8; bank++)
        {
            machine.DebugWritePort(0x7FFD, bank);
            machine.PokeMemory(0xC000, 0x00);
            Assert.Equal(bank < 4 ? 4UL : 11UL, ExecuteAt(machine, 0xC000, 14363));
        }

        byte[] allRamModes = [1, 3, 5, 7];
        int[] contendedSlots = [0, 4, 3, 3];
        for (int mode = 0; mode < allRamModes.Length; mode++)
        {
            machine.DebugWritePort(0x1FFD, allRamModes[mode]);
            for (int slot = 0; slot < 4; slot++)
            {
                ushort address = (ushort)(slot * 0x4000);
                machine.PokeMemory(address, 0x00);
                Assert.Equal(slot < contendedSlots[mode] ? 11UL : 4UL, ExecuteAt(machine, address, 14363));
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyMemoryRequestsIncurContention(bool plus3)
    {
        SpectrumMachine machine = CreateMachine(plus3);
        machine.PokeMemory(0x8000, 0x7E); // LD A,(HL)
        machine.PokeMemory(0x8001, 0x77); // LD (HL),A
        machine.PokeMemory(0x8002, 0x23); // INC HL (internal cycles put I:R on the bus)
        machine.PokeMemory(0x8003, 0xED); // IN A,(C)
        machine.PokeMemory(0x8004, 0x78);
        machine.PokeMemory(0x8005, 0xED); // OUT (C),A
        machine.PokeMemory(0x8006, 0x79);
        machine.Cpu.Regs.HL = 0x4000;
        machine.Cpu.Regs.I = 0x40;

        Assert.Equal(14UL, ExecuteAt(machine, 0x8000, 14363 - 4));
        Assert.Equal(14UL, ExecuteAt(machine, 0x8001, 14363 - 4));
        Assert.Equal(6UL, ExecuteAt(machine, 0x8002, 14363 - 4));

        ushort[] ports = [0x40FE, 0x40FF, 0x00FE, 0x00FF];
        foreach (ushort port in ports)
        {
            machine.Cpu.Regs.BC = port;
            Assert.Equal(12UL, ExecuteAt(machine, 0x8003, 14363 - 8));
            Assert.Equal(12UL, ExecuteAt(machine, 0x8005, 14363 - 8));
        }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void FrameInterrupt_WindowDoesNotSlideWithInstructionOvershoot(bool plus3, bool beforeEnd)
    {
        SpectrumMachine machine = CreateMachine(plus3);
        machine.PokeMemory(0x9000, 0x00); // NOP
        machine.PokeMemory(0x9001, 0x03); // INC BC (6T)
        ExecuteAt(machine, 0x9000, machine.FrameTStates - (beforeEnd ? 1 : 2));
        ulong edge = (ulong)machine.FrameTStates;

        while (machine.Cpu.TStates < edge + (beforeEnd ? 31UL : 26UL))
        {
            machine.Cpu.Regs.PC = 0x9000;
            machine.ExecuteTimeSlice(1, out _);
        }

        if (!beforeEnd)
        {
            machine.Cpu.Regs.PC = 0x9001;
            machine.ExecuteTimeSlice(1, out _);
        }

        Assert.Equal(edge + (beforeEnd ? 31UL : 32UL), machine.Cpu.TStates);
        machine.Cpu.Regs.PC = 0x9000;
        machine.Cpu.Regs.SP = 0xA000;
        machine.Cpu.RestoreInterruptState(iff1: true, iff2: true, interruptMode: 1);
        machine.ExecuteTimeSlice(1, out _);

        Assert.Equal(beforeEnd ? (ushort)0x0038 : (ushort)0x9001, machine.Cpu.Regs.PC);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrameInterrupt_WakesHaltAfterItsFetchCrossesTheFrameEdge(bool plus3)
    {
        SpectrumMachine machine = CreateMachine(plus3);
        machine.PokeMemory(0x9000, 0x76); // HALT
        machine.Cpu.Regs.SP = 0xA000;
        machine.Cpu.RestoreInterruptState(iff1: true, iff2: true, interruptMode: 1);
        ExecuteAt(machine, 0x9000, machine.FrameTStates - 6);

        machine.ExecuteTimeSlice(4, out _);
        Assert.True(machine.Cpu.IsHalted);
        Assert.Equal((ulong)machine.FrameTStates + 2, machine.Cpu.TStates);

        machine.ExecuteTimeSlice(1, out _);
        Assert.False(machine.Cpu.IsHalted);
        Assert.Equal((ushort)0x0038, machine.Cpu.Regs.PC);
        Assert.Equal((byte)0x01, machine.PeekMemory(0x9FFE));
        Assert.Equal((byte)0x90, machine.PeekMemory(0x9FFF));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void FrameInterrupt_CanRetriggerOnlyWhileTheOriginalPulseIsActive(bool plus3, bool beforeEnd)
    {
        SpectrumMachine machine = CreateMachine(plus3);
        var cpu = machine.Cpu;
        cpu.Regs.PC = 0x9000;
        cpu.Regs.SP = 0xA000;
        cpu.Regs.I = 0x80;
        cpu.Regs.F = 0; // Carry clear: RET C is not taken.
        cpu.RestoreInterruptState(iff1: true, iff2: true, interruptMode: 2);
        machine.PokeMemory(0x80FF, 0x00);
        machine.PokeMemory(0x8100, 0x88);
        machine.PokeMemory(0x8800, 0x0C); // INC C (4T, preserves carry)
        machine.PokeMemory(0x8801, 0xFB); // EI (4T)
        machine.PokeMemory(0x8802, beforeEnd ? (byte)0x00 : (byte)0xD8); // NOP (4T) or RET C (5T)
        machine.PokeMemory(0x8803, 0x00);

        machine.ExecuteTimeSlice(19); // First IM 2 acknowledge and vector fetch.
        Assert.Equal((ushort)0x8800, cpu.Regs.PC);
        machine.ExecuteTimeSlice(12);
        Assert.Equal(beforeEnd ? 31UL : 32UL, cpu.TStates);
        Assert.Equal((ushort)0x8803, cpu.Regs.PC);
        Assert.True(cpu.IFF1);

        machine.ExecuteTimeSlice(1);
        Assert.Equal(beforeEnd ? (ushort)0x8800 : (ushort)0x8804, cpu.Regs.PC);
        Assert.Equal(beforeEnd ? (ushort)0x9FFC : (ushort)0x9FFE, cpu.Regs.SP);
    }

    private static SpectrumMachine CreateMachine(bool plus3)
    {
        string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
        return new SpectrumMachine(plus3 ? SpectrumRomSet.BundledPlus3(romFolder) : SpectrumRomSet.BundledPlus2A(romFolder));
    }

    private static ulong ExecuteAt(SpectrumMachine machine, ushort pc, int phase)
    {
        machine.Cpu.Regs.PC = pc;
        machine.SetSnapshotResumeFramePhase(phase);
        ulong start = machine.Cpu.TStates;
        machine.ExecuteTimeSlice(1, out _);
        return machine.Cpu.TStates - start;
    }
}
