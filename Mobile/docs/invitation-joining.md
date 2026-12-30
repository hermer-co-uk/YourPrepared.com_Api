# Mobile invitation joining and local reset

## Test the flow

1. Restart the API with the invitation preview endpoint available.
2. In server administration, configure the URL that the phone can reach (not localhost or Docker's internal service name), select single-household mode and generate an invitation.
3. Run the Android app. On Welcome, scan the invitation QR code, paste the generated link, or open a shared `yourprepared://join` link. Android handles both cold and warm launches.
4. Review the server, invited person's name, permissions and household names, then accept. The preview does not consume the invitation.
5. If this is the first Full Control person and no household exists, enter a household name. Detailed locations/vehicles/people wizard screens remain future work.
6. The app downloads household stock and saved products, shows the local-resources step, then opens Home. The next wizard step downloads server-hosted regional PMTiles maps; local AI and resource-pack downloads remain placeholders. See devon-offline-maps.md.

The app now uses the invitation's server URL instead of the fixed development address. It stores returned access/refresh sessions using MAUI SecureStorage and refreshes expired access tokens. Requests carry a bearer token specific to that connection. Stock caches and local product photos are separated by saved connection. Existing sessions can reopen using cached stock without requiring an online sign-in.

Settings retains scanner selection and now provides saved-household selection, joining another invitation, and Reset this app. Accepting a second invitation keeps earlier sessions; select them under Connected households.

## Reset

Reset requires explicit confirmation. It clears saved device sessions, preferences, stock snapshots, pending offline operations, local product photos and the local-resources directory, then returns to Welcome. It waits for active stock-cache work and retires old clients so they cannot rewrite cleared snapshots. It never calls `/api/reset` or deletes server-side data. Unsynced local changes are lost. Joining after reset requires an unused invitation.

## Implementation

- `Features/Welcome/Welcome.razor`: scan/paste, preview, accept and invitation errors.
- `Features/LocalResources/JoinSetup.razor`: membership check, initial household creation, stock sync and download placeholders.
- `Features/Settings/SettingsPage.cs`: native settings, saved connections and reset confirmation.
- `Services/Accounts/InvitationLink.cs`: shared parser for QR text and Android deep links.
- `Services/Accounts/AppConnection.cs`: device-session state and authenticated HTTP clients.
- `Services/Accounts/SecureDeviceSessionStorage.cs`: platform secure storage adapter.
- `Services/Device/MobileAppResetService.cs`: local reset orchestration.
- `Platforms/Android/MainActivity.cs`: invitation URI intent filter and lifecycle handling.
- `Platforms/Android/BarcodePage.cs`: invitation mode shares the current scanner provider without food-barcode filtering or AI fallback.

Android permits HTTP endpoints for private self-hosting. The invite confirmation explicitly identifies an HTTP connection; prefer HTTPS for remote servers. Invitation and authenticated HTTP clients do not automatically follow redirects.

Desktop tests run without the Android workload:

```powershell
dotnet run --project Mobile.Tests/Mobile.Tests.csproj
```

Compile Android without building an APK:

```powershell
dotnet build Mobile/Mobile.csproj -t:Compile -f net10.0-android -p:TargetFrameworks=net10.0-android --no-restore
```

Camera and Android cold/warm launch behaviour still require device verification. This work does not implement Community email/social sign-up, the full household/location wizard, offline model downloads or map downloads.
