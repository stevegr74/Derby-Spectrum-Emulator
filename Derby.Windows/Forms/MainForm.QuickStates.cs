using System.Drawing.Drawing2D;
using Derby.Disk;

namespace Derby
{
    public partial class MainForm
    {
        private void OpenQuickStateManager()
        {
            using IDisposable pauseLease = AcquireEmulationPauseLease();
            if (machine.HasPlusD)
            {
                MessageBox.Show(this,
                    "Quick State is not yet supported while +D is attached. Reset the machine from the Machine menu to detach +D.",
                    "Quick State Manager", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var form = new QuickStateManagerForm(
                index => quickStateSlots[index],
                SaveQuickStateSlot,
                RestoreQuickStateSlot,
                DeleteQuickStateSlot);
            form.ShowDialog(this);
            PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
            screenBox.Focus();
        }

        private QuickStateSlot SaveQuickStateSlot(int index)
        {
            ValidateQuickStateSlotIndex(index);
            SpectrumMachine.QuickState state;
            byte[] persistentState;
            QuickStateDiskReference? disk;
            lock (machineLock)
            {
                state = machine.CaptureQuickState();
                persistentState = machine.CapturePersistentState();
                disk = machine.MountedPlus3Disk is { } image
                    ? new(image.SourcePath, machine.MountedDiskName ?? "+3 disk", image.Sha256)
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
                CreateQuickStateThumbnail(presentation), disk);
            quickStateSlots[index]?.Dispose();
            quickStateSlots[index] = slot;
            PersistQuickStateArchive();
            ShowQuickStateOverlay($"QUICK STATE {index + 1} SAVED");
            return slot;
        }

        private bool RestoreQuickStateSlot(int index)
        {
            return TryRestoreQuickStateSlot(index, reference =>
            {
                using var picker = new OpenFileDialog
                {
                    Title = $"Locate Quick State disk: {reference.Name}",
                    Filter = "+3 disks (*.dsk)|*.dsk",
                    FileName = reference.Name,
                    CheckFileExists = true
                };
                return picker.ShowDialog(ActiveForm ?? this) == DialogResult.OK ? picker.FileName : null;
            }, message => MessageBox.Show(ActiveForm ?? this, message, "Quick State Restore",
                MessageBoxButtons.OK, MessageBoxIcon.Warning));
        }

        internal bool TryRestoreQuickStateSlot(int index, Func<QuickStateDiskReference, string?> locate, Action<string> showError)
        {
            ValidateQuickStateSlotIndex(index);
            QuickStateSlot? slot = quickStateSlots[index];
            if (slot == null)
                return false;

            DskImage? disk = null;
            try
            {
                if (slot.Disk is { } reference)
                {
                    disk = reference.Resolve(() => locate(reference));
                    if (disk == null)
                        return false;
                }

                lock (machineLock)
                {
                    // Prepare disk restores off to the side, even when the ROM set stays the same.
                    SpectrumMachine target = disk != null || machine.HasMountedPlus3Disk || !SameRomSet(selectedRomSet, slot.RomSet)
                        ? CreateConfiguredMachineForRomSet(slot.RomSet, slot.State?.MachineModel ?? slot.RomSet.Model)
                        : machine;
                    if (slot.State != null)
                        target.RestoreQuickState(slot.State, disk);
                    else
                        target.RestorePersistentState(slot.PersistentState, disk);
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
            pokeApplications.Clear();
            if (slot.Disk is { } relocated && disk?.SourcePath is { } newPath && newPath != relocated.Path)
            {
                slot.Disk = relocated with { Path = newPath, Name = Path.GetFileName(newPath) };
                PersistQuickStateArchive();
            }
            ClearHostAndSpectrumInputState();
            ResetFrameScheduler();
            RecreateAudioPipeline();

            UpdateMachineModelMenuItems();
            ShowMountedTapeTransportFeedback();
            ShowQuickStateOverlay($"QUICK STATE {index + 1} RESTORED");
            SuppressSpectrumHostInputForMilliseconds(PostLoadInputSuppressionMilliseconds);
            return true;
        }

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
