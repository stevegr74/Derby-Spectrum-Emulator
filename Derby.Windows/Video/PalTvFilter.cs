namespace Derby;

internal static class PalTvFilter
{
    internal static void Scale(ReadOnlySpan<uint> source, int width, int height, Span<uint> destination,
        int stride, int scale)
    {
        Span<Signal> row = stackalloc Signal[width];
        Span<Signal> above = stackalloc Signal[width];
        Span<Signal> current = stackalloc Signal[width];
        Span<Signal> below = stackalloc Signal[width];
        ConvertRow(source[..width], current);
        current.CopyTo(above);
        ConvertRow(source.Slice(height > 1 ? width : 0, width), below);
        int edge = width - 1;
        int blend = (scale - 1) * 56 / scale;
        int outputWidth = width * scale;
        var scanlinePixel = new ScanlinePixel();
        for (int y = 0; y < height; y++)
        {
            Signal l2 = current[0];
            Signal l3 = l2;
            Signal l1 = l2;
            Signal center = l2;
            Signal r1 = current[Math.Min(1, edge)];
            Signal r2 = current[Math.Min(2, edge)];
            for (int x = 0; x < width; x++)
            {
                Signal r3 = current[Math.Min(x + 3, edge)];
                // The composite reference spreads colour across the menu edge more than luma.
                int luma = (22 * (l1.Y + r1.Y) + 212 * center.Y + 128) >> 8;
                int u = SpreadChroma(l3.U + r3.U, l2.U + r2.U, l1.U + r1.U, center.U);
                int v = SpreadChroma(l3.V + r3.V, l2.V + r2.V, l1.V + r1.V, center.V);
                int neighbour = Math.Max(Math.Max(l1.Y, r1.Y),
                    Math.Max(above[x].RawY, below[x].RawY));
                // Only bright neighbours spill light, and never onto a brighter pixel.
                int halo = Math.Min(Math.Max(0, neighbour - 180), Math.Max(0, neighbour - center.Y)) / 6;
                row[x] = new Signal(luma + halo, u, v);
                (l3, l2, l1, center, r1, r2) = (l2, l1, center, r1, r2, r3);
            }

            int firstRow = y * scale * stride;
            Span<uint> output = destination.Slice(firstRow, (scale - 1) * stride + width * scale);
            if (scale == 1)
            {
                for (int x = 0; x < width; x++)
                {
                    Signal pixel = row[x];
                    output[x] = Pack(pixel.Y + pixel.V, Green(pixel), pixel.Y + pixel.U);
                }
            }
            else
            {
                int brightOffset = scale == 3 ? stride : 0;
                Span<uint> bright = output.Slice(brightOffset, outputWidth);
                Span<uint> dim = output.Slice(scale == 3 ? 0 : stride, outputWidth);
                Signal left = row[0];
                for (int x = 0, column = 0; x < width; x++)
                {
                    Signal pixel = row[x];
                    Signal right = row[Math.Min(x + 1, edge)];
                    scanlinePixel.Write(bright, dim, column++, Blend(pixel, left, blend));
                    if (scale == 3)
                        scanlinePixel.Write(bright, dim, column++, pixel);
                    scanlinePixel.Write(bright, dim, column++, Blend(pixel, right, blend));
                    left = pixel;
                }
                // The two dim rows at 3x contain the same pixels; leave stride padding alone.
                if (scale == 3)
                    dim.CopyTo(output.Slice(2 * stride, outputWidth));
            }

            // The next scanline reuses the two overlapping source rows.
            Span<Signal> recycled = above;
            above = current;
            current = below;
            below = recycled;
            if (y + 2 < height)
                ConvertRow(source.Slice((y + 2) * width, width), below);
            else
                current.CopyTo(below);
        }
    }

    private static void ConvertRow(ReadOnlySpan<uint> source, Span<Signal> row)
    {
        uint previous = source[0];
        Signal signal = Signal.From(previous);
        for (int x = 0; x < source.Length; x++)
        {
            uint argb = source[x];
            if (argb != previous)
            {
                previous = argb;
                signal = Signal.From(argb);
            }
            row[x] = signal;
        }
    }

    private struct ScanlinePixel()
    {
        private Signal previous;
        private uint bright = 0xFF000000u;
        private uint dim = 0xFF000000u;

        public void Write(Span<uint> brightRow, Span<uint> dimRow, int column, Signal pixel)
        {
            if (pixel.Y != previous.Y || pixel.U != previous.U || pixel.V != previous.V)
            {
                int r = pixel.Y + pixel.V;
                int g = Green(pixel);
                int b = pixel.Y + pixel.U;
                int gain = 226 + pixel.Y / 12;
                bright = Pack(r, g, b);
                dim = Pack(r * gain >> 8, g * gain >> 8, b * gain >> 8);
                previous = pixel;
            }
            brightRow[column] = bright;
            dimRow[column] = dim;
        }
    }

    private static int Green(Signal pixel) => pixel.Y - (77 * pixel.V + 29 * pixel.U) / 150;

    private static Signal Blend(Signal pixel, Signal neighbour, int weight) =>
        new(Blend(pixel.Y, neighbour.Y, weight), Blend(pixel.U, neighbour.U, weight), Blend(pixel.V, neighbour.V, weight));

    private static int Blend(int current, int neighbour, int weight) =>
        current + ((neighbour - current) * weight >> 8);

    private static int SpreadChroma(int far, int middle, int near, int center) =>
        15 * (2 * far + 4 * middle + 6 * near + 8 * center) / 512;

    private static uint Pack(int r, int g, int b) => 0xFF000000u |
        ((uint)Math.Clamp(r, 0, 255) << 16) |
        ((uint)Math.Clamp(g, 0, 255) << 8) |
        (uint)Math.Clamp(b, 0, 255);

    private static int Luma(uint argb) =>
        (77 * (int)((argb >> 16) & 255) + 150 * (int)((argb >> 8) & 255) + 29 * (int)(argb & 255) + 128) >> 8;

    private readonly struct Signal(int y, int u, int v, int rawY = 0)
    {
        public readonly int Y = y;
        public readonly int U = u;
        public readonly int V = v;
        public readonly int RawY = rawY;

        public static Signal From(uint argb)
        {
            int y = Luma(argb);
            int r = (int)((argb >> 16) & 255);
            int g = (int)((argb >> 8) & 255);
            int b = (int)(argb & 255);
            int spread = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
            // Match the cyan-to-paper contrast without tinting or dimming neutral shades.
            int rolloff = (y * spread + 1024) >> 11;
            return new(y - rolloff, b - y, r - y, y);
        }
    }
}
