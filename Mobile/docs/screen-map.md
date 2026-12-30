# Mobile screen map

The current app uses separate native MAUI pages. See [native-pages.md](native-pages.md) for navigation, reusable controls and the file map. Previous Razor screen files remain inactive references.

Screen IDs refer to the agreed flow. The master Mermaid source is [navigation-flow.mmd](navigation-flow.mmd). The [mobile README](../README.md) explains the running app and file conventions. Existing application-plan.md and stitch-design-spec.md remain broader design references; this map reflects the latest onboarding and navigation discussion.

| Group | IDs and screens | Folder | Implementation today |
|---|---|---|---|
| Welcome | W01 Welcome; W02 Sign-up; W03 Sign-in; W04 Server connection; W05 QR scanner; W06 Invitation preview; W07 Invalid invitation; W08 Device registration/sync | Features/Welcome | Invite scan/paste, preview and acceptance implemented; Community sign-up/sign-in layouts present; authentication integration pending |
| Onboarding | O01 Household; O02 Locations; O03 Vehicles; O04 People; O05 AI choices; O06 Endpoint credentials/test | Features/Onboarding | Ordered setup wizard and AI screens; local previews |
| Local resources | D01 Download choices; D02 Local AI; D03 Offline maps; D04 Resource pack | Features/LocalResources | Joining/sync and regional PMTiles download implemented; local AI/resource-pack downloads planned |
| Home | H01 Overview; H02 Household switcher | Features/Home; Features/Households | Live overview and saved-connection switching |
| Settings | H03 Settings and supporting sync details | Features/Settings | Scanner preferences, joined-household selection, invitations, confirmed local reset and sync details |
| People | P01 People; P02 Person details; P03 Invite; P04 Critical medications; P05 Map; P06 Remove membership | Features/People | All layouts present; local drafts; invitation/sharing controls await integration |
| Locations | L01 Locations/vehicles; L02 Details; L03 Overview; L04 Inventory; L05 Stock item; L06 Move stock | Features/Locations | Live inventory and product detail; place/vehicle/overview/transfer previews added |
| Add resources | A01 Type; A02 Food entry; A03 Barcode scanner; A04 Label photos; A05 Manual entry; A06 Review; A07 Water; A08 Fuel; A09 Medicines; A10 Power; A11 Confirmation | Features/AddResources | AddResource.razor at `/add`; ProductDetail.razor at `/product/{Id}`; Android A03 in Platforms/Android/BarcodePage.cs; all non-food entry/review layouts added as local previews |
| Consumption | C01 Find resource; C02 Consume quantity; C03 Remove equipment | Features/Consumption | Dedicated stock search and batch consumption use live stock/offline queue; equipment preview removal added |
| Resources | R01 Library; R02 Maps; R03 Medical; R04 Survival; R05 Wiki; R06 AI chat | Features/Resources | Hub, library/search and conversation layouts; map/content/model integration pending |

## Screen layout pass

The flow now has navigable screen layouts. See [screen-pass.md](screen-pass.md) for the route inventory and live/preview boundaries. Open `/screens` in the app to explore every group. The screen-pass document distinguishes the live functionality from local previews and planned integrations.

## Flow rules carried forward

- New household: locations first, vehicles next, people afterwards, then AI options and optional resource downloads.
- People may belong to multiple households and use multiple locations/vehicles. Days at each location are optional; permissions belong to the relevant household.
- Primary Community account holders use email/password or social sign-in. Invited people can join with a nickname and a one-time invitation, without separate email/password credentials.
- QR codes and shared links carry the server address and invitation credential. Invitation redemption establishes a device session. Replacement invitations retain the person and permissions.
- A manually entered server address identifies the server; an authorised login or invitation establishes access.
- Invitations to a second household preserve existing memberships. A household switcher selects the active household.
- Local-resource setup is optional, happens before first Home on a new device, and can be revisited from settings. Model compatibility must be checked when implementing offline AI; maps/location sharing and resource packs are still placeholders.
- Offline sync downloads the household's products and stock, not the entire Open Food Facts database.
- Resource intake uses the selected location and returns Home after confirmation. Current routes and offline persistence remain unchanged by this reorganisation.
- Diagram nodes are screens and arrow labels are actions. Back buttons and loading/confirmation dialogs normally belong to the relevant screen specification.

## Stitch handoff

Use screen IDs in briefs, designs and future export folders, for example `P02-person-details`. Do not rename an ID because its design changes. Keep a screen's controls, validation, empty/loading/offline/error states and permissions together in its feature's specification. Existing Stitch exports remain under designs/stitch with their original names.
## Server boundary
The server administrator configures its URL, single/multi mode, catalogue and default AI in server administration. Household creation belongs to the app. On a private server, the administrator can issue the first Full Control invitation before a household exists. The API invitation contract and current mobile onboarding limitations are documented in ../../API/ADMINISTRATION.md.




