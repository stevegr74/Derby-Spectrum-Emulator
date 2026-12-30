namespace Derby
{
    public partial class MainForm
    {
        private bool instantTapeLoading;

        private void LoadTapeFromDialog() => LoadTapeWithPicker((owner, enabled) => LoadTapeDialog.Show(owner, enabled));

        internal void LoadTapeWithPicker(Func<IWin32Window, bool, TapeLoadSelection?> pickTape) =>
            ChooseTapeWithPicker(this, pickTape);

        internal void ChooseTapeWithPicker(Form owner, Func<IWin32Window, bool, TapeLoadSelection?> pickTape,
            Func<Form, string, TapeFileAction?>? chooseAction = null)
        {
            using IDisposable pauseLease = AcquireEmulationPauseLease();
            TapeLoadSelection? selection;
            try
            {
                selection = pickTape(owner, instantTapeLoading);
            }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                MessageBox.Show(owner, $"Could not open the tape picker:\n{ex.Message}",
                    "Tape Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (selection == null)
                return;

            bool hasTape;
            lock (machineLock)
                hasTape = machine.HasTapeInDeck;

            TapeFileAction? action = chooseAction != null && hasTape
                ? chooseAction(owner, Path.GetFileName(selection.Path))
                : TapeFileAction.StartNewGame;
            if (!action.HasValue)
                return;

            if (action == TapeFileAction.StartNewGame)
                instantTapeLoading = selection.InstantLoading;
            OpenTapePath(owner, action.Value, selection.Path);
        }

        private static string StoppedTapeActionLabel(bool hasTape) => hasTape ? "Change Tape" : "Insert Tape";

        private void ChooseTapeFromDialog(Form owner) => ChooseTapeWithPicker(owner,
            (window, enabled) => LoadTapeDialog.Show(window, enabled, chooseTape: true),
            (window, fileName) =>
            {
                using var choice = new TapeFileActionForm(fileName);
                return choice.ShowDialog(window) == DialogResult.OK ? choice.Action : null;
            });

        private void MountStoppedTapeFromDialog()
        {
            using IDisposable pauseLease = AcquireEmulationPauseLease();
            bool hasTape;
            lock (machineLock)
                hasTape = machine.HasTapeInDeck;
            using var dialog = new OpenFileDialog
            {
                Title = StoppedTapeActionLabel(hasTape),
                Filter = "Spectrum tape images (*.tap;*.tzx)|*.tap;*.tzx|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                OpenTapePath(this, TapeFileAction.MountStopped, dialog.FileName);
        }

        private void OpenTapePath(Form owner, TapeFileAction action, string path)
        {
            try
            {
                ClearHostAndSpectrumInputState();
                ApplyTapeFileAction(action, path);
                SuppressSpectrumHostInputForMilliseconds(PostLoadInputSuppressionMilliseconds);
                PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
                if (owner == this)
                    screenBox.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    owner,
                    $"Failed to open tape:\n{ex.Message}",
                    "Tape Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void ApplyTapeFileAction(TapeFileAction action, string path)
        {
            if (action == TapeFileAction.MountStopped)
            {
                MountStoppedTape(path);
                RememberTapePath(path);
                RefreshAfterStoppedTapeInsert();
                return;
            }

            LoadTapeForNewGame(path);
            RememberTapePath(path);
            SetLoadedMediaDisplayName(path);
            ShowMountedTapeTransportFeedback();
            gameLibrary.Value.Remember(path);
        }

        private void RefreshAfterStoppedTapeInsert()
        {
            tapeTransportOverlay.SetObservedState(Tape.TapeTransportState.Stopped, markerStop: false);
            tapeTransportOverlay.Clear();
            UpdateTapeTransportMenuItem();
            UpdateWindowTitle();
        }

        private void LoadTapeForNewGame(string path)
        {
            lock (machineLock)
            {
                // A snapshot may have temporarily selected 48K timing on a 128K ROM set.
                // A new tape boots the machine selected in F3, not the previous session.
                SpectrumMachine newMachine = CreateConfiguredMachineForRomSet(selectedRomSet, selectedRomSet.Model);
                if (Path.GetExtension(path).Equals(".tzx", StringComparison.OrdinalIgnoreCase))
                    Tape.TzxLoader.LoadWithPolicy(newMachine, path, instantTapeLoading);
                else
                    Tape.TapLoader.LoadWithPolicy(newMachine, path, instantTapeLoading);
                machine = newMachine;
            }
            ResetFrameScheduler();
            RecreateAudioPipeline();
            lock (machineLock)
                machine.ClearDebugHistory();
        }

        private void MountStoppedTape(string path)
        {
            string extension = Path.GetExtension(path);
            lock (machineLock)
            {
                if (extension.Equals(".tzx", StringComparison.OrdinalIgnoreCase))
                    Tape.TzxLoader.Mount(machine, path, startStopped: true);
                else if (extension.Equals(".tap", StringComparison.OrdinalIgnoreCase))
                    Tape.TapLoader.Mount(machine, path, startStopped: true);
                else
                    throw new InvalidOperationException("Insert or change tape requires a .tap or .tzx image.");
            }
        }

        private void LoadSnapshotOrRecordingFromDialog()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Load Snapshot or RZX Recording",
                Filter = "Snapshots and recordings (*.sna;*.z80;*.szx;*.rzx)|*.sna;*.z80;*.szx;*.rzx" +
                    "|Snapshots (*.sna;*.z80;*.szx)|*.sna;*.z80;*.szx|Recordings (*.rzx)|*.rzx|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            using IDisposable pauseLease = AcquireEmulationPauseLease();

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;
            OpenSnapshotOrRecordingPath(dialog.FileName);
        }

        private void OpenSnapshotOrRecordingPath(string path)
        {
            try
            {
                LoadSnapshotOrRecording(path);
                SuppressSpectrumHostInputForMilliseconds(PostLoadInputSuppressionMilliseconds);
                PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
                screenBox.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"Failed to open snapshot or recording:\n{ex.Message}",
                    "Snapshot or Recording Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void LoadSnapshotOrRecording(string path)
        {
            ExecuteWithEmulationPaused(() =>
            {
                lock (machineLock)
                {
                    string extension = Path.GetExtension(path).ToLowerInvariant();
                    byte[]? z80 = extension == ".z80" ? File.ReadAllBytes(path) : null;
                    SpectrumRomSet romSet = selectedRomSet;
                    SpectrumMachineModel model = selectedMachineModel;
                    if (z80 != null && romSet.PagingModel != SpectrumMemoryPagingModel.Plus2APlus3 &&
                        Z80SnapshotLoader.TryGetPlus2APlus3Profile(z80, out bool hasDiskDrive))
                    {
                        romSet = hasDiskDrive ? bundledPlus3RomSet : bundledPlus2ARomSet;
                        model = romSet.Model;
                    }

                    SpectrumMachine newMachine = extension == ".szx"
                        ? SzxSnapshotLoader.LoadDesktop(File.ReadAllBytes(path), profile =>
                        {
                            romSet = profile switch
                            {
                                SzxMachineProfile.Spectrum48K => bundled48RomSet,
                                SzxMachineProfile.Spectrum128K => bundled128RomSet,
                                SzxMachineProfile.Plus2 => bundledPlus2RomSet,
                                SzxMachineProfile.Plus2A => bundledPlus2ARomSet,
                                SzxMachineProfile.Plus3 => bundledPlus3RomSet,
                                _ => throw new NotSupportedException("The SZX machine profile is not available.")
                            };
                            model = romSet.Model;
                            return CreateConfiguredMachineForRomSet(romSet, model);
                        })
                        : CreateConfiguredMachineForRomSet(romSet, model);
                    switch (extension)
                    {
                        case ".sna": SnapshotLoader.Load(newMachine, path, model); break;
                        case ".z80": Z80SnapshotLoader.Load(newMachine, z80!, model); break;
                        case ".szx": break; // Loaded using the profile declared by the snapshot.
                        case ".rzx":
                            newMachine = RzxLoader.LoadDesktop(newMachine, path,
                                () => CreateConfiguredMachineForRomSet(bundled48RomSet, SpectrumMachineModel.Spectrum48K));
                            romSet = newMachine.RomSet;
                            model = newMachine.MachineModel;
                            break;
                        default: throw new InvalidOperationException("Select a .sna, .z80 or .szx snapshot, or an .rzx recording.");
                    }
                    ClearHostAndSpectrumInputState();
                    machine = newMachine;
                    selectedRomSet = romSet;
                    selectedMachineModel = model;
                }
                ResetFrameScheduler();
                RecreateAudioPipeline();
                lock (machineLock)
                    machine.ClearDebugHistory();
                SetLoadedMediaDisplayName(path);
            });
            UpdateMachineModelMenuItems();
            gameLibrary.Value.Remember(path);
        }
    }
}
