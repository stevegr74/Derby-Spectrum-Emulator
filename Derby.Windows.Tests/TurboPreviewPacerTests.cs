using Xunit;

namespace Derby.Tests;

public sealed class TurboPreviewPacerTests
{
    [Fact]
    public void LatePreviewDoesNotMoveTheNextSlot()
    {
        var pacer = new TurboPreviewPacer(20);
        Assert.True(pacer.TryAdvance(100));
        Assert.False(pacer.TryAdvance(119));
        Assert.True(pacer.TryAdvance(125));
        Assert.False(pacer.TryAdvance(139));
        Assert.True(pacer.TryAdvance(140));
    }

    [Fact]
    public void MissedSlotsAreNotReplayed()
    {
        var pacer = new TurboPreviewPacer(20);
        Assert.True(pacer.TryAdvance(100));
        Assert.True(pacer.TryAdvance(168));
        Assert.False(pacer.TryAdvance(168));
        Assert.False(pacer.TryAdvance(179));
        Assert.True(pacer.TryAdvance(180));
        pacer.Reset();
        Assert.True(pacer.TryAdvance(181));
    }
}
