# Cash stashes

Cash is separate from food/product inventory. Open **Home → Cash** or **Add resources → Cash**.

## Pages and code

- `Mobile/Features/Cash/NativeCashPage.xaml` + code-behind: totals and permitted stash list.
- `NativeAddCashPage.xaml` + code-behind: currency, amount, prompted location hint and optional confirmed PIN.
- `NativeAdjustCashPage.cs`: add/remove physical cash with confirmation.
- `NativeCashHintPage.cs`: explicitly reveal/unlock a hint, then hide it.
- `NativeCashAccessPage.cs`: the household owner grants/revokes location access for real household members.
- `Mobile/Components/Native/CashPinEntry.cs`: reusable masked PIN entry; Android autofill is disabled.
- `Mobile/Services/Cash/CashClient.cs`: authenticated requests, encrypted offline-envelope cache, attempt limits and lifecycle locking.
- `ApiModels/Cash.cs` and `CashHintProtection.cs`: shared DTOs and offline encrypted-hint format.
- `API/Cash`: Mongo storage, PIN hashing, permission enforcement and endpoints.

## Access rules

Every household member can see totals, separately by currency. New members default to totals only, including Full Control members. They do not receive stash IDs, balances per stash, hints, or encrypted offline hint envelopes. The primary household owner controls grants; a grant is independent of normal roles. Full Control plus a grant allows cash creation and balance changes. Read Only members with a grant can reveal hints but cannot change money balances.

Knowing the PIN does not grant location permission. The owner also enters the PIN for a protected hint. Cash access does not alter ordinary inventory location visibility. Cash never enters general stock sync or stock MCP output. Whole-database `/api/backup` is administrator-only to keep it from bypassing these boundaries.

## PIN and hint storage

A PIN is optional, 6–12 digits, confirmed on creation. Mongo stores an independently salted ASP.NET Identity PIN hash (600,000 iterations). A protected hint is stored only as an AES-256-GCM envelope, with a random salt/nonce, PBKDF2-SHA256 derivation (600,000 iterations), and authentication bound to its stash ID. There is no server-key-decryptable copy of a PIN-protected hint. Unprotected hints use server data protection at rest.

The app never stores the PIN or its hash. It has no PIN sharing, export, clipboard, QR, retrieval or recovery feature. People must tell one another the PIN in person. The PIN is submitted to the API when creating or verifying a protected stash, as an authentication input, and is never returned in a response or included in ordinary sync. Deploy with HTTPS for transport confidentiality; the existing HTTP development configuration is unchanged.

Both online and offline attempts are limited: five incorrect attempts lock the stash for five minutes. Offline attempt state survives app relaunch. Revealed text and PIN inputs clear when leaving the page or backgrounding the app; a lock version also prevents an in-flight request revealing text after backgrounding.

## Offline behavior

Once an authorised device syncs cash, it caches the encrypted protected-hint envelopes, totals and last-synced grant. The PIN unlocks a cached protected hint locally when the API is unavailable. No plaintext hint or PIN is written to the cash cache. Different saved connections have separate caches. Cash participates in foreground/reconnect sync; opening Cash or Refresh cash also updates it.

Location revocations take effect on the next successful sync. A disconnected device cannot learn about a server revocation, and revocation cannot erase a hint already seen or an independently retained encrypted copy. Short numeric PINs also have finite strength against someone who obtains encrypted files; request throttling cannot prevent external offline guessing.

Cash balance changes currently require an API connection. This pass does not introduce an offline money-mutation queue. Hints created without PIN protection are not cached for offline reveal. App reset clears cash totals, encrypted envelopes and offline attempt records along with other local data. The server retains its records.

## API

All cash endpoints require a current authenticated account and household membership. Responses use `Cache-Control: no-store`.

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/cash` | Totals and permission-filtered stash summaries/envelopes |
| POST | `/api/cash/stashes` | Create a stash with a client request ID |
| POST | `/api/cash/stashes/{id}/adjust` | Idempotent signed amount change; atomic non-negative balance |
| POST | `/api/cash/stashes/{id}/location` | Reveal with location permission and PIN when protected |
| GET | `/api/cash/access` | Owner-only member access list |
| PUT | `/api/cash/access/{userId}` | Owner-only grant/revocation |

There is no endpoint to return, share or recover a PIN. Creating a PIN-protected stash and revealing it should use HTTPS outside the existing development LAN configuration.

## Validation

Focused cash API integration tests run against a disposable Mongo instance and isolated test database. They cover authentication, cross-account denial, totals-only defaults, no plaintext PIN/hint in Mongo, no secret in overview responses, offline decryption, explicit grant/revocation, self-grant rejection, idempotent creation/concurrent changes, overspending and PIN lockout. Mobile tests cover authenticated offline decryption, wrong PIN/stash rejection, cache contents, account isolation, persistent offline lockout and synced revocation. Android Compile target is used; no APK is built.

The broader API suite reaches the unrelated catalogue tests but requires `mongodump` on PATH to complete on a Windows host. `--cash-only` runs the focused setup/account/cash checks without that dependency. Phone layout and airplane-mode interaction still need a device review.
