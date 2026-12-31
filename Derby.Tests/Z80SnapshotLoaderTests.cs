using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Derby.Tests
{
    public class Z80SnapshotLoaderTests
    {
        private const int HeaderSizeV1 = 30;
        private const int Ram48Size = 48 * 1024;
        private const int RamBankSize = 16 * 1024;

        private static string CreateTempRoms()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "128-0.rom"), new byte[16384]);
            File.WriteAllBytes(Path.Combine(folder, "128-1.rom"), new byte[16384]);
            return folder;
        }

        [Fact]
        public void LoadZ80v1_Uncompressed_Restores_Registers_And_Memory()
        {
            string tempFolder = CreateTempRoms();
            string snapshotPath = Path.Combine(tempFolder, "test.z80");

            try
            {
                byte[] ram = new byte[Ram48Size];
                ram[0x0000] = 0x42;
                ram[0x4000] = 0x99;
                ram[0x8000] = 0x55;

                byte[] data = BuildV1Snapshot(ram, compressed: false);
                File.WriteAllBytes(snapshotPath, data);

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, snapshotPath);

                Assert.Equal((byte)0x12, machine.Cpu.Regs.A);
                Assert.Equal((byte)0x34, machine.Cpu.Regs.F);
                Assert.Equal((byte)0x56, machine.Cpu.Regs.C);
                Assert.Equal((byte)0x78, machine.Cpu.Regs.B);
                Assert.Equal((byte)0x9A, machine.Cpu.Regs.L);
                Assert.Equal((byte)0xBC, machine.Cpu.Regs.H);
                Assert.Equal((ushort)0x2345, machine.Cpu.Regs.PC);
                Assert.Equal((ushort)0xCDEF, machine.Cpu.Regs.SP);
                Assert.Equal((byte)0x44, machine.Cpu.Regs.I);
                Assert.Equal((byte)0x85, machine.Cpu.Regs.R);
                Assert.Equal((byte)0x66, machine.Cpu.Regs.E);
                Assert.Equal((byte)0x77, machine.Cpu.Regs.D);
                Assert.Equal((byte)0x88, machine.Cpu.Regs.C_);
                Assert.Equal((byte)0x99, machine.Cpu.Regs.B_);
                Assert.Equal((byte)0xAA, machine.Cpu.Regs.E_);
                Assert.Equal((byte)0xBB, machine.Cpu.Regs.D_);
                Assert.Equal((byte)0xCC, machine.Cpu.Regs.L_);
                Assert.Equal((byte)0xDD, machine.Cpu.Regs.H_);
                Assert.Equal((byte)0xEE, machine.Cpu.Regs.A_);
                Assert.Equal((byte)0xF0, machine.Cpu.Regs.F_);
                Assert.Equal((ushort)0x1357, machine.Cpu.Regs.IY);
                Assert.Equal((ushort)0x2468, machine.Cpu.Regs.IX);
                Assert.True(machine.Cpu.IFF1);
                Assert.True(machine.Cpu.IFF2);
                Assert.Equal(2, machine.BorderColor);
                Assert.Equal(0UL, machine.Cpu.TStates);
                Assert.Equal((byte)0x42, machine.PeekMemory(0x4000));
                Assert.Equal((byte)0x99, machine.PeekMemory(0x8000));
                Assert.Equal((byte)0x55, machine.PeekMemory(0xC000));
                Assert.Equal(SpectrumMachine.FrameTStates48, machine.FrameTStates);
                Assert.False(machine.HasAyHardware);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v1_Compressed_Restores_48k_Ram()
        {
            string tempFolder = CreateTempRoms();
            string snapshotPath = Path.Combine(tempFolder, "compressed.z80");

            try
            {
                byte[] ram = new byte[Ram48Size];
                for (int i = 0; i < 16384; i++)
                    ram[i] = 0x00;
                for (int i = 16384; i < 32768; i++)
                    ram[i] = 0x11;
                for (int i = 32768; i < Ram48Size; i++)
                    ram[i] = 0x22;

                ram[0x0001] = 0xED;
                ram[0x4002] = 0x33;
                ram[0x8003] = 0x44;

                byte[] data = BuildV1Snapshot(ram, compressed: true);
                File.WriteAllBytes(snapshotPath, data);

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, snapshotPath);

                Assert.Equal((byte)0x00, machine.PeekMemory(0x4000));
                Assert.Equal((byte)0xED, machine.PeekMemory(0x4001));
                Assert.Equal((byte)0x11, machine.PeekMemory(0x8000));
                Assert.Equal((byte)0x33, machine.PeekMemory(0x8002));
                Assert.Equal((byte)0x22, machine.PeekMemory(0xC000));
                Assert.Equal((byte)0x44, machine.PeekMemory(0xC003));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v1_Ejects_Previously_Mounted_Tape()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                var machine = new SpectrumMachine(tempFolder);
                machine.MountTape(new Tape.MountedTape(
                    "playing.tap",
                    new[] { Tape.TapeBlock.CreatePureTone(pulseLength: 100, pulseCount: 4) }));

                Z80SnapshotLoader.Load(machine, BuildV1Snapshot(new byte[Ram48Size], compressed: false));

                Assert.False(machine.HasMountedTape);
                Assert.Equal(Tape.TapeTransportState.NoTape, machine.TapeTransportState);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v1_With128kSelected_Uses48kTimingWithCompatibleAy()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] ram = new byte[Ram48Size];
                byte[] data = BuildV1Snapshot(ram, compressed: false);

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, data, SpectrumMachineModel.Spectrum128K);

                machine.DebugWritePort(0xFFFD, 0x07);
                machine.DebugWritePort(0xBFFD, 0b0011_1110);
                machine.DebugWritePort(0xFFFD, 0x08);
                machine.DebugWritePort(0xBFFD, 0x0F);

                machine.ExecuteTimeSlice(machine.FrameTStates);

                Assert.Equal(SpectrumMachineModel.Spectrum48K, machine.MachineModel);
                Assert.Equal(SpectrumMachine.FrameTStates48, machine.FrameTStates);
                Assert.True(machine.HasAyHardware);
                Assert.True(machine.HasAudibleOutput);
                Assert.True(machine.TryDequeueCompletedAudioFrame(out var frame));
                Assert.NotNull(frame.AyState);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v1_CanUse48kHardwareFor48kFormatSnapshot()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] ram = new byte[Ram48Size];
                byte[] data = BuildV1Snapshot(ram, compressed: false);

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, data, SpectrumMachineModel.Spectrum48K);

                machine.DebugWritePort(0xFFFD, 0x07);
                machine.DebugWritePort(0xBFFD, 0x0F);

                Assert.Equal(SpectrumMachineModel.Spectrum48K, machine.MachineModel);
                Assert.Equal(SpectrumMachine.FrameTStates48, machine.FrameTStates);
                Assert.False(machine.HasAudibleOutput);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v2_48k_PageBlocks_Restores_48k_Memory()
        {
            string tempFolder = CreateTempRoms();
            string snapshotPath = Path.Combine(tempFolder, "48k-v2.z80");

            try
            {
                byte[] page8 = CreateFilledBank(0x11);
                byte[] page4 = CreateFilledBank(0x22);
                byte[] page5 = CreateFilledBank(0x33);

                page8[0x0001] = 0x7A;
                page4[0x0002] = 0x8B;
                page5[0x0003] = 0x9C;

                byte[] data = BuildExtendedSnapshot(
                    additionalHeaderLength: 23,
                    hardwareMode: 0,
                    last7ffd: 0x00,
                    compressedBlocks: false,
                    (8, page8),
                    (4, page4),
                    (5, page5));

                File.WriteAllBytes(snapshotPath, data);

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, snapshotPath);

                Assert.Equal((ushort)0x3456, machine.Cpu.Regs.PC);
                Assert.Equal((byte)0x11, machine.PeekMemory(0x4000));
                Assert.Equal((byte)0x7A, machine.PeekMemory(0x4001));
                Assert.Equal((byte)0x22, machine.PeekMemory(0x8000));
                Assert.Equal((byte)0x8B, machine.PeekMemory(0x8002));
                Assert.Equal((byte)0x33, machine.PeekMemory(0xC000));
                Assert.Equal((byte)0x9C, machine.PeekMemory(0xC003));
                Assert.Equal(5, machine.BorderColor);
                Assert.True(machine.PagingLocked);
                Assert.Equal(1, machine.CurrentRomBank);
                Assert.Equal(SpectrumMachine.FrameTStates48, machine.FrameTStates);
                Assert.False(machine.HasAyHardware);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v2_48k_MelodikExtension_RestoresCompatibleAyState()
        {
            string tempFolder = CreateTempRoms();
            try
            {
                byte[] data = BuildExtendedSnapshot(
                    additionalHeaderLength: 23,
                    hardwareMode: 0,
                    last7ffd: 0,
                    compressedBlocks: false,
                    (8, CreateFilledBank(0x11)),
                    (4, CreateFilledBank(0x22)),
                    (5, CreateFilledBank(0x33)));
                data[37] = 0x04;
                data[38] = 7;
                data[39 + 7] = 0x3E;

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, data);

                Assert.True(machine.HasAyHardware);
                Assert.Equal((byte)7, machine.Ay.CurrentRegister);
                Assert.Equal((byte)0x3E, machine.Ay.ReadRegister(7));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v2_48k_FullerExtension_IsRejected()
        {
            string tempFolder = CreateTempRoms();
            try
            {
                byte[] data = BuildExtendedSnapshot(
                    additionalHeaderLength: 23,
                    hardwareMode: 0,
                    last7ffd: 0,
                    compressedBlocks: false,
                    (8, CreateFilledBank(0x11)),
                    (4, CreateFilledBank(0x22)),
                    (5, CreateFilledBank(0x33)));
                data[37] = 0x44;

                var machine = new SpectrumMachine(tempFolder);
                NotSupportedException error = Assert.Throws<NotSupportedException>(
                    () => Z80SnapshotLoader.Load(machine, data));

                Assert.Contains("Fuller Box", error.Message, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v2_48k_PageBlocks_Leaves_Resume_Phase_Unchanged()
        {
            string tempFolder = CreateTempRoms();
            string snapshotPath = Path.Combine(tempFolder, "48k-delay.z80");

            try
            {
                byte[] page8 = CreateFilledBank(0x11);
                byte[] page4 = CreateFilledBank(0x22);
                byte[] page5 = CreateFilledBank(0x33);

                byte[] data = BuildExtendedSnapshot(
                    additionalHeaderLength: 23,
                    hardwareMode: 0,
                    last7ffd: 0x00,
                    compressedBlocks: false,
                    (8, page8),
                    (4, page4),
                    (5, page5));

                File.WriteAllBytes(snapshotPath, data);

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, snapshotPath);

                Assert.Equal(0UL, machine.Cpu.TStates);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v3_128k_PageBlocks_Restores_All_Banks_And_Paging_State()
        {
            string tempFolder = CreateTempRoms();
            string snapshotPath = Path.Combine(tempFolder, "128k-v3.z80");

            try
            {
                var pages = new List<(int pageNumber, byte[] data)>();
                for (int page = 3; page <= 10; page++)
                {
                    byte[] bank = CreateFilledBank((byte)(0x10 * (page - 2)));
                    bank[page] = (byte)(0xA0 + page);
                    pages.Add((page, bank));
                }

                byte last7ffd = 0x1F;
                byte[] data = BuildExtendedSnapshot(
                    additionalHeaderLength: 54,
                    hardwareMode: 4,
                    last7ffd: last7ffd,
                    compressedBlocks: true,
                    pages.ToArray());

                File.WriteAllBytes(snapshotPath, data);

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, snapshotPath);

                Assert.Equal((ushort)0x3456, machine.Cpu.Regs.PC);
                Assert.Equal(7, machine.PagedRamBank);
                Assert.Equal(7, machine.ScreenBank);
                Assert.Equal(1, machine.CurrentRomBank);
                Assert.False(machine.PagingLocked);
                Assert.Equal(5, machine.BorderColor);

                Assert.Equal((byte)0x60, machine.PeekMemory(0x4000));
                Assert.Equal((byte)0x30, machine.PeekMemory(0x8000));
                Assert.Equal((byte)0xAA, machine.PeekMemory(0xC00A));

                Assert.Equal((byte)0xA3, machine.GetRamBankCopy(0)[3]);
                Assert.Equal((byte)0xA4, machine.GetRamBankCopy(1)[4]);
                Assert.Equal((byte)0xA5, machine.GetRamBankCopy(2)[5]);
                Assert.Equal((byte)0xA6, machine.GetRamBankCopy(3)[6]);
                Assert.Equal((byte)0xA7, machine.GetRamBankCopy(4)[7]);
                Assert.Equal((byte)0xA8, machine.GetRamBankCopy(5)[8]);
                Assert.Equal((byte)0xA9, machine.GetRamBankCopy(6)[9]);
                Assert.Equal((byte)0xAA, machine.GetRamBankCopy(7)[10]);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Theory]
        [InlineData(55, 7, 0, true, 4, 3)]
        [InlineData(55, 7, 0x80, false, 4, 3)]
        [InlineData(55, 8, 0, true, 4, 3)]
        [InlineData(55, 13, 0, false, 4, 3)]
        [InlineData(54, 7, 0, true, 0, 1)]
        [InlineData(23, 7, 0, true, 0, 1)]
        public void LoadExtendedZ80_Plus2APlus3_RestoresNormalPagingAndAy(
            int headerLength, byte mode, byte flags, bool hasDiskDrive, byte last1ffd, int expectedRom)
        {
            string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(hasDiskDrive
                ? SpectrumRomSet.BundledPlus3(roms)
                : SpectrumRomSet.BundledPlus2A(roms));
            var pages = Enumerable.Range(3, 8).Select(page => (page, CreateFilledBank((byte)page))).ToArray();
            byte[] data = BuildExtendedSnapshot(headerLength, mode, 0x1D, true, pages);
            data[37] = flags;
            data[38] = 8;
            data[47] = 0x0F;
            if (headerLength == 55)
                data[86] = last1ffd;

            Assert.True(Z80SnapshotLoader.TryGetPlus2APlus3Profile(data, out bool declaredDiskDrive));
            Assert.Equal(hasDiskDrive, declaredDiskDrive);
            Z80SnapshotLoader.Load(machine, data);

            Assert.Equal(SpectrumMemoryPagingModel.Plus2APlus3, machine.MemoryPagingModel);
            Assert.Equal(hasDiskDrive, machine.HasPlus3DiskDrive);
            Assert.Equal((ushort)0x3456, machine.Cpu.Regs.PC);
            Assert.Equal(expectedRom, machine.CurrentRomBank);
            Assert.False(machine.SpecialPagingEnabled);
            Assert.Equal(7, machine.ScreenBank);
            Assert.Equal(5, machine.PagedRamBank);
            Assert.Equal((byte)5, machine.PeekMemory(0x8000));
            Assert.Equal((byte)8, machine.PeekMemory(0xC000));
            Assert.Equal((byte)8, machine.Ay.CurrentRegister);
            Assert.Equal((byte)0x0F, machine.Ay.ReadRegister(8));
            for (int bank = 0; bank < 8; bank++)
                Assert.Equal((byte)(bank + 3), machine.GetRamBankCopy(bank)[0]);
        }

        [Theory]
        [InlineData(0x01, 0, 1, 2, 3)]
        [InlineData(0x03, 4, 5, 6, 7)]
        [InlineData(0x05, 4, 5, 6, 3)]
        [InlineData(0x07, 4, 7, 6, 3)]
        public void LoadExtendedZ80_Plus3_RestoresLockedAllRamPaging(byte latch, int a, int b, int c, int d)
        {
            string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(SpectrumRomSet.BundledPlus3(roms));
            var pages = Enumerable.Range(3, 8).Select(page => (page, CreateFilledBank((byte)page))).ToArray();
            byte[] data = BuildExtendedSnapshot(55, 7, 0x38, false, pages);
            data[86] = latch;

            Z80SnapshotLoader.Load(machine, data);
            Assert.True(machine.PagingLocked);
            Assert.True(machine.SpecialPagingEnabled);
            Assert.Equal(7, machine.ScreenBank);
            machine.DebugWritePort(0x1FFD, 0);
            Assert.Equal(new[] { a, b, c, d }, Enumerable.Range(0, 4).Select(machine.GetMappedRamBankForSlot));
            Assert.Equal((byte)(a + 3), machine.PeekMemory(0));
        }

        [Theory]
        [InlineData(54, false)]
        [InlineData(55, true)]
        public void LoadV3_128KWithMgtPagedOut_RestoresAllBanksAndPaging(int headerLength, bool compressed)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            var pages = Enumerable.Range(3, 8).Select(page => (page, CreateFilledBank((byte)page))).ToArray();
            byte[] data = BuildExtendedSnapshot(headerLength, 6, 0x1E, compressed, pages);

            Z80SnapshotLoader.Load(machine, data);

            Assert.Equal(SpectrumMachineModel.Spectrum128K, machine.MachineModel);
            Assert.Equal(0x3456, machine.Cpu.Regs.PC);
            Assert.Equal(6, machine.PagedRamBank);
            Assert.Equal(7, machine.ScreenBank);
            Assert.Equal(1, machine.CurrentRomBank);
            for (int bank = 0; bank < 8; bank++)
                Assert.Equal((byte)(bank + 3), machine.GetRamBankCopy(bank)[0]);
        }

        [Theory]
        [InlineData(23)]
        [InlineData(31)]
        public void LoadEarlierExtendedSnapshot_DoesNotTreatMode6As128K(int headerLength)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            var pages = Enumerable.Range(3, 8).Select(page => (page, CreateFilledBank((byte)page))).ToArray();
            byte[] data = BuildExtendedSnapshot(headerLength, 6, 0, false, pages);

            Assert.Throws<InvalidOperationException>(() => Z80SnapshotLoader.Load(machine, data));
        }

        [Theory]
        [InlineData(54, 3)]
        [InlineData(55, 6)]
        public void LoadV3_PagedMgtRom_RejectsBeforeReset(int headerLength, byte mode)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Cpu.Regs.PC = 0x8123;
            byte[] data = BuildExtendedSnapshot(headerLength, mode, 0, false);
            data[59] = 0xFF;

            Assert.Throws<NotSupportedException>(() => Z80SnapshotLoader.Load(machine, data));
            Assert.Equal(0x8123, machine.Cpu.Regs.PC);
        }

        [Fact]
        public void LoadExtendedZ80_Plus3_RejectsIncompatibleRomsBeforeChangingState()
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Cpu.Regs.PC = 0x8123;
            var pages = Enumerable.Range(3, 8).Select(page => (page, CreateFilledBank((byte)page))).ToArray();
            byte[] data = BuildExtendedSnapshot(55, 7, 0, false, pages);

            Assert.Throws<NotSupportedException>(() => Z80SnapshotLoader.Load(machine, data));
            Assert.Equal((ushort)0x8123, machine.Cpu.Regs.PC);
        }

        [Theory]
        [InlineData(23, 3, 0xD8)]
        [InlineData(31, 3, 0xD8)]
        [InlineData(54, 4, 8)]
        [InlineData(55, 4, 8)]
        public void LoadExtendedZ80_128k_RestoresAyBeforeFirstInstruction(int headerLength, int hardwareMode, int lastAyOut)
        {
            string tempFolder = CreateTempRoms();
            try
            {
                var pages = Enumerable.Range(3, 8).Select(page => (page, new byte[RamBankSize])).ToArray();
                byte[] data = BuildExtendedSnapshot(headerLength, (byte)hardwareMode, 0x10, false, pages);
                data[38] = (byte)lastAyOut;
                data[39] = 0x34;
                data[40] = 0x02;
                data[46] = 0x3E;
                data[47] = 0x0F;

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, data);

                Assert.True(machine.HasAyHardware);
                Assert.Equal((byte)8, machine.Ay.CurrentRegister);
                Assert.Equal((byte)0x0F, machine.DebugReadPort(0xFFFD));
                Assert.Equal((byte)0x34, machine.Ay.ReadRegister(0));

                machine.ExecuteFrame();
                var audio = machine.DrainAudioFrame();
                Assert.Empty(audio.AyWrites);
                Assert.Contains(new Audio.MixedSampleGenerator(44100).GenerateFrameSamples(audio), sample => sample != 0);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80v3_128k_With_31_Byte_Header_Loads_Generic_128k_Path()
        {
            string tempFolder = CreateTempRoms();
            string snapshotPath = Path.Combine(tempFolder, "128k-v3-31.z80");

            try
            {
                var pages = new List<(int pageNumber, byte[] data)>();
                for (int page = 3; page <= 10; page++)
                {
                    byte[] bank = CreateFilledBank((byte)(0x20 + page));
                    bank[page] = (byte)(0xB0 + page);
                    pages.Add((page, bank));
                }

                byte last7ffd = 0x17;
                byte[] data = BuildExtendedSnapshot(
                    additionalHeaderLength: 31,
                    hardwareMode: 4,
                    last7ffd: last7ffd,
                    compressedBlocks: false,
                    pages.ToArray());

                File.WriteAllBytes(snapshotPath, data);

                var machine = new SpectrumMachine(tempFolder);
                Z80SnapshotLoader.Load(machine, snapshotPath);

                Assert.Equal((ushort)0x3456, machine.Cpu.Regs.PC);
                Assert.Equal(7, machine.PagedRamBank);
                Assert.Equal(5, machine.ScreenBank);
                Assert.Equal(1, machine.CurrentRomBank);
                Assert.False(machine.PagingLocked);
                Assert.Equal((byte)0x28, machine.PeekMemory(0x4000));
                Assert.Equal((byte)0x25, machine.PeekMemory(0x8000));
                Assert.Equal((byte)0x2A, machine.PeekMemory(0xC000));
                Assert.Equal((byte)0xB3, machine.GetRamBankCopy(0)[3]);
                Assert.Equal((byte)0xBA, machine.GetRamBankCopy(7)[10]);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadZ80_Rejects_Unsupported_Hardware_Mode()
        {
            string tempFolder = CreateTempRoms();
            string snapshotPath = Path.Combine(tempFolder, "unsupported.z80");

            try
            {
                byte[] page8 = CreateFilledBank(0x11);
                byte[] page4 = CreateFilledBank(0x22);
                byte[] page5 = CreateFilledBank(0x33);

                byte[] data = BuildExtendedSnapshot(
                    additionalHeaderLength: 23,
                    hardwareMode: 2,
                    last7ffd: 0x00,
                    compressedBlocks: false,
                    (8, page8),
                    (4, page4),
                    (5, page5));

                File.WriteAllBytes(snapshotPath, data);

                var machine = new SpectrumMachine(tempFolder);

                Assert.Throws<InvalidOperationException>(() =>
                    Z80SnapshotLoader.Load(machine, snapshotPath));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        private static byte[] BuildV1Snapshot(byte[] ram, bool compressed)
        {
            if (ram.Length != Ram48Size)
                throw new ArgumentException("RAM must be exactly 48K.", nameof(ram));

            var data = new List<byte>(HeaderSizeV1 + ram.Length + 4);
            AppendCommonHeader(data, pc: 0x2345, flagsByte12: (byte)(0x04 | 0x01 | (compressed ? 0x20 : 0x00)));
            data.Add(0x01);
            data.Add(0x01);
            data.Add(0x02);

            if (compressed)
            {
                data.AddRange(CompressBlock(ram));
                data.Add(0x00);
                data.Add(0xED);
                data.Add(0xED);
                data.Add(0x00);
            }
            else
            {
                data.AddRange(ram);
            }

            return data.ToArray();
        }

        private static byte[] BuildExtendedSnapshot(
            int additionalHeaderLength,
            byte hardwareMode,
            byte last7ffd,
            bool compressedBlocks,
            params (int pageNumber, byte[] data)[] pages)
        {
            var data = new List<byte>();
            AppendCommonHeader(data, pc: 0x0000, flagsByte12: 0x0B);
            data.Add(0x01);
            data.Add(0x01);
            data.Add(0x02);

            data.Add((byte)(additionalHeaderLength & 0xFF));
            data.Add((byte)(additionalHeaderLength >> 8));

            var additional = new byte[additionalHeaderLength];
            additional[0] = 0x56;
            additional[1] = 0x34;
            additional[2] = hardwareMode;
            if (additionalHeaderLength >= 4)
                additional[3] = last7ffd;
            data.AddRange(additional);

            foreach (var (pageNumber, pageData) in pages)
            {
                if (pageData.Length != RamBankSize)
                    throw new ArgumentException("Each page must be exactly 16K.", nameof(pages));

                if (compressedBlocks)
                {
                    byte[] compressed = CompressBlock(pageData).ToArray();
                    data.Add((byte)(compressed.Length & 0xFF));
                    data.Add((byte)(compressed.Length >> 8));
                    data.Add((byte)pageNumber);
                    data.AddRange(compressed);
                }
                else
                {
                    data.Add(0xFF);
                    data.Add(0xFF);
                    data.Add((byte)pageNumber);
                    data.AddRange(pageData);
                }
            }

            return data.ToArray();
        }

        private static void AppendCommonHeader(List<byte> data, ushort pc, byte flagsByte12)
        {
            data.Add(0x12);
            data.Add(0x34);
            data.Add(0x56);
            data.Add(0x78);
            data.Add(0x9A);
            data.Add(0xBC);
            data.Add((byte)(pc & 0xFF));
            data.Add((byte)(pc >> 8));
            data.Add(0xEF);
            data.Add(0xCD);
            data.Add(0x44);
            data.Add(0x05);
            data.Add(flagsByte12);
            data.Add(0x66);
            data.Add(0x77);
            data.Add(0x88);
            data.Add(0x99);
            data.Add(0xAA);
            data.Add(0xBB);
            data.Add(0xCC);
            data.Add(0xDD);
            data.Add(0xEE);
            data.Add(0xF0);
            data.Add(0x57);
            data.Add(0x13);
            data.Add(0x68);
            data.Add(0x24);
        }

        private static byte[] CreateFilledBank(byte value)
        {
            byte[] bank = new byte[RamBankSize];
            for (int i = 0; i < bank.Length; i++)
                bank[i] = value;
            return bank;
        }

        private static ulong ExtractFirstInterruptAcceptTStates(string[] events)
        {
            foreach (string line in events)
            {
                int acceptIndex = line.IndexOf("INT_ACCEPT", StringComparison.Ordinal);
                if (acceptIndex < 0 || line.Contains("return=", StringComparison.Ordinal) == false)
                    continue;

                int tIndex = line.IndexOf("T=", StringComparison.Ordinal);
                if (tIndex < 0)
                    continue;

                int pcIndex = line.IndexOf("PC=", StringComparison.Ordinal);
                if (pcIndex <= tIndex)
                    continue;

                string tToken = line.Substring(tIndex + 2, pcIndex - (tIndex + 2)).Trim();
                if (ulong.TryParse(tToken, out ulong tStates))
                    return tStates;
            }

            throw new InvalidOperationException("No INT_ACCEPT event found in interrupt log.");
        }

        private static IEnumerable<byte> CompressBlock(byte[] data)
        {
            int index = 0;
            while (index < data.Length)
            {
                byte value = data[index];
                int runLength = 1;

                while (index + runLength < data.Length &&
                       data[index + runLength] == value &&
                       runLength < 255)
                {
                    runLength++;
                }

                bool shouldEncodeRun = runLength >= 5 || (value == 0xED && runLength >= 2);
                if (shouldEncodeRun)
                {
                    yield return 0xED;
                    yield return 0xED;
                    yield return (byte)runLength;
                    yield return value;
                    index += runLength;
                    continue;
                }

                yield return value;
                index++;

                if (value == 0xED && index < data.Length)
                {
                    yield return data[index];
                    index++;
                }
            }
        }
    }
}
