# Earlier native screens

These screens are retained for reference and compatibility; the current app opens the Blazor hybrid host instead of MainPage or AppShell. New flow-diagram screens belong in `Features/`.

- `MainPage.cs`: former native home; renamed from MainPage.xaml.cs because there is no matching MainPage.xaml.
- `AddProductPage.cs`, `ProductStockPage.cs`, `StockPage.cs`: original native intake, product and stock screens.
- `AppShell.xaml` and its code-behind: former shell route to MainPage.

`Components/Native/InventoryPage.cs` remains a shared native base because the active sync-details screen still uses it. Active settings and sync pages are in `Features/Settings/`; the Android scanner remains in `Platforms/Android/`.

No legacy screen was deleted or changed to become a new onboarding screen.