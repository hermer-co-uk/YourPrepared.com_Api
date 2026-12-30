# Prepper Stitch Design Specification

Design an Android mobile application called Prepper. It helps a household or group record supplies across houses, vehicles and other zones, consume or move those supplies, and understand food, water, power and prescription coverage. Members use it during everyday shopping and during extended periods without electricity or internet.

The implementation direction is .NET MAUI Blazor Hybrid. Produce a coherent mobile design, reusable components and connected user journeys suitable for implementation with HTML, CSS and Razor components. Native camera and map integrations can follow the same visual language. Include online, offline, incomplete-data and sync-review states.

This specification is self-contained. All populated values are fictional interface fixtures for reviewing the design. Planning targets shown in fixtures are editable user settings.

## Design direction

Create a calm, practical household application. Favour clear quantities, readable dates, familiar actions and large touch targets. Use product photographs when they help identify an item. Keep the interface useful in a dim garage, at a kitchen counter or outdoors.

Use a light theme for the first design pass. Keep surfaces simple, with restrained rounding and clear hierarchy. Show resource estimates with their units, people and zone context. Use text and icons together for important statuses.

| Token | Value |
| --- | --- |
| Main background | #F5F6F2 |
| Card and form background | #FFFFFF |
| Main text | #182A24 |
| Secondary text | #50655B |
| Primary green | #184A3B |
| Links and secondary actions | #24577C |
| Borders | #DDE4DC |
| Attention text | #7A4500 on #FFF1D6 |
| Critical text | #A12622 on #FDECEB |
| Typeface | DM Sans with a locally bundled implementation asset |
| Body text | Approximately 16 sp |
| Supporting text | Approximately 14 sp |
| Page titles | Approximately 24 sp |
| Important quantities | Approximately 28 to 32 sp, with tabular digits |
| Spacing | Base 4, usual gaps 8, 12, 16 and 24 |
| Screen padding | 20 dp on a typical phone |
| Corners | 12 dp on cards and buttons, with restrained pill use for selections |
| Touch targets | At least 48 by 48 dp |

Design primarily at a 412 by 915 logical-pixel portrait viewport, and show that forms remain usable at 360 dp width with a large system font. Respect Android status bars, gesture navigation and keyboard insets. Fixed bottom actions remain above the keyboard or scroll into view appropriately.

Preserve a clear contrast hierarchy. Identify fields with persistent labels. Pair error colour with a message next to the relevant field. Screen readers need meaningful labels for icons, units, photographs and scanned products.

Use concise copy and actual values. Decorative counters, slogans and badges should be omitted. A missing image uses a neutral product placeholder with a meaningful accessible description.

## Navigation model

Use a five-destination bottom navigation bar after setup.

| Destination | Purpose |
| --- | --- |
| Overview | Preparedness summary and useful notices |
| Inventory | Search, categories, products and batches |
| Add | Food identification and other resource intake |
| Map | Zones, optional member positions, offline areas and routes |
| Group | People, memberships, zone management and vehicles |

Settings is reached from a clearly labelled toolbar action. Sync status opens a dedicated Sync details screen. Account and server details are available through Settings.

Show the active group and scope near the top of Overview and Inventory. A zone sheet supports All zones for viewing and a single explicit zone for an addition or consumption. The current GPS suggestion can be changed at any time before committing an action.

Use full-screen camera views with Back or Cancel, a clear centre guide and a Read Bar Code with AI action. Onboarding, camera capture, active navigation and focused forms can hide the bottom bar. Return to Overview after a successful stock addition and show brief confirmation.

## Domain meanings used in every screen

- A group is the collection of people and shared resources.
- A zone is a stash location, such as Ben's house, Donna's house or Ben's Tesla.
- A Mobile zone keeps its inventory as it moves between places.
- A product describes an item. A batch records an owned quantity, its zone and its dates.
- Quantity received is the amount being added now. Quantity to consume is the amount being removed now.
- A transfer moves all or some stock from one zone to another.
- A fuel allocation records what fuel is intended for. The physical zone records where the fuel is stored.
- An offline change is already saved on the phone and is waiting to sync.
- A discrepancy means the recorded stock history needs review.

V1 uses stock in and stock out. A user can record a 1 kg pasta bag as five 200 g portions. Design fixed portion and package quantities. Opened-package and measured partial-food workflows belong to V2.

## Demonstration data

Use these fixtures consistently across related screens.

| Fixture | Value |
| --- | --- |
| Group | Household |
| Members included in the group overview | 7 people |
| Food | 70,000 kcal, approximately 5 days using a recorded group target of 14,000 kcal per day |
| Drinking water | 70 L, 5 days using a recorded target of 2 L per person per day |
| Battery | 8 kWh currently available |
| Generator | 32 kWh potential from allocated fuel |
| Critical medicine | Lesly's insulin, 2 days based on a recorded expected daily use |
| Fixed zones | Ben's house and Donna's house |
| Mobile zone | Ben's Tesla |
| Beans | 6 tins at Ben's house, 4 tins at Donna's house |
| Generator A | Petrol, 1.6 kW planned operating output, 0.5 L/h consumption, 10 L allocated |
| Generator A calculation | 20 hours of runtime and 32 kWh potential energy |
| Prescription example | Ben, Atenol, 50 mg recorded daily requirement, 20 tablets of 50 mg, 20 days |

Food fixtures include other stocked foods beyond the beans example. Keep the overview's totals and underlying calculation labels consistent. Lesly's expected insulin use is a fixture entered by the user, and no medical dosing recommendation should appear in the interface.

## First launch and enrolment screens

### Welcome

Show the app name and three clear actions.

1. Create new account on public server.
2. Scan QR invite.
3. Paste invite link.

Include a secondary Already have an account action. Use a brief explanation that groups can keep supplies together across several places. Bottom navigation starts after enrolment and setup.

### Create account

Provide the account fields required by the eventual authentication implementation. Include a public-server label and an advanced Use my own server option with an address field. Show progress and field errors without losing entered values.

### Invite scanner and invite link

The scanner is clearly identified as an invitation scanner. Link entry accepts paste and provides Continue. Both routes lead to the same invitation preview.

The preview shows group, server, inviter, offered role and assigned zones. Actions are Join group and Cancel. Include invalid, expired, already-used and unreachable-server states. The user authenticates before completing membership.

### Create group

Ask for a group name and establish the creator as Full Control. Existing members joining through an invite proceed with that group's assignments.

## Setup wizard screens

Use a clearly labelled, resumable stepper. Each screen has Back and Continue, with a visible Save and finish later option where the required first setup data is already present.

### Your profile

Collect name or nickname and an Adult/Child choice, with optional sex and height. Do not include a date-of-birth or exact-age field. Explain which profile details are used for planning. Distinguish setting up yourself from adding a dependant.

### Your home and current zone

Show the GPS position, nearby zones and a manual selector. Offer Add this place as a zone when no existing zone fits. Collect zone name, a fixed or mobile selection, map position and radius where relevant. Choose the home zone explicitly.

Include location permission denied, location unavailable and overlapping-zone states. A denied permission still offers manual zone setup.

### Vehicles you can access

Allow selecting existing vehicles and adding one by name and type. A newly added vehicle creates a Mobile zone. Show the Mobile label beside Ben's Tesla and let the user confirm its current parked location. Preserve the link between the vehicle and its zone.

### Planning details

Show editable food and drinking-water targets, with an optional link to record prescription requirements. Profile data can be completed later. Missing targets produce an estimate-unavailable state on the overview.

### Your offline area

Show a map centred on the user's selected location. Preview a 20-mile radius and let the user move the centre and change its size. Name the area, show an estimated download size and identify driving and walking data included in the package.

Provide Download area and Download later actions. A download sheet shows progress, interrupted state, resume and ready state. Basemap and navigation readiness are both visible.

### Setup completion

Show personal stock readiness and offline map readiness separately. Offer Go to overview. Rerunning setup from Settings pre-fills existing information.

## Overview screen

At the top, show Household, the selected zone scope and the people included in the calculation. Use a compact sync status with access to details.

The content includes the following resource cards.

- Food shows 70,000 kcal and about 5 days, with a route to calculation details and food inventory.
- Drinking water shows 70 L and 5 days, with the current daily target visible in details.
- Non-drinking water shows its own quantity, with days only where a target exists.
- Power shows Battery 8 kWh and Generator potential 32 kWh as distinguishable values.
- Critical medicine shows Lesly, Insulin and 2 days, with access to the prescription and available stock.

Use a short actionable notices list for expiring stock, rotation reminders and sync discrepancies when present. The main Add action is available through bottom navigation and a clearly labelled contextual action where it helps.

Selecting a zone recalculates resources and the people included in the estimate. If a fixed zone has linked mobile zones, expose an Include linked mobile zones option with an understandable count.

Provide populated, empty, offline, missing-target and incomplete-nutrition variants. A resource card without an input says what needs to be entered. The user can inspect the contributing zones and stock.

## Inventory screens

### Inventory landing

Show a search field, zone scope and category choices for Food, Water, Supplies, Medicine, Fuel and Power. Display recent or relevant items below with their quantities and nearest expiry where present.

Search works across names, brands and saved barcodes. Show locally available results while offline. Include category drill-down and an Uncategorised category.

### Food list

Show thumbnail, product name, content size, stock quantity and nearest expiry. When scope is All zones, tapping a product shows its zone breakdown. Filters include category and expiry. Use examples with two purchase batches of the same food.

### Product detail

Place the front photograph at the top, followed by the product name, brand, category and package or portion size. For a recognised catalogue product, the image comes from the API's Open Food Facts front-image URL. For a new product, show the user's captured product or label photo until an appropriate front image is available.

Show the total quantity, zone breakdown and expandable batch list with dates. Present Add stock, Consume and Move to another zone as obvious actions. Nutrition is available as a compact section with an explicit per-100-g, per-100-mL or per-portion basis. A separate History section shows movements with their people, dates and sync state.

### Zone selector

Use a sheet with nearby zones, recent zones and all permitted zones. Clearly mark Mobile zones. Show GPS suggestion when available and Selected when the user has overridden it. All zones is available on read screens. Write flows require a single zone.

### Transfer sheet

Show From, To, unit, available quantity and All or Specific quantity. Preserve the selected batch's dates. If several batches are involved, show the quantity from each. The confirmation makes the move understandable before saving. Offline confirmation says Saved on this phone and Waiting to sync.

## Add screens

### Add resource

Provide access to Food, Water, Supplies, Medicine, Fuel and Power. Food has a dedicated identification screen. A selected zone appears consistently across resource forms.

### Food identification

The main content is exactly three buttons.

1. Scan Bar Code.
2. Read Bar Code with AI.
3. Read Product Label with AI.

Keep stock forms and product-edit fields on their dedicated result screens. A small status or error can appear below the actions when a lookup fails.

### Live barcode scanner

Show a full-screen rear-camera preview. Add a semi-opaque dark border around a clear central rectangle large enough for linear and square codes. Display Place the barcode in the centre. Include Read Bar Code with AI and Cancel. A small engine label can live in Settings, while the scanner itself focuses on the task.

The AI action captures one current camera frame. Show Capturing and Reading states. A recognised numeric product identifier proceeds directly to lookup. An AI barcode with no matching product returns an understandable No matching product result. Product creation follows the product-label workflow.

### Unknown food photos

Provide two clearly named capture slots, Barcode and Nutrition label. Each has a thumbnail and Retake action. Show an absent-label exception within the relevant slot for a product that physically lacks it. Keep the selection and photos when the user returns from the camera.

Online states include Reading labels, proposed product details and unreadable-photo recovery. Offline states include Photos saved and Enter details now, with the identification request waiting to send later.

### Product result and stock intake

Use the same product-page structure for on-device scanning, AI barcode lookup, AI label identification and manual entry.

At the top, show the product or label photograph, then product name, category, brand and content size. A recognised product opens in summary mode. A new AI draft also opens in summary mode with Edit product details. Expand the fields when required information is missing.

The stock form contains Quantity received, stock unit, zone, optional best-before date and optional rotation reminder. For portioned food, make the chosen portion size clear, such as 5 portions of 200 g. The primary action is Add to stock.

After a local save, return to Overview. Show Added 3 tins or Saved offline and waiting to sync as a brief confirmation. The product stays in the personal catalogue for a later shopping trip. Each new purchase increases its total while retaining distinct expiry batches.

### General supply form

Fields include Name, Category, Quantity, Unit, Zone, optional expiry and optional rotation reminder. Category supports choosing an existing value or adding one. A numeric quantity and unit are distinct from the product's package label.

## Consume screens

### Find an item to consume

Allow scanning, AI barcode reading, category browsing and search. Default the zone to the GPS suggestion. Show the selected zone with an override. A product with stock in other zones can show that breakdown while requiring an explicit source for consumption.

### Consume quantity

Show the product image, name, source zone, available stock and selected batch. Suggest the earliest expiry batch. Label the numeric input Quantity to consume. Present a clear preview of the remaining balance and a Consume action.

An offline save updates the local list immediately and shows its waiting state. An unresolved server discrepancy opens review without erasing the record of what the user entered.

## Water screens

### Water summary

Show Drinking and Non-drinking separately, each with current volume. Drinking water has a coverage estimate when targets exist. A list of containers shows name, zone, current contents and capacity where recorded.

### Add or refill water

Fields include container name or existing container, Drinking or Non-drinking, amount added, unit, capacity where relevant, zone and optional rotation reminder. For an existing container, show the balance after refill.

### Use water

Choose the container or stock batch, amount and unit. Keep the water type visible through confirmation. A container detail also offers Move to another zone.

## Medicine screens

### Prescription coverage

Group the list by person, with a Critical filter. Each row shows medicine name, strength, quantity available and coverage based on the person's recorded daily requirement. Use Ben's twenty 50 mg tablets and recorded 50 mg daily requirement to illustrate 20 days.

### Medicine detail

Show the person, medicine identity, formulation, stock by zone, expiries and the recorded daily amount. Include Add stock, Consume, Move and Edit requirement according to permissions. Provide a Critical toggle in authorised editing.

For variable usage, show the user's expected daily amount or range. Missing usage shows Quantity remaining and Coverage unavailable. A dose-scheduling interface is outside this stock-coverage screen.

### Add prescription stock

Collect medicine, strength, formulation, package quantity, unit, expiry and zone. Link stock reservations to a person where needed. Display the reservation so shared stock has a visible allocation.

## Fuel screens

### Fuel list

Show fuel type, quantity and unit, physical zone, and intended use. Include filters for Generator, Vehicle, Cooking and Other. Keep the physical zone and intended-use labels distinct.

### Add fuel

Use a short sequential form or progressive sections.

1. Fuel type, including Petrol, Diesel, LPG and Stove gas.
2. Quantity and a compatible unit.
3. Intended use.
4. Choose or add the relevant generator or vehicle.
5. Stash zone.

For a generator, show its name and compatible fuel. For a vehicle, choosing Add vehicle also creates a Mobile zone. Label the stock as external fuel so the user understands that this quantity is outside its tank.

Show examples of 10 L petrol for Generator A stored at Ben's house, 10 L petrol for a fuel-powered family car stored at Ben's house, and 300 g stove gas for cooking stored at Ben's house.

### Fuel detail

Show quantity, physical zone, allocation and movements. Actions include Add, Use, Move and Change intended use. A generator-runtime action previews the corresponding fuel consumption before saving it.

## Power and vehicle screens

### Power overview

Show batteries, generators and solar installations for the chosen zone. Present recorded energy, fuel-derived potential and expected generation with their appropriate labels. Access the essential-load profile from this screen.

### Battery detail

Show usable capacity, current charge or available kWh, maximum power and latest reading time. Offer an Update reading action. Distinguish total capacity from the present amount available.

### Generator detail and setup

Collect name, zone, fuel type, rated output in kW, planned operating output in kW and consumption in L/h at that load. Show allocated fuel with a link to its stock records.

For Generator A, show 10 L allocated, 0.5 L/h, 20 hours runtime and 32 kWh potential at 1.6 kW. A Calculation details panel explains those entered values. Missing data produces an Add fuel or Enter consumption action.

### Solar and essential demand

Solar setup records peak capacity and optional user-entered expected daily generation. Essential demand can use a daily kWh value or named loads with power and operating hours. Use these inputs for duration estimates where available.

### Vehicle detail

Show vehicle name, Mobile zone, current confirmed location, people with access, stored items and compatible allocated external fuel. Ben's Tesla can show equipment and supplies in its zone. Electricity exported from a vehicle needs an explicitly recorded export capability before contributing to household power.

## Group screens

### Group landing

Provide People, Zones, Vehicles and Members and permissions. Show group name and the current user's role. Offer Invite member only to authorised users.

### Person profile

Show name, home zone, optional planning details, prescription coverage and vehicle access. Distinguish a dependant profile from a signed-in member. An authorised user can invite an account to link to an existing profile.

### Members and permissions

Use the exact role labels Full Control, Read Only and Stash Consumer. A Stash Consumer has assigned zones where they can add and remove stock. Show those assignments. Role selection during an invite is offered to authorised members.

Read Only members can browse and change their personal device preferences. Stock editing actions follow the person's permitted zones. Provide a clear explanation if a user opens an action they cannot perform.

### Zone list and detail

Show fixed and Mobile zones with names and useful stock summaries. Zone detail shows its resources, map position, responsible members and linked mobile zones where configured. Editing offers name, location, radius and Mobile status according to permissions.

### Invite member

Choose role and allowed zones, then show a QR code and Copy invite link. Include the server and group identity. Show expiry and revoke controls where permitted.

## Maps and navigation screens

### Map landing

Show current device position, zones, mobile zones and opted-in group members. Provide Layers, Offline areas and Directions controls. Keep map attribution visible. A bottom sheet for a selected marker shows its name, zone or person type and location age.

Offline member positions explicitly show Last reported with a date and time. Mobile zones show the source and age of their last confirmed position. The device's own position can update through GPS while offline.

### Offline area manager

Each area card shows name, geographic coverage, size, version or updated date, and readiness for maps and routing. Actions include Download, Resume, Update and Remove. Include queued, downloading, interrupted, ready and insufficient-storage states.

### Route planning

Choose origin and destination, then Driving or Walking. Show distance, estimated time and whether the route uses downloaded data. A destination outside available coverage explains which area is missing and offers a relevant download or online alternative.

### Active navigation

Show the current route, next instruction, distance to manoeuvre and remaining journey information, with an obvious End action. Preserve access to the current zone or destination name. Include lost-position and offline-route-recalculation states.

### Location sharing settings

Let the user opt in, choose group visibility and set the update interval. Show permission state and the last successful transmission. Local zone detection has its own preference. Provide permission-denied and background-updates-restricted states with understandable explanations.

## Settings and sync screens

### Settings

Sections include Barcode scanner, Run setup again, Units, Planning targets, Reminders, Location, Offline areas, Sync details, Account and Server.

Barcode scanner offers Google ML Kit as the default and ZXing as the alternative. The selection takes effect on the next scan. Unit settings control presentation while stored quantities retain their original units and conversions.

### Sync details

Show last successful sync, personal-data download readiness, pending changes, pending photo uploads and items requiring review. Each operation is understandable by product, action, quantity and zone. Provide Sync now and a route to resolve a discrepancy.

A pending offline action reads Saved on this phone or Waiting to sync. Authentication expiry reads Sign in to sync while preserving the visible cached inventory. A fresh installation without its first download clearly explains that the personal stash is not yet available offline.

### Discrepancy review

Show recorded starting stock, each relevant addition or consumption, the people and zones involved, and the resulting shortfall. Provide an authorised Confirm actual quantity correction and an option to reverse a mistaken record. Retain an understandable history of the correction.

Use a fixture where five tins were recorded and two offline phones each recorded using four. Show both consumption records and a discrepancy of three. Coverage screens identify affected stock as needing review.

## Reusable components

| Component | Required variants |
| --- | --- |
| Zone selector | All zones, GPS suggested zone, manual choice, Mobile and permission-limited |
| Resource card | Complete estimate, incomplete inputs, offline and needs review |
| Stock row | Food thumbnail, measured quantity, count, expiry and multiple zones |
| Batch row | Available quantity, zone, expiry, rotation date and selected source |
| Quantity input | Each, fixed portion, mass and volume, with locale-aware decimal entry |
| Photo capture step | Empty, captured, retake, absent-label exception and waiting upload |
| Sync indicator | Up to date, syncing, offline with queued changes, sign-in required and needs review |
| Person and zone row | Account or dependant, role, Mobile zone and location age |
| Offline area card | Queued, downloading, interrupted, ready and update available |
| Form footer | Primary action, saving, validation error and local-save confirmation |

## Required connected prototypes

Create connected journeys for each of the following, including back navigation and recovery screens.

1. Public account creation through group setup, home zone, vehicle access, offline area and Overview.
2. QR invitation through role and zone preview to an existing shared stash.
3. Known barcode through the single product result page to adding three units and returning to Overview.
4. Live scanner through AI frame reading to the same product result page.
5. Unknown food through two captured photos, editable product result, stock intake and Overview.
6. Offline unknown food through saved photos and manual entry, followed by a later AI-review screen.
7. Inventory search through selecting a zone and batch to consuming one unit.
8. Inventory item through All or Specific quantity to transferring between zones.
9. Adding generator fuel through choosing or adding a generator and selecting the physical stash zone.
10. Viewing a person's prescription requirement and the stock used for coverage.
11. Selecting an offline map area and calculating a route with the network unavailable.
12. Reviewing two offline consumption records that create a stock discrepancy.

## Generation sequence

Use the design direction, navigation model and domain meanings as the common brief for every generation pass. Build a consistent canvas in these passes.

| Pass | Screens to generate and connect |
| --- | --- |
| Visual foundation | Overview, Inventory landing, Food list, Product detail and Zone selector |
| Primary stock flow | Add resource, three-action food identification, camera overlay, product result, stock intake, consume and transfer |
| Enrolment | Welcome, account, invite, group creation, setup steps and offline area selection |
| Resource sections | Water, supplies, prescription medicine, fuel, generator, battery and essential demand |
| Group and location | People, permissions, fixed zones, mobile zones, vehicles, maps and routes |
| Operational states | Settings, sync, offline entry, image uploads, incomplete estimates and discrepancy review |

For the first review, prioritise the complete known-food and unknown-food journeys alongside Overview. Use that review to fix spacing, navigation and component conventions before expanding the remaining sections.

## Handoff checklist

Deliver editable screens, their connected navigation, reusable components and the visual tokens. Include sample states at both target phone widths and with large text. Keep visible interface copy free of implementation details such as database names, API endpoints and internal identifiers.

The product-result layout must be recognisably the same across all three identification methods. Zone and quantity meaning must remain visible through every stock action. Offline records must have clear saved, waiting and review states. Food photographs, product images and member locations must all have a credible missing or stale-data presentation.
