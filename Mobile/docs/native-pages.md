# Native mobile page structure

This supersedes the Blazor-host architecture from the initial screen layout pass. The stable screen IDs and flow diagram are unchanged. Every destination now creates a native MAUI page; there is no browser history underneath the mobile navigation.

## Reusable components

- `ScreenFrame.xaml`: heading, subtitle, status, busy indicator and a scrollable body.
- `NativeScreen`: common action/error handling and active-connection checks. Controls are disabled while an operation runs; native Back remains available.
- `NativeControls`: labelled fields, pickers, text cards, check rows, quantity/date helpers and permission labels. Field controls can be safely reattached when data-driven screens refresh.
- `StockFiltersView` and `NativeStockListPage`: common search, category/location filters and inventory/consumption lists.
- `NativeScreens.xaml`: shared primary/secondary button styles.

Home, Add resource and Food entry have individual XAML/code-behind pairs. Other screens have their own native C# page files and use the same controls. Setup stages and resource categories reuse parameterised page classes. Camera capture remains in the Android-specific pages.

## Navigation and state

`App` obtains the singleton `NativeAppNavigator`, which creates the root `NavigationPage`. `NativeStartup` decides between welcome, incomplete connection setup and Home using the saved device session. `NativeRoutes` maps the familiar screen keys to destinations; they are navigation identifiers, not browser requests.

Opening a feature pushes a page. Android Back and the toolbar arrow pop it. Camera capture pushes a modal and Back cancels it. Successful intake/consumption pops to Home. Back at Home can leave the app normally.

Changing the active saved connection or clearing app data replaces the root. Old household pages cannot remain underneath the new household. Private screens require completed connection setup; the disconnected setup tour remains available as a local preview. QR/deep-link invitations are observed by the navigator, which closes capture modals and opens native confirmation. Invalid replacement links clear the old pending invitation.

Stock sync runs when the app activates, connectivity changes and every 30 seconds while foregrounded. Home and stock lists refresh from the existing session state. The timer stops in the background. Account tokens, local stash files, map archives, photos and preview storage keep their existing formats/locations.

## Feature boundaries

Live: invitation scan/paste/preview/acceptance, first-household creation, saved connection switching, stock sync, food identification, manual product creation, intake, consumption, nutrition-label scanning/review, product photos, stock history, regional map downloads and confirmed local reset.

Local previews: detailed household wizard, people/places/vehicles CRUD, medication records, non-food entry/review, transfer review and equipment removal. They remain visibly labelled and do not change real stock or permissions.

Layouts awaiting integration: community/password/social sign-in, app invitation generation/sharing, mobile endpoint editing, local model execution/download, resource packs, map rendering/location sharing/navigation and reference/chat content.

## Editing a screen

1. Find its ID in the in-app screen guide or `Navigation/NativeScreenCatalog.cs`.
2. Follow the destination in `NativeAppNavigator.CreatePage` to its feature page.
3. Edit the screen's XAML or C# layout. Reuse the shared frame/controls/styles.
4. Keep API, storage and calculation work in services/shared models rather than the layout.
5. Keep preview forms local until their real API operations are deliberately implemented.

The inactive Razor screens can be used as reference when building the Blazor website. Their HTML components cannot directly become native MAUI controls; share contracts and business rules instead.

## Validation and device review

Android Compile target and the desktop mobile regression suite cover source compilation, screen-guide route resolution, startup/connection gates, invitation handling, offline map verification, nutrition calculations and per-connection preview isolation/reset. No APK was built for this migration.

Still to verify on a phone:

- Home → Add → Food → camera; Back cancels capture, then returns through Food/Add/Home.
- Product → stock details; Back returns to the same product. Successful intake goes Home and adds quantity for an existing product.
- Inventory → product → nutrition camera → review/save; per-serving values survive returning to inventory.
- Consume → batch → cancel confirmation, then confirm; only the chosen batch/location changes.
- Setup and management forms scroll without overlapping controls; keyboard and Android font scaling remain usable.
- Open an invitation link while another screen/camera is open; verify the intended server/person before acceptance.
- Switch household; Back cannot reveal the previous connection's pages.
- Start offline with a saved connection; view stock, queue consumption and reconnect to sync.
- Reopen/download maps; cancel a download with Back, then return and retry.
- Confirm app reset; reach Welcome with local files/sign-ins cleared and server data unchanged.
