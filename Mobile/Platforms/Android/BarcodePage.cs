using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;
using Android.Graphics;

namespace Prepper;

internal sealed class BarcodePage : ContentPage
{
    private readonly TaskCompletionSource<(string? Barcode, byte[]? Photo)> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CameraBarcodeReaderView? _camera;
    private readonly BarcodeScanning.CameraView? _googleCamera;
    private readonly Button _readWithAi = new() { Text = "Read Bar Code with AI" };
    private readonly Label _captureStatus = new() { IsVisible = false };
    private TaskCompletionSource<byte[]>? _nextFrame;
    private bool _capturing;
    private bool _closing;

    private readonly bool _invitationMode;
    public BarcodePage(bool invitationMode = false)
    {
        _invitationMode = invitationMode;
        _readWithAi.IsVisible = !invitationMode;
        View preview;
        if (ScannerSettings.Provider == ScannerProvider.Google)
        {
            _googleCamera = new BarcodeScanning.CameraView
            {
                TapToFocusEnabled = true,
                BarcodeSymbologies = BarcodeScanning.BarcodeFormats.Code128 | BarcodeScanning.BarcodeFormats.Code39
                    | BarcodeScanning.BarcodeFormats.Code93 | BarcodeScanning.BarcodeFormats.CodaBar
                    | BarcodeScanning.BarcodeFormats.Ean13 | BarcodeScanning.BarcodeFormats.Ean8
                    | BarcodeScanning.BarcodeFormats.Itf | BarcodeScanning.BarcodeFormats.Upca
                    | BarcodeScanning.BarcodeFormats.Upce | BarcodeScanning.BarcodeFormats.DataMatrix
                    | BarcodeScanning.BarcodeFormats.QRCode
            };
            _googleCamera.OnDetectionFinished += OnGoogleDetected;
            _googleCamera.OnImageCaptured += OnGoogleImageCaptured;
            preview = _googleCamera;
        }
        else
        {
            _camera = new CameraBarcodeReaderView
            {
                Options = new BarcodeReaderOptions
                {
                    Formats = BarcodeFormats.OneDimensional | BarcodeFormat.QrCode | BarcodeFormat.DataMatrix,
                    TryHarder = true,
                    AutoRotate = true
                },
                IsDetecting = true
            };
            _camera.BarcodesDetected += OnBarcodeDetected;
            _camera.FrameReady += OnFrameReady;
            preview = _camera;
        }

        var cancel = new Button { Text = "Cancel" };
        cancel.Clicked += async (_, _) => await CloseAsync(null);
        _readWithAi.Clicked += async (_, _) => await CaptureAsync();
        var actions = new VerticalStackLayout
        {
            Padding = 16,
            Spacing = 8,
            Children = { _captureStatus, _readWithAi, cancel }
        };
        var layout = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) }
        };
        var cameraArea = new Grid();
        cameraArea.Add(preview);
        cameraArea.Add(new GraphicsView { Drawable = new BarcodeOverlay(), InputTransparent = true });
        cameraArea.Add(new Label
        {
            Text = invitationMode ? "Place the invitation QR code in the centre" : "Place the barcode in the centre",
            TextColor = Colors.White,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(12, 24),
            InputTransparent = true
        });
        layout.Add(cameraArea);
        layout.Add(actions, 0, 1);
        Content = layout;
    }

    public Task<(string? Barcode, byte[]? Photo)> Result => _result.Task;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_googleCamera is not null)
        {
            _googleCamera.CameraEnabled = true;
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (_camera is not null)
        {
            _camera.IsDetecting = false;
            _camera.BarcodesDetected -= OnBarcodeDetected;
            _camera.FrameReady -= OnFrameReady;
        }

        if (_googleCamera is not null)
        {
            _googleCamera.CameraEnabled = false;
            _googleCamera.OnDetectionFinished -= OnGoogleDetected;
            _googleCamera.OnImageCaptured -= OnGoogleImageCaptured;
        }
        if (!_closing)
        {
            _result.TrySetResult(default);
        }

        Interlocked.Exchange(ref _nextFrame, null)?.TrySetCanceled();
    }

    private string? ReadScannedValue(string? value, bool squareCode) =>
        _invitationMode ? (InvitationLink.TryParse(value, out _) ? value : null) : ScannedBarcode.ReadProductCode(value, squareCode);

    private void OnGoogleDetected(object? sender, BarcodeScanning.OnDetectionFinishedEventArg args)
    {
        if (_capturing || _closing)
        {
            return;
        }

        var barcode = args.BarcodeResults.Select(result => ReadScannedValue(result.RawValue,
                result.BarcodeFormat is BarcodeScanning.BarcodeFormats.DataMatrix or BarcodeScanning.BarcodeFormats.QRCode))
            .FirstOrDefault(value => value is not null);
        if (barcode is not null)
        {
            Dispatcher.Dispatch(async () =>
            {
                if (!_capturing)
                {
                    await CloseAsync(barcode);
                }
            });
        }
    }

    private void OnGoogleImageCaptured(object? sender, BarcodeScanning.OnImageCapturedEventArg args)
    {
        var pending = Interlocked.Exchange(ref _nextFrame, null);
        using var image = args.Image;
        if (pending is null)
        {
            return;
        }

        try
        {
            using var output = new MemoryStream();
            image.Save(output, Microsoft.Maui.Graphics.ImageFormat.Jpeg, 0.9f);
            pending.TrySetResult(output.ToArray());
        }
        catch (Exception exception) when (exception is IOException or Java.Lang.Exception)
        {
            pending.TrySetException(exception);
        }
    }

    private void OnBarcodeDetected(object? sender, BarcodeDetectionEventArgs args)
    {
        var barcode = args.Results.Select(result => ReadScannedValue(result.Value,
                result.Format is BarcodeFormat.DataMatrix or BarcodeFormat.QrCode))
            .FirstOrDefault(value => value is not null);
        if (barcode is not null)
        {
            Dispatcher.Dispatch(async () =>
            {
                if (!_capturing)
                {
                    await CloseAsync(barcode);
                }
            });
        }
    }

    private async Task CaptureAsync()
    {
        if (_capturing || _closing)
        {
            return;
        }

        _capturing = true;
        _readWithAi.IsEnabled = false;
        if (_camera is not null)
        {
            _camera.IsDetecting = false;
        }
        _captureStatus.Text = "Capturing camera frame…";
        _captureStatus.IsVisible = true;
        var pending = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref _nextFrame, pending);
        if (_googleCamera is not null)
        {
            _googleCamera.CaptureNextFrame = true;
        }
        try
        {
            var photo = await pending.Task.WaitAsync(TimeSpan.FromSeconds(2));
            await CloseAsync(null, photo);
        }
        catch (OperationCanceledException) when (_closing || _result.Task.IsCompleted)
        {
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or Java.Lang.Exception)
        {
            _captureStatus.Text = "Could not grab a camera frame. Try again.";
        }
        finally
        {
            Interlocked.CompareExchange(ref _nextFrame, null, pending);
            if (_googleCamera is not null)
            {
                _googleCamera.CaptureNextFrame = false;
            }
            _capturing = false;
            if (!_closing && !_result.Task.IsCompleted)
            {
                _readWithAi.IsEnabled = true;
                if (_camera is not null)
                {
                    _camera.IsDetecting = true;
                }
            }
        }
    }

    private void OnFrameReady(object? sender, CameraFrameBufferEventArgs args)
    {
        var pending = Interlocked.Exchange(ref _nextFrame, null);
        if (pending is null)
        {
            return;
        }

        try
        {
            // ZXing provides contiguous RGBA bytes for this callback only.
            var width = (int)args.Data.Size.Width;
            var height = (int)args.Data.Size.Height;
            using var buffer = args.Data.Data.Duplicate();
            buffer.Position(0);
            using var bitmap = Bitmap.CreateBitmap(width, height, Bitmap.Config.Argb8888!);
            bitmap.CopyPixelsFromBuffer(buffer);
            using var output = new MemoryStream();
            if (!bitmap.Compress(Bitmap.CompressFormat.Jpeg!, 90, output))
            {
                throw new IOException("Could not encode the barcode frame.");
            }

            pending.TrySetResult(output.ToArray());
        }
        catch (Exception exception) when (exception is IOException or Java.Lang.Exception)
        {
            pending.TrySetException(exception);
        }
    }

    private async Task CloseAsync(string? barcode, byte[]? photo = null)
    {
        if (_closing || _result.Task.IsCompleted)
        {
            return;
        }

        _closing = true;
        if (_camera is not null)
        {
            _camera.IsDetecting = false;
        }

        if (_googleCamera is not null)
        {
            _googleCamera.CameraEnabled = false;
        }
        Interlocked.Exchange(ref _nextFrame, null)?.TrySetCanceled();
        try
        {
            await Navigation.PopModalAsync();
            _result.TrySetResult((barcode, photo));
        }
        catch (InvalidOperationException)
        {
            _result.TrySetResult(default);
        }
    }
}
