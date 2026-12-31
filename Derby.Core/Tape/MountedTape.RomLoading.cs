using System;
using System.IO;
using System.Text;
using Derby.Z80;
namespace Derby.Tape
{
    public sealed partial class MountedTape
    {
        public bool TryHandleRomLoadTrap(SpectrumMachine machine, Z80Cpu cpu)
        {
            if (machine == null)
                throw new ArgumentNullException(nameof(machine));
            if (cpu == null)
                throw new ArgumentNullException(nameof(cpu));
            // A fast trap must not deliver a complete record when playback starts inside it.
            if (playbackPaused || scrubbedSignalBlock == earPlaybackBlockIndex ||
                !allowRomLoadTraps || !machine.SupportsRomTapeAcceleration)
                return false;

            bool isSyncLoopTrap = cpu.Regs.PC == machine.RomProfile.LoadBytesSyncLoopAddress;
            if (cpu.Regs.PC != machine.RomProfile.LoadBytesTrapAddress && !isSyncLoopTrap)
                return false;

            bool success = false;
            ushort? romDrivenBasicAutoStartLine = null;
            byte expectedFlag = cpu.Regs.A;
            bool isLoad = (cpu.Regs.F & FlagCarry) != 0;

            ushort expectedLength = cpu.Regs.DE;
            ushort destination = cpu.Regs.IX;
            ushort callerReturnAddress = PeekWord(machine, cpu.Regs.SP);
            ushort trapReturnAddress = GetRomTrapReturnAddress(
                machine,
                cpu,
                isSyncLoopTrap,
                hasUnstructuredStandardRomLoadContext: false);

            if (HasRemainingBlocks)
            {
                while (nextBlockIndex < blocks.Count && blocks[nextBlockIndex].Kind == TapeBlockKind.Metadata)
                {
                    AdvanceBlockState(blocks[nextBlockIndex]);
                }

                int playbackTrapBlockIndex = GetActiveRomTrapPlaybackBlockIndex();
                ResolveExpectedRomFlag(
                    cpu,
                    playbackTrapBlockIndex,
                    ref expectedFlag,
                    ref isLoad);
                machine.Trace?.Invoke(
                    $"[RomTrap] request pc=0x{cpu.Regs.PC:X4} next={nextBlockIndex} active={playbackTrapBlockIndex} " +
                    $"AF=0x{cpu.Regs.AF:X4} A'F'=0x{cpu.Regs.A_:X2}{cpu.Regs.F_:X2} selected=0x{expectedFlag:X2} " +
                    $"DE={expectedLength} IX=0x{destination:X4} load={(isLoad ? 1 : 0)} " +
                    $"return=0x{callerReturnAddress:X4}/0x{PeekWord(machine, (ushort)(cpu.Regs.SP + 2)):X4}");
                bool reclaimActivePlaybackBlock =
                    playbackTrapBlockIndex >= 0 &&
                    playbackTrapBlockIndex < nextBlockIndex &&
                    (RomBlockMatchesRequest(
                         blocks[playbackTrapBlockIndex],
                         expectedFlag,
                         expectedLength) ||
                     RomBlockMatchesLength(blocks[playbackTrapBlockIndex], expectedLength));
                bool usingPlaybackTrapBlock =
                    playbackTrapBlockIndex > nextBlockIndex || reclaimActivePlaybackBlock;
                if (usingPlaybackTrapBlock)
                {
                    if (reclaimActivePlaybackBlock)
                    {
                        nextBlockIndex = playbackTrapBlockIndex;
                        state = TapeState.ExpectData;
                    }
                    else
                    {
                        while (nextBlockIndex < playbackTrapBlockIndex)
                            AdvanceBlockState(blocks[nextBlockIndex]);
                        state = TapeState.Idle;
                    }

                    expectedDataLength = null;
                    pendingHeaderName = null;
                    pendingHeaderInfo = null;
                }

                if (!HasRemainingBlocks)
                {
                    if (TryHandleRomByteStreamTrap(machine, cpu, isSyncLoopTrap))
                        return true;

                    CompleteTrap(machine, cpu, success: false, returnAddress: trapReturnAddress);
                    return true;
                }

                if (!CanUseRomLoadTrap(blocks[nextBlockIndex]))
                {
                    if (TryHandleRomByteStreamTrap(machine, cpu, isSyncLoopTrap))
                        return true;

                    return false;
                }

                int consumedBlockIndex = nextBlockIndex;
                TapeBlock block = blocks[consumedBlockIndex];

                if (IsRomTrapByteStreamBlock(block))
                {
                    if (TryHandleRomByteStreamTrap(machine, cpu, isSyncLoopTrap))
                        return true;

                    return false;
                }

                if (state == TapeState.ExpectHeader && IsHeaderBlock(block))
                {
                    TapHeaderInfo header = TapLoader.ParseHeaderInfo(block);
                    if (!TapLoader.IsSupportedRomHeaderType(header.Type))
                        return false;
                }

                if (state == TapeState.ExpectHeader && !IsHeaderBlock(block))
                {
                    throw new InvalidOperationException(
                        $"Tape sequencing error: expected a header block, found flag 0x{block.Flag:X2}.");
                }

                bool hasStructuredDataContext =
                    state == TapeState.ExpectData &&
                    (expectedDataLength.HasValue || pendingHeaderInfo != null);

                if (hasStructuredDataContext)
                {
                    EnsureDataBlock(block);

                    if (expectedDataLength.HasValue && block.Payload!.Length != expectedDataLength.Value)
                    {
                        // A short or oversized record can still write bytes before the ROM
                        // returns an error. Leave the record in place and let EAR playback run.
                        return false;
                    }

                    // Protected chained BASIC programs depend on ROM-maintained
                    // interpreter cursors that cannot be reconstructed safely by
                    // the byte-copy trap. Leave those blocks on the exact EAR path.
                    if (pendingHeaderInfo?.Type == 0 &&
                        TapLoader.RequiresExactRomBasicLoad(pendingHeaderInfo, block.Payload!))
                    {
                        return false;
                    }
                }

                bool hasStructuredRomLoadContext =
                    state == TapeState.ExpectHeader ||
                    hasStructuredDataContext ||
                    IsHeaderBlock(block);
                bool hasUnstructuredStandardRomLoadContext =
                    state == TapeState.ExpectData &&
                    !hasStructuredDataContext &&
                    block.IsLoadableRomBlock &&
                    !IsHeaderBlock(block);
                trapReturnAddress = GetRomTrapReturnAddress(
                    machine,
                    cpu,
                    isSyncLoopTrap,
                    hasUnstructuredStandardRomLoadContext);

                bool lengthMatches = block.Payload!.Length == expectedLength;
                bool flagMatches = block.Flag == expectedFlag;
                // Length mismatches can still write bytes before failure. A raw
                // workspace replacement also needs the ROM's live load state.
                bool overwritesRomWorkspace = destination <= SpectrumRomWorkspace.ErrorStackPointerAddress &&
                    destination + block.Payload.Length > SpectrumRomWorkspace.ProgAddress + 1;
                if (hasUnstructuredStandardRomLoadContext && flagMatches &&
                    (!lengthMatches || (isLoad && overwritesRomWorkspace)))
                    return false;

                bool canUseEarlySyncTrap =
                    isSyncLoopTrap &&
                    lengthMatches &&
                    (hasStructuredRomLoadContext || hasUnstructuredStandardRomLoadContext);
                if (!hasStructuredRomLoadContext && !hasUnstructuredStandardRomLoadContext)
                {
                    return false;
                }

                TapHeaderInfo? loadedBasicHeader = null;
                if ((flagMatches && lengthMatches) || canUseEarlySyncTrap)
                {
                    success = true;

                    if (isLoad || canUseEarlySyncTrap)
                    {
                        if (pendingHeaderInfo != null && pendingHeaderInfo.Type == 0)
                        {
                            machine.Trace?.Invoke(
                                $"[RomTrap] BASIC stage load file={pendingHeaderInfo.FileName} auto={pendingHeaderInfo.AutoStartLine} len={pendingHeaderInfo.ProgramLength} caller=0x{callerReturnAddress:X4} preserve={(ShouldApplyStructuredBasicProgramLoadSideEffects(callerReturnAddress) ? 1 : 0)}");
                        }

                        if (state == TapeState.ExpectData &&
                            pendingHeaderInfo != null &&
                            pendingHeaderInfo.Type == 0 &&
                            ShouldApplyStructuredBasicProgramLoadSideEffects(callerReturnAddress))
                        {
                            loadedBasicHeader = pendingHeaderInfo;
                            RelocateActiveStackIfLoadWouldOverlap(
                                machine, cpu, 23755, (ushort)block.Payload!.Length, machineCodeCaller: false);
                            TapLoader.LoadBasicProgram(machine, pendingHeaderInfo, block.Payload!, preserveInterpreterWorkspace: true);
                            if (TapLoader.ShouldReloadStructuredMountedBasicProgramWithoutPreservingInterpreterWorkspace(
                                machine,
                                pendingHeaderInfo.ProgramLength,
                                pendingHeaderInfo.AutoStartLine))
                            {
                                TapLoader.LoadBasicProgram(machine, pendingHeaderInfo, block.Payload!, preserveInterpreterWorkspace: false);
                            }

                            // An autorun can issue another LOAD immediately. Its header follows
                            // this BASIC record, not the data still being serviced by the trap.
                            FinishRecord();
                            ushort trapPc = cpu.Regs.PC;
                            bool executedLoadedProgram = TapLoader.TryExecuteLoadedMountedBasicProgram(
                                machine,
                                loadedBasicHeader.ProgramLength,
                                (ushort)block.Payload!.Length,
                                loadedBasicHeader.AutoStartLine);
                            // USR installs its own return stack. Do not pop it as a ROM tape return.
                            if (executedLoadedProgram && cpu.Regs.PC != trapPc)
                                return true;
                            if (!executedLoadedProgram &&
                                !machine.HasPendingMountedLoadUsrContinuation &&
                                loadedBasicHeader.AutoStartLine < 32768 &&
                                TapLoader.CanStartRomDrivenMountedBasicAutoStart(machine))
                            {
                                TapLoader.LoadBasicProgram(
                                    machine,
                                    loadedBasicHeader,
                                    block.Payload!,
                                    preserveInterpreterWorkspace: false);
                                romDrivenBasicAutoStartLine = loadedBasicHeader.AutoStartLine;
                            }

                            machine.Trace?.Invoke(
                                $"[RomTrap] BASIC side-effects applied file={loadedBasicHeader.FileName} pending={(machine.HasPendingMountedLoadUsrContinuation ? 1 : 0)} pc=0x{machine.Cpu.Regs.PC:X4}");
                        }
                        else
                        {
                            // Inside LD-BYTES the ROM has pushed its cleanup address above the caller.
                            ushort loadCaller = callerReturnAddress == machine.RomProfile.TapeReturnAddress
                                ? PeekWord(machine, (ushort)(cpu.Regs.SP + 2))
                                : callerReturnAddress;
                            RelocateActiveStackIfLoadWouldOverlap(
                                machine, cpu, destination, (ushort)block.Payload.Length, loadCaller >= 0x4000);
                            for (int i = 0; i < block.Payload.Length; i++)
                                machine.PokeMemory((ushort)(destination + i), block.Payload[i]);
                        }

                        if (machine.HasPendingMountedLoadUsrContinuation)
                        {
                            machine.RefreshPendingMountedLoadInterpreterContext(forceVariableAreaRefresh: true);
                        }
                    }
                    else
                    {
                        for (int i = 0; i < block.Payload.Length; i++)
                        {
                            if (machine.PeekMemory((ushort)(destination + i)) != block.Payload[i])
                            {
                                success = false;
                                break;
                            }
                        }
                    }
                }

                if (loadedBasicHeader == null)
                    FinishRecord();

                void FinishRecord()
                {
                    AdvanceBlockState(block);
                    if (completedRomLoadableBlockIndex == consumedBlockIndex)
                        completedRomLoadableBlockIndex = -1;
                    SyncEarPlaybackToNextBlock(block.PauseAfterBlockMs);
                }

                if (romDrivenBasicAutoStartLine.HasValue)
                {
                    TapLoader.StartRomDrivenMountedBasicAutoStart(
                        machine,
                        romDrivenBasicAutoStartLine.Value);
                    return true;
                }

                if (loadedBasicHeader != null)
                {
                    ushort loadedProgramLength = block.Payload != null
                        ? (ushort)Math.Min(loadedBasicHeader.ProgramLength, block.Payload.Length)
                        : (ushort)0;
                    bool requiresRomDrivenMountedProgram =
                        TapLoader.RequiresRomDrivenStructuredMountedProgram(machine, loadedBasicHeader, loadedProgramLength);
                    trapReturnAddress = (machine.HasPendingMountedLoadUsrContinuation || requiresRomDrivenMountedProgram)
                        ? GetRomTrapReturnAddress(
                            machine,
                            cpu,
                            isSyncLoopTrap,
                            hasUnstructuredStandardRomLoadContext)
                        : callerReturnAddress;
                    machine.Trace?.Invoke(
                        $"[RomTrap] BASIC side-effects return file={(pendingHeaderInfo?.FileName ?? "?")} pending={(machine.HasPendingMountedLoadUsrContinuation ? 1 : 0)} requiresRomDriven={(requiresRomDrivenMountedProgram ? 1 : 0)} return=0x{trapReturnAddress:X4}");
                }
            }

            CompleteTrap(
                machine,
                cpu,
                success,
                returnAddress: trapReturnAddress);
            return true;
        }

        private static void RelocateActiveStackIfLoadWouldOverlap(
            SpectrumMachine machine,
            Z80Cpu cpu,
            ushort loadAddress,
            ushort loadLength,
            bool machineCodeCaller)
        {
            if (loadLength == 0)
                return;

            ushort stackStart = cpu.Regs.SP;
            // BASIC owns its workspace up to RAMTOP. Machine code can repurpose
            // that space; preserve the return word and any ROM cleanup word.
            int stackWindowSize = machineCodeCaller
                ? (PeekWord(machine, stackStart) == machine.RomProfile.TapeReturnAddress ? 4 : 2)
                : GetActiveStackWindowSize(machine, stackStart);
            uint loadStart = loadAddress;
            uint loadEndExclusive = (uint)loadAddress + loadLength;
            uint stackEndExclusive = (uint)stackStart + (uint)stackWindowSize;
            if (stackEndExclusive <= loadStart || stackStart >= loadEndExclusive)
                return;

            ushort relocatedStackStart = FindSafeStackRelocationAddress(loadAddress, loadLength, stackWindowSize);
            if (relocatedStackStart == stackStart)
                return;

            var stackBytes = new byte[stackWindowSize];
            for (int i = 0; i < stackWindowSize; i++)
                stackBytes[i] = machine.PeekMemory((ushort)(stackStart + i));

            for (int i = 0; i < stackWindowSize; i++)
                machine.PokeMemory((ushort)(relocatedStackStart + i), stackBytes[i]);

            cpu.Regs.SP = relocatedStackStart;
        }

        private static int GetActiveStackWindowSize(SpectrumMachine machine, ushort stackStart)
        {
            ushort ramTop = PeekWord(machine, SpectrumRomWorkspace.RamTopAddress);
            if (ramTop >= stackStart && ramTop >= 0x4000)
                return (ramTop - stackStart) + 1;

            // The ROM may be loading before BASIC has initialized RAMTOP.
            return 0x100;
        }

        private static ushort FindSafeStackRelocationAddress(ushort loadAddress, ushort loadLength, int stackWindowSize)
        {
            uint loadStart = loadAddress;
            uint loadEndExclusive = (uint)loadAddress + loadLength;

            for (int candidateEndExclusive = 0x10000; candidateEndExclusive >= stackWindowSize; candidateEndExclusive -= 0x100)
            {
                ushort candidateStart = (ushort)(candidateEndExclusive - stackWindowSize);
                uint candidateEnd = (uint)candidateStart + (uint)stackWindowSize;
                if (candidateEnd <= loadStart || candidateStart >= loadEndExclusive)
                    return candidateStart;
            }

            return (ushort)(0x10000 - stackWindowSize);
        }

        private static ushort GetRomTrapReturnAddress(
            SpectrumMachine machine,
            Z80Cpu cpu,
            bool isSyncLoopTrap,
            bool hasUnstructuredStandardRomLoadContext)
        {
            if (isSyncLoopTrap)
                return PeekWord(machine, cpu.Regs.SP);

            if (machine.HasPendingMountedLoadUsrContinuation)
            {
                if (hasUnstructuredStandardRomLoadContext &&
                    machine.PendingMountedLoadUsrContinuationRequiresUsrReturnAddress)
                {
                    return machine.RomProfile.TapeReturnAddress;
                }

                return PeekWord(machine, cpu.Regs.SP);
            }

            if (hasUnstructuredStandardRomLoadContext)
                return PeekWord(machine, cpu.Regs.SP);

            return machine.RomProfile.TapeReturnAddress;
        }

        public BootstrapTapeLoadResult TryConsumeBootstrapLoad(
            SpectrumMachine machine,
            ushort? codeLoadAddress = null)
        {
            if (machine == null)
                throw new ArgumentNullException(nameof(machine));
            if (playbackPaused)
                return BootstrapTapeLoadResult.None;

            ulong consumedTStates = 0;
            while (nextBlockIndex < blocks.Count &&
                   !blocks[nextBlockIndex].IsLoadableRomBlock &&
                   blocks[nextBlockIndex].Kind != TapeBlockKind.StopTape)
            {
                consumedTStates += TapeBlockTiming.EstimateDuration(blocks[nextBlockIndex]);
                AdvanceBlockState(blocks[nextBlockIndex]);
            }

            if (nextBlockIndex >= blocks.Count)
                return BootstrapTapeLoadResult.None;

            TapHeaderInfo? header = null;
            if (IsHeaderBlock(blocks[nextBlockIndex]))
            {
                consumedTStates += TapeBlockTiming.EstimateDuration(blocks[nextBlockIndex]);
                header = TapLoader.ParseHeaderInfo(blocks[nextBlockIndex]);
                AdvanceBlockState(blocks[nextBlockIndex]);
                SyncEarPlaybackToNextBlock(blocks[nextBlockIndex - 1].PauseAfterBlockMs);

                while (nextBlockIndex < blocks.Count &&
                       !blocks[nextBlockIndex].IsLoadableRomBlock &&
                       blocks[nextBlockIndex].Kind != TapeBlockKind.StopTape)
                {
                    consumedTStates += TapeBlockTiming.EstimateDuration(blocks[nextBlockIndex]);
                    AdvanceBlockState(blocks[nextBlockIndex]);
                }
            }

            if (nextBlockIndex >= blocks.Count)
                return BootstrapTapeLoadResult.None;

            TapeBlock dataBlock = blocks[nextBlockIndex];
            if (dataBlock.Kind == TapeBlockKind.StopTape)
                return BootstrapTapeLoadResult.None;

            EnsureDataBlock(dataBlock);

            if (header != null)
            {
                switch (header.Type)
                {
                    case 0:
                        TapLoader.LoadBasicProgram(machine, header, dataBlock.Payload!, preserveInterpreterWorkspace: true);
                        if (TapLoader.ShouldReloadStructuredMountedBasicProgramWithoutPreservingInterpreterWorkspace(
                            machine,
                            header.ProgramLength,
                            header.AutoStartLine))
                        {
                            TapLoader.LoadBasicProgram(machine, header, dataBlock.Payload!, preserveInterpreterWorkspace: false);
                        }

                        break;

                    case 3:
                        TapLoader.LoadBytes(machine, codeLoadAddress ?? header.StartAddress, dataBlock.Payload!);
                        break;

                    case 1:
                    case 2:
                        throw new NotSupportedException("Array loads are not supported by the bootstrap tape executor.");

                    default:
                        break;
                }
            }

                consumedTStates += TapeBlockTiming.EstimateDurationBeforeTrailingPause(dataBlock);
                AdvanceBlockState(dataBlock);
                SyncEarPlaybackToNextBlock(dataBlock.PauseAfterBlockMs);
                TapLoader.AdvanceBootstrapTapeTime(machine, consumedTStates);
            bool loadedBasicProgram = header != null && header.Type == 0;
            return new BootstrapTapeLoadResult(
                success: true,
                loadedBasicProgram: loadedBasicProgram,
                loadedHeaderType: header?.Type ?? 0xFF,
                loadedProgramLength: loadedBasicProgram ? header!.ProgramLength : (ushort)0,
                loadedDataLength: loadedBasicProgram ? (ushort)dataBlock.Payload!.Length : (ushort)0,
                loadedAutoStartLine: loadedBasicProgram ? header!.AutoStartLine : (ushort)0xFFFF);
        }

        private void AdvanceBlockState(TapeBlock block)
        {
            nextBlockIndex++;

            if (nextBlockIndex >= blocks.Count)
            {
                state = TapeState.Idle;
                expectedDataLength = null;
                pendingHeaderName = null;
                pendingHeaderInfo = null;
                return;
            }

            if (IsHeaderBlock(block))
            {
                TapHeaderInfo header = TapLoader.ParseHeaderInfo(block);
                expectedDataLength = header.DataLength;
                pendingHeaderName = header.FileName;
                pendingHeaderInfo = header;
                state = TapeState.ExpectData;
                return;
            }

            expectedDataLength = null;
            pendingHeaderName = null;
            pendingHeaderInfo = null;
            int nextLoadableBlockIndex = FindNextLoadableBlockIndex(nextBlockIndex);
            state = nextLoadableBlockIndex >= blocks.Count
                ? TapeState.Idle
                : IsHeaderBlock(blocks[nextLoadableBlockIndex]) ? TapeState.ExpectHeader : TapeState.ExpectData;
        }

        private static void EnsureDataBlock(TapeBlock block)
        {
            if (block.Flag != DataFlag)
            {
                throw new InvalidOperationException(
                    $"Tape sequencing error: expected a data block, found flag 0x{block.Flag:X2}.");
            }
        }

        private static bool IsHeaderBlock(TapeBlock block) =>
            block.CanUseRomLoadTrap &&
            block.Flag == HeaderFlag &&
            block.Payload != null &&
            block.Payload.Length == HeaderPayloadLength;

        private static bool CanUseRomLoadTrap(TapeBlock block) =>
            block.Kind == TapeBlockKind.Data &&
            block.CanUseRomLoadTrap &&
            block.Payload != null;

        private static bool RomBlockMatchesRequest(
            TapeBlock block,
            byte expectedFlag,
            ushort expectedLength) =>
            CanUseRomLoadTrap(block) &&
            block.Flag == expectedFlag &&
            block.Payload!.Length == expectedLength;

        private static bool RomBlockMatchesLength(TapeBlock block, ushort expectedLength) =>
            CanUseRomLoadTrap(block) &&
            block.Payload!.Length == expectedLength;

        private void ResolveExpectedRomFlag(
            Z80Cpu cpu,
            int playbackTrapBlockIndex,
            ref byte expectedFlag,
            ref bool isLoad)
        {
            if (TryResolveExpectedRomFlagFromBlock(nextBlockIndex, cpu, ref expectedFlag, ref isLoad))
                return;

            if (playbackTrapBlockIndex != nextBlockIndex &&
                TryResolveExpectedRomFlagFromBlock(playbackTrapBlockIndex, cpu, ref expectedFlag, ref isLoad))
            {
                return;
            }

            if (expectedFlag != HeaderFlag &&
                expectedFlag != DataFlag &&
                (cpu.Regs.A_ == HeaderFlag || cpu.Regs.A_ == DataFlag))
            {
                expectedFlag = cpu.Regs.A_;
                isLoad = (cpu.Regs.F_ & FlagCarry) != 0;
            }
        }

        private bool TryResolveExpectedRomFlagFromBlock(
            int blockIndex,
            Z80Cpu cpu,
            ref byte expectedFlag,
            ref bool isLoad)
        {
            if (blockIndex < 0 ||
                blockIndex >= blocks.Count ||
                !CanUseRomLoadTrap(blocks[blockIndex]))
            {
                return false;
            }

            byte blockFlag = blocks[blockIndex].Flag;
            if (cpu.Regs.A_ == blockFlag)
            {
                expectedFlag = cpu.Regs.A_;
                isLoad = (cpu.Regs.F_ & FlagCarry) != 0;
                return true;
            }

            return cpu.Regs.A == blockFlag;
        }

        private static bool IsRomTrapByteStreamBlock(TapeBlock block) =>
            block.Kind == TapeBlockKind.Data &&
            block.CanUseRomLoadTrap &&
            !block.IsLoadableRomBlock &&
            block.StreamData != null &&
            block.Payload != null;

        private int GetActiveRomTrapPlaybackBlockIndex()
        {
            if (earPlaybackBlockIndex >= 0 &&
                earPlaybackBlockIndex < blocks.Count &&
                CanUseRomLoadTrap(blocks[earPlaybackBlockIndex]))
            {
                int activeBlockIndex = earPlaybackState switch
                {
                    EarPlaybackState.Data => earPlaybackBlockIndex,
                    EarPlaybackState.Pause => earPlaybackBlockIndex,
                    EarPlaybackState.Idle when earPlaybackStarted || retainedByteStreamTrapAvailable => earPlaybackBlockIndex,
                    _ => -1
                };
                if (activeBlockIndex >= 0)
                    return activeBlockIndex;
            }

            return completedRomLoadableBlockIndex >= 0 &&
                   nextBlockIndex == completedRomLoadableBlockIndex + 1
                ? completedRomLoadableBlockIndex
                : -1;
        }

        private int FindNextLoadableBlockIndex(int startIndex)
        {
            int index = startIndex;
            while (index < blocks.Count && !CanUseRomLoadTrap(blocks[index]))
                index++;

            return index;
        }

        private bool TryHandleRomByteStreamTrap(SpectrumMachine machine, Z80Cpu cpu, bool isSyncLoopTrap)
        {
            int blockIndex = GetActiveByteStreamTrapBlockIndex();
            if (blockIndex < 0)
                return false;

            TapeBlock block = blocks[blockIndex];
            if (block.StreamData == null)
                return false;

            if (nextBlockIndex < blockIndex)
                SetLogicalPositionToCurrentByteStreamBlock(blockIndex);

            byte expectedFlag = cpu.Regs.A;
            bool isLoad = (cpu.Regs.F & FlagCarry) != 0;
            if (expectedFlag != HeaderFlag &&
                expectedFlag != DataFlag &&
                (cpu.Regs.A_ == HeaderFlag || cpu.Regs.A_ == DataFlag))
            {
                expectedFlag = cpu.Regs.A_;
                isLoad = (cpu.Regs.F_ & FlagCarry) != 0;
            }

            ushort expectedLength = cpu.Regs.DE;
            ushort destination = cpu.Regs.IX;
            ushort callerReturnAddress = PeekWord(machine, cpu.Regs.SP);

            if (romStreamTrapBlockIndex != blockIndex)
            {
                romStreamTrapBlockIndex = blockIndex;
                romStreamTrapByteIndex = FindInitialRomByteStreamTrapIndex(
                    block,
                    expectedFlag,
                    expectedLength);
            }

            if (romStreamTrapByteIndex >= block.StreamData.Length)
            {
                CompleteTrap(
                    machine,
                    cpu,
                    success: false,
                    returnAddress: GetRomTrapReturnAddress(machine, cpu, isSyncLoopTrap, hasUnstructuredStandardRomLoadContext: true));
                return true;
            }

            int framedRequiredLength = expectedLength + 2;
            int remaining = block.StreamData.Length - romStreamTrapByteIndex;
            byte recordFlag = block.StreamData[romStreamTrapByteIndex];
            bool useFramedRecord = recordFlag == expectedFlag && remaining >= framedRequiredLength;
            bool useRawChunk = !useFramedRecord && remaining >= expectedLength;
            if (!useFramedRecord && !useRawChunk)
            {
                CompleteTrap(
                    machine,
                    cpu,
                    success: false,
                    returnAddress: GetRomTrapReturnAddress(machine, cpu, isSyncLoopTrap, hasUnstructuredStandardRomLoadContext: true));
                return true;
            }

            int payloadStart = useFramedRecord ? romStreamTrapByteIndex + 1 : romStreamTrapByteIndex;
            byte[] payload = new byte[expectedLength];
            if (expectedLength > 0)
                Buffer.BlockCopy(block.StreamData, payloadStart, payload, 0, expectedLength);
            bool appliedStructuredBasicProgramSideEffects = false;
            if (isLoad || isSyncLoopTrap)
            {
                for (int i = 0; i < expectedLength; i++)
                    machine.PokeMemory((ushort)(destination + i), payload[i]);

                if (useFramedRecord)
                {
                    appliedStructuredBasicProgramSideEffects =
                        ShouldApplyStructuredBasicProgramLoadSideEffects(callerReturnAddress) &&
                        recordFlag == DataFlag &&
                        pendingHeaderInfo != null &&
                        pendingHeaderInfo.Type == 0;
                    ApplyByteStreamRecordSideEffects(
                        machine,
                        recordFlag,
                        payload,
                        ShouldApplyStructuredBasicProgramLoadSideEffects(callerReturnAddress));
                }
            }
            else
            {
                for (int i = 0; i < expectedLength; i++)
                {
                    if (machine.PeekMemory((ushort)(destination + i)) != payload[i])
                    {
                        CompleteTrap(
                            machine,
                            cpu,
                            success: false,
                            returnAddress: GetRomTrapReturnAddress(machine, cpu, isSyncLoopTrap, hasUnstructuredStandardRomLoadContext: true));
                        return true;
                    }
                }
            }

            romStreamTrapByteIndex += useFramedRecord ? framedRequiredLength : expectedLength;
            if (romStreamTrapByteIndex >= block.StreamData.Length)
            {
                retainedByteStreamTrapAvailable = false;
                romStreamTrapBlockIndex = -1;
                romStreamTrapByteIndex = 0;
                SetLogicalPositionAfterByteStreamBlock(blockIndex);
                pendingPrePlaybackPauseTStates = ScaleMillisecondsToPlaybackClock(block.PauseAfterBlockMs);
                StartEarPlaybackBlock(blockIndex + 1, preserveSignalPhase: false);
            }

            ushort trapReturnAddress = appliedStructuredBasicProgramSideEffects
                ? (
                    machine.HasPendingMountedLoadUsrContinuation ||
                    (pendingHeaderInfo != null &&
                     TapLoader.RequiresRomDrivenStructuredMountedProgram(
                         machine,
                         pendingHeaderInfo,
                         (ushort)Math.Min(pendingHeaderInfo.ProgramLength, payload.Length))))
                    ? GetRomTrapReturnAddress(machine, cpu, isSyncLoopTrap, hasUnstructuredStandardRomLoadContext: true)
                    : callerReturnAddress
                : GetRomTrapReturnAddress(machine, cpu, isSyncLoopTrap, hasUnstructuredStandardRomLoadContext: true);
            CompleteTrap(
                machine,
                cpu,
                success: true,
                returnAddress: trapReturnAddress);
            return true;
        }

        private void ApplyByteStreamRecordSideEffects(SpectrumMachine machine, byte recordFlag, byte[] payload, bool applyBasicProgramSideEffects)
        {
            if (recordFlag == HeaderFlag && payload.Length == HeaderPayloadLength)
            {
                byte[] headerStream = new byte[payload.Length + 2];
                headerStream[0] = HeaderFlag;
                Buffer.BlockCopy(payload, 0, headerStream, 1, payload.Length);
                headerStream[^1] = 0;

                TapeBlock syntheticHeader = TapeBlock.CreateData(
                    headerStream,
                    PilotPulseLengthTStates,
                    HeaderPilotPulseCount,
                    SyncFirstPulseLengthTStates,
                    SyncSecondPulseLengthTStates,
                    ZeroBitPulseLengthTStates,
                    OneBitPulseLengthTStates,
                    usedBitsInLastByte: 8,
                    pauseAfterBlockMs: 0);

                if (IsHeaderBlock(syntheticHeader))
                {
                    TapHeaderInfo header = TapLoader.ParseHeaderInfo(syntheticHeader);
                    if (TapLoader.IsSupportedRomHeaderType(header.Type))
                    {
                        expectedDataLength = header.DataLength;
                        pendingHeaderName = header.FileName;
                        pendingHeaderInfo = header;
                        state = TapeState.ExpectData;
                    }
                }

                return;
            }

            if (recordFlag == DataFlag && pendingHeaderInfo != null)
            {
                if (pendingHeaderInfo.Type == 0 && applyBasicProgramSideEffects)
                {
                    TapLoader.LoadBasicProgram(machine, pendingHeaderInfo, payload, preserveInterpreterWorkspace: true);
                    TapLoader.TryExecuteLoadedMountedBasicProgram(
                        machine,
                        pendingHeaderInfo.ProgramLength,
                        (ushort)payload.Length,
                        pendingHeaderInfo.AutoStartLine);
                }

                expectedDataLength = null;
                pendingHeaderName = null;
                pendingHeaderInfo = null;
                state = TapeState.ExpectHeader;
            }
        }

        private static bool ShouldApplyStructuredBasicProgramLoadSideEffects(ushort callerReturnAddress)
        {
            return callerReturnAddress < 0x4000;
        }

        private static int FindInitialRomByteStreamTrapIndex(TapeBlock block, byte expectedFlag, ushort expectedLength)
        {
            if (block.StreamData == null)
                return 0;

            int requiredLength = expectedLength + 2;
            if (requiredLength <= 0 || block.StreamData.Length < requiredLength)
                return 0;

            for (int index = 0; index <= block.StreamData.Length - requiredLength; index++)
            {
                if (block.StreamData[index] == expectedFlag)
                    return index;
            }

            return 0;
        }

        private int GetActiveByteStreamTrapBlockIndex()
        {
            if (earPlaybackBlockIndex < 0 || earPlaybackBlockIndex >= blocks.Count)
                return -1;

            TapeBlock block = blocks[earPlaybackBlockIndex];
            if (block.Kind != TapeBlockKind.Data ||
                block.IsLoadableRomBlock ||
                block.StreamData == null)
            {
                return -1;
            }

            return earPlaybackState switch
            {
                EarPlaybackState.Data => earPlaybackBlockIndex,
                // The trailing silence still belongs to the previous waveform,
                // but a completed record must not satisfy the next ROM request.
                EarPlaybackState.Pause when nextBlockIndex <= earPlaybackBlockIndex => earPlaybackBlockIndex,
                EarPlaybackState.Idle when earPlaybackStarted || retainedByteStreamTrapAvailable => earPlaybackBlockIndex,
                _ => -1
            };
        }

        private void SetLogicalPositionToCurrentByteStreamBlock(int blockIndex)
        {
            nextBlockIndex = blockIndex;
            expectedDataLength = null;
            pendingHeaderName = null;
            pendingHeaderInfo = null;
            state = TapeState.ExpectData;
        }

        private void SetLogicalPositionAfterByteStreamBlock(int blockIndex)
        {
            nextBlockIndex = Math.Min(blockIndex + 1, blocks.Count);
            retainedByteStreamTrapAvailable = false;
            expectedDataLength = null;
            pendingHeaderName = null;
            pendingHeaderInfo = null;
            int nextLoadableBlockIndex = FindNextLoadableBlockIndex(nextBlockIndex);
            state = nextLoadableBlockIndex >= blocks.Count
                ? TapeState.Idle
                : IsHeaderBlock(blocks[nextLoadableBlockIndex]) ? TapeState.ExpectHeader : TapeState.ExpectData;
        }

        private void AdvanceLogicalPositionAfterLivePlaybackBlockIfNeeded(int blockIndex, TapeBlock block)
        {
            if (block.Kind != TapeBlockKind.Data)
                return;

            if (block.IsLoadableRomBlock)
            {
                if (nextBlockIndex <= blockIndex)
                {
                    AdvanceBlockState(block);
                    completedRomLoadableBlockIndex = blockIndex;
                }

                return;
            }

            if (block.StreamData == null)
                return;

            bool hasCompletedPastLogicalPosition = nextBlockIndex < blockIndex;
            bool hasExplicitTrailingPause = block.PauseAfterBlockMs != 0 && nextBlockIndex <= blockIndex;
            if (!hasCompletedPastLogicalPosition && !hasExplicitTrailingPause)
                return;

            SetLogicalPositionAfterByteStreamBlock(blockIndex);
        }

        private void SyncRomByteStreamTrapToEarProgress()
        {
            if (earPlaybackBlockIndex < 0 || earPlaybackBlockIndex >= blocks.Count)
                return;

            if (romStreamTrapBlockIndex != earPlaybackBlockIndex)
                return;

            if (earStreamByteIndex <= romStreamTrapByteIndex)
                return;

            TapeBlock block = blocks[earPlaybackBlockIndex];
            if (block.StreamData == null)
                return;

            romStreamTrapByteIndex = Math.Min(earStreamByteIndex, block.StreamData.Length);
            if (romStreamTrapByteIndex >= block.StreamData.Length)
            {
                retainedByteStreamTrapAvailable = false;
                romStreamTrapBlockIndex = -1;
                romStreamTrapByteIndex = 0;
            }
        }

        private bool ShouldRetainCompletedByteStreamForRomTrap(int blockIndex, TapeBlock block)
        {
            int nextPlaybackBlockIndex = GetEarPlaybackStartBlockIndex(blockIndex + 1);
            bool hasUnconsumedEmbeddedRomTrapData =
                block.Kind == TapeBlockKind.Data &&
                !block.IsLoadableRomBlock &&
                block.StreamData != null &&
                romStreamTrapBlockIndex == blockIndex &&
                romStreamTrapByteIndex > 0 &&
                romStreamTrapByteIndex < block.StreamData.Length;

            return block.Kind == TapeBlockKind.Data &&
                   !block.IsLoadableRomBlock &&
                   block.StreamData != null &&
                   nextPlaybackBlockIndex >= blocks.Count &&
                   ((block.PauseAfterBlockMs == 0 &&
                     state != TapeState.Idle &&
                     nextBlockIndex <= earPlaybackBlockIndex) ||
                    hasUnconsumedEmbeddedRomTrapData);
        }

        private void SyncEarPlaybackToNextBlock(ushort consumedBlockPauseMs = 0)
        {
            int desiredBlockIndex = GetEarPlaybackStartBlockIndex(nextBlockIndex);
            if (desiredBlockIndex == earPlaybackBlockIndex)
            {
                pendingPrePlaybackPauseTStates = 0;
                if (desiredBlockIndex >= blocks.Count &&
                    !HasRemainingBlocks &&
                    earPlaybackState == EarPlaybackState.Idle &&
                    !retainedByteStreamTrapAvailable)
                {
                    playbackCompleted = true;
                }
                return;
            }

            pendingPrePlaybackPauseTStates = ScaleMillisecondsToPlaybackClock(consumedBlockPauseMs);
            StartEarPlaybackBlock(desiredBlockIndex, preserveSignalPhase: false);
        }

    }
}
