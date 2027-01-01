using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Derby.Tape;
using Xunit;

namespace Derby.Tests
{
    public partial class TapLoaderTests
    {
        [Fact]
        public void MountedTape_ManualPauseAndResume_PreservesPulsePositionAndEarLevel()
        {
            var tape = new MountedTape(
                "pause.tap",
                new[] { TapeBlock.CreatePureTone(pulseLength: 100, pulseCount: 4) });

            Assert.True(tape.ReadEarBit(0));
            Assert.True(tape.ReadEarBit(40));
            Assert.True(tape.PausePlayback(40));
            Assert.True(tape.IsPlaybackPaused);
            Assert.True(tape.ReadEarBit(1040));

            Assert.True(tape.ResumePlayback(1040));
            Assert.True(tape.ReadEarBit(1099));
            Assert.False(tape.ReadEarBit(1100));
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, 2168)]
        [InlineData(SpectrumMachineModel.Spectrum128K, 2197)]
        public void Machine_MountedTape_Scales35MHzTapePulsesToModelClock(
            SpectrumMachineModel model,
            int expectedPulseTStates)
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                machine.Reset(model);
                var tape = new MountedTape(
                    "clock-scaled.tzx",
                    new[] { TapeBlock.CreatePureTone(pulseLength: 2168, pulseCount: 2) });

                machine.MountTape(tape);

                Assert.Equal(expectedPulseTStates, (int)GetPrivateField(tape, "earPulseLengthTStates"));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void MountedTape_StopMarker_PausesUntilResumedAndKeepsFollowingBlocks()
        {
            var tape = new MountedTape(
                "marker.tzx",
                new[]
                {
                    TapeBlock.CreatePureTone(pulseLength: 10, pulseCount: 1),
                    TapeBlock.CreateStopTape(),
                    TapeBlock.CreatePureTone(pulseLength: 20, pulseCount: 1)
                });

            Assert.True(tape.ReadEarBit(0));
            Assert.False(tape.ReadEarBit(10));
            Assert.True(tape.IsPlaybackPaused);
            Assert.True(tape.IsPausedByStopMarker);
            Assert.False(tape.ReadEarBit(1000));

            Assert.True(tape.ResumePlayback(1000));
            Assert.False(tape.IsPlaybackPaused);
            Assert.False(tape.ReadEarBit(1019));
            Assert.True(tape.ReadEarBit(1020));
            Assert.True(tape.HasCompletedPlayback);
        }

        [Fact]
        public void Machine_ToggleTapeTransport_StopsAndResumesMountedTape()
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                machine.MountTape(new MountedTape(
                    "transport.tap",
                    new[] { TapeBlock.CreatePureTone(pulseLength: 100, pulseCount: 4) }));

                Assert.Equal(TapeTransportState.Playing, machine.TapeTransportState);
                Assert.Equal(TapeTransportState.Stopped, machine.ToggleTapeTransport());
                Assert.True(machine.MountedTape!.IsPlaybackPaused);
                Assert.Equal(TapeTransportState.Playing, machine.ToggleTapeTransport());
                Assert.False(machine.MountedTape!.IsPlaybackPaused);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void Machine_ExhaustedIdleTape_AutoEjectsWithoutWaveformCompletion()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                var machine = new SpectrumMachine(tempFolder);
                var tape = new MountedTape(
                    "fast-loaded.tap",
                    new[] { TapeBlock.CreatePureTone(pulseLength: 100, pulseCount: 4) },
                    initialBlockIndex: 1);
                machine.MountTape(tape);

                Assert.False(tape.HasCompletedPlayback);
                Assert.True(tape.IsExhaustedAndIdle);

                machine.ExecuteTimeSlice(1);

                Assert.False(machine.HasMountedTape);
                Assert.Equal(TapeTransportState.Ended, machine.TapeTransportState);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void Machine_ReachingStopMarker_ReportsPersistentStoppedTransport()
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                machine.MountTape(new MountedTape(
                    "marker.tzx",
                    new[]
                    {
                        TapeBlock.CreatePureTone(pulseLength: 1, pulseCount: 1),
                        TapeBlock.CreateStopTape(),
                        TapeBlock.CreatePureTone(pulseLength: 100, pulseCount: 1)
                    }));

                machine.ExecuteTimeSlice(32);
                machine.ExecuteTimeSlice(32);

                Assert.True(machine.HasMountedTape);
                Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);
                Assert.True(machine.IsTapeStoppedAtMarker);

                Assert.Equal(TapeTransportState.Playing, machine.ToggleTapeTransport());
                Assert.False(machine.IsTapeStoppedAtMarker);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void Machine_AutoStopsTape_WhenLoaderHandsOffToStableHaltLoop()
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                TapeBlock dataBlock = TapeBlock.CreateData(
                    BuildDataBlock(new byte[] { 0x11, 0x22, 0x33, 0x44 }),
                    2168, 60000, 667, 735, 855, 1710, 8, 1000);
                machine.MountTape(new MountedTape(
                    "loader-handoff.tap",
                    new[] { dataBlock },
                    initialBlockIndex: 0,
                    skipCustomHeaderForEarPlayback: false));

                ushort pc = 0x8000;
                for (int read = 0; read < 96; read++)
                {
                    machine.PokeMemory(pc++, 0xDB); // IN A,(FE)
                    machine.PokeMemory(pc++, 0xFE);
                }
                machine.PokeMemory(pc, 0x76); // HALT
                machine.Cpu.Regs.PC = 0x8000;

                machine.ExecuteFrame();
                Assert.Equal(TapeTransportState.Playing, machine.TapeTransportState);

                machine.ExecuteFrame();
                machine.ExecuteFrame();
                machine.ExecuteFrame();

                Assert.True(machine.HasMountedTape);
                Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);
                Assert.Equal(TapeTransportTransition.AutomaticHandoffStop, machine.LastTapeTransportTransition);
                Assert.True(machine.MountedTape!.IsPlaybackPaused);

                Assert.Equal(TapeTransportState.Playing, machine.ToggleTapeTransport());
                machine.ExecuteFrame();
                machine.ExecuteFrame();
                machine.ExecuteFrame();
                Assert.Equal(TapeTransportState.Playing, machine.TapeTransportState);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Theory]
        [InlineData(true, 0xFB, 0x4F, false, true)]
        [InlineData(true, 0xFD, 0x47, false, false)] // One keyboard row
        [InlineData(true, 0xFB, 0x77, false, false)] // EAR bit
        [InlineData(true, 0xFB, 0x47, true, false)]  // Independent EAR read
        [InlineData(false, 0xFB, 0x47, false, false)] // Data pilot
        public void AnimatedKeyWait_OnlyHoldsTheNextFileHeader(
            bool header, byte secondRow, byte bitTest, bool sampleEar, bool shouldStop)
        {
            string dir = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(dir);
                var blocks = TapLoader.ParseBlocks(BuildTap(
                    BuildHeaderBlock(3, "CODE", 2, 0x9000, 0), BuildDataBlock([1, 2]),
                    BuildHeaderBlock(3, "MORE", 2, 0x9100, 0), BuildDataBlock([3, 4])));
                var tape = new MountedTape("menu.tap", blocks, initialBlockIndex: header ? 2 : 3);
                machine.MountTape(tape);

                // Read the signal, then scan two rows once per interrupt.
                ushort pc = 0x8000;
                byte[] code = [
                    0x06, 0x80, 0xDB, 0xFE, 0x10, 0xFC,
                    0x01, 0x78, 0x0A, 0x0B, 0x78, 0xB1, 0x20, 0xFB, // ~one frame
                    0x3E, 0xFD, 0xDB, 0xFE, 0xCB, 0x47, 0x20, 0x01, 0xAF,
                    0x3E, secondRow, 0xDB, 0xFE, 0xCB, bitTest, 0xC2, 0x06, 0x80,
                    0x18, 0xE4
                ];
                foreach (byte value in code)
                    machine.PokeMemory(pc++, value);
                machine.Cpu.Regs.PC = 0x8000;
                machine.Cpu.Regs.SP = 0xFF00;
                machine.ExecuteFrame();
                for (int frame = 0; frame < 5; frame++)
                {
                    if (sampleEar)
                        machine.DebugReadPort(0xFFFE);
                    machine.ExecuteFrame();
                }
                Assert.Equal(shouldStop, tape.IsPlaybackPaused);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Theory]
        [InlineData(0xFB, 0x57, false, true)]  // Two rows, two different key bits
        [InlineData(0xDF, 0x47, false, false)] // One row only
        [InlineData(0xFB, 0x77, false, false)] // BIT 6,A samples EAR
        [InlineData(0xFB, 0x57, true, false)]  // A separate loader read
        public void SlowKeyScan_OnlyHoldsTheGapBetweenRecords(
            byte secondRow, byte bitTest, bool sampleEar, bool shouldStop)
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                TapeBlock first = TapeBlock.CreateData([0x80, 0x80], 100, 200, 10, 10, 10, 20, 8, 1000);
                TapeBlock second = TapeBlock.CreateData([0x81, 0x81], 100, 60000, 10, 10, 10, 20, 8, 0);
                var tape = new MountedTape("handoff.tzx", [first, second]);
                machine.MountTape(tape);

                // Sample the first pilot, then alternate rows with a delay
                // between scans, below the tight polling threshold.
                ushort pc = 0x8000;
                byte[] code = [
                    0x06, 0x80, 0xDB, 0xFE, 0x10, 0xFC, // 128 reads
                    0x3E, 0xDF, 0xDB, 0xFE, 0xCB, 0x47, 0xCA, 0x06, 0x80,
                    0x3E, secondRow, 0xDB, 0xFE, 0xCB, bitTest, 0xC2, 0x18, 0x80,
                    0x06, 0x00, 0x10, 0xFE, // DJNZ delay
                    0xC3, 0x06, 0x80
                ];
                foreach (byte value in code)
                    machine.PokeMemory(pc++, value);
                machine.Cpu.Regs.PC = 0x8000;
                machine.ExecuteFrame();
                Assert.True(tape.IsBetweenStandardRecords);

                for (int frame = 0; frame < 3; frame++)
                {
                    if (sampleEar)
                        machine.DebugReadPort(0xFFFE);
                    machine.ExecuteFrame();
                }

                Assert.Equal(shouldStop, tape.IsPlaybackPaused);
                if (shouldStop)
                {
                    Assert.Equal(TapeTransportState.Playing, machine.ToggleTapeTransport());
                    for (int frame = 0; frame < 4; frame++)
                        machine.ExecuteFrame();
                    Assert.Equal(TapeTransportState.Playing, machine.TapeTransportState);
                }
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Theory]
        [InlineData(false, 0xC9, true)]
        [InlineData(true, 0xC9, true)]
        [InlineData(true, 0xE6, false)]
        public void Machine_AutoStopsTape_OnlyForARecognizedKeyboardWaitLoop(
            bool rotateThroughCarry, byte fallthrough, bool stops)
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                TapeBlock dataBlock = TapeBlock.CreateData(
                    BuildDataBlock(new byte[] { 0x11, 0x22, 0x33, 0x44 }),
                    2168, 60000, 667, 735, 855, 1710, 8, 1000);
                machine.MountTape(new MountedTape(
                    "keyboard-handoff.tap",
                    new[] { dataBlock },
                    initialBlockIndex: 0,
                    skipCustomHeaderForEarPlayback: false));

                ushort pc = 0x8000;
                for (int read = 0; read < 96; read++)
                {
                    machine.PokeMemory(pc++, 0xDB); // IN A,(FE)
                    machine.PokeMemory(pc++, 0xFE);
                }
                machine.PokeMemory(pc++, 0xC3); // JP 8100
                machine.PokeMemory(pc++, 0x00);
                machine.PokeMemory(pc, 0x81);

                byte[] waitCode = rotateThroughCarry
                    ? [0x3E, 0x7F, 0xDB, 0xFE, 0x1F, 0x38, 0xF9, fallthrough, 0x20]
                    : [0xAF, 0xDB, 0xFE, 0x2F, 0xE6, 0x1F, 0x28, 0xF8];
                for (int index = 0; index < waitCode.Length; index++)
                    machine.PokeMemory((ushort)(0x8100 + index), waitCode[index]);
                machine.Cpu.Regs.PC = 0x8000;

                machine.ExecuteFrame();
                Assert.Equal(TapeTransportState.Playing, machine.TapeTransportState);

                machine.ExecuteFrame();
                machine.ExecuteFrame();
                machine.ExecuteFrame();

                Assert.False(machine.Cpu.IsHalted);
                Assert.Equal(stops ? TapeTransportState.Stopped : TapeTransportState.Playing, machine.TapeTransportState);
                Assert.Equal(stops, machine.MountedTape!.IsPlaybackPaused);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Theory]
        [InlineData(1, true, true)]
        [InlineData(5, true, true)]
        [InlineData(7, true, false)]
        [InlineData(5, false, false)]
        public void Machine_AutoStopsTape_WhenCountedRotateReturnsAKeyboardBit(
            byte rotations, bool carryCaller, bool stops)
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                TapeBlock block = TapeBlock.CreateData(
                    BuildDataBlock(new byte[] { 1, 2, 3, 4 }), 2168, 60000, 667, 735, 855, 1710, 8, 1000);
                machine.MountTape(new MountedTape("keyboard-bit.tap", new[] { block }));

                ushort pc = 0x8000;
                for (int read = 0; read < 96; read++)
                {
                    machine.PokeMemory(pc++, 0xDB);
                    machine.PokeMemory(pc++, 0xFE);
                }

                WriteCode(pc, [0xC3, 0x00, 0x81]);
                WriteCode(0x8100, carryCaller
                    ? [0xCD, 0x20, 0x81, 0xD2, 0x00, 0x81, 0xC3, 0x00, 0x81]
                    : [0xCD, 0x20, 0x81, 0xE6, 0x40, 0xC3, 0x00, 0x81]);
                WriteCode(0x8120,
                    [0xC5, 0x0E, rotations, 0x3E, 0x7F, 0xDB, 0xFE, 0x1F, 0x0D, 0x20, 0xFC, 0xC1, 0xC9]);
                machine.Cpu.Regs.SP = 0x9000;
                machine.Cpu.Regs.PC = 0x8000;

                for (int frame = 0; frame < 5; frame++)
                    machine.ExecuteFrame();

                Assert.Equal(stops ? TapeTransportState.Stopped : TapeTransportState.Playing, machine.TapeTransportState);

                void WriteCode(ushort address, byte[] bytes)
                {
                    foreach (byte value in bytes)
                        machine.PokeMemory(address++, value);
                }
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void Machine_AutoStopsTape_WhenKeyboardLoopForcesEarBitHighWithOr()
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                TapeBlock dataBlock = TapeBlock.CreateData(
                    BuildDataBlock(new byte[] { 0x11, 0x22, 0x33, 0x44 }),
                    2168, 60000, 667, 735, 855, 1710, 8, 1000);
                machine.MountTape(new MountedTape(
                    "keyboard-or-handoff.tap",
                    new[] { dataBlock },
                    initialBlockIndex: 0,
                    skipCustomHeaderForEarPlayback: false));

                ushort pc = 0x8000;
                for (int read = 0; read < 96; read++)
                {
                    machine.PokeMemory(pc++, 0xDB); // IN A,(FE)
                    machine.PokeMemory(pc++, 0xFE);
                }
                machine.PokeMemory(pc++, 0xC3); // JP 8100
                machine.PokeMemory(pc++, 0x00);
                machine.PokeMemory(pc, 0x81);

                machine.PokeMemory(0x8100, 0x3E); // LD A,00
                machine.PokeMemory(0x8101, 0x00);
                machine.PokeMemory(0x8102, 0xDB); // IN A,(FE)
                machine.PokeMemory(0x8103, 0xFE);
                machine.PokeMemory(0x8104, 0xF6); // OR E0 forces EAR bit 6 high.
                machine.PokeMemory(0x8105, 0xE0);
                machine.PokeMemory(0x8106, 0x3C); // INC A
                machine.PokeMemory(0x8107, 0x28); // JR Z,8100
                machine.PokeMemory(0x8108, 0xF7);
                machine.Cpu.Regs.PC = 0x8000;

                machine.ExecuteFrame();
                Assert.Equal(TapeTransportState.Playing, machine.TapeTransportState);

                machine.ExecuteFrame();
                machine.ExecuteFrame();
                machine.ExecuteFrame();

                Assert.False(machine.Cpu.IsHalted);
                Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);
                Assert.Equal(TapeTransportTransition.AutomaticHandoffStop, machine.LastTapeTransportTransition);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void Machine_AutoResumesHandoffPause_AfterStableRecognizedRomLoaderReads()
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                TapeBlock dataBlock = TapeBlock.CreateData(
                    BuildDataBlock(new byte[] { 0x11, 0x22, 0x33, 0x44 }),
                    2168, 60000, 667, 735, 855, 1710, 8, 1000);
                machine.MountTape(new MountedTape(
                    "automatic-resume.tap",
                    new[] { dataBlock },
                    initialBlockIndex: 0,
                    skipCustomHeaderForEarPlayback: false));

                ushort pc = 0x8000;
                for (int read = 0; read < 96; read++)
                {
                    machine.PokeMemory(pc++, 0xDB); // IN A,(FE)
                    machine.PokeMemory(pc++, 0xFE);
                }
                machine.PokeMemory(pc++, 0xC3);
                machine.PokeMemory(pc++, 0x00);
                machine.PokeMemory(pc, 0x81);
                machine.PokeMemory(0x8100, 0xAF); // XOR A
                machine.PokeMemory(0x8101, 0xDB); // IN A,(FE)
                machine.PokeMemory(0x8102, 0xFE);
                machine.PokeMemory(0x8103, 0x2F); // CPL
                machine.PokeMemory(0x8104, 0xE6); // AND 1F ignores EAR.
                machine.PokeMemory(0x8105, 0x1F);
                machine.PokeMemory(0x8106, 0x28);
                machine.PokeMemory(0x8107, 0xF8);
                machine.Cpu.Regs.PC = 0x8000;

                machine.ExecuteFrame();
                machine.ExecuteFrame();
                machine.ExecuteFrame();
                machine.ExecuteFrame();
                Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);

                // The CPU callback observes PC after the ROM's IN A,(FE)
                // operand has been fetched.
                machine.Cpu.Regs.PC = 0x0564;
                for (int read = 0; read < 63; read++)
                    machine.DebugReadPort(0x00FE);

                Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);
                Assert.True(machine.MountedTape!.IsPlaybackPaused);

                machine.DebugReadPort(0x00FE);

                Assert.Equal(TapeTransportState.Playing, machine.TapeTransportState);
                Assert.Equal(TapeTransportTransition.AutomaticRomResume, machine.LastTapeTransportTransition);
                Assert.False(machine.MountedTape!.IsPlaybackPaused);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void Machine_DoesNotAutoResumeHandoffPause_ForGameCodeEarReads()
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                TapeBlock dataBlock = TapeBlock.CreateData(
                    BuildDataBlock(new byte[] { 0x11, 0x22, 0x33, 0x44 }),
                    2168, 60000, 667, 735, 855, 1710, 8, 1000);
                machine.MountTape(new MountedTape(
                    "automatic-resume.tap",
                    new[] { dataBlock },
                    initialBlockIndex: 0,
                    skipCustomHeaderForEarPlayback: false));

                ushort pc = 0x8000;
                for (int read = 0; read < 96; read++)
                {
                    machine.PokeMemory(pc++, 0xDB);
                    machine.PokeMemory(pc++, 0xFE);
                }
                machine.PokeMemory(pc++, 0xC3);
                machine.PokeMemory(pc++, 0x00);
                machine.PokeMemory(pc, 0x81);
                machine.PokeMemory(0x8100, 0xAF);
                machine.PokeMemory(0x8101, 0xDB);
                machine.PokeMemory(0x8102, 0xFE);
                machine.PokeMemory(0x8103, 0x2F);
                machine.PokeMemory(0x8104, 0xE6);
                machine.PokeMemory(0x8105, 0x1F);
                machine.PokeMemory(0x8106, 0x28);
                machine.PokeMemory(0x8107, 0xF8);
                machine.Cpu.Regs.PC = 0x8000;

                for (int frame = 0; frame < 4; frame++)
                    machine.ExecuteFrame();
                Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);

                machine.Cpu.Regs.PC = 0x8002;
                for (int read = 0; read < 128; read++)
                    machine.DebugReadPort(0x00FE);

                Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);
                Assert.True(machine.MountedTape!.IsPlaybackPaused);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void Machine_DoesNotAutoResumeUserPause_WhenCodeReadsEar()
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var machine = new SpectrumMachine(tempFolder);
                machine.MountTape(new MountedTape(
                    "manual-pause.tap",
                    new[] { TapeBlock.CreatePureTone(pulseLength: 2168, pulseCount: 60000) }));
                Assert.Equal(TapeTransportState.Stopped, machine.ToggleTapeTransport());

                machine.PokeMemory(0x8000, 0xDB); // IN A,(FE)
                machine.PokeMemory(0x8001, 0xFE);
                machine.PokeMemory(0x8002, 0xE6); // AND 40 observes EAR.
                machine.PokeMemory(0x8003, 0x40);
                machine.PokeMemory(0x8004, 0xC3);
                machine.PokeMemory(0x8005, 0x00);
                machine.PokeMemory(0x8006, 0x80);
                machine.Cpu.Regs.PC = 0x8000;

                machine.ExecuteFrame();

                Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);
                Assert.True(machine.MountedTape!.IsPlaybackPaused);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

    }
}
