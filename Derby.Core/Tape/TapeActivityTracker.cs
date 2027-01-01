using System.Numerics;

namespace Derby.Tape
{
    internal sealed class TapeActivityTracker
    {
        internal sealed record QuickState(
            ulong PortReadCount,
            ulong PortReadCountAtFrameStart,
            ulong KeyboardOnlyPortReadCount,
            ulong KeyboardOnlyPortReadCountAtFrameStart,
            bool LoaderActivityObserved,
            int HandoffFrames,
            bool AutoPausedAtHandoff,
            bool AwaitingPostResumeHandoff,
            bool AwaitingProtectedLoaderRead,
            int AutomaticResumeReads,
            int BasicInkeyReadsThisFrame = 0,
            int KeyBitReadsThisFrame = 0,
            byte KeyRowsThisFrame = 0);

        public ulong PortReadCount { get; set; }
        public ulong PortReadCountAtFrameStart { get; set; }
        public ulong KeyboardOnlyPortReadCount { get; set; }
        public ulong KeyboardOnlyPortReadCountAtFrameStart { get; set; }
        public bool LoaderActivityObserved { get; set; }
        public int HandoffFrames { get; set; }
        public bool AutoPausedAtHandoff { get; set; }
        public bool AwaitingPostResumeHandoff { get; set; }
        public bool AwaitingProtectedLoaderRead { get; set; }
        public int AutomaticResumeReads { get; set; }

        private int basicInkeyReadsThisFrame;
        private int keyBitReadsThisFrame;
        private byte keyRowsThisFrame;

        public void RecordPortRead(bool keyboardOnly, bool basicInkeyRead = false, byte selectedRow = 0)
        {
            PortReadCount++;
            if (!keyboardOnly && BitOperations.IsPow2((uint)selectedRow))
            {
                keyBitReadsThisFrame++;
                keyRowsThisFrame |= selectedRow;
            }
            if (keyboardOnly)
            {
                KeyboardOnlyPortReadCount++;
                if (basicInkeyRead)
                    basicInkeyReadsThisFrame++;
            }
        }

        public void ObserveLoaderActivity(bool succeeded = true)
        {
            LoaderActivityObserved = true;
            // A failed ROM read can return to RAM to retry the next record.
            // Do not rewind the pilot on every retry after automatic resume.
            if (!succeeded)
                AwaitingPostResumeHandoff = false;
        }

        public bool TryAutomaticallyResume(
            MountedTape? tape,
            bool isRecognizedRomTapeRead,
            ulong sampleTStates,
            int requiredReadCount,
            bool isEarSensitiveRead = false)
        {
            if (tape == null ||
                !AutoPausedAtHandoff ||
                !tape.IsPlaybackPaused ||
                tape.IsPausedByStopMarker)
            {
                AutomaticResumeReads = 0;
                return false;
            }

            bool recognizedResumeRead = isRecognizedRomTapeRead ||
                                        (AwaitingProtectedLoaderRead && isEarSensitiveRead);
            if (!recognizedResumeRead)
            {
                AutomaticResumeReads = 0;
                return false;
            }

            AutomaticResumeReads++;
            if (AutomaticResumeReads < requiredReadCount)
                return false;

            bool resumingProtectedLoader = AwaitingProtectedLoaderRead;
            bool resumed = tape.ResumePlayback(sampleTStates);
            Reset();
            AwaitingPostResumeHandoff = resumed && !resumingProtectedLoader;
            return resumed;
        }

        public bool TryAutomaticallyStop(
            MountedTape? tape,
            bool cpuIsHalted,
            ushort programCounter,
            bool isRecognizedRomWait,
            bool hasPendingContinuation,
            ulong currentTStates,
            int activityReadsPerFrame,
            int requiredHandoffFrames,
            bool processingBasicStage = false)
        {
            ulong readsThisFrame = PortReadCount - PortReadCountAtFrameStart;
            PortReadCountAtFrameStart = PortReadCount;
            ulong keyboardOnlyReadsThisFrame =
                KeyboardOnlyPortReadCount - KeyboardOnlyPortReadCountAtFrameStart;
            KeyboardOnlyPortReadCountAtFrameStart = KeyboardOnlyPortReadCount;
            ulong earSensitiveReadsThisFrame = readsThisFrame >= keyboardOnlyReadsThisFrame
                ? readsThisFrame - keyboardOnlyReadsThisFrame
                : 0;
            int basicInkeyReads = basicInkeyReadsThisFrame;
            basicInkeyReadsThisFrame = 0;
            // An interrupt-driven menu may check each row only once a frame.
            // Accept that rate only on a new file's pilot, never during data.
            // In a gap, keep the stronger repeated-scan requirement.
            int rowCount = BitOperations.PopCount(keyRowsThisFrame);
            bool repeatedKeyScan = rowCount >= 2 &&
                earSensitiveReadsThisFrame == (ulong)keyBitReadsThisFrame &&
                (tape?.IsNextFilePilot == true ||
                 (tape?.IsBetweenStandardRecords == true && keyBitReadsThisFrame >= 2 * rowCount));
            keyBitReadsThisFrame = 0;
            keyRowsThisFrame = 0;

            // Let authored stop markers and the silence after the last consumed
            // record finish without inserting another automatic stop.
            if (tape == null || tape.IsPlaybackPaused || tape.HasCompletedPlayback ||
                tape.IsInSilenceBeforeStopMarker || tape.IsInTrailingSilenceAfterFinalDataBlock)
            {
                LoaderActivityObserved = false;
                HandoffFrames = 0;
                return false;
            }

            if (tape.IsAtProtectedSynchronizationPreamble &&
                earSensitiveReadsThisFrame == 0)
            {
                bool held = tape.PausePlaybackAtCurrentBlockStart(currentTStates);
                if (held)
                {
                    AutoPausedAtHandoff = true;
                    AwaitingPostResumeHandoff = false;
                    AwaitingProtectedLoaderRead = true;
                    AutomaticResumeReads = 0;
                    HandoffFrames = 0;
                }

                return held;
            }

            if (earSensitiveReadsThisFrame > (ulong)activityReadsPerFrame)
            {
                LoaderActivityObserved = true;
                HandoffFrames = 0;
                return false;
            }

            bool sustainedKeyboardOnlyWait = repeatedKeyScan ||
                keyboardOnlyReadsThisFrame > (ulong)activityReadsPerFrame &&
                earSensitiveReadsThisFrame <= (ulong)activityReadsPerFrame;
            // An ordinary ROM interrupt scan is not evidence of a BASIC wait.
            // Require repeated INKEY$ scans with no reads from a tape routine.
            bool basicInkeyWait = basicInkeyReads > 1 &&
                earSensitiveReadsThisFrame == 0 && tape.IsAtUnclaimedRomRecord;
            bool lowRateHaltLoop =
                cpuIsHalted &&
                readsThisFrame <= (ulong)activityReadsPerFrame;
            // A loader can run a short RAM routine between ROM records. On the
            // next leader, quiet RAM execution alone does not mean it is finished.
            bool postResumeRamHandoff =
                AwaitingPostResumeHandoff &&
                programCounter >= 0x4000 &&
                earSensitiveReadsThisFrame <= (ulong)activityReadsPerFrame &&
                (!tape.IsInLeaderAfterCompletedRomRecord || sustainedKeyboardOnlyWait || lowRateHaltLoop);
            // A BASIC USR may never return when the game hands control to a
            // keyboard prompt. Hold the final record before its signal starts.
            bool finalRecordKeyboardWait =
                tape.IsInPrePlaybackPauseBeforeFinalRomBlock &&
                lowRateHaltLoop &&
                keyboardOnlyReadsThisFrame != 0 &&
                earSensitiveReadsThisFrame == 0 &&
                programCounter >= 0x4000;
            // An autorun BASIC stage can spend longer than a pilot preparing its
            // next LOAD. Cue the header until the ROM starts reading again.
            bool basicProcessing = processingBasicStage && earSensitiveReadsThisFrame == 0;
            bool loaderHasRelinquishedTape =
                ((LoaderActivityObserved &&
                  (basicInkeyWait || basicProcessing ||
                   ((sustainedKeyboardOnlyWait || lowRateHaltLoop) &&
                    (programCounter >= 0x4000 || isRecognizedRomWait)))) ||
                 postResumeRamHandoff) &&
                tape.IsActivelyDrivingEarLine &&
                (!hasPendingContinuation || finalRecordKeyboardWait);
            if (!loaderHasRelinquishedTape)
            {
                // Game loops often interleave keyboard polling with several frames of
                // music or animation. Preserve positive keyboard-wait evidence across
                // frames with no tape reads, but cancel it as soon as EAR is sampled.
                if (earSensitiveReadsThisFrame != 0 && !AwaitingPostResumeHandoff)
                    HandoffFrames = 0;
                return false;
            }

            HandoffFrames++;
            int effectiveRequiredFrames = isRecognizedRomWait ? 1 : requiredHandoffFrames;
            if (HandoffFrames < effectiveRequiredFrames)
                return false;

            bool rewindUnclaimedRecord = isRecognizedRomWait || basicInkeyWait || basicProcessing || AwaitingPostResumeHandoff;
            bool stopped = rewindUnclaimedRecord
                ? tape.PausePlaybackAtCurrentBlockStart(currentTStates)
                : tape.PausePlayback(currentTStates);
            if (stopped)
            {
                AutoPausedAtHandoff = true;
                AwaitingPostResumeHandoff = false;
                AutomaticResumeReads = 0;
            }

            HandoffFrames = 0;
            return stopped;
        }

        public void Reset()
        {
            PortReadCount = 0;
            PortReadCountAtFrameStart = 0;
            KeyboardOnlyPortReadCount = 0;
            KeyboardOnlyPortReadCountAtFrameStart = 0;
            LoaderActivityObserved = false;
            HandoffFrames = 0;
            AutoPausedAtHandoff = false;
            AwaitingPostResumeHandoff = false;
            AwaitingProtectedLoaderRead = false;
            AutomaticResumeReads = 0;
            basicInkeyReadsThisFrame = 0;
            keyBitReadsThisFrame = 0;
            keyRowsThisFrame = 0;
        }

        public QuickState CaptureQuickState() => new QuickState(
            PortReadCount,
            PortReadCountAtFrameStart,
            KeyboardOnlyPortReadCount,
            KeyboardOnlyPortReadCountAtFrameStart,
            LoaderActivityObserved,
            HandoffFrames,
            AutoPausedAtHandoff,
            AwaitingPostResumeHandoff,
            AwaitingProtectedLoaderRead,
            AutomaticResumeReads,
            basicInkeyReadsThisFrame,
            keyBitReadsThisFrame,
            keyRowsThisFrame);

        public void RestoreQuickState(QuickState state)
        {
            PortReadCount = state.PortReadCount;
            PortReadCountAtFrameStart = state.PortReadCountAtFrameStart;
            KeyboardOnlyPortReadCount = state.KeyboardOnlyPortReadCount;
            KeyboardOnlyPortReadCountAtFrameStart = state.KeyboardOnlyPortReadCountAtFrameStart;
            LoaderActivityObserved = state.LoaderActivityObserved;
            HandoffFrames = state.HandoffFrames;
            AutoPausedAtHandoff = state.AutoPausedAtHandoff;
            AwaitingPostResumeHandoff = state.AwaitingPostResumeHandoff;
            AwaitingProtectedLoaderRead = state.AwaitingProtectedLoaderRead;
            AutomaticResumeReads = state.AutomaticResumeReads;
            basicInkeyReadsThisFrame = state.BasicInkeyReadsThisFrame;
            keyBitReadsThisFrame = state.KeyBitReadsThisFrame;
            keyRowsThisFrame = state.KeyRowsThisFrame;
        }
    }
}
