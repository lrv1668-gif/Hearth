#!/usr/bin/env bash
# PreToolUse hook: a backstop against `docker compose` commands that change containers without a
# sandbox project. infra/docker-compose.yml pins `name: hearth`, so those hit the user's live
# stack. Catches honest mistakes (a plain `up` from infra/), not deliberate workarounds.
cmd=$(jq -r '.tool_input.command // empty' 2>/dev/null | tr '\n\\' '  ')

echo "$cmd" | grep -Eq 'docker[ -]compose( .*)? (up|down|rm|stop|restart|kill|run|exec|create|start|watch|build|scale)( |$)' || exit 0
echo "$cmd" | grep -Eq '(-p[ =]?|--project-name[ =]|COMPOSE_PROJECT_NAME=)"?hearth-(sbx|demo)' && exit 0

echo "Blocked: this compose command has no sandbox project, so it would hit the user's live \`hearth\` stack. Add \`-p hearth-sbx-<worktree name>\` (see the hearth-verify skill). If it only mentions compose in text, reword it." >&2
exit 2
