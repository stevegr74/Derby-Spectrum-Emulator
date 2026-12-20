using Derby.Pokes;

namespace Derby
{
    internal static class PokeValuePrompt
    {
        public static PokeWrite[]? Show(Form owner, IReadOnlyList<PokeInputTarget> inputs)
        {
            using var form = new Form
            {
                AutoScaleDimensions = new SizeF(96F, 96F), AutoScaleMode = AutoScaleMode.Dpi,
                Text = "Poke Values", ClientSize = new Size(390, 290),
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false
            };
            EmulatorUiStyle.ApplyForm(form);
            var rows = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 2, Padding = new Padding(12)
            };
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            var fields = new TextBox[inputs.Count];
            for (int index = 0; index < inputs.Count; index++)
            {
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
                rows.Controls.Add(new Label { Text = inputs[index].Target, Anchor = AnchorStyles.Left, AutoSize = true }, 0, index);
                fields[index] = new TextBox { Dock = DockStyle.Fill, AccessibleName = inputs[index].Target };
                rows.Controls.Add(fields[index], 1, index);
            }
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 45, FlowDirection = FlowDirection.RightToLeft };
            var next = new Button { Text = "Preview", AutoSize = true };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            EmulatorUiStyle.StyleButton(next, primary: true);
            EmulatorUiStyle.StyleButton(cancel);
            bottom.Controls.Add(next);
            bottom.Controls.Add(cancel);
            form.Controls.Add(rows);
            form.Controls.Add(bottom);
            form.Controls.Add(new Label
            {
                Text = "Enter a byte for each target (0-255 or hexadecimal).",
                Dock = DockStyle.Top, Height = 35, Padding = new Padding(12, 7, 0, 0)
            });
            form.AcceptButton = next;
            form.CancelButton = cancel;
            PokeWrite[]? result = null;
            next.Click += (_, _) =>
            {
                var writes = new PokeWrite[inputs.Count];
                for (int index = 0; index < writes.Length; index++)
                {
                    try
                    {
                        byte value = (byte)PokeLibrary.ParseNumber(fields[index].Text, 255, inputs[index].Target);
                        writes[index] = inputs[index].Resolve(value);
                    }
                    catch (InvalidDataException exception)
                    {
                        MessageBox.Show(form, exception.Message, "Enter a Poke Value", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        fields[index].Focus();
                        return;
                    }
                }
                result = writes;
                form.DialogResult = DialogResult.OK;
            };
            return form.ShowDialog(owner) == DialogResult.OK ? result : null;
        }
    }
}
