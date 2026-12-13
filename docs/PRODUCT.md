# Hearth — Product Vision

## The Core Idea

Most home dashboards are designed like control panels — dense, utilitarian, always demanding attention. Hearth is the opposite. It's designed to _recede_. Like a fireplace, it's always on, always present, but it earns its place in the room by being beautiful and calm rather than noisy and cluttered.

**The pitch:** A living picture frame that knows your home.

---

## Technical Constraints

- **Language:** C#/.NET
- **Architecture:** Microservice-oriented — each concern (weather, art, plants, tasks, display) is its own service
- **Hardware:** Split into two devices with independent power budgets — a **host** (anywhere on the LAN, runs the full Docker Compose stack) and a **frame client** (a Raspberry Pi Zero 2 W mounted behind a Pimoroni Inky Impression 13.3" color e-paper display inside a physical frame, running inkypull, a small standalone Python client on Pimoroni's `inky` library, that only fetches a pre-rendered bitmap, pushes it to the panel, and relays button presses). See `HARDWARE.md` for the parts and the reasoning behind the split
- **Web access:** Accessible via browser on desktop, tablet, and phone — but the e-paper frame is the primary experience, not a secondary one
- **Local-first:** Core features require no cloud accounts. All state is stored on the host. External APIs (weather, Spotify, calendar) are optional enhancements.

---

## Who It's For

The target user is comfortable with a Raspberry Pi but doesn't want to spend a weekend in config files. They care deeply about their home looking good. They've probably tried MagicMirror or a Home Assistant dashboard, been impressed by the capability, but frustrated that it looks like a developer made it for themselves.

Specifically:

- People who want a wall-mounted home display that looks like art, not a gadget
- Remote workers who want ambient awareness of their day without opening a laptop
- Families who want a shared "household brain" — one place to see everyone's schedules, chores, grocery list

---

## The Display Philosophy

E-paper is the right medium for Hearth. Unlike LCD or OLED, e-paper emits no light — it reflects ambient light like actual paper or a printed photograph. This means:

- No glow in a dark room. It doesn't disturb sleep or ruin the mood of a space.
- The image persists indefinitely with zero power draw. Hearth can show your household's state all day at essentially no cost.
- It genuinely looks like something hanging on your wall, not a screen.

The tradeoff is refresh rate — a full color e-paper refresh takes tens of seconds and flickers while it runs. Hearth embraces this constraint rather than fighting it. Updates are **intentional and scheduled**, not continuous. The display isn't a live feed; it's a thoughtful snapshot.

### Color vs. Black & White Mode

The display supports two rendering modes, switchable on demand or by schedule:

**Color Mode** — uses the full Spectra 6 palette of the e-paper display. Rich art, color-coded weather, visual plant indicators. Visually warm and expressive.

**Black & White Mode** — renders in pure B&W. Crisper, lower visual noise. On Spectra 6 this is an aesthetic choice, not a speed one — the panel runs the same full refresh either way. Better for focused contexts (working from home, nighttime, minimal preference). Has an intentional "printed broadsheet" aesthetic that works well with certain art styles and typography.

Switching modes is a first-class feature, not a setting buried in config. The right mode depends on the room, the time of day, and the person.

### Ambient Mode (default)

The display shows a full-frame image — a curated photo, your own image, or a generated piece — with a minimal overlay anchored to one corner:

- Current temperature + weather icon
- One line for the weather alert that matters today, if any (frost tonight, thunderstorms, heat)
- Date, and when the frame was last drawn (small, unobtrusive — on e-paper it's an "Updated" time rather than a clock, since the panel only redraws when the picture changes)
- A subtle plant indicator if anything is overdue for watering (a single wilting icon, not a list)

Nothing else. The art is the display. Information is peripheral.

### Daily Mode (scheduled or on-demand)

The display shifts to a structured layout with distinct zones:

- **Top (fixed):** a compact masthead — a date block; a small edition line (the hour it was printed, so a stalled frame shows) over the day of week; and a sun path showing today's daylight with the current temperature
- **Middle (configurable):** a layout template with sized slots — the same model as TRMNL's mashups and iOS widget families — or free columns. Widgets are chosen from Today's Arc, Today (tasks), Coming Up (next events), Week Ahead, Countdowns, Almanac, Moon Phase, Daily Quote, Birds Nearby, Last Played, Last Result & Next Game, Photo — a photo of the day from Ambient's photo choice, held all day so the 15-minute re-renders don't flash the panel, and moved on early with Button A — Headlines (the newest stories from the household's feeds, picked once an hour), Scheduled Departures (a posted timetable for the household's stops, this hour and the next, also picked hourly) and On This Day (events from history on today's date, from Wikipedia, spread across the centuries).
  - **Templates:** Full (one large slot), Halves (two medium), Feature (one medium beside two small), Banner (one medium over two small) and Quarters (four small). Each widget is designed for certain sizes — small, medium or large — and only goes in slots of those sizes, so every combination looks designed rather than squeezed. In a bigger slot a widget changes shape, not just scale: Countdowns becomes a poster of the soonest date, Coming Up an agenda by day, Moon Phase a large disc (plus the month's phases in large), Daily Quote fills the slot.
  - **Columns:** the original free layout — two columns of up to three widgets each, at an adjustable split. Default: Countdowns and Today on the left, Coming Up on the right (the masthead's sun path covers what Today's Arc showed)
- **Bottom (fixed):** 5-day weather forecast — an icon and a low–high range bar per day, on one shared scale, with the chance of rain or snow beside any day where it's likely

Only widgets that stay correct between scheduled refreshes belong on the frame — no live departures (Scheduled Departures prints timetabled times instead, like a posted timetable), no now-playing (it changes every song and would usually be wrong), no live scores (Last Result & Next Game shows a game in progress as "Playing now").

Typography is large enough to read from across the room (3–4 meters). No small print. A text size slider in Settings → Frame makes it larger still (up to 150%) to fill a big panel or read from further away; lists show fewer items to make room. The layout is configured in Settings → Frame: pick a template from thumbnails and a widget for each slot (each slot offers only the widgets that fit its size), or pick Columns for the same drag-and-drop editor as the dashboard. Each widget trims its list to fit the space it has.

### Weather, Photo, Countdown and Night Modes

- **Weather** — Daily's weather in full: the temperature with the day's high and low, feels-like and humidity; today's UV peak, air quality, wind and daylight, each with a plain word for what it means; the next 12 hours as a line with any rain; the week ahead; and any alerts. Less useful readings (pressure, visibility) stay off, and at a large text size it shows less rather than crowding.

- **Photo** — one photo you choose, or an album of your uploads (one per refresh), picked one at a time, several at once (select all/none, shift-click for a run), or from named groups you save — a season, a theme, a trip — and pick again in one tap; full-bleed with the full Ambient card, just the caption, or nothing at all. Any upload can be pinned straight from the photo collection with **Show on frame**: it stays up until you switch it off (no expiry, and the schedule never replaces it); pinning another photo moves the pin, and deleting the pinned photo clears it.
- **Countdown** — one countdown as a poster: the number of days, huge, then the title and date. You pick the countdown, or it shows the next one coming up.
- **Night** — a quiet page for overnight: tonight's moon between last night's and tomorrow's, the next sunrise and the temperature.
- **Note** — your own words: house rules for a party, a welcome, a reminder. A heading and up to 12 lines, kept as typed (a blank line adds space). The text sizes itself to the frame: a few words fill it, a long list shrinks to fit, and each line stays on one line unless that would make the text much smaller. **Show this note** in Settings → Frame puts it up until you change it.
- **Guest** — a welcome for visitors: a heading, a few notes, and your guest Wi-Fi — its name and password in type and as a QR code a phone's camera joins from. **Show the guest page** in Settings → Frame puts it up until you change it. Anyone who can see the frame can read the password, so it's for a guest network.

### Choosing the mode

What the frame shows is decided in one place, shared by every device:

1. **Your choice** — set in Settings → Frame for an hour, until midnight, or until you change it; a pinned photo; or Button B on the frame, which steps to the next mode until the schedule's next change (in a rotating rule, its next step).
2. **The schedule** — time-of-day rules on chosen days (e.g. Daily 7–9am on weekdays, Night from 11pm to 6am). The first matching rule wins. A rule can hold several modes and rotate through them, like a TRMNL playlist (e.g. Daily, then Photo, then Countdown, every 30 minutes, 7am–10pm); each window starts on its first mode, and the step comes from the clock, so a restart doesn't lose its place.
3. **The default mode** — Ambient unless you change it.

**Quiet hours** (Settings → Frame → Mode, e.g. 11pm–6am) hold the picture overnight: no redraws on the 15-minute or photo timer, so the panel doesn't flash while people sleep. A mode change from the schedule, a button press or a settings change still redraws it, so a Night rule that starts with the quiet hours still goes up. A rotating rule holds the step it was on when quiet hours began and moves on once they end.

A status bar at the top of Settings → Frame says whether the frame is still checking in, and when it next redraws: "The frame checked in 3 min ago and has the latest picture", or a warning once it has been silent for an hour.

Ideas for later modes: a full **Week/Month** calendar, **Gallery** art (a museum work shown whole on a mat with a placard, rather than cropped full-bleed as Ambient shows it — museum art is already one of Ambient's sources), and **Occasion** cards on birthdays and holidays.

---

## UX Flows

### First Run

1. User powers on the host and the frame. Hearth starts automatically.
2. The frame shows a welcome screen (drawn locally by the frame client, since nothing is rendered yet) with the local network URL (e.g. `hearth.local`).
3. On their phone or laptop, the user visits the URL and is walked through a short setup: give the household a name, pick an art source (Unsplash, museum art or a local folder), set their home location and time zone (Settings → Home: this device's location, a city search, or typed coordinates — used for weather, birds, daylight and the frame's clock), and °F/mph or °C/km/h for the weather.
4. The display refreshes with a real layout. Setup is done.

Optional integrations (Spotify, Google Calendar, Apple Calendar by its public link, etc.) are surfaced in a separate "Connections" screen — not during first run. The frame should look good before any accounts are connected.

### When Something's Off

Settings → Diagnostics answers "is everything OK?" without SSH: each service reports whether it's running, what isn't set up yet (a missing key or home location shows as a warning, not a failure, since every integration is optional), and whether its outside source has stopped answering behind the cached data. For the details, it links to live container logs at `/logs` (Dozzle), behind a login of their own since Hearth itself has none. The logs are opt-in — they can read every container on the host, so whoever runs the host turns them on (`COMPOSE_PROFILES=logs`); the health view is always there.

### Day-to-Day Phone Interaction

The web UI (phone browser, no app install) has four screens:

1. **Home** — live preview of what's on the frame, button to trigger an immediate refresh, mode toggle (Color / B&W, and the frame mode)
2. **Tasks** — add/complete household tasks and grocery list items; changes trigger a display refresh
3. **Plants** — see plant list, mark as watered, add new plants
4. **Settings** — refresh schedule, art source, integrations, display mode schedule

The `/settings` route is implemented and currently houses the theme picker, the household's home location and time zone (shared by every device and service; `.env` values remain a fallback), the font theme picker (typography presets: typeface, weight, and size), a Photos section that holds every photo setting (the local photo collection with a full-size viewer, captions and groups — photos can be dropped onto it; it marks which photos Photo mode, a group or the frame's pin use and filters to the ones nothing picks, so unwanted photos are easy to find, and Select deletes several at once — deleting always asks first; Ambient's photo sources — any mix of Unsplash, museum art and local uploads — with Unsplash's categories (including a seasonal one) and art's (landscapes, seascapes, still life and more); how often Ambient and Photo change photo on the panel, Photo mode's album and its card; and this browser's slideshow — day and night cycling cadence and a motion toggle for slow pan/zoom, off for e-ink), widget visibility and layout, integration connections (Spotify, Google Calendar, and Apple or other calendars subscribed to by their public link), subscribed train/transit stops with per-line filtering (stops and RSS feeds are shared by every device, like the home location), the e-paper frame's mode (what it shows now, a manual choice with an expiry, and the time-of-day schedule), Countdown mode's countdown and Note mode's text, and its appearance (an ink-safe colour theme — a built-in one, or a Custom theme built from colours the panel prints cleanly, each rated as you pick it — typeface, text size, orientation and which way a portrait frame is turned, panel size) with a live preview. On wide screens its sidebar can be hidden (⌘B / Ctrl+B), and keyboard shortcuts jump between sections; **?** lists every shortcut. Additional settings will move here as features are built out.

All screens are usable one-handed on a phone. No dense forms.

The frame's four buttons cover the quick actions without a phone: refresh now, Ambient ↔ Daily, and Color ↔ B&W (see `HARDWARE.md`). From a phone, Settings → Frame → Mode has a **Next photo** button while the frame shows Ambient or Photo: the frame moves on to its next photo now.

### Display Mode Transitions

When a mode change is triggered (by schedule or phone):

1. The Display Service fetches fresh data from all relevant services
2. It renders the new layout to a bitmap
3. It pushes the frame to the e-paper hardware (full refresh — flicker is expected and acceptable)
4. The previous image is gone; the new one persists until the next scheduled refresh

There are no animations or partial-refresh transitions between Ambient and Daily. The flicker is the transition.

### Art Rotation

- In Ambient Mode, art rotates on a configurable interval (default: every 30 minutes, aligned with the refresh schedule)
- Each image is fetched, cropped to the panel's 4:3 aspect, resized to 1600×1200, and dithered before being cached
- Favor images that survive a 6-color dither: high contrast, saturated, simple compositions. Smooth gradients, low light, and skin tones break up into visible dither noise
- Because each change is a full refresh, rotation shouldn't go faster than roughly every 15–30 minutes
- In Daily Mode, no art is shown — the layout is full-frame structured content

---

## Feature Set

### Phase 1 — The Frame

- Art display: Unsplash integration, public-domain paintings and prints from museum open-access collections (Art Institute of Chicago, Cleveland Museum of Art — no key, chosen by category and kept to works that fit the panel's shape), your own photos, or a local image folder — any mix of them, dithered and optimized for e-paper rendering
- Weather: current conditions + today's forecast + 5-day (Open-Meteo or similar free API, no key required); includes sunrise and sunset times for the current day, and each day's chance of rain or snow when it's likely
- Date in every mode; a live clock in the browser, an "Updated" time on the e-paper frame (which only redraws when its picture changes)
- Countdown events: one-off events tracked by days remaining; five nearest upcoming events shown in a dedicated widget
- Moon phase: lunar phase from the Almanac service with phase name, illumination %, SVG visualization, and countdown to the next major phase
- Today's arc: an ambient ribbon showing the shape of the day — night, daylight, golden hours, solar noon — with today's events and timed tasks as quiet marks and a dot for "now"
- News feeds: user-configured RSS/Atom feeds with a configurable article count, shared by every device in the house; the frame shows their headlines, picked hourly
- Almanac: where we are in the year — season progress with equinox/solstice countdown pinned, plus two rotating one-line facts chosen by timeliness: daylight trend with the next milestone ("Last 8 pm sunset · Aug 13"), first/last frost countdown (only when ≤6 weeks out), or a curated seasonal note; computed entirely locally, no external API
- Color/B&W mode toggle: switchable on demand or by schedule
- Scheduled display refresh: configurable cadence, full refresh only in v1
- First-run setup flow via local web UI
- Local-network web UI with Home, Tasks, Plants, Settings screens

### Phase 2 — The Home

- Plant tracker: name your plants, set watering intervals, visual wilt indicator in Ambient overlay, full list in Daily mode
- Daily tasks: shared household to-do list, completable from the web UI; recurring tasks (daily through yearly)
- Grocery list: add from phone, shown in Daily mode alongside tasks

### Phase 3 — The Pulse

- Music: show what's playing on Spotify (track, artist) on the web dashboard. The frame refreshes too rarely for now-playing, so it gets a Last Played card instead — the latest track from the listening history with its album art, when it played ("last night"), and this month's top artist — which stays true between refreshes
- Household calendar: pull from Google/Apple Calendar, show next 2–3 events
- Birds nearby: recent bird sightings around the home from eBird — the frame quietly reflects the living world outside the window; rare sightings gently highlighted
- Nearby transit: upcoming departures for user-subscribed bus/train stops via Transitland, with per-line filtering so only the routes that matter to the household show up. The stops are shared by every device; the frame shows their timetable for this hour and the next
- On this day: a few events from history on today's date, from Wikipedia's editors' picks, on the frame
- Sports: follow teams (NWSL, MLS, Premier League, NFL, NBA, WNBA, MLB, NHL) through ESPN — live scores, the clock and where to watch on the dashboard; on the frame, each team's last result ("Won 3–2 at Denver · last night") and next game, with a game in progress shown as "Playing now" rather than a score that would be stale before the next refresh
- Presence-aware refresh: an optional sensor in the frame lets Hearth refresh when nobody's watching (see Open Questions)
- Gentle notifications: surface urgent items (weather alert, plant critically overdue) as a temporary overlay before reverting to Ambient. Weather alerts are built as one quiet line instead: the most pressing of thunderstorms, snow or freezing rain, frost tonight, heat, wind, poor air or very high UV — in Daily's forecast band and Night, and all of them in the dashboard's weather widget

### Phase 4 — The Soul

- Per-room profiles: different frames in different rooms with different mode schedules and widget sets
- Plugin/widget system: community-extensible; each widget maps to a microservice that implements a standard interface

---

## What Makes It Stick

1. **It's beautiful out of the box.** First run should look good in 60 seconds, not require configuration.
2. **E-paper is the right call.** No glowing screen. No disturbing the room. Looks like something that belongs on a wall.
3. **Color and B&W are both first-class.** Switch the whole aesthetic of the frame based on mood, time of day, or preference — without changing any content.
4. **The phone is the remote.** Any family member can add a task, update the grocery list, or trigger a refresh from their phone — no app install, just the local web UI.
5. **It's self-hosted but not hard.** One command to start. Runs entirely on a small home server, with a Pi Zero 2 W in the frame. No subscriptions, no cloud lock-in.
6. **Updates feel considered, not reactive.** The scheduled refresh cadence makes Hearth feel like a thoughtful daily artifact rather than a noisy feed.

---

## Competitive Landscape

|                      | Hearth | MagicMirror | Home Assistant | DAKboard  |
| -------------------- | ------ | ----------- | -------------- | --------- |
| Beautiful by default | Yes    | No          | No             | Partially |
| E-paper native       | Yes    | No          | No             | No        |
| Color + B&W modes    | Yes    | No          | No             | No        |
| Self-hosted          | Yes    | Yes         | Yes            | No        |
| Ambient/art-first    | Yes    | No          | No             | No        |
| Raspberry Pi friendly | Yes   | Partial     | Yes            | No        |
| Non-technical setup  | Goal   | No          | No             | Yes       |
| Free                 | Yes    | Yes         | Yes            | Freemium  |

Hearth's gap: **self-hosted + e-paper-native + beautiful + accessible to non-developers**.

---

## Open Questions

These need to be decided before or early in development:

- **Art in Daily Mode:** Current spec says no art in Daily Mode — the layout is full-frame structured content. Is this correct, or should there be a small art pane?
- **Presence-aware refresh:** A full refresh flickers for tens of seconds, so the best time to refresh is when nobody's looking. Leading idea: while the room is empty, rotate Ambient photos freely; when someone is present, hold the current image (or switch to Daily once, with a minimum dwell time) and suppress further refreshes; with the lights off, skip refreshes entirely. Quiet hours already cover the predictable part (overnight) on a clock, with no sensor. Needs an optional sensor in the frame (mmWave radar preferred — it detects people sitting still and needs no hole) reporting to the Display service, which owns the policy. See `HARDWARE.md`.

### Resolved

- **E-paper hardware module:** Pimoroni Inky Impression 13.3" — E Ink Spectra 6, 6-color, 1600×1200 — driven by a Raspberry Pi Zero 2 W (a Pi 4 Model B for now) running inkypull, our own standalone Python client on Pimoroni's `inky` library, rather than a C# library. See `HARDWARE.md`.
- **Physical input:** The Inky Impression's four built-in buttons, in v1 — refresh, Ambient ↔ Daily, Color ↔ B&W, plus one reserved. The phone remains the primary remote; a "frame tap" stays a v2 idea. See `HARDWARE.md`.

---

## The Name

_Hearth_ is right. A hearth is the center of a home — warm, always present, functional but also symbolic. It doesn't demand attention. It rewards it.
