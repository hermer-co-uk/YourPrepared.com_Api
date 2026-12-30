# YourPrepared.com mobile app

The app now uses **separate native MAUI pages**, hosted by a `NavigationPage`. It no longer opens the BlazorWebView as its mobile root.

Start with [native pages and navigation](docs/native-pages.md), [the screen map](docs/screen-map.md) and the in-app **Home → Screen guide**.

## Where to edit

| Area | Files |
|---|---|
| Application entry | `App.xaml.cs`, `MauiProgram.cs` |
| Native navigation and connection gates | `Navigation/NativeAppNavigator.cs`, `NativeRoutes.cs`, `NativeStartup.cs` |
| Screen guide | `Navigation/NativeScreenCatalog.cs`, `Features/ScreenGuide/NativeScreenGuidePage.cs` |
| Home layout | `Features/Home/NativeHomePage.xaml` and `.xaml.cs` |
| Resource selection | `Features/AddResources/NativeAddResourcePage.xaml` and `.xaml.cs` |
| Food capture choices | `Features/AddResources/NativeFoodEntryPage.xaml` and `.xaml.cs` |
| Product / nutrition review | `Features/Products/NativeProductPage.cs`, `NativeNutritionPage.cs` |
| Stock intake | `Features/AddResources/NativeStockIntakePage.cs` |
| Inventory and consumption | `Features/Locations/NativeInventoryPage.cs`, `Features/Consumption/NativeConsumeListPage.cs`, `NativeConsumePage.cs` |
| Other screens | `Native*Page.cs` files in the matching feature folder |
| Shared screen frame | `Components/Native/ScreenFrame.xaml` and `.xaml.cs` |
| Shared controls and page behavior | `Components/Native/NativeScreen.cs`, `NativeControls.cs`, `StockFiltersView.cs`, `NativeStockListPage.cs` |
| Shared native button styles | `Resources/Styles/NativeScreens.xaml` |

The remaining form layouts use the reusable native controls in C#. Each can be converted to its own XAML layout when we refine that screen. Data-driven screens such as the setup steps and reference libraries reuse one native page class with different parameters; each navigation still creates a separate page on the native stack.

## Navigation

Home has Add resources, Consume/remove and View stock, followed by the management links. Feature pages use the native toolbar Back button and Android Back. Successful stock intake/consumption returns to Home and clears the detail stack. Back at the root retains normal Android behavior.

Switching a connection or resetting replaces the native root and clears the old navigation context. Invitations still establish real device sessions. Camera pages remain native modals; backing out cancels their capture.

Working stock, nutrition, invitation and map-download services remain in use. Preview people/places/non-food forms still write only to the per-connection `ScreenWorkspace`, separately from real inventory. App reset removes those previews as before.

## Reuse with the website

Shared data contracts remain in `../ApiModels`. Keep business rules outside page classes and use services for API, stock sync, nutrition and storage. Native MAUI layouts are mobile-specific; the future Blazor website can reuse shared models/rules and adapt service interfaces for its environment.

The previous Razor screens, `Components/AppRoot.razor`, Blazor layouts, `Hosting/HybridPage.cs` and `wwwroot` are retained as inactive references for the website/design work. They are not the running mobile UI. `Legacy/NativePages` is the earlier native prototype and is also inactive. Edit `Native*Page` files for the current app.

## Validation

From the repository root, compile Android code without building an APK:

```powershell
dotnet build Mobile/Mobile.csproj -t:Compile -f net10.0-android -p:TargetFrameworks=net10.0-android --no-restore
dotnet run --project Mobile.Tests/Mobile.Tests.csproj --no-restore
```

See the device checklist in [native-pages.md](docs/native-pages.md). Hardware Back, camera and visual review still need a phone run.

Cash is a live, separate feature: see [cash pages, permissions and offline PINs](docs/cash.md).
