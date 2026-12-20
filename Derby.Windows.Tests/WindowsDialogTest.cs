using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using Xunit;
using Xunit.Sdk;

namespace Derby.Tests;

// Keep modal WinForms tests away from other collections that can open windows or pump messages.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WindowsDialogCollection
{
    public const string Name = "Windows modal dialogs";
}

internal static class WindowsDialogTest
{
    public static void Run<TDialog>(Form owner, Action open, Action<TDialog> interact, Func<TDialog, bool>? matches = null)
        where TDialog : Form
    {
        ExceptionDispatchInfo? failure = null;
        bool handled = false;
        var elapsed = Stopwatch.StartNew();
        using var timer = new System.Windows.Forms.Timer { Interval = 20 };
        timer.Tick += (_, _) =>
        {
            Form[] dialogs = owner.OwnedForms.Where(form => form.Modal && form.Visible).ToArray();
            TDialog? expected = dialogs.OfType<TDialog>().FirstOrDefault(dialog => matches == null || matches(dialog));
            if (expected == null && elapsed.Elapsed < TimeSpan.FromSeconds(5))
                return;

            timer.Stop();
            try
            {
                if (expected == null)
                    throw new XunitException($"Timed out waiting for {typeof(TDialog).Name} owned by {owner.GetType().Name}.");
                interact(expected);
                handled = true;
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                foreach (Form dialog in dialogs)
                    if (!dialog.IsDisposed && dialog.Modal && dialog.DialogResult == DialogResult.None)
                        dialog.Close();
            }
        };

        timer.Start();
        open();
        timer.Stop();
        failure?.Throw();
        Assert.True(handled, $"The open action returned without showing {typeof(TDialog).Name} for {owner.GetType().Name}.");
    }
}
