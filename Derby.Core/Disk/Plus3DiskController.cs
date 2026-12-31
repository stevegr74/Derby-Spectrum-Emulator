namespace Derby.Disk;

// Read-only, polled non-DMA subset of the uPD765 used by the +3.
internal sealed class Plus3DiskController
{
    private readonly byte[] command = new byte[9];
    private readonly Queue<(byte Status, byte Cylinder)> interrupts = new();
    private readonly Queue<byte> result = new();
    private readonly Queue<SectorSlice> transfer = new();
    private readonly Dictionary<DskImage.Sector, int> nextWeakSample = new();
    private int commandLength;
    private int expectedLength;
    private int byteIndex;
    private byte cylinder;
    private int sectorCursor;

    internal DskImage? Image { get; private set; }
    internal bool MotorOn { get; set; }
    internal ulong? LastAccess { get; private set; }
    internal byte Status => transfer.Count != 0 ? (byte)0xF0 :
        result.Count != 0 ? (byte)0xD0 : commandLength != 0 ? (byte)0x90 : (byte)0x80;

    internal sealed record CommandState(bool MotorOn, byte Cylinder, int ExpectedLength,
        byte[] Command, (byte Status, byte Cylinder)[] Interrupts, byte[] Result);

    internal readonly record struct SectorSlice(int SectorIndex, int Offset, int Length);
    internal sealed record MountedDriveState(string Sha256, int SectorCursor, int ByteIndex,
        ulong? LastAccess, SectorSlice[] Transfer, (int SectorIndex, int NextSample)[] WeakSamples);

    internal CommandState CaptureCommands() => new(MotorOn, cylinder, expectedLength,
        command.AsSpan(0, commandLength).ToArray(), interrupts.ToArray(), result.ToArray());

    internal MountedDriveState? CaptureMountedDrive() => Image == null ? null : new(Image.Sha256, sectorCursor,
        byteIndex, LastAccess, transfer.ToArray(), nextWeakSample.Select(pair => (pair.Key.Index, pair.Value)).ToArray());

    internal void RestoreCommands(CommandState state)
    {
        Reset();
        MotorOn = state.MotorOn;
        cylinder = state.Cylinder;
        expectedLength = state.ExpectedLength;
        commandLength = state.Command.Length;
        state.Command.CopyTo(command, 0);
        foreach (var interrupt in state.Interrupts)
            interrupts.Enqueue(interrupt);
        foreach (byte value in state.Result)
            result.Enqueue(value);
    }

    internal static void ValidateMountedDrive(MountedDriveState state, DskImage image, ulong now)
    {
        if (state.Sha256 != image.Sha256)
            throw new InvalidDataException("This is not the disk image saved in the Quick State.");
        if (state.SectorCursor < 0 || state.LastAccess > now || state.ByteIndex < 0 ||
            (state.Transfer.Length == 0 ? state.ByteIndex != 0 : state.ByteIndex >= state.Transfer[0].Length))
            throw new InvalidDataException("The Quick State disk transfer position is invalid.");
        foreach (var slice in state.Transfer)
        {
            var sector = image.GetSector(slice.SectorIndex);
            if (slice.Offset < 0 || slice.Offset > sector.TransferData.Length || slice.Length <= 0 ||
                slice.Length > sector.TransferData.Length - slice.Offset)
                throw new InvalidDataException("The Quick State disk transfer is invalid.");
        }
        var seen = new HashSet<int>();
        foreach (var entry in state.WeakSamples)
        {
            var sector = image.GetSector(entry.SectorIndex);
            if (!seen.Add(entry.SectorIndex) || (uint)entry.NextSample >= (uint)WeakSampleCount(sector))
                throw new InvalidDataException("The Quick State weak-sector position is invalid.");
        }
    }

    internal void RestoreMountedDrive(MountedDriveState state)
    {
        sectorCursor = state.SectorCursor;
        byteIndex = state.ByteIndex;
        LastAccess = state.LastAccess;
        foreach (var slice in state.Transfer)
            transfer.Enqueue(slice);
        foreach (var entry in state.WeakSamples)
            nextWeakSample.Add(Image!.GetSector(entry.SectorIndex), entry.NextSample);
    }

    internal void Reset()
    {
        ClearTransfer();
        nextWeakSample.Clear();
        cylinder = 0;
        MotorOn = false;
        interrupts.Clear();
    }

    private void ClearTransfer()
    {
        commandLength = 0;
        byteIndex = 0;
        sectorCursor = 0;
        result.Clear();
        transfer.Clear();
        LastAccess = null;
    }

    internal void SetDisk(DskImage? image)
    {
        ClearTransfer();
        nextWeakSample.Clear();
        interrupts.Clear();
        Image = image;
    }

    internal byte ReadData(ulong now)
    {
        if (transfer.TryPeek(out SectorSlice slice))
        {
            LastAccess = now;
            byte value = Image!.GetSector(slice.SectorIndex).TransferData[slice.Offset + byteIndex++];
            if (byteIndex == slice.Length)
            {
                byteIndex = 0;
                transfer.Dequeue();
            }
            return value;
        }
        return result.TryDequeue(out byte response) ? response : (byte)0xFF;
    }

    internal void WriteData(byte value, ulong now)
    {
        if (result.Count != 0 || transfer.Count != 0)
            return;
        if (commandLength == 0)
        {
            expectedLength = (value & 0x1F) switch
            {
                0x03 or 0x0F => 3,
                0x04 or 0x07 or 0x0A => 2,
                0x02 or 0x05 or 0x06 or 0x09 or 0x0C => 9,
                0x0D => 6,
                _ => 1
            };
        }
        command[commandLength++] = value;
        if (commandLength == expectedLength)
        {
            Execute(now);
            commandLength = 0;
        }
    }

    private void Execute(ulong now)
    {
        byte unit = (byte)(command[1] & 7);
        // The +3 decodes US0 only. Keep both select bits in the FDC result.
        bool driveA = (unit & 1) == 0;
        bool ready = driveA && MotorOn && Image != null;
        switch (command[0] & 0x1F)
        {
            case 0x03: // Specify.
                return;
            case 0x04: // Sense drive status.
                result.Enqueue((byte)(unit | (driveA && cylinder == 0 ? 0x10 : 0) | (ready ? 0x60 : 0)));
                return;
            case 0x07: // Recalibrate.
            case 0x0F: // Seek.
                if (driveA)
                {
                    cylinder = (command[0] & 0x1F) == 0x07 ? (byte)0 : command[2];
                    sectorCursor = 0;
                    if (ready)
                        LastAccess = now;
                }
                if (interrupts.Count == 4)
                    interrupts.Dequeue();
                interrupts.Enqueue(((byte)(unit | (driveA ? 0x20 : 0x68)), driveA ? cylinder : (byte)0));
                return;
            case 0x08: // Sense interrupt status.
                if (interrupts.TryDequeue(out var interrupt))
                {
                    result.Enqueue(interrupt.Status);
                    result.Enqueue(interrupt.Cylinder);
                }
                else
                    result.Enqueue(0x80);
                return;
            case 0x0A: // Read ID.
                DskImage.Sector[] ids = ready ? Image!.GetTrack(cylinder, unit >> 2) : [];
                if (ids.Length == 0)
                    ReturnSectorResult((byte)(unit | (ready ? 0x40 : 0x48)), 0x01, 0, cylinder, (byte)(unit >> 2), 0, 0);
                else
                {
                    LastAccess = now;
                    DskImage.Sector id = ids[sectorCursor++ % ids.Length];
                    ReturnSectorResult(unit, 0, 0, id.C, id.H, id.R, id.N);
                }
                return;
            case 0x02: // Read track.
                ReadTrack(unit, ready, now);
                return;
            case 0x06: // Read data.
            case 0x0C: // Read deleted data.
                ReadSectors(unit, ready, now);
                return;
            case 0x05: // Write data.
            case 0x09: // Write deleted data.
            case 0x0D: // Format track.
                ReturnSectorResult((byte)(unit | 0x40), 0x02, 0, cylinder,
                    (byte)(unit >> 2), 0, 0);
                return;
            default:
                result.Enqueue(0x80);
                return;
        }
    }

    private void ReadTrack(byte unit, bool ready, ulong now)
    {
        byte c = command[2], h = command[3], r = command[4], n = command[5];
        var sectors = ready ? Image!.GetTrack(cylinder, unit >> 2) : [];
        if (!ready || sectors.Length == 0)
        {
            ReturnSectorResult((byte)(unit | (ready ? 0x40 : 0x48)), 0x01, 0, c, h, r, n);
            return;
        }

        // Start at index and count physical records, regardless of their ID order.
        LastAccess = now;
        byte st1 = 0, st2 = 0;
        int length = n <= 7 ? 128 << n : 0;
        int count = command[6] == 0 ? 256 : command[6];
        for (int i = 0; i < count; i++)
        {
            var sector = sectors[i % sectors.Length];
            if (sector.C != c || sector.H != h || sector.R != r || sector.N != n)
                st1 |= 4;
            st1 |= sector.St1;
            st2 |= sector.St2;
            int available = Math.Min(length, sector.TransferData.Length);
            if (available == 0)
                st1 |= 4;
            else
                transfer.Enqueue(ReadSectorSample(sector, available));
            r++;
        }
        sectorCursor = count % sectors.Length;
        ReturnSectorResult((byte)(unit | ((st1 | st2) == 0 ? 0 : 0x40)), st1, st2, c, h, r, n);
    }

    private void ReadSectors(byte unit, bool ready, ulong now)
    {
        byte c = command[2], h = command[3], r = command[4], n = command[5];
        byte st0 = unit, st1 = 0, st2 = 0;
        if (!ready)
        {
            ReturnSectorResult((byte)(unit | 0x48), 0x04, 0, c, h, r, n);
            return;
        }
        LastAccess = now;
        DskImage.Sector[] sectors = Image!.GetTrack(cylinder, unit >> 2);
        int length = n == 0 ? Math.Min(128, (int)command[8]) : n <= 7 ? 128 << n : 0;
        if (length == 0 && n == 0)
            length = 128;
        int opcode = command[0] & 0x1F;
        bool skipDeleted = (command[0] & 0x20) != 0;
        // EOT is a sector ID to match, not an upper bound on the first ID.
        for (;; r++)
        {
            DskImage.Sector? sector = Array.Find(sectors, s => s.C == c && s.H == h && s.R == r && s.N == n);
            if (sector == null || length == 0 ||
                ((command[0] & 0x40) != 0 ? sector.TransferData.Length : sector.Data.Length) < length)
            {
                st1 = 0x04;
                break;
            }

            st1 = sector.St1;
            st2 = sector.St2;
            bool wrongMark = ((st2 & 0x40) != 0) != (opcode == 0x0C);
            if (!wrongMark || !skipDeleted)
            {
                st2 = (byte)((st2 & ~0x40) | (wrongMark ? 0x40 : 0));
                transfer.Enqueue(ReadSectorSample(sector, length));
                if (st1 != 0 || st2 != 0)
                    break;
            }
            if (r == command[6])
                break;
        }
        if (st1 == 0 && st2 == 0)
            st1 = transfer.Count == 0 ? (byte)0x04 : (byte)0x80;
        st0 |= 0x40;
        ReturnSectorResult(st0, st1, st2, c, h, r, n);
    }

    private SectorSlice ReadSectorSample(DskImage.Sector sector, int length)
    {
        int count = WeakSampleCount(sector);
        if (count == 0)
            return new(sector.Index, 0, length);

        int sample = nextWeakSample.GetValueOrDefault(sector);
        nextWeakSample[sector] = (sample + 1) % count;
        return new(sector.Index, sample * (128 << sector.N), length);
    }

    // Extended DSK can store consecutive samples of a sector with a data CRC error.
    private static int WeakSampleCount(DskImage.Sector sector)
    {
        if ((sector.St2 & 0x20) == 0 || sector.N > 7)
            return 0;
        int nominalSize = 128 << sector.N;
        int length = sector.WeakSamples?.Length ?? sector.Data.Length;
        return length > nominalSize && length % nominalSize == 0
            ? length / nominalSize : 0;
    }

    private void ReturnSectorResult(byte st0, byte st1, byte st2, byte c, byte h, byte r, byte n)
    {
        foreach (byte value in new[] { st0, st1, st2, c, h, r, n })
            result.Enqueue(value);
    }
}
