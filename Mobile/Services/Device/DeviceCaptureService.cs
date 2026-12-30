namespace Prepper;

internal sealed class DeviceCaptureService(AppConnection connection, MobileAppResetService reset)
{
    private static INavigation Navigation => Application.Current!.Windows[0].Page!.Navigation;

    public async Task<(string? Barcode, bool FromPhoto)> ScanAsync(PrepperApiClient api)
    {
#if ANDROID
        return await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
            {
                throw new PermissionException("Camera permission is required to scan a barcode.");
            }

            var scanner = new BarcodePage();
            await Navigation.PushModalAsync(scanner);
            var scan = await scanner.Result;
            if (scan.Photo is { } photo)
            {
                var draft = await api.IdentifyBarcodeAsync(photo);
                return (draft.Barcode, true);
            }

            return (scan.Barcode, false);
        });
#else
        throw new FeatureNotSupportedException("Live barcode scanning is available on Android.");
#endif
    }

    public Task<string?> ScanInvitationAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
#if ANDROID
        if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
            throw new PermissionException("Camera permission is needed to scan an invitation. You can also paste its link.");
        var scanner = new BarcodePage(invitationMode: true);
        await Navigation.PushModalAsync(scanner);
        return (await scanner.Result).Barcode;
#else
        throw new FeatureNotSupportedException("Invitation camera scanning is available on Android. Paste the invitation link instead.");
#endif
    });
    public Task<byte[]?> PhotographNutritionAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
#if ANDROID
        if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
            throw new PermissionException("Camera permission is required to photograph the nutrition label.");
        var camera = new NutritionCameraPage(); await Navigation.PushModalAsync(camera); return await camera.Result;
#else
        if (await PhotographAsync() is not { } photo) return null;
        await using var input = await photo.OpenReadAsync(); using var output = new MemoryStream(); await input.CopyToAsync(output); return output.ToArray();
#endif
    });
    public Task<FileResult?> PhotographAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        if (!MediaPicker.Default.IsCaptureSupported)
        {
            throw new FeatureNotSupportedException("Camera capture is unavailable on this device.");
        }

        return await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions
        {
            MaximumWidth = 1600, MaximumHeight = 1600, CompressionQuality = 85,
            RotateImage = true, PreserveMetaData = false
        });
    });

    public Task OpenSettingsAsync() => MainThread.InvokeOnMainThreadAsync(() => Navigation.PushAsync(new SettingsPage(connection, reset)));
    public Task OpenSyncAsync(PrepperApiClient api) =>
        MainThread.InvokeOnMainThreadAsync(() => Navigation.PushAsync(new SyncStatusPage(api)));

    public static async Task<string?> PhotoDataUrlAsync(FileResult photo)
    {
        await using var stream = await photo.OpenReadAsync();
        using var output = new MemoryStream();
        await stream.CopyToAsync(output);
        if (output.Length > 5 * 1024 * 1024) return null;
        var bytes = output.ToArray();
        var mime = bytes.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47 }) ? "image/png" : "image/jpeg";
        return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
    }
}
