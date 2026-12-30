namespace Prepper;
internal sealed class SecureDeviceSessionStorage : IDeviceSessionStorage
{
    private const string Key = "YourPrepared.DeviceSessions.v1";
    public async Task<string?> ReadAsync()
    {
        try { return await SecureStorage.Default.GetAsync(Key); }
        catch (Exception exception) { throw new IOException("Secure app storage could not be opened.", exception); }
    }
    public async Task WriteAsync(string value)
    {
        try { await SecureStorage.Default.SetAsync(Key, value); }
        catch (Exception exception) { throw new IOException("App access could not be saved securely.", exception); }
    }
    public void Clear()
    {
        try { SecureStorage.Default.Remove(Key); }
        catch (Exception exception) { throw new IOException("Saved app access could not be cleared.", exception); }
    }
}
