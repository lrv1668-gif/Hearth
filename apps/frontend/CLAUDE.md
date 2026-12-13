# Frontend conventions (SvelteKit / Svelte 5)

Loaded when working under `apps/frontend/`. Project-wide guidance is in the root [`CLAUDE.md`](../../CLAUDE.md); new widgets go through the `hearth-widget` skill.

## Components and data

- Svelte components use Svelte 5 runes: `$state`, `$derived`, `$effect`, `$props`, `{@render}`
- Build UI from the shared components in `src/lib/components/ui/` (`Button`, `IconButton`, `TextInput`/`TextArea`/`Select` + `Field`, `SettingsGroup`, `ChoiceChips`/`Chip`, `SegmentedControl`, `DayPicker`, `Toggle`/`ToggleRow`, `Disclosure`, `Modal`, `ListRow`, `InlineMessage`, `Spinner`, …) and the `.eyebrow` class for small-caps headings — don't hand-roll button, input or dialog class strings. Inside a settings card, each group of related inputs is a `SettingsGroup` (divided by hairlines) and a control sharing a group gets a `type-label` sub-label — no hand-rolled eyebrow or `border-t` blocks. The full list is in `docs/SOFTWARE-DESIGN.md` → Shared UI components.
- `/settings` is a shell (sidebar, section list, shortcuts); each section is a component in `components/settings/sections/` made of `SettingsCard`s — a titled card shows up in the sidebar's sub-items. Add a card to its section's component, not to the route.
- Widget visibility and layout settings use the shared `WidgetLayoutEditor` (columns plus a Hidden tray) for the dashboard and the frame's Custom (`columns`) template — keep the two screens consistent rather than adding bespoke editors. The frame's slot templates are the one exception: `FrameTemplateEditor` picks a widget per sized slot.
- Each data type gets its own `src/lib/stores/<Type>Store.svelte.ts` (the `.svelte.ts` suffix is required for runes) — never combine stores into a shared `stores.ts`.
- API calls live in `src/lib/api/<service>.ts` — the service's response types and an exported `<service>` namespace object — and `src/lib/api.ts` gathers them into `api` and re-exports the types; always import from `#lib/api.ts`. All paths are relative (e.g. `/tasks`), and every backend call goes through an `api.<service>` namespace — no standalone `fetch` helpers exported from `api.ts`.
- `api/http.ts` has `get<T>(url, { timeoutMs })` (null on any failure), `getSaved<T>` (null on 204, undefined on failure) and `post<T>`/`put<T>`/`patch`/`del` for JSON writes — don't add overloads; use `tryFetch(url, { method: 'POST', timeoutMs })` (null instead of throwing) for body-less POST calls and other one-off status handling.
- A view that shows today or the time reads `clock.now` from `stores/ClockStore.svelte.ts` (it ticks each minute while read), never a component-local `new Date()` or its own ticker — a date taken once never rolls over at midnight on an always-on screen.
- Widgets that show upstream data refresh with `poll(load, ms)` from `utils.ts` (returned from `onMount`); stores keep the last good data when a refresh fails.
- Until its first load finishes, a widget shows a skeleton shaped like its content (`Skeleton`, or `SkeletonLoader` with a `skeleton` snippet) — never its empty state; a shared store exposes `loaded` for this. Short in-place waits use `ui/Spinner` beside their text.
- `{@html}` with any external content (e.g. calendar descriptions) must use `DOMPurify.sanitize()` first.

## E-paper frame widgets

Limits the Display service also enforces on the frame's settings (text size, panel size, split, photo interval, note length, modes per rule) live only in `src/lib/constants/frameLimits.ts`; `Display.Tests/FrontendLimitsTests` fails when one drifts from its C# twin, so change both together.

Registered in `src/lib/constants/frameWidgets.ts`, with the slot sizes they're designed for (S/M/L) in `frameWidgetSizes` in `constants/frameTemplates.ts`. They take a `lines` budget (`allocateLines` in the free columns, `slotLines` in a template slot — both in `lib/frame/layout.ts`) and, when their design changes with the slot, a `size` prop; in a slot the body is a CSS size container, so size with `cqw`/`cqh` and `@container (aspect-ratio …)` rather than measuring in JS, `FitText` for type that should fill the slot and `FrameEmpty` for the empty state. Each declares its data loader (or `null`) in `frameWidgetLoaders` in `lib/frameLoaders.ts` — type-checked to cover every widget. When the frame shows the same content as a dashboard widget, don't copy it: put the markup in a shared view in `components/widgets/views/` (data in via props, an optional `lines` budget, sizes from `type-*`/`icon-*`/em units and `--stroke` so the frame's overrides scale it) and keep the dashboard widget a thin wrapper that loads and polls. Only frame-specific designs go in `components/frame/widgets/`. Only widgets that stay correct between scheduled refreshes belong on the frame.

## Styling

- Colors come from theme tokens with Tailwind v4's shorthand: `text-(--text-2)`, `bg-(--surface)`, `border-(--border)` — never hardcoded colors or the older `text-[var(--…)]` form.
- Tailwind's `fontWeight` scale is redefined to the weight vars, so text styling must use `.type-*` size classes plus `font-medium`/`font-semibold`/`font-bold` — never raw `text-sm`-style size utilities or numeric `font-[...]` weights.
- Use `--text-3`/`--text-4` only for icons and decoration, never for text people need to read.
- Icon sizes are `icon-xs`/`icon-sm`/`icon-md`/`icon-lg` only (tokens and classes in `src/app.css`). Tailwind and `svelte-check` don't flag an undefined class like `icon-xl`: it silently does nothing and the icon falls back to lucide's 24px. Add the token and class to `app.css` first if you need a new size.
- A component's scoped `<style>` rule (`.label.svelte-xyz`) outranks a single Tailwind utility on the same element, so a utility like `flex` on an element whose scoped CSS sets `display` has no effect. Change the scoped rule instead.

## Tests

- Store tests stub `fetch` with `mockFetch()` from `src/lib/test/fetch.ts`. When a store fires parallel requests, answer by path with `fetchMock.mockImplementation` (see `ModeStore.test.ts`) rather than relying on queue order.
- `mockFetch`'s `afterEach` calls `vi.unstubAllGlobals()`, so stub any other global (`localStorage`, …) in `beforeEach`, not at the top level (see `FrameSettingsStore.test.ts`).
- When a store action both reports failure and then refreshes, check that the refresh doesn't overwrite the `error` flag. Test the failure path, not just the success path.

## Themes

Defined in two places — update both together:

1. `src/themes.css` — CSS custom property block `[data-theme="id"] { ... }`
2. `src/lib/constants/themes.ts` — entry in the `themes` array (the list of themes; don't repeat it in docs other than `docs/SOFTWARE-DESIGN.md`)

Every picker theme must keep `--text-2` ≥ 4.5:1 and `--text-3` ≥ 3:1 against `--bg`, and `--accent`/`--danger` ≥ 4.5:1 on `--bg`, `--surface` and `--surface-hi` (enforced by `src/lib/themes.test.ts`).

Each theme defines: `--bg`, `--surface`, `--surface-hi`, `--border`, `--text-1` through `--text-4`, `--done`, `--done-bg`, `--accent`, `--accent-hi`, `--accent-fg`, `--danger`, and `color-scheme` (for native inputs).

`--accent` is the theme's one chromatic hue. Use it sparingly: now/today, chosen or active state, primary actions, widget titles and settings section titles (`SettingsGroup`). Never use it for errors (`--danger`) or bulk text. Icons sit one `--text-*` step quieter than the data they label.

## Frame themes

E-paper frame themes (`/frame?theme=`) are separate from the dashboard themes. Defined in two places — update both together:

1. `src/themes.css` — an `[data-theme='epaper-<id>']` block under "Frame palettes" (plus the B&W blocks `epaper-bw` and `epaper-bw-night`)
2. `src/lib/constants/frameThemes.ts` — entry in the `frameThemes` array (picker metadata; `almanac` is the default; `dark: true` makes B&W mode use `epaper-bw-night`)

What the panel prints cleanly (inks, the two-ink mixes, contrast and grain) lives in `src/lib/frame/inks.ts`; the user-built Custom theme (`'custom'`, not in `frameThemes`) and its ratings in `src/lib/frame/customTheme.ts`. Change a rule there, not in the tests or the builder.

Colours are limited to the six measured Spectra 6 inks plus two-ink mixes that don't speckle (`FRAME_FILLS` in `lib/frame/inks.ts`), and text/icon/line tokens must be pure inks, with text legible on both `--bg` and `--surface` as the panel prints it (`panelContrast` and the `PANEL_*_CONTRAST` floors in `lib/frame/inks.ts`) — `themes.test.ts` enforces all of it. On the frame, values people read off (temperatures, times, dates, percentages, counts) are `--text-1`; `--text-2` is for words and icons only. Never add a frame theme to `constants/themes.ts`. Frame blocks set the same tokens minus `color-scheme`, plus `--block`/`--on-block` (a pure ink for large solid shapes and the ink set on it, ≥4.5:1) and optional `--arc-night/day/golden/outline` for the Day Arc.

## Font themes

Typography presets, orthogonal to color themes. Defined in two places — update both together:

1. `src/fonts.css` — one `[data-font="id"]` block per preset (source of truth: `--font-family`, `--weight-regular/medium/semibold/bold`, `--font-scale`, and optionally `--display-family`, the e-paper frame's masthead/numeral face — Fraunces unless a serif preset sets its own). Keep selectors bare `[data-font]` (never `html[data-font]`) — `FontThemePicker.svelte` reuses the blocks on its preview buttons. Keep `--font-scale` within 0.95–1.08 (e-paper caption legibility floor).
2. `src/lib/constants/fontThemes.ts` — entry in the `fontThemes` array (picker metadata only; `inter` is the default)

Families are self-hosted `@fontsource-variable/*` packages (devDependencies) — no CDN fonts.

A separate user size slider (`FontSizeStore.svelte.ts`, localStorage `hearth-font-size`) sets `--font-user-scale` (0.9–1.3) inline on `<html>`; `app.css` multiplies every size clamp by `--scale` = preset `--font-scale` × `--font-user-scale`.
