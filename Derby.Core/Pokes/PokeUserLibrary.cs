using System.Globalization;
using System.Text.Json;

namespace Derby.Pokes
{
    public sealed record PokeImportItem(PokeDefinition Poke, string Status, bool CanImport);

    public sealed record PokeVerificationScope(
        string GameId, string PokeId, string MediaSha256, SpectrumMachineModel Model,
        string MachineProfile, string Definition);

    public sealed record PokeVerification(PokeVerificationScope Scope, string TestedValues);

    public sealed class PokeUserLibrary
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true, IgnoreReadOnlyProperties = true
        };
        private readonly string path;
        private UserDocument document;

        private PokeUserLibrary(string path, UserDocument document)
        {
            this.path = path;
            this.document = document;
        }

        public static PokeUserLibrary Open(string path)
        {
            path = Path.GetFullPath(path);
            try
            {
                if (!File.Exists(path))
                    return new(path, new UserDocument(1, [], []));
                var data = JsonSerializer.Deserialize<UserDocument>(File.ReadAllText(path), JsonOptions);
                if (data is not { Version: 1, Games: not null, Verifications: not null } ||
                    data.Games.Any(game => game == null || string.IsNullOrWhiteSpace(game.Id) ||
                        string.IsNullOrWhiteSpace(game.Title) || game.Models == null || game.Models.Length == 0 ||
                        game.Pokes == null || game.Pokes.Any(poke => poke == null || poke.Writes == null ||
                            string.IsNullOrWhiteSpace(poke.Id) || string.IsNullOrWhiteSpace(poke.Name))) ||
                    data.Games.Select(game => game.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != data.Games.Length ||
                    data.Verifications.Any(item => item == null || item.Scope == null || item.TestedValues == null))
                    throw new InvalidDataException("The personal poke library is invalid or uses an unsupported version.");
                return new(path, data);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("The personal poke library could not be read.", exception);
            }
        }

        public PokeLibrary Combine(PokeLibrary bundled)
        {
            var games = bundled.Games.ToDictionary(game => game.Id, StringComparer.OrdinalIgnoreCase);
            foreach (UserGame local in document.Games)
            {
                if (games.TryGetValue(local.Id, out PokeGameDefinition? existing))
                {
                    var signatures = existing.Pokes.Select(Definition).ToHashSet(StringComparer.Ordinal);
                    games[local.Id] = existing with
                    {
                        Pokes = existing.Pokes.Concat(local.Pokes.Where(poke => signatures.Add(Definition(poke)))).ToArray()
                    };
                }
                else
                {
                    games.Add(local.Id, new PokeGameDefinition(local.Id, local.Title, [],
                        local.Models.ToHashSet(), new HashSet<string>(), local.Pokes));
                }
            }
            return new PokeLibrary(games.Values.OrderBy(game => game.Title, StringComparer.OrdinalIgnoreCase).ToArray());
        }

        public static IReadOnlyList<PokeImportItem> Review(
            IReadOnlyList<PokeDefinition> parsed, PokeGameDefinition? destination)
        {
            var known = destination?.Pokes.ToList() ?? [];
            var result = new List<PokeImportItem>(parsed.Count);
            foreach (PokeDefinition poke in parsed)
            {
                string definition = Definition(poke);
                if (known.Any(other => Definition(other) == definition))
                    result.Add(new(poke, "Already present", false));
                else if (known.Any(other => other.Name.Equals(poke.Name, StringComparison.OrdinalIgnoreCase)))
                    result.Add(new(poke, "Same name, different writes", false));
                else
                {
                    result.Add(new(poke, "Ready to import", true));
                    known.Add(poke);
                }
            }
            return result;
        }

        public (string GameId, int ImportedCount) Import(
            PokeLibrary bundled, IReadOnlyList<PokeDefinition> parsed,
            string? gameId, string newTitle)
        {
            PokeLibrary combined = Combine(bundled);
            PokeGameDefinition? destination = combined.Games.FirstOrDefault(game => game.Id == gameId);
            if (gameId != null && destination == null)
                throw new InvalidOperationException("The destination game is no longer in the library.");
            if (destination == null &&
                (string.IsNullOrWhiteSpace(newTitle) ||
                 combined.Games.Any(game => game.Title.Equals(newTitle.Trim(), StringComparison.OrdinalIgnoreCase))))
                throw new InvalidOperationException("Enter a new game title, or choose the existing game.");

            PokeDefinition[] additions = Review(parsed, destination).Where(item => item.CanImport)
                .Select(item => item.Poke with { Id = Guid.NewGuid().ToString("N") }).ToArray();
            string id = destination?.Id ?? Guid.NewGuid().ToString("N");
            if (additions.Length == 0)
                return (id, 0);
            UserGame local = document.Games.FirstOrDefault(game => game.Id == id) ??
                new UserGame(id, destination?.Title ?? newTitle.Trim(),
                    destination?.Models.ToArray() ?? Enum.GetValues<SpectrumMachineModel>(), []);
            Save(document with
            {
                Games = [.. document.Games.Where(game => game.Id != id),
                    local with { Pokes = [.. local.Pokes, .. additions] }]
            });
            return (id, additions.Length);
        }

        public static PokeVerificationScope? Scope(
            string gameId, PokeDefinition poke, PokeMediaIdentity? media, SpectrumMachineModel model, string profile)
        {
            if (media == null || media.Sha256.Length != 64 || !media.Sha256.All(Uri.IsHexDigit))
                return null;
            return new(gameId, poke.Id, media.Sha256.ToUpperInvariant(), model, profile, Definition(poke));
        }

        public PokeVerification? FindVerification(PokeVerificationScope scope) =>
            document.Verifications.FirstOrDefault(item => item.Scope == scope);

        public void SetVerification(PokeVerificationScope scope, string? testedValues)
        {
            PokeVerification[] retained = document.Verifications.Where(item => item.Scope != scope).ToArray();
            Save(document with
            {
                Verifications = testedValues == null ? retained : [.. retained, new PokeVerification(scope, testedValues)]
            });
        }

        private static string Definition(PokeDefinition poke) => string.Join(';',
            poke.Writes.Select(write => string.Create(CultureInfo.InvariantCulture,
                    $"{(int)write.Space}:{write.Bank}:{write.Address}:{write.Value}"))
                .Concat((poke.Inputs ?? []).Select(input => string.Create(CultureInfo.InvariantCulture,
                    $"{(int)input.Space}:{input.Bank}:{input.Address}:?")))
                .Order(StringComparer.Ordinal));

        private void Save(UserDocument updated)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(updated, JsonOptions));
                File.Move(temporary, path, overwrite: true);
                document = updated;
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private sealed record UserDocument(int Version, UserGame[] Games, PokeVerification[] Verifications);
        private sealed record UserGame(string Id, string Title, SpectrumMachineModel[] Models, PokeDefinition[] Pokes);
    }
}
