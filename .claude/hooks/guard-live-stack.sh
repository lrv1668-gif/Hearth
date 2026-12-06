#!/usr/bin/env bash
# PreToolUse hook: keep Claude's `docker compose` commands off the user's live `hearth` stack.
# infra/docker-compose.yml pins `name: hearth`, so a compose command without a sandbox project
# name recreates or removes the real containers and data.
#
# Allowlist, failing closed: a compose command passes only if its subcommand is read-only, or its
# project (`-p`, `--project-name`, `COMPOSE_PROJECT_NAME`) is a literal hearth-sbx-* / hearth-demo*
# name. Best effort, not a security boundary: indirection like `x=docker; $x compose down` still
# gets through, and text that mentions a compose command (`echo …`, outside the print/search
# tools skipped below) gets blocked.
# Works on macOS's bash 3.2.
set -uf # -f: no globbing when splitting the command into words

block() {
    echo "Blocked by .claude/hooks/guard-live-stack.sh: $1 Compose commands that change containers need \`-p hearth-sbx-<worktree name>\` (the verify skill's sandbox command) — without it they hit the user's live \`hearth\` stack. If the command only mentions compose in text (a commit message, echo), reword it." >&2
    exit 2
}

command -v jq >/dev/null 2>&1 || block "jq is missing, so the command can't be checked."
cmd=$(jq -r '.tool_input.command // empty') || block "the hook input couldn't be parsed."
case "$cmd" in *compose*) ;; *) exit 0 ;; esac

readonly_verbs=" ps logs config images ls top port version events help "
value_opts=" -f --file --profile --env-file --project-directory --ansi --progress --parallel "
project_ok='^hearth-(sbx|demo)[a-z0-9_-]*$'

# Join line continuations, drop quotes and backslashes, then split into simple commands on
# newlines, ; & | ( ) and backticks — so `bash -c "…"`, `$(…)` and chains are each checked.
cmd=${cmd//$'\\\n'/ }
for c in '"' "'" '\'; do cmd=${cmd//"$c"/}; done
for c in ';' '&' '|' '(' ')' '`'; do cmd=${cmd//"$c"/$'\n'}; done

exported="" # COMPOSE_PROJECT_NAME from an earlier `export` in the same command
while IFS= read -r segment; do
    # shellcheck disable=SC2206
    words=($segment)
    n=${#words[@]}
    project=$exported
    prev=""
    # Tools that only print or search their arguments: `grep "docker compose up" docs`,
    # `git commit -m "…"`. A command they'd run, like `$(…)`, is its own segment.
    case "${words[0]:-}" in grep | rg | echo | printf | git | gh) continue ;; esac
    seen_docker=""
    i=0
    # Find the compose word: `compose` after a `docker` (global options like --context may sit
    # between), or `docker-compose`, by any path.
    while [ $i -lt $n ]; do
        w=${words[$i]}
        base=${w##*/}
        case "$w" in
            COMPOSE_PROJECT_NAME=*)
                project=${w#COMPOSE_PROJECT_NAME=}
                [ "$prev" = export ] && exported=$project
                ;;
        esac
        [ "$base" = docker-compose ] && break
        [ "$base" = docker ] && seen_docker=1
        [ -n "$seen_docker" ] && [ "$w" = compose ] && break
        prev=$w
        i=$((i + 1))
    done
    [ $i -ge $n ] && continue
    i=$((i + 1))

    # Walk compose's own options to the subcommand.
    verb=""
    while [ $i -lt $n ]; do
        w=${words[$i]}
        case "$w" in
            -p | --project-name) project=${words[$((i + 1))]:-}; i=$((i + 2)); continue ;;
            -p=* | --project-name=*) project=${w#*=} ;;
            -p?*) project=${w#-p} ;;
            -*) [[ "$value_opts" == *" $w "* ]] && i=$((i + 1)) ;;
            *) verb=$w; break ;;
        esac
        i=$((i + 1))
    done

    case "$project" in *'$'*) block "the project name \`$project\` isn't a literal." ;; esac
    [ -z "$verb" ] && continue # bare `docker compose`, `--help`, `--version`
    [[ "$readonly_verbs" == *" $verb "* ]] && continue
    [[ "$project" =~ $project_ok ]] && continue
    if [ -z "$project" ]; then
        block "\`docker compose $verb\` has no project name."
    else
        block "\`docker compose $verb\` targets project \`$project\`, which isn't a literal hearth-sbx-*/hearth-demo* name."
    fi
done <<EOF
$cmd
EOF

exit 0
