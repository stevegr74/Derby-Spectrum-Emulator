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
        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void TimedBasicHeader_LoadsThroughNativeRomWithoutTraps(SpectrumMachineModel model)
        {
            string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(model == SpectrumMachineModel.Spectrum48K
                ? SpectrumRomSet.Bundled48K(roms) : SpectrumRomSet.Bundled128K(roms));
            byte[] program = BuildBasicProgram(BuildBasicLine(10,
                Token(244), Ascii("36864"), NumberMarker(36864), Ascii(","), Ascii("123"), NumberMarker(123)));
            byte[] header = BuildHeaderBlock(0, "NATIVE", (ushort)program.Length, 10, (ushort)program.Length);
            TapeBlock Timed(byte[] bytes, byte bits = 8) =>
                TapeBlock.CreateTurboByteStreamData(bytes, 2160, 8000, 690, 710, 850, 1700, bits, 1000);
            var data = TapLoader.ParseBlocks(BuildTap(BuildDataBlock(program)))[0];
            TapeBlock[] blocks = [Timed(header), data];
            var plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.NonStandardTimingBasicHeader, plan.ReasonCode);
            Assert.False(TapeExecutionEngine.CanInstantLoadNativeTape(plan.ReasonCode, blocks));
            Assert.Equal(1, TapeExecutionEngine.GetProtectedLiveTapeTimingDivisor(plan.Strategy, blocks));
            Assert.Equal(TapeLoadStrategy.MountedRealtime,
                TapeLoadPlanner.Create(machine, [Timed(header, 7), data]).Strategy);
            var corrupt = (byte[])header.Clone();
            corrupt[^1] ^= 1;
            Assert.Equal(TapeLoadStrategy.MountedRealtime,
                TapeLoadPlanner.Create(machine, [Timed(corrupt), data]).Strategy);

            TapeExecutionEngine.Execute(machine, "timed.tzx", blocks, plan, instantLoading: true);
            for (int frame = 0; frame < 900 && machine.PeekMemory(0x9000) != 123; frame++)
                machine.ExecuteFrame();
            Assert.Equal(123, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void InstantTapeLoading_AcceleratesNativeRomReadsOnlyWhenOptedIn(SpectrumMachineModel model)
        {
            string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
            SpectrumRomSet romSet = model == SpectrumMachineModel.Spectrum48K
                ? SpectrumRomSet.Bundled48K(roms) : SpectrumRomSet.Bundled128K(roms);
            byte[] UsrLine(ushort address) => BuildBasicLine(10,
                Token(249), Token(192), Ascii(address.ToString()), NumberMarker(address));
            byte[] program = UsrLine((ushort)(SpectrumRomWorkspace.BasicProgramStart + UsrLine(24000).Length + 3));
            byte[] loader =
            [
                0xDD, 0x21, 0x00, 0x90, // LD IX,$9000
                0x11, 0x01, 0x00, 0x3E, 0xFF, 0x37, 0xCD, 0x56, 0x05,
                0x11, 0x01, 0x00, 0x3E, 0xFF, 0x37, 0xCD, 0x56, 0x05,
                0x18, 0xFE
            ];
            byte[] basic = [..program, 0x41, (byte)loader.Length, 0, ..loader];
            var blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)basic.Length, 5, (ushort)program.Length),
                BuildDataBlock(basic), BuildDataBlock([0xA5]), BuildDataBlock([0x5A])));
            var normal = new SpectrumMachine(romSet);
            var instant = new SpectrumMachine(romSet);
            TapeLoadPlan plan = TapeLoadPlanner.Create(instant, blocks);
            Assert.Equal(TapeLoadPlanReason.NonCanonicalBasicProgram, plan.ReasonCode);
            TapeExecutionEngine.Execute(normal, "native.tap", blocks, plan);
            TapeExecutionEngine.Execute(instant, "native.tap", blocks, plan, instantLoading: true);

            for (int frame = 0; frame < 350; frame++)
            {
                normal.ExecuteFrame();
                instant.ExecuteFrame();
            }
            Assert.Equal((byte)0, normal.PeekMemory(0x9001));
            Assert.Equal((byte)0xA5, instant.PeekMemory(0x9000));
            Assert.Equal((byte)0x5A, instant.PeekMemory(0x9001));
            Assert.Equal(TapeTransportState.Ended, instant.TapeTransportState);
            Assert.Equal(model, instant.MachineModel);

            for (int frame = 0; frame < 2000 && normal.TapeTransportState != TapeTransportState.Ended; frame++)
                normal.ExecuteFrame();
            Assert.Equal((byte)0xA5, normal.PeekMemory(0x9000));
            Assert.Equal((byte)0x5A, normal.PeekMemory(0x9001));
            Assert.Equal(TapeTransportState.Ended, normal.TapeTransportState);
        }

        [Theory]
        [InlineData(1, true)]
        [InlineData(255, false)]
        public void InstantTapeLoading_RequiresBasicLinesToFitRecordedData(byte secondLineLength, bool eligible)
        {
            byte[] line = BuildBasicLine(10, Token(226));
            byte[] program = [..line, 0x00, 0x14, secondLineLength, 0x00, 0x0D];
            var blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)(program.Length - 1)),
                BuildDataBlock(program)));

            Assert.True(TapLoader.HasNonCanonicalLeadingBasicProgram(blocks));
            Assert.Equal(eligible, TapeExecutionEngine.CanInstantLoadNativeTape(
                TapeLoadPlanReason.NonCanonicalBasicProgram, blocks));
        }

        [Fact]
        public void InstantTapeLoading_RejectsProtectedSignalsStopsAndInvalidRecords()
        {
            TapeBlock Data(byte[] bytes, ushort pilotCount = 3223, int? logicalLength = null) =>
                TapeBlock.CreateData(bytes, 2168, pilotCount, 667, 735, 855, 1710, 8, 1000,
                    romRecordByteCount: logicalLength);
            TapeBlock standard = Data([0xFF, 0x5A, 0xA5]);
            bool Eligible(params TapeBlock[] blocks) =>
                TapeExecutionEngine.CanInstantLoadNativeTape(TapeLoadPlanReason.NonCanonicalBasicProgram, blocks);

            Assert.True(Eligible(standard));
            Assert.False(Eligible(standard, TapeBlock.CreatePureTone(700, 50)));
            Assert.False(Eligible(standard, TapeBlock.CreateStopTape()));
            Assert.False(Eligible(standard, Data([0xFF, 0x5A, 0xA5], pilotCount: 1000)));
            Assert.False(Eligible(standard, Data([0xFF, 0x5A, 0x00])));
            Assert.False(Eligible(standard, Data([0xFF, 0x5A, 0xA5, 0], logicalLength: 3)));
            Assert.False(TapeExecutionEngine.CanInstantLoadNativeTape(
                TapeLoadPlanReason.HeaderlessContinuationRequiresNativeLoad, [standard]));
        }

        [Theory]
        [InlineData("+2")]
        [InlineData("+2A")]
        [InlineData("+3")]
        public void KnownAmstradMenu_StartsBasicTapeWithoutRomTraps(string model)
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            SpectrumRomSet romSet = model switch
            {
                "+2" => SpectrumRomSet.BundledPlus2(romFolder),
                "+2A" => SpectrumRomSet.BundledPlus2A(romFolder),
                "+3" => SpectrumRomSet.BundledPlus3(romFolder),
                _ => throw new ArgumentOutOfRangeException(nameof(model))
            };
            var machine = new SpectrumMachine(romSet);
            byte[] program = BuildBasicProgram(BuildBasicLine(10,
                Token(244), Ascii("36864"), NumberMarker(36864), Ascii(","), Ascii("123"), NumberMarker(123)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program)));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            TapeExecutionResult result = TapLoader.ExecutePlan(machine, "rom-menu.tap", blocks, plan);
            Assert.Equal(TapeLoadPlanReason.NativeMenuWithoutAcceleration, result.ReasonCode);
            Assert.Equal(0, result.ConsumedBlockCount);
            Assert.False(machine.SupportsRomTapeAcceleration);
            Assert.Equal(romSet.PagingModel, machine.MemoryPagingModel);
            for (int frame = 0; frame < 700; frame++)
                machine.ExecuteFrame();

            Assert.Equal((byte)123, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void LeadingCodePair_LoadsThroughRomWithoutStartingCode(SpectrumMachineModel model)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] code = [0x76, 0xA5];
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(3, "DATA", (ushort)code.Length, 0x9000, 0),
                BuildDataBlock(code)));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            TapeExecutionResult result = TapLoader.ExecutePlan(machine, "code.tap", blocks, plan);

            Assert.Equal(TapeLoadPlanReason.LeadingCodeRequiresNativeLoad, result.ReasonCode);
            Assert.Equal(0, result.ConsumedBlockCount);
            Assert.Equal(model, machine.MachineModel);
            for (int frame = 0; frame < 650; frame++)
                machine.ExecuteFrame();

            Assert.Equal((byte)0x76, machine.PeekMemory(0x9000));
            Assert.Equal((byte)0xA5, machine.PeekMemory(0x9001));
            Assert.InRange(machine.Cpu.Regs.PC, (ushort)0, (ushort)0x3FFF);
        }

        [Fact]
        public void AutorunBetweenBasicLines_StartsAtNextLineInNativeRom()
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(SpectrumMachineModel.Spectrum48K);
            byte[] program = BuildBasicProgram(BuildBasicLine(10,
                Token(244), Ascii("36864"), NumberMarker(36864), Ascii(","), Ascii("123"), NumberMarker(123)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 5, (ushort)program.Length),
                BuildDataBlock(program)));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.NonCanonicalBasicProgram, plan.ReasonCode);
            TapLoader.ExecutePlan(machine, "sparse-lines.tap", blocks, plan);
            for (int frame = 0; frame < 650; frame++)
                machine.ExecuteFrame();

            Assert.Equal((byte)123, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, false)]
        [InlineData(SpectrumMachineModel.Spectrum48K, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, false)]
        [InlineData(SpectrumMachineModel.Spectrum128K, true)]
        public void ProtectedMachineCodeHandoff_PreservesCodePauseBeforeTurboPilot(
            SpectrumMachineModel model, bool instantLoading)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(253), Ascii("28671"), NumberMarker(28671)),
                BuildBasicLine(20, Token(239), Ascii("\"ENGINE\""), Token(175), Ascii("28672"), NumberMarker(28672)),
                BuildBasicLine(30, Token(249), Token(192), Ascii("28672"), NumberMarker(28672)));
            byte[] code = [0x3E, 0xA5, 0x32, 0x00, 0x90, 0xC9];
            var blocks = new List<TapeBlock>(TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "ENGINE", (ushort)code.Length, 0x7000, 0),
                BuildDataBlock(code))));
            blocks[3] = TapeBlock.CreateData(BuildDataBlock(code), 2168, 3223, 667, 735, 855, 1710, 8, 2000);
            blocks.Add(TapeBlock.CreateTurboByteStreamData([0xFF, 0xA5, 0x5A], 2140, 2800, 670, 730, 470, 940, 8, 0));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.ProtectedMachineCodeHandoffRequiresNativeLoad, plan.ReasonCode);
            int? blockAtUsr = null;
            var beforeInstruction = machine.Cpu.BeforeInstruction;
            machine.Cpu.BeforeInstruction = cpu =>
            {
                if (cpu.Regs.PC == 0x7000 && !blockAtUsr.HasValue)
                    blockAtUsr = machine.CaptureTapeDeck()?.BlockIndex;
                return beforeInstruction?.Invoke(cpu) == true;
            };
            TapeExecutionResult result = TapeExecutionEngine.Execute(machine, "turbo-handoff.tzx", blocks, plan,
                initialEarLevelHigh: false, instantLoading: instantLoading);
            Assert.Equal(0, result.ConsumedBlockCount);
            for (int frame = 0; frame < 2000 && machine.PeekMemory(0x9000) != 0xA5; frame++)
                machine.ExecuteFrame();

            Assert.Equal((byte)0xA5, machine.PeekMemory(0x9000));
            Assert.Equal(3, blockAtUsr);
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, false)]
        public void ProtectedMachineCodeHandoff_UsesNativeRomForToneAndPause(SpectrumMachineModel model, bool hasPause)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(253), Ascii("28671"), NumberMarker(28671)),
                BuildBasicLine(20, Token(239), Ascii("\"ENGINE\""), Token(175), Ascii("28672"), NumberMarker(28672)),
                BuildBasicLine(30, Token(249), Token(192), Ascii("28672"), NumberMarker(28672)));
            byte[] code = [0x3E, 0xA5, 0x32, 0x00, 0x90, 0xC9];
            var blocks = new List<TapeBlock>(TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "ENGINE", (ushort)code.Length, 0x7000, 0),
                BuildDataBlock(code))))
            {
                TapeBlock.CreatePureTone(2165, 500)
            };
            if (hasPause)
                blocks.Add(TapeBlock.CreatePause(5));
            blocks.Add(TapeBlock.CreateByteStreamData([0xA0, 0x01], 856, 1712, 8, 0));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            if (!hasPause)
            {
                Assert.Equal(TapeLoadPlanReason.ProtectedBasicRequiresRom, plan.ReasonCode);
                return;
            }

            Assert.Equal(TapeLoadPlanReason.ProtectedMachineCodeHandoffRequiresNativeLoad, plan.ReasonCode);
            bool reachedLoadBytes = false;
            bool mountedBeforeLoadBytes = false;
            if (model == SpectrumMachineModel.Spectrum128K)
            {
                var beforeInstruction = machine.Cpu.BeforeInstruction;
                machine.Cpu.BeforeInstruction = cpu =>
                {
                    if (!reachedLoadBytes)
                    {
                        mountedBeforeLoadBytes |= machine.HasMountedTape;
                        reachedLoadBytes = cpu.Regs.PC == 0x0556 &&
                            machine.CurrentRomBank == 1 && machine.PagedRamBank == 0;
                    }
                    return beforeInstruction?.Invoke(cpu) == true;
                };
            }

            TapeExecutionResult result = TapLoader.ExecutePlan(machine, "protected-handoff.tap", blocks, plan);
            if (model == SpectrumMachineModel.Spectrum128K)
            {
                Assert.True(reachedLoadBytes);
                Assert.False(mountedBeforeLoadBytes);
                Assert.True(machine.HasMountedTape);
            }
            Assert.Equal(0, result.ConsumedBlockCount);
            Assert.Equal((byte)0, machine.PeekMemory(0x7000));
            for (int frame = 0; frame < 1400 && machine.PeekMemory(0x9000) != 0xA5; frame++)
                machine.ExecuteFrame();

            Assert.Equal((byte)0xA5, machine.PeekMemory(0x9000));
            Assert.Equal(model, machine.MachineModel);
        }

        [Fact]
        public void ProtectedMachineCodeHandoff_UsesNativeStackForOverlappingCodeRecord()
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(SpectrumMachineModel.Spectrum128K);
            byte[] program = BuildBasicProgram(BuildBasicLine(10,
                Token(253), Ascii("49999"), NumberMarker(49999), Ascii(":"),
                Token(239), Ascii("\"\""), Token(175), Ascii(":"),
                Token(249), Token(192), Ascii("65360"), NumberMarker(65360)));
            byte[] code = [0x3E, 0xA5, 0x32, 0x00, 0x90, 0xC9, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
            var blocks = new List<TapeBlock>(TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "ENGINE", (ushort)code.Length, 0xFF50, 0),
                BuildDataBlock(code))))
            {
                TapeBlock.CreatePureTone(2165, 500),
                TapeBlock.CreateByteStreamData([0xA0, 0x01], 856, 1712, 8, 0)
            };

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.CodeLoadOverlapsBootstrapStack, plan.ReasonCode);
            TapLoader.ExecutePlan(machine, "stack-overlap.tzx", blocks, plan);
            for (int frame = 0; frame < 1800 && machine.PeekMemory(0x9000) != 0xA5; frame++)
                machine.ExecuteFrame();

            Assert.Equal((byte)0xA5, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, 0xC000, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, 0xC000, true)]
        [InlineData(SpectrumMachineModel.Spectrum48K, 0x4000, false)]
        public void ScreenLoad_UsesNativeRomWhenBasicOverridesHeaderDestination(
            SpectrumMachineModel model, int screenHeaderAddress, bool overridesHeader)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(253), Ascii("24575"), NumberMarker(24575)),
                BuildBasicLine(20, Token(239), QuoteQuote(), Token(170)),
                BuildBasicLine(30, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(40, Token(249), Token(192), Ascii("3e4"), NumberMarker(30000)));
            byte[] picture = new byte[6912];
            picture[0] = 0x81;
            byte[] code = [0x3E, 0xA5, 0x32, 0x00, 0x90, 0xC9];
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "ART", (ushort)picture.Length, (ushort)screenHeaderAddress, 0),
                BuildDataBlock(picture),
                BuildHeaderBlock(3, "ENGINE", (ushort)code.Length, 30000, 0),
                BuildDataBlock(code)));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            if (!overridesHeader)
            {
                Assert.Equal(TapeLoadStrategy.FullFakeLoad, plan.Strategy);
                return;
            }

            Assert.Equal(TapeLoadPlanReason.ScreenLoadOverridesHeaderAddress, plan.ReasonCode);
            Assert.Equal(0, TapLoader.ExecutePlan(machine, "screen-destination.tap", blocks, plan).ConsumedBlockCount);
            for (int frame = 0; frame < 4000 && machine.PeekMemory(0x9000) != 0xA5; frame++)
                machine.ExecuteFrame();

            Assert.Equal((byte)0xA5, machine.PeekMemory(0x9000));
            Assert.Equal((byte)0x81, machine.PeekMemory(0x4000));
            Assert.Equal((byte)0, machine.PeekMemory(0xC000));
            Assert.Equal(model, machine.MachineModel);
        }

        [Theory]
        [InlineData("33e3")]
        [InlineData("33E+3")]
        [InlineData("330000e-1")]
        public void AcceleratedBasic_ReadsIntegerMarkerAfterScientificNotation(string addressLiteral)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"), SpectrumRomProfile.SyntheticTest);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(20, Token(249), Token(192), Ascii(addressLiteral), NumberMarker(33000)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "ENGINE", 1, 33000, 0),
                BuildDataBlock(new byte[] { 0xC9 })));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadStrategy.FullFakeLoad, plan.Strategy);
            TapLoader.ExecutePlan(machine, "integer-exponent.tap", blocks, plan);
            Assert.Equal((ushort)33000, machine.Cpu.Regs.PC);
        }

        [Theory]
        [InlineData(0xFF58, TapeLoadPlanReason.CodeLoadOverlapsBootstrapStack)]
        [InlineData(0xFF50, TapeLoadPlanReason.StandardTapeRequiresMountedSemantics)]
        public void NamedCodeLoad_UsesNativeRomWhenDataOverlapsBootstrapStack(
            int codeStart, TapeLoadPlanReason expected)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            byte[] program = BuildBasicProgram(BuildBasicLine(10,
                Token(239), Ascii("\"DATA\""), Token(175)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "DATA", 1, (ushort)codeStart, 0),
                BuildDataBlock(new byte[] { 0xC9 })));

            Assert.Equal(expected, TapeLoadPlanner.Create(machine, blocks).ReasonCode);
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void CodeAcrossInitialStackLoadsAfterBasicMovesTheStack(SpectrumMachineModel model)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(253), Ascii("32767"), NumberMarker(32767)),
                BuildBasicLine(20, Token(239), QuoteQuote(), Token(170)),
                BuildBasicLine(30, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(40, Token(249), Token(192), Ascii("65360"), NumberMarker(65360)));
            byte[] code = [0x3E, 0xA5, 0x32, 0x00, 0x90, 0x18, 0xFE, 0, 0x55, 0xAA];
            byte[] screen = new byte[6912];
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "SCREEN", (ushort)screen.Length, 0x4000, 0),
                BuildDataBlock(screen),
                BuildHeaderBlock(3, "CODE", (ushort)code.Length, 0xFF50, 0),
                BuildDataBlock(code)));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.CodeLoadOverlapsBootstrapStack, plan.ReasonCode);
            bool? tapeMountedAtFirstRead = null;
            if (model == SpectrumMachineModel.Spectrum128K)
            {
                var beforeInstruction = machine.Cpu.BeforeInstruction;
                machine.Cpu.BeforeInstruction = cpu =>
                {
                    if (cpu.Regs.PC == 0x0556 && machine.CurrentRomBank == 1 && machine.PagedRamBank == 0)
                        tapeMountedAtFirstRead ??= machine.HasMountedTape;
                    return beforeInstruction?.Invoke(cpu) == true;
                };
            }
            TapLoader.ExecutePlan(machine, "high-code.tap", blocks, plan);
            if (model == SpectrumMachineModel.Spectrum128K)
                Assert.True(tapeMountedAtFirstRead);
            for (int frame = 0; frame < 3200 && machine.PeekMemory(0x9000) != 0xA5; frame++)
                machine.ExecuteFrame();
            Assert.Equal((byte)0xA5, machine.PeekMemory(0x9000));
            Assert.Equal((byte)0x55, machine.PeekMemory(0xFF58));
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, 0x6FFD, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, 0x6FFD, true)]
        [InlineData(SpectrumMachineModel.Spectrum48K, 0x7000, false)]
        [InlineData(SpectrumMachineModel.Spectrum48K, 0x6FFC, false)]
        public void ImplicitCodeLoad_CrossingLiteralRamTopUsesLiveRomStack(
            SpectrumMachineModel model, int codeStart, bool crossesRamTop)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(253), Ascii("28671"), NumberMarker(28671)),
                BuildBasicLine(20, Token(220), Ascii("1"), NumberMarker(1)),
                BuildBasicLine(30, Token(239), QuoteQuote(), Token(175)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "PAYLOAD", 3, (ushort)codeStart, 0),
                BuildDataBlock(new byte[] { 1, 2, 3 })));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            if (!crossesRamTop)
            {
                Assert.NotEqual(TapeLoadPlanReason.CodeLoadCrossesBasicRamTop, plan.ReasonCode);
                return;
            }

            Assert.Equal(TapeLoadPlanReason.CodeLoadCrossesBasicRamTop, plan.ReasonCode);
            Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
            TapeExecutionResult result = TapLoader.ExecutePlan(machine, "live-stack.tap", blocks, plan);
            Assert.Equal(0, result.ConsumedBlockCount);
            Assert.Equal(model, machine.MachineModel);
            Assert.Equal(TapeTransportState.Playing, machine.TapeTransportState);
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, 0x6FFF, false, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, 0x6FFF, false, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, 0x7000, false, false)]
        [InlineData(SpectrumMachineModel.Spectrum128K, 0x6FFF, true, false)]
        public void LaterImplicitCodeLoad_UsesRamTopAfterScreenAndEarlierCode(
            SpectrumMachineModel model, int laterAddress, bool skipsLoad, bool crossesRamTop)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(253), Ascii("28671"), NumberMarker(28671)),
                BuildBasicLine(20, Token(239), QuoteQuote(), Token(170)),
                BuildBasicLine(30, Token(239), QuoteQuote(), Token(175)),
                skipsLoad
                    ? BuildBasicLine(35, Token(236), Ascii("50"), NumberMarker(50)) // GO TO 50
                    : BuildBasicLine(35, Token(251)), // CLS
                BuildBasicLine(40, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(50, Token(249), Token(192), Ascii("36864"), NumberMarker(36864)));
            byte[] screen = new byte[6912];
            byte[] code = [0x3E, 0xA5, 0x32, 0x00, 0xA0, 0x18, 0xFE];
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "PICTURE", (ushort)screen.Length, 0x4000, 0),
                BuildDataBlock(screen),
                BuildHeaderBlock(3, "ENTRY", (ushort)code.Length, 0x9000, 0),
                BuildDataBlock(code),
                BuildHeaderBlock(3, "PAYLOAD", 3, (ushort)laterAddress, 0),
                BuildDataBlock(new byte[] { 1, 2, 3 })));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            if (!crossesRamTop)
            {
                Assert.NotEqual(TapeLoadPlanReason.CodeLoadCrossesBasicRamTop, plan.ReasonCode);
                return;
            }

            Assert.Equal(TapeLoadPlanReason.CodeLoadCrossesBasicRamTop, plan.ReasonCode);
            Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
            Assert.Equal(0, TapLoader.ExecutePlan(machine, "late-code.tap", blocks, plan).ConsumedBlockCount);
            for (int frame = 0; frame < 6000 && machine.PeekMemory(0xA000) != 0xA5; frame++)
                machine.ExecuteFrame();
            Assert.Equal((byte)0xA5, machine.PeekMemory(0xA000));
            Assert.Equal((byte)1, machine.PeekMemory((ushort)laterAddress));
        }

        [Theory]
        [InlineData(0xFF, true)]
        [InlineData(0x42, false)]
        public void HeaderlessContinuation_DistinguishesStandardDataFromCustomFlags(int flag, bool expected)
        {
            byte[] program = BuildBasicProgram(BuildBasicLine(10, Token(226)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "CODE", 1, 0x9000, 0),
                BuildDataBlock(new byte[] { 0xC9 }),
                BuildDataBlock(new byte[] { 0x42 }, (byte)flag)));

            Assert.Equal(expected, TapLoader.HasHeaderlessStandardDataAfterHeaderedPrefix(blocks));
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, false)]
        [InlineData(SpectrumMachineModel.Spectrum128K, false)]
        [InlineData(SpectrumMachineModel.Spectrum48K, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, true)]
        public void HeaderlessContinuation_PreservesNativeLoadEvenForSupportedBootstrap(SpectrumMachineModel model, bool hasStopMarker)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(20, Token(249), Token(192), Ascii("36864"), NumberMarker(36864)));
            var blocks = new List<TapeBlock>(TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "CODE", 1, 0x9000, 0),
                BuildDataBlock(new byte[] { 0xC9 }),
                BuildDataBlock(new byte[] { 0x42 }))));
            if (hasStopMarker)
                blocks.Add(TapeBlock.CreateStopTape());

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(hasStopMarker ? TapeLoadPlanReason.ProtectedBasicRequiresRom :
                TapeLoadPlanReason.HeaderlessContinuationRequiresNativeLoad, plan.ReasonCode);
            Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
            Assert.Equal(hasStopMarker ? 2 : 0,
                TapLoader.ExecutePlan(machine, "headerless-continuation.tap", blocks, plan).ConsumedBlockCount);
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, false)]
        public void PrinterBufferCodeLoadAfterScreen_UsesNative48Basic(SpectrumMachineModel model, bool hasTrailingHeader)
        {
            string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(model == SpectrumMachineModel.Spectrum48K
                ? SpectrumRomSet.Bundled48K(roms) : SpectrumRomSet.Bundled128K(roms));
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(222), Ascii("1"), NumberMarker(1), Colon(), Token(239), QuoteQuote(), Token(170)),
                BuildBasicLine(20, Token(239), QuoteQuote(), Token(175), Ascii("23296"), NumberMarker(23296)),
                BuildBasicLine(30, Token(244), Ascii("36864"), NumberMarker(36864), Comma(), Ascii("42"), NumberMarker(42)));
            var records = new List<byte[]>
            {
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "SCREEN", 6912, 0x4000, 0),
                BuildDataBlock(new byte[6912]),
                BuildHeaderBlock(3, "CODE", 2, 0x8000, 0),
                BuildDataBlock([0xAA, 0x55])
            };
            if (hasTrailingHeader)
                records.Add(BuildHeaderBlock(0, "TAIL", 1, 0, 1));
            var blocks = TapLoader.ParseBlocks(BuildTap(records.ToArray()));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.CodeLoadReplaces128RomSwap, plan.ReasonCode);
            Assert.Equal(0, TapLoader.ExecutePlan(machine, "printer-buffer.tap", blocks, plan).ConsumedBlockCount);
            for (int frame = 0; frame < 4500 && machine.PeekMemory(0x9000) != 42; frame++)
                machine.ExecuteFrame();

            Assert.Equal(model, machine.MachineModel);
            Assert.Equal(model == SpectrumMachineModel.Spectrum48K
                ? SpectrumMachine.FrameTStates48 : SpectrumMachine.FrameTStates128, machine.FrameTStates);
            Assert.Equal((byte)0xAA, machine.PeekMemory(0x5B00));
            Assert.Equal((byte)0x55, machine.PeekMemory(0x5B01));
            Assert.Equal((byte)42, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(0x5AFE, 0x5AFE, false)]
        [InlineData(0x5AFF, 0x8000, true)]
        [InlineData(0x5B13, 0x8000, true)]
        [InlineData(0x5B14, 0x5B00, false)]
        [InlineData(null, 0x5B00, true)]
        public void PrinterBufferCodeLoad_UsesActualDestinationAndLength(int? destination, ushort headerAddress, bool overlaps)
        {
            byte[] load = destination is int address
                ? BuildBasicLine(10, Token(239), QuoteQuote(), Token(175), Ascii(address.ToString()), NumberMarker((ushort)address))
                : BuildBasicLine(10, Token(239), QuoteQuote(), Token(175));
            var blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)load.Length, 10, (ushort)load.Length),
                BuildDataBlock(load),
                BuildHeaderBlock(3, "CODE", 2, headerAddress, 0),
                BuildDataBlock([0xAA, 0x55])));

            Assert.Equal(overlaps, TapLoader.LeadingBasicLoadsCodeInto128RomSwap(blocks));
        }

        [Fact]
        public void RomSwapOverlap_IsVisibleAfterBasicMutesScreenOutput()
        {
            var machine = new SpectrumMachine(SpectrumRomSet.Bundled128K(Path.Combine(AppContext.BaseDirectory, "ROMs")));
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(244), Token(176), Ascii("\"23739\""), Comma(), Token(176), Ascii("\"111\"")),
                BuildBasicLine(20, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(30, Token(244), Ascii("36864"), NumberMarker(36864), Comma(), Ascii("42"), NumberMarker(42)));
            byte[] screenAndBuffer = new byte[0x1C00];
            screenAndBuffer[0x1B00] = 0xA5;
            var blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "SCREEN", (ushort)screenAndBuffer.Length, 0x4000, 0),
                BuildDataBlock(screenAndBuffer)));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.CodeLoadReplaces128RomSwap, plan.ReasonCode);
            TapLoader.ExecutePlan(machine, "buffer-after-muted-output.tap", blocks, plan);
            for (int frame = 0; frame < 4500 && machine.PeekMemory(0x9000) != 42; frame++)
                machine.ExecuteFrame();

            Assert.Equal(SpectrumMachineModel.Spectrum128K, machine.MachineModel);
            Assert.Equal(SpectrumMachine.FrameTStates128, machine.FrameTStates);
            Assert.Equal((byte)0xA5, machine.PeekMemory(0x5B00));
            Assert.Equal((byte)42, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LineZeroPrinterReportStream_UsesNative48BasicWhenStillRedirected(bool restoresScreenChannel)
        {
            var machine = new SpectrumMachine(SpectrumRomSet.Bundled128K(Path.Combine(AppContext.BaseDirectory, "ROMs")));
            byte[] program = BuildBasicProgram(
                BuildBasicLine(0, Token(234), Ascii("BOOT")),
                BuildBasicLine(0, Token(231), Ascii("0"), NumberMarker(0)),
                BuildBasicLine(10, Token(244), Token(176), Ascii("\"23570\""), Comma(), Token(176), Ascii("\"16\"")),
                restoresScreenChannel
                    ? BuildBasicLine(15, Token(244), Ascii("23570"), NumberMarker(23570), Comma(), Ascii("6"), NumberMarker(6))
                    : BuildBasicLine(15, Token(234), Ascii("KEEP PRINTER STREAM")),
                BuildBasicLine(20, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(30, Token(244), Ascii("36865"), NumberMarker(36865), Comma(), Ascii("42"), NumberMarker(42)));
            var blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 0, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "DATA", 1, 0x9000, 0),
                BuildDataBlock([0xA5])));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            if (restoresScreenChannel)
            {
                Assert.Equal(TapeLoadPlanReason.NonCanonicalBasicProgram, plan.ReasonCode);
                return;
            }
            Assert.Equal(TapeLoadPlanReason.BasicChannelBootstrapRequires48Basic, plan.ReasonCode);
            TapLoader.ExecutePlan(machine, "printer-report-stream.tap", blocks, plan);
            for (int frame = 0; frame < 3100 && machine.PeekMemory(0x9001) != 42; frame++)
                machine.ExecuteFrame();

            Assert.Equal(SpectrumMachineModel.Spectrum128K, machine.MachineModel);
            Assert.Equal(SpectrumMachine.FrameTStates128, machine.FrameTStates);
            Assert.Equal((byte)0xA5, machine.PeekMemory(0x9000));
            Assert.Equal((byte)42, machine.PeekMemory(0x9001));
        }

        [Fact]
        public void PrinterBufferDataCopy_Uses48BasicOn128kHardware()
        {
            var machine = new SpectrumMachine(SpectrumRomSet.Bundled128K(Path.Combine(AppContext.BaseDirectory, "ROMs")));
            machine.Reset(SpectrumMachineModel.Spectrum128K);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(235), Ascii("n=23297"), NumberMarker(23297), Token(204), Ascii("23298"),
                    NumberMarker(23298), Colon(), Token(227), Ascii("a"), Colon(),
                    Token(244), Ascii("n,a"), Colon(), Token(243), Ascii("n")),
                BuildBasicLine(20, Token(228), Ascii("168"), NumberMarker(168), Comma(), Ascii("48"), NumberMarker(48)),
                BuildBasicLine(30, Token(244), Ascii("36864"), NumberMarker(36864), Comma(), Ascii("42"), NumberMarker(42)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BUFFER", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program)));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.BasicRomSwapOverwriteRequires48Basic, plan.ReasonCode);
            Assert.Equal(0, TapLoader.ExecutePlan(machine, "buffer.tap", blocks, plan).ConsumedBlockCount);
            for (int frame = 0; frame < 1800 && machine.PeekMemory(0x9000) != 42; frame++)
                machine.ExecuteFrame();

            Assert.Equal(SpectrumMachineModel.Spectrum128K, machine.MachineModel);
            Assert.Equal(SpectrumMachine.FrameTStates128, machine.FrameTStates);
            Assert.Equal((byte)168, machine.PeekMemory(0x5B01));
            Assert.Equal((byte)48, machine.PeekMemory(0x5B02));
            Assert.Equal((byte)42, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(23297, 23299, 10, true)]
        [InlineData(23297, 23299, 30, false)]
        [InlineData(23360, 23361, 10, false)]
        [InlineData(23299, 23297, 10, false)]
        public void PrinterBufferDataCopy_RequiresReachableAscendingLoopOverSwap(
            ushort first, ushort last, ushort autoStart, bool expected)
        {
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(235), Ascii($"n={first}"), NumberMarker(first), Token(204), Ascii(last.ToString()),
                    NumberMarker(last), Colon(), Token(227), Ascii("a"), Colon(),
                    Token(244), Ascii("n,a"), Colon(), Token(243), Ascii("n")),
                BuildBasicLine(30, Token(228), Ascii("1"), NumberMarker(1)));

            Assert.Equal(expected,
                BasicBootstrapExecutor.WritesInto128RomSwap(program, (ushort)program.Length, autoStart));
        }

        [Fact]
        public void PrinterBufferLiteralPoke_Uses48BasicAfterKeyboardWaitOn128kHardware()
        {
            var machine = new SpectrumMachine(SpectrumRomSet.Bundled128K(Path.Combine(AppContext.BaseDirectory, "ROMs")));
            machine.Reset(SpectrumMachineModel.Spectrum128K);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(245), Ascii("\"READY\"")),
                BuildBasicLine(20, Token(250), Token(166), Ascii("=\"\""), Token(203), Token(236),
                    Ascii("20"), NumberMarker(20)),
                BuildBasicLine(30, Token(241), Ascii("j=42"), NumberMarker(42)),
                BuildBasicLine(40, Token(244), Ascii("23296"), NumberMarker(23296), Ascii(",j")),
                BuildBasicLine(50, Token(244), Ascii("36864"), NumberMarker(36864), Comma(),
                    Ascii("42"), NumberMarker(42)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BUFFER", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program)));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.BasicRomSwapOverwriteRequires48Basic, plan.ReasonCode);
            Assert.Equal(0, TapLoader.ExecutePlan(machine, "literal-buffer.tap", blocks, plan).ConsumedBlockCount);
            for (int frame = 0; frame < 1600; frame++)
                machine.ExecuteFrame();

            Assert.NotEqual(42, machine.PeekMemory(0x9000));
            machine.SetKey(3, 0, true);
            for (int frame = 0; frame < 30 && machine.PeekMemory(0x9000) != 42; frame++)
                machine.ExecuteFrame();
            machine.SetKey(3, 0, false);

            Assert.Equal(SpectrumMachineModel.Spectrum128K, machine.MachineModel);
            Assert.Equal(SpectrumMachine.FrameTStates128, machine.FrameTStates);
            Assert.Equal(42, machine.PeekMemory(0x5B00));
            Assert.Equal(42, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(23295, 10, false, false)]
        [InlineData(23296, 10, false, true)]
        [InlineData(23315, 10, false, true)]
        [InlineData(23316, 10, false, false)]
        [InlineData(23296, 30, false, false)]
        [InlineData(23296, 10, true, false)]
        public void PrinterBufferLiteralPoke_RequiresReachableAddressInSwapRange(
            ushort address, ushort autoStart, bool jumpsForward, bool expected)
        {
            byte[] program = BuildBasicProgram(
                jumpsForward
                    ? BuildBasicLine(10, Token(236), Ascii("30"), NumberMarker(30))
                    : BuildBasicLine(10, Token(245), Ascii("\"READY\"")),
                BuildBasicLine(20, Token(244), Ascii(address.ToString()), NumberMarker(address), Comma(),
                    Ascii("42"), NumberMarker(42)),
                BuildBasicLine(30, Token(245), Ascii("\"DONE\"")));
            Assert.Equal(expected,
                BasicBootstrapExecutor.WritesInto128RomSwap(program, (ushort)program.Length, autoStart));
        }

        [Fact]
        public void WorkspaceReplacingLoad_UsesNative48BasicWithoutSwitching128kModel()
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(romFolder);
            machine.Reset(SpectrumMachineModel.Spectrum128K);
            byte[] program = BuildBasicProgram(BuildBasicLine(10,
                Token(239), QuoteQuote(), Token(175), Ascii("23552"), NumberMarker(23552)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "CODE", 1, 0x8000, 0),
                BuildDataBlock(new byte[] { 0xC9 })));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            TapeExecutionResult result = TapLoader.ExecutePlan(machine, "workspace.tap", blocks, plan);

            Assert.Equal(TapeLoadPlanReason.CodeLoadReplacesRomWorkspace, result.ReasonCode);
            Assert.Equal(0, result.ConsumedBlockCount);
            Assert.Equal(SpectrumMachineModel.Spectrum128K, machine.MachineModel);
            Assert.Equal(SpectrumMachine.FrameTStates128, machine.FrameTStates);
            Assert.Equal(1, machine.CurrentRomBank);
            Assert.Equal(TapeTransportState.Playing, machine.TapeTransportState);
        }

        [Theory]
        [InlineData(0x5C40, TapeLoadPlanReason.CodeLoadReplacesRomWorkspace)]
        [InlineData(0x8000, TapeLoadPlanReason.BasicBootstrapMounted)]
        public void MixedTape_FirstCodeLoadUsesHeaderDestinationBeforeCustomRecords(int address, TapeLoadPlanReason expected)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            byte[] program = BuildBasicProgram(BuildBasicLine(10, Token(239), QuoteQuote(), Token(175)));
            // The ROM writes the short record before LD-BYTES reports failure.
            var blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "STAGE", 1024, (ushort)address, 0),
                BuildDataBlock(new byte[128]),
                BuildDataBlock([1, 2, 3, 4], flag: 0x42),
                BuildDataBlock([5, 6], flag: 0x43))).ToList();
            blocks.Insert(5, TapeBlock.CreateStopTape());

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);

            Assert.Equal(expected, plan.ReasonCode);
            Assert.Equal(expected == TapeLoadPlanReason.CodeLoadReplacesRomWorkspace
                ? TapeLoadStrategy.RomBootstrapMounted : TapeLoadStrategy.BootstrapHybrid, plan.Strategy);
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, 0x4000, 0x1C01, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, 0x4000, 0x1C01, true)]
        [InlineData(SpectrumMachineModel.Spectrum48K, 0x4000, 0x1C00, false)]
        [InlineData(SpectrumMachineModel.Spectrum128K, 0x8000, 0x0100, false)]
        public void HeaderAddressCodeLoadOnlyRequiresNativeRomWhenItOverwritesWorkspace(
            SpectrumMachineModel model, int startAddress, int length, bool overlapsWorkspace)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(BuildBasicLine(10, Token(239), QuoteQuote(), Token(175)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "CODE", (ushort)length, (ushort)startAddress, 0),
                BuildDataBlock(new byte[length])));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);

            Assert.Equal(overlapsWorkspace ? TapeLoadStrategy.RomBootstrapMounted : TapeLoadStrategy.FullFakeLoad, plan.Strategy);
            Assert.Equal(overlapsWorkspace ? TapeLoadPlanReason.CodeLoadReplacesRomWorkspace :
                TapeLoadPlanReason.StandardTapeFullyAccelerated, plan.ReasonCode);
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, 23552, TapeLoadPlanReason.CodeLoadReplacesRomWorkspace)]
        [InlineData(SpectrumMachineModel.Spectrum128K, 23552, TapeLoadPlanReason.CodeLoadReplacesRomWorkspace)]
        [InlineData(SpectrumMachineModel.Spectrum48K, 32768, TapeLoadPlanReason.StandardTapeRequiresMountedSemantics)]
        public void CreateExecutionPlan_UsesExactRomForCodeLoadsIntoLiveWorkspace(
            SpectrumMachineModel model, int destination, TapeLoadPlanReason expectedReason)
        {
            string romFolder = CreateTempRoms();
            try
            {
                byte[] program = BuildBasicProgram(BuildBasicLine(10,
                    Token(239), QuoteQuote(), Token(175), Ascii(destination.ToString()), NumberMarker(destination),
                    Colon(), Token(249), Token(192), Ascii("32768"), NumberMarker(32768)));
                IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                    BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                    BuildDataBlock(program),
                    BuildHeaderBlock(3, "CODE", 1, 0x8000, 0),
                    BuildDataBlock(new byte[] { 0xC9 })));
                var machine = new SpectrumMachine(romFolder);
                machine.Reset(model);

                TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);

                Assert.Equal(expectedReason, plan.ReasonCode);
                Assert.Equal(destination == 23552 ? TapeLoadStrategy.RomBootstrapMounted : TapeLoadStrategy.BootstrapHybrid,
                    plan.Strategy);
            }
            finally
            {
                Directory.Delete(romFolder, true);
            }
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, false, false)]
        [InlineData(SpectrumMachineModel.Spectrum48K, true, false)]
        [InlineData(SpectrumMachineModel.Spectrum48K, true, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, true, true)]
        public void StandardTape_UsesRomToContinueBasicAfterReturningUsr(
            SpectrumMachineModel model, bool continues, bool nextLine)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] poke = [244, .. Ascii("36864"), .. NumberMarker(36864), (byte)',', .. Ascii("42"), .. NumberMarker(42)];
            byte[] usr = [249, 192, .. Ascii("32768"), .. NumberMarker(32768)];
            byte[] load = BuildBasicLine(10, Token(239), QuoteQuote(), Token(175));
            byte[] program = continues && nextLine
                ? BuildBasicProgram(load, BuildBasicLine(20, usr), BuildBasicLine(30, poke))
                : BuildBasicProgram(load, BuildBasicLine(20, continues ? [.. usr, (byte)':', .. poke] : usr),
                    BuildBasicLine(30, Token(228), Ascii("42"), NumberMarker(42)),
                    BuildBasicLine(40, Token(234), Ascii("end")));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "CODE", 6, 0x8000, 0),
                BuildDataBlock([0x3E, 0xA5, 0x32, 0x01, 0x90, 0xC9])));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            if (!continues)
            {
                Assert.Equal(TapeLoadStrategy.FullFakeLoad, plan.Strategy);
                return;
            }

            Assert.Equal(TapeLoadPlanReason.BasicContinuationAfterUsrRequiresRom, plan.ReasonCode);
            TapeExecutionResult result = TapLoader.ExecutePlan(machine, "returning-usr.tap", blocks, plan);
            Assert.Equal(2, result.ConsumedBlockCount);
            for (int frame = 0; frame < 500 && machine.PeekMemory(0x9000) != 42; frame++)
                machine.ExecuteFrame();

            Assert.Equal((byte)0xA5, machine.PeekMemory(0x9001));
            Assert.Equal((byte)42, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(0x8FFF, true)]
        [InlineData(0x9000, true)]
        [InlineData(0x9003, true)]
        [InlineData(0x9004, false)]
        [InlineData(0x8FFE, false)]
        public void TrailingCodeStages_KeepSharedBuffersOnTapeButAllowAdjacentRecords(int address, bool overlap)
        {
            string romFolder = CreateTempRoms();
            try
            {
                byte[] program = BuildBasicProgram(BuildBasicLine(10,
                    Token(239), QuoteQuote(), Token(175), Colon(),
                    Token(249), Token(192), Ascii("32768"), NumberMarker(32768)));
                var blocks = TapLoader.ParseBlocks(BuildTap(
                    BuildHeaderBlock(0, "START", (ushort)program.Length, 10, (ushort)program.Length),
                    BuildDataBlock(program),
                    BuildHeaderBlock(3, "BOOT", 1, 0x8000, 0), BuildDataBlock([0xC9]),
                    BuildHeaderBlock(3, "FIRST", 4, 0x9000, 0), BuildDataBlock([1, 2, 3, 4]),
                    BuildHeaderBlock(3, "OTHER", 1, 0xA000, 0), BuildDataBlock([5]),
                    BuildHeaderBlock(3, "LAST", 2, (ushort)address, 0), BuildDataBlock([6, 7])));

                var plan = TapeLoadPlanner.Create(new SpectrumMachine(romFolder), blocks);
                Assert.Equal(overlap ? TapeLoadStrategy.RomBootstrapMounted : TapeLoadStrategy.FullFakeLoad, plan.Strategy);
                Assert.Equal(overlap ? TapeLoadPlanReason.OverlappingCodeStagesRequireNativeLoad
                    : TapeLoadPlanReason.StandardTapeFullyAccelerated, plan.ReasonCode);
            }
            finally
            {
                Directory.Delete(romFolder, true);
            }
        }

        [Theory]
        [InlineData(0x8000, TapeLoadStrategy.RomBootstrapMounted, TapeLoadPlanReason.TrailingCodeOverlapsBootstrapEntry)]
        [InlineData(0x8001, TapeLoadStrategy.RomBootstrapMounted, TapeLoadPlanReason.TrailingCodeOverlapsBootstrapEntry)]
        [InlineData(0x8002, TapeLoadStrategy.FullFakeLoad, TapeLoadPlanReason.StandardTapeFullyAccelerated)]
        [InlineData(0x9000, TapeLoadStrategy.FullFakeLoad, TapeLoadPlanReason.StandardTapeFullyAccelerated)]
        public void CreateExecutionPlan_DoesNotPreloadTrailingCodeOverBootstrapEntry(
            int trailingAddress, TapeLoadStrategy expectedStrategy, TapeLoadPlanReason expectedReason)
        {
            string romFolder = CreateTempRoms();
            try
            {
                byte[] program = BuildBasicProgram(BuildBasicLine(10,
                    Token(239), QuoteQuote(), Token(175), Colon(),
                    Token(249), Token(192), Ascii("32768"), NumberMarker(32768)));
                IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                    BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                    BuildDataBlock(program),
                    BuildHeaderBlock(3, "GAME", 2, 0x8000, 0),
                    BuildDataBlock(new byte[] { 0x00, 0xC9 }),
                    BuildHeaderBlock(3, "EXTRA", 1, (ushort)trailingAddress, 0),
                    BuildDataBlock(new byte[] { 0x00 })));
                var machine = new SpectrumMachine(romFolder);

                TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);

                Assert.Equal(expectedStrategy, plan.Strategy);
                Assert.Equal(expectedReason, plan.ReasonCode);
            }
            finally
            {
                Directory.Delete(romFolder, true);
            }
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void CreateExecutionPlan_UsesRomWhenNextBasicLineRequiresMountedLoad(SpectrumMachineModel model)
        {
            string romFolder = CreateTempRoms();
            try
            {
                byte[] program = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(239), QuoteQuote(), Token(175), Colon(),
                        Token(247), Token(192), Ascii("32768"), NumberMarker(32768)));
                IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                    BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 1, (ushort)program.Length),
                    BuildDataBlock(program),
                    BuildHeaderBlock(3, "CODE", 1, 0x8000, 0),
                    BuildDataBlock(new byte[] { 0xC9 })));
                var machine = new SpectrumMachine(romFolder);
                machine.Reset(model);

                TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);

                Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
                Assert.Equal(TapeLoadPlanReason.UnsupportedStandardBootstrapControlFlow, plan.ReasonCode);
            }
            finally
            {
                Directory.Delete(romFolder, true);
            }
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void MixedTape_BasicAfterScreenRunsUnderRomBeforeRecordedStop(SpectrumMachineModel model)
        {
            string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(model == SpectrumMachineModel.Spectrum48K
                ? SpectrumRomSet.Bundled48K(roms) : SpectrumRomSet.Bundled128K(roms));
            byte[] loader = BuildBasicProgram(BuildBasicLine(10,
                Token(239), QuoteQuote(), Token(170), Colon(), Token(239), QuoteQuote()));
            byte[] second = BuildBasicProgram(BuildBasicLine(20,
                Token(242), Ascii("0"), NumberMarker(0), Colon(), Token(239), QuoteQuote(), Token(175)));
            var blocks = new List<TapeBlock>(TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "INTRO", (ushort)loader.Length, 10, (ushort)loader.Length),
                BuildDataBlock(loader),
                BuildHeaderBlock(3, "IMAGE", 6912, 0x4000, 0),
                BuildDataBlock(new byte[6912]),
                BuildHeaderBlock(0, "OPTIONS", (ushort)second.Length, 20, (ushort)second.Length),
                BuildDataBlock(second),
                BuildHeaderBlock(3, "GAME", 1, 0x8000, 0),
                BuildDataBlock(new byte[] { 0xC9 }))));
            blocks.Insert(6, TapeBlock.CreateStopTape());

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);

            Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
            Assert.Equal(TapeLoadPlanReason.MixedBasicChainRequiresRom, plan.ReasonCode);
        }

        [Fact]
        public void CreateExecutionPlan_Classifies_Standard_CustomAndMounted_Tapes()
        {
            string tempFolder = CreateTempRoms();
            Type tapLoaderType = typeof(TapLoader);
            MethodInfo parseBlocks = tapLoaderType.GetMethod("ParseBlocks", BindingFlags.NonPublic | BindingFlags.Static)!;
            MethodInfo createPlan = tapLoaderType.GetMethod("CreateExecutionPlan", BindingFlags.NonPublic | BindingFlags.Static)!;
            Type planType = tapLoaderType.Assembly.GetType("Derby.Tape.TapeLoadPlan")!;
            var strategyProperty = planType.GetProperty("Strategy")!;
            var reasonCodeProperty = planType.GetProperty("ReasonCode")!;
            try
            {
                byte[] standardProgram = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)));
                byte[] standardTape = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "STD", dataLength: (ushort)standardProgram.Length, parameter1: 10, parameter2: (ushort)standardProgram.Length),
                    BuildDataBlock(standardProgram),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 2, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xAA, 0xBB }));
                var standardBlocks = parseBlocks.Invoke(null, new object[] { standardTape })!;
                var standardMachine = new SpectrumMachine(tempFolder);
                object standardPlan = createPlan.Invoke(null, new[] { standardMachine, standardBlocks })!;
                Assert.Equal("FullFakeLoad", strategyProperty.GetValue(standardPlan)!.ToString());
                Assert.Equal("StandardTapeFullyAccelerated", reasonCodeProperty.GetValue(standardPlan)!.ToString());

                byte[] nonCanonicalProgram = BuildBasicProgram(
                    BuildBasicLine(20, Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)),
                    BuildBasicLine(10, Token(234)));
                byte[] nonCanonicalStandardTape = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "NONCANON", dataLength: (ushort)nonCanonicalProgram.Length, parameter1: 20, parameter2: (ushort)nonCanonicalProgram.Length),
                    BuildDataBlock(nonCanonicalProgram),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 1, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xC9 }));
                var nonCanonicalStandardBlocks = parseBlocks.Invoke(null, new object[] { nonCanonicalStandardTape })!;
                var nonCanonicalStandardMachine = new SpectrumMachine(tempFolder);
                object nonCanonicalStandardPlan = createPlan.Invoke(null, new[] { nonCanonicalStandardMachine, nonCanonicalStandardBlocks })!;
                Assert.Equal("RomBootstrapMounted", strategyProperty.GetValue(nonCanonicalStandardPlan)!.ToString());
                Assert.Equal("NonCanonicalBasicProgram", reasonCodeProperty.GetValue(nonCanonicalStandardPlan)!.ToString());

                byte[] runAfterLoadProgram = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(253), Ascii("32767"), NumberMarker(32767),
                        Colon(),
                        Token(239), QuoteQuote(), Ascii(" "), Token(175),
                        Colon(),
                        Token(247)));
                byte[] runAfterLoadTape = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "LOADRUN", dataLength: (ushort)runAfterLoadProgram.Length, parameter1: 10, parameter2: (ushort)runAfterLoadProgram.Length),
                    BuildDataBlock(runAfterLoadProgram),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 1, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xC9 }));
                var runAfterLoadBlocks = parseBlocks.Invoke(null, new object[] { runAfterLoadTape })!;
                var runAfterLoadMachine = new SpectrumMachine(tempFolder);
                object runAfterLoadPlan = createPlan.Invoke(null, new[] { runAfterLoadMachine, runAfterLoadBlocks })!;
                Assert.Equal("RomBootstrapMounted", strategyProperty.GetValue(runAfterLoadPlan)!.ToString());
                Assert.Equal("UnsupportedStandardBootstrapControlFlow", reasonCodeProperty.GetValue(runAfterLoadPlan)!.ToString());

                byte[] romDrivenProgram = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(244), Ascii("23624"), NumberMarker(23624), Ascii(","), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(239)));
                byte[] protectedBasicStage = BuildBasicProgram(
                    BuildBasicLine(0,
                        Token(244), Ascii("23624"), NumberMarker(23624), Ascii(","), Ascii("5"), NumberMarker(5)));
                byte[] opaqueBasicStage = BuildBasicProgram(
                    BuildBasicLine(0,
                        Token(242), Ascii("0"), NumberMarker(0)));
                byte[] romDrivenTape = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "BOOT", dataLength: (ushort)romDrivenProgram.Length, parameter1: 10, parameter2: (ushort)romDrivenProgram.Length),
                    BuildDataBlock(romDrivenProgram),
                    BuildHeaderBlock(type: 0, fileName: "STAGE2", dataLength: (ushort)opaqueBasicStage.Length, parameter1: 0, parameter2: (ushort)opaqueBasicStage.Length),
                    BuildDataBlock(opaqueBasicStage));
                var romDrivenBlocks = parseBlocks.Invoke(null, new object[] { romDrivenTape })!;
                var romDrivenMachine = new SpectrumMachine(tempFolder);
                object romDrivenPlan = createPlan.Invoke(null, new[] { romDrivenMachine, romDrivenBlocks })!;
                Assert.Equal("RomBootstrapMounted", strategyProperty.GetValue(romDrivenPlan)!.ToString());
                Assert.Equal("StandardBasicChainRequiresRom", reasonCodeProperty.GetValue(romDrivenPlan)!.ToString());

                byte[] nonContiguousBasicTape = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "BOOT", dataLength: (ushort)romDrivenProgram.Length, parameter1: 10, parameter2: (ushort)romDrivenProgram.Length),
                    BuildDataBlock(romDrivenProgram),
                    BuildHeaderBlock(type: 3, fileName: "SCREEN", dataLength: 1, parameter1: 0x4000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xAA }),
                    BuildHeaderBlock(type: 0, fileName: "GAME", dataLength: (ushort)opaqueBasicStage.Length, parameter1: 0, parameter2: (ushort)opaqueBasicStage.Length),
                    BuildDataBlock(opaqueBasicStage));
                var nonContiguousBasicBlocks = parseBlocks.Invoke(null, new object[] { nonContiguousBasicTape })!;
                var nonContiguousBasicMachine = new SpectrumMachine(tempFolder);
                object nonContiguousBasicPlan = createPlan.Invoke(null, new[] { nonContiguousBasicMachine, nonContiguousBasicBlocks })!;
                Assert.Equal("RomBootstrapMounted", strategyProperty.GetValue(nonContiguousBasicPlan)!.ToString());
                Assert.Equal("StandardBasicChainRequiresRom", reasonCodeProperty.GetValue(nonContiguousBasicPlan)!.ToString());

                byte[] hybridProgram = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(244), Ascii("23624"), NumberMarker(23624), Ascii(","), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(239)));
                byte[] hybridTape = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "BOOT", dataLength: (ushort)hybridProgram.Length, parameter1: 10, parameter2: (ushort)hybridProgram.Length),
                    BuildDataBlock(hybridProgram),
                    BuildHeaderBlock(type: 3, fileName: "FAST", dataLength: 1, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0x99 }));
                var hybridBlocks = parseBlocks.Invoke(null, new object[] { hybridTape })!;
                var hybridMachine = new SpectrumMachine(tempFolder);
                object hybridPlan = createPlan.Invoke(null, new[] { hybridMachine, hybridBlocks })!;
                Assert.Equal("BootstrapHybrid", strategyProperty.GetValue(hybridPlan)!.ToString());
                Assert.Equal("StandardTapeRequiresMountedSemantics", reasonCodeProperty.GetValue(hybridPlan)!.ToString());

                byte[] protectedHybridTape = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "BOOT", dataLength: (ushort)romDrivenProgram.Length, parameter1: 10, parameter2: (ushort)romDrivenProgram.Length),
                    BuildDataBlock(romDrivenProgram),
                    BuildHeaderBlock(type: 0, fileName: "STAGE2", dataLength: (ushort)protectedBasicStage.Length, parameter1: 0, parameter2: (ushort)protectedBasicStage.Length),
                    BuildDataBlock(protectedBasicStage));
                var protectedHybridBlocks = parseBlocks.Invoke(null, new object[] { protectedHybridTape })!;
                var protectedHybridMachine = new SpectrumMachine(tempFolder);
                object protectedHybridPlan = createPlan.Invoke(null, new[] { protectedHybridMachine, protectedHybridBlocks })!;
                Assert.Equal("BootstrapHybrid", strategyProperty.GetValue(protectedHybridPlan)!.ToString());
                Assert.Equal("StandardTapeRequiresMountedSemantics", reasonCodeProperty.GetValue(protectedHybridPlan)!.ToString());

                byte[] mountedOnlyTape = BuildTap(
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 2, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xAA, 0xBB }));
                var mountedBlocks = parseBlocks.Invoke(null, new object[] { mountedOnlyTape })!;
                var mountedMachine = new SpectrumMachine(tempFolder);
                object mountedPlan = createPlan.Invoke(null, new[] { mountedMachine, mountedBlocks })!;
                Assert.Equal("MountedRealtime", strategyProperty.GetValue(mountedPlan)!.ToString());
                Assert.Equal("NoSafeAccelerationPath", reasonCodeProperty.GetValue(mountedPlan)!.ToString());
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, false, false)]
        [InlineData(SpectrumMachineModel.Spectrum128K, false, false)]
        [InlineData(SpectrumMachineModel.Spectrum48K, true, false)]
        [InlineData(SpectrumMachineModel.Spectrum128K, true, false)]
        [InlineData(SpectrumMachineModel.Spectrum48K, true, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, true, true)]
        public void EmbeddedLoaderWithHeaderlessData_RetainsRomUsrContext(
            SpectrumMachineModel model, bool variableRelative, bool createsVariable)
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(model == SpectrumMachineModel.Spectrum48K
                ? SpectrumRomSet.Bundled48K(romFolder)
                : SpectrumRomSet.Bundled128K(romFolder));
            machine.Reset(model);

            byte[] UsrLine(ushort address) => BuildBasicLine(10,
                Token(249), Token(192), Ascii(address.ToString()), NumberMarker(address));

            byte[] program = variableRelative
                ? BuildBasicLine(10, Token(249), Token(192), Ascii("(3"), NumberMarker(3), Ascii("+("),
                    Token(190), Ascii("23627"), NumberMarker(23627), Ascii(")+256"), NumberMarker(256),
                    Ascii("*("), Token(190), Ascii("23628"), NumberMarker(23628), Ascii("))"))
                : UsrLine((ushort)(SpectrumRomWorkspace.BasicProgramStart + UsrLine(24000).Length + 3));
            byte[] loader =
            [
                0x3A, 0x45, 0x5C, // LD A,(PPC): observe the current BASIC line set by the ROM.
                0x32, 0x00, 0x90,
                0xDD, 0x21, 0x01, 0x90, // LD IX,$9001: destination of the headerless records.
                0x11, 0x01, 0x00, 0x3E, 0xFF, 0x37, 0xCD, 0x56, 0x05,
                0x11, 0x01, 0x00, 0x3E, 0xFF, 0x37, 0xCD, 0x56, 0x05,
                0x18, 0xFE
            ];
            if (createsVariable)
            {
                Assert.Equal(-1, Array.IndexOf(loader, (byte)'"'));
                program = BuildBasicProgram(
                    BuildBasicLine(5, Token(241), Ascii("a$=\""), loader, Ascii("\"")),
                    program);
            }

            byte[] basicAndVariables = createsVariable
                ? program
                : [..program, 0x41, (byte)loader.Length, 0, ..loader];
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "LOADER", (ushort)basicAndVariables.Length,
                    (ushort)(createsVariable ? 5 : 10), (ushort)program.Length),
                BuildDataBlock(basicAndVariables),
                BuildDataBlock([0xA5]),
                BuildDataBlock([0x5A])));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(variableRelative ? TapeLoadPlanReason.HeaderlessContinuationRequiresNativeLoad
                : TapeLoadPlanReason.EmbeddedLoaderWithHeaderlessDataRequiresRom, plan.ReasonCode);
            TapeExecutionResult result = TapLoader.ExecutePlan(machine, "embedded-loader.tap", blocks, plan);
            Assert.Equal(variableRelative ? 0 : 2, result.ConsumedBlockCount);
            for (int frame = 0; frame < 3000 && machine.TapeTransportState != TapeTransportState.Ended; frame++)
                machine.ExecuteFrame();

            Assert.Equal(TapeTransportState.Ended, machine.TapeTransportState);
            Assert.Equal(model, machine.MachineModel);
            Assert.Equal((byte)10, machine.PeekMemory(0x9000));
            Assert.Equal((byte)0xA5, machine.PeekMemory(0x9001));
            Assert.Equal((byte)0x5A, machine.PeekMemory(0x9002));
        }

        [Fact]
        public void UsrVal_IgnoresValInFollowingStatement()
        {
            byte[] program = BuildBasicLine(10, Token(249), Token(192), Ascii("30000"), NumberMarker(30000),
                Ascii(":"), Token(234), Token(176), Ascii("\"123\""));
            Assert.False(BasicBootstrapExecutor.HasUsrInStatement(
                program, (ushort)program.Length, 10, "RANDOMIZE", requireVal: true));
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum128K, true, TapeLoadPlanReason.ReturningUsrValRequires48Basic)]
        [InlineData(SpectrumMachineModel.Spectrum128K, false, TapeLoadPlanReason.UsrValRequiresRom)]
        [InlineData(SpectrumMachineModel.Spectrum48K, true, TapeLoadPlanReason.UsrValRequiresRom)]
        public void ReturningUsrVal_ProtectsThe128BasicReturnWhenAnotherLoadFollows(
            SpectrumMachineModel model, bool reload, TapeLoadPlanReason expected)
        {
            string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(model == SpectrumMachineModel.Spectrum48K
                ? SpectrumRomSet.Bundled48K(roms) : SpectrumRomSet.Bundled128K(roms));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(20, Token(249), Token(192), Token(176), Ascii("\"32768\"")),
                BuildBasicLine(30, Token(251)),
                BuildBasicLine(40, reload ? Token(239) : Token(234), QuoteQuote(), Token(175)));
            var blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "START", 2, 0x8000, 0), BuildDataBlock([0xAF, 0xC9]),
                BuildHeaderBlock(3, "NEXT", 2, 0x9000, 0), BuildDataBlock([0xA5, 0x5A])));

            var plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
            Assert.Equal(expected, plan.ReasonCode);
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void UsrVal_RomEvaluatesLiveProgramAddress(SpectrumMachineModel model)
        {
            string roms = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(model == SpectrumMachineModel.Spectrum48K
                ? SpectrumRomSet.Bundled48K(roms)
                : SpectrumRomSet.Bundled128K(roms));
            machine.Reset(model);

            // Compute the entry point from PROG in the ROM, not from a cached numeric literal.
            byte[] Line(int addressOffset, byte[] code) => BuildBasicLine(10, Token(249), Token(192), Token(176),
                Ascii("\""), Token(190), Ascii("23635+256*"), Token(190), Ascii($"23636+{addressOffset:D2}\":"),
                Token(234), code);
            byte[] loader = [0x3E, 0xA5, 0x32, 0x00, 0x90, 0x18, 0xFE];
            byte[] program = Line(Line(0, []).Length - 1, loader);
            var blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program), BuildDataBlock([0x42])));

            var plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.UsrValRequiresRom, plan.ReasonCode);
            TapLoader.ExecutePlan(machine, "boot.tap", blocks, plan);
            for (int i = 0; i < 1400 && machine.PeekMemory(0x9000) != 0xA5; i++)
                machine.ExecuteFrame();
            Assert.Equal(0xA5, machine.PeekMemory(0x9000));
            Assert.Equal(model, machine.MachineModel);
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K, false)]
        [InlineData(SpectrumMachineModel.Spectrum48K, true)]
        [InlineData(SpectrumMachineModel.Spectrum128K, false)]
        [InlineData(SpectrumMachineModel.Spectrum128K, true)]
        public void LeadingBasicLoadProbe_DeclinesExpressionsThatNeedTheRom(SpectrumMachineModel model, bool romOnlyOperand)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            // BIN followed directly by a cached number has no textual operand for the bootstrap evaluator.
            byte[] operand = romOnlyOperand ? Token(196) : Ascii("5");
            byte[] loader = BuildBasicProgram(
                BuildBasicLine(10, Token(244), Ascii("36864"), NumberMarker(36864), Comma(),
                    operand, NumberMarker(5)),
                BuildBasicLine(20, Token(239), QuoteQuote(), Token(175)));
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "RUNTIME", (ushort)loader.Length, 10, (ushort)loader.Length),
                BuildDataBlock(loader),
                BuildHeaderBlock(3, "DATA", 1, 0x9100, 0),
                BuildDataBlock([0x42])));

            Assert.Equal(!romOnlyOperand,
                TapLoader.CanSatisfyLeadingBasicLoadRequestsBeforeProtectedRemainder(
                    machine, blocks, use128kMode: model == SpectrumMachineModel.Spectrum128K));
        }

        [Fact]
        public void CreateExecutionPlan_UsesRomBootstrap_WhenMixedTapeBasicIsNotBootstrapSafe()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] protectedLoader = BuildBasicProgram(
                    BuildBasicLine(0, Token(234), Ascii("PROTECTED LOADER")),
                    BuildBasicLine(0,
                        Token(241), Ascii("entry"), Equals(),
                        Token(190), Ascii("23627"), NumberMarker(23627)),
                    BuildBasicLine(5,
                        Token(244), Ascii("23388"), NumberMarker(23388),
                        Comma(), Ascii("16"), NumberMarker(16)),
                    BuildBasicLine(10,
                        Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)));
                byte[] tape = BuildTap(
                    BuildHeaderBlock(
                        type: 0,
                        fileName: "LOADER",
                        dataLength: (ushort)protectedLoader.Length,
                        parameter1: 0,
                        parameter2: (ushort)protectedLoader.Length),
                    BuildDataBlock(protectedLoader),
                    BuildDataBlock(new byte[] { 0x10, 0x20, 0x30 }, flag: 0x98));

                MethodInfo parseBlocks = typeof(TapLoader).GetMethod("ParseBlocks", BindingFlags.NonPublic | BindingFlags.Static)!;
                var blocks = (IReadOnlyList<TapeBlock>)parseBlocks.Invoke(null, new object[] { tape })!;
                var machine = new SpectrumMachine(tempFolder);

                TapeLoadPlan plan = TapLoader.CreateExecutionPlan(machine, blocks);

                Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
                Assert.Equal(TapeLoadPlanReason.NonCanonicalBasicProgram, plan.ReasonCode);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void CreateExecutionPlan_UsesRomBootstrap_For128kMixedMachineCodeHandoff()
        {
            string tempFolder = CreateTempRoms();
            Type tapLoaderType = typeof(TapLoader);
            MethodInfo parseBlocks = tapLoaderType.GetMethod("ParseBlocks", BindingFlags.NonPublic | BindingFlags.Static)!;
            MethodInfo createPlan = tapLoaderType.GetMethod("CreateExecutionPlan", BindingFlags.NonPublic | BindingFlags.Static)!;

            try
            {
                byte[] program = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(253), Ascii("24063"), NumberMarker(24063),
                        Colon(),
                        Token(239), QuoteQuote(), Ascii(" "), Token(170),
                        Colon(),
                        Token(218), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(217), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(245), Token(172), Ascii("18"), NumberMarker(18), Ascii(","), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(239), QuoteQuote(), Ascii(" "), Token(175), Ascii("24064 "), NumberMarker(24064),
                        Colon(),
                        Token(249), Ascii(" "), Token(192), Ascii("52261"), NumberMarker(52261)));
                byte[] standardPrefix = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "MIXED", dataLength: (ushort)program.Length, parameter1: 10, parameter2: (ushort)program.Length),
                    BuildDataBlock(program),
                    BuildHeaderBlock(type: 3, fileName: "SCREEN", dataLength: 1, parameter1: 0x4000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0x00 }),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 1, parameter1: 0x5E00, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xC9 }));
                var blocks = new List<TapeBlock>(
                    (IReadOnlyList<TapeBlock>)parseBlocks.Invoke(null, new object[] { standardPrefix })!)
                {
                    TapeBlock.CreateStopTape(),
                    TapeBlock.CreateData(
                        new byte[] { 0x80, 0x00, 0x80 },
                        pilotPulseLength: 2168,
                        pilotPulseCount: 3223,
                        syncFirstPulseLength: 667,
                        syncSecondPulseLength: 735,
                        zeroBitPulseLength: 855,
                        oneBitPulseLength: 1710,
                        usedBitsInLastByte: 8,
                        pauseAfterBlockMs: 1000)
                };

                var machine48k = new SpectrumMachine(tempFolder);
                machine48k.Reset(SpectrumMachineModel.Spectrum48K);
                var plan48k = (TapeLoadPlan)createPlan.Invoke(null, new object[] { machine48k, blocks })!;
                Assert.Equal(TapeLoadStrategy.BootstrapHybrid, plan48k.Strategy);
                Assert.Equal(TapeLoadPlanReason.BasicBootstrapMounted, plan48k.ReasonCode);

                var machine128k = new SpectrumMachine(tempFolder);
                var plan128k = (TapeLoadPlan)createPlan.Invoke(null, new object[] { machine128k, blocks })!;
                Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan128k.Strategy);
                Assert.Equal(TapeLoadPlanReason.MachineCodeHandoffRequiresRom, plan128k.ReasonCode);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void TapeWithStopMarker_RunsBasicLoadAndPauseAfterReturningUsr(SpectrumMachineModel model)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] program = BuildBasicProgram(
                BuildBasicLine(10, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(20, Token(249), Token(192), Ascii("32768"), NumberMarker(32768)),
                BuildBasicLine(30, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(40, Token(242), Ascii("0"), NumberMarker(0)),
                BuildBasicLine(50, Token(249), Token(192), Ascii("33024"), NumberMarker(33024)));
            var blocks = new List<TapeBlock>(TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                BuildDataBlock(program),
                BuildHeaderBlock(3, "FIRST", 6, 0x8000, 0),
                BuildDataBlock([0x3E, 0xA5, 0x32, 0x00, 0x90, 0xC9]),
                BuildHeaderBlock(3, "SECOND", 6, 0x8100, 0),
                BuildDataBlock([0x3E, 0x5A, 0x32, 0x01, 0x90, 0xC9]))))
            {
                TapeBlock.CreateStopTape()
            };

            TapeLoadPlan plan = TapLoader.CreateExecutionPlan(machine, blocks);
            Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
            Assert.Equal(TapeLoadPlanReason.BasicContinuationAfterUsrRequiresRom, plan.ReasonCode);
            TapLoader.ExecutePlan(machine, "returning-usr-with-stop.tzx", blocks, plan);

            for (int frame = 0; frame < 1500 && machine.LastTapeTransportTransition != TapeTransportTransition.StopMarker; frame++)
                machine.ExecuteFrame();
            Assert.Equal(TapeTransportTransition.StopMarker, machine.LastTapeTransportTransition);
            Assert.Equal(0xA5, machine.PeekMemory(0x9000));
            Assert.Equal(0x3E, machine.PeekMemory(0x8100));
            Assert.Equal(0, machine.PeekMemory(0x9001));

            machine.SetKey(6, 0, true);
            for (int frame = 0; frame < 16; frame++)
                machine.ExecuteFrame();
            machine.SetKey(6, 0, false);

            Assert.Equal(0x5A, machine.PeekMemory(0x9001));
            Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);
        }

        [Theory]
        [InlineData(TapeLoadPlanReason.UnsupportedMixedBootstrapControlFlow)]
        [InlineData(TapeLoadPlanReason.UnsupportedStandardBootstrapControlFlow)]
        public void ExecutePlan_UsesNative128TapeLoader_WhenUnsupportedBootstrapNeeds128State(
            TapeLoadPlanReason reasonCode)
        {
            byte[] protectedLoader = BuildBasicProgram(
                BuildBasicLine(0, Token(234), Ascii("PROTECTED LOADER")),
                BuildBasicLine(0,
                    Token(241), Ascii("entry"), Equals(),
                    Token(190), Ascii("23627"), NumberMarker(23627)),
                BuildBasicLine(5,
                    Token(244), Ascii("23388"), NumberMarker(23388),
                    Comma(), Ascii("16"), NumberMarker(16)),
                BuildBasicLine(10,
                    Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)));
            byte[] tape = BuildTap(
                BuildHeaderBlock(
                    type: 0,
                    fileName: "LOADER",
                    dataLength: (ushort)protectedLoader.Length,
                    parameter1: 0,
                    parameter2: (ushort)protectedLoader.Length),
                BuildDataBlock(protectedLoader),
                BuildDataBlock(new byte[] { 0x10, 0x20, 0x30 }, flag: 0x98));
            MethodInfo parseBlocks = typeof(TapLoader).GetMethod(
                "ParseBlocks",
                BindingFlags.NonPublic | BindingFlags.Static)!;
            var blocks = (IReadOnlyList<TapeBlock>)parseBlocks.Invoke(null, new object[] { tape })!;
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(romFolder);
            var plan = new TapeLoadPlan(
                TapeLoadStrategy.RomBootstrapMounted,
                reasonCode,
                "Synthetic unsupported bootstrap requiring native 128 BASIC.");

            TapeExecutionResult result = TapLoader.ExecutePlan(machine, "native-128-bootstrap.tap", blocks, plan);

            Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, result.Strategy);
            Assert.Equal(reasonCode, result.ReasonCode);
            Assert.Equal(0, result.ConsumedBlockCount);
            Assert.True(machine.HasMountedTape);
            Assert.Equal(SpectrumMachineModel.Spectrum128K, machine.MachineModel);
            Assert.Equal(1, machine.CurrentRomBank);
            Assert.Equal(0, machine.PagedRamBank);
            Assert.NotEqual(0, machine.PeekMemory(23611) & 0x10);
            Assert.Equal(0xCF, machine.PeekMemory(23389));

            machine.Cpu.Regs.PC = machine.RomProfile.LoadBytesTrapAddress;
            machine.Cpu.Regs.SP = 0x9000;
            machine.Cpu.Regs.IX = 0x8000;
            machine.Cpu.Regs.DE = 1;
            machine.Cpu.Regs.A = 0;
            machine.Cpu.Regs.F = 1;
            Assert.False(machine.TryServiceTapeTrap());
        }

        [Fact]
        public void CreateExecutionPlan_UsesRealRomLoader_ForInconsistentBasicHeaderDataPair()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] payload = new byte[637];
                byte[] tape = BuildTap(
                    BuildHeaderBlock(
                        type: 0,
                        fileName: "LOADER",
                        dataLength: (ushort)payload.Length,
                        parameter1: 10,
                        parameter2: 42020),
                    BuildDataBlock(payload));
                MethodInfo parseBlocks = typeof(TapLoader).GetMethod("ParseBlocks", BindingFlags.NonPublic | BindingFlags.Static)!;
                var blocks = (IReadOnlyList<TapeBlock>)parseBlocks.Invoke(null, new object[] { tape })!;
                var machine = new SpectrumMachine(tempFolder);

                TapeLoadPlan plan = TapLoader.CreateExecutionPlan(machine, blocks);

                Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
                Assert.Equal(TapeLoadPlanReason.InconsistentStandardBasicPair, plan.ReasonCode);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void LoadWithPolicy_InconsistentBasicHeader_StartsNativeRomLoader(
            SpectrumMachineModel machineModel)
        {
            string tapePath = Path.Combine(Path.GetTempPath(), $"native-rom-loader-{Guid.NewGuid():N}.tap");

            try
            {
                byte[] payload = new byte[] { 0x0D };
                File.WriteAllBytes(tapePath, BuildTap(
                    BuildHeaderBlock(
                        type: 0,
                        fileName: "ROM HEADER",
                        dataLength: (ushort)payload.Length,
                        parameter1: 0,
                        parameter2: 42020),
                    BuildDataBlock(payload)));

                string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
                var machine = new SpectrumMachine(romFolder);
                machine.Reset(machineModel);

                TapeExecutionResult result = TapLoader.LoadWithPolicy(machine, tapePath);

                Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, result.Strategy);
                Assert.Equal(TapeLoadPlanReason.InconsistentStandardBasicPair, result.ReasonCode);
                Assert.True(machine.HasMountedTape);
                Assert.True(
                    machine.Cpu.Regs.PC is >= 0x0556 and <= 0x0605 ||
                    (machine.PeekMemory(23611) & 0x10) != 0);

                machine.Cpu.Regs.PC = machine.RomProfile.LoadBytesTrapAddress;
                machine.Cpu.Regs.IX = 0x8000;
                machine.Cpu.Regs.DE = 1;
                machine.Cpu.Regs.A = 0;
                machine.Cpu.Regs.F = 1;
                Assert.False(machine.TryServiceTapeTrap());
            }
            finally
            {
                File.Delete(tapePath);
            }
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void LoadWithPolicy_NonCanonicalBasicProgram_StartsNativeRomLoader(
            SpectrumMachineModel machineModel)
        {
            string tapePath = Path.Combine(Path.GetTempPath(), $"protected-basic-{Guid.NewGuid():N}.tap");

            try
            {
                byte[] protectedProgram = BuildBasicProgram(
                    BuildBasicLine(0, Token(234), Ascii("EMBEDDED CODE")),
                    BuildBasicLine(0,
                        Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)));
                File.WriteAllBytes(tapePath, BuildTap(
                    BuildHeaderBlock(
                        type: 0,
                        fileName: "PROTECTED",
                        dataLength: (ushort)protectedProgram.Length,
                        parameter1: 0,
                        parameter2: (ushort)protectedProgram.Length),
                    BuildDataBlock(protectedProgram),
                    BuildDataBlock(new byte[] { 0x10, 0x20, 0x30 }, flag: 0x98)));

                string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
                var machine = new SpectrumMachine(romFolder);
                machine.Reset(machineModel);

                TapeExecutionResult result = TapLoader.LoadWithPolicy(machine, tapePath);

                Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, result.Strategy);
                Assert.Equal(TapeLoadPlanReason.NonCanonicalBasicProgram, result.ReasonCode);
                Assert.Equal(0, result.ConsumedBlockCount);
                Assert.True(machine.HasMountedTape);
                Assert.True(
                    machine.Cpu.Regs.PC is >= 0x0556 and <= 0x0605 ||
                    (machine.PeekMemory(23611) & 0x10) != 0);

                machine.Cpu.Regs.PC = machine.RomProfile.LoadBytesTrapAddress;
                machine.Cpu.Regs.IX = 0x8000;
                machine.Cpu.Regs.DE = 1;
                machine.Cpu.Regs.A = 0;
                machine.Cpu.Regs.F = 1;
                Assert.False(machine.TryServiceTapeTrap());
            }
            finally
            {
                File.Delete(tapePath);
            }
        }

        [Theory]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        public void ProtectedLineZeroChannelWrite_Uses48BasicWithoutChanging128kHardware(
            bool pokesChannel, bool protectedStream, bool uses48Basic)
        {
            string romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            var machine = new SpectrumMachine(SpectrumRomSet.Bundled128K(romFolder));
            machine.Reset(SpectrumMachineModel.Spectrum128K);
            byte[] channelPointer = [..Ascii("(("), ..Token(190), ..Ascii("23633"), ..NumberMarker(23633),
                ..Ascii(")+256"), ..NumberMarker(256), ..Ascii("*("), ..Token(190), ..Ascii("23634"),
                ..NumberMarker(23634), ..Ascii("))")];
            byte[] literal = [..Ascii("32768"), ..NumberMarker(32768)];
            byte[] program = BuildBasicProgram(
                BuildBasicLine(0, Token(234), Ascii("BOOT")),
                BuildBasicLine(0, Token(244), pokesChannel ? channelPointer : literal, Comma(),
                    pokesChannel ? literal : channelPointer));
            var blocks = new List<TapeBlock>(TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 0, (ushort)program.Length),
                BuildDataBlock(program))));
            if (protectedStream)
                blocks.Add(TapeBlock.CreateByteStreamData([0xCA], 500, 1000, 8, 0));

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(uses48Basic ? TapeLoadPlanReason.BasicChannelBootstrapRequires48Basic
                : TapeLoadPlanReason.NonCanonicalBasicProgram, plan.ReasonCode);
            Assert.Equal(0, TapLoader.ExecutePlan(machine, "channel-loader.tap", blocks, plan).ConsumedBlockCount);
            Assert.Equal(uses48Basic ? (byte)0x3F : (byte)0, machine.Cpu.Regs.I);
            Assert.Equal(SpectrumMachineModel.Spectrum128K, machine.MachineModel);
            Assert.Equal(SpectrumMachine.FrameTStates128, machine.FrameTStates);
            Assert.False(machine.PagingLocked);
        }

        [Fact]
        public void TryExecuteLoadedMountedBasicProgram_RejectsMalformedExpressionBeforeExecution()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] malformedProgram = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(235), Ascii("i"), Equals(), Ascii("("),
                        Ascii("1"), NumberMarker(1), Token(204),
                        Ascii("2"), NumberMarker(2)));
                TapeBlock headerBlock = TapeBlock.CreateData(
                    BuildHeaderBlock(
                        type: 0,
                        fileName: "MALFORMED",
                        dataLength: (ushort)malformedProgram.Length,
                        parameter1: 10,
                        parameter2: (ushort)malformedProgram.Length),
                    2168,
                    8063,
                    667,
                    735,
                    855,
                    1710,
                    8,
                    1000);
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.NonPublic | BindingFlags.Static)!;
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method => method.Name == "LoadBasicProgram" && method.GetParameters().Length == 3);
                MethodInfo tryExecute = typeof(TapLoader).GetMethod(
                    "TryExecuteLoadedMountedBasicProgram",
                    BindingFlags.NonPublic | BindingFlags.Static)!;
                var machine = new SpectrumMachine(tempFolder);
                loadBasicProgram.Invoke(null, new object[] { machine, header, malformedProgram });

                bool executed = (bool)tryExecute.Invoke(
                    null,
                    new object[]
                    {
                        machine,
                        (ushort)malformedProgram.Length,
                        (ushort)malformedProgram.Length,
                        (ushort)10
                    })!;

                Assert.False(executed);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void CreateExecutionPlan_UsesRomBootstrap_ForInteractivePauseBeforeStandardCodeLoad()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10, Token(245), Ascii(" "), Ascii("\"READY\"")),
                    BuildBasicLine(20, Token(242), Ascii("0"), NumberMarker(0)),
                    BuildBasicLine(30, Token(239), QuoteQuote(), Ascii(" "), Token(175)),
                    BuildBasicLine(40,
                        Token(245), Ascii(" "), Token(192), Ascii("25000"), NumberMarker(25000)));
                byte[] tape = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "INTERACT", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 2, parameter1: 25000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xF3, 0xC9 }));

                MethodInfo parseBlocks = typeof(TapLoader).GetMethod("ParseBlocks", BindingFlags.NonPublic | BindingFlags.Static)!;
                var blocks = (IReadOnlyList<TapeBlock>)parseBlocks.Invoke(null, new object[] { tape })!;
                var machine = new SpectrumMachine(tempFolder);

                TapeLoadPlan plan = TapLoader.CreateExecutionPlan(machine, blocks);

                Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadWithPolicy_Uses_Rom_Bootstrap_When_Mounted_Loader_Has_Unsupported_Control_Flow()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "control-flow-loader.tap");

            try
            {
                byte[] rom = new byte[16384];
                byte[] bootstrap =
                {
                    0x31, 0x58, 0xFF,       // LD SP,FF58
                    0x21, 0x50, 0xFF,       // LD HL,FF50
                    0x22, 0x3D, 0x5C,       // LD (ERR_SP),HL
                    0xC3, 0xE7, 0x15        // JP 15E7
                };
                Buffer.BlockCopy(bootstrap, 0, rom, 0, bootstrap.Length);
                File.WriteAllBytes(Path.Combine(tempFolder, "128-1.rom"), rom);

                byte[] loader = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(253), Ascii("24575"), NumberMarker(24575),
                        Colon(),
                        Token(239), Ascii("\"\""), Token(175),
                        Colon(),
                        Token(239), Ascii("\"\""), Token(175),
                        Colon(),
                        Token(239), Ascii("\"\""), Token(175)),
                    BuildBasicLine(20,
                        Token(250), Token(192), Ascii("60895"), NumberMarker(60895),
                        Token(203), Token(248), Ascii("\"SCORE\""), Token(175),
                        Colon(),
                        Token(236), Ascii("20"), NumberMarker(20)),
                    BuildBasicLine(30,
                        Token(239), Ascii("\"SCORE\""), Token(175),
                        Colon(),
                        Token(236), Ascii("20"), NumberMarker(20)));
                byte[] tape = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "LOADER", dataLength: (ushort)loader.Length, parameter1: 10, parameter2: (ushort)loader.Length),
                    BuildDataBlock(loader),
                    BuildHeaderBlock(type: 3, fileName: "PART1", dataLength: 1, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0x11 }),
                    BuildHeaderBlock(type: 3, fileName: "PART2", dataLength: 1, parameter1: 0x9000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0x22 }),
                    BuildHeaderBlock(type: 3, fileName: "PART3", dataLength: 1, parameter1: 0xA000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0x33 }));
                File.WriteAllBytes(tapePath, tape);

                var machine = new SpectrumMachine(tempFolder, SpectrumRomProfile.SyntheticTest);
                TapeExecutionResult result = TapLoader.LoadWithPolicy(machine, tapePath);

                Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, result.Strategy);
                Assert.Equal(TapeLoadPlanReason.UnsupportedStandardBootstrapControlFlow, result.ReasonCode);
                Assert.Contains("ROM control", result.Reason, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(2, result.ConsumedBlockCount);
                Assert.True(machine.HasMountedTape);
                Assert.Equal((ushort)0x1B9E, machine.Cpu.Regs.PC);
                Assert.Equal((ushort)10, machine.Cpu.Regs.HL);
                Assert.Equal(ReadWord(machine, 23613), machine.Cpu.Regs.SP);
                Assert.Equal((ushort)0x1303, ReadWord(machine, machine.Cpu.Regs.SP));
                Assert.NotEqual(0, machine.PeekMemory(23611) & 0x80);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadLeadingBasicProgramAndMountRemainingForRomAutoStart_Mounts_Second_Basic_Stage_For_Rom_Driven_Autostart()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] rom = new byte[16384];
                byte[] bootstrap =
                {
                    0x31, 0x58, 0xFF,       // LD SP,FF58
                    0x21, 0x50, 0xFF,       // LD HL,FF50
                    0x22, 0x3D, 0x5C,       // LD (ERR_SP),HL
                    0xC3, 0xE7, 0x15        // JP 15E7
                };
                Buffer.BlockCopy(bootstrap, 0, rom, 0, bootstrap.Length);
                File.WriteAllBytes(Path.Combine(tempFolder, "128-1.rom"), rom);

                byte[] firstStage = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(244), Ascii("23624"), NumberMarker(23624), Ascii(","), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(239)));
                byte[] secondStage = BuildBasicProgram(
                    BuildBasicLine(0,
                        Token(244), Ascii("23624"), NumberMarker(23624), Ascii(","), Ascii("5"), NumberMarker(5)));

                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "BOOT", dataLength: (ushort)firstStage.Length, parameter1: 10, parameter2: (ushort)firstStage.Length),
                    BuildDataBlock(firstStage),
                    BuildHeaderBlock(type: 0, fileName: "STAGE2", dataLength: (ushort)secondStage.Length, parameter1: 0, parameter2: (ushort)secondStage.Length),
                    BuildDataBlock(secondStage));

                var machine = new SpectrumMachine(tempFolder, SpectrumRomProfile.SyntheticTest);
                MethodInfo parseBlocks = typeof(TapLoader).GetMethod("ParseBlocks", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadRomBootstrap = typeof(TapLoader).GetMethod("LoadLeadingBasicProgramAndMountRemainingForRomAutoStart", BindingFlags.NonPublic | BindingFlags.Static)!;
                IReadOnlyList<TapeBlock> blocks = (IReadOnlyList<TapeBlock>)parseBlocks.Invoke(null, new object[] { tap })!;
                TapBootstrapResult result = (TapBootstrapResult)loadRomBootstrap.Invoke(null, new object[] { machine, "rom-driven.tap", blocks, true, 1, 1, true, true })!;

                Assert.Equal(4, result.TotalBlockCount);
                Assert.Equal(2, result.ConsumedBlockCount);
                Assert.True(machine.HasMountedTape);
                Assert.Equal("rom-driven.tap", machine.MountedTapeName);
                Assert.Equal((ushort)10, ReadWord(machine, 23618));
                Assert.Equal((byte)0, machine.PeekMemory(23620));
                Assert.Equal((byte)0x10, machine.PeekMemory(23388));
                MountedTape mountedTape = Assert.IsType<MountedTape>(machine.MountedTape);
                Assert.Equal("Pause", GetPrivateField(mountedTape, "earPlaybackState").ToString());
                Assert.Equal(3546900, (int)GetPrivateField(mountedTape, "earPulseLengthTStates"));
                Assert.Equal(2, (int)GetPrivateField(mountedTape, "earPlaybackBlockIndex"));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void ExecutePlan_DisablesRomTraps_WhenMountedContinuationIsUnrepresentable()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] rom = new byte[16384];
                byte[] bootstrap =
                {
                    0x31, 0x58, 0xFF,
                    0x21, 0x50, 0xFF,
                    0x22, 0x3D, 0x5C,
                    0xC3, 0xE7, 0x15
                };
                Buffer.BlockCopy(bootstrap, 0, rom, 0, bootstrap.Length);
                File.WriteAllBytes(Path.Combine(tempFolder, "128-1.rom"), rom);

                byte[] firstStage = BuildBasicProgram(
                    BuildBasicLine(10, Token(239)));
                IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                    BuildHeaderBlock(0, "BOOT", (ushort)firstStage.Length, 10, (ushort)firstStage.Length),
                    BuildDataBlock(firstStage),
                    BuildHeaderBlock(3, "CODE", 1, 0x8000, 0),
                    BuildDataBlock(new byte[] { 0xC9 })));
                var machine = new SpectrumMachine(tempFolder, SpectrumRomProfile.SyntheticTest);
                var plan = new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.UnrepresentableMountedContinuation,
                    "Synthetic unrepresentable mounted continuation.");

                TapeExecutionResult result = TapLoader.ExecutePlan(machine, "unrepresentable.tap", blocks, plan);

                Assert.Equal(TapeLoadPlanReason.UnrepresentableMountedContinuation, result.ReasonCode);
                MountedTape mountedTape = Assert.IsType<MountedTape>(machine.MountedTape);
                Assert.False((bool)GetPrivateField(mountedTape, "allowRomLoadTraps"));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BootstrapBasicProgramAndMountRemaining_Rejects_NonBasic_Leader()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "nonbasicbootstrap.tap");

            try
            {
                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 4, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 1, 2, 3, 4 }));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);

                Assert.Throws<InvalidOperationException>(() =>
                    TapLoader.BootstrapBasicProgramAndMountRemaining(machine, tapePath));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BootstrapBasicProgramAndMountRemaining_Executes_AutoStart_Statements()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "autorun.tap");

            try
            {
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(253), Ascii("25999"), NumberMarker(25999),
                        Colon(),
                        Token(239), QuoteQuote(), Ascii(" "), Token(175),
                        Colon(),
                        Token(244), Ascii("40000"), NumberMarker(40000), Comma(), Ascii("1"), NumberMarker(1),
                        Colon(),
                        Token(235), Ascii("f"), Equals(), Ascii("40001"), NumberMarker(40001), Ascii(" "), Token(204), Ascii("40003"), NumberMarker(40003),
                        Colon(),
                        Token(227), Ascii("a"),
                        Colon(),
                        Token(244), Ascii("f"), Comma(), Ascii("a"),
                        Colon(),
                        Token(243), Ascii("f"),
                        Colon(),
                        Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)),
                    BuildBasicLine(20,
                        Token(228), Ascii("2"), NumberMarker(2), Comma(), Ascii("3"), NumberMarker(3), Comma(), Ascii("4"), NumberMarker(4)));

                byte[] codeLoader = new byte[] { 0x00, 0x01, 0x02 };

                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "AUTO", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: (ushort)codeLoader.Length, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(codeLoader));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapBootstrapResult result = TapLoader.BootstrapBasicProgramAndMountRemaining(machine, tapePath);

                Assert.Equal(2, result.ConsumedBlockCount);
                Assert.Equal((ushort)0x8000, machine.Cpu.Regs.PC);
                Assert.Equal(machine.RomProfile.UsrReturnAddress, ReadWord(machine, machine.Cpu.Regs.SP));
                Assert.Equal(machine.RomProfile.MainExecutionReportAddress, ReadWord(machine, (ushort)(machine.Cpu.Regs.SP + 2)));
                Assert.Equal((ushort)10, ReadWord(machine, 23618));
                Assert.True(machine.HasMountedTape);
                Assert.False(machine.MountedTape!.HasRemainingBlocks);
                Assert.Equal((byte)1, machine.PeekMemory(0x9C40));
                Assert.Equal((byte)2, machine.PeekMemory(0x9C41));
                Assert.Equal((byte)3, machine.PeekMemory(0x9C42));
                Assert.Equal((byte)4, machine.PeekMemory(0x9C43));
                Assert.Equal((ushort)25999, ReadWord(machine, 23730));
                Assert.Equal((byte)0x00, machine.PeekMemory(0x8000));
                Assert.Equal((byte)0x01, machine.PeekMemory(0x8001));
                Assert.Equal((byte)0x02, machine.PeekMemory(0x8002));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void AcceleratedAutorun_PushesUsrReturnFrameWithoutOverwritingCodeAboveRamTop(SpectrumMachineModel model)
        {
            string tempFolder = CreateTempRoms();
            try
            {
                const ushort codeStart = 0x8000;
                byte[] program = BuildBasicProgram(BuildBasicLine(10,
                    Token(253), Ascii("32767"), NumberMarker(32767), Colon(),
                    Token(239), QuoteQuote(), Token(175), Colon(),
                    Token(249), Token(192), Ascii("32768"), NumberMarker(32768)));
                byte[] code = { 0xF3, 0x3E, 0x6D, 0x32, 0x00, 0x90, 0x76 };
                string tapePath = Path.Combine(tempFolder, "autorun-at-ramtop.tap");
                File.WriteAllBytes(tapePath, BuildTap(
                    BuildHeaderBlock(0, "BOOT", (ushort)program.Length, 10, (ushort)program.Length),
                    BuildDataBlock(program),
                    BuildHeaderBlock(3, "CODE", (ushort)code.Length, codeStart, 0),
                    BuildDataBlock(code)));

                var machine = new SpectrumMachine(tempFolder);
                machine.Reset(model);
                TapeExecutionResult result = TapLoader.LoadWithPolicy(machine, tapePath);

                Assert.Equal(TapeLoadStrategy.FullFakeLoad, result.Strategy);
                Assert.Equal(codeStart, machine.Cpu.Regs.PC);
                for (int i = 0; i < code.Length; i++)
                    Assert.Equal(code[i], machine.PeekMemory((ushort)(codeStart + i)));
                Assert.True(machine.Cpu.Regs.SP + 3 < codeStart);
                Assert.Equal(machine.RomProfile.UsrReturnAddress, ReadWord(machine, machine.Cpu.Regs.SP));
                Assert.Equal(machine.RomProfile.MainExecutionReportAddress, ReadWord(machine, (ushort)(machine.Cpu.Regs.SP + 2)));

                machine.ExecuteFrame();
                Assert.Equal((byte)0x6D, machine.PeekMemory(0x9000));
                Assert.False(machine.Cpu.IFF1);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BootstrapBasicProgramAndMountRemaining_Arms_Headered_Code_Chain_Continuation()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "headered-chain.tap");

            try
            {
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(239), Ascii("\"STAGE1\" "), Token(175),
                        Colon(),
                        Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)),
                    BuildBasicLine(20,
                        Token(239), Ascii("\"STAGE2\" "), Token(175),
                        Colon(),
                        Token(249), Ascii(" "), Token(192), Ascii("36864"), NumberMarker(36864)));

                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "CHAIN", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 3, fileName: "STAGE1", dataLength: 1, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xC9 }),
                    BuildHeaderBlock(type: 3, fileName: "STAGE2", dataLength: 2, parameter1: 0x9000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0x00, 0xC9 }));
                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapLoader.BootstrapBasicProgramAndMountRemaining(machine, tapePath);

                Assert.Equal((ushort)0x8000, machine.Cpu.Regs.PC);
                Assert.True(machine.HasPendingMountedLoadUsrContinuation);
                Assert.True(machine.MountedTape!.IsActivelyStreamingEarSignal);

                machine.Cpu.Regs.PC = machine.RomProfile.UsrReturnAddress;
                MethodInfo resumeMethod = typeof(SpectrumMachine).GetMethod(
                    "TryResumePendingMountedLoadUsrContinuation",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;

                bool resumed = (bool)resumeMethod.Invoke(machine, new object[] { machine.Cpu })!;

                Assert.True(resumed);
                Assert.Equal(machine.RomProfile.BasicResumeExecutionLoopAddress, machine.Cpu.Regs.PC);
                Assert.False(machine.HasPendingMountedLoadUsrContinuation);
                Assert.True(machine.HasMountedTape);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BootstrapBasicProgramAndMountRemaining_Uses_Explicit_Code_Load_Address()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "code-address-override.tap");

            try
            {
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(239), QuoteQuote(), Ascii(" "), Token(175), Ascii("16384"), NumberMarker(16384),
                        Colon(),
                        Token(249), Ascii(" "), Token(192), Ascii("16384"), NumberMarker(16384)));
                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "LOADER", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 3, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xAA, 0xBB, 0xC9 }));
                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapLoader.BootstrapBasicProgramAndMountRemaining(machine, tapePath);

                Assert.Equal((ushort)0x4000, machine.Cpu.Regs.PC);
                Assert.Equal((byte)0xAA, machine.PeekMemory(0x4000));
                Assert.Equal((byte)0xBB, machine.PeekMemory(0x4001));
                Assert.Equal((byte)0xC9, machine.PeekMemory(0x4002));
                Assert.Equal((byte)0x00, machine.PeekMemory(0x8000));
                Assert.True(machine.HasMountedTape);
                Assert.False(machine.MountedTape!.HasRemainingBlocks);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void ShouldDeferToRomForMountedLoadProgram_Defers_Simple_ClearLoad_Programs()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(253), Ascii("25999"), NumberMarker(25999),
                        Colon(),
                        Token(239)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                Type executorType = typeof(BasicBootstrapExecutor);
                MethodInfo shouldDefer = executorType.GetMethod("ShouldDeferToRomForMountedLoadProgram", BindingFlags.Public | BindingFlags.Static)!;
                TapeBlock headerBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "STAGE1",
                    dataLength: (ushort)basicLoader.Length,
                    parameter1: 10,
                    parameter2: (ushort)basicLoader.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;

                loadBasicProgram.Invoke(null, new object[] { machine, header, basicLoader });

                bool defer = (bool)shouldDefer.Invoke(null, new object[] { machine, (ushort)23755, (ushort)basicLoader.Length, (ushort)10 })!;
                Assert.True(defer);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BasicBootstrapExecutor_CanExecuteProgram_Rejects_Duplicate_Line_Numbers()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] chainedLoader = BuildBasicProgram(
                    BuildBasicLine(0, Token(244), Ascii("23624"), Comma(), Ascii("0"), NumberMarker(0)),
                    BuildBasicLine(0, Token(244), Ascii("23662"), Comma(), Ascii("0"), NumberMarker(0)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                Type executorType = typeof(BasicBootstrapExecutor);
                MethodInfo parseLines = executorType.GetMethod("ParseLines", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo canExecute = executorType.GetMethod("CanExecuteProgram", BindingFlags.NonPublic | BindingFlags.Static)!;
                TapeBlock headerBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "CHAINED",
                    dataLength: (ushort)chainedLoader.Length,
                    parameter1: 0,
                    parameter2: (ushort)chainedLoader.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;

                loadBasicProgram.Invoke(null, new object[] { machine, header, chainedLoader });

                object parsedLines = parseLines.Invoke(null, new object[] { machine, (ushort)23755, (ushort)chainedLoader.Length })!;
                bool result = (bool)canExecute.Invoke(null, new object[] { parsedLines, (ushort)0 })!;

                Assert.False(result);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BasicBootstrapExecutor_ParseLines_Preserves_To_Keyword_Between_Variables()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] program = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(235), Ascii("D"), Equals(), Ascii("B"), Token(204), Ascii("B"), Ascii("+"), Ascii("C"), Ascii("-"), Ascii("1"), NumberMarker(1),
                        Colon(),
                        Token(243), Ascii("D")));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        ParameterInfo[] parameters = method.GetParameters();
                        return method.Name == "LoadBasicProgram" &&
                               parameters.Length == 4 &&
                               parameters[1].ParameterType.Name == "TapHeaderInfo";
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                Type executorType = typeof(BasicBootstrapExecutor);
                MethodInfo parseLines = executorType.GetMethod("ParseLines", BindingFlags.NonPublic | BindingFlags.Static)!;

                initializeMachine.Invoke(null, new object[] { machine, false });

                TapeBlock headerBlock = TapeBlock.CreateData(
                    BuildHeaderBlock(
                        type: 0,
                        fileName: "FORTEST",
                        dataLength: (ushort)program.Length,
                        parameter1: 10,
                        parameter2: (ushort)program.Length),
                    2168,
                    8063,
                    667,
                    735,
                    855,
                    1710,
                    8,
                    1000);
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;
                loadBasicProgram.Invoke(null, new object[] { machine, header, program, false });

                object parsedLines = parseLines.Invoke(null, new object[] { machine, (ushort)23755, (ushort)program.Length })!;
                object firstLine = ((System.Collections.IEnumerable)parsedLines).Cast<object>().First();
                var statements = (System.Collections.IEnumerable)firstLine.GetType().GetProperty("Statements")!.GetValue(firstLine)!;
                List<string> forStatement = ((System.Collections.IEnumerable)statements).Cast<object>()
                    .Select(statement => ((System.Collections.IEnumerable)statement).Cast<object>().Select(token => token.ToString()!).ToList())
                    .First();

                Assert.Equal(new[] { "FOR", "D", "=", "B", "TO", "B", "+", "C", "-", "1" }, forStatement);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void ExecuteBootstrapBasicAutoStart_Evaluates_Int_Division_In_Poke_Value()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] program = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(228), Ascii("513"), NumberMarker(513),
                        Colon(),
                        Token(227), Ascii("z"),
                        Colon(),
                        Token(244), Ascii("32000"), NumberMarker(32000), Comma(),
                        Ascii("z-256"), NumberMarker(256), Ascii("*"), Token(186),
                        Ascii("(z/256"), NumberMarker(256), Ascii(")")));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo executeBootstrap = typeof(TapLoader).GetMethod("ExecuteBootstrapBasicAutoStart", BindingFlags.NonPublic | BindingFlags.Static)!;

                initializeMachine.Invoke(null, new object[] { machine, false });
                TapeBlock headerBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "INTDIV",
                    dataLength: (ushort)program.Length,
                    parameter1: 10,
                    parameter2: (ushort)program.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;
                loadBasicProgram.Invoke(null, new object[] { machine, header, program });

                executeBootstrap.Invoke(null, new object[] { machine, (ushort)23755, (ushort)program.Length, (ushort)10, false });

                Assert.Equal((byte)1, machine.PeekMemory(32000));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BasicBootstrapExecutor_Tokenizes_Int_And_Division()
        {
            Type executorType = typeof(BasicBootstrapExecutor);
            MethodInfo tokenize = executorType.GetMethod("Tokenize", BindingFlags.NonPublic | BindingFlags.Static)!;
            object tokenSpans = tokenize.Invoke(null, new object[]
            {
                Token(186).Concat(Ascii("(-513/256)\r")).ToArray()
            })!;

            string[] tokens = ((System.Collections.IEnumerable)tokenSpans)
                .Cast<object>()
                .Select(token => token.GetType().GetProperty("Text")!.GetValue(token)!.ToString()!)
                .ToArray();

            Assert.Equal(new[] { "INT", "(", "-", "513", "/", "256", ")" }, tokens);
        }

        [Fact]
        public void BasicBootstrapExpression_IntDivisionRoundsNegativeValuesDown()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                var machine = new SpectrumMachine(tempFolder);
                Type parserType = typeof(BasicExpressionParser);
                ConstructorInfo parserCtor = parserType
                    .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Single(ctor => ctor.GetParameters().Length == 6);
                var tokens = new List<string> { "INT", "(", "-", "513", "/", "256", ")" };
                object parser = parserCtor.Invoke(new object[]
                {
                    machine,
                    new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                    tokens,
                    0,
                    tokens.Count - 1,
                    false
                });

                int value = (int)parserType
                    .GetMethod("Parse", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                    .Invoke(parser, Array.Empty<object>())!;

                Assert.Equal(-3, value);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BasicBootstrapExecutor_ImmediateProtectedProgram_DoesNotRequireRomDrivenMountedPath()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] protectedStage = BuildBasicProgram(
                    BuildBasicLine(0, Token(244), Ascii("23624"), Comma(), Ascii("0"), NumberMarker(0)),
                    BuildBasicLine(0, Token(244), Ascii("23662"), Comma(), Ascii("17"), NumberMarker(17)),
                    BuildBasicLine(0, Token(244), Ascii("23663"), Comma(), Ascii("34"), NumberMarker(34)),
                    BuildBasicLine(0, Token(244), Ascii("23664"), Comma(), Ascii("51"), NumberMarker(51)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                Type executorType = typeof(BasicBootstrapExecutor);
                MethodInfo requiresRomDriven = executorType.GetMethod("RequiresRomDrivenMountedLoadedProgram", BindingFlags.Public | BindingFlags.Static)!;
                TapeBlock headerBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "STAGE2",
                    dataLength: (ushort)protectedStage.Length,
                    parameter1: 0,
                    parameter2: (ushort)protectedStage.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;

                loadBasicProgram.Invoke(null, new object[] { machine, header, protectedStage });

                bool result = (bool)requiresRomDriven.Invoke(null, new object[] { machine, (ushort)23755, (ushort)protectedStage.Length, (ushort)0 })!;
                Assert.False(result);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void ExecuteBootstrapBasicAutoStart_Applies_SideEffectOnly_DuplicateLine_Loaded_Programs()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] firstStage = BuildBasicProgram(
                    BuildBasicLine(10, Token(239)));

                byte[] protectedStage = BuildBasicProgram(
                    BuildBasicLine(0, Token(244), Ascii("23624"), Comma(), Ascii("0"), NumberMarker(0)),
                    BuildBasicLine(0, Token(244), Ascii("23662"), Comma(), Ascii("17"), NumberMarker(17)),
                    BuildBasicLine(0, Token(244), Ascii("23663"), Comma(), Ascii("34"), NumberMarker(34)),
                    BuildBasicLine(0, Token(244), Ascii("23664"), Comma(), Ascii("51"), NumberMarker(51)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo executeBootstrap = typeof(TapLoader).GetMethod("ExecuteBootstrapBasicAutoStart", BindingFlags.NonPublic | BindingFlags.Static)!;

                initializeMachine.Invoke(null, new object[] { machine, false });

                TapeBlock firstHeaderBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "STAGE1",
                    dataLength: (ushort)firstStage.Length,
                    parameter1: 10,
                    parameter2: (ushort)firstStage.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object firstHeader = parseHeaderInfo.Invoke(null, new object[] { firstHeaderBlock })!;
                loadBasicProgram.Invoke(null, new object[] { machine, firstHeader, firstStage });

                TapeBlock secondHeader = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "STAGE2",
                    dataLength: (ushort)protectedStage.Length,
                    parameter1: 0,
                    parameter2: (ushort)protectedStage.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                TapeBlock secondData = TapeBlock.CreateData(BuildDataBlock(protectedStage), 2168, 3223, 667, 735, 855, 1710, 8, 1000);
                machine.MountTape(new MountedTape("protected.tap", new[] { secondHeader, secondData }));

                executeBootstrap.Invoke(null, new object[] { machine, (ushort)23755, (ushort)firstStage.Length, (ushort)10, false });

                ushort expectedVars = (ushort)(23755 + protectedStage.Length);
                ushort expectedVariablesEnd = (ushort)(23755 + protectedStage.Length);
                ushort expectedEditLine = (ushort)(expectedVariablesEnd + 1);
                Assert.Equal(expectedVars, ReadWord(machine, 23627));
                Assert.Equal(expectedEditLine, ReadWord(machine, 23641));
                Assert.Equal(expectedEditLine, ReadWord(machine, 23649));
                Assert.Equal(expectedEditLine, ReadWord(machine, 23651));
                Assert.Equal(expectedEditLine, ReadWord(machine, 23653));
                Assert.Equal((byte)0x00, machine.PeekMemory(23624));
                Assert.Equal((byte)17, machine.PeekMemory(23662));
                Assert.Equal((byte)34, machine.PeekMemory(23663));
                Assert.Equal((byte)51, machine.PeekMemory(23664));
                Assert.Equal(ReadWord(machine, 23641), ReadWord(machine, 23649));
                Assert.Equal(ReadWord(machine, 23641), ReadWord(machine, 23651));
                Assert.Equal(ReadWord(machine, 23641), ReadWord(machine, 23653));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void ExecuteBootstrapBasicAutoStart_Seeds_CurrentExecutionContext_For_ImmediateLoadedProgram()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] firstStage = BuildBasicProgram(
                    BuildBasicLine(10, Token(239)));

                byte[] protectedStage = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(244), Ascii("23662"), Comma(), Token(190), Ascii("23618"), NumberMarker(23618),
                        Colon(),
                        Token(244), Ascii("23663"), Comma(), Token(190), Ascii("23619"), NumberMarker(23619),
                        Colon(),
                        Token(244), Ascii("23664"), Comma(), Token(190), Ascii("23620"), NumberMarker(23620),
                        Colon(),
                        Token(244), Ascii("23624"), Comma(), Ascii("0"), NumberMarker(0)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo executeBootstrap = typeof(TapLoader).GetMethod("ExecuteBootstrapBasicAutoStart", BindingFlags.NonPublic | BindingFlags.Static)!;

                initializeMachine.Invoke(null, new object[] { machine, false });

                TapeBlock firstHeaderBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "STAGE1",
                    dataLength: (ushort)firstStage.Length,
                    parameter1: 10,
                    parameter2: (ushort)firstStage.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object firstHeader = parseHeaderInfo.Invoke(null, new object[] { firstHeaderBlock })!;
                loadBasicProgram.Invoke(null, new object[] { machine, firstHeader, firstStage });

                TapeBlock secondHeader = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "STAGE2",
                    dataLength: (ushort)protectedStage.Length,
                    parameter1: 10,
                    parameter2: (ushort)protectedStage.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                TapeBlock secondData = TapeBlock.CreateData(BuildDataBlock(protectedStage), 2168, 3223, 667, 735, 855, 1710, 8, 1000);
                machine.MountTape(new MountedTape("protected.tap", new[] { secondHeader, secondData }));

                executeBootstrap.Invoke(null, new object[] { machine, (ushort)23755, (ushort)firstStage.Length, (ushort)10, false });

                Assert.Equal((byte)10, machine.PeekMemory(23662));
                Assert.Equal((byte)0, machine.PeekMemory(23663));
                Assert.Equal((byte)3, machine.PeekMemory(23664));
                Assert.Equal((byte)0, machine.PeekMemory(23624));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void ExecuteBootstrapBasicAutoStart_Allows_Decorated_ImmediateLoadedProgram_To_Preserve_Protected_Handoff_State()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] firstStage = BuildBasicProgram(
                    BuildBasicLine(10, Token(239)));

                byte[] protectedStage = BuildBasicProgram(
                    BuildBasicLine(0, Ascii("Protected by SPEEDLOCK")),
                    BuildBasicLine(0,
                        Ascii("0"),
                        Colon(),
                        Token(251),
                        Colon(),
                        Token(244), Ascii("23624"), Comma(), Ascii("0"), NumberMarker(0)),
                    BuildBasicLine(0,
                        Token(244), Ascii("23662"), Comma(), Token(190), Ascii("23618"), NumberMarker(23618),
                        Colon(),
                        Token(244), Ascii("23663"), Comma(), Token(190), Ascii("23619"), NumberMarker(23619),
                        Colon(),
                        Token(244), Ascii("23664"), Comma(), Token(190), Ascii("23620"), NumberMarker(23620),
                        Colon(),
                        Token(244), Ascii("("), Token(190), Ascii("23641"), NumberMarker(23641), Ascii("+"), Ascii("256"), NumberMarker(256), Ascii("*"), Token(190), Ascii("23642"), NumberMarker(23642), Ascii(")"),
                        Comma(),
                        Token(190), Ascii("23649"), NumberMarker(23649),
                        Colon(),
                        Token(244), Ascii("("), Token(190), Ascii("23641"), NumberMarker(23641), Ascii("+"), Ascii("256"), NumberMarker(256), Ascii("*"), Token(190), Ascii("23642"), NumberMarker(23642), Ascii(")"), Ascii("+"), Ascii("1"), NumberMarker(1),
                        Comma(),
                        Token(190), Ascii("23650"), NumberMarker(23650),
                        Colon(),
                        Token(244), Ascii("("), Token(190), Ascii("23633"), NumberMarker(23633), Ascii("+"), Ascii("256"), NumberMarker(256), Ascii("*"), Token(190), Ascii("23634"), NumberMarker(23634), Ascii(")"),
                        Comma(),
                        Token(190), Ascii("23647"), NumberMarker(23647),
                        Colon(),
                        Token(244), Ascii("("), Token(190), Ascii("23633"), NumberMarker(23633), Ascii("+"), Ascii("256"), NumberMarker(256), Ascii("*"), Token(190), Ascii("23634"), NumberMarker(23634), Ascii(")"), Ascii("+"), Ascii("1"), NumberMarker(1),
                        Comma(),
                        Token(190), Ascii("23648"), NumberMarker(23648)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo executeBootstrap = typeof(TapLoader).GetMethod("ExecuteBootstrapBasicAutoStart", BindingFlags.NonPublic | BindingFlags.Static)!;

                initializeMachine.Invoke(null, new object[] { machine, false });

                TapeBlock firstHeaderBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "STAGE1",
                    dataLength: (ushort)firstStage.Length,
                    parameter1: 10,
                    parameter2: (ushort)firstStage.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object firstHeader = parseHeaderInfo.Invoke(null, new object[] { firstHeaderBlock })!;
                loadBasicProgram.Invoke(null, new object[] { machine, firstHeader, firstStage });

                TapeBlock secondHeader = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "STAGE2",
                    dataLength: (ushort)protectedStage.Length,
                    parameter1: 0,
                    parameter2: (ushort)protectedStage.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                TapeBlock secondData = TapeBlock.CreateData(BuildDataBlock(protectedStage), 2168, 3223, 667, 735, 855, 1710, 8, 1000);
                machine.MountTape(new MountedTape("protected.tap", new[] { secondHeader, secondData }));

                executeBootstrap.Invoke(null, new object[] { machine, (ushort)23755, (ushort)firstStage.Length, (ushort)10, false });

                ushort expectedVariablesEnd = (ushort)(23755 + protectedStage.Length);
                ushort expectedEditLine = (ushort)(expectedVariablesEnd + 1);
                ushort expectedWorkspace = (ushort)(expectedEditLine + 1);
                Assert.Equal((byte)0x00, machine.PeekMemory(23624));
                Assert.Equal((byte)0, machine.PeekMemory(23662));
                Assert.Equal((byte)0x00, machine.PeekMemory(23663));
                Assert.Equal((byte)3, machine.PeekMemory(23664));
                Assert.Equal(expectedEditLine, ReadWord(machine, 23641));
                Assert.Equal(expectedWorkspace, ReadWord(machine, 23649));
                Assert.Equal((byte)(expectedWorkspace & 0xFF), machine.PeekMemory(expectedEditLine));
                Assert.Equal((byte)(expectedWorkspace >> 8), machine.PeekMemory((ushort)(expectedEditLine + 1)));
                Assert.Equal(machine.PeekMemory(23647), machine.PeekMemory(ReadWord(machine, 23633)));
                Assert.Equal(machine.PeekMemory(23648), machine.PeekMemory((ushort)(ReadWord(machine, 23633) + 1)));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void ExecuteBootstrapBasicAutoStart_Read_Assigns_Multiple_Variables_From_One_Statement()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] program = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(227), Ascii("A"), Comma(), Ascii("B"),
                        Colon(),
                        Token(244), Ascii("23624"), Comma(), Ascii("A"),
                        Colon(),
                        Token(244), Ascii("23625"), Comma(), Ascii("B")),
                    BuildBasicLine(20,
                        Token(228),
                        Ascii("17"), NumberMarker(17), Comma(),
                        Ascii("34"), NumberMarker(34)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo executeBootstrap = typeof(TapLoader).GetMethod("ExecuteBootstrapBasicAutoStart", BindingFlags.NonPublic | BindingFlags.Static)!;

                initializeMachine.Invoke(null, new object[] { machine, false });
                TapeBlock headerBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "READ2",
                    dataLength: (ushort)program.Length,
                    parameter1: 10,
                    parameter2: (ushort)program.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;
                loadBasicProgram.Invoke(null, new object[] { machine, header, program });

                executeBootstrap.Invoke(null, new object[] { machine, (ushort)23755, (ushort)program.Length, (ushort)10, false });

                Assert.Equal((byte)17, machine.PeekMemory(23624));
                Assert.Equal((byte)34, machine.PeekMemory(23625));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void ExecuteBootstrapBasicAutoStart_Restore_Rewinds_Data_Stream_To_Target_Line()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] program = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(227), Ascii("A"),
                        Colon(),
                        Token(244), Ascii("23624"), Comma(), Ascii("A"),
                        Colon(),
                        Token(229), Ascii("30"), NumberMarker(30),
                        Colon(),
                        Token(227), Ascii("B"),
                        Colon(),
                        Token(244), Ascii("23625"), Comma(), Ascii("B")),
                    BuildBasicLine(20,
                        Token(228),
                        Ascii("1"), NumberMarker(1)),
                    BuildBasicLine(30,
                        Token(228),
                        Ascii("2"), NumberMarker(2)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo executeBootstrap = typeof(TapLoader).GetMethod("ExecuteBootstrapBasicAutoStart", BindingFlags.NonPublic | BindingFlags.Static)!;

                initializeMachine.Invoke(null, new object[] { machine, false });
                TapeBlock headerBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "RESTORE",
                    dataLength: (ushort)program.Length,
                    parameter1: 10,
                    parameter2: (ushort)program.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;
                loadBasicProgram.Invoke(null, new object[] { machine, header, program });

                executeBootstrap.Invoke(null, new object[] { machine, (ushort)23755, (ushort)program.Length, (ushort)10, false });

                Assert.Equal((byte)1, machine.PeekMemory(23624));
                Assert.Equal((byte)2, machine.PeekMemory(23625));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void ExecuteBootstrapBasicAutoStart_For_With_Start_Greater_Than_End_Skips_Loop_Body()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] program = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(229), Ascii("20"), NumberMarker(20),
                        Colon(),
                        Token(235), Ascii("A"), Equals(), Ascii("1"), NumberMarker(1), Ascii(" "), Token(204), Ascii("1"), NumberMarker(1),
                        Colon(),
                        Token(227), Ascii("B"), Comma(), Ascii("C"),
                        Colon(),
                        Token(235), Ascii("D"), Equals(), Ascii("B"), Token(204), Ascii("B"), Ascii("+"), Ascii("C"), Ascii("-"), Ascii("1"), NumberMarker(1),
                        Colon(),
                        Token(227), Ascii("C"),
                        Colon(),
                        Token(244), Ascii("D"), Comma(), Ascii("C"),
                        Colon(),
                        Token(243), Ascii("D"),
                        Colon(),
                        Token(243), Ascii("A")),
                    BuildBasicLine(20,
                        Token(228),
                        Ascii("40000"), NumberMarker(40000), Comma(),
                        Ascii("0"), NumberMarker(0), Comma(),
                        Ascii("50000"), NumberMarker(50000), Comma(),
                        Ascii("2"), NumberMarker(2), Comma(),
                        Ascii("11"), NumberMarker(11), Comma(),
                        Ascii("22"), NumberMarker(22)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo executeBootstrap = typeof(TapLoader).GetMethod("ExecuteBootstrapBasicAutoStart", BindingFlags.NonPublic | BindingFlags.Static)!;

                initializeMachine.Invoke(null, new object[] { machine, false });
                TapeBlock headerBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "FORSKIP",
                    dataLength: (ushort)program.Length,
                    parameter1: 10,
                    parameter2: (ushort)program.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;
                loadBasicProgram.Invoke(null, new object[] { machine, header, program });

                executeBootstrap.Invoke(null, new object[] { machine, (ushort)23755, (ushort)program.Length, (ushort)10, false });

                Assert.Equal((byte)0, machine.PeekMemory(50000));
                Assert.Equal((byte)0, machine.PeekMemory(50001));
                Assert.Equal((byte)0, machine.PeekMemory(40000));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BootstrapBasicProgramAndMountRemaining_Executes_ExolonStyle_Basic_Loader()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "exolon-style.tap");

            try
            {
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(231), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(218), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(217), Ascii("7"), NumberMarker(7),
                        Colon(),
                        Token(253), Ascii("25999"), NumberMarker(25999),
                        Colon(),
                        Token(239), QuoteQuote(), Ascii(" "), Token(175),
                        Colon(),
                        Token(244), Ascii("64659"), NumberMarker(64659), Comma(), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(244), Ascii("65105"), NumberMarker(65105), Comma(), Ascii("195"), NumberMarker(195),
                        Colon(),
                        Token(244), Ascii("65106"), NumberMarker(65106), Comma(), Ascii("153"), NumberMarker(153),
                        Colon(),
                        Token(244), Ascii("65107"), NumberMarker(65107), Comma(), Ascii("252"), NumberMarker(252),
                        Colon(),
                        Token(235), Ascii("f"), Equals(), Ascii("64662"), NumberMarker(64662), Ascii(" "), Token(204), Ascii("64689"), NumberMarker(64689),
                        Colon(),
                        Token(227), Ascii("a"),
                        Colon(),
                        Token(244), Ascii("f"), Comma(), Ascii("a"),
                        Colon(),
                        Token(243), Ascii("f"),
                        Colon(),
                        Token(249), Ascii(" "), Token(192), Ascii("65082"), NumberMarker(65082)),
                    BuildBasicLine(20,
                        Token(228),
                        Ascii("195"), NumberMarker(195), Comma(),
                        Ascii("98"), NumberMarker(98), Comma(),
                        Ascii("5"), NumberMarker(5), Comma(),
                        Ascii("243"), NumberMarker(243), Comma(),
                        Ascii("205"), NumberMarker(205), Comma(),
                        Ascii("142"), NumberMarker(142), Comma(),
                        Ascii("2"), NumberMarker(2), Comma(),
                        Ascii("28"), NumberMarker(28), Comma(),
                        Ascii("40"), NumberMarker(40), Comma(),
                        Ascii("250"), NumberMarker(250), Comma(),
                        Ascii("62"), NumberMarker(62), Comma(),
                        Ascii("33"), NumberMarker(33), Comma(),
                        Ascii("50"), NumberMarker(50), Comma(),
                        Ascii("81"), NumberMarker(81), Comma(),
                        Ascii("254"), NumberMarker(254), Comma(),
                        Ascii("62"), NumberMarker(62), Comma(),
                        Ascii("95"), NumberMarker(95), Comma(),
                        Ascii("50"), NumberMarker(50), Comma(),
                        Ascii("82"), NumberMarker(82), Comma(),
                        Ascii("254"), NumberMarker(254), Comma(),
                        Ascii("62"), NumberMarker(62), Comma(),
                        Ascii("254"), NumberMarker(254), Comma(),
                        Ascii("50"), NumberMarker(50), Comma(),
                        Ascii("83"), NumberMarker(83), Comma(),
                        Ascii("254"), NumberMarker(254), Comma(),
                        Ascii("195"), NumberMarker(195), Comma(),
                        Ascii("81"), NumberMarker(81), Comma(),
                        Ascii("254"), NumberMarker(254)));

                byte[] codeLoader = new byte[768];

                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "EXOLON", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 3, fileName: "EXOLON", dataLength: (ushort)codeLoader.Length, parameter1: 0xFC00, parameter2: 0),
                    BuildDataBlock(codeLoader));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapBootstrapResult result = TapLoader.BootstrapBasicProgramAndMountRemaining(machine, tapePath);

                Assert.Equal(2, result.ConsumedBlockCount);
                Assert.Equal((ushort)0xFE3A, machine.Cpu.Regs.PC);
                Assert.Equal((byte)0x00, machine.PeekMemory(64659));
                Assert.Equal((byte)0xC3, machine.PeekMemory(65105));
                Assert.Equal((byte)0x99, machine.PeekMemory(65106));
                Assert.Equal((byte)0xFC, machine.PeekMemory(65107));

                byte[] expectedPatch =
                {
                    195,98,5,243,205,142,2,28,40,250,62,33,50,81,254,62,95,50,82,254,62,254,50,83,254,195,81,254
                };

                for (int i = 0; i < expectedPatch.Length; i++)
                    Assert.Equal(expectedPatch[i], machine.PeekMemory((ushort)(64662 + i)));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BootstrapBasicProgramAndMountRemaining_Executes_Simple_Mounted_Load_Stages()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "mounted-stage.tap");

            try
            {
                byte[] firstStage = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(253), Ascii("25999"), NumberMarker(25999),
                        Colon(),
                        Token(239)));
                byte[] secondStage = BuildBasicProgram(
                    BuildBasicLine(20,
                        Token(244), Ascii("23624"), NumberMarker(23624), Comma(), Ascii("5"), NumberMarker(5)));

                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "STAGE1", dataLength: (ushort)firstStage.Length, parameter1: 10, parameter2: (ushort)firstStage.Length),
                    BuildDataBlock(firstStage),
                    BuildHeaderBlock(type: 0, fileName: "STAGE2", dataLength: (ushort)secondStage.Length, parameter1: 20, parameter2: (ushort)secondStage.Length),
                    BuildDataBlock(secondStage));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapBootstrapResult result = TapLoader.BootstrapBasicProgramAndMountRemaining(machine, tapePath);

                Assert.Equal(2, result.ConsumedBlockCount);
                Assert.Equal((byte)5, machine.PeekMemory(23624));
                Assert.False(machine.HasMountedTape && machine.MountedTape!.HasRemainingBlocks);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BootstrapBasicProgramAndMountRemaining_Continues_After_Immediate_SideEffect_Loaded_Program()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "mounted-sidefx.tap");

            try
            {
                byte[] firstStage = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(239),
                        Colon(),
                        Token(244), Ascii("32768"), NumberMarker(32768), Comma(), Ascii("1"), NumberMarker(1),
                        Colon(),
                        Token(244), Ascii("32769"), NumberMarker(32769), Comma(), Ascii("2"), NumberMarker(2)));
                byte[] secondStage = BuildBasicProgram(
                    BuildBasicLine(0,
                        Token(244), Ascii("23624"), NumberMarker(23624), Comma(), Ascii("5"), NumberMarker(5)));

                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "STAGE1", dataLength: (ushort)firstStage.Length, parameter1: 10, parameter2: (ushort)firstStage.Length),
                    BuildDataBlock(firstStage),
                    BuildHeaderBlock(type: 0, fileName: "STAGE2", dataLength: (ushort)secondStage.Length, parameter1: 0, parameter2: (ushort)secondStage.Length),
                    BuildDataBlock(secondStage));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapBootstrapResult result = TapLoader.BootstrapBasicProgramAndMountRemaining(machine, tapePath);

                Assert.Equal(2, result.ConsumedBlockCount);
                Assert.Equal((byte)5, machine.PeekMemory(23624));
                Assert.Equal((byte)1, machine.PeekMemory(32768));
                Assert.Equal((byte)2, machine.PeekMemory(32769));
                Assert.False(machine.HasMountedTape && machine.MountedTape!.HasRemainingBlocks);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void BasicBootstrapExecutor_ApplyClear_Relocates_Low_Machine_Stack()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                Type executorType = typeof(BasicBootstrapExecutor);
                ConstructorInfo constructor = executorType.GetConstructor(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null,
                    new[] { typeof(SpectrumMachine), typeof(ushort), typeof(ushort), typeof(bool) },
                    modifiers: null)!;
                MethodInfo applyClear = executorType.GetMethod("ApplyClear", BindingFlags.Instance | BindingFlags.NonPublic)!;

                initializeMachine.Invoke(null, new object[] { machine, false });
                machine.Cpu.Regs.SP = 0x5CFE;
                object executor = constructor.Invoke(new object[] { machine, (ushort)23755, (ushort)0, false });

                applyClear.Invoke(executor, new object[] { 65535 });

                Assert.Equal((ushort)0xFF58, machine.Cpu.Regs.SP);
                Assert.Equal((ushort)0xFFFE, ReadWord(machine, 23730));
                Assert.Equal((ushort)0xFFFF, ReadWord(machine, 23649));
                Assert.Equal((ushort)0xFFFF, ReadWord(machine, 23651));
                Assert.Equal((ushort)0xFFFF, ReadWord(machine, 23653));

                // BASIC loaders conventionally use CLEAR -1 to retain all RAM.
                applyClear.Invoke(executor, new object[] { -1 });

                Assert.Equal((ushort)0xFFFE, ReadWord(machine, 23730));
                Assert.Equal((ushort)0xFFFF, ReadWord(machine, 23649));
                Assert.Equal((ushort)0xFFFF, ReadWord(machine, 23651));
                Assert.Equal((ushort)0xFFFF, ReadWord(machine, 23653));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void TryExecuteImmediateSideEffectProgram_Preserves_Live_XPtr_For_Protected_Handoff()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                byte[] program = BuildBasicProgram(
                    BuildBasicLine(0,
                        Token(244), Ascii("40000"), NumberMarker(40000), Comma(),
                        Token(190), Ascii("23647"), NumberMarker(23647),
                        Colon(),
                        Token(244), Ascii("40001"), NumberMarker(40001), Comma(),
                        Token(190), Ascii("23648"), NumberMarker(23648)));

                var machine = new SpectrumMachine(tempFolder);
                MethodInfo initializeMachine = typeof(TapLoader).GetMethod("InitializeMachineForFakeTapeLoad", BindingFlags.NonPublic | BindingFlags.Static)!;
                MethodInfo loadBasicProgram = typeof(TapLoader)
                    .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .Single(method =>
                    {
                        if (method.Name != "LoadBasicProgram")
                            return false;
                        ParameterInfo[] parameters = method.GetParameters();
                        return parameters.Length == 3 &&
                               parameters[0].ParameterType == typeof(SpectrumMachine) &&
                               parameters[2].ParameterType == typeof(byte[]);
                    });
                MethodInfo parseHeaderInfo = typeof(TapLoader).GetMethod("ParseHeaderInfo", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
                Type executorType = typeof(BasicBootstrapExecutor);
                ConstructorInfo constructor = executorType.GetConstructor(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null,
                    new[] { typeof(SpectrumMachine), typeof(ushort), typeof(ushort), typeof(bool) },
                    modifiers: null)!;
                MethodInfo executeImmediate = executorType.GetMethod(
                    "TryExecuteImmediateSideEffectProgram",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;

                initializeMachine.Invoke(null, new object[] { machine, false });
                TapeBlock headerBlock = TapeBlock.CreateData(BuildHeaderBlock(
                    type: 0,
                    fileName: "XPTRCHK",
                    dataLength: (ushort)program.Length,
                    parameter1: 0,
                    parameter2: (ushort)program.Length), 2168, 8063, 667, 735, 855, 1710, 8, 1000);
                object header = parseHeaderInfo.Invoke(null, new object[] { headerBlock })!;
                loadBasicProgram.Invoke(null, new object[] { machine, header, program });
                machine.PokeMemory(23647, 0x34);
                machine.PokeMemory(23648, 0x12);

                object executor = constructor.Invoke(new object[] { machine, (ushort)23755, (ushort)program.Length, false });
                bool executed = (bool)executeImmediate.Invoke(
                    executor,
                    new object[] { (ushort)program.Length, (ushort)program.Length, (ushort)0, true })!;

                Assert.True(executed);
                Assert.Equal((byte)0x34, machine.PeekMemory(40000));
                Assert.Equal((byte)0x12, machine.PeekMemory(40001));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadAllStandardBlocksAndAutoStart_Executes_MultiLoad_Basic_Without_Mounted_Tape()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "fullload.tap");

            try
            {
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(235), Ascii("i"), Equals(), Ascii("1"), NumberMarker(1), Ascii(" "), Token(204), Ascii("2"), NumberMarker(2),
                        Colon(),
                        Token(239), QuoteQuote(), Ascii(" "), Token(175),
                        Colon(),
                        Token(243), Ascii("i"),
                        Colon(),
                        Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)));

                byte[] codeOne = new byte[] { 0xAA };
                byte[] codeTwo = new byte[] { 0x00, 0x01, 0x02 };

                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "FULL", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 3, fileName: "ONE", dataLength: (ushort)codeOne.Length, parameter1: 0x9000, parameter2: 0),
                    BuildDataBlock(codeOne),
                    BuildHeaderBlock(type: 3, fileName: "TWO", dataLength: (ushort)codeTwo.Length, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(codeTwo));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapBootstrapResult result = TapLoader.LoadAllStandardBlocksAndAutoStart(machine, tapePath);

                Assert.Equal(6, result.ConsumedBlockCount);
                Assert.Equal("FULL", result.AutoStartFileName);
                Assert.Equal((ushort)0x8000, machine.Cpu.Regs.PC);
                Assert.False(machine.HasMountedTape);
                Assert.Equal((byte)0xAA, machine.PeekMemory(0x9000));
                Assert.Equal((byte)0x00, machine.PeekMemory(0x8000));
                Assert.Equal((byte)0x01, machine.PeekMemory(0x8001));
                Assert.Equal((byte)0x02, machine.PeekMemory(0x8002));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void LetUsrRunsBeforeTheRecordedStopAndReturnsItsValueToBasic(SpectrumMachineModel model)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] loader = BuildBasicProgram(
                BuildBasicLine(10, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(20, Token(241), Ascii("n="), Token(192), Ascii("32768"), NumberMarker(32768)),
                BuildBasicLine(30, Token(244), Ascii("36864"), NumberMarker(36864), Comma(), Ascii("n")));
            byte[] code = [0x01, 42, 0, 0xC9]; // LD BC,42; RET
            var blocks = new List<TapeBlock>(TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "START", (ushort)loader.Length, 10, (ushort)loader.Length),
                BuildDataBlock(loader),
                BuildHeaderBlock(3, "CODE", (ushort)code.Length, 0x8000, 0),
                BuildDataBlock(code),
                BuildDataBlock(new byte[] { 0x01 }))));
            blocks.Insert(blocks.Count - 1, TapeBlock.CreateStopTape());

            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadStrategy.RomBootstrapMounted, plan.Strategy);
            Assert.Equal(TapeLoadPlanReason.LetUsrRequiresRom, plan.ReasonCode);
            TapLoader.ExecutePlan(machine, "stage.tzx", blocks, plan);
            for (int frame = 0; frame < 2500 && machine.TapeTransportState != TapeTransportState.Stopped; frame++)
                machine.ExecuteFrame();

            Assert.Equal(TapeTransportState.Stopped, machine.TapeTransportState);
            Assert.Equal(42, machine.PeekMemory(0x9000));
        }

        [Theory]
        [InlineData(SpectrumMachineModel.Spectrum48K)]
        [InlineData(SpectrumMachineModel.Spectrum128K)]
        public void PrintUsrUsesRomExpressionAndReturnsToBasic(SpectrumMachineModel model)
        {
            var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
            machine.Reset(model);
            byte[] loader = BuildBasicProgram(
                BuildBasicLine(10, Token(239), QuoteQuote(), Token(175)),
                BuildBasicLine(20, Token(245), Token(192), Ascii("32768"), NumberMarker(32768)),
                BuildBasicLine(30, Token(244), Ascii("36864"), NumberMarker(36864), Comma(), Ascii("42"), NumberMarker(42)));
            byte[] code = [0x01, 42, 0, 0xC9]; // LD BC,42; RET.
            IReadOnlyList<TapeBlock> blocks = TapLoader.ParseBlocks(BuildTap(
                BuildHeaderBlock(0, "LOADER", (ushort)loader.Length, 10, (ushort)loader.Length),
                BuildDataBlock(loader),
                BuildHeaderBlock(3, "CODE", (ushort)code.Length, 0x8000, 0),
                BuildDataBlock(code)));
            TapeLoadPlan plan = TapeLoadPlanner.Create(machine, blocks);
            Assert.Equal(TapeLoadPlanReason.PrintUsrRequiresRom, plan.ReasonCode);
            Assert.Equal(0, TapLoader.ExecutePlan(machine, "expression-loader.tap", blocks, plan).ConsumedBlockCount);
            for (int frame = 0; frame < 2500 && machine.PeekMemory(0x9000) != 42; frame++)
                machine.ExecuteFrame();

            Assert.Equal((byte)42, machine.PeekMemory(0x9000));
            byte[] printedLiteral = BuildBasicLine(10, Token(245), Ascii("\"USR\""));
            Assert.False(BasicBootstrapExecutor.HasUsrInStatement(printedLiteral, (ushort)printedLiteral.Length, 10, "?"));
        }

        [Fact]
        public void LoadAllStandardBlocksAndAutoStart_Enters_PrintUsr_After_Satisfied_Code_Load()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "print-usr.tap");

            try
            {
                const ushort entryPoint = 25000;
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10, Token(239), QuoteQuote(), Ascii(" "), Token(175)),
                    BuildBasicLine(20,
                        Token(245), Ascii(" "), Token(192), Ascii("25000"), NumberMarker(entryPoint)));
                byte[] code = new byte[] { 0xF3, 0xC9 };

                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "PRINTUSR", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: (ushort)code.Length, parameter1: entryPoint, parameter2: 0),
                    BuildDataBlock(code));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapBootstrapResult result = TapLoader.LoadAllStandardBlocksAndAutoStart(machine, tapePath);

                Assert.Equal(4, result.ConsumedBlockCount);
                Assert.Equal("PRINTUSR", result.AutoStartFileName);
                Assert.Equal(entryPoint, machine.Cpu.Regs.PC);
                Assert.False(machine.HasMountedTape);
                Assert.Equal((byte)0xF3, machine.PeekMemory(entryPoint));
                Assert.Equal((byte)0xC9, machine.PeekMemory((ushort)(entryPoint + 1)));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadAllStandardBlocksAndAutoStart_Loads_Custom_Header_Data_To_Parameter1_Address_And_Mounts_Custom_Remainder()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "custom-full.tap");

            try
            {
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10, Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)));
                byte[] customData = new byte[] { 0xC3, 0x34, 0x12, 0x99 };

                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "FULL", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 42, fileName: "FAST", dataLength: (ushort)customData.Length, parameter1: 0x9000, parameter2: 0),
                    BuildDataBlock(customData));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapBootstrapResult result = TapLoader.LoadAllStandardBlocksAndAutoStart(machine, tapePath);

                Assert.Equal(4, result.ConsumedBlockCount);
                Assert.True(machine.HasMountedTape);
                Assert.Equal("custom-full.tap", machine.MountedTapeName);
                Assert.Equal((byte)0xC3, machine.PeekMemory(0x9000));
                Assert.Equal((byte)0x34, machine.PeekMemory(0x9001));
                Assert.Equal((byte)0x12, machine.PeekMemory(0x9002));
                Assert.Equal((byte)0x99, machine.PeekMemory(0x9003));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadAllStandardBlocksAndAutoStart_Does_Not_Treat_Unchanged_Wait_Loop_As_A_Handoff()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "unchanged-wait-loop.tap");

            try
            {
                const ushort entryPoint = 0xFC00;
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(249), Ascii(" "), Token(192), Ascii("64512"), NumberMarker(entryPoint)));
                byte[] codeLoader = { 0x10, 0xFE, 0xC9 };
                byte[] customData = { 0xAA };
                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "LOADER", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: (ushort)codeLoader.Length, parameter1: entryPoint, parameter2: 0),
                    BuildDataBlock(codeLoader),
                    BuildHeaderBlock(type: 42, fileName: "CUSTOM", dataLength: (ushort)customData.Length, parameter1: 0x9000, parameter2: 0),
                    BuildDataBlock(customData));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapBootstrapResult result = TapLoader.LoadAllStandardBlocksAndAutoStart(machine, tapePath);

                Assert.Equal(6, result.ConsumedBlockCount);
                Assert.Equal(entryPoint, machine.Cpu.Regs.PC);
                Assert.True(machine.HasMountedTape);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadAllStandardBlocksAndAutoStart_Resumes_At_Unique_BasicPatched_Loader_Wait_Loop()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "custom-resume.tap");

            try
            {
                byte[] basicLoader = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(239), QuoteQuote(), Ascii(" "), Token(175),
                        Colon(),
                        Token(244), Ascii("64659"), NumberMarker(64659), Comma(), Ascii("0"), NumberMarker(0),
                        Colon(),
                        Token(244), Ascii("65105"), NumberMarker(65105), Comma(), Ascii("195"), NumberMarker(195),
                        Colon(),
                        Token(244), Ascii("65106"), NumberMarker(65106), Comma(), Ascii("153"), NumberMarker(153),
                        Colon(),
                        Token(244), Ascii("65107"), NumberMarker(65107), Comma(), Ascii("252"), NumberMarker(252),
                        Colon(),
                        Token(235), Ascii("f"), Equals(), Ascii("64662"), NumberMarker(64662), Ascii(" "), Token(204), Ascii("64689"), NumberMarker(64689),
                        Colon(),
                        Token(227), Ascii("a"),
                        Colon(),
                        Token(244), Ascii("f"), Comma(), Ascii("a"),
                        Colon(),
                        Token(243), Ascii("f"),
                        Colon(),
                        Token(249), Ascii(" "), Token(192), Ascii("65082"), NumberMarker(65082)),
                    BuildBasicLine(20,
                        Token(228),
                        Ascii("195"), NumberMarker(195), Comma(),
                        Ascii("98"), NumberMarker(98), Comma(),
                        Ascii("5"), NumberMarker(5), Comma(),
                        Ascii("243"), NumberMarker(243), Comma(),
                        Ascii("205"), NumberMarker(205), Comma(),
                        Ascii("142"), NumberMarker(142), Comma(),
                        Ascii("2"), NumberMarker(2), Comma(),
                        Ascii("28"), NumberMarker(28), Comma(),
                        Ascii("40"), NumberMarker(40), Comma(),
                        Ascii("250"), NumberMarker(250), Comma(),
                        Ascii("62"), NumberMarker(62), Comma(),
                        Ascii("33"), NumberMarker(33), Comma(),
                        Ascii("50"), NumberMarker(50), Comma(),
                        Ascii("81"), NumberMarker(81), Comma(),
                        Ascii("254"), NumberMarker(254), Comma(),
                        Ascii("62"), NumberMarker(62), Comma(),
                        Ascii("95"), NumberMarker(95), Comma(),
                        Ascii("50"), NumberMarker(50), Comma(),
                        Ascii("82"), NumberMarker(82), Comma(),
                        Ascii("254"), NumberMarker(254), Comma(),
                        Ascii("62"), NumberMarker(62), Comma(),
                        Ascii("254"), NumberMarker(254), Comma(),
                        Ascii("50"), NumberMarker(50), Comma(),
                        Ascii("83"), NumberMarker(83), Comma(),
                        Ascii("254"), NumberMarker(254), Comma(),
                        Ascii("195"), NumberMarker(195), Comma(),
                        Ascii("81"), NumberMarker(81), Comma(),
                        Ascii("254"), NumberMarker(254)));

                byte[] codeLoader = new byte[768];
                codeLoader[0xA8] = 0x10;
                codeLoader[0xA9] = 0xFE;
                codeLoader[0x182] = 0x10;
                codeLoader[0x183] = 0xFE;

                byte[] customData = new byte[] { 0xAA, 0xBB, 0xCC, 0xDD };
                byte[] tap = BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "EXOLON", dataLength: (ushort)basicLoader.Length, parameter1: 10, parameter2: (ushort)basicLoader.Length),
                    BuildDataBlock(basicLoader),
                    BuildHeaderBlock(type: 3, fileName: "EXOLON", dataLength: (ushort)codeLoader.Length, parameter1: 0xFC00, parameter2: 0),
                    BuildDataBlock(codeLoader),
                    BuildHeaderBlock(type: 42, fileName: "FAST", dataLength: (ushort)customData.Length, parameter1: 0x9000, parameter2: 0),
                    BuildDataBlock(customData));

                File.WriteAllBytes(tapePath, tap);

                var machine = new SpectrumMachine(tempFolder);
                TapBootstrapResult result = TapLoader.LoadAllStandardBlocksAndAutoStart(machine, tapePath);

                Assert.Equal(6, result.ConsumedBlockCount);
                Assert.Equal((ushort)0xFCA8, machine.Cpu.Regs.PC);
                Assert.NotEqual((byte)0x10, machine.PeekMemory(0xFCA8));
                Assert.True(machine.HasMountedTape);
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void MountedTape_LiveLoadableHeaderAndDataPlayback_AdvancesLogicalPosition_WithoutRomTrap()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                var machine = new SpectrumMachine(tempFolder);
                TapeBlock headerBlock = TapeBlock.CreateData(
                    BuildHeaderBlock(type: 42, fileName: "FAST", dataLength: 4, parameter1: 0x9000, parameter2: 0),
                    2168, 64, 667, 735, 855, 1710, 8, 10);
                TapeBlock dataBlock = TapeBlock.CreateData(
                    BuildDataBlock(new byte[] { 0xAA, 0xBB, 0xCC, 0xDD }),
                    2168, 32, 667, 735, 855, 1710, 8, 0);
                var tape = new MountedTape("live-loadable-custom", new[] { headerBlock, dataBlock }, initialBlockIndex: 0, skipCustomHeaderForEarPlayback: false);
                machine.MountTape(tape);

                for (int i = 0; i < 256 && GetPrivateField(tape, "earPlaybackState").ToString() != "Idle"; i++)
                {
                    machine.Cpu.AddTStates(5000);
                    _ = machine.DebugReadPort(0x00FE);
                }

                Assert.Equal(2, (int)GetPrivateField(tape, "nextBlockIndex"));
                Assert.Equal("Idle", GetPrivateField(tape, "state").ToString());
                Assert.Equal("Idle", GetPrivateField(tape, "earPlaybackState").ToString());
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void MountedTape_LiveLoadableDataPlayback_AdvancesLogicalPosition_WithoutRomTrap()
        {
            string tempFolder = CreateTempRoms();

            try
            {
                var machine = new SpectrumMachine(tempFolder);
                TapeBlock dataBlock = TapeBlock.CreateData(
                    BuildDataBlock(new byte[] { 0x11, 0x22, 0x33, 0x44 }),
                    2168, 32, 667, 735, 855, 1710, 8, 0);
                var tape = new MountedTape("live-loadable-data", new[] { dataBlock }, initialBlockIndex: 0, skipCustomHeaderForEarPlayback: false);
                machine.MountTape(tape);

                for (int i = 0; i < 256 && GetPrivateField(tape, "earPlaybackState").ToString() != "Idle"; i++)
                {
                    machine.Cpu.AddTStates(5000);
                    _ = machine.DebugReadPort(0x00FE);
                }

                Assert.Equal(1, (int)GetPrivateField(tape, "nextBlockIndex"));
                Assert.Equal("Idle", GetPrivateField(tape, "state").ToString());
                Assert.Equal("Idle", GetPrivateField(tape, "earPlaybackState").ToString());
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadWithPolicy_PreloadedAutorunWithoutLoad_EntersRealRomBasicInterpreter()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "rom-autorun.tap");

            try
            {
                byte[] rom = new byte[16384];
                byte[] bootstrap =
                {
                    0x31, 0x58, 0xFF,
                    0x21, 0x50, 0xFF,
                    0x22, 0x3D, 0x5C,
                    0xC3, 0xE7, 0x15
                };
                Buffer.BlockCopy(bootstrap, 0, rom, 0, bootstrap.Length);
                File.WriteAllBytes(Path.Combine(tempFolder, "128-1.rom"), rom);

                byte[] program = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)));
                File.WriteAllBytes(tapePath, BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "ROMRUN", dataLength: (ushort)program.Length, parameter1: 10, parameter2: (ushort)program.Length),
                    BuildDataBlock(program),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 1, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xC9 })));

                var machine = new SpectrumMachine(tempFolder, SpectrumRomProfile.SyntheticTest);
                TapeExecutionResult result = TapLoader.LoadWithPolicy(machine, tapePath);

                Assert.Equal(TapeLoadStrategy.FullFakeLoad, result.Strategy);
                Assert.Equal((ushort)0x1B9E, machine.Cpu.Regs.PC);
                Assert.Equal((ushort)10, ReadWord(machine, 23618));
                Assert.Equal((byte)0xC9, machine.PeekMemory(0x8000));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

        [Fact]
        public void LoadWithPolicy_PreloadedAutorunWithLoad_KeepsBootstrapLoadSkipping()
        {
            string tempFolder = CreateTempRoms();
            string tapePath = Path.Combine(tempFolder, "bootstrap-autorun.tap");

            try
            {
                byte[] program = BuildBasicProgram(
                    BuildBasicLine(10,
                        Token(239), QuoteQuote(), Ascii(" "), Token(175),
                        Colon(),
                        Token(249), Ascii(" "), Token(192), Ascii("32768"), NumberMarker(32768)));
                File.WriteAllBytes(tapePath, BuildTap(
                    BuildHeaderBlock(type: 0, fileName: "BOOTRUN", dataLength: (ushort)program.Length, parameter1: 10, parameter2: (ushort)program.Length),
                    BuildDataBlock(program),
                    BuildHeaderBlock(type: 3, fileName: "CODE", dataLength: 1, parameter1: 0x8000, parameter2: 0),
                    BuildDataBlock(new byte[] { 0xC9 })));

                var machine = new SpectrumMachine(tempFolder);
                TapeExecutionResult result = TapLoader.LoadWithPolicy(machine, tapePath);

                Assert.Equal(TapeLoadStrategy.FullFakeLoad, result.Strategy);
                Assert.Equal((ushort)0x8000, machine.Cpu.Regs.PC);
                Assert.Equal((byte)0xC9, machine.PeekMemory(0x8000));
            }
            finally
            {
                Directory.Delete(tempFolder, true);
            }
        }

    }
}
