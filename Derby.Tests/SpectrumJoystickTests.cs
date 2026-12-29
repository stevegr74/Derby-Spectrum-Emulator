using System.Reflection;
using Derby.Input;
using Xunit;

namespace Derby.Tests
{
    public sealed class SpectrumJoystickTests
    {
        [Theory]
        [InlineData(SpectrumJoystickState.None, 0xFF)]
        [InlineData(SpectrumJoystickState.Up, 0xFE)]
        [InlineData(SpectrumJoystickState.Down, 0xFD)]
        [InlineData(SpectrumJoystickState.Left, 0xFB)]
        [InlineData(SpectrumJoystickState.Right, 0xF7)]
        [InlineData(SpectrumJoystickState.Fire, 0x7F)]
        [InlineData(SpectrumJoystickState.Left | SpectrumJoystickState.Up | SpectrumJoystickState.Fire, 0x7A)]
        [InlineData(SpectrumJoystickState.All, 0x70)]
        public void Fuller_ActiveLowReadsMatchOnCpuAndDebugger(SpectrumJoystickState state, int expected)
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(SpectrumJoystickInterface.Fuller, state);
            Assert.Equal(expected, machine.DebugReadPort(0x007F));
            Assert.Equal(expected, ReadThroughCpu(machine, 0xAB7F));
            Assert.Equal(0x1F, machine.DebugReadPort(0xE7FE) & 0x1F);
        }

        [Fact]
        public void Fuller_ClaimsOnlySelectedLowByteAndReleasesItOnDisconnect()
        {
            var inputs = new JoystickInputs();
            Assert.False(FullerJoystick.TryRead(0x007F, inputs, out _));
            inputs.Set(SpectrumJoystickInterface.Fuller, SpectrumJoystickState.None);
            for (int address = 0; address <= ushort.MaxValue; address++)
            {
                bool claimed = FullerJoystick.TryRead((ushort)address, inputs, out byte value);
                Assert.Equal((address & 0xFF) == 0x7F, claimed);
                if (claimed)
                    Assert.Equal(0xFF, value);
            }
            inputs.Clear();
            Assert.False(FullerJoystick.TryRead(0xFF7F, inputs, out _));
        }

        [Fact]
        public void Fuller_RestoreUsesLiveInputAndDoesNotAttachToAnotherMachine()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(SpectrumJoystickInterface.Fuller, SpectrumJoystickState.Fire);
            byte[] saved = machine.CapturePersistentState();
            machine.SetJoystickState(SpectrumJoystickInterface.Fuller, SpectrumJoystickState.Left);
            machine.RestorePersistentState(saved);
            Assert.Equal(0xFB, machine.DebugReadPort(0x007F));

            var fresh = new SpectrumMachine(roms.Path);
            fresh.RestorePersistentState(saved);
            Assert.False(fresh.IsJoystickInterfaceActive(SpectrumJoystickInterface.Fuller));
        }

        [Fact]
        public void Fuller_ReadsCoexistWithAmxYWritesAndKempstonFire()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetMouseType(SpectrumMouseType.Amx);
            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, SpectrumJoystickState.Fire);
            machine.SetJoystickState(SpectrumJoystickInterface.Fuller, SpectrumJoystickState.Down);
            machine.DebugWritePort(0x427F, 0x42);
            machine.DebugWritePort(0x877F, 0x87);
            machine.UpdateMouse(0, -1, SpectrumMouseButtons.None);
            Assert.Equal(0xFD, ReadThroughCpu(machine, 0x427F));
            Assert.Equal((byte)0x42, machine.Cpu.AcknowledgePeripheralInterrupt!.Invoke());
            Assert.Equal(1, machine.DebugReadPort(0x003F));
            machine.Cpu.ReturnPeripheralInterrupt!.Invoke();
            machine.SetMouseType(SpectrumMouseType.Off);
            Assert.Equal(0x10, machine.DebugReadPort(0x001F));
            Assert.Equal(0xFD, machine.DebugReadPort(0x007F));
        }

        [Fact]
        public void Kempston_OnlyClaimsLowByte1F_EvenWhenNeutral()
        {
            var inputs = new JoystickInputs();
            for (int low = 0; low <= byte.MaxValue; low++)
            {
                bool claimed = KempstonJoystick.TryRead((ushort)low, inputs, out byte value);
                Assert.Equal(low == 0x1F, claimed);
                if (claimed)
                    Assert.Equal(0, value);
            }
        }

        [Fact]
        public void Kempston_DecodesEveryHighByteAndIgnoresWrites()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, SpectrumJoystickState.Left | SpectrumJoystickState.Fire);
            for (int high = 0; high < 256; high++)
            {
                ushort port = (ushort)((high << 8) | 0x1F);
                machine.DebugWritePort(port, 0);
                Assert.Equal(0x12, machine.DebugReadPort(port));
            }
        }

        [Fact]
        public void Kempston_LeavesKeyboardAndSinclairInputIndependent()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetKey(4, 4, true); // 6
            machine.SetJoystickState(SpectrumJoystickInterface.SinclairKeys6To0, SpectrumJoystickState.Left);
            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, SpectrumJoystickState.Fire);
            Assert.Equal(0x10, machine.ReadPort(0xEF1F));
            Assert.Equal(0x0F, machine.ReadPort(0xEF1E) & 0x1F);
            machine.ClearJoystick();
            Assert.Equal(0x0F, machine.ReadPort(0xEFFE) & 0x1F);
            Assert.Equal(0, machine.ReadPort(0xEF1F));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Restore_ReinstatesAmxPortPriorityButUsesCurrentJoystickInput(bool persistent)
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetMouseType(SpectrumMouseType.Amx);
            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, SpectrumJoystickState.Fire);
            var state = machine.CaptureQuickState();
            byte[] archive = machine.CapturePersistentState();
            machine.SetMouseType(SpectrumMouseType.Off);
            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, SpectrumJoystickState.Down);
            if (persistent)
                machine.RestorePersistentState(archive);
            else
                machine.RestoreQuickState(state);

            Assert.Equal(0, machine.ReadPort(0x001F));
            Assert.Equal(0, ReadThroughCpu(machine, 0xAB1F));
            machine.SetMouseType(SpectrumMouseType.Off);
            Assert.Equal(4, ReadThroughCpu(machine, 0xAB1F));
        }

        [Fact]
        public void Reset_PreservesHeldKempstonInputUntilHostClearsIt()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, SpectrumJoystickState.Up);
            machine.Reset(SpectrumMachineModel.Spectrum128K);
            Assert.True(machine.IsJoystickInterfaceActive(SpectrumJoystickInterface.Kempston));
            Assert.Equal(8, machine.ReadPort(0x001F));
            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, SpectrumJoystickState.None);
            Assert.True(machine.IsJoystickInterfaceActive(SpectrumJoystickInterface.Kempston));
            Assert.Equal(0, machine.ReadPort(0x001F));
        }

        private static byte ReadThroughCpu(SpectrumMachine machine, ushort port)
        {
            machine.PokeMemory(0x8000, 0xED);
            machine.PokeMemory(0x8001, 0x78); // IN A,(C)
            machine.Cpu.Regs.PC = 0x8000;
            machine.Cpu.Regs.BC = port;
            machine.Cpu.Step();
            return machine.Cpu.Regs.A;
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void KempstonPort_ReturnsActiveHighState_InBothMachineModels(SpectrumMachineModel model)
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.Reset(model);
            machine.SetJoystickState(
                SpectrumJoystickInterface.Kempston,
                SpectrumJoystickState.Right |
                SpectrumJoystickState.Up |
                SpectrumJoystickState.Fire);

            Assert.Equal(0x19, machine.DebugReadPort(0x001F));
            Assert.Equal(0x19, machine.DebugReadPort(0xAB1F));
        }

        [Fact]
        public void KempstonState_MasksUnsupportedBits_AndCanBeCleared()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);

            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, (SpectrumJoystickState)0xFF);
            Assert.Equal(SpectrumJoystickState.All, machine.GetJoystickState(SpectrumJoystickInterface.Kempston));
            Assert.True(machine.IsJoystickInterfaceActive(SpectrumJoystickInterface.Kempston));
            Assert.Equal(0x1F, machine.DebugReadPort(0x001F));

            machine.ClearJoystick();
            Assert.Equal(SpectrumJoystickState.None, machine.GetJoystickState(SpectrumJoystickInterface.Kempston));
            Assert.False(machine.IsJoystickInterfaceActive(SpectrumJoystickInterface.Kempston));
            Assert.Equal(0x00, machine.DebugReadPort(0x001F));
        }

        [Fact]
        public void KempstonPort_IsPresentAndNeutralWithoutAHostController()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);

            Assert.False(machine.IsJoystickInterfaceActive(SpectrumJoystickInterface.Kempston));
            Assert.Equal(0x00, machine.DebugReadPort(0x001F));
            Assert.Equal(0x00, machine.DebugReadPort(0xAB1F));
        }

        [Fact]
        public void NonKempstonOddPort_StillUsesFloatingBus()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, SpectrumJoystickState.All);

            Assert.NotEqual(0x1F, machine.DebugReadPort(0x003F));
        }

        [Fact]
        public void TimedPortRead_UsesKempstonState()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(
                SpectrumJoystickInterface.Kempston,
                SpectrumJoystickState.Left | SpectrumJoystickState.Down);
            MethodInfo readPortTimed = typeof(SpectrumMachine).GetMethod(
                "ReadPortTimed",
                BindingFlags.Instance | BindingFlags.NonPublic)!;

            byte value = (byte)readPortTimed.Invoke(machine, [unchecked((ushort)0xFF1F), 3])!;

            Assert.Equal(0x06, value);
        }

        [Fact]
        public void SinclairKeysSixThroughZero_MapToInterfaceTwoSocketOne()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(
                SpectrumJoystickInterface.SinclairKeys6To0,
                SpectrumJoystickState.Left | SpectrumJoystickState.Up | SpectrumJoystickState.Fire);

            Assert.Equal(0x0C, machine.DebugReadPort(0xEFFE) & 0x1F);
            Assert.Equal(0x1F, machine.DebugReadPort(0xF7FE) & 0x1F);
        }

        [Fact]
        public void Cursor_MapsDirectionsAndFireToCursorKeysAndZero()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(
                SpectrumJoystickInterface.Cursor,
                SpectrumJoystickState.Left |
                SpectrumJoystickState.Right |
                SpectrumJoystickState.Down |
                SpectrumJoystickState.Up |
                SpectrumJoystickState.Fire);

            Assert.Equal(0x0F, machine.DebugReadPort(0xF7FE) & 0x1F); // 5
            Assert.Equal(0x02, machine.DebugReadPort(0xEFFE) & 0x1F); // 6, 7, 8, 0
        }

        [Fact]
        public void SinclairKeysOneThroughFive_MapToInterfaceTwoSocketTwo()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(
                SpectrumJoystickInterface.SinclairKeys1To5,
                SpectrumJoystickState.Right | SpectrumJoystickState.Down | SpectrumJoystickState.Fire);

            Assert.Equal(0x09, machine.DebugReadPort(0xF7FE) & 0x1F);
            Assert.Equal(0x1F, machine.DebugReadPort(0xEFFE) & 0x1F);
        }

        [Fact]
        public void SinclairJoystickAndKeyboardContributionsRemainIndependent()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetKey(row: 4, bit: 3, pressed: true); // 7
            machine.SetJoystickState(SpectrumJoystickInterface.SinclairKeys6To0, SpectrumJoystickState.Left); // 6

            Assert.Equal(0x07, machine.DebugReadPort(0xEFFE) & 0x1F);

            machine.SetJoystickState(SpectrumJoystickInterface.SinclairKeys6To0, SpectrumJoystickState.None);
            Assert.Equal(0x17, machine.DebugReadPort(0xEFFE) & 0x1F);
        }

        [Fact]
        public void BothSinclairJoysticks_AreReadableSimultaneously()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(
                SpectrumJoystickInterface.SinclairKeys1To5,
                SpectrumJoystickState.Left | SpectrumJoystickState.Fire);
            machine.SetJoystickState(
                SpectrumJoystickInterface.SinclairKeys6To0,
                SpectrumJoystickState.Right | SpectrumJoystickState.Up);

            Assert.Equal(0x0E, machine.DebugReadPort(0xF7FE) & 0x1F); // 1 and 5
            Assert.Equal(0x15, machine.DebugReadPort(0xEFFE) & 0x1F); // 7 and 9
        }

        [Fact]
        public void BothSocketsAndCursor_CombineWithPhysicalKeysAcrossSelectedRows()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetKey(3, 1, true); // 2
            machine.SetKey(4, 3, true); // 7
            machine.SetJoystickState(SpectrumJoystickInterface.SinclairKeys1To5, SpectrumJoystickState.Fire); // 5
            machine.SetJoystickState(SpectrumJoystickInterface.SinclairKeys6To0, SpectrumJoystickState.Left); // 6
            machine.SetJoystickState(SpectrumJoystickInterface.Cursor, SpectrumJoystickState.Fire); // 0

            Assert.Equal(0x0D, machine.DebugReadPort(0xF7FE) & 0x1F);
            Assert.Equal(0x06, machine.DebugReadPort(0xEFFE) & 0x1F);
            Assert.Equal(0x04, ReadThroughCpu(machine, 0xE7FE) & 0x1F);
            Assert.Equal(0x1F, machine.DebugReadPort(0xFEFE) & 0x1F);

            machine.ClearJoystick();
            Assert.Equal(0x15, ReadThroughCpu(machine, 0xE7FE) & 0x1F);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SharedDigit_RemainsPressedUntilAllThreeSourcesReleaseIt(bool releaseKeyFirst)
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetKey(4, 0, true); // 0
            machine.SetJoystickState(SpectrumJoystickInterface.Cursor, SpectrumJoystickState.Fire);
            machine.SetJoystickState(SpectrumJoystickInterface.SinclairKeys6To0, SpectrumJoystickState.Fire);
            if (releaseKeyFirst)
                machine.SetKey(4, 0, false);
            else
                machine.SetJoystickState(SpectrumJoystickInterface.Cursor, SpectrumJoystickState.None);
            Assert.Equal(0x1E, machine.DebugReadPort(0xEFFE) & 0x1F);
            machine.SetJoystickState(SpectrumJoystickInterface.SinclairKeys6To0, SpectrumJoystickState.None);
            Assert.Equal(0x1E, ReadThroughCpu(machine, 0xEFFE) & 0x1F);
            machine.SetKey(4, 0, false);
            machine.SetJoystickState(SpectrumJoystickInterface.Cursor, SpectrumJoystickState.None);
            Assert.Equal(0x1F, machine.DebugReadPort(0xEFFE) & 0x1F);
        }

        [Fact]
        public void CursorAndSinclairInputs_CombineOnSharedKeyboardRows()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(SpectrumJoystickInterface.Cursor, SpectrumJoystickState.Left);
            machine.SetJoystickState(SpectrumJoystickInterface.SinclairKeys1To5, SpectrumJoystickState.Fire);

            Assert.Equal(0x0F, machine.DebugReadPort(0xF7FE) & 0x1F); // 5 from both mappings
        }

        [Theory]
        [InlineData(SpectrumJoystickInterface.None)]
        [InlineData(SpectrumJoystickInterface.Cursor)]
        [InlineData(SpectrumJoystickInterface.SinclairKeys6To0)]
        [InlineData(SpectrumJoystickInterface.SinclairKeys1To5)]
        public void NonKempstonInterfaces_LeaveKempstonPortNeutral(SpectrumJoystickInterface joystickInterface)
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(joystickInterface, SpectrumJoystickState.All);

            Assert.Equal(0x00, machine.DebugReadPort(0x001F));
        }

        [Fact]
        public void RzxInputTakesPrecedenceOverLiveKempstonState()
        {
            using var roms = TestRomFolder.Create();
            var machine = new SpectrumMachine(roms.Path);
            machine.SetJoystickState(SpectrumJoystickInterface.Kempston, SpectrumJoystickState.All);
            var replay = new RzxPlaybackSession("input.rzx", [new RzxFrame(1, [0x12, 0x0A], false)]);
            Assert.True(replay.TryBeginNextFrame(out _));
            machine.AttachRzxPlayback(replay);

            Assert.Equal(0x12, machine.DebugReadPort(0x001F));

            MethodInfo readPortTimed = typeof(SpectrumMachine).GetMethod(
                "ReadPortTimed",
                BindingFlags.Instance | BindingFlags.NonPublic)!;
            Assert.Equal(0x0A, (byte)readPortTimed.Invoke(machine, [unchecked((ushort)0x001F), 3])!);
        }

        private sealed class TestRomFolder : IDisposable
        {
            private TestRomFolder(string path) => Path = path;

            public string Path { get; }

            public static TestRomFolder Create()
            {
                string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(path);
                File.WriteAllBytes(System.IO.Path.Combine(path, "128-0.rom"), new byte[16384]);
                File.WriteAllBytes(System.IO.Path.Combine(path, "128-1.rom"), new byte[16384]);
                return new TestRomFolder(path);
            }

            public void Dispose() => Directory.Delete(Path, true);
        }
    }
}
