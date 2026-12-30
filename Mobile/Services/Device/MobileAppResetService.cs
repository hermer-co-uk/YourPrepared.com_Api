namespace Prepper;
internal sealed class MobileAppResetService(AppConnection connection, OfflineMapService maps, ScreenWorkspace workspace, CashClient cash)
{
    public async Task ResetAsync()
    {
        connection.BeginReset();
        // Stop current cache writes before deleting their files. No server reset endpoint is called.
        await workspace.WaitForIdleAsync();
        await cash.WaitForIdleAsync();
        await maps.CancelAndWaitAsync();
        await PrepperApiClient.RetireAllAsync();
        var root = Path.GetFullPath(FileSystem.AppDataDirectory);
        foreach (var name in new[] { "stashes", "product-photos", "local-resources", "screen-drafts", "cash-totals" })
        {
            var target = Path.GetFullPath(Path.Combine(root, name));
            if (!target.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Invalid app data path.");
            if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
        }
        Preferences.Default.Clear();
        await connection.ClearAsync();
    }
}
