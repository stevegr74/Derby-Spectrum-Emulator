using Xunit;

namespace Derby.Tests;

public sealed class PalTvFilterTests
{
    [Theory]
    [InlineData(1, 0x5C215287u)]
    [InlineData(2, 0xC0D40221u)]
    [InlineData(3, 0x5406FFF6u)]
    public void MultiRowOutputPreservesPixelsAndStridePadding(int scale, uint expected)
    {
        const int width = 5, height = 3;
        uint[] input =
        [
            0xFF000000, 0xFF00FFFF, 0xFFFFFFFF, 0xFF808080, 0xFF112233,
            0xFF000000, 0xFFFF00FF, 0xFF000000, 0xFF0000FF, 0xFFDDDD00,
            0xFFFFFFFF, 0xFFFF0000, 0xFFFF0000, 0xFF00FF00, 0xFF375782
        ];
        int stride = width * scale + 2;
        uint[] output = Enumerable.Repeat(0x11223344u, stride * height * scale).ToArray();
        PalTvFilter.Scale(input, width, height, output, stride, scale);

        uint hash = 2166136261;
        foreach (uint pixel in output)
            hash = unchecked((hash ^ pixel) * 16777619);
        Assert.Equal(expected, hash);
    }

    [Theory]
    [InlineData(2, 0x48D9FE8Au)]
    [InlineData(3, 0xA274DABBu)]
    public void ScanlineReusePreservesRepeatedColoursAndTransitions(int scale, uint expected)
    {
        const int width = 17, height = 8;
        uint state = 0x46D8EF31u;
        var input = new uint[width * height];
        for (int i = 0; i < input.Length; i++)
        {
            state = unchecked(state * 1664525u + 1013904223u);
            input[i] = i % width < width / 2
                ? 0xFF000000u | (state >> 8)
                : i % 19 < 13 ? 0xFFFFFFFFu : 0xFF0000FFu;
        }

        int stride = width * scale + 3;
        var output = Enumerable.Repeat(0x11223344u, stride * height * scale).ToArray();
        PalTvFilter.Scale(input, width, height, output, stride, scale);

        uint hash = 2166136261;
        foreach (uint pixel in output)
            hash = unchecked((hash ^ pixel) * 16777619);
        Assert.Equal(expected, hash);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void SinglePixelTextStrokeStaysDarkAgainstLightPaper(int scale)
    {
        const uint paper = 0xFFD7D7D7;
        uint[] input = [paper, paper, paper, 0xFF000000, paper, paper, paper];
        uint[] output = Render(input, scale);
        for (int y = 0; y < scale; y++)
        {
            int row = y * input.Length * scale;
            Assert.InRange(output[row + 3 * scale] & 255, 0u, 78u);
            Assert.InRange(output[row] & 255, 200u, 215u);
        }
    }

    [Fact]
    public void ColourSpreadsPastTheEdgeWithoutLiftingDistantBlack()
    {
        const uint black = 0xFF000000;
        uint[] input = [black, black, black, black, 0xFF00FFFF, 0xFF00FFFF, 0xFF00FFFF, 0xFF00FFFF];
        uint[] output = Render(input, 3);
        Assert.Equal(black, output[0]);
        uint fringe = output[3 * 3 + 2];
        Assert.True((fringe & 255) > ((fringe >> 16) & 255) + 30);
    }

    [Fact]
    public void OnlyBrightPixelsProduceAVerticalHalo()
    {
        const uint black = 0xFF000000;
        uint[] input = [black, 0xFFFFFFFF, black, black, 0xFF808080, black, black];
        var output = new uint[input.Length];
        PalTvFilter.Scale(input, 1, input.Length, output, 1, 1);
        Assert.InRange(output[0] & 255, 8u, 18u);
        Assert.Equal(black, output[3]);
        Assert.Equal(black, output[5]);
    }

    [Fact]
    public void RomMenuCyanIsDimmerThanWhitePaperWithoutLiftingRed()
    {
        const int scale = 3;
        uint[] input = Enumerable.Repeat(0xFF00FFFFu, 8).Concat(Enumerable.Repeat(0xFFFFFFFFu, 8)).ToArray();
        uint[] output = Render(input, scale);
        int stride = input.Length * scale;
        double MeanChannel(int column, int shift) => Enumerable.Range(0, scale)
            .Average(y => (int)((output[y * stride + column] >> shift) & 255));

        Assert.Equal(0, MeanChannel(3 * scale, 16));
        Assert.InRange(MeanChannel(3 * scale, 8) / MeanChannel(12 * scale, 8), 0.85, 0.89);
        Assert.InRange(MeanChannel(3 * scale, 0) / MeanChannel(12 * scale, 0), 0.85, 0.89);
    }

    private static uint[] Render(uint[] input, int scale)
    {
        var output = new uint[input.Length * scale * scale];
        PalTvFilter.Scale(input, input.Length, 1, output, input.Length * scale, scale);
        return output;
    }
}
