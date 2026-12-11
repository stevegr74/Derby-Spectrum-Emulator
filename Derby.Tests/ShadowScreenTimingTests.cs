using Xunit;
using Xunit.Abstractions;

namespace Derby.Tests
{
    public sealed class ShadowScreenTimingTests(ITestOutputHelper output)
    {
        private const ushort Entry = 0x8000;

        // The early 128K fetches bitmap/attribute pairs at 14364..14367 and 14372..14375.
        // These cases pin Derby's existing order at a coincident write, not a hardware measurement.
        [Theory]
        [InlineData(0x00FD, 14359, 14363, 0)]
        [InlineData(0x00FD, 14360, 14364, 1)]
        [InlineData(0x00FD, 14361, 14365, 2)]
        [InlineData(0x00FD, 14362, 14366, 3)]
        [InlineData(0x00FD, 14363, 14367, 4)]
        [InlineData(0x00FD, 14364, 14368, 4)]
        [InlineData(0x7FFD, 14357, 14361, 0)]
        [InlineData(0x7FFD, 14358, 14368, 4)]
        [InlineData(0x7FFD, 14359, 14369, 4)]
        [InlineData(0x7FFD, 14360, 14376, 8)]
        [InlineData(0x7FFD, 14361, 14377, 8)]
        public void Original128k_GuestOutSelectsTheBankAtEachRasterFetch(
            ushort port, int ioStart, int expectedOut, int oldFetchCount)
        {
            Run(port, ioStart, expectedOut, oldFetchCount, fromShadow: false);
            Run(port, ioStart, expectedOut, oldFetchCount, fromShadow: true);
        }

        private void Run(ushort port, int ioStart, int expectedOut, int oldFetchCount, bool fromShadow)
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(SpectrumRomSet.Bundled128K(romFolder));
            byte initial = fromShadow ? (byte)0x18 : (byte)0x10;
            byte target = (byte)(initial ^ 0x08);
            machine.ConfigureFor128kSnapshot(last7ffdValue: initial, borderColor: 0);
            machine.LoadRamBank(5, MakeScreen(0xF0, 2));
            machine.LoadRamBank(7, MakeScreen(0x0F, 5));
            machine.SetDebugEventCaptureEnabled(true);

            byte[] program =
            [
                0xF3,                              // DI
                0x01, (byte)port, (byte)(port >> 8), // LD BC,port
                0x3E, target,                      // LD A,target
                0xED, 0x79,                        // OUT (C),A
                0x76                               // HALT
            ];
            for (int i = 0; i < program.Length; i++)
                machine.PokeMemory((ushort)(Entry + i), program[i]);
            machine.Cpu.Regs.PC = Entry;
            machine.SetSnapshotResumeFramePhase(ioStart - 29); // 4 + 10 + 7 + 8 before the I/O cycle.
            machine.ExecuteTimeSlice(machine.FrameTStates);

            Assert.True(machine.Cpu.IsHalted);
            Assert.Equal(0, machine.PagedRamBank);
            Assert.Equal(fromShadow ? 5 : 7, machine.ScreenBank);
            Assert.Contains($"T={expectedOut,10} OUT {port:X4}={target:X2}", machine.BuildDebugDump());

            UlaFrame frame = Assert.IsType<UlaFrame>(machine.LastCompletedUlaFrame);
            var buffer = new SpectrumFrameBuffer();
            buffer.Render(frame, flashPhase: false);
            int row = SpectrumMachine.BorderTopHeight * SpectrumFrameBuffer.Width + SpectrumMachine.BorderLeftWidth;
            var signature = new char[40];
            for (int cell = 0; cell < signature.Length / 8; cell++)
            {
                bool bitmapShadow = (cell * 2 < oldFetchCount) == fromShadow;
                bool attributeShadow = (cell * 2 + 1 < oldFetchCount) == fromShadow;
                byte expectedBitmap = bitmapShadow ? (byte)0x0F : (byte)0xF0;
                byte expectedAttribute = attributeShadow ? (byte)5 : (byte)2;
                Assert.Equal(expectedBitmap, frame.GetBitmapByte(0, cell));
                Assert.Equal(expectedAttribute, frame.GetAttributeByte(0, cell));
                for (int pixel = 0; pixel < 8; pixel++)
                {
                    bool ink = (expectedBitmap & (0x80 >> pixel)) != 0;
                    int index = cell * 8 + pixel;
                    uint actual = buffer.Pixels.Span[row + index];
                    Assert.Equal(SpectrumFrameBuffer.GetSpectrumColorArgb(ink ? expectedAttribute : 0, bright: false), actual);
                    signature[index] = actual switch { 0xFFD70000 => 'R', 0xFF00D7D7 => 'C', _ => '.' };
                }
            }

            output.WriteLine($"OUT {port:X4}={target:X2} starts at {ioStart}, ends at {expectedOut}: {new string(signature)}");
        }

        private static byte[] MakeScreen(byte bitmap, byte attribute)
        {
            var screen = new byte[0x4000];
            screen.AsSpan(0, 0x1800).Fill(bitmap);
            screen.AsSpan(0x1800, 0x300).Fill(attribute);
            return screen;
        }
    }
}
