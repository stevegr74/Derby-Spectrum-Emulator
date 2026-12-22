namespace Derby;

internal sealed class PresentationPictureBox : PictureBox
{
    private bool usesSwapChain;

    internal void SetSwapChainActive(bool active) => usesSwapChain = active;

    internal void RestoreWinFormsPainting()
    {
        if (!usesSwapChain)
            return;
        usesSwapChain = false;
        // A window that has accepted a flip-model present cannot go back to GDI.
        if (IsHandleCreated && !Disposing && !IsDisposed)
            RecreateHandle();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (!usesSwapChain)
            base.OnPaintBackground(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!usesSwapChain)
            base.OnPaint(e);
    }
}
