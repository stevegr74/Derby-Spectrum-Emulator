namespace Derby
{
    public sealed partial class SpectrumMachine
    {
        internal readonly record struct AsicBusLatch(ulong TStates, byte Value);

        private const int Plus3BusFetchStart = 14367;
        private AsicBusLatch plus3BusLatch;

        private byte ReadPlus3FloatingBus(ushort port, ulong sampleTStates)
        {
            // The Centronics decode exposes the latch with no printer attached.
            if (PagingLocked || (port & 0xF002) != 0)
                return 0xFF;

            UpdatePlus3DisplayBus(sampleTStates);
            return plus3BusLatch.TStates == 0 ? (byte)0xFF : (byte)(plus3BusLatch.Value | 1);
        }

        private void RecordPlus3MemoryBus(ushort address, byte value, ulong tStates)
        {
            if (MemoryPagingModel == SpectrumMemoryPagingModel.Plus2APlus3 && IsContendedMemoryAddress(address))
                plus3BusLatch = new AsicBusLatch(tStates, value);
        }

        private void UpdatePlus3DisplayBus(ulong sampleTStates)
        {
            // Only the latest fetch can replace the latch. Advance before a
            // screen-bank switch so an idle slot keeps the old bank's byte.
            UlaTimingProfile timing = TimingProfile;
            int frameOffset = (int)(sampleTStates % (ulong)timing.FrameTStates);
            ulong frameStart = sampleTStates - (ulong)frameOffset;
            if (frameOffset < Plus3BusFetchStart)
            {
                if (frameStart == 0)
                    return;

                frameStart -= (ulong)timing.FrameTStates;
                frameOffset += timing.FrameTStates;
            }

            int displayOffset = frameOffset - Plus3BusFetchStart;
            int line = Math.Min(displayOffset / timing.LineTStates, timing.DisplayLineCount - 1);
            int lineOffset = Math.Min(displayOffset - line * timing.LineTStates, timing.DisplayFetchTStatesPerLine - 1);
            int fetchOffset = (lineOffset & ~7) + Math.Min(lineOffset & 7, 3);
            ulong fetchTime = frameStart + (ulong)(Plus3BusFetchStart + line * timing.LineTStates + fetchOffset);
            if (fetchTime > plus3BusLatch.TStates)
                plus3BusLatch = new AsicBusLatch(fetchTime, ReadFloatingDisplayByte(line, fetchOffset));
        }

        private byte ReadFloatingDisplayByte(int line, int fetchOffset)
        {
            int column = ((fetchOffset >> 3) << 1) + ((fetchOffset & 2) >> 1);
            int charRow = line >> 3;
            int screenOffset = (fetchOffset & 1) == 0
                ? ((charRow & 0x18) << 8) | ((charRow & 0x07) << 5) | ((line & 0x07) << 8) | column
                : 0x1800 + (charRow * 32) + column;
            return ramBanks[ScreenBank][screenOffset];
        }
    }
}
