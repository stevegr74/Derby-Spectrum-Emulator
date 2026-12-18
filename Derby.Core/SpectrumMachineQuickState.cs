using Derby.Audio;
using Derby.Disk;
using Derby.Tape;
using Derby.Z80;

namespace Derby
{
    public sealed partial class SpectrumMachine
    {
        public sealed class QuickState
        {
            internal Z80Cpu.QuickState CpuState = null!;
            internal Ay8912.QuickState AyState = null!;
            internal byte[][] RamBanks = null!;
            internal byte[] KeyboardMatrix = null!;
            internal ulong[] KeyboardRowScanCounts = null!;
            internal SpectrumMachineModel Model;
            internal bool AyHardwareEnabled;
            internal KempstonMouseState MouseState;
            internal SpectrumMouseType MouseType;
            internal AmxMouse.State AmxState;
            internal int PagedRamBank;
            internal int CurrentRomBank;
            internal bool PagingLocked;
            internal int ScreenBank;
            internal int BorderColor;
            internal int FrameCount;
            internal byte Last7ffdValue;
            internal byte Last1ffdValue;
            internal bool Uses48kMemoryMap;
            internal int FrameTStates;
            internal byte LastAyRegister;
            internal bool SpeakerHigh;
            internal bool MicHigh;
            internal bool SpeakerEdge;
            internal bool FrameStartSpeakerHigh;
            internal ulong FrameStartTStates;
            internal int FrameStartBorderColor;
            internal int CurrentFrameExecutedTStates;
            internal int LastAudioFrameTStates;
            internal BeeperEvent[] BeeperEvents = null!;
            internal AyRegisterWrite[] AyWrites = null!;
            internal BorderEvent[] BorderEvents = null!;
            internal BorderFrame LastCompletedBorderFrame = null!;
            internal UlaRasterCapture.QuickState UlaRasterState = null!;
            internal AyAudioState? FrameStartAyState;
            internal bool CaptureAudioFramesEnabled;
            internal bool CurrentAudioFrameCaptureValid;
            internal int FloatingBusDisplayStartAdjustTStates;
            internal int FloatingBusSampleAdjustTStates;
            internal AsicBusLatch Plus3BusLatch;
            internal Plus3DiskController.CommandState? Plus3Drive;
            internal Plus3DiskController.MountedDriveState? MountedPlus3Drive;
            internal DskImage? Plus3Image;
            internal string? Plus3DiskName;
            internal PlusDInterface.State? PlusD;
            internal ReadOnlyMemory<byte> PlusDFirmware;
            internal MgtImage? PlusDImage;
            internal string? PlusDDiskName;
            internal int TStatesUntilNextInterrupt;
            internal bool RealignInterruptPhaseAfterNextAccept;
            internal ulong? InterruptPulseEndTStates;
            internal TapeTransportController.QuickState TapeTransportState = null!;
            internal TapeActivityTracker.QuickState TapeActivityState = null!;
            internal RzxPlaybackSession? RzxPlayback;
            internal RzxPlaybackSession.QuickState? RzxPlaybackState;
            internal MountedLoadContinuationController.QuickState MountedLoadContinuationState = null!;

            internal QuickState(DateTime capturedAtUtc, SpectrumMachineModel model, ushort programCounter)
            {
                CapturedAtUtc = capturedAtUtc;
                MachineModel = model;
                ProgramCounter = programCounter;
            }

            public DateTime CapturedAtUtc { get; }
            public SpectrumMachineModel MachineModel { get; }
            public ushort ProgramCounter { get; }
        }

        public QuickState CaptureQuickState()
        {

            var state = new QuickState(DateTime.UtcNow, MachineModel, cpu.Regs.PC)
            {
                CpuState = cpu.CaptureQuickState(),
                AyState = ay.CaptureQuickState(),
                RamBanks = CloneRamBanks(ramBanks),
                KeyboardMatrix = (byte[])keyboardMatrix.Clone(),
                KeyboardRowScanCounts = (ulong[])keyboardRowScanCounts.Clone(),
                Model = MachineModel,
                AyHardwareEnabled = ayHardwareEnabled,
                MouseState = kempstonMouse,
                MouseType = MouseType,
                AmxState = amxMouse.Capture(),
                PagedRamBank = PagedRamBank,
                CurrentRomBank = CurrentRomBank,
                PagingLocked = PagingLocked,
                ScreenBank = ScreenBank,
                BorderColor = BorderColor,
                FrameCount = FrameCount,
                Last7ffdValue = memoryPaging.Last7ffdValue,
                Last1ffdValue = memoryPaging.Last1ffdValue,
                Uses48kMemoryMap = memoryPaging.Uses48KMemoryMap,
                FrameTStates = frameTStates,
                LastAyRegister = lastAyRegister,
                SpeakerHigh = speakerHigh,
                MicHigh = micHigh,
                SpeakerEdge = SpeakerEdge,
                FrameStartSpeakerHigh = frameStartSpeakerHigh,
                FrameStartTStates = frameStartTStates,
                FrameStartBorderColor = frameStartBorderColor,
                CurrentFrameExecutedTStates = currentFrameExecutedTStates,
                LastAudioFrameTStates = lastAudioFrameTStates,
                BeeperEvents = beeperEvents.ToArray(),
                AyWrites = ayWrites.ToArray(),
                BorderEvents = borderEvents.ToArray(),
                LastCompletedBorderFrame = lastCompletedBorderFrame.Copy(),
                UlaRasterState = ulaRaster.CaptureQuickState(),
                FrameStartAyState = frameStartAyState == null
                    ? null
                    : new AyAudioState(frameStartAyState.GetRegistersCopy()),
                CaptureAudioFramesEnabled = captureAudioFramesEnabled,
                CurrentAudioFrameCaptureValid = currentAudioFrameCaptureValid,
                FloatingBusDisplayStartAdjustTStates = floatingBusDisplayStartAdjustTStates,
                FloatingBusSampleAdjustTStates = floatingBusSampleAdjustTStates,
                Plus3BusLatch = plus3BusLatch,
                Plus3Drive = RomSet.HasPlus3DiskDrive ? diskController.CaptureCommands() : null,
                MountedPlus3Drive = diskController.CaptureMountedDrive(),
                Plus3Image = diskController.Image,
                Plus3DiskName = MountedDiskName,
                PlusD = plusD?.Capture(),
                PlusDFirmware = plusD?.Firmware ?? default,
                PlusDImage = plusD?.Disk,
                PlusDDiskName = MountedPlusDDiskName,
                TStatesUntilNextInterrupt = tStatesUntilNextInterrupt,
                RealignInterruptPhaseAfterNextAccept = realignInterruptPhaseAfterNextAccept,
                InterruptPulseEndTStates = interruptPulseEndTStates,
                TapeTransportState = tapeTransport.CaptureQuickState(),
                TapeActivityState = tapeActivity.CaptureQuickState(),
                RzxPlayback = rzxPlayback,
                RzxPlaybackState = rzxPlayback?.CaptureQuickState(),
                MountedLoadContinuationState = mountedLoadContinuation.CaptureQuickState()
            };

            return state;
        }

        public void RestoreQuickState(QuickState state, DskImage? disk = null,
            ReadOnlyMemory<byte> plusDFirmware = default, MgtImage? plusDDisk = null)
        {
            ArgumentNullException.ThrowIfNull(state);
            disk ??= state.Plus3Image;
            ValidateQuickStateDrive(state.Plus3Drive, state.MountedPlus3Drive, disk, state.CpuState.TStates);
            plusDFirmware = plusDFirmware.IsEmpty ? state.PlusDFirmware : plusDFirmware;
            plusDDisk ??= state.PlusDImage;
            ValidateQuickStatePlusD(state.PlusD, plusDFirmware.Span, plusDDisk);
            ValidateQuickState(state);

            ClearLogs();
            ClearDebugHistory();
            for (int bank = 0; bank < ramBanks.Length; bank++)
                Buffer.BlockCopy(state.RamBanks[bank], 0, ramBanks[bank], 0, ramBanks[bank].Length);
            Buffer.BlockCopy(state.KeyboardMatrix, 0, keyboardMatrix, 0, keyboardMatrix.Length);
            Array.Copy(state.KeyboardRowScanCounts, keyboardRowScanCounts, keyboardRowScanCounts.Length);

            MachineModel = state.Model;
            ayHardwareEnabled = state.AyHardwareEnabled;
            kempstonMouse = state.MouseState;
            amxMouse.Restore(state.AmxState);
            RestoreMouseType(state.MouseType);
            PagedRamBank = state.PagedRamBank;
            CurrentRomBank = state.CurrentRomBank;
            PagingLocked = state.PagingLocked;
            ScreenBank = state.ScreenBank;
            BorderColor = state.BorderColor;
            FrameCount = state.FrameCount;
            memoryPaging.Last7ffdValue = state.Last7ffdValue;
            memoryPaging.Last1ffdValue = state.Last1ffdValue;
            memoryPaging.Uses48KMemoryMap = state.Uses48kMemoryMap;
            frameTStates = state.FrameTStates;
            lastAyRegister = state.LastAyRegister;
            speakerHigh = state.SpeakerHigh;
            micHigh = state.MicHigh;
            SpeakerEdge = state.SpeakerEdge;
            frameStartSpeakerHigh = state.FrameStartSpeakerHigh;
            frameStartTStates = state.FrameStartTStates;
            frameStartBorderColor = state.FrameStartBorderColor;
            currentFrameExecutedTStates = state.CurrentFrameExecutedTStates;
            lastAudioFrameTStates = state.LastAudioFrameTStates;
            captureAudioFramesEnabled = state.CaptureAudioFramesEnabled;
            currentAudioFrameCaptureValid = state.CurrentAudioFrameCaptureValid;
            floatingBusDisplayStartAdjustTStates = state.FloatingBusDisplayStartAdjustTStates;
            floatingBusSampleAdjustTStates = state.FloatingBusSampleAdjustTStates;
            plus3BusLatch = state.Plus3BusLatch;
            tStatesUntilNextInterrupt = state.TStatesUntilNextInterrupt;
            realignInterruptPhaseAfterNextAccept = state.RealignInterruptPhaseAfterNextAccept;
            interruptPulseEndTStates = state.InterruptPulseEndTStates;

            cpu.RestoreQuickState(state.CpuState);
            ay.RestoreQuickState(state.AyState);
            ulaRaster.Reset(TimingProfile);
            ulaRaster.RestoreQuickState(state.UlaRasterState);
            RestoreFrameCaptureState(state);
            RestoreMediaState(state);
            if (state.PlusD is { } plusDState)
            {
                AttachPlusD(plusDFirmware.Span);
                plusD!.Insert(plusDDisk, Path.GetFileName(plusDDisk?.SourcePath) ??
                    (plusDDisk == null ? null : state.PlusDDiskName ?? "+D disk"));
                plusD.Restore(plusDState);
            }
            else if (plusD != null)
            {
                plusD = null;
                cpu.BeforeOpcodeFetch = null;
            }
            if (state.Plus3Drive is { } drive)
            {
                diskController.SetDisk(disk);
                diskController.RestoreCommands(drive);
                if (state.MountedPlus3Drive is { } mounted)
                    diskController.RestoreMountedDrive(mounted);
                MountedDiskName = disk == null ? null : DiskDisplayName(disk, state.Plus3DiskName);
            }
            RestoreMountedLoadContinuation(state);
        }

        private void ValidateQuickStatePlusD(PlusDInterface.State? state, ReadOnlySpan<byte> firmware, MgtImage? disk)
        {
            if (state != null)
            {
                if (MemoryPagingModel == SpectrumMemoryPagingModel.Plus2APlus3)
                    throw new InvalidDataException("The Quick State +D interface does not match the machine profile.");
                PlusDInterface.Validate(state, firmware, disk);
            }
            else if (!firmware.IsEmpty || disk != null)
                throw new InvalidDataException("The Quick State does not contain a +D interface.");
        }

        private void ValidateQuickStateDrive(Plus3DiskController.CommandState? state,
            Plus3DiskController.MountedDriveState? mounted, DskImage? disk, ulong now)
        {
            if ((state != null) != RomSet.HasPlus3DiskDrive)
                throw new InvalidOperationException("The Quick State does not match the current +3 drive configuration.");
            if ((mounted == null) != (disk == null) || (mounted != null && state == null))
                throw new InvalidDataException("The Quick State requires its original mounted disk image.");
            if (mounted != null)
            {
                if (mounted.Transfer.Length != 0 && (state!.Command.Length != 0 || state.Result.Length == 0))
                    throw new InvalidDataException("The Quick State disk command does not match its pending transfer.");
                Plus3DiskController.ValidateMountedDrive(mounted, disk!, now);
            }
        }

        private static string DiskDisplayName(DskImage disk, string? fallback) =>
            Path.GetFileName(disk.SourcePath) ?? fallback ?? "+3 disk";

        private void RestoreFrameCaptureState(QuickState state)
        {
            beeperEvents.Clear();
            beeperEvents.AddRange(state.BeeperEvents);
            ayWrites.Clear();
            ayWrites.AddRange(state.AyWrites);
            borderEvents.Clear();
            borderEvents.AddRange(state.BorderEvents);
            lastCompletedBorderFrame = state.LastCompletedBorderFrame.Copy();
            frameStartAyState = state.FrameStartAyState == null
                ? null
                : new AyAudioState(state.FrameStartAyState.GetRegistersCopy());
            completedAudioFrames.Clear();
        }

        private void RestoreMediaState(QuickState state)
        {
            tapeTransport.RestoreQuickState(state.TapeTransportState);
            tapeActivity.RestoreQuickState(state.TapeActivityState);

            rzxPlayback = state.RzxPlayback;
            if (rzxPlayback != null && state.RzxPlaybackState != null)
                rzxPlayback.RestoreQuickState(state.RzxPlaybackState);
        }

        private void RestoreMountedLoadContinuation(QuickState state)
        {
            mountedLoadContinuation.RestoreQuickState(state.MountedLoadContinuationState);
        }

        private static byte[][] CloneRamBanks(byte[][] source)
        {
            var copy = new byte[source.Length][];
            for (int bank = 0; bank < source.Length; bank++)
                copy[bank] = (byte[])source[bank].Clone();
            return copy;
        }

        private static void ValidateQuickState(QuickState state)
        {
            if (state.RamBanks.Length != 8 || state.RamBanks.Any(bank => bank.Length != 16384))
                throw new InvalidOperationException("The quick state RAM layout is invalid.");
            if (state.KeyboardMatrix.Length != 8 || state.KeyboardRowScanCounts.Length != 8)
                throw new InvalidOperationException("The quick state keyboard layout is invalid.");
            if (state.MountedLoadContinuationState == null)
                throw new InvalidOperationException("The quick state loader continuation is invalid.");
        }
    }
}
