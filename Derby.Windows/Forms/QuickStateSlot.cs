using Derby.Pokes;

namespace Derby
{
    internal sealed class QuickStateSlot : IDisposable
    {
        public QuickStateSlot(
            SpectrumMachine.QuickState state,
            byte[] persistentState,
            SpectrumRomSet romSet,
            string? mediaDisplayName,
            PokeMediaIdentity? mediaIdentity,
            Bitmap thumbnail,
            QuickStateDiskReference? disk = null, QuickStateDiskReference? plusDFirmware = null)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            PersistentState = persistentState ?? throw new ArgumentNullException(nameof(persistentState));
            RomSet = romSet ?? throw new ArgumentNullException(nameof(romSet));
            MediaDisplayName = mediaDisplayName;
            MediaIdentity = mediaIdentity;
            Thumbnail = thumbnail ?? throw new ArgumentNullException(nameof(thumbnail));
            CapturedAtUtc = state.CapturedAtUtc;
            Disk = disk;
            PlusDFirmware = plusDFirmware;
        }

        private QuickStateSlot(
            byte[] persistentState,
            SpectrumRomSet romSet,
            string? mediaDisplayName,
            PokeMediaIdentity? mediaIdentity,
            Bitmap thumbnail,
            DateTime capturedAtUtc,
            QuickStateDiskReference? disk, QuickStateDiskReference? plusDFirmware)
        {
            PersistentState = persistentState ?? throw new ArgumentNullException(nameof(persistentState));
            RomSet = romSet ?? throw new ArgumentNullException(nameof(romSet));
            MediaDisplayName = mediaDisplayName;
            MediaIdentity = mediaIdentity;
            Thumbnail = thumbnail ?? throw new ArgumentNullException(nameof(thumbnail));
            CapturedAtUtc = capturedAtUtc;
            Disk = disk;
            PlusDFirmware = plusDFirmware;
        }

        public SpectrumMachine.QuickState? State { get; }
        public byte[] PersistentState { get; }
        public SpectrumRomSet RomSet { get; }
        public string? MediaDisplayName { get; }
        public PokeMediaIdentity? MediaIdentity { get; }
        public Bitmap Thumbnail { get; }
        public DateTime CapturedAtUtc { get; }
        public QuickStateDiskReference? Disk { get; set; }
        public QuickStateDiskReference? PlusDFirmware { get; set; }

        public static QuickStateSlot FromPersistent(
            byte[] persistentState,
            SpectrumRomSet romSet,
            string? mediaDisplayName,
            PokeMediaIdentity? mediaIdentity,
            Bitmap thumbnail,
            DateTime capturedAtUtc,
            QuickStateDiskReference? disk = null, QuickStateDiskReference? plusDFirmware = null) =>
            new(persistentState, romSet, mediaDisplayName, mediaIdentity, thumbnail, capturedAtUtc, disk, plusDFirmware);

        public void Dispose() => Thumbnail.Dispose();
    }
}
