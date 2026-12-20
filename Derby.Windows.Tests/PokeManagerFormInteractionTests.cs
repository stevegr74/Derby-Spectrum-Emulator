using System.Drawing;
using System.Windows.Forms;
using Derby.Pokes;
using Xunit;

namespace Derby.Tests
{
    public class PokeManagerFormInteractionTests
    {
        private const string Hash = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

        [Fact]
        public void Form_AppliesMatchedLibraryAndOneOffWritesAndRestoresLast()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    PokeLibrary library = PokeLibrary.Parse(
                        $$"""
                        {
                          "version": 1,
                          "games": [{
                            "id": "example",
                            "title": "Example Game",
                            "aliases": ["Example"],
                            "models": ["128K"],
                            "sha256": ["{{Hash}}"],
                            "pokes": [{
                              "id": "lives",
                              "name": "Infinite lives",
                              "description": "Test poke",
                              "writes": [{ "space": "mapped", "address": "8000H", "value": "2AH" }]
                            }]
                          }]
                        }
                        """);
                    var memory = new Dictionary<string, byte> { ["Mapped 8000H"] = 0x11, ["Mapped 9000H"] = 0x22 };
                    var applications = new Stack<PokeApplication>();
                    IReadOnlyList<PokeWritePreview> Preview(IReadOnlyList<PokeWrite> writes) =>
                        writes.Select(write => new PokeWritePreview(write, memory.GetValueOrDefault(write.Target))).ToArray();
                    PokeApplication Apply(IReadOnlyList<PokeWrite> writes)
                    {
                        AppliedPokeWrite[] applied = writes
                            .Select(write => new AppliedPokeWrite(write, memory.GetValueOrDefault(write.Target)))
                            .ToArray();
                        foreach (PokeWrite write in writes)
                            memory[write.Target] = write.Value;
                        var application = new PokeApplication(DateTimeOffset.UtcNow, applied);
                        applications.Push(application);
                        return application;
                    }
                    (bool Success, string Message) Restore()
                    {
                        PokeApplication application = applications.Pop();
                        foreach (AppliedPokeWrite write in application.Writes)
                            memory[write.Write.Target] = write.OriginalValue;
                        return (true, "Restored.");
                    }

                    using var form = new PokeManagerForm(
                        library,
                        new PokeMediaIdentity("Example Game.tzx", Hash),
                        SpectrumMachineModel.Spectrum128K,
                        Preview,
                        Apply,
                        () => applications.Count > 0,
                        Restore,
                        (_, _) => true);
                    form.Show();
                    Application.DoEvents();

                    ComboBox games = Control<ComboBox>(form, "PokeGameSelector");
                    CheckedListBox pokes = Control<CheckedListBox>(form, "PokeList");
                    Label match = Control<Label>(form, "PokeMatchLabel");
                    ListView preview = Control<ListView>(form, "PokeLibraryPreview");
                    Button applyLibrary = Control<Button>(form, "ApplyLibraryPokes");
                    Button restore = Control<Button>(form, "RestoreLastPoke");
                    Assert.Equal(2, games.Items.Count);
                    Assert.Equal(DockStyle.Bottom, games.Dock);
                    Assert.True(games.Right <= games.Parent!.ClientSize.Width);
                    Assert.Equal("Choose a game...", games.Items[0]!.ToString());
                    Assert.Equal("Example Game", games.SelectedItem!.ToString());
                    Assert.Contains("Exact game match", match.Text);
                    Assert.DoesNotContain("[MATCH]", games.SelectedItem.ToString());
                    Assert.Single(pokes.Items);
                    Assert.Equal("Infinite lives", pokes.GetItemText(pokes.Items[0]));
                    Assert.Single(preview.Items);
                    Assert.Equal("11H", preview.Items[0].SubItems[1].Text);
                    Assert.Equal("2AH", preview.Items[0].SubItems[2].Text);

                    pokes.SetItemChecked(0, true);
                    Application.DoEvents();
                    applyLibrary.PerformClick();
                    Application.DoEvents();
                    Assert.Equal(0x2A, memory["Mapped 8000H"]);
                    Assert.True(restore.Enabled);
                    restore.PerformClick();
                    Application.DoEvents();
                    Assert.Equal(0x11, memory["Mapped 8000H"]);

                    TabControl tabs = Control<TabControl>(form, "PokeTabs");
                    tabs.SelectedIndex = 1;
                    Control<TextBox>(form, "PokeAddressText").Text = "9000H";
                    Control<TextBox>(form, "PokeValueText").Text = "44H";
                    Control<Button>(form, "AddPendingPoke").PerformClick();
                    Application.DoEvents();
                    ListView pending = Control<ListView>(form, "PokePendingList");
                    Assert.Single(pending.Items);
                    Assert.Equal("22H", pending.Items[0].SubItems[1].Text);
                    Assert.Equal("44H", pending.Items[0].SubItems[2].Text);
                    Control<Button>(form, "ApplyPendingPokes").PerformClick();
                    Application.DoEvents();
                    Assert.Equal(0x44, memory["Mapped 9000H"]);
                    Assert.Empty(pending.Items);

                    Rectangle client = form.RectangleToScreen(form.ClientRectangle);
                    foreach (Control control in Descendants(form).Where(control => control.Visible && control.Width > 0 && control.Height > 0))
                    {
                        Rectangle bounds = control.RectangleToScreen(control.ClientRectangle);
                        Assert.True(
                            client.IntersectsWith(bounds),
                            $"{control.GetType().Name} '{control.Name}' with text '{control.Text}' is outside the client area: {bounds}.");
                    }
                    form.Close();
                    Application.DoEvents();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "The Poke Manager interaction test timed out.");
            if (failure != null)
                throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        [Fact]
        public void Form_DoesNotSelectAnUnmatchedLibraryGame()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    PokeLibrary library = PokeLibrary.Parse(
                        $$"""
                        {
                          "version": 1,
                          "games": [{
                            "id": "unrelated-game",
                            "title": "Unrelated Game",
                            "models": ["128K"],
                            "sha256": ["{{Hash}}"],
                            "pokes": [{
                              "id": "infinite-lives",
                              "name": "Infinite lives",
                              "writes": [{ "space": "mapped", "address": "8000H", "value": "2AH" }]
                            }]
                          }]
                        }
                        """);
                    using var form = new PokeManagerForm(
                        library,
                        new PokeMediaIdentity("Different Game.z80", new string('B', 64)),
                        SpectrumMachineModel.Spectrum128K,
                        writes => writes.Select(write => new PokeWritePreview(write, 0)).ToArray(),
                        writes => new PokeApplication(DateTimeOffset.UtcNow, writes.Select(write => new AppliedPokeWrite(write, 0)).ToArray()),
                        () => false,
                        () => (false, "Nothing to restore."),
                        (_, _) => true);
                    form.Show();
                    Application.DoEvents();

                    ComboBox games = Control<ComboBox>(form, "PokeGameSelector");
                    Assert.Equal("Choose a game...", games.SelectedItem!.ToString());
                    Assert.Empty(Control<CheckedListBox>(form, "PokeList").Items);
                    Assert.Empty(Control<ListView>(form, "PokeLibraryPreview").Items);
                    Assert.False(Control<Button>(form, "ApplyLibraryPokes").Enabled);
                    Assert.Contains("No matching game found", Control<Label>(form, "PokeMatchLabel").Text);
                    form.Close();
                    Application.DoEvents();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "The unmatched-library Poke Manager test timed out.");
            if (failure != null)
                throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        [Fact]
        public void Form_KeepsOneOffWorkflowAvailableWithEmptyLibrary()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var form = new PokeManagerForm(
                        PokeLibrary.Empty,
                        null,
                        SpectrumMachineModel.Spectrum48K,
                        writes => writes.Select(write => new PokeWritePreview(write, 0)).ToArray(),
                        writes => new PokeApplication(DateTimeOffset.UtcNow, writes.Select(write => new AppliedPokeWrite(write, 0)).ToArray()),
                        () => false,
                        () => (false, "Nothing to restore."),
                        (_, _) => true);
                    form.Show();
                    Application.DoEvents();

                    Assert.False(Control<ComboBox>(form, "PokeGameSelector").Enabled);
                    Assert.False(Control<Button>(form, "ApplyLibraryPokes").Enabled);
                    Assert.False(Control<Button>(form, "ApplyPendingPokes").Enabled);
                    Assert.True(Control<TabControl>(form, "PokeTabs").TabPages[1].Enabled);
                    form.Close();
                    Application.DoEvents();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "The empty-library Poke Manager test timed out.");
            if (failure != null)
                throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        [Fact]
        public void Form_ReviewsImportAndVerifiesAnIndividuallyAppliedCheatAcrossReopen()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                string folder = Directory.CreateTempSubdirectory().FullName;
                try
                {
                    string path = Path.Combine(folder, "pokes-user.json");
                    const string trainer = "NSet lives\nM 8 32768 4 0\nZ 8 32769 256 99\nY\n";
                    var image = new PokeMediaIdentity("Example.tzx", Hash);
                    var recentlyApplied = new Dictionary<PokeVerificationScope, string>();
                    var memory = new Dictionary<ushort, byte> { [32768] = 1, [32769] = 2 };
                    PokeApplication? last = null;
                    bool provideValue = false;
                    PokeManagerForm Create(PokeMediaIdentity identity, string machineProfile) =>
                        new(PokeLibrary.Empty, identity, SpectrumMachineModel.Spectrum128K,
                            writes => writes.Select(write => new PokeWritePreview(write, memory[write.Address])).ToArray(),
                            writes =>
                            {
                                last = new PokeApplication(DateTimeOffset.UtcNow,
                                    writes.Select(write => new AppliedPokeWrite(write, memory[write.Address])).ToArray());
                                foreach (PokeWrite write in writes)
                                    memory[write.Address] = write.Value;
                                return last;
                            },
                            () => last != null,
                            () =>
                            {
                                foreach (var write in last!.Writes)
                                    memory[write.Write.Address] = write.OriginalValue;
                                last = null;
                                return (true, "Restored.");
                            },
                            (_, _) => true, PokeUserLibrary.Open(path), recentlyApplied, machineProfile,
                            inputs => provideValue ? inputs.Select(input => input.Resolve(7)).ToArray() : null,
                            () => true);

                    using (var form = Create(image, "128K"))
                    {
                        form.Show();
                        Application.DoEvents();
                        using var review = new System.Windows.Forms.Timer { Interval = 25 };
                        bool accept = false;
                        review.Tick += (_, _) =>
                        {
                            if (Application.OpenForms.OfType<PokeImportForm>().SingleOrDefault() is not { } dialog)
                                return;
                            review.Stop();
                            if (accept)
                                Control<Button>(dialog, "ConfirmPokeImport").PerformClick();
                            else
                                dialog.DialogResult = DialogResult.Cancel;
                        };

                        review.Start();
                        form.ReviewImport("Example.pok", trainer);
                        Assert.False(File.Exists(path));
                        accept = true;
                        review.Start();
                        form.ReviewImport("Example.pok", trainer);
                        Assert.True(File.Exists(path));
                        Assert.Equal(new byte[] { 1, 2 }, new[] { memory[32768], memory[32769] });

                        var pokes = Control<CheckedListBox>(form, "PokeList");
                        Assert.Single(pokes.Items);
                        Assert.Contains("Ask on apply",
                            Control<ListView>(form, "PokeLibraryPreview").Items[1].SubItems[2].Text);
                        Assert.False(Control<Button>(form, "VerifyLibraryPoke").Enabled);
                        pokes.SetItemChecked(0, true);
                        Application.DoEvents();
                        Control<Button>(form, "ApplyLibraryPokes").PerformClick();
                        Assert.Null(last);
                        provideValue = true;
                        Control<Button>(form, "ApplyLibraryPokes").PerformClick();
                        Assert.Equal(new byte[] { 4, 7 }, new[] { memory[32768], memory[32769] });
                        Assert.True(Control<Button>(form, "VerifyLibraryPoke").Enabled);
                        form.Close();
                    }

                    using (var form = Create(image, "128K"))
                    {
                        form.Show();
                        Application.DoEvents();
                        Control<Button>(form, "VerifyLibraryPoke").PerformClick();
                        Assert.Contains("Verified with Mapped 8001H = 07H", Control<Label>(form, "PokeDescription").Text);
                        Control<Button>(form, "RestoreLastPoke").PerformClick();
                        Assert.Equal(new byte[] { 1, 2 }, new[] { memory[32768], memory[32769] });
                        form.Close();
                    }

                    using (var form = Create(image, "+2A"))
                    {
                        form.Show();
                        Application.DoEvents();
                        Assert.Contains("Unverified", Control<Label>(form, "PokeDescription").Text);
                        Assert.False(Control<Button>(form, "VerifyLibraryPoke").Enabled);
                        form.Close();
                    }
                    using (var form = Create(image, "128K"))
                    {
                        form.Show();
                        Application.DoEvents();
                        var verify = Control<Button>(form, "VerifyLibraryPoke");
                        Assert.Equal("Clear Verified", verify.Text);
                        verify.PerformClick();
                        Assert.Contains("Unverified", Control<Label>(form, "PokeDescription").Text);
                        Assert.False(verify.Enabled);
                        form.Close();
                    }
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    Directory.Delete(folder, recursive: true);
                }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "The POK import interaction test timed out.");
            if (failure != null)
                throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        private static T Control<T>(Control root, string name) where T : Control =>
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
    }
}
