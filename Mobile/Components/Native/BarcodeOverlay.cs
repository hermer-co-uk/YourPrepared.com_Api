namespace Prepper;

internal sealed class BarcodeOverlay : IDrawable
{
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        var width = dirtyRect.Width * 0.8f;
        var height = Math.Min(width * 0.7f, dirtyRect.Height * 0.6f);
        var left = (dirtyRect.Width - width) / 2;
        var top = (dirtyRect.Height - height) / 2;

        canvas.FillColor = Colors.Black.WithAlpha(0.55f);
        canvas.FillRectangle(0, 0, dirtyRect.Width, top);
        canvas.FillRectangle(0, top + height, dirtyRect.Width, dirtyRect.Height - top - height);
        canvas.FillRectangle(0, top, left, height);
        canvas.FillRectangle(left + width, top, left, height);
        canvas.StrokeColor = Colors.White;
        canvas.StrokeSize = 2;
        canvas.DrawRectangle(left, top, width, height);
    }
}
