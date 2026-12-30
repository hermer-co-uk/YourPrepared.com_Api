namespace Prepper;
internal sealed class NutritionCameraPage : ContentPage
{
    private readonly BarcodeScanning.CameraView camera = new() { CameraEnabled = false, TapToFocusEnabled = true,
        BarcodeSymbologies = BarcodeScanning.BarcodeFormats.QRCode };
    private readonly TaskCompletionSource<byte[]?> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource<byte[]>? capture;
    private readonly Label status = new() { TextColor = Colors.White };
    private readonly Button shutter = new() { Text = "Photograph nutrition label" };
    private bool closing;
    public Task<byte[]?> Result => result.Task;
    public NutritionCameraPage()
    {
        Title = "Nutrition label"; BackgroundColor = Colors.Black;
        var preview = new Grid(); preview.Add(camera);
        preview.Add(new GraphicsView { Drawable = new NutritionGuide(), InputTransparent = true });
        var instructions = new Label { Text = "Fill the large frame with the nutrition label. Include calories, serving size and servings per package. Tap to focus; avoid glare.", TextColor = Colors.White, Margin = 18, FontSize = 17 };
        var cancel = new Button { Text = "Cancel" };
        cancel.Clicked += async (_, _) => { closing = true; await Navigation.PopModalAsync(); result.TrySetResult(null); };
        shutter.Clicked += async (_, _) =>
        {
            shutter.IsEnabled = false; status.Text = "Capturing…";
            capture = new(TaskCreationOptions.RunContinuationsAsynchronously);
            camera.CaptureNextFrame = true;
            try
            {
                var photo = await capture.Task.WaitAsync(TimeSpan.FromSeconds(10));
                if (photo.Length > 5 * 1024 * 1024) { status.Text = "The image is too large. Try again."; return; }
                closing = true; await Navigation.PopModalAsync(); result.TrySetResult(photo);
            }
            catch (Exception exception) when (exception is TimeoutException or IOException or OperationCanceledException)
            { if (!closing) status.Text = "Could not capture the label. Tap to focus and try again."; }
            finally { capture = null; shutter.IsEnabled = true; }
        };
        camera.OnImageCaptured += OnCaptured;
        var actions = new VerticalStackLayout { Padding = 18, Spacing = 8, Children = { status, shutter, cancel } };
        var layout = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        layout.Add(instructions); layout.Add(preview, 0, 1); layout.Add(actions, 0, 2); Content = layout;
    }
    protected override void OnAppearing() { base.OnAppearing(); camera.CameraEnabled = true; }
    protected override void OnDisappearing()
    {
        camera.CameraEnabled = false; camera.OnImageCaptured -= OnCaptured; capture?.TrySetCanceled();
        if (!closing) result.TrySetResult(null);
        base.OnDisappearing();
    }
    private void OnCaptured(object? sender, BarcodeScanning.OnImageCapturedEventArg args)
    {
        using var image = args.Image;
        if (capture is not { } pending) return;
        try { using var output = new MemoryStream(); image.Save(output, Microsoft.Maui.Graphics.ImageFormat.Jpeg, 0.9f); pending.TrySetResult(output.ToArray()); }
        catch (Exception exception) { pending.TrySetException(new IOException("Could not capture the nutrition label.", exception)); }
    }
    private sealed class NutritionGuide : IDrawable
    {
        public void Draw(ICanvas canvas, RectF bounds)
        {
            var left = 16f; var top = bounds.Height * .1f; var width = Math.Max(0, bounds.Width - 32); var height = bounds.Height * .8f;
            canvas.FillColor = Color.FromArgb("#88000000");
            canvas.FillRectangle(0, 0, bounds.Width, top); canvas.FillRectangle(0, top + height, bounds.Width, bounds.Height - top - height);
            canvas.FillRectangle(0, top, left, height); canvas.FillRectangle(left + width, top, 16, height);
            canvas.StrokeColor = Colors.White; canvas.StrokeSize = 3; canvas.DrawRoundedRectangle(left, top, width, height, 12);
        }
    }
}