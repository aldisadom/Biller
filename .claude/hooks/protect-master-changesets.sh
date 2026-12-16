#!/usr/bin/env bash
# PreToolUse hook for Edit and Write: block changes to a Liquibase changeset that is already on master
# (CLAUDE.md: never edit a changeset that is already on master, fix it with a new one).
# Edits made through Bash (sed, scripts) don't pass through this hook.

input=$(cat)
path=$(printf '%s' "$input" | grep -o '"file_path"[[:space:]]*:[[:space:]]*"[^"]*"' | head -n 1 | sed 's/.*"\([^"]*\)"$/\1/')
path=${path//\\\\//}
path=${path//\\//}

case "$path" in
  */migrations/sql/*.sql | migrations/sql/*.sql) ;;
  *) exit 0 ;;
esac

changeset="migrations/sql/${path##*/migrations/sql/}"
# A changeset merged since the last fetch must count too; offline, the local origin/master is used.
timeout 10 git -C "${CLAUDE_PROJECT_DIR:-.}" fetch -q origin master 2>/dev/null ||
  echo "fetch failed, checking the last fetched origin/master" >&2
if git -C "${CLAUDE_PROJECT_DIR:-.}" cat-file -e "origin/master:$changeset" 2>/dev/null; then
  echo "$changeset is already on master. Don't edit it: add a new changeset that fixes it (CLAUDE.md, Conventions)." >&2
  exit 2
fi
exit 0
