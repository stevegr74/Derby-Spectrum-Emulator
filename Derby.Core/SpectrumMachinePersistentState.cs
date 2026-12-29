using System.Text;
using Derby.Audio;
using Derby.Disk;
using Derby.Z80;

namespace Derby
{
    using Derby.Input;
    public sealed partial class SpectrumMachine
    {
        private const int PersistentStateVersionWithoutDisk = 4;
        private const int PersistentStateVersionEmptyDrive = 5;
        private const int PersistentStateVersionMountedPlus3 = 6;
        private const int PersistentStateVersionPlusD = 7;
        private static readonly byte[] PersistentStateMagic = Encoding.ASCII.GetBytes("DRBQST");

        public byte[] CapturePersistentState()
        {
            QuickState state = CaptureQuickState();
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(PersistentStateMagic);
            writer.Write(state.PlusD != null ? PersistentStateVersionPlusD :
                state.MountedPlus3Drive != null ? PersistentStateVersionMountedPlus3 :
                state.Plus3Drive != null ? PersistentStateVersionEmptyDrive : PersistentStateVersionWithoutDisk);
            WriteCpuState(writer, state.CpuState);
            writer.Write((int)state.Model);
            writer.Write(state.AyHardwareEnabled);
            writer.Write(state.PagedRamBank);
            writer.Write(state.CurrentRomBank);
            writer.Write(state.PagingLocked);
            writer.Write(state.ScreenBank);
            writer.Write(state.BorderColor);
            writer.Write(state.FrameCount);
            writer.Write(state.Last7ffdValue);
            writer.Write(state.Last1ffdValue);
            writer.Write(state.Uses48kMemoryMap);
            writer.Write(state.FrameTStates);
            writer.Write(state.LastAyRegister);
            writer.Write(state.SpeakerHigh);
            writer.Write(state.MicHigh);
            writer.Write(state.SpeakerEdge);
            writer.Write(state.FrameStartSpeakerHigh);
            writer.Write(state.FrameStartTStates);
            writer.Write(state.FrameStartBorderColor);
            writer.Write(state.CurrentFrameExecutedTStates);
            writer.Write(state.LastAudioFrameTStates);
            writer.Write(state.FloatingBusDisplayStartAdjustTStates);
            writer.Write(state.FloatingBusSampleAdjustTStates);
            writer.Write(state.TStatesUntilNextInterrupt);
            writer.Write(state.RealignInterruptPhaseAfterNextAccept);
            writer.Write(state.InterruptPulseEndTStates.HasValue);
            if (state.InterruptPulseEndTStates.HasValue)
                writer.Write(state.InterruptPulseEndTStates.Value);

            byte[] ayRegisters = state.AyState.GetRegistersCopy();
            writer.Write(state.AyState.SelectedRegister);
            writer.Write(ayRegisters);
            for (int bank = 0; bank < state.RamBanks.Length; bank++)
                writer.Write(state.RamBanks[bank]);
            writer.Write(state.MouseState.Enabled);
            writer.Write(state.MouseState.X);
            writer.Write(state.MouseState.Y);
            writer.Write((byte)state.MouseType);
            WriteAmxChannel(writer, state.AmxState.X);
            WriteAmxChannel(writer, state.AmxState.Y);
            writer.Write(state.Plus3BusLatch.TStates);
            writer.Write(state.Plus3BusLatch.Value);
            if (state.Plus3Drive is { } drive)
                WritePlus3Commands(writer, drive);
            if (state.MountedPlus3Drive is { } mounted)
                WriteMountedPlus3Drive(writer, mounted);
            if (state.PlusD is { } plusDState)
                WritePlusD(writer, plusDState);
            writer.Flush();
            return stream.ToArray();
        }

        public void RestorePersistentState(byte[] data, DskImage? disk = null,
            ReadOnlyMemory<byte> plusDFirmware = default, MgtImage? plusDDisk = null)
        {
            ArgumentNullException.ThrowIfNull(data);
            PersistentStateData restored = ReadPersistentState(data);
            ValidateQuickStateDrive(restored.Plus3Drive, restored.MountedPlus3Drive, disk, restored.CpuState.TStates);
            ValidateQuickStatePlusD(restored.PlusD, plusDFirmware.Span, plusDDisk);

            Reset(restored.Model);
            QuickState state = CaptureQuickState();
            state.CpuState = restored.CpuState;
            state.RamBanks = restored.RamBanks;
            state.Model = restored.Model;
            state.AyHardwareEnabled = restored.AyHardwareEnabled;
            state.MouseState = restored.MouseState;
            state.MouseType = restored.MouseType;
            state.AmxState = restored.AmxState;
            state.PagedRamBank = restored.PagedRamBank;
            state.CurrentRomBank = restored.CurrentRomBank;
            state.PagingLocked = restored.PagingLocked;
            state.ScreenBank = restored.ScreenBank;
            state.BorderColor = restored.BorderColor;
            state.FrameCount = restored.FrameCount;
            state.Last7ffdValue = restored.Last7ffdValue;
            state.Last1ffdValue = restored.Last1ffdValue;
            state.Uses48kMemoryMap = restored.Uses48kMemoryMap;
            state.FrameTStates = restored.FrameTStates;
            state.LastAyRegister = restored.LastAyRegister;
            state.SpeakerHigh = restored.SpeakerHigh;
            state.MicHigh = restored.MicHigh;
            state.SpeakerEdge = restored.SpeakerEdge;
            state.FrameStartSpeakerHigh = restored.FrameStartSpeakerHigh;
            state.FrameStartTStates = restored.FrameStartTStates;
            state.FrameStartBorderColor = restored.FrameStartBorderColor;
            state.CurrentFrameExecutedTStates = restored.CurrentFrameExecutedTStates;
            state.LastAudioFrameTStates = restored.LastAudioFrameTStates;
            state.FloatingBusDisplayStartAdjustTStates = restored.FloatingBusDisplayStartAdjustTStates;
            state.FloatingBusSampleAdjustTStates = restored.FloatingBusSampleAdjustTStates;
            state.Plus3BusLatch = restored.Plus3BusLatch;
            state.Plus3Drive = restored.Plus3Drive;
            state.MountedPlus3Drive = restored.MountedPlus3Drive;
            state.Plus3Image = disk;
            state.Plus3DiskName = null;
            state.PlusD = restored.PlusD;
            state.PlusDFirmware = default;
            state.PlusDImage = null;
            state.PlusDDiskName = null;
            state.TStatesUntilNextInterrupt = restored.TStatesUntilNextInterrupt;
            state.RealignInterruptPhaseAfterNextAccept = restored.RealignInterruptPhaseAfterNextAccept;
            state.InterruptPulseEndTStates = restored.InterruptPulseEndTStates;
            state.AyState = new Ay8912.QuickState(restored.AyRegisters, restored.AySelectedRegister);
            RestoreQuickState(state, disk, plusDFirmware, plusDDisk);
        }

        private static PersistentStateData ReadPersistentState(byte[] data)
        {
            try
            {
                using var stream = new MemoryStream(data, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                if (!reader.ReadBytes(PersistentStateMagic.Length).SequenceEqual(PersistentStateMagic))
                    throw new InvalidDataException("The Quick State payload has an invalid signature.");
                int version = reader.ReadInt32();
                if (version is < 1 or > PersistentStateVersionPlusD)
                    throw new NotSupportedException($"Quick State payload version {version} is not supported.");

                var restored = new PersistentStateData
                {
                    CpuState = ReadCpuState(reader),
                    Model = ReadModel(reader),
                    AyHardwareEnabled = reader.ReadBoolean(),
                    PagedRamBank = reader.ReadInt32(),
                    CurrentRomBank = reader.ReadInt32(),
                    PagingLocked = reader.ReadBoolean(),
                    ScreenBank = reader.ReadInt32(),
                    BorderColor = reader.ReadInt32(),
                    FrameCount = reader.ReadInt32(),
                    Last7ffdValue = reader.ReadByte(),
                    Last1ffdValue = reader.ReadByte(),
                    Uses48kMemoryMap = reader.ReadBoolean(),
                    FrameTStates = reader.ReadInt32(),
                    LastAyRegister = reader.ReadByte(),
                    SpeakerHigh = reader.ReadBoolean(),
                    MicHigh = reader.ReadBoolean(),
                    SpeakerEdge = reader.ReadBoolean(),
                    FrameStartSpeakerHigh = reader.ReadBoolean(),
                    FrameStartTStates = reader.ReadUInt64(),
                    FrameStartBorderColor = reader.ReadInt32(),
                    CurrentFrameExecutedTStates = reader.ReadInt32(),
                    LastAudioFrameTStates = reader.ReadInt32(),
                    FloatingBusDisplayStartAdjustTStates = reader.ReadInt32(),
                    FloatingBusSampleAdjustTStates = reader.ReadInt32(),
                    TStatesUntilNextInterrupt = reader.ReadInt32(),
                    RealignInterruptPhaseAfterNextAccept = reader.ReadBoolean(),
                    InterruptPulseEndTStates = reader.ReadBoolean() ? reader.ReadUInt64() : null,
                    AySelectedRegister = reader.ReadInt32(),
                    AyRegisters = ReadExact(reader, 16),
                    RamBanks = Enumerable.Range(0, 8).Select(_ => ReadExact(reader, 16384)).ToArray()
                };
                if (version >= 2)
                {
                    restored.MouseState = new KempstonMouseState(
                        reader.ReadBoolean(), reader.ReadByte(), reader.ReadByte(), SpectrumMouseButtons.None);
                    restored.MouseType = restored.MouseState.Enabled ? SpectrumMouseType.Kempston : SpectrumMouseType.Off;
                }
                if (version >= 3)
                {
                    restored.MouseType = (SpectrumMouseType)reader.ReadByte();
                    if (!Enum.IsDefined(restored.MouseType))
                        throw new InvalidDataException("The Quick State mouse type is invalid.");
                    restored.AmxState = new AmxMouse.State(ReadAmxChannel(reader), ReadAmxChannel(reader), SpectrumMouseButtons.None);
                }
                if (version >= 4)
                {
                    restored.Plus3BusLatch = new AsicBusLatch(reader.ReadUInt64(), reader.ReadByte());
                    if (restored.Plus3BusLatch.TStates > restored.CpuState.TStates)
                        throw new InvalidDataException("The Quick State ASIC bus timestamp is invalid.");
                }
                if (version is PersistentStateVersionEmptyDrive or PersistentStateVersionMountedPlus3)
                    restored.Plus3Drive = ReadPlus3Commands(reader);
                if (version == PersistentStateVersionMountedPlus3)
                    restored.MountedPlus3Drive = ReadMountedPlus3Drive(reader);
                if (version == PersistentStateVersionPlusD)
                    restored.PlusD = ReadPlusD(reader);
                if (stream.Position != stream.Length)
                    throw new InvalidDataException("The Quick State payload contains unexpected trailing data.");
                ValidatePersistentState(restored);
                return restored;
            }
            catch (EndOfStreamException exception)
            {
                throw new InvalidDataException("The Quick State payload is truncated.", exception);
            }
        }

        private static void WritePlusD(BinaryWriter writer, PlusDInterface.State state)
        {
            writer.Write(Convert.FromHexString(state.FirmwareSha256));
            writer.Write(state.DiskSha256 != null);
            if (state.DiskSha256 is { } sha256)
                writer.Write(Convert.FromHexString(sha256));
            writer.Write(state.PagedIn);
            writer.Write(state.Ram);
            var drive = state.Controller;
            writer.Write(drive.DriveControl);
            writer.Write(drive.Track);
            writer.Write(drive.Sector);
            writer.Write(drive.Data);
            writer.Write(drive.Status);
            writer.Write(drive.Head);
            writer.Write(drive.StepDirection);
            writer.Write(drive.ReadOffset);
            writer.Write(drive.TransferSide);
            writer.Write(drive.TransferSector);
            writer.Write(drive.Multiple);
            writer.Write(drive.TypeOneStatus);
            writer.Write(drive.ReadyAt);
        }

        private static PlusDInterface.State ReadPlusD(BinaryReader reader) => new(
            Convert.ToHexString(ReadExact(reader, 32)),
            reader.ReadBoolean() ? Convert.ToHexString(ReadExact(reader, 32)) : null,
            reader.ReadBoolean(), ReadExact(reader, 0x2000),
            new(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte(),
                reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(),
                reader.ReadBoolean(), reader.ReadBoolean(), reader.ReadUInt64()));

        private static void WritePlus3Commands(BinaryWriter writer, Plus3DiskController.CommandState state)
        {
            writer.Write(state.MotorOn);
            writer.Write(state.Cylinder);
            writer.Write((byte)state.ExpectedLength);
            writer.Write((byte)state.Command.Length);
            writer.Write(state.Command);
            writer.Write((byte)state.Interrupts.Length);
            foreach (var interrupt in state.Interrupts)
            {
                writer.Write(interrupt.Status);
                writer.Write(interrupt.Cylinder);
            }
            writer.Write((byte)state.Result.Length);
            writer.Write(state.Result);
        }

        private static Plus3DiskController.CommandState ReadPlus3Commands(BinaryReader reader)
        {
            bool motorOn = reader.ReadBoolean();
            byte cylinder = reader.ReadByte();
            int expectedLength = reader.ReadByte();
            int commandLength = reader.ReadByte();
            if (expectedLength > 9 || (commandLength != 0 && commandLength >= expectedLength))
                throw new InvalidDataException("The Quick State +3 command length is invalid.");
            byte[] command = ReadExact(reader, commandLength);
            int interruptCount = reader.ReadByte();
            if (interruptCount > 4)
                throw new InvalidDataException("The Quick State +3 interrupt count is invalid.");
            var interrupts = new (byte Status, byte Cylinder)[interruptCount];
            for (int index = 0; index < interrupts.Length; index++)
                interrupts[index] = (reader.ReadByte(), reader.ReadByte());
            int resultLength = reader.ReadByte();
            if (resultLength > 7 || (commandLength != 0 && resultLength != 0))
                throw new InvalidDataException("The Quick State +3 result length is invalid.");
            return new(motorOn, cylinder, expectedLength, command, interrupts, ReadExact(reader, resultLength));
        }

        private static void WriteMountedPlus3Drive(BinaryWriter writer, Plus3DiskController.MountedDriveState state)
        {
            writer.Write(Convert.FromHexString(state.Sha256));
            writer.Write(state.SectorCursor);
            writer.Write(state.ByteIndex);
            writer.Write(state.LastAccess.HasValue);
            if (state.LastAccess.HasValue)
                writer.Write(state.LastAccess.Value);
            writer.Write((ushort)state.Transfer.Length);
            foreach (var slice in state.Transfer)
            {
                writer.Write((ushort)slice.SectorIndex);
                writer.Write(slice.Offset);
                writer.Write(slice.Length);
            }
            writer.Write((ushort)state.WeakSamples.Length);
            foreach (var entry in state.WeakSamples)
            {
                writer.Write((ushort)entry.SectorIndex);
                writer.Write(entry.NextSample);
            }
        }

        private static Plus3DiskController.MountedDriveState ReadMountedPlus3Drive(BinaryReader reader)
        {
            string sha256 = Convert.ToHexString(ReadExact(reader, 32));
            int sectorCursor = reader.ReadInt32();
            int byteIndex = reader.ReadInt32();
            ulong? lastAccess = reader.ReadBoolean() ? reader.ReadUInt64() : null;
            int transferCount = reader.ReadUInt16();
            if (transferCount > 256)
                throw new InvalidDataException("The Quick State +3 transfer count is invalid.");
            var transfer = new Plus3DiskController.SectorSlice[transferCount];
            for (int i = 0; i < transfer.Length; i++)
                transfer[i] = new(reader.ReadUInt16(), reader.ReadInt32(), reader.ReadInt32());
            int sampleCount = reader.ReadUInt16();
            if (sampleCount > DskImage.MaximumSectors)
                throw new InvalidDataException("The Quick State +3 weak-sector count is invalid.");
            var samples = new (int SectorIndex, int NextSample)[sampleCount];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = (reader.ReadUInt16(), reader.ReadInt32());
            return new(sha256, sectorCursor, byteIndex, lastAccess, transfer, samples);
        }

        private static void WriteAmxChannel(BinaryWriter writer, AmxMouse.Channel channel)
        {
            writer.Write(channel.Vector);
            writer.Write(channel.Mode);
            writer.Write(channel.InterruptEnabled);
            writer.Write(channel.FollowupWords);
            writer.Write((short)channel.Pending);
            writer.Write(channel.Direction);
            writer.Write(channel.InService);
        }

        private static AmxMouse.Channel ReadAmxChannel(BinaryReader reader)
        {
            var channel = new AmxMouse.Channel(reader.ReadByte(), reader.ReadByte(), reader.ReadBoolean(),
                reader.ReadByte(), reader.ReadInt16(), reader.ReadByte(), reader.ReadBoolean());
            if ((channel.Vector & 1) != 0 || channel.Mode > 3 || channel.FollowupWords > 1 ||
                channel.Pending is < -256 or > 256 || channel.Direction > 1)
                throw new InvalidDataException("The Quick State AMX mouse channel is invalid.");
            return channel;
        }

        private static void ValidatePersistentState(PersistentStateData state)
        {
            if ((uint)state.PagedRamBank >= 8 || (uint)state.ScreenBank >= 8)
                throw new InvalidDataException("The Quick State paging data is invalid.");
            if (state.CurrentRomBank < 0 || state.CurrentRomBank > 3)
                throw new InvalidDataException("The Quick State ROM selection is invalid.");
            if ((uint)state.BorderColor >= 8 || (uint)state.FrameStartBorderColor >= 8)
                throw new InvalidDataException("The Quick State border colour is invalid.");
            if ((uint)state.AySelectedRegister >= 16)
                throw new InvalidDataException("The Quick State AY selection is invalid.");
            if (state.FrameTStates <= 0 || state.CurrentFrameExecutedTStates < 0)
                throw new InvalidDataException("The Quick State timing data is invalid.");
        }

        private static SpectrumMachineModel ReadModel(BinaryReader reader)
        {
            int value = reader.ReadInt32();
            if (!Enum.IsDefined(typeof(SpectrumMachineModel), value))
                throw new InvalidDataException("The Quick State machine model is invalid.");
            return (SpectrumMachineModel)value;
        }

        private static byte[] ReadExact(BinaryReader reader, int length)
        {
            byte[] result = reader.ReadBytes(length);
            if (result.Length != length)
                throw new EndOfStreamException();
            return result;
        }

        private static void WriteCpuState(BinaryWriter writer, Z80Cpu.QuickState state)
        {
            writer.Write(state.AF); writer.Write(state.BC); writer.Write(state.DE); writer.Write(state.HL);
            writer.Write(state.A_); writer.Write(state.F_); writer.Write(state.B_); writer.Write(state.C_);
            writer.Write(state.D_); writer.Write(state.E_); writer.Write(state.H_); writer.Write(state.L_);
            writer.Write(state.IX); writer.Write(state.IY); writer.Write(state.SP); writer.Write(state.PC);
            writer.Write(state.I); writer.Write(state.R); writer.Write(state.TStates); writer.Write(state.InstructionFetchCount);
            writer.Write(state.Halted); writer.Write(state.InterruptPending); writer.Write(state.IFF1); writer.Write(state.IFF2);
            writer.Write(state.InterruptMode); writer.Write(state.EiDelay); writer.Write(state.SuppressInterruptsForNextInstruction);
            writer.Write(state.QFlags); writer.Write(state.Memptr); writer.Write(state.LastInterruptProgressTStates);
        }

        private static Z80Cpu.QuickState ReadCpuState(BinaryReader reader) => new()
        {
            AF = reader.ReadUInt16(), BC = reader.ReadUInt16(), DE = reader.ReadUInt16(), HL = reader.ReadUInt16(),
            A_ = reader.ReadByte(), F_ = reader.ReadByte(), B_ = reader.ReadByte(), C_ = reader.ReadByte(),
            D_ = reader.ReadByte(), E_ = reader.ReadByte(), H_ = reader.ReadByte(), L_ = reader.ReadByte(),
            IX = reader.ReadUInt16(), IY = reader.ReadUInt16(), SP = reader.ReadUInt16(), PC = reader.ReadUInt16(),
            I = reader.ReadByte(), R = reader.ReadByte(), TStates = reader.ReadUInt64(), InstructionFetchCount = reader.ReadUInt64(),
            Halted = reader.ReadBoolean(), InterruptPending = reader.ReadBoolean(), IFF1 = reader.ReadBoolean(), IFF2 = reader.ReadBoolean(),
            InterruptMode = reader.ReadInt32(), EiDelay = reader.ReadInt32(), SuppressInterruptsForNextInstruction = reader.ReadBoolean(),
            QFlags = reader.ReadByte(), Memptr = reader.ReadUInt16(), LastInterruptProgressTStates = reader.ReadUInt64()
        };

        private sealed class PersistentStateData
        {
            public KempstonMouseState MouseState;
            public SpectrumMouseType MouseType;
            public AmxMouse.State AmxState;
            public Z80Cpu.QuickState CpuState = null!;
            public SpectrumMachineModel Model;
            public bool AyHardwareEnabled;
            public int PagedRamBank;
            public int CurrentRomBank;
            public bool PagingLocked;
            public int ScreenBank;
            public int BorderColor;
            public int FrameCount;
            public byte Last7ffdValue;
            public byte Last1ffdValue;
            public bool Uses48kMemoryMap;
            public int FrameTStates;
            public byte LastAyRegister;
            public bool SpeakerHigh;
            public bool MicHigh;
            public bool SpeakerEdge;
            public bool FrameStartSpeakerHigh;
            public ulong FrameStartTStates;
            public int FrameStartBorderColor;
            public int CurrentFrameExecutedTStates;
            public int LastAudioFrameTStates;
            public int FloatingBusDisplayStartAdjustTStates;
            public int FloatingBusSampleAdjustTStates;
            public AsicBusLatch Plus3BusLatch;
            public Plus3DiskController.CommandState? Plus3Drive;
            public Plus3DiskController.MountedDriveState? MountedPlus3Drive;
            public PlusDInterface.State? PlusD;
            public int TStatesUntilNextInterrupt;
            public bool RealignInterruptPhaseAfterNextAccept;
            public ulong? InterruptPulseEndTStates;
            public int AySelectedRegister;
            public byte[] AyRegisters = null!;
            public byte[][] RamBanks = null!;
        }
    }
}
