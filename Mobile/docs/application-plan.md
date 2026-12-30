# Prepper Application Plan

Prepper helps a household or group record resources, find them, consume them and understand how long their supplies may last. Every member can keep a working copy on their phone during a prolonged outage. The application is intended to be free to distribute, with an open source API and a Docker deployment for people who want to host their own server.

The agreed client direction is .NET MAUI Blazor Hybrid. This plan covers the complete intended V1 through staged delivery. It is dated 24 November 2026. Features described here are implementation requirements and planned work, and should not be read as a list of completed prototype features.

## Product decisions

| Area | Agreed direction |
| --- | --- |
| Client | Android first, using MAUI Blazor Hybrid for application screens and native integrations for device features |
| Server | ASP.NET Core API with MongoDB, suitable for a public service and self-hosted Docker deployment |
| Shared models | API contracts and shared data models live in PrepperApiModels |
| Group | People share a stash across multiple zones |
| Zones | Houses, vehicles and other stash locations are zones. A zone can be Mobile |
| Default zone | GPS suggests the zone where the person currently is. Selection can be overridden |
| People | Each person has a home zone. Dependants can have profiles without accounts |
| Permissions | Full Control, Read Only and Stash Consumer. Consumers can add and remove stock in assigned zones |
| Food | Scan a barcode on the device, read a barcode photo with AI or read product labels with AI |
| Quantities | V1 records stock in and stock out. Users can define packages or fixed portions |
| Transfers | Change the zone of an inventory item and choose All or a specified quantity |
| Water | Drinking and Non-drinking are separate types |
| Medicine | Prescription stock and coverage based on a person's recorded daily requirement |
| Fuel | Fuel type, quantity, intended use, optional linked equipment or vehicle, and physical stash zone |
| Vehicle fuel | The fuel being tracked is outside the vehicle's tank |
| Offline | Local inventory, calculations and recording of changes work during an extended outage |
| Maps | Downloadable areas and navigation, plus optional sharing of last known member locations |
| First launch | Create new account on public server, scan a QR invite or paste an invite link |
| Setup | A reusable wizard establishes person details, zones, vehicle access and an offline map area |
| Successful stock intake | Return to the main overview after saving |
| Scanner preference | Google ML Kit by default, with ZXing available in Settings |

## Proposed defaults requiring review

The following choices make the design and development requirements concrete. They are proposed defaults because the conversation has not established them fully.

| Decision | Proposed default |
| --- | --- |
| Required food photos | Two photos for an unknown food product, one showing its barcode and one showing its nutrition label |
| Food with no barcode or nutrition panel | Keep two capture slots and provide a recorded exception for an absent label. Use a product photo in the relevant slot and manual details |
| Non-food photos | Use identification or product-label photos appropriate to the item. A nutrition photo is required for food |
| Person details | Name or nickname and home zone are required. Age, sex, height, nutrition targets and prescriptions can be completed later |
| Food coverage | Use editable daily calorie targets per person. Any automatically suggested targets need a separately selected and validated calculation method |
| Drinking water target | Start with the user's proposed planning value of 2 L per person per day, editable per group or person |
| Map area | Preview a 20-mile radius centred on the selected location, with adjustable centre and size |
| Navigation modes | Driving and walking, subject to selecting an offline routing engine that supports both |
| Self-hosted account creation | An advanced server-address option within account creation, while the public server remains the default |
| Consumer transfers | A consumer must have stock-write permission for both the source and destination zones |
| Person selection for zone coverage | Use assigned home zones initially, with an editable list of people included in the calculation |
| Location sharing | Off until the individual opts in. Offer a configurable interval and make the last update visible |
| Mobile zone position | Record a confirmed position or an explicitly linked location source. A nearby phone alone does not relocate a vehicle |
| Navigation structure | Five main destinations named Overview, Inventory, Add, Map and Group |

These defaults should be reviewed with the first Stitch navigation prototype. A screen displaying an estimate must show missing inputs when the user has deferred profile or resource details.

## V1 and V2 boundaries

The complete V1 includes onboarding, groups, permissions, fixed and mobile zones, food, water, supplies, prescription medicine, fuel, emergency power, preparedness calculations, reminders, offline stock, synchronisation, maps and offline navigation. Development is phased, with usable internal milestones before the complete V1 release.

V2 includes explicit opened-package tracking, measured partial food contents and automatic conversion of an unopened package into its remaining contents. In V1 a user can record a 1 kg pasta bag as five 200 g portions and consume those portions individually. V1 can record measured quantities for water and fuel, such as 2.5 L of water or 300 g of stove gas.

## Navigation and shared screen behaviour

The main navigation provides the following destinations.

| Destination | Contents |
| --- | --- |
| Overview | Resource coverage, current group and zone scope, important expiry and rotation notices, and sync status |
| Inventory | Search, categories, zone filters, products, batches and stock actions |
| Add | Food identification and entry points for other resource types |
| Map | Current position, zones, opted-in member locations, offline areas and navigation |
| Group | People, memberships, role assignments, zones, mobile zones and vehicle access |

Settings is available from the overview and group screens. It contains scanner choice, setup wizard, units, planning targets, reminders, location sharing, offline downloads, server information and sync details.

The selected group is always identifiable. Read screens can show All zones or a specific zone. Every write screen requires one explicit source or destination zone. An action launched from an All zones view resolves that zone before saving.

GPS supplies a suggestion when a flow begins. The chosen zone remains stable while the user completes the form. If GPS is unavailable, inaccurate or matches overlapping zones, show the last selected zone and a clear way to choose another. Access rules determine which zones a person can change.

The primary journeys follow these routes.

| Journey | Screen sequence |
| --- | --- |
| Owner setup | Welcome → Create account → Create group → Profile → Zones → Vehicles → Planning details → Offline area → Overview |
| Joining | Welcome → QR or link → Invite preview → Authenticate → Setup → Initial download → Overview |
| Known food | Add → Food identification → Scan or AI barcode → Product result → Stock intake → Overview |
| Unknown food | Add → Food identification → Barcode and nutrition photos → Product result and review → Stock intake → Overview |
| Consumption | Inventory or scan → Product → Zone and batch → Quantity to consume → Updated inventory |
| Transfer | Inventory → Product and batch → Destination zone → All or quantity → Updated zone breakdown |
| Offline routing | Map → Downloaded area → Destination → Driving or walking → Route → Active navigation |

## Accounts and server connection

### First launch

1. Present Create new account on public server, Scan QR invite and Paste invite link.
2. Account creation collects the required authentication details and offers the proposed advanced server selection.
3. A new account can create its first group. An invite opens a preview naming the server, group, inviter and offered role before joining.
4. After authentication, run the setup wizard and the first personal-stash download.
5. Show whether offline stock and offline maps are ready before completing setup.

Existing users sign in through a secondary link. Creating an account or accepting a fresh invite requires access to its server. A previously enrolled phone can open its saved group data during an outage.

An invite binds a server, group, role and allowed zones. Role selection is controlled by an authorised member. Profile setup does not grant membership permissions. Links and QR codes should use revocable, expiring invitation tokens, and successful acceptance should invalidate single-use tokens.

### Public and self-hosted operation

Use the same versioned API and database schema for both deployment options. The client records server identity as well as its URL, so pending changes stay attached to their original server and group.

Self-hosting must cover first-owner creation, database setup, persistent volumes, TLS through a reverse proxy, backup and restore, version upgrades and optional OpenAI configuration. Publish the API image and the source with explicit licences. Public hosting will need account recovery, quotas and operational monitoring. AI calls remain a server capability controlled by the operator.

### Acceptance

- An invite cannot grant more access than its creator is allowed to grant.
- Two accounts joining the same group see the same authorised stock after sync.
- A server or group switch cannot send pending changes to a different stash.
- A previously enrolled phone opens its saved data when its server is unavailable.

## Setup wizard and people

### Setup steps

1. Establish the person's name or nickname and whether the profile represents the signed-in user or a dependant.
2. Collect Adult/Child classification, with optional sex and height. Do not collect date of birth or exact age. Explain which preparedness estimates use the information.
3. Choose or establish a home zone and review the GPS suggestion for the current zone.
4. Add or select vehicles the person can access. Vehicles create Mobile zones.
5. Add optional prescription requirements and confirm food and drinking-water planning targets.
6. Preview the proposed offline map area and show estimated download size.
7. Download the initial stash and requested offline map package. Show separate completion states.

The wizard can be resumed after interruption and rerun later from Settings. Rerunning it edits existing records and offers additions without duplicating the person's profile, home or vehicle.

### People and membership

A person profile and a login account are separate records. Children or other dependants can have profiles without signing in. An existing profile can later be linked to an invited account.

Store a person's home zone, vehicle access, planning targets and prescription requirements. The overview lets the user choose which people are included for a group or zone calculation. Home-zone membership supplies a default for that list. GPS determines the suggested stock action zone independently.

Profile editing during an outage is available to members with the relevant permission. Conflicting edits to health requirements or roles require review when reconnecting. Changes to server-enforced membership access become authoritative after the server accepts them.

## Groups and permissions

| Capability | Full Control | Read Only | Stash Consumer |
| --- | --- | --- | --- |
| View shared inventory and overview | Yes | Yes | Yes |
| Add and consume stock | All group zones | No | Assigned zones |
| Transfer stock | All group zones | No | Proposed permission for both involved zones |
| Edit owned zone details | All group zones | No | Assigned zones, excluding access grants |
| Add resource definitions used by authorised stock | Yes | No | Yes |
| Edit planning targets and equipment configuration | Yes | No | Assigned zones under the proposed default |
| Invite members and grant roles | Yes | No | No |
| Manage other people's prescription requirements | Yes | No | Requires an explicit care permission in the proposed design |
| Change own scanner and location-sharing preferences | Yes | Yes | Yes |

Membership includes zone assignments. A consumer can be responsible for several zones. Group-wide product definitions should preserve a history of edits because another zone may also use the product.

Cache the last accepted permissions for offline operation. Record the permission version with an offline change. On reconnect the server evaluates access again. A change that cannot be accepted stays available for review with its author and reason. A public service must enforce group isolation in every stock, photo, map-location and sync endpoint.

## Zones and mobile zones

### Zone fields

Store the zone name, fixed or mobile status, optional parent zone, map position, GPS detection radius, responsible members and notes. A vehicle zone additionally references its vehicle record. A parent relationship is for navigation and grouping, and each stock balance belongs directly to one zone.

The optional parent relationship allows a pantry or evacuation bag to be represented as a more specific zone when useful. The initial design can start with houses and vehicles and expose this structure progressively.

### Zone selection

At first launch or from setup, GPS can suggest establishing the present location as a stash zone. The user confirms its name and detection radius. A fixed home zone has a geofence. A mobile zone can have a last confirmed position and an optional parent or parked-at zone.

When several zones overlap, show a selection sheet with nearby and recently used zones. Choosing a house for an action must not silently select a nearby car. Mobile-zone stock stays attached to that mobile zone when it moves.

### Inventory transfers

From an item or batch, choose Move to another zone, select the destination and choose All or a quantity. Show the source, destination, unit, affected batch and best-before or expiry dates before committing.

When the item includes several expiry batches, a transfer allocates quantities against explicit batches and shows the breakdown. All uses the quantities visible at confirmation. An offline All request carries that exact quantity, so it cannot move later purchases that the phone had never seen.

A transfer records one operation with both its outgoing and incoming effects. The group total is conserved. An interrupted sync cannot apply only one side. Moving a mobile zone changes its position or parent while retaining its stock identities.

### Acceptance

- Beans at Ben's house and beans at Donna's house retain independent balances offline.
- Moving four tins reduces the source by four and increases the destination by four exactly once.
- Group totals count a mobile zone once, including when it is displayed under a house.
- A user can correct the GPS suggestion before adding, consuming or transferring stock.

## Products and quantities

A product describes an item. A stock batch describes what the group owns, where it is and which expiry or rotation dates apply. Stock movements explain additions, consumption, transfers, losses and corrections.

Use stable product IDs independent of barcode text. A product can have several barcode aliases and can exist without a barcode. Preserve leading zeros. Distinguish personal product definitions from their external catalogue source and original source identifier.

Store a numeric quantity and a recognised unit. Define conversions within a dimension, including grams and kilograms, millilitres and litres, and the chosen pound or ounce units. Make imperial or US fluid measures explicit where ambiguous. Counted packages use each, with optional content-per-unit information such as 200 g per portion.

Mass and volume conversion requires a recorded product-specific conversion. Package labels such as 500 g are retained for display alongside structured numeric fields used in calculations. Food energy calculations require a matching nutrition basis and package or portion content amount.

## Food intake

### Identification screen

Present exactly three actions named Scan Bar Code, Read Bar Code with AI and Read Product Label with AI. Open a dedicated product page when identification finishes.

The native scanner uses the saved engine preference. Both engines provide a shaded border with a clear central guide. The scanner also offers Read Bar Code with AI using one camera frame. Decoded GS1 data is normalised to its product identifier while retaining source details for diagnosis.

### Known food

Look up the saved personal catalogue first, then Open Food Facts through the API when needed. Show the product name, front image, brand, category, nutrition, package or portion size and barcode. Default the stock zone from the current GPS suggestion. The user enters the quantity received, optional best-before date and optional rotation reminder.

Save the batch and movement locally, provide a visible saved or waiting-for-sync result, and return to Overview. Adding an existing item increases its total quantity. Batches with different dates retain their identity.

### Unknown food and AI

Capture a barcode photo and a nutrition-label photo before the unknown food is considered ready for complete identification. Keep both captures through interruptions. Use the proposed absent-label exception where a physical label does not exist.

Online, send photos to the API for structured extraction. Return the proposed name, brand, category, barcode, package content amount and nutrition values with a clear indication of unavailable fields. The user reviews product details before recording stock. AI barcode reading proceeds directly to lookup. A failed barcode lookup alone does not create stock.

Offline, save the two photos and allow manual product and quantity entry immediately. Mark the product as waiting for identification or incomplete nutrition, then offer the AI result for review after reconnecting. The result must not silently rewrite previously recorded portion quantities or nutrition.

Open Food Facts image URLs are generated from its stored image metadata. Save a suitable local thumbnail for products in the personal inventory so the product page can display it offline. A missing image gets a simple placeholder.

### Acceptance

- Five recorded 200 g portions of pasta contribute five stock units and 1 kg of content.
- A second purchase of the same barcode adds its quantity to the existing product total.
- Missing nutrition creates an identifiable incomplete product and does not imply zero calories.
- Food photos and manually entered stock survive a restart during an outage.
- Successful intake returns to Overview for known, manual and AI-assisted food.

## Food consumption

Identify the product with the same on-device or AI barcode options, or use inventory search and category browsing. Select the current zone and the batch to consume. Suggest the earliest expiry date, with the source batch clearly visible.

Enter how many stock units are being consumed. A fixed portion is one stock unit. Record the decrease as a movement and show the resulting balance. Let the user record loss, spoilage or an inventory correction with a reason when applicable.

Consumption is available offline using saved products and quantities. A previously unknown product cannot be consumed from recorded stock until it has been associated with a stocked item. If offline records expose a discrepancy, preserve the actual consumption record for reconciliation.

### Acceptance

- Consuming one tin in Ben's house changes only that zone's balance.
- A retry of the same consumption request changes stock once.
- The stock picker exposes separate expiry batches.
- The interface makes the amount to remove and the amount remaining distinct.

## Food inventory

Provide search, category drill-down and a group or zone scope. Each row shows the product name, thumbnail, total units, package or portion size and the nearest expiry where recorded. Show nutrition coverage completeness when it affects the overview.

The product detail page shows totals by zone, stock batches and their dates, nutrition, a movement history and Add, Consume and Move actions. Search should work against saved personal products offline and should cover names, brands and known barcode aliases.

Sorting options include name, nearest expiry and low stock where a threshold has been set. Category browsing must have an Uncategorised destination so incomplete products remain findable.

## Water

Maintain Drinking and Non-drinking stock independently. Non-drinking water includes water set aside for washing and toilet flushing.

Water entries can represent a named container or a group of identical containers. Record zone, water type, current quantity, unit, optional capacity, last filled or checked date, and an optional rotation reminder. Capacity and current contents are separate values.

Adding water records a refill or new stock. Using water records a measured quantity. A container can move to another zone. Changing water type is an explicit reclassification with a movement-history entry.

The overview calculates drinking-water days from the selected people and their configured daily targets. A separate optional non-drinking-water target enables an additional coverage estimate. Show measured quantities when targets are missing.

### Acceptance

- Non-drinking water never contributes to drinking-water coverage.
- A 100 L container holding 40 L contributes 40 L to stock.
- Refills, use and transfers work offline.

## Supplies and physical items

Manual creation collects name, main category, quantity, known unit and zone. The user can choose a category or add one if permitted. Barcode and product photos are optional identifiers for non-food supplies. Record optional expiry date, rotation reminder and low-stock target.

Inventory supports category browsing, search, batch details and quantity reduction. Items can be counted or measured. Durable equipment supports maintenance and loss records, and consumable supplies support routine quantity reductions.

Category creation must work offline. Temporary local IDs are stable until the server assigns or accepts the canonical category. Concurrent identical category names are presented as a merge candidate without losing the items associated with either category.

### Acceptance

- A new category and its first item can be created during an outage.
- Equipment and consumables remain findable by category and zone.
- Expiry and rotation dates are independent and optional.

## Prescription medicine

Medicine stock records product name, strength, formulation, package quantity, unit, expiry, zone and optional barcode. A prescription requirement links a person to the product or a deliberately selected compatible formulation, with their recorded daily amount and its unit.

Coverage is arithmetic over the user's recorded requirement. For example, twenty 50 mg tablets and a recorded requirement of 50 mg per day produce twenty days. The model must distinguish tablets, milligrams, millilitres and medicine-specific units. Different strengths and formulations need an explicit relationship before their stock is combined.

For variable-use prescriptions such as insulin, allow an entered expected daily use or a user-entered range. When the daily amount is unknown, show the remaining quantity and Coverage unavailable. Keep the recorded value and unit visible with the estimate. Dose timing and administration reminders are outside this prescription-coverage workflow.

Allow marking a prescription as critical. The overview identifies the person and the shortest critical-medicine coverage in the selected scope. Shared medicine stock can be reserved for people, with those reservations visible so the same supply is not independently promised to several people.

### Acceptance

- The twenty-tablet example gives twenty days with matching units.
- Missing daily usage yields an unavailable estimate.
- Critical medicine can be examined by person and zone offline.
- Expired stock is visible in inventory and excluded from usable coverage by default, with the rule shown in calculation details.

## Fuel

Use the entry sequence Fuel type, Quantity, Intended use, Linked equipment or vehicle when relevant, and Stash zone. Initial types include Petrol, Diesel, LPG and Stove gas, with compatible units for the selected type.

Examples include 10 L of petrol stored at Ben's house for Generator A, 10 L of petrol stored at Ben's house for a fuel-powered family car, and 300 g of stove gas stored at Ben's house for cooking. The vehicle selection shows its supported fuel type. Ben's Tesla is an example of a separate electric-vehicle mobile zone.

The intended use can be Generator, Vehicle, Cooking or Other. Choosing Generator opens an existing-equipment picker or an Add generator flow. Choosing Vehicle opens a vehicle picker or an Add vehicle flow and establishes a Mobile zone for the vehicle.

Record physical location separately from intended use. Ten litres in a house remain in that house even when reserved for a vehicle. V1 tracks this external fuel stock. Generator estimates use fuel allocated to the chosen generator, and the same litres can have one current allocation.

Consumption, reallocation and transfers are movements. Reallocation changes the intended use while a transfer changes the physical zone. If generator use is recorded through runtime, calculate the fuel quantity at the selected consumption rate, show it for confirmation and create one fuel-use movement.

### Acceptance

- Fuel remains visible in its physical zone after assignment to a vehicle.
- A generator can use its allocated compatible fuel in runtime estimates.
- Reassigning 5 L changes the allocations while conserving group fuel quantity.
- Mass-based stove gas is not converted to litres without an explicit supported conversion.

## Emergency power and vehicles

### Batteries

Record name, zone, usable capacity in kWh, optional current charge percentage or measured usable energy, maximum output in kW, and the time of the latest manual reading. A full-capacity value and the energy currently available are separately labelled.

### Generators

Record name, zone, supported fuel type, rated and planned operating power in kW, fuel consumption in L/h at the stated operating load, and linked external fuel allocations. Allow additional consumption profiles later without blocking a single-profile V1.

Runtime in hours equals allocated usable fuel in litres divided by consumption in litres per hour. Estimated electrical energy in kWh equals runtime multiplied by the planned operating power in kW. When inputs are missing, show those missing fields instead of a fabricated result.

### Solar and other sources

Record solar peak capacity, zone and any manually configured expected daily generation used for planning. Separate this expected generation from stored battery energy. Other equipment can have explicit input and output fields suitable for its type.

### Essential demand

Provide an editable essential-load profile, with daily energy demand or named loads, power and operating hours. Power duration needs both available energy and demand. Keep battery energy, generator potential energy and solar expected generation distinguishable on the overview.

### Vehicles

Vehicles have a name, mobile zone, type and people with access. Fuel allocations refer to compatible vehicles. A vehicle battery contributes to emergency power only when the user records a usable export capability and allocates that energy for the household plan.

### Acceptance

- kW and kWh are used consistently throughout forms and calculations.
- A generator's fuel-derived estimate shows its load and fuel-rate assumptions.
- Stored battery energy is not counted a second time as solar generation.
- Missing essential-load demand prevents a power-days estimate while preserving the recorded resource quantities.

## Preparedness overview

Show the current group and a scope selector for All zones or one zone. Give a concise resource summary with drill-down to calculation details and the inventory involved.

| Resource | Primary summary | Calculation inputs |
| --- | --- | --- |
| Food | Total known kcal and estimated days | Usable portions or package contents, nutrition and selected people's daily targets |
| Drinking water | Litres and estimated days | Current contents and selected people's daily targets |
| Non-drinking water | Litres, with days where configured | Current contents and an optional daily target |
| Power | Available battery kWh and generator potential kWh | Current charge, allocated fuel, generator profile and essential demand |
| Critical medicine | Person, prescription and estimated days | Reserved usable stock and recorded daily requirement |

For group food coverage, divide known usable calories by the sum of the selected people's daily calorie targets. When products lack nutrition, display the known figure with an incomplete-data indicator and a link to affected products. Equivalent rules apply to missing package contents or planning targets.

Zone coverage includes resources directly in the selected zone. Offer an explicit Include linked mobile zones option when a house contains parked vehicles or bags. The group overview counts every zone once.

Display Last synced and Pending changes when relevant. Offline calculations use the saved stock plus the phone's own queued movements. Coverage is labelled as an estimate based on recorded data and targets. Expired or disputed stock is handled according to the visible inclusion policy.

## Maps and optional location sharing

### Offline map areas

During setup, show a map around the current position with the proposed 20-mile radius. Let the user change its centre, area and name. Show the download size, coverage and available navigation modes before downloading.

Download the basemap, styles, fonts, icons, search data and routing data needed for the promised offline experience. Store a package manifest with its geographic boundary, version, file checks and download state. Support interruption, resume, update and removal.

Choose a map-data source and routing engine during the first technical milestone. Offline map viewing and offline route calculation are separate requirements and both must pass an airplane-mode test. Download permissions and attribution depend on the chosen source. The public OpenStreetMap standard tile service prohibits bulk offline prefetching, so offline packages need an appropriate provider or hosted dataset. [OpenStreetMap tile usage policy](https://operations.osmfoundation.org/policies/tiles/)

### Map and navigation behaviour

Show fixed zones, the last confirmed positions of mobile zones, the device's position when available, and opted-in members' last reported locations. A member pin includes the last update time and whether the phone is showing saved data.

Users can select a zone, saved place or map point as a destination. Driving or walking routes can be calculated within downloaded routing coverage. Explain when a destination lies outside the available package and offer another downloaded area or an online route when connected.

### Location sharing

Individual users choose whether to share, who in the group can see their position and their preferred update interval. Local GPS zone suggestion and publishing a location are independent settings. Show the time of the last successful transmission.

Android background-location access and battery restrictions must be handled explicitly. The displayed update interval is a requested cadence. Stale locations retain their timestamp when the OS or connectivity prevents updates. During an outage each phone can show its own GPS position and other members' last downloaded positions.

### Acceptance

- A downloaded area renders and calculates an in-area route in airplane mode.
- Member markers show a meaningful age for their position.
- Declining location-sharing permission leaves inventory and manual zone selection usable.
- A failed map download does not mark the area as ready for offline navigation.

## Reminders and notices

Support optional expiry notices, rotation reminders, low-stock thresholds and prescription-coverage thresholds. Let the user select which notices they want and their lead time. Device notifications are scheduled from local records and refreshed after synchronisation.

Home shows actionable notices with a route to the relevant stock or record. A dismissed notification does not consume stock or change an expiry date. Multiple phones can each receive their own enabled reminders for the shared stash.

## Offline storage and synchronisation

### Local database

Migrate the prototype JSON cache to SQLite, with tables for groups, memberships, people, zones, vehicles, product definitions, barcode aliases, stock batches, movements, prescription requirements, equipment, fuel allocations, planning settings, reminders, media and map manifests.

Each local action commits its visible effects and an outgoing operation in one SQLite transaction. Persist its operation ID, author, device ID, group ID, affected zones, recorded time and required permissions. A restart must preserve both the new balance and its pending upload.

The device stores its authorised personal data and the catalogue products used by that data. The full global Open Food Facts database remains on the server. Copy the photos and thumbnails needed offline into managed app storage, with explicit upload states.

### Server contract

Introduce group-scoped, versioned endpoints for bootstrap snapshots, ordered changes and operation submission. A bootstrap snapshot includes a cursor representing the database version it covers. Devices then request changes after that cursor, including deleted-record markers.

Use stable client-generated operation IDs and server receipts to make submissions safe to retry. Server transactions write stock effects, accepted operations and change-log entries together. Implement an ordered per-group cursor with transactional sequencing so a late commit cannot be skipped by another device's cursor.

Configure MongoDB as a replica set before introducing multi-document transactional updates. A single-node replica set can support the first self-hosted deployment. The current standalone development instance needs a planned migration with backup and validation.

### Sync sequence

1. Verify the server identity, account and group.
2. Fetch a bootstrap snapshot or ordered changes since the last committed cursor.
3. Apply those changes locally while retaining the device's pending movements.
4. Submit pending operations in dependency order, including new categories and products before their stock movements.
5. Save server receipts and download the changes made by other members.
6. Rebuild the local projected balances and show sync or review state.

Sync on launch, resume, reconnection and after mutations. Check periodically while the app is active. Show progress for an initial large download. Use incremental changes after bootstrap and let stock screens continue rendering their cached data while a network request is in flight.

### Conflict rules

| Situation | Resolution |
| --- | --- |
| Same request is delivered twice | Return its original receipt and apply its effects once |
| Different phones add stock | Accept both additions |
| Consumption in different zones | Apply independently to each source zone |
| Different phones consume the same stock | Preserve both physical-use records and flag a discrepancy if recorded consumption exceeds stock |
| Transfer arrives after an offline change | Apply both transfer effects atomically and flag any source discrepancy |
| Conflicting profile or equipment edits | Retain both versions for review of fields that affect calculations |
| Access changed while a phone was offline | Keep the local record and explain the server's decision for an authorised reconciliation |
| Record deleted by another device | Apply a tombstone and retain history and pending references for review |

A recorded stock shortfall is visible as a discrepancy. For example, five recorded tins and two offline records consuming four tins each expose a shortfall of three. The interface shows the history and a reconciliation action. It must not silently erase a person's record of physical consumption.

Coverage calculations exclude disputed quantities until resolved and identify the affected records. Reconciliation uses a logged correction or a logged reversal of an erroneous operation. Phone snapshots never overwrite server balances wholesale.

The current prototype's server rejects overdrawn consumption and the phone rolls it back. Replace that behaviour with the physical-movement and discrepancy model before treating the extended-outage workflow as complete.

### Offline acceptance

- Simulate fourteen days without API access, restart each phone and retain every recorded movement.
- Merge two phones' histories without duplicate stock or lost consumption.
- Drop responses after a server commit and confirm that retries are applied once.
- Preserve separate zone balances and conserve group quantity on transfers.
- Recover correctly from an interrupted initial snapshot, database migration or media upload.
- Surface stale permissions and stock discrepancies with an actionable review screen.

## Data model and repository structure

| Entity | Important relationships |
| --- | --- |
| Server identity | Accounts and server-scoped caches |
| Account | Group memberships and linked person profiles |
| Group | Members, zones, products and planning settings |
| Membership | Account, role, assigned zones and permission version |
| Person | Group, home zone, targets, vehicle access and prescriptions |
| Zone | Group, optional parent, fixed or mobile status and position |
| Vehicle | Mobile zone and people with access |
| Product | Group, category, structured content quantity, nutrition and source metadata |
| Barcode alias | Product and normalised code with preserved original text |
| Stock batch | Product, zone, unit, dates and traceable movement balance |
| Stock movement | Group, product, batch, source and destination zones, quantity and operation ID |
| Prescription requirement | Person, selected medicine, recorded usage and unit |
| Equipment | Zone, type, power specification, demand and fuel compatibility |
| Fuel allocation | Fuel stock and its current intended use |
| Sync operation | Device, author, dependencies, payload, receipt and error or review state |
| Media record | Product or operation, local file, upload state and remote reference |
| Offline map package | Bounds, versions, content manifest and download state |

Keep screens and visual components in the MAUI Blazor client, platform capabilities behind small C# services, API contracts in PrepperApiModels, and group data and sync enforcement in PrepperAPI. Separate the read-only Open Food Facts import from personal records in MongoDB.

Use semantic Razor components and CSS variables for the visual system. Suitable reusable components include ZoneSelector, ResourceCoverageCard, StockRow, StockBatchList, QuantityInput, UnitPicker, SyncIndicator, PhotoCaptureStep and OfflineAreaCard. Device camera pages can remain native while returning structured results to the same product workflow.

MAUI Blazor Hybrid packages its UI with the app and allows native device integration. Package fonts, icons and other essential UI assets locally to preserve that offline behaviour. [Microsoft hybrid app documentation](https://learn.microsoft.com/en-us/dotnet/maui/hybrid-apps/?view=net-maui-10.0)

## Delivery phases

| Phase | Deliverables | Completion evidence |
| --- | --- | --- |
| Design and technical validation | Stitch flows, core visual system, one Blazor inventory screen, scanner integration, offline map and routing spike | Representative inventory works on Android and the chosen map stack routes in airplane mode |
| Group and offline foundation | Accounts, invites, roles, people, zones, SQLite, operation log, snapshots and delta sync | Two enrolled phones complete the fourteen-day outage test against a shared group |
| Food and general inventory | Three-action food intake, two-photo workflow, product details, nutrition, supplies, search, consumption and transfers | Repeated purchases, quantities, expiry batches and zone moves pass online and offline acceptance |
| Water and prescription coverage | Water containers and measured use, person prescriptions, reservations, critical coverage and local reminders | Overview examples are reproducible from recorded inputs, including missing-data states |
| Fuel and emergency power | Fuel allocations, vehicles, batteries, generators, solar and essential-demand profiles | Fuel and energy calculations conserve quantities and show their assumptions |
| Maps and group location | Download manager, basemap, offline search and routes, location-sharing preferences and stale-location states | Complete offline navigation and permission-denied journeys work on physical phones |
| Public and self-hosted release | Docker packaging, source licence, upgrade migrations, backups, recovery, accessibility and deployment instructions | A clean self-hosted install can create a group, invite a second phone and restore a backup |

Each phase includes the appropriate migration of prototype data and a usable internal milestone. The complete agreed V1 requires the relevant completion evidence from every phase.

## Existing prototype migration

The current application has native MAUI pages, barcode scanning with selectable engines, AI photo endpoints, product lookup, stock batches and an initial local cache with queued operations. It uses a hard-coded development API address and a single personal database.

Migrate existing product IDs, barcode keys, lots and operation IDs through a compatibility mapping. Assign existing personal data to a first group and an explicit legacy zone selected by the owner. Imported quantities are retained with their existing units and dates. Keep previously accepted operation IDs so old retries cannot create duplicate stock.

Move the client UI to Blazor in screen-sized steps while reusing the working C# capabilities. Keep a single navigation contract for all product-identification methods. Replace hard-coded server selection with enrolment and invites. Evolve the JSON cache into SQLite and introduce the cursor-based server protocol before large-scale multi-phone use.

## Design and release review

Use the accompanying Stitch specification to review the following complete journeys.

- A new owner creates a group, establishes a home zone and downloads the first offline area.
- A member joins by QR code and sees their assigned zones and shared stock.
- A consumer scans known food and adds three units, then returns to Overview.
- An unknown food is entered offline with two photos and reviewed after reconnecting.
- Two people consume the same product in different zones during an outage.
- A member moves all or some of an expiry batch between zones.
- A car zone moves between houses while retaining its inventory.
- A user sees drinking-water days, generator assumptions and critical prescription coverage for one zone.
- A person navigates within a downloaded area and sees another member's explicitly dated last position.
- A user resolves an offline stock discrepancy without losing its history.

The visual specification is ready for design work. The proposed defaults above, the map and routing provider, the authentication provider, the public-server deployment, and any automatically suggested calorie-target method remain choices to validate during the first phase.
