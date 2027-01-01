using System.Collections.Generic;

namespace Derby.Tape
{
    internal static class TapeExecutionEngine
    {
        private const int ProtectedLiveTapeTimingDivisor = 8;
        private const int ProtectedLiveChainTapeTimingDivisor = 64;
        private const int PreloadedLoadableReplayTimingDivisor = 1;

        internal static TapeExecutionResult Execute(
            SpectrumMachine machine,
            string displayName,
            IReadOnlyList<TapeBlock> blocks,
            TapeLoadPlan plan,
            bool initialEarLevelHigh = true,
            bool instantLoading = false)
        {
            int nonRomTimingDivisor = GetProtectedLiveTapeTimingDivisor(plan.Strategy, blocks);
            int loadableTimingDivisor = GetPreloadedLoadableReplayTimingDivisor(plan.Strategy);
            switch (plan.Strategy)
            {
                case TapeLoadStrategy.FullFakeLoad:
                {
                    TapBootstrapResult result = TapLoader.LoadAllStandardTapeBlocksAndAutoStart(
                        machine,
                        displayName,
                        blocks,
                        skipCustomHeaderForEarPlayback: false,
                        remountPlaybackRemainder: TapLoader.FindFirstCustomHeaderBlockIndex(blocks) >= 0,
                        stopBeforeFirstCustomHeader: false,
                        loadableTimingDivisor: loadableTimingDivisor,
                        initialEarLevelHigh: initialEarLevelHigh);
                    return CreateResult(plan, result);
                }

                case TapeLoadStrategy.LeadingStandardChainFakeLoad:
                {
                    TapBootstrapResult result = TapLoader.LoadLeadingStandardBasicChainAndMountRemaining(
                        machine,
                        displayName,
                        blocks,
                        skipCustomHeaderForEarPlayback: false,
                        nonRomTimingDivisor: nonRomTimingDivisor,
                        loadableTimingDivisor: loadableTimingDivisor,
                        initialEarLevelHigh: initialEarLevelHigh);
                    return CreateResult(plan, result);
                }

                case TapeLoadStrategy.RomBootstrapMounted:
                {
                    if (plan.ReasonCode == TapeLoadPlanReason.NativeMenuWithoutAcceleration)
                    {
                        return CreateResult(plan, TapLoader.StartNativeMenuTapeLoader(
                            machine, displayName, blocks, initialEarLevelHigh));
                    }

                    bool requiresNativeRomLoader =
                        plan.ReasonCode is TapeLoadPlanReason.NonStandardTimingBasicHeader or
                            TapeLoadPlanReason.InconsistentStandardBasicPair or
                            TapeLoadPlanReason.NonCanonicalBasicProgram or
                            TapeLoadPlanReason.BasicChannelBootstrapRequires48Basic or
                            TapeLoadPlanReason.BasicRomSwapOverwriteRequires48Basic or
                            TapeLoadPlanReason.CodeLoadReplaces128RomSwap or
                            TapeLoadPlanReason.CodeLoadReplacesRomWorkspace or
                            TapeLoadPlanReason.LeadingCodeRequiresNativeLoad or
                            TapeLoadPlanReason.CodeLoadOverlapsBootstrapStack or
                            TapeLoadPlanReason.CodeLoadCrossesBasicRamTop or
                            TapeLoadPlanReason.ScreenLoadOverridesHeaderAddress or
                            TapeLoadPlanReason.PrintUsrRequiresRom or
                            TapeLoadPlanReason.LetUsrRequiresRom or
                            TapeLoadPlanReason.UsrValRequiresRom or
                            TapeLoadPlanReason.ReturningUsrValRequires48Basic or
                            TapeLoadPlanReason.OverlappingCodeStagesRequireNativeLoad or
                            TapeLoadPlanReason.ProtectedMachineCodeHandoffRequiresNativeLoad or
                            TapeLoadPlanReason.HeaderlessContinuationRequiresNativeLoad or
                            TapeLoadPlanReason.LineZeroContinuationRequiresNativeLoad;
                    bool requiresNative128Basic =
                        machine.MachineModel == SpectrumMachineModel.Spectrum128K &&
                        !ReferenceEquals(machine.RomProfile, SpectrumRomProfile.SyntheticTest) &&
                        (plan.ReasonCode == TapeLoadPlanReason.UnsupportedStandardBootstrapControlFlow ||
                         (plan.ReasonCode == TapeLoadPlanReason.UnsupportedMixedBootstrapControlFlow &&
                          TapLoader.Requires128kTapeLoadModeForStandardTape(machine, blocks)));
                    bool allowNativeRomTraps = instantLoading && machine.SupportsRomTapeAcceleration &&
                        CanInstantLoadNativeTape(plan.ReasonCode, blocks);
                    TapBootstrapResult result = requiresNativeRomLoader
                        ? TapLoader.StartNativeRomTapeLoader(
                            machine,
                            displayName,
                            blocks,
                            nonRomTimingDivisor,
                            loadableTimingDivisor,
                            initialEarLevelHigh,
                            use48Basic: plan.ReasonCode is TapeLoadPlanReason.CodeLoadReplacesRomWorkspace or
                                TapeLoadPlanReason.CodeLoadReplaces128RomSwap or
                                TapeLoadPlanReason.BasicChannelBootstrapRequires48Basic or
                                TapeLoadPlanReason.BasicRomSwapOverwriteRequires48Basic or
                                TapeLoadPlanReason.ReturningUsrValRequires48Basic ||
                                (plan.ReasonCode == TapeLoadPlanReason.LineZeroContinuationRequiresNativeLoad &&
                                 TapLoader.LineZeroContinuationCallsFixedBasicWorkspace(blocks)),
                            loadCode: plan.ReasonCode == TapeLoadPlanReason.LeadingCodeRequiresNativeLoad,
                            allowRomLoadTraps: allowNativeRomTraps,
                            startAtRomRead: plan.ReasonCode == TapeLoadPlanReason.ProtectedMachineCodeHandoffRequiresNativeLoad)
                        : requiresNative128Basic
                        ? TapLoader.StartNative128kRomTapeLoader(
                            machine,
                            displayName,
                            blocks,
                            nonRomTimingDivisor,
                            loadableTimingDivisor,
                            initialEarLevelHigh)
                        : TapLoader.LoadLeadingBasicProgramAndMountRemainingForRomAutoStart(
                            machine,
                            displayName,
                            blocks,
                            skipCustomHeaderForEarPlayback: false,
                            nonRomTimingDivisor: nonRomTimingDivisor,
                            loadableTimingDivisor: loadableTimingDivisor,
                            initialEarLevelHigh: initialEarLevelHigh,
                            allowRomLoadTraps: plan.ReasonCode != TapeLoadPlanReason.UnrepresentableMountedContinuation);
                    return CreateResult(plan, result);
                }

                case TapeLoadStrategy.BootstrapHybrid:
                {
                    TapBootstrapResult result = TapLoader.BootstrapTapeBlocksAndMountRemaining(
                        machine,
                        displayName,
                        blocks,
                        skipCustomHeaderForEarPlayback: false,
                        nonRomTimingDivisor: nonRomTimingDivisor,
                        loadableTimingDivisor: loadableTimingDivisor,
                        initialEarLevelHigh: initialEarLevelHigh);
                    return CreateResult(plan, result);
                }

                default:
                {
                    bool use128kMode = TapLoader.Use128kTapeLoadMode(machine);
                    TapLoader.InitializeMachineForFakeTapeLoad(machine, use128kMode);
                    var tape = new MountedTape(
                        displayName,
                        blocks,
                        nonRomTimingDivisor: nonRomTimingDivisor,
                        loadableTimingDivisor: loadableTimingDivisor,
                        initialEarLevelHigh: initialEarLevelHigh);
                    machine.MountTape(tape);
                    TapLoader.LogMountedTape(tape, blocks);
                    return new TapeExecutionResult(
                        TapeLoadStrategy.MountedRealtime,
                        plan.ReasonCode,
                        plan.Reason,
                        blocks.Count,
                        0,
                        displayName,
                        null);
                }
            }
        }

        internal static bool CanInstantLoadNativeTape(TapeLoadPlanReason reason, IReadOnlyList<TapeBlock> blocks)
        {
            // Opt in when native startup is needed, not when the plan requires a live handoff later.
            if (reason is not (TapeLoadPlanReason.NonCanonicalBasicProgram or TapeLoadPlanReason.LeadingCodeRequiresNativeLoad or
                TapeLoadPlanReason.OverlappingCodeStagesRequireNativeLoad))
                return false;

            // An incomplete BASIC line needs the ROM's live load behavior.
            if (reason == TapeLoadPlanReason.NonCanonicalBasicProgram &&
                TapLoader.HasLeadingBasicLineOutsideRecordedData(blocks))
                return false;

            bool hasData = false;
            foreach (TapeBlock block in blocks)
            {
                if (block.Kind == TapeBlockKind.Metadata)
                    continue;

                // Keep custom pilots, padded records and explicit transport control on their usual path.
                if (block.Kind != TapeBlockKind.Data || !block.IsLoadableRomBlock || !block.CanUseRomLoadTrap ||
                    block.RequiresExactPulseTiming || block.StreamData is not byte[] data ||
                    block.Payload?.Length != data.Length - 2 ||
                    (block.Flag != 0xFF && !TapLoader.IsStandardHeaderBlock(block)) ||
                    !TapeBlock.UsesStandardRomTimings(data, block.PilotPulseLength, block.PilotPulseCount,
                        block.SyncFirstPulseLength, block.SyncSecondPulseLength, block.ZeroBitPulseLength,
                        block.OneBitPulseLength, block.UsedBitsInLastByte))
                    return false;

                byte checksum = 0;
                foreach (byte value in data)
                    checksum ^= value;
                if (checksum != 0)
                    return false;

                hasData = true;
            }
            return hasData;
        }

        internal static int GetProtectedLiveTapeTimingDivisor(
            TapeLoadStrategy strategy,
            IReadOnlyList<TapeBlock> blocks)
        {
            if (strategy == TapeLoadStrategy.FullFakeLoad || blocks.Count == 0)
                return 1;

            if (ContainsElectricallyDecodedProtectedStream(blocks))
                return 1;

            foreach (TapeBlock block in blocks)
            {
                if (block.RequiresExactPulseTiming)
                    return 1;
            }

            int protectedTimingDivisor = strategy == TapeLoadStrategy.LeadingStandardChainFakeLoad
                ? ProtectedLiveChainTapeTimingDivisor
                : ProtectedLiveTapeTimingDivisor;

            foreach (TapeBlock block in blocks)
            {
                if (!block.CanUseRomLoadTrap && block.Kind != TapeBlockKind.Metadata)
                    return protectedTimingDivisor;
            }

            return 1;
        }

        private static TapeExecutionResult CreateResult(TapeLoadPlan plan, TapBootstrapResult result)
        {
            return new TapeExecutionResult(
                plan.Strategy,
                plan.ReasonCode,
                plan.Reason,
                result.TotalBlockCount,
                result.ConsumedBlockCount,
                result.DisplayName,
                result.AutoStartFileName);
        }

        private static int GetPreloadedLoadableReplayTimingDivisor(TapeLoadStrategy strategy)
        {
            return strategy switch
            {
                TapeLoadStrategy.FullFakeLoad => PreloadedLoadableReplayTimingDivisor,
                TapeLoadStrategy.LeadingStandardChainFakeLoad => PreloadedLoadableReplayTimingDivisor,
                _ => 1
            };
        }

        internal static bool ContainsElectricallyDecodedProtectedStream(IReadOnlyList<TapeBlock> blocks)
        {
            foreach (TapeBlock block in blocks)
            {
                if (block.CanUseRomLoadTrap)
                    continue;

                if (block.Kind == TapeBlockKind.Data || block.Kind == TapeBlockKind.DirectRecording)
                    return true;
            }

            return false;
        }
    }
}
