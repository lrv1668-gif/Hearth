#!/bin/sh
# Pull the latest Hearth images (and compose/Caddy config) and restart whatever
# changed. Run by hearth-update.timer on a deployed host; safe to run by hand.
# Expects infra/.env to set HEARTH_IMAGE_PREFIX — see .env.example.
set -eu
cd "$(dirname "$0")/.."

# -f skips docker-compose.override.yml, which is dev-only
compose() { docker compose -f docker-compose.yml "$@"; }

old=$(git rev-parse HEAD)
git pull --ff-only --quiet
# CI publishes images a few minutes after a push to main. A pull that lands in between
# can bring a compose change (a new service) whose image isn't there yet: go back to the
# config that matches the running images, and the next run picks the change up.
if ! compose pull --quiet; then
    echo "images not published yet; staying on $(git rev-parse --short "$old")" >&2
    git reset --keep --quiet "$old"
    exit 1
fi
# Compose only recreates containers whose image or config changed
compose up -d --no-build --remove-orphans
# The Caddyfile is a bind mount, which `up` doesn't watch
git diff --quiet "$old" HEAD -- Caddyfile || compose restart caddy
docker image prune -f >/dev/null
