# Server administration and app onboarding

Server administration manages installation settings, the shared catalogue and default AI configuration. It does not create or edit households.

## First run

1. Create the server administrator and save recovery codes (unchanged).
2. Enter the server URL phones will use, including any port or base path.
3. Choose `single` (private/single-household installation) or `multi` (shared service).
4. Configure the catalogue and server-wide AI defaults as needed.

The settings remain editable at `/Admin/Server`, or administrator `GET`/`PUT /api/admin/server`. The existing server administrator remains separate from app identities. Existing household, stock, catalogue and personal settings are preserved. An older installation without a configured URL shows a setup prompt, rather than asking for household creation again.

Server setup is complete once administrator setup, URL and mode are configured. The public capabilities endpoint separately reports whether household setup is still required by the app.

## Single-household invitations

`/Admin` shows Invite at the top in single mode. `/Admin/Invite` collects name, optional nickname, Adult/Child classification, permissions and assignments to any existing households/vehicles. Households and vehicles are populated by the app; the form does not create them.

If no household exists, invite the first app user with Full Control. That person can create the household through the app-facing household API without receiving administrator access. Later invitations require a selected household; vehicles must belong to one of the selected households.

- `GET /api/admin/invitations/choices`: assignment choices.
- `POST /api/admin/invitations`: creates a person and a seven-day invitation.
- `POST /api/invitations/preview`: previews a valid invitation without consuming it.
- `POST /api/invitations/redeem`: exchanges a valid one-use token for an ordinary bearer/refresh session. No email or password is required.

Invitations use `yourprepared://join?server=<encoded server URL>&token=<token>`. QR codes are generated locally and contain this same link. Only a SHA-256 hash of the random 256-bit token is stored. Expired and already-used tokens cannot create another session. Do not log or publicly share an invitation link.

The Android app now recognises this link, offers invitation QR/paste entry, previews the destination/person, redeems the invitation and retains the device session. A first invited owner can name the household in the app before stock sync and the local-resource placeholder step. Detailed location/vehicle/person setup remains planned. See ../Mobile/docs/invitation-joining.md.

`people` stores profile and selected assignments; `invitations` stores token hashes/status; `vehicles` uses the shared HouseholdVehicle contract. These API additions do not implement the future mobile people/vehicle management screens.

## Multi-household mode

The dashboard shows only server configuration and shared-service options. The admin Invite page redirects back, and invitation creation is rejected by the API. Existing household records are kept. Choosing this mode is installation configuration; the full public registration and multi-household stock-isolation model remains future work.

## Server-wide AI

`/Admin/Llm` and `/api/admin/llm` manage the `server-default` configuration. Existing administrator AI credentials are copied and re-protected into that scope on first access. `/api/account/llm` continues to hold personal overrides. An absent personal configuration inherits the server default; an explicitly disabled personal configuration remains disabled.

Server keys remain encrypted and are never returned through the settings API. Ordinary app users cannot read or modify server settings. Resource-pack management remains planned; the existing catalogue importer is shared server configuration.

## Cash privacy
Cash uses separate household-level permissions with totals-only defaults for new members. The app owner grants cash-location access through the mobile cash page. Whole-database backup now requires ServerAdministrator access. See [cash storage and API contracts](../Mobile/docs/cash.md).
