using Xunit;
using Xunit.Abstractions;

namespace Derby.Tests
{
    public sealed class ScanlineAttributeTimingTests(ITestOutputHelper output)
    {
        private const ushort Entry = 0x8000;
        private const ushort AttributeAddress = 0x5800;
        private const byte OldAttribute = 2;
        private const byte NewAttribute = 5;

        // The nominal offset assumes a seven-T-state LD (HL),A with no waits.
        [Theory]
        [InlineData(false, -2, -2)]
        [InlineData(false, -1, 5)]
        [InlineData(false, 0, 5)]
        [InlineData(false, 1, 5)]
        [InlineData(false, 2, 5)]
        [InlineData(false, 3, 5)]
        [InlineData(false, 4, 5)]
        [InlineData(false, 5, 5)]
        [InlineData(true, -2, -2)]
        [InlineData(true, -1, 5)]
        [InlineData(true, 0, 5)]
        [InlineData(true, 1, 5)]
        [InlineData(true, 2, 5)]
        [InlineData(true, 3, 5)]
        [InlineData(true, 4, 5)]
        [InlineData(true, 5, 5)]
        public void GuestAttributeWrite_ChangesOnlyScanlinesFetchedAfterTheWrite(
            bool original128K, int nominalOffset, int actualOffset)
        {
            Run(original128K, line: 1, nominalOffset, actualOffset);
            Run(original128K, line: 7, nominalOffset, actualOffset);
        }

        private void Run(bool original128K, int line, int nominalOffset, int actualOffset)
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            SpectrumRomSet romSet = original128K
                ? SpectrumRomSet.Bundled128K(romFolder)
                : SpectrumRomSet.Bundled48K(romFolder);
            var machine = new SpectrumMachine(romSet);
            machine.Reset(romSet.Model);
            var screen = new byte[0x4000];
            screen.AsSpan(0, 0x1800).Fill(0xFF);
            screen.AsSpan(0x1800, 0x300).Fill(OldAttribute);
            machine.LoadRamBank(5, screen);

            machine.PokeMemory(Entry, 0x77); // LD (HL),A; the memory store is its final cycle.
            machine.PokeMemory(Entry + 1, 0x76); // HALT
            machine.Cpu.Regs.PC = Entry;
            machine.Cpu.Regs.HL = AttributeAddress;
            machine.Cpu.Regs.A = NewAttribute;
            int fetch = original128K ? 14365 + line * 228 : 14339 + line * 224;
            machine.SetSnapshotResumeFramePhase(fetch + nominalOffset - 7);
            machine.ExecuteTimeSlice(1);

            Assert.Equal(Entry + 1, machine.Cpu.Regs.PC);
            Assert.Equal((ulong)(fetch + actualOffset), machine.Cpu.TStates);
            Assert.Equal(NewAttribute, machine.PeekMemory(AttributeAddress));

            machine.ExecuteTimeSlice(machine.FrameTStates);
            Assert.True(machine.Cpu.IsHalted);
            UlaFrame frame = Assert.IsType<UlaFrame>(machine.LastCompletedUlaFrame);
            var buffer = new SpectrumFrameBuffer();
            buffer.Render(frame, flashPhase: false);

            int firstChangedLine = line + (actualOffset < 0 ? 0 : 1);
            var rows = new char[9];
            uint oldInk = SpectrumFrameBuffer.GetSpectrumColorArgb(OldAttribute, bright: false);
            uint newInk = SpectrumFrameBuffer.GetSpectrumColorArgb(NewAttribute, bright: false);
            for (int y = 0; y < rows.Length; y++)
            {
                bool changed = y >= firstChangedLine && y < 8;
                Assert.Equal(changed ? NewAttribute : OldAttribute, frame.GetAttributeByte(y, 0));
                Assert.Equal(OldAttribute, frame.GetAttributeByte(y, 1));
                int left = (SpectrumMachine.BorderTopHeight + y) * SpectrumFrameBuffer.Width +
                           SpectrumMachine.BorderLeftWidth;
                for (int x = 0; x < 8; x++)
                {
                    Assert.Equal(changed ? newInk : oldInk, buffer.Pixels.Span[left + x]);
                    Assert.Equal(oldInk, buffer.Pixels.Span[left + 8 + x]);
                }
                rows[y] = buffer.Pixels.Span[left] == newInk ? 'C' : 'R';
            }

            output.WriteLine($"{romSet.Model}, line {line}: fetch {fetch}; nominal write {fetch + nominalOffset}, " +
                             $"actual write {fetch + actualOffset}; raw rows 0-8: {new string(rows)}");
        }
    }
}
