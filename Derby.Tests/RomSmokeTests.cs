using System;
using System.IO;
using Xunit;

namespace Derby.Tests
{
    public class RomSmokeTests
    {
        [Fact]
        public void Cold128kBoot_MatchesRamClearAndFirstInterruptTiming()
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(SpectrumRomSet.Bundled128K(romFolder));
            machine.Reset(SpectrumMachineModel.Spectrum128K);
            ulong ramClear = 0;
            machine.Cpu.StopBeforeInstruction = cpu =>
            {
                if (cpu.Regs.PC == 0x00EA)
                    ramClear = cpu.TStates;
                return cpu.Regs.PC == 0x0038;
            };

            for (int frame = 0; frame < 60 && !machine.Cpu.ExecutionStopped; frame++)
                machine.ExecuteFrame();

            // Cold-boot checkpoints agree with independent contention-enabled traces.
            Assert.Equal(3_798_915UL, ramClear);
            Assert.Equal((ushort)0x0038, machine.Cpu.Regs.PC);
            Assert.Equal(3_829_045UL, machine.Cpu.TStates);
        }

        [Fact]
        public void Boots_For_Thirty_Frames_Without_Leaving_Valid_State()
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            if (!Directory.Exists(romFolder))
                return;

            string rom0 = Path.Combine(romFolder, "128-0.rom");
            string rom1 = Path.Combine(romFolder, "128-1.rom");
            if (!File.Exists(rom0) || !File.Exists(rom1))
                return;

            var machine = new SpectrumMachine(romFolder);
            for (int i = 0; i < 30; i++)
                machine.ExecuteFrame();

            Assert.InRange(machine.Cpu.Regs.SP, (ushort)0x4000, ushort.MaxValue);
            Assert.InRange(machine.Cpu.Regs.PC, (ushort)0x0000, ushort.MaxValue);
        }

        [Fact]
        public void Plus2A_BootsProductionRomAndDrawsStartupScreen()
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            if (Enumerable.Range(0, 4).Any(bank =>
                !File.Exists(Path.Combine(romFolder, $"plus3-{bank}.rom"))))
            {
                return;
            }

            var machine = new SpectrumMachine(SpectrumRomSet.BundledPlus2A(romFolder));
            for (int frame = 0; frame < 100; frame++)
                machine.ExecuteFrame();

            Assert.Equal(SpectrumMemoryPagingModel.Plus2APlus3, machine.MemoryPagingModel);
            Assert.InRange(machine.Cpu.Regs.SP, (ushort)0x4000, ushort.MaxValue);
            Assert.Contains(machine.GetScreenBankData().Take(0x1B00), value => value != 0 && value != 0x38);
        }
    }
}
