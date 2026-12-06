#!/usr/bin/env bash
# PreToolUse hook: block `docker compose` commands that would change the live `hearth` stack.
# infra/docker-compose.yml pins `name: hearth`, so any state-changing compose command without
# `-p <sandbox>` (or with `-p hearth`) recreates or removes the user's real containers and data.
# Read-only subcommands (ps, logs, config, images, ls, top, port, version, exec) pass.
set -uf  # -f: no globbing when splitting the command into words

cmd=$(jq -r '.tool_input.command // empty')
[ -z "$cmd" ] && exit 0

mutating=" up down watch create start stop restart rm kill run build pull pause unpause "
value_opts=" -p --project-name -f --file --profile --env-file --project-directory --ansi --progress --parallel "

split=${cmd//&&/$'\n'}
split=${split//||/$'\n'}
split=${split//;/$'\n'}
split=${split//|/$'\n'}

# Check each command in a chain (&&, ||, ;, |, newlines) on its own.
while IFS= read -r segment; do
    # shellcheck disable=SC2206
    words=($segment)
    n=${#words[@]}
    project=""
    i=0
    # Find `docker compose` or `docker-compose`, noting a COMPOSE_PROJECT_NAME=… env prefix.
    while [ $i -lt $n ]; do
        w=${words[$i]}
        case "$w" in
            COMPOSE_PROJECT_NAME=*) project=${w#COMPOSE_PROJECT_NAME=} ;;
            docker-compose) break ;;
            docker) [ $((i + 1)) -lt $n ] && [ "${words[$((i + 1))]}" = compose ] && { i=$((i + 1)); break; } ;;
        esac
        i=$((i + 1))
    done
    [ $i -ge $n ] && continue
    i=$((i + 1))

    # Walk the global options to the subcommand.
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

    [[ "$mutating" == *" $verb "* ]] || continue
    project=${project//[\"\']/}
    if [ -z "$project" ] || [ "$project" = hearth ]; then
        echo "Blocked: \`docker compose $verb\` without \`-p hearth-sbx-<worktree name>\` targets the user's live \`hearth\` stack (infra/docker-compose.yml pins \`name: hearth\`). Use the verify skill's sandbox command, or ask the user to run it themselves." >&2
        exit 2
    fi
done < <(printf '%s\n' "$split")

exit 0
