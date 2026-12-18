using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Derby.Z80;

namespace Derby
{
    public enum SzxMachineProfile
    {
        Spectrum48K = 1,
        Spectrum128K = 2,
        Plus2 = 3,
        Plus2A = 4,
        Plus3 = 5
    }

    public static class SzxSnapshotLoader
    {
        private const int FileHeaderSize = 8;
        private const int BlockHeaderSize = 8;
        private const int RamBankSize = 16 * 1024;
        private const byte SupportedMajorVersion = 1;
        private const byte AlternateTimingsFlag = 0x01;
        private const ushort CompressedRamFlag = 0x0001;
        private const byte FullerBoxAyFlag = 0x01;
        private const byte MelodikAyFlag = 0x02;
        private const int MaxFrameInstructionOverrunTStates = 256;

        private static readonly HashSet<string> UnsupportedHardwareBlocks = new(StringComparer.Ordinal)
        {
            "ROM\0", "USPE", "DRUM", "TAPE", "IF2R", "AMXM",
            "IF1\0", "MDRV", "DSK\0", "LEC\0", "LCRP",
            "SCLD", "B128", "BDSK", "GS\0\0", "GSRP", "COVX", "DOCK",
            "ZXAT", "ATRP", "ZXCF", "CFRP", "PLSD", "PDSK", "OPUS",
            "ODSK", "SIDE", "DIDE", "DIRP", "DMMC", "DMRP", "SNET",
            "SNEF", "SNER", "PLTT", "ZMMC"
        };

        public static void Load(SpectrumMachine machine, string path)
        {
            ArgumentNullException.ThrowIfNull(machine);
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Snapshot path must be provided.", nameof(path));

            Load(machine, File.ReadAllBytes(path));
        }

        public static void Load(SpectrumMachine machine, byte[] data)
        {
            ArgumentNullException.ThrowIfNull(machine);
            ArgumentNullException.ThrowIfNull(data);

            ParsedSnapshot snapshot = Parse(data, desktop: false);
            Apply(machine, snapshot);
        }

        public static SpectrumMachine LoadDesktop(byte[] data, Func<SzxMachineProfile, SpectrumMachine> createMachine)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(createMachine);
            ParsedSnapshot snapshot = Parse(data, desktop: true);
            SpectrumMachine machine = createMachine(snapshot.Profile);
            Apply(machine, snapshot);
            return machine;
        }

        private static ParsedSnapshot Parse(byte[] data, bool desktop)
        {
            if (data.Length < FileHeaderSize)
                throw new InvalidOperationException("File is too small to be a valid .szx snapshot.");
            if (Encoding.ASCII.GetString(data, 0, 4) != "ZXST")
                throw new InvalidOperationException("Invalid .szx file signature.");
            if (data[4] != SupportedMajorVersion)
                throw new NotSupportedException($"SZX major version {data[4]} is not supported.");
            if ((data[7] & AlternateTimingsFlag) != 0)
                throw new NotSupportedException("SZX snapshots using alternate machine timings are not supported.");
            if ((data[7] & ~AlternateTimingsFlag) != 0)
                throw new NotSupportedException($"SZX header flags 0x{data[7]:X2} are not supported.");

            var profile = (SzxMachineProfile)data[6];
            if (!Enum.IsDefined(profile) || (!desktop && profile is not (SzxMachineProfile.Spectrum48K or SzxMachineProfile.Spectrum128K)))
                throw new NotSupportedException($"SZX machine id {data[6]} is not supported by this loader.");
            SpectrumMachineModel model = profile == SzxMachineProfile.Spectrum48K
                ? SpectrumMachineModel.Spectrum48K : SpectrumMachineModel.Spectrum128K;

            CpuState? cpu = null;
            SpectrumState? spectrum = null;
            AyState? ay = null;
            bool? plus3Motor = null;
            var ramBanks = new Dictionary<int, byte[]>();
            int offset = FileHeaderSize;

            while (offset < data.Length)
            {
                if (data.Length - offset < BlockHeaderSize)
                    throw new InvalidOperationException("Truncated .szx block header.");

                string id = Encoding.Latin1.GetString(data, offset, 4);
                uint size = ReadDword(data, offset + 4);
                offset += BlockHeaderSize;
                if (size > int.MaxValue || size > data.Length - offset)
                    throw new InvalidOperationException($"SZX block '{DisplayId(id)}' is truncated.");

                int length = (int)size;
                if (UnsupportedHardwareBlocks.Contains(id))
                    throw new NotSupportedException($"SZX block '{DisplayId(id)}' requires unsupported hardware state.");

                switch (id)
                {
                    case "Z80R":
                        if (cpu != null)
                            throw new InvalidOperationException("SZX snapshot contains more than one Z80R block.");
                        cpu = ParseCpu(data, offset, length);
                        break;

                    case "SPCR":
                        if (spectrum != null)
                            throw new InvalidOperationException("SZX snapshot contains more than one SPCR block.");
                        spectrum = ParseSpectrum(data, offset, length, profile);
                        break;

                    case "RAMP":
                        (int bank, byte[] page) = ParseRamPage(data, offset, length);
                        if (!ramBanks.TryAdd(bank, page))
                            throw new InvalidOperationException($"SZX snapshot contains duplicate RAM page {bank}.");
                        break;

                    case "AY\0\0":
                        if (ay != null)
                            throw new InvalidOperationException("SZX snapshot contains more than one AY block.");
                        ay = ParseAy(data, offset, length, profile);
                        break;

                    case "+3\0\0":
                        if (profile != SzxMachineProfile.Plus3)
                            throw new NotSupportedException("SZX +3 drive metadata requires the +3 machine profile.");
                        if (plus3Motor.HasValue || length != 2 || data[offset + 1] > 1)
                            throw new InvalidOperationException("SZX +3 drive metadata is invalid.");
                        if (data[offset] != 1)
                            throw new NotSupportedException("Only a single empty +3 drive can be restored from SZX.");
                        plus3Motor = data[offset + 1] != 0;
                        break;

                    case "MFCE":
                        ValidateDormantMultiface(data, offset, length);
                        break;

                    case "ZXPR":
                        if (length < 2 && desktop)
                            throw new InvalidOperationException("SZX ZX Printer block is too short.");
                        if (!desktop || ReadWord(data, offset) != 0)
                            throw new NotSupportedException("SZX ZX Printer block requires unsupported hardware state.");
                        break;

                    case "KEYB":
                        ValidateKeyboard(data, offset, length, model);
                        break;

                    case "JOY\0":
                        ValidateJoystick(data, offset, length);
                        break;
                }

                offset += length;
            }

            if (cpu == null)
                throw new InvalidOperationException("SZX snapshot is missing the required Z80R block.");
            if (spectrum == null)
                throw new InvalidOperationException("SZX snapshot is missing the required SPCR block.");
            if (plus3Motor.HasValue && plus3Motor.Value != ((spectrum.Port1ffd & 8) != 0))
                throw new InvalidOperationException("SZX +3 drive motor state disagrees with port 1FFD.");

            int[] requiredBanks = model == SpectrumMachineModel.Spectrum48K
                ? new[] { 5, 2, 0 }
                : new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
            foreach (int bank in requiredBanks)
            {
                if (!ramBanks.ContainsKey(bank))
                    throw new InvalidOperationException($"SZX snapshot is missing required RAM page {bank}.");
            }

            if (model == SpectrumMachineModel.Spectrum48K)
            {
                foreach (int bank in ramBanks.Keys)
                {
                    if (bank != 5 && bank != 2 && bank != 0)
                        throw new NotSupportedException($"48K SZX snapshot contains unsupported RAM page {bank}.");
                }
            }

            if (model == SpectrumMachineModel.Spectrum128K && ay == null)
                throw new InvalidOperationException("128K SZX snapshot is missing the required AY block.");

            int frameTStates = model == SpectrumMachineModel.Spectrum48K
                ? SpectrumMachine.FrameTStates48
                : SpectrumMachine.FrameTStates128;
            if (cpu.FrameCycles >= frameTStates + MaxFrameInstructionOverrunTStates)
            {
                throw new InvalidOperationException(
                    $"SZX CPU frame position {cpu.FrameCycles} exceeds the supported end-of-frame instruction overrun.");
            }

            return new ParsedSnapshot(profile, model, cpu, spectrum, ay, ramBanks);
        }

        private static CpuState ParseCpu(byte[] data, int offset, int length)
        {
            if (length < 37)
                throw new InvalidOperationException("SZX Z80R block is too short.");

            byte iff1 = data[offset + 26];
            byte iff2 = data[offset + 27];
            byte interruptMode = data[offset + 28];
            byte holdInterruptCycles = data[offset + 33];
            byte flags = data[offset + 34];
            if (iff1 > 1 || iff2 > 1)
                throw new InvalidOperationException("SZX Z80R block contains an invalid interrupt flip-flop value.");
            if (interruptMode > 2)
                throw new InvalidOperationException($"SZX Z80R block contains invalid interrupt mode {interruptMode}.");
            if (holdInterruptCycles > 48)
                throw new InvalidOperationException("SZX Z80R interrupt hold value exceeds 48 T-states.");
            if ((flags & ~0x07) != 0)
                throw new NotSupportedException($"SZX Z80R flags 0x{flags:X2} are not supported.");
            if ((flags & 0x03) == 0x03)
                throw new InvalidOperationException("SZX Z80R block cannot be both halted and interrupt-suppressed.");

            return new CpuState(
                ReadWord(data, offset), ReadWord(data, offset + 2), ReadWord(data, offset + 4), ReadWord(data, offset + 6),
                ReadWord(data, offset + 8), ReadWord(data, offset + 10), ReadWord(data, offset + 12), ReadWord(data, offset + 14),
                ReadWord(data, offset + 16), ReadWord(data, offset + 18), ReadWord(data, offset + 20), ReadWord(data, offset + 22),
                data[offset + 24], data[offset + 25], iff1 != 0, iff2 != 0, interruptMode,
                ReadDword(data, offset + 29), holdInterruptCycles, flags, ReadWord(data, offset + 35));
        }

        private static SpectrumState ParseSpectrum(byte[] data, int offset, int length, SzxMachineProfile profile)
        {
            if (length < 8)
                throw new InvalidOperationException("SZX SPCR block is too short.");
            if (data[offset] > 7)
                throw new InvalidOperationException($"SZX SPCR block contains invalid border colour {data[offset]}.");
            if (profile == SzxMachineProfile.Spectrum48K && data[offset + 1] != 0)
                throw new InvalidOperationException("48K SZX snapshot contains a non-zero 7FFD paging value.");
            if (profile is not (SzxMachineProfile.Plus2A or SzxMachineProfile.Plus3) && data[offset + 2] != 0)
                throw new NotSupportedException("SZX snapshot requires +2A/+3 or clone paging through port 1FFD/EFF7.");
            for (int reservedOffset = 4; reservedOffset < 8; reservedOffset++)
            {
                if (data[offset + reservedOffset] != 0)
                    throw new InvalidOperationException("SZX SPCR block contains non-zero reserved data.");
            }

            return new SpectrumState(data[offset], data[offset + 1], data[offset + 2], data[offset + 3]);
        }

        private static (int Bank, byte[] Data) ParseRamPage(byte[] data, int offset, int length)
        {
            if (length < 3)
                throw new InvalidOperationException("SZX RAMP block is too short.");

            ushort flags = ReadWord(data, offset);
            if ((flags & ~CompressedRamFlag) != 0)
                throw new NotSupportedException($"SZX RAMP flags 0x{flags:X4} are not supported.");

            int bank = data[offset + 2];
            if ((uint)bank > 7)
                throw new NotSupportedException($"SZX RAM page {bank} is not supported.");

            int payloadOffset = offset + 3;
            int payloadLength = length - 3;
            byte[] page;
            if ((flags & CompressedRamFlag) == 0)
            {
                if (payloadLength != RamBankSize)
                    throw new InvalidOperationException($"Uncompressed SZX RAM page {bank} must be exactly {RamBankSize} bytes.");
                page = new byte[RamBankSize];
                Buffer.BlockCopy(data, payloadOffset, page, 0, RamBankSize);
            }
            else
            {
                page = DecompressRamPage(data, payloadOffset, payloadLength, bank);
            }

            return (bank, page);
        }

        private static AyState ParseAy(byte[] data, int offset, int length, SzxMachineProfile profile)
        {
            if (length < 18)
                throw new InvalidOperationException("SZX AY block is too short.");
            byte peripheralFlags = data[offset];
            if ((peripheralFlags & ~(FullerBoxAyFlag | MelodikAyFlag)) != 0)
                throw new NotSupportedException($"SZX AY peripheral flags 0x{peripheralFlags:X2} are not supported.");
            if (profile == SzxMachineProfile.Spectrum48K && peripheralFlags != MelodikAyFlag)
            {
                throw new NotSupportedException(
                    peripheralFlags == FullerBoxAyFlag
                        ? "48K SZX snapshots using Fuller Box AY port routing are not supported."
                        : $"48K SZX AY peripheral flags 0x{peripheralFlags:X2} do not select the supported Melodik/128-compatible interface.");
            }
            // Some writers mark built-in AY with the 128K-compatible routing flag.
            bool compatibleDesktopFlag = (profile is SzxMachineProfile.Plus2 or SzxMachineProfile.Plus2A or SzxMachineProfile.Plus3) &&
                peripheralFlags == MelodikAyFlag;
            if (profile != SzxMachineProfile.Spectrum48K && peripheralFlags != 0 && !compatibleDesktopFlag)
                throw new InvalidOperationException("128K SZX snapshots must use the machine's built-in AY interface.");
            if (data[offset + 1] > 15)
                throw new InvalidOperationException("SZX AY block selects an invalid register.");

            byte[] registers = new byte[16];
            Buffer.BlockCopy(data, offset + 2, registers, 0, registers.Length);
            return new AyState(data[offset + 1], registers);
        }

        private static void ValidateKeyboard(byte[] data, int offset, int length, SpectrumMachineModel model)
        {
            if (length < 4)
                throw new InvalidOperationException("SZX KEYB block is too short.");
            uint flags = ReadDword(data, offset);
            if ((flags & ~1U) != 0)
                throw new NotSupportedException($"SZX KEYB flags 0x{flags:X8} are not supported.");
            if ((flags & 1U) != 0 && model == SpectrumMachineModel.Spectrum48K)
                throw new NotSupportedException("SZX snapshot requires Issue 2 keyboard/ULA behavior, which is not supported.");
            if (length >= 5 && data[offset + 4] > 8)
                throw new InvalidOperationException("SZX KEYB block contains an invalid keyboard joystick type.");
        }

        private static void ValidateDormantMultiface(byte[] data, int offset, int length)
        {
            const byte pagedInFlag = 0x01;
            const byte compressedFlag = 0x02;
            const byte ram16kFlag = 0x20;
            const byte supportedFlags = 0x3F;

            if (length < 2)
                throw new InvalidOperationException("SZX MFCE block is too short.");

            byte model = data[offset];
            if (model > 1)
                throw new NotSupportedException($"SZX MFCE model {model} is not supported.");

            byte flags = data[offset + 1];
            if ((flags & ~supportedFlags) != 0)
                throw new NotSupportedException($"SZX MFCE flags 0x{flags:X2} are not supported.");
            if ((flags & pagedInFlag) != 0)
                throw new NotSupportedException("SZX snapshot has Multiface memory paged in, which is not supported.");

            int expectedRamLength = (flags & ram16kFlag) != 0 ? 16 * 1024 : 8 * 1024;
            int payloadOffset = offset + 2;
            int payloadLength = length - 2;
            if ((flags & compressedFlag) != 0)
                ValidateCompressedPayload(data, payloadOffset, payloadLength, expectedRamLength, "MFCE");
            else if (payloadLength != expectedRamLength)
                throw new InvalidOperationException($"SZX MFCE RAM is {payloadLength} bytes; expected {expectedRamLength}.");

            // Dormant Multiface RAM cannot affect execution unless the peripheral is
            // activated later. RZX input recordings contain no Multiface button event.
        }

        private static void ValidateCompressedPayload(
            byte[] data,
            int offset,
            int length,
            int expectedLength,
            string blockId)
        {
            try
            {
                using var input = new MemoryStream(data, offset, length, writable: false);
                using var zlib = new ZLibStream(input, CompressionMode.Decompress);
                byte[] buffer = new byte[4096];
                int total = 0;
                int read;
                while ((read = zlib.Read(buffer, 0, buffer.Length)) != 0)
                {
                    total = checked(total + read);
                    if (total > expectedLength)
                        break;
                }

                if (total != expectedLength)
                {
                    throw new InvalidOperationException(
                        $"SZX {blockId} RAM expands to {total} bytes; expected {expectedLength}.");
                }
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidOperationException($"SZX {blockId} RAM compression is invalid.", ex);
            }
        }

        private static void ValidateJoystick(byte[] data, int offset, int length)
        {
            if (length < 6)
                throw new InvalidOperationException("SZX JOY block is too short.");
            uint flags = ReadDword(data, offset);
            if (flags != 0)
                throw new NotSupportedException($"SZX JOY flags 0x{flags:X8} are not supported.");
            if (data[offset + 4] > 8 || data[offset + 5] > 8)
                throw new InvalidOperationException("SZX JOY block contains an invalid joystick type.");
        }

        private static byte[] DecompressRamPage(byte[] data, int offset, int length, int bank)
        {
            try
            {
                using var input = new MemoryStream(data, offset, length, writable: false);
                using var zlib = new ZLibStream(input, CompressionMode.Decompress);
                byte[] page = new byte[RamBankSize];
                int total = 0;
                while (total < page.Length)
                {
                    int read = zlib.Read(page, total, page.Length - total);
                    if (read == 0)
                        break;
                    total += read;
                }

                if (total != page.Length || zlib.ReadByte() != -1)
                    throw new InvalidOperationException($"Compressed SZX RAM page {bank} did not expand to exactly {RamBankSize} bytes.");
                return page;
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidOperationException($"Compressed SZX RAM page {bank} contains invalid Zlib data.", ex);
            }
        }

        private static void Apply(SpectrumMachine machine, ParsedSnapshot snapshot)
        {
            machine.Reset(snapshot.Model);

            if (snapshot.Model == SpectrumMachineModel.Spectrum48K)
            {
                byte[] ram48 = new byte[48 * 1024];
                Buffer.BlockCopy(snapshot.RamBanks[5], 0, ram48, 0, RamBankSize);
                Buffer.BlockCopy(snapshot.RamBanks[2], 0, ram48, RamBankSize, RamBankSize);
                Buffer.BlockCopy(snapshot.RamBanks[0], 0, ram48, RamBankSize * 2, RamBankSize);
                machine.Load48kSnapshotRam(ram48);
                machine.ConfigureFor48kSnapshot(snapshot.Spectrum.Border, SpectrumMachineModel.Spectrum48K);
            }
            else
            {
                foreach ((int bank, byte[] page) in snapshot.RamBanks)
                    machine.LoadRamBank(bank, page);
                machine.ConfigureFor128kSnapshot(snapshot.Spectrum.Port7ffd, snapshot.Spectrum.Border,
                    snapshot.Spectrum.Port1ffd);
            }

            RestoreCpu(machine.Cpu, snapshot.Cpu);
            machine.RestoreSnapshotUlaState(snapshot.Spectrum.PortFe);
            if (snapshot.Ay != null)
            {
                machine.ConfigureExternalAyHardware(snapshot.Model == SpectrumMachineModel.Spectrum48K);
                machine.RestoreSnapshotAyState(snapshot.Ay.SelectedRegister, snapshot.Ay.Registers);
            }

            int framePhase = (int)(snapshot.Cpu.FrameCycles % (uint)machine.FrameTStates);
            machine.SetSnapshotResumeFramePhase(framePhase);
            machine.ClearLogs();
            machine.RestoreSnapshotInterruptPulse(snapshot.Cpu.HoldInterruptCycles);
            machine.ClearKeyboard();
        }

        private static void RestoreCpu(Z80Cpu cpu, CpuState state)
        {
            Z80Registers regs = cpu.Regs;
            regs.AF = state.AF;
            regs.BC = state.BC;
            regs.DE = state.DE;
            regs.HL = state.HL;
            regs.F_ = (byte)state.AF_;
            regs.A_ = (byte)(state.AF_ >> 8);
            regs.C_ = (byte)state.BC_;
            regs.B_ = (byte)(state.BC_ >> 8);
            regs.E_ = (byte)state.DE_;
            regs.D_ = (byte)(state.DE_ >> 8);
            regs.L_ = (byte)state.HL_;
            regs.H_ = (byte)(state.HL_ >> 8);
            regs.IX = state.IX;
            regs.IY = state.IY;
            regs.SP = state.SP;
            regs.PC = state.PC;
            regs.I = state.I;
            regs.R = state.R;
            cpu.RestoreInterruptState(state.IFF1, state.IFF2, state.InterruptMode);
            cpu.RestoreSnapshotExecutionState(
                halted: (state.Flags & 0x02) != 0,
                interruptPending: false,
                suppressInterrupts: (state.Flags & 0x01) != 0,
                flagsSet: (state.Flags & 0x04) != 0,
                memptr: state.Memptr);
        }

        private static ushort ReadWord(byte[] data, int offset) =>
            (ushort)(data[offset] | (data[offset + 1] << 8));

        private static uint ReadDword(byte[] data, int offset) =>
            (uint)(data[offset] |
                   (data[offset + 1] << 8) |
                   (data[offset + 2] << 16) |
                   (data[offset + 3] << 24));

        private static string DisplayId(string id) => id.Replace("\0", "\\0", StringComparison.Ordinal);

        private sealed record ParsedSnapshot(
            SzxMachineProfile Profile,
            SpectrumMachineModel Model,
            CpuState Cpu,
            SpectrumState Spectrum,
            AyState? Ay,
            IReadOnlyDictionary<int, byte[]> RamBanks);

        private sealed record CpuState(
            ushort AF, ushort BC, ushort DE, ushort HL,
            ushort AF_, ushort BC_, ushort DE_, ushort HL_,
            ushort IX, ushort IY, ushort SP, ushort PC,
            byte I, byte R, bool IFF1, bool IFF2, byte InterruptMode,
            uint FrameCycles, byte HoldInterruptCycles, byte Flags, ushort Memptr);

        private sealed record SpectrumState(byte Border, byte Port7ffd, byte Port1ffd, byte PortFe);
        private sealed record AyState(byte SelectedRegister, byte[] Registers);
    }
}
