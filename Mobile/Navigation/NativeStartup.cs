namespace Prepper;
// Pure startup policy, shared by the native navigator and its desktop tests.
internal static class NativeStartup
{
    public static string Root(bool initialized, bool resetting, bool connected, bool membership, bool household, bool maps, bool resources) =>
        !initialized ? "loading" : resetting ? "resetting" : !connected ? "welcome" : !membership || !household || !maps || !resources ? "setup" : "home";
}
