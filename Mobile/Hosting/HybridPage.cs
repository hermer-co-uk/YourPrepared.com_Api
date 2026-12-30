using Microsoft.AspNetCore.Components.WebView.Maui;

namespace Prepper;

public sealed class HybridPage : ContentPage
{
    public HybridPage()
    {
        NavigationPage.SetHasNavigationBar(this, false);
        BackgroundColor = Color.FromArgb("#e9fef4");
        var webView = new BlazorWebView { HostPage = "wwwroot/index.html" };
        webView.RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(Components.AppRoot)
        });
        Content = webView;
    }
}
