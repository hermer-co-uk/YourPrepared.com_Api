# Mobile screen layout pass

> Historical first Blazor screen pass. The mobile UI has since migrated to [native MAUI pages](native-pages.md). The feature/preview boundaries below still apply; its Razor component table describes the retained reference files, not the active mobile entry.

Use **Home → Screen guide** (`/screens`) to explore the agreed flow. The guide is also available from the welcome header before joining. Use **Settings → Setup wizard** for the locations → vehicles → people → AI → downloads sequence.

## What works today

- Invitation scan/paste, server confirmation, acceptance and saved device sessions.
- First household creation, connection switching and existing offline stock sync.
- Barcode and AI food entry, product review, stock intake, nutrition capture and product images.
- Inventory, stock search and a dedicated batch consumption screen using the existing offline mutation queue.
- Server-hosted regional map downloads and verification.
- Native barcode-scanner preferences, sync details and confirmed local app reset through Settings.

## What this pass lays out

- Community registration/sign-in and social-provider choices.
- An ordered setup wizard; fixed/mobile locations, vehicles, people, optional days and household permissions.
- Person invitations, critical medication records, people map and location-sharing request.
- Location overview and stock-transfer review.
- Water, fuel, general/critical medicine, supplies, battery, generator and solar entry/review.
- Offline model and resource-pack download choices.
- Maps, medical/survival/wiki libraries and local AI chat.

These screens explicitly identify missing integrations. Preview forms save only to this phone, under a separate `screen-drafts/<connection-id>.json` file. The unconnected setup tour uses `design-preview.json`. Drafts do not contribute to live stock, preparedness totals, account permissions or memberships. Reset removes drafts with the other local app data. Passwords, API keys and chat messages are never written to these files.

People and places must be created in the preview to populate preview assignments. A person can select multiple locations and vehicles. Only Adult/Child is collected; no date of birth. Fixed/mobile/vehicle places remain distinct. The wizard does not replace the current genuine household-creation and download gate; it is a navigable preview until those CRUD APIs are connected.

App invitation generation and sharing are disabled until connected; real invitations still come from server administration. OpenAI endpoint controls are a layout preview; actual configuration remains in server administration. Map rendering, navigation, location requests/sharing, local model execution and reference content are not implemented here.

## Code organisation

Feature folders follow the stable W/O/D/H/P/L/A/C/R IDs from `navigation-flow.mmd`. Shared heading, feature-card, preview-notice and empty-state components live in `Components/Shared`. `EntryLayout` serves public/setup screens; `StashLayout` contains the household navigation. `PublicScreenAttribute` allows selected entry screens through the connection gate. `State/ScreenWorkspace.cs` owns local drafts; the shared records live in `ApiModels/ScreenDrafts.cs`.

The bottom navigation is Home, Locations, Add, People, Resources. Inventory and consumption are directly accessible from Home and location overview. Existing product URLs remain stable. Several screen IDs intentionally share a page or native camera modal rather than introducing empty intermediate pages.

## Verification

Android compilation (Compile target, no APK), the mobile console regression checks, preview round-trip/connection-isolation/reset checks, and unique-route checks pass. Phone rendering and camera interaction still require a device review.

## Registered routes

| Route | Component |
|---|---|
| `/` | `Features/Home/Overview.razor` |
| `/add` | `Features/AddResources/AddResource.razor` |
| `/add/{Kind}` | `Features/AddResources/ResourceEntry.razor` |
| `/add/food` | `Features/AddResources/AddResource.razor` |
| `/add/manual` | `Features/AddResources/ManualEntry.razor` |
| `/add/review` | `Features/AddResources/ResourceReview.razor` |
| `/add/review/{Id}` | `Features/AddResources/ResourceReview.razor` |
| `/connect-server` | `Features/Welcome/ConnectServer.razor` |
| `/connection` | `Features/Welcome/ConnectionProgress.razor` |
| `/consume` | `Features/Consumption/FindResource.razor` |
| `/consume/{ProductId}` | `Features/Consumption/ConsumeResource.razor` |
| `/consume/equipment` | `Features/Consumption/RemoveEquipment.razor` |
| `/downloads` | `Features/LocalResources/Downloads.razor` |
| `/downloads/ai` | `Features/LocalResources/LocalAiDownload.razor` |
| `/downloads/maps` | `Features/LocalResources/MapDownloads.razor` |
| `/downloads/packs` | `Features/LocalResources/ResourcePacks.razor` |
| `/households` | `Features/Households/Households.razor` |
| `/inventory` | `Features/Locations/Inventory.razor` |
| `/invitation/problem` | `Features/Welcome/InvitationProblem.razor` |
| `/locations` | `Features/Locations/Locations.razor` |
| `/locations/{Id}` | `Features/Locations/LocationOverview.razor` |
| `/locations/{Id}/edit` | `Features/Locations/LocationDetails.razor` |
| `/locations/move` | `Features/Locations/MoveStock.razor` |
| `/locations/move/{ProductId}` | `Features/Locations/MoveStock.razor` |
| `/locations/new` | `Features/Locations/LocationDetails.razor` |
| `/onboarding` | `Features/Onboarding/SetupWizard.razor` |
| `/onboarding/{Step}` | `Features/Onboarding/SetupWizard.razor` |
| `/people` | `Features/People/People.razor` |
| `/people/{Id}` | `Features/People/PersonDetails.razor` |
| `/people/{PersonId}/invite` | `Features/People/PersonInvitation.razor` |
| `/people/{PersonId}/medications` | `Features/People/PersonMedications.razor` |
| `/people/{PersonId}/remove` | `Features/People/RemovePerson.razor` |
| `/people/invite` | `Features/People/PersonInvitation.razor` |
| `/people/map` | `Features/People/PeopleMap.razor` |
| `/people/medications` | `Features/People/PersonMedications.razor` |
| `/people/new` | `Features/People/PersonDetails.razor` |
| `/people/remove` | `Features/People/RemovePerson.razor` |
| `/product/{Id}` | `Features/AddResources/ProductDetail.razor` |
| `/resources` | `Features/Resources/ResourceLibrary.razor` |
| `/resources/chat` | `Features/Resources/Chat.razor` |
| `/resources/maps` | `Features/Resources/Maps.razor` |
| `/resources/medical` | `Features/Resources/ReferenceLibrary.razor` |
| `/resources/survival` | `Features/Resources/ReferenceLibrary.razor` |
| `/resources/wiki` | `Features/Resources/ReferenceLibrary.razor` |
| `/screens` | `Features/ScreenGuide/ScreenGuide.razor` |
| `/settings` | `Features/Settings/Settings.razor` |
| `/settings/ai` | `Features/Onboarding/AiOptions.razor` |
| `/settings/ai/endpoint` | `Features/Onboarding/EndpointCredentials.razor` |
| `/sign-in` | `Features/Welcome/SignIn.razor` |
| `/sign-up` | `Features/Welcome/SignUp.razor` |
| `/vehicles` | `Features/Locations/Locations.razor` |
| `/vehicles/{Id}/edit` | `Features/Locations/LocationDetails.razor` |
| `/vehicles/new` | `Features/Locations/LocationDetails.razor` |
| `/welcome` | `Features/Welcome/Welcome.razor` |

