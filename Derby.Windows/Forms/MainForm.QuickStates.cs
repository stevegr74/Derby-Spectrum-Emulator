using System.Drawing.Drawing2D;
using System.Security.Cryptography;
using Derby.Disk;

namespace Derby
{
    public partial class MainForm
    {
        private void OpenQuickStateManager()
        {
            using IDisposable pauseLease = AcquireEmulationPauseLease();
            using var form = new QuickStateManagerForm(
                index => quickStateSlots[index],
                SaveQuickStateSlot,
                RestoreQuickStateSlot,
                DeleteQuickStateSlot,
                quickSave: quickStateSlots[QuickSaveIndex],
                keep: KeepQuickSave);
            form.ShowDialog(this);
            PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
            screenBox.Focus();
        }

        private void QuickSave()
        {
            using var pause = AcquireEmulationPauseLease();
            SaveQuickStateSlot(QuickSaveIndex);
        }

        private void QuickLoad()
        {
            if (quickStateSlots[QuickSaveIndex] == null)
            {
                ShowQuickStateOverlay("NO QUICK SAVE");
                return;
            }

            using var pause = AcquireEmulationPauseLease();
            if (RestoreQuickStateSlot(QuickSaveIndex))
                PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
        }

        private bool KeepQuickSave(int index)
        {
            if ((uint)index >= QuickSaveIndex || quickStateSlots[QuickSaveIndex] is not { } source)
                return false;

            var copy = QuickStateSlot.FromPersistent(source.PersistentState, source.RomSet,
                source.MediaDisplayName, source.MediaIdentity, (Bitmap)source.Thumbnail.Clone(),
                source.CapturedAtUtc, source.Disk, source.PlusDFirmware);
            return StoreCheckpoint(index, copy);
        }

        private bool StoreCheckpoint(int index, QuickStateSlot candidate)
        {
            var pending = (QuickStateSlot?[])quickStateSlots.Clone();
            pending[index] = candidate;
            try
            {
                quickStateArchiveStore.Save(pending);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                candidate.Dispose();
                ShowQuickStateOverlay("SAVE FAILED");
                return false;
            }

            quickStateSlots[index]?.Dispose();
            quickStateSlots[index] = candidate;
            return true;
        }

        private QuickStateSlot? SaveQuickStateSlot(int index)
        {
            ValidateQuickStateSlotIndex(index);
            SpectrumMachine.QuickState state;
            byte[] persistentState;
            QuickStateDiskReference? disk;
            QuickStateDiskReference? firmware;
            lock (machineLock)
            {
                state = machine.CaptureQuickState();
                persistentState = machine.CapturePersistentState();
                disk = machine.MountedPlus3Disk is { } image
                    ? new(image.SourcePath, machine.MountedDiskName ?? "+3 disk", image.Sha256)
                    : machine.MountedPlusDDisk is { } mgt
                        ? new(mgt.SourcePath, machine.MountedPlusDDiskName ?? "+D disk", mgt.Sha256)
                        : null;
                firmware = machine.PlusDFirmwareSha256 is { } hash
                    ? new(null, "G+DOS ROM", hash)
                    : null;
                presentationState.Publish(machine);
            }

            if (!presentationState.TryCapture(out EmulationPresentationSnapshot presentation))
                throw new InvalidOperationException("The current Spectrum frame is unavailable.");

            var slot = new QuickStateSlot(
                state,
                persistentState,
                selectedRomSet,
                loadedMediaDisplayName,
                loadedMediaIdentity,
                CreateQuickStateThumbnail(presentation), disk, firmware);
            if (index == QuickSaveIndex)
            {
                if (StoreCheckpoint(index, slot))
                    ShowQuickStateOverlay("QUICK SAVED");
                return quickStateSlots[index];
            }
            quickStateSlots[index]?.Dispose();
            quickStateSlots[index] = slot;
            PersistQuickStateArchive();
            ShowQuickStateOverlay($"QUICK STATE {index + 1} SAVED");
            return slot;
        }

        private bool RestoreQuickStateSlot(int index)
        {
            bool plusD = quickStateSlots[index]?.PlusDFirmware != null;
            return TryRestoreQuickStateSlot(index, reference =>
            {
                using var picker = new OpenFileDialog
                {
                    Title = $"Locate Quick State disk: {reference.Name}",
                    Filter = plusD ? "+D disks (*.mgt)|*.mgt" : "+3 disks (*.dsk)|*.dsk",
                    FileName = reference.Name,
                    CheckFileExists = true
                };
                return picker.ShowDialog(ActiveForm ?? this) == DialogResult.OK ? picker.FileName : null;
            }, message => MessageBox.Show(ActiveForm ?? this, message, "Quick State Restore",
                MessageBoxButtons.OK, MessageBoxIcon.Warning), _ =>
            {
                using var picker = new OpenFileDialog
                {
                    Title = "Locate the matching +D G+DOS ROM for this Quick State",
                    Filter = "ROM files (*.rom; *.bin)|*.rom;*.bin|All files (*.*)|*.*",
                    CheckFileExists = true
                };
                return picker.ShowDialog(ActiveForm ?? this) == DialogResult.OK ? picker.FileName : null;
            });
        }

        internal bool TryRestoreQuickStateSlot(int index, Func<QuickStateDiskReference, string?> locate, Action<string> showError,
            Func<QuickStateDiskReference, string?>? locateFirmware = null)
        {
            ValidateQuickStateSlotIndex(index);
            QuickStateSlot? slot = quickStateSlots[index];
            if (slot == null)
                return false;

            DskImage? disk = null;
            MgtImage? plusDDisk = null;
            byte[]? firmware = null;
            string? firmwarePath = null;
            try
            {
                if (slot.PlusDFirmware is { } rom)
                {
                    firmware = rom.Resolve(() =>
                    {
                        if (plusDFirmwareSettings.TryFindMatchingPath(romFolder, rom.Sha256) is { } known)
                            return known;
                        return firmwarePath = locateFirmware?.Invoke(rom);
                    }, PlusDFirmwareSettings.ReadFirmware, HashFirmware, "+D ROM");
                    if (firmware == null)
                        return false;
                }
                if (slot.Disk is { } reference)
                {
                    if (firmware != null)
                        plusDDisk = reference.Resolve(() => locate(reference), MgtImage.Load, image => image.Sha256);
                    else
                        disk = reference.Resolve(() => locate(reference), DskImage.Load, image => image.Sha256);
                    if (disk == null && plusDDisk == null)
                        return false;
                }

                lock (machineLock)
                {
                    // Prepare disk restores off to the side, even when the ROM set stays the same.
                    SpectrumMachine target = disk != null || machine.HasMountedPlus3Disk || firmware != null ||
                        machine.HasPlusD || !SameRomSet(selectedRomSet, slot.RomSet)
                        ? CreateConfiguredMachineForRomSet(slot.RomSet, slot.State?.MachineModel ?? slot.RomSet.Model)
                        : machine;
                    if (slot.State != null)
                        target.RestoreQuickState(slot.State, disk, firmware, plusDDisk);
                    else
                        target.RestorePersistentState(slot.PersistentState, disk, firmware, plusDDisk);
                    machine = target;
                    selectedRomSet = slot.RomSet;
                    selectedMachineModel = machine.MachineModel;
                    selectedMouseType = machine.MouseType;
                    presentationState.Publish(machine);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                InvalidDataException or InvalidOperationException or NotSupportedException)
            {
                showError(exception.Message);
                return false;
            }

            loadedMediaDisplayName = slot.MediaDisplayName;
            loadedMediaIdentity = slot.MediaIdentity;
            ClearPokeSession();
            bool updatedReference = false;
            if (slot.Disk is { } relocated && (disk?.SourcePath ?? plusDDisk?.SourcePath) is { } newPath &&
                newPath != relocated.Path)
            {
                slot.Disk = relocated with { Path = newPath, Name = Path.GetFileName(newPath) };
                updatedReference = true;
            }
            if (slot.PlusDFirmware is { } relocatedRom && firmwarePath != null)
            {
                slot.PlusDFirmware = relocatedRom with { Path = Path.GetFullPath(firmwarePath) };
                updatedReference = true;
            }
            if (updatedReference)
                PersistQuickStateArchive();
            ClearHostAndSpectrumInputState();
            ResetFrameScheduler();
            RecreateAudioPipeline();

            UpdateMachineModelMenuItems();
            ShowMountedTapeTransportFeedback();
            ShowQuickStateOverlay(index == QuickSaveIndex ? "QUICK LOADED" : $"QUICK STATE {index + 1} RESTORED");
            SuppressSpectrumHostInputForMilliseconds(PostLoadInputSuppressionMilliseconds);
            return true;
        }

        private static string HashFirmware(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

        private bool DeleteQuickStateSlot(int index)
        {
            ValidateQuickStateSlotIndex(index);
            QuickStateSlot? slot = quickStateSlots[index];
            if (slot == null)
                return false;

            quickStateSlots[index] = null;
            slot.Dispose();
            PersistQuickStateArchive();
            ShowQuickStateOverlay($"QUICK STATE {index + 1} DELETED");
            return true;
        }

        private static Bitmap CreateQuickStateThumbnail(EmulationPresentationSnapshot snapshot)
        {
            var frameBuffer = new SpectrumFrameBuffer();
            if (snapshot.BorderFrame == null)
                frameBuffer.Render(snapshot.ScreenBankData, snapshot.BorderColor, snapshot.FlashPhase);
            else if (snapshot.UlaFrame != null)
                frameBuffer.Render(snapshot.UlaFrame, snapshot.FlashPhase);
            else
                frameBuffer.Render(snapshot.ScreenBankData, snapshot.BorderFrame, snapshot.FlashPhase);

            using var native = new Bitmap(
                SpectrumFrameBuffer.Width,
                SpectrumFrameBuffer.Height,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            SpectrumRenderer.RenderToBitmap(native, frameBuffer);
            var thumbnail = new Bitmap(160, 120, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using Graphics graphics = Graphics.FromImage(thumbnail);
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(native, new Rectangle(0, 0, thumbnail.Width, thumbnail.Height));
            return thumbnail;
        }

        private static void ValidateQuickStateSlotIndex(int index)
        {
            if ((uint)index >= QuickStateSlotCount)
                throw new ArgumentOutOfRangeException(nameof(index));
        }

        private void LoadQuickStateArchive()
        {
            if (quickStateArchiveLoaded)
                return;

            QuickStateSlot?[] loaded = quickStateArchiveStore.Load(
                QuickStateSlotCount,
                ResolveBundledRomSet);
            for (int index = 0; index < quickStateSlots.Length; index++)
            {
                quickStateSlots[index]?.Dispose();
                quickStateSlots[index] = loaded[index];
            }
            quickStateArchiveLoaded = true;
        }

        private SpectrumRomSet? ResolveBundledRomSet(string name) =>
            new[] { bundled128RomSet, bundled48RomSet, bundledPlus2RomSet, bundledPlus2ARomSet, bundledPlus3RomSet }
                .FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal));

        private void PersistQuickStateArchive()
        {
            if (!quickStateArchiveLoaded)
                return;

            try
            {
                quickStateArchiveStore.Save(quickStateSlots);
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    this,
                    $"The Quick State remains available for this session, but DERBY could not update '{quickStateArchiveStore.Path}'.\n\n{exception.Message}",
                    "Quick State Archive",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
    }
}
