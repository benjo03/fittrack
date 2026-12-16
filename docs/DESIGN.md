# FitTrack design theme

## Source of truth
The files in `docs/design/` (Material Theme Builder export) are the source of truth for the theme built in the first Flutter step.
- `docs/design/lib/theme.dart`: Material 3 color schemes (light and dark, each with medium and high contrast variants).
- `docs/design/lib/util.dart`: mapping of the two fonts onto the text theme.
- `docs/design/lib/main.dart`: exported sample app. It is not used.

## Colors
The primary color is `#415F91` (light scheme) with `#AAC7FF` as its dark scheme counterpart. The export does not record the seed color separately.

| Role | Light | Dark |
| --- | --- | --- |
| primary | `#415F91` | `#AAC7FF` |
| onPrimary | `#FFFFFF` | `#0A305F` |
| primaryContainer | `#D6E3FF` | `#284777` |
| onPrimaryContainer | `#284777` | `#D6E3FF` |
| secondary | `#565F71` | `#BEC6DC` |
| tertiary | `#705575` | `#DDBCE0` |
| error | `#BA1A1A` | `#FFB4AB` |
| surface | `#F9F9FF` | `#111318` |
| onSurface | `#191C20` | `#E2E2E9` |
| surfaceContainer | `#EDEDF4` | `#1D2024` |
| outline | `#74777F` | `#8E9099` |

`theme.dart` holds the full list of roles.

## Fonts
- Poppins for headings (display, headline and title styles).
- Inter for body text (body and label styles).

Both fonts must be bundled as assets. No font is downloaded at runtime. `util.dart` loads them through `google_fonts`, which downloads by default, so only its style mapping is carried over as is.

## Theme mode
- Mobile (Trainer and Client) is dark-first.
- Desktop (Admin) is light-first.

## Shared theme
All colors and text styles come from one shared theme in `apps/fittrack_shared`. Screens never hardcode a color or a text style; they read them from `Theme.of(context)`.
