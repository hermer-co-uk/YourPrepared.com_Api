using System.Globalization;

namespace Prepper;

internal abstract class InventoryPage : ContentPage
{
    private readonly Label _status = new() { IsVisible = false };
    private readonly ActivityIndicator _busy = new() { IsVisible = false };

    protected VerticalStackLayout Fields { get; } = new() { Spacing = 12 };

    protected InventoryPage(string title)
    {
        Title = title;
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 20, 20, 32),
                Spacing = 12,
                MaximumWidthRequest = 600,
                Children = { _busy, _status, Fields }
            }
        };
    }

    protected void ShowStatus(string? text)
    {
        _status.Text = text;
        _status.IsVisible = !string.IsNullOrEmpty(text);
        if (_status.IsVisible)
        {
            SemanticScreenReader.Default.Announce(text!);
        }
    }

    protected Button Action(string text, Func<Task> run)
    {
        var button = new Button { Text = text };
        button.Clicked += async (_, _) => await RunAsync(run);
        return button;
    }

    protected async Task RunAsync(Func<Task> run)
    {
        if (_busy.IsRunning)
        {
            return;
        }

        _busy.IsRunning = _busy.IsVisible = true;
        Fields.IsEnabled = false;
        ShowStatus(null);
        try
        {
            await run();
        }
        catch (PrepperApiException exception)
        {
            ShowStatus(exception.Message);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            ShowStatus("Could not reach the Prepper API. Check the address or try again.");
        }
        catch (Exception exception) when (exception is FeatureNotSupportedException or PermissionException)
        {
            ShowStatus("Camera access is unavailable. You can enter the details by hand.");
        }
        catch (IOException)
        {
            ShowStatus("The photo could not be read. Try taking it again.");
        }
        catch (System.Text.Json.JsonException)
        {
            ShowStatus("The server returned a response this app couldn't read.");
        }
        finally
        {
            Fields.IsEnabled = true;
            _busy.IsRunning = _busy.IsVisible = false;
        }
    }

    protected async Task<(string? Barcode, bool FromPhoto)> ScanAsync(PrepperApiClient api)
    {
#if ANDROID
        if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
        {
            ShowStatus("Allow camera access in Android settings, or enter the barcode by hand.");
            return default;
        }

        var scanner = new BarcodePage();
        await Navigation.PushModalAsync(scanner);
        var scan = await scanner.Result;
        if (scan.Photo is { } photo)
        {
            ShowStatus("Reading the barcode photo…");
            var draft = await api.IdentifyBarcodeAsync(photo);
            return (draft.Barcode, true);
        }

        return (scan.Barcode, false);
#else
        ShowStatus("Barcode scanning is available on Android. You can enter the barcode by hand.");
        return default;
#endif
    }

    protected static bool TryQuantity(string? text, out decimal quantity) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.CurrentCulture, out quantity) && quantity > 0;

    protected async Task<FileResult?> CaptureProductPhotoAsync()
    {
        if (!MediaPicker.Default.IsCaptureSupported)
        {
            ShowStatus("Camera capture is unavailable. Enter the details by hand.");
            return null;
        }

        return await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions
        {
            MaximumWidth = 1600,
            MaximumHeight = 1600,
            CompressionQuality = 85,
            RotateImage = true,
            PreserveMetaData = false
        });
    }

    protected async Task<string?> ReadBarcodePhotoAsync(PrepperApiClient api)
    {
        if (await CaptureProductPhotoAsync() is not { } photo)
        {
            return null;
        }

        ShowStatus("Reading the barcode photo…");
        var draft = await api.IdentifyBarcodeAsync(photo);
        return draft.Barcode;
    }

    protected static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    protected static Label Section(string title)
    {
        var label = new Label { Text = title, FontSize = 19, FontAttributes = FontAttributes.Bold };
        SemanticProperties.SetHeadingLevel(label, SemanticHeadingLevel.Level2);
        return label;
    }
}
