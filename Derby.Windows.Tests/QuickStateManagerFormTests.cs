using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Derby.Disk;
using Xunit;

namespace Derby.Tests
{
    [Collection(WindowsDialogCollection.Name)]
    public sealed class QuickStateManagerFormTests
    {
        [Theory]
        [InlineData(120)]
        [InlineData(144)]
        public void SmallWorkArea_KeepsLastSlotReachable(int dpi)
        {
            RunSta(() =>
            {
                Rectangle workArea = new(0, 0, 1024, 700);
                using var form = new QuickStateManagerForm(_ => null, _ => throw new InvalidOperationException(),
                    _ => false, _ => false, getWorkArea: () => workArea);
                float scale = dpi / 96f;
                form.Scale(new SizeF(scale, scale));
                form.Show();
                Application.DoEvents();

                Assert.True(form.Width <= workArea.Width && form.Height <= workArea.Height);
                var viewport = Assert.IsType<Panel>(Assert.Single(form.Controls.Cast<Control>()));
                Assert.True(viewport.VerticalScroll.Visible);
                Assert.True(viewport.HorizontalScroll.Visible);
                var last = Find<Button>(form, "QuickStateSave8");
                viewport.AutoScrollPosition = new Point(viewport.DisplayRectangle.Width, viewport.DisplayRectangle.Height);
                Rectangle button = viewport.RectangleToClient(last.RectangleToScreen(last.ClientRectangle));
                Assert.True(viewport.ClientRectangle.Contains(button),
                    $"Slot 8 Save bounds {button} should fit in viewport {viewport.ClientRectangle} after scrolling.");
                Assert.True(last.Enabled);
            });
        }

        [Fact]
        public void Form_PresentsEightSlotsWithoutScrollingAndUpdatesSavedSlotMetadata()
        {
            RunSta(() =>
            {
                SpectrumRomSet romSet = SpectrumRomSet.Bundled128K(Path.Combine(AppContext.BaseDirectory, "ROMs"));
                var machine = new SpectrumMachine(romSet);
                var slots = new QuickStateSlot?[8];
                using var form = new QuickStateManagerForm(
                    index => slots[index],
                    index => slots[index] = CreateSlot(machine, romSet, $"Game {index + 1}.tzx"),
                    index => slots[index] != null,
                    index => DeleteSlot(slots, index),
                    _ => true,
                    _ => true);

                form.Show();
                Application.DoEvents();

                Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
                Assert.False(form.MaximizeBox);
                Assert.False(form.MinimizeBox);
                GroupBox[] groups = Descendants(form).OfType<GroupBox>()
                    .Where(group => group.Name.StartsWith("QuickStateSlot", StringComparison.Ordinal))
                    .OrderBy(group => group.Name)
                    .ToArray();
                Assert.Equal(8, groups.Length);
                Assert.All(groups, group => Assert.True(group.Bounds.Bottom <= group.Parent!.ClientRectangle.Bottom));
                Assert.False(Find<Panel>(form, "QuickStateSlotScroll").AutoScroll);
                Assert.All(Enumerable.Range(1, 8), slot =>
                {
                    Button load = Find<Button>(form, $"QuickStateLoad{slot}");
                    Assert.False(load.Enabled);
                    Button save = Find<Button>(form, $"QuickStateSave{slot}");
                    Assert.Equal("Save", save.Text);
                    Assert.Equal(save.Width, load.Width);
                    Assert.True(
                        load.Parent!.ClientSize.Height - load.Bottom >= 4,
                        $"Slot {slot} Load bottom clearance was {load.Parent.ClientSize.Height - load.Bottom}px.");
                    Assert.True(
                        save.Parent!.ClientSize.Height - save.Bottom >= 4,
                        $"Slot {slot} Save bottom clearance was {save.Parent.ClientSize.Height - save.Bottom}px.");
                    Assert.Equal(EmulatorUiStyle.Accent, save.BackColor);
                    Assert.Equal(EmulatorUiStyle.Field, load.BackColor);
                    Assert.False(Find<Button>(form, $"QuickStateDelete{slot}").Visible);
                });

                Find<Button>(form, "QuickStateSave1").PerformClick();
                Application.DoEvents();

                Assert.NotNull(slots[0]);
                Assert.Equal(new Size(160, 120), slots[0]!.Thumbnail.Size);
                Assert.Equal("Game 1.tzx", Find<Label>(form, "QuickStateMedia1").Text);
                Assert.Contains("128K", Find<Label>(form, "QuickStateMachine1").Text);
                Assert.Equal("Replace", Find<Button>(form, "QuickStateSave1").Text);
                Assert.Equal(EmulatorUiStyle.Field, Find<Button>(form, "QuickStateSave1").BackColor);
                Assert.True(Find<Button>(form, "QuickStateLoad1").Enabled);
                Assert.Equal(EmulatorUiStyle.Accent, Find<Button>(form, "QuickStateLoad1").BackColor);
                Assert.True(Find<Button>(form, "QuickStateDelete1").Visible);

                Find<Button>(form, "QuickStateDelete1").PerformClick();
                Application.DoEvents();
                Assert.Null(slots[0]);
                Assert.False(Find<Button>(form, "QuickStateDelete1").Visible);
                Assert.False(Find<Button>(form, "QuickStateLoad1").Enabled);

                form.Close();
                Application.DoEvents();
                foreach (QuickStateSlot? slot in slots)
                    slot?.Dispose();
            });
        }

        [Fact]
        public void F10_SavesAndRestoresAnEmptyPlus3AcrossWindowsSessions()
        {
            RunSta(() =>
            {
                string path = Path.Combine(Path.GetTempPath(), $"derby-plus3-{Guid.NewGuid():N}.dat");
                var romSet = SpectrumRomSet.BundledPlus3(Path.Combine(AppContext.BaseDirectory, "ROMs"));
                try
                {
                    using (var first = new MainForm(new QuickStateArchiveStore(path)))
                    {
                        first.Show();
                        Application.DoEvents();
                        using var pause = (IDisposable)Invoke(first, "AcquireEmulationPauseLease")!;
                        Invoke(first, "ApplyRomSet", romSet);
                        first.MachineForTesting.PokeMemory(0x8123, 0xA5);
                        first.MachineForTesting.DebugWritePort(0x3FFD, 0x04);
                        OpenWithF10(first, dialog => Find<Button>(dialog, "QuickStateSave1").PerformClick());
                        first.MachineForTesting.PokeMemory(0x8123, 0);
                        OpenWithF10(first, dialog => Find<Button>(dialog, "QuickStateLoad1").PerformClick());
                        Assert.Equal(0xA5, first.MachineForTesting.PeekMemory(0x8123));
                    }

                    using var restarted = new MainForm(new QuickStateArchiveStore(path));
                    restarted.Show();
                    Application.DoEvents();
                    using var restartPause = (IDisposable)Invoke(restarted, "AcquireEmulationPauseLease")!;
                    Assert.False(restarted.MachineForTesting.HasPlus3DiskDrive);
                    OpenWithF10(restarted, dialog => Find<Button>(dialog, "QuickStateLoad1").PerformClick());
                    Assert.True(restarted.MachineForTesting.HasPlus3DiskDrive);
                    Assert.False(restarted.MachineForTesting.HasMountedPlus3Disk);
                    Assert.Equal(0xA5, restarted.MachineForTesting.PeekMemory(0x8123));
                    Assert.Equal(0x90, restarted.MachineForTesting.DebugReadPort(0x2FFD));
                }
                finally
                {
                    File.Delete(path);
                }
            });
        }

        private static object? Invoke(MainForm form, string name, params object[] arguments) =>
            typeof(MainForm).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, arguments);

        [Fact]
        public void QuickSave_CopySurvivesOverwriteAndRestart()
        {
            RunSta(() =>
            {
                string path = Path.Combine(Path.GetTempPath(), $"states-{Guid.NewGuid():N}.dat");
                const Keys save = Keys.Control | Keys.F10;
                const Keys load = Keys.Control | Keys.Shift | Keys.F10;
                try
                {
                    using (var first = new MainForm(new QuickStateArchiveStore(path)))
                    {
                        first.Show();
                        Application.DoEvents();
                        using var pause = (IDisposable)Invoke(first, "AcquireEmulationPauseLease")!;
                        void Press(Keys keys) => Assert.IsType<Action>(Invoke(first, "GetMainShortcutAction", keys))();
                        Press(load);
                        for (int frame = 0; frame < 140; frame++)
                            first.MachineForTesting.ExecuteFrame();
                        first.MachineForTesting.PokeMemory(0x8123, 42);
                        Press(save);
                        first.MachineForTesting.PokeMemory(0x8123, 55);
                        OpenWithF10(first, dialog =>
                        {
                            var keep = Find<Button>(dialog, "KeepQuickSave");
                            Assert.Equal("Move to slot…", keep.Text);
                            keep.PerformClick();
                            Assert.Equal("Cancel", keep.Text);
                            Assert.Equal("Move here", Find<Button>(dialog, "QuickStateSave1").Text);
                            Assert.False(Find<Button>(dialog, "QuickStateLoad1").Visible);
                            keep.PerformClick();
                            Assert.Equal("Move to slot…", keep.Text);
                            keep.PerformClick();
                            Find<Button>(dialog, "QuickStateSave1").PerformClick();
                            Assert.True(Find<Button>(dialog, "QuickStateLoad1").Enabled);
                            dialog.Close();
                        });
                        Assert.Equal(55, first.MachineForTesting.PeekMemory(0x8123));
                        Directory.CreateDirectory(path + ".tmp");
                        try
                        {
                            Press(save);
                            Press(load);
                            Assert.Equal(42, first.MachineForTesting.PeekMemory(0x8123));
                        }
                        finally
                        {
                            Directory.Delete(path + ".tmp");
                        }
                        first.MachineForTesting.PokeMemory(0x8123, 55);
                        Press(save);
                        first.MachineForTesting.PokeMemory(0x8123, 0);
                        Press(load);
                        Assert.Equal(55, first.MachineForTesting.PeekMemory(0x8123));
                    }
                    using var restarted = new MainForm(new QuickStateArchiveStore(path));
                    restarted.Show();
                    Application.DoEvents();
                    using var lease = (IDisposable)Invoke(restarted, "AcquireEmulationPauseLease")!;
                    Assert.IsType<Action>(Invoke(restarted, "GetMainShortcutAction", load))();
                    Assert.Equal(55, restarted.MachineForTesting.PeekMemory(0x8123));
                    OpenWithF10(restarted, dialog =>
                    {
                        Find<Button>(dialog, "QuickStateLoad1").PerformClick();
                    });
                    Assert.Equal(42, restarted.MachineForTesting.PeekMemory(0x8123));
                }
                finally
                {
                    File.Delete(path);
                }
            });
        }

        private static void OpenWithF10(MainForm owner, Action<QuickStateManagerForm> useDialog) =>
            WindowsDialogTest.Run(owner, Assert.IsType<Action>(Invoke(owner, "GetMainShortcutAction", Keys.F10)), useDialog);

        [Fact]
        public void F10_RestoresAMountedPlus3ReadAndRelocatesOnlyTheMatchingDisk()
        {
            RunSta(() =>
            {
                string directory = Path.Combine(Path.GetTempPath(), $"derby-mounted-plus3-{Guid.NewGuid():N}");
                Directory.CreateDirectory(directory);
                string original = Path.Combine(directory, "original.dsk");
                string moved = Path.Combine(directory, "moved.dsk");
                var store = new QuickStateArchiveStore(Path.Combine(directory, "quick-states.dat"));
                var romSet = SpectrumRomSet.BundledPlus3(Path.Combine(AppContext.BaseDirectory, "ROMs"));
                byte[] image = BuildTestDisk();
                File.WriteAllBytes(original, image);
                try
                {
                    using (var first = new MainForm(store))
                    {
                        first.Show();
                        Application.DoEvents();
                        using var pause = (IDisposable)Invoke(first, "AcquireEmulationPauseLease")!;
                        Invoke(first, "ApplyRomSet", romSet);
                        var machine = first.MachineForTesting;
                        machine.InsertDisk(DskImage.Load(original), "original.dsk");
                        machine.DebugWritePort(0x1FFD, 8);
                        foreach (byte value in new byte[] { 0x46, 0, 0, 0, 1, 0, 1, 0x2A, 128 })
                            machine.DebugWritePort(0x3FFD, value);
                        for (int i = 0; i < 31; i++)
                            Assert.Equal(i, machine.DebugReadPort(0x3FFD));
                        OpenWithF10(first, dialog =>
                        {
                            Find<Button>(dialog, "QuickStateSave1").PerformClick();
                            Assert.Equal("original.dsk", Find<Label>(dialog, "QuickStateMedia1").Text);
                        });
                        VerifyRemainder(machine);
                        OpenWithF10(first, dialog => Find<Button>(dialog, "QuickStateLoad1").PerformClick());
                        VerifyRemainder(first.MachineForTesting);
                    }

                    File.Move(original, moved);
                    using (var restarted = new MainForm(store))
                    {
                        restarted.Show();
                        Application.DoEvents();
                        using var pause = (IDisposable)Invoke(restarted, "AcquireEmulationPauseLease")!;
                        var current = restarted.MachineForTesting;
                        current.PokeMemory(0x8123, 0x5A);
                        int prompts = 0;
                        Assert.False(restarted.TryRestoreQuickStateSlot(0, disk =>
                        {
                            Assert.Equal("original.dsk", disk.Name);
                            prompts++;
                            return null;
                        }, error => throw new InvalidOperationException(error)));
                        VerifyUnchanged();

                        image[^1] ^= 1; // Identical filename and geometry, different bytes.
                        File.WriteAllBytes(original, image);
                        var errors = new List<string>();
                        Assert.False(restarted.TryRestoreQuickStateSlot(0, _ =>
                        {
                            prompts++;
                            return original;
                        }, errors.Add));
                        Assert.Contains("does not match", Assert.Single(errors));
                        VerifyUnchanged();

                        Assert.True(restarted.TryRestoreQuickStateSlot(0, _ =>
                        {
                            prompts++;
                            return moved;
                        }, error => throw new InvalidOperationException(error)));
                        Assert.Equal(3, prompts);
                        Assert.Equal("moved.dsk", restarted.MachineForTesting.MountedDiskName);
                        VerifyRemainder(restarted.MachineForTesting);

                        void VerifyUnchanged()
                        {
                            Assert.Same(current, restarted.MachineForTesting);
                            Assert.Equal(0x5A, current.PeekMemory(0x8123));
                            Assert.False(current.HasMountedPlus3Disk);
                        }
                    }

                    using var reopened = new MainForm(store);
                    reopened.Show();
                    Application.DoEvents();
                    using var reopenedPause = (IDisposable)Invoke(reopened, "AcquireEmulationPauseLease")!;
                    Assert.True(reopened.TryRestoreQuickStateSlot(0, _ => throw new InvalidOperationException("Disk path was not saved."),
                        error => throw new InvalidOperationException(error)));
                    VerifyRemainder(reopened.MachineForTesting);
                }
                finally
                {
                    Directory.Delete(directory, recursive: true);
                }
            });

            static void VerifyRemainder(SpectrumMachine machine)
            {
                Assert.Equal(0xF0, machine.DebugReadPort(0x2FFD));
                for (int i = 31; i < 128; i++)
                    Assert.Equal(i, machine.DebugReadPort(0x3FFD));
                Assert.Equal(0xD0, machine.DebugReadPort(0x2FFD));
                Assert.Equal(new byte[] { 0x40, 0x80, 0, 0, 0, 1, 0 },
                    Enumerable.Range(0, 7).Select(_ => machine.DebugReadPort(0x3FFD)).ToArray());
            }
        }

        [Fact]
        public void F10_RestoresPlusDEmptyAndMidReadAcrossWindowsSessionsWithVerifiedFiles()
        {
            RunSta(() =>
            {
                string directory = Directory.CreateTempSubdirectory("derby-plusd-").FullName;
                string original = Path.Combine(directory, "original.mgt");
                string moved = Path.Combine(directory, "moved.mgt");
                string rom = Path.Combine(directory, "test.rom");
                string movedRom = Path.Combine(directory, "moved.rom");
                byte[] firmware = new byte[8192];
                firmware[9] = 0xB7;
                byte[] data = new byte[MgtImage.ImageSize];
                for (int i = 0; i < MgtImage.SectorSize; i++)
                    data[i] = (byte)i;
                File.WriteAllBytes(rom, firmware);
                File.WriteAllBytes(original, data);
                string archive = Path.Combine(directory, "slots.dat");
                try
                {
                    using (var first = new MainForm(new QuickStateArchiveStore(archive)))
                    {
                        first.Show();
                        Application.DoEvents();
                        using var pause = (IDisposable)Invoke(first, "AcquireEmulationPauseLease")!;
                        var machine = first.MachineForTesting;
                        machine.AttachPlusD(firmware);
                        machine.DebugReadPort(0xE7);
                        machine.PokeMemory(0x2100, 0xA5);
                        OpenWithF10(first, dialog => Find<Button>(dialog, "QuickStateSave1").PerformClick());
                        machine.InsertPlusDDisk(MgtImage.Load(original), "original.mgt");
                        machine.DebugWritePort(0xEF, 1);
                        machine.DebugWritePort(0xF3, 1);
                        machine.DebugWritePort(0xE3, 0x80);
                        for (int i = 0; i < 37; i++)
                            Assert.Equal((byte)i, ReadNext(machine));
                        OpenWithF10(first, dialog =>
                        {
                            Find<Button>(dialog, "QuickStateSave2").PerformClick();
                            Assert.Equal("original.mgt", Find<Label>(dialog, "QuickStateMedia2").Text);
                        });
                        Assert.Equal(37, ReadNext(machine));
                        Assert.True(first.TryRestoreQuickStateSlot(1, _ => throw new InvalidOperationException(),
                            error => throw new InvalidOperationException(error), _ => rom));
                        VerifyRemainder(first.MachineForTesting);
                    }

                    File.Move(rom, movedRom);
                    File.Move(original, moved);
                    using (var restarted = new MainForm(new QuickStateArchiveStore(archive)))
                    {
                        restarted.Show();
                        Application.DoEvents();
                        using var pause = (IDisposable)Invoke(restarted, "AcquireEmulationPauseLease")!;
                        var current = restarted.MachineForTesting;
                        current.PokeMemory(0x9000, 0x5A);
                        var errors = new List<string>();
                        Assert.False(restarted.TryRestoreQuickStateSlot(1, _ => throw new InvalidOperationException(),
                            errors.Add, _ => null));
                        Unchanged();
                        firmware[^1]++;
                        File.WriteAllBytes(rom, firmware);
                        Assert.False(restarted.TryRestoreQuickStateSlot(1, _ => throw new InvalidOperationException(),
                            errors.Add, _ => rom));
                        Assert.Contains("+D ROM", Assert.Single(errors));
                        Unchanged();

                        errors.Clear();
                        Assert.False(restarted.TryRestoreQuickStateSlot(1, _ => null, errors.Add, _ => movedRom));
                        Unchanged();
                        data[^1]++;
                        File.WriteAllBytes(original, data);
                        Assert.False(restarted.TryRestoreQuickStateSlot(1, _ => original, errors.Add, _ => movedRom));
                        Assert.Contains("disk image", Assert.Single(errors));
                        Unchanged();

                        Assert.True(restarted.TryRestoreQuickStateSlot(1, _ => moved,
                            error => throw new InvalidOperationException(error), _ => movedRom));
                        Assert.Equal("moved.mgt", restarted.MachineForTesting.MountedPlusDDiskName);
                        VerifyRemainder(restarted.MachineForTesting);
                        Assert.True(restarted.TryRestoreQuickStateSlot(0, _ => throw new InvalidOperationException(),
                            error => throw new InvalidOperationException(error), _ => movedRom));
                        Assert.True(restarted.MachineForTesting.HasPlusD);
                        Assert.Null(restarted.MachineForTesting.MountedPlusDDisk);
                        Assert.Equal(0xA5, restarted.MachineForTesting.PeekMemory(0x2100));

                        void Unchanged()
                        {
                            Assert.Same(current, restarted.MachineForTesting);
                            Assert.False(current.HasPlusD);
                            Assert.Equal(0x5A, current.PeekMemory(0x9000));
                        }
                    }

                    using var reopened = new MainForm(new QuickStateArchiveStore(archive));
                    reopened.Show();
                    Application.DoEvents();
                    using var reopenedPause = (IDisposable)Invoke(reopened, "AcquireEmulationPauseLease")!;
                    Assert.True(reopened.TryRestoreQuickStateSlot(1, _ => throw new InvalidOperationException("Disk path was not saved."),
                        error => throw new InvalidOperationException(error), _ => throw new InvalidOperationException("ROM path was not saved.")));
                    VerifyRemainder(reopened.MachineForTesting);
                }
                finally
                {
                    Directory.Delete(directory, recursive: true);
                }
            });

            static byte ReadNext(SpectrumMachine machine)
            {
                machine.Cpu.AddTStates((ulong)(machine.CurrentCpuClockHz / 31_250));
                Assert.Equal(3, machine.DebugReadPort(0xE3) & 3);
                return machine.DebugReadPort(0xFB);
            }

            static void VerifyRemainder(SpectrumMachine machine)
            {
                Assert.Equal(0xA5, machine.PeekMemory(0x2100));
                Assert.Equal(1, machine.DebugReadPort(0xE3) & 3);
                for (int i = 37; i < MgtImage.SectorSize; i++)
                    Assert.Equal((byte)i, ReadNext(machine));
                Assert.Equal(0, machine.DebugReadPort(0xE3) & 3);
            }
        }

        private static byte[] BuildTestDisk()
        {
            byte[] image = new byte[768];
            "EXTENDED CPC DSK File\r\nDisk-Info\r\n"u8.CopyTo(image);
            image[48] = image[49] = 1;
            image[52] = 2;
            "Track-Info\r\n"u8.CopyTo(image.AsSpan(256));
            image[256 + 21] = 1;
            image[256 + 24 + 2] = 1;
            image[256 + 24 + 6] = 128;
            for (int i = 0; i < 128; i++)
                image[512 + i] = (byte)i;
            return image;
        }

        [Fact]
        public void ReplaceRequiresConfirmationAndLoadUsesSelectedSlot()
        {
            RunSta(() =>
            {
                SpectrumRomSet romSet = SpectrumRomSet.Bundled128K(Path.Combine(AppContext.BaseDirectory, "ROMs"));
                var machine = new SpectrumMachine(romSet);
                var slots = new QuickStateSlot?[8];
                slots[3] = CreateSlot(machine, romSet, "Existing.sna");
                int saveCalls = 0;
                int deleteCalls = 0;
                int loadedIndex = -1;
                using var form = new QuickStateManagerForm(
                    index => slots[index],
                    index =>
                    {
                        saveCalls++;
                        return slots[index] = CreateSlot(machine, romSet, "Replacement.sna");
                    },
                    index =>
                    {
                        loadedIndex = index;
                        return true;
                    },
                    index =>
                    {
                        deleteCalls++;
                        return DeleteSlot(slots, index);
                    },
                    _ => false,
                    _ => false);

                form.Show();
                Application.DoEvents();
                Find<Button>(form, "QuickStateSave4").PerformClick();
                Assert.Equal(0, saveCalls);
                Assert.Equal("Existing.sna", Find<Label>(form, "QuickStateMedia4").Text);

                Find<Button>(form, "QuickStateDelete4").PerformClick();
                Assert.Equal(0, deleteCalls);
                Assert.NotNull(slots[3]);

                Find<Button>(form, "QuickStateLoad4").PerformClick();
                Application.DoEvents();
                Assert.Equal(3, loadedIndex);
                Assert.True(form.IsDisposed || !form.Visible);

                foreach (QuickStateSlot? slot in slots)
                    slot?.Dispose();
            });
        }

        private static QuickStateSlot CreateSlot(
            SpectrumMachine machine,
            SpectrumRomSet romSet,
            string mediaName)
        {
            var thumbnail = new Bitmap(160, 120);
            using (Graphics graphics = Graphics.FromImage(thumbnail))
                graphics.Clear(Color.Black);
            return new QuickStateSlot(
                machine.CaptureQuickState(),
                machine.CapturePersistentState(),
                romSet,
                mediaName,
                null,
                thumbnail);
        }

        private static bool DeleteSlot(QuickStateSlot?[] slots, int index)
        {
            QuickStateSlot? slot = slots[index];
            if (slot == null)
                return false;
            slots[index] = null;
            slot.Dispose();
            return true;
        }

        private static T Find<T>(Control root, string name) where T : Control =>
            Descendants(root).OfType<T>().Single(control => control.Name == name);

        private static IEnumerable<Control> Descendants(Control root)
        {
            foreach (Control child in root.Controls)
            {
                yield return child;
                foreach (Control descendant in Descendants(child))
                    yield return descendant;
            }
        }

        private static void RunSta(Action action)
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "The Quick State Manager test timed out.");
            if (failure != null)
                throw new Xunit.Sdk.XunitException(failure.ToString());
        }
    }
}
