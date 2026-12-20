using Derby.Pokes;
using Xunit;

namespace Derby.Tests
{
    public sealed class PokeImportTests
    {
        private const string Trainer = """
            NExtra supplies
            M 8 32768 17 0
            Z 7 65534 256 9
            NUnlimited lives
            Z8 32769 0 1
            Y
            """;

        [Fact]
        public void ParsesGroupedMappedAndBankedWritesAndPrompts()
        {
            var parsed = PokeFileImporter.Parse("\uFEFF" + Trainer);
            Assert.Equal(2, parsed.Count);
            Assert.Equal("Extra supplies", parsed[0].Name);
            Assert.Equal(PokeWrite.Mapped(0x8000, 17), Assert.Single(parsed[0].Writes));
            Assert.Equal(PokeWrite.RamBank(7, 0x3FFE, 42), Assert.Single(parsed[0].Inputs!).Resolve(42));
            Assert.Equal(PokeWrite.Mapped(0x8001, 0), Assert.Single(parsed[1].Writes));
            Assert.Empty(parsed[1].Inputs!);
        }

        [Theory]
        [InlineData("NExample\nM 8 32768 1 0\nY")]
        [InlineData("NExample\nZ 8 32768 1 0")]
        [InlineData("NExample\nZ 8 16383 1 0\nY")]
        [InlineData("NExample\nZ 9 32768 1 0\nY")]
        [InlineData("NExample\nZ 8 32768 257 0\nY")]
        [InlineData("NExample\nM 8 32768 256 0\nZ 8 32768 1 0\nY")]
        public void RejectsMalformedTrainersBeforeTheyCanBeSaved(string text) =>
            Assert.Contains("POK line", Assert.Throws<InvalidDataException>(() => PokeFileImporter.Parse(text)).Message);

        [Fact]
        public void ImportKeepsBundledPokesAndVerificationIsScopedAndPersistent()
        {
            string folder = Directory.CreateTempSubdirectory().FullName;
            string path = Path.Combine(folder, "pokes-user.json");
            try
            {
                IReadOnlyList<PokeDefinition> parsed = PokeFileImporter.Parse(Trainer);
                const string gameId = "example";
                var existing = new PokeDefinition("original-lives", "Unlimited lives", "", [PokeWrite.Mapped(0x8002, 0)]);
                var game = new PokeGameDefinition(gameId, "Example", [], new HashSet<SpectrumMachineModel>
                    { SpectrumMachineModel.Spectrum48K, SpectrumMachineModel.Spectrum128K }, new HashSet<string>(), [existing]);
                var bundled = new PokeLibrary([game]);
                PokeUserLibrary local = PokeUserLibrary.Open(path);
                var review = PokeUserLibrary.Review(parsed, game);
                Assert.True(review[0].CanImport);
                Assert.False(review[1].CanImport);
                Assert.Equal("Same name, different writes", review[1].Status);
                Assert.False(File.Exists(path));
                Assert.Equal((gameId, 1), local.Import(bundled, parsed, gameId, ""));
                Assert.Single(bundled.Games[0].Pokes);
                Assert.Equal((gameId, 0), local.Import(bundled, parsed, gameId, ""));

                local = PokeUserLibrary.Open(path);
                var added = Assert.Single(local.Combine(bundled).Games[0].Pokes, poke => poke.Id != existing.Id);
                PokeMediaIdentity image = new("Example.tzx", new string('A', 64));
                var model = SpectrumMachineModel.Spectrum128K;
                PokeVerificationScope scope = PokeUserLibrary.Scope(gameId, added, image, model, "128K")!;
                Assert.Null(local.FindVerification(scope));
                local.SetVerification(scope, "RAM 7:3FFEH = 2AH");

                local = PokeUserLibrary.Open(path);
                Assert.Equal("RAM 7:3FFEH = 2AH", local.FindVerification(scope)!.TestedValues);
                Assert.Null(local.FindVerification(scope with { MediaSha256 = new string('B', 64) }));
                Assert.Null(local.FindVerification(scope with { Model = SpectrumMachineModel.Spectrum48K }));
                Assert.Null(local.FindVerification(scope with { MachineProfile = "+2A" }));
                var edited = added with { Writes = [PokeWrite.Mapped(0x8000, 18)] };
                Assert.Null(local.FindVerification(PokeUserLibrary.Scope(gameId, edited, image, model, "128K")!));
                local.SetVerification(scope, null);
                Assert.Null(PokeUserLibrary.Open(path).FindVerification(scope));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        [Fact]
        public void NewGameAndCheatSurviveReopenWithoutAReferenceToTheSource()
        {
            string folder = Directory.CreateTempSubdirectory().FullName;
            string path = Path.Combine(folder, "pokes-user.json");
            try
            {
                PokeUserLibrary.Open(path).Import(PokeLibrary.Empty, PokeFileImporter.Parse(Trainer), null, "Example");
                var game = Assert.Single(PokeUserLibrary.Open(path).Combine(PokeLibrary.Empty).Games);
                Assert.Equal("Example", game.Title);
                Assert.Equal(2, game.Pokes.Count);
                Assert.Empty(game.Sha256);
                Assert.True(game.Supports(SpectrumMachineModel.Spectrum128K));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
