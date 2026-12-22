using System.Drawing;
using System.Windows.Forms;
using Xunit;

namespace Derby.Tests;

public sealed class PresentationPictureBoxTests
{
    [Fact]
    public void FlipModeSuppressesGdiPaintAndFallbackRestoresIt()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var source = new Bitmap(16, 16);
                using (Graphics graphics = Graphics.FromImage(source))
                    graphics.Clear(Color.Lime);
                using var picture = new PresentationPictureBox
                {
                    Size = source.Size,
                    SizeMode = PictureBoxSizeMode.StretchImage,
                    BackColor = Color.Red,
                    Image = source
                };
                int PaintCenter()
                {
                    using var output = new Bitmap(16, 16);
                    picture.DrawToBitmap(output, new Rectangle(Point.Empty, output.Size));
                    return output.GetPixel(8, 8).ToArgb();
                }

                Assert.Equal(Color.Lime.ToArgb(), PaintCenter());
                picture.SetSwapChainActive(true);
                Assert.NotEqual(Color.Lime.ToArgb(), PaintCenter());
                picture.RestoreWinFormsPainting();
                Assert.Equal(Color.Lime.ToArgb(), PaintCenter());
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
    }
}
