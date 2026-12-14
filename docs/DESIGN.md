# Design

## Brand identity

- Name: **SELYTRIX**
- Claim: **Your infrastructure. In sight.**
- Style: premium, minimalist, Microsoft Fluent 2. No Sci-Fi dashboard look.

## Color palette (PART 9.2)

| Role | Hex |
|---|---|
| Background | `#0B111A` |
| Surface | `#121C28` |
| Surface Elevated | `#182536` |
| Border | `#28384A` |
| Primary Cyan | `#56D6F5` |
| Secondary Violet | `#9B7BFF` |
| Text | `#F3F7FC` |
| Muted | `#9AAABD` |
| Success | `#48C995` |
| Warning | `#F3B85B` |
| Critical | `#F16C7A` |
| Info | `#5C8DFF` |

The palette is exposed as XAML resources (`Selytrix*` keys in App.xaml) and mirrored in
`UiHelpers.cs`. Severity colors reuse Success/Warning/Critical/Info per PART 7.

## Typography

Segoe UI Variable. Product name 22 px, dashboard title 24 px, popup title 18 px,
statistics 25 px, body 14 px, metadata 12 px; headings SemiBold, body Regular.

## Materials & geometry

- Mica for main windows (settings, onboarding).
- Desktop Acrylic for the popup.
- Fine 1 px borders (`#28384A`), corner radii 10–20 px, subtle shadows, small controlled animations.

## Placeholder assets (PART 9.4)

`Assets/Branding/` contains replaceable placeholders:

- `logo-mark-placeholder.svg` / `logo-wordmark-placeholder.svg`
- `tray-icon-placeholder.ico` (generated at runtime as a state-colored circle)
- `app-icon-placeholder.ico` / `.png`
- `splash-placeholder.png`

Replacing these files requires no UI code changes. No invented final logos are shipped.

## Status pill states

| State | Color |
|---|---|
| All OK | Success green |
| Warnings | Warning amber |
| Critical | Critical red |
| Core offline | Gray |
