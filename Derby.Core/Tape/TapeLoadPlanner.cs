using System;
using System.Collections.Generic;

namespace Derby.Tape
{
    internal static class TapeLoadPlanner
    {
        public static TapeLoadPlan Create(SpectrumMachine machine, IReadOnlyList<TapeBlock> blocks)
        {
            ArgumentNullException.ThrowIfNull(machine);

            if (!machine.SupportsRomTapeAcceleration)
            {
                if (machine.RomProfile.HasNativeTapeMenu && TapLoader.TryGetLeadingStandardBasicPair(blocks, out _))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.NativeMenuWithoutAcceleration,
                        "The selected ROM starts this BASIC tape through its native Loader menu without acceleration.");
                }

                return new TapeLoadPlan(
                    TapeLoadStrategy.MountedRealtime,
                    TapeLoadPlanReason.IncompatibleRomProfile,
                    $"ROM profile '{machine.RomProfile.Name}' is not compatible with address-based tape acceleration.");
            }

            bool canStartNativeRom = !ReferenceEquals(machine.RomProfile, SpectrumRomProfile.SyntheticTest);
            if (canStartNativeRom && TapLoader.HasLeadingStandardCodePair(blocks))
            {
                return new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.LeadingCodeRequiresNativeLoad,
                    "Tape starts with a standard CODE file rather than an autorun BASIC program.");
            }

            if (TapLoader.HasInconsistentStandardBasicHeaderDataPair(blocks))
            {
                return new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.InconsistentStandardBasicPair,
                    "Tape contains an internally inconsistent BASIC header/data pair that must be interpreted by the real ROM loader.");
            }

            if (TapLoader.HasNonCanonicalLeadingBasicProgram(blocks, checkAutoStartLine: canStartNativeRom))
            {
                if (canStartNativeRom && TapLoader.Use128kTapeLoadMode(machine) &&
                    TapLoader.LeadingLineZeroRoutesReportStreamToPrinter(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.BasicChannelBootstrapRequires48Basic,
                        "The BASIC loader routes its report stream to the 48 BASIC printer channel; use that ROM rather than 128 BASIC serial output.");
                }

                if (canStartNativeRom && TapLoader.Use128kTapeLoadMode(machine) &&
                    TapeExecutionEngine.ContainsElectricallyDecodedProtectedStream(blocks) &&
                    TapLoader.LeadingLineZeroPokesCurrentChannel(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.BasicChannelBootstrapRequires48Basic,
                        "The protected BASIC bootstrap redirects the active channel callback; start it in 48 BASIC without changing the selected hardware.");
                }

                return new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.NonCanonicalBasicProgram,
                    "The leading BASIC program's line layout or autorun line requires the real ROM loader.");
            }

            if (canStartNativeRom && TapLoader.Use128kTapeLoadMode(machine) &&
                TapLoader.LeadingBasicWritesInto128RomSwap(blocks))
            {
                return new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.BasicRomSwapOverwriteRequires48Basic,
                    "BASIC writes over the 128 BASIC ROM-switching routine; start the tape in 48 BASIC on the selected hardware.");
            }

            // LET must call USR and assign its return value, even when the
            // tape subsequently stops for a separate load.
            if (canStartNativeRom && TapLoader.LeadingBasicUsesUsrInStatement(blocks, "LET"))
                return new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.LetUsrRequiresRom,
                    "BASIC assigns a USR result; preserve the ROM calculator and return context.");

            if (canStartNativeRom && TapLoader.LeadingBasicUsesUsrInStatement(blocks, "RANDOMIZE", requireVal: true))
            {
                // Returning stages can use the 128 BASIC paging stub as scratch
                // RAM. Keep paging available, but let 48 BASIC handle later LOADs.
                if (TapLoader.Use128kTapeLoadMode(machine) && TapLoader.LeadingBasicContinuesAfterUsr(blocks, requireLaterLoad: true))
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.ReturningUsrValRequires48Basic,
                        "A USR VAL stage returns to BASIC for another LOAD; keep the return stack independent of the 128 BASIC paging stub.");

                return new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.UsrValRequiresRom,
                    "USR depends on VAL evaluating BASIC text in the live ROM workspace.");
            }

            if (TapLoader.CanLoadAllStandardTapeBlocks(blocks))
            {
                if (canStartNativeRom && TapLoader.LeadingBasicUsesUsrInStatement(blocks, "?"))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.PrintUsrRequiresRom,
                        "BASIC calls machine code inside PRINT; use the native ROM from the first LOAD to preserve the interpreter workspace and return context.");
                }

                if (canStartNativeRom && TapLoader.LeadingBasicOverridesScreenHeaderAddress(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.ScreenLoadOverridesHeaderAddress,
                        "BASIC LOAD SCREEN$ replaces the header's destination; let the native ROM perform the load.");
                }

                if (canStartNativeRom && TapLoader.LeadingBasicLoadsCodeAcrossRamTop(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.CodeLoadCrossesBasicRamTop,
                        "BASIC moves RAMTOP into the subsequent CODE load; native ROM playback preserves the live stack.");
                }

                if (TapLoader.LeadingBasicLoadsCodeIntoRomWorkspace(blocks))
                    return CreateWorkspaceCodeLoadPlan();

                bool use128kMode = TapLoader.Use128kTapeLoadMode(machine);
                if (canStartNativeRom && use128kMode && TapLoader.LeadingBasicLoadsCodeInto128RomSwap(blocks))
                    return CreateRomSwapCodeLoadPlan();

                if (TapLoader.RequiresRomDrivenBootstrapForStandardTape(machine, blocks, use128kMode))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.StandardBasicChainRequiresRom,
                        "Standard tape chains from an autorun BASIC stage into a second BASIC loader and should resume under ROM control.");
                }

                if (TapLoader.RequiresMountedLoadSemanticsForStandardTape(machine, blocks, use128kMode))
                {
                    if (canStartNativeRom && TapLoader.HasCodeOverlappingBootstrapStack(blocks))
                    {
                        return new TapeLoadPlan(
                            TapeLoadStrategy.RomBootstrapMounted,
                            TapeLoadPlanReason.CodeLoadOverlapsBootstrapStack,
                            "Mounted CODE crosses the bootstrap stack; run the BASIC loader and its stack setup in the native ROM.");
                    }

                    if (!TapLoader.CanExecuteLeadingBasicProgramWithBootstrap(machine, blocks, use128kMode))
                    {
                        return new TapeLoadPlan(
                            TapeLoadStrategy.RomBootstrapMounted,
                            TapeLoadPlanReason.UnsupportedStandardBootstrapControlFlow,
                            "Standard tape requires mounted LOAD semantics, but its autorun BASIC control flow must execute under ROM control.");
                    }

                    return new TapeLoadPlan(
                        TapeLoadStrategy.BootstrapHybrid,
                        TapeLoadPlanReason.StandardTapeRequiresMountedSemantics,
                        "Standard tape contains a protected or chained loader stage that requires mounted LOAD semantics.");
                }

                if (canStartNativeRom && TapLoader.LeadingBasicContinuesAfterUsr(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.BasicContinuationAfterUsrRequiresRom,
                        "The BASIC program continues after USR; leave the call and return under ROM control.");
                }

                if (canStartNativeRom && TapLoader.LeadingBasicProgramHasMachineCodeHandoff(blocks) &&
                    TapLoader.HasCodeOverlappingBootstrapStack(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.CodeLoadOverlapsBootstrapStack,
                        "Preloading CODE crosses the bootstrap stack; let the native ROM run BASIC setup first.");
                }

                if (TapLoader.GetTrailingCodeConflict(machine, blocks, use128kMode) is { } conflict)
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        conflict,
                        conflict == TapeLoadPlanReason.TrailingCodeOverlapsBootstrapEntry
                            ? "Preloading trailing CODE records would overwrite the entry point or its containing CODE block."
                            : "Later CODE records share a destination. Keep them on tape for the machine-code loader.");
                }

                return new TapeLoadPlan(
                    TapeLoadStrategy.FullFakeLoad,
                    TapeLoadPlanReason.StandardTapeFullyAccelerated,
                    "All blocks are standard header/data pairs and can be fully fake-loaded.");
            }

            if (canStartNativeRom && TapLoader.LeadingBasicLoadsCodeInto128RomSwap(blocks))
                return CreateRomSwapCodeLoadPlan();

            if (TapLoader.HasTwoStageBasicPrefixBeforeProtectedStream(
                    blocks, out bool chainsFromAutorunToLineZero))
            {
                if (canStartNativeRom && chainsFromAutorunToLineZero)
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.LineZeroContinuationRequiresNativeLoad,
                        "A BASIC autorun chains into a line-zero protected loader that needs native ROM LOAD state.");
                }

                return new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.ProtectedContinuationRequiresRom,
                    "Tape has a two-stage BASIC prefix whose protected continuation depends on real ROM loader state.");
            }

            if (TapLoader.RequiresLeadingStandardBasicChainFakeLoad(machine, blocks))
            {
                return new TapeLoadPlan(
                    TapeLoadStrategy.LeadingStandardChainFakeLoad,
                    TapeLoadPlanReason.SafeLeadingBasicChain,
                    "Tape begins with a chain of standard BASIC stages before a protected remainder and can fake-load that safe prefix.");
            }

            if (TapLoader.RequiresRomDrivenBootstrapForMixedTape(machine, blocks))
            {
                return new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.MixedBasicChainRequiresRom,
                    "Tape begins with an autorun BASIC stage that chains into a mounted BASIC loader before protected continuation.");
            }

            if (TapLoader.RequiresMountedRealtimeForMixedTape(machine, blocks))
            {
                bool use128kMode = TapLoader.Use128kTapeLoadMode(machine);
                if (canStartNativeRom && TapLoader.HasHeaderlessStandardDataAfterHeaderedPrefix(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.HeaderlessContinuationRequiresNativeLoad,
                        "Headerless ROM-speed data follows multiple standard files; preserve the handoff through the native ROM loader.");
                }

                if (canStartNativeRom && TapLoader.HasEmbeddedLoaderWithHeaderlessData(blocks, out bool usesLiveVariableAddress))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        usesLiveVariableAddress ? TapeLoadPlanReason.HeaderlessContinuationRequiresNativeLoad
                                                : TapeLoadPlanReason.EmbeddedLoaderWithHeaderlessDataRequiresRom,
                        usesLiveVariableAddress
                            ? "BASIC calculates an embedded loader address from the live variable area; load the program and its saved variables through the native ROM."
                            : "BASIC calls code embedded in its own record to load headerless data; preserve the ROM USR context.");
                }

                if (!TapLoader.CanExecuteLeadingBasicProgramWithBootstrap(machine, blocks, use128kMode))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.UnsupportedMixedBootstrapControlFlow,
                        "Mixed tape requires mounted playback, but its autorun BASIC control flow must execute under ROM control.");
                }

                if (TapLoader.FindLeadingStandardBasicChainEndIndex(blocks) == 0 &&
                    !TapLoader.CanSatisfyLeadingBasicLoadRequestsBeforeProtectedRemainder(machine, blocks, use128kMode))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.UnsatisfiedLeadingLoadRequests,
                        "Tape loader requests more standard LOAD stages than the safe bootstrap can satisfy before protected playback, so autorun must remain under ROM control.");
                }

                if (TapLoader.HasStandardHeaderDataPairAfterLeadingBasic(blocks) &&
                    !TapLoader.CanResolveMountedLoadUsrContinuation(machine, blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.UnrepresentableMountedContinuation,
                        "Tape requires mounted continuation that cannot be represented safely by the bootstrap executor, so autorun must remain under ROM control.");
                }

                if (canStartNativeRom && TapLoader.HasCodeOverlappingBootstrapStack(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.CodeLoadOverlapsBootstrapStack,
                        "A standard CODE record in the mixed tape overlaps the bootstrap stack; preserve the native BASIC stack and tape handoff.");
                }

                if (canStartNativeRom && TapLoader.HasTimingSensitiveProtectedCodeHandoff(blocks) &&
                    TapLoader.LeadingBasicProgramHasMachineCodeHandoff(blocks))
                    return PlanNativeProtectedCodeHandoff();

                return new TapeLoadPlan(
                    TapeLoadStrategy.BootstrapHybrid,
                    TapeLoadPlanReason.MixedTapeBootstrap,
                    "Tape begins with a BASIC stage followed by raw standard byte streams and should enter the mounted remainder through the bootstrap loader path.");
            }

            if (TapLoader.CanBootstrapBasicProgramAndMountRemaining(blocks))
            {
                // A custom tail does not make the first LOAD safe to simulate.
                // Even a short CODE record can overwrite the ROM error stack.
                if (canStartNativeRom && TapLoader.LeadingBasicLoadsCodeIntoRomWorkspace(blocks))
                    return CreateWorkspaceCodeLoadPlan();

                bool use128kMode = TapLoader.Use128kTapeLoadMode(machine);
                if (canStartNativeRom && TapLoader.HasHeaderlessStandardDataAfterHeaderedPrefix(blocks) &&
                    blocks.Any(block => block.Kind == TapeBlockKind.StopTape))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.ProtectedBasicRequiresRom,
                        "ROM autorun must hand off from standard files into headerless data before the recorded stop.");
                }

                if (TapeExecutionEngine.ContainsElectricallyDecodedProtectedStream(blocks) &&
                    TapLoader.LeadingBasicProgramHasMachineCodeHandoff(blocks))
                {
                    if (canStartNativeRom && TapLoader.HasTimingSensitiveProtectedCodeHandoff(blocks))
                        return PlanNativeProtectedCodeHandoff();

                    if (canStartNativeRom && use128kMode && TapLoader.HasCodeOverlappingBootstrapStack(blocks))
                    {
                        return new TapeLoadPlan(
                            TapeLoadStrategy.RomBootstrapMounted,
                            TapeLoadPlanReason.CodeLoadOverlapsBootstrapStack,
                            "A standard CODE record overlaps the bootstrap stack before custom playback; preserve the native BASIC stack and tape handoff.");
                    }

                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.ProtectedBasicRequiresRom,
                        "Tape begins with a BASIC loader whose machine-code handoff into protected playback requires authentic ROM state.");
                }

                if (TapLoader.StartsProtectedRemainderImmediatelyAfterLeadingBasic(blocks) &&
                    !TapLoader.CanExecuteLeadingBasicProgramWithBootstrap(machine, blocks, use128kMode))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.ProtectedBasicRequiresRom,
                        "Tape begins with a protected BASIC loader whose interpreter handoff must execute under ROM control.");
                }

                if (TapLoader.FindLeadingStandardBasicChainEndIndex(blocks) == 0 &&
                    !TapLoader.CanSatisfyLeadingBasicLoadRequestsBeforeProtectedRemainder(machine, blocks, use128kMode))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.UnsatisfiedLeadingLoadRequests,
                        "Tape loader cannot complete its LOAD sequence through the safe bootstrap path, so autorun must remain under ROM control.");
                }

                if (canStartNativeRom && TapLoader.LeadingBasicContinuesAfterUsr(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.BasicContinuationAfterUsrRequiresRom,
                        "The BASIC program continues after USR; leave the call and return under ROM control.");
                }

                if (use128kMode &&
                    TapLoader.HasStandardHeaderDataPairAfterLeadingBasic(blocks) &&
                    TapLoader.LeadingBasicProgramHasMachineCodeHandoff(blocks))
                {
                    return new TapeLoadPlan(
                        TapeLoadStrategy.RomBootstrapMounted,
                        TapeLoadPlanReason.MachineCodeHandoffRequiresRom,
                        "Tape loads standard data before a machine-code handoff whose 128K paging state must be established by the ROM interpreter.");
                }

                return new TapeLoadPlan(
                    TapeLoadStrategy.BootstrapHybrid,
                    TapeLoadPlanReason.BasicBootstrapMounted,
                    "Tape begins with a standard BASIC loader and requires mounted continuation.");
            }

            if (canStartNativeRom && StartsWithTimedBasicPair(blocks))
                return new TapeLoadPlan(
                    TapeLoadStrategy.RomBootstrapMounted,
                    TapeLoadPlanReason.NonStandardTimingBasicHeader,
                    "The BASIC header uses custom timings. Let the ROM read the recorded pulses.");

            return new TapeLoadPlan(
                TapeLoadStrategy.MountedRealtime,
                TapeLoadPlanReason.NoSafeAccelerationPath,
                "Tape does not have a safe fake-load bootstrap path.");
        }

        private static bool StartsWithTimedBasicPair(IReadOnlyList<TapeBlock> blocks)
        {
            int i = 0;
            while (i < blocks.Count && blocks[i].Kind == TapeBlockKind.Metadata)
                i++;

            // Recognise the file framing, not its speed. Never make the signal
            // trap-eligible or discard anything preceding a protected loader.
            if (i + 1 >= blocks.Count || blocks[i].CanUseRomLoadTrap ||
                blocks[i].StreamData is not { Length: 19 } header ||
                header[0] != 0 || header[1] != 0 ||
                blocks[i + 1].StreamData is not { Length: >= 2 } data ||
                data[0] != 0xFF || data.Length != 2 + header[12] + (header[13] << 8))
                return false;

            return IsFramedRecord(blocks[i], header) && IsFramedRecord(blocks[i + 1], data);

            static bool IsFramedRecord(TapeBlock block, byte[] bytes)
            {
                if (block.Kind != TapeBlockKind.Data || block.UsedBitsInLastByte != 8 ||
                    block.PilotPulseCount == 0 || block.PilotPulseLength == 0 ||
                    block.SyncFirstPulseLength == 0 || block.SyncSecondPulseLength == 0)
                    return false;

                byte checksum = 0;
                foreach (byte value in bytes)
                    checksum ^= value;
                return checksum == 0;
            }
        }

        private static TapeLoadPlan PlanNativeProtectedCodeHandoff() => new(
            TapeLoadStrategy.RomBootstrapMounted,
            TapeLoadPlanReason.ProtectedMachineCodeHandoffRequiresNativeLoad,
            "The standard CODE loader hands off to a custom signal across recorded silence; preserve the transition with native ROM loading.");

        private static TapeLoadPlan CreateWorkspaceCodeLoadPlan() => new(
            TapeLoadStrategy.RomBootstrapMounted,
            TapeLoadPlanReason.CodeLoadReplacesRomWorkspace,
            "BASIC LOAD CODE overwrites live ROM workspace; let the native ROM load it in order.");

        private static TapeLoadPlan CreateRomSwapCodeLoadPlan() => new(
            TapeLoadStrategy.RomBootstrapMounted,
            TapeLoadPlanReason.CodeLoadReplaces128RomSwap,
            "BASIC LOAD CODE reuses the 128 BASIC ROM-switching area; preserve the native 48 BASIC load and its interpreter state.");
    }
}
