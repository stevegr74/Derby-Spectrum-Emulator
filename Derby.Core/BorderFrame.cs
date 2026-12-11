using System;
using System.Collections.Generic;

namespace Derby
{
    public readonly record struct BorderEvent(int TStateOffset, int Color);

    public sealed class BorderFrame
    {
        public BorderFrame(int frameTStates, int initialColor, IReadOnlyList<BorderEvent> events)
            : this(frameTStates, initialColor, events, UlaTimingProfile.ForFrameLength(frameTStates))
        {
        }

        internal BorderFrame(int frameTStates, int initialColor, IReadOnlyList<BorderEvent> events, UlaTimingProfile timing)
        {
            FrameTStates = frameTStates;
            Timing = timing;
            InitialColor = initialColor & 0x07;
            Events = events == null ? Array.Empty<BorderEvent>() : Copy(events);
        }

        public int FrameTStates { get; }
        internal UlaTimingProfile Timing { get; }
        public int InitialColor { get; }
        public IReadOnlyList<BorderEvent> Events { get; }

        internal BorderFrame Copy() => new BorderFrame(FrameTStates, InitialColor, Events, Timing);

        private static BorderEvent[] Copy(IReadOnlyList<BorderEvent> events)
        {
            var copy = new BorderEvent[events.Count];
            for (int index = 0; index < events.Count; index++)
                copy[index] = events[index];
            return copy;
        }
    }
}
