# Focus Assistant design system

The implementation source is [base.css](../../Focus.Web/src/styles/base.css), [workspace.css](../../Focus.Web/src/styles/workspace.css) and [features.css](../../Focus.Web/src/styles/features.css). The [Adaptive UI PDF](focus-assistant-adaptive-ui.pdf) includes component state specimens and actual browser captures at mobile, tablet and desktop sizes.

| Token | Light | Dark | Role |
| --- | --- | --- | --- |
| Canvas | #F6F5FA | #171421 | Workspace background |
| Surface | #FFFFFF | #211D31 | Panels and forms |
| Text | #231D35 | #F0EDF7 | Primary copy |
| Muted | #615A75 | #BFB6D3 | Secondary copy |
| Primary | #5232CD | #CEBCFF | Actions and links |
| Focus | #5331D6 | #DABDFF | Keyboard outline |
| Success | #1A654B | #ACF4C8 | Saved or completed |
| Warning | #805211 | #FFDC92 | Signals and intermediate outcomes |
| Error | #932744 | #FFB6CA | Validation and destructive actions |

System sans-serif typography uses a 1 rem body, responsive 1.8–3 rem page headings and 1.1–1.35 rem section headings. Shared cards use 1.125 rem radii. Main gutters vary from .875 to 2 rem. Interactive controls use a 2.75 rem minimum size, and focus/disabled/hover/loading/error states share the corresponding tokens.

Desktop uses a labeled sidebar. Tablet uses a condensed sidebar and flexible content grids. Mobile uses bottom navigation and stacked session cards. Grid tracks are shrinkable, charts provide numeric values, and labels accompany semantic colors. Reduced-motion preferences shorten transitions and animations.

## Shared account appearance

The four base colors come from the light/dark presets in [ThemeColors.cs](../../Focus.Avatar/Assets/Runtime/Appearance/ThemeColors.cs) for .NET and Avatar and the matching [web palette](../../Focus.Web/src/app/appearance.ts). Web projects those colors through CSS variables. WPF projects them through its resource dictionary, including foregrounds and form surfaces. Avatar builds its panel from the palette carried in a local snapshot. Character artwork keeps its own colors.

The Web and Desktop pickers offer Light, Dark, Ocean, Forest and Sand. The three colored presets use the existing palette DTO, so older API versions that support account appearance can save and synchronize these themes. An existing user-defined palette remains visible until its owner chooses a preset. Normal text must reach 4.5:1 against both backgrounds, and the accent must reach 3:1. Primary button text chooses white or black for contrast against the accent. The Windows overlay transparency key `#FF00FF` is reserved.

The account theme is current after a successful read or write. The browser polls every ten seconds and Desktop polls after sign-in. Avatar receives the Desktop palette on its next local snapshot. The application preserves the current palette during read failures and loads it from the account again after a restart. PUT uses a revision to reject a stale edit with HTTP 409. Clients do not write when background data arrives.

The Windows EXEs, tray, Start menu and installer use the same mark as the
[site favicon](../../Focus.Web/public/focus.svg). The WPF icon is a multi-size
[ICO](../../Focus.Desktop/Focus.ico). The Player build sets the Windows icons
from the [PNG](../../Focus.Avatar/Assets/FocusIcon.png). The three clients
prefer Segoe UI. The session timer uses the same family as the surrounding UI.

Frog and Fox are original project artwork. Their [shells](../../Focus.Avatar/Assets/Resources)
and [previews](../../Focus.Web/public/avatars) use the existing Orbit character's
animated face and pose system. The previews are static only in settings.
The shell artwork uses no external asset pack.

The native Avatar modes use logical sizes of 400 × 478, 290 × 104 and 168 × 60. The same timer and session model drive all three. Window position and always-on-top preference are machine-local. Changes to appearance never instruct the collectors or Player to restart.
