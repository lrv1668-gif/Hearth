# Software Design

## Overview

Hearth is a calm, self-hosted home dashboard. The architecture is a set of small, independently deployable services behind a single reverse proxy, consumed by a SvelteKit frontend.

## Architecture Overview

```
Browser
  └── Caddy :80 + :443
        ├── /tasks*    → Tasks      :8081
        ├── /weather*  → Weather    :8082
        ├── /spotify*  → Spotify    :8083
        ├── /photos*   → Photos     :8084
        ├── /rss*      → Rss        :8085
        ├── /quote*    → Quote      :8086
        ├── /history*  → History    :8095
        ├── /calendar* → Calendar   :8087
        ├── /birds*    → Birds      :8088
        ├── /almanac*  → Almanac    :8089
        ├── /display*  → Display    :8090
        ├── /trains*   → Trains     :8091
        ├── /sports*   → Sports     :8094
        ├── /logs*     → Dozzle     :8080  (container logs, opt-in, own login)
        └── /*         → Frontend   :3000
```

Every service is an independently deployable **ASP.NET Core (.NET 11) Minimal API** process. Nine of them (Tasks, Calendar, Weather, Spotify, Rss, Birds, Trains, Sports, Display) keep their own SQLite database; Almanac, Quote, History and Photos keep nothing on disk.

## Frontend

### SvelteKit 3 + Svelte 5 + Tailwind CSS v4 + Lucide Svelte

- Lightweight runtime, well-suited for an always-on ambient display
- Svelte 5 runes syntax (`$state`, `$effect`, `$props`, `$derived`) for fine-grained reactivity
- Tailwind v4 for utility-first styling with a muted, theme-switchable palette
- [Lucide Svelte](https://lucide.dev/guide/packages/lucide-svelte) for icons (`@lucide/svelte`)
- API calls are centralised in `apps/frontend/src/lib/api/` — one module per service, gathered into `api` by `lib/api.ts`; all paths are relative (e.g. `/tasks`)
- In development, Vite proxies each API path (`/tasks`, `/weather`, `/spotify`, `/photos`, `/rss`, `/quote`, `/history`, `/calendar`, `/birds`, `/almanac`, `/trains`, `/sports`, `/display`, plus `/logs` for Dozzle) to its service's `$<NAME>_URL` env var; in production, Caddy handles the same routing

### Shared UI components

Form controls and other repeated pieces live in `apps/frontend/src/lib/components/ui/` — use them rather than restyling native elements per screen:

| Component | Use |
| --- | --- |
| `Button` (+ `buttonClass()` in `button.ts`) | `primary` (accent fill, one per group), `secondary` (outlined pill, default), `link`, `ghost`; renders an `<a>` when given `href`; defaults to `type="button"` |
| `IconButton` | Icon-only button with a required `label`; `reveal` hides it until its `group` row is hovered (always shown on touch) |
| `TextInput`, `TextArea`, `Select` (+ `fieldClass()` in `field.ts`) | The one bordered field style, `sm`/`md`; a raw element with `fieldClass()` when a handler rewrites `el.value` in place |
| `Field` | Small sentence-case label above a control |
| `SettingsGroup` | One group of related settings inside a card: small-caps title, optional description, a hairline above every group but the first in its column; a control sharing a group gets a `type-label` sub-label instead |
| `Chip`, `ChoiceChips` | Pick-one chips — accent fill while chosen, `aria-pressed` |
| `SegmentedControl` | Two to four short options as one control |
| `DayPicker` | Any-number-of days of the week |
| `Toggle`, `ToggleRow` | A switch; the row names and describes it by its title and description, and supports `disabled` |
| `PickerCard` | Large option card in a preview grid (typeface, frame theme) |
| `Disclosure` | A native `<details>` fold: a summary row (usually the current choice) that opens to the full options — the theme, type and frame-colour pickers and the frame's set-once panel size |
| `CardColumns` | Two independent stacks of settings cards on wide screens (left above right when narrow) — use it rather than a two-column grid, whose rows leave a gap beside a short card |
| `Modal` | `<dialog class="sheet">` with a titled header, close button and scrolling body mounted only while open |
| `Lightbox` | A full-screen image viewer on a native `<dialog>`: one image at a time over a cached placeholder (a thumbnail) while it loads, previous/next buttons, ← → (Home/End) keys that leave a focused field alone, swipe on touch and an "n / total" counter; `actions` and `footer` snippets add the caller's controls for the image shown, and the index is kept in range (or the viewer closed) when the list shrinks |
| `SizeSlider` | A text-size range between a small and large "A", showing the size as a percent (the dashboard's size and the frame's text size) |
| `ListRow`, `ConnectionRow` | A settings list row with remove/extra actions; an outside service with its status and buttons |
| `FileUploadButton`, `InlineMessage` | A file picker styled as a secondary button; an error (`--danger`, `role="alert"`) or muted note |
| `Spinner` | A small decorative spinner for a short in-place wait (a status line, a busy button, a sub-list) — always beside words like "Checking…"; takes the text colour and stops under reduced motion |

Loading follows one rule: a widget shows a skeleton shaped like its content until its first load finishes (`Skeleton` bars, or `SkeletonLoader` around a load promise with an optional shaped `skeleton` snippet; stores that several screens share expose a `loaded` flag), and an empty state only appears after that — never "Nothing scheduled" while tasks are still on their way. Short waits inside a screen use `Spinner`. Skeletons pulse only under `motion-safe`. The `/frame` copies never show either: the frame awaits its data before it renders.

Outside `ui/`, `TaskCheckbox` is the done checkbox for tasks and calendar tasks (`box` or `dot`, `role="checkbox"`), and the photo pieces share `PhotosStore`: `PhotoUploadButton` and `PhotoDropZone` (drag photos onto the My photos card or the collection) upload through its `uploadPhotos`, which validates them first (`checkPhotoFiles` in `lib/photos.ts`); `PhotoViewer` is the collection's `Lightbox` — the full-size photo with its caption (`PhotoCaptionField`, saved on Enter or blur with a Saving…/Saved/failed line), "Show on frame" and delete; and `PhotoDeleteConfirm` is the second step every photo delete goes through. Upload thumbnails take `photoAlt` (the caption, else "Photo 3 of 12") and load lazily. Settings groups use `SettingsGroup`, whose small-caps title is in `--accent` (as is a menu heading like the task editor's Repeat) so sections stand out from the `--text-2` descriptions and field labels; other small-caps headings (a list's, a tray's) use the `.eyebrow` class from `app.css`.

### Routes

| Route       | Description                                                                               |
| ----------- | ----------------------------------------------------------------------------------------- |
| `/`         | Dashboard — configurable widget columns (agenda, weather, countdowns, moon phase, news, quote, today's arc, birds, almanac, trains, sports, now playing) |
| `/calendar` | Calendar view with month grid and per-day task overflow modal                             |
| `/ambient`  | Fullscreen photo slideshow; click or any keypress returns to `/`                          |
| `/settings` | Sections (`?section=`): theme and type pickers, kiosk mode, home location and time zone, photos (collection — a thumbnail strip on the card, a full-width grid that marks each photo's uses (Photo mode's picks, groups, the frame pin; `photoUsage` in `lib/photos.ts`) and filters to picked or not-picked ones, a Select mode that deletes several at once, and a full-size viewer with captions, "Show on frame" and delete-with-confirm — source and categories, the frame's photo interval and Photo mode album, the browser slideshow), widget layout and visibility, service health and a link to the logs (Diagnostics) — a sidebar on wide screens (hidden with ⌘B / Ctrl+B), a drill-in list on phones |
| `/frame`    | E-paper render target — panel-sized canvas (default 1600×1200), no nav (see below)        |

The dashboard and nav both switch between mobile and desktop layouts at one breakpoint: Tailwind's `lg` (1024px). Below it the widget columns stack into one (left column first, then right), the bottom tab bar replaces the masthead, a one-line date and current conditions open the dashboard outside kiosk mode, and `ScrollFadeList` lists (news, birds, trains) clip with a Show more/less toggle instead of scrolling inside the page. Settings opens on a section list there, with a back link from each section, in place of the sidebar. On wide screens the sidebar lists the active section's cards under it (`SettingsSubnav.svelte`) and highlights the one in view; it reads them off the page — every titled card rendered through the page's `card` snippet is listed — so a new card needs no nav code, and a new section is one entry in `constants/settingsSections.ts` plus its `{:else if}` block. The calendar switches earlier, at `md` (768px): below it day cells show marks instead of titles (squares for tasks, circles for events), a horizontal swipe on the grid changes month, and tapping a day lists its items under the grid in `DayItemList.svelte` — the same rows the desktop `DayOverflowModal.svelte` shows — with an Add task button in place of the header's New Task. Below `sm` (640px) every modal (`ui/Modal.svelte`, a `<dialog class="sheet">`) becomes a bottom sheet (`app.css`), and the agenda puts each time above its title.

#### Frame route

`/frame` is the page the Display service's renderer screenshots and dithers for the Inky panel (`HARDWARE.md` step 1). It is sized to the panel — the shared panel size (default 1600×1200, the Inky Impression 13.3"), with width and height swapped in portrait — and never scrolls, renders outside the app chrome (`+layout.svelte` skips `Nav` for `/frame*`), and is client-rendered (`ssr = false`). Its look and layout come from the shared frame settings in the Display service (see "Display Service"), so every client — and the panel's headless renderer — draws the same frame; URL params override them per request, and anything neither sets uses the defaults below:

| Param        | Values                 | Default    |
| ------------ | ---------------------- | ---------- |
| `mode`       | `ambient`, `daily`, `weather`, `photo`, `countdown`, `night`, `note`, `guest` | what `GET /display/mode` resolves now, else `ambient` |
| `palette`    | `color`, `bw`          | `color`    |
| `theme`      | any frame theme id (below) | `almanac` |
| `font`       | any font preset id     | `inter`    |
| `text`       | text size %, 100–150 (reading type and icons) | `100`  |
| `left`, `right` | comma-separated frame widget ids (Daily) | `countdowns,today` / `coming-up` |
| `split`      | left column width %, 30–70 | `50`    |
| `template`   | Daily layout template: `columns`, `full`, `halves`, `feature`, `banner`, `quad` | the saved template; `feature` with nothing saved (Display answers `columns` for settings saved before templates existed) |
| `slots`      | comma-separated frame widget ids, one per template slot in order, empty for an empty slot (`week,,quote`) | the saved slots; `coming-up,countdowns,today` with nothing saved |
| `orientation` | `landscape`, `portrait` | `landscape` |
| `width`, `height` | the panel's native size in px, 200–4000, width ≥ height (portrait swaps them) | the shared panel size (`1600` × `1200`) |
| `position`   | Ambient card: `top-left`, `top-middle`, `top-right`, `bottom-left`, `bottom-middle`, `bottom-right` | `bottom-left` |
| `photo`      | Ambient/Photo's photo (or Daily's Photo widget's) as JSON (`parsePhotoParam`: the URL is parsed, and only a same-origin path or `https://images.unsplash.com` is kept) | the photo Display holds (`GET /display/photo`) |

- **Ambient** (`FrameAmbient.svelte`): full-bleed photo with a solid plate — a date block joined to a two-line lockup in one CSS grid, so the rows share baselines: the month with the meta line ("Updated h:mm", the render's time — the panel holds a frame for up to the photo interval, so it shows no clock — then the photo credit or an upload's caption, "·"-joined), and the day with the temperature and one sentence of weather (`weatherSentence` without the current temperature, which sits beside it). Every edge has the same padding, with text boxes trimmed to cap height and baseline (CSS `text-box`), so the plate is the date block's height; weather alerts stay off it (Daily and Night show them) — inset 64px from the sides and 40px from the top or bottom edge at one of six positions (a corner, or the middle of the top or bottom edge). The position is the frame root's `data-position`, so the Settings preview moves the plate in place without reloading the photo. The date block keeps the theme's `--block` ink unless the photo just around the plate is close to it; then it takes whichever of the theme's other pure inks stands out most there. The route draws the photo cover-cropped into a 1/8-scale canvas once (CORS-mode load), and `FrameAmbient` scores the theme's inks against the pixels ringing the plate in OKLab (`pickBlockInk` / `plateRect` in `lib/frame/ink.ts`), re-picking when the preview changes `data-position` or `data-theme`. Unreadable pixels fall back to `--block`.
- **Photo** reuses `FrameAmbient`: the upload pinned with the photo collection's "Show on frame" switch (the resolved mode's `photo_id`), else the next of the frame settings' `photo_ids` album in a shuffled pass (chosen in `PhotoModePicker`: one photo, several, or saved photo groups), else Ambient's photo when none of them is still uploaded. Display's `FramePhotos` makes and holds that pick (see "Panel render"); `/frame` only shows it. `photo_card` keeps the full plate, only an upload's caption, or nothing.
- **Weather** (`components/frame/modes/FrameWeather.svelte`): Daily's weather in full. Up to two alerts lead; then today — a large icon and the temperature in the display face with the high, low, feels-like (only when 2° or more off the reading) and humidity — beside up to four tiles (`weatherTiles` in `lib/frame/weather.ts`: the day's peak UV with its band — not the current index, which reads 0 on a morning frame — air quality with its band, wind with its compass point, and sunrise to sunset with the daylight length), each dropped when it has no reading; the next hours as a temperature line from the hour nearest now (so it moves once an hour, like the sun disc), labelled at four points with their icon and any rain chance of 30% or more; and the week as Daily's forecast band (`FrameForecast` with `count`, `alert={false}`, and `rows` in portrait, a day per row). Pressure, visibility and each day's peak wind are left out to keep it calm. At a text size of 130% or more `weatherDensity` shortens it instead of crowding: 8 hours, 5 days, one alert, and in landscape no sun tile and a stacked hero. The temperature is sized to the room left (`cqh` on the today block), so it fits every panel size. Portrait puts the numeral beside its words with the tiles below.
- **Countdown** (`components/frame/modes/FrameCountdownHero.svelte`): one countdown as a poster — the day count at `.type-poster` (400px; up to 540px in portrait) in the display face, a `--block` rule, the title and date, and a quiet "Then <next> in N days" line for the countdown after it (`followingCountdown()`). `heroCountdown()` shows the frame settings' `countdown_id` while it's ahead, else the next one coming up.
- **Night** (`components/frame/modes/FrameNight.svelte`): a large moon in tonight's phase flanked by smaller ones for last night and tomorrow (drawn like `MoonPhaseView` with `moonPath`, from the Almanac's `moon` and its `yesterday`/`tomorrow` at ±24 h), its name and illumination, one line with the next sunrise (`nextSunrise()`) and the temperature, and the weather alert when there is one (`FrameAlert`, e.g. frost tonight). Meant for overnight schedule rules.
- **Note** (`components/frame/modes/FrameNote.svelte`): the frame settings' `note_title` in the display face over a `--block` rule, then `note_body` one paragraph per typed line (blank lines become gaps). Sized by measuring: `fitFontSize()` in `lib/frame/layout.ts` binary-searches the largest px size (22–320 × `--frame-scale`) at which it fits the panel, once with lines kept whole (`nowrap`) and once wrapping, and keeps the unwrapped size unless it's under 60% of the wrapped one. It refits after `document.fonts.ready` and when the preview swaps `data-font`, so sizes are inline px rather than `.type-*` classes.
- **Guest** (`components/frame/modes/FrameGuest.svelte`): a welcome for visitors — the frame settings' `guest_title` ("Welcome" when blank) in the display face over a `--block` rule, `guest_notes` one line each, and the guest Wi-Fi: `guest_network` and `guest_password` in type — the password on a line of its own, larger, in Inter with the alternates that tell l, 1 and I (and 0 and O) apart — beside (below, in portrait) a QR code to join it, captioned "Point your phone's camera here to join". `wifiQrText` in `lib/frame/guest.ts` spells the ZXing `WIFI:T:<WPA|WEP|nopass>;S:<name>;P:<password>;;` string (backslash-escaping `\ ; , : "`; an open network or blank password leaves `P` out), and `qrModules` encodes it with `uqr` at medium error correction. The code is an SVG of whole-pixel modules (`shape-rendering: crispEdges`) with a 4-module quiet zone, black on a white plate in every theme — scanners need dark on light, and both are pure inks, so the ordered dither leaves every module exact. The network and password come from `GET /display/settings` like Note's text, never from the `/frame` URL the renderer loads. Settings → Frame's "Countdown, Note & Guest" card edits them, with **Show the guest page** to put it up until changed.
- **Daily** (`FrameDaily.svelte`), laid out as today's edition of an almanac — a masthead, the configurable widget area, and a forecast band:
  - **Masthead:** `FrameDateBlock` (the day of the month on a solid `--block` square); `FrameEditionLine` (a small-caps line naming the edition's hour, see below) over the weekday in the display face; `FrameSunPath` (today's daylight as a low dome with the elapsed part filled, the sun as an accent disc, the temperature under the dome, a hatched horizon and sunrise and sunset beside its base — in portrait's compact dome, in a row beneath it around the daylight length). The masthead stays as tall as the date block, so the widgets get the room.
  - **Widget area:** a layout template's sized slots, or two free columns (`left`/`right`, up to 3 each, at `split`%) under the `columns` template (see Layout templates below). Frame widgets are registered in `constants/frameWidgets.ts`, with their data loaders in `lib/frameLoaders.ts`.
  - **Forecast band:** `FrameForecast` — led by the most pressing weather alert, if any (`FrameAlert`) — which is also where wind, UV and air quality show, only on the days they cross the Weather service's alert thresholds — over each day's weekday and icon and its low–high range bar, on one shared scale over a hatched track. A day's chance of rain or snow, when it's 30% or more, sits at the end of its weekday row, or wraps onto a line beneath where the column is too narrow; the days share a CSS subgrid, so their bars stay level either way.
  - **Shared views:** Moon Phase, Daily Quote, Birds Nearby and Almanac are shared views in `components/widgets/views/` (`MoonPhaseView`, `DailyQuoteView`, `BirdSightingsView`, `AlmanacView`) that the dashboard widgets wrap with loading and polling and the frame renders directly with a `lines` budget. They size off `type-*`/`icon-*` tokens and em units, so the frame's larger tokens scale them; the frame route sets `--stroke: 3px` and restyles their `.meter` bar as an outlined pure-ink bar. Today's Arc reuses `DayArcWidget`.
  - **Frame-only designs** in `components/frame/widgets/`: Today, Coming Up, Week Ahead and Countdowns (the dashboard versions are interactive); Last Played (the latest Spotify track with its album art, when it played, and this month's top artist — the dashboard has live now-playing instead); and Photo (`FramePhoto` — Daily's photo of the day from `FramePhotoStore`, filling its slot or a fixed 6-line band in the free columns, with the Unsplash credit or the upload's caption under it; ordered-dithered with the rest of Daily). They share their selection logic through `lib/frame/agenda.ts` (e.g. both countdown widgets use `upcomingCountdowns`).
  - **Left out on purpose:** live departures, now-playing and live scores go stale between scheduled refreshes. Scheduled Departures (`FrameTimetable`) prints the timetable instead, Last Played stands in for now-playing, and Last Result & Next Game (`FrameSports.svelte`) shows a game in progress as "Playing now" with no score.
  - **Portrait:** the free columns stay side by side at `split`% (about 500px each at an even split; Coming Up's rail moves the day and time above each title when its column is under 640px, and the countdown stamps fit fewer per row), and the masthead keeps the edition line and weekday under the date block, beside the sun path.
- **Layout templates** (`constants/frameTemplates.ts`): the widget area as a fixed arrangement of sized slots, the model of TRMNL's mashups and iOS widget families. `frameTemplates` lists each template's slot sizes — S (about a quarter of the area), M (a half) or L (all of it) — and its `grid-template-areas` per orientation: `full` (L), `halves` (M M, stacked in portrait), `feature` (M beside S over S), `banner` (M over S S) and `quad` (four S); `columns` has no slots and keeps the free columns. `frameWidgetSizes` lists the sizes each widget is designed for (a `Record` over every frame widget id, so a new widget must declare them); a widget only goes in a slot of one of its sizes (`fitsSlot`, `widgetsForSize`), so every combination is one that was designed. Every widget takes S, M and L except Week Ahead (M/L — seven day rows don't read in a quarter). Slots are saved by position with `''` for an empty one; `normalizeSlots` pads or trims to the template and empties unknown, repeated or wrong-size ids, and `moveToTemplate` carries the placed widgets to a newly picked template, pickiest (fewest sizes) first. FrameDaily lays the slots on a grid of `minmax(0,1fr)` tracks, so a slot's size comes from the template, never its content. Each slot measures its own height for a line budget (`slotLines`: the slot's lines less the kicker), and its body under the kicker is a CSS size container (`container-type: size`), so widgets size to it with `cqw`/`cqh` units and switch wide/tall arrangements with `@container (aspect-ratio …)` rules.
  - **Size variants:** every widget aims to fill its slot, in S, M and L and in both orientations. A list widget keeps its design and fits more items (Today steps its type and boxes up in L); a slot over 1.8× as wide as tall flows Coming Up, Week Ahead, Birds Nearby, Last Result & Next Game, Scheduled Departures and Today's Arc's moments into two columns. Others change shape, routed to slot designs in `components/frame/widgets/` in every slot size (the free columns keep the compact designs): Coming Up → `FrameAgenda` in M and L (days under display-face headings, today's in `--accent`, times in a margin; `fitAgenda()` in `lib/frame/agenda.ts` starts a day only if its heading and one row fit), Today's Arc → `FrameArc` (the ribbon over the day's moments — sunrise, golden hours, solar noon and sunset among the day's timed events and tasks, `dayMoments()` in `lib/frame/sky.ts` and `todayMarks()` in `lib/frame/agenda.ts`), Moon Phase → `FrameMoon` (the disc sized to the slot, the name beside it or below in a tall slot; M and L add the next four major phases from the Almanac's `moon.upcoming`, beside the moon in a banner-shaped slot, left out of a tall M), Daily Quote → `FrameQuote` (fitted with `FitText`), Countdowns → a poster of the soonest (its day count fitted to the slot in `--accent`, the rest beside or below — a dotted-leader list in S and M, stamps in L), Headlines → a display-face lead over (or, in a wide slot, beside) the rest in M and L, and in an S too short to list two stories. Last Played's album art grows to the slot in every size: beside the text up to the slot's height and half its width, or above the text at the slot's full width when that makes it larger. Moon Phase and Daily Quote's dashboard views stay as they were; the slot designs are frame-only.
  - **`FitZoom`** (`components/frame/FitZoom.svelte`) grows a slot's whole content a little with CSS `zoom` (up to `max`, 1.4× by default — it takes up slack, it doesn't make a poster of a short list) when the list runs out before the slot does — Almanac, Birds Nearby, Last Result & Next Game, Scheduled Departures, Week Ahead in a narrower slot, Today's Arc and S Headlines. It never shrinks, and stops before it hides more `truncate`/`line-clamp` text than the content's own size does, measured on the text's laid-out box (a `Range`), since under `zoom` Chromium's `scrollWidth` stops reporting the overflow. It refits when the content changes (`MutationObserver`), the slot resizes and fonts load. Content sized in container units or with `FitText` already fills its slot and isn't wrapped.
  - **`FitText`** (`components/frame/FitText.svelte`) fits its content to its box with `fitFontSize()` (as Note mode does), between a `min` and `max` in reference px scaled by `--frame-scale`, refitting on resize and after `document.fonts.ready`.
  - **`FrameEmpty`** is the shared empty state: a quiet body line in S slots and the free columns, a centred italic display-face line in M and L so an empty slot reads as designed.
- **Visual language:** one 3px line weight for rules, check boxes, leaders and icon strokes (`setLucideProps({ strokeWidth: 3, absoluteStrokeWidth: true })` in the route); widget kickers (tracked caps led by a `--block` square) instead of underlined headings; large shapes in the pure `--block` ink, which never dithers; tints only in the forecast band; and one texture, `.hatch` (vertical 3px pure-ink lines every 9px). Display numerals use `--display-family` with the frame-only `.type-date` / `.type-hero` / `.type-stamp` sizes. Today is a ledger (dotted leader to the due time), Coming Up a rail (day and time in the margin, a pin per event), Countdowns a row of stamps (the soonest filled with `--accent`).
- **Fitting the space:** In the free columns, FrameDaily measures each column's height in lines of body text (via a hidden probe, so font presets count) and `allocateLines()` in `lib/frame/layout.ts` splits it: every widget pays for its heading and gaps, fixed-height widgets (arc, moon, the countdown stamps, Last Played's album square) take what they need, and the rest is shared evenly — except that Today, Coming Up and Countdowns with nothing to show take a single line, giving their room to the widgets that have content. Each widget trims its list to its share, but always shows its first item, so a list widget has a least it renders (`MIN_LINES`: one team, Departures' caption and first row, one story, Almanac's season block, two quote lines; two lines otherwise). One whose even share falls below that gets its minimum and the others split what's left; when the column can't give every list widget its minimum, the last ones are left out (`hasRoom()`) rather than overrunning the column and clipping the widget below them. As a last resort, a widget clips inside its own box rather than pushing a neighbour off the panel. The frame's helpers are split by job under `lib/frame/`: selection logic (`todayTasks`, `nextEvents`, `weekAhead`, `upcomingCountdowns`) in `agenda.ts`, the masthead's small derivations (`sunProgress`, `weatherSentence`, `forecastBars`, `dayOfYear`) in `sky.ts`, line budgets and the canvas scale in `layout.ts`, the shared settings and the `/frame` URL in `settings.ts`, the check-in line in `status.ts` and Ambient's plate ink in `ink.ts`. They stay in the frontend because they're layout-fitting or local-date choices over data the frame already loads; the services own the data itself.
- Portrait is for a frame hung on its side; the Ambient photo is requested in the matching orientation, and the Display service rotates the capture to the panel's native landscape.
- Type and icon sizes are px tuned for the 1600×1200 13.3" panel, set by overriding the `--font-*` / `--icon-*` tokens on the frame root so reused widgets scale with it. The shared text size (`text_size`, Settings → Frame's Text size slider) multiplies the reading sizes (title down to caption) and icons by `--frame-text` (100–150%, never below the tuned floor), and the display faces (weekday, date, hero, stamp, poster) by `--frame-display-text` — the same value in every mode but Daily, whose masthead and countdown stamps are sized to their rows. `FrameSunPath`'s labels keep the tuned size too, since they sit in the dome's fixed geometry. In Daily, larger text just fits fewer list items — the line budget is measured. Note already fills the panel, so there the text size moves a kept-lines note from its unwrapped size towards its wrapped size in proportion (none at 100%, all the way at 150%), trading unbroken lines for bigger, wrapped text a step at a time. Other panel sizes multiply them by `--frame-scale` (how far the 1600×1200 reference must shrink or grow to fit the panel in both directions — `min(width ÷ 1600, height ÷ 1200)`, from `frameCanvas()` in `lib/frame/settings.ts`), and the root also scales Tailwind's `--spacing`, so padding and gaps keep their proportions; 3px line weights stay fixed so they land on whole pixels. Px thresholds measured in JS (Coming Up's narrow rail, the countdown stamps per row, the Ambient plate inset, the sun path) read the scale via `getFrameScale()`. Transitions and animations are disabled.
- The root's `data-ready` attribute becomes `"true"` once data, fonts, and (ambient) the photo have settled, or after 15 s regardless, so one hung upstream can't stall the frame — screenshot after that. The route loads only what its layout needs (the root layout skips its own loads on `/frame*`) and never polls; the renderer reloads it per frame.
- Ambient mode credits the Unsplash photographer in the corner card, per Unsplash's API guidelines.
- **Settings → Frame** opens on a status bar (`FrameStatusBar`): whether the frame is still checking in, when the panel next redraws, and the last render error. Its Mode card's Now row (`FrameModeSettings`) acts on the frame itself — beside Back to schedule, a **Next photo** button, shown only when `GET /display/mode`'s `next_photo` says it applies (Ambient or Photo, not a pinned photo), moves it on (`POST /display/photo/next`, `nextPhoto` in `ModeStore`) and the panel redraws; the preview asks for the held photo again on `modeStore.photoMoves`. It's kept out of the preview's controls, which are preview-only. Its Daily layout card (`FrameTemplateEditor`) picks a template from numbered thumbnails drawn in the current orientation — Feature on a fresh install, with Custom (the free `columns` layout) last — then a widget per numbered slot from a `Select` that lists only the widgets fitting that slot's size; picking one already placed moves it. The Custom template shows the same Widgets editor as Settings → Dashboard: the shared `WidgetLayoutEditor` — drag between columns, resizable split, locked header/footer strips, a hide button on each placed widget and a Hidden tray of chips that adds one back (disabled while a frame column limit leaves no room). Photo mode's photo picker opens in a sheet from a strip of the picked thumbnails, so it doesn't grow with the upload count. Settings → Dashboard and → Ambient lay their cards out two-up once the content area is 56rem wide (container query), and the theme pickers size their columns to the card, not the screen. A Preview card (`FramePreview`) shows the real `/frame` page scaled down — pinned beside the options when the settings area is at least 56rem wide (container query), scaled to fit the window's height as well as the card's width, with an expand button that opens it full size in a dialog; otherwise opened in that dialog (a sheet on phones) from a floating Preview button and mounted only while open. The preview's own mode (a "Preview" `Select`) and Colour/B&W are preview-only, and a line under them says so — with "Match the frame" — whenever they differ from what the frame shows. Every preview shares its mode, palette, view and photo — the one Display holds for the panel (`GET /display/photo`, asked again after each save lands and every minute), and the frame URL folds into a `Disclosure` under it; the colour theme and the set-once panel size and dithering (with Brightness, Contrast and Saturation sliders for photos whenever Hearth dithers) fold into `Disclosure`s in the Look card (the Ambient card position is in Photos → On the frame); theme, font, text size, palette and photo-adjustment changes are applied to the loaded frame in place, and it only reloads for layout, orientation or mode changes.

#### Kiosk mode

Kiosk mode can be activated in two ways: toggle **Settings → Display → Kiosk mode** (persisted to `localStorage`), or append `?kiosk=1` to the URL (useful for a browser-based wall display such as a tablet or monitor — the e-paper frame doesn't load a URL, it pulls a host-rendered bitmap; see `HARDWARE.md`). Either condition is sufficient. In kiosk mode:

- The desktop navigation header (`Nav.svelte`) is hidden.
- The `DashboardHeader` strip (live clock + date + current weather) is shown above the widget columns.

The persistent setting is the recommended choice for a dedicated wall display. The URL param is useful when the setting cannot be changed (e.g. a shared device or a hardcoded display URL). The standard URL with no param and the setting off shows the nav and hides the dashboard header, which suits regular browser access.

#### Keyboard shortcuts

Shortcuts are bound with [tinykeys](https://github.com/jamiebuilds/tinykeys), whose `$mod` is ⌘ on a Mac and Ctrl elsewhere and whose sequences give the "G then …" chords. `lib/shortcuts.ts` holds the shared `ignore` filters and the list the **?** sheet shows. `KeyboardShortcuts.svelte`, mounted in the root layout (so never on `/frame`, and idle on `/ambient`, where any key exits), handles **G** then **D/C/A/S** to go to the Dashboard, Calendar, Ambient or Settings, which helps in kiosk mode with no nav bar. **?**, or the keyboard button at the end of the desktop nav, opens a sheet listing the shortcuts for the current page. Settings adds **Mod+B** to hide or show the wide-screen sidebar (remembered per browser), **1–7** to jump to a section and **J/K** to step through sections. Single-key shortcuts do nothing while you type in a field (tinykeys' default filter) or while a dialog is open. tinykeys also requires the exact modifiers, so a held Ctrl, Alt or Meta leaves them to the browser.

### State Management

| Store          | File                        | Persisted to    | Responsibility                                                        |
| -------------- | --------------------------- | --------------- | --------------------------------------------------------------------- |
| `theme`        | `ThemeStore.svelte.ts`      | `localStorage`  | Active theme ID; writes `dataset.theme` on change                     |
| `fontTheme`    | `FontThemeStore.svelte.ts`  | `localStorage`  | Active font theme ID; writes `dataset.font` on change                 |
| `fontSize`     | `FontSizeStore.svelte.ts`   | `localStorage`  | User size multiplier (0.9–1.3); sets `--font-user-scale` inline on `<html>` |
| `settings`     | `SettingsStore.svelte.ts`   | `localStorage`  | `/ambient` slideshow cadence (day/night) and motion, RSS article count, kiosk mode |
| `household`    | `HouseholdStore.svelte.ts`  | Server (Display) | RSS feeds and subscribed train stops + per-stop line filters, shared by every browser and the frame (`/display/household`) |
| `homeLocation` | `HomeLocationStore.svelte.ts` | Server (SQLite) | The household's location and time zone — one shared copy in the Display service; Settings → Home loads it and saves the form on Save (the zone defaults to this browser's, unsaved) |
| `modeStore` | `ModeStore.svelte.ts` | Server (SQLite) | The frame's resolved mode, its schedule and override (including the "Show on frame" pinned photo) — Settings → Frame's Mode card and the photo collection's pin switch |
| `photosStore` | `PhotosStore.svelte.ts` | Server (Photos) | The uploaded photos, loaded when a card mounts (`ensurePhotos`; cards mounting together share one request; when the Photos service can't be reached `api.photos.list()` returns null, so the store keeps the last good list and sets `error`, and the cards say they can't reach it, with a retry, rather than showing an empty collection) and shared by Settings → Photos' My photos card, the collection and viewer, and the On the frame card's Photo mode picker; uploads, deletes (which also clear that photo's frame pin) and captions go through it, and a failed delete or caption save leaves the list as it was |
| `frameSettings` | `FrameSettingsStore.svelte.ts` | Server (SQLite) | E-paper frame theme (and the Custom theme's colours), font, orientation, panel size, layout, split, Daily template and slots, Ambient card position, Photo mode's album and card and Countdown mode's countdown, plus the Ambient photo source and categories shared by the frame and `/ambient` — one shared copy in the Display service; Settings → Frame loads it and saves each change (debounced) |
| `tasks`        | `TaskStore.svelte.ts`       | Server (SQLite) | Task list, CRUD operations; `saveError` when a write did not reach the service (shown above the Agenda and the calendar) |
| `calendar`     | `CalendarStore.svelte.ts`   | Server (SQLite) | Calendar items (events + Google Tasks), Google connection status and the calendars subscribed to by link |
| `nowPlaying`   | `SpotifyStore.svelte.ts`    | Server (SQLite) | Spotify now-playing state; polled every 5 s by `NowPlayingWidget`    |
| `lastPlayed`   | `LastPlayedStore.svelte.ts` | Server (SQLite) | Spotify listening history and top artist; loaded once per render by the frame's Last Played card |
| `rssStore`     | `RssFeedStore.svelte.ts`    | Server (SQLite) | RSS article list; refreshed every 30 min by `NewsFeedWidget`          |
| `weatherStore` | `WeatherStore.svelte.ts`    | Server (SQLite) | Current conditions + 7-day forecast; refreshed every 30 min by the dashboard page |
| `dailyQuote`   | `DailyQuoteStore.svelte.ts` | Server (memory) | Daily quote; re-checked hourly by `DailyQuoteWidget`                  |
| `birds`        | `BirdsStore.svelte.ts`      | Server (SQLite) | Nearby bird sightings; refreshed hourly by `BirdsWidget`              |
| `almanac`      | `AlmanacStore.svelte.ts`    | Server (computed) | Season/daylight/frost facts; loaded by `AlmanacWidget` and the frame |
| `trains`       | `TrainsStore.svelte.ts`     | Server (SQLite) | Departures for subscribed stops; refreshed every 60 s by `TrainsWidget` |
| `sportsStore`  | `SportsStore.svelte.ts`     | Server (SQLite) | Followed teams' games; refreshed by `SportsWidget` every 30 s during a game, else every 5 min, and once per render by the frame |
| `kioskStore`   | `KioskStore.svelte.ts`      | URL param       | True when `settings.kioskMode` is on or `?kiosk=1` is in the URL    |

Polled stores keep their last good data when a background refresh fails — the error state only shows when there's nothing to display yet.

### Mixed task/event lists

`api.ts` exports (from `api/calendar.ts`) an `Item` discriminated union shared by `Calendar.svelte`, `DayItemList.svelte` (used by `DayOverflowModal.svelte`), and `UpcomingTasksWidget.svelte`:

```typescript
export type Item =
    | { kind: 'task';  data: Task }
    | { kind: 'event'; data: CalendarItem };
```

### Key utility functions (`utils.ts`)

- `formatTime(time)` — Converts `"HH:MM"` (24h) to `"4PM"` / `"4:30PM"` format
- `eventDays(event)` — Every `"YYYY-MM-DD"` day an event occurs on (the Calendar service's `days`, else its start day); the dashboard Agenda, the calendar grid and the frame's Week Ahead file a multi-day event under each
- `eventTime(event)` / `localClock(time)` — A timed event's start as `"4PM"` / `"4:30PM"`, and any timestamp's local `"HH:MM"`: every view of an event's time goes through them, so a calendar written in another time zone reads the same everywhere (all-day gives `null`)
- `eventDateKey(event)` — Returns `"YYYY-MM-DD"` in local time; slices all-day strings directly to avoid the UTC midnight shift `new Date("YYYY-MM-DD")` causes in negative UTC offset timezones
- `stripHtml(html)` — Strips HTML tags (replacing with a space) and collapses whitespace, for plain-text previews of rich content (e.g. calendar event descriptions)
- `poll(fn, ms)` — Calls `fn` every `ms` and returns the cleanup; widgets do `onMount(() => { loadPromise = load(); return poll(load, ms); })`. `SECOND` / `MINUTE` constants for readable intervals
- `providerLabel(provider)` — Maps a calendar provider key to its display label (e.g. `"google"` → `"Google Calendar"`, `"ics"` → `"Subscribed calendar"`)
- `calendarLabel(item)` — Where a calendar item came from: its `calendar_name` when it has one, else `providerLabel`

### Themes

Eighteen built-in themes are applied via CSS custom properties on `[data-theme]`. The active theme is persisted in `localStorage` via `ThemeStore.svelte.ts` and selected from the `/settings` page.

| Theme        | Style                        |
| ------------ | ----------------------------- |
| `stone`      | Dark warm neutrals            |
| `linen`      | Warm cream light mode         |
| `forest`     | Dark mossy green              |
| `dusk`       | Deep indigo dark mode         |
| `ash`        | Pure monochrome dark          |
| `chalk`      | Pure monochrome light         |
| `terracotta` | Sandy earth tones light mode  |
| `tide`       | Oceanic blue-greens           |
| `slate`      | Cool grey dark mode           |
| `blush`      | Warm pink light mode          |
| `frost`      | Crisp cool whites             |
| `smoke`      | Muted grey dark mode          |
| `sage`       | Soft green light mode         |
| `sky`        | Airy light blue               |
| `plum`       | Deep plum jewel-tone dark mode |
| `olive`      | Muted olive light mode        |
| `amber`      | Warm amber light mode         |
| `ember`      | Dark ember glow                |

Each theme exposes the same semantic token set: `--bg`, `--surface`, `--surface-hi`, `--border`, `--text-1` through `--text-4`, `--done`, `--done-bg`, `--accent`, `--accent-hi`, `--accent-fg`, `--danger` (picker themes only), and `color-scheme`. Components reference tokens only — never hardcoded colors. Hierarchy comes from size, weight and the `--text-1`…`--text-4` steps first. Icons sit one step quieter than the data they label. `--accent` is each picker theme's one chromatic hue, kept sparing: it marks now/today, chosen or active state, primary actions and widget titles, and is never used for errors (`--danger`) or bulk text. `themes.test.ts` holds `--accent` and `--danger` to 4.5:1 on `--bg`, `--surface` and `--surface-hi`, and `--accent-fg` to 4.5:1 on `--accent` and `--accent-hi`.

Themes are defined in two places that must be kept in sync: `apps/frontend/src/themes.css` (CSS variables) and `apps/frontend/src/lib/constants/themes.ts` (switcher metadata).

Contrast floor: in every theme `--text-2` is at least 4.5:1 against `--bg` (readable secondary text) and `--text-3` at least 3:1 (icons and non-text marks only); `--text-4` is decorative. `apps/frontend/src/lib/themes.test.ts` enforces this.

**Frame themes.** `/frame` has its own themes, chosen with `?theme=` (Color mode) and picked in Settings → Frame, which also sets the frame's typeface (`?font=`, any font preset), text size (`?text=`, 100–150%), orientation and panel size (typed, or a preset for the common Inky Impression panels) and shows a live, scaled-down preview of the real `/frame` page plus its URL. They are `[data-theme='epaper-<id>']` blocks in `themes.css` with picker metadata in `constants/frameThemes.ts`, kept out of the dashboard theme picker. Colours are built from the panel's measured Spectra 6 inks, white-balanced so the browser preview looks like the panel:

| Frame theme   | Look                                                      |
| ------------- | --------------------------------------------------------- |
| `almanac`     | Default — black and indigo type, brick red, cream/butter/amber fills |
| `gallery`     | Near-monochrome, like a framed print — colour only in the Day Arc and "now" dot |
| `garden`      | Black type, green rules and blocks, butter and amber fills |
| `coast`       | Indigo on sand (cream/butter), yellow golden hours, no red |
| `harbor`      | Blue and red ink only, no tints (nothing dithered)        |
| `terracotta`  | Black type, amber band, red rules, olive Day Arc          |
| `letterpress` | Black type, red rules and marks, a cream band             |
| `marigold`    | Black type and blocks, a butter band, yellow daylight     |
| `postbox`     | Red blocks and rules, blue type and "now" mark, no tints  |
| `night`       | Dark — white and yellow on black, navy band               |
| `ember`       | Dark — yellow type, red rules and blocks, no fills        |
| `moss`        | Dark — white type, green rules and blocks, yellow "now" mark |
| `lantern`     | Dark — white type, yellow rules and blocks, no fills      |
| `roundtable`  | Dark — white and gold type, red rules and blocks, no fills |

**Custom frame theme.** The theme grid's last card, Custom (`?theme=custom`), opens a builder in Settings → Frame (`FrameThemeBuilder.svelte`). Instead of free colour input, each role offers only what the panel prints cleanly, from `lib/frame/inks.ts`: paper is white or black; type, secondary type, rules, accent and block are pure inks; tint, band and golden hour are any ink or two-ink mix at 25/50/75% (whole 4×4 Bayer levels, mixed in plain sRGB like the renderer — `dither.test.mjs` checks all 45 come back as exactly their two inks). `lib/frame/customTheme.ts` rates each option against the rest of the theme — *prints well*, *use with care* or *avoid*, with a reason: contrast on the paper and fills (type and secondary type judged as the panel prints them, below — type 7:1 / 6:1, secondary 4.5:1 / 4:1; marks 2.5:1 / 1.5:1), and a fill's grain by the L\* gap between its inks (≤15 even, ≤45 a visible texture, more speckles). Avoid options stay hidden unless asked for; "Start from" copies a built-in theme, and flipping the paper swaps what would vanish. The roles are saved as Display's `custom_theme` and expanded into the full token set (`customThemeTokens`, which also picks `--on-block`/`--accent-fg`); `/frame` sets them inline over the `epaper-custom` fallback block (Almanac's colours), and `?colors=` (the nine roles as hex, in order) overrides the saved ones — the preview sends it so the dithered render matches the unsaved draft. Only colours the builder allows are accepted there. B&W follows the paper.

B&W mode (`?palette=bw`; without it `/frame` uses Display's saved palette) ignores the theme's colours: `epaper-bw` (black on white), or `epaper-bw-night` for dark themes. Fills are two-ink mixes close enough in lightness to dither into an even texture rather than speckle (`FRAME_FILLS` in `lib/frame/inks.ts`); text, icons and lines are always a pure ink (`themes.test.ts` enforces both). Type contrast is judged as the panel prints the inks, not as a screen shows them: `PANEL_INKS` in `lib/frame/inks.ts` (the renderer's `PAPER_INKS`, inky's unbalanced palette — paper white is a mid grey, the colours dark and dull) and `panelContrast`. `--text-1` is at least 6:1 and `--text-2` at least 4:1 on `--bg` and `--surface` there, so blue secondary type passes on light paper (4.2:1) but green, and red or green on black, don't. Values people read off the frame — temperatures, times, dates, percentages, day counts — are `--text-1`; `--text-2` carries only words (labels, captions, descriptions) and icons. The Display service's dithering strategy (ordered for Daily, error diffusion for Ambient) is in `HARDWARE.md`. Every frame block also sets `--block` / `--on-block`: the theme's boldest pure ink for large solid shapes (date block, elapsed daylight, today's rail pins) and the ink type takes on it (≥4.5:1, tested). They also set `--arc-night` / `--arc-day` / `--arc-golden` / `--arc-outline`, which `DayArcWidget` reads with fallbacks to the regular tokens, so the ribbon stays solid-coloured on the panel without changing its look elsewhere.

### Font themes

Named typography presets, orthogonal to color themes. Each preset bundles a font family (self-hosted `@fontsource-variable` packages), four semantic weights (`--weight-regular/medium/semibold/bold` — Tailwind's `font-medium/semibold/bold` resolve to these vars via the `@theme` block in `app.css`), and a size multiplier (`--font-scale`, folded into every `--font-*`/`--icon-*` clamp in `app.css`).

Defined in two places (both must be updated together):

1. `apps/frontend/src/fonts.css` — `@fontsource` imports plus one `[data-font="id"] { ... }` block per preset (source of truth for stacks, weights, scale). Selectors stay bare `[data-font]` — `FontThemePicker.svelte` sets `data-font` on its preview buttons so the same blocks style the previews.
2. `apps/frontend/src/lib/constants/fontThemes.ts` — `fontThemes` array (picker metadata only: `id`, `label`, `tag`)

Applied as `data-font` on `<html>` by `FontThemeStore.svelte.ts` (localStorage key `hearth-font`).

Separately, a user size slider in Settings (the shared `SizeSlider`) sets `--font-user-scale` (0.9–1.3) as an inline style on `<html>` via `FontSizeStore.svelte.ts` (localStorage key `hearth-font-size`). `app.css` composes both into `--scale: calc(var(--font-scale) * var(--font-user-scale))`, which every `--font-*`/`--icon-*` clamp multiplies by.

Current font themes: `inter` (default), `system`, `nunito`, `source-serif`, `space-grotesk`, `roboto-slab`, `lora`, `manrope`, `fraunces`

### Typography Scale

A fluid type scale is defined in `app.css` using `clamp()`, exposed as `type-display`, `type-title`, `type-subtitle`, `type-body`, `type-label`, `type-caption` utility classes. Icon sizes follow the same pattern: `icon-lg`, `icon-md`, `icon-sm`, `icon-xs`. Components use these classes — never raw Tailwind `text-*` sizes.

## Backend Services

Each domain is a small, self-contained **ASP.NET Core (.NET 11) Minimal API** service. The nine that store anything are backed by **SQLite**; Almanac, Quote, History and Photos are stateless (in-memory cache at most).

| Service    | Port | Status      | Responsibility                                                       |
| ---------- | ---- | ----------- | ---------------------------------------------------------------------|
| `tasks`    | 8081 | Implemented | Task CRUD with due dates, recurrence, and countdown events           |
| `weather`  | 8082 | Implemented | Polls Open-Meteo, caches current + forecast                          |
| `spotify`  | 8083 | Implemented | Spotify OAuth + now-playing                                          |
| `photos`   | 8084 | Implemented | Fetches Unsplash photos and public-domain museum art (Art Institute of Chicago, Cleveland Museum of Art), caches batches for 24 hours (in memory); museum images kept on disk |
| `rss`      | 8085 | Implemented | Fetches RSS/Atom feed articles, caches for 30 minutes; the frame's hourly Headlines |
| `quote`    | 8086 | Implemented | Fetches daily quote from ZenQuotes, caches until next day            |
| `history`  | 8095 | Implemented | Wikipedia's "On this day" events for the household's date, cached until local midnight |
| `calendar` | 8087 | Implemented | Google Calendar + Google Tasks (OAuth) and calendars subscribed to by ICS link (Apple Calendar), aggregated |
| `birds`    | 8088 | Implemented | Nearby eBird sightings, cached for 60 minutes                        |
| `almanac`  | 8089 | Implemented | Season/daylight/frost facts, computed locally (no external API, no DB) |
| `display`  | 8090 | Partial     | Shared e-paper frame settings, the dithered frame preview and the scheduled panel render at `GET /display/frame` (via the `renderer` sidecar); the Color ↔ B&W palette (`/display/palette`); presence endpoints are planned (`HARDWARE.md`) |
| `trains`   | 8091 | Implemented | Transitland departures for subscribed stops, cached for 45 seconds; the frame's hourly timetable |
| `sports`   | 8094 | Implemented | Followed teams' live games, results and fixtures from ESPN, cached for 30 seconds while live |

**Why .NET 11:** Required constraint. ASP.NET Core Minimal APIs provide a clean, low-ceremony HTTP layer that maps well to small single-domain services.

**Why SQLite:** Zero external dependencies, single-file persistence, more than sufficient at this scale. One database file per service at `$DB_PATH` (defaults to `<service>.db`). The SQLite dependency (`Microsoft.Data.Sqlite`) is isolated to the `Data` shared library — individual service projects depend only on the `Data.Abstractions` interface, keeping them portable and testable.

## Shared Libraries

Three shared projects live under `apps/services/` and are referenced by service projects via `ProjectReference`. They are not deployed independently — they compile into each service that uses them.

| Project             | Responsibility                                                                                                                  |
| ------------------- | ------------------------------------------------------------------------------------------------------------------------------- |
| `Data.Abstractions` | `IDatabase` interface (`NonQuery`, `Query`, `QueryOne`, `NonQueryBatch` — one statement run for many parameter sets in a single transaction — and `InTransaction(work)` — several statements on one connection that all land or none do; `work` uses the `IDatabase` it is handed, not the outer one) and `DbCommandExtensions`; depends only on `System.Data.Common` (BCL) — no SQLite or other NuGet packages |
| `Data`              | `Database` — the concrete SQLite implementation of `IDatabase` — plus `AddSqliteDatabase(key, defaultDbFileName)`, an `IServiceCollection` extension that reads `DB_PATH` and registers the keyed singleton, `Database.Migrate(assembly)` and `MigrateSqliteDatabase(key, assembly)` (schema migrations — see below), and `SqliteDistributedCache` / `AddSqliteDistributedCache(key)` — an `IDistributedCache` over that same database, used as FusionCache's L2. The only project that references `Microsoft.Data.Sqlite` and DbUp (`dbup-sqlite`). |
| `ServiceDefaults`   | ASP.NET Core + FusionCache (no SQLite) library referenced by **all 13** services, including the four with no SQLite database (Photos, Quote, History, Almanac). Provides `AddHearthWebDefaults()` (snake_case JSON, and `TimeProvider.System` as the clock every service injects; deliberately no CORS — every service is reached same-origin through Caddy or the Vite proxy, so a cross-origin policy would only let other sites read and change household data), the shared `HearthJson.SnakeCaseLower` options instance, `ConfigRequirement` (`RequireOrFail` / `WarnIfMissing`) for validating required env vars, `AddHearthDataProtection(appName)` for services that need to encrypt values at rest (keys persisted to `<DB_PATH dir>/keys`), `FeedUrlValidator` and `PinnedHttpHandler` for fetching a caller-supplied URL without reaching non-public addresses (Rss's feeds, Calendar's subscription links), `OAuthStateStore` for the CSRF `state` of OAuth sign-ins in flight (10-minute, single-use, expired entries swept on each new one — Spotify and Calendar), `AddHearthCache()` (FusionCache — see below), `AddHearthHomeLocation()` (the shared home location — see below), and the health checks behind Settings → Diagnostics (`MapHearthHealth` — see below). |

Service projects follow this pattern:

- Reference `Data.Abstractions` for the `IDatabase` type used in stores and handlers
- Reference `Data` for the 9 SQLite-backed services, calling `services.AddSqliteDatabase("key", "service.db")` once in `ServiceCollectionExtensions.cs`
- Reference `ServiceDefaults` and call `services.AddHearthWebDefaults()` once in `ServiceCollectionExtensions.cs`, add the service's health checks with `services.AddHealthChecks()…`, and call `app.MapHearthHealth("<prefix>")` in `WebApplicationExtensions.cs`
- Never reference `Microsoft.Data.Sqlite` directly
- Keep the schema in `Migrations/NNNN_<what>.sql` scripts embedded in the service (`<EmbeddedResource Include="Migrations\*.sql" />`) and run them at startup with `app.Services.MigrateSqliteDatabase("key", typeof(<a store>).Assembly)`

### Schema migrations

[DbUp](https://dbup.github.io/) runs each database's scripts: `Database.Migrate` runs, in name order, every embedded `Migrations/*.sql` script its journal (a `SchemaVersions` table in the same file) hasn't recorded, each in its own transaction, and throws if one fails, so a service never starts on a half-migrated database. A change to the schema is a new script — `0002_add_x.sql` — never an edit to one that has run. `MigrateSqliteDatabase` migrates the keyed `IDatabase` the service resolves, so an endpoint test's `TempDatabase` is the one migrated, and store tests call `TempDatabase.Migrate<TStore>()`.

Each service's `0001_baseline.sql` is the schema as it stood when migrations moved to DbUp, written with `IF NOT EXISTS` and in the column order the old `ALTER TABLE`s left, so a database from before then (with an empty journal) is taken as it is. Its last statements select the columns those `ALTER`s added: a database older than that fails there ("no such column") instead of running without them — the service stops at startup with the error in its log. To bring one up to date, start it once on the last build before DbUp, whose `Migrate()` methods added the columns: on a deployed host, set `HEARTH_TAG=sha-<short hash of the commit before the one that added DbUp>` in `infra/.env`, run `infra/deploy/update.sh`, then remove the line and run it again. Going back the other way is safe by the old code's design: its `CREATE TABLE IF NOT EXISTS` and caught duplicate-column `ALTER`s run over a migrated database and ignore `SchemaVersions`. `SqliteDistributedCache` creates its own `distributed_cache` table, outside the migrations.

JSON responses use `JsonNamingPolicy.SnakeCaseLower` (via `HearthJson.SnakeCaseLower` / `AddHearthWebDefaults()`) so property names match frontend conventions (e.g. `created_at`, `due_date`).

### Upstream response caching (FusionCache)

Services that proxy a third-party API with a simple "fetch, cache, serve" shape — Weather, Birds, Trains, Quote, Rss, Sports, Spotify, Calendar, History, Photos, Display and Almanac — cache through [FusionCache](https://github.com/ZiggyCreatures/FusionCache) (`IFusionCache.GetOrSetAsync`) instead of hand-written cache tables. `ServiceDefaults.AddHearthCache()` registers it with:

- **Fail-safe** on: when a refresh fails, the last good value keeps being served (up to the entry's `FailSafeMaxDuration`) instead of an error. Endpoints only return `502` when nothing was ever cached.
- **SQLite L2** when the service registered one via `AddSqliteDistributedCache(key)` (a `distributed_cache` table in the service's own `DB_PATH` file), so cached values survive container restarts. Without one (Quote, History, Photos, Display, Almanac, Spotify), the cache is memory-only and doesn't survive a restart. Expired rows are purged on a write at most every 10 minutes. `Database` opens every file in WAL mode, so reads don't wait on a write.
- `HearthJson.SnakeCaseLower` serialization for the L2 payloads.

Each service sets its own `FusionCacheEntryOptions` (duration + fail-safe window) next to its endpoint, plus `FactorySoftTimeout = HearthCache.SoftTimeout` (1 s) and `EagerRefreshThreshold = HearthCache.EagerRefresh` (0.9). These go on every entry because FusionCache's default entry options don't apply to a call that passes its own. Together they mean an expired entry never holds a request up: a hit in the last 10% of the duration refreshes in the background, and a refresh slower than a second serves the stale value while it finishes in the background. Calendar keeps its own relational SQLite cache for Google's items (its subscribed calendars go through FusionCache).

Upstream failures, timeouts included:

- The third-party API clients — Weather, Birds, Trains, Quote, History, Sports, Photos (Unsplash), Spotify and Display's geocoder — have a 10 s `Timeout` rather than .NET's 100 s default, so a hung upstream fails fast. Feeds (15 s), the home-location read (3 s) and the renderer (110 s) keep their own.
- An endpoint reads through `Upstream.GetOr502Async(fetch, logger, source, error, ct)` (ServiceDefaults): it runs the `GetOrSetAsync`, and when that throws — the upstream failed with nothing cached — logs it once and answers `502 { error }`. Fetchers throw rather than log and return null, so a failure is logged once.
- An `HttpClient` timeout throws a `TaskCanceledException` while the request's own token is not cancelled, so a catch that only skips cancellation filters on `ex is not OperationCanceledException || !ct.IsCancellationRequested` — `when (ex is not OperationCanceledException)` alone lets a timeout escape as a `500`. Only the client going away propagates.
- Where one part's failure must not fail the whole response — a Trains stop, a Sports feed, Weather's air quality — that part has its own catch with the same filter.

### Home location and time zone

The household's location (`latitude`, `longitude`, optional `name`), IANA `time_zone` and weather `units` (`imperial` or `metric`) are set in Settings → Home and stored once, by the Display service (`GET`/`PUT /display/home`). `ServiceDefaults` holds the shared `HomeSettings` record and `HomeLocationClient`, which Weather, Birds, Almanac and Photos register with `AddHearthHomeLocation()` (it needs `AddHearthCache()`):

- `GetAsync()` reads `DISPLAY_URL/display/home` (3 s timeout), cached through FusionCache for 1 minute with fail-safe, so a saved change reaches every service within a minute and a restarting Display keeps the last answer.
- It merges in the env-var fallbacks: saved coordinates, else `LATITUDE`/`LONGITUDE`; saved zone, else `TZ`. A Display that's unset (`204`), unreachable with nothing cached, or not configured (no `DISPLAY_URL`) leaves just the env vars — so installs configured through `.env` keep working.
- Weather and Birds key their upstream caches by coordinates (and Birds by radius), so a new location doesn't serve the old place's data.

Display passes the saved zone to the renderer as `tz=` on each preview, so the frame's date and clock render in it; the renderer's own `TZ` is the fallback.

### Required env var validation

Endpoints that depend on config (API keys, coordinates, OAuth secrets) validate with `ConfigRequirement`:

- `config.RequireOrFail(logger, respond, "VAR1", "VAR2")` — logs the missing vars, and if any are missing, returns the `IResult` built by the caller's `respond` factory (each service keeps its own response shape — e.g. Weather/Birds/Spotify/Trains return `Results.Json(new { error = ... }, statusCode: 503)`, Calendar returns `Results.Problem(...)`)
- `config.WarnIfMissing(logger, message, "VAR1", "VAR2")` — logs only, never fails the request; used by Almanac, where missing coordinates degrade the response (`daylight: null`) rather than failing it

### Health checks (Settings → Diagnostics)

Every service answers `GET /<prefix>/health` (`app.MapHearthHealth(prefix)`) with ASP.NET Core's built-in health checks, written as snake_case JSON: `{ status, checks: [{ name, status, description }] }`, where a status is `healthy`, `degraded` or `unhealthy`. It is always `200` — a service that answers with a problem is different from one that doesn't answer, which the page shows as Not responding. `AddHearthWebDefaults()` registers an empty set; each service adds what matters to it in `ServiceCollectionExtensions.cs` with the `IHealthChecksBuilder` extensions in `ServiceDefaults/HearthHealth.cs`:

- `AddDatabase(key)` — `SELECT 1` against the keyed `IDatabase`; Unhealthy when it fails.
- `AddRequiredConfig("VAR", …)` — Degraded, naming the unset env vars (never their values). Integrations are optional, so a household that never set up trains sees a warning, not a failure.
- `AddHomeLocation()` — Degraded when neither Settings → Home nor the env vars give coordinates (Weather, Birds, Almanac).
- `upstream` — added by `AddHearthCache()`: `UpstreamFailures` listens to FusionCache's factory error/success events and is Degraded while a key's refresh has failed and not succeeded since (within the last hour), naming the source by the key's prefix (`weather`, `birds`, …). A key ending in an hour or a day (`timetable:{stop}:{yyyyMMddHH}`, `onthisday:{yyyy-MM-dd}`) counts as the same fetch as the next period's, so its failure clears when that key succeeds. Fail-safe hides these from the widgets, so this is where a dead API key or an outage shows.
- Display's `frame` check (`FrameHealthCheck`) — when the panel last rendered and the frame last checked in; Degraded while the last render failed.

The frontend lists the services in `lib/constants/services.ts`, fetches each report through `api.health.service(id)` every 30 seconds, and turns it into a row with `summarizeHealth()` in `lib/diagnostics.ts`: Running, Not set up (only `config` is degraded — shown muted and left out of the "need attention" count, since integrations are optional), Needs attention, Not working, or Not responding. Calendar's health route needs its own Caddy and Vite proxy entry, because `/calendar` is a frontend page.

The same endpoints drive Docker's container health checks, so `docker ps` and Dozzle show healthy or unhealthy per service. The images are chiseled (no shell, `curl` or `wget`), so each service binary is its own probe: Compose runs `/app/service --health /<prefix>/health`, and `HealthProbe.ExitIfProbe(args)` — the first line of every `Program.cs` — calls the endpoint on the container's own port (`ASPNETCORE_HTTP_PORTS`) and exits 0 for healthy or degraded, 1 for unhealthy or no answer, printing the problems for `docker inspect`. Degraded counts as healthy, so an integration that isn't set up never marks a container unhealthy. The timing is the shared `x-probe` block in `infra/docker-compose.yml` (every 60 s, 2 s while starting). Dozzle uses its own `/dozzle healthcheck`. Nothing `depends_on` these health states, so a failing service never holds up Caddy.

### Logs (Dozzle)

The `dozzle` container ([Dozzle](https://dozzle.dev), `amir20/dozzle`) streams live, searchable logs for every container on the host at `/logs` (`DOZZLE_BASE=/logs`; Caddy's `handle /logs*` keeps the prefix). It reads Docker through `docker-proxy` ([docker-socket-proxy](https://github.com/Tecnativa/docker-socket-proxy), `DOCKER_HOST=tcp://docker-proxy:2375`), never the socket itself: a `:ro` mount of the socket still exposes the whole Docker API, so whoever holds it is root on the host. The proxy, in the same `logs` profile with a read-only root filesystem and only on an internal `docker-api` network that Dozzle alone joins, answers only `GET`s for containers (their logs and stats), events and host info, and refuses every write — so even a compromised Dozzle can't start or change containers. Dozzle also has container actions and shells off (its defaults). So it's **opt-in**: the service is in the `logs` Compose profile, and only runs when `infra/.env` sets `COMPOSE_PROFILES=logs`. Compose reads that itself, so `docker compose up` and `infra/deploy/update.sh` need no flag. The health checks stay on regardless — they cost nothing until asked and expose no logs. Settings → Diagnostics' Logs card (`LogsSettings.svelte`) asks `api.logs.running()` whether `/logs/` answers (Caddy 502s when Dozzle isn't running) and shows Open logs, or how to turn them on. Hearth has no login of its own, so Dozzle uses its simple file auth (`DOZZLE_AUTH_PROVIDER=simple`): `infra/dozzle/users.yml` holds a bcrypt hash, written by `infra/deploy/dozzle-user.sh <name>`, which prompts for the password. The `infra/dozzle/` folder is bind-mounted as `/data` (Dozzle saves user settings there too) and gitignored apart from `.gitkeep`. Nothing depends on Dozzle, so without a login only `/logs` is down. The frame's Raspberry Pi is a separate machine: its client's logs stay in its own journal (`journalctl`).

## Tasks Service

The `tasks` service handles full CRUD for household tasks with optional due dates, times, recurrence, and countdown events.

### Endpoints

| Method   | Path          | Description                                                                                 |
| -------- | ------------- | --------------------------------------------------------------------------------------------|
| `GET`    | `/tasks`      | List tasks: done tasks due within the last year + undone tasks due within 1 year + every task with no due date |
| `POST`   | `/tasks`      | Create a task; pre-generates all recurring instances up to 1 year ahead, in one transaction |
| `PUT`    | `/tasks/{id}` | Replace done status, title, due date, due time, description, and assignee — a null clears it |
| `DELETE` | `/tasks/{id}` | Delete a task; `?series=true` deletes it and every later instance of its recurring series   |

`POST` and `PUT` answer `400 { error }` with the reason (`TaskValidation`): a title is required (at most 200 characters; description 2000, assignee 100) and `due_time` is `HH:mm`. On `POST`, `recurrence_unit` is `day`, `week` or `month` and needs a due date, `recurrence_interval` is 1–365, `recurrence_days` (weekly only) lists `Mon`–`Sun` each once, `recurrence_end_date` isn't before the due date, and a countdown can't repeat.

### Recurrence Model

Recurring tasks use a **pre-generation** approach: when a task with a recurrence rule is created, all instances up to one year ahead are inserted as individual rows at creation time. Each instance row stores the full recurrence definition and shares a `series_id` (equal to the `id` of the first instance in the series).

| Field                 | Type                             | Description                                                                             |
| --------------------- | --------------------------------- | ----------------------------------------------------------------------------------------|
| `recurrence_unit`     | `"day"` \| `"week"` \| `"month"` | Interval unit                                                                           |
| `recurrence_interval` | integer                          | Number of units between occurrences                                                     |
| `recurrence_days`     | comma-separated string           | Weekday names for weekly rules (e.g. `"Mon,Wed,Fri"`)                                   |
| `recurrence_end_date` | datetime                         | Optional last date for the series; no instances are generated beyond this date          |
| `series_id`           | integer                          | Groups instances; equals the `id` of the first instance; `NULL` for non-recurring tasks |

**Rolling horizon:** `GET /tasks` lazily extends any series that still has an undone instance and whose last row (done or not) falls within 30 days, generating new rows after that last row up to `recurrence_end_date` (or 1 year if no end date is set). Growing from the last row means a day before it — done, or deleted — is never generated again. No background job is required.

**Repairs on start:** `TaskStore.RepairSeries()` runs after the migrations on every start: it gives legacy recurring rows a `series_id`, copies a series' end date and countdown flag onto instances made before they carried them, drops undone instances past the end, and drops a second undone instance of a day a series already has (keeping a done one, else the oldest).

**Marking done:** Marking an instance done simply sets `done = 1` on that row. Future instances already exist and remain unaffected.

**Deleting a series:** `DELETE /tasks/{id}?series=true` ("All future") deletes the given task and every row of its `series_id` due on or after it, keeping earlier instances as history, then sets the series' `recurrence_end_date` to the day before so the horizon extension doesn't regrow it — both in one transaction (`IDatabase.InTransaction`).

**Deleting one instance:** `DELETE /tasks/{id}` ("Just this") removes that row only. Deleting an earlier row needs nothing more. Deleting the series' last row (done or not) would let the extension grow back over its day, so in the same transaction the series' next occurrence is added first, or — when it would fall after `recurrence_end_date` — the end date moves to the day before the deleted one, which no remaining row is after. An open-ended series' end date is never touched; deleting its only undone instance (when it is the last row) leaves the next occurrence in its place, so the series goes on. A series with nothing undone left stays dormant: deleting its done last row adds nothing.

**Supported intervals:**

| UI label  | `recurrence_unit` | `recurrence_interval` |
| --------- | ------------------ | ---------------------- |
| Daily     | `day`               | 1                       |
| Weekly    | `week`              | 1                       |
| Bi-weekly | `week`              | 2                       |
| Monthly   | `month`             | 1                       |
| Yearly    | `month`             | 12                      |

Weekly recurrences may additionally specify `recurrence_days` (e.g. `"Mon,Wed,Fri"`) to pin to specific weekdays; with an interval above 1 those days repeat every that many weeks (Monday to Sunday). The task form only offers days for plain Weekly.

A monthly (or yearly) series keeps to the day of the month it started on, clamped to shorter months: one starting on the 31st falls on Feb 28, Mar 31, Apr 30. The horizon extension reads that day from the series' first instance (or, once that row is deleted, the latest day any instance has), not from the tail it extends.

### Countdown Events

Tasks with `is_countdown = 1` are one-off events tracked by time remaining rather than completion. They appear in a dedicated **Countdowns** widget on the dashboard page showing the 5 nearest upcoming events sorted by days remaining, and are filtered out of the main upcoming-tasks list.

The `is_countdown` flag is set at creation time and cannot be changed after the fact. Countdown tasks and recurrence are mutually exclusive — the UI hides repeat options when "Event countdown" is checked.

## Moon Phase Widget

The phase comes from the Almanac service (`moon` in `GET /almanac`, see Almanac Service); the frontend only draws it. `MoonPhaseWidget.svelte` loads and polls the almanac hourly and wraps the shared `MoonPhaseView`, which renders the lit side as an SVG path (`moonPath()` in `lib/moon.ts`), the phase name, illumination percentage, and days until the next major phase (new, first quarter, full, last quarter).

### Environment variables

| Variable                | Default    | Description                      |
| ------------------------ | ---------- | ---------------------------------|
| `DB_PATH`               | `tasks.db` | Path to the SQLite database file |
| `ASPNETCORE_HTTP_PORTS` | —          | Set to `8081` in Docker          |

## Weather Service

The `weather` service fetches current conditions and a 7-day forecast from [Open-Meteo](https://open-meteo.com/) (no API key required) and caches the result (one `WeatherSnapshot` entry: current + forecast) via FusionCache for 30 minutes, falling back to the last good snapshot for up to 6 hours if Open-Meteo is down.

### Endpoints

| Method | Path                | Description                                     |
| ------ | -------------------- | ------------------------------------------------|
| `GET`  | `/weather/current`  | Returns current conditions; uses cache if fresh |
| `GET`  | `/weather/forecast` | Returns 7-day forecast; uses cache if fresh     |
| `GET`  | `/weather/alerts`   | `WeatherAlert[]` picked from the same snapshot, most pressing first |
| `GET`  | `/weather/hourly`   | `HourlyWeather[]`: the next 24 hours from the current one, from the same snapshot |

All four endpoints return `503` with `{ "error": "location not configured" }` when there's no home location — none saved in Settings → Home and no `LATITUDE`/`LONGITUDE` — and log a `LogError`. The snapshot is cached per location and units (`weather:v4:<imperial|metric>:<lat>,<lon>`; `v4` sets apart snapshots from before rain and snow amounts).

Temperatures and wind come in the household's units (`units` in Settings → Home, read through `HomeLocationClient`; imperial until one is chosen): `/weather/current` has `temperature` in `temperature_unit` (`F` or `C`) and `wind_speed` in `wind_unit` (`mph` or `km/h`), and each forecast day's `temp_max` / `temp_min` use the same temperature unit. Rain and snow amounts follow too: `precipitation_unit` (`in` or `mm`) and `snowfall_unit` (`in` or `cm`) on `/weather/current` — imperial asks Open-Meteo for `precipitation_unit=inch`, which puts snow in inches as well, while metric keeps its default millimetres and centimetres. Open-Meteo converts (`WeatherUnits.Query`), so nothing in Hearth does.

The forecast endpoint returns a `ForecastDay[]` where each day includes `sunrise` and `sunset` as ISO strings. `WeatherWidget.svelte` displays today's sunrise/sunset from `forecast[0]`.

`/weather/current` also returns nullable `uv_index` (from the same forecast call) and `us_aqi` (US Air Quality Index, fetched in parallel from Open-Meteo's separate keyless endpoint at `air-quality-api.open-meteo.com`). An air-quality fetch failure degrades to `null` rather than failing the request; both values are cached in the same snapshot under the same 30-minute TTL. `WeatherWidget.svelte` hides the UV/AQI metrics when they are `null`, and shows when the snapshot was fetched (`fetched_at`) as an "Updated" caption beside the current temperature.

Each forecast day also carries `uv_index_max` (the day's peak, from Open-Meteo's daily `uv_index_max`; `null` where Open-Meteo has a gap). Readings come with plain-language bands from `WeatherCategories`: `uv_category` and `aqi_category` on `/weather/current`, `uv_max_category` on each forecast day — WHO UV bands (Low ≤2, Moderate ≤5, High ≤7, Very high ≤10, Extreme) on the rounded index, and EPA US AQI bands (Good ≤50 through Hazardous >300). They're computed properties on the records, never stored, so a cached snapshot's category always matches its value. Weather mode's tiles show them; the dashboard widget puts them in the UV/AQI tooltips.

`/weather/current` also has nullable `apparent_temperature` (feels-like, in `temperature_unit`), `humidity` (relative, percent, rounded) and `wind_direction` (degrees the wind blows from), with `wind_compass`, its eight-point name (`WeatherCategories.Compass`, computed like the bands). `/weather/hourly` is Open-Meteo's hourly `temperature_2m`, `weather_code` and `precipitation_probability`, cut by the fetcher to the 24 hours from the current one (`current.time`) and skipping any hour without a temperature, each a local ISO `time`, `temperature`, `weather_code` and nullable `precipitation_chance`. `WeatherStore` loads them with the rest; Weather mode draws them. Both `/weather/current` and each hour carry a nullable `is_day` (Open-Meteo's `is_day`), so `weatherIcon` draws a moon rather than the sun for a clear or partly cloudy night; forecast days are always drawn as day.

Each forecast day also carries `precipitation_chance` — the day's highest hourly chance of rain or snow in percent, from Open-Meteo's daily `precipitation_probability_max`, rounded; `null` where Open-Meteo has a gap. The frame's forecast band and the dashboard widget show it under a day once it's 30% or more (`rainChance` in `lib/frame/sky.ts`), so a dry week adds nothing.

Each forecast day also carries the amounts expected: `precipitation_sum` (rain, showers and melted snow — Open-Meteo's daily `precipitation_sum`) and `snowfall_sum` (snow depth), both nullable, plus `expected`, the two in words from `WeatherAmounts.Expected`: "2 in snow" when there's a tenth of an inch or half a centimetre of snow or more (so a dusting doesn't read as its melted total), else "0.3 in" or "4 mm" of rain from 0.05 in or 1 mm, else null — inches to the tenth (snow whole from an inch up), millimetres and centimetres whole. It's worked out in the fetcher and cached with the snapshot, whose key includes the units. The frame's forecast band (Daily and Weather) and the dashboard widget show it beside or under the day's rain chance. Each hour of `/weather/hourly` carries its `precipitation` and `snowfall` too.

`/weather/alerts` returns what's worth a line on a calm screen (`WeatherAlerts.For`), each a `kind` (for its icon) and a `text`, in this order: thunderstorms today (WMO 95–99), freezing rain today, or snow today when its chance is 50% or more (or unknown), saying how much when there's enough to say ("Snow likely today · 3 in expected"); heavy rain today (`rain`: a `precipitation_sum` of an inch or 25 mm or more, when it isn't a snow day); frost tonight (the next day's low at or below 32 °F / 0 °C — the low falls around dawn); heat today (a high of 95 °F / 35 °C or more); wind today (the day's peak sustained wind, Open-Meteo's daily `wind_speed_10m_max` — the forecast's `wind_speed_max` — of 25 mph / 40 km/h or more; the peak rather than the reading now, so it holds between redraws); air quality above US AQI 100, with its category; and a peak UV of 8 or more. Thresholds are in the snapshot's own units, and the alerts are derived on each request rather than cached, so they always match the snapshot. `WeatherStore` loads them with the conditions. The frame shows only the first (`FrameAlert`: its icon and text in pure ink) — leading Daily's forecast band, under the weather sentence in Ambient's plate, and under the sunrise line on Night (Weather mode lists up to two at its top); the dashboard's weather widget lists them all.

### Environment variables

| Variable                | Required | Description                                        |
| ------------------------ | -------- | ---------------------------------------------------|
| `LATITUDE`              | No       | Fallback decimal latitude (e.g. `40.7128`) when none is saved in Settings → Home |
| `LONGITUDE`             | No       | Fallback decimal longitude (e.g. `-74.0060`)       |
| `DISPLAY_URL`           | No       | The Display service, for the saved home location (`http://display:8090` in Compose) |
| `DB_PATH`               | No       | Path to SQLite cache file (default: `weather.db`)  |
| `ASPNETCORE_HTTP_PORTS` | —        | Set to `8082` in Docker                            |

Place these in `apps/services/Weather/.env`. Docker Compose loads the file via `env_file`; for local `dotnet run`, `DotNetEnv` loads the same file before `CreateBuilder`.

## Spotify Service

The `spotify` service handles OAuth 2.0 authorization with Spotify and exposes now-playing data and the listening history behind the frame's Last Played card. It stores a single token row in SQLite — only one Spotify account is linked at a time. Tokens are encrypted at rest (via `ServiceDefaults.AddHearthDataProtection`) before being persisted, and auto-refreshed on each `now-playing` request via `AuthorizationCodeAuthenticator`. A row that fails to decrypt (e.g. written before encryption was introduced) is treated as absent, forcing re-auth. `/spotify/auth` issues its `state` from an `OAuthStateStore`, and `/spotify/callback` rejects one that's unknown, used or expired. When the household declines on Spotify's page (`?error=access_denied`) or the token exchange fails (a client secret that doesn't match), the callback redirects to `/settings?section=connections&spotify_error=<code>` and the Spotify card explains it, like Calendar's `calendar_error`. The login asks for `SpotifyScopes.Required` (currently playing, playback state, recently played, top artists), and the row keeps the scope string Spotify granted (`scope`, carried over when a refresh response omits it). A login saved with fewer — including every one saved before the column existed, where it is NULL — reports `needs_reconnect`, and Settings → Connections shows a Reconnect button.

### Endpoints

| Method   | Path                   | Description                                                                              |
| -------- | ----------------------- | -------------------------------------------------------------------------------------------|
| `GET`    | `/spotify/auth`        | Begins OAuth flow — redirects the browser to Spotify's authorization page               |
| `GET`    | `/spotify/callback`    | OAuth callback — exchanges the code for tokens, saves them, redirects to `FRONTEND_URL`; a refusal or failed exchange redirects to Settings → Connections with `?spotify_error=` |
| `GET`    | `/spotify/now-playing` | Returns the current track, or 204 if nothing is playing, or 401 if unauthenticated       |
| `GET`    | `/spotify/recent`      | Last Played: `{ track: { title, artist, album_name, album_art_url, played_at } \| null, top_artist }` — the latest track in the history (the ≥300px album image) and the top artist over the last ~4 weeks. 204 with neither, 401 unauthenticated, 403 when the login lacks the history scopes, 502 when Spotify can't be reached |
| `GET`    | `/spotify/status`      | Returns `{ authenticated: bool, needs_reconnect: bool }`                                 |
| `DELETE` | `/spotify/auth`        | Clears the stored tokens, effectively disconnecting Spotify                             |

### Environment variables

Stored in `apps/services/Spotify/.env` (loaded by `DotNetEnv`; also referenced via `env_file` in `infra/docker-compose.yml`):

| Variable                 | Required | Description                                                                                                                                        |
| ------------------------- | -------- | ---------------------------------------------------------------------------------------------------------------------------------------------------|
| `SPOTIFY_CLIENT_ID`      | Yes      | Spotify app client ID                                                                                                                              |
| `SPOTIFY_CLIENT_SECRET`  | Yes      | Spotify app client secret                                                                                                                          |
| `SPOTIFY_REDIRECT_URI`   | Yes      | Must match a URI registered in the Spotify app dashboard (e.g. `http://127.0.0.1:8083/spotify/callback`)                                           |
| `FRONTEND_URL`           | No       | URL to redirect to after OAuth completes; defaults to `/` on the service itself — set from `FRONTEND_URL` in `infra/.env` (default `http://localhost`) in Docker |

### Frontend integration

The Now Playing dashboard widget (`widgets/NowPlayingWidget.svelte`, id `now-playing`, movable and hideable like the others) polls `/spotify/now-playing` every 5 seconds while it is shown, via `SpotifyStore.svelte.ts` (`undefined` on a 401, `null` on a 204, the track otherwise, plus `fetchedAt` for when it last answered). It renders a record that turns slowly (24 s a revolution) while playing and stops where it is on pause, with the album art as its label, a play or pause icon, and a progress bar that ticks every second between polls (`trackPosition()` and `formatTrackTime()` in `lib/music.ts`). Nothing playing leaves the record still; no login links to Settings → Connections. Motion stops under `prefers-reduced-motion`. Connecting and disconnecting live in Settings → Connections (`SpotifyConnectionSettings.svelte`).

The frame's Last Played card (`FrameLastPlayed.svelte`, frame-only) reads `/spotify/recent` through `LastPlayedStore.svelte.ts`, whose loader also decodes the album art so the screenshot waits for it; the art is marked `data-dither="diffuse"`, like the Photo widget's photo, so the renderer error-diffuses it inside Daily's ordered dithering. `LastPlayedService` caches the history for an hour and the top artist for 12 hours (fail-safe on; a failed top-artist lookup only drops that line): Display re-renders Daily every 15 minutes and any changed pixel redraws the whole panel, so following every track would flash it through a listening session. `/spotify/callback` and `DELETE /spotify/auth` drop both cache entries. `playedLabel()` in `lib/music.ts` words the time so it stays true until the next render — "this morning", "last night", "Tuesday evening", then a date — never "2 hours ago".

## Photos Service

The `photos` service fetches portrait or landscape photos from the [Unsplash API](https://unsplash.com/developers) and caches a batch of 20 in memory (FusionCache) for 24 hours — memory-only, so a restart refetches. It also serves public-domain paintings and prints from two museums' open-access APIs (source `art`, no key — see "Museum art" below). The frontend `/ambient` route rotates through these photos at a user-configured cadence.

### Endpoints

| Method   | Path                    | Description                                                                                  |
| -------- | ------------------------ | ----------------------------------------------------------------------------------------------|
| `GET`    | `/photos/random`        | Returns one random `PhotoResponse` from cache; refetches if cache is stale or query changed. `exclude=<id,…>` (most recent last) skips those while others are left, then any but the last |
| `GET`    | `/photos/sources`       | Returns the list of available photo source names (`unsplash`, `art`, `local`)                 |
| `GET`    | `/photos/art/{id}.webp` | A museum work's image (`ArtImageCache`): fetched from the museum on first ask, shrunk to at most 2560 px WebP and kept under `DATA_PATH/art`; `404` for an id that isn't a known museum's, `502` when the museum can't supply it |
| `GET`    | `/photos/uploads`       | Returns the list of user-uploaded photos                                                      |
| `POST`   | `/photos/uploads`       | Uploads a photo (multipart/form-data; max 200 MB a request, 25 MB and 40 megapixels decoded a file — a PNG or WebP claiming more is refused before it's decoded, and a batch's files decode one at a time, so an upload can't exhaust a Raspberry Pi's memory). Stored upright (EXIF orientation applied) as WebP, at most 2560 px plus a 400 px thumb |
| `DELETE` | `/photos/uploads/{id}`  | Deletes a user-uploaded photo by ID (and drops it from every group)                           |
| `GET`    | `/photos/groups`        | Lists the photo groups (`id`, `name`, `photo_ids`) — only uploads that still exist             |
| `POST`   | `/photos/groups`        | Creates a group from `{ name, photo_ids }` (name 1–40 characters; at most 50 groups; unknown ids dropped) |
| `PUT`    | `/photos/groups/{id}`   | Replaces a group's name and photos and returns it; `404` if there's no such group             |
| `DELETE` | `/photos/groups/{id}`   | Deletes a group (its photos stay)                                                             |

Photo groups are named sets of uploads ("Winter", "Family", …) that Settings → Frame's Photo mode picker (`PhotoModePicker.svelte`) uses to pick several photos in one tap. They're kept in `groups.json` beside `captions.json` under `DATA_PATH` (`PhotoGroupStore`); both files are written atomically (`JsonFile`), and one that can't be read is set aside as `<name>.bad` rather than stopping the service. Picking a group copies its photos into the frame settings' `photo_ids`; the picker also picks one photo at a time or several (shift-click adds a run), with select all/none.

Query param `query` (default: `nature`) is forwarded to the Unsplash random photo endpoint. The cache is keyed by query — changing categories busts the cache. For `source=art`, `query` is instead a comma-separated list of art category ids.

### Museum art

`source=art` (`Art/ArtPhotoSource`) draws public-domain works from the [Art Institute of Chicago API](https://api.artic.edu/docs/) (`ArtInstituteProvider`: Elasticsearch search over title and subject/term/style tags, `is_public_domain`, a classification filter; it sends an `AIC-User-Agent` header naming Hearth, as the institute asks) and the [Cleveland Museum of Art Open Access API](https://openaccess-api.clevelandart.org/) (`ClevelandProvider`: `q`, `type`, `cc0`, `has_image`). Both need no key, and their data and images are CC0.

- **Categories** (`ArtCategories`, mirrored by the frontend's `ART_CATEGORIES` in `constants/photos.ts` and checked by `ArtCategoriesTests`): landscapes, seascapes, still life, flowers, portraits, impressionism, cityscapes and Japanese prints — each a set of search words, an AIC classification and a Cleveland object type. A pick draws one of the asked-for categories at random (landscapes when none is known).
- **Batch:** per category and orientation (`art:<category>:<orientation>`), each museum's results from a random page (AIC pages of 100, kept under its 10,000-result offset; Cleveland a random `skip`), kept to the works whose shape suits the panel (`Fits`: the long side 1.1–1.8× the short, the panel's way round — so a cover crop loses little and no portrait painting is cut off at the chin), shuffled and cut to 60. Cached 24 hours with a 7-day fail-safe, like Unsplash; a museum that can't be reached is left out of the batch, and only when neither answers does the fetch fail.
- **Response:** `url` is `/photos/art/<id>.webp` and `source` is `art`; the credit is `title` (shortened by `ArtText.ShortTitle`: no series or parentheticals, at most 60 characters), `artist` (the name alone), `date`, `museum` and `source_link` (the work's page there). Unsplash's fields stay null.
- **Images** (`ArtImageCache`): the id is the museum's prefix and image key — `aic-<IIIF image id>`, `cma-<accession number>` — so the image URL (AIC's IIIF server at 1686 px wide, else 843; Cleveland's print JPEG, else web) is rebuilt from the id alone, on a host fixed in code, and only ids matching that shape reach a path or a URL. The image is fetched on first ask (one fetch per id however many wait; the pick starts it in the background so it's usually ready), decoded under the same one-at-a-time gate as uploads (`ImageCodec.Gate`), shrunk to at most 2560 px WebP and kept under `DATA_PATH/art`, with the 200 most recently used kept. Serving them same-origin keeps `/frame`'s photo URL check unchanged, lets the Ambient plate's ink picker read their pixels, and spares the Pi the museums' 3400 px originals.

### Response shape

```json
{
  "id": "abc123",
  "url": "https://images.unsplash.com/...",
  "description": "A misty forest at dawn",
  "photographer_name": "Jane Smith",
  "unsplash_link": "https://unsplash.com/photos/abc123"
}
```

### Caching

| Field      | Value                                                             |
| ----------- | ------------------------------------------------------------------|
| Batch size | 20 photos per fetch                                               |
| TTL        | 24 hours (memory-only: lost on restart)                           |
| Cache key  | Seasonal query and orientation (`unsplash:<query>:<orientation>`) — changing categories or the season fetches a new batch |
| Season     | The query is expanded for the season; the hemisphere comes from the shared home location's latitude (northern when unset) |
| Fallback   | Fail-safe serves the last batch for up to 7 days while Unsplash is down (retrying at most every 5 minutes); `404` when nothing was ever cached |

### Environment variables

Stored in `apps/services/Photos/.env`:

| Variable                | Required | Description                                       |
| ------------------------ | -------- | ---------------------------------------------------|
| `UNSPLASH_ACCESS_KEY`   | Yes      | Unsplash API access key (free tier: 50 req/hr)    |
| `LATITUDE`              | No       | Fallback decimal latitude, for the hemisphere, when none is saved in Settings → Home |
| `DISPLAY_URL`           | No       | The Display service, for the saved home location (`http://display:8090` in Compose) |
| `DATA_PATH`             | No       | Where uploads, `captions.json`, `groups.json` and the museum images (`art/`) live (default: `/data`) |
| `ASPNETCORE_HTTP_PORTS` | —        | Set to `8084` in Docker                            |

### Frontend integration

Ambient photos are chosen once for every display: the **photo sources** (any of Unsplash, museum art and your uploads — `photo_sources`) and their **categories** (`photo_categories` for Unsplash, `art_categories` for art) live in the shared frame settings (`FrameSettingsStore` → Display service), set in Settings → Photos. Settings saved before sources could be several keep the single `photo_source` (`unsplash`, `local` or `both`), which `FrameSettings.Sources` reads while `photo_sources` is empty ("both" as the uploads and Unsplash); the frontend still writes it for an older Display. Every pick is made in the Display service (`FramePhotos`), for the frame's Ambient mode and the browser `/ambient` slideshow alike: `ResolveSource` — an even split between the ticked sources, however many uploads there are, leaving the uploads out when there are none; `Query` — categories joined into the `query` param, `nature` when none; `ArtQuery` — art categories, `landscapes` when none.

`/ambient` (`routes/ambient/+page.svelte`) loads the shared settings, opens on the frame's current Ambient photo (`GET /display/photo?mode=ambient`, so it starts on the picture the panel shows; its own pick if Display has none), then asks Display for a new one on each cadence interval (`GET /display/photo/pick`), sending the ids it has shown this pass so it goes through every upload or photo before one repeats — a pick that holds nothing, so the panel's photo stays. Its playback stays per browser in `SettingsStore`:

- **`cadenceSeconds`** / **`nightCadenceSeconds`** — interval between photo advances (2m … 2hr), optionally slower 10pm–6am
- **`ambientMotion`** — slow Ken Burns pan/zoom

The Unsplash photographer credit is always shown (Unsplash's API guidelines require it); a museum work shows its artist, title, date and museum (`photoCredit` in `lib/photos.ts`, linked to the work's page in `/ambient`; on Ambient's plate the short form without the museum, capped at 60% of the panel's width with an ellipsis, since a long title would otherwise run off a portrait panel — art is public domain, so it may be cut, unlike Unsplash's credit); an upload shows its caption. The frame's photo is held by the Display service (`FramePhotos`, see "Panel render"), so the panel, Settings' preview and `/frame` in a browser show the same one; none of them picks its own.

Photos transition with a 1.5-second crossfade. Clicking anywhere or pressing any key exits back to `/`.

## Quote Service

The `quote` service fetches the daily quote from the ZenQuotes API and caches it in memory (FusionCache, no L2) until the next UTC day.

### Endpoints

| Method | Path     | Description                                                    |
| ------ | -------- | -----------------------------------------------------------------|
| `GET`  | `/quote` | Returns the current day's quote as `{ q: string, a: string }`  |

The quote is held until the household's next local midnight (the zone saved in Settings → Home, read through `HomeLocationClient`; UTC when none is set), so it turns over with the day at home. Past that (or with none cached), the service re-fetches before responding (a re-fetch slower than a second serves the old quote and finishes in the background). On fetch failure, fail-safe returns the last cached quote (up to 24 hours old); if no quote has been fetched since the service started, it returns `502` with `{ "error": "quote fetch failed" }`.

### Caching

| Field  | Value                                          |
| ------ | ------------------------------------------------|
| TTL    | Until the household's next local midnight (`HouseholdDay`) |
| Source | `https://zenquotes.io/api/today`               |

### Environment variables

| Variable                | Required | Description                                      |
| ------------------------ | -------- | ---------------------------------------------------|
| `ASPNETCORE_HTTP_PORTS` | —        | Set to `8086` in Docker                            |
| `DISPLAY_URL`           | No       | The Display service, for the household's time zone (set in Compose); without it `TZ`, else UTC |

### Frontend integration

`DailyQuoteWidget.svelte` loads the quote on mount via `DailyQuoteStore.svelte.ts` and re-checks hourly.

## History Service

The `history` service (port 8095, no database) serves Wikipedia's curated "On this day" events for the household's date, for the frame's On This Day.

### Endpoints

| Method | Path                  | Description |
| ------ | --------------------- | ----------- |
| `GET`  | `/history/onthisday`  | `OnThisDay` — `date` (the household's `yyyy-MM-dd`) and `events`: up to 6 `{ year, text, page_title }` (negative years are BC). `502` with `{ "error": "history fetch failed" }` when nothing could be fetched |

`HistoryFetcher` calls `https://api.wikimedia.org/feed/v1/wikipedia/en/onthisday/selected/{MM}/{DD}` (free, no key) with a generic descriptive `User-Agent`, as Wikimedia asks. Of the editors' picks it keeps six spread evenly across the years, oldest first (`Spread`), so the card reads like an almanac rather than leading with last year's news. "Today" is the date in the Settings → Home time zone (`HomeLocationClient`, else `TZ`, else UTC).

### Caching

| Field  | Value |
| ------ | ----- |
| TTL    | Until the household's next local midnight (`HouseholdDay`), keyed `onthisday:{date}`; fail-safe within the day |
| Source | Wikimedia feed API — content is CC BY-SA, so the widget always shows "From Wikipedia · CC BY-SA" |

### Environment variables

| Variable                | Required | Description |
| ----------------------- | -------- | ----------- |
| `DISPLAY_URL`           | No       | The Display service, for the household's time zone |
| `ASPNETCORE_HTTP_PORTS` | —        | Set to `8095` in Docker |

### Frontend integration

`FrameOnThisDay.svelte` loads through `OnThisDayStore.svelte.ts` (`api.history.onThisDay()`). S slots and the free columns list events year first; M and L lead with the first in the display face (`FitText`), the year in `--accent`, and list a few more below.

## RSS Service

The `rss` service fetches articles from one or more user-configured RSS/Atom feed URLs and caches them per feed with FusionCache (SQLite L2, so the cache survives restarts).

### Endpoints

| Method | Path            | Description                                                                                |
| ------ | ---------------- | ----------------------------------------------------------------------------------------------|
| `GET`  | `/rss/articles` | Accepts one to 50 `url` query params and a `count` (default 10, 1–50); returns a `RssFeedGroup[]`, each feed's newest `count` articles first; `published_at` is ISO 8601 UTC (parsed from RFC 822 or ISO 8601) or null |

Every supplied `url` is validated by `FeedUrlValidator` before any fetch (SSRF protection): only absolute `http`/`https` URLs are accepted, and the host — after DNS resolution when it is not an IP literal — must resolve exclusively to publicly routable addresses. Loopback, RFC 1918 private, link-local (including the `169.254.169.254` cloud metadata IP), CGNAT, multicast, and the IPv6 equivalents (`::1`, `fc00::/7`, `fe80::/10`, IPv4-mapped) are rejected, as is an IPv6 address carrying a disallowed IPv4 one (NAT64 `64:ff9b::/96`, 6to4 `2002::/16`, IPv4-compatible `::a.b.c.d`). A response over 5 MB fails the fetch. Any invalid or disallowed URL causes the endpoint to return `400 Bad Request` with an `error` message.

`GET /rss/headlines` takes the same `url` params (validated the same way) and a `count` (default 8, at most 20) and returns `Headline[]` (`title`, `feed_title`, `published_at` — ISO 8601 UTC or null) for the frame's Headlines. `Headlines.Pick` parses each feed's dates (RFC 822, named zones such as `EST` included, or ISO 8601), sorts newest first and takes from each feed in turn, freshest feed first, so one busy feed can't fill the column. The pick is cached per clock hour (keyed by a hash of the URLs and count) until the top of the next hour, so the panel redraws for news at most hourly even as the feeds update underneath.

Feeds are fetched in parallel (`RssFeeds`, 15 s timeout each). A feed is re-fetched once its 30-minute entry expires (or in the background when it's asked for in the entry's last 3 minutes), by one request at a time however many screens ask. When a refresh fails, fail-safe keeps serving the last good copy for up to a day and retries every 5 minutes; a feed that has never been fetched successfully is left out of the response.

### Caching

| Field  | Value                                            |
| ------ | --------------------------------------------------|
| TTL    | 30 minutes per feed URL; fail-safe up to 1 day   |
| Format | Atom 1.0 (XDocument parsing; RSS 2.0 fallback)   |

### Environment variables

| Variable                | Required | Description                                     |
| ------------------------ | -------- | ---------------------------------------------------|
| `DB_PATH`               | No       | Path to SQLite cache file (default: `rss.db`)   |
| `ASPNETCORE_HTTP_PORTS` | —        | Set to `8085` in Docker                            |

### Frontend integration

`NewsFeedWidget.svelte` loads articles on mount via `RssFeedStore.svelte.ts` (`api.rss.articles()`) and refreshes every 30 minutes. The feed URLs live in the Display service (`HouseholdStore.svelte.ts`, `/display/household`) so the frame sees them too; the article count is per browser (`SettingsStore.svelte.ts`). Both are set in Settings → RSS Feeds. The frame's Headlines (`FrameHeadlines.svelte`, `HeadlinesStore.svelte.ts`) lists them in S slots and the free columns (an S slot too short to list two sets its one story as a lead), and leads with the top story in the display face (`FitText`) in M and L. Clicking an article opens the link in a new tab.

## Calendar Service

The `calendar` service surfaces events and tasks from the start of yesterday (UTC — so the viewer's whole local day is covered) through the next 60 days, from two providers behind an `ICalendarProvider` interface:

- **Google** (`google`) — Google Calendar events (read-only) and Google Tasks (completable via checkbox), over OAuth 2.0.
- **Calendar links** (`ics`) — calendars subscribed to by their iCalendar link: an Apple (iCloud) calendar's public `webcal://` address, or any other `.ics` URL. Read-only, no sign-in, any number of calendars (up to 20), each under its own name.

### Extensibility interface

```csharp
public interface ICalendarProvider
{
    string ProviderKey { get; }          // "google", "ics"
    bool IsConnected { get; }            // sync SQLite row-presence check: a token, or a subscribed calendar
    Task<IEnumerable<CalendarItem>> GetItemsAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
}
```

`/calendar/items` injects `IEnumerable<ICalendarProvider>` and fans out across all connected providers. How a provider is connected (Google's sign-in, callback and task toggle; a pasted link) lives on the concrete class behind its own endpoints, so the interface holds only what the aggregation needs. Adding a provider means implementing `ICalendarProvider` and registering it with `services.AddSingleton<ICalendarProvider>(...)` — and, because `/calendar` is a frontend page, routing its endpoint prefix in both `infra/Caddyfile` and the Vite proxy.

### Endpoints

| Method   | Path                                       | Description                                                              |
| -------- | ------------------------------------------- | ---------------------------------------------------------------------------|
| `GET`    | `/calendar/google/auth`                    | Validate env vars, generate CSRF state, redirect to Google               |
| `GET`    | `/calendar/google/callback`                | Validate state, exchange code for tokens, redirect to frontend. If Google refuses (consent declined, or `invalid_client` for a wrong client secret), logs it and redirects to `/settings?section=connections&calendar_error=<code>`, which the Calendar card explains |
| `GET`    | `/calendar/google/status`                  | `{ authenticated: bool }`                                                 |
| `DELETE` | `/calendar/google/auth`                    | Clear the token and the cached items (disconnect)                        |
| `GET`    | `/calendar/items`                          | Aggregated `CalendarItem[]` from all connected providers (each cached — see Caching), each with `days` — see Item days |
| `POST`   | `/calendar/items/refresh`                  | Makes the next `/calendar/items` ask every provider again (Settings' Refresh button) |
| `PATCH`  | `/calendar/google/tasks/{listId}/{taskId}` | Toggle Google Task completion, invalidate cache                          |
| `GET`    | `/calendar/ics/feeds`                      | The subscribed calendars as `{ id, name, host }[]` — the link itself is never returned |
| `POST`   | `/calendar/ics/feeds`                      | Body `{ name?, url }`. Reads the link once and subscribes (`201` with the feed); `400 { error }` with a reason Settings shows when the link isn't a public http(s) address, can't be read, or isn't a calendar. A blank `name` takes the calendar's own (`X-WR-CALNAME`) |
| `DELETE` | `/calendar/ics/feeds/{id}`                 | Unsubscribe and drop the calendar's cached items (`404` if unknown)      |

### Item days

Each `CalendarItem` carries `start`/`end` as its provider wrote them and `days`: the household-local `"YYYY-MM-DD"` days it occurs on, which the endpoint adds after the providers answer (`CalendarDays.For`, so a provider never works them out itself). A Fri–Sun all-day trip lists all three days (an all-day `end` is exclusive, so the Monday it ends on isn't one), a timed event crossing midnight lists both, one that ends exactly at midnight stops at the day before, and a task lists its due day. The days are read in the household's time zone from `HomeLocationClient` (the home zone saved in Settings, else `TZ`), or in each time's own offset when none is set. `days` is cut to the window the endpoint serves (yesterday UTC through 60 days ahead), which also caps an absurdly long event. The frontend files an item under every day of `eventDays(item)` (`utils.ts`), falling back to its start day if `days` is missing.

### SQLite schema

The tables come from `Calendar/Migrations/` (see Schema migrations); the baseline also drops the `calendar_items_cache` table that held Google's items before FusionCache. `access_token`/`refresh_token` are encrypted at rest (via `ServiceDefaults.AddHearthDataProtection`) before being written — the columns stay `TEXT` but hold protected payloads, not plaintext. A row that fails to decrypt (say, a lost Data Protection key) is treated as absent — `/calendar/google/status` answers `authenticated: false` — forcing re-auth.

```sql
-- One row per provider
CREATE TABLE IF NOT EXISTS calendar_tokens (
    provider      TEXT PRIMARY KEY,
    access_token  TEXT NOT NULL,
    refresh_token TEXT NOT NULL,
    expires_at    TEXT NOT NULL   -- ISO 8601
);

-- Calendars subscribed to by link. `url` is encrypted like the tokens (protector purpose
-- "Calendar.IcsFeeds.v1"): a public share link is all it takes to read the calendar.
-- A row that no longer decrypts is left out of the list.
CREATE TABLE IF NOT EXISTS calendar_ics_feeds (
    id         TEXT PRIMARY KEY,
    name       TEXT NOT NULL,
    url        TEXT NOT NULL,     -- protected payload
    created_at TEXT NOT NULL      -- ISO 8601
);
```

### OAuth details

- Scopes: `calendar.readonly` + `tasks` (write scope required for task toggle)
- `access_type=offline` + `prompt=consent` force a refresh token on every authorization
- Token refresh: manual — checked 30 seconds before expiry using `UserCredential.RefreshTokenAsync`
- If the refresh response omits a refresh token, falls back to the stored value
- `GoogleCredential.FromAccessToken` builds service clients after refresh

### Caching

Google: `GetItemsAsync` fetches Google Calendar events and Google Tasks in parallel, merges them, and holds the result in FusionCache (L2 in `calendar.db`) for 5 minutes under `google:items`. Any failure — an API error, a token that won't refresh — throws, so fail-safe keeps serving the last good copy for up to a day (retrying every minute) and `UpstreamFailures` names `google` in Settings → Diagnostics; with nothing cached, Google contributes no items. Toggling a task (`SetTaskCompletedAsync`) and `POST /calendar/google/refresh` expire the entry, keeping the old copy as the fail-safe; a new sign-in and `DELETE /calendar/google/auth` remove it.

Calendar links: each calendar's expanded items are held by FusionCache (L2 in `calendar.db`) for 15 minutes under `ics:<id>`. A failed refresh keeps serving the last good copy for up to a day, retrying every 5 minutes; a calendar that has never been read successfully contributes nothing and is logged by name (never by link). `POST /calendar/items/refresh` expires the entries without dropping the fail-safe copies.

### Calendar links (ICS)

`IcsCalendarProvider` (`Providers/Ics/`) reads public iCalendar feeds. They are read-only by nature, and an iCloud public link makes that calendar readable by anyone who has it — which is why the link is stored encrypted, never returned by the API and never logged. Private iCloud calendars would need CalDAV with an app-specific password, which Hearth doesn't do.

- **Fetching** (`IcsFetcher`) works like the Rss service's: `webcal://` and `webcals://` are read as `https://`, the host is resolved and checked by `FeedUrlValidator` (every address must be public — no loopback, private, link-local or CGNAT ranges), the request is sent to that pinned address (`PinnedHttpHandler`, so a changed DNS answer can't redirect it) and redirects aren't followed. So a pasted link can't make the service read from the LAN. 15 s timeout, 10 MB cap.
- **Parsing** (`IcsParser`) uses [Ical.Net](https://github.com/ical-org/ical.net), which expands recurring events (`RRULE`, `EXDATE`, `RECURRENCE-ID` overrides) into one item per occurrence inside the items window, starting a month early so an event already under way is included. `STATUS:CANCELLED` events are dropped, a calendar yields at most 2,000 items (a runaway rule can't flood the response), and `URL` becomes `html_link` only when it's http(s).
- **Time zones**: the frontend shows the wall-clock time in an item's `start`, so timed events are written in the household's time zone (`HomeLocationClient` — Settings → Home, else `TZ`): `TZID` and UTC times are converted to it, and floating times (no zone) are taken to be in it. With no home zone, each time keeps its own offset. All-day events are `YYYY-MM-DD` dates with an exclusive end, as Google's are.
- Items carry `provider: "ics"` and the calendar's name in `calendar_name`, which the day list and the event sheet show in place of the provider (`calendarLabel` in `utils.ts`).

### `CalendarItem` record

```csharp
public record CalendarItem(
    string Kind,           // "event" | "task"
    string Id,
    string Title,
    string? Description,
    string? Location,
    string? Start,         // ISO 8601 with offset, "YYYY-MM-DD" for all-day/tasks, null for undated tasks
    string? End,           // null for tasks
    bool IsAllDay,
    string? CalendarName,  // a subscribed calendar's name; null for Google
    string Provider,       // "google" | "ics"
    bool? IsCompleted,     // null for events; true/false for tasks
    string? TaskListId,    // null for events; required for toggle endpoint
    string? HtmlLink       // direct URL to view in provider (event page or tasks.google.com)
);
```

### Environment variables

| Variable                | Required | Description                                                                                |
| ------------------------ | -------- | ---------------------------------------------------------------------------------------------|
| `GOOGLE_CLIENT_ID`      | For Google | Google OAuth client ID                                                                     |
| `GOOGLE_CLIENT_SECRET`  | For Google | Google OAuth client secret                                                                  |
| `GOOGLE_REDIRECT_URI`   | For Google | Must match a URI registered in the Google Cloud Console (e.g. `http://127.0.0.1:8087/calendar/google/callback`) |
| `DB_PATH`               | No       | Path to SQLite cache file (default: `calendar.db`)                                          |
| `DISPLAY_URL`           | No       | The Display service, for the household's time zone (set in Compose); without it `TZ` is used |
| `ASPNETCORE_HTTP_PORTS` | —        | Set to `8087` in Docker                                                                     |

Stored in `apps/services/Calendar/.env`.

### Frontend integration

`Calendar.svelte`, `DayOverflowModal.svelte`, and `UpcomingTasksWidget.svelte` consume `CalendarStore.svelte.ts`, which loads Google connection status and items on layout mount. Settings → Connections' Calendar card holds `GoogleCalendarConnectionSettings.svelte` and `IcsCalendarSettings.svelte` (the subscribed calendars, with a form that takes a link and an optional name and shows the service's reason when it refuses one). Calendar links need no environment variables.

## Birds Service

The `birds` service fetches recent and notable bird observations near the configured coordinates from the eBird API v2, merges them (one sighting per species, most recent wins, notable species flagged), and caches the result via FusionCache (SQLite L2) for 60 minutes, falling back to the last good sightings for up to 24 hours if eBird is down. Distance from home is computed with the haversine formula and served in miles.

### Endpoints

| Method | Path            | Description                                                                        |
| ------ | ---------------- | -------------------------------------------------------------------------------------|
| `GET`  | `/birds/recent` | Returns `BirdSighting[]`; `503` without `EBIRD_API_KEY` or a home location, `502` when eBird is unreachable and nothing is cached |

### Environment variables

| Variable            | Required | Description                                     |
| --------------------- | -------- | ---------------------------------------------------|
| `EBIRD_API_KEY`      | Yes      | Free key from https://ebird.org/api/keygen        |
| `LATITUDE`           | No       | Fallback decimal latitude when none is saved in Settings → Home |
| `LONGITUDE`          | No       | Fallback decimal longitude                        |
| `DISPLAY_URL`        | No       | The Display service, for the saved home location  |
| `BIRDS_RADIUS_KM`    | No       | Search radius in km (default: 15)                 |
| `DB_PATH`            | No       | Path to SQLite cache file (default: `birds.db`)   |
| `ASPNETCORE_HTTP_PORTS` | —     | Set to `8088` in Docker                            |

Stored in `apps/services/Birds/.env`.

### Frontend integration

`BirdsWidget.svelte` loads sightings on mount via `BirdsStore.svelte.ts` and refreshes hourly; a failed refresh keeps the last sightings on screen.

## Almanac Service

The `almanac` service computes seasonal facts entirely locally — no external API, no SQLite (it's stateless, so it has no `Data`/`Data.Abstractions` reference and no Docker volume). The response always contains the pinned **season** section plus at most **two rotating slots**, filled in priority order (daylight → timely frost → note); unfilled or bumped sections are `null`:

- **Season** (always present) — name, Early/Mid/Late label, day-of-season, progress, and countdown to the next equinox/solstice, from a hardcoded table of solstice/equinox UTC instants (2024–2040) in `SeasonCalculator`. Hemisphere derived from the sign of the home latitude (northern when unset).
- **Daylight** — trend (min/day gained or lost over the past week), drift vs. the most recent solstice, and the single next wall-clock milestone ("Last 8 pm sunset · Aug 13") from the NOAA sunrise/sunset algorithm in `SolarCalculator`. `null` when coordinates are unset.
- **Frost** — countdown to the next of the user's typical first/last frost dates. Only claims a slot when ≤ 42 days away (bumping the note); `null` when unset or not yet timely.
- **Note** — curated phenology/in-season sentence keyed by half-month (`PhenologyData`, temperate Northern Hemisphere; `null` for southern installs).
- **Moon** (always present, outside the rotating slots) — tonight's phase fraction (0 new, 0.5 full), its name among eight, illumination percent and the next major phase at least a day off, plus the moon 24 hours either side (`yesterday`, `tomorrow`, for the frame's Night mode) and the next four major phases with their household-local dates (`upcoming`). `MoonCalculator` counts the mean synodic month (29.53059 days) on from the new moon of 2000-01-06 18:14 UTC — within a day of the true phase, which a name and a percent need.

The location and zone are the shared home location (see Shared Libraries → Home location and time zone), read per request. Unlike Weather, missing coordinates do **not** produce a `503` — the endpoint logs an error and returns `200` with `daylight: null`, because season and note are date-only.

### Endpoints

| Method | Path        | Description                                                   |
| ------ | ------------ | -----------------------------------------------------------------|
| `GET`  | `/almanac`  | Returns `{ season, daylight \| null, frost \| null, note \| null, moon }` |

### Environment variables (all optional)

| Variable                | Description                                                  |
| ------------------------ | ----------------------------------------------------------------|
| `LATITUDE`              | Fallback decimal latitude when none is saved in Settings → Home |
| `LONGITUDE`             | Fallback decimal longitude                                     |
| `TZ`                    | Fallback IANA zone for wall-clock milestones; else the system zone |
| `DISPLAY_URL`           | The Display service, for the saved home location               |
| `FIRST_FROST` / `LAST_FROST` | `MM-DD`                                                  |
| `ASPNETCORE_HTTP_PORTS` | Set to `8089` in Docker                                        |

Stored in `apps/services/Almanac/.env`.

## Display Service

`apps/services/Display` (port 8090) holds the household's home location and time zone and the e-paper frame's shared settings — the frame is one physical display, so its look is a single source of truth rather than a per-browser preference. It also serves the frame dithered to the panel's six inks, captured and dithered by the `renderer` sidecar (below): on demand for Settings' preview, and on a schedule for the panel (`GET /display/frame`, see "Panel render" below); and the frame's Color ↔ B&W palette. The presence endpoints are still planned (`HARDWARE.md` step 2).

| Endpoint                 | Description |
| ------------------------ | ----------- |
| `GET /display/settings`  | The saved `FrameSettings` (`theme`, `font`, `orientation`, `left`, `right`, `split`, `template`, `slots`, `ambient_position`, `photo_source`, `photo_categories`, `width`, `height`, `photo_ids`, `photo_card`, `countdown_id`, `note_title`, `note_body`, `photo_interval_minutes`, `portrait_rotation`, `text_size`, `dithering`, `quiet_start`, `quiet_end`, `guest_title`, `guest_network`, `guest_password`, `guest_security`, `guest_notes`, `custom_theme`), or `204` if nothing has been saved — clients then use their defaults |
| `PUT /display/settings`  | Replaces them. `400` unless orientation is `landscape`/`portrait`, each column has at most 3 widgets with none repeated, `split` is 30–70, `template` is set (≤ 40 characters; omitted → `columns`) with at most 6 `slots` and no widget id repeated among them (`""` marks an empty slot), `ambient_position` is one of the six positions (omitted → `bottom-left`), and `width`/`height` (the panel's native size; omitted → 1600×1200) are 200–4000 with width ≥ height; also at most 500 `photo_ids`, `photo_card` one of `full`/`caption`/`none`, `note_title` ≤ 80 characters and `note_body` ≤ 600 characters over at most 12 lines, `photo_interval_minutes` 15–1440 (omitted → 60), `portrait_rotation` 90 or 270 (omitted → 90) `text_size` 100–150 (omitted → 100), `dithering` `hearth` or `frame` (omitted → `hearth`), `quiet_start`/`quiet_end` both `HH:mm` and different, or both omitted, and for Guest mode `guest_title` ≤ 80 characters, `guest_network` ≤ 32, `guest_password` ≤ 63, `guest_security` `WPA`, `WEP` or `nopass` (omitted → `WPA`) and `guest_notes` ≤ 300 characters over at most 6 lines, and `custom_theme` (optional) has a `paper` of `#ffffff` or `#000000` and lowercase `#rrggbb` for `text`, `secondary`, `rule`, `accent`, `block`, `surface`, `band` and `golden` (which colours print well is the frontend's call). Saving re-renders the panel frame |
| `GET /display/home`      | The saved `HomeSettings` (`latitude`, `longitude`, `name`, `time_zone`, `units`), or `204` if nothing has been saved — services then use their env vars |
| `PUT /display/home`      | Replaces them. `400` unless latitude is −90–90 and longitude −180–180 (both or neither), `name` is ≤ 100 characters, `time_zone` (optional) is an IANA zone the host knows, and `units` (optional; null means imperial) is `imperial` or `metric` |
| `GET /display/household` | The shared `HouseholdSettings` (`rss_feeds`: `{ title, url }[]`; `train_stops`: `{ label, stop_key, line_filter }[]` — `line_filter` null shows every line, `[]` none), or `204` if nothing has been saved |
| `PUT /display/household` | Replaces them. `400` unless there are at most 50 feeds, each with a title and an absolute `http(s)` URL (`FeedUrlValidator` does the full check when Rss reads a feed), and at most 20 stops, each with a label and `stop_key` and at most 200 `line_filter` keys. Saving re-renders the panel frame |
| `GET /display/places?q=` | City search for Settings → Home via Open-Meteo's keyless geocoding API → `Place[]` (`name`, `label`, `latitude`, `longitude`, `time_zone`), cached 7 days (FusionCache, memory-only). `400` unless `q` is 2–100 characters, `502` when the geocoder fails |
| `GET /display/mode`      | What the frame shows now → `ResolvedMode` (`mode`, `reason`: `override`/`schedule`/`default`, `until` — when that next changes, or null — the next rule edge that changes what shows (edges of shadowed rules, or of a rule showing the mode already on, are skipped) — `photo_id` for a pinned photo, and `next_photo`: whether Next photo applies — a `FrameModes.NextPhoto` mode, Ambient and Photo, with nothing pinned). A live override wins, then the first schedule rule whose window holds the household's time (Settings → Home zone, else `TZ`), then the schedule's default. `/frame` asks this when its URL has no `mode` |
| `GET /display/mode/schedule` | The `ModeSchedule` (`default_mode`, `rules`: `mode`, `days` `sun`–`sat`, `start`/`end` `HH:mm`, and optionally `rotate` — up to 5 more modes — with `rotate_minutes`); `ambient` with no rules until saved. A rule ending before it starts runs past midnight (it belongs to the day it starts); equal times mean all day (midnight to midnight). Times the clocks skip at a DST change start when the gap ends; times they pass twice mean the first pass. A rotating rule shows `mode`, then each `rotate` mode, stepping every `rotate_minutes` from its window's start (midnight for all-day rules) and wrapping round; `until` is the next step (or the window's end). Inside the quiet hours it keeps the step it was on when they began — the window's first if it began during them — until they end |
| `GET /display/mode/day` | `{ date, spans }` — today's schedule in the home time zone, midnight to midnight: each span's `start`/`end` (`HH:mm`, `24:00` for midnight), its `modes` and the index of the `rule` holding it (null for the default mode), the first matching rule winning and adjacent stretches of one rule merged (`ModeResolver.Day`). Settings → Frame → Mode draws it as a timeline above the rules, with the quiet hours hatched |
| `PUT /display/mode/schedule` | Replaces it. `400` for an unknown mode, a rule with no or unknown days, bad times, more than 20 rules, or a `rotate` with an unknown mode, more than 5 modes, or no `rotate_minutes` in 5–1440 |
| `PUT /display/mode/override` | `ModeOverride` (`mode`, optional `until`, optional `photo_id` — photo mode only). No `until` holds until cleared; "Show on frame" pins a photo this way. `400` for an unknown mode or an `until` already past |
| `DELETE /display/mode/override` | Back to the schedule. With `?photo_id=`, only if that photo is the one pinned — the frontend calls it after deleting an upload. `204` |
| `POST /display/mode/next` | Steps to the next mode (`ambient` → `daily` → `weather` → `photo` → `countdown` → `night` → `note` → …) as an override until the schedule's next change — a rule's window starting or ending, or a rotating rule's next step, so the rotation picks up again → the new `ResolvedMode`. For the frame's Button B |
| `GET /display/palette`   | The frame's Color ↔ B&W mode → `{ palette }`, `color` or `bw`; `color` until saved. `/frame` uses it when its URL has no `palette` |
| `PUT /display/palette`   | `{ palette }` — sets it (Settings → Frame → Look → Colour). `400` unless `color` or `bw` |
| `POST /display/palette/toggle` | Flips it → the new `{ palette }`. For the frame's Button C |
| `GET /display/preview`   | `/frame`'s query params plus `look=screen\|paper` (and optional `kernel=`, an epdoptimize error-diffusion kernel, and `dither=ordered\|errorDiffusion\|none` to override the mode's method — `none` returns the raw screenshot, e.g. to let inky dither it for comparison) → the frame as a PNG in the six inks, upright at the panel size (`width`×`height`, swapped in portrait; default 1600×1200). Daily is ordered-dithered (its photo and album art error-diffused), Ambient error-diffused — to black and white alone when `/frame`'s `palette=bw`; `paper` repaints the inks as they look on the panel. Rendered in the saved home time zone (`tz=`), else the renderer's `TZ`. `400` for an unknown `kernel` or `dither`, `503` without `RENDERER_URL` or while the renderer is busy, `504` if the frame never got ready, `502` on any other render failure |
| `GET /display/frame`     | The panel's frame — the last scheduled render (see "Panel render"), a PNG in the six inks at the panel's native landscape size, with an `ETag` (a hash of the pixels), `Last-Modified` and `Cache-Control: no-cache`; a matching `If-None-Match` gets `304`. If a change is being rendered (a mode, override, schedule or settings change, or `/refresh`) it waits for it, up to 100 s, so the poll after a button press gets the new frame. `Retry-After` (seconds) says when to check next — the next scheduled render plus 30 s for it to finish, the server-directed refresh TRMNL's `refresh_rate` does — so a client needn't guess an interval; it can come sooner (a Settings change, a button), and during quiet hours it's hours away, so a client should cap it. `?wait=<seconds>` (up to 900) with an `If-None-Match` that matches the current frame long-polls: the request is held until the pixels change (`200` with the new frame, seconds after a Settings or mode change) or the wait runs out (`304`; also on a host shutdown); a stale or missing `If-None-Match` answers at once. `wait` counts from the request, so it includes the render wait above — keep it under the client's own request timeout. `503` without `RENDERER_URL`, or (with `Retry-After: 60`) before anything has rendered |
| `GET /display/photo?mode=ambient\|photo\|daily` | The photo that mode shows (`daily`: the Photo widget's photo of the day) — the one the panel has or would have (`FramePhotos`) → a `Photo` (`id`, `url`, `thumb_url`, `description`, `photographer_name`, `unsplash_link`, `source`). Settings' preview and `/frame` without `?photo=` show it, so every view matches. A read that finds the panel's photo gone (its upload deleted) re-renders the panel to match. `204` when there's none to show, `503` without `PHOTOS_URL`, `400` for another mode |
| `GET /display/photo/pick?orientation=landscape\|portrait&shown=` | A photo for a browser's own `/ambient` slideshow: a pick from Ambient's choice (`FramePhotos.BrowseAsync` — the same `ResolveSource`, queries and upload deal as the panel's) in that orientation, other than the `shown` ids (comma-separated, oldest first, the last 60 kept) while others are left → a `FramePhoto`. It holds and saves nothing, so the panel's photo and its decks stay as they are. `204` when there's none, `400` for another orientation, `502` when Photos can't be reached, `503` without `PHOTOS_URL` |
| `GET /display/frame/status` | `{ mode, rendered_at, checked_at, next_render_at, etag, last_error, last_poll }` — what the panel frame shows, when its pixels last changed and were last checked, when the next render is due, the last render error, and the frame client's last `GET /display/frame` (`{ at, address, user_agent, etag }` — `address` from Caddy's `X-Forwarded-For`, `etag` the picture it was left holding, null on a `503`; `FramePolls`, in memory only, so null until the first poll after a restart). Settings → Frame's status bar (`FrameStatusBar`) shows it as "The frame checked in 3 min ago and has the latest picture", warning after an hour without one, with the next redraw and the last render error |
| `POST /display/frame/refresh` | Re-renders the panel frame now with the next Ambient/Photo photo, or Daily's next photo of the day (e.g. a long press on Button A) → `202` |
| `POST /display/photo/next?mode=` | A `FrameModes.NextPhoto` mode (`ambient` or `photo`): moves that mode's held photo on to the next in its pass, as an interval render would → the new `FramePhoto` (`204` when there's none). A pinned photo stays. When the panel is in that mode it redraws with it; otherwise the mode opens on it next time. `400` for any other mode, `503` without `PHOTOS_URL` — Settings → Frame → Mode's Next photo, shown only when `GET /display/mode` says `next_photo`; a mode added to `FrameModes.NextPhoto` gets the button with no frontend change |

The schedule, settings, palette and override endpoints (`PUT /display/settings`, `PUT /display/home`, `PUT /display/household`, `PUT /display/mode/schedule`, `PUT`/`DELETE /display/mode/override`, `POST /display/mode/next`, `PUT /display/palette`, `POST /display/palette/toggle`) each invalidate the panel frame so it re-renders.

The mode ids live in `Records/FrameModes.cs` and `apps/frontend/src/lib/constants/frameModes.ts` — keep them in step. `ModeResolver` is a pure function of the schedule, override, time, zone and quiet hours (a rotation's step is worked out from the clock, not stored, so restarts and edits keep it in step); `ModeStore` keeps the schedule and override in their own one-row tables, and `PaletteStore` the palette — apart from the frame settings, which the frontend saves whole, so Button C's flip isn't put back by an open Settings tab. `DitherFor` ordered-dithers the flat modes (Daily, Weather, Countdown, Night, Note, Guest) and error-diffuses the photo ones (Ambient, Photo).

`FrameSettingsStore` and `HomeSettingsStore` each keep one row (`id = 1`) in `display.db` (`DB_PATH`) — separate tables, because the frontend saves the frame settings whole on every change. Theme, font and widget ids are the frontend's; `FrameSettingsStore.svelte.ts` drops ids it doesn't know when it reads them. On first load with nothing saved, the frontend uploads any frame settings an older `localStorage` snapshot held (parked under `hearth-frame-legacy` by `SettingsStore`), once. `HouseholdSettingsStore` keeps the RSS feeds and train stops the same way (one row, each list a JSON column); they moved off `localStorage` so the frame's headless renderer sees them, and `SettingsStore` parks an older snapshot's lists under `hearth-household-legacy` for `HouseholdStore` to upload once when nothing is saved yet.

| Variable                | Required | Description |
| ----------------------- | -------- | ----------- |
| `DB_PATH`               | No       | Path to the SQLite file (default: `display.db`) |
| `ASPNETCORE_HTTP_PORTS` | —        | Set to `8090` in Docker |
| `RENDERER_URL`          | For preview | The renderer sidecar (`http://renderer:3000` in Compose) |
| `PHOTOS_URL`            | For Ambient and Photo | The Photos service (`http://photos:8084` in Compose), which `FramePhotos` picks the frame's photo from |
| `TZ`                    | No       | Fallback zone for the mode schedule when none is saved in Settings → Home (`infra/.env`, shared with the renderer); UTC when neither is set |

#### Panel render

`FrameRenderService` (a `BackgroundService`) renders the frame for the panel so `GET /display/frame` never captures per request — a Spectra 6 refresh flashes for ~30 s, so the frame should only change when its content does. Each render captures `/frame?mode=<resolved>` (plus `&palette=bw` in B&W) at the saved panel size and orientation, dithered for that mode (`DitherFor`) — or not at all when `dithering` is `frame` (Settings → Frame → Dithering "On the frame"), so inkypull hands the raw screenshot to `inky`; B&W is always dithered here, since `inky` would scatter its six inks through the greys; a frame Hearth dithers also carries the saved photo adjustments (`photo_brightness`, `photo_contrast`, `photo_saturation`, percent, 50–150) as `&brightness=`/`&contrast=`/`&saturation=` when they differ from 100, which `/frame` applies as a CSS filter on its photos and album art alone (the `.frame-photo` images, after B&W's greyscale), so the page's pure-ink text and plates stay exact — in the home time zone, and — in portrait — turned onto the panel's native landscape by `portrait_rotation` (clockwise degrees; the renderer's `rotate=`). A render is due when nothing is cached, the resolved mode or pinned photo differs from the cached frame's, the mode's `until` passes, 15 minutes after the last render in the flat modes (Daily, Weather, Countdown, Night, Note, Guest — which also picks up task and calendar changes), or `photo_interval_minutes` after it in Ambient and Photo. Ambient and Photo capture the photo `FramePhotos` holds, passed as `&photo=<json>`, so the panel shows the one Settings' preview (`GET /display/photo`) does: one held for each mode, picked through the Photos service (`PHOTOS_URL`; `resolveSource`, the category query and Photo's pin → album → Ambient's photo order, as `lib/photos.ts`) and kept in `photos.json` beside `DB_PATH`. New picks are dealt like a shuffled deck — Photo's album, Ambient's uploads and Unsplash's photos (sent as `exclude`, the last 60 kept) each go through every photo before one repeats, and a new pass doesn't start on the photo on show; each deck's pass is kept in `photos.json` too. It moves on at an interval render of a frame already in that mode, at `POST /display/frame/refresh`, at `POST /display/photo/next` (Settings → Frame's Next photo), and on coming back to the mode (a schedule boundary, a rotating rule) once it's a photo interval old; a photo-choice change (source, categories, orientation, album, pin) or a held upload being deleted picks again (a read that finds the panel's upload deleted re-renders it), and look changes and retries keep it. Daily captures a third held photo when its saved layout shows the Photo widget (`ShowsDailyPhoto`): drawn from Ambient's choice and decks but held for the household's date (`GetDailyAsync`), so the 15-minute re-renders keep it and only a new day, a photo-choice change or `POST /display/frame/refresh` moves it on. If Photos can't be reached, the held photo stays (even for a choice changed since); with nothing held the frame shows a date poster (`FrameDatePoster`: the date, weekday and weather) rather than an error. Inside the quiet hours (`quiet_start`–`quiet_end` in the home time zone, past midnight when the end is earlier; `QuietHours`) those interval renders wait for the window to end, so the panel holds its picture overnight; a mode change, a pinned photo, the mode's `until` and any invalidation still render. A rotating rule's steps are mode changes, so `ModeResolver` holds them through the quiet hours instead. Invalidations render at once; any made during a render are coalesced into one more. Pixels identical to the cached frame keep its `ETag`, so the panel doesn't redraw; a failed render keeps the last frame and retries a minute later (10 s while nothing is cached, e.g. the renderer is still starting), or straight away if the mode has moved on since; an error reading the settings or schedule is logged and retried rather than stopping the service. `FrameCache` drops a saved frame whose PNG doesn't match its saved `ETag`. `FrameCache` keeps the frame in memory and in `frame.png` + `frame.json` beside `DB_PATH`, so a restart (a host update) serves the same picture and keeps the schedule. Without `RENDERER_URL` the service logs an error and never renders. Ambient's plate (and its no-photo poster) shows "Updated h:mm" — when the render ran — rather than a clock that would be wrong between renders. The 15-minute modes can't carry a time, since a changing stamp makes every render a full refresh: Daily's edition line names its hour instead while the sun is up ("11 AM edition", snapped with `nearestHour` like the sun's disc, so it changes only on renders that move the disc anyway) and "Evening"/"Early edition" while it's down, when the disc stands still (`editionLabel`), and Weather, Countdown, Night, Note and Guest show none — Settings' status bar is how a stalled frame shows. A widget whose service is down says "Tasks unavailable" (and so on) rather than an empty state like "Nothing due today", which would be a false statement left on the wall. Daily's sun — the disc on `FrameSunPath` and Today's Arc "now" dot (`DayArcWidget hourly`) — is drawn at the nearest whole hour (`nearestHour` in `lib/frame/sky.ts`), so its 15-minute re-renders only change the panel when something else changed or once an hour as the sun moves; dates still use the real time.

### Renderer sidecar

`apps/renderer/` is a small Node container (not a .NET service — Playwright needs Node and Chromium's system libraries, which the chiseled image lacks) built on the official multi-arch Playwright image. `GET /render?path=/frame?…&width=&height=&dither=ordered|errorDiffusion|none&kernel=&palette=color|bw&look=screen|paper&tz=&rotate=0|90|180|270` loads the frame from `FRAME_BASE_URL` (`http://caddy` — Caddy's `:80` site serves the frontend and the API routes the page calls), waits for `[data-ready="true"]` (40 s for load and ready together, then `504`; an error page fails at once with `502`), screenshots it (with subpixel text antialiasing off, so glyph edges don't dither into stray inks) and dithers it (`dither.mjs`, see `HARDWARE.md` step 2 for why each method). Under `ordered`, each element marked `data-dither="diffuse"` (Daily's photo and album art) has its content box — inside its border, rounded inwards to whole pixels — error-diffused on its own with `kernel` and pasted over the ordered page. The browser draws in the request's `tz` (an IANA zone, checked with `Intl` — `400` if unknown; Display sends the saved home zone), else `infra/.env`'s `TZ` (UTC when unset or invalid, with an error logged), since the frame's date and clock come from the browser (`timezone.mjs`). One render runs at a time with at most one waiting (`503` beyond that), and a render whose client has disconnected is dropped. Each render has a hard 50 s deadline covering every step (`queue.mjs`): one that runs past it — e.g. stuck in a Chromium call with no timeout of its own — fails with `504`, Chromium is killed and relaunched for the next render, and the queue moves on instead of answering `503` until a restart. An unknown `kernel` is a `400` (epdoptimize would otherwise quietly use Floyd–Steinberg). `palette=bw` greys the screenshot by luma and dithers it to black and white alone — a mid-grey is nearest blue and green, so the six-ink set would speckle it. `rotate` turns the result clockwise, pixel for pixel (`rotate.mjs`), after dithering — Display's panel render uses it for portrait frames; the preview stays upright. It only accepts `/frame` paths and has no Caddy route. `GET /health` answers `200` for Compose's health check, which runs it with `node -e fetch(…)` (the image has no curl or wget). Tests: `cd apps/renderer && npm test`.

Settings → Frame's preview has a Live / Screen / Paper switch: Live is the `/frame` iframe; Screen and Paper show `/display/preview`, rendered 600 ms after the settings stop changing and only while one of them is selected.

## Trains Service

The `trains` service fetches upcoming departures for user-subscribed transit stops from the [Transitland v2 API](https://www.transit.land/documentation/how-to-use-transitland-apis) and caches each stop's result via FusionCache (SQLite L2) with a 45-second TTL. Unlike the other external-API services, there's no location configuration — the user picks specific stops (Transitland Onestop IDs) to subscribe to from the Settings page.

### Endpoints

| Method | Path                 | Description                                                                        |
| ------ | --------------------- | -------------------------------------------------------------------------------------|
| `GET`  | `/trains/departures` | Accepts one or more repeated `stop` query params (Transitland Onestop IDs); returns `StopDepartures[]` |
| `GET`  | `/trains/timetable`  | The same `stop` params → `StopTimetable[]` (`stop_key`, `stop_name`, `window_start`/`window_end` ISO UTC, `lines`: `{ route_short_name, headsign, mode, departures }` with timetabled instants) for the frame's Scheduled Departures |

Behavior:

- No `stop` params → returns `200` with `[]` immediately; no config check or fetch.
- `TRANSITLAND_API_KEY` missing → `503` with `{ "error": "trains not configured" }`, logged via `LogError`.
- Each requested stop is refetched from Transitland only if its cache entry is older than 45s. A fetch failure for one stop is logged and that stop's group is served from the fail-safe copy (up to 10 minutes old), or omitted entirely if it was never successfully cached — it never fails the whole request. **Unlike Birds, a Transitland outage never surfaces as a `502`** — the endpoint always returns `200` and degrades gracefully.
- Parent stations (no departures of their own) have their child stops' (platforms/gates) departures merged in automatically.
- GTFS `stop_headsign` is preferred over `trip_headsign` when both are present.
- `is_realtime` and `estimated_departure` are only populated when Transitland's `schedule_relationship` is `SCHEDULED` (vs. `STATIC`, which has no live prediction).
- GTFS `route_type` is mapped to a coarse `mode`: `tram`, `subway`, `rail`, `bus`, `ferry`, `cable tram`, `aerial lift`, `funicular`, `trolleybus`, `monorail`, or `transit` as the fallback for unknown/missing route info.

### Response shape

```json
[
  {
    "stop_key": "s-9xj5pvewxk-...",
    "stop_name": "Union Station",
    "departures": [
      {
        "route_short_name": "15",
        "route_long_name": "Federal Blvd",
        "route_type": 3,
        "mode": "bus",
        "headsign": "Downtown",
        "scheduled_departure": "14:32:00",
        "estimated_departure": "14:35:00",
        "is_realtime": true
      }
    ]
  }
]
```

### Caching

| Field        | Value                                                                        |
| ------------- | -------------------------------------------------------------------------------|
| TTL          | 45 seconds per stop                                                          |
| Key          | `trains:{stop_key}` (one entry per subscribed stop)                          |
| Fail-safe    | 10 minutes — older departures are worse than none                            |

### Filtering

Line/route filtering happens entirely client-side — the backend has no route or direction filter params, only `stop`. `TrainStop.lineFilter` (an optional array of `${route_short_name}|${headsign}|${mode}` keys, persisted per-stop in `SettingsStore.svelte.ts`) means: unset shows all lines; an empty array hides every line for that stop (how "Deselect all" works). `TrainStopSettings.svelte` renders the per-line checkboxes and Select All / Deselect All controls.

### Environment variables

| Variable                | Required | Description                                                                    |
| ------------------------ | -------- | -----------------------------------------------------------------------------------|
| `TRANSITLAND_API_KEY`   | Yes      | Transitland v2 API key (free signup) — checked per-request, not at startup; sent in the `apikey` header, never the URL |
| `DB_PATH`               | No       | Path to SQLite cache file (default: `trains.db`)                               |
| `ASPNETCORE_HTTP_PORTS` | —        | Set to `8091` in Docker                                                          |

Stored in `apps/services/Trains/.env`.

### Frontend integration

`TrainsStore.svelte.ts` loads departures for every stop key in `household.trainStops` (`HouseholdStore.svelte.ts`, shared through `/display/household`) via `api.trains.departures()`, which builds repeated `?stop=` query params and returns `null` on any non-OK response (the store then keeps the last good board). The widget refreshes every 60 seconds. `TrainsWidget.svelte` groups departures by line, shows up to 3 upcoming times per line (e.g. "5, 20, 38 min"), clusters bus vs. train/rail lines (whichever has the soonest departure first), and applies each stop's `lineFilter`. `TrainStopSettings.svelte` is the Settings-page UI for subscribing to stops (`subscribeToTrainStop` / `unsubscribeFromTrainStop`) and configuring per-line filters.

The frame's Scheduled Departures (`FrameTimetable.svelte`, `TimetableStore.svelte.ts`) reads `/trains/timetable`: for each stop, Transitland departures from now to the end of the next clock hour (`next=` seconds, `limit=100`), cut to [the top of this hour, +2 h) by their `departure.scheduled_utc` and grouped by line and direction (`Timetable.Build`). Only timetabled times are kept — no predictions — and the result is cached as `timetable:{stop}:{hour}` until the next hour (fail-safe within its own window), so the panel redraws for it at most hourly; times that have passed stay up until then, as on a posted timetable. The widget applies each stop's `lineFilter` (`lib/timetable.ts`), prints "Scheduled · 7–9 pm" over one row per line (the route on a `--block` tab, the direction, the times), keeps to the first stop in an S slot, and heads each stop when it shows more than one.

## Sports Service

The `sports` service follows the household's teams through ESPN's public site API (`site.api.espn.com/apis/site/v2/sports/{sport}/{league}/…` — keyless but undocumented, so it can change without notice). The leagues it offers are listed in `Leagues.cs`: NWSL, MLS, Premier League, NFL, NBA, WNBA, MLB and NHL. Followed teams are saved in its SQLite file (`followed_teams`), not per browser, so the frame's headless render follows the same teams as every screen.

### Endpoints

| Method   | Path                                 | Description                                                                 |
| -------- | ------------------------------------ | --------------------------------------------------------------------------- |
| `GET`    | `/sports/leagues`                    | The leagues on offer: `{ key, name, sport, path }[]`                        |
| `GET`    | `/sports/leagues/{league}/teams`     | That league's teams, by name; `404` for an unknown league, `502` if ESPN never answered |
| `GET`    | `/sports/followed`                   | Followed teams, in the order they were followed                             |
| `POST`   | `/sports/followed`                   | `{ league, team_id }` — looks the team up in the league's list and saves its names and logo; returns the followed list (`400` unknown league, `404` unknown team) |
| `DELETE` | `/sports/followed/{league}/{teamId}` | Unfollows a team (`204`)                                                    |
| `GET`    | `/sports/games`                      | `{ teams: TeamGames[], next_poll_seconds }` — each followed team's live game, last result (with its `outcome`) and next game |

Each team's games come from three ESPN calls, merged by event id with the latest copy winning: the team's schedule (results), the same schedule with `?fixture=true` (soccer only — the plain soccer schedule holds no future games) and the league's current scoreboard, which carries the live clock. `EspnFetcher` maps both of ESPN's event shapes — scores are strings on the scoreboard and `{ value }` objects on the schedule, and logos and broadcasts nest differently — into one `Game`: `state` (`pre`, `in`, `post`), `completed` (false for a postponed game), `status` (ESPN's short detail: `72'`, `HT`, `FT`, `Final/OT`…), both competitors with score, shootout score and record, the broadcast networks and a note such as a playoff round. Scores are null before kickoff. `outcome` is `win`, `loss` or `draw` from the followed team's side, with a shootout deciding a level score. One failed feed is logged and drops only its games. ESPN gzips some responses unasked, so the fetcher's handler decompresses automatically.

### Caching

| Entry                                | TTL                                   | Fail-safe |
| ------------------------------------ | ------------------------------------- | --------- |
| `sports:teams:{league}`              | 24 hours                              | 30 days   |
| `sports:schedule:{league}:{team}:…`  | 30 minutes                            | 3 days    |
| `sports:scoreboard:{league}`         | 30 seconds while a game is live, else 5 minutes | 6 hours |

`next_poll_seconds` follows the scoreboard: 30 while any followed team is playing, 300 otherwise. No environment variables beyond `DB_PATH` (default `sports.db`) and `ASPNETCORE_HTTP_PORTS` (`8094`).

### Frontend integration

`SportsStore.svelte.ts` holds the board (`loadSports`) and the followed list (`loadFollowedTeams`, `followTeam`, `unfollowTeam`). `SportsWidget.svelte` (dashboard) shows each team with a live strip — status, score and network — while a game is on, then the last result and the next game; it asks again after `next_poll_seconds`. Settings → Dashboard → Sports (`SportsTeamSettings.svelte`) picks a league, then a team. The frame's Last Result & Next Game card (`FrameSports.svelte`, frame-only) shows each team's abbreviation on a `--block` tab (crests dither badly to six inks), its last result and next game, and a game in progress as "Playing now" with no score, since a live score would be wrong for most of the 15 minutes between redraws. The wording lives in `lib/sports.ts`: "Won 3–2 at Denver", "2–2 (4–3 pens)" for a soccer shootout, `playedLabel` for when it was played ("last night") and `upcomingLabel` for the next game ("Tonight 7:10 PM", "Saturday 3:00 PM").

## Routing

**Caddy** acts as the reverse proxy and TLS terminator. URL-prefix routing maps paths to services:

```text
/tasks/*            →  tasks:8081
/weather/*          →  weather:8082
/spotify/*          →  spotify:8083
/photos/*           →  photos:8084
/rss/*              →  rss:8085
/quote/*            →  quote:8086
/history/*          →  history:8095
/calendar/google/*  →  calendar:8087
/calendar/items*    →  calendar:8087
/calendar/ics*      →  calendar:8087
/calendar/health    →  calendar:8087
/birds/*            →  birds:8088
/almanac/*          →  almanac:8089
/display/*          →  display:8090
/trains/*           →  trains:8091
/sports/*           →  sports:8094
/logs/*             →  dozzle:8080 (opt-in, `logs` profile)
/                   →  frontend:3000
```

The routes live in a `(hearth)` snippet that two sites import:

- **`:80`** serves plain HTTP at any address, though the snippet answers only Hearth's own names (below). `auto_https disable_redirects` stops Caddy from redirecting the HTTPS hostname to HTTPS, so LAN clients like the frame keep working over HTTP.
- **`{$HEARTH_HOST:localhost}`** serves HTTPS with `tls internal`, using a certificate from Caddy's own local CA. `HEARTH_HOST` comes from `infra/.env`. Browsers warn until that CA is trusted. Its root certificate is at `/data/caddy/pki/authorities/local/root.crt` in the `caddy-data` volume.

Hearth has no login, so the snippet opens by refusing names that aren't Hearth's: a request whose `Host` is not `HEARTH_HOST`, `localhost`, `caddy` (the renderer's `FRAME_BASE_URL`) or an IP address (IPv4, or IPv6 in brackets, with or without a port) is rewritten to `/unknown-host`, which answers `421`. That stops DNS rebinding — a page on another site whose name is re-pointed at this host is the same origin as Hearth to the browser, so it would pass every check below. A browser or frame client that reaches the host by any other name (a `.lan` name, a MagicDNS or mDNS name other than `HEARTH_HOST`) gets `421` too: use `HEARTH_HOST` or the IP address.

It then refuses writes from anywhere else: any request other than `GET`/`HEAD`/`OPTIONS` whose `Sec-Fetch-Site` is anything but `same-origin` or `none` (a request the person made themselves) is rewritten to `/cross-site-blocked`, which answers `403` — `same-site` included, so another app on another port of the same host, or a sibling subdomain, is refused too. `GET /display/preview` gets the same check, since each request is a full Chromium capture another page's `<img>` could queue. Services set no CORS, so browsers already preflight (and block) another site's JSON writes; this covers the requests they don't preflight — a multipart photo upload and the body-less `POST`s behind the frame's buttons. A write whose `Origin` header is present and isn't the request's own `scheme://host` (the name the allowlist above vouches for) gets the same `403`, for browsers that send no `Sec-Fetch-Site` — `Origin: null` included. Clients that aren't browsers (inkypull, `curl`) send neither header and are unaffected. It is not access control: anyone on the network can still reach every route.

Every response also carries `Content-Security-Policy: frame-ancestors 'self'` (and `X-Frame-Options: SAMEORIGIN` for older browsers), because a click inside Hearth framed by another site comes from Hearth's own document and would pass the check above (clickjacking). `'self'`, not `'none'`: Settings → Frame's Live preview iframes `/frame`. `X-Content-Type-Options: nosniff` and `Referrer-Policy: same-origin` ride along, and Caddy's `Server` header is dropped.

The Caddy config is the same in development and production — the only difference is that `frontend:3000` points to the Vite dev server in dev and the Node production server in prod.

## Infrastructure

**Docker Compose** orchestrates all services. The compose setup is split into two files:

| File                          | Purpose                                                                                                       |
| ------------------------------ | ---------------------------------------------------------------------------------------------------------------|
| `infra/docker-compose.yml`          | Production: multi-stage builds, static frontend bundle                                                       |
| `infra/docker-compose.override.yml` | Development: auto-merged by Compose; swaps the frontend for the Vite dev server and configures file watching |

### Images

- **Backend:** one shared `apps/services/Dockerfile` builds every service, selected by the `SERVICE` build arg set in each service's `build.args` in `infra/docker-compose.yml`. The SDK stage runs on the build machine's own arch (`--platform=$BUILDPLATFORM`) and cross-publishes for the target architecture only (`-a $TARGETARCH`), so arm64 images build at native speed on amd64 CI onto `mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra`: no shell or package manager, and `-extra` adds the ICU + tzdata that `TimeZoneInfo` needs. The apphost is renamed to `/app/service` so a single exec-form `ENTRYPOINT` works without a shell.
- **Frontend:** `apps/frontend/Dockerfile` (adapter-node build on `$BUILDPLATFORM` — its output is plain JS — then `npm ci --omit=dev` from the lockfile as the target arch) and `apps/frontend/Dockerfile.dev` (Vite dev server).
- **Non-root:** backend containers run as the image's `app` user (UID 1654), the frontend as `node`. Each backend image creates `/data` owned by UID 1654, so new named volumes inherit that ownership. Volumes created before the switch to non-root (October 2026) are root-owned and need a one-time fix, or SQLite fails with "unable to open database file". Run this per volume with the stack stopped:

  ```bash
  docker run --rm -v hearth_tasks-data:/data alpine chown -R 1654:1654 /data
  ```

- **`.dockerignore`:** `apps/services/.dockerignore` keeps `.env` secrets and local `*.db` files out of build contexts; `apps/frontend/.dockerignore` keeps host `node_modules`/build output out, since `COPY . .` would otherwise merge macOS native binaries over the container's.
- **Runtime:** every service has `restart: unless-stopped` and rotated `json-file` logs (3 × 10 MB), via the `x-defaults` anchor. Health checks are under [Health checks](#health-checks-settings--diagnostics) (the .NET services probe themselves); Caddy waits for the frontend to be healthy.
- **Hardening:** `x-defaults` also drops every Linux capability (`cap_drop: [ALL]`) and sets `no-new-privileges`. Caddy adds back `NET_BIND_SERVICE` alone — its binary carries that file capability, and exec fails when it's outside the container's set — and Dozzle `DAC_OVERRIDE`, since it runs as root and writes into `infra/dozzle/`, which belongs to the user who cloned the repo. The .NET services also merge `x-readonly`: a read-only root filesystem with a 64 MB `/tmp` tmpfs, so they write only to their `/data` volume. Photos buffers uploads there too (`ASPNETCORE_TEMP=/data/tmp`), since a 200 MB request wouldn't fit in `/tmp`. The renderer has `mem_limit: 1g`, so a runaway Chromium is killed and restarted rather than squeezing the host (a full-panel render sits around 450 MB).

### Development workflow

```bash
cd infra && docker compose watch
```

`infra/docker-compose.override.yml` swaps the frontend for `apps/frontend/Dockerfile.dev` (Vite dev server). File changes under `apps/frontend/src/` and `apps/frontend/static/` sync into the container via HMR; changes to `package.json` or `vite.config.ts` (which also holds the SvelteKit config) trigger a rebuild. HMR WebSocket goes through Caddy on port 80 via `HMR_CLIENT_PORT=80`.

### Production build

```bash
docker compose -f infra/docker-compose.yml up --build
```

Every built service in `infra/docker-compose.yml` also has an `image:` of `${HEARTH_IMAGE_PREFIX:-hearth}-<service>:${HEARTH_TAG:-latest}`. With no `infra/.env` that is just the name Compose would pick anyway, so local builds are unchanged.

### Deploying to a host

Deployed hosts never build: they pull images that CI publishes.

1. **CI publishes.** The `publish-images` job in `.github/workflows/ci.yml` runs on pushes to `main` once the backend, frontend, renderer and infra jobs pass. (Pull requests build the frontend, renderer and one backend image — Photos, for the shared Dockerfile — for amd64 without pushing, so a Dockerfile break shows up before merge; `infra-checks` validates the Compose files and Caddyfile and ShellChecks `infra/deploy/`.) It builds every service for `linux/amd64` and `linux/arm64` and pushes `ghcr.io/<owner>/hearth-<service>` tagged `latest` and `sha-<short>`. GHCR packages start out private.
2. **The host pulls.** Use a 64-bit OS, since only amd64 and arm64 images are published. Install Docker and add your user to the `docker` group (`sudo usermod -aG docker <user>`). Clone the repo as that user (to `/opt/hearth`, or adjust the path in `infra/deploy/hearth-update.service`) and set `User=` in that unit to the same user, copy `infra/.env.example` to `infra/.env` and fill it in, and copy each `apps/services/<Service>/.env` over by hand. Secrets never enter an image (`.dockerignore` excludes `.env`) or git. If the repo or packages are private, run `docker login ghcr.io` once as that user with a personal access token that has `read:packages`, and give `git` a read-only deploy key.
3. **It keeps itself current.** `infra/deploy/update.sh` runs `git pull --ff-only`, then, from `infra/`, `docker compose -f docker-compose.yml pull` — if that fails (CI hasn't published a new service's image yet, or the registry is unreachable), it resets the checkout to where it was and exits, so the next run picks the change up — then `up -d --no-build --remove-orphans`, and prunes dangling images. Compose only recreates containers whose image or config changed. Caddy is restarted only when the pull changed the `infra/Caddyfile`, because `up` doesn't watch bind mounts. Install the timer to run it every 5 minutes:

   ```bash
   sudo cp infra/deploy/hearth-update.service infra/deploy/hearth-update.timer /etc/systemd/system/
   sudo systemctl enable --now hearth-update.timer
   ```

   To roll back, set `HEARTH_TAG=sha-<short>` in `infra/.env` and run `infra/deploy/update.sh`.
4. **Optionally, turn on the logs.** Add `COMPOSE_PROFILES=logs` to `infra/.env`, then run `infra/deploy/dozzle-user.sh <name>` in the checkout. It prompts for a password, writes `infra/dozzle/users.yml` and starts or restarts Dozzle; run it again to change the login. Settings → Diagnostics links to `/logs`. Without the profile, the script saves the login for later and leaves Dozzle off.

**Moving a host set up before the `apps/` + `infra/` layout.** Stop the timer (`sudo systemctl disable --now hearth-update.timer`) *before* the change reaches `main`. Otherwise the old `update.sh` pulls the new layout on its own, then fails: its compose file and the timer's `ExecStart` path are gone, git doesn't move the gitignored secrets, and Caddy's `Caddyfile` bind-mount source has moved, so a restart before the migration below leaves Caddy down. The running containers are otherwise untouched. `infra/docker-compose.yml` pins the project name to `hearth`, the name a checkout in a `hearth` folder already had, so its volumes carry over; if the checkout's folder has another name, add `COMPOSE_PROJECT_NAME=<that name, lowercased>` to `infra/.env` first. Once, in the checkout:

```bash
git pull --ff-only
mv .env infra/.env
for f in src/*/.env; do mv "$f" "apps/services/${f#src/}"; done
[ -d dozzle ] && sudo mv dozzle/* infra/dozzle/  # Dozzle's login and saved settings, if logs are on (Dozzle writes some as root)
sudo sed -i 's#/deploy/update\.sh#/infra/deploy/update.sh#' /etc/systemd/system/hearth-update.service
sudo systemctl daemon-reload && sudo systemctl enable --now hearth-update.timer
infra/deploy/update.sh
```

`FRONTEND_URL` (where Spotify and Calendar redirect after OAuth) is read from `infra/.env` and defaults to `http://localhost`. On a host, also update the redirect URIs in those services' `.env` files and register each one with its provider:

- **Spotify** accepts `https://<HEARTH_HOST>/spotify/callback`, served by Caddy's HTTPS site.
- **Google** rejects any host without a public top-level domain, so `.local` fails even over HTTPS. Without a real domain, set `GOOGLE_REDIRECT_URI=http://localhost:8087/calendar/google/callback` on the host and register that URI. Then sign in once from a laptop with a tunnel open: `ssh -N -L 8087:localhost:80 <user>@<host>`, then open `http://localhost:8087/calendar/google/auth`. The refresh token is stored encrypted in the calendar volume, so the tunnel isn't needed again unless you disconnect.

### Project site (GitHub Pages)

`site/` is a static showcase (`index.html` tour, `build.html` parts/setup/status, one shared `assets/style.css`, self-hosted Fraunces + Inter woff2) with no build step. `.github/workflows/pages.yml` uploads the folder as-is and deploys it to GitHub Pages on pushes to `main` that touch `site/**`; CI skips the .NET/frontend/renderer jobs for site-only changes: on PRs its `changes` job (`dorny/paths-filter`) runs only the stacks a PR touches, and pushes to `main` that touch only docs/site don't trigger CI at all. It's served at the custom domain `hearth.lucas-vertrees.me` (a CNAME in the domain's Vercel DNS pointing to `lrv1668-gif.github.io`; the domain is set in the repo's Pages settings, so no `CNAME` file is needed with an Actions deploy). Keep every link and asset path relative so the site also works under the `lrv1668-gif.github.io/Hearth/` fallback path; only the absolute `og:image` URLs name the domain. Screenshots in `site/assets/img/` are captured from a running stack with personal endpoints (tasks, calendar, birds, trains, RSS, Spotify, uploaded photos) replaced by demo data — never commit captures of real household data. Keep the site's status table in `build.html` in step with what's actually built.
