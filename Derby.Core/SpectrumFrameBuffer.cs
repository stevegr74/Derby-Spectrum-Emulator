using System;

namespace Derby
{
    public sealed class SpectrumFrameBuffer
    {
        private static readonly uint[] NormalPalette =
        {
            0xFF000000, 0xFF0000D7, 0xFFD70000, 0xFFD700D7,
            0xFF00D700, 0xFF00D7D7, 0xFFD7D700, 0xFFD7D7D7
        };

        private static readonly uint[] BrightPalette =
        {
            0xFF000000, 0xFF0000FF, 0xFFFF0000, 0xFFFF00FF,
            0xFF00FF00, 0xFF00FFFF, 0xFFFFFF00, 0xFFFFFFFF
        };

        public const int Width = SpectrumMachine.ScreenWidth;
        public const int Height = SpectrumMachine.ScreenHeight;

        private readonly uint[] pixels = new uint[Width * Height];
        private readonly uint[] normalPalette = NormalPalette;
        private readonly uint[] brightPalette = BrightPalette;

        public SpectrumFrameBuffer()
        {
        }

        public SpectrumFrameBuffer(ReadOnlySpan<uint> normalColors, ReadOnlySpan<uint> brightColors)
        {
            if (normalColors.Length != 8 || brightColors.Length != 8)
                throw new ArgumentException("Each palette must contain eight colours.");
            normalPalette = normalColors.ToArray();
            brightPalette = brightColors.ToArray();
        }

        public ReadOnlyMemory<uint> Pixels => pixels;

        public void Render(byte[] screenRam, int borderColor, bool flashPhase)
        {
            Render(screenRam, new BorderFrame(SpectrumMachine.FrameTStates128, borderColor, Array.Empty<BorderEvent>()), flashPhase);
        }

        public void Render(byte[] screenRam, BorderFrame borderFrame, bool flashPhase)
        {
            if (screenRam == null)
                throw new ArgumentNullException(nameof(screenRam));
            if (borderFrame == null)
                throw new ArgumentNullException(nameof(borderFrame));
            if (screenRam.Length < 0x1B00)
                throw new ArgumentException("Screen RAM must contain at least 0x1B00 bytes.", nameof(screenRam));

            RenderBorder(borderFrame);

            for (int y = 0; y < SpectrumMachine.ActiveDisplayHeight; y++)
            {
                int rowOffset = (y + SpectrumMachine.BorderTopHeight) * Width + SpectrumMachine.BorderLeftWidth;
                int charRow = y >> 3;
                int charLine = y & 7;

                for (int x = 0; x < SpectrumMachine.ActiveDisplayWidth; x += 8)
                {
                    int column = x >> 3;
                    int pixelOffset = ((charRow & 0x18) << 8) |
                                      ((charRow & 0x07) << 5) |
                                      (charLine << 8) |
                                      column;
                    int attrOffset = 0x1800 + (charRow * 32) + column;

                    byte pixelByte = screenRam[pixelOffset];
                    byte attr = screenRam[attrOffset];
                    int pixelIndex = rowOffset + x;
                    RenderCell(pixelIndex, pixelByte, attr, flashPhase);
                }
            }
        }

        public void Render(UlaFrame ulaFrame, bool flashPhase)
        {
            if (ulaFrame == null)
                throw new ArgumentNullException(nameof(ulaFrame));

            RenderBorder(ulaFrame.BorderFrame);

            for (int y = 0; y < SpectrumMachine.ActiveDisplayHeight; y++)
            {
                int rowOffset = (y + SpectrumMachine.BorderTopHeight) * Width + SpectrumMachine.BorderLeftWidth;
                for (int column = 0; column < UlaFrame.CellsPerLine; column++)
                {
                    byte pixelByte = ulaFrame.GetBitmapByte(y, column);
                    byte attr = ulaFrame.GetAttributeByte(y, column);
                    RenderCell(rowOffset + (column * 8), pixelByte, attr, flashPhase);
                }
            }
        }

        private void RenderCell(int pixelIndex, byte pixelByte, byte attr, bool flashPhase)
        {
            int paper = (attr >> 3) & 0x07;
            int ink = attr & 0x07;

            if ((attr & 0x80) != 0 && flashPhase)
                (ink, paper) = (paper, ink);

            uint[] palette = (attr & 0x40) != 0 ? brightPalette : normalPalette;
            uint inkArgb = palette[ink];
            uint paperArgb = palette[paper];

            pixels[pixelIndex + 0] = (pixelByte & 0x80) != 0 ? inkArgb : paperArgb;
            pixels[pixelIndex + 1] = (pixelByte & 0x40) != 0 ? inkArgb : paperArgb;
            pixels[pixelIndex + 2] = (pixelByte & 0x20) != 0 ? inkArgb : paperArgb;
            pixels[pixelIndex + 3] = (pixelByte & 0x10) != 0 ? inkArgb : paperArgb;
            pixels[pixelIndex + 4] = (pixelByte & 0x08) != 0 ? inkArgb : paperArgb;
            pixels[pixelIndex + 5] = (pixelByte & 0x04) != 0 ? inkArgb : paperArgb;
            pixels[pixelIndex + 6] = (pixelByte & 0x02) != 0 ? inkArgb : paperArgb;
            pixels[pixelIndex + 7] = (pixelByte & 0x01) != 0 ? inkArgb : paperArgb;
        }

        private void RenderBorder(BorderFrame borderFrame)
        {
            IReadOnlyList<BorderEvent> events = borderFrame.Events;
            if (events.Count == 0)
            {
                pixels.AsSpan().Fill(normalPalette[borderFrame.InitialColor & 7]);
                return;
            }

            UlaTimingProfile timing = UlaTimingProfile.ForFrameLength(borderFrame.FrameTStates);
            int firstVisibleTState = timing.VisibleDisplayStartTState -
                                     (SpectrumMachine.BorderTopHeight * timing.LineTStates) -
                                     (SpectrumMachine.BorderLeftWidth / 2);
            int eventIndex = 0;
            int color = borderFrame.InitialColor;
            for (int y = 0; y < Height; y++)
            {
                int rowOffset = y * Width;
                int borderLatchTState = firstVisibleTState + y * timing.LineTStates + timing.BorderLatchLeadTStates;
                // One colour latch covers eight pixels at two pixels per T-state.
                for (int x = 0; x < Width; x += 8, borderLatchTState += 4)
                {
                    while (eventIndex < events.Count && events[eventIndex].TStateOffset <= borderLatchTState)
                    {
                        color = events[eventIndex].Color;
                        eventIndex++;
                    }

                    pixels.AsSpan(rowOffset + x, 8).Fill(normalPalette[color & 7]);
                }
            }
        }

        public static uint GetSpectrumColorArgb(int color, bool bright)
        {
            color &= 0x07;
            return bright ? BrightPalette[color] : NormalPalette[color];
        }
    }
}
