---
name: verify
description: Build, run, and drive the Hearth frontend to verify changes at the real UI surface. Use before committing any UI-visible change, or when the user asks to check that something works, test it in the browser, take a screenshot, or confirm a widget/theme/settings/frame change renders correctly.
---

# Verifying Hearth changes

Checks (`npm run check`, `npm run test`, `npm run build` in `apps/frontend/`) are setup, not evidence — drive the real UI and look.

## Run it

- **Frontend:** `preview_start` with `name: "frontend"` (from `.claude/launch.json`) → http://localhost:5173. Without the preview tools, run `cd apps/frontend && npm run dev` in the background.
- **Backends:** run them in a sandbox stack (below). The UI shell, settings page and theme/font pickers work without backends — widgets just show empty or "unavailable" states — so skip Docker when the change doesn't need data.
- **Project site:** `preview_start` with `name: "site"` → http://localhost:4173 (static `site/`, no build).

## Sandbox stack

The user's live stack runs as compose project `hearth` (pinned by `name:` in `infra/docker-compose.yml`) with real household data, and holds ports 80/443 and 8081–8095. A plain `docker compose up --build` from `infra/` — in a worktree or not — recreates those containers from your local build. Never run compose there without `-p`. `.claude/hooks/guard-live-stack.sh` blocks compose commands that change containers unless the project is a literal `hearth-sbx-*`/`hearth-demo*` name. It's a best-effort backstop, not a reason to be less careful.

Name the sandbox `hearth-sbx-<worktree name>` (lowercase; e.g. `hearth-sbx-docker-cleanup-skill-41829e`) and use that name for both the project and the image prefix, so `docker-cleanup` can tell it apart:

```bash
cd infra && HEARTH_IMAGE_PREFIX=hearth-sbx-<name> docker compose -p hearth-sbx-<name> -f docker-compose.yml -f docker-compose.override.yml -f ../.claude/skills/verify/sandbox.override.yml up --build -d
```

- [`sandbox.override.yml`](sandbox.override.yml) drops every host port except Caddy on `127.0.0.1:8880`. Open http://localhost:8880 — the dev frontend container behind the sandbox's own Caddy — and hit endpoints at `http://localhost:8880/<prefix>/...`. If 8880 is taken (another session's sandbox), edit the port there.
- Name services after `up` to start fewer (`... up --build -d tasks weather frontend caddy`); dependencies come along.
- After frontend edits, run the same command with `watch` instead of `up --build -d`, in the background (it syncs `src/` into the dev container), or rerun `up --build -d`.
- Keep shell state out of it: each Bash call starts fresh, so repeat `-p` and the prefix every time — `logs`, `ps`, `down` included.
- The `frontend` preview on :5173 proxies to ports 8081–8095. With the live stack up, that's the user's real data: read-only checks there, never writes.
- Worktrees have no `apps/services/*/.env`, so integrations that need keys show as unavailable in the sandbox. Seed demo data through the APIs rather than copying real secrets.

Tear it down with the `docker-cleanup` skill when you're done.

## Drive it

Use the built-in browser tools: `read_page`/`get_page_text` for content, `read_console_messages` for errors, `javascript_tool` for computed styles and state, `computer` to click, `resize_window` for mobile or dark mode, a screenshot as the proof you share.

If those tools aren't available, `puppeteer-core` installed in the scratchpad can drive any locally installed Chromium-family browser headlessly (find its path; don't write it into the repo). The repo's only Playwright install is the renderer's (`apps/renderer/`), which is for frame screenshots, not tests.

A fresh browser profile starts with empty localStorage, so defaults are exercised for free; set `localStorage` then reload to test persistence.

## Useful checks

- Color theme: `document.documentElement.dataset.theme`, localStorage `hearth-theme`
- Font theme: `document.documentElement.dataset.font`, localStorage `hearth-font`; computed `fontFamily`/`fontWeight` on `html`; `--font-scale` shows up as a font-size multiplier on `.type-*` elements
- Font size slider: `--font-user-scale` inline on `<html>`, localStorage `hearth-font-size`
- Settings pickers live at `/settings`; font preset buttons are `button[data-font]`
- Await `document.fonts.ready` before screenshots

## E-paper frame

- `/frame` renders the panel-sized page the renderer screenshots. It sets `data-ready="true"` once its data and fonts have loaded — wait for that before judging it.
- Override what Settings → Frame saved with URL params: `mode` (`daily`, `weather`, `ambient`, `photo`, `countdown`, `night`, `note`, `guest`), `left=a,b&right=c&split=55` (frame widget ids from `constants/frameWidgets.ts`) for the free columns, or `template=feature&slots=week,,quote` for a layout template (ids in `constants/frameTemplates.ts`; one widget per slot in order, empty for an empty slot — check each template in both orientations), `theme` (a frame theme id), `palette`, `font`, `width`/`height`, `orientation`, `text` (Note mode).
- Set the viewport to the frame size (default 1600×1200) so the layout matches the panel.
- The dithered six-ink result comes from the Display service and renderer: `GET /display/preview` (Settings → Frame's live preview) and `GET /display/frame` (what the Pi pulls). These need a sandbox stack with `display` and `renderer` running.
- Only frame themes (`epaper-*`) apply on `/frame`; dashboard themes don't.

## Backend services

`dotnet build apps/services/<Service>/<Service>.csproj` and `dotnet test tests/<Service>.Tests/<Service>.Tests.csproj`; run them in a sandbox stack and hit endpoints through its Caddy at `http://localhost:8880/<prefix>/...`. `GET /<prefix>/health` shows each service's health (also listed in Settings → Diagnostics).

## Renderer

`cd apps/renderer && npm test` (`node --test`) covers dithering, rotation, the render queue and time zones.

## When you're done

If you started a sandbox stack, built images or ran a demo stack, run the `docker-cleanup` skill once verification passes.
