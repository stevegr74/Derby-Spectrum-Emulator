using Derby.Pokes;

namespace Derby
{
    internal sealed class PokeImportForm : Form
    {
        private readonly IReadOnlyList<PokeDefinition> parsed;
        private readonly ComboBox destination = new()
        {
            Name = "PokeImportDestination", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill
        };
        private readonly TextBox newTitle = new() { Name = "PokeImportTitle", Dock = DockStyle.Fill };
        private readonly ListView list = new()
        {
            Name = "PokeImportList", View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill,
            MultiSelect = false, HideSelection = false
        };
        private readonly TextBox details = new()
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill
        };
        private readonly Button import = new() { Name = "ConfirmPokeImport", Text = "Import", AutoSize = true };

        public string? GameId => (destination.SelectedItem as Destination)?.Game.Id;
        public string NewTitle => newTitle.Text.Trim();

        public PokeImportForm(
            IReadOnlyList<PokeDefinition> parsed, IReadOnlyList<PokeGameDefinition> games,
            string suggestedTitle, string? suggestedGameId)
        {
            this.parsed = parsed;
            Text = "Import Pokes";
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(660, 455);
            MinimumSize = new Size(560, 420);
            StartPosition = FormStartPosition.CenterParent;
            EmulatorUiStyle.ApplyForm(this);
            list.Columns.Add("Cheat", 340);
            list.Columns.Add("Import status", 220);
            details.Font = EmulatorUiStyle.MonoFont(9F);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 6 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            AddWide(EmulatorUiStyle.CreateTitle("IMPORT POKES"), 0);
            layout.Controls.Add(new Label { Text = "Destination", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            layout.Controls.Add(destination, 1, 1);
            layout.Controls.Add(new Label { Text = "New game title", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
            layout.Controls.Add(newTitle, 1, 2);
            AddWide(list, 3);
            AddWide(details, 4);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            EmulatorUiStyle.StyleButton(import, primary: true);
            EmulatorUiStyle.StyleButton(cancel);
            import.DialogResult = DialogResult.OK;
            buttons.Controls.Add(import);
            buttons.Controls.Add(cancel);
            AddWide(buttons, 5);
            Controls.Add(layout);
            AcceptButton = import;
            CancelButton = cancel;

            destination.Items.Add("Create a game...");
            foreach (PokeGameDefinition game in games)
                destination.Items.Add(new Destination(game));
            newTitle.Text = suggestedTitle;
            destination.SelectedIndexChanged += (_, _) => RefreshReview();
            newTitle.TextChanged += (_, _) => UpdateImportButton();
            list.SelectedIndexChanged += (_, _) =>
            {
                details.Lines = list.SelectedItems.Count == 0
                    ? ["Select a cheat to inspect its writes. Import does not change Spectrum memory."]
                    : Describe(((PokeImportItem)list.SelectedItems[0].Tag!).Poke);
            };
            destination.SelectedIndex = Enumerable.Range(1, games.Count)
                .FirstOrDefault(index => games[index - 1].Id == suggestedGameId);

            void AddWide(Control control, int row)
            {
                layout.Controls.Add(control, 0, row);
                layout.SetColumnSpan(control, 2);
            }
        }

        private void RefreshReview()
        {
            newTitle.Enabled = GameId == null;
            list.Items.Clear();
            var game = (destination.SelectedItem as Destination)?.Game;
            foreach (PokeImportItem item in PokeUserLibrary.Review(parsed, game))
                list.Items.Add(new ListViewItem([item.Poke.Name, item.Status]) { Tag = item });
            if (list.Items.Count > 0)
                list.Items[0].Selected = true;
            UpdateImportButton();
        }

        private void UpdateImportButton() =>
            import.Enabled = (GameId != null || NewTitle.Length > 0) &&
                list.Items.Cast<ListViewItem>().Any(row => ((PokeImportItem)row.Tag!).CanImport);

        private static string[] Describe(PokeDefinition poke) => [
            .. poke.Writes.Select(write => $"{write.Target} = {write.Value:X2}H"),
            .. (poke.Inputs ?? []).Select(input => $"{input.Target} = Ask when applied")
        ];

        private sealed record Destination(PokeGameDefinition Game)
        {
            public override string ToString() => Game.Title;
        }
    }
}
