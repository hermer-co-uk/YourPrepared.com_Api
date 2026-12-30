namespace Prepper;

internal sealed record NativeDestination(string Screen, string? Value = null, bool Flag = false)
{
    public bool IsPublic => Screen is "home" or "welcome" or "sign-up" or "sign-in" or "connect-server" or "invitation" or "invitation/problem" or "connection" or "screens" or "downloads" or "downloads/ai" or "downloads/packs" or "onboarding" or "settings/ai/endpoint";
}
internal static class NativeRoutes
{
    private static readonly HashSet<string> Exact = ["cash", "cash/add", "cash/adjust", "cash/access", "welcome", "sign-up", "sign-in", "connect-server", "invitation", "invitation/problem", "connection", "screens", "households", "settings", "downloads", "downloads/maps", "downloads/ai", "downloads/packs", "settings/ai", "settings/ai/endpoint", "people", "people/new", "people/invite", "people/medications", "people/map", "people/remove", "locations", "vehicles", "locations/new", "vehicles/new", "locations/move", "add", "add/food", "add/manual", "add/review", "inventory", "consume", "consume/equipment", "resources", "resources/maps", "resources/chat"];
    public static NativeDestination Resolve(string route)
    {
        var path = route.Split('?')[0].Trim('/');
        if (path.Length == 0) return new("home");
        if (Exact.Contains(path)) return new(path);
        var parts = path.Split('/');
        if(parts.Length==3 && parts[0]=="cash" && parts[1]=="location") return new("cash-location", Uri.UnescapeDataString(parts[2]));
        if (parts[0] == "onboarding" && (parts.Length == 1 || parts.Length == 2 && new[] { "household", "locations", "vehicles", "people", "ai", "downloads" }.Contains(parts[1]))) return new("onboarding", parts.Length == 1 ? "household" : parts[1]);
        if (parts.Length == 2 && parts[0] == "resources" && new[] { "medical", "survival", "wiki" }.Contains(parts[1])) return new("reference", parts[1]);
        if (parts.Length == 2 && parts[0] == "people") return new("person", parts[1]);
        if (parts.Length == 3 && parts[0] == "people" && new[] { "invite", "medications", "remove" }.Contains(parts[2])) return new("people/" + parts[2], parts[1]);
        if (parts.Length == 3 && parts[0] is "locations" or "vehicles" && parts[2] == "edit") return new("place-edit", Uri.UnescapeDataString(parts[1]), parts[0] == "vehicles");
        if (parts.Length == 2 && parts[0] == "locations") return new("place", Uri.UnescapeDataString(parts[1]));
        if (parts.Length == 3 && parts[0] == "locations" && parts[1] == "move") return new("locations/move", Uri.UnescapeDataString(parts[2]));
        if (parts.Length == 3 && parts[0] == "add" && parts[1] == "review") return new("add/review", parts[2]);
        if (parts.Length == 2 && parts[0] == "add" && new[] { "water", "fuel", "medicine", "critical-medicine", "power", "supplies" }.Contains(parts[1])) return new("resource-entry", parts[1]);
        if (parts.Length == 2 && parts[0] is "product" or "consume") return new(parts[0] == "product" ? "product" : "consume-item", Uri.UnescapeDataString(parts[1]));
        throw new InvalidOperationException("This screen is not available.");
    }
}

