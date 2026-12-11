using Xunit;

namespace Derby.Tests
{
    public sealed class UlaRasterCaptureTests
    {
        [Fact]
        public void ScreenBytes_AreLatchedAtTheirIndividualFetchTimes()
        {
            byte[][] banks = CreateBanks();
            int screenBank = 5;
            banks[5][0x0000] = 0x81;
            banks[5][0x1800] = 0x47;
            var capture = CreateCapture(UlaTimingProfile.Spectrum48K, banks, () => screenBank);

            capture.AdvanceTo(14338);
            banks[5][0x0000] = 0x00;
            capture.AdvanceTo(14339);
            banks[5][0x1800] = 0x00;
            capture.AdvanceTo(SpectrumMachine.FrameTStates48);

            UlaFrame frame = Assert.IsType<UlaFrame>(capture.LastCompletedFrame);
            Assert.Equal((byte)0x81, frame.GetBitmapByte(0, 0));
            Assert.Equal((byte)0x47, frame.GetAttributeByte(0, 0));
        }

        [Fact]
        public void AttributeBytes_AreFetchedAgainForEachPixelLine()
        {
            byte[][] banks = CreateBanks();
            int screenBank = 5;
            banks[5][0x1800] = 0x01;
            var capture = CreateCapture(UlaTimingProfile.Spectrum48K, banks, () => screenBank);

            capture.AdvanceTo(14339);
            banks[5][0x1800] = 0x02;
            capture.AdvanceTo((ulong)14339 + 224);
            capture.AdvanceTo(SpectrumMachine.FrameTStates48);

            UlaFrame frame = Assert.IsType<UlaFrame>(capture.LastCompletedFrame);
            Assert.Equal((byte)0x01, frame.GetAttributeByte(0, 0));
            Assert.Equal((byte)0x02, frame.GetAttributeByte(1, 0));
        }

        [Fact]
        public void ShadowScreenSwitch_AffectsOnlyFetchesAfterThePagingEvent()
        {
            byte[][] banks = CreateBanks();
            int screenBank = 5;
            banks[5][0x0000] = 0x80;
            banks[5][0x1800] = 0x01;
            banks[7][0x0001] = 0x40;
            banks[7][0x1801] = 0x02;
            var capture = CreateCapture(UlaTimingProfile.Spectrum128K, banks, () => screenBank);

            capture.AdvanceTo(14365);
            screenBank = 7;
            capture.AdvanceTo(14367);
            capture.AdvanceTo(SpectrumMachine.FrameTStates128);

            UlaFrame frame = Assert.IsType<UlaFrame>(capture.LastCompletedFrame);
            Assert.Equal((byte)0x80, frame.GetBitmapByte(0, 0));
            Assert.Equal((byte)0x01, frame.GetAttributeByte(0, 0));
            Assert.Equal((byte)0x40, frame.GetBitmapByte(0, 1));
            Assert.Equal((byte)0x02, frame.GetAttributeByte(0, 1));
        }

        [Fact]
        public void Timed128kPagingWrite_CanSplitBitmapAndAttributeFetches()
        {
            string romFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(romFolder);
                machine.ConfigureFor128kSnapshot(last7ffdValue: 0, borderColor: 0);
                machine.DebugWritePort(0x7FFD, 7);
                machine.PokeMemory(0xC000, 0x40);
                machine.PokeMemory(0xD800, 0x02);
                machine.DebugWritePort(0x7FFD, 0);
                machine.PokeMemory(0x4000, 0x80);
                machine.PokeMemory(0x5800, 0x01);
                machine.Cpu.Regs.PC = 0x8000;

                // Complete the paging write at the first bitmap fetch, before its attribute fetch.
                machine.SetSnapshotResumeFramePhase(14364);
                machine.DebugWritePort(0x7FFD, 0x08);
                machine.ExecuteTimeSlice(machine.FrameTStates);

                var frameBuffer = new SpectrumFrameBuffer();
                frameBuffer.Render(Assert.IsType<UlaFrame>(machine.LastCompletedUlaFrame), flashPhase: false);
                int firstPixel = SpectrumMachine.BorderTopHeight * SpectrumFrameBuffer.Width +
                                 SpectrumMachine.BorderLeftWidth;
                Assert.Equal(SpectrumFrameBuffer.GetSpectrumColorArgb(2, bright: false), frameBuffer.Pixels.Span[firstPixel]);
                Assert.Equal(SpectrumFrameBuffer.GetSpectrumColorArgb(0, bright: false), frameBuffer.Pixels.Span[firstPixel + 1]);
            }
            finally
            {
                Directory.Delete(romFolder, recursive: true);
            }
        }

        [Theory]
        [InlineData(14338, 24)]
        [InlineData(14339, 32)]
        [InlineData(14342, 32)]
        [InlineData(14343, 40)]
        public void Stock48kBorder_LatchesPortWritesInEightPixelGroups(int outEnd, int expectedX)
        {
            // Sample the line immediately above the picture so the border is visible at every X.
            var border = new BorderFrame(SpectrumMachine.FrameTStates48, initialColor: 0,
                new[] { new BorderEvent(outEnd - 224, 2) });
            var frameBuffer = new SpectrumFrameBuffer();
            frameBuffer.Render(new byte[0x1B00], border, flashPhase: false);

            int row = (SpectrumMachine.BorderTopHeight - 1) * SpectrumFrameBuffer.Width;
            Assert.Equal(SpectrumFrameBuffer.GetSpectrumColorArgb(0, bright: false), frameBuffer.Pixels.Span[row + expectedX - 1]);
            Assert.Equal(SpectrumFrameBuffer.GetSpectrumColorArgb(2, bright: false), frameBuffer.Pixels.Span[row + expectedX]);
        }

        [Theory]
        [InlineData(false, 40)]
        [InlineData(true, 32)]
        public void GreyPlus2BorderFrame_PreservesSelectedLatchPhaseAfterQuickStateRestore(bool late, int expectedX)
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(SpectrumRomSet.BundledPlus2(romFolder, late));
            machine.ConfigureFor128kSnapshot(last7ffdValue: 0, borderColor: 0);
            machine.Cpu.Regs.PC = 0x8000;
            machine.SetSnapshotResumeFramePhase(14369 - 228);
            machine.DebugWritePort(0x00FE, 2);
            machine.ExecuteTimeSlice(machine.FrameTStates);
            SpectrumMachine.QuickState state = machine.CaptureQuickState();
            machine.ExecuteFrame();
            machine.RestoreQuickState(state);

            var frameBuffer = new SpectrumFrameBuffer();
            frameBuffer.Render(Assert.IsType<UlaFrame>(machine.LastCompletedUlaFrame), flashPhase: false);
            int row = (SpectrumMachine.BorderTopHeight - 1) * SpectrumFrameBuffer.Width;
            Assert.Equal(SpectrumFrameBuffer.GetSpectrumColorArgb(0, bright: false), frameBuffer.Pixels.Span[row + expectedX - 1]);
            Assert.Equal(SpectrumFrameBuffer.GetSpectrumColorArgb(2, bright: false), frameBuffer.Pixels.Span[row + expectedX]);
        }

        [Fact]
        public void CompletedFrame_OwnsItsMatchingBorderTimeline()
        {
            byte[][] banks = CreateBanks();
            int screenBank = 5;
            int borderColor = 1;
            var capture = new UlaRasterCapture(
                UlaTimingProfile.Spectrum48K,
                () => screenBank,
                () => borderColor,
                (bank, offset) => banks[bank][offset]);

            capture.AdvanceTo(0);
            capture.RecordBorderChange(12000, 4);
            borderColor = 4;
            capture.AdvanceTo(SpectrumMachine.FrameTStates48);

            UlaFrame frame = Assert.IsType<UlaFrame>(capture.LastCompletedFrame);
            Assert.Equal(1, frame.BorderFrame.InitialColor);
            BorderEvent borderEvent = Assert.Single(frame.BorderFrame.Events);
            Assert.Equal(12000, borderEvent.TStateOffset);
            Assert.Equal(4, borderEvent.Color);
        }

        [Fact]
        public void FrameBuffer_RendersCapturedBytesInsteadOfFinalScreenRam()
        {
            byte[] bitmap = new byte[UlaFrame.CellCount];
            byte[] attributes = new byte[UlaFrame.CellCount];
            bitmap[0] = 0x80;
            attributes[0] = 0x02;
            var borderFrame = new BorderFrame(
                SpectrumMachine.FrameTStates48,
                initialColor: 0,
                Array.Empty<BorderEvent>());
            var ulaFrame = new UlaFrame(
                SpectrumMachine.FrameTStates48,
                bitmap,
                attributes,
                borderFrame);
            var frameBuffer = new SpectrumFrameBuffer();

            frameBuffer.Render(ulaFrame, flashPhase: false);

            int firstDisplayPixel =
                (SpectrumMachine.BorderTopHeight * SpectrumFrameBuffer.Width) +
                SpectrumMachine.BorderLeftWidth;
            Assert.Equal(
                SpectrumFrameBuffer.GetSpectrumColorArgb(2, bright: false),
                frameBuffer.Pixels.Span[firstDisplayPixel]);
            Assert.Equal(
                SpectrumFrameBuffer.GetSpectrumColorArgb(0, bright: false),
                frameBuffer.Pixels.Span[firstDisplayPixel + 1]);
        }

        [Fact]
        public void Machine_PublishesACompletedRasterFrameWithoutScreenWrites()
        {
            string romFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(romFolder);
                machine.Reset(SpectrumMachineModel.Spectrum48K);
                machine.PokeMemory(0x4000, 0x80);
                machine.Cpu.Regs.PC = 0x8000;

                machine.ExecuteFrame();

                UlaFrame frame = Assert.IsType<UlaFrame>(machine.LastCompletedUlaFrame);
                Assert.Equal((byte)0x80, frame.GetBitmapByte(0, 0));
                Assert.Equal((byte)0x38, frame.GetAttributeByte(0, 0));
            }
            finally
            {
                Directory.Delete(romFolder, recursive: true);
            }
        }

        [Fact]
        public void QuickState_RestoresTheCompletedAndInProgressRasterState()
        {
            string romFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(romFolder);
                machine.Reset(SpectrumMachineModel.Spectrum48K);
                machine.PokeMemory(0x4000, 0x80);
                machine.Cpu.Regs.PC = 0x8000;
                machine.ExecuteFrame();
                SpectrumMachine.QuickState saved = machine.CaptureQuickState();

                machine.PokeMemory(0x4000, 0x00);
                machine.ExecuteFrame();
                Assert.Equal((byte)0x00, machine.LastCompletedUlaFrame!.GetBitmapByte(0, 0));

                machine.RestoreQuickState(saved);

                Assert.Equal((byte)0x80, machine.LastCompletedUlaFrame!.GetBitmapByte(0, 0));
                machine.ExecuteFrame();
                Assert.Equal((byte)0x80, machine.LastCompletedUlaFrame!.GetBitmapByte(0, 0));
            }
            finally
            {
                Directory.Delete(romFolder, recursive: true);
            }
        }

        private static UlaRasterCapture CreateCapture(
            UlaTimingProfile timing,
            byte[][] banks,
            Func<int> getScreenBank) =>
            new UlaRasterCapture(
                timing,
                getScreenBank,
                () => 0,
                (bank, offset) => banks[bank][offset]);

        private static byte[][] CreateBanks()
        {
            var banks = new byte[8][];
            for (int bank = 0; bank < banks.Length; bank++)
                banks[bank] = new byte[0x4000];
            return banks;
        }

        private static string CreateTempRoms()
        {
            string folder = Path.Combine(Path.GetTempPath(), "SpectrumUlaRaster-" + Guid.NewGuid());
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "128-0.rom"), new byte[0x4000]);
            File.WriteAllBytes(Path.Combine(folder, "128-1.rom"), new byte[0x4000]);
            return folder;
        }
    }
}
