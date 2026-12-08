namespace Derby
{
    public sealed class EmulationPresentationState
    {
        private readonly object sync = new();
        private readonly byte[] screenBankData = new byte[0x4000];
        private int borderColor;
        private BorderFrame? borderFrame;
        private UlaFrame? ulaFrame;
        private bool flashPhase;
        private bool isDiskAccessActive;
        private long version;
        private long notBefore;

        public bool HasValue
        {
            get
            {
                lock (sync)
                    return version != 0;
            }
        }

        public void Publish(SpectrumMachine machine, long notBefore = 0)
        {
            if (machine == null)
                throw new ArgumentNullException(nameof(machine));

            byte[] source = machine.GetScreenBankData();
            lock (sync)
            {
                Buffer.BlockCopy(source, 0, screenBankData, 0, screenBankData.Length);
                borderColor = machine.BorderColor;
                borderFrame = machine.LastCompletedBorderFrame;
                ulaFrame = machine.LastCompletedUlaFrame;
                flashPhase = machine.FlashPhase;
                isDiskAccessActive = machine.IsDiskAccessActive;
                this.notBefore = notBefore;
                version++;
            }
        }

        public bool TryCapture(out EmulationPresentationSnapshot snapshot) => TryCaptureAfter(0, out snapshot);

        public bool TryCaptureAfter(long lastVersion, out EmulationPresentationSnapshot snapshot, long now = long.MaxValue)
        {
            lock (sync)
            {
                if (version <= lastVersion || notBefore > now)
                {
                    snapshot = default;
                    return false;
                }

                snapshot = new EmulationPresentationSnapshot(
                    (byte[])screenBankData.Clone(),
                    borderColor,
                    borderFrame,
                    ulaFrame,
                    flashPhase,
                    isDiskAccessActive,
                    version,
                    notBefore);
                return true;
            }
        }
    }

    public readonly record struct EmulationPresentationSnapshot(
        byte[] ScreenBankData,
        int BorderColor,
        BorderFrame? BorderFrame,
        UlaFrame? UlaFrame,
        bool FlashPhase,
        bool IsDiskAccessActive = false,
        long Version = 0,
        long NotBefore = 0);
}
