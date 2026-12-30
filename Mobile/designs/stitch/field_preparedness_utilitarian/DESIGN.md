---
name: Field Preparedness Utilitarian
colors:
  surface: '#e9fef4'
  surface-dim: '#cadfd5'
  surface-bright: '#e9fef4'
  surface-container-lowest: '#ffffff'
  surface-container-low: '#e3f8ef'
  surface-container: '#def3e9'
  surface-container-high: '#d8ede3'
  surface-container-highest: '#d2e7de'
  on-surface: '#0d1f19'
  on-surface-variant: '#404945'
  inverse-surface: '#22342e'
  inverse-on-surface: '#e0f6ec'
  outline: '#707974'
  outline-variant: '#c0c9c3'
  surface-tint: '#376757'
  primary: '#003326'
  on-primary: '#ffffff'
  primary-container: '#184a3b'
  on-primary-container: '#87b9a5'
  inverse-primary: '#9fd1bd'
  secondary: '#316288'
  on-secondary: '#ffffff'
  secondary-container: '#a5d4ff'
  on-secondary-container: '#2a5c81'
  tertiary: '#48201b'
  on-tertiary: '#ffffff'
  tertiary-container: '#63352f'
  on-tertiary-container: '#de9f96'
  error: '#ba1a1a'
  on-error: '#ffffff'
  error-container: '#ffdad6'
  on-error-container: '#93000a'
  primary-fixed: '#baeed9'
  primary-fixed-dim: '#9fd1bd'
  on-primary-fixed: '#002117'
  on-primary-fixed-variant: '#1e4f40'
  secondary-fixed: '#cce5ff'
  secondary-fixed-dim: '#9ccbf6'
  on-secondary-fixed: '#001d31'
  on-secondary-fixed-variant: '#134a6f'
  tertiary-fixed: '#ffdad5'
  tertiary-fixed-dim: '#f9b6ad'
  on-tertiary-fixed: '#34100c'
  on-tertiary-fixed-variant: '#693a34'
  background: '#e9fef4'
  on-background: '#0d1f19'
  surface-variant: '#d2e7de'
typography:
  display:
    fontFamily: DM Sans
    fontSize: 32px
    fontWeight: '700'
    lineHeight: 40px
    letterSpacing: -0.02em
  headline-lg:
    fontFamily: DM Sans
    fontSize: 24px
    fontWeight: '700'
    lineHeight: 32px
    letterSpacing: -0.01em
  headline-md:
    fontFamily: DM Sans
    fontSize: 20px
    fontWeight: '600'
    lineHeight: 28px
  title-sm:
    fontFamily: DM Sans
    fontSize: 16px
    fontWeight: '600'
    lineHeight: 24px
  body-lg:
    fontFamily: DM Sans
    fontSize: 16px
    fontWeight: '400'
    lineHeight: 24px
  body-md:
    fontFamily: DM Sans
    fontSize: 14px
    fontWeight: '400'
    lineHeight: 20px
  label-md:
    fontFamily: DM Sans
    fontSize: 12px
    fontWeight: '600'
    lineHeight: 16px
    letterSpacing: 0.04em
  tabular-stat:
    fontFamily: DM Sans
    fontSize: 28px
    fontWeight: '700'
    lineHeight: 32px
    letterSpacing: -0.01em
  tabular-stat-lg:
    fontFamily: DM Sans
    fontSize: 32px
    fontWeight: '700'
    lineHeight: 36px
    letterSpacing: -0.02em
rounded:
  sm: 0.25rem
  DEFAULT: 0.5rem
  md: 0.75rem
  lg: 1rem
  xl: 1.5rem
  full: 9999px
spacing:
  gutter: 0.75rem
  margin: 1.25rem
  space-xs: 0.25rem
  space-sm: 0.5rem
  space-md: 0.75rem
  space-lg: 1rem
  space-xl: 1.5rem
---

## Brand & Style

The design system is constructed for critical situations: dim basements, glaring sunlight, kitchen counters during a power cut, and high-stress household inventory audits. It prioritizes absolute legibility, immediate clarity, and tactical calm. It avoids decorative noise, trend-driven glass effects, and ambient distractions in favor of a robust, utilitarian, tool-like mobile interface engineered specifically for Android touch ergonomics.

### Key Brand Tenets
- **Calm Authority:** Muted deep forest greens and earthen neutrals lower cognitive stress while establishing trust.
- **Utilitarian Speed:** Every UI element feels tangible and structured, prioritizing fast scanning, large tabular figures, and unambiguous status indicators.
- **Tactile Reliability:** Components adhere to strict touch targets (minimum 48×48dp) and clear boundary definitions via architectural hairline borders.

## Colors

The color architecture is built strictly on purpose-driven functional roles with high contrast ratios exceeding WCAG AAA standards for critical reading paths.

### Surface & Content Hierarchy
- **Canvas Base (`#F5F6F2`):** A tinted limestone neutral that cuts outdoor glare and eliminates harsh mobile backlight fatigue in low light.
- **Surface Elevation (`#FFFFFF`):** Reserved for elevated cards, input containers, sheets, and active data panels.
- **Primary Ink (`#182A24`):** Near-black deep evergreen providing maximum contrast without the harshness of pure black.
- **Secondary Ink (`#50655B`):** Muted slate-forest for persistent metadata, labels, and supporting copy.
- **Dividers & Outlines (`#DDE4DC`):** Crisp structural lines that maintain card boundaries even in outdoor screen-wash conditions.

### Action & Functional Signaling
- **Primary Action (`#184A3B`):** High-density deep forest green reserved for main positive flows, emergency triggers, and primary confirmation buttons.
- **Interactive & Secondary Accent (`#24577C`):** Subdued maritime blue for navigational anchors, secondary links, filters, and documentation references.
- **Attention Badge (`#7A4500` on `#FFF1D6`):** Deep amber-ochre on a warm cream container for low-stock warnings, expiring supplies, and maintenance reminders.
- **Critical Alert (`#A12622` on `#FDECEB`):** Dense brick crimson on a soft rose container for depleted stores, urgent hazards, and missing emergency kit components.

## Typography

The type system is powered entirely by **DM Sans**, selected for its clean geometric legibility, large x-height, and neutral character. It ensures maximum readability when rendering supply counts, checklists, and step-by-step guides.

### Tabular Figures & Numeric Precision
Whenever rendering counts, shelf-life dates, weights, or water reserves, numeric strings must enforce OpenType tabular figures (`font-variant-numeric: tabular-nums;` or `font-feature-settings: "tnum"`). This prevents layout shifting during count increments and ensures clean vertical scanning down inventory tables.

### Structural Text Hierarchy
- **Page Titles (`headline-lg`, 24sp):** Bold, anchor headings providing instant orientation on device wake.
- **Body Core (`body-lg`, 16sp):** Standard body size for high legibility on 5" to 7" Android devices.
- **Supporting Detail (`body-md`, 14sp):** Used for metadata, sub-labels, input hints, and secondary row descriptions.
- **Data Metrics (`tabular-stat` & `tabular-stat-lg`, 28sp / 32sp):** Sized for glanceability across distances (e.g., viewing a count while loading water jugs into a rack).

## Layout & Spacing

The layout model operates on an 8-point base grid with 4-point half-step sub-increments (4dp, 8dp, 12dp, 16dp, 24dp) optimized for hybrid Android viewports.

### Screen Padding & Safe Margins
- **Screen Margin:** Strictly locked to **20dp** (`margin`: `1.25rem`) across mobile portraits. This gives physical breathing space from phone edges and case bezels while maximizing content surface.
- **Inner Component Gaps:**
  - `space-xs` (4dp): Label-to-input gap, icon-to-badge spacing.
  - `space-sm` (8dp): Compact row spacing, stacked badge clusters.
  - `space-md` (12dp): Internal container padding, card header-to-body distance.
  - `space-lg` (16dp): Standard card internal padding, vertical stacking between sibling cards.
  - `space-xl` (24dp): Major section division, between distinct inventory categories.

### Touch Target Standard
All interactive elements (buttons, row tap targets, steppers, checkboxes, radio hit areas) must satisfy a minimum boundary of **48×48dp**, regardless of visible graphic size.

## Elevation & Depth

This design system avoids heavy shadows, saturated blurs, and decorative gradients. Depth is established through clean tonal layering and physical surface contrast.

### Low-Contrast Outlines & Tonal Surface Stacking
- **Flat Grounding:** The canvas background `#F5F6F2` acts as Level 0.
- **Cards & Data Surfaces (Level 1):** Solid `#FFFFFF` surfaces bounded by a continuous 1dp border of `#DDE4DC`. No drop shadow is used by default. This delivers a crisp, technical blueprint appearance that does not break under low-power outdoor screens.
- **Modal Sheets & Overlays (Level 2):** Bottom sheets and quick-action dialogs utilize a subtle ambient occlusion shadow (`0 4px 16px rgba(24, 42, 36, 0.08)`) with a continuous border of `#DDE4DC` to lift cleanly off the canvas.
- **Interactive State Transitions:** Pressed states are indicated by an immediate background color shift (e.g., button `#184A3B` darkening to `#12382C`, or card surface shifting from `#FFFFFF` to `#F0F3EF`), providing instantaneous tactile feedback without artificial depth illusions.

## Shapes

The design system maintains a structured, purposeful geometry that balances tool-grade sturdiness with modern ergonomic handling.

### Corner Radii
- **12dp Radius (`rounded-lg`):** The primary shape standard. Applied uniformly to cards, bottom-sheet top corners, text input fields, and standard action buttons.
- **4dp Radius (`rounded-sm`):** Applied to small internal checkboxes, micro indicators, and progress tracks.
- **Pill / Fully Rounded:** Strictly restricted to single-choice filter chips and dynamic status badges (`rounded-full`). Never used for structural cards or primary call-to-action buttons.

## Components

### Buttons
- **Primary Button:** Height 48dp minimum. Background `#184A3B`, text `#FFFFFF`, font `DM Sans` 16sp weight 600. Border radius 12dp. Pressed state shifts to `#12382C`.
- **Secondary Action Button:** Height 48dp minimum. Transparent or white background, 1.5dp outline in `#24577C`, text `#24577C`.
- **Destructive Button:** Background `#FDECEB`, 1dp border `#A12622`, text `#A12622`.
- **Icon / Quantity Stepper Buttons:** 48×48dp hit box, internal visual square 36×36dp with 8dp radius, background `#F5F6F2`, border 1dp `#DDE4DC`.

### Chips & Badges
- **Status Badges (Pill):** Height 24dp, padding horizontal 10dp. Font `label-md` (12sp weight 600).
  - *Attention:* `#FFF1D6` background, `#7A4500` text.
  - *Critical:* `#FDECEB` background, `#A12622` text.
  - *Nominal / Ready:* `#E6EFEA` background, `#184A3B` text.
- **Filter Chips:** Height 36dp (touch bounds 48dp). Unselected: `#FFFFFF` with 1dp `#DDE4DC` border, `#50655B` text. Selected: `#184A3B` background with `#FFFFFF` text.

### Cards & Form Containers
- **Standard Card:** Background `#FFFFFF`, border 1dp `#DDE4DC`, corner radius 12dp, padding 16dp. Header with 16sp title and secondary 14sp subline.
- **Tabular Data Card:** Contains key metrics arranged with tabular typography (28sp or 32sp) above small uppercase tracking labels (`label-md`).

### Lists & Inventory Rows
- **List Item:** Minimum height 56dp. Border-bottom 1dp `#DDE4DC` between items. 
- Left slot: Category iconography or status dot (8×8dp).
- Center slot: Item title (`title-sm`, 16sp) and expiration/location (`body-md`, 14sp).
- Right slot: Tabular quantity figure (e.g., `12.5 L`, `3 / 3`) in `title-sm` with tabular numerals enabled.

### Inputs & Text Fields
- **Container:** Height 52dp. Background `#FFFFFF`, border 1dp `#DDE4DC`, border radius 12dp, padding horizontal 16dp. 
- **Typography:** Value text `#182A24` (16sp), placeholder `#50655B`.
- **Labels:** Always persistently visible above the field in `body-md` (14sp) `#50655B`. Floating labels that disappear or shrink are avoided to maximize clarity under stress.
- **Focus State:** 2dp border `#184A3B` with no outer glow.

### Checkboxes & Radio Controls
- **Touch Target:** Minimum 48×48dp container centered around a 22×22dp control.
- **Checkbox:** 4dp border radius. Unchecked: `#FFFFFF` fill with 1.5dp `#50655B` border. Checked: `#184A3B` fill with `#FFFFFF` thick tick icon.
- **Radio Button:** Circular. Unchecked: 1.5dp `#50655B` ring. Checked: `#184A3B` outer ring with 10dp solid inner circle.