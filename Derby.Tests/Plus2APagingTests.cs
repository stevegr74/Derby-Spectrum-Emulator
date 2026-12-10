using Xunit;

namespace Derby.Tests
{
    public sealed class Plus2APagingTests
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AsicBus_UsesHardwareFetchPhasesAndRetainsTheLastByte(bool plus3)
        {
            using var fixture = new Plus2ARomFixture();
            var machine = new SpectrumMachine(plus3
                ? SpectrumRomSet.BundledPlus3(fixture.Folder)
                : SpectrumRomSet.BundledPlus2A(fixture.Folder));
            machine.PokeMemory(0x4000, 0x80);
            machine.PokeMemory(0x5800, 0x02);
            machine.PokeMemory(0x4001, 0x82);
            machine.PokeMemory(0x5801, 0x04);

            byte[] expected = [0x81, 0x03, 0x83, 0x05, 0x05, 0x05, 0x05, 0x05];
            for (int phase = 0; phase < expected.Length; phase++)
            {
                machine.SetSnapshotResumeFramePhase(14367 + phase);
                Assert.Equal(expected[phase], machine.DebugReadPort(0x0001));
                Assert.Equal(expected[phase], machine.DebugReadPort(0x0FFD));
                Assert.Equal((byte)0xFF, machine.DebugReadPort(0x00FF));
                Assert.Equal((byte)0xFF, machine.DebugReadPort(0x1001));
            }

            machine.DebugWritePort(0x7FFD, 0x20);
            machine.SetSnapshotResumeFramePhase(14375);
            Assert.Equal((byte)0xFF, machine.DebugReadPort(0x0001));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AsicBus_TimedInSweepsTheFirstFetchWindow(bool plus3)
        {
            using var fixture = new Plus2ARomFixture();
            var machine = new SpectrumMachine(plus3
                ? SpectrumRomSet.BundledPlus3(fixture.Folder)
                : SpectrumRomSet.BundledPlus2A(fixture.Folder));
            machine.PokeMemory(0x4000, 0x80);
            machine.PokeMemory(0x5800, 0x02);
            machine.PokeMemory(0x4001, 0x82);
            machine.PokeMemory(0x5801, 0x04);
            machine.PokeMemory(0x8000, 0xED); // IN A,(C)
            machine.PokeMemory(0x8001, 0x78);
            machine.Cpu.Regs.BC = 0x0FFD;

            byte[] expected = [0xFF, 0x81, 0x03, 0x83, 0x05, 0x05, 0x05, 0x05, 0x05];
            for (int index = 0; index < expected.Length; index++)
            {
                machine.Cpu.Regs.PC = 0x8000;
                machine.SetSnapshotResumeFramePhase(14366 + index - 11);

                machine.ExecuteTimeSlice(1, out _);

                Assert.Equal(expected[index], machine.Cpu.Regs.A);
            }
        }

        [Fact]
        public void AsicBus_KeepsTheOldScreenByteUntilTheNextFetch()
        {
            using var fixture = new Plus2ARomFixture();
            SpectrumMachine machine = fixture.CreateMachine();
            machine.PokeMemory(0x5801, 0x04);
            machine.DebugWritePort(0x7FFD, 7);
            machine.PokeMemory(0xD801, 0x08);
            machine.PokeMemory(0xC002, 0x10);

            machine.SetSnapshotResumeFramePhase(14372);
            machine.DebugWritePort(0x7FFD, 0x0F);
            Assert.Equal((byte)0x05, machine.DebugReadPort(0x0001));
            machine.SetSnapshotResumeFramePhase(14375);
            Assert.Equal((byte)0x11, machine.DebugReadPort(0x0001));
        }

        [Fact]
        public void AsicBus_CpuMemoryCyclesUpdateOnlyContendedRamAndSurviveRestore()
        {
            using var fixture = new Plus2ARomFixture();
            SpectrumMachine machine = fixture.CreateMachine();
            // LD A,(4000); LD (4001),A; LD (8000),A (uncontended).
            byte[] program = [0x3A, 0x00, 0x40, 0x32, 0x01, 0x40, 0x32, 0x00, 0x80];
            for (int i = 0; i < program.Length; i++)
                machine.PokeMemory((ushort)(0x9000 + i), program[i]);

            machine.PokeMemory(0x4000, 0x46);
            machine.Cpu.Regs.PC = 0x9000;
            machine.ExecuteTimeSlice(1, out _);
            Assert.Equal((byte)0x47, machine.DebugReadPort(0x0001));

            machine.Cpu.Regs.A = 0x22;
            machine.ExecuteTimeSlice(1, out _);
            Assert.Equal((byte)0x23, machine.DebugReadPort(0x0001));

            machine.Cpu.Regs.A = 0x60;
            machine.ExecuteTimeSlice(1, out _);
            Assert.Equal((byte)0x23, machine.DebugReadPort(0x0001));

            var live = machine.CaptureQuickState();
            byte[] persistent = machine.CapturePersistentState();
            machine.Reset();
            Assert.Equal((byte)0xFF, machine.DebugReadPort(0x0001));
            machine.RestoreQuickState(live);
            Assert.Equal((byte)0x23, machine.DebugReadPort(0x0001));

            SpectrumMachine restarted = fixture.CreateMachine();
            restarted.RestorePersistentState(persistent);
            Assert.Equal((byte)0x23, restarted.DebugReadPort(0x0001));
        }

        [Fact]
        public void NormalPaging_SelectsAllFourRomBanks()
        {
            using var fixture = new Plus2ARomFixture();
            SpectrumMachine machine = fixture.CreateMachine();

            Assert.Equal((byte)0x10, machine.PeekMemory(0x0000));
            machine.DebugWritePort(0x7FFD, 0x10);
            Assert.Equal((byte)0x11, machine.PeekMemory(0x0000));
            machine.DebugWritePort(0x1FFD, 0x04);
            Assert.Equal((byte)0x13, machine.PeekMemory(0x0000));
            machine.DebugWritePort(0x7FFD, 0x00);
            Assert.Equal((byte)0x12, machine.PeekMemory(0x0000));
        }

        [Fact]
        public void ProductionRomSet_IsRecognisedButKeepsAddressTrapsDisabled()
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            if (!File.Exists(Path.Combine(romFolder, "plus3-3.rom")))
                return;

            var machine = new SpectrumMachine(SpectrumRomSet.BundledPlus2A(romFolder));

            Assert.Equal("Sinclair ZX Spectrum +2A/+3", machine.RomProfile.Name);
            Assert.False(machine.SupportsRomTapeAcceleration);
        }

        [Theory]
        [InlineData(0x01, 0, 1, 2, 3)]
        [InlineData(0x03, 4, 5, 6, 7)]
        [InlineData(0x05, 4, 5, 6, 3)]
        [InlineData(0x07, 4, 7, 6, 3)]
        public void SpecialPaging_MapsAllDocumentedRamConfigurations(
            byte portValue,
            int slot0,
            int slot1,
            int slot2,
            int slot3)
        {
            using var fixture = new Plus2ARomFixture();
            SpectrumMachine machine = fixture.CreateMachine();

            machine.DebugWritePort(0x1FFD, portValue);

            Assert.True(machine.SpecialPagingEnabled);
            Assert.Equal([slot0, slot1, slot2, slot3],
                Enumerable.Range(0, 4).Select(machine.GetMappedRamBankForSlot));
            for (int slot = 0; slot < 4; slot++)
            {
                ushort address = (ushort)(slot * 0x4000);
                machine.PokeMemory(address, (byte)(0x80 + slot));
                Assert.Equal((byte)(0x80 + slot), machine.PeekRamBank(
                    machine.GetMappedRamBankForSlot(slot),
                    0));
            }
        }

        [Fact]
        public void RevisedPartialPortDecoding_AcceptsAliasesAndRejectsStandard128Aliases()
        {
            using var fixture = new Plus2ARomFixture();
            SpectrumMachine plus2A = fixture.CreateMachine();

            plus2A.DebugWritePort(0x5FFD, 0x17);
            Assert.Equal(7, plus2A.PagedRamBank);
            Assert.Equal(1, plus2A.CurrentRomBank);
            plus2A.DebugWritePort(0x1FFD, 0x04);
            Assert.Equal(3, plus2A.CurrentRomBank);

            SpectrumMachine standard128 = fixture.CreateStandard128Machine();
            standard128.DebugWritePort(0x1FFD, 0x05);
            Assert.False(standard128.SpecialPagingEnabled);
            Assert.Equal(0, standard128.CurrentRomBank);
        }

        [Fact]
        public void PagingLock_BlocksBothPagingRegisters()
        {
            using var fixture = new Plus2ARomFixture();
            SpectrumMachine machine = fixture.CreateMachine();

            machine.DebugWritePort(0x7FFD, 0x23);
            machine.DebugWritePort(0x1FFD, 0x07);
            machine.DebugWritePort(0x7FFD, 0x10);

            Assert.True(machine.PagingLocked);
            Assert.False(machine.SpecialPagingEnabled);
            Assert.Equal(3, machine.PagedRamBank);
            Assert.Equal(0, machine.CurrentRomBank);
        }

        [Fact]
        public void QuickState_RestoresSpecialPagingMapAndRam()
        {
            using var fixture = new Plus2ARomFixture();
            SpectrumMachine machine = fixture.CreateMachine();
            machine.DebugWritePort(0x1FFD, 0x07);
            machine.PokeMemory(0x4000, 0xA7);
            SpectrumMachine.QuickState state = machine.CaptureQuickState();

            machine.Reset();
            machine.RestoreQuickState(state);

            Assert.True(machine.SpecialPagingEnabled);
            Assert.Equal([4, 7, 6, 3],
                Enumerable.Range(0, 4).Select(machine.GetMappedRamBankForSlot));
            Assert.Equal((byte)0xA7, machine.PeekRamBank(7, 0));
        }

        private sealed class Plus2ARomFixture : IDisposable
        {
            public Plus2ARomFixture()
            {
                Folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Folder);
                for (int bank = 0; bank < 4; bank++)
                {
                    File.WriteAllBytes(
                        Path.Combine(Folder, $"plus3-{bank}.rom"),
                        Enumerable.Repeat((byte)(0x10 + bank), 0x4000).ToArray());
                }
                File.WriteAllBytes(Path.Combine(Folder, "128-0.rom"), new byte[0x4000]);
                File.WriteAllBytes(Path.Combine(Folder, "128-1.rom"), new byte[0x4000]);
            }

            public string Folder { get; }

            public SpectrumMachine CreateMachine() =>
                new(SpectrumRomSet.BundledPlus2A(Folder));

            public SpectrumMachine CreateStandard128Machine() =>
                new(SpectrumRomSet.Bundled128K(Folder));

            public void Dispose() => Directory.Delete(Folder, recursive: true);
        }
    }
}
