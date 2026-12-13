---
name: docker-cleanup
description: Tear down the Docker containers, volumes, images and build cache a session left behind while sandboxing Hearth locally. Use when verification is done, a feature or fix is finished, a session is wrapping up, or the user asks to clean up Docker, free disk space or tear down a sandbox — whenever this session ran `docker compose up`, built images or started a demo stack, even if the user doesn't mention the skill by name.
---

# Cleaning up Docker after a session

Sandboxing leaves stacks, volumes, images and build cache behind. Clean up what this session made once the work is verified, without touching the user's real stack or anything that isn't Hearth's.

## Never touch

- **Project `hearth`**: the user's live stack, with real household data in its volumes. `infra/docker-compose.yml` pins `name: hearth`, so a `docker compose down -v` from `infra/` without `-p <throwaway>` deletes it. Never run `down` (with or without `-v`) against `hearth`.
- **The images `hearth` runs**: list them live with `docker ps -a --filter label=com.docker.compose.project=hearth --format '{{.Image}}'`. Don't assume they're the GHCR ones; a host may run locally built `hearth-*:latest`.
- **Anything that isn't Hearth**: other compose projects, their images and volumes.
- **Another session's sandbox**: other worktrees may have a stack running right now.

Never run `docker system prune`, `docker volume prune` or `docker image prune -a`. Each one reaches past Hearth.

## 1. Take inventory

```bash
docker system df
docker ps -a --format '{{.Names}}\t{{.Label "com.docker.compose.project"}}\t{{.Image}}\t{{.Status}}'
docker volume ls --format '{{.Name}}\t{{.Label "com.docker.compose.project"}}'
docker images --format '{{.Repository}}:{{.Tag}}\t{{.ID}}\t{{.CreatedSince}}\t{{.Size}}'
```

Sort what you find:

- **Mine**: this session's sandbox — the `hearth-verify` skill names it `hearth-sbx-<worktree name>`, as both compose project and image prefix — plus any other project, image or tag this session created. Clean these up without asking.
- **Orphaned**: Hearth sandbox leftovers (other `hearth-sbx-*` or `hearth-demo*` projects, volumes and images) that no container uses, running or stopped. Clean these up too, and name them in the report. A `hearth-sbx-*` stack that's still running belongs to another session: leave it.
- **Unclear**: anything else that looks like a sandbox but still has a container, or that you can't place. List it and ask.

## 2. Tear down throwaway stacks

For each sandbox project (never `hearth`):

```bash
docker compose -p <project> down -v --remove-orphans
```

Compose v2 finds the project by its label, so this works without the file or override that started it. For volumes left after their containers are gone:

```bash
docker volume ls -q --filter label=com.docker.compose.project=<project> | xargs docker volume rm
```

## 3. Remove images

- Dangling layers: `docker image prune -f` (untagged images only; it never removes a tagged one).
- Images built under a sandbox prefix (`HEARTH_IMAGE_PREFIX`: `hearth-sbx-<name>-*`, `hearth-demo-*`) that no container uses: `docker rmi <image>`.
- Old tags of images Hearth pins (e.g. a previous `amir20/dozzle` or `caddy` version) when no container uses them and `infra/docker-compose.yml` no longer pins that tag.

`docker rmi` refuses an image that a container still uses. That error means stop, not force.

## 4. Trim the build cache

The build cache is usually the biggest win. It's shared with other projects but always rebuildable, so prune only old entries:

```bash
docker builder prune -f --filter until=72h
```

## 5. Report

Run `docker system df` again. Tell the user what you removed (stacks, volumes, images), how much space it freed, and anything you left for them to decide.
