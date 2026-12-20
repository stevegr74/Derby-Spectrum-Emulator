using Derby.Pokes;

namespace Derby
{
    public sealed partial class PokeManagerForm
    {
        private readonly PokeLibrary bundledLibrary;
        private readonly PokeUserLibrary? userLibrary;
        private readonly PokeMediaIdentity? media;
        private readonly SpectrumMachineModel model;
        private readonly string machineProfile;
        private readonly Dictionary<PokeVerificationScope, string> recentlyApplied;
        private readonly Func<IReadOnlyList<PokeInputTarget>, PokeWrite[]?> requestValues;
        private readonly Func<bool> confirmVerified;
        private readonly Button importButton = new()
        {
            Name = "ImportPokeFile", Text = "Import .POK...", Width = 150, Height = 34
        };
        private readonly Button verifyButton = new()
        {
            Name = "VerifyLibraryPoke", Text = "Mark Verified", Width = 130, Height = 34, Enabled = false
        };

        private PokeLibrary CombinedLibrary => userLibrary?.Combine(bundledLibrary) ?? bundledLibrary;

        private void ImportPokes()
        {
            if (userLibrary == null)
                return;
            using var picker = new OpenFileDialog
            {
                Title = "Choose a Poke File", Filter = "Spectrum poke files (*.pok)|*.pok",
                CheckFileExists = true, RestoreDirectory = true
            };
            if (picker.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                using var reader = new StreamReader(picker.FileName);
                var chars = new char[PokeFileImporter.MaximumCharacters + 1];
                int count = reader.ReadBlock(chars, 0, chars.Length);
                ReviewImport(Path.GetFileName(picker.FileName), new string(chars, 0, count));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                InvalidDataException or InvalidOperationException)
            {
                SetStatus(exception.Message, true);
            }
        }

        internal void ReviewImport(string fileName, string contents)
        {
            if (userLibrary == null)
                return;
            IReadOnlyList<PokeDefinition> parsed = PokeFileImporter.Parse(contents);
            PokeLibrary combined = CombinedLibrary;
            string title = Path.GetFileNameWithoutExtension(fileName);
            var suggestions = combined.FindMatches(new PokeMediaIdentity(fileName, ""), model)
                .Where(match => match.Kind == PokeMatchKind.Alias).ToArray();
            string? suggestedGame = suggestions.Length == 1
                ? suggestions[0].Game.Id : (gameSelector.SelectedItem as GameChoice)?.Match.Game.Id;
            using var dialog = new PokeImportForm(parsed, combined.Games, title, suggestedGame);
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;
            var (gameId, imported) = userLibrary.Import(bundledLibrary, parsed, dialog.GameId, dialog.NewTitle);
            matches = CombinedLibrary.FindMatches(media, model);
            PopulateGames(gameId);
            SetStatus($"Imported {imported} cheat(s). No Spectrum memory was changed.", false);
        }

        private PokeVerificationScope? VerificationScope(PokeDefinition poke) =>
            gameSelector.SelectedItem is GameChoice choice
                ? PokeUserLibrary.Scope(choice.Match.Game.Id, poke, media, model, machineProfile) : null;

        private void UpdateVerificationControls()
        {
            verifyButton.Enabled = false;
            verifyButton.Text = "Mark Verified";
            if (pokeList.SelectedItem is not PokeDefinition poke)
            {
                descriptionLabel.Text = "Select a poke to inspect its writes.";
                return;
            }

            var scope = VerificationScope(poke);
            PokeVerification? verification = scope == null ? null : userLibrary?.FindVerification(scope);
            bool canMark = scope != null && recentlyApplied.TryGetValue(scope, out string? applied) &&
                verification?.TestedValues != applied;
            verifyButton.Enabled = userLibrary != null && (canMark || verification != null);
            if (!canMark && verification != null)
                verifyButton.Text = "Clear Verified";

            string state = verification switch
            {
                { TestedValues.Length: 0 } => "Verified for this media and machine",
                { } => $"Verified with {verification.TestedValues}",
                null when canMark => "Test in gameplay, then return to mark verified.",
                null when scope == null => "Load a game image to verify this cheat.",
                _ => "Unverified for this media and machine"
            };
            descriptionLabel.Text = string.IsNullOrWhiteSpace(poke.Description)
                ? $"{poke.Name}\r\n{state}" : $"{poke.Name}\r\n{poke.Description}\r\n{state}";
        }

        private void ChangeVerification()
        {
            if (userLibrary == null || pokeList.SelectedItem is not PokeDefinition poke ||
                VerificationScope(poke) is not { } scope)
                return;
            var saved = userLibrary.FindVerification(scope);
            try
            {
                if (recentlyApplied.TryGetValue(scope, out string? values) && saved?.TestedValues != values)
                {
                    if (!confirmVerified())
                        return;
                    userLibrary.SetVerification(scope, values);
                    SetStatus("Marked verified for this game image and machine.", false);
                }
                else if (saved != null)
                {
                    userLibrary.SetVerification(scope, null);
                    recentlyApplied.Remove(scope);
                    SetStatus("Verification mark cleared.", false);
                }
                UpdateVerificationControls();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                SetStatus(exception.Message, true);
            }
        }

        private bool ConfirmVerified() => MessageBox.Show(this,
            "Did you confirm this cheat works in gameplay on the current game image and machine?",
            "Mark Poke Verified", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
            == DialogResult.Yes;
    }
}
