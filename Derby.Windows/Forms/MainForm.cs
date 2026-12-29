using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Derby.Audio;
using Derby.Debugging;
using Derby.Pokes;
using Derby.Tape;
using Derby.Z80;

namespace Derby
{
    public partial class MainForm : Form
    {
        private static readonly bool LogUnimplementedOpcodes = false;
        private static readonly bool LogPagingWrites = false;
        private static readonly bool EnableInputDiagnostics = false;
        private static readonly bool EnablePerformanceDiagnostics = false;
        private const int InputPollingSliceMilliseconds = 1;
        private const int TurboTapeLoadFactor = 8;
        private const int ProtectedStreamTurboTapeLoadFactor = 2;
        private const int MinTurboTapeLoadFactor = 1;
        private const double TurboTickSlowThresholdMilliseconds = 12.0;
        private const double TurboTickRecoverThresholdMilliseconds = 6.0;
        private const int PostLoadInputSuppressionMilliseconds = 250;
        private const string ApplicationTitle = "DERBY";
        private const int MaximumMediaTitleLength = 48;
        private const int MaximumTapeTitleLength = 32;
        private const int QuickSaveIndex = 8;
        private const int QuickStateSlotCount = QuickSaveIndex + 1;

        private int framesRenderedThisSecond;
        private int displayedFps;
        private long lastStatsTicks;
        private readonly System.Diagnostics.Stopwatch frameClock = System.Diagnostics.Stopwatch.StartNew();
        private long lastSchedulerTicks;
        private long lastPresentedVersion;
        private long presentationNotBefore;
        private bool notificationPending;
        private volatile bool useCompositionPacing;
        private DxgiFramePresenter? nativePresenter;
        private PreparedPresentation? preparedPresentation;
        private int presentationQueued;
        private EmulationCycleBudget emulationCycleBudget;
        private int currentTurboTapeLoadFactor = TurboTapeLoadFactor;
        private const int MaxCatchUpFramesPerTick = 2;
        private readonly TurboPreviewPacer turboPreviewPacer =
            new(System.Diagnostics.Stopwatch.Frequency / 50);
        private readonly Bitmap screenBitmap = new Bitmap(SpectrumMachine.ScreenWidth, SpectrumMachine.ScreenHeight, PixelFormat.Format32bppArgb);
        private readonly Bitmap enhanced2xBitmap = new Bitmap(SpectrumMachine.ScreenWidth * 2, SpectrumMachine.ScreenHeight * 2, PixelFormat.Format32bppArgb);
        private readonly Bitmap enhanced3xBitmap = new Bitmap(SpectrumMachine.ScreenWidth * 3, SpectrumMachine.ScreenHeight * 3, PixelFormat.Format32bppArgb);
        private readonly SpectrumFrameBuffer presentationFrameBuffer = new SpectrumFrameBuffer();
        private readonly SpectrumFrameBuffer softColourFrameBuffer = SpectrumDisplayPalettes.CreateSoftColourFrameBuffer();
        private readonly ToolStripMenuItem originalPaletteMenuItem = new("Original") { Checked = true };
        private readonly ToolStripMenuItem softColourPaletteMenuItem = new("Soft Colour");
        private readonly System.Windows.Forms.Timer frameTimer = new System.Windows.Forms.Timer { Interval = 1 };
        private readonly System.Windows.Forms.Timer presentationRetryTimer = new() { Interval = 8 };
        private readonly PresentationPictureBox screenBox = new()
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Black,
            SizeMode = PictureBoxSizeMode.CenterImage,
            TabStop = true
        };
        private readonly ContextMenuStrip displayContextMenu = new ContextMenuStrip();
        private readonly ToolStripMenuItem nativeDisplayMenuItem = new ToolStripMenuItem("1x Native");
        private readonly ToolStripMenuItem enhanced2xDisplayMenuItem = new ToolStripMenuItem("2x Enhanced");
        private readonly ToolStripMenuItem enhanced3xDisplayMenuItem = new ToolStripMenuItem("3x Enhanced");
        private readonly Dictionary<SpectrumDisplayFilter, ToolStripMenuItem> displayFilterItems = new();
        private readonly ToolStripMenuItem machineMenuItem = new ToolStripMenuItem("F3 - Machine");
        private readonly ToolStripMenuItem statusOverlayMenuItem = new ToolStripMenuItem("F2 - Status Overlay");
        private readonly ToolStripMenuItem tapeTransportMenuItem = new();
        private readonly ToolStripMenuItem stoppedTapeMenuItem = new();
        private readonly ToolStripMenuItem disassemblerMenuItem = new ToolStripMenuItem("F11 - Debugger / Disassembler");
        private readonly ToolStripMenuItem quickStateManagerMenuItem = new ToolStripMenuItem("F10 - Quick State Manager");
        private readonly ToolStripMenuItem joystickMenuItem = new ToolStripMenuItem("Joystick");
        private readonly ToolStripMenuItem pokeManagerMenuItem = new ToolStripMenuItem("Poke Manager");

        private readonly string romFolder;
        private SpectrumRomSet bundled128RomSet = null!;
        private SpectrumRomSet bundled48RomSet = null!;
        private SpectrumRomSet bundledPlus2RomSet = null!;
        private SpectrumRomSet bundledPlus2ARomSet = null!;
        private SpectrumRomSet bundledPlus3RomSet = null!;
        private SpectrumRomSet selectedRomSet = null!;
        private readonly EmulationSession emulationSession;
        private SpectrumMachine machine
        {
            get => emulationSession.Machine;
            set => emulationSession.Machine = value;
        }
        private object machineLock => emulationSession.MachineSyncRoot;
        private EmulationLoopController emulationLoop => emulationSession.Loop;
        private AudioPipeline audioPipeline
        {
            get => emulationSession.AudioPipeline;
            set => emulationSession.AudioPipeline = value;
        }
        internal SpectrumMachine MachineForTesting => emulationSession.Machine;
        private readonly object inputStateLock = new();
        private object audioPipelineLock => emulationSession.AudioSyncRoot;
        private readonly Queue<SpectrumHostKeyEvent> pendingSpectrumHostKeyEvents = new();
        private readonly SpectrumKeyboardInputController keyboardInputController = new();
        private readonly IHostJoystickSource joystickSource = HostJoystickSourceFactory.Create();
        private readonly JoystickSettingsStore joystickSettingsStore = new();
        private readonly HostJoystickInputController joystickInputController;
        private HostJoystickSettings joystickSettings;
        private bool pendingJoystickReset;
        private long nextJoystickPollTicks;
        private long nextJoystickDeviceRefreshTicks;
        private IReadOnlyList<HostJoystickDevice> polledJoystickDevices = Array.Empty<HostJoystickDevice>();
        private SpectrumKeyboardMessageFilter? keyboardMessageFilter;
        private readonly DebuggerExecutionController debuggerExecutionController = new();
        private int debuggerStopNotificationQueued;
        private Exception? emulationLoopFailure;
        private string? emulationLoopFailureReportPath;
        private ulong inputEmulatedTStates;
        private readonly object inputDiagnosticsLock = new();
        private StreamWriter? inputDiagnosticsWriter;
        private string? inputDiagnosticsPath;
        private readonly object performanceDiagnosticsLock = new();
        private StreamWriter? performanceDiagnosticsWriter;
        private long lastPerformanceStatsTicks;
        private int performanceTickCount;
        private int performancePresentedFrames;
        private int performanceCompletedFrames;
        private double performanceExecuteSliceMilliseconds;
        private double performanceAudioSubmitMilliseconds;
        private double performanceRenderMilliseconds;
        private double performancePresentMilliseconds;
        private readonly TapeTurboPlaybackPolicy tapeTurboPlaybackPolicy = new();
        private readonly EmulationPresentationState presentationState = new();
        private long suppressSpectrumHostInputUntilTicks;
        private SpectrumDisplayMode displayMode = SpectrumDisplayMode.Enhanced2x;
        private SpectrumDisplayFilter displayFilter;
        private SpectrumMachineModel selectedMachineModel = SpectrumMachineModel.Spectrum128K;
        private bool isStatusOverlayVisible;
        private readonly TapeTransportOverlay tapeTransportOverlay = new();
        private readonly QuickStateFeedbackOverlay quickStateFeedbackOverlay = new();
        private readonly QuickStateSlot?[] quickStateSlots = new QuickStateSlot?[QuickStateSlotCount];
        private readonly QuickStateArchiveStore quickStateArchiveStore;
        private bool quickStateArchiveLoaded;
        private string? loadedMediaDisplayName;
        private PokeMediaIdentity? loadedMediaIdentity;
        private readonly Stack<PokeApplication> pokeApplications = new();
        private EmulatorHelpForm? helpForm;
        private IDisposable? helpPauseLease;
        private DisassemblerForm? disassemblerForm;
        private IDisposable? disassemblerPauseLease;

        public MainForm() : this(new QuickStateArchiveStore())
        {
        }

        internal MainForm(QuickStateArchiveStore quickStateArchiveStore, GameLibrary? library = null)
        {
            gameLibrary = new(() => library ?? new GameLibrary());
            this.quickStateArchiveStore = quickStateArchiveStore ??
                throw new ArgumentNullException(nameof(quickStateArchiveStore));
            Text = ApplicationTitle;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Controls.Add(screenBox);
            Shown += (_, _) => LoadQuickStateArchive();
            Shown += (_, _) => UpdateCompositionOutput();
            Shown += (_, _) => TryEnableFramePresenter();
            screenBox.HandleDestroyed += (_, _) => ReleaseFramePresenter();
            LocationChanged += (_, _) => UpdateCompositionOutput();

            romFolder = Path.Combine(AppContext.BaseDirectory, "ROMs");
            bundled128RomSet = SpectrumRomSet.Bundled128K(romFolder);
            bundled48RomSet = SpectrumRomSet.Bundled48K(romFolder);
            bundledPlus2RomSet = SpectrumRomSet.BundledPlus2(romFolder);
            bundledPlus2ARomSet = SpectrumRomSet.BundledPlus2A(romFolder);
            bundledPlus3RomSet = SpectrumRomSet.BundledPlus3(romFolder);
            selectedRomSet = bundled128RomSet;
            emulationSession = new EmulationSession(CreateConfiguredMachine(), CreateAudioPipeline());
            joystickSettings = joystickSettingsStore.Load();
            joystickInputController = new HostJoystickInputController(joystickSource);
            InitializeDisplayModeSelector();
            ApplyDisplayMode(SpectrumDisplayMode.Enhanced2x);

            InitializeKeyboard();
            InitializeInputDiagnostics();
            InitializePerformanceDiagnostics();
            long now = frameClock.ElapsedTicks;
            lastSchedulerTicks = now;
            emulationCycleBudget.Reset();
            PublishPresentationState();
            emulationLoop.Start(EmulationLoop);
            frameTimer.Tick += FrameTimer_Tick;
            presentationRetryTimer.Tick += (_, _) =>
            {
                if (preparedPresentation is { } waiting)
                    SubmitPresentation(waiting, frameClock.ElapsedTicks);
                else
                    presentationRetryTimer.Stop();
            };
            frameTimer.Start();
            lastStatsTicks = now;
            lastPerformanceStatsTicks = now;
            Console.WriteLine("=== Emulator started - ROM loaded - CPU Reset ===");
        }

        private static AudioPipeline CreateAudioPipeline()
        {
            try
            {
                return new AudioPipeline(new WaveOutAudioOutput());
            }
            catch
            {
                return new AudioPipeline(new NullAudioOutput(44100));
            }
        }

        private void InitializeDisplayModeSelector()
        {
            displayContextMenu.Items.Add("F1 - Help", null, (_, _) => ToggleHelpWindow());
            displayContextMenu.Items.Add(new ToolStripSeparator());

            statusOverlayMenuItem.Click += (_, _) => ToggleStatusOverlay();
            displayContextMenu.Items.Add(statusOverlayMenuItem);

            InitializeMachineMenu();
            displayContextMenu.Items.Add(machineMenuItem);

            var displayMenuItem = new ToolStripMenuItem("F4 - Display");
            nativeDisplayMenuItem.Click += (_, _) => SelectDisplayMode(SpectrumDisplayMode.Native);
            enhanced2xDisplayMenuItem.Click += (_, _) => SelectDisplayMode(SpectrumDisplayMode.Enhanced2x);
            enhanced3xDisplayMenuItem.Click += (_, _) => SelectDisplayMode(SpectrumDisplayMode.Enhanced3x);

            displayMenuItem.DropDownItems.AddRange(new ToolStripItem[]
            {
                nativeDisplayMenuItem,
                enhanced2xDisplayMenuItem,
                enhanced3xDisplayMenuItem
            });
            displayContextMenu.Items.Add(displayMenuItem);
            displayMenuItem.DropDownItems.Add(new ToolStripSeparator());
            var filterMenu = new ToolStripMenuItem("Display Filter");
            AddDisplayFilter("Digital", SpectrumDisplayFilter.Digital);
            AddDisplayFilter("Soft CRT", SpectrumDisplayFilter.SoftCrt);
            AddDisplayFilter("Soft CRT with Mask", SpectrumDisplayFilter.SoftCrtWithMask);
            AddDisplayFilter("PAL TV", SpectrumDisplayFilter.PalTv);
            displayMenuItem.DropDownItems.Add(filterMenu);
            var paletteMenu = new ToolStripMenuItem("Palette");
            originalPaletteMenuItem.Click += (_, _) => SelectDisplayPalette(softColour: false);
            softColourPaletteMenuItem.Click += (_, _) => SelectDisplayPalette(softColour: true);
            paletteMenu.DropDownItems.AddRange([originalPaletteMenuItem, softColourPaletteMenuItem]);
            displayMenuItem.DropDownItems.Add(paletteMenu);
            displayContextMenu.Items.Add(new ToolStripSeparator());
            displayContextMenu.Items.Add("Game Library", null, (_, _) => OpenGameLibrary());
            displayContextMenu.Items.Add(new ToolStripSeparator());

            void AddDisplayFilter(string label, SpectrumDisplayFilter filter)
            {
                var item = new ToolStripMenuItem(label) { Checked = displayFilter == filter };
                item.Click += (_, _) => SelectDisplayFilter(filter);
                displayFilterItems.Add(filter, item);
                filterMenu.DropDownItems.Add(item);
            }

            tapeTransportMenuItem.Click += (_, _) => ToggleTapeTransport();
            displayContextMenu.Items.Add(tapeTransportMenuItem);
            displayContextMenu.Items.Add("Shift+F5 - Tape Transport", null, (_, _) => OpenTapeDeck());
            displayContextMenu.Items.Add("F6 - Load Tape...", null, (_, _) => LoadTapeFromDialog());
            stoppedTapeMenuItem.Click += (_, _) => MountStoppedTapeFromDialog();
            displayContextMenu.Items.Add(stoppedTapeMenuItem);
            displayContextMenu.Items.Add("F8 - Disk Drive", null, (_, _) => OpenDiskDrive());
            displayContextMenu.Items.Add(new ToolStripSeparator());

            displayContextMenu.Items.Add("F9 - Load Snapshot / Play Recording...", null, (_, _) => LoadSnapshotOrRecordingFromDialog());
            quickStateManagerMenuItem.Click += (_, _) => OpenQuickStateManager();
            displayContextMenu.Items.Add(quickStateManagerMenuItem);
            displayContextMenu.Items.Add(new ToolStripSeparator());

            disassemblerMenuItem.Click += (_, _) => ToggleDisassemblerWindow();
            displayContextMenu.Items.Add(disassemblerMenuItem);
            displayContextMenu.Items.Add("F12 - Write Machine Diagnostic Dump", null, (_, _) => DumpMachineDebugState());
            displayContextMenu.Items.Add("Shift+F12 - Debug Dumps", null, (_, _) => OpenDebugDumps());
            displayContextMenu.Items.Add(new ToolStripSeparator());
            displayContextMenu.Items.Add("Keyboard", null, (_, _) => OpenOnScreenKeyboard());
            InitializeJoystickMenu();
            displayContextMenu.Items.Add(joystickMenuItem);
            displayContextMenu.Items.Add(CreateMouseMenu());
            displayContextMenu.Items.Add(new ToolStripSeparator());
            pokeManagerMenuItem.Click += (_, _) => OpenPokeManager();
            displayContextMenu.Items.Add(pokeManagerMenuItem);
            displayContextMenu.Opening += (_, e) =>
            {
                if (mouseCaptured)
                {
                    e.Cancel = true;
                    return;
                }
                UpdateTapeTransportMenuItem();
            };
            UpdateMachineModelMenuItems();
            UpdateTapeTransportMenuItem();
            screenBox.ContextMenuStrip = displayContextMenu;
        }

        private void SelectDisplayMode(SpectrumDisplayMode mode)
        {
            ReleaseSpectrumMouse();
            if (displayMode == mode)
            {
                screenBox.Focus();
                return;
            }

            ApplyDisplayMode(mode);
            PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
            screenBox.Focus();
        }

        private void CycleDisplayFilter() => SelectDisplayFilter(displayFilter switch
        {
            SpectrumDisplayFilter.Digital => SpectrumDisplayFilter.SoftCrt,
            SpectrumDisplayFilter.SoftCrt => SpectrumDisplayFilter.SoftCrtWithMask,
            SpectrumDisplayFilter.SoftCrtWithMask => SpectrumDisplayFilter.PalTv,
            _ => SpectrumDisplayFilter.Digital
        });

        private void SelectDisplayFilter(SpectrumDisplayFilter filter)
        {
            displayFilter = filter;
            foreach (var (value, item) in displayFilterItems)
                item.Checked = value == filter;
            PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
            screenBox.Focus();
        }

        private void SelectDisplayPalette(bool softColour)
        {
            originalPaletteMenuItem.Checked = !softColour;
            softColourPaletteMenuItem.Checked = softColour;
            PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
            screenBox.Focus();
        }

        private void ApplyDisplayMode(SpectrumDisplayMode mode)
        {
            displayMode = mode;
            SpectrumDisplayLayout layout = SpectrumDisplayModes.GetLayout(mode);
            ClientSize = new Size(layout.ClientWidth, layout.ClientHeight);
            nativeDisplayMenuItem.Checked = mode == SpectrumDisplayMode.Native;
            enhanced2xDisplayMenuItem.Checked = mode == SpectrumDisplayMode.Enhanced2x;
            enhanced3xDisplayMenuItem.Checked = mode == SpectrumDisplayMode.Enhanced3x;
            statusOverlayMenuItem.Checked = isStatusOverlayVisible;
            if (nativePresenter == null)
                screenBox.Image = GetPresentationBitmap(mode);
        }

        private void UpdateMachineModelMenuItems()
        {
            UpdateMachineMenu();
        }

        private Bitmap GetPresentationBitmap(SpectrumDisplayMode mode)
        {
            return mode switch
            {
                SpectrumDisplayMode.Native => screenBitmap,
                SpectrumDisplayMode.Enhanced2x => enhanced2xBitmap,
                SpectrumDisplayMode.Enhanced3x => enhanced3xBitmap,
                _ => throw new ArgumentOutOfRangeException(nameof(mode))
            };
        }

        private void ToggleStatusOverlay()
        {
            isStatusOverlayVisible = !isStatusOverlayVisible;
            statusOverlayMenuItem.Checked = isStatusOverlayVisible;
            PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
            screenBox.Focus();
        }

        private void ToggleTapeTransport()
        {
            TapeTransportState state = TapeTransportState.NoTape;
            bool markerStop = false;
            ExecuteWithEmulationPaused(() =>
            {
                lock (machineLock)
                {
                    state = machine.ToggleTapeTransport();
                    markerStop = machine.IsTapeStoppedAtMarker;
                }
            });

            tapeTransportOverlay.SetObservedState(state, markerStop);
            if (state is TapeTransportState.Playing or TapeTransportState.Stopped)
                tapeTransportOverlay.Show(state, markerStop, frameClock.ElapsedTicks);

            UpdateTapeTransportMenuItem();
            PresentCurrentMachineFrame(frameClock.ElapsedTicks, force: true);
            screenBox.Focus();
        }

        private void UpdateTapeTransportMenuItem()
        {
            var (state, transition, _) = ReadTapePresentation();
            stoppedTapeMenuItem.Text = $"F7 - {StoppedTapeActionLabel(state != TapeTransportState.NoTape)}...";
            tapeTransportMenuItem.Enabled = state is TapeTransportState.Playing or TapeTransportState.Stopped;
            tapeTransportMenuItem.Text = state switch
            {
                TapeTransportState.Playing => "F5 - Stop Tape",
                TapeTransportState.Stopped when transition == TapeTransportTransition.Mounted => "F5 - Play Tape",
                TapeTransportState.Stopped => "F5 - Resume Tape",
                TapeTransportState.Ended => "F5 - Tape at End",
                _ => "F5 - No Tape Inserted"
            };
        }

        private (TapeTransportState State, TapeTransportTransition Transition, bool MarkerStop) ReadTapePresentation()
        {
            lock (machineLock)
            {
                var state = machine.TapeTransportState;
                if (state == TapeTransportState.NoTape && machine.HasTapeInDeck)
                    state = TapeTransportState.Ended;
                return (state, machine.LastTapeTransportTransition, machine.IsTapeStoppedAtMarker);
            }
        }

        private void ShowQuickStateOverlay(string text)
        {
            quickStateFeedbackOverlay.Show(text, frameClock.ElapsedTicks);
        }

        private void ToggleHelpWindow()
        {
            if (helpForm is { IsDisposed: false })
            {
                helpForm.Close();
                return;
            }

            helpPauseLease = AcquireEmulationPauseLease();
            try
            {
                helpForm = new EmulatorHelpForm();
                helpForm.FormClosed += (_, _) =>
                {
                    helpForm = null;
                    helpPauseLease?.Dispose();
                    helpPauseLease = null;
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke(() => screenBox.Focus());
                };
                helpForm.Show(this);
            }
            catch
            {
                helpPauseLease?.Dispose();
                helpPauseLease = null;
                throw;
            }
        }

        private void ToggleDisassemblerWindow()
        {
            if (disassemblerForm is { IsDisposed: false })
            {
                disassemblerForm.Close();
                return;
            }

            disassemblerPauseLease = AcquireEmulationPauseLease();
            try
            {
                lock (machineLock)
                {
                    machine.Cpu.StopBeforeInstruction = cpu => debuggerExecutionController.ShouldStopBeforeInstruction(
                        cpu.Regs.PC,
                        cpu.Regs.SP,
                        cpu.InstructionFetchCount);
                }

                disassemblerForm = new DisassemblerForm(
                    CaptureDisassemblySnapshot,
                    debuggerExecutionController,
                    HandleDebuggerExecutionCommand,
                    new DisassemblerWindowSettingsStore());
                disassemblerForm.FormClosed += (_, _) =>
                {
                    EnsureDebuggerPaused();
                    lock (machineLock)
                        machine.Cpu.StopBeforeInstruction = null;
                    disassemblerForm = null;
                    disassemblerPauseLease?.Dispose();
                    disassemblerPauseLease = null;
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke(() => screenBox.Focus());
                };
                disassemblerForm.Show(this);
            }
            catch
            {
                lock (machineLock)
                    machine.Cpu.StopBeforeInstruction = null;
                disassemblerPauseLease?.Dispose();
                disassemblerPauseLease = null;
                throw;
            }
        }

        private void HandleDebuggerExecutionCommand(DebuggerExecutionCommand command, ushort? address)
        {
            if (command == DebuggerExecutionCommand.Pause)
            {
                debuggerExecutionController.RequestPause();
                return;
            }

            if (disassemblerPauseLease == null)
                return;

            lock (machineLock)
            {
                ulong instructionFetchCount = machine.Cpu.InstructionFetchCount;
                ushort programCounter = machine.Cpu.Regs.PC;
                switch (command)
                {
                    case DebuggerExecutionCommand.Run:
                        debuggerExecutionController.BeginRun(programCounter, instructionFetchCount);
                        break;

                    case DebuggerExecutionCommand.StepInto:
                        debuggerExecutionController.BeginStepInto(programCounter, instructionFetchCount);
                        break;

                    case DebuggerExecutionCommand.StepOver:
                        Z80Instruction instruction = Z80InstructionDisassembler.Disassemble(
                            programCounter,
                            machine.PeekMemory);
                        bool isCallLike = instruction.Mnemonic.StartsWith("CALL ", StringComparison.Ordinal) ||
                            instruction.Mnemonic.StartsWith("RST ", StringComparison.Ordinal);
                        debuggerExecutionController.BeginStepOver(
                            programCounter,
                            machine.Cpu.Regs.SP,
                            instructionFetchCount,
                            instruction.Length,
                            isCallLike);
                        break;

                    case DebuggerExecutionCommand.StepOut:
                        ushort stackPointer = machine.Cpu.Regs.SP;
                        ushort returnAddress = (ushort)(
                            machine.PeekMemory(stackPointer) |
                            (machine.PeekMemory((ushort)(stackPointer + 1)) << 8));
                        debuggerExecutionController.BeginStepOut(
                            programCounter,
                            stackPointer,
                            instructionFetchCount,
                            returnAddress);
                        break;

                    case DebuggerExecutionCommand.RunToCursor when address.HasValue:
                        debuggerExecutionController.BeginRunToAddress(address.Value, programCounter, instructionFetchCount);
                        break;

                    default:
                        return;
                }
            }

            disassemblerPauseLease.Dispose();
            disassemblerPauseLease = null;
        }

        private void EnsureDebuggerPaused()
        {
            if (disassemblerPauseLease != null)
                return;

            debuggerExecutionController.RequestPause();
            disassemblerPauseLease = AcquireEmulationPauseLease();
        }

        private void QueueDebuggerStop(DebuggerStop stop)
        {
            if (Interlocked.Exchange(ref debuggerStopNotificationQueued, 1) != 0)
                return;

            try
            {
                BeginInvoke(new Action(() =>
                {
                    Interlocked.Exchange(ref debuggerStopNotificationQueued, 0);
                    if (disassemblerForm is not { IsDisposed: false } || disassemblerPauseLease != null)
                        return;

                    disassemblerPauseLease = AcquireEmulationPauseLease();
                    disassemblerForm.ApplyExecutionStop(stop);
                }));
            }
            catch
            {
                Interlocked.Exchange(ref debuggerStopNotificationQueued, 0);
            }
        }

        private DisassemblySnapshot CaptureDisassemblySnapshot()
        {
            lock (machineLock)
            {
                var memory = new byte[65536];
                for (int address = 0; address < memory.Length; address++)
                    memory[address] = machine.PeekMemory((ushort)address);

                var registers = machine.Cpu.Regs;
                var stackWords = new ushort[4];
                for (int index = 0; index < stackWords.Length; index++)
                {
                    ushort address = (ushort)(registers.SP + index * 2);
                    stackWords[index] = (ushort)(memory[address] | (memory[(ushort)(address + 1)] << 8));
                }

                var cpuState = new DisassemblyCpuState(
                    registers.AF,
                    registers.BC,
                    registers.DE,
                    registers.HL,
                    (ushort)((registers.A_ << 8) | registers.F_),
                    (ushort)((registers.B_ << 8) | registers.C_),
                    (ushort)((registers.D_ << 8) | registers.E_),
                    (ushort)((registers.H_ << 8) | registers.L_),
                    registers.IX,
                    registers.IY,
                    registers.SP,
                    registers.PC,
                    registers.I,
                    registers.R,
                    machine.Cpu.IFF1,
                    machine.Cpu.IFF2,
                    machine.Cpu.InterruptMode,
                    machine.Cpu.IsHalted,
                    machine.Cpu.InterruptPending,
                    machine.Cpu.TStates,
                    stackWords,
                    machine.Cpu.Memptr);
                byte[][] romBanks = Enumerable.Range(0, machine.RomBankCount).Select(machine.GetRomBankCopy).ToArray();
                byte[][] ramBanks = Enumerable.Range(0, 8).Select(machine.GetRamBankCopy).ToArray();
                int[] mappedRamBanks = Enumerable.Range(0, 4)
                    .Select(slot => machine.IsMappedSlotRom(slot) ? -1 : machine.GetMappedRamBankForSlot(slot))
                    .ToArray();

                return new DisassemblySnapshot(
                    memory,
                    machine.Cpu.Regs.PC,
                    machine.MachineModel,
                    machine.CurrentRomBank,
                    machine.PagedRamBank,
                    machine.ScreenBank,
                    cpuState: cpuState,
                    romBanks: romBanks,
                    ramBanks: ramBanks,
                    analysisContext: $"{machine.MachineModel}:{loadedMediaDisplayName ?? "(no media)"}",
                    memoryPagingModel: machine.MemoryPagingModel,
                    mappedRamBanks: mappedRamBanks,
                    machineProfileName: GetMachineProfileLabel());
            }
        }

        private string GetMachineProfileLabel()
        {
            if (SameRomSet(selectedRomSet, bundledPlus3RomSet))
                return "+3";
            if (SameRomSet(selectedRomSet, bundled48RomSet))
                return "48K";
            if (SameRomSet(selectedRomSet, bundledPlus2RomSet))
                return "+2";
            if (SameRomSet(selectedRomSet, bundledPlus2ARomSet))
                return "+2A";
            return "128K";
        }

        private SpectrumMachine CreateConfiguredMachine() => CreateConfiguredMachineForRomSet(selectedRomSet, selectedMachineModel);

        private SpectrumMachine CreateConfiguredMachineForRomSet(SpectrumRomSet romSet, SpectrumMachineModel model)
        {
            var configuredMachine = new SpectrumMachine(romSet);
            if (model != configuredMachine.MachineModel)
                configuredMachine.Reset(model);
            configuredMachine.SetMouseType(selectedMouseType);
            if (LogUnimplementedOpcodes || LogPagingWrites)
            {
                configuredMachine.Trace = s =>
                {
                    if ((LogUnimplementedOpcodes && s.StartsWith("UNIMPL")) ||
                        (LogPagingWrites && (s.StartsWith("[7FFD]") || s.StartsWith("[1FFD]"))))
                    {
                        Console.WriteLine(s);
                        Console.Out.Flush();
                    }
                };
            }
            return configuredMachine;
        }

        private void CycleMachineProfile()
        {
            SpectrumRomSet[] profiles =
            [
                bundled128RomSet,
                bundled48RomSet,
                bundledPlus2RomSet,
                bundledPlus2ARomSet,
                bundledPlus3RomSet
            ];
            int current = Array.FindIndex(profiles, profile => SameRomSet(selectedRomSet, profile));
            ApplyRomSet(profiles[(current + 1) % profiles.Length]);
        }

        private void FrameTimer_Tick(object? sender, EventArgs e)
        {
            try
            {
                long now = frameClock.ElapsedTicks;
                UpdateTapeTransportFeedback(now);
                PresentCurrentMachineFrame(now);
                UpdateStats(now);

            }
            catch (Exception ex)
            {
                frameTimer.Stop();
                try
                {
                    WriteCrashReport(ex, "FrameTimer_Tick");
                }
                catch
                {
                }

                MessageBox.Show(
                    this,
                    $"Unhandled emulator error:\n{ex.Message}",
                    "Emulator Crash",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void EmulationLoop(CancellationToken cancellationToken)
        {
            try
            {
                using var idleWait = new EmulationIdleWait();
                var pacer = new WindowsCompositionPacer();
                while (!cancellationToken.IsCancellationRequested)
                {
                    if (emulationLoop.WaitWhilePaused(cancellationToken))
                    {
                        pacer.Reset();
                        notificationPending = false;
                        continue;
                    }
                    long tickStartTicks = frameClock.ElapsedTicks;
                    List<AudioFrame>? completedFramesToSubmit = null;
                    int completedFrames = 0;
                    double executeSliceMilliseconds = 0;
                    double audioSubmitMilliseconds = 0;
                    bool presentedFrame = false;
                    SpectrumMachine activeMachine = machine;
                    long now = frameClock.ElapsedTicks;
                long elapsedTicks = now - lastSchedulerTicks;
                if (elapsedTicks < 0)
                    elapsedTicks = 0;

                    lastSchedulerTicks = now;

                    int speedMultiplier = GetEmulationSpeedMultiplier(activeMachine);
                    double elapsedTStates = (double)elapsedTicks *
                        activeMachine.CurrentCpuClockHz *
                        speedMultiplier /
                        System.Diagnostics.Stopwatch.Frequency;

                    int maxAccumulatedTStates = activeMachine.FrameTStates * MaxCatchUpFramesPerTick;
                    int actualExecutedTStates = 0;
                    int wholeTStatesBudget = emulationCycleBudget.Accrue(elapsedTStates, maxAccumulatedTStates);
                    if (wholeTStatesBudget > 0)
                    {
                        int tStatesBudget = wholeTStatesBudget;
                        bool suppressAudioSubmission = ShouldSuppressAudioSubmissionDuringTurboTapeLoad(activeMachine);
                        if (suppressAudioSubmission)
                            activeMachine.SetAudioFrameCaptureEnabled(false);

                        long executeStartTicks = frameClock.ElapsedTicks;
                        try
                        {
                            while (tStatesBudget > 0)
                            {
                                DrainPendingSpectrumHostKeyEvents();
                                DrainSpectrumMouseInput(activeMachine);
                                PollJoystick(activeMachine);
                                // RZX input is recorded per frame. A polling slice alone cannot advance it.
                                bool executeWholeFrame = (activeMachine.HasMountedTape || activeMachine.HasRzxPlayback)
                                    && tStatesBudget >= activeMachine.FrameTStates;
                                int executedSliceTStates;
                                int framesThisSlice;
                                if (executeWholeFrame)
                                {
                                    int frameBudget = activeMachine.FrameTStates;
                                    int frameCountBefore = activeMachine.FrameCount;
                                    activeMachine.ExecuteFrame();
                                    framesThisSlice = activeMachine.FrameCount - frameCountBefore;
                                    executedSliceTStates = frameBudget;
                                }
                                else
                                {
                                    int tStatesPerSlice = Math.Max(1, activeMachine.CurrentCpuClockHz / 1000 * InputPollingSliceMilliseconds);
                                    int sliceBudget = Math.Min(tStatesBudget, tStatesPerSlice);
                                    framesThisSlice = activeMachine.ExecuteTimeSlice(sliceBudget, out executedSliceTStates);
                                }

                                completedFrames += framesThisSlice;
                                if (framesThisSlice > 0)
                                    PublishCompletedFrame(activeMachine, speedMultiplier, pacer);

                                actualExecutedTStates += executedSliceTStates;
                                inputEmulatedTStates += (ulong)Math.Max(0, executedSliceTStates);
                                ProcessPendingSpectrumKeyReleases();

                                if (activeMachine.Cpu.ExecutionStopped &&
                                    debuggerExecutionController.TryConsumeStop(out DebuggerStop? debuggerStop))
                                {
                                    QueueDebuggerStop(debuggerStop!);
                                }

                                if (!suppressAudioSubmission)
                                {
                                    completedFramesToSubmit ??= new List<AudioFrame>();
                                    while (activeMachine.TryDequeueCompletedAudioFrame(out var completedAudioFrame))
                                        completedFramesToSubmit.Add(completedAudioFrame);
                                }
                                else
                                {
                                    while (activeMachine.TryDequeueCompletedAudioFrame(out _))
                                    {
                                    }
                                }

                                tStatesBudget -= executedSliceTStates;
                                if (executedSliceTStates <= 0)
                                    break;
                            }

                            emulationCycleBudget.Consume(actualExecutedTStates);
                        }
                        finally
                        {
                            if (suppressAudioSubmission)
                                activeMachine.SetAudioFrameCaptureEnabled(true);
                        }

                        executeSliceMilliseconds = (frameClock.ElapsedTicks - executeStartTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    }

                    TryQueuePresentation();
                    UpdateTurboTapeLoadFactor(activeMachine, tickStartTicks, frameClock.ElapsedTicks);
                    RecordPerformanceSample(frameClock.ElapsedTicks, completedFrames, presentedFrame, executeSliceMilliseconds, audioSubmitMilliseconds, 0, 0);

                    if (completedFramesToSubmit != null && completedFramesToSubmit.Count != 0)
                    {
                        long audioStartTicks = frameClock.ElapsedTicks;
                        lock (audioPipelineLock)
                        {
                            // The final batch can outlive the loop's bounded shutdown wait.
                            if (cancellationToken.IsCancellationRequested)
                                break;
                            foreach (var completedAudioFrame in completedFramesToSubmit)
                                audioPipeline.SubmitFrame(completedAudioFrame);
                        }
                        audioSubmitMilliseconds = (frameClock.ElapsedTicks - audioStartTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                        RecordPerformanceSample(frameClock.ElapsedTicks, 0, false, 0, audioSubmitMilliseconds, 0, 0);
                    }

                    idleWait.Wait();
                }
            }
            catch (Exception ex)
            {
                string? crashPath = null;
                try
                {
                    string debugFolder = Path.Combine(AppContext.BaseDirectory, "debug");
                    Directory.CreateDirectory(debugFolder);
                    string fileName = $"emulation-loop-crash-{DateTime.Now:yyyyMMdd-HHmmssfff}.txt";
                    crashPath = Path.Combine(debugFolder, fileName);
                    File.WriteAllText(crashPath, $"Exception: {ex}{Environment.NewLine}");
                }
                catch
                {
                }

                Volatile.Write(ref emulationLoopFailure, ex);
                Volatile.Write(ref emulationLoopFailureReportPath, crashPath);
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        frameTimer.Stop();
                        string reportDetail = crashPath == null
                            ? string.Empty
                            : $"\n\nDiagnostic saved to:\n{crashPath}";
                        MessageBox.Show(
                            this,
                            $"The emulation loop stopped:\n{ex.Message}{reportDetail}",
                            "Emulator Crash",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }));
                }
                catch
                {
                }
            }
        }

        private void ExecuteWithEmulationPaused(Action action)
        {
            using IDisposable pauseLease = AcquireEmulationPauseLease();
            action();
        }

        private IDisposable AcquireEmulationPauseLease()
        {
            ReleaseSpectrumMouse();
            Exception? failure = Volatile.Read(ref emulationLoopFailure);
            if (failure != null)
            {
                string? reportPath = Volatile.Read(ref emulationLoopFailureReportPath);
                string reportDetail = reportPath == null ? string.Empty : $" Diagnostic: {reportPath}";
                throw new InvalidOperationException(
                    $"The emulation loop stopped: {failure.Message}.{reportDetail}",
                    failure);
            }

            return emulationLoop.AcquirePause(
                () =>
                {
                    frameTimer.Stop();
                },
                () =>
                {
                    long now = frameClock.ElapsedTicks;
                    lastSchedulerTicks = now;
                    Volatile.Write(ref presentationNotBefore, 0);
                    if (!IsDisposed)
                        frameTimer.Start();
                });
        }

        private void ClearHostAndSpectrumInputState()
        {
            ReleaseSpectrumMouse();
            ResetInputBridgeState();
            ResetJoystickInputBridgeState();
            lock (machineLock)
            {
                inputEmulatedTStates = 0;
                machine.ClearKeyboard();
                machine.ClearJoystick();
                machine.UpdateMouse(0, 0, SpectrumMouseButtons.None);
            }
        }

        private void PublishPresentationState()
        {
            lock (machineLock)
                PublishPresentationState(machine);
        }

        private void PublishPresentationState(SpectrumMachine sourceMachine)
        {
            presentationState.Publish(sourceMachine);
        }

        private void UpdateCompositionOutput()
        {
            // DWM's clock is for the primary display, not necessarily the monitor containing this window.
            useCompositionPacing = nativePresenter == null && IsHandleCreated && Screen.FromControl(this).Primary;
        }

        private static bool IsFramePresenterFailure(Exception failure) =>
            failure is ExternalException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException;

        private void TryEnableFramePresenter()
        {
            try
            {
                nativePresenter = new DxgiFramePresenter(screenBox.Handle, GetPresentationBitmap(displayMode).Size);
                screenBox.SetSwapChainActive(true);
                screenBox.Image = null;
                UpdateCompositionOutput();
            }
            catch (Exception failure) when (IsFramePresenterFailure(failure))
            {
                FallBackToWinForms(failure);
            }
        }

        private void ReleaseFramePresenter()
        {
            if (nativePresenter == null)
                return;
            nativePresenter.Dispose();
            nativePresenter = null;
            ClearPreparedPresentation();
            screenBox.SetSwapChainActive(false);
            UpdateCompositionOutput();
        }

        private void FallBackToWinForms(Exception failure)
        {
            nativePresenter?.Dispose();
            nativePresenter = null;
            ClearPreparedPresentation();
            screenBox.RestoreWinFormsPainting();
            UpdateCompositionOutput();
            System.Diagnostics.Trace.WriteLine($"Windows frame presentation fell back to GDI: {failure.Message}");
        }

        private void PublishCompletedFrame(SpectrumMachine sourceMachine, int speedMultiplier, WindowsCompositionPacer pacer)
        {
            if (speedMultiplier > 1)
            {
                if (!turboPreviewPacer.TryAdvance(frameClock.ElapsedTicks))
                    return;
            }
            else
                turboPreviewPacer.Reset();

            long deadline = 0;
            if (speedMultiplier == 1 && useCompositionPacing)
                deadline = pacer.Schedule(sourceMachine.FrameCount,
                    (double)sourceMachine.FrameTStates * System.Diagnostics.Stopwatch.Frequency / sourceMachine.CurrentCpuClockHz,
                    System.Diagnostics.Stopwatch.GetTimestamp());
            else
                pacer.Reset();

            Volatile.Write(ref presentationNotBefore, deadline);
            presentationState.Publish(sourceMachine, deadline);
            notificationPending = true;
        }

        private void TryQueuePresentation()
        {
            if (!notificationPending || System.Diagnostics.Stopwatch.GetTimestamp() < Volatile.Read(ref presentationNotBefore))
                return;
            notificationPending = false;
            if (!IsHandleCreated || Interlocked.Exchange(ref presentationQueued, 1) != 0)
                return;

            // Keep at most one redraw posted if the UI falls behind.
            try
            {
                BeginInvoke((Action)(() =>
                {
                    Interlocked.Exchange(ref presentationQueued, 0);
                    if (frameTimer.Enabled)
                        FrameTimer_Tick(this, EventArgs.Empty);
                }));
            }
            catch (InvalidOperationException) when (!IsHandleCreated || IsDisposed || Disposing)
            {
                Interlocked.Exchange(ref presentationQueued, 0);
            }
        }

        private void PresentCurrentMachineFrame(long now, bool force = false)
        {
            if (force)
                ClearPreparedPresentation();
            else if (preparedPresentation is { } waiting)
            {
                SubmitPresentation(waiting, now);
                return;
            }

            if (!presentationState.TryCaptureAfter(force ? 0 : lastPresentedVersion, out EmulationPresentationSnapshot snapshot,
                    force ? long.MaxValue : System.Diagnostics.Stopwatch.GetTimestamp()))
                return;

            byte[] screenBankCopy = snapshot.ScreenBankData;
            int borderColor = snapshot.BorderColor;
            BorderFrame? borderFrame = snapshot.BorderFrame;
            UlaFrame? ulaFrame = snapshot.UlaFrame;
            bool flashPhase = snapshot.FlashPhase;
            SpectrumFrameBuffer frameBuffer = softColourPaletteMenuItem.Checked ? softColourFrameBuffer : presentationFrameBuffer;

            long renderStartTicks = frameClock.ElapsedTicks;
            if (borderFrame == null)
                frameBuffer.Render(screenBankCopy, borderColor, flashPhase);
            else if (ulaFrame != null)
                frameBuffer.Render(ulaFrame, flashPhase);
            else
                frameBuffer.Render(screenBankCopy, borderFrame, flashPhase);
            SpectrumDisplayLayout layout = SpectrumDisplayModes.GetLayout(displayMode);
            Bitmap presentationBitmap = GetPresentationBitmap(displayMode);
            if (layout.Scale == 1 && displayFilter == SpectrumDisplayFilter.Digital)
                SpectrumRenderer.RenderToBitmap(presentationBitmap, frameBuffer);
            else
                SpectrumRenderer.RenderScaledToBitmap(presentationBitmap, frameBuffer, layout.Scale, displayFilter);
            tapeTransportOverlay.Draw(presentationBitmap, layout.Scale, now);
            if (snapshot.IsDiskAccessActive)
                DrawDiskActivity(presentationBitmap, layout.Scale);
            DrawStatusOverlay(presentationBitmap, layout.Scale, now);
            quickStateFeedbackOverlay.Draw(
                presentationBitmap,
                layout.Scale,
                now,
                isStatusOverlayVisible,
                tapeTransportOverlay.IsFullOverlayVisible(now));
            if (mouseCaptured)
                DrawMouseCaptureOverlay(presentationBitmap, layout.Scale);
            debugDumpSavedOverlay.Draw(presentationBitmap, layout.Scale, now, mouseCaptured);
            long renderEndTicks = frameClock.ElapsedTicks;

            SubmitPresentation(new PreparedPresentation(presentationBitmap, snapshot.Version, !force && snapshot.NotBefore != 0,
                (renderEndTicks - renderStartTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency), now);
        }

        private void SubmitPresentation(PreparedPresentation frame, long now)
        {
            long presentStartTicks = frameClock.ElapsedTicks;
            try
            {
                if (nativePresenter != null && !nativePresenter.TryPresent(frame.Bitmap))
                {
                    // Keep the finished pixels intact until this frame can be submitted.
                    preparedPresentation = frame;
                    presentationRetryTimer.Start();
                    return;
                }
            }
            catch (Exception failure) when (IsFramePresenterFailure(failure))
            {
                FallBackToWinForms(failure);
            }

            ClearPreparedPresentation();
            lastPresentedVersion = frame.Version;
            if (nativePresenter == null)
            {
                screenBox.Image = frame.Bitmap;
                if (frame.UpdateImmediately)
                    screenBox.Update();
            }
            framesRenderedThisSecond++;

            RecordPerformanceSample(
                now,
                0,
                true,
                0,
                0,
                frame.RenderMilliseconds,
                (frameClock.ElapsedTicks - presentStartTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        }

        private readonly record struct PreparedPresentation(Bitmap Bitmap, long Version, bool UpdateImmediately, double RenderMilliseconds);

        private void ClearPreparedPresentation()
        {
            preparedPresentation = null;
            presentationRetryTimer.Stop();
        }

        private void ResetFrameScheduler()
        {
            ClearPreparedPresentation();
            long now = frameClock.ElapsedTicks;
            lock (machineLock)
            {
                selectedMachineModel = machine.MachineModel;
                lastSchedulerTicks = now;
                turboPreviewPacer.Reset();
                Volatile.Write(ref presentationNotBefore, 0);
                emulationCycleBudget.Reset();
                currentTurboTapeLoadFactor = TurboTapeLoadFactor;
                tapeTurboPlaybackPolicy.Reset();
                inputEmulatedTStates = 0;
                tapeTransportOverlay.SetObservedState(
                    machine.TapeTransportState,
                    machine.IsTapeStoppedAtMarker);
            }
            if (tapeTransportOverlay.ObservedState == TapeTransportState.NoTape)
                tapeTransportOverlay.Clear();
            PublishPresentationState();
            lastStatsTicks = now;
            framesRenderedThisSecond = 0;
            displayedFps = 0;
            UpdateMachineModelMenuItems();
            UpdateWindowTitle();
            UpdateTapeTransportMenuItem();
        }

        private void RecreateAudioPipeline()
        {
            lock (audioPipelineLock)
            {
                var previous = audioPipeline;
                audioPipeline = CreateAudioPipeline();
                try
                {
                    previous.Dispose();
                }
                catch
                {
                }
            }
        }

        private void UpdateStats(long nowTicks)
        {
            long ticksPerSecond = System.Diagnostics.Stopwatch.Frequency;

            if (nowTicks - lastStatsTicks >= ticksPerSecond)
            {
                displayedFps = framesRenderedThisSecond;
                framesRenderedThisSecond = 0;
                lastStatsTicks = nowTicks;
            }
        }

        private void ShowMountedTapeTransportFeedback()
        {
            TapeTransportState state = machine.TapeTransportState;
            bool markerStop = machine.IsTapeStoppedAtMarker;
            tapeTransportOverlay.SetObservedState(state, markerStop);
            UpdateTapeTransportMenuItem();
            if (state == TapeTransportState.Playing)
                tapeTransportOverlay.Show(state, markerStop, frameClock.ElapsedTicks);
        }

        private void UpdateTapeTransportFeedback(long nowTicks)
        {
            TapeTransportState state = machine.TapeTransportState;
            bool markerStop = machine.IsTapeStoppedAtMarker;
            if (tapeTransportOverlay.Observe(state, markerStop, nowTicks))
            {
                UpdateTapeTransportMenuItem();
            }

            tapeTransportOverlay.ExpireEndedFeedback(nowTicks);
        }

        private void UpdateWindowTitle()
        {
            string mediaTitle = loadedMediaDisplayName is null
                ? string.Empty
                : $" - {loadedMediaDisplayName}";
            string? tapeFileName = ReadTapeDeck()?.Timeline.FileName;
            string? tapeName = loadedMediaDisplayName != null &&
                string.Equals(tapeFileName, loadedMediaIdentity?.FileName, StringComparison.OrdinalIgnoreCase)
                ? null
                : ShortenMediaTitle(Path.GetFileNameWithoutExtension(tapeFileName)?.Trim(), MaximumTapeTitleLength);
            string tapeTitle = tapeName is null ? string.Empty : $" | Tape: {tapeName}";
            Text = $"{ApplicationTitle}{mediaTitle}{tapeTitle}";
        }

        private void SetLoadedMediaDisplayName(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path).Trim();
            loadedMediaDisplayName = ShortenMediaTitle(name);
            loadedMediaIdentity = PokeMediaIdentity.FromFile(path);
            ClearPokeSession();
            UpdateWindowTitle();
        }

        private static string? ShortenMediaTitle(string? name, int maximumLength = MaximumMediaTitleLength)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;
            if (name.Length <= maximumLength)
                return name;

            const int suffixLength = 12;
            int prefixLength = maximumLength - suffixLength - 3;
            return $"{name[..prefixLength]}...{name[^suffixLength..]}";
        }

        private void DrawStatusOverlay(Bitmap bitmap, int scale, long nowTicks)
        {
            if (!isStatusOverlayVisible)
                return;

            var (tapeState, transition, markerStop) = ReadTapePresentation();

            var data = new SpectrumStatusOverlayData(
                displayedFps,
                selectedMachineModel == SpectrumMachineModel.Spectrum48K ? "48K" : GetMachineProfileLabel(),
                tapeState,
                markerStop,
                transition == TapeTransportTransition.Mounted,
                SpectrumDisplayModes.GetLayout(displayMode).Label,
                displayFilter);
            SpectrumStatusOverlay.Draw(
                bitmap,
                scale,
                data,
                tapeTransportOverlay.IsFullOverlayVisible(nowTicks));
        }

        private int GetEmulationSpeedMultiplier(SpectrumMachine activeMachine)
        {
            if (!IsTurboTapeLoadActive(activeMachine))
                return 1;

            int ceiling = activeMachine.MountedTape?.IsStreamingProtectedByteStream == true
                ? ProtectedStreamTurboTapeLoadFactor
                : TurboTapeLoadFactor;

            if (currentTurboTapeLoadFactor > ceiling)
                currentTurboTapeLoadFactor = ceiling;

            return Math.Min(currentTurboTapeLoadFactor, ceiling);
        }

        private bool ShouldSuppressAudioSubmissionDuringTurboTapeLoad(SpectrumMachine activeMachine)
        {
            return IsTurboTapeLoadActive(activeMachine);
        }

        private bool IsTurboTapeLoadActive(SpectrumMachine activeMachine)
        {
            return tapeTurboPlaybackPolicy.IsTurboPlaybackAllowed(
                activeMachine.MountedTape?.IsActivelyStreamingEarSignal == true,
                activeMachine.HasAudibleOutput);
        }

        private void UpdateTurboTapeLoadFactor(SpectrumMachine activeMachine, long tickStartTicks, long tickEndTicks)
        {
            if (!IsTurboTapeLoadActive(activeMachine))
            {
                currentTurboTapeLoadFactor = TurboTapeLoadFactor;
                return;
            }

            int ceiling = activeMachine.MountedTape?.IsStreamingProtectedByteStream == true
                ? ProtectedStreamTurboTapeLoadFactor
                : TurboTapeLoadFactor;

            double elapsedMilliseconds = (tickEndTicks - tickStartTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (elapsedMilliseconds >= TurboTickSlowThresholdMilliseconds)
            {
                currentTurboTapeLoadFactor = Math.Max(MinTurboTapeLoadFactor, currentTurboTapeLoadFactor - 1);
                return;
            }

            if (elapsedMilliseconds <= TurboTickRecoverThresholdMilliseconds)
                currentTurboTapeLoadFactor = Math.Min(ceiling, currentTurboTapeLoadFactor + 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ReleaseSpectrumMouse();
                tapeDeck?.Close();
                onScreenKeyboard?.Close();
                if (keyboardMessageFilter != null)
                {
                    Application.RemoveMessageFilter(keyboardMessageFilter);
                    keyboardMessageFilter = null;
                }
                joystickSource.Dispose();
                lock (inputDiagnosticsLock)
                {
                    inputDiagnosticsWriter?.Dispose();
                    inputDiagnosticsWriter = null;
                }
                lock (performanceDiagnosticsLock)
                {
                    performanceDiagnosticsWriter?.Dispose();
                    performanceDiagnosticsWriter = null;
                }
                emulationSession.Dispose();
                ReleaseFramePresenter();
                screenBitmap.Dispose();
                enhanced2xBitmap.Dispose();
                enhanced3xBitmap.Dispose();
                foreach (QuickStateSlot? slot in quickStateSlots)
                    slot?.Dispose();
                displayContextMenu.Dispose();
                presentationRetryTimer.Dispose();
                frameTimer.Dispose();
            }

            base.Dispose(disposing);
        }

        private readonly record struct SpectrumHostKeyEvent(
            Keys Key, bool IsDown, bool Reset = false, OnScreenKeyStroke? Stroke = null, bool CancelOnScreen = false);
    }
}
